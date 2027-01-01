using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fozzy
{
    // Flat drawing on the PC screen. Only runs while something is open there.
    internal static class Desk
    {
        public static readonly Color Back = new Color(0.055f, 0.055f, 0.066f, 0.95f), Raised = new Color(0.15f, 0.15f, 0.175f, 1f), Dim = new Color(0.66f, 0.66f, 0.72f), Red = new Color32(214, 48, 44, 255);
        public static Vector2 Mouse, Move; public static bool Down, Held, Right; public static float Scroll, K = 1f, Wide = 1600, Tall = 900;
        static PixelText letters; static TMP_FontAsset made; static int frame = -1;

        public static void Read()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            K = Mathf.Clamp(Screen.height / 900f, 0.4f, 4f) * Mathf.Clamp(Size.V, 0.6f, 1.6f); Wide = Screen.width / K; Tall = Screen.height / K;
            var m = UnityEngine.InputSystem.Mouse.current; if (m == null) return;
            Vector2 now = m.position.ReadValue(); now = new Vector2(now.x / K, (Screen.height - now.y) / K);
            Move = now - Mouse; Mouse = now; Down = m.leftButton.wasPressedThisFrame; Held = m.leftButton.isPressed; Right = m.rightButton.isPressed; Scroll = m.scroll.ReadValue().y;
#if SELFTEST
            if (TestMouse != null) { Move = TestMouse.Value - TestLast; Mouse = TestLast = TestMouse.Value; Down = TestDown; TestDown = false; Held = TestHeld; }
#endif
        }
#if SELFTEST
        public static Vector2? TestMouse; public static Vector2 TestLast; public static bool TestDown, TestHeld;
#endif
        public static readonly Opt<float> Size = new Opt<float>("desk.size", 1f);

        public static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        public static void Round(Rect r, Color c, float radius = 8f) { GUI.color = Color.white; GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius); }
        public static void Picture(Rect r, Texture t, Color c) { GUI.color = c; GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); GUI.color = Color.white; }
        public static void Say(Rect r, string s, float size, int side, Color c)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (letters == null || made != Ui.Font) { made = Ui.Font; letters = new PixelText(made); }
            letters.Draw(r, s, size, side, c); GUI.color = Color.white;
        }
        public static void Shadow(Rect r, string s, float size, int side, Color c) { Say(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, size, side, new Color(0, 0, 0, 0.75f * c.a)); Say(r, s, size, side, c); }
        public static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            var old = GUI.matrix; float turn = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUI.matrix = old * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, turn), Vector3.one);
            Fill(new Rect(0, -w / 2, (b - a).magnitude, w), c); GUI.matrix = old;
        }
        public static bool Over(Rect r) { return r.Contains(Mouse); }
        public static bool Button(Rect r, string s, bool on, float size = 13, Color? color = null)
        {
            bool over = Over(r); Color c = color ?? (on ? Ui.Accent : Raised);
            Round(r, over ? Color.Lerp(c, Held ? Color.black : Color.white, 0.14f) : c, 7); Say(new Rect(r.x + 4, r.y, r.width - 8, r.height), s, size, 0, Color.white);
            return over && Take();
        }
        public static bool Take() { bool d = Down; Down = false; return d; }

        // Only one mod at a time owns the desktop: "columns", "replay", or nobody.
        public static string Open { get { return Bus.Get<string>("desk") ?? ""; } set { Bus.Set("desk", string.IsNullOrEmpty(value) ? null : value); if (Open.Length > 0) { CheckerLink.WindowOpen = false; Cursor.visible = true; } } }
        public static bool Busy { get { return Bus.Flag("desk.over"); } set { Bus.Set("desk.over", value ? (object)true : null); } }
    }

    // The desktop control window: a bar on top and one column you can drag around for every mod.
    internal sealed class Deck : MonoBehaviour
    {
        sealed class Open { public string Page; public object[] Data; public float Next, Scroll, Tall; }
        readonly Dictionary<string, Open> opened = new Dictionary<string, Open>();
        string dragging = "", slider = "", find = "", typed, askTitle; Vector2 grab; Action pending; string pendingId;
        bool askHidden, finding; Action<string> askDone; Keyboard listening; float moved; readonly List<object[]> results = new List<object[]>(); float nextFind;
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        const float ColW = 236, RowH = 30, HeadH = 38;


        bool Typing { get { return typed != null || finding; } }

        void Awake() { Bus.Set("deck.ask", (Action<string, string, bool, Action<string>>)((a, b, c, e) => { pendingId = ""; Ask(a, b, c, e); })); }

        void Letter(char c)
        {
            if (typed == null && !finding) return;
            if (c < ' ' || c == 127) return;
            if (typed != null) { if (typed.Length < 400) typed += c; } else if (find.Length < 30) { find += c; nextFind = 0; }
        }

        void Update()
        {
            var board = Keyboard.current;
            if (board != listening) { if (listening != null) listening.onTextInput -= Letter; listening = board; if (board != null) board.onTextInput += Letter; }
            bool on = Desk.Open == "columns";
            if (Suite.Pressed(Suite.KeyOf(Host.DeckKey.V, Key.F1))) { Desk.Open = on ? "" : "columns"; on = !on; }
            if (Desk.Open.Length > 0 && CheckerLink.WindowOpen) { Desk.Open = ""; on = false; }
            Bus.Set("typing", Typing ? (object)true : null);
            if (!on && typed == null) { finding = false; if (dragging.Length > 0) dragging = ""; if (Desk.Open.Length == 0) Desk.Busy = false; pending = null; return; }
            Desk.Read(); Cursor.visible = true;
            if (Typing && board != null)
            {
                bool paste = board.ctrlKey.isPressed && board.vKey.wasPressedThisFrame;
                if (paste) foreach (char c in GUIUtility.systemCopyBuffer ?? "") Letter(c);
                if (board.backspaceKey.wasPressedThisFrame) { if (typed != null) { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); } else if (find.Length > 0) { find = find.Substring(0, find.Length - 1); nextFind = 0; } }
                if (board.enterKey.wasPressedThisFrame) { if (typed != null) Done(true); else finding = false; }
                if (board.escapeKey.wasPressedThisFrame) { if (typed != null) Done(false); else { finding = false; find = ""; } }
            }
            if (!Desk.Held) { dragging = ""; slider = ""; }
            if (pending != null)
            {
                var p = pending; pending = null; string id = pendingId;
                Bus.Set("nav", (Action<string>)(page => Go(id, page))); Bus.Set("ask", (Action<string, string, bool, Action<string>>)Ask);
                try { p(); } catch (Exception e) { Suite.Log.LogError("Desktop window: " + e); Suite.Say("That did not work\n" + Suite.Safe(e.Message, 60), Ui.Red); }
                foreach (var o in opened.Values) o.Next = 0;
                nextFind = 0;
            }
            if (on) Refresh();
        }

        void Done(bool ok) { string s = typed.Trim(); typed = null; var d = askDone; askDone = null; if (ok && d != null) { string id = pendingId; Press(id, () => d(s)); } }
        void Ask(string title, string start, bool hidden, Action<string> done) { typed = start ?? ""; askTitle = title; askHidden = hidden; askDone = done; finding = false; }
        void Press(string id, Action a) { pending = a; pendingId = id; }
        void Go(string id, string page) { Open o; if (!opened.TryGetValue(id, out o)) opened[id] = o = new Open(); o.Page = page; o.Next = 0; o.Scroll = 0; Suite.Put("deck.open." + id, page); }

        static object[] Load(Dictionary<string, object> m, string page)
        {
            try { return ((Func<string, object[]>)m["page"])(page); }
            catch (Exception e) { Suite.Log.LogError((string)m["name"] + " page " + page + ": " + e); return new object[] { page, "This page had a problem: " + Suite.Safe(e.Message, 60), 2, false, new List<object[]>() }; }
        }

        void Refresh()
        {
            float now = Time.unscaledTime;
            foreach (var m in Bus.Mods)
            {
                string id = (string)m["id"]; Open o;
                if (!opened.TryGetValue(id, out o)) { string was = Suite.Get("deck.open." + id); opened[id] = o = new Open { Page = was.Length > 0 && Array.IndexOf((string[])m["tabs"], was) >= 0 ? was : null }; }
                if (o.Page == null || now < o.Next || slider.StartsWith(id + "|")) continue;
                o.Next = now + 0.4f; o.Data = Load(m, o.Page);
            }
            if (find.Length < 2) { results.Clear(); return; }
            if (now < nextFind) return;
            nextFind = now + 1.5f; results.Clear();
            foreach (var m in Bus.Mods)
            {
                var tabs = (string[])m["tabs"];
                for (int i = 0; i < tabs.Length; i += 2)
                {
                    bool page = tabs[i].IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (var r in (List<object[]>)Load(m, tabs[i])[4])
                        if (results.Count < 14 && (page || ((string)r[1]).IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0)) results.Add(new object[] { m["id"], (string)m["name"] + " / " + tabs[i], r });
                }
            }
        }

        Texture2D Icon(string id) { Texture2D t; if (!icons.TryGetValue(id, out t)) icons[id] = t = Icons.Get(id); return t; }

        void OnGUI()
        {
            GUI.depth = -20; if (Event.current.type != EventType.Repaint) return;
            bool on = Desk.Open == "columns";
            string toast = Bus.Get<string>("toast.now");
            if (!on && typed == null && (toast == null || Desk.Open.Length == 0)) return;
            Desk.Read();
            var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(Desk.K, Desk.K, 1));
            bool over = false;
            if (typed != null) { Dialog(); Desk.Busy = true; }
            else if (on)
            {
                over |= Bar();
                if (find.Length >= 2) over |= Results();
                int i = 0; foreach (var m in Bus.Mods) over |= Column(m, i++);
                Desk.Busy = over || dragging.Length > 0 || slider.Length > 0;
            }
            if (toast != null) { var r = new Rect(Desk.Wide / 2 - 220, Desk.Open == "replay" ? 16 : Desk.Tall - 76, 440, 40); Desk.Round(r, Desk.Back, 12); Desk.Say(new Rect(r.x + 12, r.y, r.width - 24, r.height), toast.Replace('\n', ' '), 15, 0, Color.white); }
            GUI.matrix = old; GUI.color = Color.white;
        }

        void Dialog()
        {
            Desk.Fill(new Rect(0, 0, Desk.Wide, Desk.Tall), new Color(0, 0, 0, 0.55f));
            var r = new Rect(Desk.Wide / 2 - 260, Desk.Tall / 2 - 80, 520, 160); Desk.Round(r, Desk.Back, 14);
            Desk.Say(new Rect(r.x + 20, r.y + 12, 480, 26), askTitle, 17, 0, Color.white);
            Desk.Round(new Rect(r.x + 20, r.y + 48, 480, 40), Desk.Raised, 8);
            string s = askHidden ? new string('*', typed.Length) : typed; if (s.Length > 56) s = ".." + s.Substring(s.Length - 54);
            Desk.Say(new Rect(r.x + 32, r.y + 48, 456, 40), s + (Time.unscaledTime % 1f < 0.5f ? "|" : " "), 16, -1, Color.white);
            if (Desk.Button(new Rect(r.x + 20, r.y + 104, 232, 38), "OK", true, 15)) Done(true);
            else if (Desk.Button(new Rect(r.x + 268, r.y + 104, 232, 38), "CANCEL", false, 15)) Done(false);
        }

        bool Bar()
        {
            var r = new Rect(Desk.Wide / 2 - 330, 12, 660, 42); Desk.Round(r, Desk.Back, 21);
            Desk.Say(new Rect(r.x + 20, r.y, 110, 42), "FOZZY SUITE", 15, -1, Color.white);
            var f = new Rect(r.x + 136, r.y + 7, 200, 28); Desk.Round(f, Desk.Raised, 14);
            if (Desk.Over(f) && Desk.Take()) finding = true; else if (finding && Desk.Down) finding = false;
            Desk.Say(new Rect(f.x + 12, f.y, f.width - 24, 28), find.Length == 0 && !finding ? "Search everything" : find + (finding && Time.unscaledTime % 1f < 0.5f ? "|" : ""), 13, -1, find.Length == 0 && !finding ? Desk.Dim : Color.white);
            float x = f.xMax + 8;
            var bar = Bus.Get<Dictionary<string, object[]>>("deck.bar");
            if (bar != null) foreach (var kv in bar)
            {
                var b = kv.Value; bool lit = ((Func<bool>)b[1])();
                if (Desk.Button(new Rect(x, r.y + 7, 88, 28), ((Func<string>)b[0])(), lit, 13, lit && kv.Key == "record" ? Desk.Red : (Color?)null)) Press("", (Action)b[2]);
                x += 94;
            }
            if (Desk.Button(new Rect(r.xMax - 36, r.y + 7, 28, 28), "X", false)) Press("", () => Desk.Open = "");
            return Desk.Over(r);
        }

        bool Results()
        {
            float h = Mathf.Max(1, results.Count) * 46 + 14; var r = new Rect(Desk.Wide / 2 - 170, 62, 340, h); Desk.Round(r, Desk.Back, 12);
            if (results.Count == 0) Desk.Say(new Rect(r.x, r.y + 8, r.width, 40), "Nothing matches", 14, 0, Desk.Dim);
            float y = r.y + 8;
            foreach (var x in results) { Desk.Say(new Rect(r.x + 14, y, r.width - 28, 14), (string)x[1], 10, -1, Desk.Dim); Row((string)x[0], (object[])x[2], new Rect(r.x + 8, y + 14, r.width - 16, 28), "find"); y += 46; }
            bool over = Desk.Over(r); if (over) Desk.Down = false;
            return over;
        }

        bool Column(Dictionary<string, object> m, int index)
        {
            string id = (string)m["id"]; var o = opened.ContainsKey(id) ? opened[id] : null; if (o == null) return false;
            var tabs = (string[])m["tabs"];
            float x, y; if (!float.TryParse(Suite.Get("deck.x." + id), System.Globalization.NumberStyles.Float, Suite.Plain, out x)) x = 14 + index * (ColW + 10); if (!float.TryParse(Suite.Get("deck.y." + id), System.Globalization.NumberStyles.Float, Suite.Plain, out y)) y = 68;
            if (dragging == id) { x = Desk.Mouse.x - grab.x; y = Desk.Mouse.y - grab.y; moved += Desk.Move.magnitude; }
            // Columns that do not fit next to each other wrap to a second line until the user moves them.
            int across = Mathf.Max(1, Mathf.FloorToInt((Desk.Wide - 14) / (ColW + 10)));
            if (dragging != id && Suite.Get("deck.x." + id).Length == 0) { x = 14 + index % across * (ColW + 10); y = 68 + index / across * Mathf.Min(300, (Desk.Tall - 80) / 2); }
            x = Mathf.Clamp(x, 0, Mathf.Max(0, Desk.Wide - ColW)); y = Mathf.Clamp(y, 0, Desk.Tall - HeadH);
            if (dragging == id) { Suite.Put("deck.x." + id, Mathf.Round(x).ToString(Suite.Plain)); Suite.Put("deck.y." + id, Mathf.Round(y).ToString(Suite.Plain)); }

            bool shut = Suite.Get("deck.shut." + id) == "1", sub = o.Page != null && Array.IndexOf(tabs, o.Page) < 0;
            float body = o.Data == null || o.Page == null ? 0 : Mathf.Min(o.Tall, Mathf.Max(120, Desk.Tall - y - HeadH - tabs.Length / 2 * 28 - 24));
            float h = HeadH + (shut ? 0 : tabs.Length / 2 * 28 + body + 10);
            var r = new Rect(x, y, ColW, h); Desk.Round(r, Desk.Back, 12);
            var head = new Rect(x, y, ColW, HeadH);
            Desk.Picture(new Rect(x + 12, y + 9, 20, 20), Icon((string)m["icon"]), Ui.Accent);
            Desk.Say(new Rect(x + 40, y, ColW - 80, HeadH), ((string)m["name"]).ToUpperInvariant(), 15, -1, Color.white);
            if (Desk.Button(new Rect(x + ColW - 34, y + 7, 24, 24), shut ? "+" : "-", false)) Suite.Put("deck.shut." + id, shut ? null : "1");
            if (Desk.Over(head) && Desk.Take()) { dragging = id; grab = Desk.Mouse - new Vector2(x, y); moved = 0; }
            if (!shut)
            {
                float at = y + HeadH;
                for (int i = 0; i < tabs.Length; i += 2)
                {
                    string t = tabs[i]; bool open = o.Page == t || sub && i == 0; var line = new Rect(x + 6, at, ColW - 12, 26); bool hit = Desk.Over(line);
                    if (hit || open) Desk.Round(line, hit ? Desk.Raised : new Color(Desk.Raised.r, Desk.Raised.g, Desk.Raised.b, 0.55f), 7);
                    Desk.Picture(new Rect(x + 12, at + 5, 16, 16), Icon(tabs[i + 1]), open ? Ui.Accent : Desk.Dim);
                    Desk.Say(new Rect(x + 36, at, ColW - 60, 26), open && sub ? "< " + o.Page : t, 13.5f, -1, open ? Color.white : new Color(0.85f, 0.85f, 0.9f));
                    if (hit && Desk.Take()) { if (open && !sub) { o.Page = null; o.Data = null; Suite.Put("deck.open." + id, null); } else Go(id, t); }
                    at += 28;
                    if (open && o.Data != null) { Body(id, o, new Rect(x + 6, at, ColW - 12, body)); at += body; }
                }
            }
            bool over = Desk.Over(r); if (over) Desk.Down = false;
            return over;
        }

        void Body(string id, Open o, Rect r)
        {
            string text = (string)o.Data[1]; var rows = (List<object[]>)o.Data[4]; int slots = (int)o.Data[2];
            float noteH = slots > 0 && !string.IsNullOrEmpty(text) ? text.Split('\n').Length * 17 + 8 : 0; o.Tall = noteH + rows.Count * RowH + 8;
            if (Desk.Over(r) && Desk.Scroll != 0) { o.Scroll -= Mathf.Sign(Desk.Scroll) * RowH * 2; Desk.Scroll = 0; }
            o.Scroll = Mathf.Clamp(o.Scroll, 0, Mathf.Max(0, o.Tall - r.height));
            GUI.BeginClip(r); var shift = new Vector2(r.x, r.y); Vector2 real = Desk.Mouse; bool inside = Desk.Over(r), down = Desk.Down; if (!inside) Desk.Down = false; Desk.Mouse = inside || slider.Length > 0 ? real - shift : new Vector2(-999, -999);
            float y = 2 - o.Scroll;
            if (noteH > 0) { foreach (var line in text.Split('\n')) { if (y > -20 && y < r.height) Desk.Say(new Rect(8, y, r.width - 16, 17), line, 12, -1, Desk.Dim); y += 17; } y += 8; }
            foreach (var row in rows) { if (y > -RowH && y < r.height) Row(id, row, new Rect(2, y, r.width - 4 - (o.Tall > r.height ? 7 : 0), RowH - 3), o.Page); y += RowH; }
            if (o.Tall > r.height) Desk.Round(new Rect(r.width - 5, o.Scroll / o.Tall * r.height, 4, r.height * r.height / o.Tall), Desk.Dim, 2);
            bool used = down && !Desk.Down && inside; GUI.EndClip(); Desk.Mouse = real; Desk.Down = used ? false : down;
        }

        void Row(string id, object[] row, Rect r, string page)
        {
            string kind = (string)row[0], label = ((string)row[1]).Replace('\n', ' '), status = ((string)row[2]).Replace('\n', ' '), key = id + "|" + page + "|" + label; int look = (int)row[9]; var press = (Action)row[3]; bool over = Desk.Over(r) && slider.Length == 0;
            if (kind == "slider")
            {
                float min = (float)row[6], max = (float)row[7], step = (float)row[8], v = (float)row[5]; var set = (Action<float>)row[4]; var line = new Rect(r.x + 8, r.yMax - 8, r.width - 16, 4);
                if (over && Desk.Take()) slider = key;
                if (slider == key || over && Desk.Scroll != 0 && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.shiftKey.isPressed)
                {
                    float to = slider == key ? Mathf.Lerp(min, max, (Desk.Mouse.x - line.x) / line.width) : v + Mathf.Sign(Desk.Scroll) * step; if (slider != key) Desk.Scroll = 0;
                    to = Mathf.Clamp(Mathf.Round(to / step) * step, min, max);
                    if (Mathf.Abs(to - v) > step * 0.4f) { row[5] = v = to; row[2] = status = to.ToString(step >= 1 ? "0" : step >= 0.1f ? "0.0" : "0.00", Suite.Plain); set(to); }
                }
                float k = Mathf.Clamp01((v - min) / Mathf.Max(0.0001f, max - min));
                Desk.Say(new Rect(r.x + 8, r.y - 1, r.width - 64, 18), label, 12.5f, -1, Color.white); Desk.Say(new Rect(r.xMax - 58, r.y - 1, 50, 18), status, 12.5f, 1, Desk.Dim);
                Desk.Round(line, new Color(0.3f, 0.3f, 0.35f), 2); Desk.Round(new Rect(line.x, line.y, Mathf.Max(3, line.width * k), 4), Ui.Accent, 2); Desk.Round(new Rect(line.x + line.width * k - 4, line.y - 3, 8, 10), Color.white, 4);
                return;
            }
            Color back = look == 3 ? new Color(0.45f, 0.12f, 0.16f) : look == 1 && kind != "toggle" ? Color.Lerp(Ui.Accent, Color.black, 0.25f) : Desk.Raised;
            var fill = (float[])row[10]; if (kind == "swatch" && fill != null) back = new Color(fill[0], fill[1], fill[2]);
            Desk.Round(r, over && press != null ? Color.Lerp(back, Color.white, 0.12f) : back, 6);
            float x = r.x + 8; var pic = row[11] as Texture; if (pic != null) { Desk.Picture(new Rect(r.x + 3, r.y + 2, r.height - 4, r.height - 4), pic, Color.white); x += r.height; }
            Color ink = back.grayscale > 0.6f ? Color.black : Color.white;
            if (kind == "toggle") { bool on = look == 1; Desk.Say(new Rect(x, r.y, r.width - 50, r.height), label, 12.5f, -1, ink); Desk.Round(new Rect(r.xMax - 38, r.center.y - 7, 28, 14), on ? Ui.Accent : new Color(0.32f, 0.32f, 0.37f), 7); Desk.Round(new Rect(on ? r.xMax - 23 : r.xMax - 37, r.center.y - 6, 12, 12), Color.white, 6); }
            else if (status.Length == 0) Desk.Say(new Rect(x, r.y, r.xMax - x - 8, r.height), label, 12.5f, -1, ink);
            else { float cut = Mathf.Clamp(label.Length * 7.4f + 10, 60, (r.xMax - x) * 0.68f); Desk.Say(new Rect(x, r.y, cut, r.height), label, 12.5f, -1, ink); Desk.Say(new Rect(x + cut + 4, r.y, r.xMax - x - cut - 12, r.height), status, 11.5f, 1, fill != null && kind == "tile" ? new Color(fill[0], fill[1], fill[2]) : Desk.Dim); }
            if (over && press != null && Desk.Take()) Press(id, press);
        }

        void OnDestroy() { if (listening != null) listening.onTextInput -= Letter; }
#if SELFTEST
        internal void TestOpen(string id, string page) { Go(id, page); }
        internal bool TestPress(string id, string label) { Open o; if (!opened.TryGetValue(id, out o) || o.Data == null) return false; foreach (var r in (List<object[]>)o.Data[4]) if ((string)r[1] == label && r[3] != null) { Press(id, (Action)r[3]); return true; } return false; }
        internal void TestFind(string s) { find = s; nextFind = 0; } internal int TestResults { get { return results.Count; } }
#endif
    }
}
