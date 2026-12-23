using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace ReVIvedRadmin
{
    /// <summary>
    /// Exact Liquid-Glass-v5 Slider Capsule ShaderEffect (ps_3_0, compiled from src/liquid_slider_capsule.hlsl).
    /// Samples the real underlying track & fill directly from the element's own render pass (zero full-window capture!).
    /// </summary>
    public sealed class LiquidSliderCapsuleEffect : ShaderEffect
    {
        private static readonly PixelShader SharedShader = LoadShader();

        private static PixelShader LoadShader()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream st = asm.GetManifestResourceStream(RenderCapability.IsPixelShaderVersionSupported(3,0)?"liquid_slider_hd.ps":"liquid_slider_capsule.ps"))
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
            RegisterPixelShaderSamplerProperty("Input", typeof(LiquidSliderCapsuleEffect), 0, SamplingMode.Bilinear);

        public static readonly DependencyProperty BehindProperty =
            RegisterPixelShaderSamplerProperty("Behind",typeof(LiquidSliderCapsuleEffect),1,SamplingMode.Bilinear);

        public static readonly DependencyProperty BoxProperty =
            DependencyProperty.Register("Box", typeof(Point4D), typeof(LiquidSliderCapsuleEffect),
                new UIPropertyMetadata(new Point4D(240, 60, 120, 30), PixelShaderConstantCallback(0)));

        public static readonly DependencyProperty CapsuleProperty =
            DependencyProperty.Register("Capsule", typeof(Point4D), typeof(LiquidSliderCapsuleEffect),
                new UIPropertyMetadata(new Point4D(24, 14.5, 0, 0), PixelShaderConstantCallback(1)));

        public static readonly DependencyProperty OpticsProperty =
            DependencyProperty.Register("Optics",typeof(Point4D),typeof(LiquidSliderCapsuleEffect),
                new UIPropertyMetadata(new Point4D(1,1,1,0),PixelShaderConstantCallback(3)));
        public static readonly DependencyProperty MotionProperty =
            DependencyProperty.Register("Motion", typeof(Point4D), typeof(LiquidSliderCapsuleEffect),
                new UIPropertyMetadata(new Point4D(0, 0, 0, 0), PixelShaderConstantCallback(2)));

        public Brush Input
        {
            get { return (Brush)GetValue(InputProperty); }
            set { SetValue(InputProperty, value); }
        }

        public LiquidSliderCapsuleEffect()
        {
            if (SharedShader != null)
            {
                PixelShader = SharedShader;
                UpdateShaderValue(InputProperty);
                if(RenderCapability.IsPixelShaderVersionSupported(3,0)){
                    SetValue(BehindProperty,new VisualBrush(new DrawingVisual()));
                    UpdateShaderValue(BehindProperty);
                }
                UpdateShaderValue(BoxProperty);
                UpdateShaderValue(CapsuleProperty);
                UpdateShaderValue(MotionProperty);
                UpdateShaderValue(OpticsProperty);
            }
        }

        public void UpdateParams(double renderW, double renderH, double cx, double cy, double a, double b, double press, double clarity, double flow)
        {
            double rw = Math.Max(2.0, renderW);
            double rh = Math.Max(2.0, renderH);
            double safeB = Math.Max(3.0, Math.Min(a, b));
            double seg = Math.Max(0.0, a - safeB);
            double dispScale = GlassPreferences.Current.Bend/72 * safeB * (0.36 + 0.05 * press);
            double lightX = -0.54 + 0.23 * flow;

            var prefs=GlassPreferences.Current;
            SetValue(OpticsProperty,new Point4D(prefs.Reflections?prefs.Shine/80:0,prefs.Brightness/100,prefs.Saturation/100,prefs.Blur+(prefs.Frost?6:0)));
            SetValue(BoxProperty, new Point4D(rw, rh, cx, cy));
            SetValue(CapsuleProperty, new Point4D(seg, safeB, 1.92 / safeB, clarity));
            SetValue(MotionProperty, new Point4D(dispScale, 1.0 / rw, 1.0 / rh, lightX));
        }
    }

    /// <summary>
    /// Exact WPF adaptation of Liquid-Glass-v5 slider.js:
    /// - Real WPF Slider owns Value, Minimum, Maximum, TickFrequency, ValueChanged, bindings, keyboard & focus.
    /// - Separates semantic Slider.Value from presented DisplayFraction during rail taps (smooth monotonic travel, no overshoot).
    /// - Idle: opaque pearl-white 48x29 stadium capsule (track hidden; hover/Tab-focus do NOT activate glass).
    /// - Contact (press/hold/drag/key): smoothly scales +20% on both axes & crossfades to refracting optical glass.
    /// - Velocity strain layers ON TOP of 1.20x held scale (never shrinks below resting size).
    /// - Endpoints: 0% fades fill completely; 100% extends fill to very right edge and retracts smoothly on leaving 100%.
    /// - Clean lightweight fallback when LowEffectsMode is enabled or ps_3_0 shader is unavailable.
    /// </summary>
    public sealed class LiquidSliderSurface : FrameworkElement
    {
        public static readonly DependencyProperty TrackPaintProperty=DependencyProperty.RegisterAttached(
            "TrackPaint",typeof(Brush),typeof(LiquidSliderSurface),new PropertyMetadata(null,(obj,args)=>{
                var slider=obj as Slider;
                var surface=slider==null || slider.Template==null?null:slider.Template.FindName("PART_LiquidSurface",slider) as LiquidSliderSurface;
                if(surface!=null)surface.InvalidateVisual();
            }));
        public static void SetTrackPaint(Slider owner,Brush brush){owner.SetValue(TrackPaintProperty,brush);}
        public static Brush GetTrackPaint(Slider owner){return (Brush)owner.GetValue(TrackPaintProperty);}

        public const double BaseThumbWidth = 48.0;
        public const double BaseThumbHeight = 29.0;
        public const double TrackHeight = 5.0;
        public const double PadX = 18.0;

        private static readonly Brush TrackLineBrush = FreezeBrush(Color.FromArgb(140, 217, 217, 222));
        private static readonly Brush TrackFillBrush = FreezeBrush(Color.FromRgb(0, 138, 255)); // Iconic iOS blue fill (#008AFF)

        private static SolidColorBrush FreezeBrush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        private Slider _owner;
        private Window _ownerWindow;
        private LiquidSliderCapsuleEffect _shaderEffect;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private bool _renderingHooked;
        private bool _held;
        private string _pointerMode = ""; // "", "thumb", "rail", "drag"
        private Point _pressPt;
        private double _lastPointerX;
        private double _lastMotionMs;
        private double _lastTickMs;

        // Semantic fraction vs presented fraction
        private double _fraction;
        private double _shown;
        private bool _initialized;

        // Rail-tap monotonic travel
        private bool _travelActive;
        private double _travelFrom, _travelTo, _travelStartMs, _travelDurationMs, _travelElapsedMs;

        // Endpoint animations (0% fade & 100% right tail)
        private double _visibility = 1.0, _fadeFrom = 1.0, _fadeTo = 1.0, _fadeStartMs;
        private double _tail, _tailFrom, _tailTo, _tailAtMs, _tailElapsedMs;

        // Contact clarity & physics spring
        private double _clarity, _clearFrom, _clearTo, _clearAtMs;
        private double _pressure, _velocity, _flow, _stretch, _spring;
        private readonly HashSet<Key> _heldKeys = new HashSet<Key>();

        // Computed frame state (exposed for automated WPF verification tests!)
        private double _curCx, _curA = BaseThumbWidth * 0.5, _curB = BaseThumbHeight * 0.5, _curFillEnd;
        private bool _usingFallback;

        public double DisplayFraction { get { return _shown; } }
        public double SemanticFraction { get { return _fraction; } }
        public double Clarity { get { return _clarity; } }
        public double Pressure { get { return _pressure; } }
        public double HalfWidth { get { return _curA; } }
        public double HalfHeight { get { return _curB; } }
        public double FillEndX { get { return _curFillEnd; } }
        public double FillVisibility { get { return _visibility; } }
        public string PointerMode { get { return _pointerMode; } }
        public bool IsUsingShaderFallback { get { return _usingFallback; } }
        public bool IsActiveGlass { get { return _held || _heldKeys.Count > 0; } }

        public LiquidSliderSurface()
        {
            Height = 60;

            SnapsToDevicePixels = false;
            IsHitTestVisible = true;
            Cursor = Cursors.Hand;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += (s, e) => {if(_owner!=null){UpdateGeometryAndVisual();UpdateBackdrop();}};
        }

        private bool IsReducedMotion()
        {
            return !GlassPreferences.Motion;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _owner = TemplatedParent as Slider;
            if (_owner == null)
            {
                for (DependencyObject p = VisualTreeHelper.GetParent(this); p != null; p = VisualTreeHelper.GetParent(p))
                {
                    if (p is Slider) { _owner = (Slider)p; break; }
                }
            }
            if (_owner == null) return;

            _owner.ValueChanged -= OnOwnerValueChanged;
            WatchBounds(true);
            _owner.ValueChanged += OnOwnerValueChanged;
            _owner.PreviewMouseLeftButtonDown -= OnOwnerMouseDown;
            _owner.PreviewMouseLeftButtonDown += OnOwnerMouseDown;
            _owner.PreviewMouseMove -= OnOwnerMouseMove;
            _owner.PreviewMouseMove += OnOwnerMouseMove;
            _owner.PreviewMouseLeftButtonUp -= OnOwnerMouseUp;
            _owner.PreviewMouseLeftButtonUp += OnOwnerMouseUp;
            _owner.LostMouseCapture -= OnOwnerLostCapture;
            _owner.LostMouseCapture += OnOwnerLostCapture;
            _owner.LostKeyboardFocus -= OnOwnerLostFocus;
            _owner.LostKeyboardFocus += OnOwnerLostFocus;
            _owner.PreviewKeyDown -= OnOwnerKeyDown;
            _owner.PreviewKeyDown += OnOwnerKeyDown;
            _owner.PreviewKeyUp -= OnOwnerKeyUp;
            _owner.PreviewKeyUp += OnOwnerKeyUp;

            _ownerWindow = Window.GetWindow(_owner);
            if (_ownerWindow != null)
            {
                _ownerWindow.Deactivated -= OnWindowDeactivated;
                _ownerWindow.Deactivated += OnWindowDeactivated;
            }

            SyncFromOwner(true);
            SyncShaderMode();
            UpdateBackdrop();
            InvalidateVisual();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            ReleaseAllContact();
            StopRendering();
            if(_shaderEffect!=null && RenderCapability.IsPixelShaderVersionSupported(3,0))
                _shaderEffect.SetValue(LiquidSliderCapsuleEffect.BehindProperty,new VisualBrush(new DrawingVisual()));
            if (_owner != null)
            {
                WatchBounds(false);
                _owner.ValueChanged -= OnOwnerValueChanged;
                _owner.PreviewMouseLeftButtonDown -= OnOwnerMouseDown;
                _owner.PreviewMouseMove -= OnOwnerMouseMove;
                _owner.PreviewMouseLeftButtonUp -= OnOwnerMouseUp;
                _owner.LostMouseCapture -= OnOwnerLostCapture;
                _owner.LostKeyboardFocus -= OnOwnerLostFocus;
                _owner.PreviewKeyDown -= OnOwnerKeyDown;
                _owner.PreviewKeyUp -= OnOwnerKeyUp;
            }
            if (_ownerWindow != null) _ownerWindow.Deactivated -= OnWindowDeactivated;
        }

        public void SyncShaderMode()
        {
            bool wantShader = !LiquidGlassEngine.LowEffectsMode && LiquidSliderCapsuleEffect.IsShaderAvailable;
            _usingFallback = !wantShader;
            if (wantShader)
            {
                if (_shaderEffect == null) _shaderEffect = new LiquidSliderCapsuleEffect();
                if (!ReferenceEquals(Effect, _shaderEffect)) Effect = _shaderEffect;
            }
            else
            {
                if (Effect != null) Effect = null;
            }
            InvalidateVisual();
        }

        // Only ancestor fills and earlier siblings are eligible. Sampling the owner
        // or an ancestor visual directly would create a recursive VisualBrush.
        private void UpdateBackdrop()
        {
            if(_shaderEffect==null || ActualWidth<1 || ActualHeight<1 || !IsLoaded ||
               !RenderCapability.IsPixelShaderVersionSupported(3,0))return;
            var layers=new DrawingVisual();
            var bounds=new Rect(RenderSize);
            using(var dc=layers.RenderOpen()){
                dc.DrawRectangle(Brushes.Transparent,null,bounds);
                var nodes=new Stack<FrameworkElement>();
                for(FrameworkElement child=this;child!=null;child=VisualTreeHelper.GetParent(child) as FrameworkElement)
                    nodes.Push(child);
                while(nodes.Count>1){
                    var parent=nodes.Pop();
                    var panel=parent as Panel;
                    var border=parent as Border;
                    var brush=panel!=null?panel.Background:border!=null?border.Background:null;
                    var transform=TransformToAncestor(parent).Inverse;
                    if(transform==null)continue;
                    var rect=transform.TransformBounds(new Rect(parent.RenderSize));
                    if(brush!=null && brush!=Brushes.Transparent && rect.IntersectsWith(bounds))
                        dc.DrawRectangle(brush,null,rect);
                    if(panel==null)continue;
                    foreach(UIElement sibling in panel.Children){
                        if(sibling==nodes.Peek())break;
                        if(!sibling.IsVisible || (!(sibling is Image) && !(sibling is TextBlock) && !(sibling is System.Windows.Shapes.Shape)))continue;
                        var area=sibling.TransformToVisual(this).TransformBounds(new Rect(sibling.RenderSize));
                        if(area.IntersectsWith(bounds))
                            dc.DrawRectangle(new VisualBrush(sibling){AutoLayoutContent=false},null,area);
                    }
                }
            }
            _shaderEffect.SetValue(LiquidSliderCapsuleEffect.BehindProperty,
                new VisualBrush(layers){AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds,Stretch=Stretch.Fill});
        }

        private double RailWidth()
        {
            return Math.Max(BaseThumbWidth + 4.0, ActualWidth - 2.0 * PadX);
        }

        private double CalcFraction(double value)
        {
            if (_owner == null) return 0;
            double span = _owner.Maximum - _owner.Minimum;
            if (span <= 0) return 0;
            return Clamp((value - _owner.Minimum) / span, 0.0, 1.0);
        }

        private double SnapValueForFraction(double frac)
        {
            if (_owner == null) return 0;
            double min = _owner.Minimum, max = _owner.Maximum;
            if(frac>=1)return max;
            double v = min + Clamp(frac, 0.0, 1.0) * (max - min);
            if (_owner.IsSnapToTickEnabled && _owner.Ticks!=null && _owner.Ticks.Count>0)
            {
                double nearest=(v-min<max-v)?min:max;
                foreach(double tick in _owner.Ticks)
                    if(tick>=min && tick<=max && Math.Abs(v-tick)<Math.Abs(v-nearest)) nearest=tick;
                return nearest;
            }
            if (_owner.IsSnapToTickEnabled && _owner.TickFrequency > 0)
            {
                double step = _owner.TickFrequency;
                double candidate=min + Math.Round((v - min) / step,MidpointRounding.AwayFromZero) * step;
                v = Math.Abs(max-v)<Math.Abs(candidate-v)?max:candidate;
            }
            return Clamp(v, min, max);
        }

        private void SyncFromOwner(bool instant)
        {
            if (_owner == null) return;
            double next = CalcFraction(_owner.Value);
            double now = _clock.Elapsed.TotalMilliseconds;

            if (!_initialized || instant || IsReducedMotion())
            {
                _initialized = true;
                _fraction = next;
                _shown = next;
                _travelActive = false;
                _tail = _tailFrom = _tailTo = (next >= 0.99999 ? 1.0 : 0.0);
                _tailAtMs = now;
                _visibility = _fadeFrom = _fadeTo = (next > 0.00001 ? 1.0 : 0.0);
                _fadeStartMs = now;
                UpdateGeometryAndVisual();
                return;
            }

            if (Math.Abs(next - _fraction) < 0.000001) return;
            _fraction = next;

            if (_pointerMode == "rail")
            {
                double dist = Math.Abs(next - _shown);
                if (dist < 0.00001) { _shown = next; _travelActive = false; }
                else
                {
                    _travelActive = true;
                    _travelFrom = _shown;
                    _travelTo = next;
                    _travelStartMs = now;
                    _travelElapsedMs = 0;
                    _travelDurationMs = 145.0 + 85.0 * Math.Sqrt(dist);
                }
            }
            else
            {
                _shown = next;
                _travelActive = false;
            }

            StartRendering();
        }

        private void RangeChanged(object sender,EventArgs e){SyncFromOwner(true);}
        private void WatchBounds(bool attach)
        {
            foreach(var prop in new[]{Slider.MinimumProperty,Slider.MaximumProperty}){
                var descriptor=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(prop,typeof(Slider));
                descriptor.RemoveValueChanged(_owner,RangeChanged);
                if(attach)descriptor.AddValueChanged(_owner,RangeChanged);
            }
        }

        private void OnOwnerValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            SyncFromOwner(false);
        }

        private void SetMaterialContact()
        {
            double goal = (_held || _heldKeys.Count > 0) ? 1.0 : 0.0;
            if (Math.Abs(goal - _clearTo) < 0.0001) return;
            _clearFrom = _clarity;
            _clearTo = goal;
            _clearAtMs = _clock.Elapsed.TotalMilliseconds;
            if (IsReducedMotion())
            {
                _clarity = goal;
                _pressure = goal;
            }
            StartRendering();
        }

        private double AxisLength {get{return _owner.Orientation==Orientation.Vertical?_owner.ActualHeight:_owner.ActualWidth;}}
        private Point AxisPoint(Point p){return _owner.Orientation==Orientation.Vertical?new Point(AxisLength-p.Y,p.X):p;}
        private double PointerFraction(Point ptOnOwner)
        {
            double w = _owner != null ? Math.Max(BaseThumbWidth + 4.0, AxisLength) : RailWidth();
            double usable = Math.Max(1.0, w - BaseThumbWidth);
            return Clamp((ptOnOwner.X - BaseThumbWidth * 0.5) / usable, 0.0, 1.0);
        }

        private void OnOwnerMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_owner == null || !_owner.IsEnabled || e.ChangedButton != MouseButton.Left) return;
            _owner.Focus();
            Point pt = AxisPoint(e.GetPosition(_owner));
            double w = Math.Max(BaseThumbWidth + 4.0, AxisLength);
            double cx = BaseThumbWidth * 0.5 + (w - BaseThumbWidth) * _shown;
            double hitHalf = BaseThumbWidth * 0.5 * (1.0 + 0.20 * _pressure);

            _pointerMode = Math.Abs(pt.X - cx) > hitHalf ? "rail" : "thumb";
            _held = true;
            _pressPt = pt;
            _lastPointerX = pt.X;
            _lastMotionMs = _lastTickMs = _clock.Elapsed.TotalMilliseconds;
            if(!_owner.CaptureMouse()){ReleasePointer(true);return;}
            if(_pointerMode=="thumb" && _travelActive){
                _travelActive=false;
                _owner.SetCurrentValue(Slider.ValueProperty,SnapValueForFraction(_shown));
            }
            SetMaterialContact();

            if (_pointerMode == "rail")
            {
                // Semantic value updates immediately ONCE; visible capsule & fill glide smoothly!
                double targetVal = SnapValueForFraction(PointerFraction(pt));
                if (Math.Abs(_owner.Value - targetVal) > 1e-9)
                    _owner.SetCurrentValue(Slider.ValueProperty,targetVal);
                else
                    SyncFromOwner(false);
            }
            e.Handled = true;
            StartRendering();
        }

        private void OnOwnerMouseMove(object sender, MouseEventArgs e)
        {
            if (!_held || _owner == null) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                ReleasePointer(false);
                return;
            }
            Point pt = AxisPoint(e.GetPosition(_owner));
            double dist = Math.Sqrt((pt.X - _pressPt.X) * (pt.X - _pressPt.X) + (pt.Y - _pressPt.Y) * (pt.Y - _pressPt.Y));
            if (_pointerMode != "drag" && dist > 3.0)
            {
                _pointerMode = "drag";
                _travelActive = false;
                _shown = _fraction;
            }
            if (_pointerMode == "drag")
            {
                double now = _clock.Elapsed.TotalMilliseconds;
                double dtMs = Clamp(now - _lastMotionMs, 8.0, 50.0);
                _velocity = Math.Tanh((pt.X - _lastPointerX) / dtMs * 1.65);
                _lastPointerX = pt.X;
                _lastMotionMs = now;

                double targetVal = SnapValueForFraction(PointerFraction(pt));
                if (Math.Abs(_owner.Value - targetVal) > 1e-9)
                    _owner.SetCurrentValue(Slider.ValueProperty,targetVal);
                _shown = _fraction;
                StartRendering();
            }
            e.Handled = true;
        }

        private void OnOwnerMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_held) return;
            ReleasePointer(false);
            e.Handled = true;
        }

        private void OnOwnerLostCapture(object sender, MouseEventArgs e)
        {
            if (_held) ReleasePointer(true);
        }

        private void OnOwnerLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ReleaseAllContact();
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            ReleaseAllContact();
        }

        private static bool IsRangeKey(Key k)
        {
            return k == Key.Left || k == Key.Right || k == Key.Up || k == Key.Down ||
                   k == Key.PageUp || k == Key.PageDown || k == Key.Home || k == Key.End;
        }

        private void OnOwnerKeyDown(object sender, KeyEventArgs e)
        {
            if (!IsRangeKey(e.Key)) return;
            if (!_held) _pointerMode = "";
            _heldKeys.Add(e.Key);
            SetMaterialContact();
        }

        private void OnOwnerKeyUp(object sender, KeyEventArgs e)
        {
            if (_heldKeys.Remove(e.Key)) SetMaterialContact();
        }

        public void ReleasePointer(bool cancelled)
        {
            if (!_held) return;
            _held = false;
            _velocity = 0;
            if (cancelled)
            {
                _pointerMode = "";
                _travelActive = false;
                _shown = _fraction;
            }
            if (_owner != null && _owner.IsMouseCaptured) _owner.ReleaseMouseCapture();
            SetMaterialContact();
            StartRendering();
        }

        public void ReleaseAllContact()
        {
            _heldKeys.Clear();
            _held = false;
            _pointerMode = "";
            _velocity = 0;
            if (_owner != null && _owner.IsMouseCaptured) _owner.ReleaseMouseCapture();
            SetMaterialContact();
            StartRendering();
        }

        private void StartRendering()
        {
            if (LiquidGlassEngine.IsWindowPaused) { StepSimulation(_clock.Elapsed.TotalMilliseconds); return; }
            if (!_renderingHooked)
            {
                _lastTickMs = _clock.Elapsed.TotalMilliseconds;
                CompositionTarget.Rendering += OnRenderTick;
                _renderingHooked = true;
            }
        }

        private void StopRendering()
        {
            if (_renderingHooked)
            {
                CompositionTarget.Rendering -= OnRenderTick;
                _renderingHooked = false;
            }
        }

        private void OnRenderTick(object sender, EventArgs e)
        {
            StepSimulation(_clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>
        /// Deterministic simulation step (also callable directly from unit/UI tests).
        /// </summary>
        public void StepSimulation(double nowMs)
        {
            bool quiet = IsReducedMotion();
            double dt = Clamp(nowMs - _lastTickMs, 1.0, 40.0) / 1000.0;
            _lastTickMs = nowMs;

            // 1. Rail-tap monotonic travel (smoothstep, zero overshoot)
            if (_travelActive)
            {
                if (quiet)
                {
                    _shown = _fraction;
                    _travelActive = false;
                }
                else
                {
                    _travelElapsedMs += Clamp(nowMs - _travelStartMs, 0.0, 48.0);
                    _travelStartMs = nowMs;
                    double t = Clamp(_travelElapsedMs / Math.Max(1.0, _travelDurationMs), 0.0, 1.0);
                    if (t >= 1.0) { _shown = _travelTo; _travelActive = false; }
                    else
                    {
                        double sm = t * t * (3.0 - 2.0 * t);
                        _shown = _travelFrom + (_travelTo - _travelFrom) * sm;
                    }
                }
            }

            // 2. Endpoint 100% right-tail & 0% fill fade
            double maxTarget = (_shown >= 0.99999) ? 1.0 : 0.0;
            double visTarget = (_shown > 0.00001) ? 1.0 : 0.0;
            if (quiet)
            {
                _tail = _tailFrom = _tailTo = maxTarget;
                _visibility = _fadeFrom = _fadeTo = visTarget;
            }
            else
            {
                if (Math.Abs(_tailTo - maxTarget) > 0.0001) { _tailFrom = _tail; _tailTo = maxTarget; _tailAtMs = nowMs; _tailElapsedMs = 0; }
                if (Math.Abs(_tailFrom - _tailTo) > 0.0001)
                {
                    double dur = _tailTo > 0.5 ? 245.0 : 165.0;
                    _tailElapsedMs += Clamp(nowMs - _tailAtMs, 0.0, 48.0);
                    _tailAtMs = nowMs;
                    double tt = Clamp(_tailElapsedMs / dur, 0.0, 1.0);
                    _tail = tt >= 1.0 ? _tailTo : (_tailFrom + (_tailTo - _tailFrom) * tt * tt * (3.0 - 2.0 * tt));
                }

                if (Math.Abs(_fadeTo - visTarget) > 0.0001) { _fadeFrom = _visibility; _fadeTo = visTarget; _fadeStartMs = nowMs; }
                double ft = Clamp((nowMs - _fadeStartMs) / (_fadeTo > 0.5 ? 130.0 : 230.0), 0.0, 1.0);
                _visibility = ft >= 1.0 ? _fadeTo : (_fadeFrom + (_fadeTo - _fadeFrom) * ft * ft * (3.0 - 2.0 * ft));
            }

            // 3. Material clarity crossfade (120ms to glass, 165ms back to opaque white)
            if (quiet || Math.Abs(_clearFrom - _clearTo) < 0.0001) _clarity = _clearTo;
            else
            {
                double ct = Clamp((nowMs - _clearAtMs) / (_clearTo > 0.5 ? 120.0 : 165.0), 0.0, 1.0);
                _clarity = ct >= 1.0 ? _clearTo : (_clearFrom + (_clearTo - _clearFrom) * ct * ct * (3.0 - 2.0 * ct));
            }

            // 4. Held scale (+20%) & velocity spring deformation layered on top
            if (!_held || (nowMs - _lastMotionMs) > 62.0 || quiet) _velocity = 0;
            double target = (_held || _heldKeys.Count > 0) ? 1.0 : 0.0;
            if (quiet) { _pressure = target; _flow = _stretch = _spring = 0; }
            else
            {
                _pressure += (target - _pressure) * (1.0 - Math.Exp(-dt * 31.0));
                _flow += (_velocity - _flow) * (1.0 - Math.Exp(-dt * 34.0));
                int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.007));
                double hStep = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    _spring += ((Math.Abs(_velocity) - _stretch) * 1450.0 - 48.0 * _spring) * hStep;
                    _stretch += _spring * hStep;
                }
            }

            bool physActive = Math.Abs(_velocity) > 0.001 || Math.Abs(_flow) > 0.002 ||
                              Math.Abs(target - _pressure) > 0.002 || Math.Abs(_stretch) > 0.002 || Math.Abs(_spring) > 0.03;
            if (!physActive) { _pressure = target; _flow = _stretch = _spring = 0; }

            UpdateGeometryAndVisual();

            bool stillAnimating = _travelActive || physActive ||
                                  Math.Abs(_visibility - _fadeTo) > 0.001 ||
                                  Math.Abs(_tail - _tailTo) > 0.001 ||
                                  Math.Abs(_clarity - _clearTo) > 0.001;
            if (!stillAnimating) StopRendering();
        }

        private void UpdateGeometryAndVisual()
        {
            double w = RailWidth();
            double heldScale = 1.0 + 0.20 * _pressure;
            _curA = (BaseThumbWidth * 0.5) * heldScale * (1.0 + 0.07 * _stretch);
            _curB = Math.Min(_curA, (BaseThumbHeight * 0.5) * heldScale * (1.0 - 0.042 * _stretch));
            _curCx = BaseThumbWidth * 0.5 + (w - BaseThumbWidth) * _shown;

            // Near-max smooth right-tail extension (reaches very right edge at 100%, retracts cleanly on leaving 100%)
            double near = Clamp(1.0 - (1.0 - _shown) * (w - BaseThumbWidth) / Math.Max(1.0, BaseThumbWidth * 0.70), 0.0, 1.0);
            double nearSmooth = near * near * (3.0 - 2.0 * near);
            _curFillEnd = Math.Min(w, _curCx + (w - _curCx) * _tail * nearSmooth);

            SyncShaderMode();
            if (!_usingFallback && _shaderEffect != null)
            {
                _shaderEffect.UpdateParams(ActualWidth, ActualHeight, _curCx + PadX, ActualHeight * 0.5, _curA, _curB, _pressure, _clarity, _flow);
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double rw = ActualWidth;
            double rh = ActualHeight;
            if (rw < 4 || rh < 4) return;

            double w = RailWidth();
            double cy = rh * 0.5;
            double halfTrack = TrackHeight * 0.5;

            // 1. Transparent full-bounds hit/shader canvas so ShaderEffect covers PadX margins cleanly
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, rw, rh));

            // 2. Thin gray track (rounded stadium ends)
            var spectrum = _owner == null ? null : GetTrackPaint(_owner);
            dc.DrawRoundedRectangle(spectrum ?? TrackLineBrush, null, new Rect(PadX, cy - halfTrack, w, TrackHeight), halfTrack, halfTrack);

            // 3. Theme-matched fill (red in New Year theme, accent color in other themes; invisible at 0%, full right edge at 100%)
            if (spectrum==null && _visibility > 0.001 && _curFillEnd > 0.001)
            {
                double fillLen = _curFillEnd * _visibility;
                if (fillLen > 0.2)
                {
                    var fillBrush = new SolidColorBrush(LiquidGlassEngine.AccentColor);
                    dc.PushOpacity(_visibility);
                    double fr = Math.Min(halfTrack, fillLen * 0.5);
                    dc.DrawRoundedRectangle(fillBrush, null, new Rect(PadX, cy - halfTrack, fillLen, TrackHeight), fr, fr);
                    dc.Pop();
                }
            }

            // 4. Lightweight fallback capsule ONLY when shader is disabled / LowEffectsMode
            if (_usingFallback)
            {
                double cx = _curCx + PadX;
                Rect capRect = new Rect(cx - _curA, cy - _curB, _curA * 2.0, _curB * 2.0);
                // Soft contact shadow
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)), null,
                    new Rect(capRect.X, capRect.Y + 2.5, capRect.Width, capRect.Height), _curB, _curB);
                // Opaque white at clarity=0 -> translucent specular glass at clarity=1
                byte bodyA = (byte)Math.Round(255.0 * (1.0 - 0.68 * _clarity));
                var bodyBrush = new SolidColorBrush(Color.FromArgb(bodyA, 250, 252, 255));
                var rimPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(160 + 85 * _clarity), 255, 255, 255)), 1.25);
                dc.DrawRoundedRectangle(bodyBrush, rimPen, capRect, _curB, _curB);
            }
        }

        private static double Clamp(double x, double lo, double hi) { return x < lo ? lo : (x > hi ? hi : x); }
    }

    /// <summary>
    /// Unified Liquid Glass v5 Toggle Switch (CheckBox) using the EXACT same ps_2_0 optical capsule shader
    /// as LiquidSliderSurface:
    /// - Idle: opaque pearl-white capsule (28x22, radius h/2) on emerald/gray pill track (track hidden behind capsule)
    /// - Pressed/toggling: scales up ~16%, morphs into transparent refracting optical glass showing the real track beneath,
    ///   glides smoothly with elastic stretch, and returns to opaque pearl-white on release.
    /// - Respects LowEffectsMode and SystemParameters.ClientAreaAnimation.
    /// </summary>
    public sealed class LiquidSwitchSurface : FrameworkElement
    {
        private const double TrackW = 52.0;
        private const double TrackH = 28.0;
        private const double BaseThumbW = 28.0;
        private const double BaseThumbH = 22.0;
        private const double PadX = 8.0;
        private const double PadY = 6.0;

        private CheckBox _owner;
        private LiquidSliderCapsuleEffect _shader;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private bool _renderingHooked;
        private bool _held;
        private bool _usingFallback;

        private double _pos; // 0 = OFF, 1 = ON
        private double _posTarget;
        private double _clarity, _clearFrom, _clearTo, _clearAtMs;
        private double _pressure, _stretch, _spring, _lastTickMs;

        public LiquidSwitchSurface()
        {
            Width = TrackW + PadX * 2.0;
            Height = TrackH + PadY * 2.0;
            Margin = new Thickness(-PadX, -PadY, 10 - PadX, -PadY);
            SnapsToDevicePixels = false;
            IsHitTestVisible = false;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private bool IsReducedMotion()
        {
            return !GlassPreferences.Motion;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _owner = TemplatedParent as CheckBox;
            if (_owner == null)
            {
                for (DependencyObject p = VisualTreeHelper.GetParent(this); p != null; p = VisualTreeHelper.GetParent(p))
                {
                    if (p is CheckBox) { _owner = (CheckBox)p; break; }
                }
            }
            if (_owner == null) return;

            _owner.Checked -= OnCheckedChanged;
            _owner.Unchecked -= OnCheckedChanged;
            _owner.Checked += OnCheckedChanged;
            _owner.Unchecked += OnCheckedChanged;
            _owner.PreviewMouseLeftButtonDown -= OnOwnerDown;
            _owner.PreviewMouseLeftButtonDown += OnOwnerDown;
            _owner.PreviewMouseMove-=MoveSwitch;
            _owner.PreviewMouseMove+=MoveSwitch;
            _owner.PreviewMouseLeftButtonUp -= OnOwnerUp;
            _owner.PreviewMouseLeftButtonUp += OnOwnerUp;
            _owner.LostMouseCapture -= OnOwnerCancel;
            _owner.LostMouseCapture += OnOwnerCancel;

            _pos = _posTarget = (_owner.IsChecked == true ? 1.0 : 0.0);
            _clarity = _clearFrom = _clearTo = 0.0;
            _pressure = _stretch = _spring = 0.0;
            SyncShaderMode();
            UpdateVisual();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopRendering();
            if (_owner != null)
            {
                _owner.Checked -= OnCheckedChanged;
                _owner.Unchecked -= OnCheckedChanged;
                _owner.PreviewMouseMove-=MoveSwitch;
                _owner.PreviewMouseLeftButtonDown -= OnOwnerDown;
                _owner.PreviewMouseLeftButtonUp -= OnOwnerUp;
                _owner.LostMouseCapture -= OnOwnerCancel;
            }
        }

        public void SyncShaderMode()
        {
            bool wantShader = !LiquidGlassEngine.LowEffectsMode && LiquidSliderCapsuleEffect.IsShaderAvailable;
            _usingFallback = !wantShader;
            if (wantShader)
            {
                if (_shader == null) _shader = new LiquidSliderCapsuleEffect();
                if (!ReferenceEquals(Effect, _shader)) Effect = _shader;
            }
            else if (Effect != null)
            {
                Effect = null;
            }
            UpdateVisual();
        }

        private bool canDrag,dragging;
        private double startX,startPosition;
        private void MoveSwitch(object sender,MouseEventArgs e)
        {
            if(!_held || !canDrag || !_owner.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            double dx=e.GetPosition(this).X-startX;
            if(!dragging && Math.Abs(dx)<SystemParameters.MinimumHorizontalDragDistance)return;
            dragging=true;
            _pos=_posTarget=Math.Max(0,Math.Min(1,startPosition+dx/(TrackW-BaseThumbW-6)));
            UpdateVisual();
            e.Handled=true;
        }

        private void OnOwnerDown(object sender, MouseButtonEventArgs e)
        {
            if (_owner == null || !_owner.IsEnabled) return;
            Point pt=e.GetPosition(this);
            canDrag=pt.X>=PadX && pt.X<=PadX+TrackW;
            dragging=false;
            startX=pt.X;
            startPosition=_pos;
            _held = true;
            SetClarityGoal(1.0);
            StartRendering();
        }

        private void OnOwnerUp(object sender, MouseButtonEventArgs e)
        {
            if(dragging){
                bool next=_pos>=.5;
                dragging=false;
                e.Handled=true;
                _owner.ReleaseMouseCapture();
                if(_owner.IsEnabled && _owner.IsChecked!=next){
                    _owner.SetCurrentValue(CheckBox.IsCheckedProperty,(bool?)next);
                    _owner.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,_owner));
                }
                _posTarget=_owner.IsChecked==true?1:0;
            }
            _held = false;
            SetClarityGoal(0.0);
            StartRendering();
        }

        private void OnOwnerCancel(object sender, MouseEventArgs e)
        {
            dragging=canDrag=false;
            _posTarget=_owner.IsChecked==true?1:0;
            _held = false;
            SetClarityGoal(0.0);
            StartRendering();
        }

        private void OnCheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_owner == null) return;
            _posTarget = _owner.IsChecked == true ? 1.0 : 0.0;
            if (IsReducedMotion())
            {
                _pos = _posTarget;
                _clarity = _held ? 1.0 : 0.0;
                _pressure = _held ? 1.0 : 0.0;
                _stretch = _spring = 0.0;
                UpdateVisual();
                return;
            }
            _spring += 9.5; // gentle liquid droplet elongation impulse during switch glide
            StartRendering();
        }

        private void SetClarityGoal(double goal)
        {
            if (Math.Abs(goal - _clearTo) < 0.0001) return;
            _clearFrom = _clarity;
            _clearTo = goal;
            _clearAtMs = _clock.Elapsed.TotalMilliseconds;
            if (IsReducedMotion()) { _clarity = goal; _pressure = goal; }
        }

        private void StartRendering()
        {
            if (LiquidGlassEngine.IsWindowPaused) { UpdateVisual(); return; }
            if (!_renderingHooked)
            {
                _lastTickMs = _clock.Elapsed.TotalMilliseconds;
                CompositionTarget.Rendering += OnTick;
                _renderingHooked = true;
            }
        }

        private void StopRendering()
        {
            if (_renderingHooked)
            {
                CompositionTarget.Rendering -= OnTick;
                _renderingHooked = false;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalMilliseconds;
            double dt = Math.Max(0.001, Math.Min(0.04, (now - _lastTickMs) / 1000.0));
            _lastTickMs = now;

            bool quiet = IsReducedMotion();
            if (quiet)
            {
                _pos = _posTarget;
                _clarity = _clearTo;
                _pressure = _held ? 1.0 : 0.0;
                _stretch = _spring = 0.0;
                UpdateVisual();
                StopRendering();
                return;
            }

            // Smooth exponential glide of switch position
            _pos += (_posTarget - _pos) * (1.0 - Math.Exp(-dt * 18.0));
            if (Math.Abs(_posTarget - _pos) < 0.002) _pos = _posTarget;

            // Clarity crossfade (110ms -> glass, 165ms -> opaque pearl)
            if (Math.Abs(_clearFrom - _clearTo) > 0.0001)
            {
                double ct = Math.Max(0.0, Math.Min(1.0, (now - _clearAtMs) / (_clearTo > 0.5 ? 110.0 : 165.0)));
                _clarity = ct >= 1.0 ? _clearTo : (_clearFrom + (_clearTo - _clearFrom) * ct * ct * (3.0 - 2.0 * ct));
            }
            else _clarity = _clearTo;

            // Held scale (+16%) & damped stretch spring
            double targetP = _held ? 1.0 : 0.0;
            _pressure += (targetP - _pressure) * (1.0 - Math.Exp(-dt * 28.0));
            _spring += ((0.0 - _stretch) * 420.0 - 26.0 * _spring) * dt;
            _stretch += _spring * dt;

            bool moving = Math.Abs(_posTarget - _pos) > 0.002 ||
                          Math.Abs(_clarity - _clearTo) > 0.002 ||
                          Math.Abs(targetP - _pressure) > 0.002 ||
                          Math.Abs(_stretch) > 0.003 || Math.Abs(_spring) > 0.02;
            if (!moving)
            {
                _pos = _posTarget; _clarity = _clearTo; _pressure = targetP; _stretch = _spring = 0.0;
                StopRendering();
            }
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            double heldScale = 1.0 + 0.16 * _pressure;
            double a = (BaseThumbW * 0.5) * heldScale * (1.0 + 0.14 * Math.Max(0.0, _stretch));
            double b = Math.Min(a, (BaseThumbH * 0.5) * heldScale * (1.0 - 0.06 * Math.Max(0.0, _stretch)));
            double travelSpan = TrackW - BaseThumbW - 6.0;
            double cx = PadX + 3.0 + BaseThumbW * 0.5 + travelSpan * _pos;
            double cy = PadY + TrackH * 0.5;

            if (!_usingFallback && _shader != null)
            {
                _shader.UpdateParams(Width, Height, cx, cy, a, b, _pressure, _clarity, 0.0);
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height));

            // Interpolate track color smoothly from dark glass gray (OFF) -> current theme accent (ON)
            Color acc = LiquidGlassEngine.AccentColor;
            byte r = (byte)Math.Round(24 + (acc.R - 24) * _pos);
            byte g = (byte)Math.Round(54 + (acc.G - 54) * _pos);
            byte bl = (byte)Math.Round(44 + (acc.B - 44) * _pos);
            byte al = (byte)Math.Round(175 + (60) * _pos);
            var trackBrush = new SolidColorBrush(Color.FromArgb(al, r, g, bl));
            var trackPen = new Pen(new SolidColorBrush(Color.FromArgb(110, 180, 235, 210)), 1.0);
            dc.DrawRoundedRectangle(trackBrush, trackPen, new Rect(PadX, PadY, TrackW, TrackH), TrackH * 0.5, TrackH * 0.5);

            if (_usingFallback)
            {
                double heldScale = 1.0 + 0.16 * _pressure;
                double a = (BaseThumbW * 0.5) * heldScale;
                double b = (BaseThumbH * 0.5) * heldScale;
                double travelSpan = TrackW - BaseThumbW - 6.0;
                double cx = PadX + 3.0 + BaseThumbW * 0.5 + travelSpan * _pos;
                double cy = PadY + TrackH * 0.5;
                byte bodyA = (byte)Math.Round(255.0 * (1.0 - 0.65 * _clarity));
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(bodyA, 250, 252, 255)),
                    new Pen(new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), 1.2),
                    new Rect(cx - a, cy - b, a * 2.0, b * 2.0), b, b);
            }
        }
    }
}
