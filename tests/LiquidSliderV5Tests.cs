using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ReVIvedRadmin;

namespace LiquidSliderV5Tests
{
    class Program
    {
        static int _passed = 0, _failed = 0;

        static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("ASSERT FAILED: " + msg);
        }

        static void Run(string name, Action body)
        {
            try { body(); _passed++; Console.WriteLine("[PASS] " + name); }
            catch (Exception ex) { _failed++; Console.WriteLine("[FAIL] " + name + " -> " + ex.Message); }
        }

        static void Pump(Dispatcher d, int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(Math.Max(16, ms)), DispatcherPriority.Background, (s, e) =>
            {
                ((DispatcherTimer)s).Stop();
                frame.Continue = false;
            }, d);
            timer.Start();
            Dispatcher.PushFrame(frame);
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

        [STAThread]
        static void Main(string[] args)
        {
            Console.WriteLine("=== VISION Liquid Glass v5 WPF Verification Suite ===");

            string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs", "screenshots");
            string framesDir = Path.Combine(outDir, "_v5_frames");
            if (Directory.Exists(framesDir)) Directory.Delete(framesDir, true);
            Directory.CreateDirectory(framesDir);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(LiquidGlassEngine.BuildLiquidGlassControlsDictionary());
            LiquidGlassEngine.EnsureInitialized();

            // Host window using VISION's exact dark emerald surface + real Slider controls
            var hostWin = new Window
            {
                Width = 520, Height = 280,
                Left = -32000, Top = -32000,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Background = new SolidColorBrush(Color.FromRgb(10, 32, 23))
            };
            var root = new StackPanel { Margin = new Thickness(34, 24, 34, 24) };
            var lblTitle = new TextBlock { Text = "VISION Liquid Glass v5 — Real WPF Slider", Foreground = Brushes.White, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) };
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = 50, Width = 420 };
            var sliderZero = new Slider { Minimum = 0, Maximum = 100, Value = 0, Width = 420, Margin = new Thickness(0, 10, 0, 0) };
            var sliderFull = new Slider { Minimum = 0, Maximum = 100, Value = 100, Width = 420, Margin = new Thickness(0, 10, 0, 0) };
            root.Children.Add(lblTitle);
            root.Children.Add(slider);
            root.Children.Add(sliderZero);
            root.Children.Add(sliderFull);
            hostWin.Content = root;
            hostWin.Show();
            Pump(hostWin.Dispatcher, 250);

            var surf = slider.Template.FindName("PART_LiquidSurface", slider) as LiquidSliderSurface;
            var surfZero = sliderZero.Template.FindName("PART_LiquidSurface", sliderZero) as LiquidSliderSurface;
            var surfFull = sliderFull.Template.FindName("PART_LiquidSurface", sliderFull) as LiquidSliderSurface;

            var fHeld = typeof(LiquidSliderSurface).GetField("_held", BindingFlags.NonPublic | BindingFlags.Instance);
            var fMode = typeof(LiquidSliderSurface).GetField("_pointerMode", BindingFlags.NonPublic | BindingFlags.Instance);
            var fVel = typeof(LiquidSliderSurface).GetField("_velocity", BindingFlags.NonPublic | BindingFlags.Instance);
            var fLastMot = typeof(LiquidSliderSurface).GetField("_lastMotionMs", BindingFlags.NonPublic | BindingFlags.Instance);
            var fClock = typeof(LiquidSliderSurface).GetField("_clock", BindingFlags.NonPublic | BindingFlags.Instance);
            var mContact = typeof(LiquidSliderSurface).GetMethod("SetMaterialContact", BindingFlags.NonPublic | BindingFlags.Instance);

            // TEST 1: Shader loaded & idle opaque 48x29 capsule (focus alone does NOT activate glass)
            Run("V5-1: Shader loaded, idle opaque 48x29 capsule, Tab-focus does NOT activate glass", () =>
            {
                Assert(LiquidSliderCapsuleEffect.IsShaderAvailable, "liquid_slider_capsule.ps must load");
                Assert(surf != null && !surf.IsUsingShaderFallback, "Slider must use GPU ps_3_0 shader when LowEffectsMode=false");
                slider.Focus();
                Pump(hostWin.Dispatcher, 120);
                Assert(Math.Abs(surf.HalfWidth - 24.0) < 0.2 && Math.Abs(surf.HalfHeight - 14.5) < 0.2,
                    "Resting capsule must be 48x29 (half 24x14.5), got " + (surf.HalfWidth * 2) + "x" + (surf.HalfHeight * 2));
                Assert(surf.Clarity == 0.0, "Focus alone must NOT activate glass (clarity must stay 0)");
                SaveVisualPng(hostWin, Path.Combine(outDir, "v5_01_slider_idle.png"));
            });

            // TEST 2: Hold stationary WITHOUT movement -> +20% scale on both axes + transparent refracting glass
            Run("V5-2: Hold stationary without movement -> +20% scale on both axes & clarity=1", () =>
            {
                fHeld.SetValue(surf, true);
                fMode.SetValue(surf, "thumb");
                mContact.Invoke(surf, null);
                Pump(hostWin.Dispatcher, 220);
                Assert(surf.Clarity > 0.95, "Clarity must reach ~1.0 when held, got " + surf.Clarity);
                Assert(surf.HalfWidth > 28.0 && surf.HalfHeight > 17.0,
                    "Capsule must enlarge ~20% on both axes (expected >28x17 half), got " + surf.HalfWidth + "x" + surf.HalfHeight);
                SaveVisualPng(hostWin, Path.Combine(outDir, "v5_02_slider_pressed_glass.png"));
            });

            // TEST 3: Velocity deformation layered ON TOP of 1.20x held scale (never shrinks below resting size)
            Run("V5-3: Fast drag velocity deformation layers on top of +20% held scale", () =>
            {
                var sw = (System.Diagnostics.Stopwatch)fClock.GetValue(surf);
                fMode.SetValue(surf, "drag");
                for (int i = 0; i < 6; i++)
                {
                    fVel.SetValue(surf, i < 3 ? 0.95 : -0.95);
                    fLastMot.SetValue(surf, sw.Elapsed.TotalMilliseconds);
                    slider.Value = i < 3 ? (50 + i * 10) : (70 - (i - 2) * 10);
                    surf.StepSimulation(sw.Elapsed.TotalMilliseconds);
                    Assert(surf.HalfHeight > 15.0, "Capsule height during fast drag must stay larger than resting 14.5, got " + surf.HalfHeight);
                }
                surf.ReleaseAllContact();
                Pump(hostWin.Dispatcher, 240);
                Assert(surf.Clarity < 0.05 && Math.Abs(surf.HalfWidth - 24.0) < 0.5, "Release must restore opaque white & 48x29");
            });

            // TEST 4: Distant rail tap -> semantic Value updates immediately ONCE, DisplayFraction glides smoothly without overshoot
            Run("V5-4: Distant rail tap -> single ValueChanged, smooth monotonic glide without teleport/overshoot", () =>
            {
                slider.Value = 10;
                Pump(hostWin.Dispatcher, 100);
                int changes = 0;
                RoutedPropertyChangedEventHandler<double> onCh = (s, e) => changes++;
                slider.ValueChanged += onCh;
                try
                {
                    fHeld.SetValue(surf, true);
                    fMode.SetValue(surf, "rail");
                    mContact.Invoke(surf, null);
                    slider.Value = 90; // semantic updates immediately!
                    Assert(changes == 1, "ValueChanged must fire exactly once, fired " + changes);
                    Assert(surf.SemanticFraction > 0.89, "SemanticFraction must be 0.90 immediately");
                    Assert(surf.DisplayFraction < 0.5, "DisplayFraction must NOT teleport immediately on rail tap, got " + surf.DisplayFraction);

                    // Release pointer while gliding -> must keep gliding smoothly to 0.90 without overshoot!
                    surf.ReleasePointer(false);
                    double prev = surf.DisplayFraction;
                    for (int k = 0; k < 20; k++)
                    {
                        Pump(hostWin.Dispatcher, 25);
                        double cur = surf.DisplayFraction;
                        Assert(cur >= prev - 0.0001 && cur <= 0.9001, "Monotonic glide without overshoot violated: prev=" + prev + " cur=" + cur);
                        prev = cur;
                    }
                    Assert(Math.Abs(surf.DisplayFraction - 0.90) < 0.01, "Glide must reach target 0.90, got " + surf.DisplayFraction);
                }
                finally { slider.ValueChanged -= onCh; }
            });

            // TEST 5: Endpoints 0% (no blue) and 100% (full right edge, no gray tail)
            Run("V5-5: Endpoints 0% (no blue fill) and 100% (full right edge, no gray tail)", () =>
            {
                Assert(surfZero.FillVisibility == 0.0, "At 0%, FillVisibility must be 0 (no blue), got " + surfZero.FillVisibility);
                double fullRailW = sliderFull.ActualWidth;
                Assert(surfFull.FillEndX >= fullRailW - 1.0, "At 100%, FillEndX must reach right edge (" + fullRailW + "), got " + surfFull.FillEndX);
                SaveVisualPng(hostWin, Path.Combine(outDir, "v5_03_slider_endpoints.png"));
            });

            // TEST 6: LowEffectsMode fallback & instant position update
            Run("V5-6: LowEffectsMode switches to lightweight fallback & updates immediately", () =>
            {
                LiquidGlassEngine.LowEffectsMode = true;
                surf.SyncShaderMode();
                Assert(surf.IsUsingShaderFallback, "LowEffectsMode must activate lightweight fallback");
                slider.Value = 35;
                Assert(Math.Abs(surf.DisplayFraction - 0.35) < 0.001, "Reduced motion must update DisplayFraction immediately");
                LiquidGlassEngine.LowEffectsMode = false;
                surf.SyncShaderMode();
            });

            // Record 75 frames (2.5s @ 30fps) of real WPF Slider transition (press -> glass morph -> drag -> rail tap -> release)
            slider.Value = 20;
            Pump(hostWin.Dispatcher, 180);
            var swAnim = (System.Diagnostics.Stopwatch)fClock.GetValue(surf);
            for (int f = 0; f < 75; f++)
            {
                if (f == 8) { fHeld.SetValue(surf, true); fMode.SetValue(surf, "thumb"); mContact.Invoke(surf, null); }
                if (f >= 18 && f <= 36)
                {
                    fMode.SetValue(surf, "drag");
                    fVel.SetValue(surf, 0.75);
                    fLastMot.SetValue(surf, swAnim.Elapsed.TotalMilliseconds);
                    slider.Value = 20 + (f - 18) * 3.5;
                }
                if (f == 42) { surf.ReleasePointer(false); }
                if (f == 52) { fHeld.SetValue(surf, true); fMode.SetValue(surf, "rail"); mContact.Invoke(surf, null); slider.Value = 25; }
                if (f == 55) { surf.ReleasePointer(false); }
                surf.StepSimulation(swAnim.Elapsed.TotalMilliseconds);
                hostWin.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                Thread.Sleep(24);
                SaveVisualPng(hostWin, Path.Combine(framesDir, string.Format("frame_{0:D4}.png", f)));
            }

            // TEST 7: MainWindow tab navigation & optional top tab drag gesture
            Run("V5-7: MainWindow navigation & Liquid Glass controls initialize cleanly", () =>
            {
                string fakeData = Path.Combine(Path.GetTempPath(), "vision-v5-tab-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(fakeData);
                try
                {
                    Environment.SetEnvironmentVariable("VISION_DATA_DIR", fakeData);
                    var win = new MainWindow { Width = 1280, Height = 720, Left = -32000, Top = -32000, ShowActivated = false };
                    win.Show();
                    Pump(win.Dispatcher, 400);

                    var beginDrop = typeof(MainWindow).GetMethod("BeginDrop", BindingFlags.NonPublic | BindingFlags.Instance);
                    var slideDrop = typeof(MainWindow).GetMethod("SlideDrop", BindingFlags.NonPublic | BindingFlags.Instance);
                    var endDrop = typeof(MainWindow).GetMethod("EndDrop", BindingFlags.NonPublic | BindingFlags.Instance);
                    var sqField = typeof(MainWindow).GetField("_tabSqueeze", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (beginDrop != null && slideDrop != null && endDrop != null && sqField != null && sqField.GetValue(win) is ScaleTransform)
                    {
                        var sq = (ScaleTransform)sqField.GetValue(win);
                        beginDrop.Invoke(win, new object[] { 80.0 });
                        slideDrop.Invoke(win, new object[] { 240.0 });
                        Assert(sq.ScaleX > 1.03 && sq.ScaleY < 0.97, "Top tab drag must widen (ScaleX>1) and flatten (ScaleY<1), got " + sq.ScaleX + "x" + sq.ScaleY);
                        endDrop.Invoke(win, new object[] { 240.0, false });
                    }
                    else
                    {
                        var selectPage = typeof(MainWindow).GetMethod("SelectPage", BindingFlags.NonPublic | BindingFlags.Instance);
                        var navBtns = (System.Collections.IList)typeof(MainWindow).GetField("_navButtons", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win);
                        Assert(selectPage != null && navBtns != null && navBtns.Count >= 8, "MainWindow must expose SelectPage and 8 nav tabs");
                        for (int i = 0; i < navBtns.Count; i++)
                        {
                            selectPage.Invoke(win, new object[] { i });
                            Pump(win.Dispatcher, 30);
                        }
                    }
                    win.Close();
                }
                finally { try { if (Directory.Exists(fakeData)) Directory.Delete(fakeData, true); } catch { } }
            });

            hostWin.Close();
            app.Shutdown();

            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine("LIQUID GLASS V5 TESTS: " + _passed + " passed, " + _failed + " failed.");
            Environment.Exit(_failed == 0 ? 0 : 1);
        }
    }
}
