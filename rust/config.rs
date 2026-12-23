use serde::{Deserialize, Serialize};
use std::fs;
use std::path::{Path, PathBuf};

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct GlassPrefs {
    pub size: f32,
    pub bend: f32,
    pub blur: f32,
    pub shine: f32,
    pub brightness: f32,
    pub saturation: f32,
    pub reflections: bool,
    pub frost: bool,
    pub animations: bool,
    pub pulse: bool,
}

impl Default for GlassPrefs {
    fn default() -> Self {
        Self {
            size: 100.0,
            bend: 72.0,
            blur: 0.0,
            shine: 80.0,
            brightness: 100.0,
            saturation: 100.0,
            reflections: true,
            frost: false,
            animations: true,
            pulse: false,
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct GraphicsSettings {
    pub console_profile: String,
    pub resolution: String,
    pub upscaler: String,
    pub upscaler_mode: String,
    pub upscaler_sharpening: f32,
    pub traffic_density: i32,
    pub crowd_density: i32,
    pub draw_scale: i32,
    pub fps_limit: i32,
    pub ray_tracing: String,
    pub frame_gen: String,
    pub reflex: String,
    pub vsync: bool,
    pub ultrawide: bool,
    pub hdr10: bool,
}

impl Default for GraphicsSettings {
    fn default() -> Self {
        Self {
            console_profile: "series-s".into(),
            resolution: "default".into(),
            upscaler: "dlss".into(),
            upscaler_mode: "balanced".into(),
            upscaler_sharpening: 0.75,
            traffic_density: 65,
            crowd_density: 75,
            draw_scale: 70,
            fps_limit: 120,
            ray_tracing: "hardware".into(),
            frame_gen: "4x".into(),
            reflex: "boost".into(),
            vsync: false,
            ultrawide: false,
            hdr10: false,
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct FavoriteServer {
    pub name: String,
    pub host: String,
    pub port: u16,
    pub last_ping_ms: i32,
}

impl Default for FavoriteServer {
    fn default() -> Self {
        Self {
            name: String::new(),
            host: String::new(),
            port: 7777,
            last_ping_ms: -1,
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct LauncherConfig {
    pub language: String,
    pub theme_name: String,
    pub vodka_dir: String,
    pub game_dir: String,
    pub update_url: String,
    pub social_hub_host: String,
    pub saved_username: String,
    pub saved_password: String,
    pub display_name: String,
    pub status_text: String,
    pub public_profile: bool,
    pub upload_consent_given: bool,

    pub last_join_host: String,
    pub last_join_port: u16,
    pub last_session_name: String,
    pub last_session_host: String,
    pub last_session_port: u16,
    pub last_session_utc: String,
    pub last_session_players: Vec<String>,

    pub host_name: String,
    pub host_motd: String,
    pub host_bind: String,
    pub host_port: u16,
    pub host_max_players: i32,
    pub host_pvp: String,
    pub host_password: String,

    pub show_ping_hud: bool,
    pub world_sync: bool,
    pub enable_ultrawide: bool,
    pub enable_mfg_unlocker: bool,
    pub streamer_mode: bool,
    pub low_effects_mode: bool,
    pub enable_new_year_decor: bool,
    pub enable_new_year_snow: bool,
    pub enable_new_year_garland: bool,
    pub enable_new_year_hats: bool,
    pub snow_mode: String,
    pub enable_game_boost: bool,
    pub enable_discord_rpc: bool,
    pub close_to_tray: bool,
    pub show_intro: bool,

    pub graphics: GraphicsSettings,
    pub glass: GlassPrefs,
    pub favorites: Vec<FavoriteServer>,
}

impl Default for LauncherConfig {
    fn default() -> Self {
        Self {
            language: "ru".into(),
            theme_name: "newyear".into(),
            vodka_dir: String::new(),
            game_dir: String::new(),
            update_url: "strogoplugg/VIsion".into(),
            social_hub_host: "127.0.0.1".into(),
            saved_username: String::new(),
            saved_password: String::new(),
            display_name: "Player".into(),
            status_text: String::new(),
            public_profile: false,
            upload_consent_given: false,

            last_join_host: "127.0.0.1".into(),
            last_join_port: 7777,
            last_session_name: String::new(),
            last_session_host: String::new(),
            last_session_port: 7777,
            last_session_utc: String::new(),
            last_session_players: Vec::new(),

            host_name: "VISION Co-op Server".into(),
            host_motd: "Welcome to Vice City!".into(),
            host_bind: "0.0.0.0".into(),
            host_port: 7777,
            host_max_players: 4,
            host_pvp: "off".into(),
            host_password: String::new(),

            show_ping_hud: true,
            world_sync: true,
            enable_ultrawide: false,
            enable_mfg_unlocker: false,
            streamer_mode: false,
            low_effects_mode: false,
            enable_new_year_decor: true,
            enable_new_year_snow: true,
            enable_new_year_garland: true,
            enable_new_year_hats: true,
            snow_mode: "normal".into(),
            enable_game_boost: true,
            enable_discord_rpc: false,
            close_to_tray: false,
            show_intro: true,

            graphics: GraphicsSettings::default(),
            glass: GlassPrefs::default(),
            favorites: Vec::new(),
        }
    }
}

pub struct LoadResult {
    pub config: LauncherConfig,
    pub corrupted_primary: bool,
    pub backup_available: bool,
    pub error_message: Option<String>,
}

/// P0 AtomicConfigStore: atomic temp-file write + JSON verification + .bak backup + skip-unchanged.
pub struct AtomicConfigStore {
    pub path: PathBuf,
    pub backup_path: PathBuf,
    last_written_json: Option<String>,
}

impl AtomicConfigStore {
    pub fn new(path: PathBuf) -> Self {
        let mut bak = path.clone();
        let name = path
            .file_name()
            .and_then(|s| s.to_str())
            .unwrap_or("launcher-config.json");
        bak.set_file_name(format!("{}.bak", name));
        Self {
            path,
            backup_path: bak,
            last_written_json: None,
        }
    }

    pub fn default_data_dir() -> PathBuf {
        if let Ok(custom) = std::env::var("VISION_DATA_DIR") {
            if !custom.trim().is_empty() {
                return PathBuf::from(custom);
            }
        }
        let appdata = std::env::var("APPDATA").unwrap_or_else(|_| ".".into());
        PathBuf::from(appdata).join("ReVIved-Radmin")
    }

    pub fn load(&mut self) -> LoadResult {
        let backup_ok = self.is_valid_json(&self.backup_path);
        if !self.path.exists() {
            return LoadResult {
                config: LauncherConfig::default(),
                corrupted_primary: false,
                backup_available: backup_ok,
                error_message: None,
            };
        }
        match fs::read_to_string(&self.path) {
            Ok(raw) => match serde_json::from_str::<LauncherConfig>(&raw) {
                Ok(cfg) => {
                    self.last_written_json = Some(raw);
                    LoadResult {
                        config: cfg,
                        corrupted_primary: false,
                        backup_available: backup_ok,
                        error_message: None,
                    }
                }
                Err(e) => LoadResult {
                    config: LauncherConfig::default(),
                    corrupted_primary: true,
                    backup_available: backup_ok,
                    error_message: Some(format!("JSON повреждён: {}", e)),
                },
            },
            Err(e) => LoadResult {
                config: LauncherConfig::default(),
                corrupted_primary: true,
                backup_available: backup_ok,
                error_message: Some(format!("Ошибка чтения: {}", e)),
            },
        }
    }

    pub fn is_valid_json(&self, p: &Path) -> bool {
        if !p.exists() {
            return false;
        }
        fs::read_to_string(p)
            .ok()
            .and_then(|raw| serde_json::from_str::<LauncherConfig>(&raw).ok())
            .is_some()
    }

    pub fn restore_from_backup(&mut self) -> Result<LauncherConfig, String> {
        let raw = fs::read_to_string(&self.backup_path)
            .map_err(|e| format!("Не удалось прочитать резервную копию: {}", e))?;
        let cfg: LauncherConfig = serde_json::from_str(&raw)
            .map_err(|e| format!("Резервная копия повреждена: {}", e))?;
        self.save(&cfg)?;
        Ok(cfg)
    }

    /// Writes atomically via `.tmp`, verifies JSON parse round-trip, rotates valid primary to `.bak`,
    /// and skips disk I/O completely if serialized JSON is identical to the last saved payload.
    pub fn save(&mut self, cfg: &LauncherConfig) -> Result<bool, String> {
        let json = serde_json::to_string_pretty(cfg)
            .map_err(|e| format!("Ошибка сериализации настроек: {}", e))?;

        if self.last_written_json.as_deref() == Some(json.as_str()) {
            return Ok(false);
        }

        // Verify round-trip parse before touching disk
        serde_json::from_str::<LauncherConfig>(&json)
            .map_err(|e| format!("Проверка JSON не пройдена: {}", e))?;

        if let Some(parent) = self.path.parent() {
            fs::create_dir_all(parent)
                .map_err(|e| format!("Не удалось создать папку конфигурации: {}", e))?;
        }

        let tmp = self.path.with_extension("json.tmp");
        fs::write(&tmp, json.as_bytes())
            .map_err(|e| format!("Ошибка записи временного файла: {}", e))?;

        // Verify tmp on disk
        if !self.is_valid_json(&tmp) {
            let _ = fs::remove_file(&tmp);
            return Err("Временный файл конфигурации не прошёл проверку".into());
        }

        // Backup last known-good primary
        if self.is_valid_json(&self.path) {
            let _ = fs::copy(&self.path, &self.backup_path);
        }

        // Atomic replace
        if self.path.exists() {
            let _ = fs::remove_file(&self.path);
        }
        fs::rename(&tmp, &self.path)
            .map_err(|e| format!("Ошибка замены файла конфигурации: {}", e))?;

        self.last_written_json = Some(json);
        Ok(true)
    }
}
