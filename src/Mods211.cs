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
        static string WinAsset(Release211 release)
        {
            var a = release.assets.Where(x => Regex.IsMatch(x.name, @"\.(zip|exe)$", RegexOptions.IgnoreCase) && !Regex.IsMatch(x.name, "linux|macos|arm64|source|symbols|debug", RegexOptions.IgnoreCase)).OrderByDescending(x => Regex.IsMatch(x.name, "windows|win64|x64", RegexOptions.IgnoreCase)).ThenByDescending(x => x.name.EndsWith(".zip")).FirstOrDefault();
            return a == null ? "" : a.browser_download_url;
        }
        UIElement ForkUpdates()
        {
            var sp = new StackPanel();
            foreach (string kind in new[] { "VODKA Continued", "VODKA" })
            {
            string page = kind == "VODKA Continued" ? "https://git.gtahub.st/ClemEsBot1/vodka-continued/releases" : "https://github.com/skuza-oss/vodka/releases/latest";
            string local = kind == "VODKA Continued" ? "VODKA-Continued" : @"app.skuza.vodka";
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
            try { url = kind == "VODKA Continued" ? VodkaContinuedAsset() : WinAsset(Latest("skuza-oss/vodka")); } catch { }
                    }, () =>
                    {
                        if (String.IsNullOrEmpty(url) || (!url.StartsWith("https://github.com/") && !url.StartsWith("https://git.gtahub.st/"))) { note.Text = label + " · " + L.T("feature211_86"); Process.Start(page); return; }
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
                var db = ReadSources(); foreach (var f in files) { string fn = Path.GetFileName(f ?? ""); string low = fn.ToLowerInvariant(); if (Pack211.Valid(fn) || low.EndsWith(".dll") || low.EndsWith(".asi") || low.EndsWith(".luau")) db[fn] = repo + "|" + tag; }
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

        private sealed class ForkTransferEntry
        {
            public string Label;
            public string Dir;
            public override string ToString() { return Label; }
        }

        private sealed class TransferItemRow
        {
            public bool IsPlugin;
            public string FilePath;
            public string FileName;
            public CheckBox Box;
        }

        private List<ForkTransferEntry> DiscoverForkEntries()
        {
            var list = new List<ForkTransferEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool sm = _cfg != null && _cfg.StreamerMode;
            string activeNorm = "";
            try
            {
                string activeExe = FindForkExe(_cfg != null ? _cfg.VodkaDir : "");
                if (!string.IsNullOrEmpty(activeExe)) activeNorm = Path.GetFullPath(Path.GetDirectoryName(activeExe)).TrimEnd('\\');
                else if (_cfg != null && !string.IsNullOrWhiteSpace(_cfg.VodkaDir) && Directory.Exists(_cfg.VodkaDir))
                    activeNorm = Path.GetFullPath(_cfg.VodkaDir).TrimEnd('\\');
            }
            catch { }

            Action<string, string> tryAdd = (dir, hintKind) =>
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
                string norm;
                try { norm = Path.GetFullPath(dir).TrimEnd('\\'); } catch { return; }
                if (!seen.Add(norm)) return;
                string exe = FindForkExe(norm);
                string kind = hintKind;
                if (string.IsNullOrEmpty(kind))
                {
                    if (!string.IsNullOrEmpty(exe) && Path.GetFileName(exe).IndexOf("continued", StringComparison.OrdinalIgnoreCase) >= 0)
                        kind = "VODKA Continued";
                    else if (!string.IsNullOrEmpty(exe) && Path.GetFileName(exe).IndexOf("vodka", StringComparison.OrdinalIgnoreCase) >= 0)
                        kind = "VODKA";
                    else if (!string.IsNullOrEmpty(exe))
                        kind = Path.GetFileNameWithoutExtension(exe);
                    else
                        kind = Path.GetFileName(norm);
                }
                string activeTag = string.Equals(norm, activeNorm, StringComparison.OrdinalIgnoreCase)
                    ? GT(" [текущий]", " [active]", " [поточний]") : "";
                string displayPath = StreamerPrivacyService.MaskPath(norm, sm);
                list.Add(new ForkTransferEntry { Dir = norm, Label = kind + activeTag + " — " + displayPath });
            };

            if (!string.IsNullOrEmpty(activeNorm)) tryAdd(activeNorm, "");

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            tryAdd(Path.Combine(local, "VODKA-Continued"), "VODKA Continued");
            tryAdd(Path.Combine(local, "VODKA"), "VODKA");
            tryAdd(Path.Combine(desktop, "vodka-continued-win64"), "VODKA Continued");

            try
            {
                string vcfg = Path.Combine(roaming, "app.skuza.vodka", "launcher-config.json");
                if (File.Exists(vcfg))
                {
                    var vdoc = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(vcfg, Encoding.UTF8));
                    if (vdoc != null && vdoc.ContainsKey("paths") && vdoc["paths"] is Dictionary<string, object>)
                    {
                        var vp = (Dictionary<string, object>)vdoc["paths"];
                        if (vp.ContainsKey("larpExe") && vp["larpExe"] != null)
                        {
                            string d = Path.GetDirectoryName(vp["larpExe"].ToString().Trim());
                            if (!string.IsNullOrEmpty(d)) tryAdd(d, "");
                        }
                    }
                }
            }
            catch { }

            try
            {
                string forksRoot = Path.Combine(_dataDir, "forks");
                if (Directory.Exists(forksRoot))
                {
                    foreach (string kindDir in Directory.GetDirectories(forksRoot))
                    {
                        string kName = Path.GetFileName(kindDir);
                        foreach (string sub in Directory.GetDirectories(kindDir))
                            if (!string.IsNullOrEmpty(FindForkExe(sub))) tryAdd(sub, kName);
                    }
                }
            }
            catch { }

            return list;
        }

        private static void CopyDirTransfer(string srcDir, string dstDir, bool overwrite)
        {
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);
            foreach (string f in Directory.GetFiles(srcDir))
            {
                string target = Path.Combine(dstDir, Path.GetFileName(f));
                if (overwrite || !File.Exists(target)) File.Copy(f, target, overwrite);
            }
            foreach (string sub in Directory.GetDirectories(srcDir))
                CopyDirTransfer(sub, Path.Combine(dstDir, Path.GetFileName(sub)), overwrite);
        }

        private void ShowModTransferDialog()
        {
            var forks = DiscoverForkEntries();
            var root = new StackPanel();
            root.Children.Add(new TextBlock
            {
                Text = GT("Выберите исходный и целевой форк, а затем отметьте моды (.dll) и/или плагины (.asi) для переноса.",
                          "Choose source and target forks, then select mods (.dll) and/or plugins (.asi) to transfer.",
                          "Оберіть вихідний і цільовий форк, а потім позначте моди (.dll) та/або плагіни (.asi) для перенесення."),
                Foreground = TextSub, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12)
            });

            var cbFrom = new ComboBox { Height = 36, MinWidth = 390 };
            var cbTo = new ComboBox { Height = 36, MinWidth = 390 };
            foreach (var f in forks) { cbFrom.Items.Add(f); cbTo.Items.Add(f); }
            if (cbFrom.Items.Count > 1) { cbFrom.SelectedIndex = 1; cbTo.SelectedIndex = 0; }
            else if (cbFrom.Items.Count == 1) { cbFrom.SelectedIndex = 0; cbTo.SelectedIndex = 0; }

            Action<ComboBox> browseFork = box =>
            {
                using (var dlg = new Forms.FolderBrowserDialog { Description = GT("Выберите папку форка", "Select fork folder", "Оберіть папку форка") })
                {
                    if (dlg.ShowDialog() == Forms.DialogResult.OK && Directory.Exists(dlg.SelectedPath))
                    {
                        string norm = Path.GetFullPath(dlg.SelectedPath).TrimEnd('\\');
                        bool sm = _cfg != null && _cfg.StreamerMode;
                        var entry = new ForkTransferEntry { Dir = norm, Label = Path.GetFileName(norm) + " — " + StreamerPrivacyService.MaskPath(norm, sm) };
                        box.Items.Add(entry);
                        box.SelectedItem = entry;
                    }
                }
            };

            var rowFrom = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var btnBrowseFrom = MakeButton(GT("Обзор...", "Browse...", "Огляд..."), BgInput, 96, 36);
            btnBrowseFrom.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseFrom.Click += (s, e) => browseFork(cbFrom);
            DockPanel.SetDock(btnBrowseFrom, Dock.Right);
            rowFrom.Children.Add(btnBrowseFrom);
            rowFrom.Children.Add(cbFrom);
            root.Children.Add(new TextBlock { Text = GT("Из какого форка:", "From fork:", "З якого форка:"), Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            root.Children.Add(rowFrom);

            var rowTo = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnBrowseTo = MakeButton(GT("Обзор...", "Browse...", "Огляд..."), BgInput, 96, 36);
            btnBrowseTo.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseTo.Click += (s, e) => browseFork(cbTo);
            DockPanel.SetDock(btnBrowseTo, Dock.Right);
            rowTo.Children.Add(btnBrowseTo);
            rowTo.Children.Add(cbTo);
            root.Children.Add(new TextBlock { Text = GT("В какой форк:", "To fork:", "У який форк:"), Foreground = Primary, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            root.Children.Add(rowTo);

            var swapRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnSwap = MakeButton(GT("⇄ Поменять местами", "⇄ Swap forks", "⇄ Поміняти місцями"), BgInput, 185, 32);
            btnSwap.Margin = new Thickness(0, 0, 8, 4);
            btnSwap.Click += (s, e) =>
            {
                var a = cbFrom.SelectedItem; var b = cbTo.SelectedItem;
                if (a != null && b != null)
                {
                    if (!cbFrom.Items.Contains(b)) cbFrom.Items.Add(b);
                    if (!cbTo.Items.Contains(a)) cbTo.Items.Add(a);
                    cbFrom.SelectedItem = b;
                    cbTo.SelectedItem = a;
                }
            };
            swapRow.Children.Add(btnSwap);
            root.Children.Add(swapRow);

            var chkMods = new CheckBox { Content = GT("Моды (mods\\ — .dll)", "Mods (mods\\ — .dll)", "Моди (mods\\ — .dll)"), IsChecked = true, Foreground = TextMain, Margin = new Thickness(0, 2, 16, 4) };
            var chkPlugins = new CheckBox { Content = GT("Плагины (plugins\\ — .asi)", "Plugins (plugins\\ — .asi)", "Плагіни (plugins\\ — .asi)"), IsChecked = true, Foreground = TextMain, Margin = new Thickness(0, 2, 0, 4) };
            var catRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            catRow.Children.Add(chkMods);
            catRow.Children.Add(chkPlugins);
            root.Children.Add(catRow);

            var itemsHost = new StackPanel();
            var itemsScroll = new ScrollViewer
            {
                Content = itemsHost,
                Height = 170,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = BgInput,
                Padding = new Thickness(10, 6, 10, 6)
            };
            var itemsBorder = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = itemsScroll,
                Margin = new Thickness(0, 0, 0, 10)
            };
            root.Children.Add(itemsBorder);

            var rows = new List<TransferItemRow>();
            Action populateItems = () =>
            {
                itemsHost.Children.Clear();
                rows.Clear();
                var srcEntry = cbFrom.SelectedItem as ForkTransferEntry;
                if (srcEntry == null || !Directory.Exists(srcEntry.Dir))
                {
                    itemsHost.Children.Add(new TextBlock { Text = GT("Выберите исходный форк.", "Select a source fork.", "Оберіть вихідний форк."), Foreground = TextMuted, FontSize = 12 });
                    return;
                }
                int modCount = 0, plugCount = 0;
                string modsDir = Path.Combine(srcEntry.Dir, "mods");
                if (Directory.Exists(modsDir))
                {
                    foreach (string f in Directory.GetFiles(modsDir, "*.dll").Concat(Directory.GetFiles(modsDir, "*.dll.disabled")))
                    {
                        modCount++;
                        string fn = Path.GetFileName(f);
                        bool isRevived = fn.StartsWith("revived-", StringComparison.OrdinalIgnoreCase);
                        long kb = Math.Max(1, new FileInfo(f).Length / 1024);
                        var cb = new CheckBox
                        {
                            Content = "[MOD .dll]  " + fn + "  (" + kb + " КБ)" + (isRevived ? "  — ReVIved" : ""),
                            IsChecked = (chkMods.IsChecked == true) && !isRevived,
                            Foreground = TextMain,
                            Margin = new Thickness(0, 3, 0, 3)
                        };
                        if (chkMods.IsChecked == true) itemsHost.Children.Add(cb);
                        rows.Add(new TransferItemRow { IsPlugin = false, FilePath = f, FileName = fn, Box = cb });
                    }
                }
                string plugDir = Path.Combine(srcEntry.Dir, "plugins");
                if (Directory.Exists(plugDir))
                {
                    foreach (string f in Directory.GetFiles(plugDir, "*.asi").Concat(Directory.GetFiles(plugDir, "*.asi.disabled")))
                    {
                        plugCount++;
                        string fn = Path.GetFileName(f);
                        long kb = Math.Max(1, new FileInfo(f).Length / 1024);
                        var cb = new CheckBox
                        {
                            Content = "[PLUGIN .asi]  " + fn + "  (" + kb + " КБ)",
                            IsChecked = (chkPlugins.IsChecked == true),
                            Foreground = TextMain,
                            Margin = new Thickness(0, 3, 0, 3)
                        };
                        if (chkPlugins.IsChecked == true) itemsHost.Children.Add(cb);
                        rows.Add(new TransferItemRow { IsPlugin = true, FilePath = f, FileName = fn, Box = cb });
                    }
                }
                chkMods.Content = GT("Моды (mods\\ — .dll)", "Mods (mods\\ — .dll)", "Моди (mods\\ — .dll)") + " [" + modCount + "]";
                chkPlugins.Content = GT("Плагины (plugins\\ — .asi)", "Plugins (plugins\\ — .asi)", "Плагіни (plugins\\ — .asi)") + " [" + plugCount + "]";
                if (itemsHost.Children.Count == 0)
                    itemsHost.Children.Add(new TextBlock { Text = GT("В выбранных категориях файлов .dll / .asi не найдено.", "No .dll / .asi files found in selected categories.", "У вибраних категоріях файлів .dll / .asi не знайдено."), Foreground = TextMuted, FontSize = 12 });
            };

            cbFrom.SelectionChanged += (s, e) => populateItems();
            chkMods.Click += (s, e) => populateItems();
            chkPlugins.Click += (s, e) => populateItems();

            var selRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var btnAll = MakeButton(GT("Выбрать все", "Select all", "Вибрати всі"), BgInput, 128, 30);
            btnAll.Margin = new Thickness(0, 0, 8, 4);
            btnAll.Click += (s, e) => { foreach (var r in rows) if ((r.IsPlugin && chkPlugins.IsChecked == true) || (!r.IsPlugin && chkMods.IsChecked == true)) r.Box.IsChecked = true; };
            var btnNone = MakeButton(GT("Снять все", "Clear all", "Зняти всі"), BgInput, 118, 30);
            btnNone.Margin = new Thickness(0, 0, 14, 4);
            btnNone.Click += (s, e) => { foreach (var r in rows) r.Box.IsChecked = false; };
            var chkMove = new CheckBox { Content = GT("Переместить (удалить из исходного)", "Move (delete from source)", "Перемістити (видалити з вихідного)"), IsChecked = false, Foreground = TextSub, Margin = new Thickness(0, 4, 14, 4) };
            var chkOverwrite = new CheckBox { Content = GT("Перезаписывать существующие", "Overwrite existing", "Перезаписувати наявні"), IsChecked = true, Foreground = TextSub, Margin = new Thickness(0, 4, 0, 4) };
            selRow.Children.Add(btnAll);
            selRow.Children.Add(btnNone);
            selRow.Children.Add(chkMove);
            selRow.Children.Add(chkOverwrite);
            root.Children.Add(selRow);

            var status = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };
            root.Children.Add(status);

            var actionRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnGo = MakeButton(GT("⇄ Перенести выбранное", "⇄ Transfer selected", "⇄ Перенести вибране"), Primary, 210, 36);
            var btnClose = MakeButton(GT("Закрыть", "Close", "Закрити"), BgInput, 110, 36);
            btnClose.Margin = new Thickness(8, 0, 0, 0);
            actionRow.Children.Add(btnGo);
            actionRow.Children.Add(btnClose);
            root.Children.Add(actionRow);

            populateItems();

            var dlgWin = Dialog211(root, GT("Перенос модов и плагинов между форками", "Transfer Mods & Plugins Between Forks", "Перенесення модів і плагінів між форками"));
            dlgWin.Width = 650;
            dlgWin.Height = 610;
            ShareGlass(dlgWin);
            btnClose.Click += (s, e) => dlgWin.Close();

            btnGo.Click += (s, e) =>
            {
                var srcEntry = cbFrom.SelectedItem as ForkTransferEntry;
                var dstEntry = cbTo.SelectedItem as ForkTransferEntry;
                if (srcEntry == null || dstEntry == null)
                {
                    status.Foreground = AccentCoral;
                    status.Text = GT("Выберите оба форка.", "Select both forks.", "Оберіть обидва форки.");
                    return;
                }
                if (string.Equals(srcEntry.Dir, dstEntry.Dir, StringComparison.OrdinalIgnoreCase))
                {
                    status.Foreground = AccentCoral;
                    status.Text = GT("Исходный и целевой форк совпадают — выберите разные папки.", "Source and target forks are the same.", "Вихідний і цільовий форк збігаються.");
                    return;
                }
                var chosen = rows.Where(r => r.Box.IsChecked == true && ((r.IsPlugin && chkPlugins.IsChecked == true) || (!r.IsPlugin && chkMods.IsChecked == true))).ToList();
                if (chosen.Count == 0)
                {
                    status.Foreground = AccentWarn;
                    status.Text = GT("Не выбрано ни одного мода или плагина.", "No mods or plugins selected.", "Не вибрано жодного мода чи плагіна.");
                    return;
                }

                bool doMove = chkMove.IsChecked == true;
                bool overwrite = chkOverwrite.IsChecked == true;
                int copiedMods = 0, copiedPlugins = 0, companions = 0, errors = 0;
                string[] companionExts = { ".ini", ".toml", ".json", ".cfg", ".txt" };

                foreach (var item in chosen)
                {
                    try
                    {
                        string subFolder = item.IsPlugin ? "plugins" : "mods";
                        string srcSub = Path.Combine(srcEntry.Dir, subFolder);
                        string dstSub = Path.Combine(dstEntry.Dir, subFolder);
                        Directory.CreateDirectory(dstSub);

                        string dstFile = Path.Combine(dstSub, item.FileName);
                        if (overwrite || !File.Exists(dstFile))
                        {
                            File.Copy(item.FilePath, dstFile, overwrite);
                            if (doMove) File.Delete(item.FilePath);
                        }
                        if (item.IsPlugin) copiedPlugins++; else copiedMods++;

                        string stem = item.FileName;
                        if (stem.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) stem = stem.Substring(0, stem.Length - 9);
                        stem = Path.GetFileNameWithoutExtension(stem);
                        if (!string.IsNullOrEmpty(stem))
                        {
                            foreach (string ext in companionExts)
                            {
                                string cSrc = Path.Combine(srcSub, stem + ext);
                                if (File.Exists(cSrc))
                                {
                                    string cDst = Path.Combine(dstSub, stem + ext);
                                    if (overwrite || !File.Exists(cDst))
                                    {
                                        File.Copy(cSrc, cDst, overwrite);
                                        if (doMove) try { File.Delete(cSrc); } catch { }
                                        companions++;
                                    }
                                }
                            }
                            string dirSrc = Path.Combine(srcSub, stem);
                            if (Directory.Exists(dirSrc))
                            {
                                string dirDst = Path.Combine(dstSub, stem);
                                CopyDirTransfer(dirSrc, dirDst, overwrite);
                                if (doMove) try { Directory.Delete(dirSrc, true); } catch { }
                                companions++;
                            }
                        }
                    }
                    catch { errors++; }
                }

                RefreshInstalledMods();
                RefreshViceTwiceStatus();
                if (doMove) populateItems();

                status.Foreground = errors == 0 ? AccentGreen : AccentWarn;
                status.Text = string.Format(
                    GT("✓ Готово! Перенесено: модов (.dll) — {0}, плагинов (.asi) — {1}, конфигов/папок — {2}{3}.",
                       "✓ Done! Transferred: mods (.dll) — {0}, plugins (.asi) — {1}, configs/folders — {2}{3}.",
                       "✓ Готово! Перенесено: модів (.dll) — {0}, плагінів (.asi) — {1}, конфігів/папок — {2}{3}."),
                    copiedMods, copiedPlugins, companions, errors > 0 ? (" (ошибок: " + errors + ")") : "");
            };

            dlgWin.ShowDialog();
        }
    }
}
