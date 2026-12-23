using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using ReVIvedRadmin;

namespace V310Tests
{
    public class TestConfig
    {
        public string LastJoinHost { get; set; }
        public int LastJoinPort { get; set; }
        public bool StreamerMode { get; set; }
    }

    class Program
    {
        private static int _passed = 0;
        private static int _failed = 0;

        static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception("ASSERT FAILED: " + message);
        }

        static void RunTest(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
            finally
            {
                SafeSaveManager.TestCopyFaultHook = null;
                SafeSaveManager.TestAvailableDiskBytesProvider = null;
                TransactionalUpdater.TestDownloadHandler = null;
                TransactionalUpdater.TestSignatureVerifier = null;
                TransactionalUpdater.TestApplyFaultHook = null;
            }
        }

        static string MakeTempDir(string tag)
        {
            string d = Path.Combine(Path.GetTempPath(), "vision-v310-test-" + tag + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static void Cleanup(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        static byte[] MakeFakePe(int sizeBytes)
        {
            byte[] b = new byte[Math.Max(20480, sizeBytes)];
            b[0] = 0x4D; // 'M'
            b[1] = 0x5A; // 'Z'
            for (int i = 2; i < b.Length; i++) b[i] = (byte)((i * 31) & 0xFF);
            return b;
        }

        static void Main(string[] args)
        {
            Console.WriteLine("=== VISION Launcher v3.1.0 Automated Test Suite ===");

            // TEST 1: Create 5 synthetic snapshots and restore the OLDEST without data loss
            RunTest("P0-Save-1: 5 snapshots -> restore OLDEST without rotation loss & SHA-256 verified", () =>
            {
                string tmp = MakeTempDir("snap5");
                try
                {
                    string root = SafeSaveManager.GetCoopSaveRoot(tmp);
                    string p1 = Path.Combine(root, "p1");
                    string p2 = Path.Combine(root, "p2");
                    Directory.CreateDirectory(p1);
                    Directory.CreateDirectory(p2);

                    var createdPaths = new List<string>();
                    for (int i = 1; i <= 5; i++)
                    {
                        File.WriteAllText(Path.Combine(p1, "slot0.sav"), "SAVE_STATE_" + i, Encoding.UTF8);
                        File.WriteAllText(Path.Combine(p1, "meta.bin"), "META_" + i, Encoding.UTF8);
                        Thread.Sleep(25);
                        var snap = SafeSaveManager.CreateCoopSnapshotSafe(tmp, "s" + i, false, null);
                        Assert(snap != null && Directory.Exists(snap.FullPath), "Snapshot " + i + " should exist");
                        createdPaths.Add(snap.FullPath);
                    }

                    // Overwrite live saves with state 6
                    File.WriteAllText(Path.Combine(p1, "slot0.sav"), "CURRENT_LIVE_6", Encoding.UTF8);
                    File.WriteAllText(Path.Combine(p2, "slot0.sav"), "CURRENT_LIVE_6", Encoding.UTF8);

                    string oldest = createdPaths[0];
                    Assert(Directory.Exists(oldest), "Oldest snapshot must exist before restore");

                    var res = SafeSaveManager.RestoreCoopSnapshotSafe(tmp, oldest);
                    Assert(res.Ok, "Restore of oldest snapshot must succeed: " + res.Error);
                    Assert(res.FilesRestored == 2, "Expected 2 files restored, got " + res.FilesRestored);
                    Assert(Directory.Exists(oldest), "Oldest snapshot must NOT be deleted by pre-restore rotation");
                    Assert(!string.IsNullOrEmpty(res.PreRestoreBackupPath) && Directory.Exists(res.PreRestoreBackupPath), "Protected pre-restore backup must be created");
                    Assert(File.ReadAllText(Path.Combine(p1, "slot0.sav"), Encoding.UTF8) == "SAVE_STATE_1", "P1 must match oldest snapshot");
                    Assert(File.ReadAllText(Path.Combine(p2, "slot0.sav"), Encoding.UTF8) == "SAVE_STATE_1", "P2 must match oldest snapshot");
                    Assert(File.ReadAllText(Path.Combine(res.PreRestoreBackupPath, "slot0.sav"), Encoding.UTF8) == "CURRENT_LIVE_6", "Pre-restore backup must preserve live state 6");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 2: Simulate copy failure during restore -> live saves preserved
            RunTest("P0-Save-2: Copy fault injection -> error reported, live saves untouched", () =>
            {
                string tmp = MakeTempDir("snapfault");
                try
                {
                    string root = SafeSaveManager.GetCoopSaveRoot(tmp);
                    string p1 = Path.Combine(root, "p1");
                    string p2 = Path.Combine(root, "p2");
                    Directory.CreateDirectory(p1);
                    Directory.CreateDirectory(p2);
                    File.WriteAllText(Path.Combine(p1, "slot0.sav"), "SNAP_DATA", Encoding.UTF8);
                    var snap = SafeSaveManager.CreateCoopSnapshotSafe(tmp, "s1", false, null);

                    File.WriteAllText(Path.Combine(p1, "slot0.sav"), "LIVE_DATA_SAFE", Encoding.UTF8);
                    File.WriteAllText(Path.Combine(p2, "slot0.sav"), "LIVE_DATA_SAFE", Encoding.UTF8);

                    SafeSaveManager.TestCopyFaultHook = (src, dst) =>
                    {
                        throw new IOException("Simulated I/O read/write failure");
                    };

                    var res = SafeSaveManager.RestoreCoopSnapshotSafe(tmp, snap.FullPath);
                    Assert(!res.Ok, "Restore MUST fail on copy error");
                    Assert(File.ReadAllText(Path.Combine(p1, "slot0.sav"), Encoding.UTF8) == "LIVE_DATA_SAFE", "Live P1 must remain intact");
                    Assert(File.ReadAllText(Path.Combine(p2, "slot0.sav"), Encoding.UTF8) == "LIVE_DATA_SAFE", "Live P2 must remain intact");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 3: Simulate insufficient disk space -> rejected cleanly
            RunTest("P0-Save-3: Low disk space -> rejected before touching live saves", () =>
            {
                string tmp = MakeTempDir("snapspace");
                try
                {
                    string root = SafeSaveManager.GetCoopSaveRoot(tmp);
                    string p1 = Path.Combine(root, "p1");
                    Directory.CreateDirectory(p1);
                    File.WriteAllText(Path.Combine(p1, "slot0.sav"), "SNAP_DATA", Encoding.UTF8);
                    var snap = SafeSaveManager.CreateCoopSnapshotSafe(tmp, "s1", false, null);

                    File.WriteAllText(Path.Combine(p1, "slot0.sav"), "LIVE_OK", Encoding.UTF8);
                    SafeSaveManager.TestAvailableDiskBytesProvider = _ => 1024; // Only 1 KB free

                    var res = SafeSaveManager.RestoreCoopSnapshotSafe(tmp, snap.FullPath);
                    Assert(!res.Ok, "Restore must fail when disk space is insufficient");
                    Assert(res.Error.IndexOf("места", StringComparison.OrdinalIgnoreCase) >= 0, "Error must mention disk space");
                    Assert(File.ReadAllText(Path.Combine(p1, "slot0.sav"), Encoding.UTF8) == "LIVE_OK", "Live P1 must remain untouched");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 4: Atomic config save, unchanged skip, corrupted JSON detection & recovery
            RunTest("P0-Config: Atomic save, no-op skip when unchanged, corrupted JSON detection & backup restore", () =>
            {
                string tmp = MakeTempDir("cfg");
                try
                {
                    string cfgPath = Path.Combine(tmp, "launcher-config.json");
                    var store = new AtomicConfigStore<TestConfig>(cfgPath);

                    var cfg = new TestConfig { LastJoinHost = "100.64.0.10", LastJoinPort = 7777, StreamerMode = true };
                    var s1 = store.Save(cfg);
                    Assert(s1.Ok && !s1.SkippedUnchanged, "First save should write file");

                    var s2 = store.Save(cfg);
                    Assert(s2.Ok && s2.SkippedUnchanged, "Second identical save must skip disk write");

                    // Modify and save again so .bak is guaranteed valid
                    cfg.LastJoinPort = 7778;
                    var s3 = store.Save(cfg);
                    Assert(s3.Ok && !s3.SkippedUnchanged, "Modified save should write file");
                    Assert(File.Exists(store.BackupPath), "Backup .bak file must exist");

                    // Corrupt primary JSON
                    File.WriteAllText(cfgPath, "{ BROKEN_JSON !!!", Encoding.UTF8);

                    var store2 = new AtomicConfigStore<TestConfig>(cfgPath);
                    var loaded = store2.Load();
                    Assert(loaded.Corrupted, "Load must flag corrupted JSON instead of silently resetting");
                    Assert(loaded.BackupAvailable, "Load must report valid backup available");

                    var restored = store2.RestoreFromBackup();
                    Assert(restored.LoadedFromPrimary, "RestoreFromBackup must succeed");
                    Assert(restored.Config.LastJoinHost == "100.64.0.10", "Restored config must match last known-good host");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 5: Reject untrusted LAN P2P EXE URLs & accept authorized GitHub HTTPS URLs
            RunTest("P0-Updater-1: Reject LAN/HTTP URLs, accept authorized GitHub HTTPS URLs", () =>
            {
                Assert(!TransactionalUpdater.IsAuthorizedUpdateUrl("http://26.10.20.30:7778/api/update/launcher.exe", "strogoplugg/VIsion"), "Must reject Radmin P2P HTTP EXE");
                Assert(!TransactionalUpdater.IsAuthorizedUpdateUrl("http://192.168.1.50/VIsion.exe", "strogoplugg/VIsion"), "Must reject LAN HTTP EXE");
                Assert(!TransactionalUpdater.IsAuthorizedUpdateUrl("https://evil.example.com/VIsion.exe", "strogoplugg/VIsion"), "Must reject unknown domain");
                Assert(!TransactionalUpdater.IsAuthorizedUpdateUrl("https://github.com/otheruser/VIsion/releases/download/VIsion/VIsion.exe", "strogoplugg/VIsion"), "Must reject other GitHub repo");
                Assert(TransactionalUpdater.IsAuthorizedUpdateUrl("https://github.com/strogoplugg/VIsion/releases/download/VIsion/VIsion.exe", "strogoplugg/VIsion"), "Must allow official GitHub release");
                Assert(TransactionalUpdater.IsAuthorizedUpdateUrl("https://raw.githubusercontent.com/strogoplugg/VIsion/main/assets/test.txt", "strogoplugg/VIsion"), "Must allow official raw asset");
            });

            // TEST 6: Transactional update interruption (cancel) & apply rollback
            RunTest("P0-Updater-2: Interrupted update & apply-phase failure roll back cleanly", () =>
            {
                string tmp = MakeTempDir("upd");
                try
                {
                    string installDir = Path.Combine(tmp, "install");
                    string dataDir = Path.Combine(tmp, "data");
                    Directory.CreateDirectory(installDir);
                    Directory.CreateDirectory(dataDir);
                    Directory.CreateDirectory(Path.Combine(installDir, "assets"));

                    string curExe = Path.Combine(installDir, "VIsion.exe");
                    File.WriteAllBytes(curExe, MakeFakePe(24000));
                    string assetA = Path.Combine(installDir, "assets", "a.txt");
                    string assetB = Path.Combine(installDir, "assets", "b.txt");
                    File.WriteAllText(assetA, "OLD_A", Encoding.UTF8);
                    File.WriteAllText(assetB, "OLD_B", Encoding.UTF8);

                    string tmpNewA = Path.Combine(tmp, "newA.txt");
                    string tmpNewB = Path.Combine(tmp, "newB.txt");
                    File.WriteAllText(tmpNewA, "NEW_A_310", Encoding.UTF8);
                    File.WriteAllText(tmpNewB, "NEW_B_310", Encoding.UTF8);

                    var manifest = new UpdateManifest
                    {
                        Version = "3.1.0",
                        Files = new List<UpdateManifestFile>
                        {
                            new UpdateManifestFile { Path = "assets/a.txt", Sha256 = SafeSaveManager.ComputeFileSha256Strict(tmpNewA), Size = 9, Url = "https://raw.githubusercontent.com/strogoplugg/VIsion/main/assets/a.txt" },
                            new UpdateManifestFile { Path = "assets/b.txt", Sha256 = SafeSaveManager.ComputeFileSha256Strict(tmpNewB), Size = 9, Url = "https://raw.githubusercontent.com/strogoplugg/VIsion/main/assets/b.txt" }
                        }
                    };

                    // 6a. Cancel mid-download on second file -> live files untouched!
                    var cts = new CancellationTokenSource();
                    TransactionalUpdater.TestDownloadHandler = (url, dst, ct, prog) =>
                    {
                        if (url.EndsWith("b.txt")) { cts.Cancel(); ct.ThrowIfCancellationRequested(); }
                        File.Copy(tmpNewA, dst, true);
                        return true;
                    };
                    var cancelRes = TransactionalUpdater.ApplyManifestTransactionally(installDir, curExe, dataDir, "strogoplugg/VIsion", manifest, "{}", cts.Token, null);
                    Assert(!cancelRes.Ok && cancelRes.Cancelled, "Cancelled update must report Cancelled=true");
                    Assert(File.ReadAllText(assetA, Encoding.UTF8) == "OLD_A", "Asset A must remain OLD_A after cancel");
                    Assert(File.ReadAllText(assetB, Encoding.UTF8) == "OLD_B", "Asset B must remain OLD_B after cancel");

                    // 6b. Download succeeds, but apply fails on second file -> first file ROLLED BACK!
                    TransactionalUpdater.TestDownloadHandler = (url, dst, ct, prog) =>
                    {
                        File.Copy(url.EndsWith("a.txt") ? tmpNewA : tmpNewB, dst, true);
                        return true;
                    };
                    TransactionalUpdater.TestApplyFaultHook = (src, dst) =>
                    {
                        if (dst.EndsWith("b.txt", StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Simulated locked file on b.txt");
                    };
                    var rbRes = TransactionalUpdater.ApplyManifestTransactionally(installDir, curExe, dataDir, "strogoplugg/VIsion", manifest, "{}", CancellationToken.None, null);
                    Assert(!rbRes.Ok && rbRes.RolledBack, "Apply failure must trigger full rollback");
                    Assert(File.ReadAllText(assetA, Encoding.UTF8) == "OLD_A", "Asset A must be rolled back to OLD_A");
                    Assert(File.ReadAllText(assetB, Encoding.UTF8) == "OLD_B", "Asset B must remain OLD_B");
                    Assert(File.Exists(rbRes.JournalPath), "Update journal log must be written");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 7: Diagnostics — PC reachable + Hub OK, game service unavailable/unconfirmed -> NEVER green!
            RunTest("P1-Diag: PC reachable while game service unavailable/unconfirmed -> never false green", () =>
            {
                var repUnavail = ConnectionDiagnosticsService.EvaluateTargetHost("100.64.10.20", 7777, true, 12, "", true, false);
                Assert(repUnavail.HostReachable == DiagnosticStatus.Ok, "Host should be reachable");
                Assert(repUnavail.ServiceResponding == DiagnosticStatus.Ok, "Launcher service should be responding");
                Assert(repUnavail.GameConnectionConfirmed == DiagnosticStatus.Error, "Game connection must be Error");
                Assert(repUnavail.OverallStatus != DiagnosticStatus.Ok, "Overall MUST NOT be green when game service is down");

                var repUnchecked = ConnectionDiagnosticsService.EvaluateTargetHost("100.64.10.20", 7777, true, 12, "", true, null);
                Assert(repUnchecked.GameConnectionConfirmed == DiagnosticStatus.Unchecked, "Game connection must be Unchecked when unsupported");
                Assert(repUnchecked.OverallStatus != DiagnosticStatus.Ok, "Overall MUST NOT be green when game connection is Unchecked");
            });

            // TEST 8: Preflight checklist — all 4 prerequisites done, game not started -> ReadyToLaunch = true
            RunTest("P1-Checklist: All 4 prerequisites met, game not running -> Ready to launch", () =>
            {
                var pre = ConnectionDiagnosticsService.EvaluatePreflight(true, true, true, true, false);
                Assert(pre.CompletedCount == 4 && pre.TotalCount == 4, "Expected 4/4 prerequisites");
                Assert(pre.ReadyToLaunch, "Must be ReadyToLaunch even when game is not running");
                Assert(!pre.GameRunning, "GameRunning must be tracked separately");
            });

            // TEST 9: Streamer mode & Safe Issue Report redaction
            RunTest("Feature-C: Streamer Mode & Safe Issue Report redact IPs, paths, tokens & passwords", () =>
            {
                Assert(StreamerPrivacyService.MaskIp("Host 26.144.88.12:7777", true) == "Host ***.***.***.***", "IPv4+port must be masked");
                Assert(StreamerPrivacyService.MaskPath(@"C:\Users\SecretUser\AppData\Local\VIsion", true) == @"C:\Users\<USER>\AppData\Local\VIsion", "User path must be masked");

                string report = StreamerPrivacyService.BuildSafeIssueReport(
                    "3.1.0",
                    "Windows 11",
                    "This PC: 100.64.12.34, Host: 26.11.22.33",
                    "Error connecting to 26.11.22.33:7777",
                    new[] {
                        @"Loaded config from C:\Users\SecretUser\AppData\Roaming\ReVIved-Radmin\launcher-config.json",
                        "Auth header token=ghp_1234567890abcdefghij1234567890 password=MySecretPassword!"
                    });

                Assert(!report.Contains("SecretUser"), "Report must not leak Windows username");
                Assert(!report.Contains("26.11.22.33"), "Report must not leak Radmin IP");
                Assert(!report.Contains("100.64.12.34"), "Report must not leak Tailscale IP");
                Assert(!report.Contains("ghp_1234567890"), "Report must not leak GitHub token");
                Assert(!report.Contains("MySecretPassword"), "Report must not leak password");
                Assert(report.Contains("v3.1.0"), "Report must contain version");
            });

            // TEST 10: Friends Room mismatch detection & Profile Privacy defaults
            RunTest("Feature-A & E: Friends Room version/network mismatch & Profile Privacy default local", () =>
            {
                var friends = new List<FriendInfo>
                {
                    new FriendInfo { Username = "alex", DisplayName = "Alex", Status = "online", PeerIp = "26.5.5.5" }
                };
                var peers = new List<DiscoveredPeer>
                {
                    new DiscoveredPeer { Username = "alex", AppVersion = "3.0.8", Ip = "26.5.5.5" }
                };
                var eval = FriendsRoomService.EvaluateRoom("me", "Me", "3.1.0", "100.64.1.2", false, "26.5.5.5", 7777, false, "Default", friends, peers);
                Assert(!eval.AllReady, "Room must flag mismatches");
                Assert(eval.Mismatches.Count >= 2, "Must detect both version mismatch (3.0.8 vs 3.1.0) and network mismatch (Tailscale vs Radmin)");

                // Verify Profile Privacy defaults
                string tmp = MakeTempDir("priv");
                try
                {
                    var svc = new SocialService(tmp, "127.0.0.1");
                    Assert(!svc.IsPublicProfileEnabled, "Profile must default to local (not public)");
                    Assert(!svc.AllowExternalImageUpload, "External CDN image upload must be disabled by default");
                }
                finally { Cleanup(tmp); }
            });

            // TEST 11: Localization RU / EN / UK completeness
            RunTest("P1-I18n: All new v3.1.0 keys exist in RU, EN, and UK", () =>
            {
                string[] keys = new[]
                {
                    "net_host_addr", "net_this_pc", "net_host_net", "diag_host_ok", "diag_svc_ok",
                    "diag_game_confirmed", "chk_ready_launch", "room_title", "resume_title",
                    "streamer_toggle", "report_preview", "recovery_title", "privacy_title"
                };
                foreach (string lang in new[] { "ru", "en", "uk" })
                {
                    L.Lang = lang;
                    foreach (string k in keys)
                    {
                        string v = L.T(k);
                        Assert(!string.IsNullOrWhiteSpace(v) && v != k, "Missing translation for " + k + " in " + lang);
                    }
                }
            });

            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine("TOTAL: " + _passed + " passed, " + _failed + " failed.");
            Environment.Exit(_failed == 0 ? 0 : 1);
        }
    }
}
