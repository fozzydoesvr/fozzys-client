using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fozzy
{
    // Keeps score by watching the game. It never changes the match.
    internal sealed class Referee
    {
        public sealed class Card { public string Name; public Color Color; public int Tags, Wins; public float Alive, Best; public bool Out; }
        public readonly Dictionary<string, Card> Cards = new Dictionary<string, Card>(); public readonly List<string> Log = new List<string>(); public readonly Opt<float> Minutes = new Opt<float>("cast.ref.minutes", 5); public readonly Opt<int> Rounds = new Opt<int>("cast.ref.rounds", 3); public readonly Opt<bool> AutoRound = new Opt<bool>("cast.ref.auto", true);
        public bool Running, Paused; public int Round; public float Clock, RoundTime; bool live; int safe; string lastSafe;
        static string Id(VRRig r) { return r == People.Me ? "me" : r.Creator != null ? r.Creator.UserId ?? People.Name(r) : "me"; }
        public Card Of(VRRig r) { Card c; string id = Id(r); if (!Cards.TryGetValue(id, out c)) Cards[id] = c = new Card(); c.Name = People.Name(r); c.Color = r.playerColor; return c; }
        public Referee() { Tags.Happened += t => { if (t.ByRig != null) Of(t.ByRig).Tags++; if (Running) Note(t.By + " tagged " + t.On); }; }
        void Note(string s) { Log.Add(Time(Clock) + "  " + s); if (Log.Count > 200) Log.RemoveAt(0); }
        public static string Time(float s) { int n = Mathf.Max(0, (int)s); return n / 60 + ":" + (n % 60).ToString("00"); }
        public void Start() { Cards.Clear(); Log.Clear(); Running = true; Paused = false; Round = 1; Clock = RoundTime = 0; live = false; Note("Match started"); Suite.Say("Match started", Ui.Green); }
        public void Stop(string why) { if (!Running) return; Running = false; var b = Best(); Note(why); if (b != null) Note("Winner: " + b.Name); Suite.Say(b == null ? why : b.Name + " wins the match", Ui.Green); }
        public void NextRound() { if (!Running) return; if (Round >= Rounds.V) { Stop("Last round finished"); return; } Round++; RoundTime = 0; live = false; foreach (var c in Cards.Values) { c.Alive = 0; c.Out = false; } Note("Round " + Round); }
        public Card Best() { Card b = null; foreach (var c in Cards.Values) if (b == null || Score(c) > Score(b)) b = c; return b; }
        public static float Score(Card c) { return c.Wins * 1000 + c.Tags * 10 + c.Best * 0.1f; }
        public List<Card> Ranked() { var l = new List<Card>(Cards.Values); l.Sort((a, b) => Score(b).CompareTo(Score(a))); return l; }
        public void Tick(float dt)
        {
            foreach (var r in People.All) Of(r); if (!Running && Log.Count == 0 && Cards.Count > People.All.Count) { var here = new HashSet<string>(); foreach (var r in People.All) here.Add(Id(r)); foreach (var k in new List<string>(Cards.Keys)) if (!here.Contains(k)) Cards.Remove(k); } if (!Running || Paused) return; Clock += dt; RoundTime += dt; int now = 0, all = 0; string last = null;
            foreach (var r in People.All) { var c = Of(r); all++; bool it = People.It(r); if (!it) { now++; last = Id(r); c.Alive += dt; c.Best = Mathf.Max(c.Best, c.Alive); } c.Out = it; }
            if (all > 1 && now < all && now > 0) { live = true; lastSafe = last; }
            if (live && now == 0 && all > 1) { live = false; Card w; if (lastSafe != null && Cards.TryGetValue(lastSafe, out w)) { w.Wins++; Note("Round " + Round + " to " + w.Name + " after " + Time(RoundTime)); Suite.Say("Round to " + w.Name, Ui.Green); } if (AutoRound.V) NextRound(); }
            safe = now; if (Running && Clock > Minutes.V * 60) Stop("Time is up");
        }
        public int Safe { get { return safe; } }
        public string Save() { string f = Path.Combine(Suite.Dir("matches"), "match " + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".txt"); var l = new List<string> { "Player, round wins, tags, best survival" }; foreach (var c in Ranked()) l.Add(c.Name + ", " + c.Wins + ", " + c.Tags + ", " + Time(c.Best)); l.Add(""); l.AddRange(Log); File.WriteAllLines(f, l); return f; }
    }

    internal sealed class Widget
    {
        public readonly string Key, Title; public readonly float W, H; public readonly Opt<bool> On; public readonly Opt<float> X, Y, Size, Alpha; public readonly Action<Rect, float> Draw;
        public Widget(string key, string title, float w, float h, float x, float y, bool on, Action<Rect, float> draw) { Key = key; Title = title; W = w; H = h; Draw = draw; string at = "cast.hud." + key + "."; On = new Opt<bool>(at + "on", on); X = new Opt<float>(at + "x", x); Y = new Opt<float>(at + "y", y); Size = new Opt<float>(at + "size", 1); Alpha = new Opt<float>(at + "alpha", 0.85f); }
        public Rect Box { get { float w = W * Size.V, h = H * Size.V; return new Rect(Mathf.Clamp(X.V * Desk.Wide, 0, Mathf.Max(0, Desk.Wide - w)), Mathf.Clamp(Y.V * Desk.Tall, 0, Mathf.Max(0, Desk.Tall - h)), w, h); } }
        public void Reset() { foreach (var k in new[] { "x", "y", "size", "alpha" }) Suite.Put("cast.hud." + Key + "." + k, null); }
    }

    internal sealed class Hud : MonoBehaviour
    {
        public Eye Eye; public Shots Shots; public Referee Ref; public readonly List<Widget> All = new List<Widget>(); public bool Hidden, Edit; public readonly Opt<bool> InVideo = new Opt<bool>("cast.hud.invideo", true), Names = new Opt<bool>("cast.names", true); public readonly Opt<string> Text = new Opt<string>("cast.text", "FOZZY CAST"), Under = new Opt<string>("cast.under", ""), Image = new Opt<string>("cast.image", "");
        public readonly Opt<float> MapSize = new Opt<float>("cast.map.size", 18); Camera map; RenderTexture mapPic; float nextMap; Widget moving; Vector2 grab; string shownImage; Texture2D image; float fps = 60;


        public void Fill()
        {
            Action<string, string, float, float, float, float, bool, Action<Rect, float>> add = (k, t, w, h, x, y, on, d) => All.Add(new Widget(k, t, w, h, x, y, on, d));
            add("title", "Title banner", 420, 62, 0.37f, 0.02f, false, Banner); add("score", "Scoreboard", 300, 330, 0.01f, 0.08f, true, Scoreboard); add("top", "Leaderboard", 260, 200, 0.82f, 0.08f, false, Leaderboard); add("feed", "Tag feed", 300, 150, 0.80f, 0.36f, true, Feed); add("map", "Minimap", 220, 220, 0.85f, 0.70f, false, Map); add("chat", "Live chat", 330, 250, 0.01f, 0.62f, false, ChatBox); add("match", "Match clock", 250, 74, 0.42f, 0.90f, false, Match); add("fps", "FPS counter", 100, 34, 0.93f, 0.01f, true, Fps); add("mic", "Mic indicator", 200, 40, 0.42f, 0.84f, true, Mic); add("who", "Watching now", 300, 58, 0.40f, 0.12f, true, Who);
        }

        void Head(Rect r, float a, string s) { Desk.Round(r, new Color(0.05f, 0.05f, 0.065f, 0.82f * a), 10); Desk.Round(new Rect(r.x, r.y, r.width, 4), Alpha(Ui.Accent, a), 2); Desk.Say(new Rect(r.x + 12, r.y + 6, r.width - 24, 22), s, 14, -1, new Color(1, 1, 1, a)); }
        static Color Alpha(Color c, float a) { c.a = a; return c; }
        void Banner(Rect r, float a) { Desk.Round(r, Alpha(Color.Lerp(Ui.Accent, Color.black, 0.35f), a), 10); bool two = Under.V.Length > 0; Desk.Shadow(new Rect(r.x + 14, r.y + (two ? 6 : 0), r.width - 28, two ? 30 : r.height), Text.V, 24, 0, new Color(1, 1, 1, a)); if (two) Desk.Say(new Rect(r.x + 14, r.y + 36, r.width - 28, 20), Under.V, 13, 0, new Color(1, 1, 1, a * 0.85f)); }
        // More rows than fit are shown a page at a time, so the list works for any number of players.
        static int Turn(int all, int fit, out string say) { int pages = Mathf.Max(1, (all + fit - 1) / fit), at = (int)(Time.unscaledTime / 5) % pages; say = pages > 1 ? "   " + (at + 1) + "/" + pages : ""; return at * fit; }
        void Scoreboard(Rect r, float a)
        {
            var l = People.All; string say; int from = Turn(l.Count, 10, out say); Head(r, a, (People.Room ? "ROOM  " : "NO ROOM  ") + l.Count + (l.Count == 1 ? " PLAYER" : " PLAYERS") + say); float y = r.y + 34;
            for (int i = from; i < l.Count && i < from + 10; i++) { var p = l[i]; var c = Ref.Of(p); bool it = People.It(p); Desk.Round(new Rect(r.x + 8, y, r.width - 16, 24), new Color(1, 1, 1, 0.07f * a), 5); Desk.Round(new Rect(r.x + 13, y + 5, 14, 14), Alpha(p.playerColor, a), 4); Desk.Say(new Rect(r.x + 34, y, 130, 24), People.Name(p), 13, -1, it ? Alpha(Ui.Red, a) : new Color(1, 1, 1, a)); if (People.Talking(p)) Desk.Round(new Rect(r.x + 170, y + 8, 8, 8), Alpha(Ui.Green, a), 4); Desk.Say(new Rect(r.x + 180, y, 50, 24), it ? "TAGGED" : c.Tags + " tags", 10.5f, 1, Alpha(it ? Ui.Red : Desk.Dim, a)); Desk.Say(new Rect(r.xMax - 60, y, 46, 24), People.Fps(p) + " fps", 10.5f, 1, Alpha(Desk.Dim, a)); y += 27; }
        }
        void Leaderboard(Rect r, float a) { var l = Ref.Ranked(); string say; int from = Turn(l.Count, 6, out say); Head(r, a, "LEADERBOARD" + say); float y = r.y + 34; int n = from + 1; for (int i = from; i < l.Count && i < from + 6; i++) { var c = l[i]; Desk.Say(new Rect(r.x + 12, y, 24, 24), n++.ToString(), 14, -1, Alpha(n == 2 ? Ui.Yellow : Desk.Dim, a)); Desk.Say(new Rect(r.x + 38, y, 110, 24), c.Name, 13, -1, new Color(1, 1, 1, a)); Desk.Say(new Rect(r.xMax - 112, y, 100, 24), c.Wins + " wins, " + c.Tags + " tags", 11, 1, Alpha(Desk.Dim, a)); y += 26; } }
        void Feed(Rect r, float a) { float y = r.yMax - 26; for (int i = Tags.Feed.Count - 1; i >= 0 && y > r.y - 2; i--) { var t = Tags.Feed[i]; float age = Time.unscaledTime - t.At; if (age > 9 && !Edit) break; float k = a * Mathf.Clamp01(9.5f - (Edit ? 0 : age)); Desk.Round(new Rect(r.x, y, r.width, 24), new Color(0.05f, 0.05f, 0.065f, 0.78f * k), 6); Desk.Say(new Rect(r.x + 10, y, 112, 24), t.By, 13, 1, Alpha(t.ByColor, k)); Desk.Say(new Rect(r.x + 124, y, 52, 24), "tagged", 10.5f, 0, Alpha(Desk.Dim, k)); Desk.Say(new Rect(r.x + 178, y, 112, 24), t.On, 13, -1, Alpha(t.OnColor, k)); y -= 27; } if (Edit && Tags.Feed.Count == 0) Head(r, a, "TAG FEED"); }
        void Map(Rect r, float a)
        {
            var who = Shots.Who().Head; if (who == null) who = Camera.main.transform;
            if (map == null) { var go = new GameObject("SuiteMapView"); DontDestroyOnLoad(go); map = go.AddComponent<Camera>(); map.enabled = false; map.orthographic = true; map.stereoTargetEye = StereoTargetEyeMask.None; map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = new Color(0.05f, 0.07f, 0.1f); map.farClipPlane = 40; map.nearClipPlane = 0.1f; var e = go.AddComponent<UniversalAdditionalCameraData>(); e.allowXRRendering = false; e.renderPostProcessing = false; e.renderShadows = false; mapPic = new RenderTexture(320, 320, 16); map.targetTexture = mapPic; map.cullingMask = People.Mask(false) & ~(1 << 5); }
            Desk.Round(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Alpha(Ui.Accent, a), 10); Desk.Picture(r, mapPic, new Color(1, 1, 1, a)); float size = map.orthographicSize; var at = map.transform.position;
            foreach (var p in People.All) { var d = p.transform.position - at; float x = d.x / size, z = d.z / size; if (Mathf.Abs(x) > 0.97f || Mathf.Abs(z) > 0.97f) continue; var c = new Vector2(r.center.x + x * r.width / 2, r.center.y - z * r.height / 2); Desk.Round(new Rect(c.x - 6, c.y - 6, 12, 12), Color.black, 6); Desk.Round(new Rect(c.x - 5, c.y - 5, 10, 10), People.Tint(p), 5); }
        }
        void ChatBox(Rect r, float a) { Head(r, a, "CHAT"); var l = Chat.Lines; float y = r.yMax - 22; for (int i = l.Count - 1; i >= 0 && y > r.y + 28; i--) { string name = (string)l[i][1], say = (string)l[i][3]; Color c = Ui.Parse((string)l[i][2], Color.white); int wide = 44; var parts = new List<string>(); string whole = name + ": " + say; while (whole.Length > wide) { int cut = whole.LastIndexOf(' ', wide); if (cut < 10) cut = wide; parts.Add(whole.Substring(0, cut)); whole = whole.Substring(cut).TrimStart(); } parts.Add(whole); for (int k = parts.Count - 1; k >= 0 && y > r.y + 28; k--) { Desk.Say(new Rect(r.x + 12, y, r.width - 24, 18), parts[k], 12.5f, -1, k == 0 ? Alpha(c, a) : new Color(1, 1, 1, a * 0.9f)); y -= 18; } y -= 3; } }
        void Match(Rect r, float a) { Head(r, a, Ref.Running ? "ROUND " + Ref.Round + " OF " + Ref.Rounds.V + (Ref.Paused ? "  PAUSED" : "") : "MATCH"); Desk.Say(new Rect(r.x + 12, r.y + 28, 110, 40), Referee.Time(Ref.Minutes.V * 60 - Ref.Clock), 28, -1, new Color(1, 1, 1, a)); Desk.Say(new Rect(r.xMax - 120, r.y + 30, 108, 36), Ref.Safe + " still safe", 14, 1, Alpha(Ui.Green, a)); }
        void Fps(Rect r, float a) { Desk.Round(r, new Color(0.05f, 0.05f, 0.065f, 0.8f * a), 8); Desk.Say(r, Mathf.RoundToInt(fps) + " FPS", 15, 0, Alpha(fps > 70 ? Ui.Green : fps > 40 ? Ui.Yellow : Ui.Red, a)); }
        void Mic(Rect r, float a) { float x = r.x; int more = 0; foreach (var p in People.All) { if (!People.Talking(p) && !Edit) continue; if (x > r.xMax - 60) { more++; continue; } string n = People.Name(p); float w = n.Length * 8 + 34; Desk.Round(new Rect(x, r.y, w, 28), new Color(0.05f, 0.05f, 0.065f, 0.8f * a), 14); float s = 8 + Mathf.Min(8, People.Loud(p) * 40); Desk.Round(new Rect(x + 15 - s / 2, r.y + 14 - s / 2, s, s), Alpha(Ui.Green, a), s / 2); Desk.Say(new Rect(x + 28, r.y, w - 34, 28), n, 13, -1, new Color(1, 1, 1, a)); x += w + 6; if (Edit) break; } if (more > 0) Desk.Shadow(new Rect(x, r.y, 60, 28), "+" + more, 13, -1, new Color(1, 1, 1, a)); }
        void Who(Rect r, float a) { string mode = Fozzy.Shots.Names[(int)Shots.Mode]; Desk.Round(r, new Color(0.05f, 0.05f, 0.065f, 0.75f * a), 10); bool film = Shots.Mode != Shot.Free && Shots.Mode != Shot.Drone && Shots.Mode != Shot.Fixed; Desk.Say(new Rect(r.x, r.y + 6, r.width, 28), film ? Shots.Who().Name : mode, 20, 0, new Color(1, 1, 1, a)); Desk.Say(new Rect(r.x, r.y + 34, r.width, 18), film ? mode : "", 12, 0, Alpha(Ui.Accent, a)); }

        void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.05f);
            if (shownImage != Image.V) { shownImage = Image.V; if (image != null) Destroy(image); image = null; string f = Path.Combine(Suite.Dir("overlays"), Path.GetFileName(shownImage)); if (shownImage.Length > 0 && File.Exists(f)) try { image = Ui.Picture(f); } catch (Exception e) { Suite.Log.LogWarning("Overlay picture: " + e.Message); } }
            if (map == null) return; bool on = Shown && All.Find(w => w.Key == "map").On.V && Time.unscaledTime >= nextMap; map.enabled = on; if (!on) return; nextMap = Time.unscaledTime + 0.2f; var who = Shots.Who().Head; if (who == null) who = Camera.main.transform; map.orthographicSize = MapSize.V; map.transform.SetPositionAndRotation(who.position + Vector3.up * 5f, Quaternion.Euler(90, 0, 0));
        }
        bool Shown { get { return !Hidden && Eye != null && Eye.OnScreen; } }

        void OnGUI()
        {
            GUI.depth = Eye != null && Eye.Recording && InVideo.V ? 45 : 20; if (Event.current.type != EventType.Repaint || Eye == null || Ref == null) return; bool video = Eye.Recording && InVideo.V && !Hidden;
            if (!Shown && !video) return; Desk.Read(); var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(Desk.K, Desk.K, 1));
            var back = RenderTexture.active; if (video) { if (!Eye.Cam.enabled) { GUI.matrix = old; Drag(); return; } RenderTexture.active = Eye.Picture; }
            try { if (image != null) Desk.Picture(new Rect(0, 0, Desk.Wide, Desk.Tall), image, Color.white); if (Names.V) Tagged(); foreach (var w in All) { if (!w.On.V) continue; var r = w.Box; var m = GUI.matrix; GUI.matrix = m * Matrix4x4.TRS(new Vector3(r.x, r.y), Quaternion.identity, new Vector3(w.Size.V, w.Size.V, 1)); w.Draw(new Rect(0, 0, w.W, w.H), w.Alpha.V); GUI.matrix = m; if (Edit && !video) { var o = Desk.Over(r) || moving == w ? Ui.Yellow : new Color(1, 1, 1, 0.5f); Desk.Fill(new Rect(r.x, r.y, r.width, 1.5f), o); Desk.Fill(new Rect(r.x, r.yMax, r.width, 1.5f), o); Desk.Fill(new Rect(r.x, r.y, 1.5f, r.height), o); Desk.Fill(new Rect(r.xMax, r.y, 1.5f, r.height), o); } } }
            finally { if (video) RenderTexture.active = back; GUI.matrix = old; GUI.color = Color.white; }
            Drag();
        }
        void Drag()
        {
            if (!Edit) { moving = null; return; } if (!Desk.Held) moving = null;
            if (moving != null) { moving.X.V = Mathf.Clamp01((Desk.Mouse.x - grab.x) / Desk.Wide); moving.Y.V = Mathf.Clamp01((Desk.Mouse.y - grab.y) / Desk.Tall); return; } if (Bus.Flag("desk.over")) return;
            for (int i = All.Count - 1; i >= 0; i--) { var w = All[i]; if (!w.On.V || !Desk.Over(w.Box)) continue; if (Desk.Scroll != 0) { w.Size.V = Mathf.Clamp(w.Size.V + Mathf.Sign(Desk.Scroll) * 0.05f, 0.4f, 2.5f); Desk.Scroll = 0; } if (Desk.Take()) { moving = w; grab = Desk.Mouse - w.Box.position; } break; }
        }
        void Tagged()
        {
            foreach (var p in People.All)
            {
                if (p == People.Me && Shots.Mode == Shot.First && Shots.Who().Self) continue; var at = p.headMesh.transform.position + Vector3.up * 0.42f * p.scaleFactor; var v = Eye.Cam.WorldToViewportPoint(at); if (v.z < 0.3f || v.z > 60 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue;
                float s = Mathf.Clamp(26f / (1 + v.z * 0.22f), 9, 22); string n = People.Name(p); float w = n.Length * s * 0.62f + 14; var r = new Rect(v.x * Desk.Wide - w / 2, (1 - v.y) * Desk.Tall - s, w, s * 1.5f); Desk.Round(r, new Color(0, 0, 0, 0.5f), 6); Desk.Round(new Rect(r.x, r.yMax - 2, r.width, 2), People.Tint(p), 1); Desk.Say(r, n, s, 0, Color.white);
            }
        }
    }
}
