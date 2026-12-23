using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
namespace ReVIvedRadmin {
static class LiquidGlassEngine {public static bool IsWindowPaused;}
public partial class MainWindow : Window {
 class Config { public bool EnableNewYearSnow,EnableNewYearGarland,EnableNewYearHats; public string SnowMode="normal"; }
 Config _cfg=new Config();
 int saves;
 void SaveConfig(){saves++;}
 static Brush Hex(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 [STAThread] public static void Main(){
    new Application();
    new MainWindow().Test();
 }
 void Test(){
    var g=new Grid();Content=g;
    UpdateHatVisibility();
    AttachNewYearOverlays(g);
    var snow=_snowCanvas; var lights=_garlandCanvas;
    var hat=CreateAvatarSantaHat(40);
    g.Children.Add(hat);
    var b=new Button{Template=_santaBtnTemplate};
    g.Children.Add(b);
    g.Measure(new Size(1200,780));g.Arrange(new Rect(0,0,1200,780));
    var body=(Grid)VisualTreeHelper.GetChild(b,0);var buttonHat=(Canvas)body.Children[body.Children.Count-1];var clock=Stopwatch.StartNew();
    for(int i=0;i<300;i++){
        _cfg.EnableNewYearSnow=(i&1)!=0;
        _cfg.EnableNewYearGarland=(i&2)!=0;
        _cfg.EnableNewYearHats=(i&4)!=0;
        ApplyDecorationVisibility();QueueDecorationSave();
        g.UpdateLayout();
        if(buttonHat.Visibility!=hat.Visibility || snow!=_snowCanvas || lights!=_garlandCanvas ||
           (snow.Visibility==Visibility.Visible)!=_cfg.EnableNewYearSnow ||
           (lights.Visibility==Visibility.Visible)!=_cfg.EnableNewYearGarland ||
           (hat.Visibility==Visibility.Visible)!=_cfg.EnableNewYearHats)throw new Exception("decor "+i);
    }
    FlushDecorationSave();
    if(saves!=1) throw new Exception("save count");
    Console.WriteLine("PASS 300 updates, same layers, one save, ms="+clock.ElapsedMilliseconds);
 }
}}


