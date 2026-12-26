using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ReVIvedRadmin
{
    public partial class MainWindow
    {
        private class SnowFlakeItem
        {
            public Ellipse Shape;
            public TranslateTransform Transform;
            public double X, Y, Size, SpeedY, DriftAmp, Phase, PhaseSpeed;
        }

        private class SnowBurstParticle
        {
            public Ellipse Shape;
            public TranslateTransform Transform;
            public double X, Y, Vx, Vy, Alpha, Decay;
        }

        private bool _nyRenderingHooked;
        private bool _nyOverlayAttached;
        private bool _nyLifecycleHooked;
        private System.Diagnostics.Stopwatch _nyWatch;
        private double _nyLastMs;
        private double _nyTimeSec;
        private double _nyGarlandAccumMs;
        private double _nyDriftAccumMs;
        private int _nyGarlandPhase;
        private bool _nyDriftDirty;
        private Canvas _snowCanvas;
        private Canvas _snowDriftCanvas;
        private System.Windows.Shapes.Path _snowDriftPath;
        private System.Windows.Shapes.Path _snowDriftRimPath;
        private TranslateTransform _snowShakeTransform;
        private int _snowShakeFrames;
        private Canvas _garlandCanvas;
        private readonly List<SnowFlakeItem> _snowFlakes = new List<SnowFlakeItem>();
        private SnowFlakeState[] _rustFlakes;
        private ulong _rustSnowSeed = 0x517CC1B727220A95UL;
        private readonly List<SnowBurstParticle> _snowBurst = new List<SnowBurstParticle>();
        private readonly List<Ellipse> _garlandBulbs = new List<Ellipse>();
        private readonly Random _nyRng = new Random();
        private double[] _snowBins;
        private double[] _snowBias;
        private int _nyTickCount;

        private bool IsNewYearSnowActive()
        {
            return _cfg != null && _cfg.EnableNewYearSnow;
        }

        private bool IsNewYearGarlandActive()
        {
            return _cfg != null && _cfg.UiTheme == "Новогодняя" && _cfg.EnableNewYearGarland;
        }

        private bool IsNewYearHatsActive()
        {
            return _cfg != null && _cfg.UiTheme == "Новогодняя" && _cfg.EnableNewYearHats;
        }

        private void StopNewYearAnimations()
        {
            _nyOverlayAttached = false;
            if (_nyRenderingHooked)
            {
                try { CompositionTarget.Rendering -= OnNewYearRendering; } catch { }
                _nyRenderingHooked = false;
            }
            if (_nyWatch != null)
            {
                try { _nyWatch.Stop(); } catch { }
                _nyWatch = null;
            }
            _snowFlakes.Clear();
            _snowBurst.Clear();
            _garlandBulbs.Clear();
            _snowShakeFrames = 0;
            _nyDriftDirty = false;
        }

        private void SyncNewYearRenderingState()
        {
            LiquidGlassEngine.IsWindowPaused = !IsVisible || WindowState == WindowState.Minimized;
            bool shouldRun = _nyOverlayAttached && IsVisible && WindowState != WindowState.Minimized && (IsNewYearSnowActive() || IsNewYearGarlandActive());
            if (shouldRun)
            {
                if (_nyWatch == null) _nyWatch = System.Diagnostics.Stopwatch.StartNew();
                else if (!_nyWatch.IsRunning) _nyWatch.Start();
                _nyLastMs = _nyWatch.Elapsed.TotalMilliseconds;
                if (!_nyRenderingHooked)
                {
                    CompositionTarget.Rendering += OnNewYearRendering;
                    _nyRenderingHooked = true;
                }
            }
            else
            {
                if (_nyRenderingHooked)
                {
                    try { CompositionTarget.Rendering -= OnNewYearRendering; } catch { }
                    _nyRenderingHooked = false;
                }
                if (_nyWatch != null && _nyWatch.IsRunning)
                {
                    try { _nyWatch.Stop(); } catch { }
                }
            }
        }

        /// <summary>
        /// Builds the festive top title-bar garland (twinkling bulbs + hanging colorful Christmas baubles).
        /// Sits safely in the gap between the left brand mark and right language/window buttons.
        /// </summary>
        private Canvas BuildNewYearTopGarland()
        {
            var canvas = new Canvas
            {
                Height = 76,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsHitTestVisible = false,
                ClipToBounds = false
            };
            Panel.SetZIndex(canvas, 90);
            _garlandCanvas = canvas;
            canvas.SizeChanged += (s, e) => RebuildGarlandVisuals();
            canvas.Loaded += (s, e) => RebuildGarlandVisuals();
            return canvas;
        }

        private void RebuildGarlandVisuals()
        {
            if (_garlandCanvas == null) return;
            _garlandCanvas.Children.Clear();
            _garlandBulbs.Clear();


            double totalW = _garlandCanvas.ActualWidth;
            if (totalW < 520) return;

            // Keep clear of "/// ReVIved Radmin Launcher v2.x" on the left and "RU EN UA | - [] X" on the right
            double startX = 330;
            double endX = totalW - 383;
            if (endX - startX < 140) return;

            double span = endX - startX;
            int swags = Math.Max(3, Math.Min(7, (int)(span / 120.0)));
            double segW = span / swags;

            // 1) Draped dark pine-green wire along the top bar
            var wireGeo = new PathGeometry();
            var wireFig = new PathFigure { StartPoint = new Point(startX, 3) };
            for (int i = 0; i < swags; i++)
            {
                double x0 = startX + i * segW;
                double x1 = x0 + segW;
                double xm = (x0 + x1) * 0.5;
                wireFig.Segments.Add(new QuadraticBezierSegment(new Point(xm, 22), new Point(x1, 3), true));
            }
            wireGeo.Figures.Add(wireFig);
            wireGeo.Freeze();

            _garlandCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = wireGeo,
                Stroke = Hex("#284B3E"),
                StrokeThickness = 2.0,
                IsHitTestVisible = false
            });

            Color[] bulbColors = {
                Color.FromRgb(255, 75, 110),   // Ruby Red
                Color.FromRgb(255, 213, 106),  // Warm Gold
                Color.FromRgb(92, 238, 255),   // Frost Cyan
                Color.FromRgb(82, 242, 157),   // Emerald
                Color.FromRgb(201, 139, 255),  // Violet
                Color.FromRgb(255, 148, 77)    // Tangerine
            };

            // 2) Twinkling fairy lights along the garland curve
            int bulbsPerSwag = 4;
            int bulbIdx = 0;
            for (int i = 0; i < swags; i++)
            {
                double x0 = startX + i * segW;
                double x1 = x0 + segW;
                double xm = (x0 + x1) * 0.5;
                for (int j = 1; j <= bulbsPerSwag; j++)
                {
                    double t = (double)j / (bulbsPerSwag + 1);
                    // Quadratic Bezier point at t
                    double omt = 1.0 - t;
                    double bx = omt * omt * x0 + 2 * omt * t * xm + t * t * x1;
                    double by = omt * omt * 3 + 2 * omt * t * 22 + t * t * 3;
                    Color c = bulbColors[bulbIdx % bulbColors.Length];
                    bulbIdx++;

                    var glow = new DropShadowEffect { Color = c, BlurRadius = 9, ShadowDepth = 0, Opacity = 0.9 };
                    glow.Freeze();
                    var bulb = new Ellipse
                    {
                        Width = 6.5,
                        Height = 8.5,
                        Fill = new SolidColorBrush(c),
                        Effect = glow,
                        Opacity = (bulbIdx % 2 == 0) ? 1.0 : 0.65,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(bulb, bx - 3.25);
                    Canvas.SetTop(bulb, by + 1);
                    _garlandCanvas.Children.Add(bulb);
                    _garlandBulbs.Add(bulb);
                }
            }

            // 3) Hanging glossy colorful Christmas baubles suspended below the garland
            Color[][] baublePalettes = {
                new[] { Color.FromRgb(255, 150, 175), Color.FromRgb(225, 29, 72),  Color.FromRgb(136, 19, 55) },  // Red
                new[] { Color.FromRgb(255, 244, 180), Color.FromRgb(245, 158, 11), Color.FromRgb(146, 64, 14) },  // Gold
                new[] { Color.FromRgb(186, 245, 255), Color.FromRgb(14, 165, 233), Color.FromRgb(12, 74, 110) },  // Ice Blue
                new[] { Color.FromRgb(167, 243, 208), Color.FromRgb(16, 185, 129), Color.FromRgb(6, 78, 59) },    // Emerald
                new[] { Color.FromRgb(233, 213, 255), Color.FromRgb(168, 85, 247), Color.FromRgb(88, 28, 135) },  // Purple
                new[] { Color.FromRgb(255, 204, 229), Color.FromRgb(236, 72, 153), Color.FromRgb(131, 24, 67) }   // Pink
            };

            double[] dropPattern = { 24, 34, 20, 38, 26, 32, 22 };
            double[] sizePattern = { 16, 19, 15, 20, 16, 18, 15 };

            int baubleCount = Math.Max(4, Math.Min(9, swags + 2));
            for (int k = 0; k < baubleCount; k++)
            {
                double frac = (k + 0.5) / baubleCount;
                double bx = startX + frac * span;
                // Compute garland Y at bx
                double localPos = (bx - startX) / segW;
                int segIdx = Math.Min(swags - 1, (int)Math.Floor(localPos));
                double t = localPos - segIdx;
                double omt = 1.0 - t;
                double topY = omt * omt * 3 + 2 * omt * t * 22 + t * t * 3;

                double drop = dropPattern[k % dropPattern.Length];
                double sz = sizePattern[k % sizePattern.Length];
                double ballTop = topY + drop;

                // Thin gold hanging thread
                var thread = new Line
                {
                    X1 = bx, Y1 = topY + 1,
                    X2 = bx, Y2 = ballTop + 1,
                    Stroke = Hex("#AAFFD56A"),
                    StrokeThickness = 1.0,
                    IsHitTestVisible = false
                };
                _garlandCanvas.Children.Add(thread);

                // Small gold ornament cap
                var cap = new Rectangle
                {
                    Width = 5,
                    Height = 3.5,
                    RadiusX = 1,
                    RadiusY = 1,
                    Fill = Hex("#FFD56A"),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cap, bx - 2.5);
                Canvas.SetTop(cap, ballTop - 2);
                _garlandCanvas.Children.Add(cap);

                // Glossy 3D bauble sphere
                var pal = baublePalettes[k % baublePalettes.Length];
                var rg = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.32, 0.28),
                    Center = new Point(0.45, 0.45),
                    RadiusX = 0.6,
                    RadiusY = 0.6
                };
                rg.GradientStops.Add(new GradientStop(pal[0], 0.0));
                rg.GradientStops.Add(new GradientStop(pal[1], 0.48));
                rg.GradientStops.Add(new GradientStop(pal[2], 1.0));
                rg.Freeze();

                var ballGlow = new DropShadowEffect { Color = pal[1], BlurRadius = 8, ShadowDepth = 0, Opacity = 0.55 };
                ballGlow.Freeze();

                var ball = new Ellipse
                {
                    Width = sz,
                    Height = sz,
                    Fill = rg,
                    Effect = ballGlow,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(ball, bx - sz * 0.5);
                Canvas.SetTop(ball, ballTop);
                _garlandCanvas.Children.Add(ball);
            }
        }

        /// <summary>
        /// Creates the falling snow overlay + bottom accumulating snowdrift sitting right above the footer.
        /// </summary>
        // Hidden keeps the existing geometry and layout, including the current drift.
        private void UpdateHatVisibility()
        {
            var resources = Application.Current.Resources;
            var value = IsNewYearHatsActive() ? Visibility.Visible : Visibility.Hidden;
            if (!Equals(resources["VisionHatVisibility"], value))
                resources["VisionHatVisibility"] = value;
        }

        private void ApplyDecorationVisibility()
        {
            _snowCanvas.Visibility = _snowDriftCanvas.Visibility =
                IsNewYearSnowActive() ? Visibility.Visible : Visibility.Hidden;
            _garlandCanvas.Visibility = IsNewYearGarlandActive() ? Visibility.Visible : Visibility.Hidden;
            UpdateHatVisibility();
            if (IsNewYearSnowActive() && _snowBins == null) ApplySnowModeLive();
            SyncNewYearRenderingState();
        }

        private DispatcherTimer _decorationSave;
        private void QueueDecorationSave()
        {
            if (_decorationSave == null)
            {
                _decorationSave = new DispatcherTimer(DispatcherPriority.Background) {
                    Interval = TimeSpan.FromMilliseconds(350)
                };
                _decorationSave.Tick += (s,e) => FlushDecorationSave();
                Closing += (s,e) => FlushDecorationSave();
            }
            _decorationSave.Stop();
            _decorationSave.Start();
        }

        private void FlushDecorationSave()
        {
            if (_decorationSave == null || !_decorationSave.IsEnabled) return;
            _decorationSave.Stop();
            SaveConfig();
        }

        private void AttachNewYearOverlays(Grid windowRoot)
        {
            StopNewYearAnimations();
            bool wantGarland = IsNewYearGarlandActive();
            bool wantSnow = IsNewYearSnowActive();


            // 1) Top garland + hanging baubles
            windowRoot.Children.Add(BuildNewYearTopGarland());

            // 2) Full-area falling snow overlay + accumulating snowdrift above footer
            {
                _snowCanvas = new Canvas
                {
                    Margin = new Thickness(236, 44, 0, _cfg.BottomNavigation ? 69 : 0),
                    IsHitTestVisible = false,
                    ClipToBounds = true,
                    UseLayoutRounding = false,
                    SnapsToDevicePixels = false
                };
                Panel.SetZIndex(_snowCanvas, 50);
                windowRoot.Children.Add(_snowCanvas);

                _snowShakeTransform = new TranslateTransform();
                _snowDriftCanvas = new Canvas
                {
                    Height = 44,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(236, 0, 0, _cfg.BottomNavigation ? 69 : 0),
                    IsHitTestVisible = true,
                    Background = null,
                    ClipToBounds = false,
                    RenderTransform = _snowShakeTransform
                };
                Panel.SetZIndex(_snowDriftCanvas, 55);

                var driftFill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                driftFill.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 255, 255), 0.0));
                driftFill.GradientStops.Add(new GradientStop(Color.FromArgb(230, 224, 242, 254), 0.55));
                driftFill.GradientStops.Add(new GradientStop(Color.FromArgb(215, 186, 224, 250), 1.0));
                driftFill.Freeze();

                _snowDriftPath = new System.Windows.Shapes.Path
                {
                    Fill = driftFill,
                    IsHitTestVisible = true,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Нажмите, чтобы стряхнуть сугроб ❄"
                };
                _snowDriftPath.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    ShatterAndResetSnowDrift();
                };
                var rimBrush = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255));
                rimBrush.Freeze();
                _snowDriftRimPath = new System.Windows.Shapes.Path
                {
                    Stroke = rimBrush,
                    StrokeThickness = 1.2,
                    IsHitTestVisible = false
                };
                _snowDriftCanvas.Children.Add(_snowDriftPath);
                _snowDriftCanvas.Children.Add(_snowDriftRimPath);
                windowRoot.Children.Add(_snowDriftCanvas);

                if (_snowBins == null || _snowBins.Length != 64)
                {
                    _snowBins = new double[64];
                    _snowBias = new double[64];
                    double p1 = _nyRng.NextDouble() * Math.PI * 2.0;
                    double p2 = _nyRng.NextDouble() * Math.PI * 2.0;
                    for (int i = 0; i < _snowBins.Length; i++)
                    {
                        double wave = Math.Sin(i * 0.23 + p1) * 5.8 + Math.Cos(i * 0.57 + p2) * 3.4 + Math.Sin(i * 1.18 + 0.7) * 1.8;
                        _snowBias[i] = Math.Max(0.45, Math.Min(1.75, 1.0 + wave * 0.055));
                        double hVal = 9.5 + wave + (_nyRng.NextDouble() - 0.5) * 2.2;
                        _snowBins[i] = Math.Max(3.0, Math.Min(22.0, hVal));
                    }
                }

                _snowCanvas.Loaded += (s, e) => { InitSnowFlakes(); RedrawSnowDrift(); };
                _snowCanvas.SizeChanged += (s, e) => { if (_snowFlakes.Count == 0) InitSnowFlakes(); RedrawSnowDrift(); };
            }
            _snowDriftCanvas.SizeChanged+=(sender,args)=>RedrawSnowDrift();
            _garlandCanvas.Visibility=wantGarland?Visibility.Visible:Visibility.Hidden;
            _snowCanvas.Visibility=_snowDriftCanvas.Visibility=wantSnow?Visibility.Visible:Visibility.Hidden;

            _nyWatch = System.Diagnostics.Stopwatch.StartNew();
            _nyLastMs = 0;
            _nyTimeSec = 0;
            _nyGarlandAccumMs = 0;
            _nyDriftAccumMs = 0;
            _nyDriftDirty = false;
            _nyOverlayAttached = true;
            if (!_nyLifecycleHooked)
            {
                _nyLifecycleHooked = true;
                this.StateChanged += (s, e) => SyncNewYearRenderingState();
                this.IsVisibleChanged += (s, e) => SyncNewYearRenderingState();
            }
            SyncNewYearRenderingState();
        }

        private void OnNewYearRendering(object sender, EventArgs e)
        {
            if (_nyWatch == null) return;
            double nowMs = _nyWatch.Elapsed.TotalMilliseconds;
            double dtMs = nowMs - _nyLastMs;
            if (dtMs < 1.0) return;
            _nyLastMs = nowMs;
            if (dtMs > 50.0) dtMs = 50.0;
            TickNewYearEffects(dtMs);
        }

        private string GetSnowMode()
        {
            string m = (_cfg != null && !string.IsNullOrWhiteSpace(_cfg.SnowMode)) ? _cfg.SnowMode.Trim().ToLowerInvariant() : "normal";
            if (m != "blizzard" && m != "snowy") return "normal";
            return m;
        }

        private void ApplySnowModeLive()
        {
            _snowBins = null;
            if (IsNewYearSnowActive() && _snowCanvas != null)
            {
                string mode = GetSnowMode();
                _snowBins = new double[64];
                _snowBias = new double[64];
                double p1 = _nyRng.NextDouble() * Math.PI * 2.0;
                double p2 = _nyRng.NextDouble() * Math.PI * 2.0;
                double baseH = mode == "snowy" ? 16.5 : (mode == "blizzard" ? 12.0 : 9.5);
                double maxInit = mode == "snowy" ? 30.0 : 22.0;
                for (int i = 0; i < _snowBins.Length; i++)
                {
                    double wave = Math.Sin(i * 0.23 + p1) * 5.8 + Math.Cos(i * 0.57 + p2) * 3.4 + Math.Sin(i * 1.18 + 0.7) * 1.8;
                    _snowBias[i] = Math.Max(0.45, Math.Min(1.75, 1.0 + wave * 0.055));
                    double hVal = baseH + wave + (_nyRng.NextDouble() - 0.5) * 2.2;
                    _snowBins[i] = Math.Max(3.0, Math.Min(maxInit, hVal));
                }
                InitSnowFlakes();
                RedrawSnowDrift();
            }
        }

        private void InitSnowFlakes()
        {
            if (_snowCanvas == null) return;
            double w = _snowCanvas.ActualWidth > 40 ? _snowCanvas.ActualWidth : 1100;
            double h = _snowCanvas.ActualHeight > 40 ? _snowCanvas.ActualHeight : 640;
            _snowCanvas.Children.Clear();
            _snowFlakes.Clear();

            string mode = GetSnowMode();
            int count = mode == "blizzard" ? 145 : (mode == "snowy" ? 105 : 56);
            double minSize = mode == "snowy" ? 2.8 : (mode == "blizzard" ? 2.0 : 2.2);
            double sizeSpan = mode == "snowy" ? 4.4 : (mode == "blizzard" ? 3.8 : 3.8);
            double speedMult = mode == "blizzard" ? 2.45 : (mode == "snowy" ? 1.25 : 1.0);
            double driftMult = mode == "blizzard" ? 2.2 : (mode == "snowy" ? 1.3 : 1.0);

            var flakeBrush = new SolidColorBrush(Color.FromArgb(mode == "snowy" ? (byte)245 : (byte)230, 244, 250, 255));
            flakeBrush.Freeze();
            var flakeSoftBrush = new SolidColorBrush(Color.FromArgb(mode == "blizzard" ? (byte)195 : (byte)165, 214, 238, 255));
            flakeSoftBrush.Freeze();

            for (int i = 0; i < count; i++)
            {
                double sz = minSize + _nyRng.NextDouble() * sizeSpan;
                var tt = new TranslateTransform();
                var el = new Ellipse
                {
                    Width = sz,
                    Height = sz,
                    Fill = (sz > (minSize + sizeSpan * 0.45)) ? flakeBrush : flakeSoftBrush,
                    IsHitTestVisible = false,
                    RenderTransform = tt
                };
                var item = new SnowFlakeItem
                {
                    Shape = el,
                    Transform = tt,
                    X = _nyRng.NextDouble() * w,
                    Y = _nyRng.NextDouble() * h,
                    Size = sz,
                    SpeedY = (0.65 + (sz / 5.5) * 1.25 + _nyRng.NextDouble() * 0.35) * speedMult,
                    DriftAmp = (0.25 + _nyRng.NextDouble() * 0.55) * driftMult,
                    Phase = _nyRng.NextDouble() * Math.PI * 2.0,
                    PhaseSpeed = (0.02 + _nyRng.NextDouble() * 0.03) * (mode == "blizzard" ? 1.8 : 1.0)
                };
                tt.X = item.X;
                tt.Y = item.Y;
                _snowCanvas.Children.Add(el);
                _snowFlakes.Add(item);
            }

            _rustFlakes = new SnowFlakeState[_snowFlakes.Count];
            for (int i = 0; i < _snowFlakes.Count; i++)
            {
                var f = _snowFlakes[i];
                _rustFlakes[i] = new SnowFlakeState
                {
                    X = f.X,
                    Y = f.Y,
                    Radius = f.Size,
                    SpeedY = f.SpeedY * 30.0,
                    SwayAmp = f.DriftAmp * 30.0,
                    SwayFreq = f.PhaseSpeed * 30.0,
                    Phase = f.Phase,
                    DriftX = 0.0
                };
            }
        }

        private void TickNewYearEffects(double dtMs)
        {
            if (!IsVisible || WindowState == WindowState.Minimized) return;
            double step = dtMs / 33.3333; // normalized to original 30fps tuning, rendered smoothly at full VSync FPS
            _nyTimeSec += dtMs * 0.001;
            _nyTickCount++;

            if (IsNewYearSnowActive() && _snowCanvas != null)
            {
                double w = _snowCanvas.ActualWidth;
                double h = _snowCanvas.ActualHeight;
                if (w >= 40 && h >= 40)
                {
                    string snowMode = GetSnowMode();
                    double windX = snowMode == "blizzard" ? (3.2 + Math.Sin(_nyTimeSec * 1.2) * 1.4) : 0.0;
                    double maxDrift = snowMode == "snowy" ? 40.0 : (snowMode == "blizzard" ? 38.0 : 34.0);
                    double addMult = snowMode == "blizzard" ? 1.35 : (snowMode == "snowy" ? 1.55 : 1.0);

                    bool steppedRust = false;
                    if (_rustFlakes != null && _rustFlakes.Length == _snowFlakes.Count && _rustFlakes.Length > 0)
                    {
                        double windPxPerSec = windX * 30.0;
                        for (int i = 0; i < _rustFlakes.Length; i++)
                            _rustFlakes[i].DriftX = windPxPerSec;

                        bool rustDriftDirty;
                        steppedRust = RustCore.StepSnow(
                            _rustFlakes, _rustFlakes.Length,
                            _snowBins, _snowBins != null ? _snowBins.Length : 0,
                            w, h, dtMs * 0.001, _nyTimeSec,
                            maxDrift, 0.72 * addMult, ref _rustSnowSeed,
                            out rustDriftDirty);

                        if (steppedRust)
                        {
                            if (rustDriftDirty) _nyDriftDirty = true;
                            for (int i = 0; i < _snowFlakes.Count; i++)
                            {
                                var f = _snowFlakes[i];
                                f.X = _rustFlakes[i].X;
                                f.Y = _rustFlakes[i].Y;
                                f.Transform.X = f.X;
                                f.Transform.Y = f.Y;
                            }
                        }
                    }

                    if (!steppedRust)
                    for (int i = 0; i < _snowFlakes.Count; i++)
                    {
                        var f = _snowFlakes[i];
                        f.Phase += f.PhaseSpeed * step;
                        f.Y += f.SpeedY * step;
                        f.X += (Math.Sin(f.Phase) * f.DriftAmp + windX) * step;

                        if (f.X < -6) f.X = w + 4;
                        else if (f.X > w + 6) f.X = -4;

                        if (f.Y >= h - 2)
                        {
                            if (_snowBins != null && _snowBins.Length > 0)
                            {
                                int bin = (int)Math.Floor((f.X / w) * _snowBins.Length);
                                if (bin < 0) bin = 0;
                                if (bin >= _snowBins.Length) bin = _snowBins.Length - 1;

                                double bias = (_snowBias != null && bin < _snowBias.Length) ? _snowBias[bin] : 1.0;
                                double add = (0.55 + (f.Size * 0.10)) * bias * addMult;
                                _snowBins[bin] = Math.Min(maxDrift, _snowBins[bin] + add);
                                if (bin > 0) _snowBins[bin - 1] = Math.Min(maxDrift, _snowBins[bin - 1] + add * 0.42);
                                if (bin < _snowBins.Length - 1) _snowBins[bin + 1] = Math.Min(maxDrift, _snowBins[bin + 1] + add * 0.42);
                                _nyDriftDirty = true;
                            }
                            f.Y = -f.Size - _nyRng.NextDouble() * 14;
                            f.X = _nyRng.NextDouble() * w;
                        }

                        f.Transform.X = f.X;
                        f.Transform.Y = f.Y;
                    }

                    _nyDriftAccumMs += dtMs;
                    if (_nyDriftDirty && _nyDriftAccumMs >= 180.0)
                    {
                        _nyDriftAccumMs = 0;
                        _nyDriftDirty = false;
                        if (_nyTickCount % 3 == 0)
                        {
                            for (int i = 1; i < _snowBins.Length - 1; i++)
                                _snowBins[i] = _snowBins[i] * 0.88 + (_snowBins[i - 1] + _snowBins[i + 1]) * 0.06;
                        }
                        RedrawSnowDrift();
                    }
                }
            }

            // Animate snowdrift shake when clicked
            if (IsNewYearSnowActive() && _snowShakeFrames > 0 && _snowShakeTransform != null)
            {
                _snowShakeFrames--;
                if (_snowShakeFrames == 0)
                {
                    _snowShakeTransform.X = 0;
                    _snowShakeTransform.Y = 0;
                }
                else
                {
                    double amp = _snowShakeFrames * 0.55;
                    _snowShakeTransform.X = ((_snowShakeFrames % 2 == 0) ? 1.0 : -1.0) * amp;
                    _snowShakeTransform.Y = (_nyRng.NextDouble() - 0.5) * amp * 0.8;
                }
            }

            // Animate crumbling snow burst particles
            if (IsNewYearSnowActive() && _snowBurst.Count > 0 && _snowDriftCanvas != null)
            {
                for (int i = _snowBurst.Count - 1; i >= 0; i--)
                {
                    var bp = _snowBurst[i];
                    bp.X += bp.Vx * step;
                    bp.Y += bp.Vy * step;
                    bp.Vy += 0.24 * step; // gravity
                    bp.Vx *= Math.Pow(0.98, step);
                    bp.Alpha -= bp.Decay * step;
                    if (bp.Alpha <= 0.02 || bp.Y > _snowDriftCanvas.Height + 28)
                    {
                        _snowDriftCanvas.Children.Remove(bp.Shape);
                        _snowBurst.RemoveAt(i);
                    }
                    else
                    {
                        bp.Shape.Opacity = bp.Alpha;
                        bp.Transform.X = bp.X;
                        bp.Transform.Y = bp.Y;
                    }
                }
            }

            // Gentle twinkling on top garland bulbs (~every 0.4s)
            _nyGarlandAccumMs += dtMs;
            if (IsNewYearGarlandActive() && _nyGarlandAccumMs >= 400.0 && _garlandBulbs.Count > 0)
            {
                _nyGarlandAccumMs = 0;
                _nyGarlandPhase = (_nyGarlandPhase + 1) % 3;
                for (int i = 0; i < _garlandBulbs.Count; i++)
                {
                    _garlandBulbs[i].Opacity = ((i + _nyGarlandPhase) % 3 == 0) ? 1.0 : ((i + _nyGarlandPhase) % 3 == 1 ? 0.72 : 0.45);
                }
            }
        }

        private void ShatterAndResetSnowDrift()
        {
            if (_snowDriftCanvas == null || _snowBins == null) return;
            double w = _snowDriftCanvas.ActualWidth;
            double ch = _snowDriftCanvas.Height;
            if (w < 40) return;

            // Trigger shake
            _snowShakeFrames = 11;

            // Spawn sparkling crumble burst particles along the current snowdrift contour
            var pWhite = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)); pWhite.Freeze();
            var pIce = new SolidColorBrush(Color.FromArgb(230, 196, 236, 255)); pIce.Freeze();
            int count = 56;
            for (int i = 0; i < count; i++)
            {
                int bin = _nyRng.Next(0, _snowBins.Length);
                double bx = ((double)bin / (_snowBins.Length - 1)) * w + (_nyRng.NextDouble() - 0.5) * 14.0;
                double bh = Math.Max(4.0, _snowBins[bin]);
                double by = ch - _nyRng.NextDouble() * bh;
                double sz = 2.6 + _nyRng.NextDouble() * 4.2;

                var btt = new TranslateTransform(bx, by);
                var el = new Ellipse
                {
                    Width = sz,
                    Height = sz,
                    Fill = (_nyRng.Next(2) == 0) ? pWhite : pIce,
                    IsHitTestVisible = false,
                    RenderTransform = btt
                };
                _snowDriftCanvas.Children.Add(el);
                _snowBurst.Add(new SnowBurstParticle
                {
                    Shape = el,
                    Transform = btt,
                    X = bx,
                    Y = by,
                    Vx = (_nyRng.NextDouble() - 0.5) * 7.2,
                    Vy = -1.6 - _nyRng.NextDouble() * 4.8,
                    Alpha = 1.0,
                    Decay = 0.026 + _nyRng.NextDouble() * 0.022
                });
            }

            // Reset snowdrift to 0 and regenerate fresh uneven bias for the new mounds
            double p1 = _nyRng.NextDouble() * Math.PI * 2.0;
            double p2 = _nyRng.NextDouble() * Math.PI * 2.0;
            if (_snowBias == null || _snowBias.Length != _snowBins.Length)
                _snowBias = new double[_snowBins.Length];
            for (int i = 0; i < _snowBins.Length; i++)
            {
                _snowBins[i] = 0.0;
                double wave = Math.Sin(i * 0.25 + p1) * 5.8 + Math.Cos(i * 0.59 + p2) * 3.4;
                _snowBias[i] = Math.Max(0.45, Math.Min(1.75, 1.0 + wave * 0.06));
            }
            RedrawSnowDrift();
        }

        private void RedrawSnowDrift()
        {
            if (_snowDriftCanvas == null || _snowDriftPath == null || _snowBins == null) return;
            double w = _snowDriftCanvas.ActualWidth;
            double ch = _snowDriftCanvas.Height;
            if (w < 40) return;

            int n = _snowBins.Length;
            double step = w / (n - 1);

            var fig = new PathFigure { StartPoint = new Point(0, ch), IsClosed = true };
            var rimFig = new PathFigure { StartPoint = new Point(0, ch - _snowBins[0]), IsClosed = false };
            fig.Segments.Add(new LineSegment(new Point(0, ch - _snowBins[0]), true));

            for (int i = 0; i < n - 1; i++)
            {
                double x0 = i * step;
                double y0 = ch - _snowBins[i];
                double x1 = (i + 1) * step;
                double y1 = ch - _snowBins[i + 1];
                double xm = (x0 + x1) * 0.5;
                double ym = (y0 + y1) * 0.5;
                fig.Segments.Add(new QuadraticBezierSegment(new Point(x0, y0), new Point(xm, ym), true));
                rimFig.Segments.Add(new QuadraticBezierSegment(new Point(x0, y0), new Point(xm, ym), true));
            }
            fig.Segments.Add(new LineSegment(new Point(w, ch - _snowBins[n - 1]), true));
            fig.Segments.Add(new LineSegment(new Point(w, ch), true));

            var fillGeo = new PathGeometry();
            fillGeo.Figures.Add(fig);
            fillGeo.Freeze();
            _snowDriftPath.Data = fillGeo;

            var rimGeo = new PathGeometry();
            rimGeo.Figures.Add(rimFig);
            rimGeo.Freeze();
            _snowDriftRimPath.Data = rimGeo;
        }

        /// <summary>
        /// Builds a glossy WPF ControlTemplate for bright accent buttons (like "Играть сейчас"),
        /// optionally with a festive red Santa hat on the top-right corner.
        /// </summary>
        private static ControlTemplate BuildGlossyButtonTemplate(bool withSantaHat)
        {
            string hatXaml = withSantaHat ? @"
        <!-- Red Santa Hat with fluffy white trim & pom-pom -->
        <Canvas Visibility='{DynamicResource VisionHatVisibility}' Width='32' Height='26'
                HorizontalAlignment='Right' VerticalAlignment='Top'
                Margin='0,-13,-8,0'
                IsHitTestVisible='False' ClipToBounds='False'>
            <Canvas.RenderTransform>
                <RotateTransform Angle='15' CenterX='16' CenterY='18'/>
            </Canvas.RenderTransform>
            <Path Data='M4,18 C7,5 19,2 27,10 C23,11 21,14 23,18 Z' Fill='#E11D48' Stroke='#9F1239' StrokeThickness='0.9'/>
            <Path Data='M8,16 C11,8 17,6 22,9' Stroke='#FDA4AF' StrokeThickness='1.3' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Opacity='0.65'/>
            <Rectangle Canvas.Left='2' Canvas.Top='16' Width='23' Height='6.2' RadiusX='3.1' RadiusY='3.1' Fill='#FFFFFF' Stroke='#DBEAFE' StrokeThickness='0.6'/>
            <Ellipse Canvas.Left='23.5' Canvas.Top='7.5' Width='7.2' Height='7.2' Fill='#FFFFFF' Stroke='#DBEAFE' StrokeThickness='0.6'/>
        </Canvas>" : "";

            string xaml =
@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                   TargetType='Button'>
    <Grid x:Name='surface' ClipToBounds='False' RenderTransformOrigin='0.5,0.5'>
        <Grid.RenderTransform><ScaleTransform/></Grid.RenderTransform>
        <Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='18' Opacity='0.74'/>
                        <Border x:Name='lens' CornerRadius='18' IsHitTestVisible='False'/>
                        <Border x:Name='gloss' CornerRadius='18' BorderThickness='1' IsHitTestVisible='False'>
                            <Border.BorderBrush><LinearGradientBrush StartPoint='0.2,0' EndPoint='0.8,1'>
                                <GradientStop Color='#CEFFFFFF' Offset='0'/><GradientStop Color='#22D0F4FF' Offset='0.29'/>
                                <GradientStop Color='#18FFC5E5' Offset='0.72'/><GradientStop Color='#ABFFF1DD' Offset='1'/>
                            </LinearGradientBrush></Border.BorderBrush>
                            <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                <GradientStop Color='#38FFFFFF' Offset='0'/><GradientStop Color='#09FFFFFF' Offset='0.34'/>
                                <GradientStop Color='#09031931' Offset='0.72'/><GradientStop Color='#20BAE9FF' Offset='1'/>
                            </LinearGradientBrush></Border.Background>
                        </Border>
                        <Border x:Name='reflection' IsHitTestVisible='False' CornerRadius='18' Opacity='0'/>
                        <Border x:Name='state' CornerRadius='18' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Background='Transparent'/>
                        <Viewbox Margin='{TemplateBinding Padding}' Stretch='Uniform' StretchDirection='DownOnly'
                 VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'>
            <ContentPresenter/>
        </Viewbox>" + hatXaml + @"
    </Grid>
    <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='state' Property='Background' Value='#24FFFFFF'/>
            <Setter TargetName='gloss' Property='Opacity' Value='1.0'/>
        </Trigger>
        <Trigger Property='IsPressed' Value='True'>
            <Setter TargetName='state' Property='Background' Value='#22000000'/>
            <Trigger.EnterActions>
                <BeginStoryboard><Storyboard>
                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.97' Duration='0:0:0.07'/>
                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.97' Duration='0:0:0.07'/>
                </Storyboard></BeginStoryboard>
            </Trigger.EnterActions>
            <Trigger.ExitActions>
                <BeginStoryboard><Storyboard>
                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.13'/>
                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.13'/>
                </Storyboard></BeginStoryboard>
            </Trigger.ExitActions>
        </Trigger>
        <Trigger Property='IsEnabled' Value='False'>
            <Setter TargetName='surface' Property='Opacity' Value='0.46'/>
        </Trigger>
    </ControlTemplate.Triggers>
</ControlTemplate>";
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private static readonly ControlTemplate _glossyBtnTemplate = BuildGlossyButtonTemplate(false);
        private static readonly ControlTemplate _santaBtnTemplate = BuildGlossyButtonTemplate(true);

        /// <summary>
        /// Creates a proportionally scaled red Santa hat with white fur trim and pom-pom for circular avatars.
        /// </summary>
        private static UIElement CreateAvatarSantaHat(double avatarSize)
        {
            double hatW = Math.Max(22, avatarSize * 0.74);
            double hatH = hatW * (26.0 / 32.0);
            var hatCanvas = new Canvas { Width = 32, Height = 26, IsHitTestVisible = false, ClipToBounds = false };
            hatCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,18 C7,5 19,2 27,10 C23,11 21,14 23,18 Z"),
                Fill = Hex("#E11D48"),
                Stroke = Hex("#9F1239"),
                StrokeThickness = 0.9
            });
            hatCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M8,16 C11,8 17,6 22,9"),
                Stroke = Hex("#FDA4AF"),
                StrokeThickness = 1.3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = 0.65
            });
            var brim = new Rectangle { Width = 23, Height = 6.2, RadiusX = 3.1, RadiusY = 3.1, Fill = Brushes.White, Stroke = Hex("#DBEAFE"), StrokeThickness = 0.6 };
            Canvas.SetLeft(brim, 2);
            Canvas.SetTop(brim, 16);
            hatCanvas.Children.Add(brim);

            var pom = new Ellipse { Width = 7.2, Height = 7.2, Fill = Brushes.White, Stroke = Hex("#DBEAFE"), StrokeThickness = 0.6 };
            Canvas.SetLeft(pom, 23.5);
            Canvas.SetTop(pom, 7.5);
            hatCanvas.Children.Add(pom);

            var vb = new Viewbox
            {
                Width = hatW,
                Height = hatH,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -hatH * 0.42, -hatW * 0.14, 0),
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.7),
                RenderTransform = new RotateTransform(18),
                Child = hatCanvas
            };
            Panel.SetZIndex(vb, 10);
            vb.SetResourceReference(VisibilityProperty,"VisionHatVisibility");
            return vb;
        }
    }
}
