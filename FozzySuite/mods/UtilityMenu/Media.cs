using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using Photon.Voice.Unity;
using UnityEngine;
using UnityEngine.Networking;

namespace Fozzy
{
    // Plays your own sound files. Other players only hear them when you turn that on.
    internal sealed class SoundBoard
    {
        readonly Opt<float> volume = new Opt<float>("sound.volume", 0.7f); readonly Opt<bool> share = new Opt<bool>("sound.share", false), loop = new Opt<bool>("sound.loop", false);
        readonly List<string> files = new List<string>(); readonly Dictionary<string, AudioClip> loaded = new Dictionary<string, AudioClip>(); readonly AudioSource source; float nextScan, backAt; Recorder lent; string playing = "";
        static string Folder { get { return Suite.Dir("sounds"); } }

        public SoundBoard() { var go = new GameObject("FozzySounds"); UnityEngine.Object.DontDestroyOnLoad(go); source = go.AddComponent<AudioSource>(); source.spatialBlend = 0; source.playOnAwake = false; Rescan(); }
        public void Rescan() { files.Clear(); foreach (var f in Directory.GetFiles(Folder)) { string x = Path.GetExtension(f).ToLowerInvariant(); if (x == ".mp3" || x == ".wav" || x == ".ogg") files.Add(Path.GetFileName(f)); } files.Sort(StringComparer.OrdinalIgnoreCase); nextScan = Time.unscaledTime + 5f; }

        public void Play(string file)
        {
            AudioClip c; if (loaded.TryGetValue(file, out c) && c != null) { Start(file, c); return; }
            string path = Path.Combine(Folder, file); if (!File.Exists(path)) { Suite.Say("That file is gone", Ui.Yellow); Rescan(); return; }
            if (new FileInfo(path).Length > 30000000) { Suite.Say("Sound files can be 30 MB at most", Ui.Yellow); return; }
            string x = Path.GetExtension(file).ToLowerInvariant(); var kind = x == ".mp3" ? AudioType.MPEG : x == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV;
            var r = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, kind);
            r.SendWebRequest().completed += _ =>
            {
                try { if (r.result != UnityWebRequest.Result.Success) { Suite.Say("Could not open " + Suite.Safe(file, 24), Ui.Red); return; } var clip = DownloadHandlerAudioClip.GetContent(r); if (clip == null || clip.samples == 0) { Suite.Say("That file has no sound in it", Ui.Red); return; } clip.name = file; if (loaded.Count >= 12) { foreach (var k in new List<string>(loaded.Keys)) if (k != playing) { UnityEngine.Object.Destroy(loaded[k]); loaded.Remove(k); break; } } loaded[file] = clip; Start(file, clip); }
                finally { r.Dispose(); }
            };
        }
        void Start(string file, AudioClip c)
        {
            source.clip = c; source.volume = volume.V; source.loop = loop.V; source.Play(); playing = file; if (!share.V) return;
            var r = GorillaTagger.Instance.myRecorder; if (r == null || !People.Room) { Suite.Say("Others hear it once you are in a room"); return; }
            // Voice chat sends the file for a moment instead of the microphone, then goes back.
            r.SourceType = Recorder.InputSourceType.AudioClip; r.AudioClip = c; r.LoopAudioClip = loop.V; r.RestartRecording(true); lent = r; backAt = loop.V ? float.MaxValue : Time.unscaledTime + c.length + 0.2f;
        }
        void GiveBack() { if (lent != null) { lent.SourceType = Recorder.InputSourceType.Microphone; lent.AudioClip = null; lent.RestartRecording(true); } lent = null; }
        public void StopAll() { source.Stop(); playing = ""; GiveBack(); }
        public void Tick() { source.volume = volume.V; if (lent != null && (Time.unscaledTime > backAt || !People.Room)) GiveBack(); if (playing.Length > 0 && !source.isPlaying) playing = ""; }
        public void Draw(Page p)
        {
            if (Time.unscaledTime > nextScan) Rescan(); p.Heading = "Soundboard";
            if (files.Count == 0) p.Note("Put mp3, wav or ogg files in the\nsounds folder, then come back", 2);
            p.Danger("Stop", playing.Length == 0 ? "Nothing playing" : Suite.Safe(playing, 18), StopAll);
            foreach (var f in files) { string n = f; p.Lit(Suite.Safe(Path.GetFileNameWithoutExtension(f), 26), "", playing == f, () => Play(n)); }
            p.Slider("Volume", volume, 0, 1, 0.05f, "0.00"); p.Toggle("Repeat", loop); p.Toggle("Other players hear it", share); p.Button("Open sounds folder", "", () => Suite.OpenFolder(Folder));
        }
    }

    // Spotify through its official web API. Signing in happens in your own browser, never in the game.
    internal sealed class Spotify
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        const int Port = 5588; static readonly string Back = "http://127.0.0.1:" + Port + "/callback";
        readonly Opt<string> client = new Opt<string>("spotify.client", ""); string token, song = "", artist = "", state = ""; bool playing, busy; float expires, nextLook, volume = 50; TcpListener door; string verifier, check; JArray found; float nextSay;
        bool Linked { get { return Suite.Get("secret.spotify").Length > 0; } }

        static void Media(byte key) { keybd_event(key, 0, 1, UIntPtr.Zero); keybd_event(key, 0, 3, UIntPtr.Zero); }
        static string Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        static string Rand(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return Url(b); }
        internal static string Challenge(string v) { using (var s = SHA256.Create()) return Url(s.ComputeHash(Encoding.ASCII.GetBytes(v))); }

        void SignIn()
        {
            if (client.V.Length == 0) { Suite.Say("Add your Spotify Client ID first", Ui.Yellow); return; }
            Close(); verifier = Rand(64); check = Rand(16); string want = check;
            try { door = new TcpListener(IPAddress.Loopback, Port); door.Start(); } catch (Exception e) { door = null; Suite.Say("Port " + Port + " is in use\n" + Suite.Safe(e.Message, 40), Ui.Red); return; }
            var d = door; new Thread(() => Wait(d, want)) { IsBackground = true }.Start();
            Application.OpenURL("https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(client.V) + "&redirect_uri=" + Uri.EscapeDataString(Back) + "&code_challenge_method=S256&code_challenge=" + Challenge(verifier) + "&state=" + check + "&scope=" + Uri.EscapeDataString("user-read-playback-state user-modify-playback-state user-read-currently-playing"));
            state = "Finish signing in with your browser";
        }
        void Wait(TcpListener d, string want)
        {
            try
            {
                while (true)
                    using (var c = d.AcceptTcpClient())
                    {
                        c.ReceiveTimeout = 5000; var s = c.GetStream(); var r = new StreamReader(s); string line = r.ReadLine() ?? ""; string code = null, got = null, path = line.Split(' ').Length > 1 ? line.Split(' ')[1] : ""; int q = path.IndexOf('?');
                        if (path.StartsWith("/callback") && q > 0) foreach (var kv in path.Substring(q + 1).Split('&')) { int e = kv.IndexOf('='); if (e < 0) continue; if (kv.StartsWith("code=")) code = Uri.UnescapeDataString(kv.Substring(e + 1)); if (kv.StartsWith("state=")) got = Uri.UnescapeDataString(kv.Substring(e + 1)); }
                        bool ok = code != null && got == want; var body = Encoding.UTF8.GetBytes(ok ? "<h2>Done. You can go back to Gorilla Tag.</h2>" : "<h2>That sign in did not work. Try again from the menu.</h2>");
                        var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ok ? "200 OK" : "400 Bad Request") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n"); s.Write(h, 0, h.Length); s.Write(body, 0, body.Length);
                        if (ok) { Suite.Main(() => { Close(); Trade("grant_type=authorization_code&code=" + Uri.EscapeDataString(code) + "&redirect_uri=" + Uri.EscapeDataString(Back) + "&code_verifier=" + verifier); }); return; }
                    }
            }
            catch (Exception) { }
        }
        public void Close() { var d = door; door = null; if (d != null) try { d.Stop(); } catch (Exception) { } }
        void Trade(string form)
        {
            busy = true; Net.Send("POST", "https://accounts.spotify.com/api/token", form + "&client_id=" + Uri.EscapeDataString(client.V), "application/x-www-form-urlencoded", (s, code, bad) =>
            {
                busy = false; if (bad != null) { state = "Spotify said no, sign in again"; if (code == 400) Suite.Put("secret.spotify", null); nextLook = Time.unscaledTime + 30; return; }
                var o = JObject.Parse(s); token = (string)o["access_token"]; expires = Time.unscaledTime + ((float?)o["expires_in"] ?? 3600) - 60; string again = (string)o["refresh_token"]; if (!string.IsNullOrEmpty(again)) Suite.Put("secret.spotify", again); state = "Connected"; nextLook = 0;
            });
        }
        void Call(string method, string path, Action<string, long, string> done)
        {
            if (token == null) { Suite.Say("Spotify is not connected yet", Ui.Yellow); return; }
            Net.Send(method, "https://api.spotify.com/v1/" + path, method == "GET" ? null : "", null, (s, code, bad) => { if (bad != null) { state = code == 401 ? "Signing in again" : code == 403 ? "Spotify Premium is needed for this" : code == 404 ? "Open Spotify and press play once" : code == 429 ? "Too many requests, wait a bit" : "Spotify: " + bad; if (code == 401) token = null; if (method != "GET" && Time.unscaledTime > nextSay) { nextSay = Time.unscaledTime + 3; Suite.Say(state, Ui.Yellow); } } done(s, code, bad); }, "Authorization", "Bearer " + token);
        }
        void Do(string method, string path) { Call(method, path, (s, c, b) => nextLook = Time.unscaledTime + 0.5f); }
        public void Tick()
        {
            if (!Linked || busy || client.V.Length == 0 || Time.unscaledTime < nextLook) return; nextLook = Time.unscaledTime + 5f;
            if (token == null || Time.unscaledTime > expires) { Trade("grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(Suite.Get("secret.spotify"))); return; }
            Call("GET", "me/player", (s, code, bad) => { if (bad != null) return; if (string.IsNullOrEmpty(s)) { song = ""; state = "Nothing is playing"; return; } var o = JObject.Parse(s); playing = (bool?)o["is_playing"] ?? false; volume = (float?)o.SelectToken("device.volume_percent") ?? volume; song = (string)o.SelectToken("item.name") ?? ""; artist = (string)o.SelectToken("item.artists[0].name") ?? ""; state = "Connected"; });
        }
        public void Draw(Page p)
        {
            p.Heading = "Music";
            if (!Linked) { p.Note("These work with any music app.\nLink Spotify for song names and search", 2); p.Button("Play or pause", "", () => Media(0xB3)); p.Button("Next song", "", () => Media(0xB0)); p.Button("Previous song", "", () => Media(0xB1)); p.Button("Volume up", "", () => Media(0xAF)); p.Button("Volume down", "", () => Media(0xAE)); p.Go("Link Spotify", "", "Spotify setup"); return; }
            p.Note(song.Length == 0 ? state : Suite.Safe(song, 34) + "\n" + Suite.Safe(artist, 34), 2); p.Button(playing ? "Pause" : "Play", "", () => { Do("PUT", playing ? "me/player/pause" : "me/player/play"); playing = !playing; }); p.Button("Next song", "", () => Do("POST", "me/player/next")); p.Button("Previous song", "", () => Do("POST", "me/player/previous"));
            p.Slider("Volume", volume, 0, 100, 5, "0", v => { volume = v; if (Time.unscaledTime > nextSend) { nextSend = Time.unscaledTime + 0.3f; Do("PUT", "me/player/volume?volume_percent=" + (int)v); } });
            p.Ask("Search songs", "", "Song or artist", "", s => { if (s.Length == 0) return; Call("GET", "search?type=track&limit=10&q=" + Uri.EscapeDataString(s), (r, c, b) => { if (b == null) { found = (JArray)JObject.Parse(r).SelectToken("tracks.items"); } }); Suite.Go("Search songs"); }); p.Go("Spotify setup", state, "Spotify setup");
        }
        float nextSend;
        public void Results(Page p) { p.Heading = "Songs"; if (found == null || found.Count == 0) p.Note("Searching, or nothing found", 1); else foreach (var t in found) { string uri = (string)t["uri"]; p.Button(Suite.Safe((string)t["name"], 26), Suite.Safe((string)t.SelectToken("artists[0].name"), 16), () => { Do("POST", "me/player/queue?uri=" + Uri.EscapeDataString(uri)); Suite.Say("Added to your queue", Ui.Green); }); } p.Go("Back", "", "Music"); }
        public void Setup(Page p)
        {
            p.Heading = "Link Spotify"; p.Note("1. Make a free app at developer.spotify.com\n2. Add this redirect address to it:\n" + Back + "\n3. Paste its Client ID here", 3);
            p.Ask("Client ID", client.V.Length == 0 ? "Not set" : "Saved", "Spotify Client ID", client.V, s => client.V = s); p.Button("Sign in with browser", state, SignIn); p.Button("Copy redirect address", "", () => { GUIUtility.systemCopyBuffer = Back; Suite.Say("Copied", Ui.Green); }); if (Linked) p.Danger("Unlink Spotify", "", () => { Suite.Put("secret.spotify", null); token = null; song = ""; state = ""; });
        }
    }
}
