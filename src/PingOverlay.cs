using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ReVIvedRadmin
{
    /// <summary>
    /// Ultra-lightweight, 100% click-through in-game HUD ping overlay for GTA VI (VODKA + ReVIved).
    /// Reads live in-game server RTT from REVIVED_CLIENT_STATUS (status.json) with UDP 7779 / ICMP fallback.
    /// </summary>
    public class PingOverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        private readonly Process _gameProc;
        private readonly string _statusJsonPath;
        private readonly string _hostIp;
        private readonly string _localIp;
        private bool _streamerMode;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly DispatcherTimer _timer;
        private readonly Border _dot;
        private readonly TextBlock _pingText;
        private readonly TextBlock _subText;
        private volatile bool _polling;

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
            b.Freeze();
            return b;
        }

        public PingOverlayWindow(Process gameProc, string statusJsonPath, string hostIp, string localIp, bool streamerMode = false)
        {
            _gameProc = gameProc;
            _statusJsonPath = statusJsonPath;
            _hostIp = hostIp;
            _localIp = localIp;
            _streamerMode = streamerMode;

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

            var accentGrad = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#FF4D8D"),
                (Color)ColorConverter.ConvertFromString("#FF944D"),
                0);
            accentGrad.Freeze();

            var pill = new Border
            {
                Background = Hex("#D8110C1B"),
                BorderBrush = Hex("#55FF5A8A"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 6, 14, 7)
            };

            var stack = new StackPanel();
            stack.Children.Add(new Border
            {
                Height = 2,
                Background = accentGrad,
                CornerRadius = new CornerRadius(1),
                Margin = new Thickness(0, 0, 0, 5)
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _dot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = Hex("#27D9B0"),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pingText = new TextBlock
            {
                Text = "PING …",
                Foreground = Hex("#F7F4FA"),
                FontFamily = MainWindow.RoundFont,
                FontWeight = FontWeights.Bold,
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            string netTag = _streamerMode ? "PRIVATE" : FriendsRoomService.DetectNetworkLabel(hostIp).ToUpperInvariant();
            _subText = new TextBlock
            {
                Text = "  •  " + netTag,
                Foreground = Hex("#B8A8D4"),
                FontFamily = MainWindow.RoundFont,
                FontWeight = FontWeights.Normal,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(_dot);
            row.Children.Add(_pingText);
            row.Children.Add(_subText);
            stack.Children.Add(row);
            pill.Child = stack;
            Content = pill;

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                RepositionTopRight();
            };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _timer.Tick += (s, e) => TickUpdate();
            _timer.Start();
            TickUpdate();
        }

        public void SetStreamerMode(bool enabled)
        {
            _streamerMode = enabled;
            if (_subText != null)
            {
                string netTag = _streamerMode ? "PRIVATE" : FriendsRoomService.DetectNetworkLabel(_hostIp).ToUpperInvariant();
                _subText.Text = "  •  " + netTag;
            }
        }

        private void RepositionTopRight()
        {
            try
            {
                double right = SystemParameters.PrimaryScreenWidth;
                double top = 0;
                if (_gameProc != null && !_gameProc.HasExited)
                {
                    Process targetProc = _gameProc;
                    try
                    {
                        var vProcs = Process.GetProcessesByName("vodka");
                        if (vProcs != null && vProcs.Length > 0 && vProcs[0].MainWindowHandle != IntPtr.Zero)
                            targetProc = vProcs[0];
                    }
                    catch { }
                    targetProc.Refresh();
                    if (targetProc.MainWindowHandle != IntPtr.Zero)
                    {
                        RECT r;
                        if (GetWindowRect(targetProc.MainWindowHandle, out r) && (r.Right - r.Left) > 300)
                        {
                            // Convert physical px to WPF DIPs
                            var src = PresentationSource.FromVisual(this);
                            double dpiX = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                            double dpiY = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                            right = r.Right / dpiX;
                            top = r.Top / dpiY;
                        }
                    }
                }
                double w = ActualWidth > 10 ? ActualWidth : 155;
                Left = Math.Max(8, right - w - 18);
                Top = Math.Max(8, top + 16);
            }
            catch { }
        }

        private void TickUpdate()
        {
            bool vodkaRunning = false;
            try { vodkaRunning = Process.GetProcessesByName("vodka").Length > 0; } catch { }
            if (_gameProc != null && _gameProc.HasExited && !vodkaRunning)
            {
                _timer.Stop();
                Close();
                return;
            }
            RepositionTopRight();
            if (_polling) return;
            _polling = true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                int ms = -1;
                string tag = "RADMIN";
                try
                {
                    // 1) Preferred: exact in-game RTT written by revived-0.1.173-lan.dll into status.json
                    if (!string.IsNullOrEmpty(_statusJsonPath) && File.Exists(_statusJsonPath))
                    {
                        var fi = new FileInfo(_statusJsonPath);
                        if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalSeconds <= 10)
                        {
                            string raw = File.ReadAllText(_statusJsonPath, Encoding.UTF8);
                            var d = _json.Deserialize<Dictionary<string, object>>(raw);
                            if (d != null && d.ContainsKey("rtt_ms") && d["rtt_ms"] != null)
                            {
                                double rtt;
                                if (double.TryParse(d["rtt_ms"].ToString().Replace(',', '.'),
                                    System.Globalization.NumberStyles.Any,
                                    System.Globalization.CultureInfo.InvariantCulture, out rtt) && rtt > 0)
                                {
                                    ms = Math.Max(1, (int)Math.Round(rtt));
                                    tag = "SERVER";
                                }
                            }
                        }
                    }
                }
                catch { }

                // 2) Fallback: direct UDP 7779 / ICMP measurement to the host Radmin IP
                if (ms < 0 && !string.IsNullOrEmpty(_hostIp))
                {
                    ms = SocialService.MeasurePingMs(_hostIp, _localIp);
                    tag = "RADMIN";
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _polling = false;
                    if (!IsLoaded) return;
                    if (ms >= 0)
                    {
                        _pingText.Text = ms + " ms";
                        Brush col = ms <= 45 ? Hex("#27D9B0") : (ms <= 100 ? Hex("#FFB347") : Hex("#FF4D8D"));
                        _dot.Background = col;
                        _pingText.Foreground = col;
                        _subText.Text = "  •  " + tag;
                    }
                    else
                    {
                        _pingText.Text = "— ms";
                        _dot.Background = Hex("#9286AC");
                        _pingText.Foreground = Hex("#9286AC");
                        _subText.Text = "  •  SYNC";
                    }
                    RepositionTopRight();
                }));
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            try { _timer.Stop(); } catch { }
            base.OnClosed(e);
        }
    }
}
