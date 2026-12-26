using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Globalization;
using Map = System.Collections.Generic.Dictionary<string, string>;
using Obj = System.Collections.Generic.Dictionary<string, object>;
using Forms = System.Windows.Forms;
namespace ReVIvedRadmin
{

    public partial class MainWindow
    {
        void Ui(Action action) { if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(() => { try { action(); } catch (Exception e) { MessageBox.Show(e.Message, "VIsion"); } })); }
        void Work(Action job, Action done, Action failed = null)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls; ServicePointManager.Expect100Continue = false;
                    job(); if (done != null) Ui(done);
                }
                catch (Exception ex) { Ui(() => { if (failed != null) failed(); MessageBox.Show(ex.Message, "VIsion"); }); }
            });
        }
        static TextBlock Note(string msg) { return new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, Foreground = TextSub, Margin = new Thickness(0, 5, 0, 6) }; }
        static WrapPanel Row(params FrameworkElement[] items)
        {
            var p = new WrapPanel(); foreach (var item in items) { item.Margin = new Thickness(0, 4, 10, 6); p.Children.Add(item); }
            return p;
        }
        static ComboBox Choice(string[] names, int selected)
        {
            var c = new ComboBox { Width = 190, Height = 36 }; foreach (string n in names) c.Items.Add(n); c.SelectedIndex = selected; return c;
        }
        static Button Btn(string name, Action action, double size = 170)
        {
            var b = MakeButton(name, BgInput, size); b.Click += (s, e) => { try { action(); } catch (Exception ex) { MessageBox.Show(ex.Message, "VIsion"); } }; return b;
        }
        CheckBox Toggle(string label, bool state, Action<bool> set, bool deferSave=false)
        {
            var b = new CheckBox { Content = label, IsChecked = state, Margin = new Thickness(0, 7, 0, 7) };
            b.Click += (s, e) => { try { set(b.IsChecked == true); if(deferSave) QueueDecorationSave(); else SaveConfig(); } catch (Exception ex) { b.IsChecked = b.IsChecked != true; MessageBox.Show(ex.Message); } }; return b;
        }
        Window Dialog211(UIElement body, string title)
        {
            var w = new Window { Title = title, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 620, Height = 480, Background = BgWindow, Foreground = TextMain, FontFamily = RoundFont, Content = new ScrollViewer { Content = body, Padding = new Thickness(22), VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            foreach (var d in Resources.MergedDictionaries) w.Resources.MergedDictionaries.Add(d);
            return w;
        }
        void PopupPanel(UIElement body, string title) { Dialog211(body, title).ShowDialog(); }
        static string[] Themes = { "Obsidian", "Новогодняя", "Vice Sunset", "Ocean Neon", "Emerald Keys", "Midnight Vice", "Crimson Heat", "Solar Dunes", "Polar Signal", "Tokyo Circuit" };
        readonly string[] originalColors = "080A0F 0E1118 141925 1C2333 2E3A52 FF4769 FF6B81 3BE8B0 FFC857 2A1622".Split(' ');
        string[] palette;
        void Palette()
        {
            string[] colors ={
   "090909 101010 191919 262626 414141 E6E6E6 BDBDBD F5F5F5 AAAAAA 303030",
   "061911 0C281D 123728 1D4836 42745A FF6171 FF8D80 64EDAB FFDB88 732536",
   "0E1020 131629 191D34 282E4A 303552 65EAD5 FF838F 63E9CB FFC787 233F48",
   "061425 081D32 0C2742 143856 235174 59D6FF FF899A 6BFFDB FCE394 114964",
   "081815 0C211D 103028 194137 2D574C 8BE89C FF8580 4CECB3 FFD56A 22503B",
   "100D21 19122F 221A39 35274F 493864 C4A4FF FF849D 63E7DA FFC981 443063",
   "1C0D18 281221 351929 48243A 64344A FF8294 FF745D 71E3BC FFD289 612338",
   "15110F 201A16 292019 362B21 584134 FFB052 FF714A 93EAC2 FFE8AF 49301C",
   "071619 0C2026 112C32 17383D 29535B 6DEAD6 76C8FF A9F6BE FFD599 12453F",
   "110F1F 18152B 211F36 302D4A 453E66 E59CFF FF629E 7DF0CB FFD296 412553"};
            if(_cfg.UiTheme=="ZexM Obsidian")_cfg.UiTheme=Themes[0];
            Monochrome=Array.IndexOf(Themes,_cfg.UiTheme)<=0;
            TextMain=Monochrome?Brushes.White:Hex("#FFF7EB");
            palette = colors[Math.Max(0, Array.IndexOf(Themes, _cfg.UiTheme))].Split(' ');
            BgWindow = Hex("#" + palette[0]); BgSidebar = Hex("#" + palette[1]); BgCard = Hex("#" + palette[2]); BgInput = Hex("#" + palette[3]); BorderCol = Hex("#" + palette[4]); Primary = Hex("#" + palette[5]); AccentCoral = Hex("#" + palette[6]); AccentGreen = Hex("#" + palette[7]); AccentWarn = Hex("#" + palette[8]); NavActiveBg = Hex("#" + palette[9]);
            LiquidGlassEngine.SetThemeAccent(Primary);
            TextSub = new SolidColorBrush(BlendInk(BgWindow,TextMain,0.81));
            TextMuted = new SolidColorBrush(BlendInk(BgWindow,TextMain,0.68));
        }
        static Color Ink(Brush brush,byte opacity=255)
        {
            Color c=((SolidColorBrush)brush).Color;
            return Color.FromArgb(opacity,c.R,c.G,c.B);
        }
        static Color BlendInk(Brush first, Brush second, double fraction)
        {
            var a=Ink(first);var b=Ink(second);
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*fraction),(byte)(a.G+(b.G-a.G)*fraction),(byte)(a.B+(b.B-a.B)*fraction));
        }
        internal static bool Monochrome;
        internal static string GrayStyles(string xaml){
            if(!Monochrome)return xaml;
            return System.Text.RegularExpressions.Regex.Replace(xaml,@"#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})\b",m=>{
                var c=(Color)ColorConverter.ConvertFromString(m.Value);
                byte y=(byte)((54*c.R+183*c.G+19*c.B)/256);
                return Color.FromArgb(c.A,y,y,y).ToString();
            });
        }
        string PaintTheme(string xaml)
        {
            var map=new Dictionary<string,string>();
            for(int i=0;i<palette.Length;i++)map["#"+originalColors[i]]="#"+palette[i];
            map["#101426"]=BlendInk(BgWindow,BgInput,0.31).ToString();
            map["#1C2139"]=BgCard.ToString();
            map["#424969"]=map["#3A4363"]=map["#454D73"]=BorderCol.ToString();
            map["#7382A2"]=TextMuted.ToString();
            map["#463755"]=map["#50283E"]=NavActiveBg.ToString();
            map["#98A2C2"]=TextMuted.ToString();map["#C3C9E2"]=TextSub.ToString();
            return System.Text.RegularExpressions.Regex.Replace(xaml,@"#[0-9A-F]{6}\b",m=>map.ContainsKey(m.Value)?map[m.Value]:m.Value);
        }
        Forms.NotifyIcon tray; bool exiting;
        internal void ActivateExisting()
        {
            if (exiting || !IsLoaded) return;
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }
        void RestoreWindow() { Show(); WindowState = WindowState.Normal; Activate(); }
        Window trayPanel;
        void DismissTrayPanel()
        {
            var old=trayPanel;
            trayPanel=null;
            if(old!=null)old.Close();
        }

        Border BuildTrayContent()
        {
            var stack=new StackPanel {Margin=new Thickness(14)};
            var heading=new DockPanel{Margin=new Thickness(8,4,8,12)};
            heading.Children.Add(new Image{Source=Icon,Width=23,Height=23,Margin=new Thickness(0,0,9,0)});
            heading.Children.Add(new TextBlock{Text="VIsion",FontFamily=RoundFont,Foreground=TextMain,FontSize=18,FontWeight=FontWeights.Bold});
            stack.Children.Add(heading);
            string[] names={L.T("feature211_68"),L.T("nav_play"),L.T("feature211_69")};
            Action[] commands={RestoreWindow,()=>{
                RestoreWindow();
                LaunchGame(_joinIp.Text.Trim(),_joinPort.Text.Trim(),_joinPass.Password);
            },()=>{exiting=true;Close();}};
            for(int i=0;i<3;i++)
            {
                int index=i;
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                row.Children.Add(new TextBlock{Text=new[]{"\uE8A7","\uE768","\uE8BB"}[i],FontFamily=new FontFamily("Segoe MDL2 Assets"),
                    Foreground=i==2?AccentCoral:TextMain,FontSize=15,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)});
                row.Children.Add(new TextBlock{Text=names[i],FontFamily=RoundFont,Foreground=TextMain,FontWeight=FontWeights.Bold,FontSize=14});
                var button=new Button{Content=row,Height=40,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(18,0,12,0),
                    Style=(Style)FindResource(typeof(Button)),Background=i==1?NavActiveBg:BgInput,Margin=new Thickness(0,3,0,3)};
                System.Windows.Automation.AutomationProperties.SetName(button,names[i]);
                button.Click+=(s,e)=>{DismissTrayPanel();commands[index]();};
                stack.Children.Add(button);
            }
            var face=new Border{Width=268,Background=new LinearGradientBrush(BlendInk(BgCard,Primary,0.15),Ink(BgWindow),65),
                BorderBrush=new LinearGradientBrush(Ink(TextMain,165),Ink(BorderCol,175),60),BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(23),Child=stack};
            face.PreviewMouseMove+=TrackReflection;
            return face;
        }

        void ShowTrayPanel()
        {
            DismissTrayPanel();
            var mouse=Forms.Cursor.Position;
            var area=Forms.Screen.FromPoint(mouse).WorkingArea;
            var face=BuildTrayContent();
            var panel=new Window {WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
                ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Topmost=true,SizeToContent=SizeToContent.WidthAndHeight,
                WindowStartupLocation=WindowStartupLocation.Manual,Content=face};
            trayPanel=panel;
            panel.SourceInitialized+=(s,e)=>{
                var matrix=PresentationSource.FromVisual(panel).CompositionTarget.TransformFromDevice;
                face.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                double w=face.DesiredSize.Width,h=face.DesiredSize.Height;
                panel.Left=Math.Max(area.Left*matrix.M11+6,Math.Min(mouse.X*matrix.M11-w/2,area.Right*matrix.M11-w-6));
                panel.Top=Math.Max(area.Top*matrix.M22+6,Math.Min(mouse.Y*matrix.M22-h-8,area.Bottom*matrix.M22-h-6));
            };
            panel.Deactivated+=(s,e)=>{if(trayPanel==panel)DismissTrayPanel();};
            panel.Closed+=(s,e)=>{if(trayPanel==panel)trayPanel=null;};
            panel.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape){DismissTrayPanel();e.Handled=true;}
                else if(e.Key==Key.Down || e.Key==Key.Up){
                    var focused=Keyboard.FocusedElement as Button;
                    var list=(StackPanel)face.Child;
                    int index=focused==null?0:list.Children.IndexOf(focused);
                    int next=e.Key==Key.Down?(index>=3?1:index+1):(index<=1?3:index-1);
                    ((Button)list.Children[next]).Focus();
                    e.Handled=true;
                }
            };
            ShareGlass(panel);
            panel.Show();
            panel.Activate();
            if(SystemParameters.ClientAreaAnimation)face.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0.4,1,TimeSpan.FromMilliseconds(140)));
        }

        void SetupTray()
        {
            if (tray != null) return;
            tray = new Forms.NotifyIcon { Icon = trayMark ?? System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location), Text = "VIsion", Visible = true };
            tray.MouseUp += (s,e) => { if(e.Button==Forms.MouseButtons.Right) ShowTrayPanel(); };
            tray.DoubleClick += (s, e) => RestoreWindow(); tray.BalloonTipClicked += (s, e) => RestoreWindow();
        }
        void Balloon(string msg) { if (tray != null) tray.ShowBalloonTip(4500, "VIsion", msg, Forms.ToolTipIcon.Info); }
        UIElement DesktopCard()
        {
            var sp = new StackPanel(); var theme = Choice(Themes, Math.Max(0, Array.IndexOf(Themes, _cfg.UiTheme)));
            theme.SelectionChanged += (s, e) => { if (theme.SelectedIndex < 0) return; _cfg.UiTheme = Themes[theme.SelectedIndex]; SaveConfig(); Palette(); Background = BgWindow; Resources.MergedDictionaries.Clear(); ApplyDarkThemeResources(); Redraw211(); };
            sp.Children.Add(FieldRow(L.T("feature211_70"), theme));
            var position=Choice(new[]{GT("Сбоку","Side","Збоку"),GT("Снизу","Bottom","Знизу")},_cfg.BottomNavigation?1:0);
            position.Name="NavigationPlacement";
            position.SelectionChanged+=(sender,args)=>{
                if(position.SelectedIndex<0 || _cfg.BottomNavigation==(position.SelectedIndex==1))return;
                _cfg.BottomNavigation=position.SelectedIndex==1;
                SaveConfig();
                Dispatcher.BeginInvoke(new Action(Redraw211),System.Windows.Threading.DispatcherPriority.Background);
            };
            sp.Children.Add(FieldRow(GT("Расположение меню","Menu position","Розташування меню"),position));
            var introRow=new WrapPanel();
            introRow.Children.Add(Toggle(GT("Заставка при запуске","Show startup intro","Заставка при запуску"),!_cfg.SkipIntro,x=>_cfg.SkipIntro=!x));
            var preview=MakeButton(GT("Посмотреть заставку","Preview intro","Переглянути заставку"),BgInput,190,34);
            preview.Margin=new Thickness(16,2,0,2);
            preview.ToolTip=GT("Закрыть кликом или Esc","Click or press Esc to dismiss","Закрити кліком або Esc");
            preview.Click+=(s,e)=>ShowIntro();
            introRow.Children.Add(preview);
            sp.Children.Add(introRow);
            var snowToggle=Toggle(GT("❄ Падающий снег и сугроб","❄ Snow and snowdrift","❄ Сніг і замет"), _cfg.EnableNewYearSnow, x => { _cfg.EnableNewYearSnow = x; ApplyDecorationVisibility(); }, true);
            sp.Children.Add(snowToggle);
            string[] snowCodes = { "normal", "snowy", "blizzard" };
            string[] snowLabels = { "Обычный", "Заснеженный", "Метель" };
            int snowIdx = Math.Max(0, Array.IndexOf(snowCodes, (_cfg.SnowMode ?? "normal").ToLowerInvariant()));
            var snowBox = Choice(snowLabels, snowIdx);
            snowBox.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsChecked"){Source=snowToggle,Mode=System.Windows.Data.BindingMode.OneWay});
            snowBox.SelectionChanged += (s, e) => { if (snowBox.SelectedIndex < 0) return; _cfg.SnowMode = snowCodes[snowBox.SelectedIndex]; SaveConfig(); ApplySnowModeLive(); };
            sp.Children.Add(FieldRow("Режим снега:", snowBox));
            sp.Children.Add(Toggle("🎄 Гирлянда и ёлочные шары в шапке", _cfg.EnableNewYearGarland, x => { _cfg.EnableNewYearGarland = x; ApplyDecorationVisibility(); }, true));
            sp.Children.Add(Toggle("🎅 Новогодние шапки на кнопках и аватарках", _cfg.EnableNewYearHats, x => { _cfg.EnableNewYearHats = x; ApplyDecorationVisibility(); }, true));
            sp.Children.Add(Toggle(L.T("low_effects_mode"), _cfg.LowEffectsMode, x => { _cfg.LowEffectsMode = x; LiquidGlassEngine.LowEffectsMode = x; LiquidGlassEngine.SetMotion(this,GlassPreferences.Motion); }));
            sp.Children.Add(Toggle(L.T("feature211_71"), _cfg.EnableGameBoost, x => _cfg.EnableGameBoost = x));
            sp.Children.Add(Toggle(L.T("feature211_72"), _cfg.EnableDiscordRpc, x => { _cfg.EnableDiscordRpc = x; UpdateRpc(); }));
            sp.Children.Add(Toggle(L.T("feature211_73"), _cfg.CloseToTray, x => _cfg.CloseToTray = x));
            sp.Children.Add(Toggle(L.T("feature211_74"), _cfg.RunAtLogin, x =>
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (x) k.SetValue("ReVIvedRadmin", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\""); else k.DeleteValue("ReVIvedRadmin", false);
                }
                _cfg.RunAtLogin = x;
            }));
            return MakeCard(L.T("feature211_75"), sp, "settings");
        }
        static void Netsh211(string args)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), "advfirewall firewall " + args) { CreateNoWindow = true, UseShellExecute = false };
            using (var proc = Process.Start(start)) { if (!proc.WaitForExit(15000) || proc.ExitCode != 0) throw new InvalidOperationException(args); }
        }
        internal static int FirewallWorker()
        {
            try
            {
                string app = System.Reflection.Assembly.GetExecutingAssembly().Location;
                foreach (string path in new[] { app, Path.Combine(Path.GetDirectoryName(app), @"server\revived-server.exe") })
                    foreach (int port in new[] { 7777, 7778, 7779 }) foreach (string dir in new[] { "in", "out" })
                    {
                        string name = "name=\"ReVIved " + Path.GetFileName(path) + " " + port + " " + dir + "\"";
                        string scope = " dir=" + dir + " program=\"" + path + "\"";
                        try { Netsh211("delete rule " + name + scope); } catch { }
                        Netsh211("add rule " + name + scope + " action=allow protocol=" + (port == 7778 ? "TCP" : "UDP") + (dir == "in" ? " localport=" : " remoteport=") + port + " remoteip=26.0.0.0/8,LocalSubnet enable=yes");
                        Netsh211("show rule " + name);
                    }
                return 0;
            }
            catch { return 1; }
        }
        UIElement Ports()
        {
            var sp = new StackPanel(); var label = Note("");
            Action check = () =>
            {
                try { using (var u = new UdpClient(AddressFamily.InterNetwork)) { u.ExclusiveAddressUse = true; u.Client.Bind(new IPEndPoint(IPAddress.Any, 7777)); label.Text = L.T("feature211_76"); } }
                catch (SocketException) { label.Text = L.T("feature211_77"); }
            };
            sp.Children.Add(Row(Btn(L.T("feature211_78"), () =>
            {
                Work(() =>
                {
                    using (var p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--firewall-211") { UseShellExecute = true, Verb = "runas" })) { p.WaitForExit(); if (p.ExitCode != 0) throw new IOException("netsh"); }
                }, () => { check(); label.Text += " · " + L.T("feature211_79"); }, check);
            }, 340), Btn(L.T("feature211_80"), check)));
            sp.Children.Add(label); return sp;
        }
        System.IO.Pipes.NamedPipeClientStream rpc; int rpcBusy;
        static void SendRpc(Stream p, int opcode, object val)
        {
            byte[] data = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(val));
            var writer = new BinaryWriter(p); writer.Write(opcode); writer.Write(data.Length); writer.Write(data); writer.Flush();
        }
        static void RpcRead(Stream p, byte[] buffer)
        {
            int off = 0; while (off < buffer.Length)
            {
                var job = p.BeginRead(buffer, off, buffer.Length - off, null, null); if (!job.AsyncWaitHandle.WaitOne(3000)) throw new TimeoutException();
                int n = p.EndRead(job); if (n == 0) throw new EndOfStreamException(); off += n;
            }
        }
        static void AckRpc(Stream p)
        {
            byte[] h = new byte[8]; RpcRead(p, h); int n = BitConverter.ToInt32(h, 4); if (n < 0 || n > 65536 || BitConverter.ToInt32(h, 0) != 1) throw new IOException();
            byte[] b = new byte[n]; RpcRead(p, b); var data = new JavaScriptSerializer().Deserialize<Obj>(Encoding.UTF8.GetString(b)); if (data.ContainsKey("evt") && Convert.ToString(data["evt"]) == "ERROR") throw new IOException();
        }
        void UpdateRpc()
        {
            if (Interlocked.Exchange(ref rpcBusy, 1) != 0) return;
            bool enabled = _cfg.EnableDiscordRpc;
            HostInfo info = LocalStatus(); bool host = info != null;
            if (!host) liveHosts.TryGetValue(_cfg.LastJoinHost ?? "", out info);
            string serverIp = _cfg.LastJoinHost;
            string status = host ? L.T("feature211_81") + info.title : Playing() ? L.T("feature211_82") : L.T("feature211_83");
            if ((host || Playing()) && info != null && info.players >= 0) status += " (" + info.players + "/" + info.capacity + ")";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (!enabled) { if (rpc != null) rpc.Dispose(); rpc = null; return; }
                    if (!host && Playing() && serverIp != null && serverIp.StartsWith("26.")) try
                        {
                            var stat = new JavaScriptSerializer().Deserialize<HostInfo>(Pack211.Fetch(Pack211.Hub(serverIp) + "/api/host/status"));
                            if (stat != null) Ui(() => liveHosts[serverIp] = stat);
                        }
                        catch { }
                    if (rpc == null) for (int i = 0; i < 10; i++)
                    {
                        var p = new System.IO.Pipes.NamedPipeClientStream(".", "discord-ipc-" + i, System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification);
                        try { p.Connect(110); SendRpc(p, 0, new { v = 1, client_id = "1584536827120058501" }); AckRpc(p); rpc = p; break; } catch { p.Dispose(); }
                    }
                    if (rpc != null) { SendRpc(rpc, 1, new { cmd = "SET_ACTIVITY", args = new { pid = Process.GetCurrentProcess().Id, activity = new { details = status } }, nonce = Guid.NewGuid().ToString() }); AckRpc(rpc); }
                }
                catch { if (rpc != null) rpc.Dispose(); rpc = null; }
                finally { Interlocked.Exchange(ref rpcBusy, 0); }
            });
        }
    }
}
