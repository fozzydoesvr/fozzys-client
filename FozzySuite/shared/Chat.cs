using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    // Reads Twitch and YouTube live chat. Utility Menu and Desktop Casting share one connection.
    internal static class Chat
    {
        public static readonly Opt<string> Channel = new Opt<string>("chat.twitch", ""), Video = new Opt<string>("chat.youtube", "");
        public static readonly Opt<bool> TwitchOn = new Opt<bool>("chat.twitch.on", false), YouTubeOn = new Opt<bool>("chat.youtube.on", false);
        // One message: where it came from, who wrote it, their color, the text, and when it arrived.
        public static List<object[]> Lines { get { var l = Bus.Get<List<object[]>>("chat.lines"); if (l == null) Bus.Set("chat.lines", l = new List<object[]>()); return l; } }
        public static string TwitchState { get { return Bus.Get<string>("chat.twitch.state") ?? "Off"; } }
        public static string YouTubeState { get { return Bus.Get<string>("chat.youtube.state") ?? "Off"; } }
        static readonly string[] shades = { "#FF7F7F", "#7FC8FF", "#9BE07F", "#FFD27F", "#D79BFF", "#7FFFE1", "#FF9BD2" };

        static bool mine; static Thread thread; static volatile string joined; static volatile TcpClient socket; static volatile bool quit; static float nextTry, nextYt; static string ytChat, ytVideo, ytPage; static bool ytBusy;

        public static void Tick(string id)
        {
            if (!mine) { if (Bus.All.ContainsKey("chat.owner")) return; Bus.Set("chat.owner", id); mine = true; Application.quitting += () => { quit = true; Close(); }; }
            string want = TwitchOn.V ? CleanChannel(Channel.V) : "";
            if (want != (joined ?? "")) { Close(); joined = want.Length == 0 ? null : want; nextTry = 0; Bus.Set("chat.twitch.state", joined == null ? null : "Connecting"); }
            if (joined != null && thread == null && Time.unscaledTime > nextTry) { nextTry = Time.unscaledTime + 8f; string c = joined; thread = new Thread(() => Listen(c)) { IsBackground = true, Name = "Fozzy chat" }; thread.Start(); }
            YouTube();
        }
        public static string CleanChannel(string s) { s = (s ?? "").Trim().TrimEnd('/').ToLowerInvariant(); int i = s.LastIndexOf('/'); if (i >= 0) s = s.Substring(i + 1); var b = new StringBuilder(); foreach (char c in s) if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_') b.Append(c); return b.ToString(); }
        static void Close() { var s = socket; socket = null; if (s != null) try { s.Close(); } catch (Exception) { } }
        static void State(string key, string s) { Suite.Main(() => Bus.Set(key, s)); }

        static void Listen(string channel)
        {
            string end = "Reconnecting";
            try
            {
                using (var c = new TcpClient())
                {
                    socket = c; c.Connect("irc.chat.twitch.tv", 6697);
                    using (var tls = new SslStream(c.GetStream()))
                    {
                        tls.AuthenticateAsClient("irc.chat.twitch.tv"); c.ReceiveTimeout = 360000;
                        using (var r = new StreamReader(tls, Encoding.UTF8)) using (var w = new StreamWriter(tls, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true })
                        {
                            // Twitch lets anyone read chat with a guest name, so no login is stored.
                            w.WriteLine("CAP REQ :twitch.tv/tags"); w.WriteLine("NICK justinfan" + new System.Random().Next(10000, 99999)); w.WriteLine("JOIN #" + channel);
                            string line;
                            while (!quit && joined == channel && (line = r.ReadLine()) != null)
                            {
                                if (line.StartsWith("PING")) { w.WriteLine("PONG" + line.Substring(4)); continue; }
                                if (line.Contains(" 366 ")) { State("chat.twitch.state", "Connected to " + channel); continue; }
                                var m = Parse(line); if (m != null) Suite.Main(() => Add("Twitch", m[0], m[1], m[2]));
                            }
                        }
                    }
                }
            }
            catch (Exception e) { end = joined == channel ? "No connection: " + Suite.Safe(e.Message, 40) : "Off"; }
            if (joined == channel) State("chat.twitch.state", end);
            Suite.Main(() => thread = null);
        }

        internal static string[] Parse(string line)
        {
            string tags = "", name = null, color = null; if (line.StartsWith("@")) { int s = line.IndexOf(' '); if (s < 0) return null; tags = line.Substring(1, s - 1); line = line.Substring(s + 1); }
            int at = line.IndexOf(" PRIVMSG #"); if (at < 0 || !line.StartsWith(":")) return null; int text = line.IndexOf(" :", at); if (text < 0) return null;
            foreach (var t in tags.Split(';')) { if (t.StartsWith("display-name=")) name = t.Substring(13); else if (t.StartsWith("color=")) color = t.Substring(6); }
            if (string.IsNullOrEmpty(name)) name = line.Substring(1, Math.Max(0, line.IndexOf('!') - 1));
            string say = line.Substring(text + 2); if (say.StartsWith("\u0001ACTION ")) say = say.Substring(8).TrimEnd('\u0001');
            return new[] { name, color, say };
        }

        internal static void Add(string from, string name, string color, string text)
        {
            if (string.IsNullOrEmpty(color)) { int h = 0; foreach (char c in name) h = h * 31 + c; color = shades[(h & 0x7fffffff) % shades.Length]; }
            var l = Lines; l.Add(new object[] { from, Suite.Safe(name, 18), color, Suite.Safe(text, 160), Time.unscaledTime }); if (l.Count > 80) l.RemoveAt(0);
        }

        public static string VideoId(string s) { s = (s ?? "").Trim(); foreach (var mark in new[] { "v=", "youtu.be/", "/live/", "/embed/" }) { int i = s.IndexOf(mark, StringComparison.Ordinal); if (i >= 0) { s = s.Substring(i + mark.Length); break; } } int cut = s.IndexOfAny(new[] { '&', '?', '/', '#' }); return cut >= 0 ? s.Substring(0, cut) : s; }

        static void YouTube()
        {
            string id = VideoId(Video.V), key = Suite.Get("secret.youtube");
            if (!YouTubeOn.V) { if (ytVideo != null) { ytVideo = ytChat = ytPage = null; Bus.Set("chat.youtube.state", null); } return; }
            if (id.Length == 0 || key.Length == 0) { Bus.Set("chat.youtube.state", id.Length == 0 ? "Needs a video link" : "Needs an API key"); return; }
            if (id != ytVideo) { ytVideo = id; ytChat = ytPage = null; nextYt = 0; Bus.Set("chat.youtube.state", "Connecting"); }
            if (ytBusy || Time.unscaledTime < nextYt) return;
            ytBusy = true; string at = "https://www.googleapis.com/youtube/v3/";
            if (ytChat == null) Net.Get(at + "videos?part=liveStreamingDetails&id=" + Uri.EscapeDataString(id), (s, code, bad) =>
            {
                ytBusy = false; nextYt = Time.unscaledTime + 30f; if (bad != null) { Wrong(s, code, bad); return; }
                var items = (JArray)JObject.Parse(s)["items"]; ytChat = items == null || items.Count == 0 ? null : (string)items[0].SelectToken("liveStreamingDetails.activeLiveChatId");
                if (ytChat == null) Bus.Set("chat.youtube.state", "That video is not live"); else { nextYt = 0; Bus.Set("chat.youtube.state", "Connected"); }
            }, "X-Goog-Api-Key", key);
            else
            {
                bool first = ytPage == null;
                Net.Get(at + "liveChat/messages?part=snippet,authorDetails&maxResults=200&liveChatId=" + Uri.EscapeDataString(ytChat) + (first ? "" : "&pageToken=" + Uri.EscapeDataString(ytPage)), (s, code, bad) =>
                {
                    ytBusy = false; if (bad != null) { nextYt = Time.unscaledTime + 30f; ytChat = null; Wrong(s, code, bad); return; }
                    var o = JObject.Parse(s); ytPage = (string)o["nextPageToken"]; nextYt = Time.unscaledTime + Mathf.Max(4f, ((float?)o["pollingIntervalMillis"] ?? 5000f) / 1000f);
                    var items = (JArray)o["items"]; int from = first ? Math.Max(0, items.Count - 8) : 0;
                    for (int i = from; i < items.Count; i++) { string t = (string)items[i].SelectToken("snippet.displayMessage"); if (!string.IsNullOrEmpty(t)) Add("YouTube", (string)items[i].SelectToken("authorDetails.displayName") ?? "Someone", null, t); }
                }, "X-Goog-Api-Key", key);
            }
        }
        static void Wrong(string s, long code, string bad) { string why = bad; try { why = (string)JObject.Parse(s).SelectToken("error.message") ?? bad; } catch (Exception) { } Bus.Set("chat.youtube.state", code == 403 ? "Refused: quota or key" : code == 400 ? "The API key is wrong" : Suite.Safe(why, 40)); }

        public static void SetupPage(Page p)
        {
            p.Heading = "Chat setup"; p.Note("Twitch: " + TwitchState + "\nYouTube: " + YouTubeState, 1);
            p.Toggle("Twitch chat", TwitchOn); p.Ask("Twitch channel", Channel.V.Length == 0 ? "Not set" : Channel.V, "Twitch channel name", Channel.V, s => { Channel.V = CleanChannel(s); if (Channel.V.Length > 0) TwitchOn.V = true; });
            p.Toggle("YouTube chat", YouTubeOn); p.Ask("YouTube video", Video.V.Length == 0 ? "Not set" : Video.V, "Live video link or id", Video.V, s => Video.V = VideoId(s));
            p.Ask("YouTube API key", Suite.Get("secret.youtube").Length == 0 ? "Not set" : "Saved", "Your YouTube Data API key", "", s => { if (s.Length > 0) Suite.Put("secret.youtube", s); }, true);
            p.Button("Clear messages", Lines.Count.ToString(), () => Lines.Clear());
        }
        public static void ReadPage(Page p)
        {
            p.Heading = "Live chat"; var b = new StringBuilder(); var l = Lines; for (int i = Mathf.Max(0, l.Count - 6); i < l.Count; i++) { string t = (string)l[i][3]; if (t.Length > 46) t = t.Substring(0, 46) + ".."; b.Append("<color=" + SafeColor((string)l[i][2]) + ">").Append(l[i][1]).Append("</color> ").Append(t).Append('\n'); }
            p.Note(l.Count == 0 ? "No messages yet" : b.ToString().TrimEnd(), 5);
        }
        public static string SafeColor(string s) { Color c; return ColorUtility.TryParseHtmlString(s, out c) ? Ui.Hex(c) : "#FFFFFF"; }
    }
}
