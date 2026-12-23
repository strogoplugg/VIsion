using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReVIvedRadmin
{
    public sealed class VisionOnlineStatus
    {
        public bool Reachable;
        public string Name;
        public int ProtocolVersion;
        public int TickRate;
        public double Tps;
        public double AvgTickMs;
        public long UptimeSecs;
        public int PlayersOnline;
        public int MaxPlayers;
        public int VehiclesTotal;
        public int HttpRttMs;
        public string Error;
    }

    public partial class MainWindow
    {
        private Process _voServerProc;
        private TextBox _voHostBox;
        private TextBox _voUdpPortBox;
        private TextBox _voHttpPortBox;
        private TextBlock _voStatusText;
        private TextBlock _voMetricsText;
        private TextBox _voLogBox;
        private Button _voToggleBtn;

        // VIsiONLINE Server Browser (vision-master GET /api/servers)
        private TextBox _voMasterUrlBox;
        private TextBlock _voBrowserStatus;
        private StackPanel _voBrowserList;

        public sealed class VIsiOnlineServerItem
        {
            public string Id;
            public string Name;
            public string Address;
            public string Gamemode;
            public int ProtocolVersion;
            public int PlayersOnline;
            public int MaxPlayers;
            public double Tps;
            public bool RequiresAuth;
        }

        public static List<VIsiOnlineServerItem> QueryMasterServers(string masterBaseUrl, int timeoutMs, out string error)
        {
            error = null;
            var list = new List<VIsiOnlineServerItem>();
            string baseUrl = string.IsNullOrWhiteSpace(masterBaseUrl) ? "http://127.0.0.1:7780" : masterBaseUrl.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                baseUrl = "https://" + baseUrl;

            try
            {
                var req = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/servers");
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = "VISION-Launcher/" + SocialService.AppVersion;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    var ser = new JavaScriptSerializer();
                    var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root == null || !root.ContainsKey("servers")) return list;
                    var arr = root["servers"] as object[];
                    if (arr == null) return list;
                    foreach (var obj in arr)
                    {
                        var m = obj as Dictionary<string, object>;
                        if (m == null) continue;
                        list.Add(new VIsiOnlineServerItem
                        {
                            Id = m.ContainsKey("id") ? Convert.ToString(m["id"]) : "",
                            Name = m.ContainsKey("name") ? Convert.ToString(m["name"]) : "VIsiONLINE",
                            Address = m.ContainsKey("address") ? Convert.ToString(m["address"]) : "",
                            Gamemode = m.ContainsKey("gamemode") ? Convert.ToString(m["gamemode"]) : "Freeroam",
                            ProtocolVersion = m.ContainsKey("protocol_version") ? Convert.ToInt32(m["protocol_version"]) : 0,
                            PlayersOnline = m.ContainsKey("players_online") ? Convert.ToInt32(m["players_online"]) : 0,
                            MaxPlayers = m.ContainsKey("max_players") ? Convert.ToInt32(m["max_players"]) : 128,
                            Tps = m.ContainsKey("tps") ? Convert.ToDouble(m["tps"]) : 0.0,
                            RequiresAuth = m.ContainsKey("requires_auth") && Convert.ToBoolean(m["requires_auth"])
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return list;
        }

        private UIElement BuildVIsiOnlineBrowserCard()
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = GT(
                    "Живой список серверов VIsiONLINE из мастер-сервера (GET /api/servers). Укажите адрес вашего VPS (https://online.domain.com) или локальный http://127.0.0.1:7780.",
                    "Live VIsiONLINE server browser via vision-master (GET /api/servers). Enter your VPS HTTPS domain or local http://127.0.0.1:7780.",
                    "Живий список серверів VIsiONLINE з майстер-сервера (GET /api/servers)."),
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var top = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _voMasterUrlBox = MakeTextBox("http://127.0.0.1:7780", 260);
            _voMasterUrlBox.Margin = new Thickness(0, 0, 8, 4);
            var btnRefresh = MakeButton(GT("↻ Обновить серверы", "↻ Refresh servers", "↻ Оновити сервери"), BgInput, 175, 34);
            btnRefresh.Margin = new Thickness(0, 0, 0, 4);
            btnRefresh.Click += (s, e) => RefreshVIsiOnlineServersAsync();
            top.Children.Add(_voMasterUrlBox);
            top.Children.Add(btnRefresh);
            body.Children.Add(top);

            _voBrowserStatus = new TextBlock
            {
                Text = GT("Нажмите «Обновить серверы» для запроса к мастер-серверу VIsiONLINE.", "Click 'Refresh servers' to query vision-master.", "Натисніть «Оновити сервери»."),
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            body.Children.Add(_voBrowserStatus);

            _voBrowserList = new StackPanel();
            body.Children.Add(_voBrowserList);

            var card = MakeCard(GT("VIsiONLINE — Браузер серверов", "VIsiONLINE — Server Browser", "VIsiONLINE — Браузер серверів"), body, "browser");
            var fe = card as FrameworkElement;
            if (fe != null) fe.Margin = new Thickness(22, 0, 22, 16);
            return card;
        }

        private void RefreshVIsiOnlineServersAsync()
        {
            string url = _voMasterUrlBox != null ? _voMasterUrlBox.Text.Trim() : "http://127.0.0.1:7780";
            bool sm = _cfg != null && _cfg.StreamerMode;
            if (_voBrowserStatus != null)
            {
                _voBrowserStatus.Foreground = TextSub;
                _voBrowserStatus.Text = "Запрос списка серверов (" + StreamerPrivacyService.MaskIp(url, sm) + ")...";
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err;
                var servers = QueryMasterServers(url, 2500, out err);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_voBrowserStatus == null || _voBrowserList == null) return;
                    _voBrowserList.Children.Clear();
                    if (!string.IsNullOrEmpty(err))
                    {
                        _voBrowserStatus.Foreground = AccentCoral;
                        _voBrowserStatus.Text = "Мастер-сервер недоступен: " + err;
                        return;
                    }
                    if (servers.Count == 0)
                    {
                        _voBrowserStatus.Foreground = AccentWarn;
                        _voBrowserStatus.Text = "Мастер-сервер отвечает, но активных игровых серверов пока нет.";
                        return;
                    }
                    _voBrowserStatus.Foreground = AccentGreen;
                    _voBrowserStatus.Text = "Найдено серверов VIsiONLINE: " + servers.Count;

                    foreach (var srv in servers)
                    {
                        var row = new Border
                        {
                            Background = BgInput,
                            BorderBrush = BorderCol,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(10),
                            Padding = new Thickness(12, 8, 12, 8),
                            Margin = new Thickness(0, 0, 0, 6)
                        };
                        var dock = new DockPanel();
                        var btnSel = MakeButton(GT("Выбрать", "Select", "Обрати"), Primary, 108, 30);
                        btnSel.Foreground = BgSidebar;
                        DockPanel.SetDock(btnSel, Dock.Right);
                        var captured = srv;
                        btnSel.Click += (s2, e2) =>
                        {
                            string addr = captured.Address ?? "";
                            string h = addr;
                            string p = "7777";
                            int colon = addr.LastIndexOf(':');
                            if (colon > 0) { h = addr.Substring(0, colon); p = addr.Substring(colon + 1); }
                            if (_joinIp != null) _joinIp.Text = h;
                            if (_joinPort != null) _joinPort.Text = p;
                            _voBrowserStatus.Foreground = AccentGreen;
                            _voBrowserStatus.Text = "Выбран сервер: " + captured.Name + " (" + StreamerPrivacyService.MaskIp(addr, sm) + ")";
                        };
                        dock.Children.Add(btnSel);

                        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                        info.Children.Add(new TextBlock
                        {
                            Text = srv.Name + "  ·  " + srv.Gamemode + "  ·  v" + srv.ProtocolVersion,
                            Foreground = TextMain,
                            FontWeight = FontWeights.SemiBold,
                            FontSize = 13
                        });
                        info.Children.Add(new TextBlock
                        {
                            Text = string.Format(
                                System.Globalization.CultureInfo.InvariantCulture,
                                "{0}  ·  Игроки: {1}/{2}  ·  TPS: {3:0.0}{4}",
                                StreamerPrivacyService.MaskIp(srv.Address, sm),
                                srv.PlayersOnline, srv.MaxPlayers, srv.Tps,
                                srv.RequiresAuth ? "  ·  🔒 Auth" : ""),
                            Foreground = TextSub,
                            FontSize = 11.5
                        });
                        dock.Children.Add(info);
                        row.Child = dock;
                        _voBrowserList.Children.Add(row);
                    }
                }));
            });
        }

        /// <summary>
        /// Queries real GET http://host:httpPort/api/status from a VISION Online Rust server.
        /// Never fabricates status: returns Reachable=false with exact error if unreachable.
        /// </summary>
        public static VisionOnlineStatus QueryVisionOnlineStatus(string host, int httpPort, int timeoutMs)
        {
            var res = new VisionOnlineStatus();
            string cleanHost = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            if (cleanHost == "0.0.0.0") cleanHost = "127.0.0.1";
            if (httpPort < 1 || httpPort > 65535) httpPort = 7779;

            var sw = Stopwatch.StartNew();
            try
            {
                string url = "http://" + cleanHost + ":" + httpPort + "/api/status";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = "VISION-Launcher/" + SocialService.AppVersion;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    sw.Stop();
                    res.HttpRttMs = (int)sw.ElapsedMilliseconds;

                    var ser = new JavaScriptSerializer();
                    var map = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (map == null)
                    {
                        res.Error = "Некорректный JSON от /api/status";
                        return res;
                    }

                    res.Reachable = true;
                    res.Name = map.ContainsKey("name") ? Convert.ToString(map["name"]) : "VIsiONLINE";
                    res.ProtocolVersion = map.ContainsKey("protocol_version") ? Convert.ToInt32(map["protocol_version"]) : 0;
                    res.TickRate = map.ContainsKey("tick_rate") ? Convert.ToInt32(map["tick_rate"]) : 60;
                    res.Tps = map.ContainsKey("tps") ? Convert.ToDouble(map["tps"]) : 0.0;
                    res.AvgTickMs = map.ContainsKey("avg_tick_ms") ? Convert.ToDouble(map["avg_tick_ms"]) : 0.0;
                    res.UptimeSecs = map.ContainsKey("uptime_secs") ? Convert.ToInt64(map["uptime_secs"]) : 0;
                    res.PlayersOnline = map.ContainsKey("players_online") ? Convert.ToInt32(map["players_online"]) : 0;
                    res.MaxPlayers = map.ContainsKey("max_players") ? Convert.ToInt32(map["max_players"]) : 100;
                    res.VehiclesTotal = map.ContainsKey("vehicles_total") ? Convert.ToInt32(map["vehicles_total"]) : 0;
                }
            }
            catch (Exception ex)
            {
                res.Reachable = false;
                res.Error = ex.Message;
            }
            return res;
        }

        private UIElement BuildVisionOnlineServerCard()
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = GT(
                    "Собственный выделенный Rust-сервер VIsiONLINE (60 TPS, AOI-сетка, Lua-режимы, SQLite, HTTP /api/status).",
                    "Native Rust VIsiONLINE dedicated server (60 TPS, AOI grid, Lua gamemodes, SQLite, HTTP /api/status).",
                    "Власний виділений Rust-сервер VIsiONLINE (60 TPS, AOI-сітка, Lua-режими, SQLite, HTTP /api/status)."),
                Foreground = TextSub,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _voHostBox = MakeTextBox("127.0.0.1", 150);
            _voUdpPortBox = MakeTextBox("7777", 74);
            _voHttpPortBox = MakeTextBox("7779", 74);

            row.Children.Add(LabeledField(GT("Хост проверки", "Status Host", "Хост перевірки"), _voHostBox));
            row.Children.Add(LabeledField("UDP", _voUdpPortBox));
            row.Children.Add(LabeledField("HTTP API", _voHttpPortBox));
            body.Children.Add(row);

            var btns = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
            _voToggleBtn = MakeButton(GT("▶ Запустить VIsiONLINE", "▶ Start VIsiONLINE", "▶ Запустити VIsiONLINE"), Primary, 226, 36);
            _voToggleBtn.Foreground = BgSidebar;
            _voToggleBtn.Margin = new Thickness(0, 0, 8, 6);
            _voToggleBtn.Click += (s, e) =>
            {
                if (_voServerProc == null || _voServerProc.HasExited) StartVisionOnlineServer();
                else StopVisionOnlineServer();
            };

            var btnProbe = MakeButton(GT("↻ Проверить /api/status", "↻ Check /api/status", "↻ Перевірити /api/status"), BgInput, 200, 36);
            btnProbe.Margin = new Thickness(0, 0, 8, 6);
            btnProbe.Click += (s, e) => ProbeVisionOnlineAsync();

            btns.Children.Add(_voToggleBtn);
            btns.Children.Add(btnProbe);
            body.Children.Add(btns);

            _voStatusText = new TextBlock
            {
                Text = GT("Статус: Не проверено (нажмите «Запустить» или «Проверить /api/status»)", "Status: Not checked", "Статус: Не перевірено"),
                Foreground = TextSub,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            };
            _voMetricsText = new TextBlock
            {
                Text = "",
                Foreground = AccentGreen,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            body.Children.Add(_voStatusText);
            body.Children.Add(_voMetricsText);

            _voLogBox = new TextBox
            {
                Height = 110,
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Text = "VIsiONLINE Server готов к запуску.\r\n"
            };
            body.Children.Add(_voLogBox);

            return MakeCard(GT("VIsiONLINE — Свой Rust-сервер (60 TPS)", "VIsiONLINE — Native Rust Server (60 TPS)", "VIsiONLINE — Власний Rust-сервер (60 TPS)"), body, "host");
        }

        private StackPanel LabeledField(string label, FrameworkElement field)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 4) };
            sp.Children.Add(new TextBlock { Text = label, Foreground = TextSub, FontSize = 11.5, Margin = new Thickness(2, 0, 0, 3) });
            sp.Children.Add(field);
            return sp;
        }

        private void AppendVisionOnlineLog(string line)
        {
            if (string.IsNullOrEmpty(line) || _voLogBox == null) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _voLogBox.AppendText(line + Environment.NewLine);
                _voLogBox.ScrollToEnd();
            }));
        }

        private void StartVisionOnlineServer()
        {
            string exePath = Path.Combine(_rootDir, "server", "vision-server.exe");
            if (!File.Exists(exePath))
            {
                _voStatusText.Foreground = AccentCoral;
                _voStatusText.Text = "Не найден server\\vision-server.exe";
                return;
            }

            int udpPort = 7777;
            int httpPort = 7779;
            int.TryParse(_voUdpPortBox != null ? _voUdpPortBox.Text.Trim() : "7777", out udpPort);
            int.TryParse(_voHttpPortBox != null ? _voHttpPortBox.Text.Trim() : "7779", out httpPort);
            if (udpPort < 1024 || udpPort > 65535) udpPort = 7777;
            if (httpPort < 1024 || httpPort > 65535) httpPort = 7779;

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.Combine(_rootDir, "server"),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.EnvironmentVariables["VISION_UDP_BIND"] = "0.0.0.0:" + udpPort;
            psi.EnvironmentVariables["VISION_HTTP_BIND"] = "0.0.0.0:" + httpPort;
            psi.EnvironmentVariables["VISION_DB_PATH"] = Path.Combine(_dataDir, "vision-online.db");
            string gmPath = Path.Combine(_rootDir, "server", "gamemodes", "freeroam.lua");
            if (File.Exists(gmPath)) psi.EnvironmentVariables["VISION_GAMEMODE"] = gmPath;

            try
            {
                _voServerProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _voServerProc.OutputDataReceived += (s, ev) => AppendVisionOnlineLog(ev.Data);
                _voServerProc.ErrorDataReceived += (s, ev) => AppendVisionOnlineLog("[ERR] " + ev.Data);
                _voServerProc.Exited += (s, ev) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_voToggleBtn != null)
                    {
                        _voToggleBtn.Content = ActionCaption(GT("▶ Запустить VIsiONLINE", "▶ Start VIsiONLINE", "▶ Запустити VIsiONLINE"));
                        _voToggleBtn.Background = Primary;
                        _voToggleBtn.Foreground = BgSidebar;
                    }
                    if (_voStatusText != null)
                    {
                        _voStatusText.Foreground = TextSub;
                        _voStatusText.Text = "VIsiONLINE Server остановлен.";
                    }
                }));

                _voServerProc.Start();
                _voServerProc.BeginOutputReadLine();
                _voServerProc.BeginErrorReadLine();

                _voToggleBtn.Content = ActionCaption(GT("■ Остановить VIsiONLINE", "■ Stop VIsiONLINE", "■ Зупинити VIsiONLINE"));
                _voToggleBtn.Background = AccentCoral;
                _voToggleBtn.Foreground = TextMain;
                _voStatusText.Foreground = AccentGreen;
                _voStatusText.Text = "Запущен VIsiONLINE Server (UDP :" + udpPort + ", HTTP :" + httpPort + ")";

                // Auto-probe /api/status after startup settles
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(700);
                    Dispatcher.BeginInvoke(new Action(ProbeVisionOnlineAsync));
                });
            }
            catch (Exception ex)
            {
                _voStatusText.Foreground = AccentCoral;
                _voStatusText.Text = "Ошибка запуска vision-server.exe: " + ex.Message;
            }
        }

        private void StopVisionOnlineServer()
        {
            try
            {
                if (_voServerProc != null && !_voServerProc.HasExited)
                {
                    _voServerProc.Kill();
                    AppendVisionOnlineLog("VIsiONLINE Server остановлен пользователем.");
                }
            }
            catch { }
            finally { _voServerProc = null; }
        }

        private void ProbeVisionOnlineAsync()
        {
            string host = _voHostBox != null ? _voHostBox.Text.Trim() : "127.0.0.1";
            int httpPort = 7779;
            int.TryParse(_voHttpPortBox != null ? _voHttpPortBox.Text.Trim() : "7779", out httpPort);
            bool sm = _cfg != null && _cfg.StreamerMode;

            if (_voStatusText != null)
            {
                _voStatusText.Foreground = TextSub;
                _voStatusText.Text = "Опрос /api/status (" + StreamerPrivacyService.MaskIp(host, sm) + ":" + httpPort + ")...";
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                var st = QueryVisionOnlineStatus(host, httpPort, 2000);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_voStatusText == null || _voMetricsText == null) return;
                    if (st.Reachable)
                    {
                        _voStatusText.Foreground = AccentGreen;
                        _voStatusText.Text = "● Онлайн: " + st.Name + " (Протокол v" + st.ProtocolVersion + " · HTTP RTT " + st.HttpRttMs + " мс)";
                        _voMetricsText.Text = string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "Игроки: {0}/{1}  ·  TPS: {2:0.0}/{3}  ·  Тик: {4:0.00} мс  ·  Транспорт: {5}  ·  Аптайм: {6} с",
                            st.PlayersOnline, st.MaxPlayers, st.Tps, st.TickRate, st.AvgTickMs, st.VehiclesTotal, st.UptimeSecs);
                    }
                    else
                    {
                        _voStatusText.Foreground = AccentCoral;
                        _voStatusText.Text = "○ Сервер недоступен: " + (st.Error ?? "нет ответа");
                        _voMetricsText.Text = "";
                    }
                }));
            });
        }
    }
}
