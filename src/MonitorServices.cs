using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace ReVIvedRadmin
{
    public enum ConnectionStability
    {
        Idle,
        Stable,
        Jitter,
        HighLatency,
        PacketLoss,
        Timeout
    }

    public class NetworkSample
    {
        public DateTime TimestampUtc { get; set; }
        public double? HostRttMs { get; set; }
        public double? GameRttMs { get; set; }
        public bool TimedOut { get; set; }
        public string StatusNote { get; set; }
    }

    public class NetworkEventEntry
    {
        public DateTime TimestampUtc { get; set; }
        public string Kind { get; set; } // "spike" | "timeout" | "disconnect" | "recovered"
        public string Message { get; set; }
    }

    public class NetworkWindowStats
    {
        public int SampleCount { get; set; }
        public double? CurrentHostRttMs { get; set; }
        public bool CurrentTimedOut { get; set; }
        public double? CurrentGameRttMs { get; set; }
        public double? AvgHostRttMs { get; set; }
        public double? MaxHostRttMs { get; set; }
        public double? MinHostRttMs { get; set; }
        public double? JitterMs { get; set; }
        public double PacketLossPercent { get; set; }
        public int ConsecutiveTimeouts { get; set; }
        public ConnectionStability Stability { get; set; }
        public string NetworkType { get; set; }
        public List<NetworkSample> Samples { get; set; }
        public List<NetworkEventEntry> Events { get; set; }

        public NetworkWindowStats()
        {
            Samples = new List<NetworkSample>();
            Events = new List<NetworkEventEntry>();
        }
    }

    /// <summary>
    /// Real-time asynchronous network monitor:
    /// - Measures real ICMP host RTT (with explicit timeout; never shows stale RTT on timeout)
    /// - Separately reads verified in-game RTT from REVIVED_CLIENT_STATUS (never fakes game ping from ICMP!)
    /// - Tracks packet loss %, jitter, avg/max RTT, spike/disconnect events over 60s and 5m windows.
    /// - Zero background traffic when stopped.
    /// </summary>
    public sealed class NetworkMonitorService : IDisposable
    {
        public const int MaxHistorySamples = 300; // 5 minutes at 1 Hz
        private const int MaxEvents = 100;

        private readonly object _sync = new object();
        private readonly List<NetworkSample> _history = new List<NetworkSample>();
        private readonly List<NetworkEventEntry> _events = new List<NetworkEventEntry>();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private CancellationTokenSource _cts;
        private Thread _worker;
        private volatile bool _running;
        private string _targetHost = "";
        private string _statusJsonPath = "";
        private int _intervalMs = 1000;
        private int _timeoutMs = 1200;
        private int _consecutiveTimeouts = 0;
        private bool _wasDisconnected = false;

        // Optional probe override for deterministic controlled-connection tests (never used for fake UI data!)
        public Func<string, int, double?> CustomHostProbe { get; set; }
        public Func<double?> CustomGameProbe { get; set; }

        public event Action<NetworkWindowStats> OnSampleRecorded;

        public bool IsRunning { get { return _running; } }
        public string TargetHost { get { lock (_sync) return _targetHost; } }

        public void Configure(string host, string statusJsonPath, int intervalMs = 1000, int timeoutMs = 1200)
        {
            lock (_sync)
            {
                string cleanHost = (host ?? "").Trim();
                bool hostChanged = !string.Equals(_targetHost, cleanHost, StringComparison.OrdinalIgnoreCase);
                _targetHost = cleanHost;
                _statusJsonPath = statusJsonPath ?? "";
                _intervalMs = Math.Max(500, Math.Min(5000, intervalMs));
                _timeoutMs = Math.Max(300, Math.Min(5000, timeoutMs));
                if (hostChanged)
                {
                    _history.Clear();
                    _events.Clear();
                    _consecutiveTimeouts = 0;
                    _wasDisconnected = false;
                }
            }
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_running) return;
                _running = true;
                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                _worker = new Thread(() => Loop(token))
                {
                    IsBackground = true,
                    Name = "VISION-NetMonitor"
                };
                _worker.Start();
            }
        }

        public void Stop()
        {
            CancellationTokenSource ctsToCancel = null;
            lock (_sync)
            {
                if (!_running) return;
                _running = false;
                ctsToCancel = _cts;
                _cts = null;
            }
            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); } catch { }
                try { ctsToCancel.Dispose(); } catch { }
            }
        }

        public NetworkSample ProbeOnceNow()
        {
            string host;
            string statusPath;
            int timeout;
            lock (_sync)
            {
                host = _targetHost;
                statusPath = _statusJsonPath;
                timeout = _timeoutMs;
            }

            double? hostRtt = null;
            bool timedOut = false;
            string note = "";

            if (string.IsNullOrWhiteSpace(host))
            {
                note = "Хост не задан";
                return new NetworkSample { TimestampUtc = DateTime.UtcNow, HostRttMs = null, GameRttMs = null, TimedOut = false, StatusNote = note };
            }

            if (CustomHostProbe != null)
            {
                hostRtt = CustomHostProbe(host, timeout);
                timedOut = !hostRtt.HasValue;
                note = timedOut ? "Timeout" : "OK";
            }
            else
            {
                try
                {
                    using (var ping = new Ping())
                    {
                        var sw = Stopwatch.StartNew();
                        PingReply reply = ping.Send(host, timeout);
                        sw.Stop();
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            // PingReply.RoundtripTime is integer ms; use Stopwatch if sub-ms on loopback/LAN
                            hostRtt = reply.RoundtripTime > 0 ? (double)reply.RoundtripTime : Math.Round(sw.Elapsed.TotalMilliseconds, 2);
                            note = "ICMP OK";
                        }
                        else
                        {
                            timedOut = true;
                            note = reply != null ? reply.Status.ToString() : "Timeout";
                        }
                    }
                }
                catch (Exception ex)
                {
                    timedOut = true;
                    note = ex.GetBaseException().Message;
                }
            }

            double? gameRtt = CustomGameProbe != null ? CustomGameProbe() : ReadVerifiedGameRtt(statusPath);

            var sample = new NetworkSample
            {
                TimestampUtc = DateTime.UtcNow,
                HostRttMs = hostRtt,
                GameRttMs = gameRtt,
                TimedOut = timedOut,
                StatusNote = note
            };

            RecordSample(sample, host);
            return sample;
        }

        private double? ReadVerifiedGameRtt(string statusJsonPath)
        {
            if (string.IsNullOrWhiteSpace(statusJsonPath) || !File.Exists(statusJsonPath)) return null;
            try
            {
                var fi = new FileInfo(statusJsonPath);
                if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalSeconds > 5.0) return null;
                var d = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(statusJsonPath, Encoding.UTF8));
                if (d == null) return null;
                foreach (string key in new[] { "ping_ms", "rtt_ms", "ping", "rtt" })
                {
                    if (d.ContainsKey(key) && d[key] != null)
                    {
                        double val;
                        if (double.TryParse(d[key].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out val) && val >= 0 && val < 10000)
                            return val;
                    }
                }
            }
            catch { }
            return null;
        }

        private void RecordSample(NetworkSample sample, string host)
        {
            NetworkWindowStats snapshot;
            lock (_sync)
            {
                // Compute baseline average before adding this sample to detect real latency spikes
                double prevAvg = 0;
                int prevCount = 0;
                int lookback = Math.Min(_history.Count, 20);
                for (int i = _history.Count - lookback; i < _history.Count; i++)
                {
                    if (_history[i].HostRttMs.HasValue)
                    {
                        prevAvg += _history[i].HostRttMs.Value;
                        prevCount++;
                    }
                }
                if (prevCount > 0) prevAvg /= prevCount;

                _history.Add(sample);
                while (_history.Count > MaxHistorySamples) _history.RemoveAt(0);

                if (sample.TimedOut)
                {
                    _consecutiveTimeouts++;
                    if (_consecutiveTimeouts == 1)
                    {
                        AddEventLocked("timeout", "Тайм-аут ответа от " + host + " (" + sample.StatusNote + ")");
                    }
                    else if (_consecutiveTimeouts == 3 && !_wasDisconnected)
                    {
                        _wasDisconnected = true;
                        AddEventLocked("disconnect", "Потеря связи с " + host + " (3 тайм-аута подряд)");
                    }
                }
                else if (sample.HostRttMs.HasValue)
                {
                    if (_wasDisconnected || _consecutiveTimeouts >= 2)
                    {
                        AddEventLocked("recovered", string.Format(CultureInfo.InvariantCulture,
                            "Связь восстановлена ({0:0.0} мс после {1} потерь)", sample.HostRttMs.Value, _consecutiveTimeouts));
                    }
                    _consecutiveTimeouts = 0;
                    _wasDisconnected = false;

                    double rtt = sample.HostRttMs.Value;
                    if (prevCount >= 4 && (rtt >= 120.0 || (rtt > prevAvg * 1.9 && rtt > prevAvg + 30.0)))
                    {
                        AddEventLocked("spike", string.Format(CultureInfo.InvariantCulture,
                            "Скачок задержки: {0:0.0} мс (средняя {1:0.0} мс)", rtt, prevAvg));
                    }
                }

                snapshot = GetStatsLocked(60);
            }

            var handler = OnSampleRecorded;
            if (handler != null) handler(snapshot);
        }

        private void AddEventLocked(string kind, string message)
        {
            _events.Insert(0, new NetworkEventEntry
            {
                TimestampUtc = DateTime.UtcNow,
                Kind = kind,
                Message = message
            });
            while (_events.Count > MaxEvents) _events.RemoveAt(_events.Count - 1);
        }

        public NetworkWindowStats GetStats(int windowSeconds)
        {
            lock (_sync) return GetStatsLocked(windowSeconds);
        }

        private NetworkWindowStats GetStatsLocked(int windowSeconds)
        {
            int count = Math.Max(1, Math.Min(MaxHistorySamples, windowSeconds));
            var slice = _history.Count <= count
                ? new List<NetworkSample>(_history)
                : _history.GetRange(_history.Count - count, count);

            var stats = new NetworkWindowStats
            {
                SampleCount = slice.Count,
                ConsecutiveTimeouts = _consecutiveTimeouts,
                NetworkType = FriendsRoomService.DetectNetworkLabel(_targetHost),
                Samples = slice,
                Events = new List<NetworkEventEntry>(_events)
            };

            if (slice.Count == 0)
            {
                stats.Stability = ConnectionStability.Idle;
                return stats;
            }

            var latest = slice[slice.Count - 1];
            stats.CurrentTimedOut = latest.TimedOut;
            // CRITICAL: on timeout, CurrentHostRttMs MUST be null (never return stale RTT as live!)
            stats.CurrentHostRttMs = latest.TimedOut ? (double?)null : latest.HostRttMs;
            stats.CurrentGameRttMs = latest.GameRttMs;

            double sum = 0;
            double max = double.MinValue;
            double min = double.MaxValue;
            int okCount = 0;
            int lostCount = 0;
            double jitterSum = 0;
            int jitterCount = 0;
            double? prevRtt = null;

            for (int i = 0; i < slice.Count; i++)
            {
                var s = slice[i];
                if (s.TimedOut)
                {
                    lostCount++;
                    prevRtt = null;
                }
                else if (s.HostRttMs.HasValue)
                {
                    double v = s.HostRttMs.Value;
                    sum += v;
                    if (v > max) max = v;
                    if (v < min) min = v;
                    okCount++;
                    if (prevRtt.HasValue)
                    {
                        jitterSum += Math.Abs(v - prevRtt.Value);
                        jitterCount++;
                    }
                    prevRtt = v;
                }
            }

            int totalProbes = okCount + lostCount;
            stats.PacketLossPercent = totalProbes > 0 ? Math.Round(lostCount * 100.0 / totalProbes, 1) : 0.0;
            if (okCount > 0)
            {
                stats.AvgHostRttMs = Math.Round(sum / okCount, 1);
                stats.MaxHostRttMs = Math.Round(max, 1);
                stats.MinHostRttMs = Math.Round(min, 1);
            }
            if (jitterCount > 0)
                stats.JitterMs = Math.Round(jitterSum / jitterCount, 1);

            if (latest.TimedOut || _consecutiveTimeouts >= 1)
                stats.Stability = ConnectionStability.Timeout;
            else if (stats.PacketLossPercent >= 5.0)
                stats.Stability = ConnectionStability.PacketLoss;
            else if (stats.AvgHostRttMs.HasValue && stats.AvgHostRttMs.Value >= 100.0)
                stats.Stability = ConnectionStability.HighLatency;
            else if (stats.JitterMs.HasValue && stats.JitterMs.Value >= 20.0)
                stats.Stability = ConnectionStability.Jitter;
            else
                stats.Stability = ConnectionStability.Stable;

            return stats;
        }

        private void Loop(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _running)
            {
                var sw = Stopwatch.StartNew();
                try { ProbeOnceNow(); } catch { }
                sw.Stop();

                int wait = _intervalMs - (int)sw.ElapsedMilliseconds;
                if (wait < 100) wait = 100;
                try { token.WaitHandle.WaitOne(wait); } catch { break; }
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }

    // =========================================================================
    // REAL HARDWARE PERFORMANCE MONITOR (Win32 GetSystemTimes + GlobalMemoryStatusEx + NVML)
    // Zero process injection, zero fake numbers!
    // =========================================================================
    public class HardwareSample
    {
        public DateTime TimestampUtc { get; set; }
        public double? CpuPercent { get; set; }
        public double? RamUsedMb { get; set; }
        public double? RamTotalMb { get; set; }
        public double? RamPercent { get; set; }
        public string GpuName { get; set; }
        public double? GpuPercent { get; set; }
        public double? VramUsedMb { get; set; }
        public double? VramTotalMb { get; set; }
        public double? VramPercent { get; set; }
        public double? Fps { get; set; }
        public double? FrameTimeMs { get; set; }
    }

    public class HardwareWindowStats
    {
        public HardwareSample Current { get; set; }
        public double? AvgCpu { get; set; }
        public double? MaxCpu { get; set; }
        public double? AvgGpu { get; set; }
        public double? MaxGpu { get; set; }
        public double? MaxRamMb { get; set; }
        public double? MaxVramMb { get; set; }
        public List<HardwareSample> Samples { get; set; }

        public HardwareWindowStats() { Samples = new List<HardwareSample>(); }
    }

    public sealed class HardwareMonitorService : IDisposable
    {
        public const int MaxHistorySamples = 300;

        // Win32 CPU (GetSystemTimes)
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME { public uint Low; public uint High; }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

        // Win32 RAM (GlobalMemoryStatusEx)
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        // NVIDIA NVML (installed with every NVIDIA driver in System32\nvml.dll — <0.1ms native call!)
        [StructLayout(LayoutKind.Sequential)]
        private struct NvmlUtilization { public uint gpu; public uint memory; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NvmlMemory { public ulong total; public ulong free; public ulong used; }

        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlInit_v2();
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlShutdown();
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint length);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out NvmlUtilization utilization);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out NvmlMemory memory);

        private readonly object _sync = new object();
        private readonly List<HardwareSample> _history = new List<HardwareSample>();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private bool _hasPrevCpu;
        private ulong _prevIdle, _prevKernel, _prevUser;
        private bool _nvmlReady;
        private IntPtr _nvmlDevice = IntPtr.Zero;
        private string _gpuName = "";
        private string _statusJsonPath = "";

        private CancellationTokenSource _cts;
        private Thread _worker;
        private volatile bool _running;

        public event Action<HardwareWindowStats> OnSampleRecorded;
        public bool IsRunning { get { return _running; } }

        public HardwareMonitorService()
        {
            TryInitNvml();
            // Prime CPU baseline delta
            ReadCpuPercent();
        }

        public void SetStatusJsonPath(string path)
        {
            lock (_sync) _statusJsonPath = path ?? "";
        }

        private void TryInitNvml()
        {
            try
            {
                if (nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out _nvmlDevice) == 0 && _nvmlDevice != IntPtr.Zero)
                {
                    _nvmlReady = true;
                    var sb = new StringBuilder(96);
                    if (nvmlDeviceGetName(_nvmlDevice, sb, 96) == 0)
                        _gpuName = sb.ToString().Trim();
                }
            }
            catch
            {
                _nvmlReady = false;
                _nvmlDevice = IntPtr.Zero;
            }
        }

        private static ulong ToUInt64(FILETIME ft) { return ((ulong)ft.High << 32) | ft.Low; }

        public double? ReadCpuPercent()
        {
            FILETIME idleFt, kernelFt, userFt;
            if (!GetSystemTimes(out idleFt, out kernelFt, out userFt)) return null;
            ulong idle = ToUInt64(idleFt);
            ulong kernel = ToUInt64(kernelFt);
            ulong user = ToUInt64(userFt);

            if (!_hasPrevCpu)
            {
                _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
                _hasPrevCpu = true;
                return null;
            }

            ulong dIdle = idle - _prevIdle;
            ulong dKernel = kernel - _prevKernel;
            ulong dUser = user - _prevUser;
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;

            ulong total = dKernel + dUser;
            if (total == 0) return 0.0;
            double busy = (double)(total - dIdle) * 100.0 / (double)total;
            return Math.Round(Math.Max(0.0, Math.Min(100.0, busy)), 1);
        }

        public static void ReadRam(out double? usedMb, out double? totalMb, out double? percent)
        {
            usedMb = null; totalMb = null; percent = null;
            try
            {
                var mem = new MEMORYSTATUSEX();
                mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
                {
                    double tot = mem.ullTotalPhys / 1048576.0;
                    double used = (mem.ullTotalPhys - mem.ullAvailPhys) / 1048576.0;
                    totalMb = Math.Round(tot, 0);
                    usedMb = Math.Round(used, 0);
                    percent = Math.Round(used * 100.0 / tot, 1);
                }
            }
            catch { }
        }

        private void ReadGpu(out double? gpuPct, out double? vramUsedMb, out double? vramTotalMb, out double? vramPct)
        {
            gpuPct = null; vramUsedMb = null; vramTotalMb = null; vramPct = null;
            if (!_nvmlReady || _nvmlDevice == IntPtr.Zero) return;
            try
            {
                NvmlUtilization util;
                if (nvmlDeviceGetUtilizationRates(_nvmlDevice, out util) == 0)
                    gpuPct = Math.Min(100.0, (double)util.gpu);

                NvmlMemory mem;
                if (nvmlDeviceGetMemoryInfo(_nvmlDevice, out mem) == 0 && mem.total > 0)
                {
                    vramUsedMb = Math.Round(mem.used / 1048576.0, 0);
                    vramTotalMb = Math.Round(mem.total / 1048576.0, 0);
                    vramPct = Math.Round((double)mem.used * 100.0 / (double)mem.total, 1);
                }
            }
            catch { }
        }

        private void ReadVerifiedFps(string statusJsonPath, out double? fps, out double? frameTimeMs)
        {
            fps = null; frameTimeMs = null;
            if (string.IsNullOrWhiteSpace(statusJsonPath) || !File.Exists(statusJsonPath)) return;
            try
            {
                var fi = new FileInfo(statusJsonPath);
                if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalSeconds > 5.0) return;
                var d = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(statusJsonPath, Encoding.UTF8));
                if (d == null) return;
                double v;
                if (d.ContainsKey("fps") && d["fps"] != null && double.TryParse(d["fps"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v < 1000)
                {
                    fps = Math.Round(v, 1);
                    frameTimeMs = Math.Round(1000.0 / v, 2);
                }
                if (d.ContainsKey("frame_time_ms") && d["frame_time_ms"] != null && double.TryParse(d["frame_time_ms"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v < 1000)
                {
                    frameTimeMs = Math.Round(v, 2);
                }
            }
            catch { }
        }

        public HardwareSample SampleOnceNow()
        {
            string statusPath;
            lock (_sync) statusPath = _statusJsonPath;

            double? cpu = ReadCpuPercent();
            double? ramUsed, ramTotal, ramPct;
            ReadRam(out ramUsed, out ramTotal, out ramPct);
            double? gpuPct, vramUsed, vramTotal, vramPct;
            ReadGpu(out gpuPct, out vramUsed, out vramTotal, out vramPct);
            double? fps, frameTime;
            ReadVerifiedFps(statusPath, out fps, out frameTime);

            var sample = new HardwareSample
            {
                TimestampUtc = DateTime.UtcNow,
                CpuPercent = cpu,
                RamUsedMb = ramUsed,
                RamTotalMb = ramTotal,
                RamPercent = ramPct,
                GpuName = _gpuName,
                GpuPercent = gpuPct,
                VramUsedMb = vramUsed,
                VramTotalMb = vramTotal,
                VramPercent = vramPct,
                Fps = fps,
                FrameTimeMs = frameTime
            };

            HardwareWindowStats snap;
            lock (_sync)
            {
                _history.Add(sample);
                while (_history.Count > MaxHistorySamples) _history.RemoveAt(0);
                snap = GetStatsLocked(60);
            }

            var handler = OnSampleRecorded;
            if (handler != null) handler(snap);
            return sample;
        }

        public HardwareWindowStats GetStats(int windowSeconds)
        {
            lock (_sync) return GetStatsLocked(windowSeconds);
        }

        private HardwareWindowStats GetStatsLocked(int windowSeconds)
        {
            int count = Math.Max(1, Math.Min(MaxHistorySamples, windowSeconds));
            var slice = _history.Count <= count
                ? new List<HardwareSample>(_history)
                : _history.GetRange(_history.Count - count, count);

            var stats = new HardwareWindowStats
            {
                Current = slice.Count > 0 ? slice[slice.Count - 1] : null,
                Samples = slice
            };

            double cpuSum = 0, gpuSum = 0, maxCpu = 0, maxGpu = 0, maxRam = 0, maxVram = 0;
            int cpuCnt = 0, gpuCnt = 0, ramCnt = 0, vramCnt = 0;
            for (int i = 0; i < slice.Count; i++)
            {
                var s = slice[i];
                if (s.CpuPercent.HasValue) { cpuSum += s.CpuPercent.Value; cpuCnt++; if (s.CpuPercent.Value > maxCpu) maxCpu = s.CpuPercent.Value; }
                if (s.GpuPercent.HasValue) { gpuSum += s.GpuPercent.Value; gpuCnt++; if (s.GpuPercent.Value > maxGpu) maxGpu = s.GpuPercent.Value; }
                if (s.RamUsedMb.HasValue) { ramCnt++; if (s.RamUsedMb.Value > maxRam) maxRam = s.RamUsedMb.Value; }
                if (s.VramUsedMb.HasValue) { vramCnt++; if (s.VramUsedMb.Value > maxVram) maxVram = s.VramUsedMb.Value; }
            }
            if (cpuCnt > 0) { stats.AvgCpu = Math.Round(cpuSum / cpuCnt, 1); stats.MaxCpu = Math.Round(maxCpu, 1); }
            if (gpuCnt > 0) { stats.AvgGpu = Math.Round(gpuSum / gpuCnt, 1); stats.MaxGpu = Math.Round(maxGpu, 1); }
            if (ramCnt > 0) stats.MaxRamMb = Math.Round(maxRam, 0);
            if (vramCnt > 0) stats.MaxVramMb = Math.Round(maxVram, 0);
            return stats;
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_running) return;
                _running = true;
                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                _worker = new Thread(() =>
                {
                    while (!token.IsCancellationRequested && _running)
                    {
                        try { SampleOnceNow(); } catch { }
                        try { token.WaitHandle.WaitOne(1000); } catch { break; }
                    }
                })
                { IsBackground = true, Name = "VISION-HwMonitor" };
                _worker.Start();
            }
        }

        public void Stop()
        {
            CancellationTokenSource ctsToCancel = null;
            lock (_sync)
            {
                if (!_running) return;
                _running = false;
                ctsToCancel = _cts;
                _cts = null;
            }
            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); } catch { }
                try { ctsToCancel.Dispose(); } catch { }
            }
        }

        public void Dispose()
        {
            Stop();
            if (_nvmlReady)
            {
                try { nvmlShutdown(); } catch { }
                _nvmlReady = false;
            }
        }
    }
}
