using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ReVIvedRadmin
{
    public class ServerEntry
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public string LastConnectedUtc { get; set; }
        public int LastPingMs { get; set; }

        public ServerEntry()
        {
            Name = "";
            Address = "";
            LastConnectedUtc = "";
            LastPingMs = -1;
        }
    }

    public class ModProfile
    {
        public string Name { get; set; }
        public string UpdatedUtc { get; set; }
        public List<string> EnabledMods { get; set; }

        public ModProfile()
        {
            Name = "";
            UpdatedUtc = "";
            EnabledMods = new List<string>();
        }
    }

    public class ModConflict
    {
        public string Severity { get; set; } // "error" | "warning"
        public string Title { get; set; }
        public string Details { get; set; }
        public string Suggestion { get; set; }
    }

    public class ProfileApplyResult
    {
        public int EnabledCount { get; set; }
        public int DisabledCount { get; set; }
        public List<string> MissingFiles { get; set; }
        public List<string> SkippedConflicts { get; set; }

        public ProfileApplyResult()
        {
            MissingFiles = new List<string>();
            SkippedConflicts = new List<string>();
        }
    }

    public enum DiagnosticStatus
    {
        Ok,
        Warning,
        Error,
        Unchecked
    }

    public class DiagnosticItem
    {
        public string Name { get; set; }
        public DiagnosticStatus Status { get; set; }
        public string Summary { get; set; }
        public string Reason { get; set; }
        public string Hint { get; set; }
    }

    public class LauncherBackupEntry
    {
        public string Version { get; set; }
        public string FileName { get; set; }
        public string SavedUtc { get; set; }
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; }
    }

    public class ReleaseNoteEntry
    {
        public string Version { get; set; }
        public string Date { get; set; }
        public string Source { get; set; } // "local" | "github"
        public string Summary { get; set; }
        public string Details { get; set; }
    }

    public static class ServerBookHelper
    {
        public static string NormalizeAddress(string host, int port)
        {
            string h = (host ?? "").Trim();
            if (string.IsNullOrEmpty(h)) return "";
            if (port < 1 || port > 65535) port = 7777;
            return h + ":" + port;
        }

        public static bool TrySplitAddress(string address, out string host, out int port)
        {
            host = "";
            port = 7777;
            if (string.IsNullOrWhiteSpace(address)) return false;
            string s = address.Trim();
            int idx = s.LastIndexOf(':');
            if (idx > 0 && idx < s.Length - 1)
            {
                int p;
                if (int.TryParse(s.Substring(idx + 1).Trim(), out p) && p >= 1 && p <= 65535)
                {
                    host = s.Substring(0, idx).Trim();
                    port = p;
                    return !string.IsNullOrEmpty(host);
                }
            }
            host = s;
            return !string.IsNullOrEmpty(host);
        }

        public static void MigrateLegacyRecent(LauncherConfig cfg)
        {
            if (cfg == null) return;
            if (cfg.FavoriteServers == null) cfg.FavoriteServers = new List<ServerEntry>();
            if (cfg.ConnectionHistory == null) cfg.ConnectionHistory = new List<ServerEntry>();
            if (cfg.RecentServers == null) cfg.RecentServers = new List<string>();
            if (cfg.ModProfiles == null) cfg.ModProfiles = new List<ModProfile>();

            foreach (string raw in cfg.RecentServers)
            {
                string h; int p;
                if (!TrySplitAddress(raw, out h, out p)) continue;
                string addr = NormalizeAddress(h, p);
                if (!cfg.ConnectionHistory.Any(x => string.Equals(x.Address, addr, StringComparison.OrdinalIgnoreCase)))
                {
                    cfg.ConnectionHistory.Add(new ServerEntry
                    {
                        Name = "",
                        Address = addr,
                        LastConnectedUtc = "",
                        LastPingMs = -1
                    });
                }
            }
        }

        public static bool AddOrUpdateFavorite(LauncherConfig cfg, string name, string host, int port, int pingMs)
        {
            if (cfg == null) return false;
            if (cfg.FavoriteServers == null) cfg.FavoriteServers = new List<ServerEntry>();
            string addr = NormalizeAddress(host, port);
            if (string.IsNullOrEmpty(addr)) return false;

            string cleanName = (name ?? "").Trim();
            if (string.IsNullOrEmpty(cleanName)) cleanName = host.Trim();

            var existing = cfg.FavoriteServers.FirstOrDefault(x => string.Equals(x.Address, addr, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Name = cleanName;
                if (pingMs >= 0) existing.LastPingMs = pingMs;
            }
            else
            {
                cfg.FavoriteServers.Insert(0, new ServerEntry
                {
                    Name = cleanName,
                    Address = addr,
                    LastConnectedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    LastPingMs = pingMs
                });
            }
            return true;
        }

        public static bool RemoveFavorite(LauncherConfig cfg, string address)
        {
            if (cfg == null || cfg.FavoriteServers == null || string.IsNullOrWhiteSpace(address)) return false;
            return cfg.FavoriteServers.RemoveAll(x => string.Equals(x.Address, address.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
        }

        public static void RecordConnection(LauncherConfig cfg, string host, int port, string serverName, int pingMs)
        {
            if (cfg == null) return;
            if (cfg.ConnectionHistory == null) cfg.ConnectionHistory = new List<ServerEntry>();
            if (cfg.RecentServers == null) cfg.RecentServers = new List<string>();
            string addr = NormalizeAddress(host, port);
            if (string.IsNullOrEmpty(addr)) return;

            string resolvedName = (serverName ?? "").Trim();
            if (string.IsNullOrEmpty(resolvedName) && cfg.FavoriteServers != null)
            {
                var fav = cfg.FavoriteServers.FirstOrDefault(x => string.Equals(x.Address, addr, StringComparison.OrdinalIgnoreCase));
                if (fav != null && !string.IsNullOrWhiteSpace(fav.Name)) resolvedName = fav.Name;
            }

            var prev = cfg.ConnectionHistory.FirstOrDefault(x => string.Equals(x.Address, addr, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(resolvedName) && prev != null && !string.IsNullOrWhiteSpace(prev.Name))
                resolvedName = prev.Name;
            int effectivePing = pingMs >= 0 ? pingMs : (prev != null ? prev.LastPingMs : -1);

            cfg.ConnectionHistory.RemoveAll(x => string.Equals(x.Address, addr, StringComparison.OrdinalIgnoreCase));
            cfg.ConnectionHistory.Insert(0, new ServerEntry
            {
                Name = resolvedName,
                Address = addr,
                LastConnectedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                LastPingMs = effectivePing
            });
            if (cfg.ConnectionHistory.Count > 15)
                cfg.ConnectionHistory.RemoveRange(15, cfg.ConnectionHistory.Count - 15);

            cfg.RecentServers.RemoveAll(x => string.Equals(x, addr, StringComparison.OrdinalIgnoreCase));
            cfg.RecentServers.Insert(0, addr);
            if (cfg.RecentServers.Count > 10)
                cfg.RecentServers.RemoveRange(10, cfg.RecentServers.Count - 10);
        }

        public static void UpdatePing(LauncherConfig cfg, string address, int pingMs)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(address)) return;
            if (cfg.FavoriteServers != null)
            {
                foreach (var f in cfg.FavoriteServers)
                    if (string.Equals(f.Address, address, StringComparison.OrdinalIgnoreCase))
                        f.LastPingMs = pingMs;
            }
            if (cfg.ConnectionHistory != null)
            {
                foreach (var h in cfg.ConnectionHistory)
                    if (string.Equals(h.Address, address, StringComparison.OrdinalIgnoreCase))
                        h.LastPingMs = pingMs;
            }
        }
    }

    public static class ModProfileManager
    {
        private static readonly string[] Folders = { "mods", "plugins", "scripts" };

        public class ScannedMod
        {
            public string Folder { get; set; }
            public string FileName { get; set; }      // Active filename without .disabled
            public string RelativeKey { get; set; }   // e.g. "mods/foo.dll"
            public string FullPath { get; set; }
            public bool Disabled { get; set; }
            public bool IsCore { get; set; }
        }

        public static List<ScannedMod> ScanMods(string forkRoot)
        {
            var result = new List<ScannedMod>();
            if (string.IsNullOrWhiteSpace(forkRoot) || !Directory.Exists(forkRoot)) return result;

            foreach (string folder in Folders)
            {
                string dir = Path.Combine(forkRoot, folder);
                if (!Directory.Exists(dir)) continue;
                foreach (string full in Directory.GetFiles(dir))
                {
                    string name = Path.GetFileName(full);
                    string low = name.ToLowerInvariant();
                    bool match = folder == "scripts"
                        ? (low.EndsWith(".luau") || low.EndsWith(".luau.disabled"))
                        : (low.EndsWith(".dll") || low.EndsWith(".asi") || low.EndsWith(".dll.disabled") || low.EndsWith(".asi.disabled"));
                    if (!match) continue;

                    bool disabled = low.EndsWith(".disabled");
                    string activeName = disabled ? name.Substring(0, name.Length - 9) : name;
                    bool isCore = activeName.IndexOf("revived-", StringComparison.OrdinalIgnoreCase) >= 0;

                    result.Add(new ScannedMod
                    {
                        Folder = folder,
                        FileName = activeName,
                        RelativeKey = folder + "/" + activeName,
                        FullPath = full,
                        Disabled = disabled,
                        IsCore = isCore
                    });
                }
            }
            return result;
        }

        public static List<string> CaptureCurrentEnabled(string forkRoot)
        {
            return ScanMods(forkRoot)
                .Where(m => !m.Disabled)
                .Select(m => m.RelativeKey)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Safely switches installed mods to match a profile by toggling ONLY .disabled suffixes.
        /// Never deletes or overwrites user files.
        /// </summary>
        public static ProfileApplyResult ApplyProfile(string forkRoot, ModProfile profile)
        {
            var res = new ProfileApplyResult();
            if (profile == null || string.IsNullOrWhiteSpace(forkRoot) || !Directory.Exists(forkRoot))
                return res;

            var targetEnabled = new HashSet<string>(
                profile.EnabledMods ?? new List<string>(),
                StringComparer.OrdinalIgnoreCase);

            var scanned = ScanMods(forkRoot);
            var presentKeys = new HashSet<string>(scanned.Select(s => s.RelativeKey), StringComparer.OrdinalIgnoreCase);

            // Detect files listed in profile that do not exist on disk
            foreach (string key in targetEnabled)
            {
                if (!presentKeys.Contains(key))
                    res.MissingFiles.Add(key);
            }

            // Group by RelativeKey to detect duplicate active+disabled copies on disk
            foreach (var grp in scanned.GroupBy(s => s.RelativeKey, StringComparer.OrdinalIgnoreCase))
            {
                var items = grp.ToList();
                if (items.Count > 1)
                {
                    // Both foo.dll and foo.dll.disabled exist: never overwrite or delete!
                    res.SkippedConflicts.Add(grp.Key);
                    continue;
                }

                var mod = items[0];
                if (mod.IsCore) continue; // Keep multiplayer core intact

                bool shouldEnable = targetEnabled.Contains(mod.RelativeKey);
                if (shouldEnable && mod.Disabled)
                {
                    string dst = mod.FullPath.Substring(0, mod.FullPath.Length - 9);
                    if (File.Exists(dst))
                    {
                        res.SkippedConflicts.Add(mod.RelativeKey);
                        continue;
                    }
                    try { File.SetAttributes(mod.FullPath, FileAttributes.Normal); } catch { }
                    File.Move(mod.FullPath, dst);
                    res.EnabledCount++;
                }
                else if (!shouldEnable && !mod.Disabled)
                {
                    string dst = mod.FullPath + ".disabled";
                    if (File.Exists(dst))
                    {
                        res.SkippedConflicts.Add(mod.RelativeKey);
                        continue;
                    }
                    try { File.SetAttributes(mod.FullPath, FileAttributes.Normal); } catch { }
                    File.Move(mod.FullPath, dst);
                    res.DisabledCount++;
                }
            }

            return res;
        }

        /// <summary>
        /// Detects determinable mod conflicts in mods/, plugins/, scripts/.
        /// </summary>
        public static List<ModConflict> DetectConflicts(string forkRoot)
        {
            var list = new List<ModConflict>();
            if (string.IsNullOrWhiteSpace(forkRoot) || !Directory.Exists(forkRoot))
                return list;

            var all = ScanMods(forkRoot);
            var active = all.Where(m => !m.Disabled).ToList();

            // 1) Duplicate active + .disabled copy of the same file
            foreach (var grp in all.GroupBy(m => m.RelativeKey, StringComparer.OrdinalIgnoreCase))
            {
                if (grp.Count() > 1)
                {
                    list.Add(new ModConflict
                    {
                        Severity = "warning",
                        Title = L.T("mod_conf_dup_disabled_t"),
                        Details = grp.Key,
                        Suggestion = L.T("mod_conf_dup_disabled_h")
                    });
                }
            }

            // 2) Core ReVIved multiplayer DLL disabled
            bool hasActiveCore = active.Any(m => m.IsCore);
            bool hasDisabledCore = all.Any(m => m.IsCore && m.Disabled);
            if (!hasActiveCore && hasDisabledCore)
            {
                list.Add(new ModConflict
                {
                    Severity = "error",
                    Title = L.T("mod_conf_core_off_t"),
                    Details = "mods/revived-*.dll",
                    Suggestion = L.T("mod_conf_core_off_h")
                });
            }

            // 3) Multiple Spotify radio plugins enabled simultaneously
            var spotifyMods = active.Where(m =>
                m.FileName.StartsWith("vi_radio.", StringComparison.OrdinalIgnoreCase) ||
                m.FileName.StartsWith("spotify_phone_radio.", StringComparison.OrdinalIgnoreCase)).ToList();
            if (spotifyMods.Select(m => Path.GetFileNameWithoutExtension(m.FileName).ToLowerInvariant()).Distinct().Count() > 1)
            {
                list.Add(new ModConflict
                {
                    Severity = "warning",
                    Title = L.T("mod_conf_spotify_t"),
                    Details = string.Join(", ", spotifyMods.Select(m => m.RelativeKey)),
                    Suggestion = L.T("mod_conf_spotify_h")
                });
            }

            // 4) Same mod stem enabled as both .dll and .asi in the same folder
            foreach (var grp in active.Where(m => m.Folder != "scripts")
                .GroupBy(m => m.Folder + "/" + Path.GetFileNameWithoutExtension(m.FileName), StringComparer.OrdinalIgnoreCase))
            {
                var exts = grp.Select(m => Path.GetExtension(m.FileName).ToLowerInvariant()).Distinct().ToList();
                if (exts.Count > 1)
                {
                    list.Add(new ModConflict
                    {
                        Severity = "warning",
                        Title = L.T("mod_conf_dll_asi_t"),
                        Details = string.Join(" + ", grp.Select(m => m.RelativeKey)),
                        Suggestion = L.T("mod_conf_dll_asi_h")
                    });
                }
            }

            // 5) Active .luau scripts without active vise-luau.asi
            var activeScripts = active.Where(m => m.Folder == "scripts").ToList();
            if (activeScripts.Count > 0)
            {
                bool hasViseLuau = active.Any(m => m.FileName.Equals("vise-luau.asi", StringComparison.OrdinalIgnoreCase));
                if (!hasViseLuau)
                {
                    list.Add(new ModConflict
                    {
                        Severity = "warning",
                        Title = L.T("mod_conf_luau_t"),
                        Details = string.Join(", ", activeScripts.Select(m => m.FileName)),
                        Suggestion = L.T("mod_conf_luau_h")
                    });
                }
            }

            // 6) Conflicting multiplayer hooks (ReVIved + SixM/6MP)
            var sixmMods = active.Where(m =>
                m.FileName.IndexOf("sixm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.FileName.IndexOf("6mp", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (hasActiveCore && sixmMods.Count > 0)
            {
                list.Add(new ModConflict
                {
                    Severity = "warning",
                    Title = L.T("mod_conf_mp_t"),
                    Details = "revived + " + string.Join(", ", sixmMods.Select(m => m.RelativeKey)),
                    Suggestion = L.T("mod_conf_mp_h")
                });
            }

            return list;
        }
    }

    public static class LauncherDiagnostics
    {
        public static List<DiagnosticItem> RunAll(
            string radminIp,
            string targetHost,
            int targetPort,
            int hostPort,
            string forkDir,
            string gameDir,
            string rootDir,
            string updateRepo,
            string currentVersion,
            bool serverRunning)
        {
            var items = new List<DiagnosticItem>();

            // 1) Network & Radmin VPN
            items.Add(CheckRadminNetwork(radminIp));

            // 2) Selected server reachability
            items.Add(CheckTargetServer(targetHost, targetPort));

            // 3) Required ports state (Host UDP, Social Hub TCP 7778, Discovery UDP 7779)
            items.Add(CheckPorts(hostPort, serverRunning));

            // 4) Local files & multiplayer DLL compatibility
            items.Add(CheckLocalCompatibility(forkDir, gameDir, rootDir));

            // 5) Launcher version vs GitHub Releases (never report offline/rate-limit as Error!)
            items.Add(CheckVersionCompatibility(updateRepo, currentVersion));

            return items;
        }

        public static DiagnosticItem CheckRadminNetwork(string radminIp)
        {
            try
            {
                bool hasNet = NetworkInterface.GetIsNetworkAvailable();
                if (!hasNet)
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_net_name"),
                        Status = DiagnosticStatus.Error,
                        Summary = L.T("diag_net_down"),
                        Reason = L.T("diag_net_down_r"),
                        Hint = L.T("diag_net_down_h")
                    };
                }

                if (!string.IsNullOrWhiteSpace(radminIp))
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_net_name"),
                        Status = DiagnosticStatus.Ok,
                        Summary = L.T("diag_radmin_ok") + " " + radminIp,
                        Reason = L.T("diag_radmin_ok_r"),
                        Hint = ""
                    };
                }

                return new DiagnosticItem
                {
                    Name = L.T("diag_net_name"),
                    Status = DiagnosticStatus.Warning,
                    Summary = L.T("diag_radmin_no"),
                    Reason = L.T("diag_radmin_no_r"),
                    Hint = L.T("diag_radmin_no_h")
                };
            }
            catch (Exception ex)
            {
                return new DiagnosticItem
                {
                    Name = L.T("diag_net_name"),
                    Status = DiagnosticStatus.Unchecked,
                    Summary = L.T("diag_unchecked"),
                    Reason = ex.Message,
                    Hint = L.T("diag_retry_h")
                };
            }
        }

        public static DiagnosticItem CheckTargetServer(string host, int port)
        {
            var report = ConnectionDiagnosticsService.CheckTargetHostLive(host, port);
            return new DiagnosticItem
            {
                Name = L.T("diag_srv_name"),
                Status = report.OverallStatus,
                Summary = report.OverallSummary,
                Reason = report.Reason,
                Hint = report.Hint
            };
        }

        public static DiagnosticItem CheckPorts(int hostPort, bool serverRunning)
        {
            if (hostPort < 1 || hostPort > 65535) hostPort = 7777;
            try
            {
                var props = IPGlobalProperties.GetIPGlobalProperties();
                var udpListeners = props.GetActiveUdpListeners();
                var tcpListeners = props.GetActiveTcpListeners();

                bool gameUdpBound = udpListeners.Any(ep => ep.Port == hostPort);
                bool hubTcpBound = tcpListeners.Any(ep => ep.Port == SocialService.DefaultHubPort);
                bool discUdpBound = udpListeners.Any(ep => ep.Port == SocialService.DiscoveryUdpPort);

                string sidePorts = "TCP " + SocialService.DefaultHubPort + ": " + (hubTcpBound ? "OK" : "—") +
                                   ", UDP " + SocialService.DiscoveryUdpPort + ": " + (discUdpBound ? "OK" : "—");

                if (serverRunning && gameUdpBound)
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_port_name"),
                        Status = DiagnosticStatus.Ok,
                        Summary = "UDP " + hostPort + " — " + L.T("diag_port_host_ok") + " (" + sidePorts + ")",
                        Reason = L.T("diag_port_host_ok_r"),
                        Hint = ""
                    };
                }

                if (!gameUdpBound)
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_port_name"),
                        Status = DiagnosticStatus.Ok,
                        Summary = "UDP " + hostPort + " — " + L.T("diag_port_free") + " (" + sidePorts + ")",
                        Reason = L.T("diag_port_free_r"),
                        Hint = ""
                    };
                }

                bool hasRevivedProc = false;
                try { hasRevivedProc = Process.GetProcessesByName("revived-server").Length > 0; } catch { }

                if (hasRevivedProc)
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_port_name"),
                        Status = DiagnosticStatus.Warning,
                        Summary = "UDP " + hostPort + " — " + L.T("diag_port_stale"),
                        Reason = L.T("diag_port_stale_r"),
                        Hint = L.T("diag_port_stale_h")
                    };
                }

                return new DiagnosticItem
                {
                    Name = L.T("diag_port_name"),
                    Status = DiagnosticStatus.Error,
                    Summary = "UDP " + hostPort + " — " + L.T("diag_port_busy"),
                    Reason = L.T("diag_port_busy_r"),
                    Hint = L.T("diag_port_busy_h")
                };
            }
            catch (Exception ex)
            {
                return new DiagnosticItem
                {
                    Name = L.T("diag_port_name"),
                    Status = DiagnosticStatus.Unchecked,
                    Summary = L.T("diag_unchecked"),
                    Reason = ex.Message,
                    Hint = L.T("diag_retry_h")
                };
            }
        }

        public static DiagnosticItem CheckLocalCompatibility(string forkDir, string gameDir, string rootDir)
        {
            bool hasVodka = !string.IsNullOrWhiteSpace(forkDir) && (File.Exists(Path.Combine(forkDir, "vodka-continued.exe")) || File.Exists(Path.Combine(forkDir, "vodka.exe")));
            bool hasLarp = !string.IsNullOrWhiteSpace(forkDir) && File.Exists(Path.Combine(forkDir, "larp.exe"));
            bool hasGame = !string.IsNullOrWhiteSpace(gameDir) && File.Exists(Path.Combine(gameDir, "game_scarlett_master.exe"));

            if ((!hasVodka && !hasLarp) || !hasGame)
            {
                var missing = new List<string>();
                if (!hasVodka && !hasLarp) missing.Add("vodka.exe / larp.exe");
                if (!hasGame) missing.Add("game_scarlett_master.exe");
                return new DiagnosticItem
                {
                    Name = L.T("diag_files_name"),
                    Status = DiagnosticStatus.Error,
                    Summary = L.T("diag_files_miss") + ": " + string.Join(", ", missing),
                    Reason = L.T("diag_files_miss_r"),
                    Hint = L.T("diag_files_miss_h")
                };
            }

            string forkLabel = hasVodka ? "VODKA" : "Larpcity";
            string srcDll = Path.Combine(rootDir ?? "", "mods", "revived-0.1.173-lan.dll");
            string dstDll = Path.Combine(forkDir, "mods", "revived-0.1.173-lan.dll");
            if (File.Exists(srcDll))
            {
                if (!File.Exists(dstDll))
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_files_name"),
                        Status = DiagnosticStatus.Warning,
                        Summary = forkLabel + " + GTA VI OK • " + L.T("diag_dll_pending"),
                        Reason = L.T("diag_dll_pending_r"),
                        Hint = L.T("diag_dll_pending_h")
                    };
                }
                if (new FileInfo(srcDll).Length != new FileInfo(dstDll).Length)
                {
                    return new DiagnosticItem
                    {
                        Name = L.T("diag_files_name"),
                        Status = DiagnosticStatus.Warning,
                        Summary = forkLabel + " • " + L.T("diag_dll_diff"),
                        Reason = L.T("diag_dll_diff_r"),
                        Hint = L.T("diag_dll_diff_h")
                    };
                }
            }

            return new DiagnosticItem
            {
                Name = L.T("diag_files_name"),
                Status = DiagnosticStatus.Ok,
                Summary = forkLabel + " + GTA VI + revived-0.1.173-lan.dll OK",
                Reason = L.T("diag_files_ok_r"),
                Hint = ""
            };
        }

        public static DiagnosticItem CheckVersionCompatibility(string updateRepo, string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(updateRepo))
            {
                return new DiagnosticItem
                {
                    Name = L.T("diag_ver_name"),
                    Status = DiagnosticStatus.Unchecked,
                    Summary = "v" + currentVersion + " — " + L.T("diag_unchecked"),
                    Reason = L.T("diag_ver_norepo"),
                    Hint = ""
                };
            }

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                string apiUrl = updateRepo.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? updateRepo
                    : "https://api.github.com/repos/" + updateRepo.Trim('/') + "/releases";

                var req = (HttpWebRequest)WebRequest.Create(apiUrl);
                req.UserAgent = "ReVIved-Radmin-Launcher/" + currentVersion;
                req.Timeout = 3500;
                req.ReadWriteTimeout = 3500;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var js = new JavaScriptSerializer();
                    var parsed = js.DeserializeObject(sr.ReadToEnd());
                    var releases = new List<Dictionary<string, object>>();
                    if (parsed is object[])
                        foreach (var o in (object[])parsed) if (o is Dictionary<string, object>) releases.Add((Dictionary<string, object>)o);
                    else if (parsed is Dictionary<string, object>)
                        releases.Add((Dictionary<string, object>)parsed);

                    string latestVer = "";
                    foreach (var d in releases)
                    {
                        string t = (d.ContainsKey("tag_name") && d["tag_name"] != null ? d["tag_name"].ToString() : "") + " " +
                                   (d.ContainsKey("name") && d["name"] != null ? d["name"].ToString() : "");
                        var m = Regex.Match(t, @"v?(\d+\.\d+(?:\.\d+)?)");
                        if (m.Success)
                        {
                            string v = m.Groups[1].Value;
                            if (string.IsNullOrEmpty(latestVer) || SocialService.CompareVersions(v, latestVer) > 0)
                                latestVer = v;
                        }
                    }

                    if (string.IsNullOrEmpty(latestVer))
                    {
                        return new DiagnosticItem
                        {
                            Name = L.T("diag_ver_name"),
                            Status = DiagnosticStatus.Unchecked,
                            Summary = "v" + currentVersion + " — " + L.T("diag_unchecked"),
                            Reason = L.T("diag_ver_empty"),
                            Hint = ""
                        };
                    }

                    int cmp = SocialService.CompareVersions(latestVer, currentVersion);
                    if (cmp > 0)
                    {
                        return new DiagnosticItem
                        {
                            Name = L.T("diag_ver_name"),
                            Status = DiagnosticStatus.Warning,
                            Summary = "v" + currentVersion + " → v" + latestVer,
                            Reason = L.T("diag_ver_outdated_r"),
                            Hint = L.T("diag_ver_outdated_h")
                        };
                    }

                    return new DiagnosticItem
                    {
                        Name = L.T("diag_ver_name"),
                        Status = DiagnosticStatus.Ok,
                        Summary = "v" + currentVersion + " (" + L.T("diag_ver_ok") + ")",
                        Reason = "GitHub latest: v" + latestVer,
                        Hint = ""
                    };
                }
            }
            catch (Exception ex)
            {
                // Offline / timeout / GitHub rate limit is NEVER an error
                return new DiagnosticItem
                {
                    Name = L.T("diag_ver_name"),
                    Status = DiagnosticStatus.Unchecked,
                    Summary = "v" + currentVersion + " — " + L.T("diag_ver_offline"),
                    Reason = ex.Message,
                    Hint = L.T("diag_ver_offline_h")
                };
            }
        }
    }

    public static class UpdateHistoryManager
    {
        public static string GetBackupsDir(string dataDir)
        {
            string dir = Path.Combine(dataDir, "backups");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool IsValidPeExecutable(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < 16384) return false;
                byte[] magic = new byte[2];
                using (var fs = File.OpenRead(path)) fs.Read(magic, 0, 2);
                return magic[0] == 0x4D && magic[1] == 0x5A;
            }
            catch { return false; }
        }

        public static List<LauncherBackupEntry> LoadBackups(string dataDir)
        {
            var list = new List<LauncherBackupEntry>();
            try
            {
                string dir = GetBackupsDir(dataDir);
                string meta = Path.Combine(dir, "backups.json");
                if (File.Exists(meta))
                {
                    var js = new JavaScriptSerializer();
                    var loaded = js.Deserialize<List<LauncherBackupEntry>>(File.ReadAllText(meta, Encoding.UTF8));
                    if (loaded != null) list = loaded;
                }
                // Keep only entries whose backup file still exists on disk
                list = list.Where(b => b != null && !string.IsNullOrWhiteSpace(b.FileName) &&
                                       File.Exists(Path.Combine(dir, b.FileName))).ToList();
            }
            catch { }
            return list;
        }

        private static void SaveBackups(string dataDir, List<LauncherBackupEntry> list)
        {
            try
            {
                string dir = GetBackupsDir(dataDir);
                var js = new JavaScriptSerializer();
                File.WriteAllText(Path.Combine(dir, "backups.json"), js.Serialize(list), new UTF8Encoding(false));
            }
            catch { }
        }

        public static LauncherBackupEntry SaveVersionBackup(string dataDir, string exePath, string version)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !IsValidPeExecutable(exePath)) return null;
            try
            {
                string dir = GetBackupsDir(dataDir);
                string safeVer = Regex.Replace(version ?? "unknown", @"[^0-9A-Za-z\.\-_]", "");
                if (string.IsNullOrEmpty(safeVer)) safeVer = "unknown";
                string fileName = "VIsion-v" + safeVer + ".exe";
                string dst = Path.Combine(dir, fileName);

                string sha = ComputeSha256(exePath);
                var list = LoadBackups(dataDir);
                var existing = list.FirstOrDefault(b => string.Equals(b.Version, safeVer, StringComparison.OrdinalIgnoreCase));

                if (existing == null || !File.Exists(dst) || !string.Equals(existing.Sha256, sha, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(exePath, dst, true);
                    var entry = new LauncherBackupEntry
                    {
                        Version = safeVer,
                        FileName = fileName,
                        SavedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        SizeBytes = new FileInfo(dst).Length,
                        Sha256 = sha
                    };
                    list.RemoveAll(b => string.Equals(b.Version, safeVer, StringComparison.OrdinalIgnoreCase));
                    list.Insert(0, entry);

                    // Keep at most 5 version backups
                    while (list.Count > 5)
                    {
                        var old = list[list.Count - 1];
                        list.RemoveAt(list.Count - 1);
                        try
                        {
                            string oldPath = Path.Combine(dir, old.FileName);
                            if (File.Exists(oldPath)) File.Delete(oldPath);
                        }
                        catch { }
                    }
                    SaveBackups(dataDir, list);
                    return entry;
                }
                return existing;
            }
            catch { return null; }
        }

        public static List<ReleaseNoteEntry> GetBuiltInChangelog()
        {
            return new List<ReleaseNoteEntry>
            {
                new ReleaseNoteEntry
                {
                    Version = "4.3.1",
                    Date = "2026-12-26",
                    Summary = "Добавлена кнопка «Найти VODKA Continued» в Настройках",
                    Details = "• В разделе путей Настроек добавлена отдельная акцентная кнопка «Найти VODKA Continued» для быстрого поиска vodka-continued.exe в один клик"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.3.0",
                    Date = "2026-12-26",
                    Summary = "Поддержка VODKA Continued (основной форк по умолчанию)",
                    Details = "• Добавлена полная поддержка VODKA Continued (vodka-continued.exe) — теперь это основной форк по умолчанию в VISION Launcher\n• Автопоиск, запуск игры, кооператив ViceTwice, диагностика и графика автоматически отдают приоритет VODKA Continued (%LOCALAPPDATA%\\VODKA-Continued)\n• В разделе «Обновление форков» добавлен «VODKA Continued (Основной)» на первом месте с прямой HTTPS-загрузкой последних релизов с git.gtahub.st/ClemEsBot1/vodka-continued"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.2.1",
                    Date = "2026-12-26",
                    Summary = "Удалена интеграция VIsiONLINE из лаунчера",
                    Details = "• Убраны карточки VIsiONLINE со вкладок «Играть» и «Свой сервер», а также встроенный vision-server.exe и gamemodes/freeroam.lua"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.2.0",
                    Date = "2026-12-24",
                    Summary = "Браузер серверов VIsiONLINE (vision-master /api/servers) на вкладке «Играть»",
                    Details = "• Добавлена карточка «VIsiONLINE — Браузер серверов» на вкладке «Играть» с живым запросом к мастер-серверу (GET /api/servers), отображением онлайна, TPS, режима, версии протокола и выбором сервера в один клик\n• Поддержка маскировки адресов в Режиме стримера и работа как с локальным master-сервером, так и с вашим HTTPS VPS"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.1.1",
                    Date = "2026-12-24",
                    Summary = "Ребрендинг собственного мультиплеера в VIsiONLINE",
                    Details = "• Сервер, Lua-режим freeroam.lua, HTTP /api/status и панель управления в лаунчере переименованы в VIsiONLINE"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.1.0",
                    Date = "2026-12-24",
                    Summary = "Интеграция собственного Rust-сервера VISION Online (60 TPS) и живой опрос /api/status",
                    Details = "• В комплект лаунчера добавлен собственный нативный Rust-сервер VISION Online (server/vision-server.exe + Lua-режим freeroam.lua, 60 TPS, AOI-сетка, SQLite)\n• Во вкладке «Свой сервер» добавлена карточка управления VISION Online: запуск/остановка сервера, живой лог и честный опрос /api/status (онлайн игроков, TPS, время тика, версия протокола, аптайм и HTTP RTT)"
                },
                new ReleaseNoteEntry
                {
                    Version = "4.0.1",
                    Date = "2026-12-23",
                    Summary = "Возвращён оригинальный дизайн VISION + глубокая оптимизация WPF, Rust-ядро (vision_core.dll) и 120 FPS",
                    Details = "• Сохранён оригинальный дизайн VISION (WPF + Liquid Glass v5, все 9 вкладок, обложки, новогоднее оформление и кнопка «Проверить обновления»)\n• Нативное Rust-ядро vision_core.dll ускоряет физику заставки RainIntro (1.3 мкс/кадр), падающего снега и сугробов, пружин и SHA-256\n• Весь интерфейс работает в 120 FPS (Timeline.DesiredFrameRate = 120, 1 мс системный таймер Windows, 120 Гц пейсинг RainIntro и GlassScene)\n• Оптимизация рендеринга: троттлинг событий мыши LiquidGlass до 120 Гц (снижает нагрузку на CPU от 1000 Гц мышей), заморозка (Freeze) всех кистей/перьев и отключение лишних аллокаций GC"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.7.1",
                    Date = "2026-12-23",
                    Summary = "Возвращена кнопка «Проверить обновления» и транзакционный автообновлятор",
                    Details = "• Возвращена кнопка «↻ Проверить обновления» в нижней панели, кнопка отмены, индикация прогресса/размера и автоматическая проверка обновлений GitHub Releases при запуске"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.7.0",
                    Date = "2026-12-23",
                    Summary = "Нативное ядро на Rust (vision_core.dll) и 120 FPS для заставки и всего интерфейса",
                    Details = "• Часть критических вычислений переписана на нативный Rust (vision_core.dll, LTO release): физика дождя и всплеска в заставке RainIntro, симуляция снега и сугробов, пружинная физика Liquid Glass ползунков, агрегатор сетевой телеметрии и быстрый SHA-256\n• Весь лаунчер переведён на 120 FPS: глобальный Timeline.DesiredFrameRate = 120, повышение точности системного таймера Windows до 1 мс (timeBeginPeriod) из Rust, 120 Гц пейсинг заставки RainIntro, морфинг-меню и сцены Liquid Glass, а также кэшированные frozen-кисти без лишних аллокаций GC"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.6.0",
                    Date = "2026-12-23",
                    Summary = "Морфинг-меню Liquid Glass, обновлённые HD-шейдеры стекла, раздельные новогодние эффекты и строгий HTTPS",
                    Details = "• Новое морфинг-меню Liquid Glass в нижней части интерфейса с плавным раскрытием из круглой кнопки, GPU-преломлением фона и навигацией с клавиатуры\n• Обновлены шейдеры Liquid Glass (capsule.ps, liquid_slider_hd.ps, liquid_glass.ps), физика верхнего селектора вкладок и единое оформление кнопок и диалогов\n• Раздельные живые переключатели новогоднего оформления: снег, гирлянда и новогодние шапки переключаются мгновенно без перезапуска лаунчера\n• Усилена безопасность загрузок: строгий контроль HTTPS на всей цепочке редиректов (DownloadHttps)"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.5.0",
                    Date = "2026-12-23",
                    Summary = "Ползунки настроек графики, цвет ползунков под тему и Liquid Glass ComboBox со стрелкой",
                    Details = "• Добавлены Liquid Glass v5 ползунки для плотности трафика, плотности толпы, дальности прорисовки и резкости апскейлера\n• Цвет полоски ползунков и переключателей автоматически совпадает с акцентом текущей темы лаунчера (красный в Новогодней теме и т.д.)\n• Исправлен символ «?» в выпадающих списках (заменён на чёткую векторную стрелку с поворотом) и добавлена полная оптика и iOS-анимации Liquid Glass v5 для ComboBox"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.4.0",
                    Date = "2026-12-23",
                    Summary = "Единый Liquid Glass v5 для всех кнопок, переключателей и ползунков",
                    Details = "• Все кнопки, переключатели (CheckBox) и ползунки (Slider) переведены на единую оптику и физику Liquid Glass v5 (шейдер ps_2_0, упругое iOS-сжатие и пружинный возврат BackEase, прозрачная преломляющая капля при нажатии и чёткий лёгкий fallback)"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.3.0",
                    Date = "2026-12-23",
                    Summary = "Liquid Glass v5 — оптический ползунок (ps_3_0), жест верхнего селектора и облегчённый fallback",
                    Details = "• Ползунок Liquid Glass v5: 48×29 белая непрозрачная капсула в покое → +20% прозрачное преломляющее стекло при нажатии/удержании, направленная деформация от скорости поверх увеличенного состояния, плавный доезд при клике по дорожке без телепорта и перелёта, точные края 0% и 100%\n• Жест перетаскивания верхнего селектора вкладок: капсула и пиктограмма становятся шире и ниже с упругим возвратом без обрезки по краям\n• Чёткий лёгкий fallback при отключённых эффектах или отсутствии шейдера"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.2.1",
                    Date = "2026-12-23",
                    Summary = "Исправлено скачивание обновлений (обход кэша манифеста и надёжный HTTPS-резерв)",
                    Details = "• Устранена ситуация, когда кнопка обновления сбрасывалась после проверки манифеста из-за кэша или уже обновлённого бинарника на диске\n• Добавлены заголовки no-cache, корректный перезапуск и резервное скачивание VIsion.exe по авторизованному HTTPS GitHub Release"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.2.0",
                    Date = "2026-12-23",
                    Summary = "VISION Monitor — реальный мониторинг сети (RTT, потери, джиттер) и оборудования (CPU, GPU, RAM, VRAM)",
                    Details = "• Новая вкладка VISION Monitor с живыми графиками за 60 сек / 5 мин, историей скачков и разрывов связи\n• Раздельное отображение ICMP RTT до ПК друга и подтверждённого игрового RTT (без подмены)\n• Реальные показатели CPU, GPU, RAM и VRAM через Win32 API и NVIDIA NVML без внедрения в процессы\n• Компактный отключаемый оверлей поверх игры с поддержкой Режима стримера"
                },
                new ReleaseNoteEntry
                {
                    Version = "3.1.1",
                    Date = "2026-12-23",
                    Summary = "Временно скрыта карточка эксклюзивного музыкального мода во вкладке «Моды»",
                    Details = "• Карточка «Spotify + Yandex Music + BassBoost» временно скрыта в UI (ассет и ресурсы сохранены внутри лаунчера)."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.1.0",
                    Date = "2026-12-23",
                    Summary = L.T("cl_310_sum"),
                    Details = L.T("cl_310_det")
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.8",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Плавный 60+ FPS снег и фикс иконки в превью панели задач",
                    Details = "Анимация снега переведена на VSync (CompositionTarget.Rendering) с GPU TranslateTransform без пересчёта layout; для окна лаунчера принудительно выставляются Win32 ICON_SMALL/ICON_BIG (16x16 и 32x32) из VI-иконки."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.7",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Сохранение всех переключателей и настроек при перезапуске",
                    Details = "Исправлен сброс World Sync, Ultrawide, Ping HUD, FPS, параметров хостинга (PvP, макс. игроков, World Sync, голосовой чат, порт/название/MOTD), всех опций ViceTwice (режим, IP, порт, огонь по своим, двери, следование машины, синхронизация мира) и автопоиска путей форков."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.6",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Автоподтверждение друзей после сброса базы",
                    Details = "Если один из игроков сбросил кэш/social-db.json и снова отправил заявку другу, у которого он уже в друзьях, лаунчер друга теперь автоматически подтверждает дружбу в ответ."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.5",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Инкрементальные обновления и единая иконка VIsion",
                    Details = "Автообновление теперь проверяет SHA-256 через update-manifest.json и скачивает только изменённые файлы вместо полного установщика на 35 МБ; для VIsion-Setup.exe установлена иконка VI без стрелки и добавлен сброс кэша иконок Windows."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.4",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Добавление друзей без Radmin VPN",
                    Details = "Заявки в друзья, принятие и удаление теперь доставляются через облачный HTTPS-ретранслятор (ntfy.sh) даже без включённого Radmin VPN или Tailscale, а P2P по локальной сети продолжает работать параллельно."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.3",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Исправлена иконка лаунчера VIsion",
                    Details = "Для VIsion.exe возвращена иконка лаунчера (VI без стрелки), а иконка установщика (V↓) оставлена только для VIsion-Setup.exe."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.2",
                    Date = "2026-12-23",
                    Source = "local",
                    Summary = "Переименование лаунчера и установщика в VIsion",
                    Details = "Исполняемые файлы переименованы в VIsion.exe и VIsion-Setup.exe, обновлены заголовки окон, путь установки по умолчанию и ссылки автообновления."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0.1",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Путь к папке лаунчера в Настройках",
                    Details = "Во вкладке «Настройки» добавлено поле с точным путём установки лаунчера и кнопками «Открыть» и «Копировать»."
                },
                new ReleaseNoteEntry
                {
                    Version = "3.0",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "VIsion Launcher 3.0 — большой релиз на новом репозитории",
                    Details = "Полностью обновлённый лаунчер VIsion 3.0: официальный репозиторий strogoplugg/VIsion, автообновление и скачивание релизов с нового репозитория (с автомиграцией со старого), поддержка Tailscale и Radmin VPN, ViceTwice 2P с прямым подключением, Split Screen, цвета окна компиляции шейдеров VODKA, MFG Unlocker и обновлённый дизайн."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.24",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Переезд автообновлений и релизов на репозиторий VIsion",
                    Details = "Основной репозиторий обновлений и релизов переключён на strogoplugg/VIsion."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.23",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Обновление интерфейса, инсталлятора, эффектов и Tailscale / ViceTwice",
                    Details = "Обновлены дизайн и эффекты лаунчера (Launcher.cs, Desktop211.cs, NewYearTheme.cs, capsule.hlsl), улучшен установщик Setup.cs с новой иконкой и ассетами, доработаны переводы I18n и логика CoopTailscale."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.22",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Точное определение активного VPN (Tailscale / Radmin)",
                    Details = "Учтено, что виртуальный адаптер Radmin остаётся активным в фоне при закрытом Radmin VPN: теперь проверяется реально запущенный клиент (tailscale-ipn / RvGUI), поэтому при закрытом Radmin и включённом Tailscale сразу показывается Tailscale."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.21",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Честный сетевой пинг (ICMP в приоритете) без фейковых значений",
                    Details = "Убрана подстановка фиктивного 1 мс и завышенные задержки UDP-опроса: теперь в первую очередь измеряется реальный системный ICMP-пинг (как в ping.exe, работает для Radmin, Tailscale и LAN), а устаревшие ответы при смене IP отбрасываются."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.20",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Вкладка Split Screen перенесена под «Играть вдвоем»",
                    Details = "В боковом меню вкладка Split Screen расположена сразу под «Играть вдвоем», все переходы между вкладками обновлены."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.19",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Исправлено переключение консоли Series X / Series S",
                    Details = "Выбор Series S / Series X во вкладке «Играть» теперь сразу сохраняется в конфиг лаунчера и в VODKA (launcher-config.json) и не сбрасывается обратно на Series X."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.18",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Динамическое отображение Radmin / Tailscale в боковой панели",
                    Details = "Индикатор IP и статуса в левом нижнем углу автоматически переключается между «Tailscale активен» (100.x.x.x), «Radmin P2P активен» (26.x.x.x) и «Локальная сеть (LAN)». Если активны оба VPN — переключение по ПКМ."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.17",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Глянцевый дизайн акцентных кнопок",
                    Details = "Все яркие акцентные кнопки («Играть сейчас», «Подключиться и играть», «Запустить GTA VI вдвоем», «Запустить сервер», «Пригласить» и др.) получили глянцевый стеклянный блик, объёмную тень и подсветку граней."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.16",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Исправлено название вкладки «Моды» в боковом меню",
                    Details = "Исправлен сдвиг индекса счётчика входящих заявок в друзья (_navLabels[4]), из-за которого плашка «Моды» переименовывалась в «Друзья»."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.15",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Прямое подключение к другу в ViceTwice через лаунчер",
                    Details = "Во вкладке «Играть вдвоем (ViceTwice)» и во вкладке «Друзья» добавлено прямое подключение к другу в 1 клик, а также отправка и принятие живых приглашений ViceTwice через верхний баннер лаунчера."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.14",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Поддержка Tailscale, вкладка «Играть вдвоем» (ViceTwice) и автоперенос .asi в plugins",
                    Details = "Добавлена отдельная карточка Tailscale VPN слева в разделе «Играть» (с поддержкой IP 100.x.x.x), новая вкладка «Играть вдвоем» под «Играть» с поддержкой ViceTwice v0.6.0 и золотой плашкой NEW (снята со Split Screen), а также автоматический перенос .asi файлов в папку plugins при добавлении модов."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.13",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Цвета окна компиляции шейдеров (VODKA) и полная синхронизация графики",
                    Details = "Добавлена настройка палитры и HEX-цветов окна компиляции шейдеров и оверлеев F9/F10 (LARP_OVERLAY_THEME), переключатель скрытия баннера компиляции, а также Ray Reconstruction, резкость апскейлера, Neural Rendering, HDR10 и расширенные настройки графики с двусторонней синхронизацией с VODKA."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.12",
                    Date = "2026-12-22",
                    Source = "local",
                    Summary = "Переключатель режимов снега: Обычный / Заснеженный / Метель",
                    Details = "В Настройках добавлен выбор интенсивности и физики снега (Обычный, Заснеженный с крупными хлопьями и глубокими сугробами, Метель с боковым ветром и порывами)."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.11",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "Встроен RTX MFG Unlocker из VODKA + отдельный переключатель",
                    Details = "MFGUnlocker.dll встроен в лаунчер (assets\\mfg) и вынесен отдельным переключателем во вкладке «Играть» для прямого включения/выключения Multi Frame Generation."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.4",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "100% нативные настройки графики и цветов из VODKA / форков",
                    Details = "Убран конфликтный перенос settings.ini в LARP_* переменные (который ломал значения 1 level down, 100%, 2x, boost, color_filter и ray_reconstruction); подключена папка shader-replace и полностью сохранены настройки VODKA launcher-config.json."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.2",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "❄ Новогоднее оформление (временно): снег, гирлянда, шары и шапки Санты",
                    Details = "Падающий снег на всех вкладках со скапливанием сугроба над нижней панелью, разноцветные ёлочные шары и мигающая гирлянда в шапке, красные шапки с помпонами на ярких кнопках, временная новогодняя тема лаунчера и профиля."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.1",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "Приоритет настроек графики напрямую из активного форка/лаунчера",
                    Details = "Убрана перезапись console, ultrawide и FPS поверх настроек VODKA / VIctory Bogdy / PengVIn / Larpcity; значения default/auto больше не ломают settings.ini."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.11.0", Date = "2026-12-21", Source = "local",
                    Summary=L.T("feature211_96"),
                    Details=L.T("feature211_97")
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.21",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "Исправлен поиск VIctory Bogdy и PengVIn + автообновление истории обновлений",
                    Details = "Улучшен автопоиск форков VIctory Bogdy (config.json, %LOCALAPPDATA%\\VIctoryBogdy, Downloads) и PengVIn; история обновлений теперь автоматически подтягивает заметки с GitHub при открытии Настроек."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.20",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "Эксклюзивный мод Spotify + Yandex Music + BassBoost (от hollyplugg)",
                    Details = "Встроен эксклюзивный музыкальный мод с золотой сияющей карточкой, арт-фоном GTA VI и полной локализацией RU/EN/UK."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.17",
                    Date = "2026-12-21",
                    Source = "local",
                    Summary = "Split Screen (Friendzone) + мгновенная загрузка шапок профилей",
                    Details = "Возвращён запуск Friendzone.exe с автоскачиванием; добавлен фоновый предзагрузчик шапок друзей и мгновенное обновление профиля из облака."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.13",
                    Date = "2026-12-20",
                    Source = "local",
                    Summary = "Поддержка форков VIctory Bogdy V2.7.0 и PengVIn + новый шрифт и иконка ReVI",
                    Details = "Добавлены новые форки с бейджем NEW в золотой обводке, векторная иконка ReVI в стиле GTA VI и шрифт GTA Russian с обводкой."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.4",
                    Date = "2026-12-20",
                    Source = "local",
                    Summary = "Надёжные обновления с GitHub и стабильный пинг",
                    Details = "Приоритет GitHub над Radmin P2P, увеличенные таймауты и прогресс скачивания; устранено пропадание пинга на «—» при скачках задержки."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.10.0",
                    Date = "2026-12-20",
                    Source = "local",
                    Summary = "Профили игроков, шапки, облачная синхронизация и редактор обрезки",
                    Details = "Синхронизация дизайна профиля без Radmin, встроенный просмотр профилей друзей, шапки 4:1 и Telegram-редактор обрезки с кнопкой «Изменить»."
                },
                new ReleaseNoteEntry
                {
                    Version = "2.9.0",
                    Date = "2026-12-20",
                    Source = "local",
                    Summary = L.T("cl_290_sum"),
                    Details = L.T("cl_290_det")
                },
                new ReleaseNoteEntry
                {
                    Version = "2.8.2",
                    Date = "2026-12-20",
                    Source = "local",
                    Summary = L.T("cl_282_sum"),
                    Details = L.T("cl_282_det")
                },
                new ReleaseNoteEntry
                {
                    Version = "2.8.0",
                    Date = "2026-12-19",
                    Source = "local",
                    Summary = L.T("cl_280_sum"),
                    Details = L.T("cl_280_det")
                },
                new ReleaseNoteEntry
                {
                    Version = "2.7.0",
                    Date = "2026-12-19",
                    Source = "local",
                    Summary = L.T("cl_270_sum"),
                    Details = L.T("cl_270_det")
                }
            };
        }

        public static List<ReleaseNoteEntry> FetchGitHubReleaseNotes(string repo, string currentVersion, out bool reachable, out string statusMsg)
        {
            reachable = false;
            statusMsg = "";
            var notes = new List<ReleaseNoteEntry>();
            if (string.IsNullOrWhiteSpace(repo))
            {
                statusMsg = L.T("diag_ver_norepo");
                return notes;
            }
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                ServicePointManager.Expect100Continue = false;
                string apiUrl = repo.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? repo
                    : "https://api.github.com/repos/" + repo.Trim('/') + "/releases";
                var req = (HttpWebRequest)WebRequest.Create(apiUrl);
                req.UserAgent = "ReVIved-Radmin-Launcher/" + currentVersion;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var js = new JavaScriptSerializer();
                    var parsed = js.DeserializeObject(sr.ReadToEnd());
                    var releases = new List<Dictionary<string, object>>();
                    if (parsed is object[])
                        foreach (var o in (object[])parsed) if (o is Dictionary<string, object>) releases.Add((Dictionary<string, object>)o);
                    else if (parsed is Dictionary<string, object>)
                        releases.Add((Dictionary<string, object>)parsed);

                    foreach (var d in releases.Take(5))
                    {
                        string name = d.ContainsKey("name") && d["name"] != null ? d["name"].ToString() : "";
                        string tag = d.ContainsKey("tag_name") && d["tag_name"] != null ? d["tag_name"].ToString() : "";
                        string body = d.ContainsKey("body") && d["body"] != null ? d["body"].ToString().Trim() : "";
                        string pub = d.ContainsKey("published_at") && d["published_at"] != null ? d["published_at"].ToString() : "";
                        if (pub.Length >= 10) pub = pub.Substring(0, 10);

                        var m = Regex.Match(tag + " " + name, @"v?(\d+\.\d+(?:\.\d+)?)");
                        string ver = m.Success ? m.Groups[1].Value : (string.IsNullOrEmpty(tag) ? name : tag);

                        if (body.Length > 800) body = body.Substring(0, 800) + "...";
                        notes.Add(new ReleaseNoteEntry
                        {
                            Version = ver,
                            Date = pub,
                            Source = "github",
                            Summary = string.IsNullOrEmpty(name) ? ("Release " + ver) : name,
                            Details = body
                        });
                    }
                    reachable = true;
                    statusMsg = "GitHub OK (" + notes.Count + ")";
                }
            }
            catch (Exception ex)
            {
                reachable = false;
                statusMsg = ex.Message;
            }
            return notes;
        }
    }

    /// <summary>
    /// Per-player control & character profile for local Split Screen.
    /// </summary>
    public class SplitControlProfile
    {
        public string PlayerName { get; set; }
        public string Character { get; set; }     // "jason" | "lucia" | "auto"
        public string Device { get; set; }        // "mnk" | "pad0" | "pad1" | "pad2" | "pad3"
        public string MenuKey { get; set; }       // e.g. "F8", "F9"
        public string PlayerListKey { get; set; } // e.g. "Z", "Tab"
        public string ChatKey { get; set; }       // e.g. "T", "Y"
        public string BindingsFile { get; set; }  // optional path for LARP_MNK_BINDINGS

        public SplitControlProfile()
        {
            PlayerName = "Player1";
            Character = "jason";
            Device = "mnk";
            MenuKey = "F8";
            PlayerListKey = "Z";
            ChatKey = "T";
            BindingsFile = "";
        }
    }

    public class CoopSaveSnapshotInfo
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public int FileCount { get; set; }
    }

    /// <summary>
    /// Helpers exclusively for local 2-player Split Screen (zero-ping 127.0.0.1 loopback,
    /// equal FPS pacing, character & control profiles, safe co-op saves with restore points,
    /// and XInput/readiness diagnostics). Does not affect normal Play/Host modes.
    /// </summary>
    public static class SplitScreenHelper
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [System.Runtime.InteropServices.DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState14(uint dwUserIndex, out XINPUT_STATE pState);

        [System.Runtime.InteropServices.DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState910(uint dwUserIndex, out XINPUT_STATE pState);

        public static List<int> DetectConnectedXInputPads()
        {
            var connected = new List<int>();
            for (uint i = 0; i < 4; i++)
            {
                try
                {
                    XINPUT_STATE st;
                    uint res;
                    try { res = XInputGetState14(i, out st); }
                    catch (DllNotFoundException) { res = XInputGetState910(i, out st); }
                    if (res == 0 /* ERROR_SUCCESS */)
                        connected.Add((int)i);
                }
                catch { }
            }
            return connected;
        }

        public static int FindFreeLocalUdpPort(int startPort = 7790, int endPort = 7810)
        {
            try
            {
                var used = new HashSet<int>(
                    IPGlobalProperties.GetIPGlobalProperties()
                        .GetActiveUdpListeners()
                        .Select(ep => ep.Port));
                for (int p = startPort; p <= endPort; p++)
                    if (!used.Contains(p)) return p;
            }
            catch { }
            return startPort;
        }

        public static bool IsUdpPortListening(int port)
        {
            try
            {
                return IPGlobalProperties.GetIPGlobalProperties()
                    .GetActiveUdpListeners()
                    .Any(ep => ep.Port == port);
            }
            catch { return false; }
        }

        public static string BuildLocalLoopbackToml(int port, string password)
        {
            Func<string, string> esc = s => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
            var sb = new StringBuilder();
            sb.AppendLine("# Generated by ReVIved Radmin Launcher (Split Screen Local Loopback - 0 ms)");
            sb.AppendLine("host = \"SplitHost\"");
            sb.AppendLine("port = " + port);
            sb.AppendLine("bind = \"127.0.0.1\"");
            sb.AppendLine("password = \"" + esc(password) + "\"");
            sb.AppendLine("max_players = 2");
            sb.AppendLine("experimental_players = false");
            sb.AppendLine("motd = \"Split Screen Local Co-op (127.0.0.1)\"");
            sb.AppendLine("ambient = false");
            sb.AppendLine("name = \"Split Screen Local\"");
            sb.AppendLine("lobby = \"local\"");
            sb.AppendLine("pvp = \"off\"");
            sb.AppendLine("voice = false");
            sb.AppendLine("list_key_file = \"\"");
            return sb.ToString();
        }

        public static string GetCoopSaveRoot(string dataDir)
        {
            string root = Path.Combine(dataDir, "split-coop-save");
            Directory.CreateDirectory(root);
            return root;
        }

        public static void CopySaveTreeSafe(string srcDir, string dstDir)
        {
            if (string.IsNullOrWhiteSpace(srcDir) || !Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);
            foreach (string dir in Directory.GetDirectories(srcDir, "*", SearchOption.AllDirectories))
            {
                string rel = dir.Substring(srcDir.Length).TrimStart('\\', '/');
                if (rel.IndexOf("temp", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                try { Directory.CreateDirectory(Path.Combine(dstDir, rel)); } catch { }
            }
            foreach (string file in Directory.GetFiles(srcDir, "*", SearchOption.AllDirectories))
            {
                string fn = Path.GetFileName(file);
                if (fn.Equals("nr-session.owner", StringComparison.OrdinalIgnoreCase) ||
                    fn.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) ||
                    fn.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) continue;
                string rel = file.Substring(srcDir.Length).TrimStart('\\', '/');
                if (rel.IndexOf("temp", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                try
                {
                    string dst = Path.Combine(dstDir, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(file, dst, true);
                }
                catch { }
            }
        }

        /// <summary>
        /// Creates a timestamped restore snapshot of the co-op session save (never touches solo save).
        /// Keeps up to 5 latest snapshots.
        /// </summary>
        public static CoopSaveSnapshotInfo CreateCoopSnapshot(string dataDir, string label = "")
        {
            return SafeSaveManager.CreateCoopSnapshotSafe(dataDir, label, false, null);
        }

        public static List<CoopSaveSnapshotInfo> ListCoopSnapshots(string dataDir)
        {
            var list = new List<CoopSaveSnapshotInfo>();
            string snapsRoot = Path.Combine(GetCoopSaveRoot(dataDir), "snapshots");
            if (!Directory.Exists(snapsRoot)) return list;
            foreach (string d in Directory.GetDirectories(snapsRoot).OrderByDescending(x => Path.GetFileName(x), StringComparer.OrdinalIgnoreCase))
            {
                if (Path.GetFileName(d).StartsWith(".", StringComparison.Ordinal)) continue;
                int cnt = 0;
                try { cnt = Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length; } catch { }
                list.Add(new CoopSaveSnapshotInfo { Name = Path.GetFileName(d), FullPath = d, FileCount = cnt });
            }
            return list;
        }

        /// <summary>
        /// Safely restores a co-op snapshot into p1 and p2 via SafeSaveManager
        /// (verifies source + SHA-256, stages copy, excludes selected snapshot from rotation, rolls back on error).
        /// Never touches the user's main solo save folder.
        /// </summary>
        public static bool RestoreCoopSnapshot(string dataDir, string snapshotPath)
        {
            var res = SafeSaveManager.RestoreCoopSnapshotSafe(dataDir, snapshotPath);
            return res != null && res.Ok;
        }

        /// <summary>
        /// Prepares isolated shared co-op save dirs (split-coop-save\p1 & p2) without overwriting solo save.
        /// Seeds from solo save only if co-op save does not exist yet (or forceImportFromSolo=true).
        /// </summary>
        public static void PrepareCoopSaveDirs(string dataDir, string soloDataDir, bool forceImportFromSolo, out string p1Out, out string p2Out)
        {
            string root = GetCoopSaveRoot(dataDir);
            p1Out = Path.Combine(root, "p1");
            p2Out = Path.Combine(root, "p2");
            Directory.CreateDirectory(p1Out);
            Directory.CreateDirectory(p2Out);

            bool p1Empty = Directory.GetFiles(p1Out, "*", SearchOption.AllDirectories).Length == 0;
            if (forceImportFromSolo && !p1Empty)
            {
                CreateCoopSnapshot(dataDir, "before-import");
                try { Directory.Delete(p1Out, true); } catch { }
                Directory.CreateDirectory(p1Out);
                p1Empty = true;
            }

            if (p1Empty && !string.IsNullOrWhiteSpace(soloDataDir) && Directory.Exists(soloDataDir))
            {
                CopySaveTreeSafe(soloDataDir, p1Out);
            }
            else if (!p1Empty)
            {
                CreateCoopSnapshot(dataDir, "auto");
            }

            // Mirror current co-op progress cleanly to Player 2 (no lock/owner file collision)
            CopySaveTreeSafe(p1Out, p2Out);
        }

        public static List<DiagnosticItem> RunSplitDiagnostics(
            string forkDir, string gameDir, string rootDir, string dataDir,
            SplitControlProfile p1, SplitControlProfile p2, bool localServerRunning, int activeSplitPort)
        {
            var items = new List<DiagnosticItem>();

            // 1) Game, fork & server readiness (reuse LauncherDiagnostics without duplicating logic)
            var filesDiag = LauncherDiagnostics.CheckLocalCompatibility(forkDir, gameDir, rootDir);
            string srvExe = Path.Combine(rootDir ?? "", "server", "revived-server.exe");
            if (!File.Exists(srvExe))
            {
                items.Add(new DiagnosticItem
                {
                    Name = "Готовность игры и сервера",
                    Status = DiagnosticStatus.Error,
                    Summary = "Не найден server\\revived-server.exe",
                    Reason = "Локальный сервер Split Screen отсутствует в папке лаунчера.",
                    Hint = "Переустановите лаунчер через Setup, чтобы восстановить папку server."
                });
            }
            else
            {
                filesDiag.Name = "Готовность игры и сервера";
                if (filesDiag.Status == DiagnosticStatus.Ok)
                    filesDiag.Summary += " + revived-server.exe OK";
                items.Add(filesDiag);
            }

            // 2) Local loopback connection (127.0.0.1)
            if (localServerRunning && IsUdpPortListening(activeSplitPort))
            {
                items.Add(new DiagnosticItem
                {
                    Name = "Локальное соединение (127.0.0.1)",
                    Status = DiagnosticStatus.Ok,
                    Summary = "Активен локальный сервер 127.0.0.1:" + activeSplitPort + " (0 мс)",
                    Reason = "Оба игрока подключаются локально без выхода в сеть.",
                    Hint = ""
                });
            }
            else
            {
                int freePort = FindFreeLocalUdpPort(7790, 7810);
                bool free = !IsUdpPortListening(freePort);
                items.Add(new DiagnosticItem
                {
                    Name = "Локальное соединение (127.0.0.1)",
                    Status = free ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
                    Summary = free ? ("Свободен локальный порт 127.0.0.1:" + freePort + " (готов к запуску, 0 мс)") : "Все порты 7790–7810 заняты",
                    Reason = free ? "Соединение между двумя окнами пойдёт через локальный loopback." : "Диапазон локальных UDP-портов занят другими процессами.",
                    Hint = free ? "" : "Закройте лишние копии revived-server.exe или освободите UDP-порт 7790."
                });
            }

            // 3) Input devices & simultaneous control conflict check
            var pads = DetectConnectedXInputPads();
            string padsLabel = pads.Count > 0
                ? ("Подключены XInput-геймпады: " + string.Join(", ", pads.Select(x => "#" + x)))
                : "XInput-геймпады не обнаружены";

            string d1 = (p1 != null ? p1.Device : "mnk") ?? "mnk";
            string d2 = (p2 != null ? p2.Device : "pad0") ?? "pad0";

            if (string.Equals(d1, d2, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new DiagnosticItem
                {
                    Name = "Устройства ввода и профили",
                    Status = DiagnosticStatus.Error,
                    Summary = "Конфликт: оба игрока выбрали одно устройство (" + d1.ToUpperInvariant() + ")",
                    Reason = "Два окна не смогут одновременно управляться с одного и того же устройства ввода.",
                    Hint = "Выберите разные устройства: например Игрок 1 = Клав.+Мышь, Игрок 2 = Геймпад #0 (или Геймпад #0 и Геймпад #1)."
                });
            }
            else
            {
                var missingPads = new List<string>();
                Action<string, string> chkPad = (who, dev) =>
                {
                    if (dev.StartsWith("pad", StringComparison.OrdinalIgnoreCase))
                    {
                        int idx;
                        if (int.TryParse(dev.Substring(3), out idx) && !pads.Contains(idx))
                            missingPads.Add(who + " (Геймпад #" + idx + ")");
                    }
                };
                chkPad("Игрок 1", d1);
                chkPad("Игрок 2", d2);

                if (missingPads.Count > 0)
                {
                    items.Add(new DiagnosticItem
                    {
                        Name = "Устройства ввода и профили",
                        Status = DiagnosticStatus.Warning,
                        Summary = "Не найден контроллер: " + string.Join(", ", missingPads) + " • " + padsLabel,
                        Reason = "Выбранный XInput-геймпад сейчас не подключён или работает не в режиме XInput (для DualSense/DualShock может требоваться XInput-режим).",
                        Hint = "Подключите геймпад по USB/Bluetooth до запуска игры и нажмите «Проверить готовность»."
                    });
                }
                else
                {
                    items.Add(new DiagnosticItem
                    {
                        Name = "Устройства ввода и профили",
                        Status = DiagnosticStatus.Ok,
                        Summary = "Без конфликтов: P1=" + d1.ToUpperInvariant() + ", P2=" + d2.ToUpperInvariant() + " • " + padsLabel,
                        Reason = "Оба игрока используют разные устройства и могут управлять персонажами одновременно.",
                        Hint = ""
                    });
                }
            }

            // 4) Shared co-op save & restore points
            string p1Coop = Path.Combine(GetCoopSaveRoot(dataDir), "p1");
            int coopFiles = Directory.Exists(p1Coop) ? Directory.GetFiles(p1Coop, "*", SearchOption.AllDirectories).Length : 0;
            var snaps = ListCoopSnapshots(dataDir);
            items.Add(new DiagnosticItem
            {
                Name = "Общий прогресс и сохранения",
                Status = DiagnosticStatus.Ok,
                Summary = coopFiles > 0
                    ? ("Изолированный кооп-сейв готов (" + coopFiles + " файлов) • Точек восстановления: " + snaps.Count)
                    : "Будет создан изолированный кооп-сейв при первом запуске (основной сейв не перезаписывается)",
                Reason = "Совместная сессия хранится отдельно в split-coop-save и автоматически создаёт точку восстановления перед запуском.",
                Hint = ""
            });

            return items;
        }

        public static Dictionary<string, string> BuildSplitInstanceEnv(
            int rw, int rh, int fps,
            string serverAddr, string playerName, string password,
            string splitInputMode, string presetsPath, string sessionDir,
            string dataDir, string cacheDir, string noSdlDir, string forkDir,
            SplitControlProfile profile = null)
        {
            int tickHz = Math.Max(30, Math.Min(60, fps));
            var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            env["LARP_DATA_DIR"] = dataDir;
            env["LARP_CACHE_DIR"] = cacheDir;
            env["LARP_DLSS_PATH"] = Path.Combine(forkDir, "dlss");
            env["LARP_STREAMLINE_DIR"] = Path.Combine(forkDir, "streamline");
            if (Directory.Exists(Path.Combine(forkDir, "fsr"))) env["LARP_FSR_PATH"] = Path.Combine(forkDir, "fsr");
            if (Directory.Exists(Path.Combine(forkDir, "xess"))) env["LARP_XESS_PATH"] = Path.Combine(forkDir, "xess");

            // Use XInput (disable SDL controller hijack) so revived-0.1.173-lan.dll routes REVIVED_PAD natively
            env["LARP_SDL_PATH"] = noSdlDir;
            env["LARP_SDL"] = "0";
            env["LARP_DS_SDL"] = "0";

            // Equal FPS & borderless windowed rendering for both split-screen windows
            env["LARP_DISPLAY_MODE"] = "windowed";
            env["LARP_BORDERLESS_EXACT"] = "0";
            env["LARP_RESOLUTION"] = rw + "x" + rh;
            env["LARP_FRAME_RATE"] = fps.ToString();
            env["LARP_VSYNC"] = "0";
            env["LARP_REFLEX_CPU_SLEEP"] = "0";
            env["LARP_ULTRAWIDE"] = ((double)rw / rh > 1.95) ? "1" : "0";

            string dev = (profile != null && !string.IsNullOrWhiteSpace(profile.Device)) ? profile.Device : splitInputMode;
            if (dev == "mnk")
            {
                env["LARP_MNK"] = "1";
                env["LARP_PROMPTS"] = "pc";
                env["REVIVED_PAD"] = "none";
                env["REVIVED_AUTO_START"] = "1";
                if (profile != null && !string.IsNullOrWhiteSpace(profile.BindingsFile) && File.Exists(profile.BindingsFile))
                    env["LARP_MNK_BINDINGS"] = profile.BindingsFile;
            }
            else if (dev != null && dev.StartsWith("pad", StringComparison.OrdinalIgnoreCase))
            {
                string padIdx = dev.Substring(3);
                if (string.IsNullOrEmpty(padIdx)) padIdx = "0";
                env["LARP_MNK"] = "0";
                env["LARP_PROMPTS"] = "xbox";
                env["REVIVED_PAD"] = padIdx;
                env["REVIVED_AUTO_START"] = "1";
            }
            else
            {
                env["LARP_PROMPTS"] = "auto";
                env["REVIVED_AUTO_START"] = "1";
            }

            // Character identity & per-player hotkeys
            if (profile != null)
            {
                string ch = (profile.Character ?? "").Trim().ToLowerInvariant();
                if (ch == "jason" || ch == "lucia")
                    env["REVIVED_CHARACTER"] = ch;
                if (!string.IsNullOrWhiteSpace(profile.MenuKey))
                    env["REVIVED_MENU_KEY_NAME"] = profile.MenuKey.Trim();
                if (!string.IsNullOrWhiteSpace(profile.PlayerListKey))
                    env["REVIVED_PLAYERLIST_KEY"] = profile.PlayerListKey.Trim();
                if (!string.IsNullOrWhiteSpace(profile.ChatKey))
                    env["REVIVED_CHAT_KEY"] = profile.ChatKey.Trim();
            }

            // Local shared-world sync with minimal latency (frame-locked loopback ticks)
            env["REVIVED_ENABLED"] = "1";
            env["REVIVED_PUPPETS"] = "1";
            env["REVIVED_DEDICATED"] = "1";
            env["REVIVED_OVERLAY"] = "0";
            env["REVIVED_GAME_THREAD"] = "0";
            env["REVIVED_SERVER"] = serverAddr;
            env["REVIVED_NAME"] = playerName;
            env["REVIVED_PASSWORD"] = password ?? "";
            env["REVIVED_TICK_HZ"] = tickHz.ToString();
            env["REVIVED_TICK_ON_FRAME"] = "1";
            env["REVIVED_CLOCK_SYNC"] = "1";
            env["REVIVED_WEATHER_SYNC"] = "1";
            env["REVIVED_AMBIENT"] = "0";
            env["REVIVED_AMBIENT_PEDS"] = "0";
            env["REVIVED_CAR_GUARD"] = "1";
            env["REVIVED_NO_SHUFFLE"] = "1";
            if (!string.IsNullOrEmpty(presetsPath) && File.Exists(presetsPath))
                env["REVIVED_PRESETS"] = presetsPath;
            env["REVIVED_LOG"] = Path.Combine(sessionDir, playerName + ".log");
            env["REVIVED_CLIENT_STATUS"] = Path.Combine(sessionDir, playerName + "_status.json");

            return env;
        }
    }
}
