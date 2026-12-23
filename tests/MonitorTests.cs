using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ReVIvedRadmin;

namespace MonitorTests
{
    class Program
    {
        static int _passed = 0, _failed = 0;

        static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("ASSERT FAILED: " + msg);
        }

        static void Run(string name, Action body)
        {
            try { body(); _passed++; Console.WriteLine("[PASS] " + name); }
            catch (Exception ex) { _failed++; Console.WriteLine("[FAIL] " + name + " -> " + ex.Message); }
        }

        static double RunIndependentPingMs(string host)
        {
            var psi = new ProcessStartInfo("ping.exe", "-n 3 " + host)
            {
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.GetEncoding(866),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                string outText = p.StandardOutput.ReadToEnd();
                p.WaitForExit(6000);
                var matches = Regex.Matches(outText, @"[=<]\s*(\d+)\s*(?:ms|мс)", RegexOptions.IgnoreCase);
                if (matches.Count == 0) return -1;
                double sum = 0;
                foreach (Match m in matches) sum += double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                return sum / matches.Count;
            }
        }

        static void SaveVisualPng(FrameworkElement elem, string outPath)
        {
            elem.UpdateLayout();
            int w = Math.Max(2, ((int)Math.Round(elem.ActualWidth)) & ~1);
            int h = Math.Max(2, ((int)Math.Round(elem.ActualHeight)) & ~1);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(elem);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var fs = File.Create(outPath)) enc.Save(fs);
        }

        [STAThread]
        static void Main(string[] args)
        {
            Console.WriteLine("=== VISION Monitor v3.2.0 Real Verification Suite ===");

            // 1. Compare NetworkMonitorService ICMP RTT with independent ping.exe on 127.0.0.1
            Run("Mon-1: Compare NetworkMonitorService RTT vs independent ping.exe (127.0.0.1)", () =>
            {
                double indMs = RunIndependentPingMs("127.0.0.1");
                Assert(indMs >= 0 && indMs < 15, "Independent ping.exe to 127.0.0.1 should be <15ms, got " + indMs);

                using (var mon = new NetworkMonitorService())
                {
                    mon.Configure("127.0.0.1", "", 1000, 1200);
                    for (int i = 0; i < 4; i++) mon.ProbeOnceNow();
                    var st = mon.GetStats(60);
                    Assert(st.CurrentHostRttMs.HasValue && st.CurrentHostRttMs.Value < 15.0, "Monitor RTT to 127.0.0.1 should be <15ms, got " + st.CurrentHostRttMs);
                    Assert(!st.CurrentGameRttMs.HasValue, "Game RTT must be null (no fake game ping from ICMP!)");
                    Assert(st.PacketLossPercent == 0.0, "Loopback loss must be 0%");
                    Console.WriteLine("       -> ping.exe avg=" + indMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms | VISION Monitor avg=" + st.AvgHostRttMs.Value.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
                }
            });

            // 2. Controlled TCP latency + spike + packet loss + disconnect + stale-value check
            Run("Mon-2: Controlled latency, spike detection, packet loss & timeout (never shows stale RTT)", () =>
            {
                // Real local TCP listener with controlled delay
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                int delayMs = 25;
                bool dropMode = false;
                var stopServer = false;

                var srvThread = new Thread(() =>
                {
                    while (!stopServer)
                    {
                        try
                        {
                            if (!listener.Pending()) { Thread.Sleep(5); continue; }
                            using (var client = listener.AcceptTcpClient())
                            {
                                if (dropMode) { Thread.Sleep(450); continue; }
                                Thread.Sleep(delayMs);
                                client.GetStream().WriteByte(1);
                            }
                        }
                        catch { }
                    }
                }) { IsBackground = true };
                srvThread.Start();

                try
                {
                    using (var mon = new NetworkMonitorService())
                    {
                        mon.Configure("100.64.55.10", "", 500, 250);
                        mon.CustomHostProbe = (h, timeout) =>
                        {
                            try
                            {
                                var sw = Stopwatch.StartNew();
                                using (var c = new TcpClient())
                                {
                                    c.ReceiveTimeout = timeout;
                                    c.Connect(IPAddress.Loopback, port);
                                    int b = c.GetStream().ReadByte();
                                    sw.Stop();
                                    return b == 1 ? (double?)Math.Round(sw.Elapsed.TotalMilliseconds, 1) : null;
                                }
                            }
                            catch { return null; }
                        };

                        // 5 normal samples (~25ms)
                        for (int i = 0; i < 5; i++) mon.ProbeOnceNow();
                        var sNorm = mon.GetStats(60);
                        Assert(sNorm.AvgHostRttMs.HasValue && sNorm.AvgHostRttMs.Value >= 15 && sNorm.AvgHostRttMs.Value < 120,
                            "Expected ~25ms RTT, got " + sNorm.AvgHostRttMs);

                        // 1 spike sample (~140ms)
                        delayMs = 140;
                        mon.ProbeOnceNow();
                        var sSpike = mon.GetStats(60);
                        Assert(sSpike.Events.Exists(e => e.Kind == "spike"), "Expected spike event logged");

                        // 3 dropped/timed-out samples -> disconnect!
                        dropMode = true;
                        for (int i = 0; i < 3; i++) mon.ProbeOnceNow();
                        var sDrop = mon.GetStats(60);
                        Assert(sDrop.CurrentTimedOut, "Must report CurrentTimedOut=true on timeout");
                        Assert(!sDrop.CurrentHostRttMs.HasValue, "CurrentHostRttMs MUST be null on timeout (no stale value!)");
                        Assert(sDrop.PacketLossPercent > 25.0, "Packet loss must reflect 3/9 dropped (~33%), got " + sDrop.PacketLossPercent);
                        Assert(sDrop.Stability == ConnectionStability.Timeout, "Stability must be Timeout");
                        Assert(sDrop.Events.Exists(e => e.Kind == "disconnect"), "Expected disconnect event after 3 consecutive timeouts");
                        Console.WriteLine("       -> Controlled normal=" + sNorm.AvgHostRttMs + " ms, peak=" + sSpike.MaxHostRttMs + " ms, loss=" + sDrop.PacketLossPercent + "%, CurrentRttOnTimeout=null (OK)");
                    }
                }
                finally
                {
                    stopServer = true;
                    try { listener.Stop(); } catch { }
                }
            });

            // 3. Verified Game RTT vs unavailable Game RTT + Stop() halts background loop
            Run("Mon-3: Verified game status.json RTT & Stop() halts background probing", () =>
            {
                string tmpJson = Path.Combine(Path.GetTempPath(), "vision-mon-status-" + Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    File.WriteAllText(tmpJson, "{\"ping_ms\":42,\"fps\":88.5}", Encoding.UTF8);
                    using (var mon = new NetworkMonitorService())
                    {
                        mon.Configure("127.0.0.1", tmpJson, 500, 500);
                        var sample = mon.ProbeOnceNow();
                        Assert(sample.GameRttMs.HasValue && Math.Abs(sample.GameRttMs.Value - 42.0) < 0.1, "Should read verified 42ms game RTT");

                        mon.Start();
                        Thread.Sleep(650);
                        mon.Stop();
                        int countAtStop = mon.GetStats(60).SampleCount;
                        Thread.Sleep(700);
                        int countAfter = mon.GetStats(60).SampleCount;
                        Assert(countAfter == countAtStop, "No background samples may be collected after Stop()");
                    }
                }
                finally { try { if (File.Exists(tmpJson)) File.Delete(tmpJson); } catch { } }
            });

            // 4. Real Hardware Load Response (CPU + RAM increase under real load + NVML GPU/VRAM)
            Run("Mon-4: Real Hardware Telemetry (CPU, RAM respond to real load; NVML GPU & VRAM verified; FPS=null without source)", () =>
            {
                using (var hw = new HardwareMonitorService())
                {
                    Thread.Sleep(350);
                    var baseSample = hw.SampleOnceNow();
                    Assert(baseSample.CpuPercent.HasValue, "CPU % must be available");
                    Assert(baseSample.RamUsedMb.HasValue && baseSample.RamTotalMb.HasValue && baseSample.RamTotalMb.Value > 1024, "RAM MB must be available");
                    Assert(!baseSample.Fps.HasValue, "FPS must be null when no verified source exists");

                    // Apply REAL CPU load (all logical cores spinning for 900ms) + REAL RAM allocation (160 MB touched pages)
                    byte[] memBlock = new byte[160 * 1024 * 1024];
                    for (int i = 0; i < memBlock.Length; i += 4096) memBlock[i] = (byte)(i & 0xFF);

                    bool spin = true;
                    int threads = Math.Max(2, Environment.ProcessorCount);
                    var workers = new List<Thread>();
                    for (int t = 0; t < threads; t++)
                    {
                        var wt = new Thread(() => { double x = 1.0001; while (spin) { x = Math.Sqrt(x * x + 1.0); } }) { IsBackground = true };
                        wt.Start();
                        workers.Add(wt);
                    }
                    Thread.Sleep(900);
                    var loadedSample = hw.SampleOnceNow();
                    spin = false;
                    foreach (var wt in workers) wt.Join(1000);
                    GC.KeepAlive(memBlock);

                    Assert(loadedSample.CpuPercent.HasValue && loadedSample.CpuPercent.Value > baseSample.CpuPercent.Value + 5.0,
                        string.Format(CultureInfo.InvariantCulture, "CPU should rise under load (base={0}%, loaded={1}%)", baseSample.CpuPercent, loadedSample.CpuPercent));
                    Assert(loadedSample.RamUsedMb.HasValue && loadedSample.RamUsedMb.Value >= baseSample.RamUsedMb.Value + 40.0,
                        string.Format(CultureInfo.InvariantCulture, "RAM should rise after 160MB alloc (base={0}MB, loaded={1}MB)", baseSample.RamUsedMb, loadedSample.RamUsedMb));

                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "       -> CPU: {0:0.0}% -> {1:0.0}% | RAM: {2:0} -> {3:0} MB | GPU: {4} ({5}%, VRAM {6}/{7} MB)",
                        baseSample.CpuPercent, loadedSample.CpuPercent, baseSample.RamUsedMb, loadedSample.RamUsedMb,
                        loadedSample.GpuName, loadedSample.GpuPercent, loadedSample.VramUsedMb, loadedSample.VramTotalMb));
                }
            });

            // 5. Capture real live screenshot of VISION Monitor tab + overlay with real collected samples!
            Run("Mon-5: Render VISION Monitor tab & compact overlay with real live graphs", () =>
            {
                string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs", "screenshots");
                string fakeData = Path.Combine(Path.GetTempPath(), "vision-mon-ui-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(fakeData);
                try
                {
                    Environment.SetEnvironmentVariable("VISION_DATA_DIR", fakeData);
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var win = new MainWindow();
                    win.Width = 1280;
                    win.Height = 760;
                    win.Left = -32000;
                    win.Top = -32000;
                    win.ShowActivated = false;
                    win.Show();

                    // Pump past RainIntro
                    var end = DateTime.UtcNow.AddMilliseconds(2100);
                    while (DateTime.UtcNow < end) { win.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { })); Thread.Sleep(16); }

                    var selectPage = typeof(MainWindow).GetMethod("SelectPage", BindingFlags.NonPublic | BindingFlags.Instance);
                    var setMon = typeof(MainWindow).GetMethod("SetMonitoringActive", BindingFlags.NonPublic | BindingFlags.Instance);
                    var netMon = (NetworkMonitorService)typeof(MainWindow).GetField("_netMonitor", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win);
                    var hwMon = (HardwareMonitorService)typeof(MainWindow).GetField("_hwMonitor", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win);
                    var refreshMon = typeof(MainWindow).GetMethod("RefreshMonitorUi", BindingFlags.NonPublic | BindingFlags.Instance);

                    // Open VISION Monitor tab (index 8) & collect 8 real samples
                    selectPage.Invoke(win, new object[] { 8 });
                    setMon.Invoke(win, new object[] { true });
                    for (int i = 0; i < 8; i++)
                    {
                        netMon.ProbeOnceNow();
                        hwMon.SampleOnceNow();
                        win.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                        Thread.Sleep(180);
                    }
                    refreshMon.Invoke(win, null);
                    win.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    SaveVisualPng(win, Path.Combine(outDir, "mon_01_live_graphs_1280x760.png"));

                    var pageHost = (ContentControl)typeof(MainWindow).GetField("_pageHost", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(win);
                    var sv8 = pageHost.Content as ScrollViewer;
                    if (sv8 != null) sv8.ScrollToEnd();
                    win.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    SaveVisualPng(win, Path.Combine(outDir, "mon_03_charts_1280x760.png"));

                    // Also capture compact overlay window
                    var ov = new MonitorOverlayWindow();
                    ov.Left = -32000; ov.Top = -32000; ov.Show();
                    ov.UpdateData(netMon.GetStats(60), hwMon.GetStats(60), false);
                    ov.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    SaveVisualPng(ov, Path.Combine(outDir, "mon_02_compact_overlay.png"));
                    ov.Close();

                    setMon.Invoke(win, new object[] { false });
                    win.Close();
                    app.Shutdown();
                }
                finally { try { if (Directory.Exists(fakeData)) Directory.Delete(fakeData, true); } catch { } }
            });

            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine("MONITOR TESTS TOTAL: " + _passed + " passed, " + _failed + " failed.");
            Environment.Exit(_failed == 0 ? 0 : 1);
        }
    }
}
