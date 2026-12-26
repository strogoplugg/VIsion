using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace ReVIvedRadmin
{
    public class LauncherConfig
    {
        public string VodkaDir { get; set; }
        public string GameDir { get; set; }
        public string AppDataDir { get; set; }
        public string ConsoleProfile { get; set; }
        public bool Ultrawide { get; set; }
        public int FrameRate { get; set; }
        public bool WorldSync { get; set; }
        public bool ShowPingHud { get; set; }
        public string LastJoinHost { get; set; }
        public int LastJoinPort { get; set; }
        public string HostName { get; set; }
        public string HostMotd { get; set; }
        public int HostPort { get; set; }
        public int HostMaxPlayers { get; set; }
        public string HostPvp { get; set; }
        public bool HostAmbient { get; set; }
        public bool HostVoice { get; set; }
        public string SocialHubHost { get; set; }
        public string UpdateUrl { get; set; }
        public string Language { get; set; }
        public string SavedUsername { get; set; }
        public string SavedPassword { get; set; }
        public List<string> RecentServers { get; set; }
        public List<ServerEntry> FavoriteServers { get; set; }
        public List<ServerEntry> ConnectionHistory { get; set; }
        public List<ModProfile> ModProfiles { get; set; }
        public string ActiveModProfile { get; set; }

        public bool EnableGameBoost {get;set;}
        public bool EnableDiscordRpc {get;set;}
        public bool CloseToTray {get;set;}
        public bool RunAtLogin {get;set;}
        public bool SkipIntro {get;set;}
        public string UiTheme {get;set;}
        public bool BottomNavigation {get;set;}
        public int SaveSlot {get;set;}
        public bool EnableNewYearDecor {get;set;}
        public bool EnableNewYearSnow {get;set;}
        public bool EnableNewYearGarland {get;set;}
        public bool EnableNewYearHats {get;set;}
        public bool EnableMfgUnlocker {get;set;}
        public string SnowMode {get;set;}
        public int VtMode { get; set; }
        public string VtAddress { get; set; }
        public string VtPort { get; set; }
        public bool VtFriendlyFire { get; set; }
        public bool VtDoors { get; set; }
        public bool VtCarFollow { get; set; }
        public bool VtWorldSync { get; set; }
        public bool StreamerMode { get; set; }
        public bool AdminModeDisabled { get; set; }
        public GlassPreferences Glass { get; set; }
        public bool LowEffectsMode { get; set; }
        public string ProfileVisibility { get; set; }
        public bool ExternalImageUploadConsent { get; set; }
        public string LastSessionName { get; set; }
        public string LastSessionHost { get; set; }
        public int LastSessionPort { get; set; }
        public string LastSessionUtc { get; set; }
        public List<string> LastSessionParticipants { get; set; }
        public string LastSessionNetworkType { get; set; }
        public string CustomModsDir { get; set; }
        public string CustomPluginsDir { get; set; }
        public string LastTutorialVersion { get; set; }
        public LauncherConfig()
        {
            EnableGameBoost=false;EnableDiscordRpc=true;CloseToTray=false;RunAtLogin=false;UiTheme="Obsidian";SaveSlot=0;EnableNewYearDecor=true;EnableNewYearSnow=true;EnableNewYearGarland=true;EnableNewYearHats=true;EnableMfgUnlocker=false;SnowMode="normal";
            VtMode = 0; VtAddress = ""; VtPort = "7777"; VtFriendlyFire = false; VtDoors = true; VtCarFollow = true; VtWorldSync = true;
            StreamerMode = false; LowEffectsMode = false; ProfileVisibility = "local"; ExternalImageUploadConsent = false;
            LastSessionName = ""; LastSessionHost = ""; LastSessionPort = 7777; LastSessionUtc = ""; LastSessionParticipants = new List<string>(); LastSessionNetworkType = "";
            CustomModsDir = "";
            CustomPluginsDir = "";
            VodkaDir = "";
            GameDir = "";
            AppDataDir = "";
            ConsoleProfile = "series-s";
            Ultrawide = true;
            FrameRate = 60;
            WorldSync = false;
            ShowPingHud = true;
            LastJoinHost = "";
            LastJoinPort = 7777;
            HostName = "Radmin Squad";
            HostMotd = "Private Radmin Server (max 10)";
            HostPort = 7777;
            HostMaxPlayers = 4;
            HostPvp = "off";
            HostAmbient = false;
            HostVoice = false;
            SocialHubHost = "";
            UpdateUrl = "";
            Language = "";
            SavedUsername = "";
            SavedPassword = "";
            RecentServers = new List<string>();
            FavoriteServers = new List<ServerEntry>();
            ConnectionHistory = new List<ServerEntry>();
            ModProfiles = new List<ModProfile>();
            ActiveModProfile = "";
        }
    }

    public partial class MainWindow : Window
    {
        private readonly string _rootDir;
        private readonly string _dataDir;
        private readonly string _cfgPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private LauncherConfig _cfg = new LauncherConfig();
        private SocialService _social;
        private SocialStateResponse _me;
        private string _currentPassword = "";
        private bool _ownerLogin;
        private int _session;
        private CheckBox _adminToggle;
        private Button _restoreConfigButton;
        private FrameworkElement _adminCard;
        private Button _glassEntry, _glassMenuItem;
        private Grid _glassMenuHost;
        private ScrollViewer _bottomNavScroll;
        private StackPanel _glassMenuList;
        private bool IsOwner
        {
            get { return _ownerLogin && _me!=null && _me.Ok &&
                string.Equals(_me.Username,"strogoplugg",StringComparison.OrdinalIgnoreCase); }
        }
        private bool CanAdmin { get { return IsOwner && !_cfg.AdminModeDisabled; } }

        private void UpdateAdminControls()
        {
            bool allowed=CanAdmin;
            if(!allowed && dismissGlass!=null)dismissGlass();
            if(!allowed && flyout!=null)flyout(false);
            _adminCard.Visibility=IsOwner?Visibility.Visible:Visibility.Collapsed;
            _adminToggle.IsEnabled=IsOwner;
            _adminToggle.IsChecked=allowed;
            _glassEntry.Visibility=_glassMenuItem.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
            _glassEntry.IsEnabled=_glassMenuItem.IsEnabled=allowed;
            if(_glassMenuHost!=null){
                _glassMenuHost.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
                _glassMenuHost.IsEnabled=allowed;
            }
            if(_bottomNavScroll!=null){
                _bottomNavScroll.Margin=new Thickness(10,6,allowed?66:10,6);
            }
            _glassMenuList.Margin=new Thickness(0,allowed?34:57,0,0);
            foreach(var control in new[]{_hostMaxPlayers,_hostPvp}){
                control.IsEnabled=allowed;
                ToolTipService.SetShowOnDisabled(control,true);
                control.ToolTip=allowed?null:GT("Только для администратора","Administrator only","Лише для адміністратора");
            }
            if(_restoreConfigButton!=null){
                _restoreConfigButton.IsEnabled=allowed;
                _restoreConfigButton.ToolTip=_hostPvp.ToolTip;
                ToolTipService.SetShowOnDisabled(_restoreConfigButton,true);
            }
            _setHub.IsEnabled=_me==null || !_me.Ok;
            _setHub.ToolTip=_setHub.IsEnabled?null:GT("Для смены хаба выйдите из аккаунта","Sign out to change hub","Вийдіть для зміни хаба");
            ToolTipService.SetShowOnDisabled(_setHub,true);
        }

        private UIElement BuildAdminCard()
        {
            var body=new StackPanel();
            var toggle=_adminToggle=new CheckBox{
                Content=GT("Админские права","Administrator privileges","Права адміністратора"),
                Margin=new Thickness(0,4,0,10),Foreground=TextMain
            };
            toggle.Click+=(sender,args)=>{
                if(!IsOwner){toggle.IsChecked=false;return;}
                _cfg.AdminModeDisabled=toggle.IsChecked!=true;
                UpdateAdminControls();
                SaveConfig();
            };
            body.Children.Add(toggle);
            body.Children.Add(new TextBlock{Foreground=TextSub,TextWrapping=TextWrapping.Wrap,
                Text=GT("Доступ к настройке Liquid Glass, режиму PvP и лимиту игроков и восстановлению конфигурации.",
                        "Manage Liquid Glass, PvP player limit and configuration recovery.",
                        "Доступ до налаштувань Liquid Glass, режиму PvP ліміту гравців та відновлення конфігурації.")});
            return _adminCard=MakeCard(GT("Администрирование","Administration","Адміністрування"),body,"settings");
        }
        private string _radminIp = "";

        private Process _serverProc;
        private Process _gameProc;
        private PingOverlayWindow _pingOverlay;
        private DispatcherTimer _timer;

        // WPF loads the typeface directly from this assembly, including on a clean Windows install.
        internal static readonly FontFamily RoundFont = new FontFamily(
            System.IO.Packaging.PackUriHelper.Create(new Uri("application:///")), "./fonts/#Flight Round");
        internal static readonly FontFamily BubbleFont = LoadGtaRussianFont();

        private static FontFamily LoadGtaRussianFont()
        {
            try
            {
                string localDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "fonts");
                if (File.Exists(Path.Combine(localDir, "GTA-Russian.ttf")))
                    return new FontFamily(new Uri(localDir.TrimEnd('\\') + "\\"), "./#GTA Russian");

                string tmpDir = Path.Combine(Path.GetTempPath(), "ReVIved-fonts");
                Directory.CreateDirectory(tmpDir);
                string tmpTtf = Path.Combine(tmpDir, "GTA-Russian.ttf");
                if (!File.Exists(tmpTtf))
                {
                    using (var rs = typeof(MainWindow).Assembly.GetManifestResourceStream("VIsion.g.resources"))
                    {
                        if (rs != null)
                        {
                            using (var rr = new System.Resources.ResourceReader(rs))
                            {
                                var en = rr.GetEnumerator();
                                while (en.MoveNext())
                                {
                                    if (string.Equals(en.Key as string, "fonts/gta-russian.ttf", StringComparison.OrdinalIgnoreCase) && en.Value is Stream)
                                    {
                                        using (var fs = File.Create(tmpTtf)) ((Stream)en.Value).CopyTo(fs);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                if (File.Exists(tmpTtf))
                    return new FontFamily(new Uri(tmpDir.TrimEnd('\\') + "\\"), "./#GTA Russian");
            }
            catch { }
            return new FontFamily(System.IO.Packaging.PackUriHelper.Create(new Uri("application:///")), "./fonts/#GTA Russian");
        }

        internal static UIElement MakeGtaText(string text, double fontSize, Brush fill, double strokeWidth = 2.0, double letterGap = 2.0)
        {
            var g = new GeometryGroup();
            var tf = new Typeface(BubbleFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double x = 0.0;
            string safe = text ?? "";
            for (int i = 0; i < safe.Length; i++)
            {
                string s = safe[i].ToString();
                var ft = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight, tf, fontSize, fill);
                if (s != " ")
                {
                    var cg = ft.BuildGeometry(new Point(x, 0));
                    if (cg != null && !cg.IsEmpty()) g.Children.Add(cg);
                }
                x += ft.WidthIncludingTrailingWhitespace + (s == " " ? fontSize * 0.16 : letterGap);
            }
            g.Freeze();
            var grid = new Grid { SnapsToDevicePixels = true };
            if (strokeWidth > 0)
            {
                var outlineBrush = Hex("#0A0C1A");
                grid.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = g,
                    Stroke = outlineBrush,
                    StrokeThickness = strokeWidth * 2.0,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }
            grid.Children.Add(new System.Windows.Shapes.Path { Data = g, Fill = fill });
            return grid;
        }

        // Night drive: indigo, warm white and sea glass.
        private static Brush BgWindow = Hex("#0E1020");
        private static Brush BgSidebar = Hex("#131629");
        internal static Brush MenuSurface { get { return BgCard; } }
        internal static Brush MenuAccent { get { return Primary; } }
        private static Brush BgCard = Hex("#191D34");
        private static Brush BgInput = Hex("#282E4A");
        private static Brush BorderCol = Hex("#303552");
        private static Brush Primary = Hex("#65EAD5");
        private static Brush AccentCoral = Hex("#FF838F");
        private static Brush AccentGreen = Hex("#63E9CB");
        private static Brush AccentWarn = Hex("#FFC787");
        private static Brush TextMain = Hex("#FFF7EB");
        private static Brush TextSub = Hex("#C3C9E2");
        private static Brush TextMuted = Hex("#98A2C2");
        private static Brush NavActiveBg = Hex("#233F48");

        private static BitmapImage LoadEmbeddedImage(string resourceName)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s == null) return null;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = s;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        // Navigation
        private readonly List<Button> _navButtons = new List<Button>();
        private TextBlock _friendsNavLabel;
        private readonly List<UIElement> _pages = new List<UIElement>();
        private static readonly Dictionary<string, string> VectorIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "refresh", "M20 5V11H14M19.6 10A8 8 0 1 0 19.5 15" },
            { "search", "M17 10.5A6.5 6.5 0 1 1 4 10.5A6.5 6.5 0 1 1 17 10.5M15.5 15.5L21 21" },
            { "download", "M12 3V15M6.5 10L12 15.5L17.5 10M4 16V20H20V16" },
            { "mail", "M3 5H21V19H3ZM3 6L12 13L21 6" },
            { "stop", "M5 5H19V19H5Z" },
            { "location", "M12 22C10 19 4 14 4 9A8 8 0 1 1 20 9C20 14 14 19 12 22ZM15 9A3 3 0 1 1 9 9A3 3 0 1 1 15 9" },
            { "copy", "M9 9H20V20H9ZM5 15H4V4H15V5" },
            { "play",       "M7.5 5.25L18.75 12L7.5 18.75Z" },
            { "host",       "M4 5.5C4 4.67 4.67 4 5.5 4H18.5C19.33 4 20 4.67 20 5.5V9.5C20 10.33 19.33 11 18.5 11H5.5C4.67 11 4 10.33 4 9.5V5.5ZM4 14.5C4 13.67 4.67 13 5.5 13H18.5C19.33 13 20 13.67 20 14.5V18.5C20 19.33 19.33 20 18.5 20H5.5C4.67 20 4 19.33 4 18.5V14.5ZM7.5 7.5H7.51M7.5 16.5H7.51M11 7.5H16.5M11 16.5H16.5" },
            { "mods",       "M12 3.25L19.5 7.5V16.5L12 20.75L4.5 16.5V7.5L12 3.25ZM12 12L19.5 7.5M12 12V20.75M12 12L4.5 7.5" },
            { "friends",    "M9 11C10.93 11 12.5 9.43 12.5 7.5C12.5 5.57 10.93 4 9 4C7.07 4 5.5 5.57 5.5 7.5C5.5 9.43 7.07 11 9 11ZM3.5 19.5C3.5 16.46 5.96 14 9 14C12.04 14 14.5 16.46 14.5 19.5M15.5 5.2C17.02 5.65 18 7.05 18 8.65C18 10.25 17.02 11.65 15.5 12.1M20.5 19.5C20.5 17.1 19 15.05 16.8 14.35" },
            { "account",    "M12 21C16.97 21 21 16.97 21 12C21 7.03 16.97 3 12 3C7.03 3 3 7.03 3 12C3 16.97 7.03 21 12 21ZM12 12.5C13.66 12.5 15 11.16 15 9.5C15 7.84 13.66 6.5 12 6.5C10.34 6.5 9 7.84 9 9.5C9 11.16 10.34 12.5 12 12.5ZM6.5 18.2C7.6 16.3 9.65 15 12 15C14.35 15 16.4 16.3 17.5 18.2" },
            { "settings",   "M12 15C13.66 15 15 13.66 15 12C15 10.34 13.66 9 12 9C10.34 9 9 10.34 9 12C9 13.66 10.34 15 12 15ZM19.4 15A1.65 1.65 0 0 0 19.73 16.82L19.79 16.88A2 2 0 1 1 16.96 19.71L16.9 19.65A1.65 1.65 0 0 0 15.08 19.32A1.65 1.65 0 0 0 14.08 20.83V21A2 2 0 1 1 10.08 21V20.91A1.65 1.65 0 0 0 9 19.4A1.65 1.65 0 0 0 7.18 19.73L7.12 19.79A2 2 0 1 1 4.29 16.96L4.35 16.9A1.65 1.65 0 0 0 4.68 15.08A1.65 1.65 0 0 0 3.17 14.08H3A2 2 0 1 1 3 10.08H3.09A1.65 1.65 0 0 0 4.6 9A1.65 1.65 0 0 0 4.27 7.18L4.21 7.12A2 2 0 1 1 7.04 4.29L7.1 4.35A1.65 1.65 0 0 0 8.92 4.68H9A1.65 1.65 0 0 0 10 3.17V3A2 2 0 1 1 14 3V3.09A1.65 1.65 0 0 0 15 4.6A1.65 1.65 0 0 0 16.82 4.27L16.88 4.21A2 2 0 1 1 19.71 7.04L19.65 7.1A1.65 1.65 0 0 0 19.32 8.92V9A1.65 1.65 0 0 0 20.83 10H21A2 2 0 1 1 21 14H20.91A1.65 1.65 0 0 0 19.4 15Z" },
            { "checklist",  "M9 5H6.5C5.67 5 5 5.67 5 6.5V19.5C5 20.33 5.67 21 6.5 21H17.5C18.33 21 19 20.33 19 19.5V6.5C19 5.67 18.33 5 17.5 5H15M9 5C9 4.17 9.67 3.5 10.5 3.5H13.5C14.33 3.5 15 4.17 15 5M9 5C9 5.83 9.67 6.5 10.5 6.5H13.5C14.33 6.5 15 5.83 15 5M9 12.5L11 14.5L15.5 10M9 17.5H15" },
            { "connect",    "M9.5 14.5L14.5 9.5M7 12L5.2 13.8C3.82 15.18 3.82 17.42 5.2 18.8C6.58 20.18 8.82 20.18 10.2 18.8L12 17M17 12L18.8 10.2C20.18 8.82 20.18 6.58 18.8 5.2C17.42 3.82 15.18 3.82 13.8 5.2L12 7" },
            { "recent",     "M12 20.5C16.69 20.5 20.5 16.69 20.5 12C20.5 7.31 16.69 3.5 12 3.5C7.31 3.5 3.5 7.31 3.5 12C3.5 16.69 7.31 20.5 12 20.5ZM12 7.5V12L15.2 13.8" },
            { "console",    "M4 5.5C4 4.67 4.67 4 5.5 4H18.5C19.33 4 20 4.67 20 5.5V18.5C20 19.33 19.33 20 18.5 20H5.5C4.67 20 4 19.33 4 18.5V5.5ZM8 9.5L11 12L8 14.5M12.5 14.5H16" },
            { "installed",  "M4 7.5C4 6.67 4.67 6 5.5 6H9.8L11.5 8H18.5C19.33 8 20 8.67 20 9.5V18C20 18.83 19.33 19.5 18.5 19.5H5.5C4.67 19.5 4 18.83 4 18V7.5ZM9.5 13.75L11.25 15.5L14.75 12" },
            { "browser",    "M12 21C16.97 21 21 16.97 21 12C21 7.03 16.97 3 12 3C7.03 3 3 7.03 3 12C3 16.97 7.03 21 12 21ZM3.5 12H20.5M12 3C14.3 5.5 15.6 8.65 15.6 12C15.6 15.35 14.3 18.5 12 21C9.7 18.5 8.4 15.35 8.4 12C8.4 8.65 9.7 5.5 12 3Z" },
            { "friend-add", "M9.5 11C11.43 11 13 9.43 13 7.5C13 5.57 11.43 4 9.5 4C7.57 4 6 5.57 6 7.5C6 9.43 7.57 11 9.5 11ZM3.5 19.5C3.5 16.46 6.19 14 9.5 14C12.81 14 15.5 16.46 15.5 19.5M18 8.5V14.5M15 11.5H21" },
            { "radar",      "M12 13.5C12.83 13.5 13.5 12.83 13.5 12C13.5 11.17 12.83 10.5 12 10.5C11.17 10.5 10.5 11.17 10.5 12C10.5 12.83 11.17 13.5 12 13.5ZM8.5 15.5C6.57 13.57 6.57 10.43 8.5 8.5M15.5 8.5C17.43 10.43 17.43 13.57 15.5 15.5M5.7 18.3C2.22 14.82 2.22 9.18 5.7 5.7M18.3 5.7C21.78 9.18 21.78 14.82 18.3 18.3" },
            { "inbox",      "M4 13.5V18C4 18.83 4.67 19.5 5.5 19.5H18.5C19.33 19.5 20 18.83 20 18V13.5M4 13.5L6.5 6H17.5L20 13.5M4 13.5H8.5L10 15.5H14L15.5 13.5H20" },
            { "outgoing",   "M20 4L10 14M20 4L13.5 20L10 14L4 10.5L20 4Z" },
            { "coop",       "M8.5 10.5C10.16 10.5 11.5 9.16 11.5 7.5C11.5 5.84 10.16 4.5 8.5 4.5C6.84 4.5 5.5 5.84 5.5 7.5C5.5 9.16 6.84 10.5 8.5 10.5ZM15.5 10.5C17.16 10.5 18.5 9.16 18.5 7.5C18.5 5.84 17.16 4.5 15.5 4.5C13.84 4.5 12.5 5.84 12.5 7.5C12.5 9.16 13.84 10.5 15.5 10.5ZM3.5 19C3.5 16.24 5.74 14 8.5 14C11.26 14 13.5 16.24 13.5 19M12.5 15.2C13.38 14.45 14.39 14 15.5 14C18.26 14 20.5 16.24 20.5 19" },
            { "tailscale",  "M6 7A1.5 1.5 0 1 0 6.01 7ZM12 7A1.5 1.5 0 1 0 12.01 7ZM18 7A1.5 1.5 0 1 0 18.01 7ZM6 12A1.5 1.5 0 1 0 6.01 12ZM12 12A1.5 1.5 0 1 0 12.01 12ZM18 12A1.5 1.5 0 1 0 18.01 12ZM12 17A1.5 1.5 0 1 0 12.01 17Z" }
        };

        private static UIElement MakeVectorIcon(string key, double size, Brush stroke = null)
        {
            string data;
            if (string.IsNullOrEmpty(key) || !VectorIcons.TryGetValue(key, out data))
                data = VectorIcons["mods"];
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent
            };
            if (stroke != null)
                path.Stroke = stroke;
            else
                path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1) });

            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = canvas
            };
        }
        private ContentControl _pageHost;
        private Grid _pagesGrid;
        private bool _ghNotesLoaded;
        private bool _changelogExpanded;
        private TextBlock _sideUser, _sideUserSub, _sideIp, _sideHub;
        private Border _sideDot, _sideAvatarHost;

        // Account controls
        private TextBox _accUser, _accDisplay, _accHub;
        private PasswordBox _accPass;
        private TextBlock _accMsg, _accLoggedInfo;
        private StackPanel _accAuthPanel, _accProfilePanel;
        private TextBox _profNickBox, _profBioBox;
        private Border _profPreviewCard;
        private WrapPanel _profThemePanel;
        private string _profEditTheme = "vice_sunset";
        private string _profEditAvatarB64 = "";
        private bool _profAvatarDirty = false;
        private string _profEditBanner = "";
        private bool _profBannerDirty = false;
        private string _viewingProfileUser = "";
        private string _viewingProfileStatusFallback = "";
        private Brush _viewingProfileStatusBrush;
        private Border _viewingProfileCardHost;
        private readonly Dictionary<string, BitmapImage> _avatarBmpCache = new Dictionary<string, BitmapImage>();

        // Play controls
        private TextBox _joinIp, _joinPort;
        private PasswordBox _joinPass;
        private ComboBox _joinConsole, _joinFps;
        private CheckBox _joinUltrawide, _joinAmbient, _joinPingHud, _joinMfgUnlocker;
        private TextBox _favNameBox;
        private StackPanel _favServersPanel, _historyServersPanel;
        private int _lastJoinPingMs = -1;
        private string _lastJoinPingIp = "";
        private int _joinPingMisses = 0;
        private TextBlock _playStatus, _joinPingText, _heroPingText, _chkProgressText;
        private ProgressBar _chkProgressBar;
        private StackPanel _chkStepsPanel;

        // Host controls
        private TextBox _hostBind, _hostPort, _hostName, _hostMotd;
        private PasswordBox _hostPass;
        private ComboBox _hostMaxPlayers, _hostPvp;
        private CheckBox _hostAmbient, _hostVoice;
        private Button _btnHostToggle, _btnJoinOwn, _btnInviteAll;
        private TextBlock _hostStatus;
        private TextBox _hostLog;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE { public uint Version; public uint ControlMask; public uint StateMask; }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);
        private Border _windowFrame;
        private bool _dwmRoundingSupported;
        private IntPtr _appSmallHicon = IntPtr.Zero;
        private IntPtr _appBigHicon = IntPtr.Zero;

        private void ApplyWindowRounding()
        {
            try
            {
                bool maximized = WindowState == WindowState.Maximized;
                if (_windowFrame != null)
                {
                    _windowFrame.CornerRadius = maximized ? new CornerRadius(0) : new CornerRadius(12);
                    _windowFrame.BorderThickness = maximized ? new Thickness(0) : new Thickness(1);
                }
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;

                // Windows 11 native DWM rounded corners (hardware-antialiased + native drop shadow)
                int pref = maximized ? 1 : 2; // 1 = DWMWCP_DONOTROUND, 2 = DWMWCP_ROUND
                int hr = DwmSetWindowAttribute(hwnd, 33, ref pref, 4);
                if (hr == 0)
                {
                    _dwmRoundingSupported = true;
                    var bc = Ink(BorderCol);
                    int colorRef = maximized ? unchecked((int)0xFFFFFFFE) : (bc.R | (bc.G << 8) | (bc.B << 16));
                    DwmSetWindowAttribute(hwnd, 34, ref colorRef, 4);
                    return;
                }

                // Windows 10 fallback: SetWindowRgn rounded clip
                if (!_dwmRoundingSupported)
                {
                    if (maximized)
                    {
                        SetWindowRgn(hwnd, IntPtr.Zero, true);
                    }
                    else if (ActualWidth > 1 && ActualHeight > 1)
                    {
                        var src = PresentationSource.FromVisual(this);
                        double sx = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                        double sy = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                        int pw = (int)Math.Round(ActualWidth * sx);
                        int ph = (int)Math.Round(ActualHeight * sy);
                        int rx = (int)Math.Round(24 * sx);
                        int ry = (int)Math.Round(24 * sy);
                        IntPtr rgn = CreateRoundRectRgn(0, 0, pw + 1, ph + 1, rx, ry);
                        if (rgn != IntPtr.Zero) SetWindowRgn(hwnd, rgn, true);
                    }
                }
            }
            catch { }
        }

        private void ApplyWin32WindowIcons()
        {
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("revi-icon.png"))
                {
                    if (s == null) return;
                    using (var srcBmp = new System.Drawing.Bitmap(s))
                    {
                        using (var b16 = new System.Drawing.Bitmap(16, 16))
                        using (var g16 = System.Drawing.Graphics.FromImage(b16))
                        {
                            g16.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g16.DrawImage(srcBmp, 0, 0, 16, 16);
                            _appSmallHicon = b16.GetHicon();
                        }
                        using (var b32 = new System.Drawing.Bitmap(32, 32))
                        using (var g32 = System.Drawing.Graphics.FromImage(b32))
                        {
                            g32.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g32.DrawImage(srcBmp, 0, 0, 32, 32);
                            _appBigHicon = b32.GetHicon();
                        }
                    }
                }
                if (_appSmallHicon != IntPtr.Zero) SendMessage(hwnd, 0x0080, IntPtr.Zero, _appSmallHicon);
                if (_appBigHicon != IntPtr.Zero) SendMessage(hwnd, 0x0080, new IntPtr(1), _appBigHicon);
            }
            catch { }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, int ProcessInformationSize);

        // Top Game Invite Banner
        private Border _inviteBanner;
        private TextBlock _inviteBannerText;
        private GameInvite _activeInvite;
        private string _lastChimedInviteKey = "";

        // Friends controls
        private TextBox _friendAddInput;
        private TextBlock _friendsMsg;
        private StackPanel _friendsListPanel, _incomingPanel, _outgoingPanel, _radminPeersPanel;

        // Settings controls
        private TextBox _setFork, _setGame, _setHub;

        private TextBlock _setMsg;

        // Diagnostics & Update History / Rollback controls
        private StackPanel _diagPanel, _changelogPanel;
        private TextBlock _diagSummary, _updHistMsg;
        private Button _btnRunDiag, _btnLoadGhNotes, _btnRollbackVer;
        private ComboBox _backupBox;
        private List<LauncherBackupEntry> _loadedBackups = new List<LauncherBackupEntry>();
        private volatile bool _diagBusy;

        // Mods controls
        private StackPanel _installedModsPanel, _modBrowserPanel, _modConflictsPanel;
        private TextBlock _exclusiveModStatus;
        private Button _btnInstallExclusiveMod, _btnRemoveExclusiveMod;
        private ComboBox _modProfileBox;
        private TextBox _modProfileNameBox;
        private WrapPanel _modCatFilterBar;
        private TextBox _modSearchBox, _modDirectUrlBox, _customModsDirBox, _customPluginsDirBox;
        private TextBlock _modsMsg, _modCountText;
        private List<Dictionary<string, object>> _portwatchCatalog;
        private string _modActiveCategory = "all";
        private int _modPageLimit = 30;
        private int _currentPageIndex = 0;

        private const string DefaultUpdateRepo = "strogoplugg/VIsion";

        // Top Update bar controls
        private TextBlock _updStatusText;
        private Button _btnUpdate;
        private string _availUpdateVersion = "";
        private string _availUpdateUrl = "";
        private string _availUpdateSource = "";
        private string _availUpdateSha256 = "";
        private string _availFallbackUrl = "";
        private string _availFallbackSource = "";
        private bool _updateBusy;


        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
            b.Freeze();
            return b;
        }

        public MainWindow()
        {
            _rootDir = AppDomain.CurrentDomain.BaseDirectory;
            string customDataDir = Environment.GetEnvironmentVariable("VISION_DATA_DIR");
            _dataDir = !string.IsNullOrWhiteSpace(customDataDir)
                ? customDataDir
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ReVIved-Radmin");
            Directory.CreateDirectory(_dataDir);
            _cfgPath = Path.Combine(_dataDir, "launcher-config.json");
            InitV310Services();

            LoadConfig();
            GlassPreferences.Current = _cfg.Glass = _cfg.Glass ?? new GlassPreferences();
            if (!_cfg.Glass.BendV2DefaultApplied)
            {
                if (Math.Abs(_cfg.Glass.Bend - 72.0) < 0.01) _cfg.Glass.Bend = 28;
                _cfg.Glass.BendV2DefaultApplied = true;
            }
            AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                if(GlassPreferences.Current.Sound) System.Media.SystemSounds.Asterisk.Play();
            }),true);
            Palette();
            string savedLang = (_cfg.Language ?? "").Trim().ToLowerInvariant();
            if (savedLang != "ru" && savedLang != "en" && savedLang != "uk")
                _cfg.Language = L.DetectSystemLanguage();
            L.Lang = _cfg.Language;
            AutoDetectPaths(false);

            _radminIp = DetectRadminIp();
            _social = new SocialService(_dataDir, _radminIp);
            SyncPrivacyToSocialService();
            _social.CurrentHost=LocalStatus;
            _social.ShareDir=GetActiveModsDir;
            _social.Incoming=ReceiveChat;
            _social.OnPublicProfileUpdated = updatedUser =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!string.IsNullOrWhiteSpace(_viewingProfileUser) &&
                        string.Equals(_viewingProfileUser, updatedUser, StringComparison.OrdinalIgnoreCase))
                    {
                        RefreshOpenUserProfileView();
                    }
                }));
            };
            _social.OnSocialStateChanged = () =>
            {
                Dispatcher.BeginInvoke(new Action(() => RefreshSocialState(true)));
            };
            try { _social.ExePath = Process.GetCurrentProcess().MainModule.FileName; } catch { }
            _social.StartHub(SocialService.DefaultHubPort);
            if (string.IsNullOrWhiteSpace(_cfg.LastJoinHost) && !string.IsNullOrWhiteSpace(_radminIp))
                _cfg.LastJoinHost = _radminIp;

            PreviewMouseMove += TrackReflection;
            PreviewMouseMove += (s, args) => LiquidGlassEngine.HandlePointerMove(this, args);
            LiquidGlassEngine.EnsureInitialized();
            LiquidGlassEngine.LowEffectsMode = _cfg.LowEffectsMode;
            LiquidGlassEngine.SetMotion(this,GlassPreferences.Motion);
            PreviewKeyDown += (sender,args) => {
                if(dismissGlass!=null)return;
                if(args.Key==System.Windows.Input.Key.F1){
                    if(_tutorialOverlay!=null)CloseOnboardingTutorial(true);
                    else ShowOnboardingTutorial(false,false);
                    args.Handled=true;
                    return;
                }
                if (System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
                    args.Handled = JumpKey(args.Key);
            };
            Title = "VIsion v" + SocialService.AppVersion;
            var appIcon = LoadEmbeddedImage("revi-icon.png");
            if (appIcon != null) Icon = appIcon;
            SourceInitialized += (s, e) => { ApplyWin32WindowIcons(); ApplyWindowRounding(); };
            StateChanged += (s, e) => ApplyWindowRounding();
            SizeChanged += (s, e) => { if (!_dwmRoundingSupported) ApplyWindowRounding(); };
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                CornerRadius = new CornerRadius(14),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });
            Width = Math.Max(MinWidth, Math.Min(1160, SystemParameters.WorkArea.Width));
            Height = Math.Min(780, SystemParameters.WorkArea.Height);
            MinWidth = 900;
            MinHeight = 620;
            Background = BgWindow;
            Foreground = TextMain;
            FontFamily = RoundFont;
            FontSize = 13;
            RustCore.Initialize();
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            ApplyDarkThemeResources();
            BuildUi();
            if(!_cfg.SkipIntro) ShowIntro();
            TryAutoLogin();

            // Let the image settle before the wordmark and action appear.
            Loaded += (s, e) =>
            {
                Reveal(_pageHost, 0, 0, 260, 0);
                RevealCover();
                MaybeShowOnboardingTutorial();
            };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += (s, e) =>
            {
                if (!IsVisible || WindowState == WindowState.Minimized) return;
                RefreshSocialState(true);

                RefreshJoinPingAsync();
                UpdateChecklist();
                RefreshOpenUserProfileView();
                RefreshFriendsRoomCard();
            };
            Activated+=(s,e)=>{if(refreshGraphics!=null)refreshGraphics();};
            SetupTray();
            Closing+=(sender,args)=>{if(!exiting && _cfg.CloseToTray){args.Cancel=true;Hide();}};
            int ticks211=0;
            _timer.Tick+=(s,e)=>{if(IsVisible && WindowState!=WindowState.Minimized)CloudPoll();if(++ticks211%3==0)UpdateRpc();};
            UpdateRpc();
            _timer.Start();
            var initUpd = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            initUpd.Tick += (s, e) => { initUpd.Stop(); CheckForUpdates(false); };
            initUpd.Start();

            RefreshJoinPingAsync();

            Closing += (s,e)=>{if(dismissGlass!=null)dismissGlass();};
            Closed += (s, e) =>
            {
                try { DismissTrayPanel();if(tray!=null)tray.Dispose();if(rpc!=null)rpc.Dispose();_timer.Stop(); } catch { }
                try { if (_pingOverlay != null) _pingOverlay.Close(); } catch { }
                DisposeMonitorServices();
                StopServer();
                _social.StopHub();
            };
        }

        private void ShowIntro()
        {
            var root=((Border)Content).Child as Grid;
            if(root==null || root.Children.OfType<ThemeIntro>().Any())return;
            var intro=new ThemeIntro(root,_coast,_cfg.UiTheme);
            WindowChrome.SetIsHitTestVisibleInChrome(intro,true);
            root.Children.Add(intro);
        }

        private sealed class ThemeIntro : FrameworkElement
        {
            private const double DurationSeconds = 1.90;
            private const int StreakCount = 190;
            private const int BeadCount = 30;
            private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
            private readonly Grid host;
            private readonly ImageBrush coast;
            private readonly DispatcherTimer deadline = new DispatcherTimer();
            private readonly bool winter;
            private readonly Color glint;
            private readonly Brush[] powder=new Brush[5];
            private readonly RadialGradientBrush halo=new RadialGradientBrush();
            private readonly Pen[] spark=new Pen[3];
            private readonly Geometry logo = Geometry.Parse("M8 22 H27 L35 61 L54 22 H73 L54 34 L68 29 L65 35 L51 42 L62 39 L43 77 H21 Z M77 22 H94 L76 77 H59 Z");
            private readonly Brush bgBrush;
            private readonly RadialGradientBrush vignetteBrush;
            private readonly LinearGradientBrush ink = new LinearGradientBrush { StartPoint=new Point(.15,0), EndPoint=new Point(.65,1) };
            private readonly RadialGradientBrush water = new RadialGradientBrush();
            private readonly Pen[] streaks = new Pen[4];
            private readonly Pen beadRimPen;
            private readonly Pen[] ripplePens0 = new Pen[33];
            private readonly Pen[] ripplePens1 = new Pen[33];
            private readonly Pen[] ripplePens2 = new Pen[33];
            private readonly Pen[] logoRingPens = new Pen[33];
            private readonly double[] rainSeeds = new double[StreakCount * 4];
            private readonly RainStreakOut[] streaksOut = new RainStreakOut[StreakCount];
            private readonly RainBeadOut[] beadsOut = new RainBeadOut[BeadCount];
            private double time;
            private bool done;
            private Window owner;

            readonly int scene;
            public ThemeIntro(Grid parent, ImageSource image, string themeName)

            {
                scene=Array.IndexOf(Themes,themeName);
                bool isWinter = string.Equals(themeName, "Новогодняя", StringComparison.OrdinalIgnoreCase);

                bool isViceSunset = string.Equals(themeName, "Vice Sunset", StringComparison.OrdinalIgnoreCase);
                bool isZexm = string.Equals(themeName, "Obsidian", StringComparison.OrdinalIgnoreCase);
                winter = isWinter;
                if(!winter)RustCore.Initialize();
                bgBrush=BgWindow;
                var accent=winter?AccentGreen:Primary;
                glint=BlendInk(accent,Brushes.White,.62);
                var glow=BlendInk(BgCard,accent,winter?.32:.48);
                var edge=BlendInk(BgWindow,Brushes.Black,.43);
                edge.A=247;glow.A=163;
                halo.GradientStops.Add(new GradientStop(Ink(accent,76),0));
                halo.GradientStops.Add(new GradientStop(Ink(accent,0),1));
                halo.Freeze();
                for(int n=0;n<powder.Length;n++){
                    var col=glint;col.A=(byte)(62+46*n);
                    powder[n]=new SolidColorBrush(col);powder[n].Freeze();
                }
                for(int n=0;n<spark.Length;n++){
                    spark[n]=new Pen(n==0?AccentWarn:n==1?Primary:Brushes.White,1.3);
                    spark[n].Freeze();
                }
                host = parent; ClipToBounds = true; Panel.SetZIndex(this, int.MaxValue);
                if (image != null)
                {
                    coast = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left };
                    coast.Freeze();
                }
                vignetteBrush = new RadialGradientBrush(glow,edge) { RadiusX = .72, RadiusY = .69 };
                vignetteBrush.Freeze();
                ink.GradientStops.Add(new GradientStop(winter || isViceSunset ? Ink(AccentWarn) : isZexm ? BlendInk(AccentCoral, Brushes.White, .25) : glint, 0));
                ink.GradientStops.Add(new GradientStop(winter ? Ink(Primary) : isViceSunset ? Ink(AccentCoral) : Ink(Primary), .56));
                ink.GradientStops.Add(new GradientStop(winter ? Color.FromRgb(183,16,52) : isViceSunset ? Color.FromRgb(255,69,133) : isZexm ? Color.FromRgb(148,148,148) : BlendInk(Primary,BgCard,.42), 1));
                ink.Freeze();logo.Freeze();
                water.GradientOrigin = new Point(.34, .18);
                water.GradientStops.Add(new GradientStop(glint, 0));
                water.GradientStops.Add(new GradientStop(Ink(BgInput,155), .42));
                water.GradientStops.Add(new GradientStop(Ink(BgWindow,210), .79));
                water.GradientStops.Add(new GradientStop(Ink(Primary,220), .96));
                water.GradientStops.Add(new GradientStop(Colors.White, 1)); water.Freeze();
                beadRimPen = MakeFrozenLightPen(0.8, 1.1);
                for (int q = 0; q <= 32; q++)
                {
                    double a = q / 32.0;
                    ripplePens0[q] = MakeFrozenLightPen(a, 1.4);
                    ripplePens1[q] = MakeFrozenLightPen(a, 2.1);
                    ripplePens2[q] = MakeFrozenLightPen(a, 2.8);
                    logoRingPens[q] = MakeFrozenLightPen(a, 5.0);
                }
                var random = new Random(341);
                for (int j = 0; j < 4; j++)
                {
                    var b = new LinearGradientBrush(Colors.Transparent, Color.FromArgb((byte)(40 + j * 23), glint.R, glint.G, glint.B), 90);
                    b.Freeze();
                    streaks[j] = new Pen(b, .7 + .4 * j);
                    streaks[j].Freeze();
                }
                for (int k = 0; k < StreakCount; k++)
                    for (int j = 0; j < 4; j++)
                        rainSeeds[k * 4 + j] = random.NextDouble();
                Loaded += Start;
                Unloaded += (o, e) => Finish();
                MouseLeftButtonDown += (o, e) => { e.Handled = true; Finish(); };
                deadline.Interval = TimeSpan.FromSeconds(DurationSeconds);
                deadline.Tick += (o, e) => Finish();
            }

            private Pen MakeFrozenLightPen(double alpha, double width)
            {
                var brush = new SolidColorBrush(Color.FromArgb((byte)(Math.Min(1, Math.Max(0, alpha)) * 255), glint.R, glint.G, glint.B));
                brush.Freeze();
                var pen = new Pen(brush, width);
                pen.Freeze();
                return pen;
            }

            private static int QuantizeAlpha(double alpha)
            {
                int q = (int)Math.Round(Math.Min(1.0, Math.Max(0.0, alpha)) * 32.0);
                return q < 0 ? 0 : (q > 32 ? 32 : q);
            }

            private void Start(object sender, RoutedEventArgs e)
            {
                if (done || watch.IsRunning) return;
                watch.Start(); deadline.Start();
                CompositionTarget.Rendering += Tick;
                owner = Window.GetWindow(this); if (owner != null) owner.PreviewKeyDown += Skip;
            }

            private void Skip(object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; Finish(); }
            }

            private void Tick(object sender, EventArgs args)
            {
                time = watch.Elapsed.TotalSeconds;
                if (time >= DurationSeconds) { Finish(); return; }
                Opacity = 1 - Smooth((time - 1.68) / .22);
                InvalidateVisual();
            }

            private void Finish()
            {
                if (done) return;
                done = true; deadline.Stop(); watch.Stop();
                CompositionTarget.Rendering -= Tick;
                if (owner != null) owner.PreviewKeyDown -= Skip; owner = null;
                if (host.Children.Contains(this)) host.Children.Remove(this);
            }

            private static double Smooth(double x) { x = Math.Min(1, Math.Max(0, x)); return x * x * (3 - 2 * x); }

            private void Bead(DrawingContext dc, Point center, double r, double stretch)
            {
                dc.DrawEllipse(water, beadRimPen, center, r, r * stretch);
                dc.DrawEllipse(Brushes.White, null, new Point(center.X - r * .36, center.Y - r * stretch * .52), r * .17, r * .085 * stretch);
            }

            private static double Wrap(double v,double size)
            {
                return v-size*Math.Floor(v/size);
            }

            private void Blizzard(DrawingContext dc,double w,double h,double t)
            {
                double scale=Math.Min(w/900,h/620);
                var center=new Point(w*.5,h*.5);
                double reveal=Smooth((t-.25)/.71);
                dc.DrawEllipse(halo,null,center,scale*(150+170*reveal),scale*225);
                // Three depths of wind-driven snow. Nearby flakes cross in front of the mark.
                for(int layer=0;layer<3;layer++)
                {
                    if(layer==2){
                        double zoom=scale*(1.85+.57*reveal+.13*Math.Sin(Math.PI*reveal));
                        dc.PushOpacity(reveal);
                        dc.PushTransform(new TranslateTransform(center.X,center.Y+24*(1-reveal)));
                        dc.PushTransform(new ScaleTransform(zoom,zoom));
                        dc.PushTransform(new TranslateTransform(-51,-49.5));
                        dc.DrawGeometry(ink,null,logo);
                        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
                    }
                    int count=layer==0?190:layer==1?140:60;
                    for(int k=0;k<count;k++){
                        int b=((k+layer*47)%StreakCount)*4;
                        double phase=rainSeeds[b]*6.283+layer*1.7;
                        double depth=.45+.52*layer+.35*rainSeeds[b+1];
                        double wind=300*t+66*Math.Sin(t*4.1)+24*Math.Sin(t*6+phase);
                        double x=Wrap(rainSeeds[b+2]*(w+24)+depth*wind+layer*193,w+24)-12;
                        double y=Wrap(rainSeeds[b+3]*(h+24)+depth*(210*t+25*Math.Sin(phase+3*t))+layer*131,h+24)-12;
                        double r=depth*(.8+1.55*rainSeeds[b]);
                        var point=new Point(x,y);
                        dc.DrawEllipse(powder[layer+(k%3)],null,point,r,r);
                        if(layer==2 && k%7==0){
                            double a=r*(1.5+.7*Math.Sin(phase+6*t));
                            var pen=spark[(k/7)%3];
                            dc.DrawLine(pen,new Point(x-a,y),new Point(x+a,y));
                            dc.DrawLine(pen,new Point(x,y-a),new Point(x,y+a));
                        }
                    }
                }
            }

            DrawingGroup landscape;
            void DrawLandscape(DrawingContext dc,double w,double h,double t){
                if(landscape==null){
                    landscape=new DrawingGroup();
                    using(var g=landscape.Open())PaintLandscape(g,scene);
                    landscape.Freeze();
                }
                dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
                double scale=Math.Max(w/1200,h/800)*(1+.025*Math.Exp(-1.35*t));
                dc.PushTransform(new TranslateTransform((w-1200*scale)/2,(h-800*scale)/2));
                dc.PushTransform(new ScaleTransform(scale,scale));
                dc.DrawDrawing(landscape);
                dc.Pop();dc.Pop();dc.Pop();
                dc.DrawRectangle(new RadialGradientBrush(Ink(BgWindow,136),Ink(BgWindow,0)){RadiusX=.32,RadiusY=.38},null,new Rect(0,0,w,h));
            }
            static void PaintLandscape(DrawingContext g,int kind){
                bool mono=kind==0,beach=kind==2,sea=kind==3,jungle=kind==4,city=kind==5;
                Brush mid=mono?Primary:beach?AccentCoral:sea?Primary:jungle?AccentGreen:city?Primary:AccentCoral;
                Brush light=mono?Brushes.White:beach?AccentWarn:sea?AccentGreen:jungle?AccentWarn:city?AccentCoral:AccentWarn;
                Func<double,Brush> shade=f=>new SolidColorBrush(BlendInk(BgWindow,mid,f));
                Action<Brush,string> shape=(b,path)=>g.DrawGeometry(b,null,Geometry.Parse(path));
                var rand=new Random(193+kind);if(kind==1){
                    var skyWinter=new LinearGradientBrush(Color.FromRgb(4,22,31),Color.FromRgb(37,131,105),90);
                    g.DrawRectangle(skyWinter,null,new Rect(0,0,1200,800));
                    g.DrawEllipse(new RadialGradientBrush(Ink(AccentWarn,115),Ink(AccentWarn,0)),null,new Point(875,199),310,310);
                    g.DrawEllipse(new LinearGradientBrush(Colors.Ivory,Ink(AccentWarn),90),null,new Point(875,199),89,89);
                    shape(Hex("#164340"),"M0 470 L189 239 265 340 423 214 604 441 835 307 911 340 1098 211 1200 323 V800 H0Z");
                    shape(Hex("#91BEBC"),"M98 350 L189 239 258 331 187 288 163 317 157 302Z M327 291 L423 214 522 338 417 263 397 284 398 260Z M979 293 L1098 211 1200 323 1092 253 1068 272 1059 260Z");
                    for(int layer=0;layer<3;layer++){
                        double baseY=519+layer*102;
                        var fir=Hex(new[]{"#12483F","#0B332E","#061F21"}[layer]);
                        for(int i=0;i<37;i++){
                            double xx=i*34,hh=rand.Next(65,190)*(1+.55*layer);
                            if(layer>0 && xx>230 && xx<996)continue;
                            g.PushTransform(new TranslateTransform(xx,baseY));
                            g.PushTransform(new ScaleTransform(hh/200,hh/200));
                            shape(fir,"M0 -205 L-30 -128 -16 -133 -46 -67 -29 -72 -63 0 H63 L29 -72 46 -67 16 -133 30 -128Z");
                            shape(Hex("#8FBEB3"),"M0 -206 L-26 -137 -5 -152 18 -148Z");
                            if(layer==2)for(int j=0;j<16;j++){
                                double yy=rand.Next(12,151);
                                var pos=new Point((rand.NextDouble()-.5)*(200-yy)*.43,-yy);
                                var lamp=j%3==0?Primary:AccentWarn;
                                g.DrawEllipse(new RadialGradientBrush(Ink(lamp,176),Ink(lamp,0)),null,pos,9,9);
                                g.DrawEllipse(lamp,null,pos,1.8,1.8);
                            }
                            g.Pop();g.Pop();
                        }
                        g.DrawEllipse(new LinearGradientBrush(Color.FromRgb(154,201,194),Color.FromRgb(21,66,70),90),null,new Point(layer==1?980:205,baseY+138),1540,172);
                    }
                    return;
                }
                var sky=new LinearGradientBrush(Ink(BgWindow),BlendInk(mid,light,.28),90);
                sky.GradientStops.Add(new GradientStop(BlendInk(BgWindow,mid,.25),.27));
                sky.GradientStops.Add(new GradientStop(BlendInk(mid,light,.26),.68));
                g.DrawRectangle(sky,null,new Rect(0,0,1200,800));
                
                for(int i=0;i<115;i++)g.DrawEllipse(new SolidColorBrush(Ink(light,(byte)rand.Next(45,180))),null,new Point(rand.Next(1200),rand.Next(340)),1.3,1.3);
                double x=sea||city?285:905,y=beach?362:240,r=mono?148:city?99:135;
                g.DrawEllipse(new RadialGradientBrush(Ink(light,102),Ink(light,0)),null,new Point(x,y),r*2.3,r*2.3);
                g.DrawEllipse(new LinearGradientBrush(Ink(light),BlendInk(mid,light,.25),90),null,new Point(x,y),r,r);
                if(mono||city)g.DrawEllipse(mono?BgWindow:shade(.18),null,new Point(x-18,y-12),r-8,r-8);
                if(mono){
                    shape(shade(.34),"M0 440 L190 300 312 390 410 345 544 462 735 320 830 426 1030 270 1200 407 V800 H0Z");
                    shape(shade(.15),"M0 260 L185 384 267 367 525 540 780 475 1030 316 1200 415 V800 H0Z");
                    shape(shade(.58),"M1030 316 L859 465 946 451 939 470 1048 412 1016 402Z");
                    shape(BgWindow,"M0 350 L265 520 503 590 812 532 1200 349 V800 H0Z");
                    shape(shade(.26),"M730 535 L585 592 683 629 384 800 H568 L729 623 612 591Z");
                    return;
                }
                if(kind==6){
                    shape(shade(.36),"M0 410 L265 402 300 300 420 300 455 440 690 470 740 352 795 352 820 474 1200 399 V800 H0Z");
                    shape(shade(.14),"M0 190 H160 L184 281 224 295 244 421 417 526 718 554 988 430 1025 296 H1200 V800 H0Z");
                    shape(BgWindow,"M0 289 L130 383 155 477 470 587 707 587 1064 447 1106 346 H1200 V800 H0Z");
                    shape(shade(.16),"M590 575 L333 800 H920 L616 575Z");
                    shape(light,"M602 578 L585 800 H591Z M607 578 L620 800 H627Z");
                    return;
                }
                if(city||beach){
                    for(int i=0;i<48;i++){
                        int top=rand.Next(city?285:407,526);
                        g.DrawRectangle(shade(.13),null,new Rect(i*25,top,26,550-top));
                        for(int k=top+8;k<535;k+=13)if(rand.Next(3)==1)g.DrawRectangle(light,null,new Rect(i*25+5,k,5,2));
                    }
                }
                if(jungle){
                    shape(shade(.27),"M0 150 Q122 157 211 346 T536 472 Q625 372 852 423 T1200 212 V600 H0Z");
                    shape(shade(.12),"M0 302 Q143 232 348 469 T870 459 Q990 311 1200 321 V600 H0Z");
                }
                g.DrawRectangle(new LinearGradientBrush(BlendInk(BgWindow,mid,.38),Ink(BgWindow),90),null,new Rect(0,535,1200,265));
                for(int i=0;i<190;i++){
                    double v=rand.NextDouble(),xx=x+(rand.NextDouble()-.5)*(105+v*280);
                    g.DrawRectangle(new SolidColorBrush(Ink(light,(byte)rand.Next(22,124))),null,new Rect(xx,538+240*v,rand.Next(4,37),1+v*2));
                }
                if(city){
                    var cable=new Pen(shade(.06),6);
                    g.DrawGeometry(null,cable,Geometry.Parse("M0 399 Q220 492 386 494 Q754 513 970 235 Q1072 355 1200 386"));
                    g.DrawRectangle(BgWindow,null,new Rect(0,493,1200,18));
                    for(int i=0;i<1200;i+=24)g.DrawEllipse(light,null,new Point(i,493),2,2);
                    shape(BgWindow,"M945 655 L957 213 H983 L996 655Z M163 578 L170 364 H183 L190 578Z");
                }else if(sea){
                    shape(shade(.11),"M730 568 L866 486 1032 469 1200 380 V800 H1030Z");
                    shape(BgWindow,"M938 495 L956 259 H994 L1013 495Z M938 251 H1013 V268 H938Z M934 214 L975 184 1018 214Z");
                    g.DrawRectangle(light,null,new Rect(953,217,44,31));
                    shape(new SolidColorBrush(Ink(light,53)),"M953 220 L0 98 V363 L953 245Z");
                    for(int i=0;i<4;i++){
                        g.PushTransform(new TranslateTransform(-i*42,610+i*52));
                        shape(shade(.19-i*.05),"M0 0 Q120 -75 310 0 T680 0 T1080 0 T1500 0 V250 H0Z");g.Pop();
                    }
                }else{
                    shape(BgWindow,"M0 595 Q164 580 305 702 T743 786 L1200 622 V800 H0Z");
                    for(int i=0;i<2;i++){
                        g.PushTransform(new TranslateTransform(i==0?150:1090,i==0?166:355));
                        g.PushTransform(new ScaleTransform(i==0?1:-.72,i==0?1:.72));
                        shape(BgWindow,"M-9 0 Q34 163 -101 562 H-32 Q66 200 7 0Z");
                        for(int j=0;j<10;j++){
                            g.PushTransform(new RotateTransform(j*33-143));
                            shape(BgWindow,"M0 0 Q110 -91 244 42 Q176 1 132 5 L98 -8 111 7 Q54 -5 0 15Z");
                            g.Pop();
                        }
                        g.Pop();g.Pop();
                    }
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                double w = ActualWidth, h = ActualHeight, t = time;
                if (w < 4 || h < 4) return;
                var rect = new Rect(0, 0, w, h);
                dc.DrawRectangle(bgBrush, null, rect);
                dc.PushOpacity(.16);
                if (coast != null) dc.DrawRectangle(coast, null, rect);
                dc.Pop();
                dc.DrawRectangle(vignetteBrush, null, rect);
                if(scene<7){
                    DrawLandscape(dc,w,h,t);
                }
                if(scene>=7){
                    DrawEdition(dc,w,h,scene,t);
                    dc.DrawRectangle(new RadialGradientBrush(Ink(BgWindow,170), Ink(BgWindow,16)),null,rect);
                }


                if(winter){Blizzard(dc,w,h,t);return;}
                RainFrameOut frame;
                bool usedRust = RustCore.ComputeRainFrame(w, h, t, rainSeeds, StreakCount, streaksOut, beadsOut, BeadCount, out frame);
                if (usedRust)
                {
                    dc.PushOpacity(frame.RainOpacity);
                    for (int k = 0; k < StreakCount; k++)
                    {
                        var st = streaksOut[k];
                        dc.DrawLine(streaks[st.PenIdx], new Point(st.X1, st.Y1), new Point(st.X2, st.Y2));
                    }
                    dc.Pop();

                    dc.PushTransform(new TranslateTransform(w / 2, h / 2));
                    dc.PushTransform(new ScaleTransform(frame.Scale, frame.Scale));
                    if (frame.DropActive != 0)
                    {
                        Bead(dc, new Point(frame.DropX, frame.DropY), frame.DropR, frame.DropStretch);
                    }
                    else if (frame.SplashActive != 0)
                    {
                        double r0 = frame.RippleRadius;
                        double r1 = frame.RippleRadius - 13.0;
                        double r2 = frame.RippleRadius - 26.0;
                        dc.DrawEllipse(null, ripplePens0[QuantizeAlpha(frame.SplashFade * 0.68)], new Point(), r0, r0);
                        dc.DrawEllipse(null, ripplePens1[QuantizeAlpha(frame.SplashFade * 0.50)], new Point(), r1, r1);
                        dc.DrawEllipse(null, ripplePens2[QuantizeAlpha(frame.SplashFade * 0.32)], new Point(), r2, r2);

                        dc.PushOpacity(frame.SplashFade);
                        for (int j = 0; j < BeadCount; j++)
                        {
                            var b = beadsOut[j];
                            Bead(dc, new Point(b.X, b.Y), b.R, b.Stretch);
                        }
                        dc.Pop();

                        dc.PushOpacity(frame.CenterBeadOpacity);
                        Bead(dc, new Point(), frame.CenterBeadR, 1);
                        dc.Pop();

                        double reveal = frame.LogoRevealR;
                        var mask = new EllipseGeometry(new Point(), reveal, reveal);
                        dc.PushClip(mask);
                        dc.PushTransform(new ScaleTransform(2.42, 2.42));
                        dc.PushTransform(new TranslateTransform(-51, -49.5));
                        dc.DrawGeometry(ink, null, logo);
                        dc.PushClip(logo);
                        dc.DrawEllipse(null, logoRingPens[QuantizeAlpha(frame.LogoRingAlpha)], new Point(51, 49.5), reveal / 2.42, reveal / 2.42);
                        dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
                    }
                    dc.Pop(); dc.Pop();
                    return;
                }

                // Pure C# fallback if native DLL is unavailable
                dc.PushOpacity(1 - Smooth((t - .91) / .42));
                for (int k = 0; k < StreakCount; k++)
                {
                    int b = k * 4;
                    double speed = 500 + rainSeeds[b + 2] * 950;
                    double y = (rainSeeds[b] * (h + 110) + speed * t) % (h + 110) - 55;
                    double x = rainSeeds[b + 1] * (w + 180) - y * .14;
                    double len = 8 + speed * .029 * rainSeeds[b + 3];
                    dc.DrawLine(streaks[(int)(rainSeeds[b + 2] * 4)], new Point(x + len * .14, y - len), new Point(x, y));
                }
                dc.Pop();
                double scale = Math.Min(w / 900, h / 620);
                dc.PushTransform(new TranslateTransform(w / 2, h / 2));
                dc.PushTransform(new ScaleTransform(scale, scale));
                double u = t - 1.0;
                if (u < 0)
                {
                    double q = Math.Max(0, 1 + u / .37);
                    if (q > 0) Bead(dc, new Point(52 * (1 - q), -390 * (1 - q * q)), 3 + 32 * q * q * q, 1.54 - .38 * q);
                }
                else
                {
                    double radius = 34 + 205 * (1 - Math.Exp(-5 * u));
                    double fade = 1 - Smooth(u / .62);
                    dc.DrawEllipse(null, ripplePens0[QuantizeAlpha(fade * 0.68)], new Point(), radius, radius);
                    dc.DrawEllipse(null, ripplePens1[QuantizeAlpha(fade * 0.50)], new Point(), radius - 13, radius - 13);
                    dc.DrawEllipse(null, ripplePens2[QuantizeAlpha(fade * 0.32)], new Point(), radius - 26, radius - 26);
                    dc.PushOpacity(fade);
                    for (int j = 0; j < BeadCount; j++)
                    {
                        double a = j * 2.4, dist = 30 + (150 + rainSeeds[j * 4 + 2] * 330) * u;
                        Bead(dc, new Point(Math.Cos(a) * dist, Math.Sin(a) * dist + 220 * u * u), 1 + rainSeeds[j * 4] * 4, 1.1);
                    }
                    dc.Pop();
                    dc.PushOpacity(1 - Smooth(u / .33));
                    Bead(dc, new Point(), 34 + 80 * Smooth(u / .28), 1);
                    dc.Pop();
                    double reveal = 2 + 143 * Smooth(u / .48);
                    var mask = new EllipseGeometry(new Point(), reveal, reveal);
                    dc.PushClip(mask);
                    dc.PushTransform(new ScaleTransform(2.42, 2.42));
                    dc.PushTransform(new TranslateTransform(-51, -49.5));
                    dc.DrawGeometry(ink, null, logo);
                    dc.PushClip(logo);
                    dc.DrawEllipse(null, logoRingPens[QuantizeAlpha(1 - Smooth(u / .49))], new Point(51, 49.5), reveal / 2.42, reveal / 2.42);
                    dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
                }
                dc.Pop(); dc.Pop();
            }
        }

        private void ApplyDarkThemeResources()
        {
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style TargetType='Button'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='#282E4A'/>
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
                            <Setter TargetName='state' Property='Background' Value='#20FFFFFF'/>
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
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.32'><DoubleAnimation.EasingFunction><BackEase Amplitude='0.52' EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.32'><DoubleAnimation.EasingFunction><BackEase Amplitude='0.52' EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='surface' Property='Opacity' Value='0.48'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='Feedback' TargetType='TextBlock'>
        <Style.Triggers>
            <Trigger Property='Text' Value=''>
                <Setter Property='Visibility' Value='Collapsed'/>
            </Trigger>
        </Style.Triggers>
    </Style>

    <Style TargetType='ProgressBar'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ProgressBar'>
                    <Grid>
                        <Border x:Name='PART_Track' CornerRadius='2' Background='{TemplateBinding Background}'/>
                        <Border x:Name='PART_Indicator' CornerRadius='2' HorizontalAlignment='Left' Background='{TemplateBinding Foreground}'/>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ScrollBar'>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ScrollBar'>
                    <DockPanel Background='{TemplateBinding Background}'>
                        <DockPanel.Resources>
                            <Style x:Key='Arrow' TargetType='RepeatButton'>
                                <Setter Property='Focusable' Value='False'/>
                                <Setter Property='Height' Value='16'/>
                                <Setter Property='Width' Value='16'/>
                                <Setter Property='Template'>
                                    <Setter.Value>
                                        <ControlTemplate TargetType='RepeatButton'>
                                            <Border Background='Transparent'>
                                                <Path x:Name='chevron' Stroke='#98A2C2' StrokeThickness='1.5'
                                                      HorizontalAlignment='Center' VerticalAlignment='Center'
                                                      Data='M0 4 L4 0 L8 4'/>
                                            </Border>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property='IsMouseOver' Value='True'>
                                                    <Setter TargetName='chevron' Property='Stroke' Value='#FFF7EB'/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Setter.Value>
                                </Setter>
                            </Style>
                        </DockPanel.Resources>
                        <RepeatButton x:Name='prev' Style='{StaticResource Arrow}' DockPanel.Dock='Top' Command='ScrollBar.LineUpCommand'/>
                        <RepeatButton x:Name='next' Style='{StaticResource Arrow}' DockPanel.Dock='Bottom' Command='ScrollBar.LineDownCommand'>
                            <RepeatButton.LayoutTransform><RotateTransform Angle='180'/></RepeatButton.LayoutTransform>
                        </RepeatButton>
                        <Track Name='PART_Track' IsDirectionReversed='True'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton x:Name='up' Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
                            </Track.DecreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='Thumb'>
                                            <Border Background='Transparent'>
                                                <Border x:Name='handle' CornerRadius='3' Background='#454D73' Margin='5'/>
                                            </Border>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property='IsMouseOver' Value='True'>
                                                    <Setter TargetName='handle' Property='Background' Value='#98A2C2'/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton x:Name='down' Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
                            </Track.IncreaseRepeatButton>
                        </Track>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='Orientation' Value='Horizontal'>
                            <Setter TargetName='prev' Property='DockPanel.Dock' Value='Left'/>
                            <Setter TargetName='next' Property='DockPanel.Dock' Value='Right'/>
                            <Setter TargetName='prev' Property='Command' Value='ScrollBar.LineLeftCommand'/>
                            <Setter TargetName='next' Property='Command' Value='ScrollBar.LineRightCommand'/>
                            <Setter TargetName='prev' Property='LayoutTransform'>
                                <Setter.Value><RotateTransform Angle='-90'/></Setter.Value>
                            </Setter>
                            <Setter TargetName='next' Property='LayoutTransform'>
                                <Setter.Value><RotateTransform Angle='90'/></Setter.Value>
                            </Setter>
                            <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
                            <Setter TargetName='up' Property='Command' Value='ScrollBar.PageLeftCommand'/>
                            <Setter TargetName='down' Property='Command' Value='ScrollBar.PageRightCommand'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
        <Style.Triggers>
            <Trigger Property='Orientation' Value='Vertical'><Setter Property='Width' Value='16'/></Trigger>
            <Trigger Property='Orientation' Value='Horizontal'><Setter Property='Height' Value='16'/></Trigger>
        </Style.Triggers>
    </Style>

    <Style TargetType='TextBox'>
        <Setter Property='Background' Value='#101426'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#424969'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#FFF7EB'/>
        <Setter Property='SelectionBrush' Value='#65EAD5'/>
        <Setter Property='Padding' Value='12,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='TextBox'>
                    <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10'>
                        <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#65EAD5'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='PasswordBox'>
        <Setter Property='Background' Value='#101426'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#424969'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='CaretBrush' Value='#FFF7EB'/>
        <Setter Property='Padding' Value='12,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='PasswordBox'>
                    <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10'>
                        <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='bd' Property='BorderBrush' Value='#65EAD5'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ComboBox'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='#101426'/>
        <Setter Property='BorderBrush' Value='#424969'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='10,5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBox'>
                    <Grid>
                        <ToggleButton x:Name='ToggleButton' Focusable='False'
                                      IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                                      ClickMode='Press'>
                            <ToggleButton.Template>
                                <ControlTemplate TargetType='ToggleButton'>
                                    <Border Background='#101426' BorderBrush='{Binding BorderBrush, RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderThickness='1' CornerRadius='10'>
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width='*'/>
                                                <ColumnDefinition Width='28'/>
                                            </Grid.ColumnDefinitions>
                                            <TextBlock Grid.Column='1' Text='▾' Foreground='#C3C9E2' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                                        </Grid>
                                    </Border>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <TextBox x:Name='PART_EditableTextBox' Visibility='Collapsed' Margin='1,1,32,1' Padding='6,0' VerticalContentAlignment='Center' BorderThickness='0' Background='Transparent' Foreground='{TemplateBinding Foreground}'/>
                        <ContentPresenter x:Name='selected211' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}'
                                          Margin='10,0,30,0' VerticalAlignment='Center' HorizontalAlignment='Left'/>
                        <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
                            <Border Background='#1C2139' BorderBrush='#3A4363' BorderThickness='1' CornerRadius='10'
                                    MinWidth='{TemplateBinding ActualWidth}' Margin='0,4,0,0' Padding='3'>
                                <ScrollViewer MaxHeight='220'>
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

                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ComboBoxItem'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Padding' Value='8,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBoxItem'>
                    <Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='4' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter Property='Foreground' Value='#65EAD5'/>
                        </Trigger>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#463755'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='CheckBox'>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='CheckBox'>
                    <DockPanel VerticalAlignment='Center' Background='Transparent'>
                        <Border x:Name='box' Width='18' Height='18' CornerRadius='4' Background='#101426' BorderBrush='#7382A2' BorderThickness='1' Margin='0,0,8,0'>
                            <Path x:Name='chk' Data='M0 4 L3.5 8 L10 0' Stroke='#0E1020' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                                  HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>
                        </Border>
                        <TextBlock Text='{TemplateBinding Content}' TextWrapping='Wrap' VerticalAlignment='Center'/>
                    </DockPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='box' Property='BorderBrush' Value='#65EAD5'/>
                        </Trigger>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='box' Property='Background' Value='#65EAD5'/>
                            <Setter TargetName='box' Property='BorderBrush' Value='#65EAD5'/>
                            <Setter TargetName='chk' Property='Visibility' Value='Visible'/>
                        </Trigger>

                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ListBox'>
        <Setter Property='Background' Value='#101426'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='BorderBrush' Value='#424969'/>
        <Setter Property='BorderThickness' Value='1'/>
    </Style>

    <Style TargetType='ListBoxItem'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='Foreground' Value='#FFF7EB'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ListBoxItem'>
                    <Border x:Name='bd' Background='Transparent' CornerRadius='5' Padding='{TemplateBinding Padding}' Margin='2'>
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#233F48'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='bd' Property='Background' Value='#50283E'/>
                            <Setter Property='Foreground' Value='#65EAD5'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
            var dict = (ResourceDictionary)XamlReader.Parse(GrayStyles(PaintTheme(xaml)));
            // Controls and popup content can override the inherited window font.
            foreach (var type in new[] { typeof(Button), typeof(TextBox), typeof(PasswordBox), typeof(ComboBox),
                typeof(ComboBoxItem), typeof(ListBox), typeof(ListBoxItem), typeof(CheckBox), typeof(ToolTip) })
            {
                var style = dict[type] as Style;
                if (style == null) dict[type] = style = new Style(type);
                style.Setters.Add(new Setter(Control.FontFamilyProperty, RoundFont));
            }
            Resources.MergedDictionaries.Add(dict);
            Resources.MergedDictionaries.Add(LiquidGlassEngine.BuildLiquidGlassControlsDictionary());
        }

        private void LoadConfig()
        {
            if (_cfgStore == null) _cfgStore = new AtomicConfigStore<LauncherConfig>(_cfgPath);
            var loadRes = _cfgStore.Load();
            if (loadRes.Corrupted)
            {
                string prompt = loadRes.BackupAvailable
                    ? ("Файл настроек повреждён (" + loadRes.Error + ").\n\nНайдена последняя рабочая резервная копия (.bak). Восстановить настройки из резервной копии?\n\nНажмите «Да» для восстановления или «Нет», чтобы продолжить со стандартными настройками (повреждённый файл не будет перезаписан до следующего изменения).")
                    : ("Файл настроек повреждён (" + loadRes.Error + "), а резервная копия отсутствует.\n\nПродолжить со стандартными настройками?");
                var ans = MessageBox.Show(prompt, "VISION — Восстановление настроек",
                    loadRes.BackupAvailable ? MessageBoxButton.YesNo : MessageBoxButton.OK, MessageBoxImage.Warning);
                if (loadRes.BackupAvailable && ans == MessageBoxResult.Yes)
                {
                    var restored = _cfgStore.RestoreFromBackup();
                    if (restored.LoadedFromPrimary && restored.Config != null)
                        _cfg = restored.Config;
                }
            }
            else if (loadRes.Config != null)
            {
                _cfg = loadRes.Config;
            }
            if(_cfg.SaveSlot<0||_cfg.SaveSlot>2)_cfg.SaveSlot=0;
            if (_cfg.HostMaxPlayers < 2 || _cfg.HostMaxPlayers > 10) _cfg.HostMaxPlayers = 4;
            if (string.IsNullOrWhiteSpace(_cfg.ProfileVisibility)) _cfg.ProfileVisibility = "local";
            if (_cfg.LastSessionParticipants == null) _cfg.LastSessionParticipants = new List<string>();
            ServerBookHelper.MigrateLegacyRecent(_cfg);
        }

        private void SaveConfig()
        {
            if (_cfgStore == null) _cfgStore = new AtomicConfigStore<LauncherConfig>(_cfgPath);
            _cfg.HostMaxPlayers = Math.Max(2, Math.Min(10, _cfg.HostMaxPlayers));
            var res = _cfgStore.Save(_cfg);
            if (!res.Ok)
            {
                StructuredLogger.Error("Config", "Failed to save config: " + res.Error);
                if (_updStatusText != null)
                {
                    _updStatusText.Foreground = AccentCoral;
                    _updStatusText.Text = "Ошибка сохранения настроек: " + StreamerPrivacyService.SanitizeForLogs(res.Error);
                }
            }
        }

        /// <summary>
        /// Automatically finds VODKA (vodka.exe), app.skuza.vodka Data/Cache, and GTA VI (game_scarlett_master.exe)
        /// on ANY user's PC without hardcoded usernames!
        /// </summary>
        private string AutoDetectPaths(bool forceOverwrite)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roamApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string vodkaAppDir = Path.Combine(roamApp, "app.skuza.vodka");
            string vodkaCfgJson = Path.Combine(vodkaAppDir, "launcher-config.json");

            string foundVodka = "";
            string foundGame = "";
            string foundData = Directory.Exists(vodkaAppDir) ? vodkaAppDir : "";

            // 0. Prefer Vodka Continued (primary fork) if installed on PC
            var continuedCandidates = new List<string>
            {
                Path.Combine(localApp, "VODKA-Continued"),
                Path.Combine(userProf, "Downloads", "VODKA-Continued"),
                Path.Combine(userProf, "Desktop", "VODKA-Continued"),
                Path.Combine(_rootDir, "VODKA-Continued"),
                Path.Combine(localApp, "VODKA")
            };
            foreach (var c in continuedCandidates)
            {
                if (File.Exists(Path.Combine(c, "vodka-continued.exe"))) { foundVodka = c; break; }
            }

            // 1. Read VODKA's own launcher-config.json (works on any user's PC where VODKA was configured!)
            try
            {
                if (File.Exists(vodkaCfgJson))
                {
                    var doc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vodkaCfgJson, Encoding.UTF8));
                    if (doc != null && doc.ContainsKey("paths") && doc["paths"] is Dictionary<string, object>)
                    {
                        var paths = (Dictionary<string, object>)doc["paths"];
                        Func<string, string> gp = k => paths.ContainsKey(k) && paths[k] != null ? paths[k].ToString() : "";
                        string larpExe = gp("larpExe");
                        if (string.IsNullOrEmpty(foundVodka) && !string.IsNullOrWhiteSpace(larpExe) && File.Exists(larpExe) && IsVodkaExe(larpExe))
                            foundVodka = Path.GetDirectoryName(larpExe);
                        string gDir = gp("gameDir");
                        if (!string.IsNullOrWhiteSpace(gDir) && File.Exists(Path.Combine(gDir, "game_scarlett_master.exe")))
                            foundGame = gDir;
                        string dDir = gp("dataDir");
                        if (!string.IsNullOrWhiteSpace(dDir) && Directory.Exists(dDir))
                            foundData = Path.GetDirectoryName(dDir.TrimEnd('\\', '/'));
                    }
                }
            }
            catch { }

            // 2. Check standard VODKA install locations
            if (string.IsNullOrEmpty(foundVodka))
            {
                var vodkaCandidates = new List<string>
                {
                    Path.Combine(localApp, "VODKA-Continued"),
                    Path.Combine(localApp, "VODKA"),
                    Path.Combine(userProf, "Downloads", "VODKA-Continued"),
                    Path.Combine(userProf, "Downloads", "VODKA"),
                    Path.Combine(userProf, "Desktop", "VODKA-Continued"),
                    Path.Combine(userProf, "Desktop", "VODKA"),
                    Path.Combine(_rootDir, "VODKA-Continued"),
                    Path.Combine(_rootDir, "VODKA")
                };
                // Also check immediate subfolders of Downloads
                string dl = Path.Combine(userProf, "Downloads");
                if (Directory.Exists(dl))
                {
                    try { foreach (var d in Directory.GetDirectories(dl)) vodkaCandidates.Add(d); } catch { }
                }
                foreach (var c in vodkaCandidates)
                {
                    if (File.Exists(Path.Combine(c, "vodka-continued.exe")) || File.Exists(Path.Combine(c, "vodka.exe"))) { foundVodka = c; break; }
                }
            }

            // 3. Fallback search for GTA VI game_scarlett_master.exe on common drives
            if (string.IsNullOrEmpty(foundGame))
            {
                var searchRoots = new List<string> { Path.Combine(userProf, "Downloads") };
                foreach (var drv in DriveInfo.GetDrives())
                {
                    if (!drv.IsReady || drv.DriveType != DriveType.Fixed) continue;
                    searchRoots.Add(drv.RootDirectory.FullName);
                    string g = Path.Combine(drv.RootDirectory.FullName, "Games");
                    if (Directory.Exists(g)) searchRoots.Add(g);
                }
                foreach (var sr in searchRoots)
                {
                    if (!string.IsNullOrEmpty(foundGame)) break;
                    try
                    {
                        if (File.Exists(Path.Combine(sr, "game_scarlett_master.exe"))) { foundGame = sr; break; }
                        foreach (var sub in Directory.GetDirectories(sr))
                        {
                            if (File.Exists(Path.Combine(sub, "game_scarlett_master.exe"))) { foundGame = sub; break; }
                        }
                    }
                    catch { }
                }
            }

            if (string.IsNullOrEmpty(foundData))
                foundData = vodkaAppDir;

            bool changed = false;
            if ((forceOverwrite || string.IsNullOrWhiteSpace(_cfg.VodkaDir) || string.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir))) && !string.IsNullOrEmpty(foundVodka))
            {
                _cfg.VodkaDir = foundVodka; changed = true;
            }
            if ((forceOverwrite || string.IsNullOrWhiteSpace(_cfg.GameDir) || !File.Exists(Path.Combine(_cfg.GameDir, "game_scarlett_master.exe"))) && !string.IsNullOrEmpty(foundGame))
            {
                _cfg.GameDir = foundGame; changed = true;
            }
            if ((forceOverwrite || string.IsNullOrWhiteSpace(_cfg.AppDataDir)) && !string.IsNullOrEmpty(foundData))
            {
                _cfg.AppDataDir = foundData; changed = true;
            }
            if (changed) SaveConfig();

            return "Fork: " + (string.IsNullOrEmpty(_cfg.VodkaDir) ? "—" : _cfg.VodkaDir) +
                   " | GTA VI: " + (string.IsNullOrEmpty(_cfg.GameDir) ? "—" : _cfg.GameDir);
        }

        internal static bool IsVodkaContinuedExe(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return false;
            return string.Equals(Path.GetFileName(exePath), "vodka-continued.exe", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsClassicVodkaExe(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return false;
            return string.Equals(Path.GetFileName(exePath), "vodka.exe", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsVodkaExe(string exePath)
        {
            return IsVodkaContinuedExe(exePath) || IsClassicVodkaExe(exePath);
        }

        internal static string GetCoreId(string exePath)
        {
            if (IsVodkaContinuedExe(exePath)) return "vodka-continued";
            if (IsClassicVodkaExe(exePath)) return "vodka";
            if (!string.IsNullOrWhiteSpace(exePath) && Path.GetFileName(exePath).IndexOf("friendzone", StringComparison.OrdinalIgnoreCase) >= 0)
                return "friendzone";
            return "other";
        }

        internal static string GetCoreDisplayName(string exePath)
        {
            string id = GetCoreId(exePath);
            if (id == "vodka-continued") return "VODKA Continued";
            if (id == "vodka") return "VODKA";
            if (id == "friendzone") return "Friendzone";
            return string.IsNullOrWhiteSpace(exePath) ? "—" : Path.GetFileNameWithoutExtension(exePath);
        }

        private string GetIsolatedCoreCacheDir(string forkExe)
        {
            string coreId = GetCoreId(forkExe);
            string cacheDir = Path.Combine(_dataDir, "cores", coreId, "cache");
            try { Directory.CreateDirectory(cacheDir); } catch { }
            return cacheDir;
        }

        private bool IsVodkaConfigMatchingCore(Dictionary<string, object> vdoc, string forkExe)
        {
            if (vdoc == null || string.IsNullOrWhiteSpace(forkExe)) return false;
            try
            {
                if (vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                {
                    var vp = (Dictionary<string, object>)vdoc["paths"];
                    if (vp.ContainsKey("larpExe") && vp["larpExe"] != null)
                    {
                        string cfgExe = vp["larpExe"].ToString().Trim();
                        if (!string.IsNullOrEmpty(cfgExe))
                            return string.Equals(GetCoreId(cfgExe), GetCoreId(forkExe), StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            return IsClassicVodkaExe(forkExe);
        }

        private void ApplyIsolatedCoreEnv(ProcessStartInfo psi, string forkExe)
        {
            string forkDir = Path.GetDirectoryName(forkExe) ?? _rootDir;
            psi.EnvironmentVariables["LARP_DATA_DIR"] = Path.Combine(_cfg.AppDataDir, "data");
            // Strictly isolate PSO/DXIL shader cache per core so vodka.exe and vodka-continued.exe never corrupt each other
            psi.EnvironmentVariables["LARP_CACHE_DIR"] = GetIsolatedCoreCacheDir(forkExe);
            psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(forkDir, "dlss");
            psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(forkDir, "streamline");
            if (Directory.Exists(Path.Combine(forkDir, "fsr")))
                psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(forkDir, "fsr");
            if (Directory.Exists(Path.Combine(forkDir, "xess")))
                psi.EnvironmentVariables["LARP_XESS_PATH"] = Path.Combine(forkDir, "xess");
            if (Directory.Exists(Path.Combine(forkDir, "shader-replace")))
                psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = Path.Combine(forkDir, "shader-replace");
            else if (psi.EnvironmentVariables.ContainsKey("LARP_SHADER_REPLACE"))
                psi.EnvironmentVariables.Remove("LARP_SHADER_REPLACE");
            if (File.Exists(Path.Combine(forkDir, "bindings.ini")))
                psi.EnvironmentVariables["LARP_BINDINGS"] = Path.Combine(forkDir, "bindings.ini");
            psi.EnvironmentVariables["LARP_MODS_DIR"] = GetActiveModsDir();
        }

        private string CheckConflictingCoreRunning(string forkExe)
        {
            string myId = GetCoreId(forkExe);
            string[] checkProcs = myId == "vodka-continued" ? new[] { "vodka" }
                                : (myId == "vodka" ? new[] { "vodka-continued" } : new string[0]);
            foreach (string pn in checkProcs)
            {
                try
                {
                    if (Process.GetProcessesByName(pn).Length > 0)
                        return pn + ".exe";
                }
                catch { }
            }
            return null;
        }

        private static string FindForkExe(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            string trimmed = dir.Trim().Trim('"');
            if (File.Exists(trimmed))
            {
                string fn = Path.GetFileName(trimmed).ToLowerInvariant();
                if (fn == "vodka-continued.exe" || fn == "vodka.exe" || fn == "friendzone.exe")
                    return trimmed;
            }
            if (!Directory.Exists(trimmed)) return "";
            string folderLow = Path.GetFileName(trimmed.TrimEnd('\\', '/')).ToLowerInvariant();
            string[] names;
            if (folderLow.Contains("friendzone"))
                names = new[] { "friendzone.exe", "vodka-continued.exe", "vodka.exe" };
            else if (folderLow.Contains("vodka") && !folderLow.Contains("continued"))
                names = new[] { "vodka.exe", "vodka-continued.exe", "friendzone.exe" };
            else
                names = new[] { "vodka-continued.exe", "vodka.exe", "friendzone.exe" };

            foreach (string n in names)
            {
                string p1 = Path.Combine(trimmed, n);
                if (File.Exists(p1)) return p1;
                string p2 = Path.Combine(trimmed, "bin", n);
                if (File.Exists(p2)) return p2;
                string p3 = Path.Combine(trimmed, "target", "release", n);
                if (File.Exists(p3)) return p3;
            }
            try
            {
                foreach (string sub in Directory.GetDirectories(trimmed))
                {
                    foreach (string n in names)
                    {
                        string ps = Path.Combine(sub, n);
                        if (File.Exists(ps)) return ps;
                        string psb = Path.Combine(sub, "bin", n);
                        if (File.Exists(psb)) return psb;
                    }
                }
            }
            catch { }
            return "";
        }

        private string GetActiveModsDir()
        {
            if (_cfg != null && !string.IsNullOrWhiteSpace(_cfg.CustomModsDir))
            {
                string custom = _cfg.CustomModsDir.Trim();
                try { Directory.CreateDirectory(custom); return custom; } catch { }
            }
            string exe = FindForkExe(_cfg.VodkaDir);
            string baseDir = !string.IsNullOrEmpty(exe) ? Path.GetDirectoryName(exe) : _rootDir;
            string mdir = Path.Combine(baseDir, "mods");
            try { Directory.CreateDirectory(mdir); } catch { }
            return mdir;
        }

        private string AutoDetectVodkaContinued()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var cands = new List<string>
            {
                Path.Combine(localApp, "VODKA-Continued"),
                Path.Combine(userProf, "Downloads", "VODKA-Continued"),
                Path.Combine(userProf, "Desktop", "VODKA-Continued"),
                Path.Combine(_rootDir, "VODKA-Continued"),
                Path.Combine(localApp, "VODKA")
            };
            string forksDir = Path.Combine(_dataDir, "forks", "VODKA Continued");
            if (Directory.Exists(forksDir))
            {
                try { foreach (var d in Directory.GetDirectories(forksDir)) cands.Add(d); } catch { }
            }
            string dl = Path.Combine(userProf, "Downloads");
            if (Directory.Exists(dl))
            {
                try { foreach (var d in Directory.GetDirectories(dl)) cands.Add(d); } catch { }
            }
            foreach (var c in cands)
            {
                if (File.Exists(Path.Combine(c, "vodka-continued.exe"))) return c;
            }
            return "";
        }

        private string AutoDetectVodka()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roamApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string found = "";
            string vodkaAppDir = Path.Combine(roamApp, "app.skuza.vodka");
            string vodkaCfgJson = Path.Combine(vodkaAppDir, "launcher-config.json");
            try
            {
                if (File.Exists(vodkaCfgJson))
                {
                    var doc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vodkaCfgJson, Encoding.UTF8));
                    if (doc != null && doc.ContainsKey("paths") && doc["paths"] is Dictionary<string, object>)
                    {
                        var paths = (Dictionary<string, object>)doc["paths"];
                        if (paths.ContainsKey("larpExe") && paths["larpExe"] != null)
                        {
                            string p = paths["larpExe"].ToString();
                            if (File.Exists(p) && IsClassicVodkaExe(p))
                                found = Path.GetDirectoryName(p);
                        }
                    }
                }
            }
            catch { }
            if (string.IsNullOrEmpty(found))
            {
                string[] cands = {
                    Path.Combine(localApp, "VODKA"),
                    Path.Combine(userProf, "Downloads", "VODKA"),
                    Path.Combine(userProf, "Desktop", "VODKA")
                };
                foreach (var c in cands)
                    if (File.Exists(Path.Combine(c, "vodka.exe"))) { found = c; break; }
            }
            if (!string.IsNullOrEmpty(found))
            {
                _cfg.VodkaDir = found;
                if (Directory.Exists(vodkaAppDir)) _cfg.AppDataDir = vodkaAppDir;
                SaveConfig();
            }
            return found;
        }

        private static string DetectRadminIp()
        {
            string fallback = "";
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("26.") || ni.Name.IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0)
                            return ip;
                        if (string.IsNullOrEmpty(fallback) && (ip.StartsWith("192.168.") || ip.StartsWith("10.")))
                            fallback = ip;
                    }
                }
            }
            catch { }
            return string.IsNullOrEmpty(fallback) ? "127.0.0.1" : fallback;
        }

        private static bool IsAllowedRadminOrLanIp(string ip)
        {
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr) || addr.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = addr.GetAddressBytes();
            return b[0] == 26 || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || b[0] == 127 || b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
        }

        private readonly BitmapSource _coast=LoadEmbeddedImage("vice-sunset.jpg");
        private readonly BitmapSource _duoArt=LoadEmbeddedImage("coast-pair.png");
        private readonly List<FrameworkElement> _coverLayers = new List<FrameworkElement>();

        private static Brush Sunset()
        {
            var brush = new LinearGradientBrush(Ink(AccentWarn), Ink(Primary), 16);
            brush.Freeze();
            return brush;
        }

        private static DoubleAnimation Tween(double from, double to, int duration, int delay)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(duration))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay), FillBehavior = FillBehavior.Stop,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
        }

        private static void Reveal(FrameworkElement target, double x, double y, int duration, int delay)
        {
            if (!GlassPreferences.Motion || target == null) return;
            var slide = new TranslateTransform();
            target.RenderTransform = slide;
            if (x != 0) slide.BeginAnimation(TranslateTransform.XProperty, Tween(x, 0, duration, delay));
            if (y != 0) slide.BeginAnimation(TranslateTransform.YProperty, Tween(y, 0, duration, delay));
            var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay + duration)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            target.BeginAnimation(OpacityProperty, fade);
        }

        private void RevealCover()
        {
            if (_currentPageIndex != 0) return;
            for (int i = 0; i < _coverLayers.Count; i++)
                Reveal(_coverLayers[i], i == 1 ? -28 : 0, i == 1 ? 0 : i >= 4 ? 25 : 14, 265, 15 + i * 24);
        }
        private Border navLens;
        private Panel navStack;
        private TranslateTransform navOffset;
        private Action refreshNavigationLens;
        private void PositionTab(bool animate)
        {
            if(navStack==null || !navStack.IsLoaded || _currentPageIndex>=_navButtons.Count)return;
            bool horizontal=navStack is System.Windows.Controls.Primitives.UniformGrid;
            var axis=horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty;
            var point=_navButtons[_currentPageIndex].TranslatePoint(new Point(),navStack);
            double target=horizontal?point.X:point.Y;
            double from=(double)navOffset.GetValue(axis);
            navOffset.BeginAnimation(axis,null);
            navOffset.SetValue(axis,target);
            if(!animate || !GlassPreferences.Motion || !SystemParameters.ClientAreaAnimation)return;
            var motion=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(235)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            navOffset.BeginAnimation(axis,motion);
        }
        private EventHandler _chromeState;



        // Vector outline from assets/revi-icon.svg. BuildUi runs again on theme changes.
        private static void DrawEdition(DrawingContext dc,double w,double h,int scene,double time)
        {
            var area=new Rect(0,0,w,h);
            dc.PushClip(new RectangleGeometry(area));
            var sky=new LinearGradientBrush(Ink(BgWindow),BlendInk(BgCard,Primary,.51),90);
            dc.DrawRectangle(sky,null,area);
            double r=Math.Min(w*.16,h*.24),cx=w*.74,cy=h*(.42-.06*Math.Min(time,1));
            var disc=new LinearGradientBrush(Ink(Primary),Ink(AccentCoral),90);
            dc.DrawEllipse(disc,null,new Point(cx,cy),r,r);
            if(scene==9)for(int i=0;i<8;i++)dc.DrawRectangle(BgCard,null,new Rect(cx-r,cy+i*r/8,r*2,1+i*.6));
            for(int k=0;k<3;k++){
                var path=new StreamGeometry();
                using(var g=path.Open()){
                    g.BeginFigure(new Point(0,h),true,true);
                    for(int i=0;i<=62;i++){
                        double x=w*i/62.0,y=h*(.59+k*.155);
                        if(scene==7)y+=h*(.095*Math.Sin(i*.14+k*3)+.045*Math.Cos(i*.24+k));
                        if(scene==8)y-=h*(.22*Math.Abs(Math.Sin(i*.22+k))+.09*Math.Abs(Math.Cos(i*1.42+k)));
                        if(scene==9){
                            y-=h*(.04+.23*Math.Abs(Math.Sin(i*83.73+k*8.26)*Math.Cos(i*2.72+k)));
                            g.LineTo(new Point(x,y),true,false);
                            g.LineTo(new Point(x+w/62,y),true,false);
                        }else g.LineTo(new Point(x,y),true,false);
                    }
                    g.LineTo(new Point(w,h),true,false);
                }
                dc.DrawGeometry(new SolidColorBrush(BlendInk(BgWindow,Primary,k==0?.28:k==1?.14:.035)),null,path);
                if(scene==9)for(int i=0;i<62;i+=2)
                    dc.DrawRectangle(new SolidColorBrush(Ink(AccentCoral,155)),null,new Rect(w*(i+.25)/62,h*(.55+.155*k),w*.007,2));
            }
            dc.Pop();
        }

        private DrawingImage TitleMark() {
            int[] highlights = { 6, 8, 8, 7, 7, 5, 8, 8, 7, 5 };
            int[] tips = { 5, 5, 6, 5, 5, 5, 6, 6, 5, 6 };

            int theme = Math.Max(0, Math.Min(highlights.Length - 1, Array.IndexOf(Themes, _cfg.UiTheme)));
            Brush light = Hex("#" + palette[highlights[theme]]);
            Brush tip = Hex("#" + palette[tips[theme]]);
            var tile = new LinearGradientBrush(BlendInk(BgCard, Primary, .28), Ink(BgWindow), 68);
            var rim = new LinearGradientBrush(BlendInk(Primary, Brushes.White, .45), Ink(BorderCol), 72);
            var letters = new LinearGradientBrush(BlendInk(light, Brushes.White, .38), Ink(tip), 78);
            letters.GradientStops.Add(new GradientStop(BlendInk(light, tip, .6), .51));
            var art = new DrawingGroup();
            using (var dc = art.Open()) {
                double radius=theme==7?48:theme==8?10:theme==9?24:22;
                dc.DrawRoundedRectangle(tile,new Pen(rim,3),new Rect(1.5,1.5,97,97),radius,radius);
                if(theme>=7)dc.DrawGeometry(tip,null,Geometry.Parse(theme==7?"M31 83 Q50 74 69 83 L50 88Z":theme==8?"M22 87 L39 78 48 84 60 80 77 87 Z":"M18 82 H71 L68 87 H15Z"));

                dc.DrawGeometry(letters, null, Geometry.Parse("M8 22 H27 L35 61 L54 22 H73 L54 34 L68 29 L65 35 L51 42 L62 39 L43 77 H21 Z M77 22 H94 L76 77 H59 Z"));
            }
            var icon = new DrawingImage(art);
            icon.Freeze();
            return icon;
        }


        private void BuildUi()
        {
            UpdateHatVisibility();
            var rootDock = new DockPanel { LastChildFill = true };

            // ---- CUSTOM GTA VI VICE CITY TITLE BAR ----
            var chromeWrap = new StackPanel();
            
            var titleBar = new Border
            {
                Height = 44,
                Background = BgSidebar,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 0, 12, 0)
            };
            var tbDock = new DockPanel();

            var winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Func<string, string, Button> mkLangBtn = (code, lbl) =>
            {
                bool active = string.Equals(L.Lang, code, StringComparison.OrdinalIgnoreCase);
                var b = new Button
                {
                    Content = lbl,
                    Width = 54,
                    Height = 26, Padding=new Thickness(6,0,6,0), Tag="WindowKey",
                    Background = active ? NavActiveBg : Brushes.Transparent,
                    Foreground = active ? Primary : TextSub,
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Margin = new Thickness(4, 0, 0, 0)
                };
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                b.Click += (s, e) => SwitchLanguage(code);
                return b;
            };
            var btnHelp = new Button
            {
                Content = "?",
                Width = 34,
                Height = 26,
                Padding = new Thickness(4, 0, 4, 0),
                Tag = "WindowKey",
                Background = Brushes.Transparent,
                Foreground = Primary,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(4, 0, 4, 0),
                ToolTip = GT("Инструкция и туториал по лаунчеру (F1)", "Launcher guide & tutorial (F1)", "Інструкція та туторіал по лаунчеру (F1)")
            };
            WindowChrome.SetIsHitTestVisibleInChrome(btnHelp, true);
            btnHelp.MouseEnter += (s, e) => { btnHelp.Background = BgInput; btnHelp.Foreground = Brushes.White; };
            btnHelp.MouseLeave += (s, e) => { btnHelp.Background = Brushes.Transparent; btnHelp.Foreground = Primary; };
            btnHelp.Click += (s, e) => ShowOnboardingTutorial(false, false);
            winBtns.Children.Add(btnHelp);
            winBtns.Children.Add(new Border { Width = 1, Height = 16, Background = BorderCol, Margin = new Thickness(4, 0, 4, 0) });
            winBtns.Children.Add(mkLangBtn("ru", "RU"));
            winBtns.Children.Add(mkLangBtn("en", "EN"));
            winBtns.Children.Add(mkLangBtn("uk", "UA"));
            winBtns.Children.Add(new Border { Width = 1, Height = 16, Background = BorderCol, Margin = new Thickness(8, 0, 8, 0) });

            Func<string, Action, bool, Button> mkWinBtn = (glyph, onClick, isClose) =>
            {
                var b = new Button
                {
                    Content = glyph,
                    Width = 54,
                    Height = 26, Padding=new Thickness(6,0,6,0), Tag="WindowKey",
                    Background = Brushes.Transparent,
                    Foreground = TextSub,
                    FontSize = isClose ? 12.5 : 13,
                    FontWeight = FontWeights.Normal,
                    Margin = new Thickness(4, 0, 0, 0)
                };
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                b.MouseEnter += (s, e) => { b.Background = isClose ? Hex("#AE3536") : BgInput; b.Foreground = Brushes.White; };
                b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; b.Foreground = TextSub; };
                b.Click += (s, e) => onClick();
                return b;
            };
            var btnMin = mkWinBtn("—", () => WindowState = WindowState.Minimized, false);
            var btnMax = mkWinBtn("☐", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, false);
            var btnClose = mkWinBtn("✕", () => Close(), true);
            if (_chromeState != null) StateChanged -= _chromeState;
            _chromeState = (s, e) =>
            {
                btnMax.Content = WindowState == WindowState.Maximized ? "❐" : "☐";
                rootDock.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            };
            StateChanged += _chromeState;
            _chromeState(this, EventArgs.Empty);
            winBtns.Children.Add(btnMin);
            winBtns.Children.Add(btnMax);
            winBtns.Children.Add(btnClose);
            var keys=new Grid{VerticalAlignment=VerticalAlignment.Center};
            keys.Children.Add(winBtns);
            DockPanel.SetDock(keys,Dock.Right);
            tbDock.Children.Add(keys);

            var tbLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tbLeft.Children.Add(new Image{Source=TitleMark(),Width=26,Height=26,Margin=new Thickness(0,0,10,0)});
            var brandMark = (FrameworkElement)MakeGtaText("VIsion", 25, TextMain, 1.6, 1.8);
            brandMark.VerticalAlignment = VerticalAlignment.Center;
            tbLeft.Children.Add(brandMark);
            tbLeft.Children.Add(new TextBlock { Text = "Launcher", FontSize = 13, Foreground = TextSub,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 1, 0, 0) });
            tbLeft.Children.Add(new TextBlock { Text = "v" + SocialService.AppVersion, FontSize = 12, FontFamily = RoundFont,
                Foreground = TextMuted, Margin = new Thickness(12, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            tbDock.Children.Add(tbLeft);
            titleBar.Child = tbDock;
            chromeWrap.Children.Add(titleBar);
            DockPanel.SetDock(chromeWrap, Dock.Top);
            rootDock.Children.Add(chromeWrap);

            _navButtons.Clear();
            _friendsNavLabel = null;
            _coverLayers.Clear();

            // ---- ZEXM-STYLE LEFT DASHBOARD SIDEBAR (Profile, Quick Play, Network, Streamer, Updates) ----
            var sideDock = new DockPanel { LastChildFill = true };
            var leftSidebar = new Border
            {
                Width = 236,
                Background = BgSidebar,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 14, 14, 14),
                Child = sideDock
            };
            DockPanel.SetDock(leftSidebar, Dock.Left);
            rootDock.Children.Add(leftSidebar);

            // Sidebar Top: Profile Card + Active Fork + Quick Play CTA + Network Card
            var sideTop = new StackPanel();
            DockPanel.SetDock(sideTop, Dock.Top);

            var uRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var avatar = new Grid { Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0) };
            _sideAvatarHost = new Border { Width = 40, Height = 40 };
            avatar.Children.Add(_sideAvatarHost);
            _sideDot = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(5.5), BorderBrush = BgSidebar, BorderThickness = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Background = TextMuted };
            avatar.Children.Add(_sideDot);
            UpdateSideAvatar();
            uRow.Children.Add(avatar);
            var uText = new StackPanel { MaxWidth = 142, VerticalAlignment = VerticalAlignment.Center };
            _sideUser = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Text = L.T("not_logged_in"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = TextMain };
            _sideUserSub = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Text = L.T("click_to_login"), FontSize = 11, Foreground = TextSub };
            uText.Children.Add(_sideUser);
            uText.Children.Add(_sideUserSub);
            uRow.Children.Add(uText);
            _sideUser.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideUser });
            _sideUserSub.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideUserSub });
            var userCard = new Border
            {
                Child = uRow,
                Padding = new Thickness(10, 9, 10, 9),
                Background = BgCard,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 0, 12),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            userCard.MouseEnter += (s, e) => userCard.Background = NavActiveBg;
            userCard.MouseLeave += (s, e) => userCard.Background = BgCard;
            userCard.MouseLeftButtonUp += (s, e) => SelectPage(5);
            sideTop.Children.Add(userCard);

            // Quick Play CTA + Active Fork badge (always 1 click away from ANY tab)
            string activeForkName = (!string.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir)) && FindForkExe(_cfg.VodkaDir).EndsWith("vodka-continued.exe", StringComparison.OrdinalIgnoreCase))
                ? "VODKA Continued"
                : ForkKind();
            var quickPlayCard = new Border
            {
                Background = BgCard,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 10, 12, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var qpStack = new StackPanel();
            qpStack.Children.Add(new TextBlock
            {
                Text = GT("АКТИВНЫЙ ФОРК", "ACTIVE RUNTIME", "АКТИВНИЙ ФОРК"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = TextMuted,
                Margin = new Thickness(0, 0, 0, 3)
            });
            qpStack.Children.Add(new TextBlock
            {
                Text = activeForkName,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = AccentGreen,
                Margin = new Thickness(0, 0, 0, 10)
            });
            var btnQuickPlay = MakeButton(GT("▶  Быстрый запуск", "▶  Quick Launch", "▶  Швидкий запуск"), Primary, 182, 38);
            btnQuickPlay.Foreground = BgSidebar;
            btnQuickPlay.Click += (s, e) => { SelectPage(0); LaunchGame(_joinIp != null ? _joinIp.Text.Trim() : _cfg.LastJoinHost, _joinPort != null ? _joinPort.Text.Trim() : _cfg.LastJoinPort.ToString(), _joinPass != null ? _joinPass.Password : ""); };
            qpStack.Children.Add(btnQuickPlay);
            quickPlayCard.Child = qpStack;

            // Network / VPN Status Card
            var ipStack = new StackPanel { MaxWidth = 132, VerticalAlignment = VerticalAlignment.Center };
            _sideIp = new TextBlock { Text = _radminIp, FontSize = 12.5, FontFamily = RoundFont,
                Foreground = TextMain, FontWeight = FontWeights.SemiBold };
            _sideHub = new TextBlock { Text = _social.HubStatusText, FontSize = 10.5, Foreground = AccentGreen,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 132, HorizontalAlignment = HorizontalAlignment.Left };
            ipStack.Children.Add(new Viewbox { Child = _sideIp, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
            ipStack.Children.Add(_sideHub);
            _sideHub.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideHub });
            var ipRow = new DockPanel { LastChildFill = true };
            var ipRadar = new Border { Child = MakeVectorIcon("radar", 18, AccentGreen), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var ipCopy = new Border { Child = MakeVectorIcon("copy", 14, TextMuted), Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(ipRadar, Dock.Left);
            DockPanel.SetDock(ipCopy, Dock.Right);
            ipRow.Children.Add(ipRadar);
            ipRow.Children.Add(ipCopy);
            ipRow.Children.Add(ipStack);
            var ipCard = new Border
            {
                Child = ipRow,
                Padding = new Thickness(10, 9, 10, 9),
                Background = BgCard,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            ipCard.ToolTip = "ЛКМ — скопировать IP  ·  ПКМ — переключить Radmin / Tailscale";
            ipCard.MouseEnter += (s, e) => ipCard.Background = NavActiveBg;
            ipCard.MouseLeave += (s, e) => ipCard.Background = BgCard;
            ipCard.MouseLeftButtonUp += (s, e) => { try { string copyIp = !string.IsNullOrEmpty(_activeSidebarIp) ? _activeSidebarIp : _radminIp; Clipboard.SetText(copyIp); _sideHub.Text = "IP скопирован!"; } catch { } };
            ipCard.MouseRightButtonUp += (s, e) => ToggleSidebarVpnMode();
            UpdateSidebarVpnStatus();
            sideDock.Children.Add(sideTop);

            // Sidebar Bottom: Streamer Mode + Check Updates + Cancel + Status
            var sideBottom = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            DockPanel.SetDock(sideBottom, Dock.Bottom);
            sideBottom.Children.Add(ipCard);

            _updStatusText = new TextBlock
            {
                Text = L.T("upd_status_idle"),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 44,
                FontSize = 11.5,
                Foreground = TextSub,
                Margin = new Thickness(2, 0, 2, 8),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _updStatusText.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _updStatusText });
            sideBottom.Children.Add(_updStatusText);

            _btnUpdate = MakeButton(L.T("upd_check"), BgInput, 206, 34);
            _btnUpdate.Margin = new Thickness(0, 0, 0, 6);
            _btnUpdate.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_availUpdateUrl)) DownloadAndInstallUpdate();
                else CheckForUpdates(true);
            };
            sideBottom.Children.Add(_btnUpdate);

            _btnUpdateCancel = MakeButton(L.T("upd_cancel"), AccentCoral, 206, 32);
            _btnUpdateCancel.Margin = new Thickness(0, 0, 0, 6);
            _btnUpdateCancel.Visibility = Visibility.Collapsed;
            _btnUpdateCancel.Click += (s, e) =>
            {
                if (_updateCts != null && !_updateCts.IsCancellationRequested)
                {
                    try { _updateCts.Cancel(); } catch { }
                    _btnUpdateCancel.IsEnabled = false;
                    _updStatusText.Foreground = AccentWarn;
                    _updStatusText.Text = "Отмена обновления...";
                }
            };
            sideBottom.Children.Add(_btnUpdateCancel);

            _btnStreamerFooter = MakeButton(_cfg.StreamerMode ? L.T("streamer_on") : L.T("streamer_off"), _cfg.StreamerMode ? AccentCoral : BgInput, 206, 34);
            _btnStreamerFooter.ToolTip = GT("Скрыть IP, ник и пути к файлам", "Hide IP, username and file paths", "Приховати IP, нік і шляхи до файлів");
            _btnStreamerFooter.Click += (s, e) => SetStreamerMode(!_cfg.StreamerMode);
            sideBottom.Children.Add(_btnStreamerFooter);
            sideDock.Children.Add(sideBottom);
            bool bottom=_cfg.BottomNavigation;
            double height=bottom?56:36;
            Panel menu=navStack=bottom?(Panel)new System.Windows.Controls.Primitives.UniformGrid{Rows=1}:new StackPanel();
            var axis=bottom?TranslateTransform.XProperty:TranslateTransform.YProperty;
            Func<Point,double> coordinate=pt=>bottom?pt.X:pt.Y;
            Func<Button,double> start=b=>coordinate(b.TranslatePoint(new Point(),menu));
            var track=new Grid();
            // Sample the sibling layer, never the lens itself.
            menu.Background=BgSidebar;
            var sample=Sample(menu);
            var offset=navOffset=new TranslateTransform();
            var lens=navLens=new Border{Background=sample,Height=height,VerticalAlignment=VerticalAlignment.Top,
                RenderTransform=offset,IsHitTestVisible=false};
            var fx=new LiquidGlassEffect{Morph=-2};
            var tint=Ink(Primary);
            fx.SetValue(LiquidGlassEffect.TintProperty,new System.Windows.Media.Media3D.Point4D(tint.R/255.0,tint.G/255.0,tint.B/255.0,.09));
            Action align=()=>{
                double w=lens.ActualWidth,h=lens.ActualHeight;
                if(w<1 || h<1)return;
                bool shader=lens.Effect!=null;
                double zoom=shader?1:1+GlassPreferences.Current.Bend*.00085;
                sample.Viewbox=new Rect(offset.X+(w-w/zoom)/2,offset.Y+(h-h/zoom)/2,w/zoom,h/zoom);
            };
            Action configure=()=>{
                if(lens.ActualWidth<1)return;
                bool gpu=GlassPreferences.Hardware;
                fx.Configure(lens.ActualWidth,height,18,0.72,.56,.085);
                lens.Effect=gpu?fx:null;
                lens.CornerRadius=new CornerRadius(gpu?0:18);
                align();
            };
            refreshNavigationLens=configure;
            lens.SizeChanged+=(s,e)=>configure();
            offset.Changed+=(s,e)=>align();
            track.Children.Add(menu);track.Children.Add(lens);
            var sheen=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
            sheen.GradientStops.Add(new GradientStop(Ink(TextMain,72),0));
            sheen.GradientStops.Add(new GradientStop(Ink(Primary,28),.2));
            sheen.GradientStops.Add(new GradientStop(Ink(TextMain,8),.68));
            sheen.GradientStops.Add(new GradientStop(Ink(TextMain,57),1));
            var gloss=new Border{Height=height,CornerRadius=new CornerRadius(18),Background=sheen,
                VerticalAlignment=VerticalAlignment.Top,RenderTransform=offset,IsHitTestVisible=false};
            track.Children.Add(gloss);
            menu.Loaded+=(s,e)=>{if(menu==navStack)PositionTab(false);};
            var navScroll=new ScrollViewer{Content=track,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            if(bottom){
                lens.HorizontalAlignment=gloss.HorizontalAlignment=HorizontalAlignment.Left;
                menu.SizeChanged+=(s,e)=>{
                    if(menu!=navStack || _navButtons.Count==0)return;
                    lens.Width=gloss.Width=menu.ActualWidth/_navButtons.Count;
                    if(!menu.IsMouseCaptured)PositionTab(false);
                };
                navScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
                _bottomNavScroll=navScroll;
                navScroll.Margin=new Thickness(10,6,CanAdmin?66:10,6);
                var strip=new Border{Background=BgSidebar,BorderBrush=BorderCol,BorderThickness=new Thickness(0,1,0,0),Child=navScroll};
                DockPanel.SetDock(strip,Dock.Bottom);
                rootDock.Children.Insert(1,strip);
            }else{_bottomNavScroll=null;sideDock.Children.Add(navScroll);}
            var navTemplate=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
                <Border Background='Transparent'>
                  <ContentPresenter Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
                </Border>
            </ControlTemplate>");
            string[] navTitles = { L.T("nav_play"), L.T("nav_coop"), L.T("nav_host"), L.T("nav_mods"), L.T("nav_friends"), L.T("nav_account"), L.T("nav_settings"), L.T("nav_monitor") };
            string[] navHints = {
                GT("Запуск игры, выбор форка, графика и подключение к серверу", "Launch game, pick fork, graphics & join server", "Запуск гри, вибір форку, графіка та підключення"),
                GT("Кооператив ViceTwice (автообновление плагина) и Split Screen", "ViceTwice co-op (auto-updating plugin) & Split Screen", "Кооператив ViceTwice (автооновлення) та Split Screen"),
                GT("Запуск своего приватного сервера через Radmin VPN / Tailscale", "Host your own private server over Radmin VPN / Tailscale", "Запуск власного приватного сервера через Radmin / Tailscale"),
                GT("Браузер модов PortWatch, свои папки и перенос между форками", "PortWatch mod browser, custom folders & fork transfer", "Браузер модів PortWatch, свої папки та перенесення"),
                GT("Комната друзей, чат, готовность участников и приглашения", "Friends Room, chat, readiness check & invites", "Кімната друзів, чат, готовність та запрошення"),
                GT("Профиль, приватность и Режим стримера (скрытие IP/путей)", "Profile, privacy & Streamer Mode (hide IPs/paths)", "Профіль, приватність і Режим стрімера"),
                GT("Темы, снег/гирлянда, меню, обновления и Центр восстановления", "Themes, snow/garland, layout, updates & Recovery Center", "Теми, сніг/гірлянда, меню, оновлення та відновлення"),
                GT("Реальный пинг (RTT), потери, CPU/GPU/RAM/VRAM и оверлей", "Real-time RTT ping, loss, CPU/GPU/RAM/VRAM & overlay", "Реальний пінг (RTT), втрати, CPU/GPU/RAM/VRAM та оверлей")
            };
            string[] navKeys = { "play", "coop", "host", "mods", "friends", "account", "settings", "radar" };
            for (int i = 0; i < navTitles.Length; i++)
            {
                int idx = i;
                var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var iconWrap = new Border
                {
                    Width = 18,
                    Height = 18,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = MakeVectorIcon(navKeys[i], 18)
                };
                row.Children.Add(iconWrap);
                var lbl = new TextBlock { Text = navTitles[i], VerticalAlignment = VerticalAlignment.Center, FontSize = 13.2 };
                if (navKeys[i] == "friends") _friendsNavLabel = lbl;
                row.Children.Add(lbl);
                var btn = new Button
                {
                    Tag="GlassNav", BorderThickness=new Thickness(0), FocusVisualStyle=null, Content = row, Height = 38, Margin = new Thickness(2,2,2,2), ToolTip = navTitles[i] + " (Ctrl+" + (i + 1) + ")\n" + navHints[i], Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center,
                    Foreground = TextSub, FontSize = 13.2, Padding = new Thickness(6, 0, 6, 0)
                };
                btn.MouseEnter+=(s,e)=>btn.Foreground=TextMain;
                btn.MouseLeave+=(s,e)=>btn.Foreground=TextSub;
                btn.FontWeight=FontWeights.Normal;
                btn.Click += (s, e) => { if(idx!=_currentPageIndex) SelectPage(idx); };
                _navButtons.Add(btn);
                btn.Template=navTemplate;
                btn.Height=height;
                btn.Margin=new Thickness(0,!bottom && i==0?2:0,0,0);
                btn.Padding=bottom?new Thickness(2):new Thickness(16,0,4,0);
                btn.HorizontalContentAlignment=bottom?HorizontalAlignment.Center:HorizontalAlignment.Left;
                if(bottom){
                    row.Orientation=Orientation.Vertical;
                    iconWrap.HorizontalAlignment=HorizontalAlignment.Center;
                    iconWrap.Margin=new Thickness(0,0,0,4);
                    lbl.FontSize=12;
                    lbl.TextAlignment=TextAlignment.Center;
                    btn.Content=null;btn.Content=new Viewbox{Child=row,StretchDirection=StretchDirection.DownOnly};
                }
                if(!bottom && (i==3 || i==6)){
                    menu.Children.Add(new Border{Height=1,Margin=new Thickness(13,5,13,5),
                        Background=new SolidColorBrush(Ink(TextSub,52)),IsHitTestVisible=false,SnapsToDevicePixels=true});
                }
                menu.Children.Add(btn);
            }
            // Drag the active lens onto another row. Simple clicks stay native buttons.
            bool dragging=false;
            double grip=0;
            Action<Point> moveLens=pt=>{
                double first=start(_navButtons[0]);
                double last=start(_navButtons.Last());
                offset.SetValue(axis,Math.Max(first,Math.Min(coordinate(pt)-grip,last)));
            };
            menu.PreviewMouseLeftButtonDown+=(sender,e)=>{
                if(menu!=navStack || dragging)return;
                var pt=e.GetPosition(menu);
                if(pt.X<offset.X || pt.X>offset.X+lens.ActualWidth || pt.Y<offset.Y || pt.Y>offset.Y+lens.ActualHeight)return;
                if(!menu.CaptureMouse())return;
                dragging=true;
                double current=(double)offset.GetValue(axis);
                grip=coordinate(pt)-current;
                offset.BeginAnimation(axis,null);
                offset.SetValue(axis,current);
                e.Handled=true;
            };
            menu.PreviewMouseMove+=(sender,e)=>{
                if(!dragging || !menu.IsMouseCaptured)return;
                if(e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed){
                    menu.ReleaseMouseCapture();return;
                }
                moveLens(e.GetPosition(menu));
                e.Handled=true;
            };
            menu.LostMouseCapture+=(sender,e)=>{
                if(!dragging || menu.IsMouseCaptured)return;
                dragging=false;
                if(menu==navStack)PositionTab(true);
            };
            menu.PreviewMouseLeftButtonUp+=(sender,e)=>{
                if(!dragging)return;
                var pt=e.GetPosition(menu);
                moveLens(pt);
                dragging=false;
                menu.ReleaseMouseCapture();
                e.Handled=true;
                int next=-1;
                if(pt.X>=0 && pt.X<=menu.ActualWidth && pt.Y>=0 && pt.Y<=menu.ActualHeight &&
                   (bottom || pt.Y<=start(_navButtons.Last())+height)){
                    double pos=(double)offset.GetValue(axis);
                    next=_navButtons.IndexOf(_navButtons.OrderBy(b=>Math.Abs(start(b)-pos)).First());
                }
                if(next>=0 && next!=_currentPageIndex && _navButtons[next].IsEnabled)SelectPage(next);
                else PositionTab(true);
            };
            if(bottom)sideTop.Children.Add(quickPlayCard);else menu.Children.Add(quickPlayCard);
            quickPlayCard.Margin=new Thickness(0,16,0,8);
            // ---- MAIN CONTENT (PAGE HOST) ----
            _pages.Clear();
            _pages.Add(WrapScroll(BuildPlayTab()));
            _pages.Add(WrapScroll(BuildCoopTwoTab()));
            _pages.Add(WrapScroll(BuildHostTab()));
            _pages.Add(WrapScroll(BuildModsTab()));
            _pages.Add(WrapScroll(BuildFriendsTab()));
            _pages.Add(WrapScroll(BuildAccountTab()));
            _pages.Add(WrapScroll(BuildSettingsTab()));
            _pages.Add(WrapScroll(BuildMonitorTab()));

            var rightDock = new DockPanel();

            // Live Game Invite Banner (appears on ANY tab when a friend invites you to their running host)
            _inviteBanner = new Border
            {
                Background = NavActiveBg,
                BorderBrush = Primary,
                BorderThickness = new Thickness(0, 0, 0, 2),
                Padding = new Thickness(24, 12, 24, 12),
                Visibility = Visibility.Collapsed
            };
            var invDock = new DockPanel();
            var btnInvDismiss = MakeButton("✕", BgInput, 36, 32);
            btnInvDismiss.Margin = new Thickness(8, 0, 0, 0);
            btnInvDismiss.Click += (s, e) =>
            {
                if (_activeInvite != null) _social.DismissInvite(_activeInvite.FromUsername);
                _activeInvite = null;
                _inviteBanner.Visibility = Visibility.Collapsed;
            };
            var btnInvAccept = MakeButton(L.T("feature211_94"), Primary, 215, 32);
            btnInvAccept.Click += (s, e) => AcceptActiveInvite();
            DockPanel.SetDock(btnInvDismiss, Dock.Right);
            DockPanel.SetDock(btnInvAccept, Dock.Right);
            invDock.Children.Add(btnInvDismiss);
            invDock.Children.Add(btnInvAccept);
            _inviteBannerText = new TextBlock
            {
                Text = "",
                Foreground = TextMain,
                FontSize = 13,
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            invDock.Children.Add(_inviteBannerText);
            _inviteBanner.Child = invDock;
            DockPanel.SetDock(_inviteBanner, Dock.Top);
            rightDock.Children.Add(_inviteBanner);

            _inviteBanner.IsVisibleChanged += (s, e) => { if (_inviteBanner.IsVisible) Reveal(_inviteBanner, 0, -12, 260, 0); };
            _pagesGrid = new Grid { ClipToBounds = true };
            for (int pi = 0; pi < _pages.Count; pi++)
            {
                var p = _pages[pi];
                p.Visibility = (pi == _currentPageIndex) ? Visibility.Visible : Visibility.Collapsed;
                _pagesGrid.Children.Add(p);
            }
            _pageHost = new ContentControl { MaxWidth = 1460, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, ClipToBounds = true, Content = _pagesGrid };
            _pageHost.SizeChanged += (s, e) => FitCover(_cover);
            rightDock.Children.Add(_pageHost);
            rootDock.Children.Add(rightDock);
            SelectPage(_currentPageIndex);
            var windowRoot = _tutorialHost = new Grid { ClipToBounds = true };
            windowRoot.Children.Add(new Border { Background=new LinearGradientBrush(Ink(BgSidebar),Ink(BgWindow),40),IsHitTestVisible=false });
            windowRoot.Children.Add(rootDock);
            AttachNewYearOverlays(windowRoot);
            _windowFrame = new Border
            {
                Background = BgWindow,
                BorderBrush = BorderCol,
                BorderThickness = WindowState == WindowState.Maximized ? new Thickness(0) : new Thickness(1),
                CornerRadius = WindowState == WindowState.Maximized ? new CornerRadius(0) : new CornerRadius(12),
                ClipToBounds = true,
                Child = InstallGlassMenu(windowRoot)
            };
            Content = _windowFrame;
            ApplyWindowRounding();
            UpdateAdminControls();
            ApplyStreamerModeUi();
        }

        private void SwitchLanguage(string code)
        {
            if (string.Equals(L.Lang, code, StringComparison.OrdinalIgnoreCase)) return;
            L.Lang = code;
            _cfg.Language = code;
            SaveConfig();
            SetupTray();
            Redraw211();
        }
        private void Redraw211()
        {
            // Rebuilding the visual tree replaces every page's ScrollViewer.
            var offsets = _pages.Select(page => page as ScrollViewer)
                .Select(view => view == null ? 0.0 : view.VerticalOffset).ToArray();
            BuildUi();
            for (int i = 0; i < Math.Min(offsets.Length, _pages.Count); i++)
            {
                var view = _pages[i] as ScrollViewer;
                if (view != null && offsets[i] > 0)
                    view.ScrollToVerticalOffset(offsets[i]);
            }
            if (_me != null && _me.Ok)
            {
                _sideUser.Text = _me.DisplayName;
                _sideUserSub.Text = "@" + _me.Username;
                _sideDot.Background = AccentGreen;
                UpdateSideAvatar();
                _accAuthPanel.Visibility = Visibility.Collapsed;
                _accProfilePanel.Visibility = Visibility.Visible;
                _accLoggedInfo.Text = _me.DisplayName + " (@" + _me.Username + ")";
                RefreshMyProfileEditor(true);
                RenderFriends();
            }
            if (_serverProc != null && !_serverProc.HasExited)
            {
                _btnHostToggle.Content = ActionCaption(L.T("host_stop"));
                _btnHostToggle.Background = AccentCoral;
                _btnJoinOwn.IsEnabled = true;
                if (_btnInviteAll != null) _btnInviteAll.IsEnabled = true;
            }
            RefreshJoinPingAsync();
        }

        private void SelectPage(int idx)
        {
            if (idx < 0 || idx >= _pages.Count) return;
            _viewingProfileUser = "";
            _viewingProfileCardHost = null;
            int previous = _currentPageIndex;
            _currentPageIndex = idx;
            var page = _pages[idx];
            if (_pagesGrid != null)
            {
                if (!ReferenceEquals(_pageHost.Content, _pagesGrid))
                    _pageHost.Content = _pagesGrid;
                for (int pi = 0; pi < _pages.Count; pi++)
                {
                    var vis = (pi == idx) ? Visibility.Visible : Visibility.Collapsed;
                    if (_pages[pi].Visibility != vis) _pages[pi].Visibility = vis;
                }
            }
            else
            {
                _pageHost.Content = page;
            }

            if (IsLoaded)
            {
                if(previous!=idx) Reveal((FrameworkElement)page, 0, previous < idx ? 8 : -8, 165, 0);
                if (idx == 0) RevealCover();
            }
            PositionTab(IsLoaded);
            if(_navButtons[idx].IsLoaded)_navButtons[idx].BringIntoView();

            if (idx == 0) UpdateChecklist();
            if (idx == 1 && !_vtAutoChecked) { _vtAutoChecked = true; CheckAndUpdateViceTwiceAsync(false); }
            if (idx == 3)
            {
                RefreshInstalledMods();
                RefreshExclusiveModStatus();
                if (_portwatchCatalog == null) LoadPortWatchMods("");
            }
            if (idx == 6)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_currentPageIndex != 6) return;
                    if (refreshGraphics != null) refreshGraphics();
                    RefreshBackupsList();
                    if (!_ghNotesLoaded)
                    {
                        _ghNotesLoaded = true;
                        LoadGitHubReleaseNotesAsync();
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
            for (int i = 0; i < _navButtons.Count; i++)
            {
                bool active = i == idx;
                _navButtons[i].Foreground=_navButtons[i].IsMouseOver?TextMain:TextSub;
                _navButtons[i].Cursor=System.Windows.Input.Cursors.Hand;
            }
        }

        private sealed class PageScroller : ScrollViewer
        {
            private double goal, position, speed;
            private bool running;
            private readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
            public PageScroller()
            {
                Unloaded+=(s,e)=>StopMotion();
                PreviewMouseDown+=(s,e)=>StopMotion();
                PreviewKeyDown+=(s,e)=>StopMotion();
                PreviewTouchDown+=(s,e)=>StopMotion();
                RequestBringIntoView+=(s,e)=>StopMotion();
            }
            private void StopMotion()
            {
                if(!running)return;
                running=false;
                CompositionTarget.Rendering-=Advance;
                clock.Stop();
                speed=0;
            }
            protected override void OnMouseWheel(System.Windows.Input.MouseWheelEventArgs e)
            {
                if(e.Handled)return;
                if(!SystemParameters.ClientAreaAnimation || ScrollableHeight<=0 || SystemParameters.WheelScrollLines==0){
                    StopMotion();base.OnMouseWheel(e);return;
                }
                double step=SystemParameters.WheelScrollLines<0?ViewportHeight:Math.Min(ViewportHeight,32.0*SystemParameters.WheelScrollLines);
                ScrollBy(-step*e.Delta/120.0);
                e.Handled=true;
            }
            public void ScrollBy(double delta)
            {
                if(delta==0)return;
                if(!running)position=goal=VerticalOffset;
                if((goal-position)*delta<0 || speed*delta<0){
                    goal=position;
                    speed=0;
                }
                goal=Math.Max(0,Math.Min(ScrollableHeight,goal+delta));
                if(running || goal==position)return;
                running=true;
                clock.Restart();
                CompositionTarget.Rendering+=Advance;
            }

            private void Advance(object sender,EventArgs args)
            {
                if(!running)return;
                double dt=Math.Min(0.035,clock.Elapsed.TotalSeconds);
                if(dt<0.001)return;
                clock.Restart();
                goal=Math.Min(ScrollableHeight,goal);
                // Preserve velocity across wheel events and integrate once per frame.
                const double rate=25;
                double gap=position-goal;
                double slope=speed+rate*gap;
                double decay=Math.Exp(-rate*dt);
                speed=(speed-rate*slope*dt)*decay;
                position=goal+(gap+slope*dt)*decay;
                if(Math.Abs(position-goal)<0.45 || (position-goal)*gap<=0){
                    position=goal;
                    StopMotion();
                }
                ScrollToVerticalOffset(position);
            }
        }

        private static ScrollViewer WrapScroll(UIElement content)
        {
            return new PageScroller
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = content,
                Padding = new Thickness(0)
            };
        }

        private readonly Dictionary<string, BitmapImage> _tabArtCache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);

        private BitmapImage GetTabArt(string resourceName)
        {
            if (string.IsNullOrWhiteSpace(resourceName)) return null;
            BitmapImage img;
            if (_tabArtCache.TryGetValue(resourceName, out img)) return img;
            img = LoadEmbeddedImage(resourceName);
            _tabArtCache[resourceName] = img;
            return img;
        }

        // Compiled from capsule.hlsl (ps_2_0). Sample only the background layer.
        private sealed class CapsuleEffect : System.Windows.Media.Effects.ShaderEffect
        {
            private static readonly System.Windows.Media.Effects.PixelShader Shader = BuildShader();
            private static System.Windows.Media.Effects.PixelShader BuildShader()
            {
                var shader=new System.Windows.Media.Effects.PixelShader();
                using(var stream=typeof(MainWindow).Assembly.GetManifestResourceStream("capsule.ps"))shader.SetStreamSource(stream);
                shader.Freeze();
                return shader;
            }
            private static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(CapsuleEffect),0,System.Windows.Media.Effects.SamplingMode.Bilinear);
            private static readonly DependencyProperty DimensionsProperty=DependencyProperty.Register("Dimensions",typeof(Point),typeof(CapsuleEffect),new UIPropertyMetadata(new Point(1,1),PixelShaderConstantCallback(0)));
            private static readonly DependencyProperty OpticsProperty=DependencyProperty.Register("Optics",typeof(System.Windows.Media.Media3D.Point4D),typeof(CapsuleEffect),new UIPropertyMetadata(new System.Windows.Media.Media3D.Point4D(1,1,1,1),PixelShaderConstantCallback(1)));
            public CapsuleEffect(){
                UpdateShaderValue(OpticsProperty);
                PixelShader=Shader;
                UpdateShaderValue(InputProperty);
                UpdateShaderValue(DimensionsProperty);
            }
            public void Resize(double w,double h){
                var p=GlassPreferences.Current;
                SetValue(OpticsProperty,new System.Windows.Media.Media3D.Point4D(p.Bend/72,p.Reflections?p.Shine/80:0,p.Brightness/100,p.Saturation/100));
                SetValue(DimensionsProperty,new Point(Math.Max(1,w),Math.Max(1,h))); }
        }

        static MainWindow()
        {
            EventManager.RegisterClassHandler(typeof(Button),FrameworkElement.LoadedEvent,new RoutedEventHandler(ButtonReady));
        }
        private static void ButtonReady(object sender,RoutedEventArgs args)
        {
            var b=(Button)sender;
            b.SizeChanged-=GlassSize;
            b.SizeChanged+=GlassSize;
            StyleGlass(b);
        }
        private static void GlassSize(object sender,SizeChangedEventArgs args){StyleGlass((Button)sender);}
        private static void StyleGlass(Button b)
        {
            if(b.Template==null || b.ActualWidth<1 || b.ActualHeight<1)return;
            var lens=b.Template.FindName("lens",b) as Border;
            if(lens==null || Equals(b.Tag,"GlassNav"))return;
            var radius=new CornerRadius(Math.Min(b.ActualWidth,b.ActualHeight)*(Equals(b.Tag,"WindowKey")?0.40:0.5));
            foreach(string key in new[]{"bd","lens","reflection","gloss","state"}){
                var part=b.Template.FindName(key,b) as Border;
                if(part!=null)part.CornerRadius=radius;
            }
            var fx=lens.Effect as CapsuleEffect;
            if(fx==null){fx=new CapsuleEffect();lens.Effect=fx;}
            fx.Resize(b.ActualWidth,b.ActualHeight);
            if(lens.Tag!=null || Equals(b.Tag,"JoinGlass"))return;
            lens.Background=Brushes.Transparent;
            // Reconstruct the local background without sampling controls or their text.
            for(Visual parent=VisualTreeHelper.GetParent(b) as Visual;parent!=null;parent=VisualTreeHelper.GetParent(parent) as Visual)
            {
                var panel=parent as Panel;
                var border=parent as Border;
                Brush fill=panel!=null?panel.Background:border!=null?border.Background:null;
                if(fill==null || fill==Brushes.Transparent)continue;
                var frame=(FrameworkElement)parent;
                if(frame.ActualWidth<1 || frame.ActualHeight<1)continue;
                var pos=b.TransformToAncestor(parent).TransformBounds(new Rect(b.RenderSize));
                if(pos.IsEmpty || pos.Width<=0 || pos.Height<=0)continue;
                var drawing=new GeometryDrawing(fill,null,new RectangleGeometry(new Rect(frame.RenderSize)));
                lens.Background=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=pos,Opacity=0.23};
                break;
            }
        }

        private bool JumpKey(System.Windows.Input.Key key)
        {
            if(key==System.Windows.Input.Key.J && _joinIp!=null)
            {
                if(_currentPageIndex!=0) { SelectPage(0); _pageHost.UpdateLayout(); }
                _joinIp.Focus();
                _joinIp.SelectAll();
                _joinIp.BringIntoView();
                return true;
            }
            int index=(int)key-(int)System.Windows.Input.Key.D1;
            if (key==System.Windows.Input.Key.Tab) index=(_currentPageIndex+1)%Math.Max(1,_navButtons.Count);
            if(index<0 || index>=_navButtons.Count || !_navButtons[index].IsEnabled) return false;
            SelectPage(index);
            return true;
        }

        // Paint the optics beneath the child, preserving sharp text and input controls.
        private sealed class GlassCard : Border
        {
            private readonly Pen rim,inner;
            private readonly Brush sheen,reflex;
            public GlassCard()
            {
                var baseTint=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.75,1)};
                baseTint.GradientStops.Add(new GradientStop(Ink(BgInput,212),0));
                baseTint.GradientStops.Add(new GradientStop(Ink(BgCard,192),.42));
                baseTint.GradientStops.Add(new GradientStop(Ink(BgSidebar,198),1));
                baseTint.Freeze();Background=baseTint;
                var edge=new LinearGradientBrush{StartPoint=new Point(.15,0),EndPoint=new Point(.82,1)};
                edge.GradientStops.Add(new GradientStop(Ink(TextMain,94),0));
                edge.GradientStops.Add(new GradientStop(Ink(TextMain,28),.24));
                edge.GradientStops.Add(new GradientStop(Ink(BorderCol,130),.6));
                edge.GradientStops.Add(new GradientStop(Ink(TextMain,137),1));
                rim=new Pen(edge,1.15);rim.Freeze();
                inner=new Pen(new LinearGradientBrush(Ink(TextMain,35),Ink(TextMain,4),85),2);inner.Freeze();
                sheen=new RadialGradientBrush(Ink(TextMain,39),Ink(TextMain,0)){
                    Center=new Point(.18,0),GradientOrigin=new Point(.18,0),RadiusX=.70,RadiusY=.85};
                sheen.Freeze();
                reflex=new RadialGradientBrush(Ink(Primary,31),Ink(Primary,0)){
                    Center=new Point(.93,1),GradientOrigin=new Point(.93,1),RadiusX=.65,RadiusY=.95};
                reflex.Freeze();
            }
            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                double w=ActualWidth,h=ActualHeight;
                if(w<12 || h<12 || CornerRadius.TopLeft<1)return;
                double r=Math.Min(CornerRadius.TopLeft,Math.Min(w,h)/2);
                var clip=new RectangleGeometry(new Rect(.65,.65,w-1.3,h-1.3),r,r);
                dc.PushClip(clip);
                dc.PushOpacity(.5);
                dc.DrawRectangle(sheen,null,new Rect(0,0,w,Math.Min(145,h)));
                dc.DrawRectangle(reflex,null,new Rect(0,Math.Max(0,h-128),w,Math.Min(128,h)));
                dc.Pop();
                dc.DrawRoundedRectangle(null,inner,new Rect(2,2,w-4,h-4),r-1,r-1);
                dc.Pop();
                dc.DrawGeometry(null,rim,clip);
            }
        }

        private Border _lit;
        private void TrackReflection(object sender,System.Windows.Input.MouseEventArgs args)
        {
            var node=args.OriginalSource as Visual;
            while(node!=null && !(node is Button)) node=VisualTreeHelper.GetParent(node) as Visual;
            var button=node as Button;
            var light=button==null || Equals(button.Tag,"GlassNav") || button.Template==null ? null : button.Template.FindName("reflection",button) as Border;
            if(light!=_lit)
            {
                if(_lit!=null) _lit.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(170)));
                _lit=light;
                if(light!=null) {
                    light.Background=new RadialGradientBrush(Color.FromArgb(86,255,255,255),Colors.Transparent){RadiusX=0.44,RadiusY=1.1};
                    light.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(130)));
                }
            }
            if(light==null || !(light.Background is RadialGradientBrush) || light.ActualWidth<1 || light.ActualHeight<1)return;
            Point p=args.GetPosition(light);
            var brush=(RadialGradientBrush)light.Background;
            brush.Center=brush.GradientOrigin=new Point(p.X/light.ActualWidth,p.Y/light.ActualHeight*0.65);
        }

        // Sample the panorama only when layout settles. Keep text outside the lens.
        private static void InstallLens(Grid hero,Button play)
        {
            var timer=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(710) };
            RoutedEventHandler start=(s,e)=>timer.Start();
            play.Loaded+=start;
            play.Unloaded+=(s,e)=>timer.Stop();
            hero.SizeChanged+=(s,e)=>{if(play.IsLoaded){timer.Stop();timer.Start();}};
            timer.Tick+=(s,e)=>{timer.Stop();if(play.IsLoaded)RenderLens(hero,play);};
        }

        private static void RenderLens(Grid hero,Button play)
        {
            var lens=play.Template.FindName("lens",play) as Border;
            if(lens==null || hero.Children.Count<1 || !(hero.Children[0] is Border))return;
            var art=((Border)hero.Children[0]).Background as ImageBrush;
            if(art==null || lens.ActualWidth<1 || lens.ActualHeight<1)return;
            var bounds=lens.TransformToAncestor(hero).TransformBounds(new Rect(lens.RenderSize));
            if(bounds.Width<1 || bounds.Height<1)return;
            var drawing=new GeometryDrawing(art,null,new RectangleGeometry(new Rect(hero.RenderSize)));
            lens.Tag="art";
            lens.Background=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds,Opacity=0.57};
            StyleGlass(play);
        }

                private Grid Coastline(bool cover, ImageSource customArt = null, string bannerName = null)
        {
            var stage = new Grid { Background = BgWindow, ClipToBounds = true, SnapsToDevicePixels = true, UseLayoutRounding = true };
            Action updateClip = () =>
            {
                double w = stage.ActualWidth;
                double h = stage.ActualHeight;
                if (w > 2 && h > 2)
                {
                    var g = new RectangleGeometry(new Rect(0.5, 0.5, w - 1, h - 1), cover ? 0 : 20, cover ? 0 : 20);
                    g.Freeze();
                    stage.Clip = g;
                }
            };
            stage.Loaded += (s, e) => updateClip();
            stage.SizeChanged += (s, e) => updateClip();
            ImageSource srcImg = customArt ?? _coast;
            if (srcImg != null)
            {
                var art = new ImageBrush(srcImg) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right, AlignmentY = AlignmentY.Center };
                art.Freeze();
                var panorama = new Border { Background = art, RenderTransformOrigin = new Point(0.72, 0.55) };
                RenderOptions.SetBitmapScalingMode(panorama, BitmapScalingMode.HighQuality);
                panorama.Loaded += (sender, e) =>
                {
                    if (!SystemParameters.ClientAreaAnimation) return;
                    var zoom = new ScaleTransform();
                    panorama.RenderTransform = zoom;
                    int ms = cover ? 1650 : 850;
                    zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(1.075, 1, ms, 0));
                    zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(1.075, 1, ms, 0));
                };
                stage.Children.Add(panorama);
            }
            if(cover)stage.Children.Add(new Border{Background=new LinearGradientBrush(Ink(Primary,34),Ink(AccentCoral,8),55),IsHitTestVisible=false});
            stage.Children.Add(new Border {Background=new SolidColorBrush(Ink(BgCard,12)),IsHitTestVisible=false});

            var veil = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)190 : (byte)242), 0));
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)135 : (byte)170), cover ? 0.32 : 0.33));
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)0 : (byte)0), cover ? 0.56 : customArt==_duoArt ? 0.60 : 0.68));
            veil.Freeze();
            stage.Children.Add(new Border { Background = veil, Margin = new Thickness(-2), IsHitTestVisible = false });
            var dusk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            dusk.GradientStops.Add(new GradientStop(Ink(BgWindow,0), cover ? 0.72 : 0.12));
            dusk.GradientStops.Add(new GradientStop(Ink(BgWindow,customArt==_duoArt || (bannerName!=null && bannerName.StartsWith("tab_"))?(byte)48:(byte)165), 1));
            dusk.Freeze();
            stage.Children.Add(new Border { Background = dusk, Margin = new Thickness(-2), IsHitTestVisible = false });
            // Seal the rounded perimeter against BgWindow so subpixel transforms during Reveal never show light edge seams
            stage.Children.Add(new Border
            {
                BorderBrush = BgWindow,
                BorderThickness = new Thickness(cover ? 0 : 1.5),
                CornerRadius = new CornerRadius(20),
                IsHitTestVisible = false
            });
            return stage;
        }

        private Grid HeaderBlock(string title, string subtitle, string artResource = null)
        {
            var banner = Coastline(false, artResource=="duo" ? _duoArt : GetTabArt(artResource),artResource);
            banner.Margin = new Thickness(22, 18, 22, 16);
            banner.MinHeight = 166;
            banner.SizeChanged+=(sender,args)=>{
                double height=Math.Min(320,Math.Max(166,banner.ActualWidth/4.1));
                if(Math.Abs(height-banner.MinHeight)>1)banner.MinHeight=height;
            };
            var textShadow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(8, 10, 24),
                BlurRadius = 10,
                ShadowDepth = 1.5,
                Opacity = 0.85
            };
            textShadow.Freeze();
            var sp = new StackPanel { Margin = new Thickness(26, 20, 26, 20), VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 640 };
            sp.Children.Add(new Border { Width = 44, Height = 4, Background = Sunset(), HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 8) });
            var hdrTitle = (FrameworkElement)MakeGtaText(title, 34, TextMain, 2.2, 2.2);
            hdrTitle.Effect = textShadow;
            hdrTitle.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(hdrTitle);
            sp.Children.Add(new TextBlock { Text = subtitle, MaxWidth = 400, HorizontalAlignment = HorizontalAlignment.Left,
                TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = TextMain, Opacity = 0.9, Effect = textShadow, Margin = new Thickness(0, 4, 0, 0) });
            banner.Children.Add(sp);
            return banner;
        }

        private static Border MakeCard(string title, UIElement body, string iconKey = "mods")
        {
            var stack = new StackPanel();
            if (!string.IsNullOrEmpty(title))
            {
                var headRow = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
                var badgeBg = new SolidColorBrush(Color.FromArgb(34, Ink(Primary).R, Ink(Primary).G, Ink(Primary).B));
                badgeBg.Freeze();
                var badgeBorder = new SolidColorBrush(Color.FromArgb(90, Ink(Primary).R, Ink(Primary).G, Ink(Primary).B));
                badgeBorder.Freeze();
                var iconBadge = new Border
                {
                    Width = 32,
                    Height = 32,
                    CornerRadius = new CornerRadius(10),
                    Background = badgeBg,
                    BorderBrush = badgeBorder,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = MakeVectorIcon(iconKey, 16, Primary)
                };
                headRow.Children.Add(iconBadge);
                headRow.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });
                stack.Children.Add(headRow);
            }
            stack.Children.Add(body);
            return new GlassCard
            {
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 18, 20, 18),
                Margin = new Thickness(22, 0, 22, 16),
                MaxWidth = 1320,
                Child = stack
            };
        }

        private static FrameworkElement Field(string label, FrameworkElement control, int weight)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            control.Width = double.NaN;
            panel.Children.Add(new TextBlock { Text = label, Foreground = TextSub, FontSize = 13,
                Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(control);
            panel.Tag = weight;
            return panel;
        }

        private static Grid Fields(params FrameworkElement[] fields)
        {
            var grid = new Grid();
            foreach (var field in fields)
            {
                if (grid.Children.Count != 0)
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                Grid.SetColumn(field, grid.ColumnDefinitions.Count);
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength((int)field.Tag, GridUnitType.Star) });
                grid.Children.Add(field);
            }
            return grid;
        }

        private static Grid FieldRow(string label, UIElement control)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = label, Foreground = TextSub, FontSize = 13,
                Margin = new Thickness(0, 0, 12, 0), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(control, 1);
            var field = control as Control;
            if (field != null) field.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(control);
            return row;
        }

        private static Grid WithAction(TextBox input, UIElement action)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            input.Width = double.NaN;
            Grid.SetColumn(action, 1);
            row.Children.Add(input);
            row.Children.Add(action);
            return row;
        }

        private static TextBox MakeTextBox(string text, double width = 300)
        {
            return new TextBox { Text = text ?? "", Width = width, Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
        }

        private static PasswordBox MakePasswordBox(double width = 300)
        {
            return new PasswordBox { Width = width, Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
        }

        // Keep localized strings intact and draw action symbols with the navigation icon set.
        private static string ActionCase(string text)
        {
            if (string.IsNullOrEmpty(text) || text != text.ToUpperInvariant()) return text;
            return (text.Substring(0, 1) + text.Substring(1).ToLowerInvariant());
        }

        private static object ActionCaption(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string icon;
            switch (text[0])
            {
                case '▶': icon = "play"; break;
                case '⬡': icon = "host"; break;
                case '■': icon = "stop"; break;
                case '✉': icon = "mail"; break;
                case '⬇': icon = "download"; break;
                case '↻': icon = "refresh"; break;
                default:
                    if (!text.StartsWith("🔍", StringComparison.Ordinal)) return text;
                    icon = "search";
                    break;
            }
            string label = ActionCase(text.Substring(icon == "search" ? 2 : 1).TrimStart());
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(MakeVectorIcon(icon, 18));
            if (label.Length > 0)
                row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            System.Windows.Automation.AutomationProperties.SetName(row, label.Length > 0 ? label : text);
            return row;
        }

        private static Button MakeButton(string text, Brush bg, double width = 170, double height = 36)
        {
            bool isDarkBg = bg == BgInput || bg == BgCard || bg == BgSidebar || bg == BgWindow || bg == NavActiveBg;
            var btn = new Button
            {
                Content = ActionCaption(text), Width = width, Height = height, Background = bg,
                Foreground = isDarkBg ? TextMain : BgSidebar,
                FontSize = height <= 32 ? 12 : 14, Padding = new Thickness(8, 0, 8, 0)
            };
            if (!isDarkBg)
            {
                btn.ClipToBounds = false;
                btn.Template = (width >= 110) ? _santaBtnTemplate : _glossyBtnTemplate;
            }
            return btn;
        }

        // ---- PAGE 0: PLAY ----
        private Grid _cover;

        private void FitCover(Grid hero)
        {
            if (_pageHost == null || hero.ActualWidth < 1 || _pageHost.ActualHeight < 1) return;
            double h = Math.Min(580, Math.Max(252, Math.Round(Math.Min(hero.ActualWidth * 0.365, _pageHost.ActualHeight - 204))));
            // The central strip of the panorama must keep the horizon and the car in frame.
            h = Math.Max(h, Math.Round(hero.ActualWidth * 0.27));
            if (Math.Abs(hero.Height - h) > 1) hero.Height = h;
        }

        private UIElement BuildPlayTab()
        {
            var outer = new StackPanel();

            var hero = Coastline(true);
            _cover = hero;
            hero.Height = 320;
            hero.Margin = new Thickness(0, 0, 0, 18);
            // Reserve room for the checklist as the usable window height changes.
            hero.Loaded += (s, e) => FitCover(hero);
            hero.SizeChanged += (s, e) => FitCover(hero);
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(44, 0, 0, 4) };
            var location = new StackPanel { Orientation = Orientation.Horizontal };
            location.Children.Add(MakeVectorIcon("location", 18, Primary));
            location.Children.Add(new TextBlock { Text = "VICE CITY     /     LEONIDA", Foreground = TextMain, FontSize = 12,
                FontWeight = FontWeights.Normal, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            titles.Children.Add(location);
            _coverLayers.Add(location);

            var title = new StackPanel { Margin = new Thickness(0, 10, 0, 8) };
            var wordmark = (FrameworkElement)MakeGtaText("GRAND THEFT", 68, TextMain, 3.0, 3.2);
            wordmark.HorizontalAlignment = HorizontalAlignment.Left;
            var roman = (FrameworkElement)MakeGtaText("VI", 68, Sunset(), 3.0, 3.2);
            roman.Margin = new Thickness(14, 0, 0, 0);
            title.Children.Add(wordmark);
            var second = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            second.Children.Add(MakeGtaText("AUTO", 68, TextMain, 3.0, 3.2));
            second.Children.Add(roman);
            title.Children.Add(second);
            titles.Children.Add(title);
            _coverLayers.Add(title);

            var description = new TextBlock { Text = L.T("play_hero_sub"), FontSize = 15, Width = 254, LineHeight = 20,
                HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.Wrap, Foreground = TextMain };
            titles.Children.Add(description);
            _coverLayers.Add(description);

            var playLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 20, 0, 0) };
            var btnHeroPlay = MakeButton(L.T("play_now"), Primary, 200, 48);
            btnHeroPlay.Foreground=Brushes.White; btnHeroPlay.Background=new LinearGradientBrush(Primary is SolidColorBrush ? ((SolidColorBrush)Primary).Color : Colors.Crimson,BlendInk(Primary,BgWindow,0.71),60); btnHeroPlay.FontSize = 16;
            btnHeroPlay.FontFamily = RoundFont;
            btnHeroPlay.FontWeight = FontWeights.Bold;
            btnHeroPlay.Click += (s, e) => LaunchGame(_joinIp.Text.Trim(), _joinPort.Text.Trim(), _joinPass.Password);
            var sweep = new TranslateTransform(-100, 0);
            var launch = new Grid { Width = 200, Height = 48, ClipToBounds = false };
            launch.Children.Add(btnHeroPlay);
            var gleamHost = new Grid { Width = 200, Height = 48, Clip = new RectangleGeometry(new Rect(0, 0, 200, 48), 24, 24), IsHitTestVisible = false };
            var gleam = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.5) };
            gleam.GradientStops.Add(new GradientStop(Colors.Transparent, 0.1));
            gleam.GradientStops.Add(new GradientStop(Color.FromArgb(105, 255, 255, 255), 0.50));
            gleam.GradientStops.Add(new GradientStop(Colors.Transparent, 0.90));
            gleamHost.Children.Add(new Border { Width = 90, HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = sweep, Background = gleam, IsHitTestVisible = false });
            launch.Children.Add(gleamHost);
            btnHeroPlay.MouseEnter += (s, e) =>
            {
                if (SystemParameters.ClientAreaAnimation)
                    sweep.BeginAnimation(TranslateTransform.XProperty, Tween(-100, 220, 620, 0));
            };
            playLine.Children.Add(launch);
            InstallLens(hero,btnHeroPlay);
            _heroPingText = new TextBlock { Text = "● Пинг: —", FontSize = 13, FontWeight = FontWeights.Normal,
                Foreground = TextSub, VerticalAlignment = VerticalAlignment.Center };
            playLine.Children.Insert(0,new Border { Child = _heroPingText, Background = new SolidColorBrush(Ink(BgWindow,215)), CornerRadius = new CornerRadius(6),
                Height = 32, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 14, 0) });
            var jump=MakeButton(L.T("play_card")+"   ↘",BgCard,174,40);
            jump.ToolTip=L.T("play_host_ip")+"    Ctrl+J";
            jump.Click+=(sender,args)=>JumpKey(System.Windows.Input.Key.J);
            jump.Margin=new Thickness(0,18,0,0);
            jump.HorizontalAlignment=HorizontalAlignment.Left;
            titles.Children.Add(jump);
            // Keep the panorama visible even before the first layout pass.
            jump.Background=Brushes.Transparent;
            jump.Tag="JoinGlass";
            jump.Loaded+=(sender,args)=>RenderLens(hero,jump);
            hero.SizeChanged+=(sender,args)=>{if(jump.IsLoaded)RenderLens(hero,jump);};
            playLine.HorizontalAlignment=HorizontalAlignment.Right;
            playLine.VerticalAlignment=VerticalAlignment.Bottom;
            playLine.Margin=new Thickness(0,0,36,26);
            hero.Children.Add(playLine);
            _coverLayers.Add(playLine);
            hero.Children.Add(new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 16, 0, 16), Child = titles });
            outer.Children.Add(hero);

            var chkWrap = new StackPanel();
            var chkHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _chkProgressText = new TextBlock { Text = L.T("chk_progress") + "0 / 4", FontSize = 13,
                Foreground = TextMain, FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(_chkProgressText, Dock.Right);
            chkHead.Children.Add(_chkProgressText);
            _chkProgressBar = new ProgressBar { Height = 5, Minimum = 0, Maximum = 4, Value = 0, Background = BgInput,
                Foreground = Primary, BorderThickness = new Thickness(0), Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            _chkProgressBar.Margin = new Thickness(0,0,0,8);
            chkHead.Children.Add(new TextBlock { Text = L.T("chk_title"), FontSize = 19, Foreground = TextMain,
                FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            chkWrap.Children.Add(chkHead);
            chkWrap.Children.Add(_chkProgressBar);
            _chkStepsPanel = new StackPanel();
            chkWrap.Children.Add(_chkStepsPanel);
            _chkSessionBadge = new TextBlock { Text = L.T("chk_session_idle"), Foreground = TextSub, FontSize = 12, Margin = new Thickness(0, 8, 0, 0) };
            chkWrap.Children.Add(_chkSessionBadge);



            var form = new StackPanel();
            _joinIp = MakeTextBox(_cfg.LastJoinHost, 230);
            _joinIp.LostFocus += (s, e) => { _cfg.LastJoinHost = (_joinIp.Text ?? "").Trim(); SaveConfig(); };
            _joinPort = MakeTextBox(_cfg.LastJoinPort.ToString(), 90);
            _joinPort.LostFocus += (s, e) => { int p; if (int.TryParse((_joinPort.Text ?? "").Trim(), out p) && p > 0) { _cfg.LastJoinPort = p; SaveConfig(); } };
            _joinPass = MakePasswordBox(230);

            _joinConsole = new ComboBox { Width = 260, Height = 36 };
            _joinConsole.Items.Add("series-s (рекомендуется для MP)");
            _joinConsole.Items.Add("series-x (высокая графика)");
            _joinConsole.Items.Add("ps5-pro (PS5 Pro · ультра графика)");
            _joinConsole.SelectedIndex = _cfg.ConsoleProfile == "ps5-pro" ? 2 : (_cfg.ConsoleProfile == "series-x" ? 1 : 0);
            _joinConsole.SelectionChanged += (s, e) =>
            {
                if (_syncingConsoleUi || _joinConsole.SelectedIndex < 0) return;
                string chosen = _joinConsole.SelectedIndex == 2 ? "ps5-pro" : (_joinConsole.SelectedIndex == 1 ? "series-x" : "series-s");
                _cfg.ConsoleProfile = chosen;
                SaveConfig();
                if (ForkKind() == "VODKA")
                {
                    try
                    {
                        var lc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        lc["console"] = chosen;
                        SaveVodkaLauncherConfig(lc, null, null, null);
                    }
                    catch { }
                }
                if (reloadVideo != null) reloadVideo();
            };

            _joinFps = new ComboBox { Width = 120, Height = 36 };
            _joinFps.Items.Add("120"); _joinFps.Items.Add("90"); _joinFps.Items.Add("60"); _joinFps.Items.Add("45"); _joinFps.Items.Add("30");
            _joinFps.SelectedItem = _cfg.FrameRate.ToString();
            if (_joinFps.SelectedIndex < 0) _joinFps.SelectedItem = "60";
            _joinFps.SelectionChanged += (s, e) => { int f; if (_joinFps.SelectedItem != null && int.TryParse(_joinFps.SelectedItem.ToString(), out f)) { _cfg.FrameRate = f; SaveConfig(); } };

            _joinUltrawide = new CheckBox { Content = L.T("play_uw"), IsChecked = _cfg.Ultrawide, Margin = new Thickness(0, 4, 0, 8) };
            _joinUltrawide.Click += (s, e) => { _cfg.Ultrawide = _joinUltrawide.IsChecked == true; SaveConfig(); };
            _joinPingHud = new CheckBox { Content = L.T("play_ping_hud"), IsChecked = _cfg.ShowPingHud, Margin = new Thickness(0, 0, 0, 8) };
            _joinPingHud.Click += (s, e) => { _cfg.ShowPingHud = _joinPingHud.IsChecked == true; SaveConfig(); };
            _joinAmbient = new CheckBox { Content = L.T("play_worldsync"), IsChecked = _cfg.WorldSync, Foreground = TextSub, Margin = new Thickness(0, 0, 0, 8) };
            _joinAmbient.Click += (s, e) => { _cfg.WorldSync = _joinAmbient.IsChecked == true; SaveConfig(); };
            _joinMfgUnlocker = new CheckBox { Content = L.T("play_mfg"), IsChecked = _cfg.EnableMfgUnlocker, Margin = new Thickness(0, 0, 0, 16) };
            _joinMfgUnlocker.Click += (s, e) => { _cfg.EnableMfgUnlocker = _joinMfgUnlocker.IsChecked == true; SaveConfig(); };

            var ipRow = new Grid();
            ipRow.ColumnDefinitions.Add(new ColumnDefinition());
            ipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _joinIp.Width = double.NaN; _joinIp.MinWidth = 148;
            ipRow.Children.Add(_joinIp);
            var pingPill = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 0, 8, 0),
                Height = 36,
                Margin = new Thickness(8, 0, 0, 0)
            };
            _joinPingText = new TextBlock { Text = "Пинг: —", Foreground = TextSub, FontSize = 12, FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
            pingPill.Child = _joinPingText;
            Grid.SetColumn(pingPill, 1);
            ipRow.Children.Add(pingPill);
            var btnPing = MakeButton("↻ Пинг", BgInput, 86, 36);
            btnPing.Margin = new Thickness(8, 0, 0, 0);
            btnPing.Click += (s, e) => RefreshJoinPingAsync();
            Grid.SetColumn(btnPing, 2);
            ipRow.Children.Add(btnPing);

            form.Children.Add(Field(L.T("play_host_ip"), ipRow, 1));
            form.Children.Add(Fields(Field(L.T("play_port"), _joinPort, 2), Field(L.T("play_pass"), _joinPass, 4)));
            form.Children.Add(Fields(Field(L.T("play_console"), _joinConsole, 3), Field(L.T("play_fps"), _joinFps, 2)));
            form.Children.Add(_joinUltrawide);
            form.Children.Add(_joinPingHud);
            form.Children.Add(_joinAmbient);
            form.Children.Add(_joinMfgUnlocker);

            var btnLaunch = MakeButton(L.T("play_launch"), Primary, 200, 44);
            btnLaunch.HorizontalAlignment = HorizontalAlignment.Left;
            btnLaunch.FontSize = 14;
            btnLaunch.Click += (s, e) => LaunchGame(_joinIp.Text.Trim(), _joinPort.Text.Trim(), _joinPass.Password);
            form.Children.Add(btnLaunch);

            _playStatus = new TextBlock { Style = (Style)FindResource("Feedback"), Text = "", Foreground = TextSub, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
            form.Children.Add(_playStatus);

            var columns = new Grid { MaxWidth = 1320, Margin = new Thickness(22, 0, 22, 16) };
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(45, GridUnitType.Star) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(55, GridUnitType.Star) });
            var checklist = MakeCard("", chkWrap);
            var connection = MakeCard(L.T("play_card"), form, "connect");
            var left = new StackPanel();
            var resumeCard = BuildResumeLastSessionCard();
            if (resumeCard is FrameworkElement) ((FrameworkElement)resumeCard).Margin = new Thickness(0, 0, 0, 16);
            left.Children.Add(resumeCard);
            checklist.Margin = new Thickness(0,0,0,16);
            left.Children.Add(checklist);
            var tailscaleCard = BuildTailscaleCard();
            tailscaleCard.Margin = new Thickness(0,0,0,16);
            left.Children.Add(tailscaleCard);
            columns.Children.Add(left);
            columns.Children.Add(connection);
            _coverLayers.Add(left);
            _coverLayers.Add(connection);
            Action arrange = () => {
                bool stacked = columns.ActualWidth < 830;
                if (columns.RowDefinitions.Count == 0) {
                    columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }
                Grid.SetColumnSpan(left, stacked ? 2 : 1);
                Grid.SetRow(connection, stacked ? 1 : 0);
                Grid.SetColumn(connection, stacked ? 0 : 1);
                Grid.SetColumnSpan(connection, stacked ? 2 : 1);
                left.Margin = new Thickness(0,0,stacked ? 0 : 9,0);
                connection.Margin = new Thickness(stacked ? 0 : 9,0,0,16);
                connection.VerticalAlignment = VerticalAlignment.Top;
            };
            arrange();
            columns.SizeChanged += (s,e) => { if (e.WidthChanged) arrange(); };
            outer.Children.Add(columns);

            var recPanel = new StackPanel();
            _favNameBox = MakeTextBox("", 170);
            _favNameBox.ToolTip = L.T("srv_fav_name_ph");
            var btnAddFav = MakeButton(L.T("srv_fav_add"), BgInput, 134, 34);
            btnAddFav.Margin = new Thickness(8, 0, 0, 0);
            btnAddFav.Click += (s, e) => AddCurrentServerToFavorites();
            var favAddRow = WithAction(_favNameBox, btnAddFav);
            favAddRow.Margin = new Thickness(0, 0, 0, 10);
            recPanel.Children.Add(favAddRow);

            recPanel.Children.Add(new TextBlock { Text = L.T("srv_fav_hdr"), Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            _favServersPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            recPanel.Children.Add(_favServersPanel);

            recPanel.Children.Add(new TextBlock { Text = L.T("srv_hist_hdr"), Foreground = TextSub, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 6) });
            _historyServersPanel = new StackPanel();
            recPanel.Children.Add(_historyServersPanel);
            RefreshRecentList();

            var history = MakeCard(L.T("srv_book_title"), recPanel, "recent");
            history.Margin = new Thickness(0);
            left.Children.Add(history);
            Action relocate = () => {
                bool stacked = columns.ActualWidth < 830;
                if (stacked && history.Parent == left) {
                    left.Children.Remove(history);
                    history.Margin = new Thickness(22,0,22,16);
                    outer.Children.Add(history);
                } else if (!stacked && history.Parent == outer) {
                    outer.Children.Remove(history);
                    history.Margin = new Thickness(0);
                    left.Children.Add(history);
                }
            };
            columns.SizeChanged += (s,e) => { if (e.WidthChanged) relocate(); };
            relocate();
            UpdateChecklist();
            return outer;
        }

        private void UpdateChecklist()
        {
            if (_chkStepsPanel == null || _chkProgressBar == null || _chkProgressText == null) return;
            _chkStepsPanel.Children.Clear();

            bool sm = _cfg != null && _cfg.StreamerMode;
            string vpnIp = UpdateSidebarVpnStatus();
            bool s1 = !string.IsNullOrEmpty(vpnIp);
            string forkExe = FindForkExe(_cfg.VodkaDir);
            bool s2 = !string.IsNullOrEmpty(forkExe) && !string.IsNullOrWhiteSpace(_cfg.GameDir) && File.Exists(Path.Combine(_cfg.GameDir, "game_scarlett_master.exe"));
            bool s3 = _me != null && _me.Ok;
            bool isHosting = _serverProc != null && !_serverProc.HasExited;
            string joinIpVal = _joinIp != null ? (_joinIp.Text ?? "").Trim() : (_cfg.LastJoinHost ?? "").Trim();
            bool s4 = isHosting || (!string.IsNullOrWhiteSpace(joinIpVal) && IsAllowedRadminOrLanIp(joinIpVal));
            bool gameRunning = _gameProc != null && !_gameProc.HasExited;

            var preflight = ConnectionDiagnosticsService.EvaluatePreflight(s1, s2, s3, s4, gameRunning);
            int done = preflight.CompletedCount;
            if (_chkProgressBar.Value != done && _chkProgressText.IsVisible)
                Reveal(_chkProgressText, 0, 6, 260, 0);
            _chkProgressBar.Maximum = preflight.TotalCount;
            _chkProgressBar.Value = done;
            _chkProgressBar.Foreground = preflight.ReadyToLaunch ? AccentGreen : Primary;
            _chkProgressText.Text = preflight.ReadyToLaunch
                ? ("✓ " + L.T("chk_ready_launch") + " (" + done + " / " + preflight.TotalCount + ")")
                : (L.T("chk_progress") + done + " / " + preflight.TotalCount);
            _chkProgressText.Foreground = preflight.ReadyToLaunch ? AccentGreen : TextSub;

            if (_chkSessionBadge != null)
            {
                _chkSessionBadge.Text = gameRunning ? ("● " + L.T("chk_session_active")) : ("○ " + L.T("chk_session_idle"));
                _chkSessionBadge.Foreground = gameRunning ? AccentGreen : TextMuted;
            }

            Action<bool, string, string, Action> addStep = (ok, text, btnText, onClick) =>
            {
                int number = _chkStepsPanel.Children.Count + 1;
                var row = new DockPanel();
                row.MinHeight = 53;
                var badge = new Border
                {
                    Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                    Background = ok ? AccentGreen : BgInput,
                    BorderBrush = ok ? AccentGreen : BorderCol, BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = ok ? "✓" : number.ToString("00"), FontSize = 12,
                        FontFamily = RoundFont, FontWeight = FontWeights.Bold, Foreground = ok ? BgSidebar : Primary,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                badge.Margin = new Thickness(0,0,10,0);
                row.Children.Add(badge);
                if (!ok && !string.IsNullOrEmpty(btnText) && onClick != null)
                {
                    var b = MakeButton(btnText, BgInput, 88, 30);
                    b.FontSize = 12;
                    b.HorizontalAlignment = HorizontalAlignment.Left;
                    b.Margin = new Thickness(10, 0, 0, 0);
                    b.Click += (s, e) => onClick();
                    DockPanel.SetDock(b, Dock.Right);
                    row.Children.Add(b);
                }
                int prefix = text.IndexOf(". ", StringComparison.Ordinal);
                string play = L.T("play_now").Substring(1).Trim();
                row.Children.Add(new TextBlock
                {
                    Text = (prefix == 1 ? text.Substring(3) : text).Replace("▶ " + play, ActionCase(play)),
                    Margin = new Thickness(0, 7, 0, 7), VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ok ? AccentGreen : TextSub, FontSize = 13, LineHeight = 18,
                    TextWrapping = TextWrapping.Wrap
                });
                _chkStepsPanel.Children.Add(new Border { Child = row, BorderBrush = BorderCol,
                    BorderThickness = new Thickness(0,0,0,number == 4 ? 0 : 1) });
            };

            string shownVpnIp = StreamerPrivacyService.MaskIp(vpnIp, sm);
            string netName = FriendsRoomService.DetectNetworkLabel(vpnIp);
            string vpnLabel = L.T("net_this_pc") + ": " + netName + " (" + shownVpnIp + ")";
            addStep(s1, s1 ? vpnLabel : L.T("chk_vpn_off"), L.T("chk_btn_refresh"), () =>
            {
                _radminIp = DetectRadminIp();
                if (_hostBind != null) _hostBind.Text = _radminIp;
                UpdateChecklist();
            });
            addStep(s2, s2 ? (L.T("chk_s2_ok") + Path.GetFileName(forkExe)) : L.T("chk_s2_no"), L.T("chk_btn_go"), () => SelectPage(6));
            addStep(s3, s3 ? (L.T("chk_s3_ok") + StreamerPrivacyService.MaskUsername(_me.Username, sm)) : L.T("chk_s3_no"), L.T("chk_btn_go"), () => SelectPage(5));
            addStep(s4, isHosting ? L.T("chk_s4_host") : (s4 ? (L.T("net_host_addr") + ": " + StreamerPrivacyService.MaskIp(joinIpVal, sm)) : L.T("chk_s4_no")), L.T("chk_btn_go"), () => SelectPage(2));
        }

        private static Brush PingBrush(int ms)
        {
            if (ms < 0) return TextSub;
            if (ms <= 45) return AccentGreen;
            if (ms <= 100) return AccentWarn;
            return AccentCoral;
        }

        private static string PingLabel(int ms)
        {
            return ms >= 0 ? ("● " + ms + " мс") : "—";
        }

        private bool _joinPingBusy;
        private void RefreshJoinPingAsync()
        {
            if (_joinIp == null || _joinPingText == null) return;
            string ip = (_joinIp.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(ip))
            {
                _lastJoinPingMs = -1;
                _lastJoinPingIp = "";
                _joinPingText.Text = "Пинг: —";
                _joinPingText.Foreground = TextSub;
                if (_heroPingText != null) { _heroPingText.Text = "● Пинг: —"; _heroPingText.Foreground = TextSub; }
                return;
            }
            if (_joinPingBusy) return;
            _joinPingBusy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int ms = SocialService.MeasurePingMs(ip, _radminIp);
                int curPort = 7777;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _joinPingBusy = false;
                    if (_joinPingText == null || _joinIp == null) return;
                    // Ignore stale ping result if user already changed the IP field
                    if (!string.Equals((_joinIp.Text ?? "").Trim(), ip, StringComparison.OrdinalIgnoreCase)) return;
                    if (_joinPort != null) int.TryParse((_joinPort.Text ?? "").Trim(), out curPort);
                    string addrKey = ServerBookHelper.NormalizeAddress(ip, curPort);
                    if (ms >= 0)
                    {
                        _lastJoinPingMs = ms;
                        _lastJoinPingIp = ip;
                        _joinPingMisses = 0;
                        string msTxt = ms == 0 ? "<1 мс" : (ms + " мс");
                        _joinPingText.Text = "Пинг: " + msTxt;
                        _joinPingText.Foreground = PingBrush(ms);
                        if (_heroPingText != null) { _heroPingText.Text = "● Пинг: " + msTxt; _heroPingText.Foreground = PingBrush(ms); }
                        if (!string.IsNullOrEmpty(addrKey))
                        {
                            ServerBookHelper.UpdatePing(_cfg, addrKey, ms);
                            SaveConfig();
                            RefreshRecentList();
                        }
                    }
                    else
                    {
                        if (string.Equals(_lastJoinPingIp, ip, StringComparison.OrdinalIgnoreCase) && _lastJoinPingMs >= 0 && _joinPingMisses < 2)
                        {
                            _joinPingMisses++;
                            return;
                        }
                        _lastJoinPingMs = -1;
                        _lastJoinPingIp = ip;
                        _joinPingMisses = 0;
                        _joinPingText.Text = "Пинг: нет ответа";
                        _joinPingText.Foreground = TextSub;
                        if (_heroPingText != null) { _heroPingText.Text = "● Пинг: —"; _heroPingText.Foreground = TextSub; }
                    }
                }));
            });
        }

        private void SelectServerEntry(string address)
        {
            string h; int p;
            if (!ServerBookHelper.TrySplitAddress(address, out h, out p)) return;
            if (_joinIp != null) _joinIp.Text = h;
            if (_joinPort != null) _joinPort.Text = p.ToString();
            RefreshJoinPingAsync();
        }

        private void AddCurrentServerToFavorites()
        {
            string ip = _joinIp != null ? (_joinIp.Text ?? "").Trim() : "";
            int port = 7777;
            if (_joinPort != null) int.TryParse((_joinPort.Text ?? "").Trim(), out port);
            if (string.IsNullOrWhiteSpace(ip))
            {
                if (_playStatus != null) { _playStatus.Foreground = AccentWarn; _playStatus.Text = L.T("diag_srv_empty_h"); }
                return;
            }
            string name = _favNameBox != null ? (_favNameBox.Text ?? "").Trim() : "";
            if (ServerBookHelper.AddOrUpdateFavorite(_cfg, name, ip, port, _lastJoinPingMs))
            {
                if (_favNameBox != null) _favNameBox.Text = "";
                SaveConfig();
                RefreshRecentList();
            }
        }

        private void PingServerEntryAsync(string address)
        {
            string h; int p;
            if (!ServerBookHelper.TrySplitAddress(address, out h, out p)) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int ms = SocialService.MeasurePingMs(h, _radminIp);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ServerBookHelper.UpdatePing(_cfg, address, ms);
                    SaveConfig();
                    RefreshRecentList();
                }));
            });
        }

        private Border BuildServerRow(ServerEntry entry, bool isFavorite)
        {
            var card = new Border
            {
                Background = BgInput,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var dock = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var btnSel = MakeButton(L.T("srv_btn_select"), Primary, 76, 26);
            btnSel.FontSize = 11;
            btnSel.Click += (s, e) => SelectServerEntry(entry.Address);
            actions.Children.Add(btnSel);

            var btnPing = MakeButton("↻", BgCard, 28, 26);
            btnPing.Margin = new Thickness(5, 0, 0, 0);
            btnPing.FontSize = 11;
            btnPing.ToolTip = L.T("ping_btn");
            btnPing.Click += (s, e) => PingServerEntryAsync(entry.Address);
            actions.Children.Add(btnPing);

            if (!isFavorite)
            {
                var btnStar = MakeButton("☆", BgCard, 28, 26);
                btnStar.Margin = new Thickness(5, 0, 0, 0);
                btnStar.FontSize = 12;
                btnStar.Foreground = AccentWarn;
                btnStar.ToolTip = L.T("srv_fav_add");
                btnStar.Click += (s, e) =>
                {
                    string h; int p;
                    if (ServerBookHelper.TrySplitAddress(entry.Address, out h, out p))
                    {
                        ServerBookHelper.AddOrUpdateFavorite(_cfg, entry.Name, h, p, entry.LastPingMs);
                        SaveConfig();
                        RefreshRecentList();
                    }
                };
                actions.Children.Add(btnStar);
            }

            var btnDel = MakeButton("✕", BgCard, 26, 26);
            btnDel.Margin = new Thickness(5, 0, 0, 0);
            btnDel.FontSize = 11;
            btnDel.Foreground = AccentCoral;
            btnDel.Click += (s, e) =>
            {
                if (isFavorite)
                    ServerBookHelper.RemoveFavorite(_cfg, entry.Address);
                else
                {
                    _cfg.ConnectionHistory.RemoveAll(x => string.Equals(x.Address, entry.Address, StringComparison.OrdinalIgnoreCase));
                    _cfg.RecentServers.RemoveAll(x => string.Equals(x, entry.Address, StringComparison.OrdinalIgnoreCase));
                }
                SaveConfig();
                RefreshRecentList();
            };
            actions.Children.Add(btnDel);

            DockPanel.SetDock(actions, Dock.Right);
            dock.Children.Add(actions);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            if(isFavorite)info.Children.Add(Badge(entry.Address,false));
            string title = string.IsNullOrWhiteSpace(entry.Name) ? entry.Address : (entry.Name + "  (" + entry.Address + ")");
            info.Children.Add(new TextBlock
            {
                Text = (isFavorite ? "★ " : "") + title,
                Foreground = TextMain,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            string pingStr = entry.LastPingMs >= 0
                ? (L.T("ping_lbl") + " " + entry.LastPingMs + " " + L.T("ping_ms"))
                : L.T("srv_ping_unk");
            string timeStr = "";
            if (!string.IsNullOrWhiteSpace(entry.LastConnectedUtc))
            {
                DateTime dt;
                if (DateTime.TryParse(entry.LastConnectedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out dt))
                    timeStr = " • " + dt.ToLocalTime().ToString("dd.MM HH:mm");
            }
            info.Children.Add(new TextBlock
            {
                Text = pingStr + timeStr,
                Foreground = entry.LastPingMs >= 0 ? PingBrush(entry.LastPingMs) : TextMuted,
                FontSize = 11
            });
            dock.Children.Add(info);
            card.Child = dock;
            return card;
        }

        private void RefreshRecentList()
        {
            if (_favServersPanel == null || _historyServersPanel == null) return;
            _favServersPanel.Children.Clear();
            _historyServersPanel.Children.Clear();

            if (_cfg.FavoriteServers == null || _cfg.FavoriteServers.Count == 0)
            {
                _favServersPanel.Children.Add(new TextBlock { Text = L.T("srv_fav_empty"), Foreground = TextMuted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
            else
            {
                foreach (var fav in _cfg.FavoriteServers)
                    _favServersPanel.Children.Add(BuildServerRow(fav, true));
            }

            if (_cfg.ConnectionHistory == null || _cfg.ConnectionHistory.Count == 0)
            {
                _historyServersPanel.Children.Add(new TextBlock { Text = L.T("srv_hist_empty"), Foreground = TextMuted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
            else
            {
                foreach (var h in _cfg.ConnectionHistory.Take(8))
                    _historyServersPanel.Children.Add(BuildServerRow(h, false));
            }
        }

        // ---- PAGE 1: HOST (RADMIN ONLY, MAX 10) ----
        private UIElement BuildHostTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("host_title"), L.T("host_sub"), "tab_host.jpg"));

            var form = new StackPanel();
            _hostBind = MakeTextBox(_radminIp, 210);
            var btnDetect = MakeButton("Обновить IP", BgInput, 125, 36);
            btnDetect.Margin = new Thickness(8, 0, 0, 0);
            btnDetect.Click += (s, e) => { _radminIp = DetectRadminIp(); _hostBind.Text = _radminIp; _sideIp.Text = _radminIp; };
            var bindRow = WithAction(_hostBind, btnDetect);

            _hostPort = MakeTextBox(_cfg.HostPort.ToString(), 90);
            _hostPort.LostFocus += (s, e) => { int p; if (int.TryParse((_hostPort.Text ?? "").Trim(), out p) && p > 0) { _cfg.HostPort = p; SaveConfig(); } };
            _hostName = MakeTextBox(_cfg.HostName, 280);
            _hostName.LostFocus += (s, e) => { _cfg.HostName = (_hostName.Text ?? "").Trim(); SaveConfig(); };
            _hostMotd = MakeTextBox(_cfg.HostMotd, 360);
            _hostMotd.LostFocus += (s, e) => { _cfg.HostMotd = (_hostMotd.Text ?? "").Trim(); SaveConfig(); };
            _hostPass = MakePasswordBox(230);

            _hostMaxPlayers = new ComboBox { Width = 120, Height = 36 };
            for (int i = 2; i <= 10; i++) _hostMaxPlayers.Items.Add(i);
            _hostMaxPlayers.SelectedItem = Math.Max(2, Math.Min(10, _cfg.HostMaxPlayers));
            _hostMaxPlayers.SelectionChanged += (s, e) => { if (CanAdmin && _hostMaxPlayers.SelectedItem is int) { _cfg.HostMaxPlayers = (int)_hostMaxPlayers.SelectedItem; SaveConfig(); } };

            _hostPvp = new ComboBox { Width = 140, Height = 36 };
            _hostPvp.Items.Add("off"); _hostPvp.Items.Add("opt-in"); _hostPvp.Items.Add("on");
            _hostPvp.SelectedItem = _cfg.HostPvp ?? "off";
            _hostPvp.SelectionChanged += (s, e) => { if (CanAdmin && _hostPvp.SelectedItem != null) { _cfg.HostPvp = _hostPvp.SelectedItem.ToString(); SaveConfig(); } };
            var pvpRow = new DockPanel();
            pvpRow.Children.Add(_hostPvp);
            pvpRow.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "off = пассажир садится на F (on = выкидывает водителя)", Foreground = TextSub, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });

            _hostAmbient = new CheckBox { Content = "World Sync (трафик/NPC) — НЕ рекомендуется (лаги, рассинхрон и краш пула педов)", IsChecked = _cfg.HostAmbient, Foreground = TextSub, Margin = new Thickness(0, 4, 0, 8) };
            _hostAmbient.Click += (s, e) => { _cfg.HostAmbient = _hostAmbient.IsChecked == true; SaveConfig(); };
            _hostVoice = new CheckBox { Content = "Голосовой чат сервера (voice)", IsChecked = _cfg.HostVoice, Margin = new Thickness(0, 0, 0, 16) };
            _hostVoice.Click += (s, e) => { _cfg.HostVoice = _hostVoice.IsChecked == true; SaveConfig(); };

            form.Children.Add(Fields(Field("Radmin IP (bind):", bindRow, 5), Field("Порт (UDP):", _hostPort, 2),
                Field("Название сервера:", _hostName, 4)));
            form.Children.Add(Fields(Field("Приветствие (MOTD):", _hostMotd, 5), Field("Пароль (необяз.):", _hostPass, 3),
                Field("Макс. игроков (2–10):", _hostMaxPlayers, 3)));
            form.Children.Add(FieldRow("Режим PvP:", pvpRow));
            form.Children.Add(new TextBlock { Text = "Совместная езда: 1) Водитель садится за руль ПЕРВЫМ  2) Пассажир жмёт F (при PvP=off) или F8 → Players → водитель → F6.", Foreground = AccentWarn, FontSize = 12, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap });
            form.Children.Add(_hostAmbient);
            form.Children.Add(_hostVoice);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            _btnHostToggle = MakeButton(L.T("host_start"), Primary, 196, 40);
            _btnHostToggle.Click += (s, e) => { if (_serverProc == null || _serverProc.HasExited) StartServer(); else StopServer(); };
            _btnJoinOwn = MakeButton(L.T("host_join_own"), BgInput, 192, 40);
            _btnJoinOwn.Margin = new Thickness(8, 0, 0, 0);
            _btnJoinOwn.IsEnabled = false;
            _btnJoinOwn.Click += (s, e) => LaunchGame(_hostBind.Text.Trim(), _hostPort.Text.Trim(), _hostPass.Password);
            _btnInviteAll = MakeButton(L.T("host_invite_all"), BgInput, 196, 40);
            _btnInviteAll.Margin = new Thickness(8, 0, 0, 0);
            _btnInviteAll.IsEnabled = false;
            _btnInviteAll.Click += (s, e) => InviteAllOnlineFriends();
            btnRow.Children.Add(_btnHostToggle);
            btnRow.Children.Add(_btnJoinOwn);
            btnRow.Children.Add(_btnInviteAll);
            form.Children.Add(btnRow);
            form.Children.Add(Ports());

            _hostStatus = new TextBlock { Text = "Сервер остановлен. Если порт занят старым revived-server — он освободится автоматически.", Foreground = TextSub, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
            form.Children.Add(_hostStatus);

            outer.Children.Add(MakeCard(L.T("host_card"), form, "host"));

            _hostLog = new TextBox
            {
                Height = 165,
                IsReadOnly = true,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = RoundFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Top
            };
            outer.Children.Add(MakeCard(L.T("host_console"), _hostLog, "console"));
            return outer;
        }

        // ---- PAGE 2: MODS & MOD BROWSER ----
        private UIElement BuildModsTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("mods_title"), L.T("mods_sub"), "tab_mods.jpg"));

            // 0) EXCLUSIVE FEATURED MOD (above all other mods, glowing gold border)
            foreach(var descriptor in Exclusives())outer.Children.Add(descriptor.Card(descriptor));

            // 1) Installed mods card
            var instWrap = new StackPanel();
            var instBtns = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var btnAddMod = MakeButton(L.T("mods_add_file"), Primary, 200, 36);
            btnAddMod.Margin = new Thickness(0, 0, 8, 6);
            btnAddMod.Click += (s, e) => AddLocalModFile();
            var btnTransferMods = MakeButton(GT("⇄ Перенести моды", "⇄ Transfer mods", "⇄ Перенести моди"), BgInput, 178, 36);
            btnTransferMods.Margin = new Thickness(0, 0, 8, 6);
            btnTransferMods.ToolTip = GT("Перенести моды (.dll) и плагины (.asi) между форками", "Transfer mods (.dll) and plugins (.asi) between forks", "Перенести моди (.dll) і плагіни (.asi) між форками");
            btnTransferMods.Click += (s, e) => ShowModTransferDialog();
            var btnOpenMods = MakeButton(L.T("mods_open_dir"), BgInput, 165, 36);
            btnOpenMods.Margin = new Thickness(0, 0, 8, 6);
            btnOpenMods.Click += (s, e) => { try { Process.Start("explorer.exe", GetActiveModsDir()); } catch { } };
            var btnRefMods = MakeButton(L.T("mods_refresh"), BgInput, 120, 36);
            btnRefMods.Margin = new Thickness(0, 0, 0, 6);
            btnRefMods.Click += (s, e) => RefreshInstalledMods();
            instBtns.Children.Add(btnAddMod);
            instBtns.Children.Add(btnTransferMods);
            instBtns.Children.Add(btnOpenMods);
            instBtns.Children.Add(btnRefMods);
            instWrap.Children.Add(instBtns);

            // Custom Mods Folder selector bar (allows choosing any folder manually or resetting to auto fork mods\)
            var modsDirBorder = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var modsDirStack = new StackPanel();
            modsDirStack.Children.Add(new TextBlock
            {
                Text = GT("Папка модов (своя или авто из форка):", "Mods folder (custom or auto from fork):", "Папка модів (власна або авто з форка):"),
                Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6)
            });
            var modsDirRow = new DockPanel();
            var btnResetModsDir = MakeButton(GT("Сбросить", "Reset", "Скинути"), BgCard, 98, 32);
            btnResetModsDir.Margin = new Thickness(6, 0, 0, 0);
            btnResetModsDir.ToolTip = GT("Вернуть автоматическую папку mods активного форка", "Reset to active fork's automatic mods folder", "Повернути автоматичну папку mods активного форка");
            var btnApplyModsDir = MakeButton(GT("Применить", "Apply", "Застосувати"), Primary, 108, 32);
            btnApplyModsDir.Margin = new Thickness(6, 0, 0, 0);
            var btnPickModsDir = MakeButton(GT("Выбрать папку...", "Choose folder...", "Обрати папку..."), BgCard, 148, 32);
            btnPickModsDir.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(btnResetModsDir, Dock.Right);
            DockPanel.SetDock(btnApplyModsDir, Dock.Right);
            DockPanel.SetDock(btnPickModsDir, Dock.Right);
            _customModsDirBox = MakeTextBox(!string.IsNullOrWhiteSpace(_cfg.CustomModsDir) ? _cfg.CustomModsDir : GetActiveModsDir(), 260);
            _customModsDirBox.Height = 32;
            Action<string> setCustomModsDir = newPath =>
            {
                string clean = (newPath ?? "").Trim();
                if (string.IsNullOrEmpty(clean))
                {
                    _cfg.CustomModsDir = "";
                    SaveConfig();
                    string autoDir = GetActiveModsDir();
                    _customModsDirBox.Text = (_cfg.StreamerMode) ? StreamerPrivacyService.MaskPath(autoDir, true) : autoDir;
                    RefreshInstalledMods();
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentGreen; _modsMsg.Text = GT("Папка модов сброшена на автоматическую.", "Mods folder reset to automatic.", "Папку модів скинуто на автоматичну."); }
                    return;
                }
                try
                {
                    Directory.CreateDirectory(clean);
                    _cfg.CustomModsDir = clean;
                    SaveConfig();
                    _customModsDirBox.Text = (_cfg.StreamerMode) ? StreamerPrivacyService.MaskPath(clean, true) : clean;
                    RefreshInstalledMods();
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentGreen; _modsMsg.Text = GT("✓ Папка модов установлена: ", "✓ Mods folder set: ", "✓ Папку модів встановлено: ") + StreamerPrivacyService.MaskPath(clean, _cfg.StreamerMode); }
                }
                catch (Exception ex)
                {
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentCoral; _modsMsg.Text = GT("Ошибка папки модов: ", "Mods folder error: ", "Помилка папки модів: ") + ex.Message; }
                }
            };
            btnPickModsDir.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = GT("Выберите папку для модов GTA VI", "Select GTA VI mods folder", "Оберіть папку для модів GTA VI"), SelectedPath = GetActiveModsDir() })
                {
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                        setCustomModsDir(dlg.SelectedPath);
                }
            };
            btnApplyModsDir.Click += (s, e) =>
            {
                string typed = (_customModsDirBox.Text ?? "").Trim();
                if (typed.Contains("***")) return;
                setCustomModsDir(typed);
            };
            btnResetModsDir.Click += (s, e) => setCustomModsDir("");
            modsDirRow.Children.Add(btnResetModsDir);
            modsDirRow.Children.Add(btnApplyModsDir);
            modsDirRow.Children.Add(btnPickModsDir);
            modsDirRow.Children.Add(_customModsDirBox);
            modsDirStack.Children.Add(modsDirRow);

            modsDirStack.Children.Add(new TextBlock
            {
                Text = GT("Папка плагинов .asi (своя или авто из форка):", "Plugins folder .asi (custom or auto from fork):", "Папка плагінів .asi (власна або авто з форка):"),
                Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6)
            });
            var plugDirRow = new DockPanel();
            var btnResetPlugDir = MakeButton(GT("Сбросить", "Reset", "Скинути"), BgCard, 98, 32);
            btnResetPlugDir.Margin = new Thickness(6, 0, 0, 0);
            btnResetPlugDir.ToolTip = GT("Вернуть автоматическую папку plugins активного форка", "Reset to active fork's automatic plugins folder", "Повернути автоматичну папку plugins активного форка");
            var btnApplyPlugDir = MakeButton(GT("Применить", "Apply", "Застосувати"), Primary, 108, 32);
            btnApplyPlugDir.Margin = new Thickness(6, 0, 0, 0);
            var btnPickPlugDir = MakeButton(GT("Выбрать папку...", "Choose folder...", "Обрати папку..."), BgCard, 148, 32);
            btnPickPlugDir.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(btnResetPlugDir, Dock.Right);
            DockPanel.SetDock(btnApplyPlugDir, Dock.Right);
            DockPanel.SetDock(btnPickPlugDir, Dock.Right);
            _customPluginsDirBox = MakeTextBox(!string.IsNullOrWhiteSpace(_cfg.CustomPluginsDir) ? _cfg.CustomPluginsDir : GetActivePluginsDir(), 260);
            _customPluginsDirBox.Height = 32;
            Action<string> setCustomPluginsDir = newPath =>
            {
                string clean = (newPath ?? "").Trim();
                if (string.IsNullOrEmpty(clean))
                {
                    _cfg.CustomPluginsDir = "";
                    SaveConfig();
                    string autoDir = GetActivePluginsDir();
                    _customPluginsDirBox.Text = _cfg.StreamerMode ? StreamerPrivacyService.MaskPath(autoDir, true) : autoDir;
                    RefreshInstalledMods();
                    RefreshViceTwiceStatus();
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentGreen; _modsMsg.Text = GT("Папка плагинов сброшена на автоматическую.", "Plugins folder reset to automatic.", "Папку плагінів скинуто на автоматичну."); }
                    return;
                }
                try
                {
                    Directory.CreateDirectory(clean);
                    _cfg.CustomPluginsDir = clean;
                    SaveConfig();
                    _customPluginsDirBox.Text = _cfg.StreamerMode ? StreamerPrivacyService.MaskPath(clean, true) : clean;
                    RefreshInstalledMods();
                    RefreshViceTwiceStatus();
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentGreen; _modsMsg.Text = GT("✓ Папка плагинов установлена: ", "✓ Plugins folder set: ", "✓ Папку плагінів встановлено: ") + StreamerPrivacyService.MaskPath(clean, _cfg.StreamerMode); }
                }
                catch (Exception ex)
                {
                    if (_modsMsg != null) { _modsMsg.Foreground = AccentCoral; _modsMsg.Text = GT("Ошибка папки плагинов: ", "Plugins folder error: ", "Помилка папки плагінів: ") + ex.Message; }
                }
            };
            btnPickPlugDir.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = GT("Выберите папку для плагинов (.asi)", "Select plugins (.asi) folder", "Оберіть папку для плагінів (.asi)"), SelectedPath = GetActivePluginsDir() })
                {
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                        setCustomPluginsDir(dlg.SelectedPath);
                }
            };
            btnApplyPlugDir.Click += (s, e) =>
            {
                string typed = (_customPluginsDirBox.Text ?? "").Trim();
                if (typed.Contains("***")) return;
                setCustomPluginsDir(typed);
            };
            btnResetPlugDir.Click += (s, e) => setCustomPluginsDir("");
            plugDirRow.Children.Add(btnResetPlugDir);
            plugDirRow.Children.Add(btnApplyPlugDir);
            plugDirRow.Children.Add(btnPickPlugDir);
            plugDirRow.Children.Add(_customPluginsDirBox);
            modsDirStack.Children.Add(plugDirRow);
            modsDirBorder.Child = modsDirStack;
            instWrap.Children.Add(modsDirBorder);

            // Mod Profiles bar (non-destructive toggling of .disabled suffixes)
            var profBoxBorder = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var profWrap = new StackPanel();
            profWrap.Children.Add(new TextBlock { Text = L.T("mod_prof_hdr"), Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });

            var profRow1 = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            _modProfileBox = new ComboBox { Width = 210, Height = 32, Margin = new Thickness(0, 0, 8, 4) };
            var btnApplyProf = MakeButton(L.T("mod_prof_apply"), Primary, 112, 32);
            btnApplyProf.Margin = new Thickness(0, 0, 8, 4);
            btnApplyProf.Click += (s, e) => ApplySelectedModProfile();
            var btnSaveProf = MakeButton(L.T("mod_prof_save"), BgCard, 146, 32);
            btnSaveProf.Foreground = TextMain;
            btnSaveProf.BorderBrush = BorderCol;
            btnSaveProf.BorderThickness = new Thickness(1);
            btnSaveProf.Margin = new Thickness(0, 0, 8, 4);
            btnSaveProf.Click += (s, e) => SaveCurrentToSelectedModProfile();
            var btnDelProf = MakeButton(L.T("mod_prof_del"), BgCard, 96, 32);
            btnDelProf.Foreground = AccentCoral;
            btnDelProf.BorderBrush = BorderCol;
            btnDelProf.BorderThickness = new Thickness(1);
            btnDelProf.Margin = new Thickness(0, 0, 0, 4);
            btnDelProf.Click += (s, e) => DeleteSelectedModProfile();
            profRow1.Children.Add(_modProfileBox);
            profRow1.Children.Add(btnApplyProf);
            profRow1.Children.Add(btnSaveProf);
            profRow1.Children.Add(btnDelProf);
            profWrap.Children.Add(profRow1);

            var profRow2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            _modProfileNameBox = MakeTextBox("", 210);
            _modProfileNameBox.Height = 32;
            _modProfileNameBox.ToolTip = L.T("mod_prof_name");
            var btnNewProf = MakeButton("+ " + L.T("mod_prof_new"), BgCard, 112, 32);
            btnNewProf.Foreground = TextMain;
            btnNewProf.BorderBrush = BorderCol;
            btnNewProf.BorderThickness = new Thickness(1);
            btnNewProf.Margin = new Thickness(8, 0, 0, 0);
            btnNewProf.Click += (s, e) => CreateNewModProfile();
            profRow2.Children.Add(_modProfileNameBox);
            profRow2.Children.Add(btnNewProf);
            profWrap.Children.Add(profRow2);

            profWrap.Children.Add(new TextBlock { Text = L.T("mod_prof_safe"), Foreground = TextMuted, FontSize = 11, TextWrapping = TextWrapping.Wrap });
            profBoxBorder.Child = profWrap;
            instWrap.Children.Add(profBoxBorder);

            _modConflictsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            instWrap.Children.Add(_modConflictsPanel);

            _installedModsPanel = new StackPanel();
            instWrap.Children.Add(_installedModsPanel);
            _modsMsg = new TextBlock { Style = (Style)FindResource("Feedback"), Text = "", Foreground = AccentGreen, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            instWrap.Children.Add(_modsMsg);
            outer.Children.Add(MakeCard(L.T("mods_installed"), instWrap, "installed"));

            // 2) Mod Browser card (PortWatch GTA VI full catalog with icons, banners & category filters)
            var brWrap = new StackPanel();
            _modSearchBox = MakeTextBox("", 330);
            _modSearchBox.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { _modPageLimit = 30; LoadPortWatchMods(_modSearchBox.Text.Trim()); } };
            var btnSearch = MakeButton(L.T("mods_search"), BgInput, 116, 36);
            btnSearch.Margin = new Thickness(8, 0, 0, 0);
            btnSearch.Click += (s, e) => { _modPageLimit = 30; LoadPortWatchMods(_modSearchBox.Text.Trim()); };
            var btnCatalogRef = MakeButton("↻", BgInput, 40, 36);
            btnCatalogRef.Margin = new Thickness(8, 0, 0, 0);
            btnCatalogRef.Click += (s, e) => { _portwatchCatalog = null; _modPageLimit = 30; LoadPortWatchMods(_modSearchBox.Text.Trim()); };
            _modCountText = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            var searchActions = new StackPanel { Orientation = Orientation.Horizontal };
            searchActions.Children.Add(btnSearch);
            searchActions.Children.Add(btnCatalogRef);
            searchActions.Children.Add(_modCountText);
            var searchRow = WithAction(_modSearchBox, searchActions);
            searchRow.Margin = new Thickness(0, 0, 0, 12);
            brWrap.Children.Add(searchRow);

            // Category filters (All, Fun, Menus, Graphics, Hooks, Fixes, Launchers, Multiplayer, Other)
            _modCatFilterBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            RebuildModCategoryBar();
            brWrap.Children.Add(_modCatFilterBar);

            _modDirectUrlBox = MakeTextBox("", 330);
            _modDirectUrlBox.ToolTip = "owner/repo или прямая ссылка на .dll / .asi / .zip";
            var btnDirect = MakeButton(L.T("mods_install_url"), BgInput, 252, 36);
            btnDirect.Margin = new Thickness(8, 0, 0, 0);
            btnDirect.Click += (s, e) => InstallModFromUrlOrRepo(_modDirectUrlBox.Text.Trim(), "Custom Mod");
            var directRow = WithAction(_modDirectUrlBox, btnDirect);
            directRow.Margin = new Thickness(0, 0, 0, 12);
            brWrap.Children.Add(directRow);

            _modBrowserPanel = new StackPanel();
            _modBrowserPanel.Children.Add(new TextBlock { Text = "Загрузка каталога модов GTA VI (PortWatch)...", Foreground = TextSub, TextWrapping = TextWrapping.Wrap });
            brWrap.Children.Add(_modBrowserPanel);
            outer.Children.Add(MakeCard(L.T("mods_browser"), brWrap, "browser"));

            RefreshInstalledMods();
            return outer;
        }

        private void RebuildModCategoryBar()
        {
            if (_modCatFilterBar == null) return;
            _modCatFilterBar.Children.Clear();
            var cats = new[]
            {
                new[] { "all",         L.T("mods_cat_all") },
                new[] { "fun",         L.T("mods_cat_fun") },
                new[] { "menus",       L.T("mods_cat_menus") },
                new[] { "graphics",    L.T("mods_cat_gfx") },
                new[] { "hooks",       L.T("mods_cat_hooks") },
                new[] { "fixes",       L.T("mods_cat_fixes") },
                new[] { "launchers",   L.T("mods_cat_launch") },
                new[] { "multiplayer", L.T("mods_cat_mp") },
                new[] { "other",       L.T("mods_cat_other") }
            };
            foreach (var c in cats)
            {
                string catCode = c[0];
                bool active = string.Equals(_modActiveCategory, catCode, StringComparison.OrdinalIgnoreCase);
                var b = new Button
                {
                    Content = c[1],
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(0, 0, 8, 8),
                    FontSize = 12,
                    Background = active ? NavActiveBg : BgInput,
                    Foreground = active ? Primary : TextSub
                };
                b.Click += (s, e) =>
                {
                    _modActiveCategory = catCode;
                    _modPageLimit = 30;
                    RebuildModCategoryBar();
                    if (_portwatchCatalog != null) RenderPortWatchMods(_modSearchBox != null ? _modSearchBox.Text.Trim() : "");
                };
                _modCatFilterBar.Children.Add(b);
            }
        }

        private void RefreshInstalledMods()
        {
            if (_installedModsPanel == null) return;
            _installedModsPanel.Children.Clear();
            string mdir = GetActiveModsDir();
            string forkRoot = Path.GetDirectoryName(mdir) ?? _rootDir;
            RefreshModProfilesCombo();
            RefreshModConflicts(forkRoot);
            string pdir = GetActivePluginsDir();
            string sdir = Path.Combine(forkRoot, "scripts");

            var entries = new List<Tuple<string, string, string>>(); // (fullPath, folderTag, dirLabel)
            if (Directory.Exists(mdir))
            {
                foreach (var f in Directory.GetFiles(mdir))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (n.EndsWith(".dll") || n.EndsWith(".asi") || n.EndsWith(".dll.disabled") || n.EndsWith(".asi.disabled"))
                        entries.Add(Tuple.Create(f, "mods", mdir));
                }
            }
            if (Directory.Exists(pdir))
            {
                foreach (var f in Directory.GetFiles(pdir))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (n.EndsWith(".dll") || n.EndsWith(".asi") || n.EndsWith(".dll.disabled") || n.EndsWith(".asi.disabled"))
                        entries.Add(Tuple.Create(f, "plugins", pdir));
                }
            }
            if (Directory.Exists(sdir))
            {
                foreach (var f in Directory.GetFiles(sdir))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (n.EndsWith(".luau") || n.EndsWith(".luau.disabled"))
                        entries.Add(Tuple.Create(f, "scripts", sdir));
                }
            }

            entries = entries
                .OrderBy(t => t.Item2 == "mods" ? 0 : (t.Item2 == "plugins" ? 1 : 2))
                .ThenBy(t => Path.GetFileName(t.Item1), StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (entries.Count == 0)
            {
                _installedModsPanel.Children.Add(new TextBlock { Text = L.T("mods_empty"), Foreground = TextSub });
                if (_portwatchCatalog != null && !_refreshingBrowserFromMods)
                {
                    _refreshingBrowserFromMods = true;
                    try { RenderPortWatchMods(_modSearchBox != null ? _modSearchBox.Text.Trim() : ""); }
                    finally { _refreshingBrowserFromMods = false; }
                }
                return;
            }

            foreach (var entry in entries)
            {
                string full = entry.Item1;
                string tag = entry.Item2;
                string dirLabel = entry.Item3;
                string name = Path.GetFileName(full);
                bool disabled = name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                bool isCore = name.IndexOf("revived-", StringComparison.OrdinalIgnoreCase) >= 0;
                long kb = Math.Max(1, new FileInfo(full).Length / 1024);

                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                if (!isCore)
                {
                    var btnDel = MakeButton(L.T("mods_delete"), BgInput, 88, 28);
                    btnDel.Foreground = AccentCoral;
                    btnDel.Margin = new Thickness(8, 0, 0, 0);
                    btnDel.Click += (s, e) => DeleteModFile(full, name);
                    DockPanel.SetDock(btnDel, Dock.Right);
                    row.Children.Add(btnDel);

                    var btnTog = MakeButton(disabled ? L.T("mods_disabled") : L.T("mods_enabled"), disabled ? BgInput : AccentGreen, 74, 28);
                    btnTog.Click += (s, e) =>
                    {
                        try
                        {
                            string dst = disabled ? full.Substring(0, full.Length - 9) : (full + ".disabled");
                            try { File.SetAttributes(full, FileAttributes.Normal); } catch { }
                            if (File.Exists(dst)) File.Delete(dst);
                            File.Move(full, dst);
                            Dispatcher.BeginInvoke(new Action(() => RefreshInstalledMods()));
                        }
                        catch (Exception ex) { _modsMsg.Foreground = AccentCoral; _modsMsg.Text = ex.Message; }
                    };
                    DockPanel.SetDock(btnTog, Dock.Right);
                    row.Children.Add(btnTog);
                }
                else
                {
                    var coreBadge = new Border { Background = BgInput, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 3, 8, 3), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "MP CORE", Foreground = AccentGreen, FontSize = 12, FontWeight = FontWeights.Normal } };
                    DockPanel.SetDock(coreBadge, Dock.Right);
                    row.Children.Add(coreBadge);
                }

                string folderBadge = tag == "plugins" ? "VISE PLUGIN" : (tag == "scripts" ? "LUAU SCRIPT" : "MOD");
                var info = new StackPanel();
                info.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = (disabled ? name.Substring(0, name.Length - 9) + " (off)" : name), Foreground = disabled ? TextSub : TextMain, FontWeight = FontWeights.Normal });
                info.Children.Add(new TextBlock { Text = "[" + folderBadge + "] " + kb + " КБ • " + dirLabel, TextWrapping = TextWrapping.Wrap, Foreground = TextSub, FontSize = 11 });
                if(availableMods.ContainsKey(name))info.Children.Add(new TextBlock{Text="↑ "+availableMods[name],Foreground=AccentWarn});
                row.Children.Add(info);
                _installedModsPanel.Children.Add(row);
            }
            if (_portwatchCatalog != null && !_refreshingBrowserFromMods)
            {
                _refreshingBrowserFromMods = true;
                try { RenderPortWatchMods(_modSearchBox != null ? _modSearchBox.Text.Trim() : ""); }
                finally { _refreshingBrowserFromMods = false; }
            }
        }

        private bool _refreshingBrowserFromMods;

        private sealed class InstalledBrowserSnapshot
        {
            public HashSet<string> Repos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> NormStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private InstalledBrowserSnapshot BuildInstalledBrowserSnapshot()
        {
            var snap = new InstalledBrowserSnapshot();
            try
            {
                string mdir = GetActiveModsDir();
                string forkRoot = Path.GetDirectoryName(mdir) ?? _rootDir;
                string[] dirs = { mdir, GetActivePluginsDir(), Path.Combine(forkRoot, "scripts") };
                var diskFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (string d in dirs)
                {
                    if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) continue;
                    foreach (string full in Directory.GetFiles(d))
                    {
                        string fn = Path.GetFileName(full);
                        string low = fn.ToLowerInvariant();
                        if (!low.EndsWith(".dll") && !low.EndsWith(".asi") && !low.EndsWith(".luau") &&
                            !low.EndsWith(".dll.disabled") && !low.EndsWith(".asi.disabled") && !low.EndsWith(".luau.disabled"))
                            continue;
                        string baseFn = low.EndsWith(".disabled") ? fn.Substring(0, fn.Length - 9) : fn;
                        diskFiles.Add(fn);
                        diskFiles.Add(baseFn);
                        string stem = Path.GetFileNameWithoutExtension(baseFn);
                        string n = Norm(stem);
                        if (n.Length >= 3) snap.NormStems.Add(n);
                        string noVer = System.Text.RegularExpressions.Regex.Replace(stem, @"[-_\s]*v?\d+(\.\d+)*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        string nv = Norm(noVer);
                        if (nv.Length >= 3) snap.NormStems.Add(nv);
                    }
                }

                var sources = ReadSources();
                foreach (var kv in sources)
                {
                    string trackedFile = Path.GetFileName(kv.Key ?? "");
                    if (string.IsNullOrEmpty(trackedFile)) continue;
                    if (diskFiles.Contains(trackedFile))
                    {
                        string repoVal = (kv.Value ?? "").Split('|')[0].Trim();
                        if (!string.IsNullOrEmpty(repoVal))
                            snap.Repos.Add(repoVal.Replace("https://github.com/", "").Trim('/'));
                    }
                }
            }
            catch { }
            return snap;
        }

        private static bool IsCatalogModInstalled(string repo, string name, string id, InstalledBrowserSnapshot snap)
        {
            if (snap == null) return false;
            string cleanRepo = (repo ?? "").Replace("https://github.com/", "").Trim('/');
            if (!string.IsNullOrEmpty(cleanRepo) && snap.Repos.Contains(cleanRepo))
                return true;
            if (!string.IsNullOrEmpty(cleanRepo))
            {
                string repoTail = cleanRepo.Contains("/") ? cleanRepo.Substring(cleanRepo.LastIndexOf('/') + 1) : cleanRepo;
                string nr = Norm(repoTail);
                if (nr.Length >= 3 && snap.NormStems.Contains(nr)) return true;
            }
            string nid = Norm(id);
            if (nid.Length >= 3 && snap.NormStems.Contains(nid)) return true;
            string nname = Norm(name);
            if (nname.Length >= 4 && snap.NormStems.Contains(nname)) return true;
            return false;
        }

        private Dictionary<string, List<string>> LoadModManifests()
        {
            string mp = Path.Combine(_dataDir, "mod-manifests.json");
            try
            {
                if (File.Exists(mp))
                    return _json.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(mp, Encoding.UTF8)) ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }

        private void SaveModManifest(List<string> installedFiles)
        {
            if (installedFiles == null || installedFiles.Count == 0) return;
            try
            {
                var map = LoadModManifests();
                var cleanList = installedFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                foreach (string f in cleanList)
                {
                    string low = f.ToLowerInvariant();
                    if (low.EndsWith(".dll") || low.EndsWith(".asi"))
                        map[low] = cleanList;
                }
                File.WriteAllText(Path.Combine(_dataDir, "mod-manifests.json"), _json.Serialize(map), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void ForceDeleteFile(string path)
        {
            if (!File.Exists(path)) return;
            try { File.SetAttributes(path, FileAttributes.Normal); } catch { }
            try
            {
                File.Delete(path);
            }
            catch
            {
                string trash = Path.Combine(Path.GetTempPath(), "revived-del-" + Guid.NewGuid().ToString("N").Substring(0, 6) + "-" + Path.GetFileName(path));
                File.Move(path, trash);
            }
        }

        private void UninstallCatalogMod(string repo, string name, string id)
        {
            try
            {
                string mdir = GetActiveModsDir();
                string pdir = GetActivePluginsDir();
                string forkRoot = Path.GetDirectoryName(mdir) ?? _rootDir;
                string sdir = Path.Combine(forkRoot, "scripts");
                string[] dirs = { mdir, pdir, sdir };

                string cleanRepo = (repo ?? "").Replace("https://github.com/", "").Trim('/');
                string repoTail = cleanRepo.Contains("/") ? cleanRepo.Substring(cleanRepo.LastIndexOf('/') + 1) : cleanRepo;
                string nRepo = Norm(repoTail);
                string nId = Norm(id);
                string nName = Norm(name);

                var matchedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var matchedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 1) Match via mod-sources.json by repo slug
                var sources = ReadSources();
                var sourceKeysToRemove = new List<string>();
                if (!string.IsNullOrEmpty(cleanRepo))
                {
                    foreach (var kv in sources)
                    {
                        string rv = (kv.Value ?? "").Split('|')[0].Replace("https://github.com/", "").Trim('/');
                        if (string.Equals(rv, cleanRepo, StringComparison.OrdinalIgnoreCase))
                        {
                            string trackedFn = Path.GetFileName(kv.Key ?? "");
                            if (string.IsNullOrEmpty(trackedFn)) continue;
                            sourceKeysToRemove.Add(kv.Key);
                            matchedNames.Add(trackedFn);
                            foreach (string d in dirs)
                            {
                                if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) continue;
                                string p1 = Path.Combine(d, trackedFn);
                                string p2 = p1 + ".disabled";
                                if (File.Exists(p1)) matchedPaths.Add(p1);
                                if (File.Exists(p2)) matchedPaths.Add(p2);
                            }
                        }
                    }
                }

                // 2) Match on disk across mods/, plugins/, scripts/ by normalized stem
                foreach (string d in dirs)
                {
                    if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) continue;
                    foreach (string full in Directory.GetFiles(d))
                    {
                        string fn = Path.GetFileName(full);
                        string low = fn.ToLowerInvariant();
                        if (low.StartsWith("revived")) continue;
                        if (!low.EndsWith(".dll") && !low.EndsWith(".asi") && !low.EndsWith(".luau") &&
                            !low.EndsWith(".dll.disabled") && !low.EndsWith(".asi.disabled") && !low.EndsWith(".luau.disabled"))
                            continue;
                        string baseFn = low.EndsWith(".disabled") ? fn.Substring(0, fn.Length - 9) : fn;
                        string stem = Path.GetFileNameWithoutExtension(baseFn);
                        string n = Norm(stem);
                        string noVer = System.Text.RegularExpressions.Regex.Replace(stem, @"[-_\s]*v?\d+(\.\d+)*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        string nv = Norm(noVer);

                        bool hit =
                            (nRepo.Length >= 3 && (n == nRepo || nv == nRepo)) ||
                            (nId.Length >= 3 && (n == nId || nv == nId)) ||
                            (nName.Length >= 4 && (n == nName || nv == nName));
                        if (hit)
                        {
                            matchedPaths.Add(full);
                            matchedNames.Add(baseFn);
                        }
                    }
                }

                int removedCount = 0;

                // 3) Remove all files tracked in mod-manifests.json across all active dirs
                var map = LoadModManifests();
                bool manifestChanged = false;
                var stemsToClean = new List<KeyValuePair<string, string>>();

                foreach (string fn in matchedNames.ToList())
                {
                    string baseLow = fn.ToLowerInvariant();
                    if (baseLow.EndsWith(".disabled")) baseLow = baseLow.Substring(0, baseLow.Length - 9);
                    if (map.ContainsKey(baseLow) && map[baseLow] != null)
                    {
                        foreach (string mf in map[baseLow])
                        {
                            if (string.IsNullOrWhiteSpace(mf) || mf.IndexOf("revived-", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            foreach (string d in dirs)
                            {
                                if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) continue;
                                string mpath = Path.Combine(d, mf);
                                if (File.Exists(mpath)) { try { ForceDeleteFile(mpath); removedCount++; } catch { } }
                                if (File.Exists(mpath + ".disabled")) { try { ForceDeleteFile(mpath + ".disabled"); removedCount++; } catch { } }
                            }
                            string mfName = Path.GetFileName(mf);
                            if (!string.IsNullOrEmpty(mfName)) matchedNames.Add(mfName);
                        }
                        map.Remove(baseLow);
                        manifestChanged = true;
                    }
                }
                if (manifestChanged)
                {
                    try { File.WriteAllText(Path.Combine(_dataDir, "mod-manifests.json"), _json.Serialize(map), new UTF8Encoding(false)); } catch { }
                }

                // 4) Delete matched primary binaries + sidecar files + matching subfolders
                string[] junkExts = { ".ini", ".json", ".toml", ".cfg", ".log", ".txt", ".xml", ".yaml", ".yml", ".pdb", ".lock", ".proof", ".bak", ".db", ".tmp", ".old" };
                foreach (string fullPath in matchedPaths)
                {
                    string dir = Path.GetDirectoryName(fullPath);
                    string baseName = Path.GetFileName(fullPath);
                    if (baseName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                        baseName = baseName.Substring(0, baseName.Length - 9);
                    if (baseName.StartsWith("revived", StringComparison.OrdinalIgnoreCase)) continue;
                    string stem = Path.GetFileNameWithoutExtension(baseName).ToLowerInvariant();

                    if (File.Exists(fullPath)) { try { ForceDeleteFile(fullPath); removedCount++; } catch { } }
                    string alt = fullPath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                        ? fullPath.Substring(0, fullPath.Length - 9)
                        : (fullPath + ".disabled");
                    if (File.Exists(alt)) { try { ForceDeleteFile(alt); removedCount++; } catch { } }

                    if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir) && stem.Length >= 3)
                    {
                        foreach (string f in Directory.GetFiles(dir))
                        {
                            string fn = Path.GetFileName(f).ToLowerInvariant();
                            if (fn.StartsWith("revived")) continue;
                            bool isSidecarExt = junkExts.Any(ext => fn.EndsWith(ext));
                            if (!isSidecarExt) continue;
                            string fnNoDot = fn.TrimStart('.');
                            if (fnNoDot == stem ||
                                fnNoDot.StartsWith(stem + ".") ||
                                fnNoDot.StartsWith(stem + "-") ||
                                fnNoDot.StartsWith(stem + "_"))
                            {
                                try { ForceDeleteFile(f); removedCount++; } catch { }
                            }
                        }

                        string subDir = Path.Combine(dir, stem);
                        if (Directory.Exists(subDir) && !stem.StartsWith("revived"))
                        {
                            try { Directory.Delete(subDir, true); removedCount++; } catch { }
                        }
                    }
                }

                // 5) Clean up mod-sources.json entries
                lock (modLock)
                {
                    var db = ReadSources();
                    bool dbChanged = false;
                    foreach (string k in sourceKeysToRemove)
                    {
                        if (db.Remove(k)) dbChanged = true;
                    }
                    foreach (string fn in matchedNames)
                    {
                        if (db.Remove(fn)) dbChanged = true;
                    }
                    if (dbChanged)
                    {
                        try { File.WriteAllText(RepoFile(), new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(db)); } catch { }
                    }
                }

                _modsMsg.Foreground = AccentGreen;
                _modsMsg.Text = GT("Удалён мод: ", "Removed mod: ", "Видалено мод: ") + name +
                    GT(" (удалено файлов/папок: ", " (removed files/folders: ", " (видалено файлів/папок: ") + removedCount + ")";
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    RefreshInstalledMods();
                    if (_portwatchCatalog != null) RenderPortWatchMods(_modSearchBox != null ? _modSearchBox.Text.Trim() : "");
                }));
            }
            catch (Exception ex)
            {
                _modsMsg.Foreground = AccentCoral;
                _modsMsg.Text = GT("Не удалось удалить ", "Failed to remove ", "Не вдалося видалити ") + name + ": " + ex.Message;
            }
        }

        private void DeleteModFile(string fullPath, string displayName)
        {
            try
            {
                string dir = Path.GetDirectoryName(fullPath);
                string baseName = Path.GetFileName(fullPath);
                if (baseName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                    baseName = baseName.Substring(0, baseName.Length - 9);
                string baseLow = baseName.ToLowerInvariant();
                string stem = Path.GetFileNameWithoutExtension(baseName).ToLowerInvariant();

                int removedCount = 0;
                if (File.Exists(fullPath)) { ForceDeleteFile(fullPath); removedCount++; }

                // 1) Delete every file recorded in the mod's install manifest
                var map = LoadModManifests();
                if (map.ContainsKey(baseLow) && map[baseLow] != null)
                {
                    foreach (string mf in map[baseLow])
                    {
                        if (mf.IndexOf("revived-", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        string mpath = Path.Combine(dir, mf);
                        if (File.Exists(mpath)) { try { ForceDeleteFile(mpath); removedCount++; } catch { } }
                        if (File.Exists(mpath + ".disabled")) { try { ForceDeleteFile(mpath + ".disabled"); removedCount++; } catch { } }
                    }
                    map.Remove(baseLow);
                    try { File.WriteAllText(Path.Combine(_dataDir, "mod-manifests.json"), _json.Serialize(map), new UTF8Encoding(false)); } catch { }
                }

                // 2) Clean up all matching sidecar / leftover files (configs, logs, locks, proofs, pdb, txt, xml, db, etc.)
                string[] junkExts = { ".ini", ".json", ".toml", ".cfg", ".log", ".txt", ".xml", ".yaml", ".yml", ".pdb", ".lock", ".proof", ".bak", ".db", ".tmp", ".old" };
                if (Directory.Exists(dir) && stem.Length >= 3)
                {
                    foreach (string f in Directory.GetFiles(dir))
                    {
                        string fn = Path.GetFileName(f).ToLowerInvariant();
                        if (fn.StartsWith("revived")) continue;
                        bool isSidecarExt = junkExts.Any(ext => fn.EndsWith(ext));
                        if (!isSidecarExt) continue;
                        string fnNoDot = fn.TrimStart('.');
                        if (fnNoDot == stem ||
                            fnNoDot.StartsWith(stem + ".") ||
                            fnNoDot.StartsWith(stem + "-") ||
                            fnNoDot.StartsWith(stem + "_"))
                        {
                            try { ForceDeleteFile(f); removedCount++; } catch { }
                        }
                    }

                    // 3) Delete matching mod subfolder if present (e.g. mods\<stem>\)
                    string subDir = Path.Combine(dir, stem);
                    if (Directory.Exists(subDir) && !stem.StartsWith("revived"))
                    {
                        try { Directory.Delete(subDir, true); removedCount++; } catch { }
                    }
                }

                _modsMsg.Foreground = AccentGreen;
                _modsMsg.Text = "Удалён мод: " + displayName + " (удалено файлов/папок: " + removedCount + ")";
                Dispatcher.BeginInvoke(new Action(() => RefreshInstalledMods()));
            }
            catch (Exception ex)
            {
                _modsMsg.Foreground = AccentCoral;
                _modsMsg.Text = "Не удалось удалить " + displayName + ": " + ex.Message;
            }
        }

        private UIElement BuildExclusiveHollypluggModCard(ExclusiveModDescriptor descriptor)
        {
            var gold = Hex("#FFD56A");
            var goldWarm = Hex("#FFB84D");
            var cardBg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            cardBg.GradientStops.Add(new GradientStop(Ink(BgCard), 0.0));
            cardBg.GradientStops.Add(new GradientStop(Ink(BgInput), 0.55));
            cardBg.GradientStops.Add(new GradientStop(Ink(BgSidebar), 1.0));
            cardBg.Freeze();

            var goldGlow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(255, 205, 80),
                BlurRadius = 20,
                ShadowDepth = 0,
                Opacity = 0.65
            };
            goldGlow.Freeze();

            var badgeGlow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(255, 205, 80),
                BlurRadius = 10,
                ShadowDepth = 0,
                Opacity = 0.85
            };
            badgeGlow.Freeze();

            var card = new Border
            {
                Background = cardBg,
                BorderBrush = gold,
                BorderThickness = new Thickness(1.6),
                CornerRadius = new CornerRadius(14),
                MaxWidth = 1320,
                Margin = new Thickness(22, 0, 22, 18),
                Effect = goldGlow
            };

            var cardInner = new Grid { ClipToBounds = true, SnapsToDevicePixels = true };
            cardInner.SizeChanged += (s, e) =>
            {
                if (e.NewSize.Width > 2 && e.NewSize.Height > 2)
                {
                    var g = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 12.5, 12.5);
                    g.Freeze();
                    cardInner.Clip = g;
                }
            };

            var artBmp = GetTabArt(descriptor.Artwork);
            if (artBmp != null)
            {
                var artBrush = new ImageBrush(artBmp)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Right,
                    AlignmentY = AlignmentY.Center
                };
                artBrush.Freeze();
                var artLayer = new Border { Background = artBrush, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(artLayer, BitmapScalingMode.HighQuality);
                cardInner.Children.Add(artLayer);

                var veil = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                veil.GradientStops.Add(new GradientStop(Ink(BgWindow,236), 0.0));
                veil.GradientStops.Add(new GradientStop(Ink(BgWindow,196), 0.48));
                veil.GradientStops.Add(new GradientStop(Ink(BgWindow,52), 1.0));
                veil.Freeze();
                cardInner.Children.Add(new Border { Background = veil, Margin = new Thickness(-2), IsHitTestVisible = false });
            }

            var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };

            // Top badges row: EXCLUSIVE + Only in this launcher + Author: hollyplugg
            var badges = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };

            var exclBadge = new Border
            {
                Background = Hex("#30FFD56A"),
                BorderBrush = gold,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 8, 4),
                Effect = badgeGlow,
                Child = new TextBlock
                {
                    Text = L.T("mod_excl_badge"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = gold
                }
            };
            badges.Children.Add(exclBadge);

            var onlyHereBadge = new Border
            {
                Background = Hex("#1CFFD56A"),
                BorderBrush = Hex("#70FFD56A"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 8, 4),
                Child = new TextBlock
                {
                    Text = L.T("mod_excl_only"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = goldWarm
                }
            };
            badges.Children.Add(onlyHereBadge);

            var authorBadge = new Border
            {
                Background = BgInput,
                BorderBrush = Hex("#55FFD56A"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 0, 4),
                Child = new TextBlock
                {
                    Text = L.T("mod_excl_author"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TextMain
                }
            };
            badges.Children.Add(authorBadge);
            root.Children.Add(badges);

            // Title & description
            root.Children.Add(new TextBlock
            {
                Text = "Spotify + Yandex Music + BassBoost",
                FontSize = 21,
                FontWeight = FontWeights.ExtraBold,
                Foreground = gold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });
            root.Children.Add(new TextBlock
            {
                Text = L.T("mod_excl_desc"),
                FontSize = 13,
                Foreground = TextMain,
                Opacity = 0.92,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            // Buttons & live status
            var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            _btnInstallExclusiveMod = MakeButton(L.T("mod_excl_install"), gold, 260, 40);
            _btnInstallExclusiveMod.Foreground = BgSidebar;
            _btnInstallExclusiveMod.FontWeight = FontWeights.Bold;
            _btnInstallExclusiveMod.Margin = new Thickness(0, 0, 10, 4);
            _btnInstallExclusiveMod.Click += (s, e) => InstallExclusiveHollypluggMod(descriptor.Archive);
            actions.Children.Add(_btnInstallExclusiveMod);

            _btnRemoveExclusiveMod = MakeButton(L.T("mod_excl_remove"), BgInput, 134, 40);
            _btnRemoveExclusiveMod.Foreground = AccentCoral;
            _btnRemoveExclusiveMod.Margin = new Thickness(0, 0, 12, 4);
            _btnRemoveExclusiveMod.Click += (s, e) => RemoveExclusiveHollypluggMod();
            actions.Children.Add(_btnRemoveExclusiveMod);

            _exclusiveModStatus = new TextBlock
            {
                Text = "",
                FontSize = 12.5,
                Foreground = TextSub,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 4)
            };
            actions.Children.Add(_exclusiveModStatus);
            root.Children.Add(actions);

            cardInner.Children.Add(root);
            card.Child = cardInner;
            RefreshExclusiveModStatus();
            // No bundled executable mods in the test distribution.
            card.Visibility = Visibility.Collapsed;
            return card;
        }

        private bool IsExclusiveHollypluggModInstalled()
        {
            string modsDir = GetActiveModsDir();
            return File.Exists(Path.Combine(modsDir, "vi_yandex_radio.dll")) ||
                   File.Exists(Path.Combine(modsDir, "ifruit_store.dll"));
        }

        private void RefreshExclusiveModStatus()
        {
            if (_exclusiveModStatus == null) return;
            bool inst = IsExclusiveHollypluggModInstalled();
            if (inst)
            {
                _exclusiveModStatus.Foreground = AccentGreen;
                _exclusiveModStatus.Text = L.T("mod_excl_installed_in") + GetActiveModsDir();
                if (_btnInstallExclusiveMod != null) _btnInstallExclusiveMod.Content = ActionCaption(L.T("mod_excl_reinstall"));
                if (_btnRemoveExclusiveMod != null) _btnRemoveExclusiveMod.Visibility = Visibility.Visible;
            }
            else
            {
                _exclusiveModStatus.Foreground = TextSub;
                _exclusiveModStatus.Text = L.T("mod_excl_not_inst");
                if (_btnInstallExclusiveMod != null) _btnInstallExclusiveMod.Content = ActionCaption(L.T("mod_excl_install"));
                if (_btnRemoveExclusiveMod != null) _btnRemoveExclusiveMod.Visibility = Visibility.Collapsed;
            }
        }

        private void InstallExclusiveHollypluggMod(string archiveName)
        {
            string zipPath = Path.Combine(_rootDir, "assets", "mods", archiveName);
            if (!File.Exists(zipPath) && !System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains(archiveName))
            {
                if (_exclusiveModStatus != null)
                {
                    _exclusiveModStatus.Foreground = AccentCoral;
                    _exclusiveModStatus.Text = L.T("mod_excl_nozip");
                }
                return;
            }
            try
            {
                string modsDir = GetActiveModsDir();
                Directory.CreateDirectory(modsDir);
                int count = 0;
                using(var input211=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(archiveName)??File.OpenRead(zipPath))
                using (var archive = new ZipArchive(input211,ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string rel = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        if (rel.StartsWith("mods\\", StringComparison.OrdinalIgnoreCase))
                            rel = rel.Substring(5);
                        if (string.IsNullOrEmpty(rel)) continue;
                        string dest = ForkFiles.Root(modsDir,rel);
                        string destDir = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
                        using (var es = entry.Open())
                        using (var ofs = File.Create(dest))
                            es.CopyTo(ofs);
                        count++;
                    }
                }
                RefreshInstalledMods();
                RefreshExclusiveModStatus();
                if (_exclusiveModStatus != null)
                {
                    _exclusiveModStatus.Foreground = AccentGreen;
                    _exclusiveModStatus.Text = L.T("mod_excl_done") + count + L.T("mod_excl_files");
                }
            }
            catch (Exception ex)
            {
                if (_exclusiveModStatus != null)
                {
                    _exclusiveModStatus.Foreground = AccentCoral;
                    _exclusiveModStatus.Text = L.T("mod_excl_err_inst") + ex.Message;
                }
            }
        }

        private void RemoveExclusiveHollypluggMod()
        {
            try
            {
                string modsDir = GetActiveModsDir();
                string[] files = { "ifruit_store.dll", "vi_yandex_radio.dll" };
                foreach (string f in files)
                {
                    string p = Path.Combine(modsDir, f);
                    if (File.Exists(p)) File.Delete(p);
                }
                string ifruitDir = Path.Combine(modsDir, "ifruit");
                if (Directory.Exists(ifruitDir)) Directory.Delete(ifruitDir, true);
                RefreshInstalledMods();
                RefreshExclusiveModStatus();
            }
            catch (Exception ex)
            {
                if (_exclusiveModStatus != null)
                {
                    _exclusiveModStatus.Foreground = AccentCoral;
                    _exclusiveModStatus.Text = L.T("mod_excl_err_rem") + ex.Message;
                }
            }
        }

        private void AddLocalModFile()
        {
            using (var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "GTA Mods (*.dll;*.asi;*.zip)|*.dll;*.asi;*.zip|All files (*.*)|*.*", Multiselect = true })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                string mdir = GetActiveModsDir();
                string pdir = GetActivePluginsDir();
                int count = 0, asiCount = 0;
                foreach (string f in dlg.FileNames)
                {
                    try
                    {
                        if (f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            count += ExtractModsFromZip(f, mdir, null, pdir);
                        }
                        else if (f.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
                        {
                            Directory.CreateDirectory(pdir);
                            File.Copy(f, Path.Combine(pdir, Path.GetFileName(f)), true);
                            count++;
                            asiCount++;
                        }
                        else
                        {
                            Directory.CreateDirectory(mdir);
                            File.Copy(f, Path.Combine(mdir, Path.GetFileName(f)), true);
                            count++;
                        }
                    }
                    catch { }
                }
                _modsMsg.Foreground = AccentGreen;
                _modsMsg.Text = asiCount > 0
                    ? ("Установлено файлов: " + count + " (ASI → " + pdir + ")")
                    : ("Установлено файлов: " + count + " → " + mdir);
                RefreshInstalledMods();
                RefreshViceTwiceStatus();
            }
        }

        private static int ExtractModsFromZip(string zipPath, string modsDir, List<string> extractedOut = null, string pluginsDir = null, string scriptsDir = null)
        {
            int modCount = 0;
            using (var za = ZipFile.OpenRead(zipPath))
            {
                bool hasModBinary = false;
                bool hasAsi = false, hasDll = false, hasLuau = false;
                foreach (var e in za.Entries)
                {
                    string fn = Path.GetFileName(e.FullName);
                    if (!string.IsNullOrEmpty(fn))
                    {
                        if (fn.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) { hasModBinary = true; hasDll = true; }
                        else if (fn.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)) { hasModBinary = true; hasAsi = true; }
                        else if (fn.EndsWith(".luau", StringComparison.OrdinalIgnoreCase)) { hasModBinary = true; hasLuau = true; }
                    }
                }
                if (!hasModBinary) return 0;

                string asiTargetDir = !string.IsNullOrEmpty(pluginsDir) ? pluginsDir : modsDir;
                string luauTargetDir = !string.IsNullOrEmpty(scriptsDir) ? scriptsDir : modsDir;
                foreach (var e in za.Entries)
                {
                    string fn = Path.GetFileName(e.FullName);
                    if (string.IsNullOrEmpty(fn)) continue;
                    string low = fn.ToLowerInvariant();
                    if (low.EndsWith(".dll") || low.EndsWith(".asi") || low.EndsWith(".luau") || low.EndsWith(".ini") || low.EndsWith(".json") || low.EndsWith(".toml") || low.EndsWith(".cfg"))
                    {
                        string destDir = modsDir;
                        if (low.EndsWith(".asi") || (hasAsi && !hasDll && !low.EndsWith(".dll") && !low.EndsWith(".luau")))
                            destDir = asiTargetDir;
                        else if (low.EndsWith(".luau") || (hasLuau && !hasDll && !hasAsi && !low.EndsWith(".dll") && !low.EndsWith(".asi")))
                            destDir = luauTargetDir;
                        Directory.CreateDirectory(destDir);
                        using (var es = e.Open())
                        using (var fs = File.Create(Path.Combine(destDir, fn)))
                            es.CopyTo(fs);
                        if (extractedOut != null) extractedOut.Add(fn);
                        if (low.EndsWith(".dll") || low.EndsWith(".asi") || low.EndsWith(".luau")) modCount++;
                    }
                }
            }
            return modCount;
        }

        private void LoadPortWatchMods(string query)
        {
            if (_modBrowserPanel == null) return;
            if (_portwatchCatalog != null)
            {
                RenderPortWatchMods(query);
                return;
            }
            _modBrowserPanel.Children.Clear();
            _modBrowserPanel.Children.Add(new TextBlock { Text = "Загрузка каталога модов GTA VI (portwatch-vi.xyz)...", Foreground = TextSub });

            ThreadPool.QueueUserWorkItem(_ =>
            {
                var list = new List<Dictionary<string, object>>();
                string err = null;
                string[] endpoints = { "https://portwatch-vi.xyz/data/mods.json", "https://portwatch-vi.xyz/api/lab/mods" };
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

                foreach (string ep in endpoints)
                {
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(ep);
                        req.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                        req.Timeout = 20000;
                        req.ReadWriteTimeout = 20000;
                        using (var resp = (HttpWebResponse)req.GetResponse())
                        using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        {
                            var ser = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
                            var root = ser.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                            if (root != null && root.ContainsKey("mods") && root["mods"] is System.Collections.IEnumerable)
                            {
                                foreach (var it in (System.Collections.IEnumerable)root["mods"])
                                {
                                    var d = it as Dictionary<string, object>;
                                    if (d == null) continue;
                                    string st = d.ContainsKey("status") && d["status"] != null ? d["status"].ToString() : "listed";
                                    if (string.Equals(st, "hidden", StringComparison.OrdinalIgnoreCase) || string.Equals(st, "removed", StringComparison.OrdinalIgnoreCase)) continue;

                                    // Normalize fields from /data/mods.json (`gh` nested object) so cards render with banners, icons & descriptions
                                    var gh = d.ContainsKey("gh") ? d["gh"] as Dictionary<string, object> : null;
                                    if (gh != null)
                                    {
                                        if (!d.ContainsKey("summary") || d["summary"] == null || string.IsNullOrWhiteSpace(d["summary"].ToString()))
                                        {
                                            string lead = gh.ContainsKey("lead") && gh["lead"] != null ? gh["lead"].ToString() : "";
                                            string desc = gh.ContainsKey("description") && gh["description"] != null ? gh["description"].ToString() : "";
                                            d["summary"] = !string.IsNullOrWhiteSpace(lead) ? lead : desc;
                                        }
                                        if ((!d.ContainsKey("bannerUrl") || d["bannerUrl"] == null || string.IsNullOrWhiteSpace(d["bannerUrl"].ToString())) &&
                                            gh.ContainsKey("image") && gh["image"] != null)
                                            d["bannerUrl"] = gh["image"].ToString();
                                        if ((!d.ContainsKey("iconUrl") || d["iconUrl"] == null || string.IsNullOrWhiteSpace(d["iconUrl"].ToString())) &&
                                            gh.ContainsKey("avatar") && gh["avatar"] != null)
                                            d["iconUrl"] = gh["avatar"].ToString();
                                    }
                                    if ((!d.ContainsKey("repoUrl") || d["repoUrl"] == null || string.IsNullOrWhiteSpace(d["repoUrl"].ToString())) &&
                                        d.ContainsKey("repo") && d["repo"] != null && !string.IsNullOrWhiteSpace(d["repo"].ToString()))
                                    {
                                        d["repoUrl"] = "https://github.com/" + d["repo"].ToString().Trim();
                                    }
                                    list.Add(d);
                                }
                            }
                        }
                        if (list.Count > 0) { err = null; break; }
                    }
                    catch (Exception ex) { err = ex.Message; }
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (err != null)
                    {
                        queuedUpdates=false;
                        _modBrowserPanel.Children.Clear();
                        _modBrowserPanel.Children.Add(new TextBlock { Text = "Ошибка загрузки portwatch-vi.xyz: " + err, Foreground = AccentCoral, TextWrapping = TextWrapping.Wrap });
                        return;
                    }
                    _portwatchCatalog = list;
                    RenderPortWatchMods(query);
                    if(queuedUpdates||LoadModManifests().Count>0)ModUpdates(false);
                }));
            });
        }

        private static BitmapImage TryLoadRemoteImage(string url, int decodeWidth)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            string low = url.Trim().ToLowerInvariant();
            if (!low.StartsWith("http://") && !low.StartsWith("https://")) return null;
            if (low.EndsWith(".svg") || low.EndsWith(".webp") || low.Contains(".svg?")) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(url.Trim(), UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = decodeWidth;
                bmp.EndInit();
                return bmp;
            }
            catch { return null; }
        }

        private void RenderPortWatchMods(string query)
        {
            if (_modBrowserPanel == null || _portwatchCatalog == null) return;
            _modBrowserPanel.Children.Clear();
            string q = (query ?? "").Trim().ToLowerInvariant();

            var filtered = new List<Dictionary<string, object>>();
            foreach (var d in _portwatchCatalog)
            {
                Func<string, string> g = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : "";
                string cat = g("category").ToLowerInvariant();
                if (_modActiveCategory != "all" && cat != _modActiveCategory) continue;
                if (string.IsNullOrEmpty(q) ||
                    g("name").ToLowerInvariant().Contains(q) ||
                    g("summary").ToLowerInvariant().Contains(q) ||
                    cat.Contains(q) ||
                    g("repo").ToLowerInvariant().Contains(q))
                {
                    filtered.Add(d);
                }
            }

            if (_modCountText != null)
                _modCountText.Text = Math.Min(_modPageLimit, filtered.Count) + " / " + filtered.Count;

            if (filtered.Count == 0)
            {
                _modBrowserPanel.Children.Add(new TextBlock { Text = "Ничего не найдено.", Foreground = TextSub });
                return;
            }

            var installedSnap = BuildInstalledBrowserSnapshot();
            var cardsGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            int shown = 0;
            foreach (var d in filtered)
            {
                if (++shown > _modPageLimit) break;
                Func<string, string> g = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : "";
                string id = g("id");
                string name = g("name");
                string cat = g("category");
                string summary = g("summary");
                string repo = g("repo");
                string repoUrl = g("repoUrl");
                string iconUrl = g("iconUrl");
                string bannerUrl = g("bannerUrl");
                string likes = g("likes");
                bool verified = d.ContainsKey("verified") && d["verified"] is bool && (bool)d["verified"];
                string pwUrl = !string.IsNullOrEmpty(id) ? ("https://portwatch-vi.xyz/mods/#mod/" + id) : (string.IsNullOrEmpty(repoUrl) ? "https://portwatch-vi.xyz/mods/" : repoUrl);

                var card = new Border
                {
                    Background = BgInput,
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 12, 12),
                    ClipToBounds = true,
                };

                var cardDock = new DockPanel { LastChildFill = true };

                // TOP: Cover image (bannerUrl preferred, fallback to iconUrl, fallback to styled vector emblem)
                var imgBox = new Border
                {
                    Height = 104,
                    Background = BgWindow,
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    ClipToBounds = true
                };
                var imgGrid = new Grid();
                var coverImg = TryLoadRemoteImage(bannerUrl, 360) ?? TryLoadRemoteImage(iconUrl, 240);
                if (coverImg != null)
                {
                    imgGrid.Children.Add(new Image { Source = coverImg, Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Center });
                    var topScrim = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#220D0A14"), (Color)ColorConverter.ConvertFromString("#CC0D0A14"), 90);
                    topScrim.Freeze();
                    imgGrid.Children.Add(new Border { Background = topScrim });
                }
                else
                {
                    imgGrid.Children.Add(new Border { Background = BgWindow });
                    imgGrid.Children.Add(MakeVectorIcon("mods", 32, TextSub));
                }

                // Overlay badges in top corners of image (category + likes)
                var badgeDock = new DockPanel { Margin = new Thickness(8, 8, 8, 0), VerticalAlignment = VerticalAlignment.Top, LastChildFill = false };
                if (!string.IsNullOrEmpty(cat))
                {
                    var catBadge = new Border
                    {
                        Background = new SolidColorBrush(Ink(BgWindow,237)),
                        BorderBrush = BorderCol,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(6, 1, 6, 2),
                        Child = new TextBlock { Text = cat, Foreground = TextMain, FontSize = 12, FontWeight = FontWeights.Normal }
                    };
                    DockPanel.SetDock(catBadge, Dock.Left);
                    badgeDock.Children.Add(catBadge);
                }
                int likeNum = 0;
                int.TryParse(likes, out likeNum);
                if (likeNum > 0)
                {
                    var likeBadge = new Border
                    {
                        Background = new SolidColorBrush(Ink(BgWindow,237)),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(5, 1, 5, 2),
                        Child = new TextBlock { Text = "♥ " + likeNum, Foreground = TextMain, FontSize = 12, FontWeight = FontWeights.Normal }
                    };
                    DockPanel.SetDock(likeBadge, Dock.Right);
                    badgeDock.Children.Add(likeBadge);
                }
                imgGrid.Children.Add(badgeDock);
                imgBox.Child = imgGrid;
                DockPanel.SetDock(imgBox, Dock.Top);
                cardDock.Children.Add(imgBox);

                // BOTTOM: Full-width compact Install / Installed button (verified live against disk!)
                string forge = g("forge").ToLowerInvariant();
                bool isInstalled = IsCatalogModInstalled(repo, name, id, installedSnap);
                if (isInstalled)
                {
                    var instBadge = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(225, 16, 44, 34)),
                        BorderBrush = AccentGreen,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(7, 2, 7, 2),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(8, 0, 0, 6),
                        Child = new TextBlock
                        {
                            Text = GT("✓ Установлено", "✓ Installed", "✓ Встановлено"),
                            Foreground = AccentGreen,
                            FontSize = 10,
                            FontWeight = FontWeights.SemiBold
                        }
                    };
                    imgGrid.Children.Add(instBadge);
                }
                if (isInstalled)
                {
                    var actionsGrid = new Grid { Margin = new Thickness(12, 0, 12, 12) };
                    actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                    actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var btnInst = new Button
                    {
                        Content = ActionCaption(GT("✓ Установлено", "✓ Installed", "✓ Встановлено")),
                        Height = 30,
                        IsEnabled = false,
                        Background = new SolidColorBrush(Color.FromArgb(190, 18, 48, 38)),
                        Foreground = AccentGreen,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        ToolTip = GT("Мод уже установлен в активном форке", "Mod is already installed in the active fork", "Мод вже встановлено в активному форку")
                    };
                    ToolTipService.SetShowOnDisabled(btnInst, true);
                    Grid.SetColumn(btnInst, 0);
                    actionsGrid.Children.Add(btnInst);

                    var btnDel = new Button
                    {
                        Content = ActionCaption(GT("Удалить", "Delete", "Видалити")),
                        Height = 30,
                        MinWidth = 82,
                        Padding = new Thickness(10, 0, 10, 0),
                        Background = new SolidColorBrush(Color.FromArgb(205, 88, 22, 32)),
                        Foreground = AccentCoral,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        ToolTip = GT("Полностью удалить этот мод и все его файлы", "Completely remove this mod and all its files", "Повністю видалити цей мод і всі його файли")
                    };
                    btnDel.Click += (s, e) =>
                    {
                        btnDel.IsEnabled = false;
                        UninstallCatalogMod(repo, name, id);
                    };
                    Grid.SetColumn(btnDel, 2);
                    actionsGrid.Children.Add(btnDel);

                    DockPanel.SetDock(actionsGrid, Dock.Bottom);
                    cardDock.Children.Add(actionsGrid);
                }
                else if (!string.IsNullOrWhiteSpace(repo))
                {
                    var btnInst = new Button
                    {
                        Content = ActionCaption(L.T("mods_install")),
                        Height = 30,
                        Background = BgInput,
                        Foreground = TextMain,
                        FontSize = 12,
                        FontWeight = FontWeights.Normal,
                        Margin = new Thickness(12, 0, 12, 12),
                        ToolTip = GT("Установить мод в активный форк", "Install mod into the active fork", "Встановити мод в активний форк")
                    };
                    btnInst.Click += (s, e) =>
                    {
                        if (!string.IsNullOrEmpty(forge) && forge != "github")
                        {
                            _modsMsg.Foreground = AccentWarn;
                            _modsMsg.Text = "Мод «" + name + "» размещён на " + forge + " — открыта страница для ручного скачивания.";
                            try { Process.Start(pwUrl); } catch { }
                        }
                        else
                        {
                            btnInst.IsEnabled = false;
                            btnInst.Content = ActionCaption(GT("Установка...", "Installing...", "Встановлення..."));
                            InstallModFromUrlOrRepo(repo, name, pwUrl, () =>
                            {
                                btnInst.IsEnabled = true;
                                if (_portwatchCatalog != null) RenderPortWatchMods(_modSearchBox != null ? _modSearchBox.Text.Trim() : "");
                            });
                        }
                    };
                    DockPanel.SetDock(btnInst, Dock.Bottom);
                    cardDock.Children.Add(btnInst);
                }

                // MIDDLE: Title + 2-line description
                var bodyStack = new StackPanel { Margin = new Thickness(12, 8, 12, 8) };
                bodyStack.Children.Add(new TextBlock
                {
                    Text = name + (verified ? " ✓" : ""),
                    Foreground = TextMain,
                    FontSize = 13,
                    FontWeight = FontWeights.Normal,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                bodyStack.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(summary) ? repo : summary,
                    Foreground = TextSub,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Height = 32,
                    Margin = new Thickness(0, 4, 0, 0)
                });
                cardDock.Children.Add(bodyStack);

                card.Child = cardDock;
                cardsGrid.Children.Add(card);
            }
            _modBrowserPanel.Children.Add(cardsGrid);

            if (filtered.Count > _modPageLimit)
            {
                var pagRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 4) };
                var btnMore = MakeButton(L.T("mods_show_more"), BgInput, 180, 36);
                btnMore.Click += (s, e) => { _modPageLimit += 30; RenderPortWatchMods(query); };
                var btnAll = MakeButton(L.T("mods_show_all") + " (" + filtered.Count + ")", BgInput, 170, 36);
                btnAll.Margin = new Thickness(8, 0, 0, 0);
                btnAll.Click += (s, e) => { _modPageLimit = filtered.Count; RenderPortWatchMods(query); };
                pagRow.Children.Add(btnMore);
                pagRow.Children.Add(btnAll);
                _modBrowserPanel.Children.Add(pagRow);
            }
        }

        private void InstallModFromUrlOrRepo(string input, string label, string fallbackPageUrl = "",Action completed=null)
        {
            if (string.IsNullOrWhiteSpace(input)) return;
            _modsMsg.Foreground = AccentWarn;
            _modsMsg.Text = "Загрузка мода " + label + "...";
            string mdir = GetActiveModsDir();
            string pdir = GetActivePluginsDir();
            string forkRootForScripts = Path.GetDirectoryName(mdir) ?? _rootDir;
            string sdir = Path.Combine(forkRootForScripts, "scripts");

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string msg = null;
                bool ok = false;
                bool openFallback = false;
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    string rawInput = input.Trim(),installedTag="";
                    // Normalize full github.com/owner/repo URL to owner/repo
                    if (rawInput.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) && !rawInput.Contains("/releases/download/") && !rawInput.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !rawInput.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) && !rawInput.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        var segs = rawInput.Substring("https://github.com/".Length).Trim('/').Split('/');
                        if (segs.Length >= 2) rawInput = segs[0] + "/" + segs[1];
                    }

                    // List of (fileName, downloadUrl) to download
                    var downloads = new List<KeyValuePair<string, string>>();
                    bool isRepoSlug = !rawInput.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                                      !rawInput.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                                      rawInput.Contains("/");

                    if (isRepoSlug)
                    {
                        string slug = rawInput.Trim('/');
                        // 1) Rate-limit-free GitHub Releases discovery via github.com/releases/latest + expanded_assets (NO 60/hr API limit!)
                        try
                        {
                            string tag = "";
                            var lreq = (HttpWebRequest)WebRequest.Create("https://github.com/" + slug + "/releases/latest");
                            lreq.UserAgent = "Mozilla/5.0";
                            lreq.AllowAutoRedirect = true;
                            lreq.Timeout = 8000;
                            using (var lresp = (HttpWebResponse)lreq.GetResponse())
                            {
                                string finalUrl = lresp.ResponseUri != null ? lresp.ResponseUri.AbsoluteUri : "";
                                var tm = System.Text.RegularExpressions.Regex.Match(finalUrl, @"/releases/tag/([^/?#]+)");
                                if (tm.Success) tag = tm.Groups[1].Value;
                                else
                                {
                                    // Pre-release only: parse first /releases/tag/<tag> from releases HTML
                                    using (var sr = new StreamReader(lresp.GetResponseStream(), Encoding.UTF8))
                                    {
                                        var tm2 = System.Text.RegularExpressions.Regex.Match(sr.ReadToEnd(), @"href=""/" + System.Text.RegularExpressions.Regex.Escape(slug) + @"/releases/tag/([^""/?#]+)""", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                        if (tm2.Success) tag = tm2.Groups[1].Value;
                                    }
                                }
                            }

                            installedTag=tag;
                            if (!string.IsNullOrEmpty(tag))
                            {
                                var ereq = (HttpWebRequest)WebRequest.Create("https://github.com/" + slug + "/releases/expanded_assets/" + tag);
                                ereq.UserAgent = "Mozilla/5.0";
                                ereq.Timeout = 8000;
                                using (var eresp = (HttpWebResponse)ereq.GetResponse())
                                using (var esr = new StreamReader(eresp.GetResponseStream(), Encoding.UTF8))
                                {
                                    string html = esr.ReadToEnd();
                                    string zipName = "", zipUrl = "";
                                    string appName = "", appUrl = "";
                                    var directBinaries = new List<KeyValuePair<string, string>>();
                                    var sideConfigs = new List<KeyValuePair<string, string>>();
                                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, @"href=""(/[^""]+/releases/download/[^""]+)"""))
                                    {
                                        string relHref = m.Groups[1].Value;
                                        if (!seen.Add(relHref)) continue;
                                        string au = "https://github.com" + relHref;
                                        string an = Uri.UnescapeDataString(Path.GetFileName(relHref));
                                        string low = an.ToLowerInvariant();
                                        if (low.EndsWith(".dll") || low.EndsWith(".asi"))
                                            directBinaries.Add(new KeyValuePair<string, string>(an, au));
                                        else if (low.EndsWith(".ini") || low.EndsWith(".json") || low.EndsWith(".toml"))
                                            sideConfigs.Add(new KeyValuePair<string, string>(an, au));
                                        else if (low.EndsWith(".zip") && string.IsNullOrEmpty(zipUrl))
                                        { zipName = an; zipUrl = au; }
                                        else if ((low.EndsWith(".exe") || low.EndsWith(".msi") || low.EndsWith(".7z") || low.EndsWith(".rar")) && string.IsNullOrEmpty(appUrl))
                                        { appName = an; appUrl = au; }
                                    }
                                    if (directBinaries.Count > 0)
                                    {
                                        downloads.AddRange(directBinaries);
                                        downloads.AddRange(sideConfigs);
                                    }
                                    else if (!string.IsNullOrEmpty(zipUrl))
                                    {
                                        downloads.Add(new KeyValuePair<string, string>(zipName, zipUrl));
                                    }
                                    else if (!string.IsNullOrEmpty(appUrl))
                                    {
                                        downloads.Add(new KeyValuePair<string, string>(appName, appUrl));
                                    }
                                }
                            }
                        }
                        catch { }

                        // 2) Rate-limit-free fallback: inspect github.com/<slug> root HTML for directly committed .dll/.asi/.zip/.exe
                        if (downloads.Count == 0)
                        {
                            try
                            {
                                var hreq = (HttpWebRequest)WebRequest.Create("https://github.com/" + slug);
                                hreq.UserAgent = "Mozilla/5.0";
                                hreq.Timeout = 7000;
                                using (var hresp = (HttpWebResponse)hreq.GetResponse())
                                using (var hsr = new StreamReader(hresp.GetResponseStream(), Encoding.UTF8))
                                {
                                    string rhtml = hsr.ReadToEnd();
                                    var seenBlob = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                    foreach (System.Text.RegularExpressions.Match bm in System.Text.RegularExpressions.Regex.Matches(rhtml, @"href=""(/[^""]+/blob/[^""]+\.(?:dll|asi|zip|exe))""", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                                    {
                                        string bh = bm.Groups[1].Value;
                                        if (!seenBlob.Add(bh)) continue;
                                        string rawUrl = "https://github.com" + bh.Replace("/blob/", "/raw/");
                                        string fn = Uri.UnescapeDataString(Path.GetFileName(bh));
                                        downloads.Add(new KeyValuePair<string, string>(fn, rawUrl));
                                    }
                                }
                            }
                            catch (WebException wex)
                            {
                                var hr = wex.Response as HttpWebResponse;
                                if (hr != null && (int)hr.StatusCode == 404)
                                {
                                    openFallback = !string.IsNullOrEmpty(fallbackPageUrl);
                                    throw new Exception("Репозиторий мода «" + label + "» удалён или закрыт автором на GitHub.");
                                }
                                openFallback = !string.IsNullOrEmpty(fallbackPageUrl);
                                throw new Exception("Репозиторий мода «" + label + "» недоступен на GitHub (" + wex.Message + ").");
                            }
                            catch { }
                        }

                        if (downloads.Count == 0)
                        {
                            openFallback = !string.IsNullOrEmpty(fallbackPageUrl);
                            throw new Exception("Автор мода «" + label + "» не загрузил готовый файл в релизы (только исходники). Открыта страница мода.");
                        }
                    }
                    else
                    {
                        string fileName = Path.GetFileName(new Uri(rawInput).AbsolutePath);
                        if (string.IsNullOrEmpty(fileName) ||
                            (!fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                             !fileName.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) &&
                             !fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                            throw new Exception("Разрешена установка только файлов модов (.dll, .asi или .zip с модами).");
                        downloads.Add(new KeyValuePair<string, string>(fileName, rawInput));
                    }

                    int installedCount = 0;
                    var installedNames = new List<string>();
                    var manifestFiles = new List<string>();
                    string downloadedExternalPath = "";
                    string dlFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "GTA6-Mods");

                    foreach (var kv in downloads)
                    {
                        string fn = kv.Key;
                        if(Path.GetFileName(fn)!=fn||fn.Contains(":")||fn.Contains(".."))throw new InvalidDataException(fn);
                        string du = kv.Value;
                        string lowFn = fn.ToLowerInvariant();
                        string tmp = Path.Combine(Path.GetTempPath(), "revived-mod-" + Guid.NewGuid().ToString("N") + "-" + fn);
                        Pack211.DownloadHttps(du,tmp,2147483648L,null);

                        if (lowFn.EndsWith(".zip"))
                        {
                            int n = ExtractModsFromZip(tmp, mdir, manifestFiles, pdir, sdir);
                            if (n > 0)
                            {
                                try { File.Delete(tmp); } catch { }
                                installedCount += n;
                                installedNames.Add(fn);
                            }
                            else
                            {
                                // Non-DLL zip (e.g. launcher/tool package): save into Downloads\GTA6-Mods and reveal in Explorer
                                Directory.CreateDirectory(dlFolder);
                                string dst = Path.Combine(dlFolder, fn);
                                File.Copy(tmp, dst, true);
                                try { File.Delete(tmp); } catch { }
                                downloadedExternalPath = dst;
                                installedNames.Add(fn);
                            }
                        }
                        else if (lowFn.EndsWith(".exe") || lowFn.EndsWith(".msi") || lowFn.EndsWith(".7z") || lowFn.EndsWith(".rar"))
                        {
                            Directory.CreateDirectory(dlFolder);
                            string dst = Path.Combine(dlFolder, fn);
                            File.Copy(tmp, dst, true);
                            try { File.Delete(tmp); } catch { }
                            downloadedExternalPath = dst;
                            installedNames.Add(fn);
                        }
                        else
                        {
                            string targetDir = lowFn.EndsWith(".asi") ? pdir : (lowFn.EndsWith(".luau") ? sdir : mdir);
                            Directory.CreateDirectory(targetDir);
                            File.Copy(tmp, Path.Combine(targetDir, fn), true);
                            try { File.Delete(tmp); } catch { }
                            manifestFiles.Add(fn);
                            installedCount++;
                            installedNames.Add(fn);
                        }
                    }
                    lock(modLock)SaveModManifest(manifestFiles);
                    RememberMods(manifestFiles,rawInput,installedTag);

                    if (!string.IsNullOrEmpty(downloadedExternalPath))
                    {
                        msg = "Скачано (" + string.Join(", ", installedNames) + ") → " + dlFolder;
                        try { Process.Start("explorer.exe", "/select,\"" + downloadedExternalPath + "\""); } catch { }
                    }
                    else
                    {
                        msg = "Мод установлен (" + string.Join(", ", installedNames) + ") → " + mdir;
                    }
                    ok = true;
                }
                catch (Exception ex) { msg = "Ошибка установки: " + ex.Message; }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _modsMsg.Foreground = ok ? AccentGreen : AccentCoral;
                    _modsMsg.Text = msg;
                    if(completed!=null)completed();
                    if (ok) RefreshInstalledMods();
                    else if (openFallback)
                    {
                        try { Process.Start(fallbackPageUrl); } catch { }
                    }
                }));
            });
        }

        // ---- PAGE 3: FRIENDS ----
        private UIElement BuildFriendsTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("friends_title"), L.T("friends_sub"), "tab_friends.jpg"));

            outer.Children.Add(BuildFriendsRoomCard());
            outer.Children.Add(ChatPanel());
            var addRow = new DockPanel();
            _friendAddInput = MakeTextBox("", 240);
            var btnAdd = MakeButton(L.T("fr_add_btn"), Primary, 212, 36);
            btnAdd.Margin = new Thickness(8, 0, 0, 0);
            btnAdd.Click += (s, e) => DoFriendAction("add", _friendAddInput.Text.Trim());
            var btnRef = MakeButton(L.T("fr_refresh"), BgInput, 102, 36);
            btnRef.Margin = new Thickness(8, 0, 0, 0);
            btnRef.Click += (s, e) => RefreshSocialState(false);
            _friendAddInput.Width = double.NaN;
            DockPanel.SetDock(btnRef, Dock.Right);
            DockPanel.SetDock(btnAdd, Dock.Right);
            addRow.Children.Add(btnRef);
            addRow.Children.Add(btnAdd);
            addRow.Children.Add(_friendAddInput);
            System.Windows.Input.KeyboardNavigation.SetTabIndex(_friendAddInput, 0);
            System.Windows.Input.KeyboardNavigation.SetTabIndex(btnAdd, 1);
            System.Windows.Input.KeyboardNavigation.SetTabIndex(btnRef, 2);

            var addWrap = new StackPanel();
            addWrap.Children.Add(addRow);
            _friendsMsg = new TextBlock { Text = L.T("fr_add_tip"), Foreground = TextSub, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            addWrap.Children.Add(_friendsMsg);
            outer.Children.Add(MakeCard(L.T("fr_add_card"), addWrap, "friend-add"));

            _radminPeersPanel = new StackPanel();
            outer.Children.Add(MakeCard(L.T("fr_peers_card"), _radminPeersPanel, "radar"));

            _incomingPanel = new StackPanel();
            outer.Children.Add(MakeCard(L.T("fr_in_card"), _incomingPanel, "inbox"));

            _friendsListPanel = new StackPanel();
            outer.Children.Add(MakeCard(L.T("fr_list_card"), _friendsListPanel, "friends"));

            _outgoingPanel = new StackPanel();
            outer.Children.Add(MakeCard(L.T("fr_out_card"), _outgoingPanel, "outgoing"));
            return outer;
        }

        // ---- PROFILE DESIGN, AVATARS & LIVE FRIEND CARDS ----
        private static readonly string[][] ProfileThemes =
        {
            new[] { "new_year_2026",   "❄ Новогодняя", "#DC2626", "#16A34A" },
            new[] { "vice_sunset",     "Vice Sunset",   "#FF4D8D", "#FF944D" },
            new[] { "ocean_neon",      "Ocean Neon",    "#00E5FF", "#3B82F6" },
            new[] { "leonida_gold",    "Leonida Gold",  "#F59E0B", "#EA580C" },
            new[] { "emerald_keys",    "Emerald Keys",  "#10B981", "#06B6D4" },
            new[] { "midnight_purple", "Midnight Vice", "#A855F7", "#EC4899" },
            new[] { "crimson_heat",    "Crimson Heat",  "#EF4444", "#F43F5E" }
        };

        private static void GetProfileThemeColors(string themeId, out Color c1, out Color c2)
        {
            string h1 = "#FF4D8D", h2 = "#FF944D";
            if (!string.IsNullOrWhiteSpace(themeId))
            {
                foreach (var t in ProfileThemes)
                {
                    if (string.Equals(t[0], themeId, StringComparison.OrdinalIgnoreCase))
                    {
                        h1 = t[2]; h2 = t[3]; break;
                    }
                }
            }
            c1 = (Color)ColorConverter.ConvertFromString(h1);
            c2 = (Color)ColorConverter.ConvertFromString(h2);
        }

        private readonly HashSet<string> _avatarUrlDownloading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void UpdateSideAvatar()
        {
            if (_sideAvatarHost == null) return;
            if (_me != null && _me.Ok)
            {
                string disp = string.IsNullOrWhiteSpace(_me.DisplayName) ? _me.Username : _me.DisplayName;
                _sideAvatarHost.Child = MakeAvatarCircle(_me.AvatarBase64, disp, _me.ProfileTheme, 36);
            }
            else
            {
                _sideAvatarHost.Child = new Border
                {
                    CornerRadius = new CornerRadius(18),
                    Background = BgInput,
                    Child = MakeVectorIcon("account", 24, Primary)
                };
            }
        }

        private BitmapImage DecodeAvatarBitmap(string base64OrUrl)
        {
            if (string.IsNullOrWhiteSpace(base64OrUrl)) return null;
            string s = base64OrUrl.Trim();
            string tail = s.Length > 32 ? s.Substring(s.Length - 32) : s;
            string key = s.Length + ":" + s.GetHashCode() + ":" + tail;
            BitmapImage cached;
            if (_avatarBmpCache.TryGetValue(key, out cached)) return cached;

            if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                bool shouldFetch = false;
                lock (_avatarUrlDownloading)
                {
                    if (!_avatarUrlDownloading.Contains(key))
                    {
                        _avatarUrlDownloading.Add(key);
                        shouldFetch = true;
                    }
                }
                if (shouldFetch)
                {
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                            ServicePointManager.Expect100Continue = false;
                            byte[] bytes = null;
                            for (int attempt = 0; attempt < 2 && (bytes == null || bytes.Length <= 32); attempt++)
                            {
                                try
                                {
                                    var req = (HttpWebRequest)WebRequest.Create(s);
                                    req.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                                    req.AllowAutoRedirect = true;
                                    req.Timeout = 10000;
                                    req.ReadWriteTimeout = 15000;
                                    using (var resp = (HttpWebResponse)req.GetResponse())
                                    using (var rs = resp.GetResponseStream())
                                    using (var ms = new MemoryStream())
                                    {
                                        rs.CopyTo(ms);
                                        bytes = ms.ToArray();
                                    }
                                }
                                catch { }
                            }
                            if (bytes != null && bytes.Length > 32)
                            {
                                var bmp = new BitmapImage();
                                using (var ms = new MemoryStream(bytes))
                                {
                                    bmp.BeginInit();
                                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                                    bmp.StreamSource = ms;
                                    bmp.EndInit();
                                }
                                bmp.Freeze();
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (_avatarBmpCache.Count > 96) _avatarBmpCache.Clear();
                                    _avatarBmpCache[key] = bmp;
                                    UpdateSideAvatar();
                                    RenderFriends();
                                    RefreshOpenUserProfileView();
                                    if (_me != null && _me.Ok && _profPreviewCard != null) RefreshMyProfileEditor(false);
                                }));
                            }
                        }
                        catch { }
                        finally
                        {
                            lock (_avatarUrlDownloading) { _avatarUrlDownloading.Remove(key); }
                        }
                    });
                }
                return null;
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(s);
                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(bytes))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                }
                bmp.Freeze();
                if (_avatarBmpCache.Count > 64) _avatarBmpCache.Clear();
                _avatarBmpCache[key] = bmp;
                return bmp;
            }
            catch { return null; }
        }

        private UIElement MakeAvatarCircle(string avatarBase64, string displayName, string themeId, double size)
        {
            Color c1, c2;
            GetProfileThemeColors(themeId, out c1, out c2);
            var ringGrad = new LinearGradientBrush(c1, c2, 45);
            ringGrad.Freeze();

            var bmp = DecodeAvatarBitmap(avatarBase64);
            var grid = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = false };
            if (bmp != null)
            {
                var ell = new System.Windows.Shapes.Ellipse
                {
                    Width = size,
                    Height = size,
                    Stroke = ringGrad,
                    StrokeThickness = 2,
                    Fill = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill }
                };
                grid.Children.Add(ell);
            }
            else
            {
                string initials = string.IsNullOrWhiteSpace(displayName) ? "?" : displayName.Trim().Substring(0, Math.Min(2, displayName.Trim().Length)).ToUpperInvariant();
                var bgGrad = new LinearGradientBrush(Color.FromArgb(220, c1.R, c1.G, c1.B), Color.FromArgb(220, c2.R, c2.G, c2.B), 45);
                bgGrad.Freeze();
                grid.Children.Add(new System.Windows.Shapes.Ellipse { Width = size, Height = size, Fill = bgGrad, Stroke = ringGrad, StrokeThickness = 1.5 });
                grid.Children.Add(new TextBlock
                {
                    Text = initials,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = Math.Max(11, size * 0.36),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            grid.Children.Add(CreateAvatarSantaHat(size));
            return grid;
        }

        private Border BuildThemedPersonCard(string displayName, string username, string bio, string subLine, Brush subBrush, string avatarBase64, string themeId, DockPanel rightControlsRow)
        {
            Color c1, c2;
            GetProfileThemeColors(themeId, out c1, out c2);
            var accentGrad = new LinearGradientBrush(c1, c2, 90);
            accentGrad.Freeze();
            var bgTint = new LinearGradientBrush(Color.FromArgb(42, c1.R, c1.G, c1.B), Color.FromArgb(14, c2.R, c2.G, c2.B), 0);
            bgTint.Freeze();
            var borderBrush = new SolidColorBrush(Color.FromArgb(115, c1.R, c1.G, c1.B));
            borderBrush.Freeze();

            var inner = rightControlsRow;
            inner.Margin = new Thickness(0);

            var avWrap = new Border { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, Child = MakeAvatarCircle(avatarBase64, displayName, themeId, 40) };
            DockPanel.SetDock(avWrap, Dock.Left);
            inner.Children.Add(avWrap);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock { Text = displayName, Foreground = TextMain, FontWeight = FontWeights.Bold, FontSize = 13.5 });
            nameRow.Children.Add(new TextBlock { Text = "  @" + username, Foreground = TextSub, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
            info.Children.Add(nameRow);
            if (!string.IsNullOrWhiteSpace(bio))
                info.Children.Add(new TextBlock { Text = bio, Foreground = new SolidColorBrush(Color.FromArgb(220, 240, 232, 248)), FontSize = 11.5, FontStyle = FontStyles.Italic, Margin = new Thickness(0, 1, 0, 1), TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = subLine, Foreground = subBrush, FontSize = 11.5 });
            inner.Children.Add(info);

            var outerDock = new DockPanel();
            var strip = new Border { Width = 4, Background = accentGrad, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 2, 12, 2) };
            DockPanel.SetDock(strip, Dock.Left);
            outerDock.Children.Add(strip);
            outerDock.Children.Add(inner);

            return new Border
            {
                Background = bgTint,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Child = outerDock
            };
        }

        private void RebuildProfileThemeButtons()
        {
            if (_profThemePanel == null) return;
            _profThemePanel.Children.Clear();
            foreach (var t in ProfileThemes)
            {
                string id = t[0], title = t[1];
                Color c1 = (Color)ColorConverter.ConvertFromString(t[2]);
                Color c2 = (Color)ColorConverter.ConvertFromString(t[3]);
                bool sel = string.Equals(_profEditTheme, id, StringComparison.OrdinalIgnoreCase);
                var grad = new LinearGradientBrush(c1, c2, 0);
                grad.Freeze();

                var swatch = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = grad, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
                var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(swatch);
                sp.Children.Add(new TextBlock { Text = title, Foreground = sel ? Brushes.White : TextSub, FontSize = 12, FontWeight = sel ? FontWeights.Bold : FontWeights.Normal });

                var btn = new Button
                {
                    Content = sp,
                    Height = 32,
                    Padding = new Thickness(10, 0, 12, 0),
                    Margin = new Thickness(0, 0, 8, 8),
                    Background = sel ? new SolidColorBrush(Color.FromArgb(90, c1.R, c1.G, c1.B)) : BgInput,
                    BorderBrush = sel ? new SolidColorBrush(c1) : BorderCol,
                    BorderThickness = new Thickness(sel ? 1.5 : 1)
                };
                btn.Click += (s, e) =>
                {
                    _profEditTheme = id;
                    RebuildProfileThemeButtons();
                    RefreshMyProfileEditor(false);
                };
                _profThemePanel.Children.Add(btn);
            }
        }

        private string OpenImageCropDialog(string filePath, int outW, int outH, bool circularMask, string dialogTitle)
        {
            var workBmp = new System.Drawing.Bitmap(filePath);
            try
            {
                bool accepted = false;
                double aspect = (double)outW / outH;

                // Full-window borderless dark translucent overlay matching Telegram-style cropper
                var dlg = new Window
                {
                    Title = dialogTitle,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = new SolidColorBrush(Ink(BgWindow,228)),
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    Owner = this,
                    Left = this.WindowState == WindowState.Maximized ? 0 : this.Left,
                    Top = this.WindowState == WindowState.Maximized ? 0 : this.Top,
                    Width = this.ActualWidth > 400 ? this.ActualWidth : 980,
                    Height = this.ActualHeight > 300 ? this.ActualHeight : 680,
                    Foreground = TextMain,
                    FontFamily = RoundFont
                };

                double maxStageW = Math.Max(340, dlg.Width - 120);
                double maxStageH = Math.Max(260, dlg.Height - 130);

                var rootGrid = new Grid();
                rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });

                var stageHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(stageHost, 0);
                rootGrid.Children.Add(stageHost);

                var stage = new Canvas { ClipToBounds = false, Background = Brushes.Transparent };
                stageHost.Children.Add(stage);

                var imgCtrl = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false };
                stage.Children.Add(imgCtrl);

                // Dark scrim outside the crop region (circular or rectangular)
                var scrimPath = new System.Windows.Shapes.Path
                {
                    Fill = new SolidColorBrush(Color.FromArgb(148, 0, 0, 0)),
                    IsHitTestVisible = false
                };
                stage.Children.Add(scrimPath);

                // Thin bright outline of the crop region
                var outlinePath = new System.Windows.Shapes.Path
                {
                    Stroke = new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)),
                    StrokeThickness = 1.4,
                    Fill = Brushes.Transparent,
                    IsHitTestVisible = false
                };
                stage.Children.Add(outlinePath);

                // 4 white corner brackets (TL, TR, BL, BR) for resizing — Telegram style
                var corners = new System.Windows.Shapes.Path[4];
                string[] cornerCursors = { "NWSE", "NESW", "NESW", "NWSE" };
                for (int i = 0; i < 4; i++)
                {
                    corners[i] = new System.Windows.Shapes.Path
                    {
                        Stroke = Brushes.White,
                        StrokeThickness = 3.0,
                        StrokeStartLineCap = PenLineCap.Square,
                        StrokeEndLineCap = PenLineCap.Square,
                        Fill = Brushes.Transparent,
                        IsHitTestVisible = false
                    };
                    stage.Children.Add(corners[i]);
                }

                // Transparent hit surface over the whole stage for smooth drag + corner resize + wheel zoom
                var hitLayer = new Border { Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.SizeAll };
                stage.Children.Add(hitLayer);

                double dispW = 0, dispH = 0;
                double cropX = 0, cropY = 0, cropW = 0, cropH = 0;

                Action rebuildPreviewFromWorkBmp = null;
                Action updateOverlay = () =>
                {
                    // Clamp crop rect inside displayed image
                    double minW = circularMask ? 64 : 120;
                    double minH = minW / aspect;
                    if (minH < 44) { minH = 44; minW = minH * aspect; }

                    if (cropW < minW) { cropW = minW; cropH = cropW / aspect; }
                    if (cropH < minH) { cropH = minH; cropW = cropH * aspect; }
                    if (cropW > dispW) { cropW = dispW; cropH = cropW / aspect; }
                    if (cropH > dispH) { cropH = dispH; cropW = cropH * aspect; }

                    if (cropX < 0) cropX = 0;
                    if (cropY < 0) cropY = 0;
                    if (cropX + cropW > dispW) cropX = Math.Max(0, dispW - cropW);
                    if (cropY + cropH > dispH) cropY = Math.Max(0, dispH - cropH);

                    var fullRect = new RectangleGeometry(new Rect(0, 0, dispW, dispH));
                    Geometry hole = circularMask
                        ? (Geometry)new EllipseGeometry(new Point(cropX + cropW / 2.0, cropY + cropH / 2.0), cropW / 2.0, cropH / 2.0)
                        : (Geometry)new RectangleGeometry(new Rect(cropX, cropY, cropW, cropH), 6, 6);

                    scrimPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, fullRect, hole);
                    outlinePath.Data = hole;

                    double arm = Math.Min(18, Math.Min(cropW, cropH) * 0.22);
                    double x1 = cropX, y1 = cropY, x2 = cropX + cropW, y2 = cropY + cropH;
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    corners[0].Data = Geometry.Parse(string.Format(inv, "M {0},{1} L {2},{3} L {4},{5}", x1, y1 + arm, x1, y1, x1 + arm, y1));
                    corners[1].Data = Geometry.Parse(string.Format(inv, "M {0},{1} L {2},{3} L {4},{5}", x2 - arm, y1, x2, y1, x2, y1 + arm));
                    corners[2].Data = Geometry.Parse(string.Format(inv, "M {0},{1} L {2},{3} L {4},{5}", x1, y2 - arm, x1, y2, x1 + arm, y2));
                    corners[3].Data = Geometry.Parse(string.Format(inv, "M {0},{1} L {2},{3} L {4},{5}", x2 - arm, y2, x2, y2, x2, y2 - arm));
                };

                rebuildPreviewFromWorkBmp = () =>
                {
                    var previewBmp = new BitmapImage();
                    using (var ms = new MemoryStream())
                    {
                        workBmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        ms.Position = 0;
                        previewBmp.BeginInit();
                        previewBmp.CacheOption = BitmapCacheOption.OnLoad;
                        previewBmp.StreamSource = ms;
                        previewBmp.EndInit();
                    }
                    previewBmp.Freeze();
                    imgCtrl.Source = previewBmp;

                    double scale = Math.Min(maxStageW / workBmp.Width, maxStageH / workBmp.Height);
                    if (scale > 1.0) scale = 1.0;
                    dispW = Math.Max(140, Math.Round(workBmp.Width * scale));
                    dispH = Math.Max(120, Math.Round(workBmp.Height * scale));

                    stage.Width = dispW; stage.Height = dispH;
                    imgCtrl.Width = dispW; imgCtrl.Height = dispH;
                    hitLayer.Width = dispW; hitLayer.Height = dispH;

                    // Default crop box centered, ~85% of max fitting area
                    double fitW = dispW * 0.88;
                    double fitH = fitW / aspect;
                    if (fitH > dispH * 0.88)
                    {
                        fitH = dispH * 0.88;
                        fitW = fitH * aspect;
                    }
                    cropW = fitW;
                    cropH = fitH;
                    cropX = (dispW - cropW) / 2.0;
                    cropY = (dispH - cropH) / 2.0;
                    updateOverlay();
                };

                rebuildPreviewFromWorkBmp();

                // Drag mode: -1 = none, 0 = move box, 1..4 = resize TL/TR/BL/BR
                int dragMode = -1;
                Point startPt = new Point();
                double startX = 0, startY = 0, startW = 0, startH = 0;

                Func<Point, int> hitTestMode = pt =>
                {
                    const double tol = 22.0;
                    double x1 = cropX, y1 = cropY, x2 = cropX + cropW, y2 = cropY + cropH;
                    if (Math.Abs(pt.X - x1) <= tol && Math.Abs(pt.Y - y1) <= tol) return 1; // TL
                    if (Math.Abs(pt.X - x2) <= tol && Math.Abs(pt.Y - y1) <= tol) return 2; // TR
                    if (Math.Abs(pt.X - x1) <= tol && Math.Abs(pt.Y - y2) <= tol) return 3; // BL
                    if (Math.Abs(pt.X - x2) <= tol && Math.Abs(pt.Y - y2) <= tol) return 4; // BR
                    if (pt.X >= x1 && pt.X <= x2 && pt.Y >= y1 && pt.Y <= y2) return 0; // Move
                    return -1;
                };

                hitLayer.MouseMove += (s, e) =>
                {
                    Point cur = e.GetPosition(stage);
                    if (dragMode == -1)
                    {
                        int hm = hitTestMode(cur);
                        if (hm == 1 || hm == 4) hitLayer.Cursor = System.Windows.Input.Cursors.SizeNWSE;
                        else if (hm == 2 || hm == 3) hitLayer.Cursor = System.Windows.Input.Cursors.SizeNESW;
                        else if (hm == 0) hitLayer.Cursor = System.Windows.Input.Cursors.SizeAll;
                        else hitLayer.Cursor = System.Windows.Input.Cursors.Arrow;
                        return;
                    }

                    double dx = cur.X - startPt.X;
                    double dy = cur.Y - startPt.Y;
                    if (dragMode == 0)
                    {
                        cropX = startX + dx;
                        cropY = startY + dy;
                    }
                    else
                    {
                        double anchorX = (dragMode == 1 || dragMode == 3) ? (startX + startW) : startX;
                        double anchorY = (dragMode == 1 || dragMode == 2) ? (startY + startH) : startY;
                        double maxAvailW = (dragMode == 1 || dragMode == 3) ? anchorX : (dispW - anchorX);
                        double maxAvailH = (dragMode == 1 || dragMode == 2) ? anchorY : (dispH - anchorY);
                        double maxW = Math.Min(maxAvailW, maxAvailH * aspect);

                        double deltaW = (dragMode == 2 || dragMode == 4) ? dx : -dx;
                        double deltaH = (dragMode == 3 || dragMode == 4) ? dy : -dy;
                        double dUse = Math.Abs(deltaW) >= Math.Abs(deltaH * aspect) ? deltaW : (deltaH * aspect);
                        double newW = Math.Max(64, Math.Min(maxW, startW + dUse));
                        double newH = newW / aspect;

                        cropX = (dragMode == 1 || dragMode == 3) ? (anchorX - newW) : anchorX;
                        cropY = (dragMode == 1 || dragMode == 2) ? (anchorY - newH) : anchorY;
                        cropW = newW; cropH = newH;
                    }
                    updateOverlay();
                };

                hitLayer.MouseLeftButtonDown += (s, e) =>
                {
                    Point cur = e.GetPosition(stage);
                    dragMode = hitTestMode(cur);
                    if (dragMode != -1)
                    {
                        startPt = cur;
                        startX = cropX; startY = cropY; startW = cropW; startH = cropH;
                        hitLayer.CaptureMouse();
                    }
                };
                hitLayer.MouseLeftButtonUp += (s, e) =>
                {
                    dragMode = -1;
                    hitLayer.ReleaseMouseCapture();
                };
                hitLayer.MouseWheel += (s, e) =>
                {
                    double factor = e.Delta > 0 ? 0.92 : 1.08;
                    double cx = cropX + cropW / 2.0;
                    double cy = cropY + cropH / 2.0;
                    cropW *= factor;
                    cropH = cropW / aspect;
                    cropX = cx - cropW / 2.0;
                    cropY = cy - cropH / 2.0;
                    updateOverlay();
                };

                // Bottom centered dark pill toolbar (Telegram reference style)
                var pill = new Border
                {
                    Background = new SolidColorBrush(Ink(BgWindow,238)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(22),
                    Padding = new Thickness(14, 4, 14, 4),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                Func<string, Brush, Action, Button> makePillBtn = (txt, fg, onClick) =>
                {
                    var b = new Button
                    {
                        Content = txt,
                        Background = Brushes.Transparent,
                        BorderThickness = new Thickness(0),
                        Foreground = fg,
                        FontSize = 13.5,
                        Height = 34,
                        Padding = new Thickness(12, 0, 12, 0),
                        Cursor = System.Windows.Input.Cursors.Hand
                    };
                    b.Click += (s, e) => onClick();
                    return b;
                };

                pillRow.Children.Add(makePillBtn("Отмена", TextMain, () => dlg.Close()));
                pillRow.Children.Add(makePillBtn("⇄", TextSub, () =>
                {
                    workBmp.RotateFlip(System.Drawing.RotateFlipType.RotateNoneFlipX);
                    rebuildPreviewFromWorkBmp();
                }));
                pillRow.Children.Add(makePillBtn("↻", TextSub, () =>
                {
                    workBmp.RotateFlip(System.Drawing.RotateFlipType.Rotate90FlipNone);
                    rebuildPreviewFromWorkBmp();
                }));
                pillRow.Children.Add(makePillBtn("Установить", Primary, () => { accepted = true; dlg.Close(); }));

                pill.Child = pillRow;
                Grid.SetRow(pill, 1);
                rootGrid.Children.Add(pill);

                dlg.KeyDown += (s, e) =>
                {
                    if (e.Key == System.Windows.Input.Key.Escape) dlg.Close();
                    else if (e.Key == System.Windows.Input.Key.Enter) { accepted = true; dlg.Close(); }
                };

                dlg.Content = rootGrid;
                ShareGlass(dlg);
                dlg.ShowDialog();
                if (!accepted) return null;

                // Map exact crop rectangle back to source bitmap pixels
                float sx = (float)(cropX * workBmp.Width / dispW);
                float sy = (float)(cropY * workBmp.Height / dispH);
                float sw = (float)(cropW * workBmp.Width / dispW);
                float sh = (float)(cropH * workBmp.Height / dispH);

                using (var bmp = new System.Drawing.Bitmap(outW, outH))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(workBmp, new System.Drawing.RectangleF(0, 0, outW, outH), new System.Drawing.RectangleF(sx, sy, sw, sh), System.Drawing.GraphicsUnit.Pixel);

                    var codec = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/jpeg");
                    using (var ms = new MemoryStream())
                    {
                        if (codec != null)
                        {
                            var ep = new System.Drawing.Imaging.EncoderParameters(1);
                            ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 86L);
                            bmp.Save(ms, codec, ep);
                        }
                        else bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        return Convert.ToBase64String(ms.ToArray());
                    }
                }
            }
            finally
            {
                workBmp.Dispose();
            }
        }

        private string GetSavedProfileSourcePath(string kind)
        {
            string dir = Path.Combine(_dataDir, "profile-src");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, kind + "-orig.png");
        }

        private void SaveProfileSourceCopy(string srcFilePath, string kind)
        {
            try
            {
                using (var img = System.Drawing.Image.FromFile(srcFilePath))
                    img.Save(GetSavedProfileSourcePath(kind), System.Drawing.Imaging.ImageFormat.Png);
            }
            catch { }
        }

        private string MaterializeCurrentImageForEdit(string kind, string currentData)
        {
            string savedOrig = GetSavedProfileSourcePath(kind);
            if (File.Exists(savedOrig)) return savedOrig;
            if (string.IsNullOrWhiteSpace(currentData)) return null;

            string s = currentData.Trim();
            try
            {
                byte[] bytes = null;
                if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                        bytes = wc.DownloadData(s);
                    }
                }
                else
                {
                    bytes = Convert.FromBase64String(s);
                }
                if (bytes != null && bytes.Length > 32)
                {
                    string tmp = Path.Combine(Path.GetTempPath(), "revived-edit-" + kind + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".img");
                    File.WriteAllBytes(tmp, bytes);
                    return tmp;
                }
            }
            catch { }
            return null;
        }

        private void PickAvatarImage()
        {
            using (var dlg = new System.Windows.Forms.OpenFileDialog
            {
                Title = "Выберите картинку для аватарки",
                Filter = "Изображения (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try
                {
                    string b64 = OpenImageCropDialog(dlg.FileName, 192, 192, true, "Настройка аватарки (размер и положение)");
                    if (string.IsNullOrEmpty(b64)) return;
                    SaveProfileSourceCopy(dlg.FileName, "avatar");
                    _profEditAvatarB64 = b64;
                    _profAvatarDirty = true;
                    RefreshMyProfileEditor(false);
                }
                catch (Exception ex)
                {
                    _accMsg.Foreground = AccentCoral;
                    _accMsg.Text = "Не удалось загрузить картинку: " + ex.Message;
                }
            }
        }

        private void EditExistingAvatar()
        {
            string srcPath = MaterializeCurrentImageForEdit("avatar", _profEditAvatarB64);
            if (string.IsNullOrEmpty(srcPath)) { PickAvatarImage(); return; }
            try
            {
                string b64 = OpenImageCropDialog(srcPath, 192, 192, true, "Изменить аватарку (размер и положение)");
                if (string.IsNullOrEmpty(b64)) return;
                _profEditAvatarB64 = b64;
                _profAvatarDirty = true;
                RefreshMyProfileEditor(false);
            }
            catch (Exception ex)
            {
                _accMsg.Foreground = AccentCoral;
                _accMsg.Text = "Не удалось изменить аватарку: " + ex.Message;
            }
        }

        private void PickBannerImage()
        {
            using (var dlg = new System.Windows.Forms.OpenFileDialog
            {
                Title = "Выберите картинку для шапки профиля",
                Filter = "Изображения (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try
                {
                    string b64 = OpenImageCropDialog(dlg.FileName, 960, 240, false, "Настройка шапки профиля (размер и положение)");
                    if (string.IsNullOrEmpty(b64)) return;
                    SaveProfileSourceCopy(dlg.FileName, "banner");
                    _profEditBanner = b64;
                    _profBannerDirty = true;
                    RefreshMyProfileEditor(false);
                }
                catch (Exception ex)
                {
                    _accMsg.Foreground = AccentCoral;
                    _accMsg.Text = "Не удалось загрузить шапку: " + ex.Message;
                }
            }
        }

        private void EditExistingBanner()
        {
            string srcPath = MaterializeCurrentImageForEdit("banner", _profEditBanner);
            if (string.IsNullOrEmpty(srcPath)) { PickBannerImage(); return; }
            try
            {
                string b64 = OpenImageCropDialog(srcPath, 960, 240, false, "Изменить шапку профиля (размер и положение)");
                if (string.IsNullOrEmpty(b64)) return;
                _profEditBanner = b64;
                _profBannerDirty = true;
                RefreshMyProfileEditor(false);
            }
            catch (Exception ex)
            {
                _accMsg.Foreground = AccentCoral;
                _accMsg.Text = "Не удалось изменить шапку: " + ex.Message;
            }
        }

        private UIElement BuildRichProfileCard(string displayName, string username, string bio, string statusLine, Brush statusBrush, string avatarData, string bannerData, string themeId)
        {
            Color c1, c2;
            GetProfileThemeColors(themeId, out c1, out c2);

            const double avatarSize = 96;
            const double bannerAspect = 4.0; // Exact 4:1 match with 960x240 banner cropper

            var root = new Grid { ClipToBounds = true };

            // Main vertical stack: Top Banner + Bottom Theme Design
            var stack = new StackPanel();

            // 1) Profile Banner (user's image or themed gradient, locked to 4:1 aspect ratio so nothing gets cut off!)
            var bannerGrid = new Grid { Height = 170, ClipToBounds = true };
            var bannerBmp = DecodeAvatarBitmap(bannerData);
            if (bannerBmp != null)
            {
                var imgBrush = new ImageBrush(bannerBmp) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center };
                imgBrush.Freeze();
                bannerGrid.Background = imgBrush;
            }
            else
            {
                var defBannerGrad = new LinearGradientBrush(
                    Color.FromArgb(225, c1.R, c1.G, c1.B),
                    Color.FromArgb(180, c2.R, c2.G, c2.B), 25);
                defBannerGrad.Freeze();
                bannerGrid.Background = defBannerGrad;
            }
            var bannerShade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            bannerShade.GradientStops.Add(new GradientStop(Ink(BgWindow,0), 0.55));
            bannerShade.GradientStops.Add(new GradientStop(Ink(BgWindow,125), 1.0));
            bannerShade.Freeze();
            bannerGrid.Children.Add(new Border { Background = bannerShade });
            stack.Children.Add(bannerGrid);

            // 2) Profile Theme Body (selected profile design below banner)
            var themeBodyGrad = new LinearGradientBrush(
                Color.FromArgb(175, c1.R, c1.G, c1.B),
                Color.FromArgb(95, c2.R, c2.G, c2.B), 15);
            themeBodyGrad.Freeze();
            var bodyDark = new LinearGradientBrush(
                Ink(BgWindow,155),
                Ink(BgWindow,115), 90);
            bodyDark.Freeze();

            var bodyWrap = new Grid { MinHeight = 104, Background = themeBodyGrad };
            bodyWrap.Children.Add(new Border { Background = bodyDark });

            var textShadow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(10, 12, 26), BlurRadius = 8, ShadowDepth = 1.5, Opacity = 0.75 };
            textShadow.Freeze();

            var info = new StackPanel
            {
                Margin = new Thickness(134, 12, 18, 16),
                VerticalAlignment = VerticalAlignment.Top
            };
            info.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
                Foreground = Brushes.White,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Effect = textShadow
            });
            var subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            subRow.Children.Add(new TextBlock
            {
                Text = "@" + username,
                Foreground = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (!string.IsNullOrWhiteSpace(statusLine))
            {
                subRow.Children.Add(new TextBlock
                {
                    Text = "  •  " + statusLine,
                    Foreground = statusBrush ?? TextSub,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            info.Children.Add(subRow);
            if (!string.IsNullOrWhiteSpace(bio))
            {
                info.Children.Add(new TextBlock
                {
                    Text = bio,
                    Foreground = new SolidColorBrush(Color.FromArgb(238, 255, 248, 252)),
                    FontSize = 13,
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(0, 8, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                });
            }
            bodyWrap.Children.Add(info);
            stack.Children.Add(bodyWrap);
            root.Children.Add(stack);

            if (string.Equals(themeId, "new_year_2026", StringComparison.OrdinalIgnoreCase))
            {
                var nyTag = new Border
                {
                    Background = new SolidColorBrush(Ink(BgCard,216)),
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 10, 12, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "❄ Новогоднее оформление",
                        Foreground = TextMain,
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold
                    }
                };
                root.Children.Add(nyTag);
            }

            // 3) Large Avatar pinned to left edge, straddling 50% on banner + 50% on profile design
            var avRing = new Border
            {
                Width = avatarSize + 8,
                Height = avatarSize + 8,
                CornerRadius = new CornerRadius((avatarSize + 8) / 2.0),
                Background = BgCard,
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(20, 170 - (avatarSize / 2.0) - 4, 0, 0),
                Child = MakeAvatarCircle(avatarData, displayName, themeId, avatarSize)
            };
            root.Children.Add(avRing);

            var cardBorder = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(185, c1.R, c1.G, c1.B)),
                BorderThickness = new Thickness(1.5),
                Background = BgCard,
                ClipToBounds = true,
                Child = root
            };
            cardBorder.SizeChanged += (s, e) =>
            {
                cardBorder.Clip = new RectangleGeometry(new Rect(e.NewSize), 14, 14);
                if (e.NewSize.Width > 100)
                {
                    double bh = Math.Max(132, Math.Min(260, Math.Round(e.NewSize.Width / bannerAspect)));
                    if (Math.Abs(bannerGrid.Height - bh) > 1)
                    {
                        bannerGrid.Height = bh;
                        avRing.Margin = new Thickness(20, bh - (avatarSize / 2.0) - 4, 0, 0);
                    }
                }
            };
            return cardBorder;
        }

        private void ShowUserProfileDialog(string username, string displayName, string bio, string statusLine, Brush statusBrush, string avatarData, string bannerData, string themeId)
        {
            if (string.IsNullOrWhiteSpace(username) || _pageHost == null) return;
            _viewingProfileUser = username.Trim();
            _viewingProfileStatusFallback = statusLine ?? "";
            _viewingProfileStatusBrush = statusBrush ?? TextSub;
            _social.FetchPublicProfileAsync(_viewingProfileUser);

            var outer = new StackPanel { MaxWidth = 880, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(22, 20, 22, 24) };

            var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var btnBack = MakeButton("← Назад", BgInput, 118, 34);
            btnBack.Click += (s, e) => SelectPage(4);
            DockPanel.SetDock(btnBack, Dock.Left);
            topBar.Children.Add(btnBack);
            topBar.Children.Add(new TextBlock
            {
                Text = "Профиль игрока  @" + _viewingProfileUser,
                Foreground = TextSub,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            });
            outer.Children.Add(topBar);

            _viewingProfileCardHost = new Border { Margin = new Thickness(0, 0, 0, 14) };
            string lDisp, lBio, lAv, lBn, lTh;
            if (_social.TryGetLatestPeerProfile(_viewingProfileUser, out lDisp, out lBio, out lAv, out lBn, out lTh))
            {
                if (!string.IsNullOrEmpty(lDisp)) displayName = lDisp;
                if (!string.IsNullOrEmpty(lBio)) bio = lBio;
                if (!string.IsNullOrEmpty(lAv)) avatarData = lAv;
                if (!string.IsNullOrEmpty(lBn)) bannerData = lBn;
                if (!string.IsNullOrEmpty(lTh)) themeId = lTh;
            }
            _viewingProfileCardHost.Child = BuildRichProfileCard(displayName, _viewingProfileUser, bio, statusLine, statusBrush, avatarData, bannerData, themeId);
            outer.Children.Add(_viewingProfileCardHost);

            var page = WrapScroll(outer);
            _pageHost.Content = page;
            if (IsLoaded) Reveal((FrameworkElement)page, 0, 16, 260, 0);
        }

        private void RefreshOpenUserProfileView()
        {
            if (string.IsNullOrWhiteSpace(_viewingProfileUser) || _viewingProfileCardHost == null) return;
            string u = _viewingProfileUser;
            _social.FetchPublicProfileAsync(u);

            string disp = u, bio = "", av = "", bn = "", th = "vice_sunset";
            string stLine = _viewingProfileStatusFallback;
            Brush stBrush = _viewingProfileStatusBrush ?? TextSub;
            bool found = false;

            if (_me != null && _me.Friends != null)
            {
                var f = _me.Friends.FirstOrDefault(x => string.Equals(x.Username, u, StringComparison.OrdinalIgnoreCase));
                if (f != null)
                {
                    disp = string.IsNullOrEmpty(f.DisplayName) ? f.Username : f.DisplayName;
                    bio = f.ProfileBio ?? "";
                    av = f.AvatarBase64 ?? "";
                    bn = f.ProfileBanner ?? "";
                    th = string.IsNullOrWhiteSpace(f.ProfileTheme) ? "vice_sunset" : f.ProfileTheme;
                    stLine = f.Status == "hosting"
                        ? L.T("fr_st_hosting") + f.HostServerName + " (" + f.HostAddress + ")"
                        : (f.Status == "ingame" ? L.T("fr_st_ingame") : (f.Status == "online" ? L.T("fr_st_online") : L.T("fr_st_offline")));
                    stBrush = f.Status == "offline" ? TextSub : AccentGreen;
                    found = true;
                }
            }
            if (!found && _me != null && _me.RadminPeers != null)
            {
                var p = _me.RadminPeers.FirstOrDefault(x => string.Equals(x.Username, u, StringComparison.OrdinalIgnoreCase));
                if (p != null)
                {
                    disp = string.IsNullOrEmpty(p.DisplayName) ? p.Username : p.DisplayName;
                    bio = p.ProfileBio ?? "";
                    av = p.AvatarBase64 ?? "";
                    bn = p.ProfileBanner ?? "";
                    th = string.IsNullOrWhiteSpace(p.ProfileTheme) ? "vice_sunset" : p.ProfileTheme;
                    stLine = "Radmin IP: " + p.Ip;
                    stBrush = AccentGreen;
                    found = true;
                }
            }
            string lDisp, lBio, lAv, lBn, lTh;
            if (_social.TryGetLatestPeerProfile(u, out lDisp, out lBio, out lAv, out lBn, out lTh))
            {
                if (!string.IsNullOrEmpty(lDisp)) disp = lDisp;
                if (!string.IsNullOrEmpty(lBio)) bio = lBio;
                if (!string.IsNullOrEmpty(lAv)) av = lAv;
                if (!string.IsNullOrEmpty(lBn)) bn = lBn;
                if (!string.IsNullOrEmpty(lTh)) th = lTh;
                found = true;
            }
            if (found)
                _viewingProfileCardHost.Child = BuildRichProfileCard(disp, u, bio, stLine, stBrush, av, bn, th);
        }

        private void RefreshMyProfileEditor(bool loadFromMe)
        {
            if (_me == null || !_me.Ok) return;
            if (loadFromMe)
            {
                _profEditTheme = string.IsNullOrWhiteSpace(_me.ProfileTheme) ? "vice_sunset" : _me.ProfileTheme;
                _profEditAvatarB64 = _me.AvatarBase64 ?? "";
                _profAvatarDirty = false;
                _profEditBanner = _me.ProfileBanner ?? "";
                _profBannerDirty = false;
                if (_profNickBox != null) _profNickBox.Text = _me.DisplayName ?? _me.Username;
                if (_profBioBox != null) _profBioBox.Text = _me.ProfileBio ?? "";
                RebuildProfileThemeButtons();
            }
            if (_profPreviewCard == null) return;

            bool sm = _cfg != null && _cfg.StreamerMode;
            string nick = (_profNickBox != null && !string.IsNullOrWhiteSpace(_profNickBox.Text)) ? _profNickBox.Text.Trim() : (_me.DisplayName ?? _me.Username);
            string bio = _profBioBox != null ? _profBioBox.Text.Trim() : (_me.ProfileBio ?? "");
            string stLine = string.IsNullOrWhiteSpace(_radminIp) ? "Онлайн (облако)" : (FriendsRoomService.DetectNetworkLabel(_radminIp) + " " + StreamerPrivacyService.MaskIp(_radminIp, sm));
            string shownNick = sm ? "Streamer" : nick;
            string shownUser = sm ? "hidden" : _me.Username;
            string shownBio = sm ? "•••" : bio;

            _profPreviewCard.BorderThickness = new Thickness(0);
            _profPreviewCard.Background = Brushes.Transparent;
            _profPreviewCard.Child = BuildRichProfileCard(shownNick, shownUser, shownBio, stLine, AccentGreen, _profEditAvatarB64, _profEditBanner, _profEditTheme);
        }

        private void SaveMyProfile()
        {
            if (_me == null || !_me.Ok) return;
            string nick = _profNickBox != null ? _profNickBox.Text.Trim() : _me.DisplayName;
            string bio = _profBioBox != null ? _profBioBox.Text.Trim() : "";
            string theme = _profEditTheme;
            string av = _profEditAvatarB64;
            bool updAv = _profAvatarDirty;
            string bn = _profEditBanner;
            bool updBn = _profBannerDirty;

            _accMsg.Foreground = TextSub;
            _accMsg.Text = "Сохранение и публикация профиля...";

            int session=_session;
            string user=_me.Username, credential=_currentPassword, hub=_cfg.SocialHubHost;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var resp = string.IsNullOrWhiteSpace(hub)
                    ? _social.UpdateProfileLocal(user, credential, nick, theme, bio, av, updAv, bn, updBn)
                    : _social.CallRemote(hub, "/api/profile/update", new Dictionary<string, object> {
                        { "username", user }, { "password", credential },
                        { "displayName", nick }, { "profileTheme", theme }, { "profileBio", bio },
                        { "avatarBase64", av }, { "updateAvatar", updAv },
                        { "profileBanner", bn }, { "updateBanner", updBn }
                    });
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if(session!=_session || _me==null || (resp!=null && resp.Ok && !string.Equals(resp.Username,_me.Username,StringComparison.OrdinalIgnoreCase)))return;
                    if (resp != null && resp.Ok)
                    {
                        _me = resp;
                        _profAvatarDirty = false;
                        _profBannerDirty = false;
                        _sideUser.Text = string.IsNullOrWhiteSpace(_me.DisplayName) ? ("@" + user) : _me.DisplayName;
                        _sideUserSub.Text = "@" + user + " • Radmin";
                        UpdateSideAvatar();
                        _accMsg.Foreground = AccentGreen;
                        _accMsg.Text = L.T("prof_saved");
                        RefreshMyProfileEditor(true);
                        RenderFriends();
                        RefreshSocialState(true);
                    }
                    else
                    {
                        _accMsg.Foreground = AccentCoral;
                        _accMsg.Text = (resp != null ? resp.Error : null) ?? "Не удалось сохранить профиль.";
                    }
                }));
            });
        }

        // ---- PAGE 4: ACCOUNT ----
        private UIElement BuildAccountTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("acc_title"), L.T("acc_sub"), "tab_account.jpg"));

            _accAuthPanel = new StackPanel();
            _accUser = MakeTextBox(_cfg.SavedUsername, 280);
            _accDisplay = MakeTextBox("", 280);
            _accPass = MakePasswordBox(280);
            _accHub = MakeTextBox(_cfg.SocialHubHost, 280);

            _accAuthPanel.Children.Add(Fields(Field(L.T("acc_user"), _accUser, 1), Field(L.T("acc_display"), _accDisplay, 1)));
            _accAuthPanel.Children.Add(Fields(Field(L.T("acc_pass"), _accPass, 1), Field(L.T("acc_hub"), _accHub, 1)));
            _accAuthPanel.Children.Add(new TextBlock
            {
                Text = L.T("acc_hub_tip") + _radminIp + ":7778).",
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 16)
            });

            var authBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnLogin = MakeButton(L.T("acc_login"), Primary, 152, 40);
            btnLogin.Click += (s, e) => DoLogin(_accUser.Text.Trim(), _accPass.Password, _accHub.Text.Trim());
            var btnReg = MakeButton(L.T("acc_register"), BgInput, 180, 40);
            btnReg.Margin = new Thickness(8, 0, 0, 0);
            btnReg.Click += (s, e) => DoRegister(_accUser.Text.Trim(), _accDisplay.Text.Trim(), _accPass.Password, _accHub.Text.Trim());
            authBtns.Children.Add(btnLogin);
            authBtns.Children.Add(btnReg);
            _accAuthPanel.Children.Add(authBtns);

            _accProfilePanel = new StackPanel { Visibility = Visibility.Collapsed };

            // Live Profile Preview Card (styled with user's chosen ProfileTheme, Avatar, DisplayName & Bio)
            _profPreviewCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 0, 0, 16),
                ClipToBounds = true
            };
            _accProfilePanel.Children.Add(_profPreviewCard);

            _profNickBox = MakeTextBox("", 280);
            _profNickBox.TextChanged += (s, e) => RefreshMyProfileEditor(false);
            _profBioBox = MakeTextBox("", 320);
            _profBioBox.TextChanged += (s, e) => RefreshMyProfileEditor(false);
            _accProfilePanel.Children.Add(Fields(Field(L.T("prof_nick"), _profNickBox, 1), Field(L.T("prof_bio"), _profBioBox, 1)));

            // Avatar & Banner picker rows
            var avRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnPickAv = MakeButton(L.T("prof_pick_avatar"), BgInput, 162, 34);
            btnPickAv.Margin = new Thickness(0, 0, 6, 4);
            btnPickAv.Click += (s, e) => PickAvatarImage();
            var btnEditAv = MakeButton(L.T("prof_edit_img"), BgInput, 96, 34);
            btnEditAv.Margin = new Thickness(0, 0, 6, 4);
            btnEditAv.Click += (s, e) => EditExistingAvatar();
            var btnClearAv = MakeButton(L.T("prof_clear_avatar"), BgInput, 86, 34);
            btnClearAv.Margin = new Thickness(0, 0, 0, 4);
            btnClearAv.Click += (s, e) =>
            {
                _profEditAvatarB64 = "";
                _profAvatarDirty = true;
                try { string p = GetSavedProfileSourcePath("avatar"); if (File.Exists(p)) File.Delete(p); } catch { }
                RefreshMyProfileEditor(false);
            };
            avRow.Children.Add(btnPickAv);
            avRow.Children.Add(btnEditAv);
            avRow.Children.Add(btnClearAv);

            var bnRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnPickBn = MakeButton(L.T("prof_pick_banner"), BgInput, 162, 34);
            btnPickBn.Margin = new Thickness(0, 0, 6, 4);
            btnPickBn.Click += (s, e) => PickBannerImage();
            var btnEditBn = MakeButton(L.T("prof_edit_img"), BgInput, 96, 34);
            btnEditBn.Margin = new Thickness(0, 0, 6, 4);
            btnEditBn.Click += (s, e) => EditExistingBanner();
            var btnClearBn = MakeButton(L.T("prof_clear_avatar"), BgInput, 86, 34);
            btnClearBn.Margin = new Thickness(0, 0, 0, 4);
            btnClearBn.Click += (s, e) =>
            {
                _profEditBanner = "";
                _profBannerDirty = true;
                try { string p = GetSavedProfileSourcePath("banner"); if (File.Exists(p)) File.Delete(p); } catch { }
                RefreshMyProfileEditor(false);
            };
            bnRow.Children.Add(btnPickBn);
            bnRow.Children.Add(btnEditBn);
            bnRow.Children.Add(btnClearBn);

            _accProfilePanel.Children.Add(Fields(Field(L.T("prof_avatar"), avRow, 1), Field(L.T("prof_banner"), bnRow, 1)));

            // Profile design theme swatches (6 GTA VI themes)
            _profThemePanel = new WrapPanel { Margin = new Thickness(0, 2, 0, 16) };
            RebuildProfileThemeButtons();
            _accProfilePanel.Children.Add(Fields(Field(L.T("prof_theme"), _profThemePanel, 1)));

            _accLoggedInfo = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, LineHeight = 20, Margin = new Thickness(0, 0, 0, 14), TextWrapping = TextWrapping.Wrap };
            _accProfilePanel.Children.Add(_accLoggedInfo);

            var profBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnSaveProf = MakeButton(L.T("prof_save"), Primary, 190, 38);
            btnSaveProf.Click += (s, e) => SaveMyProfile();
            var btnLogout = MakeButton(L.T("acc_logout"), BgInput, 150, 38);
            btnLogout.Margin = new Thickness(10, 0, 0, 0);
            btnLogout.Click += (s, e) => DoLogout();
            profBtns.Children.Add(btnSaveProf);
            profBtns.Children.Add(btnLogout);
            _accProfilePanel.Children.Add(profBtns);

            _accMsg = new TextBlock { Style = (Style)FindResource("Feedback"), Text = "", Foreground = AccentCoral, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };

            var wrap = new StackPanel();
            wrap.Children.Add(_accAuthPanel);
            wrap.Children.Add(_accProfilePanel);
            wrap.Children.Add(_accMsg);

            outer.Children.Add(MakeCard(L.T("acc_card"), wrap, "account"));
            outer.Children.Add(BuildProfilePrivacyCard());
            return outer;
        }

        // ---- PAGE 5: SETTINGS ----
        private UIElement BuildSettingsTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("set_title"), L.T("set_sub"), "tab_settings.jpg"));

            var glassEntry = _glassEntry = MakeButton("Liquid Glass   /   "+GT("Настройка стекла","Glass settings","Налаштування скла")+"   ↗",BgInput,335,42);
            glassEntry.Margin=new Thickness(0,8,0,14);
            glassEntry.Click += (s,e)=>OpenGlass();
            outer.Children.Add(glassEntry);

            var btnOpenTutorial = MakeButton("?   " + GT("Инструкция и туториал по лаунчеру (F1)", "Launcher guide & tutorial (F1)", "Інструкція та туторіал по лаунчеру (F1)"), BgInput, 335, 42);
            btnOpenTutorial.Margin = new Thickness(0, 0, 0, 14);
            btnOpenTutorial.ToolTip = GT("Пошаговый гид по всем вкладкам и функциям VIsion Launcher", "Step-by-step guide to every tab and feature in VIsion Launcher", "Покроковий гід по всіх вкладках та функціях VIsion Launcher");
            btnOpenTutorial.Click += (s, e) => ShowOnboardingTutorial(false, false);
            outer.Children.Add(btnOpenTutorial);
            var form = new StackPanel();
            _setFork = MakeTextBox(_cfg.VodkaDir, 360);
            var coreInfoBadge = new TextBlock
            {
                Foreground = AccentGreen,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 4, 0, 6)
            };
            Button btnFindVodkaCont = null, btnFindVodka = null;
            Action updateCoreBadge = () =>
            {
                string exe = FindForkExe(_cfg.VodkaDir);
                string coreName = GetCoreDisplayName(exe);
                string coreId = GetCoreId(exe);
                coreInfoBadge.Text = GT("Ядро: ", "Core: ", "Ядро: ") + coreName + GT(" · кэш и шейдеры изолированы", " · isolated cache & shaders", " · ізольований кеш і шейдери");
                if (btnFindVodkaCont != null)
                {
                    bool active = coreId == "vodka-continued";
                    btnFindVodkaCont.Background = active ? Primary : BgInput;
                    btnFindVodkaCont.Foreground = active ? BgSidebar : TextMain;
                }
                if (btnFindVodka != null)
                {
                    bool active = coreId == "vodka";
                    btnFindVodka.Background = active ? Primary : BgInput;
                    btnFindVodka.Foreground = active ? BgSidebar : TextMain;
                }
            };
            _setFork.LostFocus += (s, e) => { _cfg.VodkaDir = (_setFork.Text ?? "").Trim(); SaveConfig(); updateCoreBadge(); };
            var btnBrowseFork = MakeButton(L.T("set_browse"), BgInput, 100, 36);
            btnBrowseFork.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseFork.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = _setFork.Text })
                {
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _setFork.Text = dlg.SelectedPath;
                        _cfg.VodkaDir = dlg.SelectedPath;
                        SaveConfig();
                        updateCoreBadge();
                        if (reloadVideo != null) reloadVideo();
                        RefreshInstalledMods();
                    }
                }
            };
            var forkRow = WithAction(_setFork, btnBrowseFork);


            var forkAutoBtns = new WrapPanel { Margin = new Thickness(176, 0, 0, 10) };
            btnFindVodkaCont = MakeButton(GT("Выбрать VODKA Continued", "Use VODKA Continued", "Обрати VODKA Continued"), Primary, 210, 32);
            btnFindVodkaCont.Foreground = BgSidebar;
            btnFindVodkaCont.Margin = new Thickness(0, 0, 8, 6);
            btnFindVodkaCont.ToolTip = GT("Переключиться на ядро vodka-continued.exe с изолированным кэшем и шейдерами", "Switch to vodka-continued.exe core with isolated cache & shaders", "Перемкнутися на ядро vodka-continued.exe з ізольованим кешем");
            btnFindVodkaCont.Click += (s, e) =>
            {
                string f = AutoDetectVodkaContinued();
                if (!string.IsNullOrEmpty(f))
                {
                    string exactExe = Path.Combine(f, "vodka-continued.exe");
                    string targetVal = File.Exists(exactExe) ? exactExe : f;
                    _setFork.Text = targetVal; _cfg.VodkaDir = targetVal; SaveConfig();
                    updateCoreBadge();
                    if (reloadVideo != null) reloadVideo();
                    RefreshInstalledMods();
                    _setMsg.Foreground = AccentGreen;
                    _setMsg.Text = "Активное ядро: VODKA Continued (кэш и шейдеры изолированы) → " + targetVal;
                }
                else
                {
                    _setMsg.Foreground = AccentCoral;
                    _setMsg.Text = "vodka-continued.exe не найдена автоматически.";
                }
            };
            btnFindVodka = MakeButton(GT("Выбрать VODKA", "Use VODKA", "Обрати VODKA"), BgInput, 155, 32);
            btnFindVodka.Margin = new Thickness(0, 0, 8, 6);
            btnFindVodka.ToolTip = GT("Переключиться на классическое ядро vodka.exe с изолированным кэшем и шейдерами", "Switch to classic vodka.exe core with isolated cache & shaders", "Перемкнутися на класичне ядро vodka.exe з ізольованим кешем");
            btnFindVodka.Click += (s, e) =>
            {
                string f = AutoDetectVodka();
                if (!string.IsNullOrEmpty(f))
                {
                    string exactExe = Path.Combine(f, "vodka.exe");
                    string targetVal = File.Exists(exactExe) ? exactExe : f;
                    _setFork.Text = targetVal; _cfg.VodkaDir = targetVal; SaveConfig();
                    updateCoreBadge();
                    if (reloadVideo != null) reloadVideo();
                    RefreshInstalledMods();
                    _setMsg.Foreground = AccentGreen;
                    _setMsg.Text = "Активное ядро: VODKA (кэш и шейдеры изолированы) → " + targetVal;
                }
                else { _setMsg.Foreground = AccentCoral; _setMsg.Text = "vodka.exe не найдена автоматически."; }
            };
            updateCoreBadge();
            forkAutoBtns.Children.Add(btnFindVodkaCont);
            forkAutoBtns.Children.Add(btnFindVodka);
            forkAutoBtns.Children.Add(coreInfoBadge);

            _setGame = MakeTextBox(_cfg.GameDir, 360);
            _setGame.LostFocus += (s, e) => { _cfg.GameDir = (_setGame.Text ?? "").Trim(); SaveConfig(); };
            var btnBrowseGame = MakeButton(L.T("set_browse"), BgInput, 100, 36);
            btnBrowseGame.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseGame.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = _setGame.Text })
                {
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _setGame.Text = dlg.SelectedPath;
                        _cfg.GameDir = dlg.SelectedPath;
                        SaveConfig();
                    }
                }
            };
            var gameRow = WithAction(_setGame, btnBrowseGame);


            _setHub = MakeTextBox(_cfg.SocialHubHost, 260);
            _setHub.LostFocus += (s, e) => { if(_setHub.IsEnabled){SetLoginHub(_setHub.Text);SaveConfig();} };

            var launcherPathBox = MakeTextBox(_rootDir, 360);
            launcherPathBox.IsReadOnly = true;
            _setLauncherDirBox = launcherPathBox;
            var btnOpenLauncherDir = MakeButton(L.T("set_open_dir"), BgInput, 96, 36);
            btnOpenLauncherDir.Margin = new Thickness(8, 0, 0, 0);
            btnOpenLauncherDir.Click += (s, e) => { try { Process.Start("explorer.exe", _rootDir); } catch { } };
            var btnCopyLauncherDir = MakeButton(L.T("set_copy_dir"), BgInput, 112, 36);
            btnCopyLauncherDir.Margin = new Thickness(8, 0, 0, 0);
            btnCopyLauncherDir.Click += (s, e) =>
            {
                try { Clipboard.SetText(_rootDir); } catch { }
                bool smDir = _cfg != null && _cfg.StreamerMode;
                if (_setMsg != null) { _setMsg.Foreground = AccentGreen; _setMsg.Text = "Путь лаунчера скопирован: " + StreamerPrivacyService.MaskPath(_rootDir, smDir); }
            };
            var launcherDirBtns = new StackPanel { Orientation = Orientation.Horizontal };
            launcherDirBtns.Children.Add(btnOpenLauncherDir);
            launcherDirBtns.Children.Add(btnCopyLauncherDir);
            var launcherDirRow = WithAction(launcherPathBox, launcherDirBtns);

            form.Children.Add(FieldRow(L.T("set_fork_dir"), forkRow));
            form.Children.Add(forkAutoBtns);
            form.Children.Add(FieldRow(L.T("set_game_dir"), gameRow));
            form.Children.Add(FieldRow(L.T("set_launcher_dir"), launcherDirRow));
            form.Children.Add(Fields(Field(L.T("set_hub"), _setHub, 1)));

            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var btnAuto = MakeButton(L.T("set_find_game"), BgInput, 175, 36);
            btnAuto.Click += (s, e) =>
            {
                string summary = AutoDetectPaths(true);
                _setFork.Text = _cfg.VodkaDir;
                _setGame.Text = _cfg.GameDir;
                _setMsg.Foreground = AccentGreen;
                _setMsg.Text = summary;
            };
            var btnSave = MakeButton(L.T("set_save"), Primary, 140, 36);
            btnSave.Margin = new Thickness(8, 0, 0, 0);
            btnSave.Click += (s, e) =>
            {
                _cfg.VodkaDir = _setFork.Text.Trim();
                _cfg.GameDir = _setGame.Text.Trim();
                if(_setHub.IsEnabled)SetLoginHub(_setHub.Text);
                SaveConfig();
                _setMsg.Foreground = AccentGreen;
                _setMsg.Text = L.T("set_saved");reloadVideo();
            };
            var btnOpenData = MakeButton(L.T("set_open_data"), BgInput, 140, 36);
            btnOpenData.Margin = new Thickness(8, 0, 0, 0);
            btnOpenData.Click += (s, e) => { try { Process.Start("explorer.exe", _dataDir); } catch { } };
            btns.Children.Add(btnAuto);
            btns.Children.Add(btnSave);
            btns.Children.Add(btnOpenData);
            form.Children.Add(btns);

            _setMsg = new TextBlock { Style = (Style)FindResource("Feedback"), Text = "", Foreground = AccentGreen, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
            form.Children.Add(_setMsg);

            form.Children.Add(ForkUpdates());
            outer.Children.Add(MakeCard(L.T("set_card"), form, "settings"));
            outer.Children.Add(VideoCard());outer.Children.Add(SaveCard());outer.Children.Add(DesktopCard());

            // Diagnostics Card (Network, Ports & Version Compatibility)
            var diagWrap = new StackPanel();
            var diagTop = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            _btnRunDiag = MakeButton(L.T("diag_run"), Primary, 195, 36);
            _btnRunDiag.Click += (s, e) => RunDiagnosticsAsync();
            _diagSummary = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextWrapping = TextWrapping.Wrap };
            diagTop.Children.Add(_btnRunDiag);
            diagTop.Children.Add(_diagSummary);
            diagWrap.Children.Add(diagTop);
            diagWrap.Children.Add(Ports());
            _diagPanel = new StackPanel();
            _diagPanel.Children.Add(new TextBlock { Text = L.T("diag_idle"), Foreground = TextMuted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            diagWrap.Children.Add(_diagPanel);
            outer.Children.Add(MakeCard(L.T("diag_title"), diagWrap, "connect"));

            // Update History & Rollback Card
            var uhWrap = new StackPanel();
            uhWrap.Children.Add(new TextBlock { Text = GT("Резервные копии для ручного восстановления","Backups for manual recovery","Копії для ручного відновлення"), Foreground = TextSub, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            var bakRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            _backupBox = new ComboBox { Width = 280, Height = 34, Margin = new Thickness(0, 0, 8, 4) };
            _btnRollbackVer = MakeButton(GT("Папка копий","Backups","Папка копій"), BgInput, 155, 34);
            _btnRollbackVer.Foreground = AccentWarn;
            _btnRollbackVer.Margin = new Thickness(0, 0, 8, 4);
            _btnRollbackVer.Click += (s, e) => Process.Start("explorer.exe", UpdateHistoryManager.GetBackupsDir(_dataDir));
            var btnSaveBak = MakeButton(L.T("upd_bak_save"), BgInput, 198, 34);
            btnSaveBak.Margin = new Thickness(0, 0, 0, 4);
            btnSaveBak.Click += (s, e) =>
            {
                var saved = UpdateHistoryManager.SaveVersionBackup(_dataDir, _social.ExePath, SocialService.AppVersion);
                RefreshBackupsList();
                if (_updHistMsg != null)
                {
                    _updHistMsg.Foreground = saved != null ? AccentGreen : AccentCoral;
                    _updHistMsg.Text = saved != null ? ("Сохранена резервная копия v" + saved.Version) : "Не удалось сохранить резервную копию.";
                }
            };
            bakRow.Children.Add(_backupBox);
            bakRow.Children.Add(_btnRollbackVer);
            bakRow.Children.Add(btnSaveBak);
            uhWrap.Children.Add(bakRow);

            var notesHeaderRow = new DockPanel { Margin = new Thickness(0, 4, 0, 8) };
            _btnLoadGhNotes = MakeButton(L.T("upd_hist_load"), BgInput, 215, 30);
            _btnLoadGhNotes.FontSize = 12;
            _btnLoadGhNotes.Click += (s, e) => LoadGitHubReleaseNotesAsync();
            DockPanel.SetDock(_btnLoadGhNotes, Dock.Right);
            notesHeaderRow.Children.Add(_btnLoadGhNotes);
            notesHeaderRow.Children.Add(new TextBlock { Text = L.T("upd_notes_hdr"), Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            uhWrap.Children.Add(notesHeaderRow);

            _changelogPanel = new StackPanel();
            RenderChangelogEntries(UpdateHistoryManager.GetBuiltInChangelog());
            uhWrap.Children.Add(_changelogPanel);

            _updHistMsg = new TextBlock { Style = (Style)FindResource("Feedback"), Text = "", Foreground = TextSub, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            uhWrap.Children.Add(_updHistMsg);
            RefreshBackupsList();

            outer.Children.Add(BuildReportCard());
            outer.Children.Add(BuildRecoveryCenterCard());
            outer.Children.Add(MakeCard(L.T("upd_hist_title"), uhWrap, "recent"));
            outer.Children.Add(BuildAdminCard());
            return outer;
        }

        // ---- MOD PROFILES & CONFLICTS HANDLERS ----
        private void RefreshModProfilesCombo()
        {
            if (_modProfileBox == null) return;
            _modProfileBox.Items.Clear();
            if (_cfg.ModProfiles == null || _cfg.ModProfiles.Count == 0)
            {
                _modProfileBox.Items.Add(L.T("mod_prof_none"));
                _modProfileBox.SelectedIndex = 0;
                return;
            }
            int selIdx = 0;
            for (int i = 0; i < _cfg.ModProfiles.Count; i++)
            {
                var p = _cfg.ModProfiles[i];
                _modProfileBox.Items.Add(p.Name + " (" + (p.EnabledMods != null ? p.EnabledMods.Count : 0) + ")");
                if (string.Equals(p.Name, _cfg.ActiveModProfile, StringComparison.OrdinalIgnoreCase))
                    selIdx = i;
            }
            _modProfileBox.SelectedIndex = selIdx;
        }

        private void RefreshModConflicts(string forkRoot)
        {
            if (_modConflictsPanel == null) return;
            _modConflictsPanel.Children.Clear();
            var conflicts = ModProfileManager.DetectConflicts(forkRoot);
            if (conflicts.Count == 0)
            {
                var okPill = new Border { Background = BgInput, CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 6) };
                okPill.Child = new TextBlock { Text = L.T("mod_conf_ok"), Foreground = AccentGreen, FontSize = 12, TextWrapping = TextWrapping.Wrap };
                _modConflictsPanel.Children.Add(okPill);
                return;
            }

            foreach (var c in conflicts)
            {
                bool isErr = string.Equals(c.Severity, "error", StringComparison.OrdinalIgnoreCase);
                var box = new Border
                {
                    Background = BgInput,
                    BorderBrush = isErr ? AccentCoral : AccentWarn,
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = (isErr ? "⛔ " : "⚠ ") + c.Title, Foreground = isErr ? AccentCoral : AccentWarn, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(c.Details))
                    sp.Children.Add(new TextBlock { Text = c.Details, Foreground = TextMain, FontSize = 11, Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(c.Suggestion))
                    sp.Children.Add(new TextBlock { Text = c.Suggestion, Foreground = TextSub, FontSize = 11, TextWrapping = TextWrapping.Wrap });
                box.Child = sp;
                _modConflictsPanel.Children.Add(box);
            }
        }

        private void CreateNewModProfile()
        {
            string name = _modProfileNameBox != null ? (_modProfileNameBox.Text ?? "").Trim() : "";
            if (string.IsNullOrWhiteSpace(name))
            {
                _modsMsg.Foreground = AccentWarn;
                _modsMsg.Text = "Введите имя нового профиля модов.";
                return;
            }
            if (_cfg.ModProfiles == null) _cfg.ModProfiles = new List<ModProfile>();
            var existing = _cfg.ModProfiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                var confirm = MessageBox.Show(
                    "Профиль «" + existing.Name + "» уже существует. Перезаписать его текущим набором активных модов?",
                    "Перезапись профиля модов", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
                _cfg.ModProfiles.Remove(existing);
            }

            string forkRoot = Path.GetDirectoryName(GetActiveModsDir()) ?? _rootDir;
            var enabled = ModProfileManager.CaptureCurrentEnabled(forkRoot);
            _cfg.ModProfiles.Insert(0, new ModProfile
            {
                Name = name,
                UpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                EnabledMods = enabled
            });
            _cfg.ActiveModProfile = name;
            SaveConfig();
            if (_modProfileNameBox != null) _modProfileNameBox.Text = "";
            RefreshModProfilesCombo();
            _modsMsg.Foreground = AccentGreen;
            _modsMsg.Text = "Профиль «" + name + "» сохранён (" + enabled.Count + " активных модов).";
        }

        private void SaveCurrentToSelectedModProfile()
        {
            if (_cfg.ModProfiles == null || _cfg.ModProfiles.Count == 0 || _modProfileBox == null || _modProfileBox.SelectedIndex < 0 || _modProfileBox.SelectedIndex >= _cfg.ModProfiles.Count)
            {
                _modsMsg.Foreground = AccentWarn;
                _modsMsg.Text = "Сначала создайте профиль модов.";
                return;
            }
            var prof = _cfg.ModProfiles[_modProfileBox.SelectedIndex];
            var confirm = MessageBox.Show(
                "Обновить профиль «" + prof.Name + "» текущим набором включённых модов?",
                "Сохранение профиля", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            string forkRoot = Path.GetDirectoryName(GetActiveModsDir()) ?? _rootDir;
            prof.EnabledMods = ModProfileManager.CaptureCurrentEnabled(forkRoot);
            prof.UpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            _cfg.ActiveModProfile = prof.Name;
            SaveConfig();
            RefreshModProfilesCombo();
            _modsMsg.Foreground = AccentGreen;
            _modsMsg.Text = "Профиль «" + prof.Name + "» обновлён (" + prof.EnabledMods.Count + " активных модов).";
        }

        private void ApplySelectedModProfile()
        {
            if (_cfg.ModProfiles == null || _cfg.ModProfiles.Count == 0 || _modProfileBox == null || _modProfileBox.SelectedIndex < 0 || _modProfileBox.SelectedIndex >= _cfg.ModProfiles.Count)
                return;
            var prof = _cfg.ModProfiles[_modProfileBox.SelectedIndex];
            string forkRoot = Path.GetDirectoryName(GetActiveModsDir()) ?? _rootDir;
            try
            {
                var res = ModProfileManager.ApplyProfile(forkRoot, prof);
                _cfg.ActiveModProfile = prof.Name;
                SaveConfig();
                RefreshInstalledMods();

                var parts = new List<string> { "Профиль «" + prof.Name + "» применён (вкл: " + res.EnabledCount + ", выкл: " + res.DisabledCount + ")." };
                if (res.MissingFiles.Count > 0)
                    parts.Add("Отсутствуют на диске: " + string.Join(", ", res.MissingFiles) + ".");
                if (res.SkippedConflicts.Count > 0)
                    parts.Add("Пропущены из-за дубликатов (не перезаписаны): " + string.Join(", ", res.SkippedConflicts) + ".");
                _modsMsg.Foreground = (res.MissingFiles.Count > 0 || res.SkippedConflicts.Count > 0) ? AccentWarn : AccentGreen;
                _modsMsg.Text = string.Join(" ", parts);
            }
            catch (Exception ex)
            {
                _modsMsg.Foreground = AccentCoral;
                _modsMsg.Text = "Ошибка переключения профиля: " + ex.Message;
            }
        }

        private void DeleteSelectedModProfile()
        {
            if (_cfg.ModProfiles == null || _cfg.ModProfiles.Count == 0 || _modProfileBox == null || _modProfileBox.SelectedIndex < 0 || _modProfileBox.SelectedIndex >= _cfg.ModProfiles.Count)
                return;
            var prof = _cfg.ModProfiles[_modProfileBox.SelectedIndex];
            var confirm = MessageBox.Show(
                "Удалить профиль «" + prof.Name + "»? Файлы модов на диске затронуты не будут.",
                "Удаление профиля модов", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _cfg.ModProfiles.RemoveAt(_modProfileBox.SelectedIndex);
            if (string.Equals(_cfg.ActiveModProfile, prof.Name, StringComparison.OrdinalIgnoreCase))
                _cfg.ActiveModProfile = "";
            SaveConfig();
            RefreshModProfilesCombo();
            _modsMsg.Foreground = AccentGreen;
            _modsMsg.Text = "Профиль «" + prof.Name + "» удалён.";
        }

        // ---- DIAGNOSTICS HANDLERS ----
        private void RunDiagnosticsAsync()
        {
            if (_diagBusy || _diagPanel == null) return;
            _diagBusy = true;
            if (_btnRunDiag != null) _btnRunDiag.IsEnabled = false;
            if (_diagSummary != null) { _diagSummary.Foreground = TextSub; _diagSummary.Text = L.T("diag_running"); }

            string targetHost = _joinIp != null ? (_joinIp.Text ?? "").Trim() : (_cfg.LastJoinHost ?? "");
            int targetPort = _cfg.LastJoinPort > 0 ? _cfg.LastJoinPort : 7777;
            if (_joinPort != null) int.TryParse((_joinPort.Text ?? "").Trim(), out targetPort);
            int hostPort = _cfg.HostPort > 0 ? _cfg.HostPort : 7777;
            if (_hostPort != null) int.TryParse((_hostPort.Text ?? "").Trim(), out hostPort);
            string forkDir = _setFork != null ? (_setFork.Text ?? "").Trim() : (_cfg.VodkaDir ?? "");
            string gameDir = _setGame != null ? (_setGame.Text ?? "").Trim() : (_cfg.GameDir ?? "");
            string repo = ResolveUpdateRepo();
            bool srvRunning = _serverProc != null && !_serverProc.HasExited;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string freshRadmin = DetectRadminIp();
                var results = LauncherDiagnostics.RunAll(
                    freshRadmin, targetHost, targetPort, hostPort,
                    forkDir, gameDir, _rootDir, repo, SocialService.AppVersion, srvRunning);

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _diagBusy = false;
                    if (_btnRunDiag != null) _btnRunDiag.IsEnabled = true;
                    _radminIp = freshRadmin;
                    UpdateSidebarVpnStatus();
                    RenderDiagnostics(results);
                }));
            });
        }

        private void RenderDiagnostics(List<DiagnosticItem> items)
        {
            if (_diagPanel == null) return;
            _diagPanel.Children.Clear();
            int okCnt = 0, warnCnt = 0, errCnt = 0, unkCnt = 0;

            foreach (var it in items)
            {
                Brush badgeFg;
                string badgeText;
                switch (it.Status)
                {
                    case DiagnosticStatus.Ok:
                        badgeFg = AccentGreen; badgeText = L.T("diag_st_ok"); okCnt++; break;
                    case DiagnosticStatus.Warning:
                        badgeFg = AccentWarn; badgeText = L.T("diag_st_warn"); warnCnt++; break;
                    case DiagnosticStatus.Error:
                        badgeFg = AccentCoral; badgeText = L.T("diag_st_err"); errCnt++; break;
                    default:
                        badgeFg = TextMuted; badgeText = L.T("diag_st_unk"); unkCnt++; break;
                }

                var box = new Border
                {
                    Background = BgInput,
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var sp = new StackPanel();
                var top = new DockPanel();
                var badge = new Border
                {
                    Background = BgCard,
                    BorderBrush = badgeFg,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 2, 8, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = badgeText, Foreground = badgeFg, FontSize = 11, FontWeight = FontWeights.SemiBold }
                };
                DockPanel.SetDock(badge, Dock.Right);
                top.Children.Add(badge);
                top.Children.Add(new TextBlock { Text = it.Name + " — " + it.Summary, Foreground = TextMain, FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                sp.Children.Add(top);

                if (!string.IsNullOrWhiteSpace(it.Reason))
                    sp.Children.Add(new TextBlock { Text = it.Reason, Foreground = TextSub, FontSize = 11, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(it.Hint))
                    sp.Children.Add(new TextBlock { Text = L.T("diag_hint_lbl") + it.Hint, Foreground = badgeFg, FontSize = 11, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });

                box.Child = sp;
                _diagPanel.Children.Add(box);
            }

            if (_diagSummary != null)
            {
                _diagSummary.Foreground = errCnt > 0 ? AccentCoral : (warnCnt > 0 ? AccentWarn : AccentGreen);
                _diagSummary.Text = "OK: " + okCnt + " • " + L.T("diag_st_warn") + ": " + warnCnt + " • " + L.T("diag_st_err") + ": " + errCnt + " • " + L.T("diag_st_unk") + ": " + unkCnt;
            }
        }

        // ---- UPDATE HISTORY & ROLLBACK HANDLERS ----
        private void RefreshBackupsList()
        {
            if (_backupBox == null) return;
            _loadedBackups = UpdateHistoryManager.LoadBackups(_dataDir);
            _backupBox.Items.Clear();
            if (_loadedBackups.Count == 0)
            {
                _backupBox.Items.Add(L.T("upd_bak_none"));
                _backupBox.SelectedIndex = 0;
                if (_btnRollbackVer != null) _btnRollbackVer.IsEnabled = false;
                return;
            }
            foreach (var b in _loadedBackups)
            {
                string dateLabel = b.SavedUtc ?? "";
                DateTime dt;
                if (DateTime.TryParse(b.SavedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out dt))
                    dateLabel = dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                long kb = Math.Max(1, b.SizeBytes / 1024);
                string curTag = string.Equals(b.Version, SocialService.AppVersion, StringComparison.OrdinalIgnoreCase) ? " [текущая]" : "";
                _backupBox.Items.Add("v" + b.Version + curTag + " • " + dateLabel + " (" + kb + " КБ)");
            }
            // Prefer selecting a previous (different) version if available
            int prevIdx = _loadedBackups.FindIndex(b => !string.Equals(b.Version, SocialService.AppVersion, StringComparison.OrdinalIgnoreCase));
            _backupBox.SelectedIndex = prevIdx >= 0 ? prevIdx : 0;
            if (_btnRollbackVer != null) _btnRollbackVer.IsEnabled = true;
        }

        private void RenderChangelogEntries(List<ReleaseNoteEntry> entries)
        {
            if (_changelogPanel == null) return;
            _changelogPanel.Children.Clear();
            var sorted = new List<ReleaseNoteEntry>(entries ?? new List<ReleaseNoteEntry>());
            sorted.Sort((a, b) =>
            {
                int cmp = SocialService.CompareVersions(b != null ? b.Version : "", a != null ? a.Version : "");
                if (cmp != 0) return cmp;
                return string.Compare(b != null ? b.Date : "", a != null ? a.Date : "", StringComparison.OrdinalIgnoreCase);
            });
            int limit = _changelogExpanded ? sorted.Count : Math.Min(4, sorted.Count);
            for (int ci = 0; ci < limit; ci++)
            {
                var e = sorted[ci];
                var box = new Border
                {
                    Background = BgInput,
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var sp = new StackPanel();
                string srcTag = e.Source == "github" ? "GitHub" : "Локально";
                sp.Children.Add(new TextBlock
                {
                    Text = "v" + e.Version + "  —  " + e.Summary + (string.IsNullOrWhiteSpace(e.Date) ? "" : (" (" + e.Date + ", " + srcTag + ")")),
                    Foreground = Primary,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                if (!string.IsNullOrWhiteSpace(e.Details))
                    sp.Children.Add(new TextBlock { Text = e.Details, Foreground = TextSub, FontSize = 11, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
                box.Child = sp;
                _changelogPanel.Children.Add(box);
            }
            if (!_changelogExpanded && sorted.Count > limit)
            {
                var btnMore = MakeButton("Показать всю историю (" + sorted.Count + ")", BgInput, 230, 30);
                btnMore.FontSize = 12;
                btnMore.HorizontalAlignment = HorizontalAlignment.Left;
                btnMore.Margin = new Thickness(0, 4, 0, 0);
                btnMore.Click += (s, ev) => { _changelogExpanded = true; RenderChangelogEntries(sorted); };
                _changelogPanel.Children.Add(btnMore);
            }
        }

        private void LoadGitHubReleaseNotesAsync()
        {
            if (_btnLoadGhNotes != null) _btnLoadGhNotes.IsEnabled = false;
            if (_updHistMsg != null) { _updHistMsg.Foreground = TextSub; _updHistMsg.Text = L.T("upd_checking"); }
            string repo = ResolveUpdateRepo();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok; string msg;
                var gh = UpdateHistoryManager.FetchGitHubReleaseNotes(repo, SocialService.AppVersion, out ok, out msg);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_btnLoadGhNotes != null) _btnLoadGhNotes.IsEnabled = true;
                    var combined = new List<ReleaseNoteEntry>();
                    combined.AddRange(UpdateHistoryManager.GetBuiltInChangelog());
                    if (ok && gh.Count > 0)
                    {
                        foreach (var g in gh)
                        {
                            // Replace matching local version with fresh GitHub release notes, or add if new
                            combined.RemoveAll(x => string.Equals(x.Version, g.Version, StringComparison.OrdinalIgnoreCase));
                            combined.Add(g);
                        }
                        RenderChangelogEntries(combined);
                        if (_updHistMsg != null) { _updHistMsg.Foreground = AccentGreen; _updHistMsg.Text = "Заметки GitHub загружены (" + gh.Count + ")."; }
                    }
                    else
                    {
                        if (_updHistMsg != null) { _updHistMsg.Foreground = TextMuted; _updHistMsg.Text = L.T("diag_ver_offline") + " — показаны локальные заметки."; }
                    }
                }));
            });
        }

        // ---- AUTH / FRIENDS LOGIC ----
        private void SetLoginHub(string value)
        {
            var next=(value??"").Trim();
            if(!string.Equals(next,_cfg.SocialHubHost,StringComparison.OrdinalIgnoreCase))
                _cfg.SavedPassword="";
            _cfg.SocialHubHost=next;
            if(_accHub!=null)_accHub.Text=next;
        }

        private void TryAutoLogin()
        {
            if (!string.IsNullOrWhiteSpace(_cfg.SavedUsername) && !string.IsNullOrWhiteSpace(_cfg.SavedPassword))
                DoLogin(_cfg.SavedUsername, _cfg.SavedPassword, _cfg.SocialHubHost, true);
            if (_me == null || !_me.Ok) SelectPage(5);
        }

        private void DoRegister(string username, string displayName, string password, string hubHost)
        {
            SetLoginHub(hubHost);
            if (_setHub != null) _setHub.Text = _cfg.SocialHubHost;
            var resp = string.IsNullOrWhiteSpace(hubHost)
                ? _social.RegisterLocal(username, displayName, password)
                : _social.CallRemote(hubHost, "/api/register", new Dictionary<string, object> {
                    { "username", username }, { "displayName", displayName }, { "password", password }
                });
            ApplyAuthResult(resp, password, "Аккаунт @" + username + " создан! Код восстановления: " + (resp.RecoveryCode ?? ""));
        }

        private void DoLogin(string username, string password, string hubHost, bool silent = false)
        {
            SetLoginHub(hubHost);
            if (_setHub != null) _setHub.Text = _cfg.SocialHubHost;
            bool owner=false;
            var resp = string.IsNullOrWhiteSpace(hubHost)
                ? _social.LoginLocal(username, password, out owner)
                : _social.CallRemote(hubHost, "/api/login", new Dictionary<string, object> {
                    { "username", username }, { "password", password }
                });
            ApplyAuthResult(resp, password, silent ? "" : "Вход выполнен: @" + username, owner);
        }

        private void ApplyAuthResult(SocialStateResponse resp, string password, string okMessage, bool owner=false)
        {
            if (resp != null && resp.Ok)
            {
                _session++;
                _me = resp;
                _ownerLogin=owner && string.IsNullOrWhiteSpace(_cfg.SocialHubHost);
                UpdateAdminControls();
                _currentPassword = password;
                _cfg.SavedUsername = resp.Username;
                _cfg.SavedPassword = password;
                SaveConfig();
                _accAuthPanel.Visibility = Visibility.Collapsed;
                _accProfilePanel.Visibility = Visibility.Visible;
                UpdateAccountLoggedInfoText();
                _sideUser.Text = string.IsNullOrWhiteSpace(resp.DisplayName) ? ("@" + resp.Username) : resp.DisplayName;
                _sideUserSub.Text = "@" + resp.Username + " • " + FriendsRoomService.DetectNetworkLabel(_radminIp);
                _sideDot.Background = AccentGreen;
                UpdateSideAvatar();
                _accMsg.Foreground = AccentGreen;
                _accMsg.Text = (_cfg != null && _cfg.StreamerMode) ? "Вход выполнен (Режим стримера)" : okMessage;
                RefreshMyProfileEditor(true);
                RenderFriends();
                RefreshSocialState(true);
                ApplyStreamerModeUi();
            }
            else
            {
                _accMsg.Foreground = AccentCoral;
                _accMsg.Text = resp != null ? (resp.Error ?? "Ошибка.") : "Ошибка связи.";
            }
        }

        private void DoLogout()
        {
            _session++;
            _ownerLogin=false;
            _me = null;
            UpdateAdminControls();
            _currentPassword = "";
            _cfg.SavedPassword = "";
            SaveConfig();
            _accAuthPanel.Visibility = Visibility.Visible;
            _accProfilePanel.Visibility = Visibility.Collapsed;
            _sideUser.Text = L.T("not_logged_in");
            _sideUserSub.Text = L.T("click_to_login");
            _sideDot.Background = TextMuted;
            UpdateSideAvatar();
            _accMsg.Text = "Вы вышли из аккаунта.";
            RenderFriends();
        }

        private void DoFriendAction(string action, string target)
        {
            if (_me == null || !_me.Ok)
            {
                _friendsMsg.Foreground = AccentCoral;
                _friendsMsg.Text = "Сначала войдите или зарегистрируйтесь во вкладке «Аккаунт».";
                return;
            }
            target = (target ?? "").Trim().TrimStart('@');
            if (string.IsNullOrWhiteSpace(target)) return;

            string myUser = _me.Username;
            string myPass = _currentPassword;
            string hubHost = _cfg.SocialHubHost;
            _friendsMsg.Foreground = TextSub;
            _friendsMsg.Text = action == "add" ? "Отправка заявки @" + target + "..." : "Обновление списка друзей...";

            int session=_session;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var resp = string.IsNullOrWhiteSpace(hubHost)
                    ? _social.FriendActionLocal(myUser, myPass, action, target)
                    : _social.CallRemote(hubHost, "/api/friend", new Dictionary<string, object> {
                        { "username", myUser }, { "password", myPass }, { "action", action }, { "target", target }
                    });
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if(session!=_session || _me==null || (resp!=null && resp.Ok && !string.Equals(resp.Username,_me.Username,StringComparison.OrdinalIgnoreCase)))return;
                    if (resp != null && resp.Ok)
                    {
                        _me = resp;
                        if (action == "add") _friendAddInput.Text = "";
                        _friendsMsg.Foreground = AccentGreen;
                        _friendsMsg.Text = action == "add"
                            ? "Заявка отправлена пользователю @" + target + " (если друг онлайн — появится в течение 5 сек)."
                            : "Список друзей обновлён.";
                        RenderFriends();
                    }
                    else
                    {
                        _friendsMsg.Foreground = AccentCoral;
                        _friendsMsg.Text = (resp != null ? resp.Error : null) ?? "Не удалось выполнить действие.";
                    }
                }));
            });
        }

        private void RefreshSocialState(bool silent)
        {
            if (_me == null || !_me.Ok) return;
            bool hosting = _serverProc != null && !_serverProc.HasExited;
            bool playing = _gameProc != null && !_gameProc.HasExited;
            string st = hosting ? "hosting" : (playing ? "ingame" : "online");
            string hAddr = hosting ? (_hostBind.Text.Trim() + ":" + _hostPort.Text.Trim()) : "";
            string hName = hosting ? _hostName.Text.Trim() : "";

            int session=_session;
            string user=_me.Username, credential=_currentPassword, hub=_cfg.SocialHubHost;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var resp = string.IsNullOrWhiteSpace(hub)
                    ? _social.HeartbeatLocal(user, credential, st, hAddr, hName)
                    : _social.CallRemote(hub, "/api/heartbeat", new Dictionary<string, object> {
                        { "username", user }, { "password", credential },
                        { "status", st }, { "hostAddress", hAddr }, { "hostServerName", hName }
                    });
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if(session!=_session || _me==null || (resp!=null && resp.Ok && !string.Equals(resp.Username,_me.Username,StringComparison.OrdinalIgnoreCase)))return;
                    if (resp != null && resp.Ok) { _me = resp; RenderFriends(); }
                    else if (!silent && resp != null) { _friendsMsg.Foreground = AccentCoral; _friendsMsg.Text = resp.Error ?? "Ошибка обновления."; }
                }));
            });
        }

        private void RenderFriends()
        {
            if (_radminPeersPanel != null) _radminPeersPanel.Children.Clear();
            _incomingPanel.Children.Clear();
            _friendsListPanel.Children.Clear();Channels();
            _outgoingPanel.Children.Clear();

            if (_me == null || !_me.Ok)
            {
                _friendsListPanel.Children.Add(new TextBlock { Text = L.T("fr_login_req"), Foreground = TextSub });
                return;
            }

            // Prefetch profile banners in background so opening any friend/peer profile shows their banner instantly
            if (_me.Friends != null)
                foreach (var fr in _me.Friends)
                    if (!string.IsNullOrWhiteSpace(fr.ProfileBanner)) DecodeAvatarBitmap(fr.ProfileBanner);
            if (_me.RadminPeers != null)
                foreach (var pr in _me.RadminPeers)
                    if (!string.IsNullOrWhiteSpace(pr.ProfileBanner)) DecodeAvatarBitmap(pr.ProfileBanner);

            // Discovered Radmin peers (auto-found via UDP 7779)
            if (_radminPeersPanel != null)
            {
                var peers = _me.RadminPeers ?? new List<DiscoveredPeer>();
                if (peers.Count == 0)
                {
                    _radminPeersPanel.Children.Add(new TextBlock { Text = L.T("fr_peers_empty"), Foreground = TextSub, TextWrapping = TextWrapping.Wrap });
                }
                else
                {
                    foreach (var p in peers)
                    {
                        var peer = p;
                        bool alreadyFriend = _me.Friends.Any(f => string.Equals(f.Username, peer.Username, StringComparison.OrdinalIgnoreCase));
                        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                        if (!alreadyFriend)
                        {
                            var btnAddPeer = MakeButton(L.T("fr_btn_add"), BgInput, 110, 30);
                            btnAddPeer.Click += (s, e) => DoFriendAction("add", peer.Username + "@" + peer.Ip);
                            DockPanel.SetDock(btnAddPeer, Dock.Right);
                            row.Children.Add(btnAddPeer);
                        }
                        if (_serverProc != null && !_serverProc.HasExited)
                        {
                            var btnInvPeer = MakeButton(L.T("fr_btn_invite"), Primary, 140, 30);
                            btnInvPeer.Margin = new Thickness(0, 0, 8, 0);
                            btnInvPeer.Click += (s, e) => SendGameInvite(peer.Username, peer.Ip);
                            DockPanel.SetDock(btnInvPeer, Dock.Right);
                            row.Children.Add(btnInvPeer);
                        }
                        var btnViewPeer = MakeButton(L.T("prof_view_btn"), BgInput, 88, 30);
                        btnViewPeer.Margin = new Thickness(0, 0, 8, 0);
                        btnViewPeer.Click += (s, e) => ShowUserProfileDialog(
                            peer.Username,
                            string.IsNullOrEmpty(peer.DisplayName) ? peer.Username : peer.DisplayName,
                            peer.ProfileBio,
                            "Radmin IP: " + peer.Ip,
                            AccentGreen,
                            peer.AvatarBase64,
                            peer.ProfileBanner,
                            peer.ProfileTheme);
                        DockPanel.SetDock(btnViewPeer, Dock.Right);
                        row.Children.Add(btnViewPeer);

                        var peerPing = new Border
                        {
                            Background = BgInput,
                            CornerRadius = new CornerRadius(5),
                            Padding = new Thickness(8, 3, 8, 3),
                            Margin = new Thickness(0, 0, 8, 0),
                            VerticalAlignment = VerticalAlignment.Center,
                            Child = new TextBlock { Text = PingLabel(peer.PingMs), Foreground = PingBrush(peer.PingMs), FontSize = 12, FontWeight = FontWeights.Normal }
                        };
                        DockPanel.SetDock(peerPing, Dock.Right);
                        row.Children.Add(peerPing);

                        var peerCard = BuildThemedPersonCard(
                            string.IsNullOrEmpty(peer.DisplayName) ? peer.Username : peer.DisplayName,
                            peer.Username,
                            peer.ProfileBio,
                            "Radmin IP: " + peer.Ip + (alreadyFriend ? L.T("fr_already") : ""),
                            AccentGreen,
                            peer.AvatarBase64,
                            peer.ProfileTheme,
                            row);
                        _radminPeersPanel.Children.Add(peerCard);
                    }
                }
            }

            // Update sidebar badge for incoming requests
            if (_friendsNavLabel != null)
                _friendsNavLabel.Text = _me.IncomingRequests.Count > 0
                    ? L.T("nav_friends") + " (" + _me.IncomingRequests.Count + ")"
                    : L.T("nav_friends");

            if (_me.IncomingRequests.Count == 0)
                _incomingPanel.Children.Add(new TextBlock { Text = L.T("fr_in_empty"), Foreground = TextSub });
            else
            {
                foreach (var req in _me.IncomingRequests)
                {
                    string target = req;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                    var btnAcc = MakeButton(L.T("fr_btn_accept"), AccentGreen, 96, 30);
                    btnAcc.Click += (s, e) => DoFriendAction("accept", target);
                    var btnDec = MakeButton(L.T("fr_btn_decline"), BgInput, 96, 30);
                    btnDec.Margin = new Thickness(8, 0, 0, 0);
                    btnDec.Click += (s, e) => DoFriendAction("decline", target);
                    DockPanel.SetDock(btnDec, Dock.Right);
                    DockPanel.SetDock(btnAcc, Dock.Right);
                    row.Children.Add(btnDec); row.Children.Add(btnAcc);
                    row.Children.Add(new TextBlock { Text = "@" + target + L.T("fr_wants"), Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });
                    _incomingPanel.Children.Add(row);
                }
            }

            if (_me.Friends.Count == 0)
                _friendsListPanel.Children.Add(new TextBlock { Text = L.T("fr_list_empty"), Foreground = TextSub });
            else
            {
                foreach (var f in _me.Friends)
                {
                    var friend = f;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
                    var btnRem = MakeButton(L.T("fr_btn_remove"), BgInput, 84, 30);
                    btnRem.Margin = new Thickness(8, 0, 0, 0);
                    btnRem.Click += (s, e) => DoFriendAction("remove", friend.Username);
                    DockPanel.SetDock(btnRem, Dock.Right);
                    row.Children.Add(btnRem);

                    if (friend.Status != "offline" && _serverProc != null && !_serverProc.HasExited)
                    {
                        var btnInv = MakeButton(L.T("fr_btn_invite"), Primary, 140, 30);
                        btnInv.Margin = new Thickness(8, 0, 0, 0);
                        btnInv.Click += (s, e) => SendGameInvite(friend.Username, friend.PeerIp);
                        DockPanel.SetDock(btnInv, Dock.Right);
                        row.Children.Add(btnInv);
                    }

                    if (!string.IsNullOrWhiteSpace(friend.PeerIp))
                    {
                        var btnVt = MakeButton("ViceTwice", BgInput, 92, 30);
                        btnVt.Margin = new Thickness(8, 0, 0, 0);
                        btnVt.ToolTip = "Прямое подключение к другу через ViceTwice (2P)";
                        btnVt.Click += (s, e) => DirectConnectViceTwice(friend.PeerIp, "7777", friend.Username);
                        DockPanel.SetDock(btnVt, Dock.Right);
                        row.Children.Add(btnVt);
                    }

                    if (friend.Status == "hosting" && !string.IsNullOrWhiteSpace(friend.HostAddress))
                    {
                        var btnJoin = MakeButton(L.T("fr_btn_join"), AccentGreen, 156, 30);
                        btnJoin.Click += (s, e) =>
                        {
                            var sp = friend.HostAddress.Split(':');
                            _joinIp.Text = sp[0];
                            _joinPort.Text = sp.Length > 1 ? sp[1] : "7777";
                            SelectPage(0);
                            LaunchGame(_joinIp.Text, _joinPort.Text, "");
                        };
                        DockPanel.SetDock(btnJoin, Dock.Right);
                        row.Children.Add(btnJoin);
                    }

                    var btnViewFriend = MakeButton(L.T("prof_view_btn"), BgInput, 88, 30);
                    btnViewFriend.Margin = new Thickness(0, 0, 8, 0);
                    string fStatusSnap = friend.Status == "hosting"
                        ? L.T("fr_st_hosting") + friend.HostServerName + " (" + friend.HostAddress + ")"
                        : (friend.Status == "ingame" ? L.T("fr_st_ingame") : (friend.Status == "online" ? L.T("fr_st_online") : L.T("fr_st_offline")));
                    Brush fBrushSnap = friend.Status == "offline" ? TextSub : AccentGreen;
                    btnViewFriend.Click += (s, e) => ShowUserProfileDialog(
                        friend.Username,
                        string.IsNullOrEmpty(friend.DisplayName) ? friend.Username : friend.DisplayName,
                        friend.ProfileBio,
                        fStatusSnap,
                        fBrushSnap,
                        friend.AvatarBase64,
                        friend.ProfileBanner,
                        friend.ProfileTheme);
                    DockPanel.SetDock(btnViewFriend, Dock.Right);
                    row.Children.Add(btnViewFriend);

                    if (friend.Status != "offline")
                    {
                        var fPing = new Border
                        {
                            Background = BgInput,
                            CornerRadius = new CornerRadius(5),
                            Padding = new Thickness(8, 3, 8, 3),
                            Margin = new Thickness(0, 0, 8, 0),
                            VerticalAlignment = VerticalAlignment.Center,
                            Child = new TextBlock { Text = PingLabel(friend.PingMs), Foreground = PingBrush(friend.PingMs), FontSize = 12, FontWeight = FontWeights.Normal }
                        };
                        DockPanel.SetDock(fPing, Dock.Right);
                        row.Children.Add(fPing);
                    }

                    string statusText = friend.Status == "hosting"
                        ? L.T("fr_st_hosting") + friend.HostServerName + " (" + friend.HostAddress + ")"
                        : (friend.Status == "ingame" ? L.T("fr_st_ingame") : (friend.Status == "online" ? L.T("fr_st_online") : L.T("fr_st_offline")));
                    var friendCard = BuildThemedPersonCard(
                        string.IsNullOrEmpty(friend.DisplayName) ? friend.Username : friend.DisplayName,
                        friend.Username,
                        friend.ProfileBio,
                        statusText,
                        friend.Status == "offline" ? TextSub : AccentGreen,
                        friend.AvatarBase64,
                        friend.ProfileTheme,
                        row);
                    _friendsListPanel.Children.Add(friendCard);
                    if(friend.Status=="hosting")_friendsListPanel.Children.Add(Badge(friend.HostAddress,true));
                }
            }

            if (_me.OutgoingRequests.Count == 0)
                _outgoingPanel.Children.Add(new TextBlock { Text = L.T("fr_out_empty"), Foreground = TextSub });
            else
            {
                foreach (var req in _me.OutgoingRequests)
                {
                    string target = req;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                    var btnCan = MakeButton(L.T("fr_btn_cancel"), BgInput, 96, 30);
                    btnCan.Click += (s, e) => DoFriendAction("decline", target);
                    DockPanel.SetDock(btnCan, Dock.Right);
                    row.Children.Add(btnCan);
                    row.Children.Add(new TextBlock { Text = L.T("fr_waiting") + target, Foreground = TextSub, VerticalAlignment = VerticalAlignment.Center });
                    _outgoingPanel.Children.Add(row);
                }
            }
            // Update top live invite banner if we have a pending game invite
            var invites = _me.PendingInvites ?? new List<GameInvite>();
            if (invites.Count > 0)
            {
                var inv = invites[0];
                _activeInvite = inv;
                string key = inv.FromUsername + "|" + inv.HostAddress + "|" + inv.SentUnix;
                bool isVtInv = !string.IsNullOrEmpty(inv.HostAddress) && inv.HostAddress.StartsWith("vicetwice:", StringComparison.OrdinalIgnoreCase);
                _inviteBannerText.Text = isVtInv
                    ? ("🎮 @" + inv.FromUsername + " приглашает в ViceTwice (2P) · " + inv.HostAddress.Substring(10))
                    : String.Format(L.T("feature211_95"),inv.FromUsername,inv.ServerName,inv.HostAddress);
                _inviteBanner.Visibility = Visibility.Visible;
                if (_lastChimedInviteKey != key)
                {
                    _lastChimedInviteKey = key;Balloon(_inviteBannerText.Text);
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                }
            }
            else
            {
                _activeInvite = null;
                if (_inviteBanner != null) _inviteBanner.Visibility = Visibility.Collapsed;
            }
            RefreshViceTwiceFriends();
        }

        private void SendGameInvite(string targetUsername, string peerIp)
        {
            if (_me == null || !_me.Ok) return;
            if (_serverProc == null || _serverProc.HasExited)
            {
                _friendsMsg.Foreground = AccentWarn;
                _friendsMsg.Text = "Сначала запустите сервер во вкладке «Хост (Radmin)».";
                return;
            }
            string fromUser = _me.Username;
            string fromDisp = _me.DisplayName;
            string hostAddr = _hostBind.Text.Trim() + ":" + _hostPort.Text.Trim();
            string srvName = _hostName.Text.Trim();
            string srvPass = _hostPass.Password ?? "";

            _friendsMsg.Foreground = AccentGreen;
            _friendsMsg.Text = "✉ Приглашение отправлено @" + targetUsername + " (" + hostAddr + ")!";
            ThreadPool.QueueUserWorkItem(_ => _social.SendInviteP2P(fromUser, fromDisp, targetUsername, peerIp, hostAddr, srvName, srvPass));
        }

        private void InviteAllOnlineFriends()
        {
            if (_me == null || !_me.Ok || _serverProc == null || _serverProc.HasExited) return;
            string fromUser = _me.Username;
            string fromDisp = _me.DisplayName;
            string hostAddr = _hostBind.Text.Trim() + ":" + _hostPort.Text.Trim();
            string srvName = _hostName.Text.Trim();
            string srvPass = _hostPass.Password ?? "";

            var targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in _me.Friends)
                if (f.Status != "offline") targets[f.Username] = f.PeerIp;
            foreach (var p in _me.RadminPeers)
                if (!targets.ContainsKey(p.Username)) targets[p.Username] = p.Ip;

            if (targets.Count == 0)
            {
                _hostStatus.Foreground = AccentWarn;
                _hostStatus.Text = "Нет онлайн-друзей или игроков в сети Radmin для приглашения.";
                return;
            }
            _hostStatus.Foreground = AccentGreen;
            _hostStatus.Text = "✉ Приглашения отправлены (" + targets.Count + " игрок(ов)): " + string.Join(", ", targets.Keys.Select(k => "@" + k));
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (var kv in targets)
                    _social.SendInviteP2P(fromUser, fromDisp, kv.Key, kv.Value, hostAddr, srvName, srvPass);
            });
        }

        private void AcceptActiveInvite()
        {
            var inv = _activeInvite;
            if (inv == null) return;
            _social.DismissInvite(inv.FromUsername);
            _activeInvite = null;
            _inviteBanner.Visibility = Visibility.Collapsed;

            string rawAddr = (inv.HostAddress ?? "").Trim();
            if (rawAddr.StartsWith("vicetwice:", StringComparison.OrdinalIgnoreCase))
            {
                var vtParts = rawAddr.Substring(10).Split(':');
                string vtIp = vtParts[0].Trim();
                string vtPort = vtParts.Length > 1 ? vtParts[1].Trim() : "7777";
                DirectConnectViceTwice(vtIp, vtPort, inv.FromUsername);
                return;
            }
            var sp = rawAddr.Split(':');
            string ip = sp[0].Trim();
            string port = sp.Length > 1 ? sp[1].Trim() : "7777";
            _joinIp.Text = ip;
            _joinPort.Text = port;
            _joinPass.Password = inv.Password ?? "";
            SelectPage(0);
            RefreshJoinPingAsync();
            LaunchGame(ip, port, inv.Password ?? "");
        }

        // ---- RADMIN HOST ENGINE (AUTO-CLEARS STALE revived-server PROCESSES, MAX 10 PLAYERS) ----
        private void StartServer()
        {
            string bindIp = _hostBind.Text.Trim();
            if (!IsAllowedRadminOrLanIp(bindIp))
            {
                _hostStatus.Foreground = AccentCoral;
                _hostStatus.Text = "Ошибка: разрешён только Radmin VPN (26.x.x.x), Tailscale (100.x.x.x) или LAN IP.";
                return;
            }
            int port;
            if (!int.TryParse(_hostPort.Text.Trim(), out port) || port < 1024 || port > 65535) port = 7777;
            int maxP = Math.Max(2, Math.Min(10, _cfg.HostMaxPlayers));

            string srvExe = Path.Combine(_rootDir, "server", "revived-server.exe");
            if (!File.Exists(srvExe))
            {
                _hostStatus.Foreground = AccentCoral;
                _hostStatus.Text = "Не найден " + srvExe;
                return;
            }

            _hostLog.Clear();

            // Automatically stop any stale/old revived-server process holding UDP port 7777 (fixes os error 10048!)
            try
            {
                foreach (var oldProc in Process.GetProcessesByName("revived-server"))
                {
                    try
                    {
                        AppendServerLog("[launcher] Остановлен старый процесс revived-server (PID " + oldProc.Id + ") для освобождения порта " + port + "...");
                        oldProc.Kill();
                        oldProc.WaitForExit(2000);
                    }
                    catch { }
                }
            }
            catch { }

            _cfg.HostName = _hostName.Text.Trim();
            _cfg.HostMotd = _hostMotd.Text.Trim();
            _cfg.HostPort = port;

            _cfg.HostAmbient = _hostAmbient.IsChecked == true;
            _cfg.HostVoice = _hostVoice.IsChecked == true;
            SaveConfig();

            string hostUser = _me != null && _me.Ok ? _me.Username : "host";
            string tomlPath = Path.Combine(_rootDir, "server", "revived-server.toml");
            var sb = new StringBuilder();
            sb.AppendLine("# Generated by VIsion Radmin Launcher (Private Radmin-only, max 10 players)");
            sb.AppendLine("host = \"" + EscapeToml(hostUser) + "\"");
            sb.AppendLine("port = " + port);
            sb.AppendLine("bind = \"" + EscapeToml(bindIp) + "\"");
            sb.AppendLine("password = \"" + EscapeToml(_hostPass.Password) + "\"");
            sb.AppendLine("max_players = " + maxP);
            sb.AppendLine("experimental_players = false");
            sb.AppendLine("motd = \"" + EscapeToml(_cfg.HostMotd) + "\"");
            sb.AppendLine("ambient = " + (_cfg.HostAmbient ? "true" : "false"));
            sb.AppendLine("name = \"" + EscapeToml(_cfg.HostName) + "\"");
            sb.AppendLine("lobby = \"local\"");
            sb.AppendLine("pvp = \"" + EscapeToml(_cfg.HostPvp) + "\"");
            sb.AppendLine("voice = " + (_cfg.HostVoice ? "true" : "false"));
            sb.AppendLine("list_key_file = \"\"");
            File.WriteAllText(tomlPath, sb.ToString(), new UTF8Encoding(false));

            var psi = new ProcessStartInfo
            {
                FileName = srvExe,
                Arguments = "--config \"" + tomlPath + "\"",
                WorkingDirectory = Path.Combine(_rootDir, "server"),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if(refreshGraphics!=null)refreshGraphics();ApplyVideo(psi);
            _serverProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _serverProc.OutputDataReceived += (s, ev) => AppendServerLog(ev.Data);
            _serverProc.ErrorDataReceived += (s, ev) => AppendServerLog(ev.Data);
            _serverProc.Exited += (s, ev) => Dispatcher.BeginInvoke(new Action(() =>
            {
                _btnHostToggle.Content = ActionCaption("⬡  ЗАПУСТИТЬ ХОСТ");
                _btnHostToggle.Background = Primary;
                _btnJoinOwn.IsEnabled = false;
                if (_btnInviteAll != null) _btnInviteAll.IsEnabled = false;
                _hostStatus.Foreground = AccentWarn;
                _hostStatus.Text = "Сервер остановлен (проверьте консоль ниже при ошибке).";
                RefreshSocialState(true);
            }));
            _serverProc.Start();
            _serverProc.BeginOutputReadLine();
            _serverProc.BeginErrorReadLine();

            _btnHostToggle.Content = ActionCaption("■  ОСТАНОВИТЬ ХОСТ");
            _btnHostToggle.Background = AccentCoral;
            _btnJoinOwn.IsEnabled = true;
            if (_btnInviteAll != null) _btnInviteAll.IsEnabled = true;
            _hostStatus.Foreground = AccentGreen;
            _hostStatus.Text = "Radmin-сервер запущен на " + bindIp + ":" + port + " (макс. " + maxP + " игроков, World Sync: " + (_cfg.HostAmbient ? "ВКЛ" : "ВЫКЛ") + ")";
            RefreshSocialState(true);
        }

        private void StopServer()
        {
            try
            {
                if (_serverProc != null && !_serverProc.HasExited)
                {
                    _serverProc.Kill();
                    _serverProc.WaitForExit(2000);
                }
            }
            catch { }
            _serverProc = null;
        }

        private void AppendServerLog(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _hostLog.AppendText(line + Environment.NewLine);
                _hostLog.ScrollToEnd();
            }));
        }

        private static string EscapeToml(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // ---- AUTO-UPDATER (AUTHORIZED HTTPS GITHUB RELEASES ONLY — TRANSACTIONAL) ----
        private void ShowUpdateAvailable(string ver, string url, string source, string sha256, string fallbackUrl = "", string fallbackSource = "")
        {
            if(_availUpdateVersion!=ver)Balloon(L.T("feature211_93")+ver);
            _availUpdateVersion = ver;
            _availUpdateUrl = url;
            _availUpdateSource = source;
            _availUpdateSha256 = sha256 ?? "";
            _availFallbackUrl = fallbackUrl ?? "";
            _availFallbackSource = fallbackSource ?? "";
            _updStatusText.Foreground = AccentGreen;
            _updStatusText.Text = L.T("upd_available") + " v" + ver;
            _btnUpdate.Content = ActionCaption(L.T("upd_btn_dl") + ver);
            _btnUpdate.Background = Primary;
            _btnUpdate.Foreground = BgSidebar;
            _btnUpdate.IsEnabled = true;
        }

        private string ResolveUpdateRepo()
        {
            string u = (_cfg.UpdateUrl ?? "").Trim();
            if (string.IsNullOrWhiteSpace(u) || u.IndexOf("ReVIved-Radmin", StringComparison.OrdinalIgnoreCase) >= 0)
                return DefaultUpdateRepo;
            return u;
        }

        private void CheckForUpdates(bool userInitiated)
        {
            if (_updateBusy) return;
            _updateBusy = true;
            if (userInitiated)
            {
                _updStatusText.Foreground = TextSub;
                _updStatusText.Text = L.T("upd_checking");
                _btnUpdate.IsEnabled = false;
            }
            string cfgUrl = ResolveUpdateRepo();

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string bestVer = "", bestUrl = "", bestSrc = "", bestSha = "";
                string fbUrl = "", fbSrc = "";
                try
                {
                    // Authorized HTTPS GitHub Releases ONLY (never accept arbitrary LAN/Radmin P2P EXEs!)
                    if (!string.IsNullOrWhiteSpace(cfgUrl))
                    {
                        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                        ServicePointManager.Expect100Continue = false;
                        bool isGithubShort = !cfgUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                                             !cfgUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                                             cfgUrl.Contains("/");
                        string slugClean = isGithubShort ? cfgUrl.Trim('/') : DefaultUpdateRepo;

                        Func<string, string> extractVerFast = text =>
                        {
                            if (string.IsNullOrWhiteSpace(text)) return "";
                            var m = System.Text.RegularExpressions.Regex.Match(text, @"v?(\d+\.\d+(?:\.\d+)?)");
                            return m.Success ? m.Groups[1].Value : "";
                        };

                        // 1) Rate-limit-free check via /releases/latest/download/update-manifest.json (bypasses api.github.com 60/hr 403 limit!)
                        if (isGithubShort)
                        {
                            try
                            {
                                string manUrl = "https://github.com/" + slugClean + "/releases/latest/download/update-manifest.json?t=" + DateTime.UtcNow.Ticks;
                                var mreq = (HttpWebRequest)WebRequest.Create(manUrl);
                                mreq.UserAgent = "VIsion/" + SocialService.AppVersion;
                                mreq.AllowAutoRedirect = true;
                                mreq.CachePolicy = new System.Net.Cache.HttpRequestCachePolicy(System.Net.Cache.HttpRequestCacheLevel.NoCacheNoStore);
                                mreq.Timeout = 10000;
                                mreq.ReadWriteTimeout = 10000;
                                using (var mresp = (HttpWebResponse)mreq.GetResponse())
                                using (var msr = new StreamReader(mresp.GetResponseStream(), Encoding.UTF8))
                                {
                                    string mjson = msr.ReadToEnd();
                                    var man = TransactionalUpdater.ParseManifestJson(mjson);
                                    string rVer = extractVerFast(man != null ? man.Version : "");
                                    string setupUrl = "https://github.com/" + slugClean + "/releases/latest/download/VIsion-Setup.exe";
                                    if (man != null && man.Files != null)
                                    {
                                        foreach (var mf in man.Files)
                                        {
                                            if (mf != null && string.Equals(mf.Path, "VIsion.exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(mf.Url))
                                            {
                                                int lastSlash = mf.Url.LastIndexOf('/');
                                                if (lastSlash > 0 && mf.Url.IndexOf("/releases/download/", StringComparison.OrdinalIgnoreCase) > 0)
                                                    setupUrl = mf.Url.Substring(0, lastSlash) + "/VIsion-Setup.exe";
                                                break;
                                            }
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(rVer) &&
                                        TransactionalUpdater.IsAuthorizedUpdateUrl(setupUrl, slugClean) &&
                                        SocialService.CompareVersions(rVer, SocialService.AppVersion) > 0)
                                    {
                                        bestVer = rVer; bestUrl = setupUrl; bestSrc = "GitHub (HTTPS)"; bestSha = "";
                                    }
                                }
                            }
                            catch { }

                            // 2) Secondary rate-limit-free fallback via /releases/latest redirect URL (/releases/tag/vX.Y.Z)
                            if (string.IsNullOrEmpty(bestVer))
                            {
                                try
                                {
                                    var lreq = (HttpWebRequest)WebRequest.Create("https://github.com/" + slugClean + "/releases/latest");
                                    lreq.UserAgent = "VIsion/" + SocialService.AppVersion;
                                    lreq.AllowAutoRedirect = true;
                                    lreq.Method = "HEAD";
                                    lreq.Timeout = 10000;
                                    using (var lresp = (HttpWebResponse)lreq.GetResponse())
                                    {
                                        string finalUri = lresp.ResponseUri != null ? lresp.ResponseUri.AbsoluteUri : "";
                                        int tagIdx = finalUri.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                                        if (tagIdx > 0)
                                        {
                                            string tagPart = finalUri.Substring(tagIdx + "/releases/tag/".Length).Trim('/');
                                            string rVer = extractVerFast(tagPart);
                                            string setupUrl = "https://github.com/" + slugClean + "/releases/download/" + tagPart + "/VIsion-Setup.exe";
                                            if (!string.IsNullOrEmpty(rVer) &&
                                                TransactionalUpdater.IsAuthorizedUpdateUrl(setupUrl, slugClean) &&
                                                SocialService.CompareVersions(rVer, SocialService.AppVersion) > 0)
                                            {
                                                bestVer = rVer; bestUrl = setupUrl; bestSrc = "GitHub (HTTPS)"; bestSha = "";
                                            }
                                        }
                                    }
                                }
                                catch { }
                            }
                        }

                        // 3) Tertiary fallback via GitHub API (or custom JSON endpoint) only if not already resolved
                        if (string.IsNullOrEmpty(bestVer))
                        {
                        string apiUrl = isGithubShort
                            ? "https://api.github.com/repos/" + cfgUrl.Trim('/') + "/releases"
                            : cfgUrl;

                        var req = (HttpWebRequest)WebRequest.Create(apiUrl);
                        req.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                        req.Timeout = 12000;
                        req.ReadWriteTimeout = 12000;
                        using (var resp = (HttpWebResponse)req.GetResponse())
                        using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        {
                            string rawJson = sr.ReadToEnd();
                            var parsed = _json.DeserializeObject(rawJson);
                            var releases = new List<Dictionary<string, object>>();
                            if (parsed is object[])
                            {
                                foreach (var item in (object[])parsed)
                                    if (item is Dictionary<string, object>) releases.Add((Dictionary<string, object>)item);
                            }
                            else if (parsed is Dictionary<string, object>)
                            {
                                releases.Add((Dictionary<string, object>)parsed);
                            }

                            Func<string, string> extractVer = text =>
                            {
                                if (string.IsNullOrWhiteSpace(text)) return "";
                                var m = System.Text.RegularExpressions.Regex.Match(text, @"v?(\d+\.\d+(?:\.\d+)?)");
                                return m.Success ? m.Groups[1].Value : "";
                            };

                            foreach (var d in releases)
                            {
                                string rVer = "";
                                string rUrl = "";
                                string rSha = "";
                                if (d.ContainsKey("tag_name") || d.ContainsKey("name"))
                                {
                                    string tagStr = d.ContainsKey("tag_name") && d["tag_name"] != null ? d["tag_name"].ToString() : "";
                                    string nameStr = d.ContainsKey("name") && d["name"] != null ? d["name"].ToString() : "";
                                    rVer = extractVer(tagStr);
                                    if (string.IsNullOrEmpty(rVer)) rVer = extractVer(nameStr);
                                    if (d.ContainsKey("assets") && d["assets"] is System.Collections.IEnumerable)
                                    {
                                        foreach (var a in (System.Collections.IEnumerable)d["assets"])
                                        {
                                            var ad = a as Dictionary<string, object>;
                                            if (ad == null) continue;
                                            string aname = ad.ContainsKey("name") && ad["name"] != null ? ad["name"].ToString() : "";
                                            string adl = ad.ContainsKey("browser_download_url") && ad["browser_download_url"] != null ? ad["browser_download_url"].ToString() : "";
                                            if (aname.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(adl))
                                            {
                                                if (string.IsNullOrEmpty(rUrl) || aname.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0)
                                                    rUrl = adl;
                                            }
                                        }
                                    }
                                }
                                else if (d.ContainsKey("version") && d["version"] != null && d.ContainsKey("url") && d["url"] != null)
                                {
                                    rVer = extractVer(d["version"].ToString());
                                    rUrl = d["url"].ToString();
                                    if (d.ContainsKey("sha256") && d["sha256"] != null) rSha = d["sha256"].ToString();
                                }

                                bool betterThanBest = string.IsNullOrEmpty(bestVer)
                                    || SocialService.CompareVersions(rVer, bestVer) > 0;
                                if (!string.IsNullOrEmpty(rVer) && !string.IsNullOrEmpty(rUrl) &&
                                    TransactionalUpdater.IsAuthorizedUpdateUrl(rUrl, isGithubShort ? cfgUrl : DefaultUpdateRepo) &&
                                    SocialService.CompareVersions(rVer, SocialService.AppVersion) > 0 &&
                                    betterThanBest)
                                {
                                    bestVer = rVer; bestUrl = rUrl; bestSrc = "GitHub (HTTPS)"; bestSha = rSha;
                                }
                            }
                        }
                        }
                    }
                }
                catch { }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _updateBusy = false;
                    _btnUpdate.IsEnabled = true;
                    if (!string.IsNullOrEmpty(bestVer) && !string.IsNullOrEmpty(bestUrl))
                    {
                        ShowUpdateAvailable(bestVer, bestUrl, bestSrc, bestSha, fbUrl, fbSrc);
                    }
                    else if (userInitiated)
                    {
                        _updStatusText.Foreground = AccentGreen;
                        _updStatusText.Text = L.T("upd_uptodate") + " (v" + SocialService.AppVersion + ")";
                    }
                }));
            });
        }

        private static string ComputeFileSha256(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return "";
            try
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var fs = File.OpenRead(filePath))
                {
                    byte[] h = sha.ComputeHash(fs);
                    var sb = new StringBuilder(h.Length * 2);
                    foreach (byte b in h) sb.Append(b.ToString("x2"));
                    return sb.ToString();
                }
            }
            catch { return ""; }
        }

        private void DownloadAndInstallUpdate()
        {
            if (_updateBusy || string.IsNullOrEmpty(_availUpdateUrl)) return;
            _updateBusy = true;
            string primaryUrl = _availUpdateUrl;
            string primarySrc = _availUpdateSource;
            string fallbackUrl = _availFallbackUrl;
            string fallbackSrc = _availFallbackSource;
            string targetVer = _availUpdateVersion;
            string expectedSha = _availUpdateSha256;
            string curExe = "";
            try { curExe = Process.GetCurrentProcess().MainModule.FileName; } catch { }
            if (string.IsNullOrEmpty(curExe)) { _updateBusy = false; return; }

            // Build ordered download sources (prefer HTTPS/GitHub; keep fallback if primary times out)
            var sources = new List<Tuple<string, string, string>>();
            string ghDirect = "https://github.com/" + DefaultUpdateRepo + "/releases/latest/download/VIsion-Setup.exe";
            sources.Add(Tuple.Create(primaryUrl, string.IsNullOrEmpty(primarySrc) ? "GitHub" : primarySrc, expectedSha));
            if (!string.IsNullOrEmpty(fallbackUrl) && !string.Equals(fallbackUrl, primaryUrl, StringComparison.OrdinalIgnoreCase))
                sources.Add(Tuple.Create(fallbackUrl, string.IsNullOrEmpty(fallbackSrc) ? "Резерв" : fallbackSrc, ""));
            if (!sources.Any(s => string.Equals(s.Item1, ghDirect, StringComparison.OrdinalIgnoreCase)))
                sources.Add(Tuple.Create(ghDirect, "GitHub", ""));

            _updateCts = new CancellationTokenSource();
            var cancelToken = _updateCts.Token;
            _btnUpdate.IsEnabled = false;
            _btnUpdate.Content = ActionCaption("Загрузка v" + targetVer + " (0%)...");
            if (_btnUpdateCancel != null) { _btnUpdateCancel.Visibility = Visibility.Visible; _btnUpdateCancel.IsEnabled = true; }
            _updStatusText.Foreground = AccentWarn;
            _updStatusText.Text = "Проверка манифеста v" + targetVer + " (HTTPS)...";

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                bool cancelled = false;
                string downloadedPath = "";
                bool isSetupPkg = false;

                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                ServicePointManager.Expect100Continue = false;

                // 1) Transactional delta update via verified update-manifest.json (stages ALL files, checks SHA-256, rolls back on error/cancel)
                bool deltaDone = false;
                int deltaUpdatedCount = 0;
                string installDirRoot = Path.GetDirectoryName(curExe).TrimEnd('\\');
                string finalTargetExe = Path.Combine(installDirRoot, "VIsion.exe");
                try
                {
                    string repoSlug = ResolveUpdateRepo();
                    string releaseBaseUrl = "https://github.com/" + repoSlug.Trim('/') + "/releases/latest/download";
                    if (!string.IsNullOrWhiteSpace(primaryUrl))
                    {
                        int dlIdx = primaryUrl.IndexOf("/releases/download/", StringComparison.OrdinalIgnoreCase);
                        int lastSlash = primaryUrl.LastIndexOf('/');
                        if (dlIdx > 0 && lastSlash > dlIdx + 18)
                            releaseBaseUrl = primaryUrl.Substring(0, lastSlash);
                    }
                    string manifestUrl = releaseBaseUrl + "/update-manifest.json?t=" + DateTime.UtcNow.Ticks;
                    if (!TransactionalUpdater.IsAuthorizedUpdateUrl(manifestUrl, repoSlug))
                        throw new InvalidOperationException("Недоверенный URL манифеста обновления.");

                    var mreq = (HttpWebRequest)WebRequest.Create(manifestUrl);
                    mreq.UserAgent = "VIsion/" + SocialService.AppVersion;
                    mreq.AllowAutoRedirect = true;
                    mreq.CachePolicy = new System.Net.Cache.HttpRequestCachePolicy(System.Net.Cache.HttpRequestCacheLevel.NoCacheNoStore);
                    mreq.Headers["Cache-Control"] = "no-cache";
                    mreq.Timeout = 12000;
                    mreq.ReadWriteTimeout = 12000;
                    string manifestJson = "";
                    using (var reg = cancelToken.Register(() => { try { mreq.Abort(); } catch { } }))
                    using (var mresp = (HttpWebResponse)mreq.GetResponse())
                    using (var msr = new StreamReader(mresp.GetResponseStream(), Encoding.UTF8))
                        manifestJson = msr.ReadToEnd();

                    var manifest = TransactionalUpdater.ParseManifestJson(manifestJson);
                    var txRes = TransactionalUpdater.ApplyManifestTransactionally(
                        installDirRoot, curExe, _dataDir, repoSlug, manifest, manifestJson, cancelToken,
                        prog =>
                        {
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                _updStatusText.Foreground = AccentWarn;
                                double dlMb = prog.BytesDownloaded / 1048576.0;
                                double totMb = prog.TotalBytes / 1048576.0;
                                string sizeStr = prog.TotalBytes > 0
                                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}/{1:0.0} МБ", dlMb, totMb)
                                    : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0} МБ", dlMb);
                                _btnUpdate.Content = ActionCaption(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "{0} {1}% ({2})", prog.Stage, prog.Percent, sizeStr));
                                _updStatusText.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "Обновление v{0} · {1} ({2}/{3} {4}) · {5}",
                                    targetVer, prog.Stage, prog.FileIndex, prog.TotalFiles, prog.CurrentFile, sizeStr);
                                if (_btnUpdateCancel != null) _btnUpdateCancel.IsEnabled = prog.CanCancel;
                            }));
                        });

                    if (txRes.Cancelled)
                    {
                        cancelled = true;
                        err = txRes.Error;
                    }
                    else if (txRes.Ok)
                    {
                        // If 0 files changed in manifest comparison while a newer version is reported,
                        // either VIsion.exe on disk is already the newer version (just restart!) or fallback to authorized HTTPS EXE download.
                        if (txRes.UpdatedFilesCount == 0 && SocialService.CompareVersions(targetVer, SocialService.AppVersion) > 0)
                        {
                            bool diskAlreadyNewer = false;
                            try
                            {
                                if (File.Exists(finalTargetExe))
                                {
                                    var fvi = FileVersionInfo.GetVersionInfo(finalTargetExe);
                                    if (!string.IsNullOrWhiteSpace(fvi.ProductVersion) &&
                                        SocialService.CompareVersions(fvi.ProductVersion, SocialService.AppVersion) > 0)
                                        diskAlreadyNewer = true;
                                }
                            }
                            catch { }

                            if (diskAlreadyNewer)
                            {
                                string stagedCopy = Path.Combine(installDirRoot, "VIsion.exe.new");
                                File.Copy(finalTargetExe, stagedCopy, true);
                                downloadedPath = stagedCopy;
                                isSetupPkg = false;
                                deltaDone = true;
                                deltaUpdatedCount = 1;
                            }
                            else
                            {
                                // Authorized HTTPS direct download fallback (VIsion.exe from GitHub Release)
                                string directExeUrl = releaseBaseUrl + "/VIsion.exe";
                                string dstNew = Path.Combine(installDirRoot, "VIsion.exe.new");
                                TransactionalUpdater.DownloadAuthorizedExecutable(directExeUrl, dstNew, repoSlug, cancelToken, (r, t) =>
                                {
                                    Dispatcher.BeginInvoke(new Action(() =>
                                    {
                                        int pct = t > 0 ? (int)Math.Min(99, (r * 100L) / t) : 50;
                                        string sz = t > 0
                                            ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}/{1:0.0} МБ", r / 1048576.0, t / 1048576.0)
                                            : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0} МБ", r / 1048576.0);
                                        _btnUpdate.Content = ActionCaption("Загрузка " + pct + "% (" + sz + ")");
                                        _updStatusText.Text = "Скачивание VIsion.exe v" + targetVer + " (" + sz + ")...";
                                    }));
                                });
                                downloadedPath = dstNew;
                                isSetupPkg = false;
                                deltaDone = true;
                                deltaUpdatedCount = 1;
                            }
                        }
                        else
                        {
                            deltaDone = true;
                            deltaUpdatedCount = txRes.UpdatedFilesCount;
                            downloadedPath = txRes.StagedMainExePath ?? "";
                            isSetupPkg = false;
                        }
                    }
                    else
                    {
                        err = txRes.Error;
                    }
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    err = "Обновление отменено пользователем.";
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    StructuredLogger.Error("Updater", "Transactional update failed", ex);
                }

                string newExe = downloadedPath;
                bool wasDeltaOnlyAssets = deltaDone && string.IsNullOrEmpty(newExe);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_btnUpdateCancel != null) _btnUpdateCancel.Visibility = Visibility.Collapsed;
                    try { if (_updateCts != null) { _updateCts.Dispose(); _updateCts = null; } } catch { }

                    if (cancelled)
                    {
                        _updateBusy = false;
                        _btnUpdate.IsEnabled = true;
                        _btnUpdate.Content = ActionCaption(L.T("upd_btn_dl") + targetVer);
                        _updStatusText.Foreground = AccentWarn;
                        _updStatusText.Text = "Обновление отменено. Текущая версия v" + SocialService.AppVersion + " сохранена.";
                        return;
                    }
                    if (wasDeltaOnlyAssets)
                    {
                        _updateBusy = false;
                        _availUpdateUrl = "";
                        _availUpdateVersion = "";
                        _btnUpdate.IsEnabled = true;
                        _btnUpdate.Content = ActionCaption(L.T("upd_check"));
                        _btnUpdate.Background = BgInput;
                        _btnUpdate.Foreground = TextMain;
                        _updStatusText.Foreground = AccentGreen;
                        _updStatusText.Text = deltaUpdatedCount > 0
                            ? ("Обновлено файлов: " + deltaUpdatedCount + " (v" + targetVer + ")")
                            : (L.T("upd_uptodate") + " (v" + SocialService.AppVersion + ")");
                        return;
                    }
                    if (err != null || string.IsNullOrEmpty(newExe))
                    {
                        _updateBusy = false;
                        _btnUpdate.IsEnabled = true;
                        _btnUpdate.Content = ActionCaption(L.T("upd_btn_dl") + targetVer);
                        _updStatusText.Foreground = AccentCoral;
                        _updStatusText.Text = "Ошибка обновления (выполнен откат): " + (err ?? "не удалось скачать обновление");
                        return;
                    }

                    _updStatusText.Foreground = AccentGreen;
                    _updStatusText.Text = "Установка v" + targetVer + " и перезапуск...";
                    try
                    {
                        // Always preserve a working backup of the current launcher before updating
                        UpdateHistoryManager.SaveVersionBackup(_dataDir, curExe, SocialService.AppVersion);
                        _social.StopHub();
                        if (isSetupPkg)
                        {
                            string installDir = Path.GetDirectoryName(curExe).TrimEnd('\\');
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = newExe,
                                Arguments = "/silent /dir=\"" + installDir + "\"",
                                UseShellExecute = false
                            });
                        }
                        else
                        {
                            // Guard against infinite update loop: refuse to swap if downloaded EXE is not newer than current version
                            try
                            {
                                var newFvi = FileVersionInfo.GetVersionInfo(newExe);
                                string newVerStr = !string.IsNullOrWhiteSpace(newFvi.ProductVersion) ? newFvi.ProductVersion : newFvi.FileVersion;
                                if (!string.IsNullOrWhiteSpace(newVerStr) &&
                                    SocialService.CompareVersions(newVerStr, SocialService.AppVersion) <= 0)
                                {
                                    throw new InvalidOperationException("Скачанный файл имеет ту же версию (v" + newVerStr + "), что и текущая — цикл обновления остановлен.");
                                }
                            }
                            catch (InvalidOperationException) { throw; }
                            catch { }

                            string batPath = Path.Combine(_dataDir, "apply-update.cmd");
                            string targetExe = finalTargetExe;
                            string cleanOld = !string.Equals(curExe, targetExe, StringComparison.OrdinalIgnoreCase)
                                ? ("del /f /q \"" + curExe + "\" >nul 2>&1\r\n")
                                : "";
                            string bat = "@echo off\r\n" +
                                         "setlocal\r\n" +
                                         "set \"NEW=" + newExe + "\"\r\n" +
                                         "set \"DST=" + targetExe + "\"\r\n" +
                                         "for /L %%i in (1,1,30) do (\r\n" +
                                         "  ping 127.0.0.1 -n 2 >nul\r\n" +
                                         "  move /y \"%NEW%\" \"%DST%\" >nul 2>&1\r\n" +
                                         "  if not exist \"%NEW%\" goto swapped\r\n" +
                                         "  copy /y \"%NEW%\" \"%DST%\" >nul 2>&1 && del /f /q \"%NEW%\" >nul 2>&1 && goto swapped\r\n" +
                                         ")\r\n" +
                                         ":swapped\r\n" +
                                         cleanOld +
                                         "ping 127.0.0.1 -n 2 >nul\r\n" +
                                         "start \"\" \"" + targetExe + "\"\r\n" +
                                         "del \"%~f0\" >nul 2>&1\r\n";
                            File.WriteAllText(batPath, bat, Encoding.Default);
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = "cmd.exe",
                                Arguments = "/c \"" + batPath + "\"",
                                UseShellExecute = false,
                                CreateNoWindow = true
                            });
                        }
                        exiting=true; Application.Current.Shutdown();
                    }
                    catch (Exception ex2)
                    {
                        _updateBusy = false;
                        _btnUpdate.IsEnabled = true;
                        _updStatusText.Foreground = AccentCoral;
                        _updStatusText.Text = "Не удалось перезапустить: " + ex2.Message;
                    }
                }));
            });
        }
        private void ApplyGamePriority(Process proc)
        {
            if (proc == null || proc.HasExited) return;
            try { proc.PriorityClass = _cfg.EnableGameBoost?ProcessPriorityClass.High:ProcessPriorityClass.AboveNormal; } catch { }
            try
            {
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = 1,
                    ControlMask = 1, // PROCESS_POWER_THROTTLING_EXECUTION_SPEED
                    StateMask = 0    // 0 = disable throttling
                };
                SetProcessInformation(proc.Handle, 4 /* ProcessPowerThrottling */, ref state,
                    System.Runtime.InteropServices.Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)));
            }
            catch { }
        }

        private string VodkaData()
        {
            string fallback = String.IsNullOrWhiteSpace(_cfg.AppDataDir)?Local(@"app.skuza.vodka\data"):Path.Combine(_cfg.AppDataDir, "data");
            try
            {
                string vodkaCfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
                if (File.Exists(vodkaCfgPath))
                {
                    var vdoc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vodkaCfgPath, Encoding.UTF8));
                    if (vdoc != null && vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                    {
                        var vp = (Dictionary<string, object>)vdoc["paths"];
                        if (vp.ContainsKey("dataDir") && vp["dataDir"] != null)
                        {
                            string d = vp["dataDir"].ToString().Trim();
                            if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
                        }
                    }
                }
            }
            catch { }
            return fallback;
        }

        private static void CopyDirIfMissing(string srcDir, string dstDir)
        {
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);
            foreach (string file in Directory.GetFiles(srcDir))
            {
                string target = Path.Combine(dstDir, Path.GetFileName(file));
                if (!File.Exists(target)) File.Copy(file, target, false);
            }
            foreach (string sub in Directory.GetDirectories(srcDir))
                CopyDirIfMissing(sub, Path.Combine(dstDir, Path.GetFileName(sub)));
        }

        private void EnsureForkRuntimes(string forkDir)
        {
            if (string.IsNullOrWhiteSpace(forkDir) || !Directory.Exists(forkDir)) return;
            try
            {
                bool needD3d12 = !File.Exists(Path.Combine(forkDir, "D3D12", "D3D12Core.dll"));
                bool needSdl = !File.Exists(Path.Combine(forkDir, "SDL3.dll"));
                bool needDlss = !Directory.Exists(Path.Combine(forkDir, "dlss"));
                bool needSl = !Directory.Exists(Path.Combine(forkDir, "streamline"));
                if (!needD3d12 && !needSdl && !needDlss && !needSl) return;

                var candidates = new List<string>();
                try
                {
                    string vcfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
                    if (File.Exists(vcfg))
                    {
                        var vdoc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vcfg, Encoding.UTF8));
                        if (vdoc != null && vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                        {
                            var vp = (Dictionary<string, object>)vdoc["paths"];
                            if (vp.ContainsKey("larpExe") && vp["larpExe"] != null)
                            {
                                string d = Path.GetDirectoryName(vp["larpExe"].ToString().Trim());
                                if (!string.IsNullOrEmpty(d)) candidates.Add(d);
                            }
                        }
                    }
                }
                catch { }
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                candidates.Add(Path.Combine(local, "VODKA"));
                candidates.Add(Path.Combine(local, "VODKA-Continued"));
                candidates.Add(Path.Combine(desktop, "vodka-continued-win64"));

                foreach (string src in candidates)
                {
                    if (string.IsNullOrWhiteSpace(src) || !Directory.Exists(src)) continue;
                    if (string.Equals(Path.GetFullPath(src).TrimEnd('\\'), Path.GetFullPath(forkDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                    if (needD3d12 && File.Exists(Path.Combine(src, "D3D12", "D3D12Core.dll")))
                    {
                        CopyDirIfMissing(Path.Combine(src, "D3D12"), Path.Combine(forkDir, "D3D12"));
                        needD3d12 = false;
                    }
                    if (needSdl && File.Exists(Path.Combine(src, "SDL3.dll")))
                    {
                        File.Copy(Path.Combine(src, "SDL3.dll"), Path.Combine(forkDir, "SDL3.dll"), false);
                        needSdl = false;
                    }
                    if (needDlss && Directory.Exists(Path.Combine(src, "dlss")))
                    {
                        CopyDirIfMissing(Path.Combine(src, "dlss"), Path.Combine(forkDir, "dlss"));
                        needDlss = false;
                    }
                    if (needSl && Directory.Exists(Path.Combine(src, "streamline")))
                    {
                        CopyDirIfMissing(Path.Combine(src, "streamline"), Path.Combine(forkDir, "streamline"));
                        needSl = false;
                    }
                    if (!needD3d12 && !needSdl && !needDlss && !needSl) break;
                }
            }
            catch { }
        }

        // ---- LAUNCH GAME (VODKA + REVIVED) ----
        private void LaunchGame(string ip,string portStr,string password){
            if(_me==null||!_me.Ok||!IsAllowedRadminOrLanIp(ip)){LaunchReady(ip,portStr,password);return;}
            if(String.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir)))AutoDetectPaths(false);
            PrepareLaunch(ip,()=>LaunchReady(ip,portStr,password));
        }
        private void LaunchReady(string ip, string portStr, string password)
        {
            if (_me == null || !_me.Ok)
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "Сначала войдите или создайте аккаунт во вкладке «Аккаунт».";
                SelectPage(5);
                return;
            }
            if (!IsAllowedRadminOrLanIp(ip))
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "Укажите корректный Radmin VPN IP (26.x.x.x), Tailscale IP (100.x.x.x) или LAN IP.";
                return;
            }
            int port;
            if (!int.TryParse(portStr, out port) || port < 1 || port > 65535) port = 7777;

            if (string.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir)) ||
                string.IsNullOrWhiteSpace(_cfg.GameDir) || !File.Exists(Path.Combine(_cfg.GameDir, "game_scarlett_master.exe")))
            {
                AutoDetectPaths(false);
                if (_setFork != null) _setFork.Text = _cfg.VodkaDir;
                if (_setGame != null) _setGame.Text = _cfg.GameDir;
            }

            string forkExe = FindForkExe(_cfg.VodkaDir);
            string forkDir = !string.IsNullOrEmpty(forkExe) ? Path.GetDirectoryName(forkExe) : "";
            string gameExe = Path.Combine(_cfg.GameDir ?? "", "game_scarlett_master.exe");
            if (string.IsNullOrEmpty(forkExe) || !File.Exists(forkExe))
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "Форк (vodka.exe) не найден. Выберите папку форка во вкладке «Настройки».";
                SelectPage(6);
                return;
            }
            if (!File.Exists(gameExe))
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "GTA VI (game_scarlett_master.exe) не найдена. Укажите путь во вкладке «Настройки».";
                SelectPage(6);
                return;
            }

            string conflictCore = CheckConflictingCoreRunning(forkExe);
            if (!string.IsNullOrEmpty(conflictCore))
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "Конфликт ядер: сначала закройте уже запущенный " + conflictCore + ", затем запускайте " + Path.GetFileName(forkExe) + ".";
                return;
            }
            EnsureForkRuntimes(forkDir);
            string modSrc = Path.Combine(_rootDir, "mods", "revived-0.1.173-lan.dll");
            string modsDir = GetActiveModsDir();
            Directory.CreateDirectory(modsDir);
            string modDst = Path.Combine(modsDir, "revived-0.1.173-lan.dll");
            if (File.Exists(modSrc) && (!File.Exists(modDst) || new FileInfo(modSrc).Length != new FileInfo(modDst).Length))
                File.Copy(modSrc, modDst, true);

            _cfg.LastJoinHost = ip;
            _cfg.LastJoinPort = port;
            _cfg.ConsoleProfile = _joinConsole.SelectedIndex == 2 ? "ps5-pro" : (_joinConsole.SelectedIndex == 1 ? "series-x" : "series-s");
            _cfg.Ultrawide = _joinUltrawide.IsChecked == true;
            _cfg.ShowPingHud = _joinPingHud == null || _joinPingHud.IsChecked == true;
            _cfg.WorldSync = _joinAmbient.IsChecked == true;
            _cfg.EnableMfgUnlocker = _joinMfgUnlocker != null && _joinMfgUnlocker.IsChecked == true;
            int fps;
            if (int.TryParse((_joinFps.SelectedItem ?? "60").ToString(), out fps)) _cfg.FrameRate = fps;
            string addrKey = ServerBookHelper.NormalizeAddress(ip, port);
            ServerBookHelper.RecordConnection(_cfg, ip, port, "", _lastJoinPingMs);
            SaveConfig();
            RefreshRecentList();

            string sessionDir = Path.Combine(_dataDir, "sessions", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(sessionDir);

            // Launch vodka.exe DIRECTLY, automatically reading and applying all user settings from VODKA's launcher-config.json!
            bool isVodka = IsVodkaExe(forkExe);
            string effectiveConsole = _cfg.ConsoleProfile;
            bool skipIntro = true;

            var psi = new ProcessStartInfo
            {
                FileName = forkExe,
                WorkingDirectory = forkDir,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // Isolated per-core runtime environment (prevents vodka.exe vs vodka-continued.exe cache/shader/mod conflicts)
            ApplyIsolatedCoreEnv(psi, forkExe);
            psi.EnvironmentVariables["LARP_PROMPTS"] = "auto";
            psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = "1";

            // Apply launch settings from app.skuza.vodka/launcher-config.json ONLY if it belongs to the SAME core (never cross-contaminate VODKA and VODKA Continued!)
            bool appliedVodkaCfg = false;
            if (isVodka)
            {
                string vodkaCfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
                try
                {
                    if (File.Exists(vodkaCfgPath))
                    {
                        var vdoc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vodkaCfgPath, Encoding.UTF8));
                        if (vdoc != null && IsVodkaConfigMatchingCore(vdoc, forkExe))
                        {
                            appliedVodkaCfg = true;
                            if (vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                            {
                                var vp = (Dictionary<string, object>)vdoc["paths"];
                                Func<string, string> gp = k => vp.ContainsKey(k) && vp[k] != null ? vp[k].ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(gp("dataDir"))) psi.EnvironmentVariables["LARP_DATA_DIR"] = gp("dataDir");
                                // Keep LARP_CACHE_DIR, LARP_SHADER_REPLACE, and LARP_MODS_DIR strictly isolated to the selected core!
                                if (!string.IsNullOrEmpty(gp("bindings")) && !File.Exists(Path.Combine(forkDir, "bindings.ini")))
                                    psi.EnvironmentVariables["LARP_BINDINGS"] = gp("bindings");
                            }
                            if (vdoc.ContainsKey("launch") && vdoc["launch"] is Dictionary<string, object>)
                            {
                                var vl = (Dictionary<string, object>)vdoc["launch"];
                                Func<string, string> gls = k => vl.ContainsKey(k) && vl[k] != null ? vl[k].ToString().Trim() : "";
                                Func<string, bool> glb = k => vl.ContainsKey(k) && vl[k] is bool && (bool)vl[k];

                                // Keep user's selected console from Play tab (_cfg.ConsoleProfile) instead of overwriting it back to series-x
                                if (vl.ContainsKey("skipIntro") && vl["skipIntro"] is bool) skipIntro = (bool)vl["skipIntro"];
                                string vRes = gls("resolution");
                                if (!string.IsNullOrEmpty(vRes) && !string.Equals(vRes, "default", StringComparison.OrdinalIgnoreCase))
                                    psi.EnvironmentVariables["LARP_RESOLUTION"] = vRes;
                                if (vl.ContainsKey("ultrawide") && vl["ultrawide"] is bool)
                                    psi.EnvironmentVariables["LARP_ULTRAWIDE"] = (bool)vl["ultrawide"] ? "1" : "0";
                                string vRt = gls("rt");
                                if (!string.IsNullOrEmpty(vRt)) psi.EnvironmentVariables["LARP_RT"] = vRt;
                                string vDlss = gls("dlssPreset");
                                if (!string.IsNullOrEmpty(vDlss) && !string.Equals(vDlss, "default", StringComparison.OrdinalIgnoreCase))
                                    psi.EnvironmentVariables["LARP_DLSS_PRESET"] = vDlss;
                                string vDlssInt8 = gls("dlssInt8");
                                if (!string.IsNullOrEmpty(vDlssInt8) && !string.Equals(vDlssInt8, "off", StringComparison.OrdinalIgnoreCase))
                                    psi.EnvironmentVariables["LARP_DLSS_INT8"] = string.Equals(vDlssInt8, "on", StringComparison.OrdinalIgnoreCase) ? "1" : vDlssInt8;
                                string vSub = gls("subrenderWorkers");
                                if (!string.IsNullOrEmpty(vSub)) psi.EnvironmentVariables["LARP_SUBRENDER_WORKERS"] = vSub;
                                if (glb("lazyPipelines")) psi.EnvironmentVariables["LARP_LAZY_PIPELINES"] = "1";
                                if (glb("perfOverlay")) psi.EnvironmentVariables["LARP_PERF_OVERLAY"] = "1";
                                if (glb("hidePipelineBanner")) psi.EnvironmentVariables["LARP_HIDE_PIPELINE_BANNER"] = "1";
                                string vLang = gls("gameLanguage");
                                if (!string.IsNullOrEmpty(vLang) && !string.Equals(vLang, "auto", StringComparison.OrdinalIgnoreCase))
                                    psi.EnvironmentVariables["LARP_GAME_LANGUAGE"] = vLang;
                                if (vl.ContainsKey("allowTearing") && vl["allowTearing"] is bool && !(bool)vl["allowTearing"])
                                    psi.EnvironmentVariables["LARP_NO_TEARING"] = "1";
                                if (vl.ContainsKey("vsync") && vl["vsync"] is bool)
                                    psi.EnvironmentVariables["LARP_VSYNC"] = (bool)vl["vsync"] ? "1" : "0";
                                if (vl.ContainsKey("asyncCompute") && vl["asyncCompute"] is bool)
                                    psi.EnvironmentVariables["LARP_ASYNC_COMPUTE"] = (bool)vl["asyncCompute"] ? "1" : "0";
                                if (glb("weatherFix")) psi.EnvironmentVariables["LARP_WEATHER_FIX"] = "1";
                                if (glb("rainFix")) psi.EnvironmentVariables["LARP_RAIN_FIX"] = "1";
                                if (glb("gpuCrashDiagnostics")) psi.EnvironmentVariables["LARP_D3D12_DRED"] = "hw";
                                if (vl.ContainsKey("dsTriggers") && vl["dsTriggers"] is bool)
                                    psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = (bool)vl["dsTriggers"] ? "1" : "0";
                                string vDsStr = gls("dsTriggerStrength");
                                if (!string.IsNullOrEmpty(vDsStr)) psi.EnvironmentVariables["LARP_DS_TRIGGER_STRENGTH"] = vDsStr;
                                string vDsLb = gls("dsLightbar");
                                if (!string.IsNullOrEmpty(vDsLb)) psi.EnvironmentVariables["LARP_DS_LIGHTBAR"] = vDsLb;
                                if (vl.ContainsKey("dsHaptics") && vl["dsHaptics"] is bool)
                                    psi.EnvironmentVariables["LARP_DS_HAPTICS"] = (bool)vl["dsHaptics"] ? "1" : "0";

                                // RTX MFG Frame Generation Unlocker
                                if (glb("useMfgUnlocker"))
                                {
                                    string mfgPath = gls("mfgUnlocker");
                                    if (string.IsNullOrEmpty(mfgPath)) mfgPath = Path.Combine(forkDir, "mfg", "MFGUnlocker.dll");
                                    if (File.Exists(mfgPath)) psi.EnvironmentVariables["LARP_MFG_UNLOCKER"] = mfgPath;
                                }
                            }
                            string overlayThemeEnv = BuildVodkaOverlayThemeEnv();
                            if (!string.IsNullOrEmpty(overlayThemeEnv))
                                psi.EnvironmentVariables["LARP_OVERLAY_THEME"] = overlayThemeEnv;
                        }
                    }
                }
                catch { }
            }

            // Dedicated MFG Unlocker toggle (overrides launcher-config.json so user controls it directly)
            if (_cfg.EnableMfgUnlocker)
            {
                string[] mfgCandidates = {
                    Path.Combine(forkDir, "mfg", "MFGUnlocker.dll"),
                    Path.Combine(_rootDir, "assets", "mfg", "MFGUnlocker.dll"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VODKA", "mfg", "MFGUnlocker.dll")
                };
                foreach (string mp in mfgCandidates)
                {
                    if (File.Exists(mp)) { psi.EnvironmentVariables["LARP_MFG_UNLOCKER"] = mp; break; }
                }
            }
            else
            {
                if (psi.EnvironmentVariables.ContainsKey("LARP_MFG_UNLOCKER"))
                    psi.EnvironmentVariables.Remove("LARP_MFG_UNLOCKER");
            }

            ApplyVideo(psi);
            // Only apply ReVIved's fallback FPS/Ultrawide if the fork has NO own settings.ini / launcher-config.json
            string activeDataDir = psi.EnvironmentVariables["LARP_DATA_DIR"] ?? "";
            bool hasForkSettingsIni = !string.IsNullOrEmpty(activeDataDir) && File.Exists(Path.Combine(activeDataDir, "7952987A", "settings.ini"));
            if (!appliedVodkaCfg && !hasForkSettingsIni)
            {
                psi.EnvironmentVariables["LARP_FRAME_RATE"] = _cfg.FrameRate.ToString();
                psi.EnvironmentVariables["LARP_ULTRAWIDE"] = _cfg.Ultrawide ? "1" : "0";
            }
            string origin211; var video211 = ReadVideo(out origin211);
            if (!appliedVodkaCfg && video211.ContainsKey("skip_intro")) skipIntro = On(video211["skip_intro"]);
            if (!appliedVodkaCfg && video211.ContainsKey("console") && !string.IsNullOrWhiteSpace(video211["console"]))
                effectiveConsole = video211["console"].Trim();
            bool isPs5Pro = string.Equals(effectiveConsole, "ps5-pro", StringComparison.OrdinalIgnoreCase);
            string cliConsole = isPs5Pro ? "series-x" : effectiveConsole;
            if (isPs5Pro)
            {
                psi.EnvironmentVariables["LARP_FULL_REFLECTIONS"] = "1";
                psi.EnvironmentVariables["LARP_SHADOW_SMOOTHING"] = "1";
            }
            psi.Arguments = "run \"" + gameExe + "\" --execute --console " + cliConsole + (skipIntro ? " -- -skipToIIS" : "");

            psi.EnvironmentVariables["REVIVED_ENABLED"] = "1";
            psi.EnvironmentVariables["REVIVED_PUPPETS"] = "1";
            psi.EnvironmentVariables["REVIVED_DEDICATED"] = "1";
            psi.EnvironmentVariables["REVIVED_OVERLAY"] = "0";
            psi.EnvironmentVariables["REVIVED_GAME_THREAD"] = "0";
            psi.EnvironmentVariables["REVIVED_SERVER"] = addrKey;
            psi.EnvironmentVariables["REVIVED_NAME"] = _me.Username;
            psi.EnvironmentVariables["REVIVED_PASSWORD"] = password ?? "";
            psi.EnvironmentVariables["REVIVED_AMBIENT"] = _cfg.WorldSync ? "1" : "0";
            psi.EnvironmentVariables["REVIVED_AMBIENT_PEDS"] = _cfg.WorldSync ? "1" : "0";
            psi.EnvironmentVariables["REVIVED_CAR_GUARD"] = "1";
            psi.EnvironmentVariables["REVIVED_NO_SHUFFLE"] = "1";
            string presets = Path.Combine(_rootDir, "presets", "locations.tsv");
            if (File.Exists(presets)) psi.EnvironmentVariables["REVIVED_PRESETS"] = presets;
            psi.EnvironmentVariables["REVIVED_LOG"] = Path.Combine(sessionDir, "client.log");
            string statusJsonPath = Path.Combine(sessionDir, "status.json");
            psi.EnvironmentVariables["REVIVED_CLIENT_STATUS"] = statusJsonPath;

            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                string lastRunLog = Path.Combine(forkDir, "last-run.log");
                StreamWriter logWriter = null;
                object logLock = new object();
                try { logWriter = new StreamWriter(lastRunLog, false, Encoding.UTF8) { AutoFlush = true }; } catch { }
                _gameProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _gameProc.OutputDataReceived += (s, ev) => { if (ev.Data != null && logWriter != null) { lock (logLock) { try { logWriter.WriteLine(ev.Data); } catch { } } } };
                _gameProc.ErrorDataReceived += (s, ev) => { if (ev.Data != null && logWriter != null) { lock (logLock) { try { logWriter.WriteLine(ev.Data); } catch { } } } };
                _gameProc.Exited += (s, ev) => { lock (logLock) { try { if (logWriter != null) { logWriter.Flush(); logWriter.Dispose(); logWriter = null; } } catch { } } };
                _gameProc.Start();
                _gameProc.BeginOutputReadLine();
                _gameProc.BeginErrorReadLine();
                WatchGame(_gameProc);
                try { if (_pingOverlay != null) _pingOverlay.Close(); } catch { }
                if (_cfg.ShowPingHud)
                {
                    RecordLastSession(ip, port, ip + ":" + port);
                    _pingOverlay = new PingOverlayWindow(_gameProc, statusJsonPath, ip, _radminIp, _cfg != null && _cfg.StreamerMode);
                    _pingOverlay.Show();
                }
                _playStatus.Foreground = AccentGreen;
                _playStatus.Text = "Игра запущена (" + Path.GetFileName(forkExe) + (appliedVodkaCfg ? " • настройки VODKA применены" : "") + ") → " + addrKey + " (@" + _me.Username + ", " + effectiveConsole + ")";
                RefreshSocialState(true);
            }
            catch (Exception ex)
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "Ошибка запуска: " + ex.Message;
            }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            RustCore.Initialize();
            if(Environment.GetCommandLineArgs().Skip(1).Contains("--firewall-211")){Environment.ExitCode=MainWindow.FirewallWorker();return;}
            // Create the signal first so a second launch during startup is remembered.
            string key = @"Local\VIsion.Radmin.55E701D6";
            using (var signal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, key + ".Show"))
            using (var gate = new System.Threading.Mutex(false, key + ".Main"))
            {
                bool owner;
                try { owner = gate.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { owner = true; }
                if (!owner) { signal.Set(); return; }
                try
                {
                    var app = new Application();
                    var window = new MainWindow();
                    var listener = System.Threading.ThreadPool.RegisterWaitForSingleObject(signal, (state, timedOut) =>
                    {
                        if (!app.Dispatcher.HasShutdownStarted)
                            app.Dispatcher.BeginInvoke(new Action(window.ActivateExisting));
                    }, null, System.Threading.Timeout.Infinite, false);
                    try { app.Run(window); }
                    finally { listener.Unregister(null); }
                }
                finally { gate.ReleaseMutex(); }
            }
        }
    }
}






