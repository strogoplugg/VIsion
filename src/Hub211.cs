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

    internal class ModItem { public string name, sha256; public long size; }
    internal class HostInfo
    {
        public int players = -1, capacity; public string title; public long uptime;
        public override string ToString() { return title + "  ·  " + (players < 0 ? "—" : players.ToString()) + " / " + capacity + "  ·  " + TimeSpan.FromSeconds(Math.Max(0, Math.Min(315360000, uptime))).ToString(@"d\.hh\:mm\:ss"); }
    }
    internal class ChatLine { public string id, from, to, message; }
    internal static class Pack211
    {
        internal static bool Valid(string n)
        {
            return n != null && n.Length < 200 && Regex.IsMatch(n, @"\A[\p{L}\d_][\p{L}\d_ .()+-]*\.(?:dll|asi)\z", RegexOptions.IgnoreCase) && !n.Contains("..") && !Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)\.", RegexOptions.IgnoreCase);
        }
        internal static string Hash(string path)
        {
            using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(path)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        }
        internal static IEnumerable<string> Files(string dir)
        {
            if (!Directory.Exists(dir) || (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return new string[0];
            return Directory.GetFiles(dir).Where(f => Valid(Path.GetFileName(f)) && (File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0);
        }
        internal static List<ModItem> Scan(string dir) { return Files(dir).Select(f => new ModItem { name = Path.GetFileName(f), size = new FileInfo(f).Length, sha256 = Hash(f) }).ToList(); }
        internal static string Hub(string ip)
        {
            IPAddress a; if (!IPAddress.TryParse(ip, out a) || a.AddressFamily != AddressFamily.InterNetwork || a.ToString() != ip || !ip.StartsWith("26.")) throw new InvalidDataException(ip);
            return "http://" + ip + ":7778";
        }
        internal static HttpWebRequest Request(string url, int timeout = 12000)
        {
            var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "ReVIved/" + SocialService.AppVersion; r.Timeout = r.ReadWriteTimeout = timeout;
            if (url.StartsWith("http://")) { r.AllowAutoRedirect = false; r.Proxy = null; }
            return r;
        }
        internal static string Fetch(string url, string post = null)
        {
            var r = Request(url); if (post != null) { var b = Encoding.UTF8.GetBytes(post); r.Method = "POST"; r.ContentType = "text/plain; charset=utf-8"; r.ContentLength = b.Length; using (var stream = r.GetRequestStream()) stream.Write(b, 0, b.Length); }
            using (var response = (HttpWebResponse)r.GetResponse()) using (var reader = new StreamReader(response.GetResponseStream()))
            {
                if (response.StatusCode != HttpStatusCode.OK) throw new WebException();
                char[] buf = new char[4096]; int n; var sb = new StringBuilder();
                while ((n = reader.Read(buf, 0, buf.Length)) > 0) { if (sb.Length + n > 2000000) throw new InvalidDataException(); sb.Append(buf, 0, n); }
                return sb.ToString();
            }
        }
        // Public downloads must remain on HTTPS through the entire redirect chain.
        // Local peer transfers use their separate LAN protocol.
        internal static void DownloadHttps(string url,string path,long limit,Action<long> progress)
        {
            var uri=new Uri(url,UriKind.Absolute);
            for(int hop=0;hop<=8;hop++)
            {
                if(uri.Scheme!=Uri.UriSchemeHttps || uri.UserInfo.Length>0)
                    throw new InvalidDataException("Для загрузки требуется HTTPS.");
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect=false;
                req.Timeout=req.ReadWriteTimeout=30000;
                req.UserAgent="VIsion";
                using(var response=(HttpWebResponse)req.GetResponse())
                {
                    int code=(int)response.StatusCode;
                    if(code==301 || code==302 || code==303 || code==307 || code==308)
                    {
                        string target=response.Headers["Location"];
                        if(string.IsNullOrWhiteSpace(target))throw new InvalidDataException();
                        uri=new Uri(uri,target);
                        continue;
                    }
                    if(code!=200 || response.ContentLength>limit)throw new InvalidDataException();
                    using(var stream=response.GetResponseStream())
                    using(var file=new FileStream(path,FileMode.CreateNew))
                    {
                        byte[] buffer=new byte[65536];int n;long last=0;
                        while((n=stream.Read(buffer,0,buffer.Length))>0)
                        {
                            if(file.Length+n>limit)throw new InvalidDataException();
                            file.Write(buffer,0,n);
                            if(progress!=null && file.Length-last>=524288){last=file.Length;progress(last);}
                        }
                        if(response.ContentLength>=0 && file.Length!=response.ContentLength)
                            throw new EndOfStreamException();
                    }
                    return;
                }
            }
            throw new InvalidDataException("Слишком много перенаправлений.");
        }

        internal static void Download(string url, string path, long limit, Action<long> progress)
        {
            using (var response = (HttpWebResponse)Request(url, 30000).GetResponse()) using (var stream = response.GetResponseStream()) using (var file = new FileStream(path, FileMode.CreateNew))
            {
                if (response.StatusCode != HttpStatusCode.OK) throw new WebException();
                byte[] b = new byte[65536]; int n; long last = 0;
                while ((n = stream.Read(b, 0, b.Length)) > 0) { if (file.Length + n > limit) throw new InvalidDataException(); file.Write(b, 0, n); if (progress != null && file.Length - last >= 524288) { last = file.Length; progress(last); } }
            }
        }
    }
    public partial class SocialService
    {
        internal Func<HostInfo> CurrentHost;
        internal Func<string> ShareDir;
        internal Func<ChatLine, string, bool> Incoming;
        internal string LastBadge(string ip) { lock (_lock) { var peer = _peers.Values.FirstOrDefault(x => x.Ip == ip && NowUnix() - x.LastSeenUnix <= 25); return peer == null ? "" : peer.ServerBadge ?? ""; } }
        internal string HostBeacon() { try { var info = CurrentHost(); return info == null ? "" : info.ToString(); } catch { return ""; } }
        bool Routes211(TcpClient client, string path, string body)
        {
            if (!path.StartsWith("/api/host/") && path != "/api/chat/send") return false;
            var stream = client.GetStream(); string ip = ((IPEndPoint)client.Client.RemoteEndPoint).Address.MapToIPv4().ToString();
            var js = new JavaScriptSerializer(); string answer = null;
            if (ip.StartsWith("26.") || ip == "127.0.0.1")
            {
                var status = CurrentHost();
                if (path == "/api/chat/send" && body.Length < 4096 && Incoming(js.Deserialize<ChatLine>(body), ip)) answer = "true";
                if (status != null)
                {
                    if (path == "/api/host/status") answer = js.Serialize(status);
                    if (path == "/api/host/mods") answer = js.Serialize(Pack211.Scan(ShareDir()));
                    if (path.StartsWith("/api/host/modfile?name="))
                    {
                        string name = Uri.UnescapeDataString(path.Substring(path.IndexOf('=') + 1));
                        if (Pack211.Valid(name))
                        {
                            string file = Pack211.Files(ShareDir()).FirstOrDefault(f => Path.GetFileName(f) == name);
                            if (file != null) using (var f = File.OpenRead(file))
                            {
                                byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + f.Length + "\r\nConnection: close\r\n\r\n");
                                stream.Write(header, 0, header.Length); f.CopyTo(stream); return true;
                            }
                        }
                    }
                }
            }
            byte[] data = Encoding.UTF8.GetBytes(answer ?? "null");
            byte[] hdr = Encoding.ASCII.GetBytes("HTTP/1.1 " + (answer == null ? "404 Not Found" : "200 OK") + "\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + data.Length + "\r\nConnection: close\r\n\r\n");
            stream.Write(hdr, 0, hdr.Length); stream.Write(data, 0, data.Length); return true;
        }
    }
    public partial class MainWindow
    {
        HostInfo LocalStatus()
        {
            var proc = _serverProc; if (!Running(proc)) return null;
            var info = new HostInfo { capacity = _cfg.HostMaxPlayers, title = _cfg.HostName, uptime = (long)(DateTime.Now - proc.StartTime).TotalSeconds };
            try
            {
                var path = Path.Combine(_rootDir, @"server\revived-server-players.json");
                if (!File.Exists(path) || File.GetLastWriteTime(path) < proc.StartTime.AddSeconds(-2)) return info;
                object raw = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)); var obj = raw as Obj;
                if (obj != null) foreach (var k in new[] { "players", "online", "player_count", "count" }) if (obj.ContainsKey(k)) { raw = obj[k]; break; }
                info.players = raw is System.Collections.ICollection ? ((System.Collections.ICollection)raw).Count : Convert.ToInt32(raw);
            }
            catch { }
            return info;
        }
        bool preparing;
        class Diff
        {
            public List<ModItem> wanted = new List<ModItem>(); public string summary = "";
        }
        Diff ComparePack(string ip, string dir)
        {
            string url = Pack211.Hub(ip); var remote = new JavaScriptSerializer().Deserialize<List<ModItem>>(Pack211.Fetch(url + "/api/host/mods"));
            var local = Pack211.Scan(dir); var diff = new Diff(); long total = 0;
            if (remote == null || remote.Count > 256) throw new InvalidDataException();
            foreach (var m in remote)
            {
                if (m == null || !Pack211.Valid(m.name) || m.size <= 0 || m.size > 268435456 || (total += m.size) > 1073741824 || !Regex.IsMatch(m.sha256 ?? "", "^[a-fA-F0-9]{64}$")) throw new InvalidDataException();
                var hit = local.FirstOrDefault(l => String.Equals(l.name, m.name, StringComparison.OrdinalIgnoreCase));
                if (hit == null || hit.sha256 != m.sha256.ToUpperInvariant()) { diff.wanted.Add(m); diff.summary += (hit == null ? "+ " : "≠ ") + m.name + "\n"; }
                if (hit != null) local.Remove(hit);
            }
            foreach (var extra in local) diff.summary += "− " + extra.name + "\n"; return diff;
        }
        void CheckPack(string ip, Action next)
        {
            string dir = GetActiveModsDir(); Diff diff = null;
            Work(() => { try { diff = ComparePack(ip, dir); } catch { } }, () =>
            {
                if (diff != null && diff.summary == "") { next(); return; }
                var sp = new StackPanel(); sp.Children.Add(Note(diff == null ? L.T("feature211_57") : L.T("feature211_58") + "\n" + diff.summary));
                int choice = 0; Window w = null;
                if (diff != null && diff.wanted.Count > 0) sp.Children.Add(Btn(L.T("feature211_59"), () => { choice = 1; w.Close(); }, 370));
                sp.Children.Add(Btn(L.T("feature211_60"), () => { choice = 2; w.Close(); }, 240));
                w = Dialog211(sp, ip); w.ShowDialog();
                if (dir != GetActiveModsDir() || choice == 0) { preparing = false; return; }
                if (choice == 2) { next(); return; }
                Work(() =>
                {
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new IOException(dir);
                    foreach (var m in diff.wanted)
                    {
                        string path = Path.Combine(dir, m.name), tmp = path + "." + Guid.NewGuid() + ".part";
                        Pack211.Download(Pack211.Hub(ip) + "/api/host/modfile?name=" + Uri.EscapeDataString(m.name), tmp, m.size, null);
                        if (new FileInfo(tmp).Length != m.size || Pack211.Hash(tmp) != m.sha256.ToUpperInvariant()) throw new InvalidDataException(m.name);
                        if (File.Exists(path)) File.Replace(tmp, path, path + "." + Guid.NewGuid() + ".bak"); else File.Move(tmp, path);
                    }
                }, next, () => preparing = false);
            }, () => preparing = false);
        }
        void PrepareLaunch(string ip, Action launch)
        {
            if (preparing) return; if (refreshGraphics != null) refreshGraphics(); preparing = true;
            string dir = SaveDir(), fork = ForkRoot();
            Action backup = () => Work(() => Backup(dir), () => { preparing = false; if (dir == SaveDir() && fork == ForkRoot()) launch(); }, () => preparing = false);
            if (ip != null && ip.StartsWith("26.") && ip != _radminIp && IsAllowedRadminOrLanIp(ip)) CheckPack(ip, backup); else backup();
        }
        readonly Dictionary<string, HostInfo> liveHosts = new Dictionary<string, HostInfo>();
        readonly HashSet<string> probing = new HashSet<string>();
        TextBlock Badge(string address, bool mods)
        {
            var label = Note(""); label.Foreground = AccentGreen; string ip = (address ?? "").Split(':')[0];
            if (!ip.StartsWith("26.") || !IsAllowedRadminOrLanIp(ip)) return label;
            Action poll = () =>
            {
                HostInfo cached; if (liveHosts.TryGetValue(ip, out cached)) label.Text = cached.ToString();
                if (!probing.Add(ip)) return;
                string dir = GetActiveModsDir(), suffix = ""; HostInfo info = null;
                Work(() =>
                {
                    try
                    {
                        info = new JavaScriptSerializer().Deserialize<HostInfo>(Pack211.Fetch(Pack211.Hub(ip) + "/api/host/status"));
                        if (mods) { var diff = ComparePack(ip, dir); suffix = diff.summary == "" ? "  ✓" : "  · " + L.T("feature211_61") + "\n" + diff.summary.Trim(); }
                    }
                    catch { }
                }, () => { probing.Remove(ip); if (info == null) { liveHosts.Remove(ip); label.Text = _social.LastBadge(ip); } else { liveHosts[ip] = info; label.Text = info + suffix; } });
            };
            var tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(12) }; tick.Tick += (s, e) => poll(); label.Loaded += (s, e) => { poll(); tick.Start(); }; label.Unloaded += (s, e) => tick.Stop(); return label;
        }
        ComboBox channel; TextBox chatText; ListBox chatLog;
        readonly List<ChatLine> lines = new List<ChatLine>();
        string roomKey = ""; bool polling;
        string Channel() { return channel.SelectedIndex <= 0 ? "*" : Convert.ToString(channel.SelectedItem); }
        void ShowChat()
        {
            if (chatLog == null) return; chatLog.Items.Clear(); if (_me == null || !_me.Ok) return;
            string dest = Channel(), user = _me.Username;
            foreach (var line in lines.Where(x => dest == "*" ? x.to == "*" : (x.to == dest && x.from == user) || (x.to == user && x.from == dest)).Reverse().Take(80).Reverse()) chatLog.Items.Add(line.from + "   " + line.message);
            if (chatLog.Items.Count > 0) chatLog.ScrollIntoView(chatLog.Items[chatLog.Items.Count - 1]);
        }
        void Channels()
        {
            if (channel == null) return;
            string prev = Channel(); channel.Items.Clear(); channel.Items.Add(L.T("feature211_62"));
            if (_me != null && _me.Ok && _me.Friends != null) foreach (var f in _me.Friends) channel.Items.Add(f.Username);
            channel.SelectedIndex = Math.Max(0, channel.Items.IndexOf(prev)); ShowChat();
        }
        bool ReceiveChat(ChatLine m, string ip)
        {
            var me = _me; if (me == null || !me.Ok || m == null || String.IsNullOrWhiteSpace(m.message) || m.message.Length > 600 || m.id == null || m.id.Length != 32 || !(m.to == me.Username || m.to == "*")) return false;
            if (!me.Friends.Any(f => f.Username == m.from && (ip == null || f.PeerIp == ip))) return false;
            Ui(() => AddLine(m)); return true;
        }
        void AddLine(ChatLine m)
        {
            if (lines.Any(l => l.id == m.id)) return; lines.Add(m); if (lines.Count > 500) lines.RemoveAt(0); ShowChat();
        }
        string Topic(string key, string a, string b)
        {
            string name = b == "*" ? "room" : String.Join("/", new[] { a, b }.OrderBy(x => x, StringComparer.Ordinal));
            using (var h = System.Security.Cryptography.SHA256.Create()) return "https://ntfy.sh/rev-" + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key + "/" + name))).Replace("-", "");
        }
        void CloudPoll()
        {
            if (_currentPageIndex != 4 || polling || roomKey.Length < 12 || _me == null || !_me.Ok) return;
            polling = true; string topic = Topic(roomKey, _me.Username, Channel());
            Work(() =>
            {
                try
                {
                    var js = new JavaScriptSerializer();
                    foreach (string raw in Pack211.Fetch(topic + "/json?poll=1&since=30m").Split('\n')) if (raw.Trim() != "")
                    {
                        var evt = js.Deserialize<Obj>(raw); if (evt.ContainsKey("message")) ReceiveChat(js.Deserialize<ChatLine>(evt["message"].ToString()), null);
                    }
                }
                catch { }
            }, () => polling = false);
        }
        UIElement ChatPanel()
        {
            var sp = new StackPanel(); channel = Choice(new[] { L.T("feature211_62") }, 0);
            channel.SelectionChanged += (s, e) => ShowChat(); chatText = MakeTextBox("", 360); chatText.MaxLength = 600;
            chatLog = new ListBox { Height = 118 }; var secret = MakePasswordBox(192); secret.Password = roomKey;
            secret.PasswordChanged += (s, e) => roomKey = secret.Password;
            sp.Children.Add(Row(channel, Btn(L.T("feature211_63"), () =>
            {
                if (_me == null || !_me.Ok) return; var f = _me.Friends.FirstOrDefault(x => x.Username == Channel()); if (f == null) InviteAllOnlineFriends(); else SendGameInvite(f.Username, f.PeerIp);
            })));
            sp.Children.Add(chatLog);
            Action send = () =>
            {
                if (_me == null || !_me.Ok || String.IsNullOrWhiteSpace(chatText.Text)) return;
                var m = new ChatLine { id = Guid.NewGuid().ToString("N"), from = _me.Username, to = Channel(), message = chatText.Text.Trim() };
                var peers = _me.Friends.Where(f => m.to == "*" || f.Username == m.to).Select(f => f.PeerIp).ToArray();
                string key = roomKey; chatText.Clear(); AddLine(m);
                Work(() =>
                {
                    string json = new JavaScriptSerializer().Serialize(m); bool ok = false;
                    foreach (var ip in peers) try { if (Pack211.Fetch(Pack211.Hub(ip) + "/api/chat/send", json) == "true") ok = true; } catch { }
                    if (key.Length >= 12) { Pack211.Fetch(Topic(key, m.from, m.to), json); ok = true; }
                    if (!ok) throw new IOException(L.T("feature211_64"));
                }, null);
            };
            chatText.KeyDown += (s, e) => { if (e.Key == Key.Enter) send(); };
            sp.Children.Add(Row(chatText, Btn(L.T("feature211_65"), send)));
            sp.Children.Add(Note(L.T("feature211_66")));
            sp.Children.Add(secret); return MakeCard(L.T("feature211_67"), sp, "friends");
        }
    }
}
