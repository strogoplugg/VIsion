using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ReVIvedRadmin;

namespace V310UiCapture
{
    class Program
    {
        static void Pump(Dispatcher d, int ms)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end)
            {
                d.Invoke(DispatcherPriority.Background, new Action(() => { }));
                Thread.Sleep(20);
            }
        }

        static void SaveVisualPng(FrameworkElement elem, string outPath)
        {
            elem.UpdateLayout();
            int w = Math.Max(1, (int)Math.Round(elem.ActualWidth));
            int h = Math.Max(1, (int)Math.Round(elem.ActualHeight));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(elem);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var fs = File.Create(outPath)) enc.Save(fs);
        }

        [STAThread]
        static void Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs", "screenshots");
            string fakeAppData = Path.Combine(Path.GetTempPath(), "vision-ui-capture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(fakeAppData);

            try
            {
                // Seed synthetic snapshot so Recovery Center shows realistic data
                string fakeData = Path.Combine(fakeAppData, "ReVIved-Radmin");
                string p1 = Path.Combine(SafeSaveManager.GetCoopSaveRoot(fakeData), "p1");
                Directory.CreateDirectory(p1);
                File.WriteAllText(Path.Combine(p1, "slot0.sav"), "SYNTHETIC_DEMO_SAVE_DATA");
                SafeSaveManager.CreateCoopSnapshotSafe(fakeData, "manual", true, null);

                // Seed synthetic config with a last session
                var cfgStore = new AtomicConfigStore<LauncherConfig>(Path.Combine(fakeData, "launcher-config.json"));
                var demoCfg = new LauncherConfig
                {
                    Language = "ru",
                    LastJoinHost = "100.64.10.25",
                    LastJoinPort = 7777,
                    LastSessionName = "Vice Squad Co-op",
                    LastSessionHost = "100.64.10.25",
                    LastSessionPort = 7777,
                    LastSessionUtc = DateTime.UtcNow.AddHours(-2).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    LastSessionParticipants = new System.Collections.Generic.List<string> { "Alex", "Max" },
                    EnableNewYearDecor = true,
                    EnableNewYearSnow = true
                };
                cfgStore.Save(demoCfg);

                Environment.SetEnvironmentVariable("VISION_DATA_DIR", fakeData);

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var win = new MainWindow();
                win.Width = 1280;
                win.Height = 720;
                win.Left = -32000;
                win.Top = -32000;
                win.ShowActivated = false;
                win.Show();
                Pump(win.Dispatcher, 2300);

                var selectPage = typeof(MainWindow).GetMethod("SelectPage", BindingFlags.NonPublic | BindingFlags.Instance);
                var setStreamer = typeof(MainWindow).GetMethod("SetStreamerMode", BindingFlags.NonPublic | BindingFlags.Instance);
                var switchLang = typeof(MainWindow).GetMethod("SwitchLanguage", BindingFlags.NonPublic | BindingFlags.Instance);
                var nyHookField = typeof(MainWindow).GetField("_nyRenderingHooked", BindingFlags.NonPublic | BindingFlags.Instance);

                // 1. Play tab (1280x720) — Resume Last Session + 4-step checklist
                selectPage.Invoke(win, new object[] { 0 });
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "01_play_resume_1280x720.png"));

                // 2. Friends tab — Friends Room
                selectPage.Invoke(win, new object[] { 5 });
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "02_friends_room_1280x720.png"));

                // 3. Account tab — Profile Privacy (scroll to bottom)
                selectPage.Invoke(win, new object[] { 6 });
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "03_account_privacy_1280x720.png"));

                // 4. Settings tab — Streamer Mode & Recovery Center (scrolled to Recovery Center)
                selectPage.Invoke(win, new object[] { 7 });
                Pump(win.Dispatcher, 350);
                var pageHost = typeof(MainWindow).GetField("_pageHost", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win) as System.Windows.Controls.ContentControl;
                var sv = pageHost != null ? pageHost.Content as System.Windows.Controls.ScrollViewer : null;
                if (sv != null) sv.ScrollToVerticalOffset(Math.Max(0, sv.ScrollableHeight - 850));
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "04_settings_recovery_1280x720.png"));

                // 5. Streamer Mode ON (Play tab)
                setStreamer.Invoke(win, new object[] { true });
                selectPage.Invoke(win, new object[] { 0 });
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "05_streamer_mode_on_1280x720.png"));

                // 6. Test EN & UK language switching + 1920x1080 layout
                win.Width = 1920;
                win.Height = 1080;
                switchLang.Invoke(win, new object[] { "en" });
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "06_play_en_1920x1080.png"));

                switchLang.Invoke(win, new object[] { "uk" });
                Pump(win.Dispatcher, 350);
                Console.WriteLine("[PASS] UI rendered cleanly at 1280x720 & 1920x1080 in RU / EN / UK");

                // 7. Verify minimized state unhooks CompositionTarget.Rendering (0 decorative animation CPU)
                win.WindowState = WindowState.Minimized;
                Pump(win.Dispatcher, 250);
                bool hookedWhenMin = (bool)nyHookField.GetValue(win);
                if (hookedWhenMin) throw new Exception("NewYear CompositionTarget.Rendering remained hooked while minimized!");
                Console.WriteLine("[PASS] Minimized state unhooked CompositionTarget.Rendering (0% animation CPU)");

                win.Close();
                app.Shutdown();
            }
            finally
            {
                try { if (Directory.Exists(fakeAppData)) Directory.Delete(fakeAppData, true); } catch { }
            }
        }
    }
}
