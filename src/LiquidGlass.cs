using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace ReVIvedRadmin
{
    /// <summary>
    /// Genuine Apple Liquid Glass WPF ShaderEffect (ps_3_0) compiled from src/liquid_glass.hlsl:
    /// - Superellipse / rounded-rect SDF with analytical bevel normal
    /// - Snell's law edge refraction (n=1.49) & subtle RGB chromatic dispersion
    /// - 5-tap frosted backdrop blur + Fresnel rim reflection + thickness shadow
    /// - Background luminance contrast adaptation + interactive directional specular glint
    /// </summary>
    public sealed class LiquidGlassEffect : ShaderEffect
    {
        private static readonly PixelShader SharedShader = LoadShader();

        private static PixelShader LoadShader()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream st = asm.GetManifestResourceStream("liquid_glass.ps"))
                {
                    if (st == null) return null;
                    var ps = new PixelShader();
                    ps.SetStreamSource(st);
                    ps.Freeze();
                    return ps;
                }
            }
            catch { return null; }
        }

        public static bool IsShaderAvailable { get { return SharedShader != null; } }

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty("Input", typeof(LiquidGlassEffect), 0, SamplingMode.Bilinear);

        public static readonly DependencyProperty GeomProperty =
            DependencyProperty.Register("Geom", typeof(Point4D), typeof(LiquidGlassEffect),
                new UIPropertyMetadata(new Point4D(120, 36, 12, 0.72), PixelShaderConstantCallback(0)));

        public static readonly DependencyProperty LightingProperty =
            DependencyProperty.Register("Lighting", typeof(Point4D), typeof(LiquidGlassEffect),
                new UIPropertyMetadata(new Point4D(-0.58, -0.81, 0.78, 0.55), PixelShaderConstantCallback(1)));

        public static readonly DependencyProperty TintProperty =
            DependencyProperty.Register("Tint", typeof(Point4D), typeof(LiquidGlassEffect),
                new UIPropertyMetadata(new Point4D(0.055, 0.165, 0.125, 0.34), PixelShaderConstantCallback(2)));

        public Brush Input
        {
            get { return (Brush)GetValue(InputProperty); }
            set { SetValue(InputProperty, value); }
        }

        public Point4D Geom
        {
            get { return (Point4D)GetValue(GeomProperty); }
            set { SetValue(GeomProperty, value); }
        }

        public Point4D Lighting
        {
            get { return (Point4D)GetValue(LightingProperty); }
            set { SetValue(LightingProperty, value); }
        }

        public Point4D Tint
        {
            get { return (Point4D)GetValue(TintProperty); }
            set { SetValue(TintProperty, value); }
        }

        public LiquidGlassEffect()
        {
            if (SharedShader != null)
            {
                PixelShader = SharedShader;
                UpdateShaderValue(InputProperty);
                UpdateShaderValue(GeomProperty);
                UpdateShaderValue(LightingProperty);
                UpdateShaderValue(TintProperty); UpdateShaderValue(MaterialProperty);
            }
        }

        public static readonly DependencyProperty MaterialProperty=DependencyProperty.Register("Material",typeof(Point4D),typeof(LiquidGlassEffect),new UIPropertyMetadata(new Point4D(1,1,1,-1),PixelShaderConstantCallback(3)));
        public double Morph=-1;
        public double Exposure=1;
        public double ColorScale=1;
        public void Configure(double width, double height, double cornerRadius, double bendStrength, double shineStrength, double tintAlpha)
        {
            var prefs=GlassPreferences.Current;
            bendStrength*=prefs.Bend/72;
            shineStrength*=prefs.Reflections?prefs.Shine/80:0;
            SetValue(MaterialProperty,new Point4D(prefs.Blur+(prefs.Frost?6:0),Exposure*prefs.Brightness/100,ColorScale*prefs.Saturation/100,Morph));
            SetValue(GeomProperty, new Point4D(Math.Max(2, width), Math.Max(2, height), Math.Max(1, cornerRadius), bendStrength));
            var curL = (Point4D)GetValue(LightingProperty);
            SetValue(LightingProperty, new Point4D(curL.X, curL.Y, shineStrength, curL.W));
            var curT = (Point4D)GetValue(TintProperty);
            SetValue(TintProperty, new Point4D(curT.X, curT.Y, curT.Z, tintAlpha));
        }

        public void SetLightAngle(double lx, double ly)
        {
            var curL = (Point4D)GetValue(LightingProperty);
            SetValue(LightingProperty, new Point4D(lx, ly, curL.Z, curL.W));
        }
    }

    /// <summary>
    /// Coordinates real backdrop sampling, iOS spring physics, interactive specular light tracking,
    /// lightweight effects mode, and minimize/hidden pause for all NON-button Liquid Glass controls.
    /// Existing Liquid Glass Buttons (CapsuleEffect / GlassNav / GlassCard) are NEVER modified.
    /// </summary>
    public static class LiquidGlassEngine
    {
        private static bool _handlersRegistered;
        private static bool _lowEffectsMode;
        private static bool _windowPaused;
        private static Color _accentColor = Color.FromRgb(224, 75, 90); // Default New Year red; synced live from Palette()
        private static readonly List<WeakReference> _trackedControls = new List<WeakReference>();
        private static LiquidGlassEffect _activeHoverEffect;

        public static Color AccentColor { get { return _accentColor; } }

        public static void SetThemeAccent(Brush brush)
        {
            var sb = brush as SolidColorBrush;
            if (sb != null)
            {
                _accentColor = sb.Color;
                RefreshAllTracked();
            }
        }

        public static bool LowEffectsMode
        {
            get { return _lowEffectsMode; }
            set
            {
                if (_lowEffectsMode == value) return;
                _lowEffectsMode = value;
                RefreshAllTracked();
            }
        }

        public static readonly DependencyProperty MotionProperty=DependencyProperty.RegisterAttached(
            "Motion",typeof(bool),typeof(LiquidGlassEngine),new FrameworkPropertyMetadata(true,FrameworkPropertyMetadataOptions.Inherits));
        public static bool GetMotion(DependencyObject node){return (bool)node.GetValue(MotionProperty);}
        public static void SetMotion(DependencyObject node,bool value){node.SetValue(MotionProperty,value);}

        public static bool IsWindowPaused
        {
            get { return _windowPaused; }
            set { _windowPaused = value; }
        }

        public static void EnsureInitialized()
        {
            if (_handlersRegistered) return;
            _handlersRegistered = true;

            // Attach ONLY to non-button controls that were previously plain WPF:
            // CheckBox, RadioButton, Slider, ComboBox, TextBox, PasswordBox
            EventManager.RegisterClassHandler(typeof(CheckBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(RadioButton), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(Slider), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(ComboBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(TextBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(PasswordBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
            EventManager.RegisterClassHandler(typeof(ProgressBar), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnControlLoaded));
        }

        private static void OnControlLoaded(object sender, RoutedEventArgs e)
        {
            var ctrl = sender as Control;
            if (ctrl == null) return;

            TrackControl(ctrl);
            ctrl.SizeChanged -= OnControlSizeChanged;
            ctrl.SizeChanged += OnControlSizeChanged;

            if (ctrl is CheckBox && !(ctrl is RadioButton))
            {
                var cb = (CheckBox)ctrl;
                cb.Checked -= OnToggleChanged;
                cb.Unchecked -= OnToggleChanged;
                cb.Checked += OnToggleChanged;
                cb.Unchecked += OnToggleChanged;
                cb.ApplyTemplate();
                AnimateSwitchDroplet(cb, false);
                cb.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => AnimateSwitchDroplet(cb, false)));
            }
            else if (ctrl is Slider)
            {
                var sl = (Slider)ctrl;
                sl.RemoveHandler(Thumb.DragStartedEvent,new DragStartedEventHandler(OnSliderDragStarted));
                sl.RemoveHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler(OnSliderDragCompleted));
                sl.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(OnSliderDragStarted));
                sl.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(OnSliderDragCompleted));
            }

            ApplyGlassToControl(ctrl);
        }

        private static void OnControlSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var ctrl = sender as Control;
            if (ctrl != null) ApplyGlassToControl(ctrl);
        }

        private static void TrackControl(Control ctrl)
        {
            for (int i = _trackedControls.Count - 1; i >= 0; i--)
            {
                var target = _trackedControls[i].Target;
                if (target == null) _trackedControls.RemoveAt(i);
                else if (ReferenceEquals(target, ctrl)) return;
            }
            _trackedControls.Add(new WeakReference(ctrl));
        }

        public static void RefreshAllTracked()
        {
            for (int i = _trackedControls.Count - 1; i >= 0; i--)
            {
                var ctrl = _trackedControls[i].Target as Control;
                if (ctrl == null) { _trackedControls.RemoveAt(i); continue; }
                ApplyGlassToControl(ctrl);
            }
        }

        private static readonly SolidColorBrush _fallbackLensBrush = CreateFrozenBrush(Color.FromArgb(46, 20, 56, 42));
        private static readonly SolidColorBrush _fallbackBackdropBrush = CreateFrozenBrush(Color.FromArgb(90, 14, 42, 31));
        private static readonly System.Diagnostics.Stopwatch _pointerThrottle = System.Diagnostics.Stopwatch.StartNew();
        private static double _lastPointerMoveMs;
        private static Point _lastPointerPt;

        private static SolidColorBrush CreateFrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static void HandlePointerMove(Window win, MouseEventArgs args)
        {
            if (_lowEffectsMode || _windowPaused || win == null || !win.IsVisible || win.WindowState == WindowState.Minimized)
                return;

            // Throttle high-polling gaming mice (1000 Hz) to 120 Hz (8.33 ms) + 2px deadzone
            double nowMs = _pointerThrottle.Elapsed.TotalMilliseconds;
            if (nowMs - _lastPointerMoveMs < 8.0) return;
            Point winPt = args.GetPosition(win);
            if (Math.Abs(winPt.X - _lastPointerPt.X) < 2.0 && Math.Abs(winPt.Y - _lastPointerPt.Y) < 2.0)
                return;
            _lastPointerMoveMs = nowMs;
            _lastPointerPt = winPt;

            var src = args.OriginalSource as DependencyObject;
            Control hit = null;
            while (src != null)
            {
                if (src is Button) return; // Never interfere with existing Liquid Glass Buttons!
                if (src is ComboBox || src is TextBox || src is PasswordBox || src is CheckBox || src is RadioButton || src is Slider)
                {
                    hit = (Control)src;
                    break;
                }
                src = VisualTreeHelper.GetParent(src);
            }

            if (hit == null || hit.Template == null)
            {
                if (_activeHoverEffect != null)
                {
                    _activeHoverEffect.SetLightAngle(-0.58, -0.81);
                    _activeHoverEffect = null;
                }
                return;
            }

            var lens = hit.Template.FindName("lgLens", hit) as Border;
            var fx = lens != null ? lens.Effect as LiquidGlassEffect : null;
            if (fx != null && lens.ActualWidth > 2 && lens.ActualHeight > 2)
            {
                if (_activeHoverEffect != null && !ReferenceEquals(_activeHoverEffect, fx))
                    _activeHoverEffect.SetLightAngle(-0.58, -0.81);
                _activeHoverEffect = fx;
                Point pt = args.GetPosition(lens);
                double nx = (pt.X / lens.ActualWidth) * 2.0 - 1.0;
                double ny = (pt.Y / lens.ActualHeight) * 2.0 - 1.0;
                double len = Math.Sqrt(nx * nx + ny * ny);
                if (len > 0.05) fx.SetLightAngle(-nx / len, -ny / len);
            }
        }

        public static void ApplyGlassToControl(Control ctrl)
        {
            if (ctrl == null || ctrl.Template == null || ctrl.ActualWidth < 1 || ctrl.ActualHeight < 1) return;
            if (ctrl is CheckBox && !(ctrl is RadioButton))
            {
                var sw = ctrl.Template.FindName("PART_LiquidSwitch", ctrl) as LiquidSwitchSurface;
                if (sw != null) sw.SyncShaderMode();
                return;
            }
            if (ctrl is Slider)
            {
                var surf = ctrl.Template.FindName("PART_LiquidSurface", ctrl) as LiquidSliderSurface;
                if (surf != null) surf.SyncShaderMode();
                return;
            }
            var lens = ctrl.Template.FindName("lgLens", ctrl) as Border;
            if (lens == null) return;

            if (!GlassPreferences.Hardware)
            {
                lens.Effect = null;
                lens.Background = _fallbackLensBrush;
                return;
            }

            double w = lens.ActualWidth > 1 ? lens.ActualWidth : ctrl.ActualWidth;
            double h = lens.ActualHeight > 1 ? lens.ActualHeight : ctrl.ActualHeight;
            double cr = lens.CornerRadius.TopLeft > 0 ? lens.CornerRadius.TopLeft : Math.Min(w, h) * 0.45;
            double bend = (ctrl is CheckBox || ctrl is Slider || ctrl is RadioButton) ? 0.92 : 0.62;
            double shine = (ctrl is CheckBox || ctrl is Slider || ctrl is RadioButton) ? 0.92 : 0.68;
            double tintAlpha = (ctrl is TextBox || ctrl is PasswordBox) ? 0.48 : 0.30;

            var fx = lens.Effect as LiquidGlassEffect;
            if (fx == null)
            {
                fx = new LiquidGlassEffect();
                lens.Effect = fx;
            }
            fx.Configure(w, h, cr, bend, shine, tintAlpha);

            // Sample real ancestor background without capturing text or child controls
            lens.Background = SampleAncestorBackdrop(lens);
        }

        public static Brush SampleAncestorBackdrop(FrameworkElement target)
        {
            try
            {
                for (Visual parent = VisualTreeHelper.GetParent(target) as Visual; parent != null; parent = VisualTreeHelper.GetParent(parent) as Visual)
                {
                    var panel = parent as Panel;
                    var border = parent as Border;
                    Brush fill = panel != null ? panel.Background : (border != null ? border.Background : null);
                    if (fill == null || fill == Brushes.Transparent) continue;
                    var frame = parent as FrameworkElement;
                    if (frame == null || frame.ActualWidth < 1 || frame.ActualHeight < 1) continue;
                    Rect pos = target.TransformToAncestor(parent).TransformBounds(new Rect(target.RenderSize));
                    if (pos.IsEmpty || pos.Width <= 0 || pos.Height <= 0) continue;
                    var drawing = new GeometryDrawing(fill, null, new RectangleGeometry(new Rect(frame.RenderSize)));
                    var db = new DrawingBrush(drawing)
                    {
                        ViewboxUnits = BrushMappingMode.Absolute,
                        Viewbox = pos,
                        Stretch = Stretch.Fill,
                        Opacity = 0.85
                    };
                    if (db.CanFreeze) db.Freeze();
                    return db;
                }
            }
            catch { }
            return _fallbackBackdropBrush;
        }

        // ---- iOS SPRING ANIMATION: CHECKBOX LIQUID GLASS DROPLET SWITCH ----
        private static void OnToggleChanged(object sender, RoutedEventArgs e)
        {
            var cb = sender as CheckBox;
            if (cb != null) AnimateSwitchDroplet(cb, true);
        }

        private static void AnimateSwitchDroplet(CheckBox cb, bool animate)
        {
            if (cb.Template == null) return;
            var knob = cb.Template.FindName("lgKnob", cb) as FrameworkElement;
            if (knob == null) return;
            var grp = knob.RenderTransform as TransformGroup;
            if (grp == null || grp.IsFrozen || grp.Children.Count < 2 || grp.Children[0].IsFrozen || grp.Children[1].IsFrozen)
            {
                grp = new TransformGroup();
                grp.Children.Add(new ScaleTransform(1, 1));
                grp.Children.Add(new TranslateTransform(0, 0));
                knob.RenderTransform = grp;
            }
            var scale = grp.Children[0] as ScaleTransform;
            var move = grp.Children[1] as TranslateTransform;
            if (scale == null || move == null) return;

            double targetX = cb.IsChecked == true ? 20.0 : 0.0;
            if (!animate || !GlassPreferences.Motion || _windowPaused)
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.X = targetX;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1.0;
                scale.ScaleY = 1.0;
                return;
            }

            // Smooth spring glide with gentle iOS overshoot
            var glide = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 }
            };
            move.BeginAnimation(TranslateTransform.XProperty, glide);

            // Liquid droplet stretch -> elastic settle
            var sx = new DoubleAnimationUsingKeyFrames();
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.24, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);

            var sy = new DoubleAnimationUsingKeyFrames();
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(0.88, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
        }

        // ---- iOS SPRING ANIMATION: COMBOBOX POPUP MENU REVEAL ----
        // ---- iOS SPRING ANIMATION: SLIDER DROPLET DEFORMATION ON DRAG ----
        private static void OnSliderDragStarted(object sender, DragStartedEventArgs e)
        {
            if (!GlassPreferences.Motion || _windowPaused) return;
            var thumb = e.OriginalSource as Thumb;
            var pill = thumb != null && thumb.Template != null ? thumb.Template.FindName("lgThumbSurface", thumb) as FrameworkElement : null;
            var scale = pill != null ? pill.RenderTransform as ScaleTransform : null;
            if (scale == null) return;
            var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.30 };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.18, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.12, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
        }

        private static void OnSliderDragCompleted(object sender, DragCompletedEventArgs e)
        {
            var thumb = e.OriginalSource as Thumb;
            var pill = thumb != null && thumb.Template != null ? thumb.Template.FindName("lgThumbSurface", thumb) as FrameworkElement : null;
            var scale = pill != null ? pill.RenderTransform as ScaleTransform : null;
            if (scale == null) return;
            if (!GlassPreferences.Motion || _windowPaused) { scale.ScaleX = 1; scale.ScaleY = 1; return; }
            var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.38 };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }

        /// <summary>
        /// Styles a new dialog Window with smooth iOS Liquid Glass pop-in reveal and glass border.
        /// </summary>
        public static void ApplyGlassDialogReveal(Window win, FrameworkElement rootContent)
        {
            if (win == null || rootContent == null) return;
            rootContent.RenderTransformOrigin = new Point(0.5, 0.5);
            var scale = new ScaleTransform(1, 1);
            rootContent.RenderTransform = scale;
            win.Loaded += (s, e) =>
            {
                if (!GlassPreferences.Motion) return;
                var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.20 };
                rootContent.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200)));
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.95, 1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.95, 1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
            };
        }

        /// <summary>
        /// ResourceDictionary overriding ONLY the remaining plain WPF controls:
        /// CheckBox (iOS Liquid Glass toggle), RadioButton (glass orb), Slider (deformable glass thumb),
        /// ComboBox + Popup menu (glass + pop-in), TextBox, PasswordBox, ProgressBar, ListBox.
        /// Existing Liquid Glass Buttons are NOT touched here.
        /// </summary>
        public static ResourceDictionary BuildLiquidGlassControlsDictionary()
        {
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

    <!-- UNIFIED LIQUID GLASS v5 BUTTON (replaces all action & window buttons with v5 specular glass + iOS spring press; preserves GlassNav) -->
    <Style TargetType='Button'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='#1D4836'/>
        <Setter Property='BorderBrush' Value='Transparent'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='HorizontalContentAlignment' Value='Center'/>
        <Setter Property='FontWeight' Value='Bold'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Grid x:Name='surface' RenderTransformOrigin='0.5,0.5'>
                        <Grid.RenderTransform><ScaleTransform ScaleX='1' ScaleY='1'/></Grid.RenderTransform>
                        <Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='18' Opacity='0.78'/>
                        <Border x:Name='lens' CornerRadius='18' IsHitTestVisible='False'/>
                        <Border x:Name='gloss' CornerRadius='18' BorderThickness='1.15' IsHitTestVisible='False'>
                            <Border.BorderBrush>
                                <LinearGradientBrush StartPoint='0.15,0' EndPoint='0.85,1'>
                                    <GradientStop Color='#EBFFFFFF' Offset='0'/>
                                    <GradientStop Color='#3AD4FFF0' Offset='0.32'/>
                                    <GradientStop Color='#26A9DFC4' Offset='0.70'/>
                                    <GradientStop Color='#C8FFF1DD' Offset='1'/>
                                </LinearGradientBrush>
                            </Border.BorderBrush>
                            <Border.Background>
                                <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                    <GradientStop Color='#48FFFFFF' Offset='0'/>
                                    <GradientStop Color='#0CFFFFFF' Offset='0.36'/>
                                    <GradientStop Color='#0A021810' Offset='0.72'/>
                                    <GradientStop Color='#2C9FFFD6' Offset='1'/>
                                </LinearGradientBrush>
                            </Border.Background>
                        </Border>
                        <Border x:Name='reflection' IsHitTestVisible='False' CornerRadius='18' Opacity='0'/>
                        <Border x:Name='state' CornerRadius='18' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Background='Transparent'/>
                        <Viewbox Margin='{TemplateBinding Padding}' Stretch='Uniform' StretchDirection='DownOnly'
                                 VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'>
                            <ContentPresenter/>
                        </Viewbox>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='Tag' Value='GlassNav'>
                            <Setter TargetName='gloss' Property='Visibility' Value='Collapsed'/>
                            <Setter TargetName='lens' Property='Visibility' Value='Collapsed'/>
                            <Setter TargetName='reflection' Property='Visibility' Value='Collapsed'/>
                            <Setter TargetName='state' Property='Visibility' Value='Collapsed'/>
                            <Setter TargetName='bd' Property='Background' Value='Transparent'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='state' Property='Background' Value='#26FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='state' Property='BorderBrush' Value='#AA64EDAB'/>
                        </Trigger>
                        <MultiTrigger>
                            <MultiTrigger.Conditions>
                                <Condition Property='IsPressed' Value='True'/>
                                <Condition Property='local:LiquidGlassEngine.Motion' Value='True'/>
                            </MultiTrigger.Conditions>
                            <Setter TargetName='state' Property='Background' Value='#26000000'/>
                            <MultiTrigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.94' Duration='0:0:0.075'/>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.94' Duration='0:0:0.075'/>
                                </Storyboard></BeginStoryboard>
                            </MultiTrigger.EnterActions>
                            <MultiTrigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.23'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.23'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                </Storyboard></BeginStoryboard>
                            </MultiTrigger.ExitActions>
                        </MultiTrigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='surface' Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- UNIFIED LIQUID GLASS v5 CHECKBOX (uses exact same ps_2_0 optical capsule shader as Slider) -->
    <Style TargetType='CheckBox'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='CheckBox'>
                    <DockPanel VerticalAlignment='Center' Background='Transparent'>
                        <local:LiquidSwitchSurface x:Name='PART_LiquidSwitch' VerticalAlignment='Center'/>
                        <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='PART_LiquidSwitch' Property='Opacity' Value='0.42'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS RADIOBUTTON (translucent glass orb with spring emerald droplet) -->
    <Style TargetType='RadioButton'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RadioButton'>
                    <DockPanel VerticalAlignment='Center' Background='Transparent'>
                        <Grid x:Name='orbRoot' Width='22' Height='22' Margin='0,0,10,0' VerticalAlignment='Center' RenderTransformOrigin='0.5,0.5'>
                            <Grid.RenderTransform><ScaleTransform/></Grid.RenderTransform>
                            <Border x:Name='lgLens' CornerRadius='11' Background='#48123226' IsHitTestVisible='False'/>
                            <Border x:Name='ring' CornerRadius='11' BorderThickness='1.2' Background='#38123226'>
                                <Border.BorderBrush>
                                    <LinearGradientBrush StartPoint='0.15,0' EndPoint='0.85,1'>
                                        <GradientStop Color='#B8FFFFFF' Offset='0'/>
                                        <GradientStop Color='#3064EDAB' Offset='0.5'/>
                                        <GradientStop Color='#82A9DFC4' Offset='1'/>
                                    </LinearGradientBrush>
                                </Border.BorderBrush>
                            </Border>
                            <Border x:Name='dot' Width='10' Height='10' CornerRadius='5' Opacity='0' RenderTransformOrigin='0.5,0.5'>
                                <Border.RenderTransform><ScaleTransform ScaleX='0.2' ScaleY='0.2'/></Border.RenderTransform>
                                <Border.Background>
                                    <RadialGradientBrush Center='0.35,0.3' GradientOrigin='0.35,0.3'>
                                        <GradientStop Color='#FFFFFFFF' Offset='0'/>
                                        <GradientStop Color='#FF64EDAB' Offset='0.55'/>
                                        <GradientStop Color='#FF24A874' Offset='1'/>
                                    </RadialGradientBrush>
                                </Border.Background>
                            </Border>
                        </Grid>
                        <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='ring' Property='Background' Value='#4434C98A'/>
                            <Trigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.16'/>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.24'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.4'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.24'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.4'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                </Storyboard></BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.12'/>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.2' Duration='0:0:0.12'/>
                                    <DoubleAnimation Storyboard.TargetName='dot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.2' Duration='0:0:0.12'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Trigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='orbRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.9' Duration='0:0:0.07'/>
                                    <DoubleAnimation Storyboard.TargetName='orbRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.9' Duration='0:0:0.07'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='orbRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.18'/>
                                    <DoubleAnimation Storyboard.TargetName='orbRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.18'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS v5 SLIDER (exact 48x29 opaque pearl capsule -> +20% refracting glass on press/drag/key, rail-tap glide, 0%/100% endpoints) -->
    <Style TargetType='Slider'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Height' Value='44'/>
        <Setter Property='VerticalAlignment' Value='Center'/>
        <Setter Property='ClipToBounds' Value='False'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Slider'>
                    <Grid ClipToBounds='False' Background='Transparent'>
                        <Border x:Name='focusRing' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent' Margin='-2' IsHitTestVisible='False'/>
                        <local:LiquidSliderSurface x:Name='PART_LiquidSurface' Margin='-18,-8,-18,-8'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='Orientation' Value='Vertical'>
                            <Setter TargetName='PART_LiquidSurface' Property='LayoutTransform'><Setter.Value><RotateTransform Angle='-90'/></Setter.Value></Setter>
                            <Setter TargetName='PART_LiquidSurface' Property='Margin' Value='-8,-18,-8,-18'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='focusRing' Property='BorderBrush' Value='#AA448CDD'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='PART_LiquidSurface' Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
        <Style.Triggers>
            <Trigger Property='Orientation' Value='Vertical'>
                <Setter Property='Height' Value='Auto'/>
                <Setter Property='Width' Value='44'/>
                <Setter Property='VerticalAlignment' Value='Stretch'/>
            </Trigger>
        </Style.Triggers>
    </Style>

    <!-- LIQUID GLASS TEXTBOX (frosted obsidian glass bevel + specular edge + accent focus) -->
    <Style TargetType='TextBox'>
        <Setter Property='Background' Value='#66101520'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#589EB2D4'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#FF4769'/>
        <Setter Property='SelectionBrush' Value='#FF4769'/>
        <Setter Property='Padding' Value='12,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='TextBox'>
                    <Grid>
                        <Border x:Name='lgLens' CornerRadius='11' IsHitTestVisible='False'/>
                        <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                                BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='11'>
                            <Grid>
                                <Border CornerRadius='10' IsHitTestVisible='False'>
                                    <Border.Background>
                                        <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                            <GradientStop Color='#20FFFFFF' Offset='0'/>
                                            <GradientStop Color='#02FFFFFF' Offset='0.35'/>
                                            <GradientStop Color='#14000000' Offset='1'/>
                                        </LinearGradientBrush>
                                    </Border.Background>
                                </Border>
                                <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
                            </Grid>
                        </Border>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#88C4D8F4'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#FFFF4769'/>
                            <Setter TargetName='bd' Property='Background' Value='#84182032'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS PASSWORDBOX -->
    <Style TargetType='PasswordBox'>
        <Setter Property='Background' Value='#66101520'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#589EB2D4'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#FF4769'/>
        <Setter Property='Padding' Value='12,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='PasswordBox'>
                    <Grid>
                        <Border x:Name='lgLens' CornerRadius='11' IsHitTestVisible='False'/>
                        <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                                BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='11'>
                            <Grid>
                                <Border CornerRadius='10' IsHitTestVisible='False'>
                                    <Border.Background>
                                        <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                            <GradientStop Color='#20FFFFFF' Offset='0'/>
                                            <GradientStop Color='#02FFFFFF' Offset='0.35'/>
                                            <GradientStop Color='#14000000' Offset='1'/>
                                        </LinearGradientBrush>
                                    </Border.Background>
                                </Border>
                                <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
                            </Grid>
                        </Border>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#88C4D8F4'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#FFFF4769'/>
                            <Setter TargetName='bd' Property='Background' Value='#84182032'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- UNIFIED LIQUID GLASS v5 COMBOBOX (capsule glass, vector chevron, iOS spring press and pop-in menu) -->
    <Style TargetType='ComboBox'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='#1D4836'/>
        <Setter Property='BorderBrush' Value='Transparent'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='12,5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBox'>
                    <Grid x:Name='comboRoot' RenderTransformOrigin='0.5,0.5'>
                        <Grid.RenderTransform><ScaleTransform ScaleX='1' ScaleY='1'/></Grid.RenderTransform>
                        <Border x:Name='lgLens' CornerRadius='18' IsHitTestVisible='False'/>
                        <ToggleButton x:Name='ToggleButton' Focusable='False'
                                      IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                                      ClickMode='Press'>
                            <ToggleButton.Template>
                                <ControlTemplate TargetType='ToggleButton'>
                                    <Grid x:Name='tbSurf' RenderTransformOrigin='0.5,0.5'>
                                        <Grid.RenderTransform><ScaleTransform ScaleX='1' ScaleY='1'/></Grid.RenderTransform>
                                        <Border x:Name='tbBd' Background='#A6133326' CornerRadius='18'/>
                                        <Border CornerRadius='18' BorderThickness='1.15' IsHitTestVisible='False'>
                                            <Border.BorderBrush>
                                                <LinearGradientBrush StartPoint='0.15,0' EndPoint='0.85,1'>
                                                    <GradientStop Color='#EBFFFFFF' Offset='0'/>
                                                    <GradientStop Color='#3AD4FFF0' Offset='0.32'/>
                                                    <GradientStop Color='#26A9DFC4' Offset='0.70'/>
                                                    <GradientStop Color='#C8FFF1DD' Offset='1'/>
                                                </LinearGradientBrush>
                                            </Border.BorderBrush>
                                            <Border.Background>
                                                <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                                    <GradientStop Color='#40FFFFFF' Offset='0'/>
                                                    <GradientStop Color='#0AFFFFFF' Offset='0.38'/>
                                                    <GradientStop Color='#0A021810' Offset='0.72'/>
                                                    <GradientStop Color='#249FFFD6' Offset='1'/>
                                                </LinearGradientBrush>
                                            </Border.Background>
                                        </Border>
                                        <Border x:Name='tbHover' CornerRadius='18' Background='Transparent' IsHitTestVisible='False'/>
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width='*'/>
                                                <ColumnDefinition Width='32'/>
                                            </Grid.ColumnDefinitions>
                                            <Path x:Name='chev' Grid.Column='1' Data='M0,0 L4.5,5 L9,0' Stroke='#E6F4EC' StrokeThickness='1.85'
                                                  StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                                                  Width='10' Height='6' Stretch='Uniform' HorizontalAlignment='Center' VerticalAlignment='Center' RenderTransformOrigin='0.5,0.5'>
                                                <Path.RenderTransform><RotateTransform Angle='0'/></Path.RenderTransform>
                                            </Path>
                                        </Grid>
                                    </Grid>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property='IsMouseOver' Value='True'>
                                            <Setter TargetName='tbHover' Property='Background' Value='#22FFFFFF'/>
                                        </Trigger>
                                        <Trigger Property='IsPressed' Value='True'>
                                            <Setter TargetName='tbHover' Property='Background' Value='#24000000'/>

                                        </Trigger>
                                        <Trigger Property='IsChecked' Value='True'>
                                            <Trigger.EnterActions>
                                                <BeginStoryboard><Storyboard>
                                                    <DoubleAnimation Storyboard.TargetName='chev' Storyboard.TargetProperty='(UIElement.RenderTransform).(RotateTransform.Angle)' To='180' Duration='0:0:0.20'>
                                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.25'/></DoubleAnimation.EasingFunction>
                                                    </DoubleAnimation>
                                                </Storyboard></BeginStoryboard>
                                            </Trigger.EnterActions>
                                            <Trigger.ExitActions>
                                                <BeginStoryboard><Storyboard>
                                                    <DoubleAnimation Storyboard.TargetName='chev' Storyboard.TargetProperty='(UIElement.RenderTransform).(RotateTransform.Angle)' To='0' Duration='0:0:0.20'/>
                                                </Storyboard></BeginStoryboard>
                                            </Trigger.ExitActions>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <TextBox x:Name='PART_EditableTextBox' Visibility='Collapsed' Margin='6,2,34,2' Padding='6,0' VerticalContentAlignment='Center' BorderThickness='0' Background='Transparent' Foreground='{TemplateBinding Foreground}'/>
                        <ContentPresenter x:Name='selected211' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}'
                                          Margin='14,0,34,0' VerticalAlignment='Center' HorizontalAlignment='Left'/>
                        <local:LensPopup x:Name='PART_Popup' Requested='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
                            <local:LensPanel MinWidth='{TemplateBinding ActualWidth}' Padding='6,10'>
                                <ScrollViewer MaxHeight='240' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
                                    <StackPanel IsItemsHost='True'/>
                                </ScrollViewer>
                            </local:LensPanel>
                        </local:LensPopup>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsEditable' Value='True'>
                            <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
                            <Setter TargetName='selected211' Property='Visibility' Value='Collapsed'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocusWithin' Value='True'>
                            <Setter Property='BorderBrush' Value='#FF64EDAB'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ComboBoxItem'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBoxItem'>
                    <Border x:Name='bd' Background='Transparent' CornerRadius='17' BorderThickness='1' BorderBrush='Transparent' Padding='12,7' Margin='0,1'>
                        <DockPanel>
                            <Path x:Name='mark' DockPanel.Dock='Right' Width='12' Height='10' Margin='10,0,0,0' Stroke='#64EDAB' StrokeThickness='2' StrokeLineJoin='Round' Data='M1,5 L5,9 L11,1' Opacity='0'/>
                            <ContentPresenter VerticalAlignment='Center'/>
                        </DockPanel>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#1DFFFFFF'/>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#40FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='mark' Property='Opacity' Value='1'/>
                            <Setter Property='Foreground' Value='#FFF8FAFC'/>
                            <Setter Property='FontWeight' Value='SemiBold'/>
                            <Setter TargetName='bd' Property='Background'>
                                <Setter.Value>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0.08,1'>
                                        <GradientStop Color='#53FFFFFF' Offset='0'/>
                                        <GradientStop Color='#16FFFFFF' Offset='.43'/>
                                        <GradientStop Color='#3064EDAB' Offset='1'/>
                                    </LinearGradientBrush>
                                </Setter.Value>
                            </Setter>
                            <Setter TargetName='bd' Property='BorderBrush'>
                                <Setter.Value>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='1,.7'>
                                        <GradientStop Color='#DAFFFFFF' Offset='0'/>
                                        <GradientStop Color='#35FFFFFF' Offset='.55'/>
                                        <GradientStop Color='#9764EDAB' Offset='1'/>
                                    </LinearGradientBrush>
                                </Setter.Value>
                            </Setter>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS PROGRESSBAR -->
    <Style TargetType='ProgressBar'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ProgressBar'>
                    <Grid>
                        <Border x:Name='lgLens' CornerRadius='4' IsHitTestVisible='False'/>
                        <Border x:Name='PART_Track' CornerRadius='4' Background='#48123226' BorderBrush='#42A9DFC4' BorderThickness='1'/>
                        <Border x:Name='PART_Indicator' CornerRadius='4' HorizontalAlignment='Left' Background='{TemplateBinding Foreground}'>
                            <Border CornerRadius='4' IsHitTestVisible='False'>
                                <Border.Background>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                        <GradientStop Color='#55FFFFFF' Offset='0'/>
                                        <GradientStop Color='#00FFFFFF' Offset='0.6'/>
                                    </LinearGradientBrush>
                                </Border.Background>
                            </Border>
                        </Border>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS LISTBOX & LISTBOXITEM -->
    <Style TargetType='ListBox'>
        <Setter Property='Background' Value='#580D251B'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#52A9DFC4'/>
        <Setter Property='BorderThickness' Value='1'/>
    </Style>

    <Style TargetType='ListBoxItem'>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ListBoxItem'>
                    <Border x:Name='bd' Background='Transparent' CornerRadius='9' Padding='{TemplateBinding Padding}' Margin='2'>
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#26FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#3A34C98A'/>
                            <Setter Property='Foreground' Value='#64EDAB'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
            var ctx = new ParserContext();
            ctx.XmlnsDictionary.Add("", "http://schemas.microsoft.com/winfx/2006/xaml/presentation");
            ctx.XmlnsDictionary.Add("x", "http://schemas.microsoft.com/winfx/2006/xaml");
            ctx.XmlnsDictionary.Add("local", "clr-namespace:ReVIvedRadmin;assembly=" + typeof(LiquidSliderSurface).Assembly.GetName().Name);
            return (ResourceDictionary)XamlReader.Parse(xaml.Replace("#64EDAB", MainWindow.MenuAccent.ToString()).Replace("#3064EDAB","#30"+MainWindow.MenuAccent.ToString().Substring(3)).Replace("#9764EDAB","#97"+MainWindow.MenuAccent.ToString().Substring(3)), ctx);
        }
    }

    public sealed class LensPopup : Popup
    {
        public static readonly DependencyProperty RequestedProperty = DependencyProperty.Register(
            "Requested", typeof(bool), typeof(LensPopup), new PropertyMetadata(false,(d,e)=>((LensPopup)d).Change()));
        public bool Requested { get { return (bool)GetValue(RequestedProperty); } set { SetValue(RequestedProperty,value); } }

        public LensPopup()
        {
            Opened+=(s,e)=>Change();
            Unloaded+=(s,e)=>IsOpen=false;
        }
        void Change()
        {
            if(Requested && !IsOpen){ IsOpen=true; return; }
            var panel=Child as LensPanel;
            var owner=TemplatedParent as ComboBox;
            if(!IsOpen || panel==null || owner==null || !panel.IsLoaded || !owner.IsLoaded){
                if(!Requested) IsOpen=false;
                return;
            }
            var center=panel.PointFromScreen(owner.PointToScreen(new Point(owner.ActualWidth/2,owner.ActualHeight/2)));
            panel.Origin=center;
            panel.IsHitTestVisible=Requested;
            panel.Move(Requested,()=>{if(!Requested)IsOpen=false;});
        }
    }

    public sealed class LensPanel : Decorator
    {
        public static readonly DependencyProperty PaddingProperty=Border.PaddingProperty.AddOwner(typeof(LensPanel),
            new FrameworkPropertyMetadata(new Thickness(),FrameworkPropertyMetadataOptions.AffectsMeasure));
        public Thickness Padding { get {return (Thickness)GetValue(PaddingProperty);} set {SetValue(PaddingProperty,value);} }
        public Point Origin;
        static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(LensPanel),
            new FrameworkPropertyMetadata(1.0,FrameworkPropertyMetadataOptions.AffectsRender));
        readonly LinearGradientBrush fill;
        readonly Pen rim;
        public LensPanel(){
            var c=((SolidColorBrush)MainWindow.MenuSurface).Color;
            var accent=((SolidColorBrush)MainWindow.MenuAccent).Color;
            fill=new LinearGradientBrush(Color.FromArgb(249,(byte)((c.R*8+accent.R)/9),(byte)((c.G*8+accent.G)/9),(byte)((c.B*8+accent.B)/9)),Color.FromArgb(248,c.R,c.G,c.B),90);
            rim=new Pen(new LinearGradientBrush(Color.FromArgb(165,255,255,255),Color.FromArgb(66,255,255,255),65),1);
            fill.Freeze();rim.Freeze();
        }
        protected override Size MeasureOverride(Size available){
            Child.Measure(new Size(Math.Max(0,available.Width-2*Padding.Left),Math.Max(0,available.Height-2*Padding.Top)));
            return new Size(Child.DesiredSize.Width+2*Padding.Left,Child.DesiredSize.Height+2*Padding.Top);
        }
        protected override Size ArrangeOverride(Size size){
            Child.Arrange(new Rect(Padding.Left,Padding.Top,Math.Max(0,size.Width-2*Padding.Left),Math.Max(0,size.Height-2*Padding.Top)));
            return size;
        }
        bool RequestedOpening;
        public void Move(bool open, Action end){ RequestedOpening=open;
            double target=open?1:0;
            double start=(double)GetValue(PhaseProperty);
            if(open && start>=1)start=0;
            SetValue(PhaseProperty,target);
            if(!GlassPreferences.Motion || LiquidGlassEngine.IsWindowPaused || !SystemParameters.ClientAreaAnimation){
                BeginAnimation(PhaseProperty,null);end();return;
            }
            var anim=new DoubleAnimation(start,target,TimeSpan.FromMilliseconds(open?235:135)){FillBehavior=FillBehavior.Stop};
            anim.Completed+=(s,e)=>end();
            BeginAnimation(PhaseProperty,anim);
        }
        protected override void OnRender(DrawingContext dc){
            double p=(double)GetValue(PhaseProperty), t=p*p*(3-2*p);
            double w=ActualWidth,h=ActualHeight;
            if(w<4||h<14)return;
            bool above=Origin.Y>h/2;
            double x=Math.Max(0,Math.Min(w,Origin.X));
            double half=Math.Min(20,w*.25);
            double left=Math.Max(1,x-half)*(1-t)+t;
            double right=Math.Min(w-1,x+half)*(1-t)+(w-1)*t;
            double gap=5*t,depth=10+(h-15)*t;
            double r=Math.Min(16,(depth-gap)*.5);
            var rect=new Rect(left,above?h-depth:gap,right-left,depth-gap);
            dc.PushOpacity(Math.Min(1,p*(RequestedOpening?5:1.35)));
            // A short liquid bridge stays attached until the panel reaches full width.
            Geometry shape=new RectangleGeometry(rect,r,r);
            double neck=Math.Min(half,Math.Min(x,w-x))*Math.Sin(Math.PI*t);
            if(neck>.5 && t<.99 && RequestedOpening){
                double sign=above?-1:1;
                double edge=above?h:0;
                double reach=sign*(gap+Math.Min(7,(depth-gap)*.45));
                var bridge=new StreamGeometry();
                using(var g=bridge.Open()){
                    g.BeginFigure(new Point(x-neck,edge-sign),true,true);
                    g.LineTo(new Point(x+neck,edge-sign),true,false);
                    g.QuadraticBezierTo(new Point(x+neck,edge+reach),new Point(x+neck*1.35,edge+reach),true,true);
                    g.LineTo(new Point(x-neck*1.35,edge+reach),true,false);
                    g.QuadraticBezierTo(new Point(x-neck,edge+reach),new Point(x-neck,edge-sign),true,true);
                }
                shape=new CombinedGeometry(GeometryCombineMode.Union,shape,bridge);
            }
            dc.DrawGeometry(fill,rim,shape);
            dc.Pop();
            Child.Opacity=Math.Max(0,(t-.38)/.62);
            if(t>=1)Child.Clip=null;
            else Child.Clip=new RectangleGeometry(new Rect(rect.X-Padding.Left,rect.Y-Padding.Top,rect.Width,rect.Height),r,r);
        }
    }
}
