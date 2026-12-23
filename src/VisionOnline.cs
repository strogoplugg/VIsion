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
                    res.Name = map.ContainsKey("name") ? Convert.ToString(map["name"]) : "VISION Online";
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
                    "Собственный выделенный Rust-сервер VISION Online (60 TPS, AOI-сетка, Lua-режимы, SQLite, HTTP /api/status).",
                    "Native Rust VISION Online dedicated server (60 TPS, AOI grid, Lua gamemodes, SQLite, HTTP /api/status).",
                    "Власний виділений Rust-сервер VISION Online (60 TPS, AOI-сітка, Lua-режими, SQLite, HTTP /api/status)."),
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
            _voToggleBtn = MakeButton(GT("▶ Запустить VISION Online", "▶ Start VISION Online", "▶ Запустити VISION Online"), Primary, 226, 36);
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
                Text = "VISION Online Server готов к запуску.\r\n"
            };
            body.Children.Add(_voLogBox);

            return MakeCard(GT("VISION Online — Свой Rust-сервер (60 TPS)", "VISION Online — Native Rust Server (60 TPS)", "VISION Online — Власний Rust-сервер (60 TPS)"), body, "host");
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
                        _voToggleBtn.Content = ActionCaption(GT("▶ Запустить VISION Online", "▶ Start VISION Online", "▶ Запустити VISION Online"));
                        _voToggleBtn.Background = Primary;
                        _voToggleBtn.Foreground = BgSidebar;
                    }
                    if (_voStatusText != null)
                    {
                        _voStatusText.Foreground = TextSub;
                        _voStatusText.Text = "VISION Online Server остановлен.";
                    }
                }));

                _voServerProc.Start();
                _voServerProc.BeginOutputReadLine();
                _voServerProc.BeginErrorReadLine();

                _voToggleBtn.Content = ActionCaption(GT("■ Остановить VISION Online", "■ Stop VISION Online", "■ Зупинити VISION Online"));
                _voToggleBtn.Background = AccentCoral;
                _voToggleBtn.Foreground = TextMain;
                _voStatusText.Foreground = AccentGreen;
                _voStatusText.Text = "Запущен VISION Online Server (UDP :" + udpPort + ", HTTP :" + httpPort + ")";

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
                    AppendVisionOnlineLog("VISION Online Server остановлен пользователем.");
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
