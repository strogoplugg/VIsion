using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ReVIvedRadmin
{
    public partial class MainWindow
    {
        private LaunchFeedback launchFeedback;

        private void BeginGameFeedback(bool duo,Action start)
        {
            if(launchFeedback!=null || preparing)return;
            var overlay=launchFeedback=new LaunchFeedback(this,duo);
            Panel.SetZIndex(overlay,9000);
            glassRoot.Children.Add(overlay);
            // Give WPF a render pass before synchronous startup checks.
            Dispatcher.BeginInvoke(new Action(()=>{
                if(launchFeedback!=overlay)return;
                try { start(); }
                catch(Exception ex){
                    overlay.Stop();
                    MessageBox.Show(this,ex.Message,GT("Ошибка запуска","Launch failed","Помилка запуску"));
                }
                finally { overlay.Dispatched=true;overlay.Check(); }
            }),DispatcherPriority.Background);
        }
        private void GameProcessStarted(Process process)
        {
            if(launchFeedback!=null && process!=null)launchFeedback.Started(process);
        }

        sealed class LaunchFeedback:Grid
        {
            readonly MainWindow owner;
            readonly TextBlock label;
            readonly LaunchMark mark;
            readonly Border card;
            readonly Stopwatch clock=Stopwatch.StartNew();
            readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render);
            readonly bool motion=GlassPreferences.Motion && SystemParameters.ClientAreaAnimation;
            Process game;
            double started, nextProbe, ending=-1;
            bool windowFound;
            public bool Dispatched;

            public LaunchFeedback(MainWindow owner,bool duo)
            {
                this.owner=owner;
                Background=BgWindow;
                ClipToBounds=true;
                Margin=new Thickness(0,44,0,0);
                int theme=Math.Max(0,Array.IndexOf(Themes,owner._cfg.UiTheme));
                var art=duo?owner._duoArt:owner._coast;
                if(art!=null)Children.Add(new Border{Background=new ImageBrush(art){Stretch=Stretch.UniformToFill,
                    AlignmentX=AlignmentX.Right},Opacity=.32});
                var shade=new RadialGradientBrush(Ink(BgWindow,210),Ink(Brushes.Black,168)){
                    RadiusX=.73,RadiusY=.84,Center=new Point(.5,.45),GradientOrigin=new Point(.5,.45)};
                Children.Add(new Border{Background=shade});
                var stack=new StackPanel();
                card=new Border{Width=620,Height=322,HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Center,Child=stack,RenderTransformOrigin=new Point(.5,.45),
                    RenderTransform=new ScaleTransform()};
                Children.Add(card);
                mark=new LaunchMark(theme){Height=240};
                stack.Children.Add(mark);
                label=new TextBlock{Text=GT("Подготовка к запуску","Preparing to launch","Підготовка до запуску"),
                    FontFamily=RoundFont,FontWeight=FontWeights.SemiBold,FontSize=21,Foreground=TextMain,HorizontalAlignment=HorizontalAlignment.Center};
                System.Windows.Automation.AutomationProperties.SetLiveSetting(label,System.Windows.Automation.AutomationLiveSetting.Polite);
                stack.Children.Add(label);
                stack.Children.Add(new TextBlock{Text=duo?"GTA VI   /   ViceTwice":"Grand Theft Auto VI",FontSize=14,
                    Margin=new Thickness(0,8,0,0),Foreground=TextSub,HorizontalAlignment=HorizontalAlignment.Center});
                timer.Interval=TimeSpan.FromMilliseconds(90);
                timer.Tick+=(s,e)=>{if(!motion || !IsVisible)Check();};
                if(motion)CompositionTarget.Rendering+=RenderFrame;
                Unloaded+=(s,e)=>Stop();
                Opacity=motion?0:1;mark.Frame(motion?0:1.5);
                timer.Start();
            }
            void RenderFrame(object sender,EventArgs args){Check();}
            public void Started(Process process)
            {
                game=process;started=clock.Elapsed.TotalSeconds;
                label.Text=GT("Игра запускается","Launching game","Гра запускається");
            }
            public void Check()
            {
                if(owner.launchFeedback!=this)return;
                double t=clock.Elapsed.TotalSeconds;
                if(Dispatched && game==null && !owner.preparing){Stop();return;}
                if(game!=null && t>=nextProbe){
                    nextProbe=t+.18;
                    if(!Running(game)){Stop();return;}
                    try{game.Refresh();windowFound=windowFound||game.MainWindowHandle!=IntPtr.Zero;}
                    catch(InvalidOperationException){Stop();return;}
                    catch(System.ComponentModel.Win32Exception){}
                    if(ending<0 && t>1.32 && ((windowFound && t-started>.42)||t-started>5.5))ending=t;
                }
                if(ending>=0 && (!motion || t-ending>.23)){Stop();return;}
                if(!motion || !owner.IsVisible || owner.WindowState==WindowState.Minimized)return;
                double enter=1-Math.Pow(1-Math.Min(1,t/.24),3),leave=ending<0?0:Math.Min(1,(t-ending)/.23);
                Opacity=enter*(1-leave*leave);
                var scale=(ScaleTransform)card.RenderTransform;
                scale.ScaleX=scale.ScaleY=1-.08*Math.Pow(1-enter,3)+.06*leave;
                mark.Frame(t);
            }
            public void Stop()
            {
                CompositionTarget.Rendering-=RenderFrame;
                timer.Stop();
                if(owner.launchFeedback==this)owner.launchFeedback=null;
                var parent=Parent as Panel;
                if(parent!=null)parent.Children.Remove(this);
            }
        }

        sealed class LaunchMark:FrameworkElement
        {
            readonly Brush metal,side,gem,glow,flare,reflection;
            readonly Pen rim;
            readonly LinearGradientBrush shine;
            readonly TranslateTransform light=new TranslateTransform();
            static readonly Geometry left=FrozenShape("M8 22 H27 L31 58 L38 77 H19 Z");
            static readonly Geometry right=FrozenShape("M19 77 L50 22 H68 L38 77 Z");
            static readonly Geometry slash=FrozenShape("M73 22 H91 L69 77 H51 Z");
            static readonly Geometry glint=FrozenShape("M0 -11 Q.7 -.9 17 0 Q.7 .9 0 11 Q-.7 .9 -17 0 Q-.7 -.9 0 -11 Z");
            static readonly Geometry facets=FrozenShape("M8 22 H27 L31 58 20 71 Z M50 22 H68 L29 64 Z M73 22 H91 L56 70 Z");
            static readonly Pen shadow=new Pen(Brushes.Black,2.4){LineJoin=PenLineJoin.Round};
            double time;

            static LinearGradientBrush Polish(Color a,Color b,Color c){
                var g=new LinearGradientBrush{StartPoint=new Point(.42,0),EndPoint=new Point(.58,1)};
                g.GradientStops.Add(new GradientStop(Colors.White,0));
                g.GradientStops.Add(new GradientStop(a,.18));
                g.GradientStops.Add(new GradientStop(b,.54));
                g.GradientStops.Add(new GradientStop(c,.94));
                g.GradientStops.Add(new GradientStop(b,1));
                g.Freeze();return g;
            }
            public LaunchMark(int theme){
                var palette=BrandPalettes[theme].Split(' ');
                Brush a=Hex("#"+palette[0]),b=Hex("#"+palette[1]),c=Hex("#"+palette[2]),d=Hex("#"+palette[3]);
                metal=Polish(Ink(a),Ink(b),Ink(c));
                side=new LinearGradientBrush(BlendInk(c,Brushes.Black,.65),Ink(c),12);
                gem=Polish(Colors.White,Ink(d),BlendInk(d,b,.42));
                rim=new Pen(new LinearGradientBrush(Colors.White,Ink(a,118),65),.72){LineJoin=PenLineJoin.Round};
                glow=new RadialGradientBrush(Ink(b,104),Ink(b,0));
                flare=new RadialGradientBrush(Ink(d,224),Ink(d,0));
                reflection=new SolidColorBrush(Ink(Brushes.White,35));
                shine=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,0),EndPoint=new Point(29,12),Transform=light};
                shine.GradientStops.Add(new GradientStop(Ink(Brushes.White,0),0));
                shine.GradientStops.Add(new GradientStop(Ink(Brushes.White,190),.51));
                shine.GradientStops.Add(new GradientStop(Ink(Brushes.White,0),1));
                side.Freeze();gem.Freeze();rim.Freeze();glow.Freeze();flare.Freeze();reflection.Freeze();
            }
            public void Frame(double t){time=t;InvalidateVisual();}
            static double Clamp(double x){return Math.Min(1,Math.Max(0,x));}
            static double Out(double x){return 1-Math.Pow(1-Clamp(x),4);}
            void Piece(DrawingContext dc,Geometry geometry,double start,double dx,double dy,double angle){
                double f=Out((time-start)/.55);
                if(f<=0)return;
                dc.PushOpacity(Clamp(f*1.3));
                dc.PushTransform(new TranslateTransform(dx*(1-f),dy*(1-f)));
                dc.PushTransform(new RotateTransform(angle*(1-f),50,50));
                dc.PushTransform(new ScaleTransform(.35+.65*f,1,50,50));
                DrawMetal(dc,geometry);
                dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            }
            void DrawMetal(DrawingContext dc,Geometry geometry){
                dc.PushTransform(new TranslateTransform(-1.2,2.6));
                dc.DrawGeometry(side,shadow,geometry);
                dc.Pop();
                dc.DrawGeometry(metal,rim,geometry);
            }
            protected override void OnRender(DrawingContext dc){
                double t=time,hit=Math.Exp(-Math.Pow((t-.76)*12,2));
                double breath=.5+.5*Math.Sin(t*2.8);
                double scale=2.55*(.91+.09*Out(t/.66)+.018*hit+.009*breath);
                dc.PushTransform(new TranslateTransform(ActualWidth*.5,ActualHeight*.5+2));
                dc.PushOpacity(.65+.3*breath);
                dc.DrawEllipse(glow,null,new Point(),270,115);
                dc.DrawEllipse(glow,null,new Point(0,96),118,6);
                dc.Pop();
                dc.PushTransform(new ScaleTransform(scale,scale));
                dc.PushTransform(new TranslateTransform(-52,-51));
                if(t<.64){
                    Piece(dc,left,0,-37,-7,-14);
                    Piece(dc,right,.045,8,30,12);
                    Piece(dc,slash,.09,40,-21,-10);
                }else DrawMetal(dc,LetterShape);
                if(t>.56){
                    dc.PushOpacity(Out((t-.56)/.16));
                    dc.DrawGeometry(reflection,null,facets);
                    light.X=-40+190*Clamp(((t-.56)%2.25)/.87);
                    dc.DrawGeometry(shine,null,LetterShape);
                    dc.Pop();
                }
                double p=Clamp((t-.34)/.44),settle=Out(p);
                if(p>0){
                    double x=77+44*(1-settle),y=66-35*(1-settle)-9*Math.Sin(Math.PI*p);
                    double k=.25+.75*settle+.13*Math.Sin(Math.PI*p);
                    dc.PushOpacity(Clamp(p*3));
                    dc.PushTransform(new TranslateTransform(x-77,y-66));
                    dc.PushTransform(new RotateTransform(83*(1-settle),77,66));
                    dc.PushTransform(new ScaleTransform(k,k,77,66));
                    dc.DrawGeometry(gem,shadow,StarShape);
                    dc.DrawGeometry(shine,null,StarShape);
                    dc.Pop();dc.Pop();dc.Pop();dc.Pop();
                }
                if(hit>.001){
                    dc.PushOpacity(hit);
                    dc.PushTransform(new TranslateTransform(78,49));
                    dc.DrawEllipse(flare,null,new Point(),20,20);
                    dc.DrawGeometry(Brushes.White,null,glint);
                    dc.Pop();dc.Pop();
                }
                dc.Pop();dc.Pop();dc.Pop();
            }
        }
    }
}
