using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ReVIvedRadmin;

namespace LiquidGlassCapture
{
    class Program
    {
        static void Pump(Dispatcher d, int ms)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end)
            {
                d.Invoke(DispatcherPriority.Background, new Action(() => { }));
                Thread.Sleep(16);
            }
        }

        static void SaveVisualPng(FrameworkElement elem, string outPath)
        {
            elem.UpdateLayout();
            int w = Math.Max(2, ((int)Math.Round(elem.ActualWidth)) & ~1);
            int h = Math.Max(2, ((int)Math.Round(elem.ActualHeight)) & ~1);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(elem);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var fs = File.Create(outPath)) enc.Save(fs);
        }

        static void ExpandGraphicsExpander(DependencyObject root)
        {
            if (root == null) return;
            var exp = root as Expander;
            if (exp != null) exp.IsExpanded = true;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
                ExpandGraphicsExpander(VisualTreeHelper.GetChild(root, i));
        }

        [STAThread]
        static void Main(string[] args)
        {
            string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs", "screenshots");
            string framesDir = Path.Combine(outDir, "_anim_frames");
            if (Directory.Exists(framesDir)) Directory.Delete(framesDir, true);
            Directory.CreateDirectory(framesDir);

            string fakeData = Path.Combine(Path.GetTempPath(), "vision-lg-capture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(fakeData);

            try
            {
                if (!LiquidGlassEffect.IsShaderAvailable)
                    throw new Exception("liquid_glass.ps shader resource failed to load!");
                Console.WriteLine("[PASS] LiquidGlassEffect ps_3_0 shader loaded from embedded resource");

                var cfgStore = new AtomicConfigStore<LauncherConfig>(Path.Combine(fakeData, "launcher-config.json"));
                cfgStore.Save(new LauncherConfig
                {
                    Language = "ru",
                    LastJoinHost = "100.64.10.25",
                    LastJoinPort = 7777,
                    LastSessionName = "Vice Squad Co-op",
                    LastSessionHost = "100.64.10.25",
                    LastSessionPort = 7777,
                    LastSessionUtc = DateTime.UtcNow.AddHours(-1).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    EnableNewYearDecor = true,
                    EnableNewYearSnow = true,
                    LowEffectsMode = false
                });
                Environment.SetEnvironmentVariable("VISION_DATA_DIR", fakeData);

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var win = new MainWindow();
                win.Width = 1280;
                win.Height = 720;
                win.Left = -32000;
                win.Top = -32000;
                win.ShowActivated = false;
                win.Show();
                Pump(win.Dispatcher, 2200);

                var selectPage = typeof(MainWindow).GetMethod("SelectPage", BindingFlags.NonPublic | BindingFlags.Instance);
                var pageHost = (ContentControl)typeof(MainWindow).GetField("_pageHost", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win);

                // 1. Play tab scrolled down to show Liquid Glass TextBox, ComboBox, iOS Toggle CheckBoxes, and untouched Buttons
                selectPage.Invoke(win, new object[] { 0 });
                Pump(win.Dispatcher, 300);
                var sv0 = pageHost.Content as ScrollViewer;
                if (sv0 != null) sv0.ScrollToVerticalOffset(360);
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "lg_01_play_controls.png"));

                // Record 90 frames (3 seconds @ 30fps) toggling CheckBoxes on Play tab to show iOS droplet glide + stretch!
                var chkUw = typeof(MainWindow).GetField("_joinUltrawide", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win) as CheckBox;
                var chkHud = typeof(MainWindow).GetField("_joinPingHud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win) as CheckBox;
                var chkWs = typeof(MainWindow).GetField("_joinAmbient", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win) as CheckBox;
                var chkMfg = typeof(MainWindow).GetField("_joinMfgUnlocker", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win) as CheckBox;

                for (int f = 0; f < 90; f++)
                {
                    if (f == 12 && chkUw != null) chkUw.IsChecked = !(chkUw.IsChecked == true);
                    if (f == 28 && chkHud != null) chkHud.IsChecked = !(chkHud.IsChecked == true);
                    if (f == 44 && chkWs != null) chkWs.IsChecked = !(chkWs.IsChecked == true);
                    if (f == 60 && chkMfg != null) chkMfg.IsChecked = !(chkMfg.IsChecked == true);
                    if (f == 74 && chkUw != null) chkUw.IsChecked = !(chkUw.IsChecked == true);

                    win.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    Thread.Sleep(24);
                    SaveVisualPng(win, Path.Combine(framesDir, string.Format("frame_{0:D4}.png", f)));
                }

                // 2. Account tab — Profile Privacy (Liquid Glass RadioButtons + CheckBox toggle)
                selectPage.Invoke(win, new object[] { 6 });
                Pump(win.Dispatcher, 300);
                var sv6 = pageHost.Content as ScrollViewer;
                if (sv6 != null) sv6.ScrollToEnd();
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "lg_02_account_radios.png"));

                // 3. Settings tab — Appearance & Startup (iOS toggles, ComboBoxes, LowEffectsMode)
                selectPage.Invoke(win, new object[] { 7 });
                Pump(win.Dispatcher, 300);
                var sv7 = pageHost.Content as ScrollViewer;
                if (sv7 != null) sv7.ScrollToVerticalOffset(620);
                Pump(win.Dispatcher, 350);
                SaveVisualPng(win, Path.Combine(outDir, "lg_03_settings_toggles.png"));

                // 3b. Expand Graphics settings & capture ComboBoxes + theme-colored Sliders
                if (sv7 != null)
                {
                    ExpandGraphicsExpander(sv7);
                    Pump(win.Dispatcher, 350);
                    sv7.ScrollToVerticalOffset(1050);
                    Pump(win.Dispatcher, 350);
                    SaveVisualPng(win, Path.Combine(outDir, "lg_04_graphics_sliders.png"));
                }

                // 4. Verify LowEffectsMode toggle + minimize pause
                LiquidGlassEngine.LowEffectsMode = true;
                Pump(win.Dispatcher, 150);
                LiquidGlassEngine.LowEffectsMode = false;
                win.WindowState = WindowState.Minimized;
                Pump(win.Dispatcher, 200);
                if (!LiquidGlassEngine.IsWindowPaused)
                    throw new Exception("LiquidGlassEngine.IsWindowPaused must be true when minimized!");
                Console.WriteLine("[PASS] LowEffectsMode & minimize pause verified");

                win.Close();
                app.Shutdown();
            }
            finally
            {
                try { if (Directory.Exists(fakeData)) Directory.Delete(fakeData, true); } catch { }
            }
        }
    }
}
