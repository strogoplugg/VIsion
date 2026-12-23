using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Animation;
using ReVIvedRadmin;

namespace RustCore120FpsTests
{
    class Program
    {
        static int _pass, _fail;

        static void Check(bool cond, string name)
        {
            if (cond) { _pass++; Console.WriteLine("[PASS] " + name); }
            else { _fail++; Console.WriteLine("[FAIL] " + name); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            Console.WriteLine("=== VISION Rust Core + 120 FPS Verification Suite ===");

            RustCore.Initialize();

            // 1. Verify native Rust DLL loaded and version matches 3.7.0
            Check(RustCore.IsLoaded, "RC-1: Native Rust vision_core.dll loaded via P/Invoke");
            uint ver = RustCore.NativeVersion;
            uint expectedVer = (3u << 16) | (7u << 8) | 0u;
            Check(ver == expectedVer, "RC-2: Rust vision_core_version == 3.7.0 (0x" + ver.ToString("X") + ")");
            Check(RustCore.IsTimerBoosted, "RC-3: WinMM 1ms timer boost active from Rust for 120 Hz pacing");

            // 2. Verify global WPF Timeline.DesiredFrameRateProperty == 120
            var meta = Timeline.DesiredFrameRateProperty.GetMetadata(typeof(Timeline));
            int defaultFps = meta != null && meta.DefaultValue is int ? (int)meta.DefaultValue : 0;
            Check(defaultFps == 120, "RC-4: WPF Timeline.DesiredFrameRateProperty default == 120 FPS (got " + defaultFps + ")");

            // 3. Verify Rust SHA-256 matches .NET SHA256Managed across empty, short, and large buffers
            byte[][] vectors = new[]
            {
                new byte[0],
                Encoding.UTF8.GetBytes("abc"),
                Encoding.UTF8.GetBytes("VISION Launcher v3.7.0 Rust Core 120 FPS test payload!"),
                new byte[131072]
            };
            new Random(42).NextBytes(vectors[3]);
            bool shaOk = true;
            using (var sha = SHA256.Create())
            {
                foreach (var buf in vectors)
                {
                    string rustHex = RustCore.Sha256Hex(buf);
                    string netHex = BitConverter.ToString(sha.ComputeHash(buf)).Replace("-", "").ToLowerInvariant();
                    if (rustHex != netHex) { shaOk = false; Console.WriteLine("  SHA mismatch: " + rustHex + " vs " + netHex); }
                }
            }
            Check(shaOk, "RC-5: Rust FIPS 180-4 SHA-256 matches .NET SHA256 bit-for-bit on all test vectors");

            // 4. Verify Rust RainIntro splash computation + benchmark 120 FPS budget (< 8.33ms/frame)
            var seeds = new double[190 * 4];
            var rng = new Random(341);
            for (int i = 0; i < seeds.Length; i++) seeds[i] = rng.NextDouble();
            var streaks = new RainStreakOut[190];
            var beads = new RainBeadOut[30];
            RainFrameOut frameDrop, frameSplash;
            bool okDrop = RustCore.ComputeRainFrame(1280, 720, 0.85, seeds, 190, streaks, beads, 30, out frameDrop);
            bool okSplash = RustCore.ComputeRainFrame(1280, 720, 1.25, seeds, 190, streaks, beads, 30, out frameSplash);
            Check(okDrop && frameDrop.DropActive == 1 && frameDrop.DropR > 3.0,
                "RC-6: Rust RainIntro drop phase active (r=" + frameDrop.DropR.ToString("F2") + ")");
            Check(okSplash && frameSplash.SplashActive == 1 && frameSplash.LogoRevealR > 50.0 && beads[0].R >= 1.0,
                "RC-7: Rust RainIntro splash & logo reveal active (revealR=" + frameSplash.LogoRevealR.ToString("F2") + ")");

            // Benchmark 10,000 RainIntro frames in Rust
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++)
                RustCore.ComputeRainFrame(1920, 1080, (i % 228) / 120.0, seeds, 190, streaks, beads, 30, out frameSplash);
            sw.Stop();
            double usPerRainFrame = sw.Elapsed.TotalMilliseconds * 1000.0 / 10000.0;
            Check(usPerRainFrame < 500.0,
                string.Format("RC-8: RainIntro Rust frame time = {0:F2} us/frame (budget at 120 FPS = 8333 us)", usPerRainFrame));

            // 5. Verify Rust Snow physics & drift accumulation
            var flakes = new SnowFlakeState[145];
            for (int i = 0; i < flakes.Length; i++)
                flakes[i] = new SnowFlakeState { X = i * 8.0, Y = 725.5, Radius = 4.0, SpeedY = 120.0, SwayAmp = 15.0, SwayFreq = 1.5, Phase = i * 0.2, DriftX = 40.0 };
            var bins = new double[64];
            ulong snowSeed = 123456789UL;
            bool driftDirty;
            bool snowOk = RustCore.StepSnow(flakes, flakes.Length, bins, bins.Length, 1280, 720, 1.0 / 120.0, 1.0, 38.0, 1.0, ref snowSeed, out driftDirty);
            Check(snowOk && driftDirty, "RC-9: Rust Snow physics steps 145 flakes and accumulates snowdrift bins");

            // 6. Verify Rust Slider 120 FPS spring physics & NetStats
            var st = new SliderPhysicsState { ThumbNorm = 0.0, TargetNorm = 1.0, Clarity = 0.0, TargetClarity = 1.0, HeldScale = 1.0, TargetHeld = 1.2, DeformX = 1.0, DeformY = 1.0 };
            bool active;
            bool sliderOk = RustCore.StepSlider(ref st, 1.0 / 120.0, 18.0, 20.0, 22.0, out active);
            Check(sliderOk && active && st.ThumbNorm > 0.0 && st.DeformX > 1.0,
                string.Format("RC-10: Rust Slider 120 FPS spring step (norm={0:F3}, deformX={1:F3})", st.ThumbNorm, st.DeformX));

            double avg, max, jitter, loss;
            double[] netSamples = new[] { 20.0, 30.0, -1.0, 25.0 };
            bool netOk = RustCore.ComputeNetStats(netSamples, netSamples.Length, out avg, out max, out jitter, out loss);
            Check(netOk && Math.Abs(avg - 25.0) < 0.01 && Math.Abs(max - 30.0) < 0.01 && Math.Abs(jitter - 7.5) < 0.01 && Math.Abs(loss - 25.0) < 0.01,
                string.Format("RC-11: Rust NetStats exact (avg={0:F1}, max={1:F1}, jitter={2:F1}, loss={3:F1}%)", avg, max, jitter, loss));

            RustCore.Shutdown();
            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine(string.Format("RUST CORE + 120 FPS TESTS: {0} passed, {1} failed.", _pass, _fail));
            return _fail == 0 ? 0 : 1;
        }
    }
}
