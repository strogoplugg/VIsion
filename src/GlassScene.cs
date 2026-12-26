using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Diagnostics;

namespace ReVIvedRadmin
{
    public sealed class GlassPreferences
    {
        internal static GlassPreferences Current = new GlassPreferences();
        public double Size=100, Bend=28, Blur=0, Shine=80, Brightness=100, Saturation=100;
        public bool Reflections=true, Frost, Animations=true, Pulse, Sound, BendV2DefaultApplied;
        internal static bool Motion { get { return Current.Animations && !LiquidGlassEngine.LowEffectsMode && SystemParameters.ClientAreaAnimation; } }
        internal static bool Hardware { get { return !LiquidGlassEngine.LowEffectsMode && LiquidGlassEffect.IsShaderAvailable && RenderCapability.IsPixelShaderVersionSupported(3,0); } }
    }

    public partial class MainWindow
    {
        private static string GT(string ru,string en,string uk) {return L.Lang=="en"?en:L.Lang=="uk"?uk:ru;}
        private void ShareGlass(Window dialog)
        {
            LiquidGlassEngine.SetMotion(dialog,GlassPreferences.Motion);
            foreach(var resources in Resources.MergedDictionaries)
                if(!dialog.Resources.MergedDictionaries.Contains(resources))dialog.Resources.MergedDictionaries.Add(resources);
        }

        private void SyncButtons(DependencyObject node)
        {
            if(node is UIElement && !((UIElement)node).IsVisible)return;
            var b=node as Button;
            if(b!=null){StyleGlass(b);return;}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)SyncButtons(VisualTreeHelper.GetChild(node,i));
        }
        private Grid glassRoot;
        private Action<bool> flyout;
        private Action dismissGlass, resumeGlass;
        private static VisualBrush Sample(Visual visual)
        {
            return new VisualBrush(visual){AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};
        }

        private Grid InstallGlassMenu(Grid source)
        {
            resumeGlass=null;
            var root=glassRoot=new Grid{ClipToBounds=true};
            root.Children.Add(source);
            var hostShift=new TranslateTransform();
            var host=_glassMenuHost=new Grid{Width=258,Height=288,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,14,14),RenderTransform=hostShift,Visibility=CanAdmin?Visibility.Visible:Visibility.Collapsed,IsEnabled=CanAdmin};
            root.Children.Add(host);
            var brush=Sample(source);
            var fx=new LiquidGlassEffect();
            var lens=new Border{Background=brush,IsHitTestVisible=false};
            host.Children.Add(lens);
            var list=_glassMenuList=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,34,0,0)};
            host.Children.Add(list);
            var trigger=new Button{Width=42,Height=42,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,2),
                Content="•••",Background=Brushes.Transparent,Foreground=TextMain,ToolTip=GT("Меню","Menu","Меню"),FontSize=17};
            // Only the material draws a silhouette. Keep the native button for input and UIA.
            trigger.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
                    <Border Background='Transparent' CornerRadius='21'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                  </ControlTemplate>");
            trigger.FocusVisualStyle=null;
            System.Windows.Automation.AutomationProperties.SetName(trigger,trigger.ToolTip.ToString());
            host.Children.Add(trigger);
            double state=0;
            bool open=false;
            var rotation=new RotateTransform();
            trigger.RenderTransformOrigin=new Point(.5,.5);
            trigger.RenderTransform=rotation;
            var slide=new TranslateTransform();
            list.RenderTransform=slide;
            var watch=new Stopwatch();
            Action draw=()=>{
                double t=state*state*(3-2*state);
                hostShift.X=100*(1-t);
                bool gpu=GlassPreferences.Hardware;
                lens.Effect=gpu?fx:null;
                if(gpu){
                    lens.Width=258; lens.Height=288; lens.Margin=new Thickness();
                    var pt=host.TranslatePoint(new Point(),source);
                    brush.Viewbox=new Rect(pt.X,pt.Y,258,288);
                    var themeTint=BlendInk(BgCard,Primary,.22);
                    fx.Tint=new System.Windows.Media.Media3D.Point4D(themeTint.R/255.0,themeTint.G/255.0,themeTint.B/255.0,.64);
                    fx.Morph=t;
                    fx.Configure(258,288,30,.83,.84,.64);
                    lens.Background=brush;
                }else{
                    lens.HorizontalAlignment=HorizontalAlignment.Center;
                    lens.VerticalAlignment=VerticalAlignment.Bottom;
                    lens.Margin=new Thickness(0,0,0,2);
                    lens.Width=42+204*t; lens.Height=42+228*t;
                    lens.CornerRadius=new CornerRadius(21+10*t);
                    lens.Background=new SolidColorBrush(BlendInk(BgCard,Primary,.22));
                }
                // The glyph rotates in place as the panel morphs and glides leftward.
                rotation.Angle=(t<.5?t:t-1)*-90;
                trigger.Content=t<.5?"•••":"×";
                trigger.Opacity=.55+.45*Math.Abs(2*t-1);
                list.Opacity=Math.Max(0,Math.Min(1,(t-.83)/.17));
                list.Visibility=list.Opacity>0?Visibility.Visible:Visibility.Hidden;
                list.IsHitTestVisible=open && t>.88;
                slide.X=56*(1-t);
                slide.Y=36*(1-t);
            };
            var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(RustCore.TargetFrameMs)};
            Action stop=()=>{
                timer.Stop();
                watch.Reset();
            };
            timer.Tick+=(s,e)=>{
                double delta=watch.Elapsed.TotalMilliseconds/360;
                watch.Restart();
                state=Math.Min(1,Math.Max(0,state+(open?delta:-delta)));
                draw();
                if(state==(open?1:0))stop();
            };
            Action<bool> show=flyout=value=>{
                if(value && !CanAdmin)value=false;
                open=value;
                if(GlassPreferences.Motion && root.IsLoaded && IsVisible && WindowState!=WindowState.Minimized){
                    if(!watch.IsRunning){watch.Start();timer.Start();}
                }
                else {stop();state=open?1:0;draw();}
            };
            Action<string,Action> item=(text,action)=>{
                var b=MakeButton(text,BgInput,208,39);
                b.Margin=new Thickness(0,4,0,4);
                b.Click+=(s,e)=>{show(false);action();};
                list.Children.Add(b);
            };
            item(L.T("nav_account"),()=>SelectPage(5));
            item(GT("Линза","Lens","Лінза"),OpenGlass);
            _glassMenuItem=(Button)list.Children[list.Children.Count-1];
            item(L.T("nav_settings"),()=>SelectPage(6));
            item(GT("Выйти","Exit","Вийти"),()=>{exiting=true;Close();});
            trigger.Click+=(s,e)=>show(!open);
            root.PreviewMouseDown+=(s,e)=>{if(open && !list.IsMouseOver && !trigger.IsMouseOver)show(false);};
            root.PreviewKeyDown+=(s,e)=>{
                if(!open)return;
                if(e.Key==Key.Escape){show(false);trigger.Focus();e.Handled=true;}
                else if(Keyboard.Modifiers==ModifierKeys.Control)show(false);
                else if(trigger.IsKeyboardFocused && (e.Key==Key.Up || e.Key==Key.Tab) && list.IsVisible){
                    ((Button)list.Children[0]).Focus();e.Handled=true;
                }
            };
            root.GotKeyboardFocus+=(s,e)=>{if(open && !host.IsKeyboardFocusWithin)show(false);};
            EventHandler lost=(s,e)=>{if(open)show(false);};
            root.Loaded+=(s,e)=>{Deactivated+=lost;draw();};
            host.IsVisibleChanged+=(s,e)=>{if(host.IsVisible)draw();};
            root.Unloaded+=(s,e)=>{Deactivated-=lost;stop();};
            root.SizeChanged+=(s,e)=>draw();
            return root;
        }

        private void OpenGlass()
        {
            if(!CanAdmin || dismissGlass!=null)return;
            if(resumeGlass!=null){resumeGlass();return;}
            var p=GlassPreferences.Current;
            var view=new Grid{Background=BgWindow,Focusable=true};
            KeyboardNavigation.SetTabNavigation(view,KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetControlTabNavigation(view,KeyboardNavigationMode.Cycle);
            view.ColumnDefinitions.Add(new ColumnDefinition());
            var side=new ColumnDefinition{Width=new GridLength(370)};
            view.ColumnDefinitions.Add(side);
            var scene=new Grid{ClipToBounds=true,Background=BgSidebar,Focusable=true};
            view.Children.Add(scene);
            var background=new Grid{Background=Brushes.White};
            scene.Children.Add(background);
            var photo=new Image{Stretch=Stretch.UniformToFill};
            background.Children.Add(photo);
            var letters=new TextBlock{Text="VIsion\nAa  Bb  Cc\nЖ  Я  Ї\n0123456789",FontSize=84,FontWeight=FontWeights.Bold,
                TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.Black};
            background.Children.Add(letters);
            var shade=new Border{Background=Brushes.Black,Opacity=0};
            background.Children.Add(shade);
            var canvas=new Canvas{IsHitTestVisible=false};
            scene.Children.Add(canvas);
            var sample=Sample(background);
            var lens=new Border{Background=sample};
            var holder=new Grid{Effect=new DropShadowEffect{BlurRadius=26,ShadowDepth=8,Opacity=.36}};
            holder.Children.Add(lens);
            canvas.Children.Add(holder);
            var fx=new LiquidGlassEffect();
            var controls=new StackPanel{Margin=new Thickness(18,14,18,20)};
            var scroll=new ScrollViewer{Content=controls,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=BgSidebar};
            Grid.SetColumn(scroll,1);
            view.Children.Add(scroll);
            var top=new WrapPanel{Margin=new Thickness(14),VerticalAlignment=VerticalAlignment.Top};
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(top,true);
            scene.Children.Add(top);
            var bottom=new WrapPanel{Margin=new Thickness(14),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center};
            scene.Children.Add(bottom);
            Func<Panel,string,double,Action,Button> add=(row,title,w,fn)=>{
                var b=MakeButton(title,BgInput,w,36);
                b.Margin=new Thickness(3);
                b.Click+=(s,e)=>fn();row.Children.Add(b);return b;
            };

            var clock=Stopwatch.StartNew();
            var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(RustCore.TargetFrameMs)};
            double x=.5,y=.5,tx=x,ty=y,pill=0,square=1,stretch=0;
            int shape=0;
            bool auto=false,drag=false,full=false;
            Point offset=new Point();
            double start=0,last=0;
            Action animate=()=>{if(view.Visibility==Visibility.Visible && !timer.IsEnabled){last=clock.Elapsed.TotalSeconds;timer.Start();}};
            Action draw=()=>{
                double w=scene.ActualWidth,h=scene.ActualHeight;
                if(w<32 || h<32)return;
                double time=clock.Elapsed.TotalSeconds,dt=Math.Max(.001,time-last);last=time;
                bool motion=GlassPreferences.Motion;
                if(auto && motion){
                    double phase=time-start;
                    tx=.5+.32*Math.Sin(phase*1.25); ty=.5+.29*Math.Sin(phase*1.9);
                    shape=(int)(phase/2)%3;
                }
                double k=motion?1-Math.Exp(-dt*15):1;
                square+=((shape==0?1:0)-square)*k;
                pill+=((shape==2?1:0)-pill)*k;
                x+=(tx-x)*(drag?1:k); y+=(ty-y)*(drag?1:k);
                stretch*=1-k;
                double diameter=Math.Min(Math.Min((w-18)/1.6,h-18),2*p.Size);
                if(p.Pulse && motion)diameter*=1+.045*Math.Sin(time*3);
                double a=diameter*(1+.44*pill)*(1+stretch), b=diameter*(1-.34*pill)*(1-stretch);
                double left=Math.Max(0,Math.Min(w-a,x*w-a/2)),up=Math.Max(0,Math.Min(h-b,y*h-b/2));
                Canvas.SetLeft(holder,left);Canvas.SetTop(holder,up);
                holder.Width=a;holder.Height=b;
                double r=Math.Min(a,b)*(.5-.25*square);
                lens.CornerRadius=new CornerRadius(r);
                sample.Viewbox=new Rect(left,up,a,b);
                fx.SetLightAngle(x-1.05,y-1.3);
                fx.Configure(a,b,r,1,1,p.Frost?.15:0);
                if(GlassPreferences.Hardware){lens.Effect=fx;lens.BorderThickness=new Thickness();}
                else{
                    lens.Effect=null;
                    lens.BorderThickness=new Thickness(2);lens.BorderBrush=Brushes.White;
                    double inset=.07*p.Bend/100;
                    sample.Viewbox=new Rect(left+a*inset,up+b*inset,a*(1-2*inset),b*(1-2*inset));
                }
                if(!motion || (!auto && !p.Pulse && Math.Abs(x-tx)+Math.Abs(y-ty)+Math.Abs(stretch)+Math.Abs(pill-(shape==2?1:0))+Math.Abs(square-(shape==0?1:0))<.0001))timer.Stop();
            };
            timer.Tick+=(s,e)=>{if(WindowState!=WindowState.Minimized && IsVisible)draw();else timer.Stop();};
            scene.SizeChanged+=(s,e)=>animate();
            EventHandler resume=(s,e)=>{if(WindowState!=WindowState.Minimized)animate();};
            StateChanged+=resume;
            view.Unloaded+=(s,e)=>{timer.Stop();StateChanged-=resume;};
            view.IsVisibleChanged+=(s,e)=>{if(view.IsVisible)animate();};
            Action<string> setPhoto=file=>{
                try{
                    var bmp=new BitmapImage();
                    bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth=2200; bmp.UriSource=new Uri(file);bmp.EndInit();bmp.Freeze();
                    photo.Source=bmp;letters.Visibility=Visibility.Collapsed;background.Background=Brushes.White;
                }catch(Exception ex){MessageBox.Show(this,ex.Message,"Liquid Glass");}
            };
            Action<string> presetPhoto=name=>setPhoto(Path.Combine(_rootDir,"assets","glass",name+".jpg"));
            presetPhoto("hills");
            var initialPhoto=photo.Source;
            Action grid=()=>{
                var tile=new GeometryDrawing(Brushes.White,new Pen(Brushes.SlateGray,1),new RectangleGeometry(new Rect(0,0,32,32)));
                background.Background=new DrawingBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,32,32)};
                photo.Source=null;letters.Visibility=Visibility.Collapsed;
            };
            Action type=()=>{background.Background=Brushes.White;photo.Source=null;letters.Visibility=Visibility.Visible;shape=1;animate();};
            Action<Point> move=pt=>{
                double u=Math.Max(0,Math.Min(1,(pt.X-offset.X)/scene.ActualWidth));
                double v=Math.Max(0,Math.Min(1,(pt.Y-offset.Y)/scene.ActualHeight));
                if(drag && GlassPreferences.Motion)stretch=Math.Max(-.09,Math.Min(.09,(Math.Abs(u-tx)-Math.Abs(v-ty))*2));
                tx=u;ty=v;animate();
            };
            scene.MouseLeftButtonDown+=(s,e)=>{
                if(top.IsMouseOver || bottom.IsMouseOver)return;
                scene.Focus();
                Point pt=e.GetPosition(scene);
                bool hit=new Rect(Canvas.GetLeft(holder),Canvas.GetTop(holder),holder.ActualWidth,holder.ActualHeight).Contains(pt);
                offset=hit?new Point(pt.X-x*scene.ActualWidth,pt.Y-y*scene.ActualHeight):new Point();
                if(hit)drag=scene.CaptureMouse();
                move(pt);e.Handled=true;
            };
            scene.MouseMove+=(s,e)=>{if(drag && scene.IsMouseCaptured)move(e.GetPosition(scene));};
            scene.LostMouseCapture+=(s,e)=>drag=false;
            scene.MouseLeftButtonUp+=(s,e)=>{if(drag)scene.ReleaseMouseCapture();};
            view.PreviewMouseDown+=(s,e)=>auto=false;
            view.PreviewMouseWheel+=(s,e)=>auto=false;
            view.PreviewTouchDown+=(s,e)=>auto=false;
            // Handle touch directly so a long hold never becomes a right-click.
            TouchDevice contact=null;
            scene.TouchDown+=(s,e)=>{
                if(contact!=null || top.AreAnyTouchesOver || bottom.AreAnyTouchesOver)return;
                if(!e.TouchDevice.Capture(scene))return;
                contact=e.TouchDevice;
                var pt=e.GetTouchPoint(scene).Position;
                drag=true;offset=new Point();move(pt);e.Handled=true;
            };
            scene.TouchMove+=(s,e)=>{
                if(contact!=e.TouchDevice)return;
                move(e.GetTouchPoint(scene).Position);e.Handled=true;
            };
            scene.TouchUp+=(s,e)=>{if(contact==e.TouchDevice){e.TouchDevice.Capture(null);e.Handled=true;}};
            scene.LostTouchCapture+=(s,e)=>{if(contact==e.TouchDevice){contact=null;drag=false;}};
            scene.KeyDown+=(s,e)=>{
                if(!scene.IsKeyboardFocused)return;
                double d=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?40:10;
                offset=new Point();
                switch(e.Key){
                    case Key.Enter:tx=ty=.5;animate();break;
                    case Key.Left:case Key.Right:move(new Point(tx*scene.ActualWidth+(e.Key==Key.Left?-d:d),ty*scene.ActualHeight));break;
                    case Key.Up:case Key.Down:move(new Point(tx*scene.ActualWidth,ty*scene.ActualHeight+(e.Key==Key.Up?-d:d)));break;
                    default:return;
                }
                e.Handled=true;
            };

            var previous=WindowState;
            Action expand=()=>{
                full=!full;
                if(full)previous=WindowState;
                WindowState=full?WindowState.Maximized:previous;
                side.Width=new GridLength(full?0:370);
                scroll.Visibility=bottom.Visibility=full?Visibility.Collapsed:Visibility.Visible;
                scene.Focus();
            };
            Action close=()=>{
                if(full)expand();
                auto=drag=false;
                if(scene.IsMouseCaptured)scene.ReleaseMouseCapture();
                if(contact!=null)contact.Capture(null);
                timer.Stop();
                view.Visibility=Visibility.Collapsed;
                dismissGlass=null;
                // Release the user-selected image when leaving the preview.
                photo.Source=initialPhoto;
                background.Background=Brushes.White;
                letters.Visibility=Visibility.Collapsed;
                SaveConfig();
                LiquidGlassEngine.RefreshAllTracked();
                if(refreshNavigationLens!=null)refreshNavigationLens();
                SyncButtons(glassRoot);
                _navButtons[_currentPageIndex].Focus();
            };
            view.PreviewKeyDown+=(s,e)=>{
                auto=false;
                if(e.Key==Key.Escape){if(full)expand();else close();e.Handled=true;}
                else if(e.Key==Key.F11){expand();e.Handled=true;}
            };
            add(top,"←  "+GT("Назад","Back","Назад"),104,close);
            add(top,"⛶  F11",82,expand);
            add(top,GT("Автопоказ","Autoplay","Автопоказ"),120,()=>{auto=GlassPreferences.Motion;start=clock.Elapsed.TotalSeconds;animate();});
            add(bottom,"▢  "+GT("Квадрат","Square","Квадрат"),116,()=>{shape=0;animate();});
            add(bottom,"○  "+GT("Круг","Circle","Коло"),100,()=>{shape=1;animate();});
            add(bottom,"▭  "+GT("Капсула","Capsule","Капсула"),116,()=>{shape=2;animate();});
            Action<string> heading=text=>controls.Children.Add(new TextBlock{Text=text,FontSize=19,FontWeight=FontWeights.SemiBold,Foreground=TextMain,Margin=new Thickness(4,10,0,10)});
            heading("Liquid Glass");
            CheckBox night=null;bool syncing=false;
            var modes=new WrapPanel();controls.Children.Add(modes);
            Action<int> setMode=i=>{
                syncing=true;
                if(night!=null)night.IsChecked=i==2;
                syncing=false;
                shade.Opacity=new[]{0,.23,.57}[i];
                fx.ColorScale=new[]{1,1.3,.65}[i];animate();
            };
            add(modes,GT("День","Day","День"),92,()=>setMode(0));
            add(modes,GT("Вечер","Dusk","Вечір"),92,()=>setMode(1));
            add(modes,GT("Ночь","Night","Ніч"),92,()=>setMode(2));
            var sliders=new System.Collections.Generic.List<Slider>();
            Func<Panel,string,double,double,double,Action<double>,bool,Slider> range=(parent,label,min,max,value,update,vertical)=>{
                var stack=new StackPanel{Margin=new Thickness(4,3,4,0)};
                var caption=new TextBlock{Foreground=TextMain,FontSize=13};
                var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=10,
                    Orientation=vertical?Orientation.Vertical:Orientation.Horizontal,Height=vertical?146:44,ToolTip=label};
                if(vertical){slider.Width=44;stack.Width=140;caption.TextAlignment=TextAlignment.Center;}
                System.Windows.Automation.AutomationProperties.SetName(slider,label);
                Action refresh=()=>caption.Text=label+"   "+slider.Value.ToString("0")+(max==20?" px":"%");
                refresh();
                slider.ValueChanged+=(s,e)=>{refresh();update(slider.Value);animate();};
                stack.Children.Add(caption);stack.Children.Add(slider);parent.Children.Add(stack);sliders.Add(slider);return slider;
            };
            range(controls,GT("Размер","Size","Розмір"),50,160,p.Size,v=>p.Size=v,false);
            range(controls,GT("Преломление","Refraction","Заломлення"),0,100,p.Bend,v=>p.Bend=v,false);
            range(controls,GT("Размытие","Blur","Розмиття"),0,20,p.Blur,v=>p.Blur=v,false);
            range(controls,GT("Блики","Highlights","Відблиски"),0,100,p.Shine,v=>p.Shine=v,false);
            var verticals=new WrapPanel();controls.Children.Add(verticals);
            range(verticals,GT("Яркость","Brightness","Яскравість"),20,180,p.Brightness,v=>p.Brightness=v,true);
            range(verticals,GT("Насыщенность","Saturation","Насиченість"),0,180,p.Saturation,v=>p.Saturation=v,true);
            var toggles=new System.Collections.Generic.List<CheckBox>();
            Action<string,bool,Action<bool>> toggle=(label,value,update)=>{
                var cb=new CheckBox{Content=label,IsChecked=value,Foreground=TextMain,Margin=new Thickness(3,3,0,3)};
                RoutedEventHandler change=(s,e)=>{update(cb.IsChecked==true);animate();};
                cb.Checked+=change;cb.Unchecked+=change;controls.Children.Add(cb);toggles.Add(cb);
            };
            toggle(GT("Блики","Reflections","Відблиски"),p.Reflections,v=>p.Reflections=v);
            toggle(GT("Матовое стекло","Frost","Матове скло"),p.Frost,v=>p.Frost=v);
            toggle(GT("Анимации","Animations","Анімації"),p.Animations,v=>{p.Animations=v;LiquidGlassEngine.SetMotion(this,GlassPreferences.Motion);});
            toggle(GT("Пульсация","Pulse","Пульсація"),p.Pulse,v=>p.Pulse=v);
            toggle(GT("Звук нажатий","Click sound","Звук натискань"),p.Sound,v=>p.Sound=v);
            toggle(GT("Ночной режим","Night mode","Нічний режим"),false,v=>{if(!syncing)setMode(v?2:0);});
            night=toggles[toggles.Count-1];
            var rainbow=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            var colors=new[]{Colors.Red,Colors.Orange,Colors.Yellow,Colors.Lime,Colors.Cyan,Colors.Blue,Colors.Magenta,Colors.Red};
            for(int i=0;i<colors.Length;i++)rainbow.GradientStops.Add(new GradientStop(colors[i],i/7.0));
            rainbow.Freeze();
            toggle(GT("Спектр","Spectrum","Спектр"),false,v=>{foreach(var slider in sliders){
                LiquidSliderSurface.SetTrackPaint(slider,v?rainbow:null);
            }});
            heading(GT("Фон","Background","Фон"));
            var photos=new WrapPanel();controls.Children.Add(photos);
            foreach(string name in new[]{"hills","wave","peaks","desert"}){
                string file=name;
                var b=add(photos,"",68,()=>presetPhoto(file));
                var thumb=new BitmapImage();
                thumb.BeginInit();thumb.DecodePixelWidth=160;thumb.CacheOption=BitmapCacheOption.OnLoad;
                thumb.UriSource=new Uri(Path.Combine(_rootDir,"assets","glass",file+".jpg"));
                thumb.EndInit();thumb.Freeze();
                b.Content=new Image{Source=thumb,Width=50,Height=33,Stretch=Stretch.UniformToFill};
                b.ToolTip=name;
            }
            add(photos,GT("Сетка","Grid","Сітка"),90,grid);
            add(photos,GT("Буквы","Letters","Літери"),90,type);
            add(photos,"＋",68,()=>{
                var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif"};
                if(dialog.ShowDialog(this)==true)setPhoto(dialog.FileName);
            });
            add(controls,GT("Сбросить настройки","Reset settings","Скинути налаштування"),240,()=>{
                var defaults=new double[]{100,28,0,80,100,100};
                for(int i=0;i<defaults.Length;i++)sliders[i].Value=defaults[i];
                for(int i=0;i<toggles.Count;i++)toggles[i].IsChecked=i==0 || i==2;
                tx=ty=.5;shape=0;setMode(0);presetPhoto("hills");animate();
            });
            glassRoot.Children.Add(view);
            resumeGlass=()=>{
                dismissGlass=close;
                tx=ty=x=y=.5;shape=0;square=1;pill=stretch=0;
                setMode(0);
                view.Visibility=Visibility.Visible;
                scene.Focus();animate();
            };
            resumeGlass();
        }
    }
}


