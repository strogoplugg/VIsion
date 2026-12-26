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
        await Task.Delay(2500);
        run("SelectPage",6);
        await Task.Delay(300);
        var toggle=(CheckBox)field("_adminToggle");
        var adminCard=(FrameworkElement)field("_adminCard");
        var pv=(ComboBox)field("_hostPvp");
        var capacity=(ComboBox)field("_hostMaxPlayers");
        var restore=(Button)field("_restoreConfigButton");
        var entry=(Button)field("_glassEntry");
        var menuItem=(Button)field("_glassMenuItem");
        var config=(LauncherConfig)field("_cfg");
        var check=typeof(SocialService).GetMethod("IsLauncherOwner",BindingFlags.Static|BindingFlags.NonPublic);
        Func<UserAccount,bool> owner=a=>(bool)check.Invoke(null,new object[]{a});
        var account=new UserAccount{Username="strogoplugg",CreatedUtc="2026-12-22T17:12:18.3414107Z"};
        assert(owner(account),"original record");
        account.CreatedUtc="2026-12-22T17:12:19.3414107Z";
        assert(!owner(account),"duplicate name");
        assert(!owner(new UserAccount{Username="guest",DisplayName="strogoplugg"}),"display name");
        var menuHost=(Grid)field("_glassMenuHost");
        Action<bool> rights=ok=>{
            assert(entry.IsEnabled==ok && menuItem.IsEnabled==ok && menuHost.IsEnabled==ok &&
                menuHost.Visibility==(ok?Visibility.Visible:Visibility.Collapsed) && pv.IsEnabled==ok &&
                capacity.IsEnabled==ok && restore.IsEnabled==ok,"protected controls "+ok);
            if(!ok){click(entry);click(menuItem);run("OpenGlass");assert(field("dismissGlass")==null,"direct access blocked");}
        };
        rights(false);
        assert(adminCard.Visibility==Visibility.Collapsed && !toggle.IsEnabled,"guest");
        var parent=(StackPanel)adminCard.Parent;
        assert(parent.Children[parent.Children.Count-1]==adminCard,"last in settings");
        int old=config.HostMaxPlayers;
        capacity.SelectedItem=old==4?5:4;
        assert(config.HostMaxPlayers==old,"cannot change limit");
        capacity.SelectedItem=old;
        // Isolate UI tests from account publishing and the real user's login.
        typeof(MainWindow).GetField("_me",flags).SetValue(w,new SocialStateResponse{Ok=true,Username="strogoplugg"});
        run("UpdateAdminControls");rights(false);
        assert(!toggle.IsEnabled,"unverified hub response");
        typeof(MainWindow).GetField("_ownerLogin",flags).SetValue(w,true);
        run("UpdateAdminControls");rights(true);
        assert(toggle.IsChecked==true && adminCard.Visibility==Visibility.Visible,"owner default");
        toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,toggle));
        rights(false);
        assert(toggle.IsEnabled && config.AdminModeDisabled,"owner can re-enable");
        toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,toggle));
        rights(true);
        // Stop callbacks for the simulated session during the UI test.
        ((System.Windows.Threading.DispatcherTimer)field("_timer")).Stop();
        var host=(Grid)((Grid)field("glassRoot")).Children[1];
        var trigger=(Button)host.Children[2];
        var list=(StackPanel)host.Children[1];
        assert(trigger.Template.FindName("lens",trigger)==null,"one glass surface");
        for(int j=0;j<2;j++){
            click(trigger);await Task.Delay(850);
            assert(list.Opacity==1,"menu open");
            click(trigger);await Task.Delay(800);
            assert(list.Opacity==0,"menu closed");
        }
        click(trigger);await Task.Delay(500);
        click((Button)list.Children[1]);await Task.Delay(450);
        var root=(Grid)field("glassRoot");
        var view=root.Children[root.Children.Count-1];
        var buttons=find<Button>(view).Where(b=>b.Parent is WrapPanel).Take(3).ToArray();
        assert(buttons.Length==3,"three toolbar buttons");foreach(var b in buttons)assert(System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(b),"chrome "+b.ToolTip);
        var lens=find<Border>(view).First(x=>x.Effect is LiquidGlassEffect && x.Parent is Grid && ((Grid)x.Parent).Parent is Canvas);
        var holder=(Grid)lens.Parent;
        double start=Canvas.GetLeft(holder);
        click(buttons[2]);await Task.Delay(700);
        assert(Math.Abs(Canvas.GetLeft(holder)-start)>4,"autoplay motion");
        var cb=find<CheckBox>(view).First();
        var sw=find<LiquidSwitchSurface>(cb).First();
        int clicks=0;
        cb.Click+=(s,e)=>clicks++;
        foreach(double pos in new[]{0.0,1.0,1.0}){
            var t=sw.GetType();
            t.GetField("dragging",flags).SetValue(sw,true);
            t.GetField("_pos",flags).SetValue(sw,pos);
            t.GetMethod("OnOwnerUp",flags).Invoke(sw,new object[]{cb,new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent}});
            assert(cb.IsChecked==(pos==1),"switch "+pos);
        }
        assert(clicks==2,"no duplicate clicks");
        click(buttons[1]);await Task.Delay(300);
        assert(w.WindowState==WindowState.Maximized,"expand");
        click(buttons[1]);await Task.Delay(300);
        click(buttons[0]);assert(!view.IsVisible,"back");run("SelectPage",6);await Task.Delay(400);
        var page=field("_pageHost");var snow=field("_snowCanvas");var lights=field("_garlandCanvas");
        var festive=find<CheckBox>(w).Where(c=>{var t=""+c.Content;return t.Contains("снег")||t.Contains("Гирлянда")||t.Contains("шапки");}).ToList();
        assert(festive.Count>=3,"seasonal controls");
        foreach(var c in festive.Take(3)){
            for(int n=0;n<2;n++){c.IsChecked=!c.IsChecked;c.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,c));await Task.Delay(60);}
            assert(page==field("_pageHost") && snow==field("_snowCanvas") && lights==field("_garlandCanvas"),"stable UI "+c.Content);
        }
        run("OpenGlass");await Task.Delay(200);
        run("DoLogout");rights(false);
        assert(!toggle.IsEnabled && adminCard.Visibility==Visibility.Collapsed,"logout");
        foreach(string lang in new[]{"en","uk","ru"}){
            run("SwitchLanguage",lang);await Task.Delay(300);
            assert(find<Button>(w).Count(b=>Equals(b.Tag,"WindowKey"))>=6,lang);
        }
        Console.WriteLine("DONE");
        Application.Current.Shutdown();
      }catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
    }
    [STAThread] static void Main(){
        Environment.SetEnvironmentVariable("VISION_DATA_DIR",Path.Combine(Path.GetTempPath(),"VisionGlass-"+Guid.NewGuid()));
        var app=new Application();
        app.DispatcherUnhandledException+=(s,e)=>{Console.WriteLine(e.Exception);Environment.Exit(2);};
        w=new MainWindow{Left=-32000,Top=-32000,ShowActivated=false,Width=1280,Height=780,Title="VisionGlassCapture"};
        w.Loaded+=(s,e)=>test();
        app.Run(w);
    }
}


