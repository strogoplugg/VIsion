using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ReVIvedRadmin;

class GlassRun {
    static MainWindow w;
    const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static object field(string name){return typeof(MainWindow).GetField(name,flags).GetValue(w);}
    static void run(string name,params object[] args){typeof(MainWindow).GetMethod(name,flags).Invoke(w,args);}
    static IEnumerable<T> find<T>(DependencyObject obj) where T:DependencyObject {
        if(obj is T)yield return (T)obj;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)
            foreach(var item in find<T>(VisualTreeHelper.GetChild(obj,i)))yield return item;
    }
    static void assert(bool ok,string title){if(!ok)throw new Exception(title);Console.WriteLine("PASS "+title);}
    static void click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));}
    static async void test(){
      try{
        await Task.Delay(2000);
        Console.WriteLine("GPU tier "+(RenderCapability.Tier>>16));
        var tabs=(List<Button>)field("_navButtons");
        click(tabs[0]);await Task.Delay(520);
        var tabsField=typeof(MainWindow).GetField("_tabs",flags);
        var panel=tabsField!=null?(tabsField.GetValue(w) as Grid):null;
        if(panel!=null && typeof(MainWindow).GetMethod("BeginDrop",flags)!=null){
            double start=tabs[0].TranslatePoint(new Point(tabs[0].ActualWidth/2,0),panel).X;
            run("BeginDrop",start);
            for(int i=0;i<70;i++){run("SlideDrop",start+(panel.ActualWidth-2*start)*Math.Sin(i*Math.PI/69));await Task.Delay(19);}
            run("EndDrop",start,true);
            await Task.Delay(500);
        }
        ((System.Windows.Threading.DispatcherTimer)field("_timer")).Stop();
        typeof(MainWindow).GetField("_me",flags).SetValue(w,new SocialStateResponse{Ok=true,Username="strogoplugg"});
        typeof(MainWindow).GetField("_ownerLogin",flags).SetValue(w,true);
        run("UpdateAdminControls");
        var menu=(Action<bool>)field("flyout");
        menu(true);await Task.Delay(1300);menu(false);await Task.Delay(540);
        menu(true);await Task.Delay(170);menu(false);await Task.Delay(95);menu(true);await Task.Delay(640);
        var root=(Grid)field("glassRoot");
        var items=(StackPanel)((Grid)root.Children[1]).Children[1];
        assert(items.Opacity>.99,"menu reversal");
        click((Button)items.Children[1]);await Task.Delay(920);
        var view=root.Children[2];
        var sliders=find<Slider>(view).ToArray();
        assert(sliders.Length==6,"six sliders");
        var sl=sliders[1];var surf=find<LiquidSliderSurface>(sl).First();
        var vs=find<LiquidSliderSurface>(sliders[4]).First();
        Console.WriteLine("vertical rail "+vs.ActualWidth+"x"+vs.ActualHeight);
        assert(vs.ActualWidth>130,"vertical layout");
        var type=surf.GetType();
        type.GetField("_held",flags).SetValue(surf,true);
        type.GetMethod("SetMaterialContact",flags).Invoke(surf,null);
        await Task.Delay(450);
        assert(surf.Clarity>.98 && surf.HalfWidth>28,"hold");
        type.GetField("_pointerMode",flags).SetValue(surf,"rail");
        sl.Value=0;await Task.Delay(550);sl.Value=100;await Task.Delay(540);
        find<CheckBox>(view).Last().IsChecked=true;
        sl.Value=12;await Task.Delay(140);sl.Value=85;await Task.Delay(480);
        surf.ReleasePointer(false);await Task.Delay(480);
        var buttons=find<Button>(view).Where(b=>b.Parent is WrapPanel).ToArray();
        foreach(var b in buttons.Take(6).Skip(3)){click(b);await Task.Delay(400);}
        click(buttons[2]);await Task.Delay(1800);
        var cbs=find<CheckBox>(view).ToArray();
        assert(cbs.Length==7,"switches");
        cbs.Last().IsChecked=false;
        foreach(var cb in cbs){cb.IsChecked=!cb.IsChecked;await Task.Delay(100);cb.IsChecked=!cb.IsChecked;}
        click(buttons[buttons.Length-3]);await Task.Delay(800);
        click(buttons[buttons.Length-2]);await Task.Delay(800);
        click(buttons[1]);await Task.Delay(430);click(buttons[1]);
        ((Action)field("dismissGlass"))();
        await Task.Delay(450);
        for(int i=0;i<tabs.Count;i++){click(tabs[i]);await Task.Delay(170);assert((int)field("_currentPageIndex")==i,"tab "+i);}
        for(int i=0;i<4;i++){run("OpenGlass");await Task.Delay(160);((Action)field("dismissGlass"))();}
        w.Width=1150;w.Height=760;await Task.Delay(350);
        w.WindowState=WindowState.Minimized;await Task.Delay(280);w.WindowState=WindowState.Normal;
        await Task.Delay(400);
        var store=new AtomicConfigStore<LauncherConfig>((string)field("_cfgPath"));
        assert(store.Load().Config.Glass.Bend==85,"persisted bend");
        foreach(string lang in new[]{"en","uk","ru"}){
            run("SwitchLanguage",lang);await Task.Delay(400);
            run("OpenGlass");await Task.Delay(340);((Action)field("dismissGlass"))();
            assert(((List<Button>)field("_navButtons")).Count==8,lang);
        }
        var proc=System.Diagnostics.Process.GetCurrentProcess();
        var t0=proc.TotalProcessorTime;
        for(int n=0;n<3;n++){
            for(int i=0;i<8;i++){
                run("OpenGlass");await Task.Delay(180);
                ((Action)field("dismissGlass"))();await Task.Delay(130);
            }
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();proc.Refresh();
            Console.WriteLine("cycle "+(8*n+8)+" managed MiB "+(GC.GetTotalMemory(false)>>20)+" private MiB "+(proc.PrivateMemorySize64>>20)+" handles "+proc.HandleCount+" CPU seconds "+(proc.TotalProcessorTime-t0).TotalSeconds);
        }
        LiquidGlassEngine.LowEffectsMode=true;
        run("OpenGlass");await Task.Delay(300);
        assert(find<LiquidSliderSurface>(w).Where(v=>v.IsVisible).All(v=>v.IsUsingShaderFallback),"fallback");
        ((Action)field("dismissGlass"))();
        Console.WriteLine("DONE");
        Application.Current.Shutdown();
      }catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
    }
    [STAThread] static void Main(){
        Environment.SetEnvironmentVariable("VISION_DATA_DIR",Path.Combine(Path.GetTempPath(),"VisionGlass-"+Guid.NewGuid()));
        var app=new Application();
        app.DispatcherUnhandledException+=(s,e)=>{Console.WriteLine(e.Exception);Environment.Exit(2);};
        w=new MainWindow{Width=1280,Height=780,Title="VisionGlassCapture"};
        w.Loaded+=(s,e)=>test();
        app.Run(w);
    }
}
