using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReVIvedRadmin
{
    public partial class MainWindow
    {
        private TextBlock _tsStatusBadge;
        private TextBlock _tsIpText;
        private TextBlock _tsHintText;
        private string _tailscaleIp = "";
        private string _activeSidebarIp = "";
        private bool? _sidebarPreferTailscale = null;

        private TextBlock _vtStatusBadge;
        private TextBlock _vtStatusDetail;
        private ComboBox _vtModeBox;
        private TextBox _vtAddressBox;
        private TextBox _vtPortBox;
        private CheckBox _vtFriendlyFire;
        private CheckBox _vtDoors;
        private CheckBox _vtCarFollow;
        private CheckBox _vtWorldSync;
        private TextBlock _vtFeedback;
        private StackPanel _vtFriendsPanel;

        private static bool IsTailscaleIp(string ip)
        {
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr) || addr.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = addr.GetAddressBytes();
            return b[0] == 100 && b[1] >= 64 && b[1] <= 127;
        }

        private static string DetectTailscaleIp()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    bool isTsAdapter = ni.Name.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       ni.Description.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (isTsAdapter && IsTailscaleIp(ip))
                            return ip;
                    }
                }
            }
            catch { }
            return "";
        }

        private static string FindTailscaleExe()
        {
            string[] candidates = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale-ipn.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Tailscale", "tailscale-ipn.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tailscale", "tailscale-ipn.exe")
            };
            foreach (string c in candidates)
                if (File.Exists(c)) return c;
            return "";
        }

        private static string DetectRealRadminIp()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    bool isRadminAdapter = ni.Name.IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           ni.Description.IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (isRadminAdapter && ip.StartsWith("26.", StringComparison.Ordinal))
                            return ip;
                    }
                }
            }
            catch { }
            return "";
        }

        private void ToggleSidebarVpnMode()
        {
            string radIp = DetectRealRadminIp();
            string tsIp = DetectTailscaleIp();
            if (!string.IsNullOrEmpty(radIp) && !string.IsNullOrEmpty(tsIp))
            {
                bool currentlyTs = IsTailscaleIp(_activeSidebarIp);
                _sidebarPreferTailscale = !currentlyTs;
                UpdateChecklist();
            }
        }

        private static bool IsProcessRunning(string name)
        {
            try
            {
                var processes=Process.GetProcessesByName(name);
                try { return processes.Length>0; }
                finally { foreach(var process in processes)process.Dispose(); }
            }
            catch { return false; }
        }

        private static bool RadminClientRunning()
        {
            // RvControlSvc can keep the VPN adapter up after the user exits the GUI.
            try
            {
                int session;
                using(var self=Process.GetCurrentProcess())session=self.SessionId;
                foreach(string name in new[]{"RvRvpnGui","RvGUI","RadminVPN"})
                {
                    var clients=Process.GetProcessesByName(name);
                    try
                    {
                        foreach(var client in clients)
                        {
                            try { if(client.SessionId==session && !client.HasExited)return true; }
                            catch(InvalidOperationException) { }
                        }
                    }
                    finally { foreach(var client in clients)client.Dispose(); }
                }
            }
            catch { }
            return false;
        }

        private void ShowRadminState(bool active)
        {
            if(_sideHub==null)return;
            _sideHub.Text=L.Lang=="en" ? (active?"Radmin active":"Radmin inactive")
                : L.Lang=="uk" ? (active?"Radmin активний":"Radmin неактивний")
                : (active?"Radmin активен":"Radmin неактивен");
            _sideHub.Foreground=active?AccentGreen:AccentCoral;
        }

        private static string ChooseVpn(string radIp, string tsIp, bool radOpen, bool tsOpen, bool? preferTs)
        {
            bool rad = radOpen && !string.IsNullOrEmpty(radIp);
            bool ts = tsOpen && !string.IsNullOrEmpty(tsIp);
            if (rad && ts) return (preferTs ?? true) ? tsIp : radIp;
            return ts ? tsIp : rad ? radIp : "";
        }

        private string UpdateSidebarVpnStatus()
        {
            string radIp = DetectRealRadminIp();
            string tsIp = DetectTailscaleIp();
            _tailscaleIp = tsIp;
            if (!string.IsNullOrEmpty(radIp)) _radminIp = radIp;
            bool hasRadmin = !string.IsNullOrEmpty(radIp);
            bool radminAppOpen = RadminClientRunning();
            bool tsAppOpen = IsProcessRunning("tailscale-ipn");
            string chosen=ChooseVpn(radIp,tsIp,radminAppOpen,tsAppOpen,_sidebarPreferTailscale);
            bool showTs=IsTailscaleIp(chosen);
            bool sm = _cfg != null && _cfg.StreamerMode;
            if (showTs)
            {
                _activeSidebarIp = tsIp;
                if (_sideIp != null) _sideIp.Text = StreamerPrivacyService.MaskIp(tsIp, sm);
                if (_sideHub != null)
                {
                    _sideHub.Text = "Tailscale активен";
                    _sideHub.Foreground = AccentGreen;
                }
            }
            else if (hasRadmin)
            {
                _activeSidebarIp = radIp;
                if (_sideIp != null) _sideIp.Text = StreamerPrivacyService.MaskIp(radIp, sm);
                ShowRadminState(radminAppOpen);
            }
            else
            {
                string lan = DetectRadminIp();
                _activeSidebarIp = lan;
                if (_sideIp != null) _sideIp.Text = string.IsNullOrEmpty(lan) ? "Нет VPN" : StreamerPrivacyService.MaskIp(lan, sm);
                ShowRadminState(false);
            }
            RefreshTailscaleCard();
            return chosen;
        }

        private void RefreshTailscaleCard()
        {
            _tailscaleIp = DetectTailscaleIp();
            bool hasIp = !string.IsNullOrEmpty(_tailscaleIp);
            string tsExe = FindTailscaleExe();

            if (_tsStatusBadge != null)
            {
                _tsStatusBadge.Text = hasIp ? "● Подключён" : (!string.IsNullOrEmpty(tsExe) ? "○ Не запущен" : "○ Не установлен");
                _tsStatusBadge.Foreground = hasIp ? AccentGreen : TextSub;
            }
            bool sm = _cfg != null && _cfg.StreamerMode;
            if (_tsIpText != null)
            {
                _tsIpText.Text = hasIp ? StreamerPrivacyService.MaskIp(_tailscaleIp, sm) : "100.x.x.x (нет соединения)";
                _tsIpText.Foreground = hasIp ? TextMain : TextMuted;
            }
            if (_tsHintText != null)
            {
                _tsHintText.Text = hasIp
                    ? "Tailscale активен — используйте этот IP для подключения друзей и ViceTwice."
                    : "Установите или запустите Tailscale для игры с друзьями без Radmin VPN.";
            }
        }

        private Border BuildTailscaleCard()
        {
            var body = new StackPanel();

            var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _tsStatusBadge = new TextBlock { Text = "Проверка...", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextSub, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(_tsStatusBadge, Dock.Right);
            topRow.Children.Add(_tsStatusBadge);

            _tsIpText = new TextBlock { Text = "—", FontSize = 15, FontWeight = FontWeights.Bold, FontFamily = RoundFont, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center };
            topRow.Children.Add(_tsIpText);
            body.Children.Add(topRow);

            _tsHintText = new TextBlock
            {
                Text = "",
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            body.Children.Add(_tsHintText);

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };

            var btnCopy = MakeButton("Копировать IP", BgInput, 128, 32);
            btnCopy.Margin = new Thickness(0, 0, 8, 6);
            btnCopy.Click += (s, e) =>
            {
                RefreshTailscaleCard();
                if (!string.IsNullOrEmpty(_tailscaleIp))
                {
                    try { Clipboard.SetText(_tailscaleIp); } catch { }
                    if (_tsHintText != null) { _tsHintText.Text = "Tailscale IP скопирован: " + _tailscaleIp; _tsHintText.Foreground = AccentGreen; }
                }
                else if (_tsHintText != null)
                {
                    _tsHintText.Text = "Tailscale не подключён — сначала запустите клиент Tailscale.";
                    _tsHintText.Foreground = AccentCoral;
                }
            };
            btnRow.Children.Add(btnCopy);

            var btnRefresh = MakeButton("↻ Обновить", BgInput, 104, 32);
            btnRefresh.Margin = new Thickness(0, 0, 8, 6);
            btnRefresh.Click += (s, e) =>
            {
                if (_tsHintText != null) _tsHintText.Foreground = TextSub;
                RefreshTailscaleCard();
                UpdateChecklist();
            };
            btnRow.Children.Add(btnRefresh);

            var btnOpen = MakeButton("Открыть Tailscale", Primary, 144, 32);
            btnOpen.Margin = new Thickness(0, 0, 0, 6);
            btnOpen.Click += (s, e) =>
            {
                string exe = FindTailscaleExe();
                try
                {
                    if (!string.IsNullOrEmpty(exe))
                        Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
                    else
                        Process.Start(new ProcessStartInfo { FileName = "https://tailscale.com/download/windows", UseShellExecute = true });
                }
                catch { }
            };
            btnRow.Children.Add(btnOpen);

            body.Children.Add(btnRow);
            RefreshTailscaleCard();
            return MakeCard("Tailscale VPN", body, "tailscale");
        }

        private string GetActivePluginsDir()
        {
            if (_cfg != null && !string.IsNullOrWhiteSpace(_cfg.CustomPluginsDir))
            {
                string custom = _cfg.CustomPluginsDir.Trim();
                try { Directory.CreateDirectory(custom); return custom; } catch { }
            }
            string forkExe = FindForkExe(_cfg.VodkaDir);
            string forkRoot = !string.IsNullOrEmpty(forkExe) ? Path.GetDirectoryName(forkExe) : (_cfg.VodkaDir ?? "");
            if (!string.IsNullOrWhiteSpace(forkRoot) && Directory.Exists(forkRoot))
            {
                string pdir = Path.Combine(forkRoot, "plugins");
                try { Directory.CreateDirectory(pdir); } catch { }
                return pdir;
            }
            return GetActiveModsDir();
        }

        private string FindInstalledViceTwiceAsi()
        {
            try
            {
                string pdir = GetActivePluginsDir();
                if (!Directory.Exists(pdir)) return "";
                foreach (string f in Directory.GetFiles(pdir, "*.asi"))
                {
                    string name = Path.GetFileName(f);
                    if (name.IndexOf("vicetwice", StringComparison.OrdinalIgnoreCase) >= 0)
                        return f;
                }
            }
            catch { }
            return "";
        }

        private bool _vtAutoChecked;
        private volatile bool _vtUpdating;
        private Button _btnVtAutoUpdate;

        private static string ExtractViceTwiceVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var m = System.Text.RegularExpressions.Regex.Match(text, @"v?(\d+\.\d+(?:\.\d+)?)");
            return m.Success ? m.Groups[1].Value : "";
        }

        private string FindBundledViceTwiceAsi()
        {
            string[] dirs = {
                Path.Combine(_dataDir ?? "", "vicetwice"),
                Path.Combine(_rootDir, "assets", "vicetwice"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "vicetwice")
            };
            string bestPath = "";
            string bestVer = "";
            foreach (string d in dirs)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)) continue;
                    foreach (string f in Directory.GetFiles(d, "*vicetwice*.asi"))
                    {
                        string v = ExtractViceTwiceVersion(Path.GetFileName(f));
                        if (string.IsNullOrEmpty(bestPath) || (!string.IsNullOrEmpty(v) && SocialService.CompareVersions(v, bestVer) > 0))
                        {
                            bestPath = f;
                            bestVer = v;
                        }
                    }
                }
                catch { }
            }
            return bestPath;
        }

        private void CheckAndUpdateViceTwiceAsync(bool userInitiated)
        {
            if (_vtUpdating) return;
            _vtUpdating = true;
            if (userInitiated)
            {
                if (_btnVtAutoUpdate != null) _btnVtAutoUpdate.IsEnabled = false;
                if (_vtFeedback != null) { _vtFeedback.Foreground = TextSub; _vtFeedback.Text = "Проверка обновлений ViceTwice (git.gtahub.st)..."; }
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string statusMsg = "";
                bool isError = false;
                bool updated = false;
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    string apiUrl = "https://git.gtahub.st/api/v1/repos/EmberReD/vicetwice/releases?limit=5";
                    var req = (HttpWebRequest)WebRequest.Create(apiUrl);
                    req.UserAgent = "VIsion/" + SocialService.AppVersion;
                    req.Timeout = 10000;
                    req.ReadWriteTimeout = 10000;
                    string rawJson;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        rawJson = sr.ReadToEnd();

                    var parsed = _json.DeserializeObject(rawJson) as object[];
                    string latestVer = "", assetName = "", assetUrl = "";
                    if (parsed != null)
                    {
                        foreach (var item in parsed)
                        {
                            var rel = item as Dictionary<string, object>;
                            if (rel == null) continue;
                            if (rel.ContainsKey("draft") && rel["draft"] is bool && (bool)rel["draft"]) continue;
                            string tag = rel.ContainsKey("tag_name") && rel["tag_name"] != null ? rel["tag_name"].ToString() : "";
                            string rVer = ExtractViceTwiceVersion(tag);
                            var assets = rel.ContainsKey("assets") ? rel["assets"] as System.Collections.IEnumerable : null;
                            if (assets == null) continue;
                            foreach (var aObj in assets)
                            {
                                var a = aObj as Dictionary<string, object>;
                                if (a == null) continue;
                                string an = a.ContainsKey("name") && a["name"] != null ? a["name"].ToString() : "";
                                string au = a.ContainsKey("browser_download_url") && a["browser_download_url"] != null ? a["browser_download_url"].ToString() : "";
                                if (an.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) &&
                                    au.StartsWith("https://git.gtahub.st/", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (string.IsNullOrEmpty(rVer)) rVer = ExtractViceTwiceVersion(an);
                                    if (!string.IsNullOrEmpty(rVer) && (string.IsNullOrEmpty(latestVer) || SocialService.CompareVersions(rVer, latestVer) > 0))
                                    {
                                        latestVer = rVer; assetName = an; assetUrl = au;
                                    }
                                }
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(assetUrl) || string.IsNullOrEmpty(latestVer))
                    {
                        statusMsg = "Не удалось найти релиз ViceTwice на git.gtahub.st.";
                        isError = userInitiated;
                    }
                    else
                    {
                        string installed = FindInstalledViceTwiceAsi();
                        string installedVer = !string.IsNullOrEmpty(installed) ? ExtractViceTwiceVersion(Path.GetFileName(installed)) : "";
                        bool needDownload = string.IsNullOrEmpty(installed) || string.IsNullOrEmpty(installedVer) || SocialService.CompareVersions(latestVer, installedVer) > 0;
                        if (!needDownload)
                        {
                            statusMsg = "✓ Установлена последняя версия ViceTwice v" + installedVer;
                        }
                        else
                        {
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (_vtFeedback != null) { _vtFeedback.Foreground = AccentWarn; _vtFeedback.Text = "Скачивание ViceTwice v" + latestVer + "..."; }
                            }));

                            string cacheDir = Path.Combine(_dataDir, "vicetwice");
                            Directory.CreateDirectory(cacheDir);
                            string tmpFile = Path.Combine(cacheDir, assetName + ".tmp");
                            string cachedFile = Path.Combine(cacheDir, assetName);

                            var dreq = (HttpWebRequest)WebRequest.Create(assetUrl);
                            dreq.UserAgent = "VIsion/" + SocialService.AppVersion;
                            dreq.Timeout = 25000;
                            dreq.ReadWriteTimeout = 25000;
                            using (var dresp = (HttpWebResponse)dreq.GetResponse())
                            using (var ds = dresp.GetResponseStream())
                            using (var fs = File.Create(tmpFile))
                                ds.CopyTo(fs);

                            // Validate PE header ('MZ') and non-trivial size
                            var fi = new FileInfo(tmpFile);
                            byte[] hdr = new byte[2];
                            using (var fs = File.OpenRead(tmpFile)) fs.Read(hdr, 0, 2);
                            if (fi.Length < 65536 || hdr[0] != 0x4D || hdr[1] != 0x5A)
                            {
                                try { File.Delete(tmpFile); } catch { }
                                throw new InvalidOperationException("Скачанный файл ViceTwice повреждён.");
                            }

                            if (File.Exists(cachedFile)) File.Delete(cachedFile);
                            File.Move(tmpFile, cachedFile);

                            // Install into active plugins\ and remove older vicetwice-*.asi so they don't conflict
                            string pdir = GetActivePluginsDir();
                            Directory.CreateDirectory(pdir);
                            foreach (string oldAsi in Directory.GetFiles(pdir, "*vicetwice*.asi"))
                            {
                                if (!string.Equals(Path.GetFileName(oldAsi), assetName, StringComparison.OrdinalIgnoreCase))
                                {
                                    try { File.Delete(oldAsi); } catch { }
                                }
                            }
                            string dst = Path.Combine(pdir, assetName);
                            File.Copy(cachedFile, dst, true);
                            updated = true;
                            statusMsg = "✓ ViceTwice автоматически обновлён до v" + latestVer + " (" + assetName + ")";
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (userInitiated)
                    {
                        isError = true;
                        statusMsg = "Ошибка проверки ViceTwice: " + ex.Message;
                    }
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _vtUpdating = false;
                    if (_btnVtAutoUpdate != null) _btnVtAutoUpdate.IsEnabled = true;
                    RefreshViceTwiceStatus();
                    if (updated) RefreshInstalledMods();
                    if (_vtFeedback != null && !string.IsNullOrEmpty(statusMsg) && (userInitiated || updated))
                    {
                        _vtFeedback.Foreground = isError ? AccentCoral : AccentGreen;
                        _vtFeedback.Text = statusMsg;
                    }
                }));
            });
        }

        private void RefreshViceTwiceStatus()
        {
            string installed = FindInstalledViceTwiceAsi();
            string pdir = GetActivePluginsDir();
            if (_vtStatusBadge != null)
            {
                if (!string.IsNullOrEmpty(installed))
                {
                    _vtStatusBadge.Text = "✓ ViceTwice установлен: " + Path.GetFileName(installed);
                    _vtStatusBadge.Foreground = AccentGreen;
                }
                else
                {
                    _vtStatusBadge.Text = "○ ViceTwice не установлен в plugins";
                    _vtStatusBadge.Foreground = TextSub;
                }
            }
            if (_vtStatusDetail != null)
            {
                _vtStatusDetail.Text = "Папка plugins: " + pdir;
            }
        }

        private bool InstallBundledViceTwice(out string msg)
        {
            string src = FindBundledViceTwiceAsi();
            if (string.IsNullOrEmpty(src))
            {
                msg = "Встроенный файл vicetwice-0.6.0.asi не найден. Выберите .asi вручную.";
                return false;
            }
            string pdir = GetActivePluginsDir();
            Directory.CreateDirectory(pdir);
            foreach (string oldAsi in Directory.GetFiles(pdir, "*vicetwice*.asi"))
                if (!string.Equals(Path.GetFileName(oldAsi), Path.GetFileName(src), StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(oldAsi); } catch { }
            string dst = Path.Combine(pdir, Path.GetFileName(src));
            File.Copy(src, dst, true);
            msg = "ViceTwice установлен → " + dst;
            RefreshViceTwiceStatus();
            RefreshInstalledMods();
            return true;
        }

        private void WriteViceTwiceIni()
        {
            string mode = "host";
            if (_vtModeBox != null)
            {
                if (_vtModeBox.SelectedIndex == 1) mode = "join";
                else if (_vtModeBox.SelectedIndex == 2) mode = "off";
            }
            string addr = _vtAddressBox != null ? (_vtAddressBox.Text ?? "").Trim() : "";
            string port = _vtPortBox != null ? (_vtPortBox.Text ?? "").Trim() : "7777";
            if (string.IsNullOrWhiteSpace(port)) port = "7777";

            var sb = new StringBuilder();
            sb.AppendLine("; Generated by ReVIved Radmin Launcher (ViceTwice Co-op)");
            sb.AppendLine("mode = " + mode);
            sb.AppendLine("port = " + port);
            if (!string.IsNullOrEmpty(addr))
                sb.AppendLine("address = " + addr);
            sb.AppendLine("friendly_fire = " + ((_vtFriendlyFire != null && _vtFriendlyFire.IsChecked == true) ? "on" : "off"));
            sb.AppendLine("doors = " + ((_vtDoors != null && _vtDoors.IsChecked == true) ? "on" : "off"));
            sb.AppendLine("car_follow = " + ((_vtCarFollow != null && _vtCarFollow.IsChecked == true) ? "on" : "off"));
            sb.AppendLine("world = " + ((_vtWorldSync != null && _vtWorldSync.IsChecked == true) ? "on" : "off"));

            string content = sb.ToString();
            string pdir = GetActivePluginsDir();
            try
            {
                Directory.CreateDirectory(pdir);
                File.WriteAllText(Path.Combine(pdir, "vicetwice.ini"), content, new UTF8Encoding(false));
            }
            catch { }

            string forkExe = FindForkExe(_cfg.VodkaDir);
            if (!string.IsNullOrEmpty(forkExe))
            {
                try
                {
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(forkExe), "vicetwice.ini"), content, new UTF8Encoding(false));
                }
                catch { }
            }
        }

        private void LaunchViceTwiceGame()
        {
            string forkExe = FindForkExe(_cfg.VodkaDir);
            if (string.IsNullOrEmpty(forkExe))
            {
                if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Не найден форк (vodka.exe). Укажите папку форка в Настройках."; }
                SelectPage(6);
                return;
            }
            string gameExe = Path.Combine(_cfg.GameDir ?? "", "game_scarlett_master.exe");
            if (!File.Exists(gameExe))
            {
                if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Не найден game_scarlett_master.exe. Укажите папку GTA VI в Настройках."; }
                SelectPage(6);
                return;
            }

            // Ensure ViceTwice ASI is installed in plugins\
            if (string.IsNullOrEmpty(FindInstalledViceTwiceAsi()))
            {
                string instMsg;
                if (!InstallBundledViceTwice(out instMsg))
                {
                    if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = instMsg; }
                    return;
                }
            }

            WriteViceTwiceIni();

            string forkDir = Path.GetDirectoryName(forkExe);
            bool isVodka = IsVodkaExe(forkExe);
            string effectiveConsole = string.IsNullOrWhiteSpace(_cfg.ConsoleProfile) ? "series-x" : _cfg.ConsoleProfile;
            bool skipIntro = false;

            var psi = new ProcessStartInfo
            {
                FileName = forkExe,
                WorkingDirectory = forkDir,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            EnsureForkRuntimes(forkDir);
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
                            if (vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                            {
                                var vp = (Dictionary<string, object>)vdoc["paths"];
                                Func<string, string> gp = k => vp.ContainsKey(k) && vp[k] != null ? vp[k].ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(gp("dataDir"))) psi.EnvironmentVariables["LARP_DATA_DIR"] = gp("dataDir");
                                if (!string.IsNullOrEmpty(gp("cacheDir"))) psi.EnvironmentVariables["LARP_CACHE_DIR"] = gp("cacheDir");
                                if (!string.IsNullOrEmpty(gp("bindings"))) psi.EnvironmentVariables["LARP_BINDINGS"] = gp("bindings");
                                if (!string.IsNullOrEmpty(gp("shaderReplace"))) psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = gp("shaderReplace");
                                if (!string.IsNullOrEmpty(_cfg.CustomModsDir) && Directory.Exists(_cfg.CustomModsDir)) psi.EnvironmentVariables["LARP_MODS_DIR"] = _cfg.CustomModsDir.Trim(); else if (!string.IsNullOrEmpty(gp("modsDir"))) psi.EnvironmentVariables["LARP_MODS_DIR"] = gp("modsDir");
                            }
                            if (vdoc.ContainsKey("launch") && vdoc["launch"] is Dictionary<string, object>)
                            {
                                var vl = (Dictionary<string, object>)vdoc["launch"];
                                Func<string, string> gls = k => vl.ContainsKey(k) && vl[k] != null ? vl[k].ToString().Trim() : "";
                                Func<string, bool> glb = k => vl.ContainsKey(k) && vl[k] is bool && (bool)vl[k];

                                // Keep user's selected console profile (_cfg.ConsoleProfile)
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
                                if (glb("hidePipelineBanner")) psi.EnvironmentVariables["LARP_HIDE_PIPELINE_BANNER"] = "1";
                                if (vl.ContainsKey("allowTearing") && vl["allowTearing"] is bool && !(bool)vl["allowTearing"])
                                    psi.EnvironmentVariables["LARP_NO_TEARING"] = "1";
                                if (vl.ContainsKey("vsync") && vl["vsync"] is bool)
                                    psi.EnvironmentVariables["LARP_VSYNC"] = (bool)vl["vsync"] ? "1" : "0";
                                if (vl.ContainsKey("asyncCompute") && vl["asyncCompute"] is bool)
                                    psi.EnvironmentVariables["LARP_ASYNC_COMPUTE"] = (bool)vl["asyncCompute"] ? "1" : "0";
                                if (glb("weatherFix")) psi.EnvironmentVariables["LARP_WEATHER_FIX"] = "1";
                                if (glb("rainFix")) psi.EnvironmentVariables["LARP_RAIN_FIX"] = "1";
                            }
                            string ov = BuildVodkaOverlayThemeEnv();
                            if (!string.IsNullOrEmpty(ov)) psi.EnvironmentVariables["LARP_OVERLAY_THEME"] = ov;
                        }
                    }
                }
                catch { }
            }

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

            ApplyVideo(psi);
            // Disable ReVIved MP hooks so ViceTwice handles 2-player co-op cleanly without conflicts
            psi.EnvironmentVariables["REVIVED_ENABLED"] = "0";
            bool isPs5Pro = string.Equals(effectiveConsole, "ps5-pro", StringComparison.OrdinalIgnoreCase);
            string cliConsole = isPs5Pro ? "series-x" : effectiveConsole;
            if (isPs5Pro)
            {
                psi.EnvironmentVariables["LARP_FULL_REFLECTIONS"] = "1";
                psi.EnvironmentVariables["LARP_SHADOW_SMOOTHING"] = "1";
            }
            psi.Arguments = "run \"" + gameExe + "\" --execute --console " + cliConsole + (skipIntro ? " -- -skipToIIS" : "");

            try
            {
                _gameProc = Process.Start(psi);
                WatchGame(_gameProc);
                if (_vtFeedback != null)
                {
                    _vtFeedback.Foreground = AccentGreen;
                    _vtFeedback.Text = "GTA VI запущена в режиме ViceTwice! Настройки сохранены в vicetwice.ini.";
                }
            }
            catch (Exception ex)
            {
                if (_vtFeedback != null)
                {
                    _vtFeedback.Foreground = AccentCoral;
                    _vtFeedback.Text = "Ошибка запуска: " + ex.Message;
                }
            }
        }

        private void DirectConnectViceTwice(string ip, string port, string friendLabel)
        {
            string cleanIp = (ip ?? "").Trim();
            string cleanPort = string.IsNullOrWhiteSpace(port) ? "7777" : port.Trim();
            if (cleanIp.Contains(":"))
            {
                var parts = cleanIp.Split(':');
                cleanIp = parts[0].Trim();
                if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1])) cleanPort = parts[1].Trim();
            }
            if (!IsAllowedRadminOrLanIp(cleanIp))
            {
                if (_vtFeedback != null)
                {
                    _vtFeedback.Foreground = AccentCoral;
                    _vtFeedback.Text = "Не удалось определить IP друга @" + friendLabel + " (нужен Radmin 26.x.x.x, Tailscale 100.x.x.x или LAN IP).";
                }
                SelectPage(1);
                return;
            }
            if (_vtModeBox != null) _vtModeBox.SelectedIndex = 1; // Join
            if (_vtAddressBox != null) _vtAddressBox.Text = cleanIp;
            if (_vtPortBox != null) _vtPortBox.Text = cleanPort;
            SelectPage(1);
            if (_vtFeedback != null)
            {
                _vtFeedback.Foreground = AccentGreen;
                _vtFeedback.Text = "Прямое подключение ViceTwice к @" + friendLabel + " (" + cleanIp + ":" + cleanPort + ")...";
            }
            LaunchViceTwiceGame();
        }

        private void SendViceTwiceInvite(string targetUsername, string peerIp)
        {
            if (_me == null || !_me.Ok) return;
            string myIp = _vtAddressBox != null ? (_vtAddressBox.Text ?? "").Trim() : "";
            if (!IsAllowedRadminOrLanIp(myIp))
            {
                myIp = DetectTailscaleIp();
                if (string.IsNullOrEmpty(myIp)) myIp = DetectRadminIp();
            }
            string port = _vtPortBox != null ? (_vtPortBox.Text ?? "").Trim() : "7777";
            if (string.IsNullOrWhiteSpace(port)) port = "7777";
            string hostAddr = "vicetwice:" + myIp + ":" + port;
            string fromUser = _me.Username;
            string fromDisp = _me.DisplayName;

            if (_vtFeedback != null)
            {
                _vtFeedback.Foreground = AccentGreen;
                _vtFeedback.Text = "✉ Приглашение ViceTwice отправлено @" + targetUsername + " (" + myIp + ":" + port + ")!";
            }
            ThreadPool.QueueUserWorkItem(_ => _social.SendInviteP2P(fromUser, fromDisp, targetUsername, peerIp, hostAddr, "ViceTwice (2P)", ""));
        }

        private void RefreshViceTwiceFriends()
        {
            if (_vtFriendsPanel == null) return;
            _vtFriendsPanel.Children.Clear();

            if (_me == null || !_me.Ok)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = "Войдите в аккаунт, чтобы видеть друзей и подключаться в 1 клик.", Foreground = TextSub, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                var btnAcc = MakeButton("Войти", Primary, 96, 30);
                btnAcc.Click += (s, e) => SelectPage(5);
                row.Children.Add(btnAcc);
                _vtFriendsPanel.Children.Add(row);
                return;
            }

            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var friends = (_me.Friends ?? new List<FriendInfo>())
                .OrderByDescending(f => f.Status != "offline")
                .ThenBy(f => f.Username)
                .ToList();

            foreach (var f in friends)
            {
                shown.Add(f.Username);
                var friend = f;
                string targetIp = !string.IsNullOrWhiteSpace(friend.PeerIp) ? friend.PeerIp.Trim() : "";
                if (string.IsNullOrEmpty(targetIp) && !string.IsNullOrWhiteSpace(friend.HostAddress))
                    targetIp = friend.HostAddress.Split(':')[0].Trim();
                string port = (_vtPortBox != null && !string.IsNullOrWhiteSpace(_vtPortBox.Text)) ? _vtPortBox.Text.Trim() : "7777";

                var card = new Border
                {
                    Background = BgInput,
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var row = new DockPanel();

                var btnInv = MakeButton("✉ Пригласить", BgCard, 118, 30);
                btnInv.Margin = new Thickness(8, 0, 0, 0);
                btnInv.Click += (s, e) => SendViceTwiceInvite(friend.Username, targetIp);
                DockPanel.SetDock(btnInv, Dock.Right);
                row.Children.Add(btnInv);

                bool sm = _cfg != null && _cfg.StreamerMode;
                var btnConn = MakeButton("▶ Подключиться", AccentGreen, 134, 30);
                btnConn.IsEnabled = !string.IsNullOrEmpty(targetIp);
                btnConn.ToolTip = string.IsNullOrEmpty(targetIp) ? "IP друга пока не обнаружен (убедитесь, что вы в одной сети Radmin/Tailscale)" : ("Прямое подключение ViceTwice к " + StreamerPrivacyService.MaskIp(targetIp, sm) + ":" + port);
                btnConn.Click += (s, e) => DirectConnectViceTwice(targetIp, port, friend.Username);
                DockPanel.SetDock(btnConn, Dock.Right);
                row.Children.Add(btnConn);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                bool isOn = friend.Status != "offline";
                string disp = string.IsNullOrWhiteSpace(friend.DisplayName) ? friend.Username : friend.DisplayName;
                string shownDisp = sm ? "Друг" : disp;
                string shownUser = sm ? "hidden" : friend.Username;
                string shownIp = StreamerPrivacyService.MaskIp(targetIp, sm);
                string pingStr = friend.PingMs >= 0 ? (" · " + friend.PingMs + " мс") : "";
                info.Children.Add(new TextBlock
                {
                    Text = (isOn ? "● " : "○ ") + shownDisp + " (@" + shownUser + ")",
                    Foreground = isOn ? TextMain : TextSub,
                    FontSize = 13.5,
                    FontWeight = FontWeights.SemiBold
                });
                info.Children.Add(new TextBlock
                {
                    Text = !string.IsNullOrEmpty(targetIp) ? ("IP: " + shownIp + pingStr) : "IP не обнаружен · оффлайн или вне сети",
                    Foreground = !string.IsNullOrEmpty(targetIp) ? AccentGreen : TextMuted,
                    FontSize = 11.5
                });
                row.Children.Add(info);
                card.Child = row;
                _vtFriendsPanel.Children.Add(card);
            }

            // Also list online Radmin peers not in Friends list
            var peers = (_me.RadminPeers ?? new List<DiscoveredPeer>()).Where(p => !string.IsNullOrWhiteSpace(p.Ip) && !shown.Contains(p.Username)).ToList();
            foreach (var p in peers)
            {
                var peer = p;
                string port = (_vtPortBox != null && !string.IsNullOrWhiteSpace(_vtPortBox.Text)) ? _vtPortBox.Text.Trim() : "7777";
                var card = new Border
                {
                    Background = BgInput,
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var row = new DockPanel();
                var btnConn = MakeButton("▶ Подключиться", AccentGreen, 134, 30);
                btnConn.Click += (s, e) => DirectConnectViceTwice(peer.Ip, port, peer.Username);
                DockPanel.SetDock(btnConn, Dock.Right);
                row.Children.Add(btnConn);

                bool smPeer = _cfg != null && _cfg.StreamerMode;
                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock { Text = "● " + (smPeer ? "Игрок" : peer.Username) + " (в сети)", Foreground = TextMain, FontSize = 13, FontWeight = FontWeights.SemiBold });
                info.Children.Add(new TextBlock { Text = "IP: " + StreamerPrivacyService.MaskIp(peer.Ip, smPeer), Foreground = AccentGreen, FontSize = 11.5 });
                row.Children.Add(info);
                card.Child = row;
                _vtFriendsPanel.Children.Add(card);
            }

            if (_vtFriendsPanel.Children.Count == 0)
            {
                _vtFriendsPanel.Children.Add(new TextBlock
                {
                    Text = "Список друзей пуст. Добавьте друга во вкладке «Друзья» или введите его IP вручную ниже.",
                    Foreground = TextSub,
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }

        private UIElement BuildCoopTwoTab()
        {
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(
                "Играть вдвоем (ViceTwice)",
                "Кооператив на двоих в GTA VI через ASI-плагин ViceTwice — работает через Tailscale, Radmin VPN и LAN.",
                "duo"));

            // Card 1: ViceTwice plugin installation
            var instBody = new StackPanel();
            _vtStatusBadge = new TextBlock { Text = "Проверка ViceTwice...", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = TextMain, Margin = new Thickness(0, 0, 0, 4) };
            _vtStatusDetail = new TextBlock { Text = "", FontSize = 12, Foreground = TextSub, Margin = new Thickness(0, 0, 0, 12), TextWrapping = TextWrapping.Wrap };
            instBody.Children.Add(_vtStatusBadge);
            instBody.Children.Add(_vtStatusDetail);

            var instBtns = new WrapPanel { Orientation = Orientation.Horizontal };
            var btnInstallVt = MakeButton("Установить ViceTwice в plugins", Primary, 240, 36);
            btnInstallVt.Margin = new Thickness(0, 0, 8, 8);
            btnInstallVt.Click += (s, e) =>
            {
                try
                {
                    string msg;
                    bool ok = InstallBundledViceTwice(out msg);
                    if (_vtFeedback != null) { _vtFeedback.Foreground = ok ? AccentGreen : AccentCoral; _vtFeedback.Text = msg; }
                }
                catch (Exception ex)
                {
                    if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Ошибка установки: " + ex.Message; }
                }
            };
            instBtns.Children.Add(btnInstallVt);

            _btnVtAutoUpdate = MakeButton("↻ Проверить / Обновить", BgInput, 200, 36);
            _btnVtAutoUpdate.Margin = new Thickness(0, 0, 8, 8);
            _btnVtAutoUpdate.ToolTip = "Проверить последнюю версию ViceTwice на git.gtahub.st и автоматически установить";
            _btnVtAutoUpdate.Click += (s, e) => CheckAndUpdateViceTwiceAsync(true);
            instBtns.Children.Add(_btnVtAutoUpdate);

            var btnPickAsi = MakeButton("Выбрать свой .asi...", BgInput, 165, 36);
            btnPickAsi.Margin = new Thickness(0, 0, 8, 8);
            btnPickAsi.Click += (s, e) =>
            {
                var ofd = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Выберите файл ViceTwice (.asi)",
                    Filter = "ASI плагин (*.asi)|*.asi|Все файлы|*.*"
                };
                if (ofd.ShowDialog() == true)
                {
                    try
                    {
                        string pdir = GetActivePluginsDir();
                        Directory.CreateDirectory(pdir);
                        string dst = Path.Combine(pdir, Path.GetFileName(ofd.FileName));
                        File.Copy(ofd.FileName, dst, true);
                        RefreshViceTwiceStatus();
                        RefreshInstalledMods();
                        if (_vtFeedback != null) { _vtFeedback.Foreground = AccentGreen; _vtFeedback.Text = "Скопировано в plugins: " + dst; }
                    }
                    catch (Exception ex)
                    {
                        if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Ошибка: " + ex.Message; }
                    }
                }
            };
            instBtns.Children.Add(btnPickAsi);

            var btnRemoveVt = MakeButton("Удалить из plugins", BgInput, 155, 36);
            btnRemoveVt.Margin = new Thickness(0, 0, 8, 8);
            btnRemoveVt.Click += (s, e) =>
            {
                string installed = FindInstalledViceTwiceAsi();
                if (!string.IsNullOrEmpty(installed) && File.Exists(installed))
                {
                    try
                    {
                        File.Delete(installed);
                        RefreshViceTwiceStatus();
                        RefreshInstalledMods();
                        if (_vtFeedback != null) { _vtFeedback.Foreground = TextSub; _vtFeedback.Text = "ViceTwice удалён из plugins."; }
                    }
                    catch (Exception ex)
                    {
                        if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Ошибка удаления: " + ex.Message; }
                    }
                }
            };
            instBtns.Children.Add(btnRemoveVt);

            var btnOpenPlugins = MakeButton("Открыть plugins", BgInput, 140, 36);
            btnOpenPlugins.Margin = new Thickness(0, 0, 0, 8);
            btnOpenPlugins.Click += (s, e) =>
            {
                try { string p = GetActivePluginsDir(); Directory.CreateDirectory(p); Process.Start("explorer.exe", p); } catch { }
            };
            instBtns.Children.Add(btnOpenPlugins);

            instBody.Children.Add(instBtns);
            var card1 = MakeCard("Плагин ViceTwice (v0.6.0 · EmberReD)", instBody, "coop");
            card1.Margin = new Thickness(22, 0, 22, 16);
            outer.Children.Add(card1);

            // Card 2: Session settings (vicetwice.ini) + Launch
            var sesBody = new StackPanel();
            _vtModeBox = new ComboBox { Width = 280, Height = 36 };
            _vtModeBox.Items.Add("Создать комнату (Host)");
            _vtModeBox.Items.Add("Подключиться к другу (Join)");
            _vtModeBox.Items.Add("Настроить в меню игры (Off)");
            _vtModeBox.SelectedIndex = Math.Max(0, Math.Min(2, _cfg.VtMode));
            _vtModeBox.SelectionChanged += (s, e) => { if (_vtModeBox.SelectedIndex >= 0) { _cfg.VtMode = _vtModeBox.SelectedIndex; SaveConfig(); } };

            string defaultIp = !string.IsNullOrWhiteSpace(_cfg.VtAddress) ? _cfg.VtAddress : DetectTailscaleIp();
            if (string.IsNullOrEmpty(defaultIp)) defaultIp = _radminIp;
            _vtAddressBox = MakeTextBox(defaultIp, 260);
            _vtAddressBox.LostFocus += (s, e) => { _cfg.VtAddress = (_vtAddressBox.Text ?? "").Trim(); SaveConfig(); };
            _vtPortBox = MakeTextBox(string.IsNullOrWhiteSpace(_cfg.VtPort) ? "7777" : _cfg.VtPort, 100);
            _vtPortBox.LostFocus += (s, e) => { _cfg.VtPort = (_vtPortBox.Text ?? "7777").Trim(); SaveConfig(); };

            sesBody.Children.Add(Field("Режим ViceTwice", _vtModeBox, 1));
            sesBody.Children.Add(Fields(Field("IP-адрес хоста (Tailscale / Radmin / LAN)", _vtAddressBox, 3), Field("Порт", _vtPortBox, 1)));

            var quickIpRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 12) };
            var btnUseTs = MakeButton("Мой Tailscale IP", BgInput, 145, 32);
            btnUseTs.Margin = new Thickness(0, 0, 8, 6);
            btnUseTs.Click += (s, e) =>
            {
                string ip = DetectTailscaleIp();
                if (!string.IsNullOrEmpty(ip)) { _vtAddressBox.Text = ip; _cfg.VtAddress = ip; SaveConfig(); if (_vtFeedback != null) { _vtFeedback.Foreground = AccentGreen; _vtFeedback.Text = "Подставлен Tailscale IP: " + ip; } }
                else if (_vtFeedback != null) { _vtFeedback.Foreground = AccentCoral; _vtFeedback.Text = "Tailscale IP не найден — запустите Tailscale."; }
            };
            quickIpRow.Children.Add(btnUseTs);

            var btnUseRadmin = MakeButton("Мой Radmin IP", BgInput, 135, 32);
            btnUseRadmin.Margin = new Thickness(0, 0, 8, 6);
            btnUseRadmin.Click += (s, e) =>
            {
                _radminIp = DetectRadminIp();
                _vtAddressBox.Text = _radminIp;
                _cfg.VtAddress = _radminIp; SaveConfig();
                if (_vtFeedback != null) { _vtFeedback.Foreground = AccentGreen; _vtFeedback.Text = "Подставлен Radmin IP: " + _radminIp; }
            };
            quickIpRow.Children.Add(btnUseRadmin);

            var btnCopyVtIp = MakeButton("Копировать IP", BgInput, 125, 32);
            btnCopyVtIp.Margin = new Thickness(0, 0, 0, 6);
            btnCopyVtIp.Click += (s, e) =>
            {
                string val = (_vtAddressBox.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(val))
                {
                    try { Clipboard.SetText(val); } catch { }
                    if (_vtFeedback != null) { _vtFeedback.Foreground = AccentGreen; _vtFeedback.Text = "Скопировано: " + val; }
                }
            };
            quickIpRow.Children.Add(btnCopyVtIp);
            sesBody.Children.Add(quickIpRow);

            var optsRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _vtFriendlyFire = new CheckBox { Content = "Огонь по своим", IsChecked = _cfg.VtFriendlyFire, Foreground = TextMain, Margin = new Thickness(0, 0, 18, 6) };
            _vtFriendlyFire.Click += (s, e) => { _cfg.VtFriendlyFire = _vtFriendlyFire.IsChecked == true; SaveConfig(); };
            _vtDoors = new CheckBox { Content = "Синхронизация дверей", IsChecked = _cfg.VtDoors, Foreground = TextMain, Margin = new Thickness(0, 0, 18, 6) };
            _vtDoors.Click += (s, e) => { _cfg.VtDoors = _vtDoors.IsChecked == true; SaveConfig(); };
            _vtCarFollow = new CheckBox { Content = "Следование машины", IsChecked = _cfg.VtCarFollow, Foreground = TextMain, Margin = new Thickness(0, 0, 18, 6) };
            _vtCarFollow.Click += (s, e) => { _cfg.VtCarFollow = _vtCarFollow.IsChecked == true; SaveConfig(); };
            _vtWorldSync = new CheckBox { Content = "Синхронизация мира", IsChecked = _cfg.VtWorldSync, Foreground = TextMain, Margin = new Thickness(0, 0, 0, 6) };
            _vtWorldSync.Click += (s, e) => { _cfg.VtWorldSync = _vtWorldSync.IsChecked == true; SaveConfig(); };
            optsRow.Children.Add(_vtFriendlyFire);
            optsRow.Children.Add(_vtDoors);
            optsRow.Children.Add(_vtCarFollow);
            optsRow.Children.Add(_vtWorldSync);
            sesBody.Children.Add(optsRow);

            var btnLaunchVt = MakeButton("▶  Запустить GTA VI вдвоем (ViceTwice)", Primary, 310, 44);
            btnLaunchVt.FontSize = 14;
            btnLaunchVt.FontWeight = FontWeights.Bold;
            btnLaunchVt.HorizontalAlignment = HorizontalAlignment.Left;
            btnLaunchVt.Click += (s, e) => LaunchViceTwiceGame();
            sesBody.Children.Add(btnLaunchVt);

            _vtFeedback = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12.5, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
            sesBody.Children.Add(_vtFeedback);

            var card2 = MakeCard("Подключение и запуск ViceTwice", sesBody, "connect");
            card2.Margin = new Thickness(22, 0, 22, 16);
            outer.Children.Add(card2);

            // Card 3: Direct friend connect & invites inside ViceTwice
            var frBody = new StackPanel();
            var frTop = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnRefFr = MakeButton("↻ Обновить", BgInput, 108, 30);
            btnRefFr.Click += (s, e) => RefreshViceTwiceFriends();
            DockPanel.SetDock(btnRefFr, Dock.Right);
            frTop.Children.Add(btnRefFr);
            frTop.Children.Add(new TextBlock
            {
                Text = "Нажмите «Подключиться», чтобы сразу запустить GTA VI с ViceTwice и подключиться к другу, или отправьте ему приглашение.",
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });
            frBody.Children.Add(frTop);

            _vtFriendsPanel = new StackPanel();
            frBody.Children.Add(_vtFriendsPanel);

            var card3 = MakeCard("Прямое подключение к другу (через лаунчер)", frBody, "friends");
            card3.Margin = new Thickness(22, 0, 22, 16);
            outer.Children.Add(card3);

            RefreshViceTwiceStatus();
            RefreshViceTwiceFriends();
            return outer;
        }
    }
}
