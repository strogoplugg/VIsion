using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media.Animation;

namespace ReVIvedRadmin
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RainStreakOut
    {
        public double X1;
        public double Y1;
        public double X2;
        public double Y2;
        public int PenIdx;
        public int Pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RainBeadOut
    {
        public double X;
        public double Y;
        public double R;
        public double Stretch;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RainFrameOut
    {
        public double RainOpacity;
        public double WindowOpacity;
        public double Scale;
        public double U;
        public int DropActive;
        public int SplashActive;
        public double DropX;
        public double DropY;
        public double DropR;
        public double DropStretch;
        public double RippleRadius;
        public double SplashFade;
        public double CenterBeadOpacity;
        public double CenterBeadR;
        public double LogoRevealR;
        public double LogoRingAlpha;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SnowFlakeState
    {
        public double X;
        public double Y;
        public double Radius;
        public double SpeedY;
        public double SwayAmp;
        public double SwayFreq;
        public double Phase;
        public double DriftX;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SliderPhysicsState
    {
        public double ThumbNorm;
        public double TargetNorm;
        public double Clarity;
        public double TargetClarity;
        public double HeldScale;
        public double TargetHeld;
        public double VelX;
        public double DeformX;
        public double DeformY;
    }

    /// <summary>
    /// Native Rust acceleration bridge (vision_core.dll) + global 120 FPS WPF frame pacing.
    /// </summary>
    public static class RustCore
    {
        public const int TargetFps = 120;
        public const double TargetFrameMs = 1000.0 / 120.0; // 8.333 ms

        private static readonly object _initLock = new object();
        private static bool _initialized;
        private static bool _loaded;
        private static bool _fpsConfigured;
        private static bool _timerBoosted;
        private static uint _nativeVersion;

        public static bool IsLoaded { get { EnsureInitialized(); return _loaded; } }
        public static uint NativeVersion { get { EnsureInitialized(); return _nativeVersion; } }
        public static bool IsTimerBoosted { get { return _timerBoosted; } }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint vision_core_version();

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int vision_timer_boost(int enable);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vision_rain_compute(
            double w, double h, double t,
            double[] rainSeeds, int streakCount,
            [Out] RainStreakOut[] streaksOut,
            [Out] RainBeadOut[] beadsOut, int beadCount,
            out RainFrameOut frameOut);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int vision_snow_step(
            [In, Out] SnowFlakeState[] flakes, int flakeCount,
            [In, Out] double[] bins, int binCount,
            double w, double h, double dtSec, double timeSec,
            double maxDriftH, double accumStep, ref ulong rngSeed);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int vision_slider_step(
            ref SliderPhysicsState state,
            double dtSec, double glideRate, double clarityRate, double scaleRate);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vision_net_stats(
            double[] samples, int count,
            out double avg, out double max, out double jitter, out double lossPct);

        [DllImport("vision_core.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vision_sha256_buffer(
            byte[] data, UIntPtr len, [Out] byte[] out32);

        /// <summary>
        /// Configures WPF Timeline default frame rate to 120 FPS and loads native Rust vision_core.dll.
        /// Safe to call multiple times from startup or unit tests.
        /// </summary>
        public static void Initialize()
        {
            Configure120Fps();
            EnsureInitialized();
        }

        public static void Configure120Fps()
        {
            lock (_initLock)
            {
                if (_fpsConfigured) return;
                _fpsConfigured = true;
                try
                {
                    Timeline.DesiredFrameRateProperty.OverrideMetadata(
                        typeof(Timeline),
                        new FrameworkPropertyMetadata { DefaultValue = TargetFps });
                }
                catch
                {
                    // Already overridden in this AppDomain
                }
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            lock (_initLock)
            {
                if (_initialized) return;
                _initialized = true;
                try
                {
                    string dllPath = ResolveOrExtractDll();
                    if (!string.IsNullOrEmpty(dllPath) && File.Exists(dllPath))
                    {
                        IntPtr handle = LoadLibraryW(dllPath);
                        if (handle != IntPtr.Zero)
                        {
                            _nativeVersion = vision_core_version();
                            _loaded = _nativeVersion > 0;
                            if (_loaded)
                            {
                                _timerBoosted = vision_timer_boost(1) != 0;
                                AppDomain.CurrentDomain.ProcessExit += (s, e) => Shutdown();
                            }
                        }
                    }
                }
                catch
                {
                    _loaded = false;
                }
            }
        }

        public static void Shutdown()
        {
            try
            {
                if (_loaded && _timerBoosted)
                {
                    _timerBoosted = false;
                    vision_timer_boost(0);
                }
            }
            catch { }
        }

        private static string ResolveOrExtractDll()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates = new[]
                {
                    Path.Combine(baseDir, "vision_core.dll"),
                    Path.Combine(baseDir, "assets", "vision_core.dll")
                };
                foreach (string c in candidates)
                {
                    if (File.Exists(c)) return c;
                }

                // Extract embedded resource so standalone VIsion.exe always has native Rust core
                var asm = typeof(RustCore).Assembly;
                using (var stream = asm.GetManifestResourceStream("vision_core.dll"))
                {
                    if (stream == null) return null;
                    string cacheDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "VIsion", "native");
                    Directory.CreateDirectory(cacheDir);
                    string verTag = asm.GetName().Version != null ? asm.GetName().Version.ToString() : "3.7.0";
                    string target = Path.Combine(cacheDir, "vision_core-" + verTag + ".dll");
                    if (!File.Exists(target) || new FileInfo(target).Length != stream.Length)
                    {
                        string tmp = target + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                        using (var fs = File.Create(tmp)) stream.CopyTo(fs);
                        try
                        {
                            if (File.Exists(target)) File.Delete(target);
                            File.Move(tmp, target);
                        }
                        catch
                        {
                            // Another instance may have extracted it concurrently
                            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                        }
                    }
                    return target;
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool ComputeRainFrame(
            double w, double h, double t,
            double[] rainSeeds, int streakCount,
            RainStreakOut[] streaksOut,
            RainBeadOut[] beadsOut, int beadCount,
            out RainFrameOut frameOut)
        {
            EnsureInitialized();
            if (_loaded)
            {
                vision_rain_compute(w, h, t, rainSeeds, streakCount, streaksOut, beadsOut, beadCount, out frameOut);
                return true;
            }
            frameOut = new RainFrameOut();
            return false;
        }

        public static bool StepSnow(
            SnowFlakeState[] flakes, int flakeCount,
            double[] bins, int binCount,
            double w, double h, double dtSec, double timeSec,
            double maxDriftH, double accumStep, ref ulong rngSeed,
            out bool driftChanged)
        {
            EnsureInitialized();
            if (_loaded)
            {
                driftChanged = vision_snow_step(flakes, flakeCount, bins, binCount, w, h, dtSec, timeSec, maxDriftH, accumStep, ref rngSeed) != 0;
                return true;
            }
            driftChanged = false;
            return false;
        }

        public static bool StepSlider(
            ref SliderPhysicsState state,
            double dtSec, double glideRate, double clarityRate, double scaleRate,
            out bool active)
        {
            EnsureInitialized();
            if (_loaded)
            {
                active = vision_slider_step(ref state, dtSec, glideRate, clarityRate, scaleRate) != 0;
                return true;
            }
            active = false;
            return false;
        }

        public static bool ComputeNetStats(
            double[] samples, int count,
            out double avg, out double max, out double jitter, out double lossPct)
        {
            EnsureInitialized();
            if (_loaded)
            {
                vision_net_stats(samples, count, out avg, out max, out jitter, out lossPct);
                return true;
            }
            avg = -1; max = -1; jitter = 0; lossPct = 0;
            return false;
        }

        public static string Sha256Hex(byte[] data)
        {
            EnsureInitialized();
            byte[] hash;
            if (_loaded)
            {
                hash = new byte[32];
                vision_sha256_buffer(data ?? new byte[0], (UIntPtr)(data == null ? 0 : data.Length), hash);
            }
            else
            {
                using (var sha = SHA256.Create())
                    hash = sha.ComputeHash(data ?? new byte[0]);
            }
            char[] hex = new char[64];
            const string digits = "0123456789abcdef";
            for (int i = 0; i < 32; i++)
            {
                int b = hash[i];
                hex[i * 2] = digits[b >> 4];
                hex[i * 2 + 1] = digits[b & 0xF];
            }
            return new string(hex);
        }
    }
}
