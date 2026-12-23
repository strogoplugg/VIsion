using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Globalization;
using Map = System.Collections.Generic.Dictionary<string, string>;
using Obj = System.Collections.Generic.Dictionary<string, object>;
using Forms = System.Windows.Forms;
namespace ReVIvedRadmin
{

    internal static class ForkFiles
    {
        internal static string Get(Map m, string k, string fallback = "") { string v; return m.TryGetValue(k, out v) ? v : fallback; }
        internal static Map Read(string path)
        {
            var values = new Map(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(path)) foreach (string line in File.ReadLines(path))
            {
                var m = Regex.Match(line, @"^\s*([\w.-]+)\s*=\s*([^;#]*)");
                if (m.Success) values[m.Groups[1].Value] = m.Groups[2].Value.Trim().Trim('"');
            }
            return values;
        }
        internal static void Write(string path, Map changes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool exists = File.Exists(path);
            Encoding encoding = new UTF8Encoding(false); string raw = "";
            if (exists) using (var reader = new StreamReader(path, encoding, true)) { raw = reader.ReadToEnd(); encoding = reader.CurrentEncoding; }
            var rest = new Map(changes, StringComparer.OrdinalIgnoreCase);
            raw = Regex.Replace(raw, @"(?m)^([ \t]*([\w.-]+)[ \t]*=[ \t]*)([^;#\r\n]*?)([ \t]*(?:[;#][^\r\n]*)?)(?=\r?$)", m =>
            {
                string key = m.Groups[2].Value, v;
                if (!changes.TryGetValue(key, out v)) return m.Value;
                rest.Remove(key); return m.Groups[1].Value + v + m.Groups[4].Value;
            });
            string nl = raw.Contains("\r\n") || raw.Length == 0 ? "\r\n" : "\n";
            foreach (var item in rest) raw += (raw.Length == 0 || raw.EndsWith("\n") ? "" : nl) + item.Key + " = " + item.Value + nl;
            if (exists && !File.Exists(path + ".bak")) File.Copy(path, path + ".bak");
            string tmp = path + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, raw, encoding);
            if (exists) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }
        internal static string Root(string dir, string relative)
        {
            string prefix = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            if (relative.Contains(":") || Path.IsPathRooted(relative) || relative.Split('/', '\\').Any(x => x == ".." || x.EndsWith(".") || x.EndsWith(" "))) throw new InvalidDataException(relative);
            string full = Path.GetFullPath(Path.Combine(prefix, relative));
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(relative);
            return full;
        }
        internal static void Archive(string dir, string file)
        {
            using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
            {
                var stack = new Stack<string>(); stack.Push(dir);
                while (stack.Count > 0)
                {
                    string p = stack.Pop();
                    foreach (var f in Directory.EnumerateFileSystemEntries(p))
                    {
                        var attr = File.GetAttributes(f); if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                        if (Directory.Exists(f)) stack.Push(f); else zip.CreateEntryFromFile(f, f.Substring(dir.TrimEnd('\\').Length + 1).Replace('\\', '/'), CompressionLevel.Fastest);
                    }
                }
            }
        }
        internal static void Restore(string dir, string file)
        {
            var stage = dir + ".import-" + Guid.NewGuid().ToString("N"); Directory.CreateDirectory(stage);
            using (var zip = ZipFile.OpenRead(file))
            {
                long total = 0;
                if (zip.Entries.Count > 20000) throw new InvalidDataException();
                foreach (var e in zip.Entries)
                {
                    string dest = Root(stage, e.FullName);
                    if (e.Name == "") continue;
                    if (e.Length > 2147483648L || (total += e.Length) > 4294967296L || Regex.IsMatch(dest, @"\.(exe|asi|dll|bat|cmd|ps1|lnk|vbs|js|scr)$", RegexOptions.IgnoreCase)) throw new InvalidDataException(e.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)); e.ExtractToFile(dest);
                }
                if (total == 0) throw new InvalidDataException();
            }
            string old = dir + ".before-" + Guid.NewGuid().ToString("N");
            if (Directory.Exists(dir)) Directory.Move(dir, old);
            try { Directory.Move(stage, dir); } catch { if (Directory.Exists(old)) Directory.Move(old, dir); throw; }
        }
    }
    public partial class MainWindow
    {
        static string Local(string path) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), path); }
        string ForkRoot() { var exe = FindForkExe(_cfg.VodkaDir); return String.IsNullOrEmpty(exe) ? _cfg.VodkaDir ?? "" : Path.GetDirectoryName(exe); }
        string ForkKind()
        {
            var n = ((FindForkExe(_cfg.VodkaDir) ?? "") + " " + _cfg.VodkaDir).ToLowerInvariant();
            return n.Contains("friendzone") ? "Friendzone" : n.Contains("pengvin") ? "PengVIn" : n.Contains("bogdy") || n.Contains("victory.exe") ? "VIctory Bogdy" : n.Contains("vodka") ? "VODKA" : "Larpcity";
        }
        string JsonPath() { return ForkKind() == "VODKA" ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"app.skuza.vodka\launcher-config.json") : ForkKind() == "VIctory Bogdy" ? Local(@"VIctoryBogdy\launcher\config.json") : ForkKind() == "PengVIn" ? Local(@"PengVIn\config.json") : ""; }
        Obj ForkJson() { try { if (File.Exists(JsonPath())) return new JavaScriptSerializer().Deserialize<Obj>(File.ReadAllText(JsonPath())) ?? new Obj(); } catch { } return new Obj(); }
        string ActiveData()
        {
            var doc = ForkJson(); object paths;
            if (doc.TryGetValue("paths", out paths) && paths is Obj) doc = (Obj)paths;
            foreach (string key in new[] { "dataDir", "data_dir" }) if (doc.ContainsKey(key) && doc[key] != null && Path.IsPathRooted(doc[key].ToString())) return doc[key].ToString().TrimEnd('\\');
            string kind = ForkKind(), home = String.IsNullOrWhiteSpace(ForkRoot()) ? Local(@"larp\data") : Path.Combine(ForkRoot(), "data");
            var candidates = new List<string>();
            if (kind == "Friendzone") candidates.AddRange(new[] { home, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Friendzone-Vodka-working\data") });
            if (kind == "VIctory Bogdy") candidates.Add(Local(@"VIctoryBogdy\data"));
            if (kind == "VODKA") candidates.Add(VodkaData());
            if (kind == "Larpcity" && !String.IsNullOrWhiteSpace(_cfg.AppDataDir) && Path.IsPathRooted(_cfg.AppDataDir) && !_cfg.AppDataDir.ToLowerInvariant().Contains("vodka")) candidates.Add(Path.Combine(_cfg.AppDataDir, "data"));
            if (kind == "PengVIn") candidates.Add(Local(@"PengVIn\data"));
            candidates.Add(home); candidates.Add(Local(@"larp\data"));
            return candidates.FirstOrDefault(f => File.Exists(Path.Combine(f, @"7952987A\settings.ini"))) ?? candidates.FirstOrDefault(Directory.Exists) ?? Local(@"larp\data");
        }
        string SaveDir() { string root = ActiveData(); return _cfg.SaveSlot == 1 || _cfg.SaveSlot == 2 ? Path.Combine(_dataDir, "slots", ForkKind(), _cfg.SaveSlot.ToString(), "data") : root; }
        string IniPath() { return Path.Combine(SaveDir(), @"7952987A\settings.ini"); }
        readonly string[] gfxKeys = "console resolution ultrawide rt ray_reconstruction upscaler upscaler_mode upscaler_sharpening upscaler_sharpener dlss_preset dlss_int8 neural_rendering frame_generation frame_generator reflex frame_warp traffic_density crowd_density motion_blur depth_of_field frame_rate display_mode texture_detail draw_scale vsync tearing skip_intro hdr hdr_on hdr_off quality directional_shadow_quality lighting_quality reflection_quality volumetrics_quality water_quality own_picture texture_room texture_reserve_mb".Split(' ');
        static readonly string[] vodkaLaunchKeys = new[] { "console", "resolution", "ultrawide", "rt", "dlss_preset", "dlss_int8", "vsync", "tearing", "skip_intro" };
        static string VodkaLaunchJsonKey(string k)
        {
            if (k == "dlss_preset") return "dlssPreset";
            if (k == "dlss_int8") return "dlssInt8";
            if (k == "tearing") return "allowTearing";
            if (k == "skip_intro") return "skipIntro";
            return k;
        }
        static readonly Dictionary<string, string[]> VodkaThemePalettes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "ember",    new[] { "#0c0b0a", "#1c1917", "#f5f2ee", "#f97316" } },
            { "vice",     new[] { "#0b0714", "#1d132e", "#fff6fb", "#ff38a8" } },
            { "obsidian", new[] { "#0c0c0c", "#181818", "#f2f2f2", "#f5f5f5" } },
            { "paper",    new[] { "#f7f6f3", "#efede8", "#141413", "#141413" } },
            { "ocean",    new[] { "#07111a", "#102130", "#edf7ff", "#38bdf8" } },
            { "leonida",  new[] { "#120a10", "#241421", "#fff4ec", "#fb7185" } }
        };
        string BuildVodkaOverlayThemeEnv()
        {
            try
            {
                string jp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"app.skuza.vodka\launcher-config.json");
                if (!File.Exists(jp)) return "";
                var doc = new JavaScriptSerializer().Deserialize<Obj>(File.ReadAllText(jp, Encoding.UTF8));
                if (doc == null || !doc.ContainsKey("theme") || !(doc["theme"] is Obj)) return "";
                var th = (Obj)doc["theme"];
                string preset = th.ContainsKey("preset") && th["preset"] != null ? th["preset"].ToString().Trim() : "";
                if (string.IsNullOrEmpty(preset)) preset = "ember";
                var parts = new List<string>();
                parts.Add(preset);
                if (th.ContainsKey("colors") && th["colors"] is Obj)
                {
                    foreach (var kv in (Obj)th["colors"])
                    {
                        if (kv.Value == null) continue;
                        string cv = kv.Value.ToString().Trim();
                        if (!string.IsNullOrEmpty(cv)) parts.Add(kv.Key + "=" + cv);
                    }
                }
                return String.Join(";", parts.ToArray());
            }
            catch { return ""; }
        }
        void ReadVodkaOverlayTheme(out string preset, out Map colors, out bool hideBanner)
        {
            preset = "ember";
            colors = new Map(StringComparer.OrdinalIgnoreCase);
            hideBanner = false;
            try
            {
                string jp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"app.skuza.vodka\launcher-config.json");
                if (!File.Exists(jp)) return;
                var doc = new JavaScriptSerializer().Deserialize<Obj>(File.ReadAllText(jp, Encoding.UTF8));
                if (doc == null) return;
                if (doc.ContainsKey("theme") && doc["theme"] is Obj)
                {
                    var th = (Obj)doc["theme"];
                    if (th.ContainsKey("preset") && th["preset"] != null && !string.IsNullOrWhiteSpace(th["preset"].ToString()))
                        preset = th["preset"].ToString().Trim();
                    if (th.ContainsKey("colors") && th["colors"] is Obj)
                    {
                        foreach (var kv in (Obj)th["colors"])
                            if (kv.Value != null && !string.IsNullOrWhiteSpace(kv.Value.ToString()))
                                colors[kv.Key] = kv.Value.ToString().Trim();
                    }
                }
                if (doc.ContainsKey("launch") && doc["launch"] is Obj)
                {
                    var ln = (Obj)doc["launch"];
                    if (ln.ContainsKey("hidePipelineBanner") && ln["hidePipelineBanner"] is bool)
                        hideBanner = (bool)ln["hidePipelineBanner"];
                }
            }
            catch { }
        }
        void SaveVodkaLauncherConfig(Map launchChanges, string themePreset, Map themeColors, bool? hideBanner)
        {
            string jp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"app.skuza.vodka\launcher-config.json");
            if (!File.Exists(jp)) return;
            var js = new JavaScriptSerializer();
            var doc = js.Deserialize<Obj>(File.ReadAllText(jp, Encoding.UTF8)) ?? new Obj();
            if (launchChanges != null && launchChanges.Count > 0 || hideBanner.HasValue)
            {
                Obj launch = (doc.ContainsKey("launch") && doc["launch"] is Obj) ? (Obj)doc["launch"] : new Obj();
                doc["launch"] = launch;
                if (launchChanges != null)
                {
                    foreach (var kv in launchChanges)
                    {
                        string jk = VodkaLaunchJsonKey(kv.Key);
                        string val = kv.Value.Trim();
                        if (jk == "ultrawide" || jk == "vsync" || jk == "allowTearing" || jk == "skipIntro")
                            launch[jk] = On(val);
                        else
                            launch[jk] = val;
                    }
                }
                if (hideBanner.HasValue) launch["hidePipelineBanner"] = hideBanner.Value;
            }
            if (!string.IsNullOrEmpty(themePreset))
            {
                Obj th = (doc.ContainsKey("theme") && doc["theme"] is Obj) ? (Obj)doc["theme"] : new Obj();
                th["preset"] = themePreset;
                Obj cols = (th.ContainsKey("colors") && th["colors"] is Obj) ? (Obj)th["colors"] : new Obj();
                if (themeColors != null)
                {
                    foreach (var kv in themeColors)
                    {
                        string cv = (kv.Value ?? "").Trim();
                        if (string.IsNullOrEmpty(cv)) cols.Remove(kv.Key);
                        else cols[kv.Key] = cv;
                    }
                }
                th["colors"] = cols;
                doc["theme"] = th;
            }
            string tmp = jp + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, js.Serialize(doc), new UTF8Encoding(false));
            File.Replace(tmp, jp, null);
        }
        static string KeyName(string name)
        {
            var k = Regex.Replace(name, "([a-z])([A-Z])", "$1_$2").ToLowerInvariant();
            return k == "ray_tracing" ? "rt" : k == "frame_gen" ? "frame_generation" : k == "allow_tearing" ? "tearing" : k;
        }
        string BindingPath()
        {
            var json = ForkJson(); object paths, b;
            if (json.TryGetValue("paths", out paths) && paths is Obj && ((Obj)paths).TryGetValue("bindings", out b) && b != null && File.Exists(b.ToString())) return b.ToString();
            var candidates = new[] { Path.Combine(ForkRoot(), "bindings.ini"), Path.Combine(Path.GetDirectoryName(IniPath()), "bindings.ini"), Path.Combine(SaveDir(), "bindings.ini"), Local(@"larp\bindings.ini") };
            return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
        }
        Map ReadVideo(out string source)
        {
            var result = new Map(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>();
            string ini = IniPath();
            if (!File.Exists(ini) && _cfg.SaveSlot != 0) ini = Path.Combine(ActiveData(), @"7952987A\settings.ini");
            var doc = ForkJson(); object launch;
            if (doc.TryGetValue("launch", out launch) && launch is Obj) doc = (Obj)launch;
            if (File.Exists(JsonPath())) list.Add(JsonPath());
            foreach (var p in doc) if (p.Value != null && gfxKeys.Contains(KeyName(p.Key))) result[KeyName(p.Key)] = Convert.ToString(p.Value, CultureInfo.InvariantCulture);
            foreach (string file in new[] { ForkKind() == "PengVIn" ? Path.Combine(ForkRoot(), "config.toml") : "", ini })
            {
                if (!File.Exists(file)) continue;
                list.Add(file); foreach (var pair in ForkFiles.Read(file)) if (gfxKeys.Contains(KeyName(pair.Key))) result[KeyName(pair.Key)] = pair.Value;
            }
            source = ForkKind() + " · " + (list.Count == 0 ? L.T("feature211_0") : String.Join(" + ", list));
            return result;
        }
        void ApplyVideo(ProcessStartInfo psi)
        {
            // Never dump settings.ini keys into LARP_* env vars — vodka.exe / larp.exe / bogdy.exe
            // already read LARP_DATA_DIR\7952987A\settings.ini natively with full fidelity (colors, RT, DLSS, FG, etc.).
            // Overriding settings.ini via LARP_* env vars breaks values like "1 level down", "100%", "2x", "boost"!
            string dataDir = SaveDir();
            if (!string.IsNullOrEmpty(dataDir))
                psi.EnvironmentVariables["LARP_DATA_DIR"] = dataDir;
            string bind = BindingPath();
            if (!string.IsNullOrEmpty(bind) && File.Exists(bind))
                psi.EnvironmentVariables["LARP_BINDINGS"] = bind;

            if (ForkKind() == "VODKA" && !psi.EnvironmentVariables.ContainsKey("LARP_OVERLAY_THEME"))
            {
                string ovTheme = BuildVodkaOverlayThemeEnv();
                if (!string.IsNullOrEmpty(ovTheme))
                    psi.EnvironmentVariables["LARP_OVERLAY_THEME"] = ovTheme;
            }

            // For non-VODKA forks (e.g. VIctory Bogdy / PengVIn) that store launch flags in config.json / config.toml,
            // apply only their explicit launch flags when not already set.
            if (ForkKind() != "VODKA")
            {
                var doc = ForkJson();
                object launchObj;
                if (doc.TryGetValue("launch", out launchObj) && launchObj is Obj) doc = (Obj)launchObj;
                foreach (var kv in doc)
                {
                    if (kv.Value == null) continue;
                    string k = KeyName(kv.Key);
                    if (k != "rt" && k != "ultrawide" && k != "hdr_on" && k != "hdr_off" && k != "vsync" && k != "tearing") continue;
                    string v = Convert.ToString(kv.Value, CultureInfo.InvariantCulture).Trim();
                    if (string.IsNullOrEmpty(v)) continue;
                    string low = v.ToLowerInvariant();
                    if (low == "default" || low == "auto") continue;
                    string envVal = low == "true" ? "1" : low == "false" ? "0" : v;
                    if (k == "hdr_on" && envVal == "1") psi.EnvironmentVariables["LARP_HDR"] = "on";
                    else if (k == "hdr_off" && envVal == "1") psi.EnvironmentVariables["LARP_HDR"] = "off";
                    else psi.EnvironmentVariables["LARP_" + (k == "tearing" ? "ALLOW_TEARING" : k.ToUpperInvariant())] = envVal;
                }
            }
        }
        static bool On(string s) { return new[] { "true", "yes", "on", "1" }.Contains((s ?? "").ToLowerInvariant()); }
        bool _syncingConsoleUi;
        void Mirror(Map data)
        {
            _syncingConsoleUi = true;
            try
            {
                string value;
                if (data.TryGetValue("frame_rate", out value)) { int v; if (int.TryParse(value, out v) && v >= 0 && v <= 999) { if (!_joinFps.Items.Contains(value)) _joinFps.Items.Add(value); _joinFps.SelectedItem = value; } }
                if (data.TryGetValue("ultrawide", out value)) _joinUltrawide.IsChecked = On(value);
                if (data.TryGetValue("console", out value))
                {
                    _joinConsole.SelectedIndex = value == "series-x" ? 1 : 0;
                    _cfg.ConsoleProfile = value == "series-x" ? "series-x" : "series-s";
                }
            }
            finally { _syncingConsoleUi = false; }
        }
        Action reloadVideo;
        Action refreshGraphics;
        TextBlock slotFolder;
        string fingerprint;
        string VideoStamp() { return String.Join("|", new[] { IniPath(), JsonPath(), Path.Combine(ForkRoot(), "config.toml") }.Select(x => x + "-" + (File.Exists(x) ? File.GetLastWriteTimeUtc(x).Ticks : 0))); }
        static string[] GfxOptionsForKey(string k)
        {
            if (k == "console") return new[] { "series-s", "series-x" };
            if (k == "resolution") return new[] { "default", "auto", "1280x720", "1920x1080", "2560x1080", "2560x1440", "3440x1440", "3840x2160" };
            if (k == "rt") return new[] { "default", "hardware", "software", "off" };
            if (k == "upscaler") return new[] { "default", "off", "dlss", "fsr", "xess" };
            if (k == "upscaler_mode") return new[] { "default", "native", "ultra quality", "quality", "balanced", "performance", "ultra performance" };
            if (k == "upscaler_sharpening") return new[] { "default", "off", "0.1", "0.2", "0.3", "0.4", "0.5", "0.6", "0.7", "0.8", "0.9", "1" };
            if (k == "upscaler_sharpener") return new[] { "default", "rcas", "cas" };
            if (k == "dlss_preset") return new[] { "default", "M", "L", "K", "J", "E", "D", "C", "B", "A" };
            if (k == "dlss_int8") return new[] { "off", "auto-precision", "auto-performance", "m-int8", "m-perf", "l-int8", "l-perf" };
            if (k == "frame_generation") return new[] { "default", "off", "2x", "3x", "4x" };
            if (k == "frame_generator") return new[] { "default", "dlss", "fsr", "xess" };
            if (k == "reflex") return new[] { "default", "off", "on", "boost" };
            if (k == "ray_reconstruction" || k == "neural_rendering" || k == "frame_warp" || k == "motion_blur" || k == "depth_of_field" || k == "hdr")
                return new[] { "default", "off", "on" };
            if (k.Contains("density")) return new[] { "default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%" };
            if (k == "draw_scale") return new[] { "default", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%" };
            if (k == "frame_rate") return new[] { "default", "30", "40", "60", "90", "120", "144", "0" };
            if (k == "display_mode") return new[] { "default", "borderless", "windowed" };
            if (k == "texture_detail") return new[] { "default", "full", "1 level down", "2 levels down" };
            if (k == "quality" || k == "directional_shadow_quality" || k == "lighting_quality" || k == "reflection_quality" || k == "volumetrics_quality" || k == "water_quality")
                return new[] { "default", "low", "medium", "high", "ultra" };
            return new[] { "false", "true" };
        }
        static Brush TryHexBrush(string hex, Brush fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    string h = hex.Trim();
                    if (!h.StartsWith("#")) h = "#" + h;
                    if (h.Length == 7) return new SolidColorBrush((Color)ColorConverter.ConvertFromString(h));
                }
            }
            catch { }
            return fallback;
        }
        UIElement VideoCard()
        {
            var sp = new StackPanel(); var source = Note(""); sp.Children.Add(source);
            var preset = Choice(new[] { L.T("feature211_1"), L.T("feature211_2"), L.T("feature211_3"), L.T("feature211_4"), L.T("feature211_5") }, 0);
            var fields = new WrapPanel(); var controls = new Dictionary<string, ComboBox>();
            Map original = new Map(); string target = "";
            string[] captions = {
                L.T("feature211_6"), L.T("feature211_7"), "Ultrawide", "Ray Tracing (RT)", L.T("gfx_ray_reconstruction"),
                "DLSS / FSR / XeSS", L.T("feature211_8"), L.T("gfx_sharpening"), L.T("gfx_sharpener"),
                L.T("feature211_9"), "DLSS INT8", L.T("gfx_neural"),
                "Frame Generation", "Frame Generator", "NVIDIA Reflex", "Reflex 2 Frame Warp",
                L.T("feature211_10"), L.T("feature211_11"), L.T("feature211_12"), L.T("feature211_13"),
                "FPS", L.T("feature211_14"), L.T("feature211_15"), L.T("feature211_16"),
                "VSync", L.T("feature211_17"), L.T("feature211_18"),
                L.T("gfx_hdr"), L.T("feature211_19"), L.T("feature211_20"),
                L.T("feature211_21"), L.T("gfx_shadows"), L.T("gfx_lighting"), L.T("gfx_reflections"), L.T("gfx_volumetrics"), L.T("gfx_water"),
                L.T("feature211_22"), L.T("feature211_23"), L.T("feature211_24")
            };
            var sliderSyncs = new List<Action>();
            for (int i = 0; i < gfxKeys.Length; i++)
            {
                string k = gfxKeys[i];
                var c = Choice(GfxOptionsForKey(k), -1); c.IsEditable = true; c.Width = 198; controls[k] = c;
                var box = new StackPanel { Margin = new Thickness(0, 4, 14, 5) };
                string cap = i < captions.Length ? captions[i] : k;

                bool isPctSlider = (k == "traffic_density" || k == "crowd_density" || k == "draw_scale");
                bool isSharpSlider = (k == "upscaler_sharpening");
                if (isPctSlider || isSharpSlider)
                {
                    var valLbl = new TextBlock { Text = "—", Foreground = TextMain, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
                    var hdr = new DockPanel { Width = 226 };
                    DockPanel.SetDock(valLbl, Dock.Right);
                    hdr.Children.Add(valLbl);
                    hdr.Children.Add(Note(cap));
                    box.Children.Add(hdr);

                    var sl = new Slider
                    {
                        Width = 226,
                        Minimum = isSharpSlider ? 0.0 : (k == "draw_scale" ? 20.0 : 0.0),
                        Maximum = isSharpSlider ? 1.0 : 150.0,
                        TickFrequency = isSharpSlider ? 0.05 : 5.0,
                        IsSnapToTickEnabled = true,
                        SmallChange = isSharpSlider ? 0.05 : 5.0,
                        LargeChange = isSharpSlider ? 0.10 : 10.0
                    };
                    bool updating = false;
                    sl.ValueChanged += (s, e) =>
                    {
                        if (updating) return;
                        updating = true;
                        if (isSharpSlider)
                        {
                            string txt = sl.Value <= 0.001 ? "off" : sl.Value.ToString("0.00", CultureInfo.InvariantCulture);
                            valLbl.Text = txt;
                            c.Text = txt;
                        }
                        else
                        {
                            string txt = ((int)Math.Round(sl.Value)).ToString(CultureInfo.InvariantCulture) + "%";
                            valLbl.Text = txt;
                            c.Text = txt;
                        }
                        updating = false;
                    };
                    sliderSyncs.Add(() =>
                    {
                        updating = true;
                        string raw = (c.Text ?? "").Trim().TrimEnd('%');
                        double parsed;
                        if (isSharpSlider)
                        {
                            if (string.Equals(raw, "off", StringComparison.OrdinalIgnoreCase) || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                                parsed = 0.0;
                            sl.Value = Math.Max(sl.Minimum, Math.Min(sl.Maximum, parsed));
                            valLbl.Text = string.IsNullOrWhiteSpace(c.Text) ? "default" : c.Text;
                        }
                        else
                        {
                            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                                parsed = 100.0;
                            sl.Value = Math.Max(sl.Minimum, Math.Min(sl.Maximum, parsed));
                            valLbl.Text = string.IsNullOrWhiteSpace(c.Text) ? "default" : (parsed.ToString("0", CultureInfo.InvariantCulture) + "%");
                        }
                        updating = false;
                    });
                    box.Children.Add(sl);
                }
                else
                {
                    box.Children.Add(Note(cap));
                    box.Children.Add(c);
                }
                fields.Children.Add(box);
            }

            // VODKA Shader Compilation Window & Overlay Colors (LARP_OVERLAY_THEME)
            var shaderPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
            shaderPanel.Children.Add(Note(L.T("gfx_shader_hint")));
            string[] vodkaPresets = new[] { "ember", "vice", "obsidian", "paper", "ocean", "leonida" };
            var shaderPresetBox = Choice(vodkaPresets, 0); shaderPresetBox.Width = 198;
            var swatchBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 14, 0, 0) };
            var swatchBorders = new Border[4];
            for (int si = 0; si < 4; si++)
            {
                swatchBorders[si] = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 6, 0), BorderBrush = BorderCol, BorderThickness = new Thickness(1) };
                swatchBar.Children.Add(swatchBorders[si]);
            }
            var presetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 6) };
            var presetCol = new StackPanel();
            presetCol.Children.Add(Note(L.T("gfx_shader_preset")));
            presetCol.Children.Add(shaderPresetBox);
            presetRow.Children.Add(presetCol);
            presetRow.Children.Add(swatchBar);
            shaderPanel.Children.Add(presetRow);

            var colorFields = new WrapPanel();
            var colorInputs = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
            var colorPreviews = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
            string[] colorKeys = new[] { "bg", "surface", "fg", "accent" };
            string[] colorLabels = new[] { L.T("gfx_shader_bg"), L.T("gfx_shader_surface"), L.T("gfx_shader_fg"), L.T("gfx_shader_accent") };
            Action updateSwatches = () =>
            {
                string pr = (shaderPresetBox.SelectedItem as string) ?? "ember";
                string[] defCols;
                if (!VodkaThemePalettes.TryGetValue(pr, out defCols)) defCols = VodkaThemePalettes["ember"];
                for (int ci = 0; ci < colorKeys.Length; ci++)
                {
                    string ck = colorKeys[ci];
                    string custom = colorInputs.ContainsKey(ck) ? colorInputs[ck].Text.Trim() : "";
                    Brush b = TryHexBrush(!string.IsNullOrEmpty(custom) ? custom : defCols[ci], Brushes.Transparent);
                    swatchBorders[ci].Background = b;
                    if (colorPreviews.ContainsKey(ck)) colorPreviews[ck].Background = b;
                }
            };
            for (int ci = 0; ci < colorKeys.Length; ci++)
            {
                string ck = colorKeys[ci];
                var tb = new TextBox { Width = 148, Height = 30, Padding = new Thickness(8, 4, 8, 4), Background = BgInput, Foreground = TextMain, BorderBrush = BorderCol, BorderThickness = new Thickness(1), CaretBrush = TextMain };
                var sw = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(5), Margin = new Thickness(6, 0, 0, 0), BorderBrush = BorderCol, BorderThickness = new Thickness(1) };
                tb.TextChanged += (s, e) => updateSwatches();
                colorInputs[ck] = tb;
                colorPreviews[ck] = sw;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(tb); row.Children.Add(sw);
                var box = new StackPanel { Margin = new Thickness(0, 4, 14, 5) };
                box.Children.Add(Note(colorLabels[ci]));
                box.Children.Add(row);
                colorFields.Children.Add(box);
            }
            shaderPresetBox.SelectionChanged += (s, e) => updateSwatches();
            shaderPanel.Children.Add(colorFields);
            var hideBannerChk = new CheckBox { Content = L.T("gfx_hide_pipeline"), Foreground = TextMain, Margin = new Thickness(0, 6, 0, 4) };
            shaderPanel.Children.Add(hideBannerChk);

            string origThemePreset = "ember";
            Map origThemeColors = new Map(StringComparer.OrdinalIgnoreCase);
            bool origHideBanner = false;

            reloadVideo = () =>
            {
                bool sm = _cfg != null && _cfg.StreamerMode;
                fingerprint = VideoStamp(); if (slotFolder != null) slotFolder.Text = StreamerPrivacyService.MaskPath(SaveDir(), sm); string label; original = ReadVideo(out label); target = IniPath(); source.Text = L.T("feature211_25") + StreamerPrivacyService.MaskPath(label, sm);
                Mirror(original); foreach (var pair in controls) pair.Value.Text = ForkFiles.Get(original, pair.Key);
                foreach (var syncSl in sliderSyncs) syncSl();
                ReadVodkaOverlayTheme(out origThemePreset, out origThemeColors, out origHideBanner);
                int pidx = Array.FindIndex(vodkaPresets, x => string.Equals(x, origThemePreset, StringComparison.OrdinalIgnoreCase));
                shaderPresetBox.SelectedIndex = pidx >= 0 ? pidx : 0;
                foreach (var ck in colorKeys) colorInputs[ck].Text = ForkFiles.Get(origThemeColors, ck);
                hideBannerChk.IsChecked = origHideBanner;
                updateSwatches();
            };
            refreshGraphics = () => { if (fingerprint != VideoStamp()) reloadVideo(); };
            preset.SelectionChanged += (s, e) =>
            {
                int n = preset.SelectedIndex; if (n <= 0) { reloadVideo(); return; }
                string[] pct = new[] { "", "25%", "50%", "75%", "100%" };
                foreach (string k in new[] { "crowd_density", "traffic_density", "draw_scale" }) controls[k].Text = pct[n];
                controls["texture_detail"].Text = new[] { "", "2 levels down", "1 level down", "full", "full" }[n];
                controls["rt"].Text = n < 3 ? "off" : n == 3 ? "software" : "hardware";
                controls["depth_of_field"].Text = n >= 3 ? "on" : "off";
                controls["motion_blur"].Text = n == 4 ? "on" : "off";
                foreach (var syncSl in sliderSyncs) syncSl();
            };
            sp.Children.Add(Row(preset, Btn(L.T("feature211_26"), () => { preset.SelectedIndex = 0; reloadVideo(); }, 252), Btn(L.T("feature211_27"), () =>
            {
                if (target != IniPath() || String.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir))) throw new Exception(L.T("feature211_28"));
                var iniChanges = new Map(StringComparer.OrdinalIgnoreCase);
                var launchChanges = new Map(StringComparer.OrdinalIgnoreCase);
                bool isVodkaFork = ForkKind() == "VODKA";
                foreach (var c in controls)
                {
                    string value = c.Value.Text.Trim(); if (value.Length > 0 && value != ForkFiles.Get(original, c.Key))
                    {
                        if (!Regex.IsMatch(value, @"^[\w., +:%#-]{1,64}$")) throw new InvalidDataException(c.Key);
                        if (isVodkaFork && vodkaLaunchKeys.Contains(c.Key)) launchChanges[c.Key] = value;
                        else iniChanges[c.Key] = value;
                    }
                }
                string newPreset = (shaderPresetBox.SelectedItem as string) ?? "ember";
                var newColors = new Map(StringComparer.OrdinalIgnoreCase);
                bool themeChanged = !string.Equals(newPreset, origThemePreset, StringComparison.OrdinalIgnoreCase);
                foreach (var ck in colorKeys)
                {
                    string cv = colorInputs[ck].Text.Trim();
                    if (!string.IsNullOrEmpty(cv) && !Regex.IsMatch(cv, @"^#[0-9a-fA-F]{6}$"))
                        throw new InvalidDataException("HEX color (" + ck + "): " + cv);
                    newColors[ck] = cv;
                    if (!string.Equals(cv, ForkFiles.Get(origThemeColors, ck), StringComparison.OrdinalIgnoreCase))
                        themeChanged = true;
                }
                bool newHideBanner = hideBannerChk.IsChecked == true;
                bool bannerChanged = newHideBanner != origHideBanner;
                if (iniChanges.Count > 0) ForkFiles.Write(target, iniChanges);
                if (launchChanges.Count > 0 || themeChanged || bannerChanged)
                    SaveVodkaLauncherConfig(launchChanges, themeChanged ? newPreset : null, themeChanged ? newColors : null, bannerChanged ? (bool?)newHideBanner : null);
                reloadVideo();
            })));
            sp.Children.Add(new Expander { Header = L.T("gfx_shader_colors_hdr"), Content = shaderPanel, Foreground = TextMain, Margin = new Thickness(0, 6, 0, 4) });
            sp.Children.Add(new Expander { Header = L.T("feature211_29"), Content = fields, Foreground = TextMain });
            reloadVideo(); return MakeCard(L.T("feature211_30"), sp, "settings");
        }

        static bool Running(Process p) { try { return p != null && !p.HasExited; } catch { return false; } }
        bool Playing() { return Running(_gameProc) || Running(_splitProc1) || Running(_splitProc2); }
        void Backup(string dir)
        {
            if (!Directory.Exists(dir)) return;
            if (!Path.IsPathRooted(dir) || Path.GetFullPath(dir).TrimEnd('\\') == Path.GetPathRoot(dir).TrimEnd('\\') || (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new IOException(dir);
            string vault = Path.Combine(_dataDir, "save-backups");
            if (Path.GetFullPath(vault).StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(dir);
            Directory.CreateDirectory(vault);
            string file = Path.Combine(vault, "save-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".zip");
            ForkFiles.Archive(dir, file + ".tmp"); File.Move(file + ".tmp", file);
            foreach (string old in Directory.GetFiles(vault, "save-*.zip").Where(f => Regex.IsMatch(Path.GetFileName(f), @"^save-\d{8}-\d{6}-\d{7}\.zip$")).OrderByDescending(x => x).Skip(10)) File.Delete(old);
        }
        UIElement SaveCard()
        {
            var sp = new StackPanel();
            var slots = Choice(new[] { L.T("feature211_31"), L.T("feature211_32"), L.T("feature211_33") }, _cfg.SaveSlot);
            var folder = Note(SaveDir()); slotFolder = folder; slots.SelectionChanged += (s, e) =>
            {
                if (Playing() || preparing) { if (slots.SelectedIndex != _cfg.SaveSlot) slots.SelectedIndex = _cfg.SaveSlot; return; }
                _cfg.SaveSlot = slots.SelectedIndex; SaveConfig(); folder.Text = SaveDir(); reloadVideo();
            };
            sp.Children.Add(Row(slots, Btn(L.T("feature211_34"), () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP|*.zip", FileName = "ReVIved.zip" };
                if (dlg.ShowDialog() != true) return;
                string dir = SaveDir(), file = dlg.FileName;
                if (file.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(file);
                Work(() => { string tmp = file + Guid.NewGuid(); ForkFiles.Archive(dir, tmp); if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file); }, () => MessageBox.Show(file));
            }, 200), Btn(L.T("feature211_35"), () =>
            {
                if (Playing() || preparing) return;
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" };
                if (dlg.ShowDialog() != true || MessageBox.Show(L.T("feature211_36"), "ReVIved", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                string dir = SaveDir(), file = dlg.FileName; preparing = true;
                Work(() => { Backup(dir); ForkFiles.Restore(dir, file); }, () => { preparing = false; reloadVideo(); MessageBox.Show(dir); }, () => preparing = false);
            }, 200)));
            sp.Children.Add(folder);
            sp.Children.Add(Row(Btn(L.T("feature211_37"), () => CrashReport(ForkRoot()), 226), Btn(L.T("feature211_38"), Bindings)));
            return MakeCard(L.T("feature211_39"), sp, "settings");
        }
        void CrashReport(string dir)
        {
            var log = new[] { Path.Combine(dir, "last-run.log"), Path.Combine(dir, @"logs\last-run.log"), Local(@"larp\logs\last-run.log") }.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (log == null) { MessageBox.Show(L.T("feature211_40")); return; }
            string report;
            using (var f = File.Open(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                f.Position = Math.Max(0, f.Length - 32768); using (var reader = new StreamReader(f)) report = reader.ReadToEnd();
            }
            Func<string, bool> match = re => Regex.IsMatch(report, re, RegexOptions.IgnoreCase);
            var hint = match("VRAM|DXGI_ERROR_DEVICE_REMOVED|out of video memory") ? L.T("feature211_41") :
             match(@"(d3d12|sdl3.dll|dlss).*(fail|missing|not found|error)|(missing|error|failed).*?(d3d12|sdl3.dll|dlss)") ? L.T("feature211_42") :
             match(@"(error|failed|exception|crash).*\.(asi|dll)|\.(asi|dll).*(error|fail|exception)") ? L.T("feature211_43") :
             match(@"revived.*(network|timeout|connect.*fail)") ? L.T("feature211_44") : L.T("feature211_45");
            var sp = new StackPanel(); sp.Children.Add(Note(hint + "\n" + log));
            sp.Children.Add(new TextBox { Text = report, IsReadOnly = true, Height = 284, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(Btn(L.T("feature211_46"), () => Clipboard.SetText(hint + "\n" + report)));
            PopupPanel(sp, "last-run.log");
        }
        void WatchGame(Process p)
        {
            if (_cfg.EnableGameBoost) { EnsureEqualSplitPerformance(p); try { p.PriorityClass = ProcessPriorityClass.High; } catch { } }
            string dir = ForkRoot();
            p.Exited += (s, e) => { try { if (p.ExitCode != 0) Ui(() => CrashReport(dir)); } catch { } };
            p.EnableRaisingEvents = true;
        }
        void Bindings()
        {
            if (String.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir))) throw new InvalidOperationException(L.T("feature211_47"));
            var path = BindingPath(); var map = ForkFiles.Read(path);
            var sp = new StackPanel(); sp.Children.Add(Note(path));
            foreach (string k in new[] { "Sensitivity", "AimSensitivity", "InvertY", "NativeAim", "KeyboardDriving" }) if (!map.ContainsKey(k)) map[k] = k.Contains("Sensitivity") ? "1" : "0";
            var defaults = new[] { Path.Combine(ForkRoot(), "bindings.default.ini"), Path.Combine(ForkRoot(), @"defaults\bindings.ini"), path + ".bak" }.FirstOrDefault(File.Exists);
            var original = defaults == null ? new Map(map) : ForkFiles.Read(defaults);
            if (defaults == null) { foreach (var k in new[] { "Sensitivity", "AimSensitivity" }) original[k] = "1"; foreach (var k in new[] { "InvertY", "NativeAim", "KeyboardDriving" }) original[k] = "0"; }
            sp.Children.Add(Note(defaults ?? L.T("feature211_48")));
            Action render = () =>
            {
                while (sp.Children.Count > 2) sp.Children.RemoveAt(1);
                foreach (string k in map.Keys.ToArray())
                {
                    FrameworkElement edit;
                    if (k == "Sensitivity" || k == "AimSensitivity")
                    {
                        double v; double.TryParse(map[k], NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                        var slider = new Slider { Width = 226, Minimum = 0, Maximum = Math.Max(10, v), Value = v, AutoToolTipPlacement = System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft };
                        slider.ValueChanged += (s, e) => map[k] = slider.Value.ToString("0.##", CultureInfo.InvariantCulture); edit = slider;
                    }
                    else if (k == "InvertY" || k == "NativeAim" || k == "KeyboardDriving")
                    {
                        var check = new CheckBox { IsChecked = On(map[k]) }; check.Click += (s, e) => map[k] = check.IsChecked == true ? "1" : "0"; edit = check;
                    }
                    else
                    {
                        var b = MakeButton(map[k], BgInput, 210); bool waiting = false;
                        b.Click += (s, e) => { b.Focus(); waiting = true; b.Content = L.T("feature211_49"); };
                        b.PreviewKeyDown += (s, e) => { if (waiting) { e.Handled = true; waiting = false; if (e.Key != Key.Escape) map[k] = (e.Key == Key.System ? e.SystemKey : e.Key).ToString(); b.Content = map[k]; } };
                        b.PreviewMouseDown += (s, e) => { if (waiting) { e.Handled = true; waiting = false; b.Content = map[k] = "Mouse" + e.ChangedButton; } };
                        b.LostKeyboardFocus += (s, e) => { waiting = false; b.Content = map[k]; }; edit = b;
                    }
                    string caption = k == "Sensitivity" ? L.T("feature211_50") : k == "AimSensitivity" ? L.T("feature211_51") : k == "InvertY" ? L.T("feature211_52") : k == "NativeAim" ? L.T("feature211_53") : k == "KeyboardDriving" ? L.T("feature211_54") : k;
                    sp.Children.Add(FieldRow(caption, edit));
                }
            };
            render();
            var wrap = new StackPanel(); wrap.Children.Add(Row(Btn(L.T("feature211_55"), () => { map = new Map(original); render(); }, 230), Btn(L.T("feature211_56"), () => { ForkFiles.Write(path, map); MessageBox.Show(path); })));
            wrap.Children.Add(sp); PopupPanel(wrap, "bindings.ini");
        }
    }
}
