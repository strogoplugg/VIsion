using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("VISION Launcher")]
[assembly: AssemblyProduct("VISION Launcher")]
[assembly: AssemblyVersion("3.3.0.0")]
[assembly: AssemblyFileVersion("3.3.0.0")]
[assembly: AssemblyInformationalVersion("3.3.0")]

namespace ReVIvedRadmin
{
    public class UserAccount
    {
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string PasswordHash { get; set; }
        public string Salt { get; set; }
        public string RecoveryCode { get; set; }
        public string CreatedUtc { get; set; }
        public string Status { get; set; }
        public string HostAddress { get; set; }
        public string HostServerName { get; set; }
        public long LastSeenUnix { get; set; }
        public List<string> Friends { get; set; }
        public List<string> IncomingRequests { get; set; }
        public List<string> OutgoingRequests { get; set; }
        public Dictionary<string, string> PeerIps { get; set; } // lower(username) -> Radmin IP
        public Dictionary<string, string> PeerDisplayNames { get; set; }
        public string AvatarBase64 { get; set; }
        public string AvatarHash { get; set; }
        public string ProfileTheme { get; set; }
        public string ProfileBio { get; set; }
        public string ProfileBanner { get; set; }
        public Dictionary<string, string> PeerAvatars { get; set; }
        public Dictionary<string, string> PeerThemes { get; set; }
        public Dictionary<string, string> PeerBios { get; set; }
        public Dictionary<string, string> PeerBanners { get; set; }
        public Dictionary<string, long> PeerEventTs { get; set; }
        public List<string> ProcessedCloudIds { get; set; }

        public UserAccount()
        {
            Friends = new List<string>();
            IncomingRequests = new List<string>();
            OutgoingRequests = new List<string>();
            PeerIps = new Dictionary<string, string>();
            PeerDisplayNames = new Dictionary<string, string>();
            PeerAvatars = new Dictionary<string, string>();
            PeerThemes = new Dictionary<string, string>();
            PeerBios = new Dictionary<string, string>();
            PeerBanners = new Dictionary<string, string>();
            PeerEventTs = new Dictionary<string, long>();
            ProcessedCloudIds = new List<string>();
            Status = "offline";
            HostAddress = "";
            HostServerName = "";
            AvatarBase64 = "";
            AvatarHash = "";
            ProfileTheme = "vice_sunset";
            ProfileBio = "";
            ProfileBanner = "";
        }
    }

    public class FriendInfo
    {
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string Status { get; set; }
        public string HostAddress { get; set; }
        public string HostServerName { get; set; }
        public string PeerIp { get; set; }
        public int PingMs { get; set; }
        public string AvatarBase64 { get; set; }
        public string ProfileTheme { get; set; }
        public string ProfileBio { get; set; }
        public string ProfileBanner { get; set; }
        public FriendInfo() { PingMs = -1; AvatarBase64 = ""; ProfileTheme = "vice_sunset"; ProfileBio = ""; ProfileBanner = ""; }
    }

    public class DiscoveredPeer
    {
        public string ServerBadge {get;set;}
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string Ip { get; set; }
        public int HubPort { get; set; }
        public string Status { get; set; }
        public string HostAddress { get; set; }
        public string HostServerName { get; set; }
        public string AppVersion { get; set; }
        public int PingMs { get; set; }
        public long LastSeenUnix { get; set; }
        public string AvatarBase64 { get; set; }
        public string AvatarHash { get; set; }
        public string ProfileTheme { get; set; }
        public string ProfileBio { get; set; }
        public string ProfileBanner { get; set; }
        public DiscoveredPeer() { PingMs = -1; AvatarBase64 = ""; AvatarHash = ""; ProfileTheme = "vice_sunset"; ProfileBio = ""; ProfileBanner = ""; }
    }

    public class SocialDb
    {
        public List<UserAccount> Users { get; set; }
        public SocialDb() { Users = new List<UserAccount>(); }
    }

    public class GameInvite
    {
        public string FromUsername { get; set; }
        public string FromDisplayName { get; set; }
        public string HostAddress { get; set; }
        public string ServerName { get; set; }
        public string Password { get; set; }
        public long SentUnix { get; set; }
    }

    public class SocialStateResponse
    {
        public bool Ok { get; set; }
        public string Error { get; set; }
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string RecoveryCode { get; set; }
        public string AvatarBase64 { get; set; }
        public string AvatarHash { get; set; }
        public string ProfileTheme { get; set; }
        public string ProfileBio { get; set; }
        public string ProfileBanner { get; set; }
        public List<FriendInfo> Friends { get; set; }
        public List<string> IncomingRequests { get; set; }
        public List<string> OutgoingRequests { get; set; }
        public List<DiscoveredPeer> RadminPeers { get; set; }
        public List<GameInvite> PendingInvites { get; set; }
        public SocialStateResponse()
        {
            Friends = new List<FriendInfo>();
            IncomingRequests = new List<string>();
            OutgoingRequests = new List<string>();
            RadminPeers = new List<DiscoveredPeer>();
            PendingInvites = new List<GameInvite>();
        }
    }

    /// <summary>
    /// Local + Peer-to-Peer Radmin LAN Account & Friends service:
    /// - TCP 7778: zero-admin HTTP/JSON API (local hub + P2P friend requests between PCs)
    /// - UDP 7779: automatic Radmin LAN peer discovery (finds friends by username with zero Hub IP config!)
    /// </summary>
    public partial class SocialService
    {
        public const string AppVersion = "3.3.0";
        public bool IsPublicProfileEnabled { get; set; }
        public bool AllowExternalImageUpload { get; set; }
        public Action<string> OnPublicProfileUpdated;
        public Action OnSocialStateChanged;
        public const int DefaultHubPort = 7778;
        public const int DiscoveryUdpPort = 7779;
        private const string CloudProfileAppKey = "w42ajkj8";

        private readonly Dictionary<string, int> _peerPings = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _peerPingMisses = new Dictionary<string, int>();
        private readonly Dictionary<string, GameInvite> _invites = new Dictionary<string, GameInvite>();
        private readonly Dictionary<string, string> _peerAvatars = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _peerBanners = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _peerAvatarHashes = new Dictionary<string, string>();
        private readonly HashSet<string> _avatarFetching = new HashSet<string>();
        private readonly Dictionary<string, long> _cloudFetchLastUnix = new Dictionary<string, long>();
        private readonly HashSet<string> _cloudFetching = new HashSet<string>();
        private bool _cloudInboxFetching = false;
        private long _cloudInboxLastUnix = 0;
        private readonly Dictionary<string, long> _cloudOutRetryLastUnix = new Dictionary<string, long>();

        private static string ComputeShortHash(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            using (var sha = SHA256.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                return BitConverter.ToString(b, 0, 4).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string UploadImageToPublicCdn(string base64Image)
        {
            if (string.IsNullOrWhiteSpace(base64Image)) return "";
            string s = base64Image.Trim();
            if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return s;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                string form = "key=6d207e02198a847aa98d0a2a901485a5&action=upload&format=json&source=" + Uri.EscapeDataString(s);
                byte[] body = Encoding.UTF8.GetBytes(form);
                var req = (HttpWebRequest)WebRequest.Create("https://freeimage.host/api/1/upload");
                req.Method = "POST";
                req.ContentType = "application/x-www-form-urlencoded";
                req.ContentLength = body.Length;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.UserAgent = "ReVIved-Radmin-Launcher/" + AppVersion;
                using (var st = req.GetRequestStream()) st.Write(body, 0, body.Length);
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var js = new JavaScriptSerializer();
                    var d = js.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    if (d != null && d.ContainsKey("image") && d["image"] is Dictionary<string, object>)
                    {
                        var img = (Dictionary<string, object>)d["image"];
                        if (img.ContainsKey("url") && img["url"] != null)
                        {
                            string u = img["url"].ToString().Trim();
                            if (u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return u;
                        }
                    }
                }
            }
            catch { }
            return s;
        }

        public SocialStateResponse UpdateProfileLocal(string username, string password, string displayName, string profileTheme, string profileBio, string avatarBase64, bool updateAvatar, string profileBanner = null, bool updateBanner = false)
        {
            string resolvedAv = avatarBase64 ?? "";
            bool canUploadCdn = IsPublicProfileEnabled && AllowExternalImageUpload;
            if (canUploadCdn && updateAvatar && !string.IsNullOrWhiteSpace(resolvedAv) && !resolvedAv.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                resolvedAv = UploadImageToPublicCdn(resolvedAv);

            string resolvedBn = profileBanner ?? "";
            if (canUploadCdn && updateBanner && !string.IsNullOrWhiteSpace(resolvedBn) && !resolvedBn.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                resolvedBn = UploadImageToPublicCdn(resolvedBn);

            lock (_lock)
            {
                var acc = FindUser(username);
                if (acc == null || HashPassword(password, acc.Salt) != acc.PasswordHash)
                    return new SocialStateResponse { Ok = false, Error = "Неверный логин или пароль." };

                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    string dn = displayName.Trim();
                    if (dn.Length > 28) dn = dn.Substring(0, 28);
                    acc.DisplayName = dn;
                }
                if (!string.IsNullOrWhiteSpace(profileTheme))
                    acc.ProfileTheme = profileTheme.Trim();
                if (profileBio != null)
                {
                    string bio = profileBio.Trim();
                    if (bio.Length > 64) bio = bio.Substring(0, 64);
                    acc.ProfileBio = bio;
                }
                if (updateAvatar)
                {
                    if (resolvedAv.Length > 250000) return new SocialStateResponse { Ok = false, Error = "Аватарка слишком большая." };
                    acc.AvatarBase64 = resolvedAv;
                    acc.AvatarHash = ComputeShortHash(resolvedAv);
                }
                if (updateBanner)
                {
                    if (resolvedBn.Length > 350000) return new SocialStateResponse { Ok = false, Error = "Шапка профиля слишком большая." };
                    acc.ProfileBanner = resolvedBn;
                }
                Save();
                string pubUser = acc.Username;
                string pubDisp = acc.DisplayName;
                string pubTheme = acc.ProfileTheme;
                string pubBio = acc.ProfileBio;
                string pubAv = acc.AvatarBase64 ?? "";
                string pubBn = acc.ProfileBanner ?? "";
                if (IsPublicProfileEnabled)
                    PublishPublicProfileAsync(pubUser, pubDisp, pubTheme, pubBio, pubAv, pubBn);
                return BuildStateLocked(acc);
            }
        }

        public static string ToBase64Url(string text)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? ""))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        public static string FromBase64Url(string b64)
        {
            if (string.IsNullOrWhiteSpace(b64)) return "";
            string s = b64.Trim().Trim('"').Replace('-', '+').Replace('_', '/');
            while (s.Length % 4 != 0) s += '=';
            return Encoding.UTF8.GetString(Convert.FromBase64String(s));
        }

        /// <summary>
        /// Publishes public profile cosmetics (display name, theme, bio, public avatar URL)
        /// over HTTPS via ntfy.sh so everyone sees profile changes even without Radmin VPN.
        /// Never uploads passwords or private data.
        /// </summary>
        public void PublishPublicProfileAsync(string username, string displayName, string theme, string bio, string avatarValue, string bannerValue = "")
        {
            string uKey = CleanUsername(username);
            if (string.IsNullOrEmpty(uKey)) return;
            string avUrl = (avatarValue != null && (avatarValue.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                                    avatarValue.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                ? avatarValue.Trim()
                : "";
            string bnUrl = (bannerValue != null && (bannerValue.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                                    bannerValue.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                ? bannerValue.Trim()
                : "";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    var js = new JavaScriptSerializer();
                    var payload = new Dictionary<string, object>
                    {
                        { "d", displayName ?? uKey },
                        { "t", string.IsNullOrWhiteSpace(theme) ? "vice_sunset" : theme.Trim() },
                        { "b", bio ?? "" },
                        { "a", avUrl },
                        { "bn", bnUrl },
                        { "u", DateTime.UtcNow.Ticks }
                    };
                    byte[] body = Encoding.UTF8.GetBytes(js.Serialize(payload));
                    string topic = "revived_radmin_prof_v1_" + Uri.EscapeDataString(uKey);
                    var req = (HttpWebRequest)WebRequest.Create("https://ntfy.sh/" + topic);
                    req.Method = "POST";
                    req.ContentType = "text/plain; charset=utf-8";
                    req.ContentLength = body.Length;
                    req.Timeout = 6000;
                    req.ReadWriteTimeout = 6000;
                    req.UserAgent = "ReVIved-Radmin-Launcher/" + AppVersion;
                    using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
                    using (var r = (HttpWebResponse)req.GetResponse()) { }
                }
                catch { }
            });
        }

        /// <summary>
        /// Fetches latest public profile design (theme, bio, nickname, public avatar URL)
        /// for a friend over HTTPS via ntfy.sh, working even when Radmin VPN is disconnected.
        /// </summary>
        public void FetchPublicProfileAsync(string username)
        {
            string uKey = CleanUsername(username);
            if (string.IsNullOrEmpty(uKey)) return;
            long now = NowUnix();
            lock (_lock)
            {
                if (_cloudFetching.Contains(uKey)) return;
                if (_cloudFetchLastUnix.ContainsKey(uKey) && (now - _cloudFetchLastUnix[uKey]) < 5) return;
                _cloudFetching.Add(uKey);
                _cloudFetchLastUnix[uKey] = now;
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    string topic = "revived_radmin_prof_v1_" + Uri.EscapeDataString(uKey);
                    var req = (HttpWebRequest)WebRequest.Create("https://ntfy.sh/" + topic + "/json?poll=1&since=12h");
                    req.Method = "GET";
                    req.Timeout = 5000;
                    req.ReadWriteTimeout = 5000;
                    req.UserAgent = "ReVIved-Radmin-Launcher/" + AppVersion;
                    using (var r = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                    {
                        string raw = sr.ReadToEnd() ?? "";
                        if (string.IsNullOrWhiteSpace(raw)) return;

                        var js = new JavaScriptSerializer();
                        Dictionary<string, object> bestProfile = null;
                        long bestTs = -1;
                        foreach (string line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            try
                            {
                                var env = js.Deserialize<Dictionary<string, object>>(line);
                                if (env == null || !env.ContainsKey("message") || env["message"] == null) continue;
                                var prof = js.Deserialize<Dictionary<string, object>>(env["message"].ToString());
                                if (prof == null) continue;
                                long ts = 0;
                                if (prof.ContainsKey("u") && prof["u"] != null) long.TryParse(prof["u"].ToString(), out ts);
                                if (ts >= bestTs) { bestTs = ts; bestProfile = prof; }
                            }
                            catch { }
                        }
                        if (bestProfile == null) return;

                        Func<string, string> gs = k => bestProfile.ContainsKey(k) && bestProfile[k] != null ? bestProfile[k].ToString() : "";
                        string disp = gs("d").Trim();
                        string theme = gs("t").Trim();
                        string bio = gs("b").Trim();
                        string av = gs("a").Trim();
                        string bn = gs("bn").Trim();

                        lock (_lock)
                        {
                            bool changed = false;
                            if (!string.IsNullOrEmpty(av) && (av.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || av.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                                _peerAvatars[uKey] = av;
                            if (!string.IsNullOrEmpty(bn) && (bn.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || bn.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                                _peerBanners[uKey] = bn;

                            if (_peers.ContainsKey(uKey))
                            {
                                var p = _peers[uKey];
                                if (!string.IsNullOrEmpty(disp)) p.DisplayName = disp;
                                if (!string.IsNullOrEmpty(theme)) p.ProfileTheme = theme;
                                p.ProfileBio = bio;
                                if (!string.IsNullOrEmpty(av)) p.AvatarBase64 = av;
                                if (!string.IsNullOrEmpty(bn)) p.ProfileBanner = bn;
                            }

                            foreach (var u in _db.Users)
                            {
                                if (!u.Friends.Any(f => CleanUsername(f) == uKey)) continue;
                                if (u.PeerDisplayNames == null) u.PeerDisplayNames = new Dictionary<string, string>();
                                if (u.PeerThemes == null) u.PeerThemes = new Dictionary<string, string>();
                                if (u.PeerBios == null) u.PeerBios = new Dictionary<string, string>();
                                if (u.PeerAvatars == null) u.PeerAvatars = new Dictionary<string, string>();
                                if (u.PeerBanners == null) u.PeerBanners = new Dictionary<string, string>();

                                if (!string.IsNullOrEmpty(disp) && (!u.PeerDisplayNames.ContainsKey(uKey) || u.PeerDisplayNames[uKey] != disp))
                                { u.PeerDisplayNames[uKey] = disp; changed = true; }
                                if (!string.IsNullOrEmpty(theme) && (!u.PeerThemes.ContainsKey(uKey) || u.PeerThemes[uKey] != theme))
                                { u.PeerThemes[uKey] = theme; changed = true; }
                                if (!u.PeerBios.ContainsKey(uKey) || u.PeerBios[uKey] != bio)
                                { u.PeerBios[uKey] = bio; changed = true; }
                                if (!string.IsNullOrEmpty(av) && (!u.PeerAvatars.ContainsKey(uKey) || u.PeerAvatars[uKey] != av))
                                { u.PeerAvatars[uKey] = av; changed = true; }
                                if (!string.IsNullOrEmpty(bn) && (!u.PeerBanners.ContainsKey(uKey) || u.PeerBanners[uKey] != bn))
                                { u.PeerBanners[uKey] = bn; changed = true; }
                            }
                            if (changed) Save();
                        }
                        var cb = OnPublicProfileUpdated;
                        if (cb != null) { try { cb(uKey); } catch { } }
                    }
                }
                catch { }
                finally
                {
                    lock (_lock) { _cloudFetching.Remove(uKey); }
                }
            });
        }

        /// <summary>
        /// Sends a friend request / accept / remove event over HTTPS via ntfy.sh
        /// so users can add and accept friends without Radmin VPN or Tailscale.
        /// Returns true if delivered to the cloud relay.
        /// </summary>
        public bool PublishCloudFriendEvent(string targetUsername, string op, string fromUsername, string fromDisplay, string fromIp)
        {
            string tKey = CleanUsername(targetUsername);
            string fKey = CleanUsername(fromUsername);
            if (string.IsNullOrEmpty(tKey) || string.IsNullOrEmpty(fKey) || tKey == fKey) return false;
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    ServicePointManager.Expect100Continue = false;
                    var js = new JavaScriptSerializer();
                    var payload = new Dictionary<string, object>
                    {
                        { "op", op ?? "req" },
                        { "from", fromUsername ?? fKey },
                        { "disp", string.IsNullOrWhiteSpace(fromDisplay) ? (fromUsername ?? fKey) : fromDisplay.Trim() },
                        { "ip", fromIp ?? "" },
                        { "u", DateTime.UtcNow.Ticks }
                    };
                    byte[] body = Encoding.UTF8.GetBytes(js.Serialize(payload));
                    string topic = "vision_friends_v1_" + Uri.EscapeDataString(tKey);
                    var req = (HttpWebRequest)WebRequest.Create("https://ntfy.sh/" + topic);
                    req.Method = "POST";
                    req.ContentType = "text/plain; charset=utf-8";
                    req.ContentLength = body.Length;
                    req.Timeout = 8000;
                    req.ReadWriteTimeout = 8000;
                    req.UserAgent = "VIsion/" + AppVersion;
                    using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
                    using (var r = (HttpWebResponse)req.GetResponse())
                    {
                        if ((int)r.StatusCode >= 200 && (int)r.StatusCode < 300) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        public void PublishCloudFriendEventAsync(string targetUsername, string op, string fromUsername, string fromDisplay, string fromIp)
        {
            ThreadPool.QueueUserWorkItem(_ => PublishCloudFriendEvent(targetUsername, op, fromUsername, fromDisplay, fromIp));
        }

        /// <summary>
        /// Polls the user's HTTPS cloud friend inbox on ntfy.sh so incoming requests,
        /// acceptances, and removals arrive automatically even without Radmin VPN.
        /// Uses ntfy server-assigned event IDs & timestamps (immune to PC clock skew).
        /// </summary>
        public void PollCloudFriendInboxAsync(string myUsername)
        {
            string myKey = CleanUsername(myUsername);
            if (string.IsNullOrEmpty(myKey)) return;
            long now = NowUnix();
            lock (_lock)
            {
                if (_cloudInboxFetching) return;
                if ((now - _cloudInboxLastUnix) < 4) return;
                _cloudInboxFetching = true;
                _cloudInboxLastUnix = now;
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    ServicePointManager.Expect100Continue = false;
                    string topic = "vision_friends_v1_" + Uri.EscapeDataString(myKey);
                    var req = (HttpWebRequest)WebRequest.Create("https://ntfy.sh/" + topic + "/json?poll=1&since=12h");
                    req.Method = "GET";
                    req.Timeout = 7000;
                    req.ReadWriteTimeout = 7000;
                    req.UserAgent = "VIsion/" + AppVersion;
                    using (var r = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                    {
                        string raw = sr.ReadToEnd() ?? "";
                        if (string.IsNullOrWhiteSpace(raw)) return;

                        var js = new JavaScriptSerializer();
                        var events = new List<Tuple<long, string, string, string, string, string>>();
                        foreach (string line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            try
                            {
                                var env = js.Deserialize<Dictionary<string, object>>(line);
                                if (env == null || !env.ContainsKey("message") || env["message"] == null) continue;
                                string evId = env.ContainsKey("id") && env["id"] != null ? env["id"].ToString().Trim() : "";
                                long srvTime = 0;
                                if (env.ContainsKey("time") && env["time"] != null) long.TryParse(env["time"].ToString(), out srvTime);
                                var ev = js.Deserialize<Dictionary<string, object>>(env["message"].ToString());
                                if (ev == null) continue;
                                Func<string, string> gs = k => ev.ContainsKey(k) && ev[k] != null ? ev[k].ToString().Trim() : "";
                                string op = gs("op");
                                string from = gs("from");
                                string disp = gs("disp");
                                string ip = gs("ip");
                                if (string.IsNullOrEmpty(evId))
                                {
                                    string uStr = gs("u");
                                    evId = op + ":" + CleanUsername(from) + ":" + uStr;
                                }
                                if (string.IsNullOrEmpty(op) || string.IsNullOrEmpty(from)) continue;
                                events.Add(Tuple.Create(srvTime, evId, op, from, disp, ip));
                            }
                            catch { }
                        }
                        if (events.Count == 0) return;
                        events.Sort((a, b) => a.Item1.CompareTo(b.Item1));

                        var toFetchProfiles = new List<string>();
                        var toAutoAccept = new List<string>();
                        string myActualName = myUsername;
                        string myActualDisp = myUsername;
                        bool changed = false;
                        lock (_lock)
                        {
                            var acc = FindUser(myUsername);
                            if (acc == null) return;
                            myActualName = acc.Username;
                            myActualDisp = string.IsNullOrWhiteSpace(acc.DisplayName) ? acc.Username : acc.DisplayName;
                            if (acc.ProcessedCloudIds == null) acc.ProcessedCloudIds = new List<string>();
                            if (acc.PeerDisplayNames == null) acc.PeerDisplayNames = new Dictionary<string, string>();
                            if (acc.PeerIps == null) acc.PeerIps = new Dictionary<string, string>();

                            foreach (var ev in events)
                            {
                                string evId = ev.Item2;
                                string op = ev.Item3;
                                string fromUser = ev.Item4;
                                string fromDisp = ev.Item5;
                                string fromIp = ev.Item6;
                                string fKey = CleanUsername(fromUser);
                                if (string.IsNullOrEmpty(fKey) || fKey == myKey) continue;
                                if (acc.ProcessedCloudIds.Contains(evId)) continue;

                                acc.ProcessedCloudIds.Add(evId);
                                if (acc.ProcessedCloudIds.Count > 250)
                                    acc.ProcessedCloudIds.RemoveRange(0, acc.ProcessedCloudIds.Count - 250);

                                if (!string.IsNullOrEmpty(fromDisp)) acc.PeerDisplayNames[fKey] = fromDisp;
                                if (!string.IsNullOrEmpty(fromIp)) acc.PeerIps[fKey] = fromIp;

                                if (op == "req")
                                {
                                    if (acc.OutgoingRequests.Any(x => CleanUsername(x) == fKey))
                                    {
                                        acc.OutgoingRequests.RemoveAll(x => CleanUsername(x) == fKey);
                                        if (!acc.Friends.Any(x => CleanUsername(x) == fKey)) acc.Friends.Add(fromUser);
                                        if (!toAutoAccept.Any(x => CleanUsername(x) == fKey)) toAutoAccept.Add(fromUser);
                                    }
                                    else if (acc.Friends.Any(x => CleanUsername(x) == fKey))
                                    {
                                        // Sender re-added us (e.g. after wiping social-db.json) — auto-confirm back!
                                        if (!toAutoAccept.Any(x => CleanUsername(x) == fKey)) toAutoAccept.Add(fromUser);
                                    }
                                    else if (!acc.IncomingRequests.Any(x => CleanUsername(x) == fKey))
                                    {
                                        acc.IncomingRequests.Add(fromUser);
                                    }
                                    toFetchProfiles.Add(fromUser);
                                    changed = true;
                                }
                                else if (op == "acc")
                                {
                                    acc.OutgoingRequests.RemoveAll(x => CleanUsername(x) == fKey);
                                    acc.IncomingRequests.RemoveAll(x => CleanUsername(x) == fKey);
                                    if (!acc.Friends.Any(x => CleanUsername(x) == fKey)) acc.Friends.Add(fromUser);
                                    toFetchProfiles.Add(fromUser);
                                    changed = true;
                                }
                                else if (op == "rem")
                                {
                                    acc.Friends.RemoveAll(x => CleanUsername(x) == fKey);
                                    acc.IncomingRequests.RemoveAll(x => CleanUsername(x) == fKey);
                                    acc.OutgoingRequests.RemoveAll(x => CleanUsername(x) == fKey);
                                    changed = true;
                                }
                            }
                            if (changed) Save();
                        }

                        foreach (string u in toAutoAccept)
                            PublishCloudFriendEventAsync(u, "acc", myActualName, myActualDisp, LocalRadminIp);
                        foreach (string u in toFetchProfiles)
                            FetchPublicProfileAsync(u);
                        if (changed)
                        {
                            var cb = OnSocialStateChanged;
                            if (cb != null) { try { cb(); } catch { } }
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (_lock) { _cloudInboxFetching = false; }
                }
            });
        }

        public bool TryGetLatestPeerProfile(string username, out string disp, out string bio, out string av, out string bn, out string th)
        {
            disp = ""; bio = ""; av = ""; bn = ""; th = "";
            string uKey = CleanUsername(username);
            if (string.IsNullOrEmpty(uKey)) return false;
            lock (_lock)
            {
                bool any = false;
                if (_peers.ContainsKey(uKey))
                {
                    var p = _peers[uKey];
                    if (!string.IsNullOrEmpty(p.DisplayName)) disp = p.DisplayName;
                    if (!string.IsNullOrEmpty(p.ProfileBio)) bio = p.ProfileBio;
                    if (!string.IsNullOrEmpty(p.AvatarBase64)) av = p.AvatarBase64;
                    if (!string.IsNullOrEmpty(p.ProfileBanner)) bn = p.ProfileBanner;
                    if (!string.IsNullOrEmpty(p.ProfileTheme)) th = p.ProfileTheme;
                    any = true;
                }
                if (_peerAvatars.ContainsKey(uKey) && !string.IsNullOrEmpty(_peerAvatars[uKey]))
                { av = _peerAvatars[uKey]; any = true; }
                if (_peerBanners.ContainsKey(uKey) && !string.IsNullOrEmpty(_peerBanners[uKey]))
                { bn = _peerBanners[uKey]; any = true; }
                foreach (var u in _db.Users)
                {
                    if (u.PeerDisplayNames != null && u.PeerDisplayNames.ContainsKey(uKey) && string.IsNullOrEmpty(disp)) { disp = u.PeerDisplayNames[uKey]; any = true; }
                    if (u.PeerBios != null && u.PeerBios.ContainsKey(uKey) && string.IsNullOrEmpty(bio)) { bio = u.PeerBios[uKey]; any = true; }
                    if (u.PeerAvatars != null && u.PeerAvatars.ContainsKey(uKey) && string.IsNullOrEmpty(av)) { av = u.PeerAvatars[uKey]; any = true; }
                    if (u.PeerBanners != null && u.PeerBanners.ContainsKey(uKey) && string.IsNullOrEmpty(bn)) { bn = u.PeerBanners[uKey]; any = true; }
                    if (u.PeerThemes != null && u.PeerThemes.ContainsKey(uKey) && string.IsNullOrEmpty(th)) { th = u.PeerThemes[uKey]; any = true; }
                }
                return any;
            }
        }

        private void FetchPeerAvatarAsync(string peerUser, string peerIp, string expectedHash)
        {
            string uKey = CleanUsername(peerUser);
            if (string.IsNullOrEmpty(uKey) || string.IsNullOrEmpty(peerIp) || string.IsNullOrEmpty(expectedHash)) return;
            lock (_lock)
            {
                if (_peerAvatarHashes.ContainsKey(uKey) && _peerAvatarHashes[uKey] == expectedHash && _peerAvatars.ContainsKey(uKey))
                    return;
                if (_avatarFetching.Contains(uKey)) return;
                _avatarFetching.Add(uKey);
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string url = "http://" + peerIp.Split(':')[0] + ":" + DefaultHubPort + "/api/avatar";
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST";
                    req.ContentType = "application/json; charset=utf-8";
                    req.Timeout = 2500;
                    req.ReadWriteTimeout = 2500;
                    byte[] body = Encoding.UTF8.GetBytes("{\"username\":\"" + peerUser.Replace("\"", "") + "\"}");
                    req.ContentLength = body.Length;
                    using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
                    using (var r = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                    {
                        var d = _json.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                        if (d != null && d.ContainsKey("avatarBase64") && d["avatarBase64"] != null)
                        {
                            string av = d["avatarBase64"].ToString();
                            string ah = d.ContainsKey("avatarHash") && d["avatarHash"] != null ? d["avatarHash"].ToString() : expectedHash;
                            lock (_lock)
                            {
                                _peerAvatars[uKey] = av;
                                _peerAvatarHashes[uKey] = ah;
                                if (_peers.ContainsKey(uKey)) _peers[uKey].AvatarBase64 = av;
                                bool saved = false;
                                foreach (var u in _db.Users)
                                {
                                    if (u.PeerAvatars == null) u.PeerAvatars = new Dictionary<string, string>();
                                    if (u.Friends.Any(f => CleanUsername(f) == uKey))
                                    {
                                        u.PeerAvatars[uKey] = av;
                                        saved = true;
                                    }
                                }
                                if (saved) Save();
                            }
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (_lock) { _avatarFetching.Remove(uKey); }
                }
            });
        }

        public void HandleIncomingInvite(string fromUser, string fromDisplay, string targetUser, string hostAddress, string serverName, string password)
        {
            if (string.IsNullOrWhiteSpace(fromUser) || string.IsNullOrWhiteSpace(hostAddress)) return;
            lock (_lock)
            {
                // If targetUser is specified, ensure it matches one of our local accounts
                if (!string.IsNullOrWhiteSpace(targetUser) && FindUser(targetUser) == null) return;
                string fKey = CleanUsername(fromUser);
                _invites[fKey] = new GameInvite
                {
                    FromUsername = fromUser,
                    FromDisplayName = string.IsNullOrWhiteSpace(fromDisplay) ? fromUser : fromDisplay,
                    HostAddress = hostAddress.Trim(),
                    ServerName = string.IsNullOrWhiteSpace(serverName) ? "Radmin Server" : serverName.Trim(),
                    Password = password ?? "",
                    SentUnix = NowUnix()
                };
            }
        }

        public void DismissInvite(string fromUsername)
        {
            if (string.IsNullOrWhiteSpace(fromUsername)) return;
            lock (_lock) { _invites.Remove(CleanUsername(fromUsername)); }
        }

        public bool SendInviteP2P(string fromUser, string fromDisplay, string targetUser, string peerIp, string hostAddress, string serverName, string password)
        {
            if (string.IsNullOrWhiteSpace(targetUser) || string.IsNullOrWhiteSpace(hostAddress)) return false;
            string tKey = CleanUsername(targetUser);
            if (string.IsNullOrWhiteSpace(peerIp))
            {
                lock (_lock)
                {
                    if (_peers.ContainsKey(tKey)) peerIp = _peers[tKey].Ip;
                    else
                    {
                        var me = FindUser(fromUser);
                        if (me != null && me.PeerIps.ContainsKey(tKey)) peerIp = me.PeerIps[tKey];
                    }
                }
            }

            // 1) Instant UDP 7779 invite (works even if TCP 7778 is firewalled)
            var udpPkt = new Dictionary<string, object>
            {
                { "type", "invite" },
                { "fromUsername", fromUser },
                { "fromDisplayName", fromDisplay ?? fromUser },
                { "targetUsername", targetUser },
                { "hostAddress", hostAddress },
                { "serverName", serverName ?? "Radmin Server" },
                { "password", password ?? "" }
            };
            SendUdpRaw(Encoding.UTF8.GetBytes(_json.Serialize(udpPkt)), peerIp);

            // 2) Also try direct TCP 7778 (2s timeout) if peer IP is known
            if (!string.IsNullOrWhiteSpace(peerIp))
            {
                CallRemote(peerIp, "/api/p2p/invite", new Dictionary<string, object>
                {
                    { "fromUsername", fromUser },
                    { "fromDisplayName", fromDisplay ?? fromUser },
                    { "targetUsername", targetUser },
                    { "hostAddress", hostAddress },
                    { "serverName", serverName ?? "Radmin Server" },
                    { "password", password ?? "" }
                });
            }
            return true;
        }

        public static int MeasurePingMs(string ip, string localIp = "")
        {
            if (string.IsNullOrWhiteSpace(ip)) return -1;
            ip = ip.Trim().Split(':')[0];
            IPAddress parsed;
            if (!IPAddress.TryParse(ip, out parsed) && !string.Equals(ip, "localhost", StringComparison.OrdinalIgnoreCase))
                return -1;

            // 1) Real OS-level ICMP Ping first (accurate kernel RTT, matches ping.exe on Radmin, Tailscale, and LAN)
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using (var p = new Ping())
                    {
                        var reply = p.Send(ip, 1200);
                        if (reply != null && reply.Status == IPStatus.Success)
                            return (int)reply.RoundtripTime;
                    }
                }
                catch { }
            }

            // 2) Fallback: UDP 7779 echo ping (only if Windows Firewall blocks ICMP)
            if (ip != "127.0.0.1" && !string.Equals(ip, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string id = Guid.NewGuid().ToString("N").Substring(0, 8);
                    byte[] req = Encoding.UTF8.GetBytes("{\"type\":\"ping\",\"id\":\"" + id + "\"}");
                    using (var udp = new UdpClient())
                    {
                        udp.Client.ReceiveTimeout = 1200;
                        var sw = Stopwatch.StartNew();
                        udp.Send(req, req.Length, ip, DiscoveryUdpPort);
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = udp.Receive(ref ep);
                        sw.Stop();
                        string txt = Encoding.UTF8.GetString(resp);
                        if (txt.Contains("\"pong\"") && txt.Contains(id))
                            return Math.Max(1, (int)Math.Round(sw.Elapsed.TotalMilliseconds));
                    }
                }
                catch { }
            }

            return -1;
        }

        private void RefreshPeerPingsAsync()
        {
            List<string> ips = new List<string>();
            lock (_lock)
            {
                long now = NowUnix();
                foreach (var p in _peers.Values)
                {
                    if ((now - p.LastSeenUnix) <= 25 && !string.IsNullOrWhiteSpace(p.Ip) && p.Ip != LocalRadminIp)
                        if (!ips.Contains(p.Ip)) ips.Add(p.Ip);
                }
            }
            foreach (string ip in ips)
            {
                string targetIp = ip;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    int ms = MeasurePingMs(targetIp, LocalRadminIp);
                    lock (_lock)
                    {
                        if (ms >= 0)
                        {
                            _peerPings[targetIp] = ms;
                            _peerPingMisses[targetIp] = 0;
                        }
                        else
                        {
                            int misses = _peerPingMisses.ContainsKey(targetIp) ? (_peerPingMisses[targetIp] + 1) : 1;
                            _peerPingMisses[targetIp] = misses;
                            // Keep last known ping during transient drops; only clear after 3 consecutive misses
                            if (misses >= 3 || !_peerPings.ContainsKey(targetIp))
                                _peerPings[targetIp] = -1;
                        }
                    }
                });
            }
        }

        public string ExePath { get; set; }
        private string _cachedExeSha256;

        public static int CompareVersions(string a, string b)
        {
            Func<string, int[]> parse = s =>
            {
                if (string.IsNullOrWhiteSpace(s)) return new[] { 0, 0, 0 };
                s = s.Trim().TrimStart('v', 'V');
                int dash = s.IndexOf('-');
                if (dash > 0) s = s.Substring(0, dash);
                var p = s.Split('.');
                int[] r = new int[3];
                for (int i = 0; i < 3 && i < p.Length; i++) int.TryParse(p[i], out r[i]);
                return r;
            };
            var va = parse(a); var vb = parse(b);
            for (int i = 0; i < 3; i++) if (va[i] != vb[i]) return va[i].CompareTo(vb[i]);
            return 0;
        }

        public DiscoveredPeer FindNewerPeerUpdate(string currentVersion)
        {
            long now = NowUnix();
            DiscoveredPeer best = null;
            lock (_lock)
            {
                foreach (var p in _peers.Values)
                {
                    if ((now - p.LastSeenUnix) > 60) continue;
                    if (string.IsNullOrWhiteSpace(p.AppVersion) || string.IsNullOrWhiteSpace(p.Ip)) continue;
                    if (CompareVersions(p.AppVersion, currentVersion) > 0)
                    {
                        if (best == null || CompareVersions(p.AppVersion, best.AppVersion) > 0)
                            best = p;
                    }
                }
            }
            return best;
        }

        private string GetExeSha256()
        {
            if (!string.IsNullOrEmpty(_cachedExeSha256)) return _cachedExeSha256;
            try
            {
                if (string.IsNullOrEmpty(ExePath) || !File.Exists(ExePath)) return "";
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(ExePath))
                {
                    byte[] h = sha.ComputeHash(fs);
                    var sb = new StringBuilder(h.Length * 2);
                    foreach (byte b in h) sb.Append(b.ToString("x2"));
                    _cachedExeSha256 = sb.ToString();
                    return _cachedExeSha256;
                }
            }
            catch { return ""; }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);
        private static void DisableHandleInherit(Socket s)
        {
            try { if (s != null) SetHandleInformation(s.Handle, 1 /* HANDLE_FLAG_INHERIT */, 0); } catch { }
        }

        private readonly string _dbPath;
        private readonly object _lock = new object();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private SocialDb _db = new SocialDb();
        private readonly Dictionary<string, DiscoveredPeer> _peers = new Dictionary<string, DiscoveredPeer>();

        private TcpListener _listener;
        private Thread _listenThread;
        private UdpClient _udpRecv;
        private Thread _udpThread;
        private volatile bool _running;

        public bool HubRunning { get { return _running; } }
        public string HubStatusText { get; private set; }
        public string LocalRadminIp { get; set; }

        public SocialService(string dataDir, string localRadminIp)
        {
            Directory.CreateDirectory(dataDir);
            _dbPath = Path.Combine(dataDir, "social-db.json");
            LocalRadminIp = localRadminIp ?? "127.0.0.1";
            HubStatusText = "Локальный режим";
            Load();
        }

        private static long NowUnix()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
        }

        private static string CleanUsername(string u)
        {
            return (u ?? "").Trim().TrimStart('@').ToLowerInvariant();
        }

        public static bool IsValidUsername(string u)
        {
            if (string.IsNullOrWhiteSpace(u) || u.Length < 3 || u.Length > 24) return false;
            foreach (char c in u)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.'))
                    return false;
            }
            return true;
        }

        private static string HashPassword(string password, string salt)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(salt + "::" + (password ?? ""));
                byte[] hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string RandomHex(int bytes)
        {
            byte[] buf = new byte[bytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            var sb = new StringBuilder(bytes * 2);
            foreach (byte b in buf) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        private void Load()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(_dbPath))
                    {
                        var loaded = _json.Deserialize<SocialDb>(File.ReadAllText(_dbPath, Encoding.UTF8));
                        if (loaded != null && loaded.Users != null)
                        {
                            _db = loaded;
                            foreach (var u in _db.Users)
                            {
                                if (u.Friends == null) u.Friends = new List<string>();
                                if (u.IncomingRequests == null) u.IncomingRequests = new List<string>();
                                if (u.OutgoingRequests == null) u.OutgoingRequests = new List<string>();
                                if (u.PeerIps == null) u.PeerIps = new Dictionary<string, string>();
                                if (u.PeerDisplayNames == null) u.PeerDisplayNames = new Dictionary<string, string>();
                                if (u.PeerEventTs == null) u.PeerEventTs = new Dictionary<string, long>();
                                if (u.ProcessedCloudIds == null) u.ProcessedCloudIds = new List<string>();
                            }
                        }
                    }
                }
                catch { _db = new SocialDb(); }
            }
        }

        private void Save()
        {
            try { File.WriteAllText(_dbPath, _json.Serialize(_db), Encoding.UTF8); } catch { }
        }

        private UserAccount FindUser(string username)
        {
            string key = CleanUsername(username);
            return _db.Users.FirstOrDefault(x => CleanUsername(x.Username) == key);
        }

        public SocialStateResponse RegisterLocal(string username, string displayName, string password)
        {
            username = (username ?? "").Trim().TrimStart('@');
            displayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName.Trim();
            if (!IsValidUsername(username))
                return new SocialStateResponse { Ok = false, Error = "Юзернейм: 3-24 символа (латиница, цифры, _ - .)" };
            if (string.IsNullOrEmpty(password) || password.Length < 4)
                return new SocialStateResponse { Ok = false, Error = "Пароль должен быть не короче 4 символов." };

            lock (_lock)
            {
                if (FindUser(username) != null)
                    return new SocialStateResponse { Ok = false, Error = "Аккаунт с таким юзернеймом уже существует." };
                string salt = RandomHex(12);
                string rec = RandomHex(2).ToUpperInvariant() + "-" + RandomHex(2).ToUpperInvariant() + "-" + RandomHex(2).ToUpperInvariant();
                var acc = new UserAccount
                {
                    Username = username,
                    DisplayName = displayName,
                    Salt = salt,
                    PasswordHash = HashPassword(password, salt),
                    RecoveryCode = rec,
                    CreatedUtc = DateTime.UtcNow.ToString("o"),
                    Status = "online",
                    LastSeenUnix = NowUnix()
                };
                _db.Users.Add(acc);
                Save();
                string pubUser = acc.Username;
                string pubDisp = acc.DisplayName;
                string pubTheme = acc.ProfileTheme;
                string pubBio = acc.ProfileBio;
                string pubAv = acc.AvatarBase64 ?? "";
                PublishPublicProfileAsync(pubUser, pubDisp, pubTheme, pubBio, pubAv);
                PollCloudFriendInboxAsync(pubUser);
                return BuildStateLocked(acc);
            }
        }

        public SocialStateResponse LoginLocal(string username, string password)
        {
            lock (_lock)
            {
                var acc = FindUser(username);
                if (acc == null)
                    return new SocialStateResponse { Ok = false, Error = "Аккаунт не найден." };
                if (HashPassword(password, acc.Salt) != acc.PasswordHash)
                    return new SocialStateResponse { Ok = false, Error = "Неверный пароль." };
                acc.Status = "online";
                acc.LastSeenUnix = NowUnix();
                Save();
                string pubUser = acc.Username;
                string pubDisp = acc.DisplayName;
                string pubTheme = acc.ProfileTheme;
                string pubBio = acc.ProfileBio;
                string pubAv = acc.AvatarBase64 ?? "";
                PublishPublicProfileAsync(pubUser, pubDisp, pubTheme, pubBio, pubAv);
                PollCloudFriendInboxAsync(pubUser);
                return BuildStateLocked(acc);
            }
        }

        public SocialStateResponse HeartbeatLocal(string username, string password, string status, string hostAddr, string serverName)
        {
            string myDisplay = username;
            lock (_lock)
            {
                var acc = FindUser(username);
                if (acc == null || HashPassword(password, acc.Salt) != acc.PasswordHash)
                    return new SocialStateResponse { Ok = false, Error = "Сессия недействительна." };
                acc.Status = string.IsNullOrWhiteSpace(status) ? "online" : status;
                acc.HostAddress = hostAddr ?? "";
                acc.HostServerName = serverName ?? "";
                acc.LastSeenUnix = NowUnix();
                myDisplay = acc.DisplayName;
                Save();
            }

            // Broadcast presence on Radmin VPN UDP 7779 so friends discover us automatically by username!
            BroadcastPresence(username, myDisplay, status, hostAddr, serverName);
            // Poll HTTPS cloud friend inbox so requests/accepts work without Radmin VPN
            PollCloudFriendInboxAsync(username);
            // Periodically re-send pending outgoing requests over cloud (every 90s) so offline/newly-updated friends receive them
            try
            {
                List<string> pendingCloud = new List<string>();
                long nowSec = NowUnix();
                lock (_lock)
                {
                    var acc = FindUser(username);
                    if (acc != null && acc.OutgoingRequests != null)
                    {
                        foreach (string outReq in acc.OutgoingRequests)
                        {
                            string k = CleanUsername(outReq);
                            if (string.IsNullOrEmpty(k)) continue;
                            if (!_cloudOutRetryLastUnix.ContainsKey(k) || (nowSec - _cloudOutRetryLastUnix[k]) >= 90)
                            {
                                _cloudOutRetryLastUnix[k] = nowSec;
                                pendingCloud.Add(outReq);
                            }
                        }
                    }
                }
                foreach (string t in pendingCloud)
                    PublishCloudFriendEventAsync(t, "req", username, myDisplay, LocalRadminIp);
            }
            catch { }

            lock (_lock)
            {
                var acc = FindUser(username);
                return acc != null ? BuildStateLocked(acc) : new SocialStateResponse { Ok = false, Error = "Сессия потеряна." };
            }
        }

        public SocialStateResponse FriendActionLocal(string username, string password, string action, string targetInput)
        {
            targetInput = (targetInput ?? "").Trim().TrimStart('@');
            string targetUsername = targetInput;
            string explicitIp = "";
            if (targetInput.Contains("@"))
            {
                var sp = targetInput.Split(new[] { '@' }, 2);
                targetUsername = sp[0].Trim();
                explicitIp = sp[1].Trim();
            }

            string meName = "", meDisplay = "", peerIp = explicitIp;
            bool isLocalOther = false;

            lock (_lock)
            {
                var me = FindUser(username);
                if (me == null || HashPassword(password, me.Salt) != me.PasswordHash)
                    return new SocialStateResponse { Ok = false, Error = "Нужно войти в аккаунт." };
                if (!IsValidUsername(targetUsername))
                    return new SocialStateResponse { Ok = false, Error = "Некорректный юзернейм. Введите username или username@26.x.x.x" };
                if (CleanUsername(targetUsername) == CleanUsername(me.Username))
                    return new SocialStateResponse { Ok = false, Error = "Нельзя добавить самого себя." };

                meName = me.Username;
                meDisplay = me.DisplayName;
                string meKey = CleanUsername(me.Username);
                string targetKey = CleanUsername(targetUsername);
                var localOther = FindUser(targetUsername);

                if (localOther != null)
                {
                    isLocalOther = true;
                    ApplyLocalFriendPair(me, localOther, action);
                    Save();
                    return BuildStateLocked(me);
                }

                // Resolve Radmin peer IP from explicit input, live UDP-discovered peers, or saved PeerIps
                if (string.IsNullOrEmpty(peerIp) && _peers.ContainsKey(targetKey))
                    peerIp = _peers[targetKey].Ip;
                if (string.IsNullOrEmpty(peerIp) && me.PeerIps.ContainsKey(targetKey))
                    peerIp = me.PeerIps[targetKey];
            }

            if (!isLocalOther)
            {
                // Cloud HTTPS relay (works without Radmin VPN / Tailscale!) + Dual-transport P2P when IP is known
                string endpoint = action == "add" ? "/api/p2p/friend-request"
                                : (action == "accept" ? "/api/p2p/friend-accept" : "/api/p2p/friend-remove");
                string cloudOp = action == "add" ? "req"
                               : (action == "accept" ? "acc" : "rem");

                bool cloudOk = PublishCloudFriendEvent(targetUsername, cloudOp, meName, meDisplay, LocalRadminIp);
                if (action == "add" && !cloudOk && string.IsNullOrEmpty(peerIp))
                {
                    return new SocialStateResponse
                    {
                        Ok = false,
                        Error = "Не удалось отправить заявку через интернет (ntfy.sh недоступен). Проверьте интернет-соединение или подключитесь к Radmin VPN."
                    };
                }

                SocialStateResponse p2pResp = null;
                if (!string.IsNullOrEmpty(peerIp))
                {
                    SendUdpP2P(peerIp, endpoint, meName, meDisplay, targetUsername);
                    p2pResp = CallRemote(peerIp, endpoint, new Dictionary<string, object>
                    {
                        { "fromUsername", meName },
                        { "fromDisplayName", meDisplay },
                        { "fromIp", LocalRadminIp },
                        { "targetUsername", targetUsername }
                    });
                }

                if (action == "add" || action == "accept")
                    FetchPublicProfileAsync(targetUsername);

                lock (_lock)
                {
                    var me = FindUser(meName);
                    if (me != null)
                    {
                        string tKey = CleanUsername(targetUsername);
                        string tName = (p2pResp != null && p2pResp.Ok && !string.IsNullOrEmpty(p2pResp.Username)) ? p2pResp.Username : targetUsername;
                        if (!string.IsNullOrEmpty(peerIp))
                            me.PeerIps[tKey] = peerIp;
                        if (p2pResp != null && p2pResp.Ok && !string.IsNullOrEmpty(p2pResp.DisplayName))
                            me.PeerDisplayNames[tKey] = p2pResp.DisplayName;
                        else if (_peers.ContainsKey(tKey) && !string.IsNullOrEmpty(_peers[tKey].DisplayName))
                            me.PeerDisplayNames[tKey] = _peers[tKey].DisplayName;

                        if (action == "add")
                        {
                            if (me.IncomingRequests.Any(r => CleanUsername(r) == tKey))
                            {
                                me.IncomingRequests.RemoveAll(r => CleanUsername(r) == tKey);
                                if (!me.Friends.Any(f => CleanUsername(f) == tKey)) me.Friends.Add(tName);
                            }
                            else if (!me.Friends.Any(f => CleanUsername(f) == tKey) && !me.OutgoingRequests.Any(r => CleanUsername(r) == tKey))
                            {
                                me.OutgoingRequests.Add(tName);
                            }
                        }
                        else if (action == "accept")
                        {
                            me.IncomingRequests.RemoveAll(r => CleanUsername(r) == tKey);
                            if (!me.Friends.Any(f => CleanUsername(f) == tKey)) me.Friends.Add(tName);
                        }
                        else
                        {
                            me.Friends.RemoveAll(f => CleanUsername(f) == tKey);
                            me.IncomingRequests.RemoveAll(r => CleanUsername(r) == tKey);
                            me.OutgoingRequests.RemoveAll(r => CleanUsername(r) == tKey);
                        }
                        Save();
                        return BuildStateLocked(me);
                    }
                }
            }

            return new SocialStateResponse { Ok = false, Error = "Ошибка обработки заявки." };
        }

        private static void ApplyLocalFriendPair(UserAccount me, UserAccount other, string action)
        {
            string meKey = CleanUsername(me.Username);
            string targetKey = CleanUsername(other.Username);
            if (action == "add")
            {
                if (me.Friends.Any(f => CleanUsername(f) == targetKey)) return;
                if (me.IncomingRequests.Any(r => CleanUsername(r) == targetKey))
                {
                    me.IncomingRequests.RemoveAll(r => CleanUsername(r) == targetKey);
                    other.OutgoingRequests.RemoveAll(r => CleanUsername(r) == meKey);
                    me.Friends.Add(other.Username);
                    if (!other.Friends.Any(f => CleanUsername(f) == meKey)) other.Friends.Add(me.Username);
                }
                else
                {
                    if (!me.OutgoingRequests.Any(r => CleanUsername(r) == targetKey)) me.OutgoingRequests.Add(other.Username);
                    if (!other.IncomingRequests.Any(r => CleanUsername(r) == meKey)) other.IncomingRequests.Add(me.Username);
                }
            }
            else if (action == "accept")
            {
                me.IncomingRequests.RemoveAll(r => CleanUsername(r) == targetKey);
                other.OutgoingRequests.RemoveAll(r => CleanUsername(r) == meKey);
                if (!me.Friends.Any(f => CleanUsername(f) == targetKey)) me.Friends.Add(other.Username);
                if (!other.Friends.Any(f => CleanUsername(f) == meKey)) other.Friends.Add(me.Username);
            }
            else
            {
                me.Friends.RemoveAll(f => CleanUsername(f) == targetKey);
                other.Friends.RemoveAll(f => CleanUsername(f) == meKey);
                me.IncomingRequests.RemoveAll(r => CleanUsername(r) == targetKey);
                me.OutgoingRequests.RemoveAll(r => CleanUsername(r) == targetKey);
                other.IncomingRequests.RemoveAll(r => CleanUsername(r) == meKey);
                other.OutgoingRequests.RemoveAll(r => CleanUsername(r) == meKey);
            }
        }

        private SocialStateResponse HandleIncomingP2P(string path, string fromUser, string fromDisplay, string fromIp, string targetUser)
        {
            bool autoReplyAcc = false;
            string replyName = targetUser, replyDisp = targetUser;
            SocialStateResponse res;
            lock (_lock)
            {
                var target = FindUser(targetUser);
                if (target == null)
                    return new SocialStateResponse { Ok = false, Error = "На этом ПК нет аккаунта @" + targetUser };
                replyName = target.Username;
                replyDisp = string.IsNullOrWhiteSpace(target.DisplayName) ? target.Username : target.DisplayName;
                string fKey = CleanUsername(fromUser);
                if (!string.IsNullOrEmpty(fromIp)) target.PeerIps[fKey] = fromIp;
                if (!string.IsNullOrEmpty(fromDisplay)) target.PeerDisplayNames[fKey] = fromDisplay;

                if (path == "/api/p2p/friend-request")
                {
                    if (target.OutgoingRequests.Any(r => CleanUsername(r) == fKey))
                    {
                        target.OutgoingRequests.RemoveAll(r => CleanUsername(r) == fKey);
                        if (!target.Friends.Any(f => CleanUsername(f) == fKey)) target.Friends.Add(fromUser);
                        autoReplyAcc = true;
                    }
                    else if (target.Friends.Any(f => CleanUsername(f) == fKey))
                    {
                        autoReplyAcc = true;
                    }
                    else if (!target.IncomingRequests.Any(r => CleanUsername(r) == fKey))
                    {
                        target.IncomingRequests.Add(fromUser);
                    }
                }
                else if (path == "/api/p2p/friend-accept")
                {
                    target.OutgoingRequests.RemoveAll(r => CleanUsername(r) == fKey);
                    target.IncomingRequests.RemoveAll(r => CleanUsername(r) == fKey);
                    if (!target.Friends.Any(f => CleanUsername(f) == fKey)) target.Friends.Add(fromUser);
                }
                else if (path == "/api/p2p/friend-remove")
                {
                    target.Friends.RemoveAll(f => CleanUsername(f) == fKey);
                    target.IncomingRequests.RemoveAll(r => CleanUsername(r) == fKey);
                    target.OutgoingRequests.RemoveAll(r => CleanUsername(r) == fKey);
                }
                Save();
                res = new SocialStateResponse { Ok = true, Username = target.Username, DisplayName = target.DisplayName };
            }
            if (autoReplyAcc)
            {
                PublishCloudFriendEventAsync(fromUser, "acc", replyName, replyDisp, LocalRadminIp);
                if (!string.IsNullOrEmpty(fromIp))
                    SendUdpP2P(fromIp, "/api/p2p/friend-accept", replyName, replyDisp, fromUser);
            }
            return res;
        }

        private SocialStateResponse BuildStateLocked(UserAccount acc)
        {
            long now = NowUnix();
            string meKey = CleanUsername(acc.Username);
            var res = new SocialStateResponse
            {
                Ok = true,
                Username = acc.Username,
                DisplayName = acc.DisplayName,
                RecoveryCode = acc.RecoveryCode,
                AvatarBase64 = acc.AvatarBase64 ?? "",
                AvatarHash = acc.AvatarHash ?? "",
                ProfileTheme = string.IsNullOrWhiteSpace(acc.ProfileTheme) ? "vice_sunset" : acc.ProfileTheme,
                ProfileBio = acc.ProfileBio ?? "",
                ProfileBanner = acc.ProfileBanner ?? "",
                IncomingRequests = new List<string>(acc.IncomingRequests),
                OutgoingRequests = new List<string>(acc.OutgoingRequests)
            };

            if (acc.PeerAvatars == null) acc.PeerAvatars = new Dictionary<string, string>();
            if (acc.PeerThemes == null) acc.PeerThemes = new Dictionary<string, string>();
            if (acc.PeerBios == null) acc.PeerBios = new Dictionary<string, string>();
            if (acc.PeerBanners == null) acc.PeerBanners = new Dictionary<string, string>();

            foreach (string fn in acc.Friends)
            {
                string fKey = CleanUsername(fn);
                FetchPublicProfileAsync(fn);
                var localU = FindUser(fn);
                if (localU != null)
                {
                    bool stale = (now - localU.LastSeenUnix) > 45;
                    res.Friends.Add(new FriendInfo
                    {
                        Username = localU.Username,
                        DisplayName = localU.DisplayName,
                        Status = stale ? "offline" : localU.Status,
                        HostAddress = stale ? "" : localU.HostAddress,
                        HostServerName = stale ? "" : localU.HostServerName,
                        PeerIp = LocalRadminIp,
                        PingMs = stale ? -1 : 1,
                        AvatarBase64 = localU.AvatarBase64 ?? "",
                        ProfileTheme = string.IsNullOrWhiteSpace(localU.ProfileTheme) ? "vice_sunset" : localU.ProfileTheme,
                        ProfileBio = localU.ProfileBio ?? "",
                        ProfileBanner = localU.ProfileBanner ?? ""
                    });
                }
                else if (_peers.ContainsKey(fKey) && (now - _peers[fKey].LastSeenUnix) <= 20)
                {
                    var p = _peers[fKey];
                    int pMs = (!string.IsNullOrEmpty(p.Ip) && _peerPings.ContainsKey(p.Ip)) ? _peerPings[p.Ip] : -1;
                    string av = !string.IsNullOrEmpty(p.AvatarBase64) ? p.AvatarBase64 : (_peerAvatars.ContainsKey(fKey) ? _peerAvatars[fKey] : (acc.PeerAvatars.ContainsKey(fKey) ? acc.PeerAvatars[fKey] : ""));
                    string bn = !string.IsNullOrEmpty(p.ProfileBanner) ? p.ProfileBanner : (_peerBanners.ContainsKey(fKey) ? _peerBanners[fKey] : (acc.PeerBanners.ContainsKey(fKey) ? acc.PeerBanners[fKey] : ""));
                    res.Friends.Add(new FriendInfo
                    {
                        Username = p.Username,
                        DisplayName = string.IsNullOrEmpty(p.DisplayName) ? p.Username : p.DisplayName,
                        Status = string.IsNullOrEmpty(p.Status) ? "online" : p.Status,
                        HostAddress = p.HostAddress ?? "",
                        HostServerName = p.HostServerName ?? "",
                        PeerIp = p.Ip,
                        PingMs = pMs,
                        AvatarBase64 = av,
                        ProfileTheme = string.IsNullOrWhiteSpace(p.ProfileTheme) ? "vice_sunset" : p.ProfileTheme,
                        ProfileBio = p.ProfileBio ?? "",
                        ProfileBanner = bn
                    });
                }
                else
                {
                    string disp = acc.PeerDisplayNames.ContainsKey(fKey) ? acc.PeerDisplayNames[fKey] : fn;
                    string ip = acc.PeerIps.ContainsKey(fKey) ? acc.PeerIps[fKey] : "";
                    string av = acc.PeerAvatars.ContainsKey(fKey) ? acc.PeerAvatars[fKey] : (_peerAvatars.ContainsKey(fKey) ? _peerAvatars[fKey] : "");
                    string th = acc.PeerThemes.ContainsKey(fKey) ? acc.PeerThemes[fKey] : "vice_sunset";
                    string bio = acc.PeerBios.ContainsKey(fKey) ? acc.PeerBios[fKey] : "";
                    string bn = acc.PeerBanners.ContainsKey(fKey) ? acc.PeerBanners[fKey] : (_peerBanners.ContainsKey(fKey) ? _peerBanners[fKey] : "");
                    res.Friends.Add(new FriendInfo
                    {
                        Username = fn,
                        DisplayName = disp,
                        Status = "offline",
                        HostAddress = "",
                        HostServerName = "",
                        PeerIp = ip,
                        PingMs = -1,
                        AvatarBase64 = av,
                        ProfileTheme = string.IsNullOrWhiteSpace(th) ? "vice_sunset" : th,
                        ProfileBio = bio,
                        ProfileBanner = bn
                    });
                }
            }

            // Include live Radmin peers (excluding self)
            foreach (var p in _peers.Values)
            {
                string pKey = CleanUsername(p.Username);
                if (pKey == meKey) continue;
                if ((now - p.LastSeenUnix) <= 20)
                {
                    p.PingMs = (!string.IsNullOrEmpty(p.Ip) && _peerPings.ContainsKey(p.Ip)) ? _peerPings[p.Ip] : -1;
                    if (string.IsNullOrEmpty(p.AvatarBase64) && _peerAvatars.ContainsKey(pKey)) p.AvatarBase64 = _peerAvatars[pKey];
                    if (string.IsNullOrEmpty(p.ProfileBanner) && _peerBanners.ContainsKey(pKey)) p.ProfileBanner = _peerBanners[pKey];
                    res.RadminPeers.Add(p);
                }
            }
            // Include active game invites (expire after 180s)
            foreach (var inv in _invites.Values)
            {
                if ((now - inv.SentUnix) <= 180 && CleanUsername(inv.FromUsername) != meKey)
                    res.PendingInvites.Add(inv);
            }
            return res;
        }

        // ---- UDP Radmin LAN Peer Discovery (UDP 7779) ----
        public void BroadcastPresence(string username, string displayName, string status, string hostAddr, string serverName)
        {
            if (string.IsNullOrWhiteSpace(username)) return;
            try
            {
                List<string> myFriends = new List<string>();
                string myTheme = "vice_sunset";
                string myBio = "";
                string myAvatarHash = "";
                string myDisp = displayName ?? username;
                lock (_lock)
                {
                    var acc = FindUser(username);
                    if (acc != null)
                    {
                        myFriends.AddRange(acc.Friends);
                        if (!string.IsNullOrWhiteSpace(acc.DisplayName)) myDisp = acc.DisplayName;
                        myTheme = string.IsNullOrWhiteSpace(acc.ProfileTheme) ? "vice_sunset" : acc.ProfileTheme;
                        myBio = acc.ProfileBio ?? "";
                        myAvatarHash = acc.AvatarHash ?? "";
                    }
                }
                var beacon = new Dictionary<string, object>
                {
                    { "username", username },
                    { "displayName", myDisp },
                    { "ip", LocalRadminIp },
                    { "hubPort", DefaultHubPort },
                    { "status", string.IsNullOrWhiteSpace(status) ? "online" : status },
                    { "hostAddress", hostAddr ?? "" },
                    { "hostServerName", serverName ?? "" },
                    { "hostStatus", HostBeacon() },
                    { "appVersion", AppVersion },
                    { "profileTheme", myTheme },
                    { "profileBio", myBio },
                    { "avatarHash", myAvatarHash },
                    { "friends", myFriends }
                };
                byte[] data = Encoding.UTF8.GetBytes(_json.Serialize(beacon));
                SendUdpRaw(data, null);

                // Re-deliver any pending outgoing friend requests over UDP 7779 so friends receive them even if TCP 7778 is firewalled
                List<KeyValuePair<string, string>> pending = new List<KeyValuePair<string, string>>();
                lock (_lock)
                {
                    var acc = FindUser(username);
                    if (acc != null)
                    {
                        foreach (string outReq in acc.OutgoingRequests)
                        {
                            string k = CleanUsername(outReq);
                            string ip = acc.PeerIps.ContainsKey(k) ? acc.PeerIps[k] : (_peers.ContainsKey(k) ? _peers[k].Ip : "");
                            if (!string.IsNullOrEmpty(ip)) pending.Add(new KeyValuePair<string, string>(outReq, ip));
                        }
                    }
                }
                foreach (var kv in pending)
                    SendUdpP2P(kv.Value, "/api/p2p/friend-request", username, displayName ?? username, kv.Key);
                RefreshPeerPingsAsync();
            }
            catch { }
        }

        private void SendUdpRaw(byte[] data, string directIp)
        {
            try
            {
                using (var udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    if (!string.IsNullOrWhiteSpace(directIp))
                    {
                        try { udp.Send(data, data.Length, new IPEndPoint(IPAddress.Parse(directIp.Split(':')[0]), DiscoveryUdpPort)); } catch { }
                    }
                    try { udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryUdpPort)); } catch { }
                    try { udp.Send(data, data.Length, new IPEndPoint(IPAddress.Parse("26.255.255.255"), DiscoveryUdpPort)); } catch { }
                }
            }
            catch { }
        }

        private void SendUdpP2P(string peerIp, string endpoint, string fromUser, string fromDisplay, string targetUser)
        {
            try
            {
                var pkt = new Dictionary<string, object>
                {
                    { "type", "p2p" },
                    { "action", endpoint },
                    { "fromUsername", fromUser },
                    { "fromDisplayName", fromDisplay ?? fromUser },
                    { "fromIp", LocalRadminIp },
                    { "targetUsername", targetUser }
                };
                SendUdpRaw(Encoding.UTF8.GetBytes(_json.Serialize(pkt)), peerIp);
            }
            catch { }
        }

        private void UdpListenLoop()
        {
            while (_running)
            {
                try
                {
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udpRecv.Receive(ref ep);
                    string raw = Encoding.UTF8.GetString(data);
                    var d = _json.Deserialize<Dictionary<string, object>>(raw);
                    if (d == null) continue;
                    Func<string, string> g = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : "";

                    if (g("type") == "ping")
                    {
                        try
                        {
                            byte[] pong = Encoding.UTF8.GetBytes("{\"type\":\"pong\",\"id\":\"" + g("id") + "\"}");
                            _udpRecv.Send(pong, pong.Length, ep);
                        }
                        catch { }
                        continue;
                    }

                    if (g("type") == "invite")
                    {
                        HandleIncomingInvite(g("fromUsername"), g("fromDisplayName"), g("targetUsername"), g("hostAddress"), g("serverName"), g("password"));
                        continue;
                    }

                    if (g("type") == "p2p")
                    {
                        string act = g("action");
                        string fromIp = g("fromIp");
                        if (string.IsNullOrWhiteSpace(fromIp) || fromIp == "127.0.0.1") fromIp = ep.Address.ToString();
                        HandleIncomingP2P(act, g("fromUsername"), g("fromDisplayName"), fromIp, g("targetUsername"));
                        continue;
                    }

                    if (!d.ContainsKey("username")) continue;
                    string uname = g("username").Trim();
                    if (!IsValidUsername(uname)) continue;
                    string ip = g("ip");
                    if (string.IsNullOrWhiteSpace(ip) || ip == "127.0.0.1") ip = ep.Address.ToString();

                    string pTheme = g("profileTheme");
                    string pBio = g("profileBio");
                    string pAvHash = g("avatarHash");
                    string uKey2 = CleanUsername(uname);
                    string cachedAv = "";
                    lock (_lock)
                    {
                        if (!string.IsNullOrEmpty(pAvHash) && _peerAvatarHashes.ContainsKey(uKey2) && _peerAvatarHashes[uKey2] == pAvHash && _peerAvatars.ContainsKey(uKey2))
                            cachedAv = _peerAvatars[uKey2];
                    }
                    var peer = new DiscoveredPeer
                    {
                        Username = uname,
                        DisplayName = g("displayName"),
                        Ip = ip,
                        HubPort = DefaultHubPort,
                        Status = g("status"),
                        HostAddress = g("hostAddress"),
                        HostServerName = g("hostServerName"),ServerBadge=g("hostStatus"),
                        AppVersion = g("appVersion"),
                        ProfileTheme = string.IsNullOrWhiteSpace(pTheme) ? "vice_sunset" : pTheme,
                        ProfileBio = pBio,
                        AvatarHash = pAvHash,
                        AvatarBase64 = cachedAv,
                        LastSeenUnix = NowUnix()
                    };
                    if (!string.IsNullOrEmpty(pAvHash) && string.IsNullOrEmpty(cachedAv))
                        FetchPeerAvatarAsync(uname, ip, pAvHash);
                    lock (_lock)
                    {
                        _peers[uKey2] = peer;
                        // Persist latest friend display name, theme & bio so offline cards stay up to date
                        foreach (var localAcc in _db.Users)
                        {
                            if (localAcc.Friends.Any(f => CleanUsername(f) == uKey2))
                            {
                                if (localAcc.PeerThemes == null) localAcc.PeerThemes = new Dictionary<string, string>();
                                if (localAcc.PeerBios == null) localAcc.PeerBios = new Dictionary<string, string>();
                                if (!string.IsNullOrEmpty(peer.DisplayName)) localAcc.PeerDisplayNames[uKey2] = peer.DisplayName;
                                localAcc.PeerThemes[uKey2] = peer.ProfileTheme;
                                localAcc.PeerBios[uKey2] = peer.ProfileBio ?? "";
                            }
                        }
                        // Auto-sync mutual acceptance if peer's beacon lists one of our local users in their Friends
                        if (d.ContainsKey("friends") && d["friends"] is System.Collections.IEnumerable)
                        {
                            var peerFriends = new HashSet<string>();
                            foreach (var item in (System.Collections.IEnumerable)d["friends"])
                                if (item != null) peerFriends.Add(CleanUsername(item.ToString()));
                            string uKey = CleanUsername(uname);
                            bool changed = false;
                            foreach (var localAcc in _db.Users)
                            {
                                if (peerFriends.Contains(CleanUsername(localAcc.Username)) &&
                                    localAcc.OutgoingRequests.Any(r => CleanUsername(r) == uKey))
                                {
                                    localAcc.OutgoingRequests.RemoveAll(r => CleanUsername(r) == uKey);
                                    if (!localAcc.Friends.Any(f => CleanUsername(f) == uKey)) localAcc.Friends.Add(uname);
                                    localAcc.PeerIps[uKey] = ip;
                                    if (!string.IsNullOrEmpty(peer.DisplayName)) localAcc.PeerDisplayNames[uKey] = peer.DisplayName;
                                    changed = true;
                                }
                            }
                            if (changed) Save();
                        }
                    }
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        // ---- Embedded Zero-Admin HTTP/JSON Hub Server (TCP 7778) ----
        public void StartHub(int port = DefaultHubPort)
        {
            if (_running) return;
            try
            {
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                DisableHandleInherit(_listener.Server);
                _running = true;
                HubStatusText = "Radmin P2P активен (:" + port + ")";
                _listenThread = new Thread(AcceptLoop) { IsBackground = true, Name = "SocialHub" };
                _listenThread.Start();

                try
                {
                    _udpRecv = new UdpClient();
                    _udpRecv.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    _udpRecv.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryUdpPort));
                    DisableHandleInherit(_udpRecv.Client);
                    _udpThread = new Thread(UdpListenLoop) { IsBackground = true, Name = "RadminDiscovery" };
                    _udpThread.Start();
                }
                catch { }
            }
            catch (Exception ex)
            {
                _running = false;
                HubStatusText = "Порт " + port + " занят (" + ex.Message + ")";
            }
        }

        public void StopHub()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
            try { if (_udpRecv != null) _udpRecv.Close(); } catch { }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                }
                catch { if (!_running) break; }
            }
        }

        private void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 4000;
                    client.SendTimeout = 4000;
                    var stream = client.GetStream();
                    byte[] buf = new byte[16384];
                    int read = stream.Read(buf, 0, buf.Length);
                    if (read <= 0) return;
                    string req = Encoding.UTF8.GetString(buf, 0, read);
                    int headerEnd = req.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    if (headerEnd < 0) return;
                    string headerPart = req.Substring(0, headerEnd);
                    string body = req.Substring(headerEnd + 4);
                    string firstLine = headerPart.Split('\n')[0].Trim();
                    string[] parts = firstLine.Split(' ');
                    string path = parts.Length > 1 ? parts[1] : "/";

                    int contentLen = 0;
                    bool expectContinue = false;
                    foreach (string hl in headerPart.Split('\n'))
                    {
                        if (hl.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(hl.Substring(15).Trim(), out contentLen);
                        else if (hl.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                            expectContinue = true;
                    }
                    if(contentLen<0 || contentLen>8*1024*1024)return;
                    if(contentLen>0){
                        int offset=Encoding.UTF8.GetByteCount(req.Substring(0,headerEnd+4));
                        var bytes=new byte[contentLen];
                        int have=Math.Min(contentLen,read-offset);
                        if(have<0)return;
                        Buffer.BlockCopy(buf,offset,bytes,0,have);
                        if(expectContinue&&have<contentLen){
                            byte[] cont=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                            stream.Write(cont,0,cont.Length);
                        }
                        while(have<contentLen){
                            int n=stream.Read(bytes,have,contentLen-have);
                            if(n<=0)return;
                            have+=n;
                        }
                        body=Encoding.UTF8.GetString(bytes);
                    }
                    if(Routes211(client,path,body))return;
                    if (path == "/api/update/launcher.exe")
                    {
                        if (!string.IsNullOrEmpty(ExePath) && File.Exists(ExePath))
                        {
                            byte[] exeBytes = File.ReadAllBytes(ExePath);
                            string hdr = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + exeBytes.Length + "\r\nConnection: close\r\n\r\n";
                            byte[] hb = Encoding.ASCII.GetBytes(hdr);
                            stream.Write(hb, 0, hb.Length);
                            stream.Write(exeBytes, 0, exeBytes.Length);
                        }
                        else
                        {
                            byte[] nb = Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                            stream.Write(nb, 0, nb.Length);
                        }
                        return;
                    }
                    if (path == "/api/update/info")
                    {
                        long sz = (!string.IsNullOrEmpty(ExePath) && File.Exists(ExePath)) ? new FileInfo(ExePath).Length : 0;
                        var infoObj = new Dictionary<string, object>
                        {
                            { "ok", true },
                            { "version", AppVersion },
                            { "size", sz },
                            { "sha256", GetExeSha256() }
                        };
                        byte[] ib = Encoding.UTF8.GetBytes(_json.Serialize(infoObj));
                        byte[] hb = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + ib.Length + "\r\nConnection: close\r\n\r\n");
                        stream.Write(hb, 0, hb.Length);
                        stream.Write(ib, 0, ib.Length);
                        return;
                    }

                    var payload = string.IsNullOrWhiteSpace(body)
                        ? new Dictionary<string, object>()
                        : (_json.Deserialize<Dictionary<string, object>>(body) ?? new Dictionary<string, object>());

                    Func<string, string> g = k => payload.ContainsKey(k) && payload[k] != null ? payload[k].ToString() : "";
                    if (path == "/api/avatar")
                    {
                        string u = g("username");
                        string av = "", ah = "";
                        lock (_lock)
                        {
                            var acc = FindUser(u);
                            if (acc != null) { av = acc.AvatarBase64 ?? ""; ah = acc.AvatarHash ?? ""; }
                        }
                        byte[] avBytes = Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "ok", true }, { "avatarBase64", av }, { "avatarHash", ah } }));
                        byte[] avHdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + avBytes.Length + "\r\nConnection: close\r\n\r\n");
                        stream.Write(avHdr, 0, avHdr.Length);
                        stream.Write(avBytes, 0, avBytes.Length);
                        return;
                    }
                    SocialStateResponse resp;
                    if (path == "/api/register")
                        resp = RegisterLocal(g("username"), g("displayName"), g("password"));
                    else if (path == "/api/login")
                        resp = LoginLocal(g("username"), g("password"));
                    else if (path == "/api/profile/update")
                    {
                        bool updAv = payload.ContainsKey("updateAvatar") && payload["updateAvatar"] is bool && (bool)payload["updateAvatar"];
                        resp = UpdateProfileLocal(g("username"), g("password"), g("displayName"), g("profileTheme"), g("profileBio"), g("avatarBase64"), updAv);
                    }
                    else if (path == "/api/heartbeat")
                        resp = HeartbeatLocal(g("username"), g("password"), g("status"), g("hostAddress"), g("hostServerName"));
                    else if (path == "/api/friend")
                        resp = FriendActionLocal(g("username"), g("password"), g("action"), g("target"));
                    else if (path == "/api/p2p/invite")
                    {
                        HandleIncomingInvite(g("fromUsername"), g("fromDisplayName"), g("targetUsername"), g("hostAddress"), g("serverName"), g("password"));
                        resp = new SocialStateResponse { Ok = true };
                    }
                    else if (path.StartsWith("/api/p2p/friend-"))
                    {
                        string remoteIp = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                        string fromIp = string.IsNullOrWhiteSpace(g("fromIp")) || g("fromIp") == "127.0.0.1" ? remoteIp : g("fromIp");
                        resp = HandleIncomingP2P(path, g("fromUsername"), g("fromDisplayName"), fromIp, g("targetUsername"));
                    }
                    else
                        resp = new SocialStateResponse { Ok = true, Error = "ReVIved Radmin P2P Hub" };

                    byte[] respBytes = Encoding.UTF8.GetBytes(_json.Serialize(resp));
                    string http = "HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + respBytes.Length + "\r\nConnection: close\r\n\r\n";
                    byte[] headBytes = Encoding.ASCII.GetBytes(http);
                    stream.Write(headBytes, 0, headBytes.Length);
                    stream.Write(respBytes, 0, respBytes.Length);
                }
                catch { }
            }
        }

        public SocialStateResponse CallRemote(string hubHost, string endpoint, Dictionary<string, object> payload)
        {
            try
            {
                string host = hubHost.Trim();
                int port = DefaultHubPort;
                if (host.Contains(":"))
                {
                    var sp = host.Split(':');
                    host = sp[0];
                    int.TryParse(sp[1], out port);
                }
                ServicePointManager.Expect100Continue = false;
                string url = "http://" + host + ":" + port + endpoint;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = 2000;
                req.ReadWriteTimeout = 2000;
                req.Proxy = null;
                req.KeepAlive = false;
                byte[] postBytes = Encoding.UTF8.GetBytes(_json.Serialize(payload));
                req.ContentLength = postBytes.Length;
                using (var reqStream = req.GetRequestStream())
                {
                    reqStream.Write(postBytes, 0, postBytes.Length);
                }
                using (var httpResp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(httpResp.GetResponseStream(), Encoding.UTF8))
                {
                    string raw = reader.ReadToEnd();
                    return _json.Deserialize<SocialStateResponse>(raw) ?? new SocialStateResponse { Ok = false, Error = "Пустой ответ хаба." };
                }
            }
            catch (Exception ex)
            {
                return new SocialStateResponse { Ok = false, Error = "Нет связи с " + hubHost + " (" + ex.Message + ")" };
            }
        }
    }
}
