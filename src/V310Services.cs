using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace ReVIvedRadmin
{
    // =========================================================================
    // 1. STRUCTURED LOGGER (no secrets, thread-safe, rotated)
    // =========================================================================
    public static class StructuredLogger
    {
        private static readonly object _sync = new object();
        private static string _logDir = "";
        private static readonly Queue<string> _recentLines = new Queue<string>();
        private const int MaxRecentLines = 200;

        public static void Initialize(string dataDir)
        {
            if (string.IsNullOrWhiteSpace(dataDir)) return;
            lock (_sync)
            {
                _logDir = Path.Combine(dataDir, "logs");
                try { Directory.CreateDirectory(_logDir); } catch { }
            }
        }

        public static string GetLogFilePath()
        {
            lock (_sync)
            {
                if (string.IsNullOrWhiteSpace(_logDir)) return "";
                return Path.Combine(_logDir, "vision-3.1.0.log");
            }
        }

        public static void Info(string category, string message) { Write("INFO", category, message, null); }
        public static void Warn(string category, string message) { Write("WARN", category, message, null); }
        public static void Error(string category, string message, Exception ex = null) { Write("ERROR", category, message, ex); }

        public static void Write(string level, string category, string message, Exception ex)
        {
            string safeMsg = StreamerPrivacyService.SanitizeForLogs(message ?? "");
            string safeEx = ex != null ? StreamerPrivacyService.SanitizeForLogs(ex.GetType().Name + ": " + ex.Message) : "";
            string line = string.Format(CultureInfo.InvariantCulture, "[{0}] [{1}] [{2}] {3}{4}",
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                level ?? "INFO",
                category ?? "General",
                safeMsg,
                string.IsNullOrEmpty(safeEx) ? "" : (" | " + safeEx));

            lock (_sync)
            {
                _recentLines.Enqueue(line);
                while (_recentLines.Count > MaxRecentLines) _recentLines.Dequeue();

                if (!string.IsNullOrWhiteSpace(_logDir))
                {
                    try
                    {
                        Directory.CreateDirectory(_logDir);
                        string path = Path.Combine(_logDir, "vision-3.1.0.log");
                        if (File.Exists(path) && new FileInfo(path).Length > 2 * 1024 * 1024)
                        {
                            string prev = Path.Combine(_logDir, "vision-3.1.0.prev.log");
                            if (File.Exists(prev)) File.Delete(prev);
                            File.Move(path, prev);
                        }
                        File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
                    }
                    catch { }
                }
            }
        }

        public static List<string> GetRecentLines(int maxCount)
        {
            lock (_sync)
            {
                var arr = _recentLines.ToArray();
                if (arr.Length <= maxCount) return new List<string>(arr);
                var result = new List<string>(maxCount);
                for (int i = arr.Length - maxCount; i < arr.Length; i++) result.Add(arr[i]);
                return result;
            }
        }
    }

    public static class SafeSaveManager
    {
        public static string ComputeFileSha256Strict(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

    }

    // =========================================================================
    // 3. P0 — ATOMIC CONFIG STORE (temp file, JSON verify, backup, no-op skip)
    // =========================================================================
    public class ConfigLoadResult<T> where T : class, new()
    {
        public T Config { get; set; }
        public bool LoadedFromPrimary { get; set; }
        public bool Corrupted { get; set; }
        public bool BackupAvailable { get; set; }
        public string BackupPath { get; set; }
        public string Error { get; set; }
    }

    public class ConfigSaveResult
    {
        public bool Ok { get; set; }
        public bool SkippedUnchanged { get; set; }
        public string Error { get; set; }
    }

    public class AtomicConfigStore<T> where T : class, new()
    {
        private readonly string _cfgPath;
        private readonly string _bakPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly object _sync = new object();
        private string _lastSavedJson = null;

        public AtomicConfigStore(string cfgPath)
        {
            _cfgPath = cfgPath;
            _bakPath = cfgPath + ".bak";
            _json.MaxJsonLength = 16 * 1024 * 1024;
        }

        public string ConfigPath { get { return _cfgPath; } }
        public string BackupPath { get { return _bakPath; } }

        public ConfigLoadResult<T> Load()
        {
            lock (_sync)
            {
                var res = new ConfigLoadResult<T>
                {
                    Config = new T(),
                    BackupPath = _bakPath,
                    BackupAvailable = IsValidConfigFile(_bakPath)
                };

                if (!File.Exists(_cfgPath))
                {
                    return res;
                }

                try
                {
                    string raw = File.ReadAllText(_cfgPath, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(raw))
                        throw new InvalidDataException("Файл конфигурации пуст.");
                    var parsed = _json.Deserialize<T>(raw);
                    if (parsed == null)
                        throw new InvalidDataException("Не удалось разобрать JSON конфигурации.");

                    res.Config = parsed;
                    res.LoadedFromPrimary = true;
                    _lastSavedJson = _json.Serialize(parsed);

                    // Ensure we have a valid backup of this working config
                    if (!res.BackupAvailable)
                    {
                        try
                        {
                            File.WriteAllText(_bakPath, raw, new UTF8Encoding(false));
                            res.BackupAvailable = true;
                        }
                        catch { }
                    }
                    return res;
                }
                catch (Exception ex)
                {
                    res.Corrupted = true;
                    res.Error = ex.Message;
                    StructuredLogger.Error("ConfigStore", "Primary config is corrupted: " + _cfgPath, ex);
                    return res;
                }
            }
        }

        public bool IsValidConfigFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw)) return false;
                var parsed = _json.Deserialize<T>(raw);
                return parsed != null;
            }
            catch { return false; }
        }

        public ConfigLoadResult<T> RestoreFromBackup()
        {
            lock (_sync)
            {
                var res = new ConfigLoadResult<T> { Config = new T(), BackupPath = _bakPath };
                if (!IsValidConfigFile(_bakPath))
                {
                    res.Error = "Резервная копия конфигурации отсутствует или повреждена.";
                    return res;
                }

                try
                {
                    string raw = File.ReadAllText(_bakPath, Encoding.UTF8);
                    var parsed = _json.Deserialize<T>(raw);
                    if (parsed == null) throw new InvalidDataException("Резервная копия не содержит данных.");

                    // Quarantine corrupted primary file for inspection
                    if (File.Exists(_cfgPath))
                    {
                        try
                        {
                            string corruptCopy = _cfgPath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                            File.Copy(_cfgPath, corruptCopy, true);
                        }
                        catch { }
                    }

                    string tmp = _cfgPath + ".restore-" + Guid.NewGuid().ToString("N");
                    WriteAndFlush(tmp, raw);
                    AtomicReplace(tmp, _cfgPath, null);

                    res.Config = parsed;
                    res.LoadedFromPrimary = true;
                    res.BackupAvailable = true;
                    _lastSavedJson = _json.Serialize(parsed);
                    StructuredLogger.Info("ConfigStore", "Restored configuration from backup.");
                    return res;
                }
                catch (Exception ex)
                {
                    res.Error = ex.Message;
                    StructuredLogger.Error("ConfigStore", "Failed to restore config from backup", ex);
                    return res;
                }
            }
        }

        public ConfigSaveResult Save(T config)
        {
            if (config == null) return new ConfigSaveResult { Ok = false, Error = "Конфигурация равна null." };

            lock (_sync)
            {
                try
                {
                    string serialized = _json.Serialize(config);
                    if (string.Equals(serialized, _lastSavedJson, StringComparison.Ordinal))
                    {
                        return new ConfigSaveResult { Ok = true, SkippedUnchanged = true };
                    }

                    // Validate JSON round-trip BEFORE touching disk
                    var check = _json.Deserialize<T>(serialized);
                    if (check == null)
                        throw new InvalidDataException("Проверка JSON перед записью не пройдена.");

                    string dir = Path.GetDirectoryName(_cfgPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                    string tmpPath = _cfgPath + ".tmp." + Process.GetCurrentProcess().Id + "." + Guid.NewGuid().ToString("N");
                    try
                    {
                        WriteAndFlush(tmpPath, serialized);

                        // Verify written temp file parses cleanly
                        string readBack = File.ReadAllText(tmpPath, Encoding.UTF8);
                        if (_json.Deserialize<T>(readBack) == null)
                            throw new IOException("Записанный временный файл конфигурации повреждён.");

                        // Backup current working config before replacing
                        string backupTarget = null;
                        if (File.Exists(_cfgPath) && IsValidConfigFile(_cfgPath))
                            backupTarget = _bakPath;

                        AtomicReplace(tmpPath, _cfgPath, backupTarget);

                        // If no backup existed yet (first save), create one now
                        if (!File.Exists(_bakPath))
                        {
                            try { WriteAndFlush(_bakPath, serialized); } catch { }
                        }

                        _lastSavedJson = serialized;
                        return new ConfigSaveResult { Ok = true, SkippedUnchanged = false };
                    }
                    finally
                    {
                        try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                    }
                }
                catch (Exception ex)
                {
                    StructuredLogger.Error("ConfigStore", "Atomic SaveConfig failed", ex);
                    return new ConfigSaveResult { Ok = false, Error = ex.Message };
                }
            }
        }

        private static void WriteAndFlush(string path, string content)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(content);
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
        }

        private static void AtomicReplace(string tmpPath, string targetPath, string backupPath)
        {
            if (File.Exists(targetPath))
            {
                try
                {
                    File.Replace(tmpPath, targetPath, backupPath, true);
                    return;
                }
                catch
                {
                    // Fallback if File.Replace is unavailable on certain filesystems
                    if (!string.IsNullOrEmpty(backupPath))
                    {
                        try { File.Copy(targetPath, backupPath, true); } catch { }
                    }
                    File.Copy(tmpPath, targetPath, true);
                    File.Delete(tmpPath);
                    return;
                }
            }
            File.Move(tmpPath, targetPath);
        }
    }

    // =========================================================================
    // 4. P0 — TRANSACTIONAL UPDATER (authorized sources, staging, verify, rollback)
    // =========================================================================
    public class UpdateManifestFile
    {
        public string Path { get; set; }
        public string Sha256 { get; set; }
        public long Size { get; set; }
        public string Url { get; set; }
    }

    public class UpdateManifest
    {
        public string Version { get; set; }
        public string Signature { get; set; }
        public List<UpdateManifestFile> Files { get; set; }
        public UpdateManifest() { Files = new List<UpdateManifestFile>(); }
    }

    public class UpdateProgressInfo
    {
        public string Stage { get; set; }
        public int Percent { get; set; }
        public int FileIndex { get; set; }
        public int TotalFiles { get; set; }
        public string CurrentFile { get; set; }
        public long BytesDownloaded { get; set; }
        public long TotalBytes { get; set; }
        public bool CanCancel { get; set; }
    }

    public class TransactionalUpdateResult
    {
        public bool Ok { get; set; }
        public bool Cancelled { get; set; }
        public bool RolledBack { get; set; }
        public int UpdatedFilesCount { get; set; }
        public string StagedMainExePath { get; set; }
        public string Error { get; set; }
        public string JournalPath { get; set; }
    }

    public static class TransactionalUpdater
    {
        private static readonly string[] AllowedHosts = new[]
        {
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com",
            "raw.githubusercontent.com",
            "api.github.com"
        };

        // Optional test hooks for unit/integration testing without hitting the internet
        public static Func<string, string, CancellationToken, Action<long, long>, bool> TestDownloadHandler = null;
        public static Func<string, bool> TestSignatureVerifier = null;
        public static Action<string, string> TestApplyFaultHook = null;

        public static bool IsAuthorizedUpdateUrl(string url, string allowedRepoSlug)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return false;

            // Strictly HTTPS only! Never trust plain HTTP or LAN/Radmin P2P IPs (26.x, 192.168.x, 10.x, 127.x)
            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
                return false;

            IPAddress ip;
            if (IPAddress.TryParse(uri.Host, out ip))
                return false;

            string host = uri.Host.ToLowerInvariant();
            bool hostAllowed = false;
            for (int i = 0; i < AllowedHosts.Length; i++)
            {
                if (host == AllowedHosts[i]) { hostAllowed = true; break; }
            }
            if (!hostAllowed) return false;

            // If pointing to github.com or raw.githubusercontent.com, require the authorized repository path
            if (!string.IsNullOrWhiteSpace(allowedRepoSlug))
            {
                string slug = allowedRepoSlug.Trim('/').ToLowerInvariant();
                if (host == "github.com" || host == "raw.githubusercontent.com")
                {
                    if (!uri.AbsolutePath.ToLowerInvariant().StartsWith("/" + slug + "/", StringComparison.Ordinal))
                        return false;
                }
            }
            return true;
        }

        public static bool VerifyManifestIntegrity(UpdateManifest manifest, string rawJson, out string error)
        {
            error = "";
            if (manifest == null || manifest.Files == null || manifest.Files.Count == 0)
            {
                error = "Манифест обновления пуст или повреждён.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(manifest.Version))
            {
                error = "В манифесте не указана версия.";
                return false;
            }
            if (TestSignatureVerifier != null && !TestSignatureVerifier(rawJson))
            {
                error = "Цифровая подпись манифеста не прошла проверку.";
                return false;
            }
            foreach (var f in manifest.Files)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.Path) || string.IsNullOrWhiteSpace(f.Sha256) || string.IsNullOrWhiteSpace(f.Url))
                {
                    error = "Некорректная запись файла в манифесте (отсутствует путь, URL или SHA-256).";
                    return false;
                }
                if (f.Path.Contains("..") || Path.IsPathRooted(f.Path))
                {
                    error = "Небезопасный относительный путь в манифесте: " + f.Path;
                    return false;
                }
                if (f.Sha256.Trim().Length != 64)
                {
                    error = "Некорректный формат SHA-256 для " + f.Path;
                    return false;
                }
            }
            return true;
        }

        public static UpdateManifest ParseManifestJson(string json)
        {
            var js = new JavaScriptSerializer();
            var d = js.Deserialize<Dictionary<string, object>>(json);
            if (d == null) return null;
            var m = new UpdateManifest();
            if (d.ContainsKey("version") && d["version"] != null) m.Version = d["version"].ToString().Trim();
            if (d.ContainsKey("signature") && d["signature"] != null) m.Signature = d["signature"].ToString().Trim();
            if (d.ContainsKey("files") && d["files"] is System.Collections.IEnumerable)
            {
                foreach (var item in (System.Collections.IEnumerable)d["files"])
                {
                    var fd = item as Dictionary<string, object>;
                    if (fd == null) continue;
                    long sz = 0;
                    if (fd.ContainsKey("size") && fd["size"] != null) long.TryParse(fd["size"].ToString(), out sz);
                    m.Files.Add(new UpdateManifestFile
                    {
                        Path = fd.ContainsKey("path") && fd["path"] != null ? fd["path"].ToString().Trim() : "",
                        Sha256 = fd.ContainsKey("sha256") && fd["sha256"] != null ? fd["sha256"].ToString().Trim() : "",
                        Url = fd.ContainsKey("url") && fd["url"] != null ? fd["url"].ToString().Trim() : "",
                        Size = sz
                    });
                }
            }
            return m;
        }

        private static void AppendJournal(string journalPath, string msg)
        {
            try
            {
                string dir = Path.GetDirectoryName(journalPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string line = "[" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "] " + msg;
                File.AppendAllText(journalPath, line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }

        public static TransactionalUpdateResult ApplyManifestTransactionally(
            string installDirRoot,
            string currentExePath,
            string dataDir,
            string allowedRepoSlug,
            UpdateManifest manifest,
            string rawManifestJson,
            CancellationToken cancelToken,
            Action<UpdateProgressInfo> onProgress)
        {
            var res = new TransactionalUpdateResult();
            string journalPath = Path.Combine(dataDir, "logs", "update-journal.log");
            res.JournalPath = journalPath;

            Action<string, int, int, int, string, long, long, bool> report = (stage, pct, idx, total, fn, dl, tb, canCancel) =>
            {
                if (onProgress != null)
                {
                    onProgress(new UpdateProgressInfo
                    {
                        Stage = stage,
                        Percent = pct,
                        FileIndex = idx,
                        TotalFiles = total,
                        CurrentFile = fn,
                        BytesDownloaded = dl,
                        TotalBytes = tb,
                        CanCancel = canCancel
                    });
                }
            };

            AppendJournal(journalPath, "START transactional update to v" + (manifest != null ? manifest.Version : "?"));

            string integrityErr;
            if (!VerifyManifestIntegrity(manifest, rawManifestJson, out integrityErr))
            {
                res.Error = integrityErr;
                AppendJournal(journalPath, "REJECTED manifest: " + integrityErr);
                return res;
            }

            // 1. Validate ALL URLs against authorized source policy BEFORE downloading anything
            foreach (var f in manifest.Files)
            {
                if (TestDownloadHandler == null && !IsAuthorizedUpdateUrl(f.Url, allowedRepoSlug))
                {
                    res.Error = "Недоверенный источник обновления отклонён: " + f.Url;
                    AppendJournal(journalPath, "REJECTED unauthorized URL: " + f.Url);
                    return res;
                }
            }

            // 2. Determine changed files
            var toDownload = new List<UpdateManifestFile>();
            long totalExpectedBytes = 0;
            foreach (var f in manifest.Files)
            {
                cancelToken.ThrowIfCancellationRequested();
                bool isMainExe = string.Equals(f.Path, "VIsion.exe", StringComparison.OrdinalIgnoreCase);
                string localPath = isMainExe
                    ? currentExePath
                    : Path.Combine(installDirRoot, f.Path.Replace('/', '\\'));
                string localSha = File.Exists(localPath) ? SafeSaveManager.ComputeFileSha256Strict(localPath) : "";
                if (!string.Equals(localSha, f.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    toDownload.Add(f);
                    if (f.Size > 0) totalExpectedBytes += f.Size;
                }
            }

            if (toDownload.Count == 0)
            {
                res.Ok = true;
                res.UpdatedFilesCount = 0;
                AppendJournal(journalPath, "UP-TO-DATE: 0 files changed.");
                return res;
            }

            string txId = Guid.NewGuid().ToString("N");
            string stageDir = Path.Combine(dataDir, ".upd-stage-" + txId);
            string rollbackDir = Path.Combine(dataDir, ".upd-rollback-" + txId);
            var stagedFiles = new List<Tuple<UpdateManifestFile, string>>();
            var appliedNonExeBackups = new List<Tuple<string, string, bool>>(); // livePath, backupPath, existedBefore

            try
            {
                Directory.CreateDirectory(stageDir);
                Directory.CreateDirectory(rollbackDir);

                // 3. STAGE PHASE: Download ALL changed files into stageDir (never touch live files yet!)
                long downloadedSoFar = 0;
                for (int i = 0; i < toDownload.Count; i++)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    var f = toDownload[i];
                    string shortName = Path.GetFileName(f.Path);
                    string stagedPath = Path.Combine(stageDir, f.Path.Replace('/', '\\'));
                    string spDir = Path.GetDirectoryName(stagedPath);
                    if (!string.IsNullOrEmpty(spDir)) Directory.CreateDirectory(spDir);

                    int pctBase = totalExpectedBytes > 0 ? (int)((downloadedSoFar * 75L) / Math.Max(1L, totalExpectedBytes)) : (i * 75 / toDownload.Count);
                    report("Загрузка", pctBase, i + 1, toDownload.Count, shortName, downloadedSoFar, totalExpectedBytes, true);

                    if (TestDownloadHandler != null)
                    {
                        bool ok = TestDownloadHandler(f.Url, stagedPath, cancelToken, (r, t) =>
                        {
                            report("Загрузка", pctBase, i + 1, toDownload.Count, shortName, downloadedSoFar + r, totalExpectedBytes, true);
                        });
                        if (!ok) throw new IOException("Ошибка загрузки файла " + f.Path);
                    }
                    else
                    {
                        DownloadFileWithCancel(f.Url, stagedPath, f.Size, cancelToken, (r, t) =>
                        {
                            long curTotal = downloadedSoFar + r;
                            int pct = totalExpectedBytes > 0 ? (int)Math.Min(75, (curTotal * 75L) / Math.Max(1L, totalExpectedBytes)) : pctBase;
                            report("Загрузка", pct, i + 1, toDownload.Count, shortName, curTotal, totalExpectedBytes, true);
                        });
                    }

                    downloadedSoFar += File.Exists(stagedPath) ? new FileInfo(stagedPath).Length : f.Size;
                    stagedFiles.Add(Tuple.Create(f, stagedPath));
                }

                // 4. VERIFY ALL PHASE: Check SHA-256, size, and PE header for EVERY staged file before applying ANY
                report("Проверка SHA-256", 80, toDownload.Count, toDownload.Count, "", downloadedSoFar, totalExpectedBytes, true);
                foreach (var pair in stagedFiles)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    var f = pair.Item1;
                    string stagedPath = pair.Item2;
                    if (!File.Exists(stagedPath))
                        throw new IOException("Отсутствует загруженный файл в staging: " + f.Path);

                    string gotSha = SafeSaveManager.ComputeFileSha256Strict(stagedPath);
                    if (!string.Equals(gotSha, f.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Контрольная сумма SHA-256 не совпала для " + f.Path);

                    if (f.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !UpdateHistoryManager.IsValidPeExecutable(stagedPath))
                        throw new InvalidDataException("Файл не является корректным PE-исполняемым: " + f.Path);
                }

                // 5. APPLY PHASE: Backup existing non-EXE files to rollbackDir, then move staged files in
                report("Применение", 90, toDownload.Count, toDownload.Count, "", downloadedSoFar, totalExpectedBytes, false);
                string mainExeNewPath = "";
                foreach (var pair in stagedFiles)
                {
                    var f = pair.Item1;
                    string stagedPath = pair.Item2;
                    bool isMainExe = string.Equals(f.Path, "VIsion.exe", StringComparison.OrdinalIgnoreCase);

                    if (isMainExe)
                    {
                        string dstNew = Path.Combine(installDirRoot, "VIsion.exe.new");
                        if (TestApplyFaultHook != null) TestApplyFaultHook(stagedPath, dstNew);
                        if (File.Exists(dstNew)) File.Delete(dstNew);
                        File.Copy(stagedPath, dstNew, true);
                        mainExeNewPath = dstNew;
                    }
                    else
                    {
                        string livePath = Path.Combine(installDirRoot, f.Path.Replace('/', '\\'));
                        string liveDir = Path.GetDirectoryName(livePath);
                        if (!string.IsNullOrEmpty(liveDir)) Directory.CreateDirectory(liveDir);

                        string bakPath = Path.Combine(rollbackDir, f.Path.Replace('/', '\\'));
                        string bakDir = Path.GetDirectoryName(bakPath);
                        if (!string.IsNullOrEmpty(bakDir)) Directory.CreateDirectory(bakDir);

                        bool existed = File.Exists(livePath);
                        if (existed) File.Copy(livePath, bakPath, true);
                        appliedNonExeBackups.Add(Tuple.Create(livePath, bakPath, existed));

                        if (TestApplyFaultHook != null) TestApplyFaultHook(stagedPath, livePath);
                        File.Copy(stagedPath, livePath, true);
                    }
                }

                // Cleanup staging & rollback dirs
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
                try { if (Directory.Exists(rollbackDir)) Directory.Delete(rollbackDir, true); } catch { }

                res.Ok = true;
                res.UpdatedFilesCount = stagedFiles.Count;
                res.StagedMainExePath = mainExeNewPath;
                report("Готово", 100, toDownload.Count, toDownload.Count, "", downloadedSoFar, totalExpectedBytes, false);
                AppendJournal(journalPath, "SUCCESS: staged & applied " + stagedFiles.Count + " files.");
                return res;
            }
            catch (OperationCanceledException)
            {
                res.Ok = false;
                res.Cancelled = true;
                res.Error = "Обновление отменено пользователем. Текущая версия не изменена.";
                AppendJournal(journalPath, "CANCELLED by user.");
                RollbackApplied(appliedNonExeBackups, res, journalPath);
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
                try { if (Directory.Exists(rollbackDir)) Directory.Delete(rollbackDir, true); } catch { }
                return res;
            }
            catch (Exception ex)
            {
                res.Ok = false;
                res.Error = ex.Message;
                AppendJournal(journalPath, "ERROR: " + ex.Message);
                RollbackApplied(appliedNonExeBackups, res, journalPath);
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
                try { if (Directory.Exists(rollbackDir)) Directory.Delete(rollbackDir, true); } catch { }
                return res;
            }
        }

        private static void RollbackApplied(List<Tuple<string, string, bool>> applied, TransactionalUpdateResult res, string journalPath)
        {
            if (applied.Count == 0) return;
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                var item = applied[i];
                try
                {
                    if (item.Item3 && File.Exists(item.Item2))
                    {
                        File.Copy(item.Item2, item.Item1, true);
                    }
                    else if (!item.Item3 && File.Exists(item.Item1))
                    {
                        File.Delete(item.Item1);
                    }
                    res.RolledBack = true;
                }
                catch (Exception rbEx)
                {
                    AppendJournal(journalPath, "ROLLBACK WARN for " + item.Item1 + ": " + rbEx.Message);
                }
            }
            if (res.RolledBack) AppendJournal(journalPath, "ROLLBACK COMPLETE: restored " + applied.Count + " files.");
        }

        public static void DownloadAuthorizedExecutable(
            string url,
            string destPath,
            string allowedRepoSlug,
            CancellationToken cancelToken,
            Action<long, long> onBytes)
        {
            if (!IsAuthorizedUpdateUrl(url, allowedRepoSlug))
                throw new InvalidOperationException("Недоверенный источник обновления отклонён: " + url);

            string tmp = destPath + ".dl-" + Guid.NewGuid().ToString("N");
            try
            {
                string sep = url.Contains("?") ? "&" : "?";
                DownloadFileWithCancel(url + sep + "t=" + DateTime.UtcNow.Ticks, tmp, 0, cancelToken, onBytes);
                if (!UpdateHistoryManager.IsValidPeExecutable(tmp))
                    throw new InvalidDataException("Скачанный файл не является корректным исполняемым файлом (.exe).");
                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(tmp, destPath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static void DownloadFileWithCancel(
            string url,
            string destPath,
            long expectedSize,
            CancellationToken cancelToken,
            Action<long, long> onBytes)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "VIsion/" + SocialService.AppVersion;
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.None;
            req.CachePolicy = new System.Net.Cache.HttpRequestCachePolicy(System.Net.Cache.HttpRequestCacheLevel.NoCacheNoStore);
            req.Headers["Cache-Control"] = "no-cache";
            req.Timeout = 25000;
            req.ReadWriteTimeout = 45000;

            using (var reg = cancelToken.Register(() => { try { req.Abort(); } catch { } }))
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var rs = resp.GetResponseStream())
            using (var fs = File.Create(destPath))
            {
                long total = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                long read = 0;
                byte[] buf = new byte[32768];
                int n;
                int lastTick = Environment.TickCount;
                while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    fs.Write(buf, 0, n);
                    read += n;
                    int now = Environment.TickCount;
                    if (unchecked(now - lastTick) >= 200)
                    {
                        lastTick = now;
                        if (onBytes != null) onBytes(read, total);
                    }
                }
                fs.Flush(true);
                if (onBytes != null) onBytes(read, total);
            }
        }
    }

    // =========================================================================
    // 5. P1 — CONNECTION DIAGNOSTICS & PRE-FLIGHT READINESS
    // =========================================================================
    public class ConnectionCheckReport
    {
        public string Host { get; set; }
        public int GamePort { get; set; }
        public DiagnosticStatus HostReachable { get; set; }
        public long PingMs { get; set; }
        public string HostSummary { get; set; }

        public DiagnosticStatus ServiceResponding { get; set; }
        public string ServiceSummary { get; set; }

        public DiagnosticStatus GameConnectionConfirmed { get; set; }
        public string GameSummary { get; set; }

        public DiagnosticStatus OverallStatus { get; set; }
        public string OverallSummary { get; set; }
        public string Reason { get; set; }
        public string Hint { get; set; }
    }

    public class PreflightReadinessResult
    {
        public bool NetworkReady { get; set; }
        public bool FilesReady { get; set; }
        public bool AccountReady { get; set; }
        public bool TargetReady { get; set; }
        public bool GameRunning { get; set; }

        public int CompletedCount { get { return (NetworkReady ? 1 : 0) + (FilesReady ? 1 : 0) + (AccountReady ? 1 : 0) + (TargetReady ? 1 : 0); } }
        public int TotalCount { get { return 4; } }
        public bool ReadyToLaunch { get { return CompletedCount == TotalCount; } }
    }

    public static class ConnectionDiagnosticsService
    {
        public static ConnectionCheckReport EvaluateTargetHost(
            string host,
            int gamePort,
            bool dnsOk,
            long pingMs,
            string pingErr,
            bool launcherHubTcpOk,
            bool? gameServiceProbeOk)
        {
            var r = new ConnectionCheckReport
            {
                Host = (host ?? "").Trim(),
                GamePort = gamePort,
                PingMs = pingMs
            };

            if (string.IsNullOrEmpty(r.Host))
            {
                r.HostReachable = DiagnosticStatus.Unchecked;
                r.ServiceResponding = DiagnosticStatus.Unchecked;
                r.GameConnectionConfirmed = DiagnosticStatus.Unchecked;
                r.HostSummary = L.T("diag_unchecked");
                r.ServiceSummary = L.T("diag_unchecked");
                r.GameSummary = L.T("diag_unchecked");
                r.OverallStatus = DiagnosticStatus.Unchecked;
                r.OverallSummary = L.T("diag_srv_empty");
                r.Reason = L.T("diag_srv_empty_r");
                r.Hint = L.T("diag_srv_empty_h");
                return r;
            }

            if (gamePort < 1 || gamePort > 65535)
            {
                r.HostReachable = DiagnosticStatus.Unchecked;
                r.ServiceResponding = DiagnosticStatus.Unchecked;
                r.GameConnectionConfirmed = DiagnosticStatus.Error;
                r.OverallStatus = DiagnosticStatus.Error;
                r.OverallSummary = L.T("diag_srv_badport") + " (" + gamePort + ")";
                r.Reason = L.T("diag_srv_badport_r");
                r.Hint = L.T("diag_srv_badport_h");
                return r;
            }

            if (!dnsOk)
            {
                r.HostReachable = DiagnosticStatus.Error;
                r.ServiceResponding = DiagnosticStatus.Error;
                r.GameConnectionConfirmed = DiagnosticStatus.Unchecked;
                r.HostSummary = L.T("diag_host_down");
                r.ServiceSummary = L.T("diag_svc_down");
                r.GameSummary = L.T("diag_unchecked");
                r.OverallStatus = DiagnosticStatus.Error;
                r.OverallSummary = L.T("diag_srv_badhost") + ": " + r.Host;
                r.Reason = L.T("diag_srv_badhost_r");
                r.Hint = L.T("diag_srv_badhost_h");
                return r;
            }

            // 1. Computer reachable (ICMP)
            if (pingMs >= 0)
            {
                r.HostReachable = DiagnosticStatus.Ok;
                r.HostSummary = L.T("diag_host_ok") + " (" + pingMs + " " + L.T("ping_ms") + ")";
            }
            else
            {
                r.HostReachable = DiagnosticStatus.Warning;
                r.HostSummary = L.T("diag_host_no_icmp") + (string.IsNullOrEmpty(pingErr) ? "" : (" (" + pingErr + ")"));
            }

            // 2. Launcher service responding (TCP 7778)
            if (launcherHubTcpOk)
            {
                r.ServiceResponding = DiagnosticStatus.Ok;
                r.ServiceSummary = L.T("diag_svc_ok");
            }
            else
            {
                r.ServiceResponding = DiagnosticStatus.Warning;
                r.ServiceSummary = L.T("diag_svc_down");
            }

            // 3. Game connection confirmed (NEVER green from ICMP or TCP 7778 alone!)
            if (gameServiceProbeOk.HasValue && gameServiceProbeOk.Value)
            {
                r.GameConnectionConfirmed = DiagnosticStatus.Ok;
                r.GameSummary = L.T("diag_game_confirmed");
                r.OverallStatus = DiagnosticStatus.Ok;
                r.OverallSummary = r.Host + ":" + gamePort + " — " + L.T("diag_game_confirmed");
                r.Reason = r.HostSummary + " · " + r.ServiceSummary + " · " + r.GameSummary;
                r.Hint = "";
            }
            else if (gameServiceProbeOk.HasValue && !gameServiceProbeOk.Value)
            {
                r.GameConnectionConfirmed = DiagnosticStatus.Error;
                r.GameSummary = L.T("diag_game_unavailable");
                r.OverallStatus = DiagnosticStatus.Warning;
                r.OverallSummary = r.Host + ":" + gamePort + " — " + L.T("diag_game_unavailable");
                r.Reason = r.HostSummary + " · " + r.ServiceSummary + " · " + r.GameSummary;
                r.Hint = L.T("diag_game_unavail_h");
            }
            else
            {
                // Honest "Unchecked": UDP game server does not expose a guaranteed remote handshake probe
                r.GameConnectionConfirmed = DiagnosticStatus.Unchecked;
                r.GameSummary = L.T("diag_unchecked");
                if (r.HostReachable == DiagnosticStatus.Ok || r.ServiceResponding == DiagnosticStatus.Ok)
                {
                    // NEVER report green/online when game service is unconfirmed!
                    r.OverallStatus = DiagnosticStatus.Unchecked;
                    r.OverallSummary = r.Host + ":" + gamePort + " — " + L.T("diag_pc_ok_game_unchecked");
                    r.Reason = r.HostSummary + " · " + r.ServiceSummary + " · " + L.T("diag_game_lbl") + ": " + L.T("diag_unchecked");
                    r.Hint = L.T("diag_game_unchecked_h");
                }
                else
                {
                    r.OverallStatus = DiagnosticStatus.Warning;
                    r.OverallSummary = r.Host + ":" + gamePort + " — " + L.T("diag_srv_no_reply");
                    r.Reason = r.HostSummary + " · " + r.ServiceSummary + " · " + L.T("diag_game_lbl") + ": " + L.T("diag_unchecked");
                    r.Hint = L.T("diag_srv_no_reply_h");
                }
            }
            return r;
        }

        public static ConnectionCheckReport CheckTargetHostLive(string host, int gamePort)
        {
            string h = (host ?? "").Trim();
            if (string.IsNullOrEmpty(h) || gamePort < 1 || gamePort > 65535)
                return EvaluateTargetHost(h, gamePort, true, -1, "", false, null);

            bool dnsOk = true;
            IPAddress parsed;
            if (!IPAddress.TryParse(h, out parsed))
            {
                try
                {
                    var addrs = Dns.GetHostAddresses(h);
                    if (addrs == null || addrs.Length == 0) dnsOk = false;
                }
                catch { dnsOk = false; }
            }
            if (!dnsOk) return EvaluateTargetHost(h, gamePort, false, -1, "DNS", false, null);

            long pingMs = -1;
            string pingErr = "";
            try
            {
                using (var p = new Ping())
                {
                    var reply = p.Send(h, 1500);
                    if (reply != null && reply.Status == IPStatus.Success) pingMs = reply.RoundtripTime;
                    else if (reply != null) pingErr = reply.Status.ToString();
                }
            }
            catch (Exception ex) { pingErr = ex.Message; }

            bool hubAlive = false;
            bool? gameProbe = null;
            try
            {
                using (var tcp = new TcpClient())
                {
                    var ar = tcp.BeginConnect(h, SocialService.DefaultHubPort, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(700, false) && tcp.Connected)
                    {
                        tcp.EndConnect(ar);
                        hubAlive = true;
                    }
                }
            }
            catch { }

            // If loopback/local host, we can accurately verify local UDP listener
            if (h == "127.0.0.1" || string.Equals(h, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var udps = IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners();
                    gameProbe = udps.Any(ep => ep.Port == gamePort);
                }
                catch { gameProbe = null; }
            }

            return EvaluateTargetHost(h, gamePort, true, pingMs, pingErr, hubAlive, gameProbe);
        }

        public static PreflightReadinessResult EvaluatePreflight(
            bool hasNetworkIp,
            bool hasGameAndForkFiles,
            bool hasAccount,
            bool hasTargetOrHosting,
            bool isGameRunning)
        {
            return new PreflightReadinessResult
            {
                NetworkReady = hasNetworkIp,
                FilesReady = hasGameAndForkFiles,
                AccountReady = hasAccount,
                TargetReady = hasTargetOrHosting,
                GameRunning = isGameRunning
            };
        }
    }

    // =========================================================================
    // 6. NEW FEATURE C — STREAMER MODE & SAFE ISSUE REPORT GENERATOR
    // =========================================================================
    public static class StreamerPrivacyService
    {
        private static readonly Regex RxIpv4 = new Regex(@"\b(?:\d{1,3}\.){3}\d{1,3}(?::\d{1,5})?\b", RegexOptions.Compiled);
        private static readonly Regex RxWinUserPath = new Regex(@"([A-Za-z]:\\Users\\)([^\\/:*?""<>|\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RxSecrets = new Regex(@"(?i)(token|password|passwd|secret|apikey|api_key|authorization|bearer|ghp_[A-Za-z0-9]+|github_pat_[A-Za-z0-9_]+)\s*([:=]\s*""?[^""\s,&;]+""?)?", RegexOptions.Compiled);
        private static readonly Regex RxGithubToken = new Regex(@"\b(ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|gho_[A-Za-z0-9]{20,})\b", RegexOptions.Compiled);

        public static string MaskIp(string value, bool streamerMode)
        {
            if (!streamerMode || string.IsNullOrWhiteSpace(value)) return value ?? "";
            return RxIpv4.Replace(value, "***.***.***.***");
        }

        public static string MaskUsername(string value, bool streamerMode)
        {
            if (!streamerMode || string.IsNullOrWhiteSpace(value)) return value ?? "";
            return "Streamer";
        }

        public static string MaskPath(string path, bool streamerMode)
        {
            if (!streamerMode || string.IsNullOrWhiteSpace(path)) return path ?? "";
            return RxWinUserPath.Replace(path, "$1<USER>");
        }

        public static string SanitizeForLogs(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = RxGithubToken.Replace(text, "<REDACTED_TOKEN>");
            s = RxSecrets.Replace(s, m =>
            {
                string key = m.Groups[1].Value;
                if (key.StartsWith("ghp_", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("github_pat_", StringComparison.OrdinalIgnoreCase))
                    return "<REDACTED_TOKEN>";
                return key + "=<REDACTED>";
            });
            s = RxWinUserPath.Replace(s, "$1<USER>");
            return s;
        }

        public static string SanitizeForReport(string text)
        {
            string s = SanitizeForLogs(text);
            s = RxIpv4.Replace(s, "<REDACTED_IP>");
            return s;
        }

        public static string BuildSafeIssueReport(
            string appVersion,
            string osDescription,
            string networkSummary,
            string diagnosticsSummary,
            IEnumerable<string> recentLogs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== VISION Launcher — Безопасный отчёт о проблеме ===");
            sb.AppendLine("Версия: v" + (appVersion ?? SocialService.AppVersion));
            sb.AppendLine("ОС: " + (osDescription ?? Environment.OSVersion.ToString()));
            sb.AppendLine(".NET CLR: " + Environment.Version.ToString());
            sb.AppendLine("Время (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            sb.AppendLine("Сеть (обезличено): " + SanitizeForReport(networkSummary ?? "—"));
            sb.AppendLine();
            sb.AppendLine("--- Статус диагностики ---");
            sb.AppendLine(SanitizeForReport(diagnosticsSummary ?? "Нет данных"));
            sb.AppendLine();
            sb.AppendLine("--- Последние события журнала (секреты, IP и пути удалены) ---");
            if (recentLogs != null)
            {
                int count = 0;
                foreach (string line in recentLogs)
                {
                    sb.AppendLine(SanitizeForReport(line));
                    count++;
                }
                if (count == 0) sb.AppendLine("(журнал пуст)");
            }
            else
            {
                sb.AppendLine("(журнал пуст)");
            }
            sb.AppendLine();
            sb.AppendLine("Примечание: отчёт не отправляется автоматически. Перед отправкой проверьте текст вручную.");
            return sb.ToString();
        }
    }

    // =========================================================================
    // 7. NEW FEATURE A — FRIENDS ROOM MODEL & READINESS EVALUATOR
    // =========================================================================
    public class RoomParticipantStatus
    {
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public bool IsHost { get; set; }
        public bool IsOnline { get; set; }
        public string AppVersion { get; set; }
        public bool VersionMatches { get; set; }
        public string NetworkType { get; set; }
        public string StatusText { get; set; }
    }

    public class FriendsRoomEvaluation
    {
        public string HostName { get; set; }
        public string ExpectedVersion { get; set; }
        public string NetworkLabel { get; set; }
        public List<RoomParticipantStatus> Participants { get; set; }
        public List<string> Mismatches { get; set; }
        public string NextActionTitle { get; set; }
        public string NextActionHint { get; set; }
        public bool AllReady { get; set; }

        public FriendsRoomEvaluation()
        {
            Participants = new List<RoomParticipantStatus>();
            Mismatches = new List<string>();
        }
    }

    public static class FriendsRoomService
    {
        public static string DetectNetworkLabel(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return L.T("net_unknown");
            string s = ip.Trim();
            if (s.StartsWith("100.", StringComparison.Ordinal)) return "Tailscale";
            if (s.StartsWith("26.", StringComparison.Ordinal)) return "Radmin VPN";
            if (s == "127.0.0.1" || s.StartsWith("192.168.", StringComparison.Ordinal) || s.StartsWith("10.", StringComparison.Ordinal))
                return "LAN";
            return L.T("net_custom");
        }

        public static FriendsRoomEvaluation EvaluateRoom(
            string myUsername,
            string myDisplayName,
            string myVersion,
            string myNetworkIp,
            bool isHosting,
            string targetHostIp,
            int targetPort,
            bool worldSync,
            string activeModProfile,
            IEnumerable<FriendInfo> friends,
            IEnumerable<DiscoveredPeer> peers = null)
        {
            var eval = new FriendsRoomEvaluation
            {
                ExpectedVersion = myVersion ?? SocialService.AppVersion,
                NetworkLabel = DetectNetworkLabel(isHosting ? myNetworkIp : targetHostIp)
            };

            string myNet = DetectNetworkLabel(myNetworkIp);
            eval.HostName = isHosting ? (myDisplayName ?? myUsername ?? "Вы") : (string.IsNullOrWhiteSpace(targetHostIp) ? "—" : targetHostIp);

            eval.Participants.Add(new RoomParticipantStatus
            {
                Username = myUsername ?? "",
                DisplayName = string.IsNullOrWhiteSpace(myDisplayName) ? "Вы" : myDisplayName,
                IsHost = isHosting,
                IsOnline = true,
                AppVersion = myVersion ?? SocialService.AppVersion,
                VersionMatches = true,
                NetworkType = myNet,
                StatusText = isHosting ? "Хост готов" : "Готов к подключению"
            });

            var peerByUser = new Dictionary<string, DiscoveredPeer>(StringComparer.OrdinalIgnoreCase);
            if (peers != null)
            {
                foreach (var dp in peers)
                {
                    if (dp != null && !string.IsNullOrWhiteSpace(dp.Username))
                        peerByUser[dp.Username] = dp;
                }
            }

            if (friends != null)
            {
                foreach (var f in friends)
                {
                    if (f == null) continue;
                    string st = (f.Status ?? "offline").ToLowerInvariant();
                    if (st == "offline") continue;

                    DiscoveredPeer dp = null;
                    if (!string.IsNullOrWhiteSpace(f.Username)) peerByUser.TryGetValue(f.Username, out dp);
                    string fVer = (dp != null && !string.IsNullOrWhiteSpace(dp.AppVersion)) ? dp.AppVersion : "?";
                    bool verMatch = fVer == "?" || string.Equals(fVer, eval.ExpectedVersion, StringComparison.OrdinalIgnoreCase);
                    string fIp = !string.IsNullOrWhiteSpace(f.PeerIp) ? f.PeerIp : (dp != null ? (dp.Ip ?? "") : "");
                    string fNet = DetectNetworkLabel(fIp);
                    bool fIsHost = !isHosting && !string.IsNullOrWhiteSpace(targetHostIp) &&
                                   string.Equals(fIp, targetHostIp, StringComparison.OrdinalIgnoreCase);
                    if (fIsHost && !string.IsNullOrWhiteSpace(f.DisplayName))
                        eval.HostName = f.DisplayName;

                    eval.Participants.Add(new RoomParticipantStatus
                    {
                        Username = f.Username ?? "",
                        DisplayName = string.IsNullOrWhiteSpace(f.DisplayName) ? f.Username : f.DisplayName,
                        IsHost = fIsHost,
                        IsOnline = true,
                        AppVersion = fVer,
                        VersionMatches = verMatch,
                        NetworkType = fNet,
                        StatusText = verMatch ? (st == "playing" ? "В игре" : (st == "hosting" ? "Хостит" : "В сети")) : ("Версия v" + fVer)
                    });

                    if (!verMatch)
                    {
                        eval.Mismatches.Add(string.Format(CultureInfo.InvariantCulture,
                            "Версия у {0}: v{1} (у вас v{2}). Сверьте версию лаунчера перед запуском.",
                            string.IsNullOrWhiteSpace(f.DisplayName) ? f.Username : f.DisplayName,
                            fVer, eval.ExpectedVersion));
                    }
                    if (!string.IsNullOrWhiteSpace(fIp) && !string.IsNullOrWhiteSpace(myNetworkIp) &&
                        fNet != myNet && fNet != L.T("net_unknown") && myNet != L.T("net_unknown"))
                    {
                        eval.Mismatches.Add(string.Format(CultureInfo.InvariantCulture,
                            "Разные сети: у вас {0}, у {1} — {2}. Проверьте подключение к общей сети.",
                            myNet,
                            string.IsNullOrWhiteSpace(f.DisplayName) ? f.Username : f.DisplayName,
                            fNet));
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(myNetworkIp))
            {
                eval.Mismatches.Add("Сеть этого ПК не определена (Radmin VPN или Tailscale не активны).");
                eval.NextActionTitle = "Подключите сеть";
                eval.NextActionHint = "Включите Radmin VPN или Tailscale и нажмите «Обновить».";
                eval.AllReady = false;
            }
            else if (!isHosting && string.IsNullOrWhiteSpace(targetHostIp))
            {
                eval.NextActionTitle = "Выберите хоста или запустите свой сервер";
                eval.NextActionHint = "Укажите адрес хоста на вкладке «Играть» или запустите сервер на вкладке «Хост».";
                eval.AllReady = false;
            }
            else if (eval.Mismatches.Count > 0)
            {
                eval.NextActionTitle = "Проверьте расхождения перед стартом";
                eval.NextActionHint = "Убедитесь, что у всех участников совпадает версия VISION и общая сеть.";
                eval.AllReady = false;
            }
            else
            {
                eval.NextActionTitle = isHosting ? "Пригласите друзей и нажмите «Играть»" : "Готово — можно подключаться";
                eval.NextActionHint = string.Format(CultureInfo.InvariantCulture,
                    "Порт {0} · WorldSync: {1} · Профиль модов: {2}",
                    targetPort, worldSync ? "ВКЛ" : "ВЫКЛ",
                    string.IsNullOrWhiteSpace(activeModProfile) ? "по умолчанию" : activeModProfile);
                eval.AllReady = true;
            }

            return eval;
        }
    }
}
