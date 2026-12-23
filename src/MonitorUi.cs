using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ReVIvedRadmin
{
    /// <summary>
    /// Compact, click-through Liquid Glass in-game telemetry overlay (network + hardware).
    /// Respects Streamer Mode and displays honest "Нет данных" / "Тайм-аут" states.
    /// </summary>
    public sealed class MonitorOverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private readonly Border _dot;
        private readonly TextBlock _netLine;
        private readonly TextBlock _hwLine;
        private readonly TextBlock _fpsLine;

        public MonitorOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            Left = Math.Max(16, SystemParameters.PrimaryScreenWidth - 340);
            Top = 18;

            var pill = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 14, 8),
                Background = new SolidColorBrush(Color.FromArgb(214, 8, 28, 20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 100, 237, 171))
            };

            var stack = new StackPanel();
            var topRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _dot = new Border
            {
                Width = 8, Height = 8, CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromRgb(100, 237, 171)),
                Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
            };
            _netLine = new TextBlock
            {
                Text = "VISION Monitor · Ожидание...",
                Foreground = new SolidColorBrush(Color.FromRgb(255, 247, 235)),
                FontFamily = MainWindow.RoundFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            topRow.Children.Add(_dot);
            topRow.Children.Add(_netLine);
            stack.Children.Add(topRow);

            _hwLine = new TextBlock
            {
                Text = "CPU — · GPU — · RAM —",
                Foreground = new SolidColorBrush(Color.FromRgb(208, 223, 214)),
                FontFamily = MainWindow.RoundFont,
                FontSize = 11,
                Margin = new Thickness(16, 2, 0, 0)
            };
            stack.Children.Add(_hwLine);

            _fpsLine = new TextBlock
            {
                Text = "Игровой RTT: Нет данных · FPS: Нет данных",
                Foreground = new SolidColorBrush(Color.FromRgb(166, 189, 177)),
                FontFamily = MainWindow.RoundFont,
                FontSize = 10.5,
                Margin = new Thickness(16, 1, 0, 0)
            };
            stack.Children.Add(_fpsLine);

            pill.Child = stack;
            Content = pill;

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            };
        }

        public void UpdateData(NetworkWindowStats net, HardwareWindowStats hw, bool streamerMode)
        {
            if (net != null)
            {
                string rtt = net.CurrentTimedOut
                    ? "Тайм-аут"
                    : (net.CurrentHostRttMs.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} мс", net.CurrentHostRttMs.Value) : "—");
                string netTag = streamerMode ? "PRIVATE" : (net.NetworkType ?? "—");
                _netLine.Text = string.Format(CultureInfo.InvariantCulture, "RTT: {0}  ·  Потери: {1:0.#}%  ·  {2}", rtt, net.PacketLossPercent, netTag);

                Color dotCol = net.Stability == ConnectionStability.Stable ? Color.FromRgb(100, 237, 171)
                    : (net.Stability == ConnectionStability.Timeout || net.Stability == ConnectionStability.PacketLoss ? Color.FromRgb(255, 97, 113)
                    : Color.FromRgb(255, 198, 92));
                _dot.Background = new SolidColorBrush(dotCol);
            }

            if (hw != null && hw.Current != null)
            {
                var c = hw.Current;
                string cpu = c.CpuPercent.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0:0}%", c.CpuPercent.Value) : "—";
                string gpu = c.GpuPercent.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0:0}%", c.GpuPercent.Value) : "Нет данных";
                string ram = (c.RamUsedMb.HasValue && c.RamTotalMb.HasValue)
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.1}/{1:0.0} ГБ", c.RamUsedMb.Value / 1024.0, c.RamTotalMb.Value / 1024.0)
                    : "—";
                string vram = (c.VramUsedMb.HasValue && c.VramTotalMb.HasValue)
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.1}/{1:0.0} ГБ", c.VramUsedMb.Value / 1024.0, c.VramTotalMb.Value / 1024.0)
                    : "Нет данных";
                _hwLine.Text = string.Format(CultureInfo.InvariantCulture, "CPU {0} · GPU {1} · RAM {2} · VRAM {3}", cpu, gpu, ram, vram);

                string gRtt = (net != null && net.CurrentGameRttMs.HasValue)
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} мс", net.CurrentGameRttMs.Value)
                    : "Нет данных";
                string fps = c.Fps.HasValue
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0} FPS ({1:0.0} мс)", c.Fps.Value, c.FrameTimeMs ?? 0)
                    : "Нет данных";
                _fpsLine.Text = "Игровой RTT: " + gRtt + "  ·  FPS: " + fps;
            }
        }
    }

    public partial class MainWindow
    {
        private NetworkMonitorService _netMonitor;
        private HardwareMonitorService _hwMonitor;
        private MonitorOverlayWindow _monOverlay;
        private int _monWindowSec = 60;
        private bool _monEnabled = false;

        // UI refs
        private TextBox _monHostBox;
        private CheckBox _monActiveToggle;
        private CheckBox _monOverlayToggle;
        private RadioButton _monWin60;
        private RadioButton _monWin300;
        private Border _monStabilityBadge;
        private TextBlock _monStabilityText;
        private TextBlock _monHostRttVal, _monHostRttSub;
        private TextBlock _monGameRttVal, _monGameRttSub;
        private TextBlock _monLossJitterVal, _monLossJitterSub;
        private TextBlock _monCpuVal, _monCpuSub;
        private TextBlock _monGpuVal, _monGpuSub;
        private TextBlock _monRamVal, _monRamSub;
        private TextBlock _monVramVal, _monVramSub;
        private TextBlock _monFpsVal, _monFpsSub;
        private Canvas _monNetCanvas;
        private Canvas _monHwCanvas;
        private TextBlock _monNetScaleLbl;
        private TextBlock _monHwScaleLbl;
        private StackPanel _monEventsPanel;

        private void InitMonitorServices()
        {
            if (_netMonitor == null)
            {
                _netMonitor = new NetworkMonitorService();
                _netMonitor.OnSampleRecorded += stats =>
                {
                    Dispatcher.BeginInvoke(new Action(() => RefreshMonitorUi()));
                };
            }
            if (_hwMonitor == null)
            {
                _hwMonitor = new HardwareMonitorService();
                _hwMonitor.OnSampleRecorded += stats =>
                {
                    Dispatcher.BeginInvoke(new Action(() => RefreshMonitorUi()));
                };
            }
        }

        private void StopMonitorServices()
        {
            _monEnabled = false;
            try { if (_netMonitor != null) _netMonitor.Stop(); } catch { }
            try { if (_hwMonitor != null) _hwMonitor.Stop(); } catch { }
            try { if (_monOverlay != null) { _monOverlay.Close(); _monOverlay = null; } } catch { }
        }

        private void DisposeMonitorServices()
        {
            StopMonitorServices();
            try { if (_netMonitor != null) { _netMonitor.Dispose(); _netMonitor = null; } } catch { }
            try { if (_hwMonitor != null) { _hwMonitor.Dispose(); _hwMonitor = null; } } catch { }
        }

        private string ResolveMonitorStatusJsonPath()
        {
            string baseDir = !string.IsNullOrWhiteSpace(_cfg.AppDataDir) ? _cfg.AppDataDir : _dataDir;
            return System.IO.Path.Combine(baseDir, "revived-client-status.json");
        }

        private void SetMonitoringActive(bool active)
        {
            InitMonitorServices();
            _monEnabled = active;
            if (active)
            {
                string host = _monHostBox != null ? (_monHostBox.Text ?? "").Trim() : "";
                if (string.IsNullOrWhiteSpace(host))
                    host = !string.IsNullOrWhiteSpace(_cfg.LastJoinHost) ? _cfg.LastJoinHost : (!string.IsNullOrWhiteSpace(_activeSidebarIp) ? _activeSidebarIp : "127.0.0.1");
                if (_monHostBox != null && string.IsNullOrWhiteSpace(_monHostBox.Text)) _monHostBox.Text = host;

                string statusPath = ResolveMonitorStatusJsonPath();
                _netMonitor.Configure(host, statusPath, 1000, 1200);
                _hwMonitor.SetStatusJsonPath(statusPath);
                _netMonitor.Start();
                _hwMonitor.Start();
            }
            else
            {
                if (_netMonitor != null) _netMonitor.Stop();
                if (_hwMonitor != null) _hwMonitor.Stop();
            }
            RefreshMonitorUi();
        }

        private void SetMonitorOverlayActive(bool active)
        {
            if (active)
            {
                if (_monOverlay == null)
                {
                    _monOverlay = new MonitorOverlayWindow();
                    _monOverlay.Show();
                }
                if (!_monEnabled)
                {
                    if (_monActiveToggle != null) _monActiveToggle.IsChecked = true;
                    SetMonitoringActive(true);
                }
            }
            else
            {
                if (_monOverlay != null)
                {
                    try { _monOverlay.Close(); } catch { }
                    _monOverlay = null;
                }
            }
        }

        private UIElement BuildMonitorTab()
        {
            InitMonitorServices();
            var outer = new StackPanel();
            outer.Children.Add(HeaderBlock(L.T("mon_title"), L.T("mon_sub"), "tab_settings.jpg"));

            // Control bar card
            var ctrlStack = new StackPanel();
            var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            _monStabilityText = new TextBlock { Text = "● Остановлен", Foreground = TextSub, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _monStabilityBadge = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 5, 12, 5),
                Child = _monStabilityText,
                Margin = new Thickness(10, 0, 0, 0)
            };
            DockPanel.SetDock(_monStabilityBadge, Dock.Right);
            topRow.Children.Add(_monStabilityBadge);

            var btnApplyHost = MakeButton("Применить хост", BgInput, 148, 34);
            btnApplyHost.Margin = new Thickness(8, 0, 0, 0);
            btnApplyHost.Click += (s, e) =>
            {
                if (_netMonitor != null)
                {
                    _netMonitor.Configure(_monHostBox.Text.Trim(), ResolveMonitorStatusJsonPath(), 1000, 1200);
                    RefreshMonitorUi();
                }
            };
            DockPanel.SetDock(btnApplyHost, Dock.Right);
            topRow.Children.Add(btnApplyHost);

            string initHost = !string.IsNullOrWhiteSpace(_cfg.LastJoinHost) ? _cfg.LastJoinHost : (!string.IsNullOrWhiteSpace(_activeSidebarIp) ? _activeSidebarIp : "127.0.0.1");
            _monHostBox = MakeTextBox(initHost, 240);
            _monHostBox.Width = double.NaN;
            if (_cfg != null && _cfg.StreamerMode)
                _monHostBox.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10 };
            topRow.Children.Add(_monHostBox);
            ctrlStack.Children.Add(Field(L.T("net_host_addr") + " (Radmin / Tailscale / LAN):", topRow, 1));

            var togglesRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            _monActiveToggle = new CheckBox { Content = L.T("mon_enable"), IsChecked = _monEnabled, Margin = new Thickness(0, 0, 20, 6) };
            _monActiveToggle.Click += (s, e) => SetMonitoringActive(_monActiveToggle.IsChecked == true);

            _monOverlayToggle = new CheckBox { Content = L.T("mon_overlay"), IsChecked = _monOverlay != null, Margin = new Thickness(0, 0, 20, 6) };
            _monOverlayToggle.Click += (s, e) => SetMonitorOverlayActive(_monOverlayToggle.IsChecked == true);

            _monWin60 = new RadioButton { GroupName = "VisionMonWin", Content = "60 сек", IsChecked = _monWindowSec == 60, Margin = new Thickness(0, 0, 14, 6) };
            _monWin300 = new RadioButton { GroupName = "VisionMonWin", Content = "5 мин", IsChecked = _monWindowSec == 300, Margin = new Thickness(0, 0, 0, 6) };
            _monWin60.Click += (s, e) => { _monWindowSec = 60; RefreshMonitorUi(); };
            _monWin300.Click += (s, e) => { _monWindowSec = 300; RefreshMonitorUi(); };

            togglesRow.Children.Add(_monActiveToggle);
            togglesRow.Children.Add(_monOverlayToggle);
            togglesRow.Children.Add(_monWin60);
            togglesRow.Children.Add(_monWin300);
            ctrlStack.Children.Add(togglesRow);

            outer.Children.Add(MakeCard("Управление мониторингом", ctrlStack, "radar"));

            // Metric tiles grid (Network + Hardware)
            var metricsGrid = new Grid { MaxWidth = 1320, Margin = new Thickness(22, 0, 22, 16) };
            for (int c = 0; c < 4; c++) metricsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            metricsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            metricsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var tHost = MakeMonitorTile("ПК друга (ICMP RTT)", out _monHostRttVal, out _monHostRttSub);
            var tGame = MakeMonitorTile("Игровой сервис (RTT)", out _monGameRttVal, out _monGameRttSub);
            var tLoss = MakeMonitorTile("Потери / Джиттер", out _monLossJitterVal, out _monLossJitterSub);
            var tFps = MakeMonitorTile("FPS / Время кадра", out _monFpsVal, out _monFpsSub);
            var tCpu = MakeMonitorTile("Процессор (CPU)", out _monCpuVal, out _monCpuSub);
            var tGpu = MakeMonitorTile("Видеокарта (GPU)", out _monGpuVal, out _monGpuSub);
            var tRam = MakeMonitorTile("Память (RAM)", out _monRamVal, out _monRamSub);
            var tVram = MakeMonitorTile("Видеопамять (VRAM)", out _monVramVal, out _monVramSub);

            Grid.SetRow(tHost, 0); Grid.SetColumn(tHost, 0);
            Grid.SetRow(tGame, 0); Grid.SetColumn(tGame, 1);
            Grid.SetRow(tLoss, 0); Grid.SetColumn(tLoss, 2);
            Grid.SetRow(tFps, 0); Grid.SetColumn(tFps, 3);
            Grid.SetRow(tCpu, 1); Grid.SetColumn(tCpu, 0);
            Grid.SetRow(tGpu, 1); Grid.SetColumn(tGpu, 1);
            Grid.SetRow(tRam, 1); Grid.SetColumn(tRam, 2);
            Grid.SetRow(tVram, 1); Grid.SetColumn(tVram, 3);
            metricsGrid.Children.Add(tHost); metricsGrid.Children.Add(tGame); metricsGrid.Children.Add(tLoss); metricsGrid.Children.Add(tFps);
            metricsGrid.Children.Add(tCpu); metricsGrid.Children.Add(tGpu); metricsGrid.Children.Add(tRam); metricsGrid.Children.Add(tVram);
            outer.Children.Add(metricsGrid);

            // Live Charts side-by-side
            var chartsGrid = new Grid { MaxWidth = 1320, Margin = new Thickness(22, 0, 22, 16) };
            chartsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            chartsGrid.ColumnDefinitions.Add(new ColumnDefinition());

            var netChartWrap = new StackPanel();
            _monNetScaleLbl = new TextBlock { Text = "Задержка ICMP RTT (мс) · 60 сек", Foreground = TextSub, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
            _monNetCanvas = new Canvas { Height = 165, Background = BgSidebar, ClipToBounds = true };
            _monNetCanvas.SizeChanged += (s, e) => RefreshMonitorUi();
            netChartWrap.Children.Add(_monNetScaleLbl);
            netChartWrap.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderBrush = BorderCol, BorderThickness = new Thickness(1), ClipToBounds = true, Child = _monNetCanvas });
            var netChartCard = MakeCard("График задержки сети", netChartWrap, "connect");
            netChartCard.Margin = new Thickness(0, 0, 8, 0);

            var hwChartWrap = new StackPanel();
            _monHwScaleLbl = new TextBlock { Text = "CPU (зелёный) и GPU (янтарный), % · 60 сек", Foreground = TextSub, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
            _monHwCanvas = new Canvas { Height = 165, Background = BgSidebar, ClipToBounds = true };
            _monHwCanvas.SizeChanged += (s, e) => RefreshMonitorUi();
            hwChartWrap.Children.Add(_monHwScaleLbl);
            hwChartWrap.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderBrush = BorderCol, BorderThickness = new Thickness(1), ClipToBounds = true, Child = _monHwCanvas });
            var hwChartCard = MakeCard("График загрузки CPU / GPU", hwChartWrap, "settings");
            hwChartCard.Margin = new Thickness(8, 0, 0, 0);

            Grid.SetColumn(netChartCard, 0);
            Grid.SetColumn(hwChartCard, 1);
            chartsGrid.Children.Add(netChartCard);
            chartsGrid.Children.Add(hwChartCard);
            outer.Children.Add(chartsGrid);

            // Spike & Disconnect event log
            _monEventsPanel = new StackPanel();
            outer.Children.Add(MakeCard("История скачков задержки и разрывов связи", _monEventsPanel, "recent"));

            RefreshMonitorUi();
            return outer;
        }

        private Border MakeMonitorTile(string title, out TextBlock valTb, out TextBlock subTb)
        {
            var box = new StackPanel();
            box.Children.Add(new TextBlock { Text = title, Foreground = TextSub, FontSize = 11.5, FontWeight = FontWeights.SemiBold });
            valTb = new TextBlock { Text = "—", Foreground = TextMain, FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 2) };
            subTb = new TextBlock { Text = "Ожидание данных", Foreground = TextMuted, FontSize = 11, TextWrapping = TextWrapping.Wrap };
            box.Children.Add(valTb);
            box.Children.Add(subTb);
            return new Border
            {
                Background = BgCard,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(5),
                Child = box
            };
        }

        private void RefreshMonitorUi()
        {
            if (_netMonitor == null || _hwMonitor == null) return;
            var net = _netMonitor.GetStats(_monWindowSec);
            var hw = _hwMonitor.GetStats(_monWindowSec);
            bool sm = _cfg != null && _cfg.StreamerMode;

            if (_monOverlay != null) _monOverlay.UpdateData(net, hw, sm);
            if (_monHostRttVal == null) return;

            // Stability badge
            if (!_monEnabled)
            {
                _monStabilityText.Text = "● Остановлен";
                _monStabilityText.Foreground = TextSub;
            }
            else if (net.Stability == ConnectionStability.Stable)
            {
                _monStabilityText.Text = "● Соединение стабильно (" + net.NetworkType + ")";
                _monStabilityText.Foreground = AccentGreen;
            }
            else if (net.Stability == ConnectionStability.Timeout)
            {
                _monStabilityText.Text = "● Тайм-аут / нет ответа";
                _monStabilityText.Foreground = AccentCoral;
            }
            else if (net.Stability == ConnectionStability.PacketLoss)
            {
                _monStabilityText.Text = "● Потери пакетов (" + net.PacketLossPercent.ToString("0.#", CultureInfo.InvariantCulture) + "%)";
                _monStabilityText.Foreground = AccentCoral;
            }
            else
            {
                _monStabilityText.Text = net.Stability == ConnectionStability.HighLatency ? "● Высокая задержка" : "● Нестабильный джиттер";
                _monStabilityText.Foreground = AccentWarn;
            }

            // Network tiles
            if (net.CurrentTimedOut)
            {
                _monHostRttVal.Text = "Тайм-аут";
                _monHostRttVal.Foreground = AccentCoral;
            }
            else if (net.CurrentHostRttMs.HasValue)
            {
                _monHostRttVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} мс", net.CurrentHostRttMs.Value);
                _monHostRttVal.Foreground = net.CurrentHostRttMs.Value <= 50 ? AccentGreen : (net.CurrentHostRttMs.Value <= 100 ? AccentWarn : AccentCoral);
            }
            else
            {
                _monHostRttVal.Text = "—";
                _monHostRttVal.Foreground = TextSub;
            }
            _monHostRttSub.Text = net.AvgHostRttMs.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "Сред: {0:0.0} мс · Пик: {1:0.0} мс", net.AvgHostRttMs.Value, net.MaxHostRttMs ?? 0)
                : "Нет замеров";

            if (net.CurrentGameRttMs.HasValue)
            {
                _monGameRttVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} мс", net.CurrentGameRttMs.Value);
                _monGameRttVal.Foreground = AccentGreen;
                _monGameRttSub.Text = "Подтверждённый игровой RTT";
            }
            else
            {
                _monGameRttVal.Text = "Нет данных";
                _monGameRttVal.Foreground = TextSub;
                _monGameRttSub.Text = "ICMP не подменяет игровой пинг";
            }

            _monLossJitterVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.#}% / {1}",
                net.PacketLossPercent,
                net.JitterMs.HasValue ? (net.JitterMs.Value.ToString("0.0", CultureInfo.InvariantCulture) + " мс") : "—");
            _monLossJitterVal.Foreground = net.PacketLossPercent >= 5 ? AccentCoral : AccentGreen;
            _monLossJitterSub.Text = "Сеть: " + net.NetworkType + " · Точек: " + net.SampleCount;

            // Hardware tiles
            var hc = hw.Current;
            if (hc != null && hc.CpuPercent.HasValue)
            {
                _monCpuVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", hc.CpuPercent.Value);
                _monCpuSub.Text = string.Format(CultureInfo.InvariantCulture, "Сред: {0:0.0}% · Пик: {1:0.0}%", hw.AvgCpu ?? 0, hw.MaxCpu ?? 0);
            }
            else { _monCpuVal.Text = "Нет данных"; _monCpuSub.Text = ""; }

            if (hc != null && hc.GpuPercent.HasValue)
            {
                _monGpuVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0}%", hc.GpuPercent.Value);
                _monGpuSub.Text = string.Format(CultureInfo.InvariantCulture, "{0} · Пик: {1:0}%", string.IsNullOrWhiteSpace(hc.GpuName) ? "GPU" : hc.GpuName, hw.MaxGpu ?? 0);
            }
            else { _monGpuVal.Text = "Нет данных"; _monGpuSub.Text = "NVML/GPU API недоступен"; }

            if (hc != null && hc.RamUsedMb.HasValue && hc.RamTotalMb.HasValue)
            {
                _monRamVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.1} ГБ", hc.RamUsedMb.Value / 1024.0);
                _monRamSub.Text = string.Format(CultureInfo.InvariantCulture, "из {0:0.1} ГБ ({1:0.#}%)", hc.RamTotalMb.Value / 1024.0, hc.RamPercent ?? 0);
            }
            else { _monRamVal.Text = "Нет данных"; _monRamSub.Text = ""; }

            if (hc != null && hc.VramUsedMb.HasValue && hc.VramTotalMb.HasValue)
            {
                _monVramVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.1} ГБ", hc.VramUsedMb.Value / 1024.0);
                _monVramSub.Text = string.Format(CultureInfo.InvariantCulture, "из {0:0.1} ГБ ({1:0.#}%)", hc.VramTotalMb.Value / 1024.0, hc.VramPercent ?? 0);
            }
            else { _monVramVal.Text = "Нет данных"; _monVramSub.Text = "Нет API видеопамяти"; }

            if (hc != null && hc.Fps.HasValue)
            {
                _monFpsVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0} FPS", hc.Fps.Value);
                _monFpsSub.Text = string.Format(CultureInfo.InvariantCulture, "Кадр: {0:0.0} мс", hc.FrameTimeMs ?? 0);
            }
            else
            {
                _monFpsVal.Text = "Нет данных";
                _monFpsSub.Text = "Без внедрения в процессы";
            }

            // Graphs
            string winLbl = _monWindowSec == 300 ? "5 мин" : "60 сек";
            _monNetScaleLbl.Text = "Задержка ICMP RTT (мс) · окно " + winLbl;
            _monHwScaleLbl.Text = "CPU (зелёный) и GPU (янтарный), % · окно " + winLbl;
            RenderNetGraph(_monNetCanvas, net);
            RenderHwGraph(_monHwCanvas, hw);

            // Events list
            _monEventsPanel.Children.Clear();
            if (net.Events == null || net.Events.Count == 0)
            {
                _monEventsPanel.Children.Add(new TextBlock { Text = "Скачков задержки и разрывов связи пока не зафиксировано.", Foreground = TextMuted, FontSize = 12 });
            }
            else
            {
                int shown = Math.Min(net.Events.Count, 15);
                for (int i = 0; i < shown; i++)
                {
                    var ev = net.Events[i];
                    Brush col = ev.Kind == "recovered" ? AccentGreen : (ev.Kind == "spike" ? AccentWarn : AccentCoral);
                    _monEventsPanel.Children.Add(new TextBlock
                    {
                        Text = string.Format(CultureInfo.InvariantCulture, "[{0}] {1}",
                            ev.TimestampUtc.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                            StreamerPrivacyService.MaskIp(ev.Message, sm)),
                        Foreground = col,
                        FontSize = 12,
                        Margin = new Thickness(0, 0, 0, 3),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }
        }

        private void RenderNetGraph(Canvas canvas, NetworkWindowStats net)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            double w = canvas.ActualWidth;
            double h = canvas.ActualHeight;
            if (w < 20 || h < 20) return;

            // Subtle horizontal grid lines
            for (int g = 1; g <= 3; g++)
            {
                double gy = h * g / 4.0;
                canvas.Children.Add(new Line { X1 = 0, X2 = w, Y1 = gy, Y2 = gy, Stroke = new SolidColorBrush(Color.FromArgb(38, 169, 223, 196)), StrokeThickness = 1 });
            }

            if (net == null || net.Samples == null || net.Samples.Count < 1) return;

            double maxVal = 20.0;
            foreach (var s in net.Samples)
                if (s.HostRttMs.HasValue && s.HostRttMs.Value > maxVal) maxVal = s.HostRttMs.Value;
            maxVal = Math.Ceiling(maxVal * 1.25);

            int n = net.Samples.Count;
            double stepX = n > 1 ? (w - 16) / (double)(n - 1) : 0;
            var line = new Polyline { Stroke = AccentGreen, StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round };
            var area = new Polygon
            {
                Fill = new LinearGradientBrush(Color.FromArgb(95, 100, 237, 171), Color.FromArgb(8, 100, 237, 171), 90)
            };

            bool started = false;
            double firstX = 8, lastX = 8;
            for (int i = 0; i < n; i++)
            {
                var s = net.Samples[i];
                double x = 8 + i * stepX;
                if (s.TimedOut || !s.HostRttMs.HasValue)
                {
                    // Red vertical marker for timeout / packet loss
                    canvas.Children.Add(new Line { X1 = x, X2 = x, Y1 = 6, Y2 = h - 6, Stroke = AccentCoral, StrokeThickness = 2, Opacity = 0.85 });
                    continue;
                }
                double y = h - 8 - (s.HostRttMs.Value / maxVal) * (h - 22);
                line.Points.Add(new Point(x, y));
                if (!started) { firstX = x; area.Points.Add(new Point(firstX, h - 4)); started = true; }
                area.Points.Add(new Point(x, y));
                lastX = x;
            }
            if (started)
            {
                area.Points.Add(new Point(lastX, h - 4));
                canvas.Children.Add(area);
                canvas.Children.Add(line);
            }

            var topLbl = new TextBlock { Text = string.Format(CultureInfo.InvariantCulture, "{0:0} мс", maxVal), Foreground = TextMuted, FontSize = 10 };
            Canvas.SetLeft(topLbl, 6); Canvas.SetTop(topLbl, 3);
            canvas.Children.Add(topLbl);
        }

        private void RenderHwGraph(Canvas canvas, HardwareWindowStats hw)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            double w = canvas.ActualWidth;
            double h = canvas.ActualHeight;
            if (w < 20 || h < 20) return;

            for (int g = 1; g <= 3; g++)
            {
                double gy = h * g / 4.0;
                canvas.Children.Add(new Line { X1 = 0, X2 = w, Y1 = gy, Y2 = gy, Stroke = new SolidColorBrush(Color.FromArgb(38, 169, 223, 196)), StrokeThickness = 1 });
            }

            if (hw == null || hw.Samples == null || hw.Samples.Count < 1) return;
            int n = hw.Samples.Count;
            double stepX = n > 1 ? (w - 16) / (double)(n - 1) : 0;

            var cpuLine = new Polyline { Stroke = AccentGreen, StrokeThickness = 2.0, StrokeLineJoin = PenLineJoin.Round };
            var gpuLine = new Polyline { Stroke = AccentWarn, StrokeThickness = 2.0, StrokeLineJoin = PenLineJoin.Round };

            for (int i = 0; i < n; i++)
            {
                var s = hw.Samples[i];
                double x = 8 + i * stepX;
                if (s.CpuPercent.HasValue)
                    cpuLine.Points.Add(new Point(x, h - 8 - (Math.Min(100.0, s.CpuPercent.Value) / 100.0) * (h - 20)));
                if (s.GpuPercent.HasValue)
                    gpuLine.Points.Add(new Point(x, h - 8 - (Math.Min(100.0, s.GpuPercent.Value) / 100.0) * (h - 20)));
            }
            if (cpuLine.Points.Count > 1) canvas.Children.Add(cpuLine);
            if (gpuLine.Points.Count > 1) canvas.Children.Add(gpuLine);

            var topLbl = new TextBlock { Text = "100%", Foreground = TextMuted, FontSize = 10 };
            Canvas.SetLeft(topLbl, 6); Canvas.SetTop(topLbl, 3);
            canvas.Children.Add(topLbl);
        }
    }
}
