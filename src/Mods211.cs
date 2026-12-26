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

    public partial class MainWindow
    {
        class ExclusiveModDescriptor
        {
            public string Author, Archive, Artwork;
            public Func<ExclusiveModDescriptor, UIElement> Card;
        }
        IEnumerable<ExclusiveModDescriptor> Exclusives()
        {
            yield return new ExclusiveModDescriptor { Author = "hollyplugg", Archive = "hollyplugg-music-mod.zip", Artwork = "mod_hollyplugg_bg.jpg", Card = BuildExclusiveHollypluggModCard };
        }
        static string Version211(string file)
        {
            try { return FileVersionInfo.GetVersionInfo(file).FileVersion ?? ""; } catch { return ""; }
        }
        class Asset211 { public string name { get; set; } public string browser_download_url { get; set; } }
        class Release211 { public bool draft { get; set; } public bool prerelease { get; set; } public string tag_name { get; set; } public List<Asset211> assets { get; set; } }
        static Release211 Latest(string repo)
        {
            if (!Regex.IsMatch(repo, @"^[\w.-]+/[\w.-]+$")) throw new InvalidDataException(repo);
            return new JavaScriptSerializer().Deserialize<Release211>(Pack211.Fetch("https://api.github.com/repos/" + repo + "/releases/latest"));
        }
        static string VodkaContinuedAsset()
        {
            try
            {
                var all = new JavaScriptSerializer().Deserialize<List<Release211>>(Pack211.Fetch("https://git.gtahub.st/api/v1/repos/ClemEsBot1/vodka-continued/releases"));
                foreach (var release in all.Where(x => x.assets != null && !x.draft))
                {
                    string url = WinAsset(release);
                    if (url != null && url.StartsWith("https://git.gtahub.st/")) return url;
                }
            }
            catch { }
            return "https://git.gtahub.st/ClemEsBot1/vodka-continued/releases/download/vodka-continued-1.1.2-beta.2/vodka-continued-win64.zip";
        }
        static string VictoryAsset()
        {
            try
            {
                var all = new JavaScriptSerializer().Deserialize<List<Release211>>(Pack211.Fetch("https://git.victorybogdy.com/api/v1/repos/victory-bogdy/victory-bogdy/releases"));
                foreach (var release in all.Where(x => x.assets != null && !x.draft && !x.prerelease))
                {
                    string url = WinAsset(release);
                    if (url != null && url.StartsWith("https://git.victorybogdy.com/")) return url;
                }
            }
            catch { }
            return "https://git.victorybogdy.com/victory-bogdy/victory-bogdy/releases/download/launcher-v2.1.0/VIctory-Bogdy-Launcher.exe";
        }
        static string RadicleAsset(string page)
        {
            string id = Uri.UnescapeDataString(page.Substring(page.LastIndexOf('/') + 1));
            string api = "https://iris.radicle.network/api/v1/projects/" + id;
            var js = new JavaScriptSerializer(); var doc = js.Deserialize<Obj>(Pack211.Fetch(api));
            string head = Convert.ToString(doc["head"]);
            if (!Regex.IsMatch(head, @"^[0-9a-f]{40,64}$")) return "";
            var readme = js.Deserialize<Obj>(Pack211.Fetch(api + "/blob/" + head + "/README.md"));
            string body = Convert.ToString(readme["content"]);
            var hit = Regex.Match(body, @"https://github\.com/[\w.-]+/[\w.-]+/releases/download/[\w.-]+/[\w.-]+\.(?:zip|exe)\b", RegexOptions.IgnoreCase);
            if (hit.Success) return hit.Value;
            var repo = Regex.Match(body, @"https://github\.com/([\w.-]+/[\w.-]+)/releases/latest");
            if (repo.Success) return WinAsset(Latest(repo.Groups[1].Value));
            return "";
        }
        static string WinAsset(Release211 release)
        {
            var a = release.assets.Where(x => Regex.IsMatch(x.name, @"\.(zip|exe)$", RegexOptions.IgnoreCase) && !Regex.IsMatch(x.name, "linux|macos|arm64|source|symbols|debug", RegexOptions.IgnoreCase)).OrderByDescending(x => Regex.IsMatch(x.name, "windows|win64|x64", RegexOptions.IgnoreCase)).ThenByDescending(x => x.name.EndsWith(".zip")).FirstOrDefault();
            return a == null ? "" : a.browser_download_url;
        }
        UIElement ForkUpdates()
        {
            var sp = new StackPanel();
            foreach (string kind in new[] { "VODKA Continued", "VODKA", "VIctory Bogdy", "PengVIn" })
            {
                string page = kind == "VODKA Continued" ? "https://git.gtahub.st/ClemEsBot1/vodka-continued/releases" : kind == "VODKA" ? "https://github.com/skuza-oss/vodka/releases/latest" : kind == "PengVIn" ? PengVInRadicleUrl : VictoryBogdyRadicleUrl;
                string local = kind == "VODKA Continued" ? "VODKA-Continued" : kind == "VODKA" ? @"app.skuza.vodka" : kind == "PengVIn" ? "PengVIn" : "VIctoryBogdy";
                string label = kind == "VODKA Continued" ? "VODKA Continued (Основной)" : kind;
                var note = Note(label); note.Width = 290;
                Action detect = () =>
                {
                    string f = FindForkExe(_cfg.VodkaDir);
                    bool match = kind == "VODKA Continued"
                        ? (!String.IsNullOrEmpty(f) && f.EndsWith("vodka-continued.exe", StringComparison.OrdinalIgnoreCase))
                        : (ForkKind() == kind && !String.IsNullOrEmpty(f));
                    if (!match) f = FindForkExe(Local(local));
                    if (!String.IsNullOrEmpty(f) && !Directory.Exists(f)) { string v = Version211(f); note.Text = label + "  " + (v == "" ? "—" : v); note.ToolTip = f; }
                };
                detect(); _setFork.TextChanged += (s, e) => detect();
                var btn = Btn(L.T("feature211_84"), () =>
                {
                    if (Playing() || preparing || Running(_serverProc)) throw new InvalidOperationException(L.T("feature211_85")); string url = null; note.Text = label + " …";
                    Work(() =>
                    {
                        try { url = kind == "VODKA Continued" ? VodkaContinuedAsset() : kind == "VODKA" ? WinAsset(Latest("skuza-oss/vodka")) : kind == "VIctory Bogdy" ? VictoryAsset() : RadicleAsset(page); } catch { }
                    }, () =>
                    {
                        if (String.IsNullOrEmpty(url) || (!url.StartsWith("https://github.com/") && !url.StartsWith("https://git.victorybogdy.com/") && !url.StartsWith("https://git.gtahub.st/"))) { note.Text = label + " · " + L.T("feature211_86"); Process.Start(page); return; }
                        if (kind != "VODKA Continued" && kind != "VODKA" && MessageBox.Show(url, kind, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
                        string file = Path.GetFileName(new Uri(url).AbsolutePath);
                        string dir = Path.Combine(_dataDir, "forks", kind, Guid.NewGuid().ToString("N")), path = ForkFiles.Root(dir, file);
                        string exe = "";
                        Work(() =>
                        {
                            Directory.CreateDirectory(dir); Pack211.DownloadHttps(url, path, 2147483648L, n => Ui(() => note.Text = kind + "  " + (n / 1048576.0).ToString("0.0") + " MB"));
                            if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            {
                                using (var z = ZipFile.OpenRead(path))
                                {
                                    long total = 0;
                                    foreach (var e in z.Entries)
                                    {
                                        if (String.IsNullOrEmpty(e.Name)) continue;
                                        string target = ForkFiles.Root(dir, e.FullName);
                                        if ((total += e.Length) > 4294967296L) throw new InvalidDataException();
                                        Directory.CreateDirectory(Path.GetDirectoryName(target)); e.ExtractToFile(target);
                                    }
                                }
                                exe = FindForkExe(dir);
                            }
                            else if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = FindForkExe(path);
                        }, () =>
                        {
                            note.Text = kind + " " + Version211(exe);
                            if (!String.IsNullOrEmpty(exe))
                            {
                                if (preparing || Playing() || Running(_serverProc)) { note.Text = exe; note.ToolTip = exe; return; }
                                _cfg.VodkaDir = Path.GetDirectoryName(exe);
                                if (String.IsNullOrEmpty(FindForkExe(_cfg.VodkaDir))) _cfg.VodkaDir = exe;
                                _setFork.Text = _cfg.VodkaDir; SaveConfig(); reloadVideo(); RefreshInstalledMods();
                                note.Text = kind + " " + Version211(exe) + " · " + L.T("feature211_87");
                            }
                            else Process.Start("explorer.exe", "/select,\"" + path + "\"");
                        });
                    });
                }, 215);
                sp.Children.Add(Row(note, btn));
            }
            return sp;
        }
        readonly Map availableMods = new Map(StringComparer.OrdinalIgnoreCase);
        readonly object modLock = new object();
        string RepoFile() { return Path.Combine(_dataDir, "mod-sources.json"); }
        Map ReadSources() { try { return new Map(new JavaScriptSerializer().Deserialize<Map>(File.ReadAllText(RepoFile())), StringComparer.OrdinalIgnoreCase); } catch { return new Map(StringComparer.OrdinalIgnoreCase); } }
        void RememberMods(List<string> files, string repo, string tag)
        {
            if (!Regex.IsMatch(repo, @"^[\w.-]+/[\w.-]+$")) return;
            lock (modLock)
            {
                var db = ReadSources(); foreach (var f in files) if (Pack211.Valid(f)) db[f] = repo + "|" + tag;
                File.WriteAllText(RepoFile(), new JavaScriptSerializer().Serialize(db));
            }
        }
        static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9]", ""); }
        bool checkingMods, queuedUpdates;
        void ModUpdates(bool apply)
        {
            if (checkingMods) return;
            if (_portwatchCatalog == null) { queuedUpdates = apply; LoadPortWatchMods(""); return; }
            apply = apply || queuedUpdates; queuedUpdates = false;
            var list = _portwatchCatalog.ToArray(); var names = LoadModManifests().Keys.ToArray(); string dir = GetActiveModsDir();
            var pending = new Map(StringComparer.OrdinalIgnoreCase); var releases = new Dictionary<string, Release211>(); int errors = 0;
            checkingMods = true;
            Work(() =>
            {
                var db = ReadSources();
                foreach (var key in names)
                {
                    if (!Pack211.Valid(key) || key.StartsWith("revived-") || !File.Exists(Path.Combine(dir, key))) continue;
                    string[] known = ForkFiles.Get(db, key).Split('|'); string repo = known[0];
                    if (repo == "")
                    {
                        string id = Norm(Path.GetFileNameWithoutExtension(key));
                        var matches = list.Where(d => new[] { "repo", "name", "id" }.Any(k => d.ContainsKey(k) && Norm(Convert.ToString(d[k]).Split('/').Last()) == id)).ToList();
                        if (matches.Count != 1 || !matches[0].ContainsKey("repo")) continue;
                        repo = Convert.ToString(matches[0]["repo"]).Replace("https://github.com/", "").Trim('/');
                    }
                    try
                    {
                        if (!releases.ContainsKey(repo)) releases[repo] = Latest(repo);
                        var rel = releases[repo]; string v = known.Length > 1 ? known[1] : "";
                        if (v == "") v = Version211(Path.Combine(dir, key));
                        if (v == "" || SocialService.CompareVersions(rel.tag_name.TrimStart('v', 'V'), v.TrimStart('v', 'V')) > 0) pending[key] = repo;
                    }
                    catch { errors++; }
                }
            }, () =>
            {
                checkingMods = false; availableMods.Clear(); foreach (var kv in pending) availableMods[kv.Key] = kv.Value;
                RefreshInstalledMods(); _modsMsg.Text = L.T("feature211_88") + pending.Count + "  ·  " + L.T("feature211_89") + errors;
                if (!apply || pending.Count == 0 || dir != GetActiveModsDir()) return;
                string[] repos = pending.Values.Distinct().ToArray();
                if (MessageBox.Show(String.Join("\n", repos.Select(x => x + "  " + releases[x].tag_name)), L.T("feature211_90"), MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
                var queue = new Queue<string>(repos); Action next = null;
                next = () => { if (queue.Count == 0) { ModUpdates(false); return; } if (dir != GetActiveModsDir()) return; string repo = queue.Dequeue(); InstallModFromUrlOrRepo(repo, repo, "", next); }; next();
            }, () => checkingMods = false);
        }
    }
}
