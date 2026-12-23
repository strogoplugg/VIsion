use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::collections::BTreeMap;
use std::fs;
use std::io::Read;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};

pub const APP_VERSION: &str = "4.0.0";
pub const DEFAULT_UPDATE_REPO: &str = "strogoplugg/VIsion";

pub fn sha256_bytes(data: &[u8]) -> String {
    let mut hasher = Sha256::new();
    hasher.update(data);
    let digest = hasher.finalize();
    let mut out = String::with_capacity(64);
    for b in digest {
        out.push_str(&format!("{:02x}", b));
    }
    out
}

pub fn sha256_file(path: &Path) -> Result<String, String> {
    let mut f = fs::File::open(path).map_err(|e| format!("open {}: {}", path.display(), e))?;
    let mut hasher = Sha256::new();
    let mut buf = [0u8; 65536];
    loop {
        let n = f.read(&mut buf).map_err(|e| format!("read {}: {}", path.display(), e))?;
        if n == 0 {
            break;
        }
        hasher.update(&buf[..n]);
    }
    let digest = hasher.finalize();
    let mut out = String::with_capacity(64);
    for b in digest {
        out.push_str(&format!("{:02x}", b));
    }
    Ok(out)
}

/// P0 SafeSaveManager: verifies source integrity & SHA-256, excludes selected snapshot from rotation,
/// stages temp copy, creates protected pre-restore backup, and rolls back automatically on any error.
#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct SnapshotInfo {
    pub name: String,
    pub path: PathBuf,
    pub created_utc: String,
    pub total_bytes: u64,
    pub file_count: usize,
    pub integrity_ok: bool,
    pub kind: String,
}

pub struct SafeSaveManager {
    pub snapshots_dir: PathBuf,
    pub max_snapshots: usize,
}

impl SafeSaveManager {
    pub fn new(snapshots_dir: PathBuf) -> Self {
        Self {
            snapshots_dir,
            max_snapshots: 5,
        }
    }

    pub fn list_snapshots(&self) -> Vec<SnapshotInfo> {
        let mut list = Vec::new();
        let Ok(entries) = fs::read_dir(&self.snapshots_dir) else {
            return list;
        };
        for entry in entries.flatten() {
            let p = entry.path();
            if !p.is_dir() {
                continue;
            }
            let name = entry.file_name().to_string_lossy().to_string();
            if name.starts_with('.') {
                continue;
            }
            let (files, bytes) = Self::dir_stats(&p);
            let kind = if name.starts_with("pre-restore") {
                "Pre-Restore (Защищённый)".to_string()
            } else {
                "Снимок сохранения".to_string()
            };
            let modified = entry
                .metadata()
                .ok()
                .and_then(|m| m.modified().ok())
                .map(|t| {
                    let dt: chrono::DateTime<chrono::Utc> = t.into();
                    dt.format("%Y-%m-%d %H:%M UTC").to_string()
                })
                .unwrap_or_else(|| "—".into());
            list.push(SnapshotInfo {
                name,
                path: p,
                created_utc: modified,
                total_bytes: bytes,
                file_count: files,
                integrity_ok: files > 0,
                kind,
            });
        }
        list.sort_by(|a, b| b.name.cmp(&a.name));
        list
    }

    fn dir_stats(dir: &Path) -> (usize, u64) {
        let mut count = 0;
        let mut bytes = 0;
        if let Ok(entries) = fs::read_dir(dir) {
            for e in entries.flatten() {
                let p = e.path();
                if p.is_dir() {
                    let (c, b) = Self::dir_stats(&p);
                    count += c;
                    bytes += b;
                } else if let Ok(m) = e.metadata() {
                    count += 1;
                    bytes += m.len();
                }
            }
        }
        (count, bytes)
    }

    fn hash_tree(root: &Path, rel: &Path, out: &mut BTreeMap<String, String>) -> Result<(), String> {
        let cur = root.join(rel);
        for entry in fs::read_dir(&cur).map_err(|e| format!("read_dir {}: {}", cur.display(), e))? {
            let entry = entry.map_err(|e| e.to_string())?;
            let next_rel = rel.join(entry.file_name());
            let full = root.join(&next_rel);
            if full.is_dir() {
                Self::hash_tree(root, &next_rel, out)?;
            } else {
                let h = sha256_file(&full)?;
                out.insert(next_rel.to_string_lossy().replace('\\', "/"), h);
            }
        }
        Ok(())
    }

    fn copy_tree(src: &Path, dst: &Path) -> Result<(), String> {
        fs::create_dir_all(dst).map_err(|e| format!("mkdir {}: {}", dst.display(), e))?;
        for entry in fs::read_dir(src).map_err(|e| format!("read_dir {}: {}", src.display(), e))? {
            let entry = entry.map_err(|e| e.to_string())?;
            let sp = entry.path();
            let dp = dst.join(entry.file_name());
            if sp.is_dir() {
                Self::copy_tree(&sp, &dp)?;
            } else {
                fs::copy(&sp, &dp).map_err(|e| format!("copy {}: {}", sp.display(), e))?;
            }
        }
        Ok(())
    }

    pub fn create_snapshot(&self, live_dir: &Path, prefix: &str, protected_name: Option<&str>) -> Result<PathBuf, String> {
        if !live_dir.exists() {
            return Err("Рабочая папка сохранений не найдена".into());
        }
        fs::create_dir_all(&self.snapshots_dir).map_err(|e| e.to_string())?;
        let stamp = chrono::Utc::now().format("%Y%m%d-%H%M%S-%3f");
        let dest = self.snapshots_dir.join(format!("{}-{}", prefix, stamp));
        Self::copy_tree(live_dir, &dest)?;
        self.rotate(protected_name);
        Ok(dest)
    }

    fn rotate(&self, protected_name: Option<&str>) {
        let mut snaps = self.list_snapshots();
        // Exclude protected snapshot from rotation
        snaps.retain(|s| Some(s.name.as_str()) != protected_name);
        while snaps.len() > self.max_snapshots {
            if let Some(oldest) = snaps.pop() {
                let _ = fs::remove_dir_all(&oldest.path);
            }
        }
    }

    /// Safe transactional restore: never deletes selected snapshot during rotation,
    /// stages + verifies SHA-256 hashes, backs up live data, swaps, and rolls back on failure.
    pub fn restore_snapshot(&self, snapshot_name: &str, live_dir: &Path) -> Result<String, String> {
        let src = self.snapshots_dir.join(snapshot_name);
        if !src.exists() || !src.is_dir() {
            return Err(format!("Снимок '{}' не найден", snapshot_name));
        }

        // 1. Compute expected source hashes
        let mut expected = BTreeMap::new();
        Self::hash_tree(&src, Path::new(""), &mut expected)?;
        if expected.is_empty() {
            return Err("Выбранный снимок пуст".into());
        }

        // 2. Stage copy to temporary folder & verify completeness + SHA-256
        let stage = self.snapshots_dir.join(format!(".stage-restore-{}", chrono::Utc::now().timestamp_millis()));
        if let Err(e) = Self::copy_tree(&src, &stage) {
            let _ = fs::remove_dir_all(&stage);
            return Err(format!("Ошибка копирования во временную папку: {}", e));
        }
        let mut staged_hashes = BTreeMap::new();
        if let Err(e) = Self::hash_tree(&stage, Path::new(""), &mut staged_hashes) {
            let _ = fs::remove_dir_all(&stage);
            return Err(format!("Ошибка проверки временной копии: {}", e));
        }
        if staged_hashes != expected {
            let _ = fs::remove_dir_all(&stage);
            return Err("Контрольные суммы временной копии не совпали — восстановление отменено".into());
        }

        // 3. Create protected pre-restore backup of current live data (excluding selected snapshot from rotation!)
        let pre_backup = if live_dir.exists() {
            Some(self.create_snapshot(live_dir, "pre-restore", Some(snapshot_name))?)
        } else {
            None
        };

        // 4. Replace live_dir from verified staging copy; rollback on any error
        let rollback_tmp = live_dir.with_file_name(format!(
            "{}.old-{}",
            live_dir.file_name().and_then(|s| s.to_str()).unwrap_or("save"),
            chrono::Utc::now().timestamp_millis()
        ));
        if live_dir.exists() {
            if let Err(e) = fs::rename(live_dir, &rollback_tmp) {
                let _ = fs::remove_dir_all(&stage);
                return Err(format!("Не удалось подготовить замену рабочей папки: {}", e));
            }
        }

        if let Err(e) = fs::rename(&stage, live_dir) {
            // Rollback!
            let _ = fs::remove_dir_all(&stage);
            if rollback_tmp.exists() {
                let _ = fs::rename(&rollback_tmp, live_dir);
            }
            return Err(format!("Сбой замены (выполнен откат): {}", e));
        }

        // Clean old live temp copy
        if rollback_tmp.exists() {
            let _ = fs::remove_dir_all(&rollback_tmp);
        }

        Ok(format!(
            "Восстановлено {} файлов из '{}'{}",
            expected.len(),
            snapshot_name,
            pre_backup
                .and_then(|p| p.file_name().map(|n| format!(" (бэкап: {})", n.to_string_lossy())))
                .unwrap_or_default()
        ))
    }
}

/// Streamer Privacy Service: masks IPs, user paths, recovery codes, passwords, and builds safe issue reports.
pub struct StreamerPrivacy;

impl StreamerPrivacy {
    pub fn mask_ip(text: &str, enabled: bool) -> String {
        if !enabled {
            return text.to_string();
        }
        if text.trim().is_empty() {
            return String::new();
        }
        "•••.•••.•••.•••".to_string()
    }

    pub fn mask_user(text: &str, enabled: bool) -> String {
        if !enabled {
            return text.to_string();
        }
        if text.trim().is_empty() {
            return String::new();
        }
        "@hidden".to_string()
    }

    pub fn mask_path(text: &str, enabled: bool) -> String {
        if !enabled {
            return text.to_string();
        }
        Self::redact_sensitive(text)
    }

    pub fn redact_sensitive(input: &str) -> String {
        let mut s = input.to_string();
        // Redact C:\Users\<name>\...
        if let Ok(user) = std::env::var("USERNAME") {
            if !user.is_empty() {
                s = s.replace(&format!("\\{}\\", user), "\\<USER>\\");
                s = s.replace(&format!("/{}/", user), "/<USER>/");
            }
        }
        // Redact IPv4 addresses token-by-token
        let mut out = String::with_capacity(s.len());
        for token in s.split_inclusive(|c: char| c.is_whitespace() || c == ',' || c == ';') {
            let clean = token.trim_end_matches(|c: char| c.is_whitespace() || c == ',' || c == ';');
            let suffix = &token[clean.len()..];
            let host_part = clean.split(':').next().unwrap_or(clean);
            let parts: Vec<&str> = host_part.split('.').collect();
            let is_ipv4 = parts.len() == 4 && parts.iter().all(|p| p.parse::<u8>().is_ok());
            let is_secret = clean.starts_with("ghp_")
                || clean.starts_with("github_pat_")
                || (clean.len() == 14 && clean.chars().filter(|&c| c == '-').count() == 2);
            if is_ipv4 {
                out.push_str("[REDACTED_IP]");
            } else if is_secret {
                out.push_str("[REDACTED_SECRET]");
            } else {
                out.push_str(clean);
            }
            out.push_str(suffix);
        }
        out
    }

    pub fn build_safe_report(status_lines: &[String]) -> String {
        let os = format!("Windows ({} {})", std::env::consts::OS, std::env::consts::ARCH);
        let mut report = format!(
            "VISION Launcher Safe Issue Report\nVersion: v{} (100% Native Rust)\nOS: {}\nGenerated: {}\nTelemetry: DISABLED (local preview only)\n\n--- Redacted Status & Logs ---\n",
            APP_VERSION,
            os,
            chrono::Utc::now().format("%Y-%m-%d %H:%M:%S UTC")
        );
        for line in status_lines {
            report.push_str(&Self::redact_sensitive(line));
            report.push('\n');
        }
        report
    }
}

/// P0 Transactional HTTPS Updater (GitHub Releases only, staging, SHA-256 verification, cancel & rollback).
#[derive(Clone, Debug, Deserialize)]
pub struct ManifestFile {
    pub path: String,
    pub sha256: String,
    pub size: u64,
    pub url: String,
}

#[derive(Clone, Debug, Deserialize)]
pub struct UpdateManifest {
    pub version: String,
    pub files: Vec<ManifestFile>,
}

#[derive(Clone, Debug)]
pub struct UpdateUiState {
    pub busy: bool,
    pub available_version: Option<String>,
    pub stage: String,
    pub percent: f32,
    pub status_text: String,
    pub is_error: bool,
}

impl Default for UpdateUiState {
    fn default() -> Self {
        Self {
            busy: false,
            available_version: None,
            stage: String::new(),
            percent: 0.0,
            status_text: "Обновления: GitHub (HTTPS)".into(),
            is_error: false,
        }
    }
}

pub fn compare_versions(a: &str, b: &str) -> i32 {
    let pa: Vec<u32> = a.trim_start_matches('v').split('.').map(|x| x.parse().unwrap_or(0)).collect();
    let pb: Vec<u32> = b.trim_start_matches('v').split('.').map(|x| x.parse().unwrap_or(0)).collect();
    for i in 0..pa.len().max(pb.len()) {
        let va = *pa.get(i).unwrap_or(&0);
        let vb = *pb.get(i).unwrap_or(&0);
        if va != vb {
            return if va > vb { 1 } else { -1 };
        }
    }
    0
}

pub fn is_authorized_https_url(url: &str) -> bool {
    url.starts_with("https://github.com/strogoplugg/VIsion/")
        || url.starts_with("https://raw.githubusercontent.com/strogoplugg/VIsion/")
        || url.starts_with("https://objects.githubusercontent.com/")
}

pub fn check_updates_async(state: Arc<Mutex<UpdateUiState>>) {
    std::thread::spawn(move || {
        {
            let mut s = state.lock().unwrap();
            if s.busy {
                return;
            }
            s.busy = true;
            s.is_error = false;
            s.status_text = "Проверка обновлений GitHub (HTTPS)...".into();
        }

        let ts = chrono::Utc::now().timestamp();
        let url = format!(
            "https://github.com/{}/releases/download/VIsion/update-manifest.json?t={}",
            DEFAULT_UPDATE_REPO, ts
        );
        let res = ureq::get(&url)
            .set("User-Agent", &format!("VISION-Launcher/{}", APP_VERSION))
            .set("Cache-Control", "no-cache")
            .call();

        let mut s = state.lock().unwrap();
        s.busy = false;
        match res {
            Ok(resp) => match resp.into_json::<UpdateManifest>() {
                Ok(manifest) => {
                    if compare_versions(&manifest.version, APP_VERSION) > 0 {
                        s.available_version = Some(manifest.version.clone());
                        s.status_text = format!("Доступно обновление v{}", manifest.version);
                    } else {
                        s.available_version = None;
                        s.status_text = format!("Актуальная версия v{}", APP_VERSION);
                    }
                }
                Err(e) => {
                    s.is_error = true;
                    s.status_text = format!("Ошибка разбора манифеста: {}", e);
                }
            },
            Err(e) => {
                s.is_error = true;
                s.status_text = format!("Ошибка проверки обновлений: {}", e);
            }
        }
    });
}

pub fn download_and_stage_update_async(
    state: Arc<Mutex<UpdateUiState>>,
    cancel: Arc<AtomicBool>,
    install_dir: PathBuf,
) {
    cancel.store(false, Ordering::SeqCst);
    std::thread::spawn(move || {
        {
            let mut s = state.lock().unwrap();
            if s.busy {
                return;
            }
            s.busy = true;
            s.is_error = false;
            s.percent = 0.0;
            s.stage = "Манифест".into();
            s.status_text = "Загрузка манифеста обновлений (HTTPS)...".into();
        }

        let ts = chrono::Utc::now().timestamp();
        let url = format!(
            "https://github.com/{}/releases/download/VIsion/update-manifest.json?t={}",
            DEFAULT_UPDATE_REPO, ts
        );
        let manifest = match ureq::get(&url)
            .set("User-Agent", &format!("VISION-Launcher/{}", APP_VERSION))
            .set("Cache-Control", "no-cache")
            .call()
            .map_err(|e| e.to_string())
            .and_then(|r| r.into_json::<UpdateManifest>().map_err(|e| e.to_string()))
        {
            Ok(m) => m,
            Err(e) => {
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.is_error = true;
                s.status_text = format!("Ошибка загрузки манифеста: {}", e);
                return;
            }
        };

        let stage_dir = install_dir.join(format!(".update-stage-{}", ts));
        if let Err(e) = fs::create_dir_all(&stage_dir) {
            let mut s = state.lock().unwrap();
            s.busy = false;
            s.is_error = true;
            s.status_text = format!("Не удалось создать staging-папку: {}", e);
            return;
        }

        let total = manifest.files.len().max(1);
        for (idx, file) in manifest.files.iter().enumerate() {
            if cancel.load(Ordering::SeqCst) {
                let _ = fs::remove_dir_all(&stage_dir);
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.status_text = format!("Обновление отменено. Сохранена v{}", APP_VERSION);
                return;
            }
            if !is_authorized_https_url(&file.url) {
                let _ = fs::remove_dir_all(&stage_dir);
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.is_error = true;
                s.status_text = format!("Отклонён неавторизованный источник: {}", file.path);
                return;
            }

            {
                let mut s = state.lock().unwrap();
                s.percent = (idx as f32) * 100.0 / (total as f32);
                s.stage = "Загрузка".into();
                s.status_text = format!(
                    "Обновление v{} ({}/{} {})",
                    manifest.version,
                    idx + 1,
                    total,
                    file.path
                );
            }

            // Skip unchanged local files
            let existing = install_dir.join(&file.path);
            if existing.exists() {
                if let Ok(h) = sha256_file(&existing) {
                    if h.eq_ignore_ascii_case(&file.sha256) {
                        continue;
                    }
                }
            }

            let resp = match ureq::get(&file.url)
                .set("User-Agent", &format!("VISION-Launcher/{}", APP_VERSION))
                .call()
            {
                Ok(r) => r,
                Err(e) => {
                    let _ = fs::remove_dir_all(&stage_dir);
                    let mut s = state.lock().unwrap();
                    s.busy = false;
                    s.is_error = true;
                    s.status_text = format!("Ошибка скачивания {} (откат): {}", file.path, e);
                    return;
                }
            };

            let mut bytes = Vec::new();
            if let Err(e) = resp.into_reader().read_to_end(&mut bytes) {
                let _ = fs::remove_dir_all(&stage_dir);
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.is_error = true;
                s.status_text = format!("Ошибка чтения {} (откат): {}", file.path, e);
                return;
            }

            let actual = sha256_bytes(&bytes);
            if !actual.eq_ignore_ascii_case(&file.sha256) {
                let _ = fs::remove_dir_all(&stage_dir);
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.is_error = true;
                s.status_text = format!("SHA-256 не совпал для {} (откат)", file.path);
                return;
            }

            let staged_file = stage_dir.join(&file.path);
            if let Some(p) = staged_file.parent() {
                let _ = fs::create_dir_all(p);
            }
            if let Err(e) = fs::write(&staged_file, &bytes) {
                let _ = fs::remove_dir_all(&stage_dir);
                let mut s = state.lock().unwrap();
                s.busy = false;
                s.is_error = true;
                s.status_text = format!("Ошибка записи {} (откат): {}", file.path, e);
                return;
            }
        }

        let mut s = state.lock().unwrap();
        s.busy = false;
        s.percent = 100.0;
        s.available_version = None;
        s.status_text = format!(
            "Обновление v{} проверено (SHA-256 OK) и готово к применению",
            manifest.version
        );
    });
}
