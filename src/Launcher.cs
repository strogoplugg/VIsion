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
        public SplitControlProfile SplitP1Control { get; set; }
        public SplitControlProfile SplitP2Control { get; set; }
        public string FriendzonePath { get; set; }

        public bool EnableGameBoost {get;set;}
        public bool EnableDiscordRpc {get;set;}
        public bool CloseToTray {get;set;}
        public bool RunAtLogin {get;set;}
        public string UiTheme {get;set;}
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
        public LauncherConfig()
        {
            EnableGameBoost=false;EnableDiscordRpc=true;CloseToTray=false;RunAtLogin=false;UiTheme="Новогодняя (временно)";SaveSlot=0;EnableNewYearDecor=true;EnableNewYearSnow=true;EnableNewYearGarland=true;EnableNewYearHats=true;EnableMfgUnlocker=false;SnowMode="normal";
            VtMode = 0; VtAddress = ""; VtPort = "7777"; VtFriendlyFire = false; VtDoors = true; VtCarFollow = true; VtWorldSync = true;
            StreamerMode = false; LowEffectsMode = false; ProfileVisibility = "local"; ExternalImageUploadConsent = false;
            LastSessionName = ""; LastSessionHost = ""; LastSessionPort = 7777; LastSessionUtc = ""; LastSessionParticipants = new List<string>(); LastSessionNetworkType = "";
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
            SplitP1Control = new SplitControlProfile { PlayerName = "Player1", Character = "jason", Device = "mnk", MenuKey = "F8", PlayerListKey = "Z", ChatKey = "T" };
            SplitP2Control = new SplitControlProfile { PlayerName = "Player2", Character = "lucia", Device = "pad0", MenuKey = "F9", PlayerListKey = "Tab", ChatKey = "Y" };
            FriendzonePath = "";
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
            _adminCard.Visibility=IsOwner?Visibility.Visible:Visibility.Collapsed;
            _adminToggle.IsEnabled=IsOwner;
            _adminToggle.IsChecked=allowed;
            _glassEntry.Visibility=_glassMenuItem.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
            _glassEntry.IsEnabled=_glassMenuItem.IsEnabled=allowed;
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
        private readonly List<TextBlock> _navLabels = new List<TextBlock>();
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
            { "split",      "M4 5.5C4 4.67 4.67 4 5.5 4H18.5C19.33 4 20 4.67 20 5.5V18.5C20 19.33 19.33 20 18.5 20H5.5C4.67 20 4 19.33 4 18.5V5.5ZM12 4V20M7.5 10L9.5 12L7.5 14M16.5 10L14.5 12L16.5 14" },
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

        // Split Screen controls & dual-instance handles
        private ComboBox _splitLayout, _splitMpMode, _splitConsole, _splitFps, _splitVram, _splitSnapBox;
        private ComboBox _splitP1Char, _splitP2Char, _splitP1Dev, _splitP2Dev;
        private TextBox _splitP1Name, _splitP2Name, _splitP1Keys, _splitP2Keys, _splitP1Bind, _splitP2Bind, _splitServerIp, _splitServerPort;
        private PasswordBox _splitServerPass;
        private StackPanel _splitRemoteRow, _splitDiagPanel;
        private CheckBox _splitSyncSave, _splitBorderless;
        private TextBlock _splitStatus, _splitDiagSummary;
        private TextBox _fzPathBox;
        private TextBlock _fzVersionBadge, _fzReadyText;
        private Button _fzLaunchBtn, _fzFolderBtn, _fzBindingsBtn, _fzDownloadBtn;
        private volatile bool _fzDownloading;
        private List<CoopSaveSnapshotInfo> _splitSnapshots = new List<CoopSaveSnapshotInfo>();
        private Process _splitProc1, _splitProc2, _splitServerProc;
        private int _splitServerPortNum = 7790;
        private volatile bool _splitKeepAlive;

        // Win32 P/Invoke for Split Screen borderless tiling, focus routing & anti-throttling
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WIN32_RECT { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE { public uint Version; public uint ControlMask; public uint StateMask; }
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private IntPtr _appSmallHicon = IntPtr.Zero;
        private IntPtr _appBigHicon = IntPtr.Zero;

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
        private static extern bool GetWindowRect(IntPtr hWnd, out WIN32_RECT lpRect);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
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
        private ComboBox _setLang;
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
        private TextBox _modSearchBox, _modDirectUrlBox;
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
                if(_draggingTab){
                    if(args.Key==System.Windows.Input.Key.Escape)EndDrop(0,false);
                    args.Handled=true;return;
                }
                if (System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
                    args.Handled = JumpKey(args.Key);
            };
            Title = "VIsion v" + SocialService.AppVersion;
            var appIcon = LoadEmbeddedImage("revi-icon.png");
            if (appIcon != null) Icon = appIcon;
            SourceInitialized += (s, e) => ApplyWin32WindowIcons();
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                CornerRadius = new CornerRadius(10),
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
            var splashRoot=((Border)Content).Child as Grid;
            if(splashRoot!=null && SystemParameters.ClientAreaAnimation)
                splashRoot.Children.Add(new RainIntro(splashRoot,_coast));
            TryAutoLogin();

            // Let the image settle before the wordmark and action appear.
            Loaded += (s, e) =>
            {
                Reveal(_pageHost, 0, 0, 260, 0);
                RevealCover();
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
            _timer.Tick+=(s,e)=>{CloudPoll();if(++ticks211%3==0)UpdateRpc();};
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

        private sealed class RainIntro : FrameworkElement
        {
            private const double DurationSeconds = 1.90;
            private const int StreakCount = 190;
            private const int BeadCount = 30;
            private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
            private readonly Grid host;
            private readonly ImageBrush coast;
            private readonly DispatcherTimer deadline = new DispatcherTimer();
            private readonly DispatcherTimer pace120 = new DispatcherTimer(DispatcherPriority.Render);
            private readonly Geometry logo = Geometry.Parse("M8 22 H27 L35 61 L54 22 H73 L54 34 L68 29 L65 35 L51 42 L62 39 L43 77 H21 Z M77 22 H94 L76 77 H59 Z");
            private readonly Brush bgBrush = Hex("#04181D");
            private readonly RadialGradientBrush vignetteBrush;
            private readonly LinearGradientBrush ink = new LinearGradientBrush(Color.FromRgb(255, 229, 152), Color.FromRgb(255, 71, 114), new Point(), new Point(.28, 1));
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

            public RainIntro(Grid parent, ImageSource image)
            {
                RustCore.Initialize();
                host = parent; ClipToBounds = true; Panel.SetZIndex(this, int.MaxValue);
                if (image != null)
                {
                    coast = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left };
                    coast.Freeze();
                }
                vignetteBrush = new RadialGradientBrush(Color.FromArgb(105, 4, 116, 119), Color.FromArgb(241, 2, 14, 22)) { RadiusX = .72, RadiusY = .69 };
                vignetteBrush.Freeze();
                ink.GradientStops.Add(new GradientStop(Color.FromRgb(255, 150, 102), .48)); ink.Freeze();
                water.GradientOrigin = new Point(.34, .18);
                water.GradientStops.Add(new GradientStop(Color.FromArgb(183, 181, 255, 255), 0));
                water.GradientStops.Add(new GradientStop(Color.FromArgb(155, 12, 90, 103), .42));
                water.GradientStops.Add(new GradientStop(Color.FromArgb(210, 5, 37, 50), .79));
                water.GradientStops.Add(new GradientStop(Color.FromArgb(220, 112, 238, 221), .96));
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
                    var b = new LinearGradientBrush(Colors.Transparent, Color.FromArgb((byte)(40 + j * 23), 190, 244, 248), 90);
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
                pace120.Interval = TimeSpan.FromMilliseconds(RustCore.TargetFrameMs);
                pace120.Tick += Tick;
            }

            private static Pen MakeFrozenLightPen(double alpha, double width)
            {
                var brush = new SolidColorBrush(Color.FromArgb((byte)(Math.Min(1, Math.Max(0, alpha)) * 255), 194, 251, 252));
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
                watch.Start(); deadline.Start(); pace120.Start();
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
                done = true; deadline.Stop(); pace120.Stop(); watch.Stop();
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
                        <Trigger Property='IsKeyboardFocusWithin' Value='True'>
                            <Setter Property='BorderBrush' Value='#65EAD5'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ComboBoxItem'>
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
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='box' Property='BorderBrush' Value='#FFF7EB'/>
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
            var dict = (ResourceDictionary)XamlReader.Parse(PaintTheme(xaml));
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
            if (_cfg.SplitP1Control == null) _cfg.SplitP1Control = new SplitControlProfile { PlayerName = "Player1", Character = "jason", Device = "mnk", MenuKey = "F8", PlayerListKey = "Z", ChatKey = "T" };
            if (_cfg.SplitP2Control == null) _cfg.SplitP2Control = new SplitControlProfile { PlayerName = "Player2", Character = "lucia", Device = "pad0", MenuKey = "F9", PlayerListKey = "Tab", ChatKey = "Y" };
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
                        if (string.IsNullOrEmpty(foundVodka) && !string.IsNullOrWhiteSpace(larpExe) && File.Exists(larpExe))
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
                    Path.Combine(userProf, "Downloads", "VIctory-Forks", "VODKA"),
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
                foundData = Directory.Exists(Path.Combine(localApp, "larp")) ? Path.Combine(localApp, "larp") : vodkaAppDir;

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

        internal static bool IsVodkaExe(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return false;
            return exePath.EndsWith("vodka-continued.exe", StringComparison.OrdinalIgnoreCase)
                || exePath.EndsWith("vodka.exe", StringComparison.OrdinalIgnoreCase);
        }

        private static string FindForkExe(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            string[] names = {
                "vodka-continued.exe", "vodka.exe", "larp.exe", "friendzone.exe",
                "bogdy.exe", "victory-bogdy.exe", "victory-bogdy-engine.exe", "victory-bogdy-launcher.exe", "victory.exe",
                "pengvin.exe", "pengvin-kernel.exe", "pengvin-launcher.exe"
            };
            if (File.Exists(dir))
            {
                string fn = Path.GetFileName(dir).ToLowerInvariant();
                foreach (string n in names)
                    if (fn == n) return dir;
                if (fn.EndsWith(".exe") && (fn.Contains("bogdy") || fn.Contains("pengvin") || fn.Contains("victory")))
                    return dir;
            }
            if (!Directory.Exists(dir)) return "";
            foreach (string n in names)
            {
                string p1 = Path.Combine(dir, n);
                if (File.Exists(p1)) return p1;
                string p2 = Path.Combine(dir, "bin", n);
                if (File.Exists(p2)) return p2;
                string p3 = Path.Combine(dir, "target", "release", n);
                if (File.Exists(p3)) return p3;
            }
            // Also check 1-level subdirectories (e.g., engines\*, VIctory\*, release\*)
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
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
                            if (File.Exists(p) && IsVodkaExe(p))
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
                    Path.Combine(userProf, "Downloads", "VIctory-Forks", "VODKA"),
                    Path.Combine(userProf, "Downloads", "VODKA"),
                    Path.Combine(userProf, "Desktop", "VODKA")
                };
                foreach (var c in cands)
                    if (File.Exists(Path.Combine(c, "vodka-continued.exe")) || File.Exists(Path.Combine(c, "vodka.exe"))) { found = c; break; }
            }
            if (!string.IsNullOrEmpty(found))
            {
                _cfg.VodkaDir = found;
                if (Directory.Exists(vodkaAppDir)) _cfg.AppDataDir = vodkaAppDir;
                SaveConfig();
            }
            return found;
        }

        private string AutoDetectLarpcity()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roots = new List<string>
            {
                Path.Combine(userProf, "Downloads", "VIctory-Forks", "Larp", "bin"),
                Path.Combine(userProf, "Downloads", "VIctory-Forks", "Larp"),
                Path.Combine(userProf, "Downloads", "VIctory-Forks"),
                Path.Combine(userProf, "Downloads"),
                Path.Combine(localApp, "Larp", "bin"),
                Path.Combine(localApp, "Larp"),
                Path.Combine(localApp, "larpcity"),
                Path.Combine(userProf, "Desktop")
            };
            string found = "";
            foreach (var r in roots)
            {
                if (!Directory.Exists(r)) continue;
                if (File.Exists(Path.Combine(r, "larp.exe"))) { found = r; break; }
                try
                {
                    foreach (var sub in Directory.GetDirectories(r))
                    {
                        if (File.Exists(Path.Combine(sub, "larp.exe"))) { found = sub; break; }
                        if (File.Exists(Path.Combine(sub, "bin", "larp.exe"))) { found = Path.Combine(sub, "bin"); break; }
                    }
                }
                catch { }
                if (!string.IsNullOrEmpty(found)) break;
            }
            if (!string.IsNullOrEmpty(found))
            {
                _cfg.VodkaDir = found;
                if (Directory.Exists(Path.Combine(localApp, "larp"))) _cfg.AppDataDir = Path.Combine(localApp, "larp");
                SaveConfig();
            }
            return found;
        }

        private const string VictoryBogdyRadicleUrl = "https://radicle.network/nodes/iris.radicle.network/rad%3AzAcnoYcDAjaT2pVwiEwrtdHZ2DRk";
        private const string PengVInRadicleUrl = "https://radicle.network/nodes/iris.radicle.network/rad%3Az2K8fticzSEZb5PF9YDFk2GHY3V3b";

        private static string SearchExeRecursive(string rootDir, string[] exePatterns, int maxDepth)
        {
            if (maxDepth < 0 || string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return "";
            try
            {
                foreach (string f in Directory.GetFiles(rootDir, "*.exe"))
                {
                    string fn = Path.GetFileName(f).ToLowerInvariant();
                    if (fn.Contains("uninst") || fn.Contains("setup")) continue;
                    foreach (string pat in exePatterns)
                    {
                        if (fn == pat || fn.Contains(pat.Replace(".exe", "")))
                            return f;
                    }
                }
                if (maxDepth > 0)
                {
                    foreach (string sub in Directory.GetDirectories(rootDir))
                    {
                        string sn = Path.GetFileName(sub).ToLowerInvariant();
                        if (sn == "ebwebview" || sn == "node_modules" || sn == ".git" || sn == "cache") continue;
                        string hit = SearchExeRecursive(sub, exePatterns, maxDepth - 1);
                        if (!string.IsNullOrEmpty(hit)) return hit;
                    }
                }
            }
            catch { }
            return "";
        }

        private string AutoDetectNamedFork(string[] folderHints, string[] exeNames, string[] launcherConfigPaths = null)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roamApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

            // 1) Check fork's own launcher config.json (e.g. %LOCALAPPDATA%\VIctoryBogdy\launcher\config.json)
            if (launcherConfigPaths != null)
            {
                foreach (string cfgPath in launcherConfigPaths)
                {
                    try
                    {
                        if (!File.Exists(cfgPath)) continue;
                        var doc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(cfgPath, Encoding.UTF8));
                        if (doc == null) continue;
                        string[] pathKeys = { "install_dir", "engine_dir", "selected", "binary", "exe" };
                        foreach (string k in pathKeys)
                        {
                            if (!doc.ContainsKey(k) || doc[k] == null) continue;
                            string val = doc[k].ToString().Trim();
                            if (string.IsNullOrEmpty(val)) continue;
                            if (File.Exists(val) && val.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                _cfg.VodkaDir = Path.GetDirectoryName(val);
                                SaveConfig();
                                return _cfg.VodkaDir;
                            }
                            if (Directory.Exists(val))
                            {
                                string hit = SearchExeRecursive(val, exeNames, 2);
                                if (!string.IsNullOrEmpty(hit))
                                {
                                    _cfg.VodkaDir = Path.GetDirectoryName(hit);
                                    SaveConfig();
                                    return _cfg.VodkaDir;
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            // 2) Candidate directories across LocalAppData, Programs, Roaming, Downloads, Desktop, Documents, Program Files, D:\
            var roots = new List<string>();
            foreach (string h in folderHints)
            {
                roots.Add(Path.Combine(localApp, h));
                roots.Add(Path.Combine(localApp, "Programs", h));
                roots.Add(Path.Combine(roamApp, h));
                roots.Add(Path.Combine(userProf, "Downloads", h));
                roots.Add(Path.Combine(userProf, "Downloads", "VIctory-Forks", h));
                roots.Add(Path.Combine(userProf, "Desktop", h));
                roots.Add(Path.Combine(userProf, "Documents", h));
                if (!string.IsNullOrEmpty(progFiles)) roots.Add(Path.Combine(progFiles, h));
                roots.Add(Path.Combine(_rootDir, h));
            }
            string[] scanParents = {
                localApp,
                Path.Combine(localApp, "Programs"),
                Path.Combine(userProf, "Downloads"),
                Path.Combine(userProf, "Downloads", "VIctory-Forks"),
                Path.Combine(userProf, "Desktop"),
                Path.Combine(userProf, "Documents"),
                "D:\\"
            };
            foreach (string parent in scanParents)
            {
                if (!Directory.Exists(parent)) continue;
                try
                {
                    foreach (var d in Directory.GetDirectories(parent))
                    {
                        string name = Path.GetFileName(d);
                        foreach (string h in folderHints)
                        {
                            if (name.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                if (!roots.Contains(d)) roots.Add(d);
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            // First pass: search for matching engine .exe inside candidate folders (up to 3 levels deep)
            foreach (string r in roots)
            {
                string hit = SearchExeRecursive(r, exeNames, 3);
                if (!string.IsNullOrEmpty(hit))
                {
                    _cfg.VodkaDir = Path.GetDirectoryName(hit);
                    SaveConfig();
                    return _cfg.VodkaDir;
                }
            }

            // Second pass: check standalone .exe placed directly in Downloads or Desktop (e.g. VIctory-Bogdy-Launcher.exe)
            string[] directDirs = { Path.Combine(userProf, "Downloads"), Path.Combine(userProf, "Desktop") };
            foreach (string dd in directDirs)
            {
                string hit = SearchExeRecursive(dd, exeNames, 0);
                if (!string.IsNullOrEmpty(hit))
                {
                    _cfg.VodkaDir = hit;
                    SaveConfig();
                    return hit;
                }
            }

            // Third pass: if the fork's known LocalAppData install folder exists (even if engine downloads on first run), return it
            foreach (string r in roots)
            {
                if (Directory.Exists(r) && r.StartsWith(localApp, StringComparison.OrdinalIgnoreCase))
                {
                    _cfg.VodkaDir = r;
                    SaveConfig();
                    return r;
                }
            }
            return "";
        }

        private string AutoDetectVictoryBogdy()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return AutoDetectNamedFork(
                new[] { "VIctoryBogdy", "victory-bogdy-engine", "victory-bogdy", "VIctory Bogdy", "Bogdy", "victory" },
                new[] { "bogdy.exe", "victory-bogdy.exe", "victory-bogdy-engine.exe", "victory-bogdy-launcher.exe", "victory.exe" },
                new[] { Path.Combine(localApp, "VIctoryBogdy", "launcher", "config.json") });
        }

        private string AutoDetectPengVIn()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return AutoDetectNamedFork(
                new[] { "PengVIn", "pengvin", "penguin" },
                new[] { "pengvin.exe", "pengvin-kernel.exe", "pengvin-launcher.exe" },
                new[] { Path.Combine(localApp, "PengVIn", "config.json") });
        }

        private static Border MakeNewGoldBadge()
        {
            var gold = Hex("#FFD56A");
            var glow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(255, 205, 80),
                BlurRadius = 10,
                ShadowDepth = 0,
                Opacity = 0.85
            };
            glow.Freeze();
            return new Border
            {
                Background = Hex("#28FFD56A"),
                BorderBrush = gold,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Effect = glow,
                Child = new TextBlock
                {
                    Text = "NEW",
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = gold,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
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

        private static readonly BitmapImage BannerSheet=LoadEmbeddedImage("coast-pair.png");
        private static BitmapSource BannerPart(bool duo)
        {
            if(BannerSheet==null) return LoadEmbeddedImage(duo?"tab_split.jpg":"vice-sunset.jpg");
            int half=BannerSheet.PixelHeight/2;
            var part=new CroppedBitmap(BannerSheet,new Int32Rect(0,(duo?half:0)+3,BannerSheet.PixelWidth,half-6));
            part.Freeze();return part;
        }
        private readonly BitmapSource _coast=BannerPart(false), _duoArt=BannerPart(true);
        private readonly List<FrameworkElement> _coverLayers = new List<FrameworkElement>();
        private TranslateTransform _tabPosition;
        private Border _tabLine;
        private Grid _tabs;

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
                Reveal(_coverLayers[i], i == 1 ? -28 : 0, i == 1 ? 0 : i >= 4 ? 25 : 14, 440, 30 + i * 53);
        }

        private bool _draggingTab;
        private double _grabOffset;
        private double _lastTabDragX;
        private double _tabDragSqueeze;
        private ScaleTransform _tabSqueeze = new ScaleTransform(1, 1);
        private VisualBrush _tabLens;
        private Border _magnifier;
        private int TabAt(double x)
        {
            for(int i=0;i<_navButtons.Count;i++){
                var b=_navButtons[i];
                if(x < b.TranslatePoint(new Point(b.ActualWidth+3,0),_tabs).X)return i;
            }
            return _navButtons.Count-1;
        }

        private void SlideDrop(double center)
        {
            int i=TabAt(center);
            var b=_navButtons[i];
            double mid=b.TranslatePoint(new Point(b.ActualWidth/2,0),_tabs).X;
            int j=Math.Max(0,Math.Min(_navButtons.Count-1,i+(center<mid?-1:1)));
            var near=_navButtons[j];
            double span=Math.Abs(near.TranslatePoint(new Point(near.ActualWidth/2,0),_tabs).X-mid);
            double f=span<1?0:Math.Min(1,Math.Abs(center-mid)/span);
            f=f*f*(3-2*f);
            double width=Math.Max(1,b.ActualWidth+(near.ActualWidth-b.ActualWidth)*f+16*f*(1-f));
            double x=Math.Max(0,Math.Min(_tabs.ActualWidth-width,center-width/2));
            _tabLine.Width=width;
            _tabPosition.X=x;
            // Top selector drag gesture (Liquid-Glass-v5): capsule & hovered icon become wider and lower (not uniform shrink!)
            if (GlassPreferences.Motion)
            {
                double speed = Math.Min(1.0, Math.Abs(center - _lastTabDragX) / 22.0);
                _lastTabDragX = center;
                double goal = 0.72 + 0.28 * speed;
                _tabDragSqueeze += (goal - _tabDragSqueeze) * 0.45;
                _tabSqueeze.ScaleX = 1.0 + 0.14 * _tabDragSqueeze;
                _tabSqueeze.ScaleY = 1.0 / (1.0 + 0.22 * _tabDragSqueeze);
                ApplyTabIconStretch(i, _tabDragSqueeze);
            }
            _tabLens.Viewbox=new Rect(x+1,3,Math.Max(1,width-2),40);
        }

        private void ApplyTabIconStretch(int activeIdx, double squeeze)
        {
            for (int k = 0; k < _navButtons.Count; k++)
            {
                var sp = _navButtons[k].Content as StackPanel;
                var icon = (sp != null && sp.Children.Count > 0) ? sp.Children[0] as FrameworkElement : null;
                if (icon == null) continue;
                var st = icon.RenderTransform as ScaleTransform;
                if (st == null || st.IsFrozen) { st = new ScaleTransform(1, 1); icon.RenderTransformOrigin = new Point(0.5, 0.5); icon.RenderTransform = st; }
                double s = (k == activeIdx && squeeze > 0.01) ? (1.0 + 0.135 * squeeze) : 1.0;
                double prev=st.ScaleX;
                st.BeginAnimation(ScaleTransform.ScaleXProperty,null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty,null);
                st.ScaleX = s;
                st.ScaleY = 1.0 / s;
                if(s==1 && prev>1 && GlassPreferences.Motion){
                    var ease=new BackEase{Amplitude=.32,EasingMode=EasingMode.EaseOut};
                    st.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(prev,1,TimeSpan.FromMilliseconds(240)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
                    st.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1/prev,1,TimeSpan.FromMilliseconds(240)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
                }
            }
        }

        private void BeginDrop(double x)
        {
            _draggingTab=true;
            var b=_navButtons[_currentPageIndex];
            _grabOffset=x-b.TranslatePoint(new Point(b.ActualWidth/2,0),_tabs).X;
            _lastTabDragX = x - _grabOffset;
            _tabDragSqueeze = .72;
            _tabPosition.BeginAnimation(TranslateTransform.XProperty,null);
            _tabLine.BeginAnimation(WidthProperty,null);
            _tabSqueeze.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _tabSqueeze.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _magnifier.Visibility=Visibility.Visible;
            _tabLine.Height=42;
            _navButtons[_currentPageIndex].Background=Brushes.Transparent;
            SlideDrop(x-_grabOffset);
        }

        private void EndDrop(double x,bool accept)
        {
            if(!_draggingTab)return;
            _draggingTab=false;
            _tabDragSqueeze = 0;
            _magnifier.Visibility=Visibility.Visible;
            _tabLine.Height=42;
            ApplyTabIconStretch(-1, 0);
            if (GlassPreferences.Motion)
            {
                var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.32 };
                _tabSqueeze.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
                _tabSqueeze.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
            }
            else
            {
                _tabSqueeze.ScaleX = 1.0;
                _tabSqueeze.ScaleY = 1.0;
            }
            
            if(_tabs.IsMouseCaptured)_tabs.ReleaseMouseCapture();
            int next=TabAt(x-_grabOffset);
            if(accept && next!=_currentPageIndex && _navButtons[next].IsEnabled)SelectPage(next);
            else PositionTab(true);
        }

        private void AttachDrop(Grid host)
        {
            _tabLens=new VisualBrush(_tabs){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill,AutoLayoutContent=false};
            _magnifier=new Border{Background=_tabLens,Visibility=Visibility.Visible,CornerRadius=new CornerRadius(21)};
            var lens=_magnifier;
            var fallback=new CapsuleEffect();
            var offset=_tabPosition;
            var brush=_tabLens;
            var fx=new LiquidGlassEffect();
            Action sync=()=>{
                double w=lens.ActualWidth,h=lens.ActualHeight;
                if(w<1 || h<1)return;
                brush.Viewbox=new Rect(offset.X+1,(_tabs.ActualHeight-h)/2,w,h);
                lens.Effect=GlassPreferences.Hardware ? (System.Windows.Media.Effects.Effect)fx : fallback;
                if(lens.Effect==fx)fx.Configure(w,h,h/2,.61,.62,.015);
                else ((CapsuleEffect)lens.Effect).Resize(w,h);
            };
            offset.Changed+=(s,e)=>sync();
            lens.SizeChanged+=(s,e)=>sync();
            lens.Loaded+=(s,e)=>sync();
            refreshRibbon=sync;
            var inside=new Grid();
            inside.Children.Add(_magnifier);
            var tint=new Border {Background=Primary,Opacity=0.40,CornerRadius=new CornerRadius(21)};
            
            inside.Children.Add(tint);
            var coat=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            coat.GradientStops.Add(new GradientStop(Color.FromArgb(105,255,255,255),0));
            coat.GradientStops.Add(new GradientStop(Color.FromArgb(20,223,240,255),0.32));
            coat.GradientStops.Add(new GradientStop(Color.FromArgb(6,178,210,255),0.65));
            coat.GradientStops.Add(new GradientStop(Color.FromArgb(81,184,223,255),1));
            inside.Children.Add(new Border{Background=coat,CornerRadius=new CornerRadius(21)});
            var tabTransform = new TransformGroup();
            tabTransform.Children.Add(_tabSqueeze);
            tabTransform.Children.Add(_tabPosition);
            host.ClipToBounds = false;
            _tabs.ClipToBounds = false;
            _tabLine=new Border {Height=42,Width=1,Child=inside,CornerRadius=new CornerRadius(21),
                BorderBrush=new LinearGradientBrush(Color.FromArgb(242,255,255,255),Color.FromArgb(102,191,228,255),65),
                BorderThickness=new Thickness(1.2),RenderTransformOrigin=new Point(0.5,0.5),RenderTransform=tabTransform,IsHitTestVisible=false,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
            host.Children.Add(_tabLine);
            _tabs.PreviewMouseLeftButtonDown+=(o,e)=>{
                var p=e.GetPosition(_tabs);
                if(TabAt(p.X)!=_currentPageIndex || !_tabs.CaptureMouse())return;
                BeginDrop(p.X); e.Handled=true;
            };
            _tabs.PreviewMouseMove+=(o,e)=>{
                if(!_draggingTab)return;
                double x=e.GetPosition(_tabs).X;
                if(e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)EndDrop(x,false);
                else SlideDrop(x-_grabOffset);
                e.Handled=true;
            };
            _tabs.PreviewMouseLeftButtonUp+=(o,e)=>{
                if(!_draggingTab)return;
                EndDrop(e.GetPosition(_tabs).X,true);e.Handled=true;
            };
            _tabs.LostMouseCapture+=(o,e)=>{if(_draggingTab)EndDrop(0,false);};
        }

        private void AttachKeyLens(Grid host,StackPanel keys,int first,int selected)
        {
            var move=new TranslateTransform();
            var paint=Sample(keys);
            var optics=new CapsuleEffect();
            optics.Resize(54,26);
            var layer=new Grid{Width=54,Height=26,HorizontalAlignment=HorizontalAlignment.Left,
                IsHitTestVisible=false,RenderTransform=move,Opacity=0};
            layer.Children.Add(new Border{Background=paint,CornerRadius=new CornerRadius(13),Effect=optics});
            layer.Children.Add(new Border{Background=Primary,Opacity=.35,CornerRadius=new CornerRadius(13)});
            layer.Children.Add(new Border{BorderBrush=new LinearGradientBrush(Colors.White,Ink(Primary),70),
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13)});
            host.Children.Add(layer);
            move.Changed+=(s,e)=>paint.Viewbox=new Rect(move.X,0,54,26);
            Action<int> follow=index=>{
                bool slide=GlassPreferences.Motion && layer.Opacity>.1;
                if(index>=0){
                    double x=keys.Children[index].TranslatePoint(new Point(),keys).X;
                    double from=move.X;
                    move.BeginAnimation(TranslateTransform.XProperty,null);
                    move.X=x;
                    if(slide)move.BeginAnimation(TranslateTransform.XProperty,
                        new DoubleAnimation(from,x,TimeSpan.FromMilliseconds(185)){
                            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
                }
                layer.BeginAnimation(OpacityProperty,new DoubleAnimation(index<0?0:1,
                    TimeSpan.FromMilliseconds(GlassPreferences.Motion?115:0)));
            };
            Action restore=()=>{
                for(int j=first;j<first+3;j++)
                    if(keys.Children[j].IsMouseOver || keys.Children[j].IsKeyboardFocused){follow(j);return;}
                follow(selected);
            };
            for(int j=first;j<first+3;j++){
                int index=j;
                var key=(Button)keys.Children[j];
                key.MouseEnter+=(s,e)=>follow(index);
                key.GotKeyboardFocus+=(s,e)=>follow(index);
                key.MouseLeave+=(s,e)=>restore();
                key.LostKeyboardFocus+=(s,e)=>restore();
            }
            keys.Loaded+=(s,e)=>follow(selected);
        }

        private void PositionTab(bool animate)
        {
            if (_draggingTab || _tabs == null || _tabs.ActualWidth < 1 || _navButtons.Count <= _currentPageIndex) return;
            var tab = _navButtons[_currentPageIndex];
            double left=tab.TranslatePoint(new Point(0,0),_tabs).X;
            double start=_tabPosition.X, width=_tabLine.Width;
            _tabPosition.BeginAnimation(TranslateTransform.XProperty,null);
            _tabLine.BeginAnimation(WidthProperty,null);
            _tabPosition.X=left;
            _tabLine.Width=Math.Max(1,tab.ActualWidth);
            if(animate && GlassPreferences.Motion){
                double finish=_tabLine.Width;
                double flow=Math.Min(20,Math.Abs(left-start)*0.10);
                double middle=(width+finish)*0.5+flow;
                double middleX=Math.Max(0,Math.Min(_tabs.ActualWidth-middle,(left+start-flow)*0.5));
                _tabPosition.BeginAnimation(TranslateTransform.XProperty,DropMotion(start,middleX,left));
                _tabLine.BeginAnimation(WidthProperty,DropMotion(width,middle,finish));
            }
        }

        private static DoubleAnimationUsingKeyFrames DropMotion(double start,double mid,double end)
        {
            var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            a.KeyFrames.Add(new LinearDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new SplineDoubleKeyFrame(mid,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140)),new KeySpline(.36,0,.67,.56)));
            a.KeyFrames.Add(new SplineDoubleKeyFrame(end,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(365)),new KeySpline(.26,.55,.42,1)));
            return a;
        }

        private EventHandler _chromeState;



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
            AttachKeyLens(keys,winBtns,0,L.Lang=="en"?1:L.Lang=="uk"?2:0);
            AttachKeyLens(keys,winBtns,4,-1);
            DockPanel.SetDock(keys,Dock.Right);
            tbDock.Children.Add(keys);

            var tbLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tbLeft.Children.Add(new Image{Source=Icon,Width=26,Height=26,Margin=new Thickness(0,0,10,0)});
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
            _navLabels.Clear();
            _coverLayers.Clear();
            var rail = new DockPanel { Background = BgSidebar, LastChildFill = true };
            DockPanel.SetDock(rail, Dock.Top);
            rootDock.Children.Add(rail);
            _tabs = new Grid { Margin = new Thickness(16, 10, 16, 9), VerticalAlignment = VerticalAlignment.Top };
            _tabSqueeze = new ScaleTransform();
            _tabPosition = new TranslateTransform();
            var tabHost=new Grid{Margin=_tabs.Margin,Height=46};
            _tabs.Margin=new Thickness(0);
            _tabs.Background=BgSidebar;
            tabHost.Children.Add(_tabs);
            AttachDrop(tabHost);
            _tabs.SizeChanged += (s, e) => PositionTab(false);
            DockPanel.SetDock(_tabs, Dock.Top);
            rail.Children.Add(tabHost);
            string[] navTitles = { L.T("nav_play"), L.T("nav_coop"), L.T("nav_split"), L.T("nav_host"), L.T("nav_mods"), L.T("nav_friends"), L.T("nav_account"), L.T("nav_settings"), L.T("nav_monitor") };
            string[] navKeys = { "play", "coop", "split", "host", "mods", "friends", "account", "settings", "radar" };
            for (int i = 0; i < navTitles.Length; i++)
            {
                int idx = i;
                _tabs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i==1 ? 1.38 : i==3 ? 1.22 : i==4 ? 0.82 : 1, GridUnitType.Star) });
                var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var iconWrap = new Border
                {
                    Width = 20,
                    Height = 20,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = MakeVectorIcon(navKeys[i], 20)
                };
                row.Children.Add(iconWrap);
                var lbl = new TextBlock { Text = navTitles[i], VerticalAlignment = VerticalAlignment.Center, FontSize = 14 };
                _navLabels.Add(lbl);
                row.Children.Add(lbl);
                var btn = new Button
                {
                    Tag="GlassNav", BorderThickness=new Thickness(0), FocusVisualStyle=null, Content = row, Height = 40, Margin = new Thickness(3,2,3,4), ToolTip = navTitles[i]+"    Ctrl+"+(i+1), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center,
                    Foreground = TextSub, FontSize = 14, Padding = new Thickness(9, 0, 9, 0)
                };
                btn.MouseEnter+=(s,e)=>btn.Foreground=TextMain;
                btn.MouseLeave+=(s,e)=>btn.Foreground=idx==_currentPageIndex?TextMain:TextSub;
                btn.Click += (s, e) => { if(idx!=_currentPageIndex) SelectPage(idx); };
                _navButtons.Add(btn);
                Grid.SetColumn(btn, i);
                _tabs.Children.Add(btn);
            }

            // Fixed multiplayer and update controls stay accessible while scrolling.
            var bottom = new DockPanel { LastChildFill = true };
            var footer = new Border { Child = bottom, Background = BgSidebar, BorderBrush = BorderCol,
                BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(22, 8, 22, 8) };
            DockPanel.SetDock(footer, Dock.Bottom);
            rootDock.Children.Add(footer);

            var ipStack = new StackPanel { MaxWidth = 102, VerticalAlignment = VerticalAlignment.Center };
            _sideIp = new TextBlock { Text = _radminIp, FontSize = 12.5, FontFamily = RoundFont,
                Foreground = TextMain, FontWeight = FontWeights.Normal };
            _sideHub = new TextBlock { Text = _social.HubStatusText, FontSize = 10.5, Foreground = AccentGreen,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 104, HorizontalAlignment = HorizontalAlignment.Left };
            ipStack.Children.Add(new Viewbox { Child = _sideIp, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
            ipStack.Children.Add(_sideHub);
            var ipRow = new StackPanel { Orientation = Orientation.Horizontal };
            ipRow.Children.Add(new Border { Child = MakeVectorIcon("radar", 18, AccentGreen), Margin = new Thickness(0, 0, 6, 0) });
            ipRow.Children.Add(ipStack);
            ipRow.Children.Add(new Border { Child = MakeVectorIcon("copy", 14, TextMuted), Margin = new Thickness(4, 0, 0, 0) });
            var ipCard = new Border { Child = ipRow, Height = 38, Padding = new Thickness(8, 0, 8, 0),
                Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                CornerRadius = new CornerRadius(6) };
            ipCard.ToolTip = "ЛКМ — скопировать IP  ·  ПКМ — переключить Radmin / Tailscale";
            ipCard.MouseEnter += (s, e) => ipCard.Background = NavActiveBg;
            ipCard.MouseLeave += (s, e) => ipCard.Background = Brushes.Transparent;
            ipCard.MouseLeftButtonUp += (s, e) => { try { string copyIp = !string.IsNullOrEmpty(_activeSidebarIp) ? _activeSidebarIp : _radminIp; Clipboard.SetText(copyIp); _sideHub.Text = "IP скопирован!"; } catch { } };
            ipCard.MouseRightButtonUp += (s, e) => ToggleSidebarVpnMode();
            UpdateSidebarVpnStatus();


            var uRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var avatar = new Grid { Width = 36, Height = 36, Margin = new Thickness(0, 0, 10, 0) };
            _sideAvatarHost = new Border { Width = 36, Height = 36 };
            avatar.Children.Add(_sideAvatarHost);
            _sideDot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), BorderBrush = BgSidebar, BorderThickness = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Background = TextMuted };
            avatar.Children.Add(_sideDot);
            UpdateSideAvatar();
            uRow.Children.Add(avatar);
            var uText = new StackPanel { MaxWidth = 108, VerticalAlignment = VerticalAlignment.Center };
            _sideUser = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Text = L.T("not_logged_in"), FontSize = 13, FontWeight = FontWeights.Normal, Foreground = TextMain };
            _sideUserSub = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Text = L.T("click_to_login"), FontSize = 10.5, Foreground = TextSub };
            uText.Children.Add(_sideUser);
            uText.Children.Add(_sideUserSub);
            uRow.Children.Add(uText);
            _sideUser.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideUser });
            _sideUserSub.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideUserSub });
            _sideHub.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _sideHub });
            var userCard = new Border { Child = uRow, Padding = new Thickness(6, 0, 0, 0), Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(6), Cursor = System.Windows.Input.Cursors.Hand };
            userCard.MouseEnter += (s, e) => userCard.Background = NavActiveBg;
            userCard.MouseLeave += (s, e) => userCard.Background = Brushes.Transparent;
            userCard.MouseLeftButtonUp += (s, e) => SelectPage(6);
            var profile = new StackPanel { Orientation=Orientation.Horizontal, Margin = new Thickness(0, 0, 22, 0) };
            profile.Children.Add(ipCard);
            profile.Children.Add(new Border { Background = BorderCol, Width = 1, Margin = new Thickness(14, 6, 14, 6) });
            profile.Children.Add(userCard);
            DockPanel.SetDock(profile, Dock.Left);
            bottom.Children.Add(profile);

            // ---- MAIN CONTENT (TOP UPDATE BAR + PAGE HOST) ----
            _pages.Clear();
            _pages.Add(WrapScroll(BuildPlayTab()));
            _pages.Add(WrapScroll(BuildCoopTwoTab()));
            _pages.Add(WrapScroll(BuildSplitScreenTab()));
            _pages.Add(WrapScroll(BuildHostTab()));
            _pages.Add(WrapScroll(BuildModsTab()));
            _pages.Add(WrapScroll(BuildFriendsTab()));
            _pages.Add(WrapScroll(BuildAccountTab()));
            _pages.Add(WrapScroll(BuildSettingsTab()));
            _pages.Add(WrapScroll(BuildMonitorTab()));

            var rightDock = new DockPanel();
            var topDock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            _btnUpdateCancel = MakeButton(L.T("upd_cancel"), AccentCoral, 98, 32);
            _btnUpdateCancel.Margin = new Thickness(6, 0, 0, 0);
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
            DockPanel.SetDock(_btnUpdateCancel, Dock.Right);
            topDock.Children.Add(_btnUpdateCancel);

            _btnUpdate = MakeButton(L.T("upd_check"), BgInput, 200, 32);
            _btnUpdate.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_availUpdateUrl)) DownloadAndInstallUpdate();
                else CheckForUpdates(true);
            };
            DockPanel.SetDock(_btnUpdate, Dock.Right);
            topDock.Children.Add(_btnUpdate);

            _btnStreamerFooter = MakeButton(_cfg.StreamerMode ? L.T("streamer_on") : L.T("streamer_off"), _cfg.StreamerMode ? AccentCoral : BgInput, 128, 32);
            _btnStreamerFooter.Margin = new Thickness(0, 0, 8, 0);
            _btnStreamerFooter.ToolTip = L.T("streamer_toggle");
            _btnStreamerFooter.Click += (s, e) => SetStreamerMode(!_cfg.StreamerMode);
            DockPanel.SetDock(_btnStreamerFooter, Dock.Right);
            topDock.Children.Add(_btnStreamerFooter);

            _updStatusText = new TextBlock
            {
                Text = L.T("upd_status_idle"), TextWrapping = TextWrapping.Wrap, MaxHeight = 40,
                FontSize = 12,
                Foreground = TextSub,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _updStatusText.Margin = new Thickness(4, 0, 12, 0);
            _updStatusText.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _updStatusText });
            topDock.Children.Add(_updStatusText);
            bottom.Children.Add(topDock);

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
            _pageHost = new ContentControl { MaxWidth = 1460, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, ClipToBounds = true };
            _pageHost.SizeChanged += (s, e) => FitCover(_cover);
            rightDock.Children.Add(_pageHost);
            rootDock.Children.Add(rightDock);
            SelectPage(_currentPageIndex);
            var windowRoot = new Grid { ClipToBounds = true };
            windowRoot.Children.Add(new Border { Background=new LinearGradientBrush(Ink(BgSidebar),Ink(BgWindow),40),IsHitTestVisible=false });
            windowRoot.Children.Add(rootDock);
            AttachNewYearOverlays(windowRoot);
            Content = new Border
            {
                Background = BgWindow,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                Child = InstallGlassMenu(windowRoot)
            };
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
            _pageHost.Content = page;

            if (IsLoaded)
            {
                if(previous!=idx) Reveal((FrameworkElement)page, previous < idx ? 34 : -34, 0, 310, 0);
                if (idx == 0) RevealCover();
            }
            PositionTab(IsLoaded);

            if(idx==5 && refreshGraphics!=null)refreshGraphics();
            if (idx == 0) UpdateChecklist();
            if (idx == 2)
            {
                RefreshInstalledMods();
                RefreshExclusiveModStatus();
                if (_portwatchCatalog == null) LoadPortWatchMods("");
            }
            if (idx == 5)
            {
                RefreshBackupsList();
                LoadGitHubReleaseNotesAsync();
            }
            for (int i = 0; i < _navButtons.Count; i++)
            {
                bool active = i == idx;
                _navButtons[i].Background = Brushes.Transparent;
                _navButtons[i].Foreground = active ? TextMain : TextSub;
                _navButtons[i].Cursor=active ? System.Windows.Input.Cursors.SizeWE : System.Windows.Input.Cursors.Hand;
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
                edge.GradientStops.Add(new GradientStop(Ink(TextMain,190),0));
                edge.GradientStops.Add(new GradientStop(Ink(TextMain,43),.24));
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
                dc.DrawRectangle(sheen,null,new Rect(0,0,w,Math.Min(145,h)));
                dc.DrawRectangle(reflex,null,new Rect(0,Math.Max(0,h-128),w,Math.Min(128,h)));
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
                if(bannerName=="tab_friends.jpg") art.Viewbox=new Rect(0,0,1,.54);
                else if(bannerName=="tab_account.jpg") art.Viewbox=new Rect(0,0,1,.72);
                else if(bannerName=="tab_split.jpg") { art.Viewbox=new Rect(0,0,1,.83); art.Stretch=Stretch.Fill; }
                else if (!cover && customArt == null) art.Viewbox = new Rect(0, 0.1, 1, 0.58);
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
            stage.Children.Add(new Border {Background=new SolidColorBrush(Ink(BgCard,32)),IsHitTestVisible=false});
            var veil = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)190 : (byte)242), 0));
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)135 : (byte)228), cover ? 0.32 : 0.44));
            veil.GradientStops.Add(new GradientStop(Ink(BgWindow,cover ? (byte)0 : (byte)42), cover ? 0.56 : customArt==_duoArt ? 0.79 : 0.92));
            veil.Freeze();
            stage.Children.Add(new Border { Background = veil, Margin = new Thickness(-2), IsHitTestVisible = false });
            var dusk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            dusk.GradientStops.Add(new GradientStop(Ink(BgWindow,0), cover ? 0.72 : 0.12));
            dusk.GradientStops.Add(new GradientStop(Ink(BgWindow,customArt==_duoArt || (bannerName!=null && bannerName.StartsWith("tab_"))?(byte)70:(byte)165), 1));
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
            banner.MinHeight = 148;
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
            sp.Children.Add(new TextBlock { Text = subtitle, MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left,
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
                headRow.Children.Add(new Border { Child = MakeVectorIcon(iconKey, 22, Primary),
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                headRow.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.ExtraBold,
                    TextWrapping = TextWrapping.Wrap, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });
                stack.Children.Add(headRow);
            }
            stack.Children.Add(body);
            return new GlassCard
            {
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(24),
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
            return (text.Substring(0, 1) + text.Substring(1).ToLowerInvariant()).Replace("split screen", "Split Screen");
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
                case '⊞': icon = "split"; break;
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
            _joinConsole.SelectedIndex = _cfg.ConsoleProfile == "series-x" ? 1 : 0;
            _joinConsole.SelectionChanged += (s, e) =>
            {
                if (_syncingConsoleUi || _joinConsole.SelectedIndex < 0) return;
                string chosen = _joinConsole.SelectedIndex == 1 ? "series-x" : "series-s";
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
            addStep(s2, s2 ? (L.T("chk_s2_ok") + Path.GetFileName(forkExe)) : L.T("chk_s2_no"), L.T("chk_btn_go"), () => SelectPage(7));
            addStep(s3, s3 ? (L.T("chk_s3_ok") + StreamerPrivacyService.MaskUsername(_me.Username, sm)) : L.T("chk_s3_no"), L.T("chk_btn_go"), () => SelectPage(6));
            addStep(s4, isHosting ? L.T("chk_s4_host") : (s4 ? (L.T("net_host_addr") + ": " + StreamerPrivacyService.MaskIp(joinIpVal, sm)) : L.T("chk_s4_no")), L.T("chk_btn_go"), () => SelectPage(3));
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
            var instBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var btnAddMod = MakeButton(L.T("mods_add_file"), Primary, 200, 36);
            btnAddMod.Click += (s, e) => AddLocalModFile();
            var btnOpenMods = MakeButton(L.T("mods_open_dir"), BgInput, 165, 36);
            btnOpenMods.Margin = new Thickness(8, 0, 0, 0);
            btnOpenMods.Click += (s, e) => { try { Process.Start("explorer.exe", GetActiveModsDir()); } catch { } };
            var btnRefMods = MakeButton(L.T("mods_refresh"), BgInput, 120, 36);
            btnRefMods.Margin = new Thickness(8, 0, 0, 0);
            btnRefMods.Click += (s, e) => RefreshInstalledMods();
            instBtns.Children.Add(btnAddMod);
            instBtns.Children.Add(btnOpenMods);
            instBtns.Children.Add(btnRefMods);
            instWrap.Children.Add(instBtns);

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
            string pdir = Path.Combine(forkRoot, "plugins");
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

        private static int ExtractModsFromZip(string zipPath, string modsDir, List<string> extractedOut = null, string pluginsDir = null)
        {
            int modCount = 0;
            using (var za = ZipFile.OpenRead(zipPath))
            {
                // First check if archive actually contains at least one .dll or .asi mod file
                bool hasModBinary = false;
                bool hasAsi = false, hasDll = false;
                foreach (var e in za.Entries)
                {
                    string fn = Path.GetFileName(e.FullName);
                    if (!string.IsNullOrEmpty(fn))
                    {
                        if (fn.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) { hasModBinary = true; hasDll = true; }
                        else if (fn.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)) { hasModBinary = true; hasAsi = true; }
                    }
                }
                if (!hasModBinary) return 0;

                string asiTargetDir = !string.IsNullOrEmpty(pluginsDir) ? pluginsDir : modsDir;
                foreach (var e in za.Entries)
                {
                    string fn = Path.GetFileName(e.FullName);
                    if (string.IsNullOrEmpty(fn)) continue;
                    string low = fn.ToLowerInvariant();
                    if (low.EndsWith(".dll") || low.EndsWith(".asi") || low.EndsWith(".ini") || low.EndsWith(".json") || low.EndsWith(".toml"))
                    {
                        string destDir = low.EndsWith(".asi") || (hasAsi && !hasDll && !low.EndsWith(".dll")) ? asiTargetDir : modsDir;
                        Directory.CreateDirectory(destDir);
                        using (var es = e.Open())
                        using (var fs = File.Create(Path.Combine(destDir, fn)))
                            es.CopyTo(fs);
                        if (extractedOut != null) extractedOut.Add(fn);
                        if (low.EndsWith(".dll") || low.EndsWith(".asi")) modCount++;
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

                // BOTTOM: Full-width compact Install button
                string forge = g("forge").ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(repo))
                {
                    var btnInst = new Button
                    {
                        Content = ActionCaption(L.T("mods_install")),
                        Height = 30,
                        Background = BgInput,
                        Foreground = TextMain,
                        FontSize = 12,
                        FontWeight = FontWeights.Normal,
                        Margin = new Thickness(12, 0, 12, 12)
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
                            InstallModFromUrlOrRepo(repo, name, pwUrl);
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
                            int n = ExtractModsFromZip(tmp, mdir, manifestFiles);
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
                            File.Copy(tmp, Path.Combine(mdir, fn), true);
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
            new[] { "new_year_2026",   "❄ Новогодняя (временно)", "#DC2626", "#16A34A" },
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
                        Text = "❄ Новогоднее оформление (временно)",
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
            btnBack.Click += (s, e) => SelectPage(5);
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
            var form = new StackPanel();
            _setFork = MakeTextBox(_cfg.VodkaDir, 360);
            _setFork.LostFocus += (s, e) => { _cfg.VodkaDir = (_setFork.Text ?? "").Trim(); SaveConfig(); };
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
                    }
                }
            };
            var forkRow = WithAction(_setFork, btnBrowseFork);


            var forkAutoBtns = new WrapPanel { Margin = new Thickness(176, 0, 0, 10) };
            var btnFindVodkaCont = MakeButton(GT("Найти VODKA Continued", "Find VODKA Continued", "Знайти VODKA Continued"), Primary, 200, 32);
            btnFindVodkaCont.Foreground = BgSidebar;
            btnFindVodkaCont.Margin = new Thickness(0, 0, 8, 6);
            btnFindVodkaCont.Click += (s, e) =>
            {
                string f = AutoDetectVodkaContinued();
                if (!string.IsNullOrEmpty(f))
                {
                    _setFork.Text = f; _cfg.VodkaDir = f; SaveConfig();
                    if (reloadVideo != null) reloadVideo();
                    RefreshInstalledMods();
                    _setMsg.Foreground = AccentGreen;
                    _setMsg.Text = "VODKA Continued: " + f;
                }
                else
                {
                    _setMsg.Foreground = AccentCoral;
                    _setMsg.Text = "vodka-continued.exe не найдена автоматически.";
                }
            };
            var btnFindVodka = MakeButton(L.T("set_find_vodka"), BgInput, 155, 32);
            btnFindVodka.Margin = new Thickness(0, 0, 8, 6);
            btnFindVodka.Click += (s, e) =>
            {
                string f = AutoDetectVodka();
                if (!string.IsNullOrEmpty(f)) { _setFork.Text = f; _cfg.VodkaDir = f; SaveConfig(); if(reloadVideo!=null)reloadVideo(); _setMsg.Foreground = AccentGreen; _setMsg.Text = "VODKA: " + f; }
                else { _setMsg.Foreground = AccentCoral; _setMsg.Text = "vodka.exe не найдена автоматически."; }
            };
            var btnFindLarp = MakeButton(L.T("set_find_larp"), BgInput, 165, 32);
            btnFindLarp.Margin = new Thickness(0, 0, 8, 6);
            btnFindLarp.Click += (s, e) =>
            {
                string f = AutoDetectLarpcity();
                if (!string.IsNullOrEmpty(f)) { _setFork.Text = f; _cfg.VodkaDir = f; SaveConfig(); if(reloadVideo!=null)reloadVideo(); _setMsg.Foreground = AccentGreen; _setMsg.Text = "Larpcity: " + f; }
                else { _setMsg.Foreground = AccentCoral; _setMsg.Text = "larp.exe не найдена автоматически."; }
            };
            forkAutoBtns.Children.Add(btnFindVodkaCont);
            forkAutoBtns.Children.Add(btnFindVodka);
            forkAutoBtns.Children.Add(btnFindLarp);

            var newForksRow = new WrapPanel { Margin = new Thickness(176, 0, 0, 12) };
            Action<string, string, Func<string>> addNewForkChip = (label, repoUrl, detector) =>
            {
                double width = newForksRow.Children.Count == 0 ? 155 : 165;
                var chip = new Grid { Width=width, Height=32, Margin=new Thickness(0,0,8,6) };
                var btnDetect = MakeButton(label,BgInput,width,32);
                btnDetect.Padding = new Thickness(10,0,34,0);
                btnDetect.Click += (s, e) =>
                {
                    string f = detector();
                    if (!string.IsNullOrEmpty(f))
                    {
                        _setFork.Text = f; _cfg.VodkaDir = f; SaveConfig(); if(reloadVideo!=null)reloadVideo();
                        _setMsg.Foreground = AccentGreen;
                        _setMsg.Text = label + ": " + f;
                    }
                    else
                    {
                        _setMsg.Foreground = AccentWarn;
                        _setMsg.Text = label + " не найден на ПК — нажмите «↗» чтобы открыть страницу форка в Radicle.";
                    }
                };
                var btnOpen = new Button
                {
                    Content = "↗",
                    ToolTip = "Открыть репозиторий на Radicle",
                    Tag = "GlassNav", Background = Brushes.Transparent,
                    Foreground = TextMain, Width=34, HorizontalAlignment=HorizontalAlignment.Right,
                    BorderThickness = new Thickness(0),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Padding = new Thickness(5, 0, 3, 0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                btnOpen.Click += (s, e) => { try { Process.Start(new ProcessStartInfo { FileName = repoUrl, UseShellExecute = true }); } catch { } };
                chip.Children.Add(btnDetect);
                chip.Children.Add(new Border { Width=1, Height=14, Background=BorderCol, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,0,34,0), IsHitTestVisible=false });
                chip.Children.Add(btnOpen);
                newForksRow.Children.Add(chip);
            };
            addNewForkChip("VIctory Bogdy", VictoryBogdyRadicleUrl, AutoDetectVictoryBogdy);
            addNewForkChip("PengVIn", PengVInRadicleUrl, AutoDetectPengVIn);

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


            _setLang = new ComboBox { Width = 220, Height = 36 };
            _setLang.Items.Add("Русский (RU)");
            _setLang.Items.Add("English (EN)");
            _setLang.Items.Add("Українська (UA)");
            _setLang.SelectedIndex = L.Lang == "en" ? 1 : (L.Lang == "uk" ? 2 : 0);
            _setLang.SelectionChanged += (s, e) =>
            {
                string code = _setLang.SelectedIndex == 1 ? "en" : (_setLang.SelectedIndex == 2 ? "uk" : "ru");
                SwitchLanguage(code);
            };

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
            form.Children.Add(newForksRow);
            form.Children.Add(FieldRow(L.T("set_game_dir"), gameRow));
            form.Children.Add(FieldRow(L.T("set_launcher_dir"), launcherDirRow));
            form.Children.Add(Fields(Field(L.T("set_lang"), _setLang, 1), Field(L.T("set_hub"), _setHub, 1)));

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

            outer.Children.Add(BuildStreamerModeCard());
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
            foreach (var e in sorted)
            {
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
            if (_me == null || !_me.Ok) SelectPage(6);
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
            if (_navLabels.Count > 5)
                _navLabels[5].Text = _me.IncomingRequests.Count > 0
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
            string ghDirect = "https://github.com/" + DefaultUpdateRepo + "/releases/download/VIsion/VIsion-Setup.exe";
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
                    string manifestUrl = "https://github.com/" + repoSlug.Trim('/') + "/releases/download/VIsion/update-manifest.json?t=" + DateTime.UtcNow.Ticks;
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
                                string directExeUrl = "https://github.com/" + repoSlug.Trim('/') + "/releases/download/VIsion/VIsion.exe";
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
                            string batPath = Path.Combine(_dataDir, "apply-update.cmd");
                            string targetExe = finalTargetExe;
                            string cleanOld = !string.Equals(curExe, targetExe, StringComparison.OrdinalIgnoreCase)
                                ? ("del /f /q \"" + curExe + "\" >nul 2>&1\r\n")
                                : "";
                            string bat = "@echo off\r\n" +
                                         "ping 127.0.0.1 -n 2 >nul\r\n" +
                                         "move /y \"" + newExe + "\" \"" + targetExe + "\" >nul\r\n" +
                                         cleanOld +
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

        // ---- PAGE 6: SPLIT SCREEN (FRIENDZONE CO-OP LAUNCHER) ----
        private const string FriendzoneReleasesUrl = "https://github.com/Galacticlink/Friendzone/releases";

        private static string ResolveShortcutTarget(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return path;
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
                string target = sc != null ? (string)sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null) : "";
                if (!string.IsNullOrWhiteSpace(target) && File.Exists(target)) return target;
            }
            catch { }
            return path;
        }

        private string DetectFriendzonePath()
        {
            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(_cfg.FriendzonePath))
                candidates.Add(_cfg.FriendzonePath.Trim());
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Friendzone", "Friendzone.exe"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Friendzone.lnk"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Friendzone.exe"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Friendzone.exe"));
            candidates.Add(Path.Combine(_rootDir, "Friendzone", "Friendzone.exe"));

            foreach (string raw in candidates)
            {
                if (string.IsNullOrWhiteSpace(raw) || !File.Exists(raw)) continue;
                string resolved = ResolveShortcutTarget(raw);
                if (!string.IsNullOrWhiteSpace(resolved) && File.Exists(resolved)) return resolved;
                return raw;
            }
            return _cfg.FriendzonePath ?? "";
        }

        private UIElement BuildSplitScreenTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(
                "Split Screen (Friendzone)",
                "Локальный кооператив и разделённый экран GTA VI через лаунчер Friendzone.",
                "tab_split.jpg"));

            string detected = DetectFriendzonePath();
            if (!string.IsNullOrWhiteSpace(detected) && string.IsNullOrWhiteSpace(_cfg.FriendzonePath))
            {
                _cfg.FriendzonePath = detected;
                SaveConfig();
            }

            // Main launch & path card
            var body = new StackPanel();

            var topStatus = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            var badgeBorder = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _fzVersionBadge = new TextBlock { Text = "Проверка Friendzone...", Foreground = TextSub, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            badgeBorder.Child = _fzVersionBadge;
            topStatus.Children.Add(badgeBorder);

            _fzReadyText = new TextBlock
            {
                Text = "",
                Foreground = TextSub,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            topStatus.Children.Add(_fzReadyText);
            body.Children.Add(topStatus);

            // Path picker row
            var pathLbl = new TextBlock { Text = "Путь к Friendzone.exe (или ярлыку Friendzone.lnk):", Foreground = TextSub, FontSize = 12.5, Margin = new Thickness(0, 0, 0, 6) };
            body.Children.Add(pathLbl);

            _fzPathBox = MakeTextBox(detected);
            _fzPathBox.Width = double.NaN;
            _fzPathBox.Height = 36;
            _fzPathBox.LostFocus += (s, e) =>
            {
                string val = ResolveShortcutTarget((_fzPathBox.Text ?? "").Trim().Trim('"'));
                _fzPathBox.Text = val;
                _cfg.FriendzonePath = val;
                SaveConfig();
                RefreshFriendzoneStatus();
            };

            var btnBrowse = MakeButton("Обзор...", BgInput, 108, 36);
            btnBrowse.Margin = new Thickness(8, 0, 0, 0);
            btnBrowse.Click += (s, e) =>
            {
                var ofd = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Выберите Friendzone.exe или ярлык Friendzone.lnk",
                    Filter = "Friendzone (Friendzone.exe;*.lnk)|Friendzone.exe;*.exe;*.lnk|Все файлы|*.*"
                };
                string initDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Friendzone");
                if (Directory.Exists(initDir)) ofd.InitialDirectory = initDir;
                if (ofd.ShowDialog() == true)
                {
                    string picked = ResolveShortcutTarget(ofd.FileName);
                    _fzPathBox.Text = picked;
                    _cfg.FriendzonePath = picked;
                    SaveConfig();
                    RefreshFriendzoneStatus();
                }
            };

            var btnRefresh = MakeButton("Проверить", BgInput, 114, 36);
            btnRefresh.Margin = new Thickness(8, 0, 0, 0);
            btnRefresh.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_fzPathBox.Text) || !File.Exists(_fzPathBox.Text.Trim()))
                {
                    string auto = DetectFriendzonePath();
                    if (!string.IsNullOrWhiteSpace(auto))
                    {
                        _fzPathBox.Text = auto;
                        _cfg.FriendzonePath = auto;
                        SaveConfig();
                    }
                }
                RefreshFriendzoneStatus();
            };

            var pathRow = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_fzPathBox, 0);
            Grid.SetColumn(btnBrowse, 1);
            Grid.SetColumn(btnRefresh, 2);
            pathRow.Children.Add(_fzPathBox);
            pathRow.Children.Add(btnBrowse);
            pathRow.Children.Add(btnRefresh);
            body.Children.Add(pathRow);

            // Action buttons
            var btns = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            _fzLaunchBtn = MakeButton("▶  Запустить Split Screen (Friendzone)", Primary, 290, 44);
            _fzLaunchBtn.FontSize = 14;
            _fzLaunchBtn.Margin = new Thickness(0, 0, 10, 8);
            _fzLaunchBtn.Click += (s, e) => LaunchFriendzoneSplitScreen();
            btns.Children.Add(_fzLaunchBtn);

            _fzFolderBtn = MakeButton("Открыть папку", BgInput, 148, 44);
            _fzFolderBtn.Margin = new Thickness(0, 0, 10, 8);
            _fzFolderBtn.Click += (s, e) =>
            {
                string p = ResolveShortcutTarget((_fzPathBox.Text ?? "").Trim().Trim('"'));
                string dir = !string.IsNullOrWhiteSpace(p) && File.Exists(p) ? Path.GetDirectoryName(p) : "";
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                {
                    try { Process.Start("explorer.exe", dir); } catch { }
                }
            };
            btns.Children.Add(_fzFolderBtn);

            _fzBindingsBtn = MakeButton("Настройки клавиш", BgInput, 164, 44);
            _fzBindingsBtn.Margin = new Thickness(0, 0, 10, 8);
            _fzBindingsBtn.Click += (s, e) =>
            {
                string p = ResolveShortcutTarget((_fzPathBox.Text ?? "").Trim().Trim('"'));
                string dir = !string.IsNullOrWhiteSpace(p) && File.Exists(p) ? Path.GetDirectoryName(p) : "";
                string ini = !string.IsNullOrWhiteSpace(dir) ? Path.Combine(dir, "bindings.ini") : "";
                if (File.Exists(ini))
                {
                    try { Process.Start(new ProcessStartInfo { FileName = ini, UseShellExecute = true }); } catch { }
                }
            };
            btns.Children.Add(_fzBindingsBtn);

            _fzDownloadBtn = MakeButton("Скачать Friendzone", BgInput, 178, 44);
            _fzDownloadBtn.Margin = new Thickness(0, 0, 0, 8);
            _fzDownloadBtn.Click += (s, e) => DownloadFriendzoneAsync();
            btns.Children.Add(_fzDownloadBtn);

            body.Children.Add(btns);

            _splitStatus = new TextBlock
            {
                Style = (Style)FindResource("Feedback"),
                Text = "",
                Foreground = TextSub,
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            body.Children.Add(_splitStatus);

            outer.Children.Add(MakeCard("Запуск Split Screen через Friendzone", body, "split"));

            // Guide card
            var guide = new StackPanel();
            guide.Children.Add(new TextBlock
            {
                Text = "1. Нажмите «Запустить Split Screen (Friendzone)» выше — откроется лаунчер Friendzone, в нём нажмите Play.",
                Foreground = TextSub, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
            guide.Children.Add(new TextBlock
            {
                Text = "2. В самой игре нажмите F5 (или RB + D-pad влево на геймпаде), чтобы открыть меню Friendzone.",
                Foreground = TextSub, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
            guide.Children.Add(new TextBlock
            {
                Text = "3. Выберите Co-op → Start Co-op, после чего второй игрок нажимает Cross / A на втором геймпаде.",
                Foreground = TextSub, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
            });
            guide.Children.Add(new TextBlock
            {
                Text = "• Сохранения хранятся в %LOCALAPPDATA%\\larp\\data (Friendzone автоматически делает резервные копии в папке save-backups). Режим работает в офлайн-сюжете.",
                Foreground = TextMuted, FontSize = 12, TextWrapping = TextWrapping.Wrap
            });
            outer.Children.Add(MakeCard("Как играть в Split Screen (Friendzone)", guide, "friends"));

            RefreshFriendzoneStatus();
            return outer;
        }

        private void RefreshFriendzoneStatus()
        {
            if (_fzPathBox == null || _fzVersionBadge == null || _fzReadyText == null) return;
            string p = ResolveShortcutTarget((_fzPathBox.Text ?? "").Trim().Trim('"'));
            bool exists = !string.IsNullOrWhiteSpace(p) && File.Exists(p);
            if (!exists)
            {
                _fzVersionBadge.Text = "● Friendzone не найден";
                _fzVersionBadge.Foreground = AccentCoral;
                _fzReadyText.Text = "Укажите путь к Friendzone.exe или скачайте его по кнопке ниже.";
                _fzReadyText.Foreground = TextSub;
                if (_fzFolderBtn != null) _fzFolderBtn.IsEnabled = false;
                if (_fzBindingsBtn != null) _fzBindingsBtn.IsEnabled = false;
                return;
            }

            string dir = Path.GetDirectoryName(p) ?? "";
            string verFile = Path.Combine(dir, "friendzone-version.txt");
            string ver = "";
            try { if (File.Exists(verFile)) ver = File.ReadAllText(verFile).Trim(); } catch { }
            bool hasVodka = File.Exists(Path.Combine(dir, "vodka-continued.exe")) || File.Exists(Path.Combine(dir, "vodka.exe"));
            bool hasMod = File.Exists(Path.Combine(dir, "mods", "ViceHookBoot.dll"));
            bool hasBindings = File.Exists(Path.Combine(dir, "bindings.ini"));

            _fzVersionBadge.Text = "● Friendzone" + (!string.IsNullOrEmpty(ver) ? (" v" + ver) : "");
            _fzVersionBadge.Foreground = AccentGreen;

            if (hasVodka && hasMod)
            {
                _fzReadyText.Text = "Готов к запуску (Vodka + ViceHookBoot установлены).";
                _fzReadyText.Foreground = AccentGreen;
            }
            else
            {
                _fzReadyText.Text = "Лаунчер найден. Откройте Friendzone и нажмите Install для доустановки файлов.";
                _fzReadyText.Foreground = AccentWarn;
            }

            if (_fzFolderBtn != null) _fzFolderBtn.IsEnabled = Directory.Exists(dir);
            if (_fzBindingsBtn != null) _fzBindingsBtn.IsEnabled = hasBindings;
        }

        private void DownloadFriendzoneAsync()
        {
            if (_fzDownloading) return;
            _fzDownloading = true;
            if (_fzDownloadBtn != null)
            {
                _fzDownloadBtn.IsEnabled = false;
                _fzDownloadBtn.Content = ActionCaption("Загрузка...");
            }
            if (_splitStatus != null)
            {
                _splitStatus.Foreground = AccentWarn;
                _splitStatus.Text = "Поиск последней версии Friendzone на GitHub...";
            }

            string targetDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Friendzone");
            string targetExe = Path.Combine(targetDir, "Friendzone.exe");
            string tmpPath = targetExe + ".part";

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                string tagVer = "";
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    ServicePointManager.Expect100Continue = false;

                    string dlUrl = "https://github.com/Galacticlink/Friendzone/releases/latest/download/Friendzone.exe";
                    // Try GitHub Releases API to grab exact latest Friendzone.exe asset URL & version tag
                    try
                    {
                        var apiReq = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/Galacticlink/Friendzone/releases/latest");
                        apiReq.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                        apiReq.Timeout = 10000;
                        apiReq.ReadWriteTimeout = 10000;
                        using (var apiResp = (HttpWebResponse)apiReq.GetResponse())
                        using (var sr = new StreamReader(apiResp.GetResponseStream(), Encoding.UTF8))
                        {
                            var rel = _json.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                            if (rel != null)
                            {
                                if (rel.ContainsKey("tag_name") && rel["tag_name"] != null)
                                    tagVer = rel["tag_name"].ToString().Trim();
                                if (rel.ContainsKey("assets") && rel["assets"] is System.Collections.IEnumerable)
                                {
                                    foreach (var a in (System.Collections.IEnumerable)rel["assets"])
                                    {
                                        var ad = a as Dictionary<string, object>;
                                        if (ad == null) continue;
                                        string aname = ad.ContainsKey("name") && ad["name"] != null ? ad["name"].ToString() : "";
                                        string adl = ad.ContainsKey("browser_download_url") && ad["browser_download_url"] != null ? ad["browser_download_url"].ToString() : "";
                                        if (string.Equals(aname, "Friendzone.exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(adl))
                                        { dlUrl = adl; break; }
                                    }
                                }
                            }
                        }
                    }
                    catch { }

                    Directory.CreateDirectory(targetDir);
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (_splitStatus != null)
                        {
                            _splitStatus.Foreground = AccentWarn;
                            _splitStatus.Text = "Скачивание Friendzone" + (!string.IsNullOrEmpty(tagVer) ? (" " + tagVer) : "") + "...";
                        }
                    }));

                    var req = (HttpWebRequest)WebRequest.Create(dlUrl);
                    req.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                    req.AllowAutoRedirect = true;
                    req.AutomaticDecompression = DecompressionMethods.None;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 60000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var rs = resp.GetResponseStream())
                    using (var fs = File.Create(tmpPath))
                    {
                        long totalBytes = resp.ContentLength;
                        long readBytes = 0;
                        byte[] buf = new byte[32768];
                        int n;
                        int lastTick = Environment.TickCount;
                        while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                        {
                            fs.Write(buf, 0, n);
                            readBytes += n;
                            int nowTick = Environment.TickCount;
                            if (unchecked(nowTick - lastTick) >= 200)
                            {
                                lastTick = nowTick;
                                long rSnap = readBytes;
                                long tSnap = totalBytes;
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (_splitStatus == null) return;
                                    double rMb = rSnap / 1048576.0;
                                    if (tSnap > 0)
                                    {
                                        double tMb = tSnap / 1048576.0;
                                        _splitStatus.Text = string.Format(
                                            System.Globalization.CultureInfo.InvariantCulture,
                                            "Скачивание Friendzone{0}: {1:0.0} / {2:0.0} МБ",
                                            !string.IsNullOrEmpty(tagVer) ? (" " + tagVer) : "", rMb, tMb);
                                    }
                                    else
                                    {
                                        _splitStatus.Text = string.Format(
                                            System.Globalization.CultureInfo.InvariantCulture,
                                            "Скачивание Friendzone{0}: {1:0.0} МБ",
                                            !string.IsNullOrEmpty(tagVer) ? (" " + tagVer) : "", rMb);
                                    }
                                }));
                            }
                        }
                    }

                    // Validate PE header ("MZ")
                    var fi = new FileInfo(tmpPath);
                    if (!fi.Exists || fi.Length < 65536)
                        throw new Exception("Скачанный файл повреждён или слишком мал.");
                    byte[] magic = new byte[2];
                    using (var fs = File.OpenRead(tmpPath)) fs.Read(magic, 0, 2);
                    if (magic[0] != 0x4D || magic[1] != 0x5A)
                        throw new Exception("Скачанный файл не является исполняемым (.exe).");

                    // Replace target Friendzone.exe atomically
                    if (File.Exists(targetExe)) File.Delete(targetExe);
                    File.Move(tmpPath, targetExe);
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _fzDownloading = false;
                    if (_fzDownloadBtn != null)
                    {
                        _fzDownloadBtn.IsEnabled = true;
                        _fzDownloadBtn.Content = ActionCaption("Скачать Friendzone");
                    }
                    if (err != null)
                    {
                        if (_splitStatus != null)
                        {
                            _splitStatus.Foreground = AccentCoral;
                            _splitStatus.Text = "Ошибка скачивания Friendzone: " + err;
                        }
                        return;
                    }

                    _cfg.FriendzonePath = targetExe;
                    if (_fzPathBox != null) _fzPathBox.Text = targetExe;
                    SaveConfig();
                    RefreshFriendzoneStatus();
                    if (_splitStatus != null)
                    {
                        _splitStatus.Foreground = AccentGreen;
                        _splitStatus.Text = "Friendzone" + (!string.IsNullOrEmpty(tagVer) ? (" " + tagVer) : "") + " скачан в " + targetExe + "! Нажмите «Запустить Split Screen (Friendzone)».";
                    }
                }));
            });
        }

        private void LaunchFriendzoneSplitScreen()
        {
            if (_fzDownloading) return;

            string raw = (_fzPathBox != null ? _fzPathBox.Text : (_cfg.FriendzonePath ?? "")).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(raw) || !File.Exists(raw))
                raw = DetectFriendzonePath();

            string exe = ResolveShortcutTarget(raw);
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
            {
                _cfg.FriendzonePath = exe;
                if (_fzPathBox != null) _fzPathBox.Text = exe;
                SaveConfig();
                StartFriendzoneLauncherExe(exe);
                return;
            }

            // Friendzone.exe not installed yet — download it automatically and launch immediately
            _fzDownloading = true;
            if (_fzLaunchBtn != null)
            {
                _fzLaunchBtn.IsEnabled = false;
                _fzLaunchBtn.Content = ActionCaption("Загрузка Friendzone...");
            }
            _splitStatus.Foreground = AccentWarn;
            _splitStatus.Text = "Friendzone.exe не найден — скачиваю последнюю версию с GitHub...";

            string targetDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Friendzone");
            string targetExe = Path.Combine(targetDir, "Friendzone.exe");
            string tmpPath = targetExe + ".part";

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    ServicePointManager.Expect100Continue = false;
                    string dlUrl = "https://github.com/Galacticlink/Friendzone/releases/latest/download/Friendzone.exe";
                    Directory.CreateDirectory(targetDir);
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }

                    var req = (HttpWebRequest)WebRequest.Create(dlUrl);
                    req.UserAgent = "ReVIved-Radmin-Launcher/" + SocialService.AppVersion;
                    req.AllowAutoRedirect = true;
                    req.AutomaticDecompression = DecompressionMethods.None;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 60000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var rs = resp.GetResponseStream())
                    using (var fs = File.Create(tmpPath))
                    {
                        long totalBytes = resp.ContentLength;
                        long readBytes = 0;
                        byte[] buf = new byte[32768];
                        int n;
                        int lastTick = Environment.TickCount;
                        while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                        {
                            fs.Write(buf, 0, n);
                            readBytes += n;
                            int nowTick = Environment.TickCount;
                            if (unchecked(nowTick - lastTick) >= 200)
                            {
                                lastTick = nowTick;
                                long rSnap = readBytes;
                                long tSnap = totalBytes;
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (_splitStatus == null) return;
                                    double rMb = rSnap / 1048576.0;
                                    if (tSnap > 0)
                                        _splitStatus.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                            "Скачивание Friendzone.exe: {0:0.0} / {1:0.0} МБ", rMb, tSnap / 1048576.0);
                                    else
                                        _splitStatus.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                            "Скачивание Friendzone.exe: {0:0.0} МБ", rMb);
                                }));
                            }
                        }
                    }

                    var fi = new FileInfo(tmpPath);
                    if (!fi.Exists || fi.Length < 65536)
                        throw new Exception("Скачанный файл повреждён или слишком мал.");
                    byte[] magic = new byte[2];
                    using (var fs = File.OpenRead(tmpPath)) fs.Read(magic, 0, 2);
                    if (magic[0] != 0x4D || magic[1] != 0x5A)
                        throw new Exception("Скачанный файл не является исполняемым (.exe).");

                    if (File.Exists(targetExe)) File.Delete(targetExe);
                    File.Move(tmpPath, targetExe);
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _fzDownloading = false;
                    if (_fzLaunchBtn != null)
                    {
                        _fzLaunchBtn.IsEnabled = true;
                        _fzLaunchBtn.Content = ActionCaption("▶  Запустить Split Screen (Friendzone)");
                    }
                    if (err != null)
                    {
                        _splitStatus.Foreground = AccentCoral;
                        _splitStatus.Text = "Ошибка скачивания Friendzone: " + err;
                        return;
                    }
                    _cfg.FriendzonePath = targetExe;
                    if (_fzPathBox != null) _fzPathBox.Text = targetExe;
                    SaveConfig();
                    RefreshFriendzoneStatus();
                    StartFriendzoneLauncherExe(targetExe);
                }));
            });
        }

        private void StartFriendzoneLauncherExe(string exe){
            if(preparing)return;
            string data=Path.Combine(Path.GetDirectoryName(exe),"data");
            if(!Directory.Exists(data))data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),@"Friendzone-Vodka-working\data");
            preparing=true;
            Work(()=>Backup(data),()=>{preparing=false;StartFriendzoneReady(exe);},()=>preparing=false);
        }
        private void StartFriendzoneReady(string exe)
        {
            try
            {
                var running = Process.GetProcessesByName("Friendzone");
                if (running != null && running.Length > 0)
                {
                    try
                    {
                        IntPtr hwnd = running[0].MainWindowHandle;
                        if (hwnd != IntPtr.Zero)
                        {
                            ShowWindow(hwnd, 9); // SW_RESTORE
                            SetForegroundWindow(hwnd);
                        }
                    }
                    catch { }
                    _splitStatus.Foreground = AccentGreen;
                    _splitStatus.Text = "Friendzone уже запущен — окно выведено на передний план.";
                    return;
                }

                string dir = Path.GetDirectoryName(exe) ?? "";
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Directory.Exists(dir) ? dir : Environment.CurrentDirectory,
                    UseShellExecute = true
                });
                _splitStatus.Foreground = AccentGreen;
                _splitStatus.Text = "Friendzone запущен! Нажмите Play в окне Friendzone, затем F5 в игре → Co-op → Start Co-op.";
                RefreshFriendzoneStatus();
            }
            catch (Exception ex)
            {
                _splitStatus.Foreground = AccentCoral;
                _splitStatus.Text = "Ошибка запуска Friendzone: " + ex.Message;
            }
        }

        private static string IndexToCharCode(int idx) { return idx == 1 ? "lucia" : (idx == 2 ? "auto" : "jason"); }
        private static string IndexToDevCode(int idx) { return idx == 1 ? "pad0" : (idx == 2 ? "pad1" : (idx == 3 ? "pad2" : (idx == 4 ? "pad3" : "mnk"))); }

        private void ReadSplitProfilesFromUi()
        {
            Func<TextBox, ComboBox, ComboBox, TextBox, TextBox, int, SplitControlProfile> readOne = (nb, cb, db, kb, bb, num) =>
            {
                var p = new SplitControlProfile
                {
                    PlayerName = (nb != null && !string.IsNullOrWhiteSpace(nb.Text)) ? nb.Text.Trim() : ("Player" + num),
                    Character = IndexToCharCode(cb != null ? cb.SelectedIndex : (num == 1 ? 0 : 1)),
                    Device = IndexToDevCode(db != null ? db.SelectedIndex : (num == 1 ? 0 : 1)),
                    BindingsFile = bb != null ? (bb.Text ?? "").Trim() : ""
                };
                string rawKeys = kb != null ? (kb.Text ?? "") : "";
                var parts = rawKeys.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries);
                p.MenuKey = parts.Length > 0 ? parts[0].Trim() : (num == 1 ? "F8" : "F9");
                p.PlayerListKey = parts.Length > 1 ? parts[1].Trim() : (num == 1 ? "Z" : "Tab");
                p.ChatKey = parts.Length > 2 ? parts[2].Trim() : (num == 1 ? "T" : "Y");
                return p;
            };
            _cfg.SplitP1Control = readOne(_splitP1Name, _splitP1Char, _splitP1Dev, _splitP1Keys, _splitP1Bind, 1);
            _cfg.SplitP2Control = readOne(_splitP2Name, _splitP2Char, _splitP2Dev, _splitP2Keys, _splitP2Bind, 2);
            if (string.Equals(_cfg.SplitP1Control.PlayerName, _cfg.SplitP2Control.PlayerName, StringComparison.OrdinalIgnoreCase))
                _cfg.SplitP2Control.PlayerName += "_2";
        }

        private void RefreshSplitSnapshotsList()
        {
            if (_splitSnapBox == null) return;
            _splitSnapshots = SplitScreenHelper.ListCoopSnapshots(_dataDir);
            _splitSnapBox.Items.Clear();
            if (_splitSnapshots.Count == 0)
            {
                _splitSnapBox.Items.Add("(точек восстановления пока нет)");
                _splitSnapBox.SelectedIndex = 0;
                return;
            }
            foreach (var s in _splitSnapshots)
                _splitSnapBox.Items.Add(s.Name + " (" + s.FileCount + " ф.)");
            _splitSnapBox.SelectedIndex = 0;
        }

        private void RestoreSelectedSplitSnapshot()
        {
            if (_splitSnapshots == null || _splitSnapshots.Count == 0 || _splitSnapBox == null || _splitSnapBox.SelectedIndex < 0 || _splitSnapBox.SelectedIndex >= _splitSnapshots.Count)
                return;
            var snap = _splitSnapshots[_splitSnapBox.SelectedIndex];
            var confirm = MessageBox.Show(
                "Восстановить общий прогресс Split Screen из точки «" + snap.Name + "»?\n\n" +
                "• Текущее состояние кооп-сейва предварительно сохранится в отдельную резервную точку.\n" +
                "• Ваше основное одиночное сохранение GTA VI затронуто не будет.",
                "Восстановление общего прогресса", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            bool ok = SplitScreenHelper.RestoreCoopSnapshot(_dataDir, snap.FullPath);
            RefreshSplitSnapshotsList();
            RunSplitDiagnosticsAsync();
            if (_splitStatus != null)
            {
                _splitStatus.Foreground = ok ? AccentGreen : AccentCoral;
                _splitStatus.Text = ok ? ("Общий прогресс восстановлен из точки «" + snap.Name + "».") : "Не удалось восстановить точку сохранения.";
            }
        }

        private void ImportSoloIntoCoopSave()
        {
            var confirm = MessageBox.Show(
                "Скопировать прогресс из вашего основного одиночного сохранения в совместную сессию Split Screen?\n\n" +
                "• Основное сохранение НЕ изменяется.\n" +
                "• Предыдущий кооп-прогресс предварительно сохранится в точку восстановления.",
                "Импорт сохранения в Split Screen", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            string p1Out, p2Out;
            SplitScreenHelper.PrepareCoopSaveDirs(_dataDir, ResolveActiveDataDir(), true, out p1Out, out p2Out);
            RefreshSplitSnapshotsList();
            RunSplitDiagnosticsAsync();
            if (_splitStatus != null)
            {
                _splitStatus.Foreground = AccentGreen;
                _splitStatus.Text = "Основной сейв скопирован в изолированную кооп-сессию (оригинал не изменён).";
            }
        }

        private void RunSplitDiagnosticsAsync()
        {
            if (_splitDiagPanel == null) return;
            ReadSplitProfilesFromUi();
            var p1 = _cfg.SplitP1Control;
            var p2 = _cfg.SplitP2Control;
            string forkDir = _setFork != null ? (_setFork.Text ?? "").Trim() : (_cfg.VodkaDir ?? "");
            string gameDir = _setGame != null ? (_setGame.Text ?? "").Trim() : (_cfg.GameDir ?? "");
            bool srvRunning = _splitServerProc != null && !_splitServerProc.HasExited;
            int srvPort = _splitServerPortNum;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                var items = SplitScreenHelper.RunSplitDiagnostics(forkDir, gameDir, _rootDir, _dataDir, p1, p2, srvRunning, srvPort);
                Dispatcher.BeginInvoke(new Action(() => RenderSplitDiagnostics(items)));
            });
        }

        private void RenderSplitDiagnostics(List<DiagnosticItem> items)
        {
            if (_splitDiagPanel == null) return;
            _splitDiagPanel.Children.Clear();
            int okCnt = 0, warnCnt = 0, errCnt = 0;
            foreach (var it in items)
            {
                Brush badgeFg; string badgeText;
                if (it.Status == DiagnosticStatus.Ok) { badgeFg = AccentGreen; badgeText = L.T("diag_st_ok"); okCnt++; }
                else if (it.Status == DiagnosticStatus.Warning) { badgeFg = AccentWarn; badgeText = L.T("diag_st_warn"); warnCnt++; }
                else if (it.Status == DiagnosticStatus.Error) { badgeFg = AccentCoral; badgeText = L.T("diag_st_err"); errCnt++; }
                else { badgeFg = TextMuted; badgeText = L.T("diag_st_unk"); }

                var box = new Border { Background = BgInput, CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6) };
                var sp = new StackPanel();
                var top = new DockPanel();
                var badge = new Border
                {
                    Background = BgCard, BorderBrush = badgeFg, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = badgeText, Foreground = badgeFg, FontSize = 11, FontWeight = FontWeights.SemiBold }
                };
                DockPanel.SetDock(badge, Dock.Right);
                top.Children.Add(badge);
                top.Children.Add(new TextBlock { Text = it.Name + " — " + it.Summary, Foreground = TextMain, FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                sp.Children.Add(top);
                if (!string.IsNullOrWhiteSpace(it.Reason))
                    sp.Children.Add(new TextBlock { Text = it.Reason, Foreground = TextSub, FontSize = 11, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(it.Hint))
                    sp.Children.Add(new TextBlock { Text = L.T("diag_hint_lbl") + it.Hint, Foreground = badgeFg, FontSize = 11, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
                box.Child = sp;
                _splitDiagPanel.Children.Add(box);
            }
            if (_splitDiagSummary != null)
            {
                _splitDiagSummary.Foreground = errCnt > 0 ? AccentCoral : (warnCnt > 0 ? AccentWarn : AccentGreen);
                _splitDiagSummary.Text = "OK: " + okCnt + " • Внимание: " + warnCnt + " • Ошибки: " + errCnt;
            }
        }

        private void GetSplitRects(int layoutMode, out System.Drawing.Rectangle r1, out System.Drawing.Rectangle r2)
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            var primary = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            if (layoutMode == 2 && screens.Length >= 2)
            {
                r1 = screens[0].Bounds;
                r2 = screens[1].Bounds;
                return;
            }
            if (layoutMode == 1)
            {
                int hh = primary.Height / 2;
                r1 = new System.Drawing.Rectangle(primary.X, primary.Y, primary.Width, hh);
                r2 = new System.Drawing.Rectangle(primary.X, primary.Y + hh, primary.Width, primary.Height - hh);
            }
            else
            {
                int hw = primary.Width / 2;
                r1 = new System.Drawing.Rectangle(primary.X, primary.Y, hw, primary.Height);
                r2 = new System.Drawing.Rectangle(primary.X + hw, primary.Y, primary.Width - hw, primary.Height);
            }
        }

        private static IntPtr FindMainWindowForPid(int pid)
        {
            IntPtr best = IntPtr.Zero;
            long bestArea = 0;
            EnumWindows((hWnd, lParam) =>
            {
                uint wpid;
                GetWindowThreadProcessId(hWnd, out wpid);
                if (wpid == (uint)pid && IsWindowVisible(hWnd))
                {
                    WIN32_RECT rc;
                    if (GetWindowRect(hWnd, out rc))
                    {
                        long w = rc.Right - rc.Left;
                        long h = rc.Bottom - rc.Top;
                        if (w >= 200 && h >= 200)
                        {
                            long area = w * h;
                            if (area > bestArea)
                            {
                                bestArea = area;
                                best = hWnd;
                            }
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        private static bool ApplySplitWindowRect(Process proc, System.Drawing.Rectangle rect, bool borderless, bool force)
        {
            if (proc == null || proc.HasExited) return false;
            IntPtr hWnd = FindMainWindowForPid(proc.Id);
            if (hWnd == IntPtr.Zero) hWnd = proc.MainWindowHandle;
            if (hWnd == IntPtr.Zero) return false;

            if (IsIconic(hWnd)) ShowWindow(hWnd, 9 /* SW_RESTORE */);

            if (!force)
            {
                WIN32_RECT cur;
                if (GetWindowRect(hWnd, out cur))
                {
                    int cw = cur.Right - cur.Left;
                    int ch = cur.Bottom - cur.Top;
                    if (Math.Abs(cur.Left - rect.X) <= 2 && Math.Abs(cur.Top - rect.Y) <= 2 &&
                        Math.Abs(cw - rect.Width) <= 2 && Math.Abs(ch - rect.Height) <= 2)
                        return true;
                }
            }

            const int GWL_STYLE = -16;
            const long WS_CAPTION = 0x00C00000L;
            const long WS_THICKFRAME = 0x00040000L;
            const long WS_MINIMIZEBOX = 0x00020000L;
            const long WS_MAXIMIZEBOX = 0x00010000L;
            const long WS_SYSMENU = 0x00080000L;
            const uint SWP_NOZORDER = 0x0004;
            const uint SWP_NOACTIVATE = 0x0010;
            const uint SWP_FRAMECHANGED = 0x0020;
            const uint SWP_SHOWWINDOW = 0x0040;

            if (borderless)
            {
                long style = GetWindowLongPtr(hWnd, GWL_STYLE).ToInt64();
                style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU);
                SetWindowLongPtr(hWnd, GWL_STYLE, new IntPtr(style));
            }
            SetWindowPos(hWnd, IntPtr.Zero, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            return true;
        }

        private void RetileSplitWindows()
        {
            int layoutMode = _splitLayout != null ? _splitLayout.SelectedIndex : 0;
            bool borderless = _splitBorderless == null || _splitBorderless.IsChecked == true;
            System.Drawing.Rectangle r1, r2;
            GetSplitRects(layoutMode, out r1, out r2);
            bool ok1 = ApplySplitWindowRect(_splitProc1, r1, borderless, true);
            bool ok2 = ApplySplitWindowRect(_splitProc2, r2, borderless, true);
            if (_splitStatus != null)
            {
                _splitStatus.Foreground = (ok1 || ok2) ? AccentGreen : AccentWarn;
                _splitStatus.Text = "Выравнивание окон: Игрок 1 = " + (ok1 ? (r1.Width + "×" + r1.Height) : "ожидание окна") +
                                    " | Игрок 2 = " + (ok2 ? (r2.Width + "×" + r2.Height) : "ожидание окна");
            }
        }

        private void EnsureEqualSplitPerformance(Process proc)
        {
            if (proc == null || proc.HasExited) return;
            try { proc.PriorityClass = _cfg.EnableGameBoost?ProcessPriorityClass.High:ProcessPriorityClass.AboveNormal; } catch { }
            try
            {
                // Disable Windows EcoQoS background window throttling so both Split Screen windows keep equal FPS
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

        private string StartSplitLocalServer(string password, out string err)
        {
            err = null;
            string srvExe = Path.Combine(_rootDir, "server", "revived-server.exe");
            if (!File.Exists(srvExe))
            {
                err = "Не найден локальный сервер: " + srvExe;
                return null;
            }

            if (_splitServerProc != null && !_splitServerProc.HasExited && SplitScreenHelper.IsUdpPortListening(_splitServerPortNum))
                return "127.0.0.1:" + _splitServerPortNum;

            try { if (_splitServerProc != null && !_splitServerProc.HasExited) _splitServerProc.Kill(); } catch { }
            _splitServerProc = null;

            int port = SplitScreenHelper.FindFreeLocalUdpPort(7790, 7810);
            _splitServerPortNum = port;
            string tomlPath = Path.Combine(_dataDir, "split-local-server.toml");
            File.WriteAllText(tomlPath, SplitScreenHelper.BuildLocalLoopbackToml(port, password ?? ""), new UTF8Encoding(false));

            var psi = new ProcessStartInfo
            {
                FileName = srvExe,
                Arguments = "--config \"" + tomlPath + "\"",
                WorkingDirectory = Path.GetDirectoryName(srvExe),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            ApplyVideo(psi);
            _splitServerProc = Process.Start(psi);
            try { if (_splitServerProc != null && !_splitServerProc.HasExited) _splitServerProc.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }

            // Wait up to 2.5s until 127.0.0.1:<port> is actively bound so both game windows connect on first try
            var deadline = DateTime.UtcNow.AddMilliseconds(2500);
            while (DateTime.UtcNow < deadline)
            {
                if (_splitServerProc == null || _splitServerProc.HasExited)
                {
                    err = "Локальный сервер Split Screen завершился сразу после запуска.";
                    return null;
                }
                if (SplitScreenHelper.IsUdpPortListening(port))
                    return "127.0.0.1:" + port;
                Thread.Sleep(50);
            }
            return "127.0.0.1:" + port;
        }

        private void StopSplitScreen()
        {
            _splitKeepAlive = false;
            int stopped = 0;
            try { if (_splitProc1 != null && !_splitProc1.HasExited) { _splitProc1.Kill(); stopped++; } } catch { }
            try { if (_splitProc2 != null && !_splitProc2.HasExited) { _splitProc2.Kill(); stopped++; } } catch { }
            try { if (_splitServerProc != null && !_splitServerProc.HasExited) { _splitServerProc.Kill(); } } catch { }
            _splitProc1 = null;
            _splitProc2 = null;
            _splitServerProc = null;
            if (_splitStatus != null)
            {
                _splitStatus.Foreground = TextSub;
                _splitStatus.Text = stopped > 0 ? ("Остановлено окон Split Screen: " + stopped + " (локальный сервер остановлен)") : "Активных окон Split Screen нет.";
            }
        }

        private Process StartSplitInstance(string forkExe, string forkDir, string gameExe, string consoleProfile, int vramMb, int fps, int width, int height, string serverAddr, string playerName, string password, string customDataDir, string customCacheDir, string splitInputMode, string sessionDir, SplitControlProfile profile)
        {
            // Align render width/height to multiples of 16 px for VODKA reflection buffers
            int rw = Math.Max(640, (width / 16) * 16);
            int rh = Math.Max(480, (height / 16) * 16);
            bool isVodka = IsVodkaExe(forkExe);

            var psi = new ProcessStartInfo
            {
                FileName = forkExe,
                WorkingDirectory = forkDir,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            string dataDir = !string.IsNullOrEmpty(customDataDir) ? customDataDir : Path.Combine(_cfg.AppDataDir, "data");
            string cacheDir = !string.IsNullOrEmpty(customCacheDir) ? customCacheDir : Path.Combine(_cfg.AppDataDir, "cache");
            string noSdlDir = Path.Combine(_dataDir, "revived-split-no-sdl");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(cacheDir);
            Directory.CreateDirectory(noSdlDir);

            string presets = Path.Combine(_rootDir, "presets", "locations.tsv");
            var env = SplitScreenHelper.BuildSplitInstanceEnv(
                rw, rh, fps, serverAddr, playerName, password,
                splitInputMode, presets, sessionDir, dataDir, cacheDir, noSdlDir, forkDir, profile);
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
            foreach (var kv in env)
                psi.EnvironmentVariables[kv.Key] = kv.Value;

            string budgetArg = (isVodka && vramMb > 0) ? (" --card-budget " + vramMb) : "";
            psi.Arguments = "run \"" + gameExe + "\" --execute --console " + consoleProfile + budgetArg + " -- -skipToIIS";

            var proc = Process.Start(psi);
            EnsureEqualSplitPerformance(proc);WatchGame(proc);
            return proc;
        }

        private static void SyncSharedSaveDir(string srcDataDir, string dstDataDir)
        {
            if (string.IsNullOrEmpty(srcDataDir) || !Directory.Exists(srcDataDir)) return;
            Directory.CreateDirectory(dstDataDir);
            foreach (string dir in Directory.GetDirectories(srcDataDir, "*", SearchOption.AllDirectories))
            {
                string rel = dir.Substring(srcDataDir.Length).TrimStart('\\', '/');
                if (rel.IndexOf("temp", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                try { Directory.CreateDirectory(Path.Combine(dstDataDir, rel)); } catch { }
            }
            foreach (string file in Directory.GetFiles(srcDataDir, "*", SearchOption.AllDirectories))
            {
                string fn = Path.GetFileName(file);
                // Never copy lock/owner or crash log files so Player 2 opens cleanly without lock collisions
                if (fn.Equals("nr-session.owner", StringComparison.OrdinalIgnoreCase) ||
                    fn.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) ||
                    fn.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) continue;
                string rel = file.Substring(srcDataDir.Length).TrimStart('\\', '/');
                if (rel.IndexOf("temp", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                try
                {
                    string dst = Path.Combine(dstDataDir, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(file, dst, true);
                }
                catch { }
            }
        }

        private string ResolveActiveDataDir(){return SaveDir();}
        private string VodkaData()
        {
            string fallback = String.IsNullOrWhiteSpace(_cfg.AppDataDir)?Local(@"larp\data"):Path.Combine(_cfg.AppDataDir, "data");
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

        private void LaunchSplitScreen(){PrepareLaunch(null,LaunchSplitReady);}
        private void LaunchSplitReady()
        {
            if (string.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir)) ||
                string.IsNullOrWhiteSpace(_cfg.GameDir) || !File.Exists(Path.Combine(_cfg.GameDir, "game_scarlett_master.exe")))
            {
                AutoDetectPaths(false);
            }
            string forkExe = FindForkExe(_cfg.VodkaDir);
            string forkDir = !string.IsNullOrEmpty(forkExe) ? Path.GetDirectoryName(forkExe) : "";
            string gameExe = Path.Combine(_cfg.GameDir ?? "", "game_scarlett_master.exe");
            if (string.IsNullOrEmpty(forkExe) || !File.Exists(forkExe))
            {
                _splitStatus.Foreground = AccentCoral;
                _splitStatus.Text = "Форк (vodka.exe / larp.exe) не найден. Выберите папку форка во вкладке «Настройки».";
                SelectPage(7);
                return;
            }
            if (!File.Exists(gameExe))
            {
                _splitStatus.Foreground = AccentCoral;
                _splitStatus.Text = "GTA VI (game_scarlett_master.exe) не найдена. Укажите путь во вкладке «Настройки».";
                SelectPage(7);
                return;
            }

            // Ensure ReVIved LAN mod is installed (and remove any leftover split_input.dll so ReVIved's native REVIVED_PAD owns XInput)
            string modsDir = Path.Combine(forkDir, "mods");
            Directory.CreateDirectory(modsDir);
            string oldSplitDll = Path.Combine(modsDir, "split_input.dll");
            if (File.Exists(oldSplitDll)) try { File.Delete(oldSplitDll); } catch { }
            string mSrc = Path.Combine(_rootDir, "mods", "revived-0.1.173-lan.dll");
            string mDst = Path.Combine(modsDir, "revived-0.1.173-lan.dll");
            if (File.Exists(mSrc) && (!File.Exists(mDst) || new FileInfo(mSrc).Length != new FileInfo(mDst).Length))
                try { File.Copy(mSrc, mDst, true); } catch { }

            int mpMode = _splitMpMode != null ? _splitMpMode.SelectedIndex : 0;
            string serverAddr = "";
            string serverPass = "";
            string mpLabel = "";
            if (mpMode == 0)
            {
                // Dedicated local loopback server (127.0.0.1) — zero ping, shared world on this PC only!
                string srvErr;
                serverAddr = StartSplitLocalServer("", out srvErr);
                if (string.IsNullOrEmpty(serverAddr))
                {
                    _splitStatus.Foreground = AccentCoral;
                    _splitStatus.Text = srvErr ?? "Не удалось запустить локальный сервер Split Screen (127.0.0.1).";
                    return;
                }
                mpLabel = "Локальный сервер " + serverAddr + " (0 мс)";
            }
            else if (mpMode == 1)
            {
                if (_serverProc == null || _serverProc.HasExited)
                    StartServer();
                int hp = _cfg.HostPort > 0 ? _cfg.HostPort : 7777;
                string bindHost = (_hostBind != null && !string.IsNullOrWhiteSpace(_hostBind.Text)) ? _hostBind.Text.Trim() : _radminIp;
                if (string.IsNullOrWhiteSpace(bindHost)) bindHost = "127.0.0.1";
                serverAddr = bindHost + ":" + hp;
                serverPass = _hostPass != null ? _hostPass.Password : "";
                mpLabel = "Хост Radmin " + serverAddr;
            }
            else
            {
                string ip = _splitServerIp != null ? _splitServerIp.Text.Trim() : "";
                string pt = _splitServerPort != null ? _splitServerPort.Text.Trim() : "7777";
                if (string.IsNullOrWhiteSpace(ip)) ip = _joinIp != null ? _joinIp.Text.Trim() : "127.0.0.1";
                if (string.IsNullOrWhiteSpace(pt)) pt = "7777";
                serverAddr = ip + ":" + pt;
                serverPass = _splitServerPass != null ? _splitServerPass.Password : "";
                mpLabel = "Сервер друга " + serverAddr;
            }

            // Read & persist per-player control & character profiles (no 2 accounts needed)
            ReadSplitProfilesFromUi();
            SaveConfig();
            var p1Prof = _cfg.SplitP1Control;
            var p2Prof = _cfg.SplitP2Control;
            string p1Input = p1Prof.Device;
            string p2Input = p2Prof.Device;
            string p1Name = p1Prof.PlayerName;
            string p2Name = p2Prof.PlayerName;

            if (string.Equals(p1Input, p2Input, StringComparison.OrdinalIgnoreCase))
            {
                _splitStatus.Foreground = AccentCoral;
                _splitStatus.Text = "Конфликт управления: оба игрока выбрали одно устройство (" + p1Input.ToUpperInvariant() + "). Выберите разные устройства ввода.";
                RunSplitDiagnosticsAsync();
                return;
            }

            int layoutMode = _splitLayout != null ? _splitLayout.SelectedIndex : 0;
            bool borderless = _splitBorderless == null || _splitBorderless.IsChecked == true;
            string consoleProfile = (_splitConsole != null && _splitConsole.SelectedIndex == 1) ? "series-x" : "series-s";
            int vramMb = 6500;
            if (_splitVram != null)
            {
                if (_splitVram.SelectedIndex == 1) vramMb = 5000;
                else if (_splitVram.SelectedIndex == 2) vramMb = 8000;
                else if (_splitVram.SelectedIndex == 3) vramMb = 0;
            }
            int fps = 60;
            if (_splitFps != null) int.TryParse((_splitFps.SelectedItem ?? "60").ToString(), out fps);

            System.Drawing.Rectangle r1, r2;
            GetSplitRects(layoutMode, out r1, out r2);

            string sessionDir = Path.Combine(_dataDir, "sessions", "split-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(sessionDir);
            string soloDataDir = ResolveActiveDataDir();
            string p1DataDir, p2DataDir;
            bool useCoopSave = _splitSyncSave == null || _splitSyncSave.IsChecked == true;
            if (useCoopSave)
            {
                // Isolated shared co-op save with automatic restore point — never overwrites solo save!
                SplitScreenHelper.PrepareCoopSaveDirs(_dataDir, soloDataDir, false, out p1DataDir, out p2DataDir);
                RefreshSplitSnapshotsList();
            }
            else
            {
                p1DataDir = soloDataDir;
                p2DataDir = Path.Combine(_dataDir, "split-p2", "data");
                Directory.CreateDirectory(p2DataDir);
            }
            string p2CacheDir = Path.Combine(_dataDir, "split-p2", "cache");
            Directory.CreateDirectory(p2CacheDir);

            _splitStatus.Foreground = AccentGreen;
            _splitStatus.Text = "Запускаются сразу оба окна (" + r1.Width + "×" + r1.Height + " @ " + fps + " FPS) → " + mpLabel + "...";

            _splitKeepAlive = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    // Launch BOTH game windows immediately (tiny 350 ms stagger to prevent DXGI/init collision)
                    _splitProc1 = StartSplitInstance(forkExe, forkDir, gameExe, consoleProfile, vramMb, fps, r1.Width, r1.Height, serverAddr, p1Name, serverPass, p1DataDir, "", p1Input, sessionDir, p1Prof);
                    Thread.Sleep(350);
                    if (!_splitKeepAlive) return;
                    _splitProc2 = StartSplitInstance(forkExe, forkDir, gameExe, consoleProfile, vramMb, fps, r2.Width, r2.Height, serverAddr, p2Name, serverPass, p2DataDir, p2CacheDir, p2Input, sessionDir, p2Prof);

                    bool announced = false;
                    bool initialFocusSet = false;
                    while (_splitKeepAlive)
                    {
                        bool alive1 = _splitProc1 != null && !_splitProc1.HasExited;
                        bool alive2 = _splitProc2 != null && !_splitProc2.HasExited;
                        if (!alive1 && !alive2) break;

                        if (alive1) EnsureEqualSplitPerformance(_splitProc1);
                        if (alive2) EnsureEqualSplitPerformance(_splitProc2);

                        bool ok1 = alive1 && ApplySplitWindowRect(_splitProc1, r1, borderless, false);
                        bool ok2 = alive2 && ApplySplitWindowRect(_splitProc2, r2, borderless, false);

                        // Simultaneous input focus routing:
                        // Whichever window uses Keyboard+Mouse MUST hold foreground focus while the other
                        // receives XInput gamepad in background via REVIVED_PAD.
                        if (ok1 && ok2 && (p1Input == "mnk" || p2Input == "mnk"))
                        {
                            IntPtr hMnk = FindMainWindowForPid(p1Input == "mnk" ? _splitProc1.Id : _splitProc2.Id);
                            IntPtr hPad = FindMainWindowForPid(p1Input == "mnk" ? _splitProc2.Id : _splitProc1.Id);
                            if (hMnk != IntPtr.Zero)
                            {
                                IntPtr fg = GetForegroundWindow();
                                if (!initialFocusSet || (hPad != IntPtr.Zero && fg == hPad))
                                {
                                    BringWindowToTop(hMnk);
                                    SetForegroundWindow(hMnk);
                                    initialFocusSet = true;
                                }
                            }
                        }

                        if (ok1 && ok2 && !announced)
                        {
                            announced = true;
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                _splitStatus.Foreground = AccentGreen;
                                _splitStatus.Text = "Split Screen активен (" + fps + " FPS × 2): " + p1Name + " [" + p1Prof.Character + ", " + p1Input.ToUpper() + "] + " + p2Name + " [" + p2Prof.Character + ", " + p2Input.ToUpper() + "] • " + mpLabel;
                            }));
                        }
                        Thread.Sleep(350);
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _splitStatus.Foreground = AccentCoral;
                        _splitStatus.Text = "Ошибка Split Screen: " + ex.Message;
                    }));
                }
            });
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
                SelectPage(6);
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
                _playStatus.Text = "Форк (vodka.exe / larp.exe) не найден. Выберите папку форка во вкладке «Настройки».";
                SelectPage(7);
                return;
            }
            if (!File.Exists(gameExe))
            {
                _playStatus.Foreground = AccentCoral;
                _playStatus.Text = "GTA VI (game_scarlett_master.exe) не найдена. Укажите путь во вкладке «Настройки».";
                SelectPage(7);
                return;
            }

            string modSrc = Path.Combine(_rootDir, "mods", "revived-0.1.173-lan.dll");
            string modsDir = Path.Combine(forkDir, "mods");
            Directory.CreateDirectory(modsDir);
            string modDst = Path.Combine(modsDir, "revived-0.1.173-lan.dll");
            if (File.Exists(modSrc) && (!File.Exists(modDst) || new FileInfo(modSrc).Length != new FileInfo(modDst).Length))
                File.Copy(modSrc, modDst, true);

            _cfg.LastJoinHost = ip;
            _cfg.LastJoinPort = port;
            _cfg.ConsoleProfile = _joinConsole.SelectedIndex == 1 ? "series-x" : "series-s";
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

            // Launch vodka.exe (or larp.exe) DIRECTLY, automatically reading and applying all user settings from VODKA's launcher-config.json!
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

            // Defaults (only used if the active fork has no launcher-config.json / settings.ini of its own)
            psi.EnvironmentVariables["LARP_DATA_DIR"] = Path.Combine(_cfg.AppDataDir, "data");
            psi.EnvironmentVariables["LARP_CACHE_DIR"] = Path.Combine(_cfg.AppDataDir, "cache");
            psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(forkDir, "dlss");
            psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(forkDir, "streamline");
            if (Directory.Exists(Path.Combine(forkDir, "fsr")))
                psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(forkDir, "fsr");
            if (Directory.Exists(Path.Combine(forkDir, "xess")))
                psi.EnvironmentVariables["LARP_XESS_PATH"] = Path.Combine(forkDir, "xess");
            if (Directory.Exists(Path.Combine(forkDir, "shader-replace")))
                psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = Path.Combine(forkDir, "shader-replace");
            psi.EnvironmentVariables["LARP_PROMPTS"] = "auto";
            psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = "1";

            // Apply all user settings saved in VODKA's launcher-config.json (MFG Frame Gen, RT, DLSS, tearing, vsync, DualSense, paths, etc.)
            bool appliedVodkaCfg = false;
            if (isVodka)
            {
                string vodkaCfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
                try
                {
                    if (File.Exists(vodkaCfgPath))
                    {
                        var vdoc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vodkaCfgPath, Encoding.UTF8));
                        if (vdoc != null)
                        {
                            appliedVodkaCfg = true;
                            if (vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                            {
                                var vp = (Dictionary<string, object>)vdoc["paths"];
                                Func<string, string> gp = k => vp.ContainsKey(k) && vp[k] != null ? vp[k].ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(gp("dataDir"))) psi.EnvironmentVariables["LARP_DATA_DIR"] = gp("dataDir");
                                if (!string.IsNullOrEmpty(gp("cacheDir"))) psi.EnvironmentVariables["LARP_CACHE_DIR"] = gp("cacheDir");
                                if (!string.IsNullOrEmpty(gp("bindings"))) psi.EnvironmentVariables["LARP_BINDINGS"] = gp("bindings");
                                if (!string.IsNullOrEmpty(gp("shaderReplace"))) psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = gp("shaderReplace");
                                if (!string.IsNullOrEmpty(gp("modsDir"))) psi.EnvironmentVariables["LARP_MODS_DIR"] = gp("modsDir");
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
            psi.Arguments = "run \"" + gameExe + "\" --execute --console " + effectiveConsole + (skipIntro ? " -- -skipToIIS" : "");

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

            try
            {
                _gameProc = Process.Start(psi);WatchGame(_gameProc);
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

