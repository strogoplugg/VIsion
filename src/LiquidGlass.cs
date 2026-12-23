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
                UpdateShaderValue(TintProperty);
            }
        }

        public void Configure(double width, double height, double cornerRadius, double bendStrength, double shineStrength, double tintAlpha)
        {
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
        private static readonly List<WeakReference> _trackedControls = new List<WeakReference>();
        private static LiquidGlassEffect _activeHoverEffect;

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
            else if (ctrl is ComboBox)
            {
                var combo = (ComboBox)ctrl;
                combo.DropDownOpened -= OnComboOpened;
                combo.DropDownOpened += OnComboOpened;
            }
            else if (ctrl is Slider)
            {
                var sl = (Slider)ctrl;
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

        public static void HandlePointerMove(Window win, MouseEventArgs args)
        {
            if (_lowEffectsMode || _windowPaused || win == null || !win.IsVisible || win.WindowState == WindowState.Minimized)
                return;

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
            var lens = ctrl.Template.FindName("lgLens", ctrl) as Border;
            if (lens == null) return;

            if (_lowEffectsMode || !LiquidGlassEffect.IsShaderAvailable)
            {
                lens.Effect = null;
                lens.Background = new SolidColorBrush(Color.FromArgb(46, 20, 56, 42));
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
                    return new DrawingBrush(drawing)
                    {
                        ViewboxUnits = BrushMappingMode.Absolute,
                        Viewbox = pos,
                        Stretch = Stretch.Fill,
                        Opacity = 0.85
                    };
                }
            }
            catch { }
            return new SolidColorBrush(Color.FromArgb(90, 14, 42, 31));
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
            if (!animate || _lowEffectsMode || _windowPaused)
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
        private static void OnComboOpened(object sender, EventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null || combo.Template == null) return;
            var menu = combo.Template.FindName("lgPopupSurface", combo) as FrameworkElement;
            if (menu == null) return;
            var grp = menu.RenderTransform as TransformGroup;
            if (grp == null || grp.Children.Count < 2) return;
            var scale = grp.Children[0] as ScaleTransform;
            var move = grp.Children[1] as TranslateTransform;
            if (scale == null || move == null) return;

            if (_lowEffectsMode || _windowPaused)
            {
                menu.Opacity = 1;
                scale.ScaleX = 1; scale.ScaleY = 1;
                move.Y = 0;
                return;
            }

            var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.22 };
            menu.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180)));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.93, 1.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-8.0, 0.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
        }

        // ---- iOS SPRING ANIMATION: SLIDER DROPLET DEFORMATION ON DRAG ----
        private static void OnSliderDragStarted(object sender, DragStartedEventArgs e)
        {
            if (_lowEffectsMode || _windowPaused) return;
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
            if (_lowEffectsMode || _windowPaused) { scale.ScaleX = 1; scale.ScaleY = 1; return; }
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
                if (_lowEffectsMode) return;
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

    <!-- LIQUID GLASS CHECKBOX (iOS-style pill toggle with moving refracting glass droplet) -->
    <Style TargetType='CheckBox'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='CheckBox'>
                    <DockPanel VerticalAlignment='Center' Background='Transparent'>
                        <Grid x:Name='trackRoot' Width='46' Height='26' Margin='0,0,10,0' VerticalAlignment='Center' RenderTransformOrigin='0.5,0.5'>
                            <Grid.RenderTransform><ScaleTransform/></Grid.RenderTransform>
                            <Border x:Name='trackBg' CornerRadius='13' Background='#55123226' BorderThickness='1'>
                                <Border.BorderBrush>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                        <GradientStop Color='#85FFFFFF' Offset='0'/>
                                        <GradientStop Color='#2664EDAB' Offset='0.5'/>
                                        <GradientStop Color='#58A9DFC4' Offset='1'/>
                                    </LinearGradientBrush>
                                </Border.BorderBrush>
                            </Border>
                            <Border x:Name='trackInner' CornerRadius='13' Margin='1' IsHitTestVisible='False'>
                                <Border.Background>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                        <GradientStop Color='#28FFFFFF' Offset='0'/>
                                        <GradientStop Color='#04FFFFFF' Offset='0.45'/>
                                        <GradientStop Color='#18000000' Offset='1'/>
                                    </LinearGradientBrush>
                                </Border.Background>
                            </Border>
                            <Grid x:Name='lgKnob' Width='22' Height='20' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='2,0,0,0' RenderTransformOrigin='0.5,0.5'>
                                <Grid.RenderTransform>
                                    <TransformGroup>
                                        <ScaleTransform x:Name='lgKnobScale' ScaleX='1' ScaleY='1'/>
                                        <TranslateTransform x:Name='lgKnobMove' X='0' Y='0'/>
                                    </TransformGroup>
                                </Grid.RenderTransform>
                                <Border x:Name='lgLens' CornerRadius='10' Background='#CCFFFFFF' IsHitTestVisible='False'/>
                                <Border CornerRadius='10' BorderThickness='1' IsHitTestVisible='False'>
                                    <Border.BorderBrush>
                                        <LinearGradientBrush StartPoint='0.15,0' EndPoint='0.85,1'>
                                            <GradientStop Color='#F5FFFFFF' Offset='0'/>
                                            <GradientStop Color='#55D4FFF0' Offset='0.5'/>
                                            <GradientStop Color='#C8FFFFFF' Offset='1'/>
                                        </LinearGradientBrush>
                                    </Border.BorderBrush>
                                    <Border.Background>
                                        <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                            <GradientStop Color='#E8FFFFFF' Offset='0'/>
                                            <GradientStop Color='#A8E8FFF5' Offset='0.55'/>
                                            <GradientStop Color='#CCE0FFF1' Offset='1'/>
                                        </LinearGradientBrush>
                                    </Border.Background>
                                </Border>
                            </Grid>
                        </Grid>
                        <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='trackBg' Property='Background' Value='#CC34C98A'/>
                            <Trigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[1].(TranslateTransform.X)' To='20' Duration='0:0:0.26'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.28'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                    <DoubleAnimationUsingKeyFrames Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[0].(ScaleTransform.ScaleX)'>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.09' Value='1.24'/>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.26' Value='1.0'><EasingDoubleKeyFrame.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></EasingDoubleKeyFrame.EasingFunction></EasingDoubleKeyFrame>
                                    </DoubleAnimationUsingKeyFrames>
                                    <DoubleAnimationUsingKeyFrames Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[0].(ScaleTransform.ScaleY)'>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.09' Value='0.88'/>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.26' Value='1.0'><EasingDoubleKeyFrame.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></EasingDoubleKeyFrame.EasingFunction></EasingDoubleKeyFrame>
                                    </DoubleAnimationUsingKeyFrames>
                                </Storyboard></BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[1].(TranslateTransform.X)' To='0' Duration='0:0:0.26'>
                                        <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.28'/></DoubleAnimation.EasingFunction>
                                    </DoubleAnimation>
                                    <DoubleAnimationUsingKeyFrames Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[0].(ScaleTransform.ScaleX)'>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.09' Value='1.24'/>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.26' Value='1.0'><EasingDoubleKeyFrame.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></EasingDoubleKeyFrame.EasingFunction></EasingDoubleKeyFrame>
                                    </DoubleAnimationUsingKeyFrames>
                                    <DoubleAnimationUsingKeyFrames Storyboard.TargetName='lgKnob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[0].(ScaleTransform.ScaleY)'>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.09' Value='0.88'/>
                                        <EasingDoubleKeyFrame KeyTime='0:0:0.26' Value='1.0'><EasingDoubleKeyFrame.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.35'/></EasingDoubleKeyFrame.EasingFunction></EasingDoubleKeyFrame>
                                    </DoubleAnimationUsingKeyFrames>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='trackInner' Property='Opacity' Value='1.0'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Trigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='trackRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.95' Duration='0:0:0.07'/>
                                    <DoubleAnimation Storyboard.TargetName='trackRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.95' Duration='0:0:0.07'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='trackRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.18'/>
                                    <DoubleAnimation Storyboard.TargetName='trackRoot' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.18'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='trackRoot' Property='Opacity' Value='0.42'/>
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

    <!-- LIQUID GLASS SLIDER (glass channel + deformable refracting capsule thumb) -->
    <Style TargetType='Slider'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Height' Value='28'/>
        <Setter Property='VerticalAlignment' Value='Center'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Slider'>
                    <Grid VerticalAlignment='Center'>
                        <Border Height='6' CornerRadius='3' Background='#48123226' BorderBrush='#44A9DFC4' BorderThickness='1' VerticalAlignment='Center'/>
                        <Track x:Name='PART_Track'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType='RepeatButton'>
                                            <Border Height='6' CornerRadius='3,0,0,3' VerticalAlignment='Center'>
                                                <Border.Background>
                                                    <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
                                                        <GradientStop Color='#CC2EB882' Offset='0'/>
                                                        <GradientStop Color='#FF64EDAB' Offset='1'/>
                                                    </LinearGradientBrush>
                                                </Border.Background>
                                            </Border>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command='Slider.IncreaseLarge' Focusable='False' Opacity='0'/>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb Cursor='Hand'>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='Thumb'>
                                            <Grid x:Name='lgThumbSurface' Width='30' Height='20' RenderTransformOrigin='0.5,0.5'>
                                                <Grid.RenderTransform><ScaleTransform ScaleX='1' ScaleY='1'/></Grid.RenderTransform>
                                                <Border x:Name='lgLens' CornerRadius='10' Background='#CCFFFFFF' IsHitTestVisible='False'/>
                                                <Border CornerRadius='10' BorderThickness='1.1'>
                                                    <Border.BorderBrush>
                                                        <LinearGradientBrush StartPoint='0.15,0' EndPoint='0.85,1'>
                                                            <GradientStop Color='#F8FFFFFF' Offset='0'/>
                                                            <GradientStop Color='#55D4FFF0' Offset='0.5'/>
                                                            <GradientStop Color='#CCFFFFFF' Offset='1'/>
                                                        </LinearGradientBrush>
                                                    </Border.BorderBrush>
                                                    <Border.Background>
                                                        <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                                            <GradientStop Color='#EAFFFFFF' Offset='0'/>
                                                            <GradientStop Color='#A6E2FFF2' Offset='0.55'/>
                                                            <GradientStop Color='#D4C8FFE7' Offset='1'/>
                                                        </LinearGradientBrush>
                                                    </Border.Background>
                                                </Border>
                                            </Grid>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS TEXTBOX (frosted glass bevel + specular edge + emerald focus) -->
    <Style TargetType='TextBox'>
        <Setter Property='Background' Value='#660E271D'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#58A9DFC4'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#64EDAB'/>
        <Setter Property='SelectionBrush' Value='#64EDAB'/>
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
                            <Setter TargetName='bd' Property='BorderBrush' Value='#88B4F2D4'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#FF64EDAB'/>
                            <Setter TargetName='bd' Property='Background' Value='#84113325'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS PASSWORDBOX -->
    <Style TargetType='PasswordBox'>
        <Setter Property='Background' Value='#660E271D'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#58A9DFC4'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#64EDAB'/>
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
                            <Setter TargetName='bd' Property='BorderBrush' Value='#88B4F2D4'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#FF64EDAB'/>
                            <Setter TargetName='bd' Property='Background' Value='#84113325'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- LIQUID GLASS COMBOBOX + ANIMATED POP-IN GLASS MENU -->
    <Style TargetType='ComboBox'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='#660E271D'/>
        <Setter Property='BorderBrush' Value='#66A9DFC4'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='10,5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBox'>
                    <Grid>
                        <Border x:Name='lgLens' CornerRadius='12' IsHitTestVisible='False'/>
                        <ToggleButton x:Name='ToggleButton' Focusable='False'
                                      IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                                      ClickMode='Press'>
                            <ToggleButton.Template>
                                <ControlTemplate TargetType='ToggleButton'>
                                    <Border x:Name='tbBd' Background='#660E271D' BorderBrush='{Binding BorderBrush, RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderThickness='1' CornerRadius='12'>
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width='*'/>
                                                <ColumnDefinition Width='30'/>
                                            </Grid.ColumnDefinitions>
                                            <Border Grid.ColumnSpan='2' CornerRadius='11' IsHitTestVisible='False'>
                                                <Border.Background>
                                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                                        <GradientStop Color='#2AFFFFFF' Offset='0'/>
                                                        <GradientStop Color='#05FFFFFF' Offset='0.42'/>
                                                        <GradientStop Color='#1464EDAB' Offset='1'/>
                                                    </LinearGradientBrush>
                                                </Border.Background>
                                            </Border>
                                            <TextBlock x:Name='chev' Grid.Column='1' Text='▾' Foreground='#D0DFD6' HorizontalAlignment='Center' VerticalAlignment='Center' RenderTransformOrigin='0.5,0.5'>
                                                <TextBlock.RenderTransform><RotateTransform Angle='0'/></TextBlock.RenderTransform>
                                            </TextBlock>
                                        </Grid>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property='IsChecked' Value='True'>
                                            <Trigger.EnterActions>
                                                <BeginStoryboard><Storyboard>
                                                    <DoubleAnimation Storyboard.TargetName='chev' Storyboard.TargetProperty='(UIElement.RenderTransform).(RotateTransform.Angle)' To='180' Duration='0:0:0.18'/>
                                                </Storyboard></BeginStoryboard>
                                            </Trigger.EnterActions>
                                            <Trigger.ExitActions>
                                                <BeginStoryboard><Storyboard>
                                                    <DoubleAnimation Storyboard.TargetName='chev' Storyboard.TargetProperty='(UIElement.RenderTransform).(RotateTransform.Angle)' To='0' Duration='0:0:0.18'/>
                                                </Storyboard></BeginStoryboard>
                                            </Trigger.ExitActions>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <TextBox x:Name='PART_EditableTextBox' Visibility='Collapsed' Margin='2,2,32,2' Padding='6,0' VerticalContentAlignment='Center' BorderThickness='0' Background='Transparent' Foreground='{TemplateBinding Foreground}'/>
                        <ContentPresenter x:Name='selected211' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}'
                                          Margin='12,0,30,0' VerticalAlignment='Center' HorizontalAlignment='Left'/>
                        <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
                            <Border x:Name='lgPopupSurface' MinWidth='{TemplateBinding ActualWidth}' Margin='0,6,0,6' Padding='5' CornerRadius='14' BorderThickness='1' RenderTransformOrigin='0.5,0'>
                                <Border.RenderTransform>
                                    <TransformGroup>
                                        <ScaleTransform ScaleX='1' ScaleY='1'/>
                                        <TranslateTransform X='0' Y='0'/>
                                    </TransformGroup>
                                </Border.RenderTransform>
                                <Border.Background>
                                    <LinearGradientBrush StartPoint='0,0' EndPoint='0.5,1'>
                                        <GradientStop Color='#EB0C2A1E' Offset='0'/>
                                        <GradientStop Color='#F2081D14' Offset='1'/>
                                    </LinearGradientBrush>
                                </Border.Background>
                                <Border.BorderBrush>
                                    <LinearGradientBrush StartPoint='0.1,0' EndPoint='0.9,1'>
                                        <GradientStop Color='#AAFFFFFF' Offset='0'/>
                                        <GradientStop Color='#3864EDAB' Offset='0.45'/>
                                        <GradientStop Color='#78A9DFC4' Offset='1'/>
                                    </LinearGradientBrush>
                                </Border.BorderBrush>
                                <ScrollViewer MaxHeight='240'>
                                    <StackPanel IsItemsHost='True'/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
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
                    <Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='9' Padding='{TemplateBinding Padding}' Margin='0,1'>
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter Property='Foreground' Value='#64EDAB'/>
                            <Setter TargetName='bd' Property='Background' Value='#2664EDAB'/>
                        </Trigger>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#38FFFFFF'/>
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
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }
}
