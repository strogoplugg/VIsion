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
            var exe = FindForkExe(_cfg.VodkaDir);
            if (IsVodkaContinuedExe(exe)) return "VODKA Continued";
            if (IsClassicVodkaExe(exe)) return "VODKA";
            var n = ((exe ?? "") + " " + _cfg.VodkaDir).ToLowerInvariant();
            if (n.Contains("friendzone")) return "Friendzone";
            if (n.Contains("continued")) return "VODKA Continued";
            return "VODKA";
        }
        string JsonPath()
        {
            string exe = FindForkExe(_cfg.VodkaDir);
            if (!IsVodkaExe(exe)) return "";
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"app.skuza.vodka\launcher-config.json");
            if (!File.Exists(p)) return "";
            try
            {
                var doc = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(p, Encoding.UTF8));
                if (!IsVodkaConfigMatchingCore(doc, exe)) return "";
            }
            catch { return ""; }
            return p;
        }
        Obj ForkJson() { try { if (File.Exists(JsonPath())) return new JavaScriptSerializer().Deserialize<Obj>(File.ReadAllText(JsonPath())) ?? new Obj(); } catch { } return new Obj(); }
        string ActiveData()
        {
            var doc = ForkJson(); object paths;
            if (doc.TryGetValue("paths", out paths) && paths is Obj) doc = (Obj)paths;
            foreach (string key in new[] { "dataDir", "data_dir" }) if (doc.ContainsKey(key) && doc[key] != null && Path.IsPathRooted(doc[key].ToString())) return doc[key].ToString().TrimEnd('\\');
            string kind = ForkKind(), home = String.IsNullOrWhiteSpace(ForkRoot()) ? Local(@"app.skuza.vodka\data") : Path.Combine(ForkRoot(), "data");
            var candidates = new List<string>();
            if (kind == "Friendzone") candidates.AddRange(new[] { home, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Friendzone-Vodka-working\data") });
            if (kind == "VODKA") candidates.Add(VodkaData());
            candidates.Add(home); candidates.Add(Local(@"app.skuza.vodka\data"));
            return candidates.FirstOrDefault(f => File.Exists(Path.Combine(f, @"7952987A\settings.ini"))) ?? candidates.FirstOrDefault(Directory.Exists) ?? Local(@"app.skuza.vodka\data");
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
            var candidates = new[] { Path.Combine(ForkRoot(), "bindings.ini"), Path.Combine(Path.GetDirectoryName(IniPath()), "bindings.ini"), Path.Combine(SaveDir(), "bindings.ini"), Local(@"app.skuza.vodka\bindings.ini") };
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
            foreach (string file in new[] { ini })
            {
                if (!File.Exists(file)) continue;
                list.Add(file); foreach (var pair in ForkFiles.Read(file)) if (gfxKeys.Contains(KeyName(pair.Key))) result[KeyName(pair.Key)] = pair.Value;
            }
            source = ForkKind() + " · " + (list.Count == 0 ? L.T("feature211_0") : String.Join(" + ", list));
            return result;
        }
        void ApplyVideo(ProcessStartInfo psi)
        {
            // Never dump settings.ini keys into LARP_* env vars — vodka.exe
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
                    _joinConsole.SelectedIndex = value == "ps5-pro" ? 2 : (value == "series-x" ? 1 : 0);
                    _cfg.ConsoleProfile = value == "ps5-pro" ? "ps5-pro" : (value == "series-x" ? "series-x" : "series-s");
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
            if (k == "console") return new[] { "series-s", "series-x", "ps5-pro" };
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
        Action refreshPacks;
        static Obj ContinuedPacks(string file,string key,bool enabled)
        {
            var serializer=new JavaScriptSerializer();
            string source=File.ReadAllText(file,Encoding.UTF8);
            var doc=serializer.Deserialize<Obj>(source);
            object section;
            if(doc==null || !doc.TryGetValue("launch",out section) || !(section is Obj))
                throw new InvalidDataException("VODKA Continued: launch");
            var launch=(Obj)section;
            if(key==null)return launch;
            if(key!="ultimateEdition" && key!="viceCityPack")throw new ArgumentException("key");
            launch[key]=enabled;
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,serializer.Serialize(doc),new UTF8Encoding(false));
                if(File.ReadAllText(file,Encoding.UTF8)!=source)throw new IOException("VODKA Continued: "+GT("Файл изменён. Повторите выбор.","File changed. Try again.","Файл змінено. Повторіть вибір."));
                File.Replace(tmp,file,null);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            return launch;
        }

        UIElement ContinuedPacksCard()
        {
            var panel=new StackPanel();
            var status=Note("");
            var options=new Dictionary<string,CheckBox>();
            Action refresh=()=>{
                bool continued=String.Equals(Path.GetFileName(FindForkExe(_cfg.VodkaDir)),"vodka-continued.exe",StringComparison.OrdinalIgnoreCase);
                Obj values=null;
                if(continued)try{values=ContinuedPacks(JsonPath(),null,false);}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
                foreach(var pair in options){
                    object v;
                    pair.Value.IsEnabled=values!=null;
                    pair.Value.IsChecked=values!=null && values.TryGetValue(pair.Key,out v) && v is bool && (bool)v;
                }
                status.Text=!continued?GT("Выберите папку VODKA Continued.","Select the VODKA Continued folder.","Виберіть папку VODKA Continued."):
                    values==null?GT("Откройте VODKA Continued и сохраните настройки.","Open VODKA Continued and save settings.","Відкрийте VODKA Continued і збережіть налаштування."):
                    GT("Изменения сразу сохраняются в VODKA Continued. Для применения перезапустите игру.","Saved directly to VODKA Continued. Restart the game to apply.","Зміни зберігаються у VODKA Continued. Перезапустіть гру.");
            };
            Action<string,string> add=(key,label)=>{
                var box=new CheckBox{Name=key,Content=label,Margin=new Thickness(0,6,0,8)};
                box.Click+=(sender,args)=>{
                    try{ContinuedPacks(JsonPath(),key,box.IsChecked==true);refresh();}
                    catch(Exception ex){refresh();status.Text=ex.Message;}
                };
                options.Add(key,box);panel.Children.Add(box);
            };
            add("ultimateEdition","Ultimate Edition");
            add("viceCityPack","Vice City Pack");
            panel.Children.Add(status);
            refreshPacks=refresh;
            _setFork.LostFocus+=(sender,args)=>refresh();
            var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
            delay.Tick+=(sender,args)=>{delay.Stop();if(panel.IsLoaded)refresh();};
            _setFork.TextChanged+=(sender,args)=>{delay.Stop();delay.Start();};
            panel.Unloaded+=(sender,args)=>delay.Stop();
            panel.Loaded+=(sender,args)=>refresh();
            refresh();
            return MakeCard(GT("Дополнения","Add-ons","Доповнення")+" · VODKA Continued",panel,"mods");
        }

        UIElement VideoCard()
        {
            var sp = new StackPanel(); var source = Note(""); sp.Children.Add(source);
            var preset = Choice(new[] { L.T("feature211_1"), L.T("feature211_2"), L.T("feature211_3"), L.T("feature211_4"), L.T("feature211_5") }, 0);
            var fields = new StackPanel { Margin = new Thickness(0, 8, 0, 2) };
            var controls = new Dictionary<string, ComboBox>();
            Map original = new Map(); string target = "";
            string[] captions = {
                L.T("feature211_6"), L.T("feature211_7"), "Ultrawide (21:9)", "Ray Tracing (RT)", L.T("gfx_ray_reconstruction"),
                "Апскейлер (DLSS / FSR / XeSS)", L.T("feature211_8"), L.T("gfx_sharpening"), L.T("gfx_sharpener"),
                L.T("feature211_9"), "DLSS INT8", L.T("gfx_neural"),
                "Генерация кадров (FG)", "Движок FG", "NVIDIA Reflex", "Reflex 2 Frame Warp",
                L.T("feature211_10"), L.T("feature211_11"), L.T("feature211_12"), L.T("feature211_13"),
                "Лимит FPS", L.T("feature211_14"), L.T("feature211_15"), L.T("feature211_16"),
                "Вертикальная синхр. (VSync)", L.T("feature211_17"), L.T("feature211_18"),
                L.T("gfx_hdr"), L.T("feature211_19"), L.T("feature211_20"),
                L.T("feature211_21"), L.T("gfx_shadows"), L.T("gfx_lighting"), L.T("gfx_reflections"), L.T("gfx_volumetrics"), L.T("gfx_water"),
                L.T("feature211_22"), L.T("feature211_23"), L.T("feature211_24")
            };
            var gfxTips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "console", "Профиль консоли: ps5-pro (PS5 Pro · ультра детали и полные отражения), series-x (высокая графика) или series-s (меньше нагрузка на GPU/VRAM)" },
                { "resolution", "Разрешение рендера игры (default / auto — по монитору)" },
                { "frame_rate", "Целевой лимит кадров в секунду (60, 120, 144 или 0 без лимита)" },
                { "display_mode", "Режим вывода окна (полноэкранный / без рамки / в окне)" },
                { "ultrawide", "Поддержка сверхшироких мониторов 21:9 / 32:9 без чёрных полос" },
                { "vsync", "Убирает разрывы кадра, но может немного увеличить задержку ввода" },
                { "tearing", "Разрешает Variable Refresh / tearing для минимальной задержки" },
                { "skip_intro", "Пропускает вступительные заставки при запуске игры" },
                { "upscaler", "Технология масштабирования: DLSS (RTX), FSR (все GPU) или XeSS" },
                { "upscaler_mode", "Качество апскейлинга: native / quality (четче) → performance (больше FPS)" },
                { "upscaler_sharpening", "Сила резкости после апскейлинга (0 = выкл, 1 = максимум)" },
                { "frame_generation", "Умножение FPS генерацией кадров (2x / 3x / 4x)" },
                { "frame_generator", "Какой движок генерирует кадры (DLSS / FSR / XeSS)" },
                { "reflex", "Снижает задержку ввода на NVIDIA (boost — минимальная задержка)" },
                { "frame_warp", "Reflex 2 Frame Warp — дополнительное снижение задержки камеры" },
                { "rt", "Трассировка лучей: hardware (RTX, красиво), software (проще), off (макс. FPS)" },
                { "ray_reconstruction", "ИИ-шумоподавление трассировки лучей (DLSS Ray Reconstruction)" },
                { "texture_detail", "Качество текстур: full (максимум), 1/2 levels down (экономит видеопамять VRAM)" },
                { "draw_scale", "Дальность прорисовки объектов и детализации мира (в процентах)" },
                { "traffic_density", "Плотность транспорта на улицах (ниже — выше FPS на CPU)" },
                { "crowd_density", "Плотность пешеходов в городе (ниже — выше FPS на CPU)" },
                { "motion_blur", "Размытие изображения при быстром движении камеры" },
                { "depth_of_field", "Глубина резкости (размытие фона в катсценах и при прицеливании)" }
            };
            var toggleKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ultrawide", "vsync", "tearing", "skip_intro", "motion_blur", "depth_of_field",
                "ray_reconstruction", "frame_warp", "neural_rendering"
            };

            var sliderSyncs = new List<Action>();
            var itemPanels = new Dictionary<string, UIElement>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < gfxKeys.Length; i++)
            {
                string k = gfxKeys[i];
                var c = Choice(GfxOptionsForKey(k), -1); c.IsEditable = false; c.Width = 204; controls[k] = c;
                string cap = i < captions.Length ? captions[i] : k;
                string tip; gfxTips.TryGetValue(k, out tip);

                bool isPctSlider = (k == "traffic_density" || k == "crowd_density" || k == "draw_scale");
                bool isSharpSlider = (k == "upscaler_sharpening");
                bool isToggle = toggleKeys.Contains(k);

                if (isPctSlider || isSharpSlider)
                {
                    var box = new StackPanel { Margin = new Thickness(0, 4, 16, 8), ToolTip = tip };
                    var valLbl = new TextBlock { Text = "—", Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
                    var hdr = new DockPanel { Width = 228 };
                    DockPanel.SetDock(valLbl, Dock.Right);
                    hdr.Children.Add(valLbl);
                    hdr.Children.Add(Note(cap));
                    box.Children.Add(hdr);

                    var sl = new Slider
                    {
                        Width = 228,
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
                            valLbl.Text = sl.Value <= 0.001 ? GT("выкл", "off", "вимк") : txt;
                            if (!c.Items.Contains(txt)) c.Items.Add(txt); c.SelectedItem = txt;
                        }
                        else
                        {
                            string txt = ((int)Math.Round(sl.Value)).ToString(CultureInfo.InvariantCulture) + "%";
                            valLbl.Text = txt;
                            if (!c.Items.Contains(txt)) c.Items.Add(txt); c.SelectedItem = txt;
                        }
                        updating = false;
                    };
                    sliderSyncs.Add(() =>
                    {
                        updating = true;
                        string curTxt = Convert.ToString(c.SelectedItem ?? c.Text ?? ""); string raw = curTxt.Trim().TrimEnd('%');
                        double parsed;
                        if (isSharpSlider)
                        {
                            if (string.Equals(raw, "off", StringComparison.OrdinalIgnoreCase) || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                                parsed = 0.0;
                            sl.Value = Math.Max(sl.Minimum, Math.Min(sl.Maximum, parsed));
                            valLbl.Text = string.IsNullOrWhiteSpace(curTxt) ? GT("авто", "auto", "авто") : (parsed <= 0.001 ? GT("выкл", "off", "вимк") : curTxt);
                        }
                        else
                        {
                            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                                parsed = 100.0;
                            sl.Value = Math.Max(sl.Minimum, Math.Min(sl.Maximum, parsed));
                            valLbl.Text = string.IsNullOrWhiteSpace(curTxt) ? GT("авто", "auto", "авто") : (parsed.ToString("0", CultureInfo.InvariantCulture) + "%");
                        }
                        updating = false;
                    });
                    box.Children.Add(sl);
                    itemPanels[k] = box;
                }
                else if (isToggle)
                {
                    bool useTrueFalse = (k == "ultrawide" || k == "vsync" || k == "tearing" || k == "skip_intro");
                    var chk = new CheckBox
                    {
                        Content = cap,
                        Foreground = TextMain,
                        Margin = new Thickness(0, 6, 18, 6),
                        MinWidth = 204,
                        ToolTip = tip
                    };
                    bool updating = false;
                    chk.Click += (s, e) =>
                    {
                        if (updating) return;
                        updating = true;
                        bool on = chk.IsChecked == true;
                        string tv = useTrueFalse ? (on ? "true" : "false") : (on ? "on" : "off"); if (!c.Items.Contains(tv)) c.Items.Add(tv); c.SelectedItem = tv;
                        updating = false;
                    };
                    sliderSyncs.Add(() =>
                    {
                        updating = true;
                        chk.IsChecked = On(Convert.ToString(c.SelectedItem ?? c.Text));
                        updating = false;
                    });
                    itemPanels[k] = chk;
                }
                else
                {
                    var box = new StackPanel { Margin = new Thickness(0, 4, 14, 8), ToolTip = tip };
                    var lbl = Note(cap);
                    lbl.Margin = new Thickness(2, 0, 0, 3);
                    box.Children.Add(lbl);
                    c.ToolTip = tip;
                    box.Children.Add(c);
                    sliderSyncs.Add(() =>
                    {
                        if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
                    });
                    itemPanels[k] = box;
                }
            }

            Action<string, string, string[], bool> addGroup = (title, subtitle, keys, collapsed) =>
            {
                var wp = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
                foreach (string k in keys)
                {
                    UIElement el;
                    if (itemPanels.TryGetValue(k, out el))
                    {
                        wp.Children.Add(el);
                        itemPanels.Remove(k);
                    }
                }
                if (wp.Children.Count == 0) return;

                if (collapsed)
                {
                    var advWrap = new StackPanel();
                    if (!string.IsNullOrEmpty(subtitle))
                        advWrap.Children.Add(new TextBlock { Text = subtitle, Foreground = TextMuted, FontSize = 11, Margin = new Thickness(0, 2, 0, 6), TextWrapping = TextWrapping.Wrap });
                    advWrap.Children.Add(wp);
                    var advBorder = new Border
                    {
                        Background = BgInput,
                        BorderBrush = BorderCol,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(12, 8, 12, 10),
                        Margin = new Thickness(0, 4, 0, 6),
                        Child = new Expander { Header = title, Content = advWrap, Foreground = TextMain, IsExpanded = false }
                    };
                    fields.Children.Add(advBorder);
                    return;
                }

                var grpStack = new StackPanel();
                grpStack.Children.Add(new TextBlock { Text = title, Foreground = Primary, FontSize = 13, FontWeight = FontWeights.SemiBold });
                if (!string.IsNullOrEmpty(subtitle))
                    grpStack.Children.Add(new TextBlock { Text = subtitle, Foreground = TextMuted, FontSize = 11, Margin = new Thickness(0, 2, 0, 4), TextWrapping = TextWrapping.Wrap });
                grpStack.Children.Add(wp);
                fields.Children.Add(new Border
                {
                    Background = BgInput,
                    BorderBrush = BorderCol,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 10, 12, 8),
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = grpStack
                });
            };

            addGroup(
                GT("Экран и производительность", "Display & Performance", "Екран і продуктивність"),
                GT("Разрешение, профиль консоли, лимит FPS и базовые переключатели вывода.", "Resolution, console profile, FPS cap, and display toggles.", "Роздільна здатність, профіль консолі, ліміт FPS і базові перемикачі."),
                new[] { "console", "resolution", "frame_rate", "display_mode", "ultrawide", "vsync", "tearing", "skip_intro" },
                false);

            addGroup(
                GT("Апскейлинг и генерация кадров (DLSS / FSR / XeSS)", "Upscaling & Frame Generation", "Апскейлінг і генерація кадрів"),
                GT("Настройка масштабирования, резкости, Multi-Frame Generation и низкой задержки Reflex.", "Upscaler mode, sharpness, Frame Generation, and NVIDIA Reflex.", "Налаштування масштабування, різкості, генерації кадрів і Reflex."),
                new[] { "upscaler", "upscaler_mode", "upscaler_sharpening", "frame_generation", "frame_generator", "reflex", "frame_warp" },
                false);

            addGroup(
                GT("Качество мира и трассировка лучей", "World Quality & Ray Tracing", "Якість світу і трасування променів"),
                GT("Текстуры, тени, освещение, отражения, трассировка лучей и плотность города.", "Textures, shadows, lighting, reflections, RT, and city density.", "Текстури, тіні, освітлення, відблиски, RT і щільність міста."),
                new[] { "rt", "ray_reconstruction", "quality", "texture_detail", "draw_scale", "traffic_density", "crowd_density", "directional_shadow_quality", "lighting_quality", "reflection_quality", "volumetrics_quality", "water_quality" },
                false);

            addGroup(
                GT("Постобработка и HDR", "Post-Processing & HDR", "Постобробка і HDR"),
                GT("Кинематографичные эффекты камеры и расширенный динамический диапазон.", "Camera effects and High Dynamic Range output.", "Ефекти камери та HDR."),
                new[] { "motion_blur", "depth_of_field", "hdr", "hdr_on", "hdr_off" },
                false);

            var restKeys = itemPanels.Keys.ToArray();
            if (restKeys.Length > 0)
            {
                addGroup(
                    GT("Продвинутые параметры (DLSS пресеты и буфер текстур)", "Advanced Settings (DLSS Presets & Texture Pool)", "Розширені параметри (DLSS і пам'ять текстур)"),
                    GT("Для опытных пользователей — оставьте «default», если не уверены.", "For advanced users — leave as 'default' if unsure.", "Для досвідчених користувачів — залиште «default»."),
                    restKeys,
                    true);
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
                Action<ComboBox, string> setCbVal = (cb, v) =>
                {
                    string clean = (v ?? "").Trim();
                    if (string.IsNullOrEmpty(clean)) clean = "default";
                    int found = -1;
                    for (int idx = 0; idx < cb.Items.Count; idx++)
                    {
                        if (string.Equals(Convert.ToString(cb.Items[idx]), clean, StringComparison.OrdinalIgnoreCase))
                        { found = idx; break; }
                    }
                    if (found < 0) { cb.Items.Add(clean); found = cb.Items.Count - 1; }
                    cb.SelectedIndex = found;
                };
                Mirror(original); foreach (var pair in controls) setCbVal(pair.Value, ForkFiles.Get(original, pair.Key));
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
                Action<string, string> pickPreset = (pk, pv) => { var cb = controls[pk]; if (!cb.Items.Contains(pv)) cb.Items.Add(pv); cb.SelectedItem = pv; };
                foreach (string k in new[] { "crowd_density", "traffic_density", "draw_scale" }) pickPreset(k, pct[n]);
                pickPreset("texture_detail", new[] { "", "2 levels down", "1 level down", "full", "full" }[n]);
                pickPreset("rt", n < 3 ? "off" : n == 3 ? "software" : "hardware");
                pickPreset("depth_of_field", n >= 3 ? "on" : "off");
                pickPreset("motion_blur", n == 4 ? "on" : "off");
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
                    string value = (c.Value.SelectedItem != null ? Convert.ToString(c.Value.SelectedItem) : (c.Value.Text ?? "")).Trim(); if (value.Length > 0 && value != ForkFiles.Get(original, c.Key))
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
        bool Playing() { return Running(_gameProc); }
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
            var log = new[] { Path.Combine(dir, "last-run.log"), Path.Combine(dir, @"logs\last-run.log"), Local(@"app.skuza.vodka\logs\last-run.log") }.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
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
            if (_cfg.EnableGameBoost) { ApplyGamePriority(p); try { p.PriorityClass = ProcessPriorityClass.High; } catch { } }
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
