using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace Fozzy
{
    internal static class Buttons
    {
        public static readonly string[] Names = { "X", "Y", "A", "B", "Left stick", "Right stick" };
#if SELFTEST
        public static string Test;
#endif
        static readonly List<InputDevice> found = new List<InputDevice>();
        static bool Stick(bool left)
        {
            InputDevices.GetDevicesAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand, found);
            bool on; foreach (var d in found) if (d.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out on) && on) return true;
            return false;
        }
        public static bool Down(string name)
        {
#if SELFTEST
            if (Test == name) return true;
#endif
            var i = ControllerInputPoller.instance;
            switch (name)
            {
                case "X": return i.leftControllerPrimaryButton;
                case "Y": return i.leftControllerSecondaryButton;
                case "A": return i.rightControllerPrimaryButton;
                case "B": return i.rightControllerSecondaryButton;
                case "Left stick": return Stick(true);
                case "Right stick": return Stick(false);
                case "Left grip": return i.leftControllerGripFloat > 0.6f;
                case "Right grip": return i.rightControllerGripFloat > 0.6f;
                case "Left trigger": return i.leftControllerIndexFloat > 0.6f;
                case "Right trigger": return i.rightControllerIndexFloat > 0.6f;
            }
            return false;
        }
    }

    // The one menu. Modules sit on the side strip, the open module's pages sit along the top.
    internal sealed class Host
    {
        public static readonly Opt<string> MenuButton = new Opt<string>("menu.button", "B"), Hold_ = new Opt<string>("menu.hold", "In your palm"), DeckKey = new Opt<string>("menu.deckkey", "F1");
        public static readonly Opt<float> Size = new Opt<float>("menu.size", 1f), Tilt = new Opt<float>("menu.tilt", 0f), PalmTilt = new Opt<float>("menu.palmtilt", 60f),
            MoveX = new Opt<float>("menu.x", 0f), MoveY = new Opt<float>("menu.y", 0f), MoveZ = new Opt<float>("menu.z", 0f);
        public static readonly Opt<bool> RightHand = new Opt<bool>("menu.righthand", false);
        static readonly Opt<string> last = new Opt<string>("menu.last", "");

        readonly Runner owner;
        internal Menu View;
        internal readonly Deck Deck;
        readonly Toasts toasts;
        string module, page = "", look;
        readonly Dictionary<string, string> pages = new Dictionary<string, string>();
        int scroll; float nextDraw; bool wasDown;
        string typed, askTitle; bool askHidden, typing; Action<string> askDone;

        public Host(Runner r)
        {
            owner = r;
            toasts = new Toasts();
            Bus.Set("toast", (Action<string, float[]>)toasts.Add);
            Bus.Set("menu.show", (Action<bool>)Show);
            Bus.Set("menu.page", (Action<string, string>)Jump);
            Build();
            Deck = r.gameObject.AddComponent<Deck>();
#if SELFTEST
            Bus.Set("test.pose", (Action<Transform>)(x => TestPose = x)); Bus.Set("test.button", (Action<string>)(b => Buttons.Test = b.Length == 0 ? null : b)); Bus.Set("test.touch", (Func<string, bool>)TestTouch); Bus.Set("test.deckopen", (Action<string, string>)Deck.TestOpen); Bus.Set("test.deckfind", (Action<string>)Deck.TestFind); Bus.Set("test.set", (Action<string, string>)Suite.Put);
            Bus.Set("test.state", (Func<string>)(() => "suite menu open " + View.Visible + ", menus in game " + Count() + ", module " + module + ", page " + page + ", rows " + View.TestRows + ", checker open " + CheckerLink.MenuOpen + ", desk " + Desk.Open + ", screen " + Bus.Get<string>("screen")));
#endif
        }

        void Build()
        {
            bool open = View != null && View.Visible;
            if (View != null) View.Destroy();
            look = Ui.Style.V + "|" + Ui.FontName.V + "|" + Bus.Mods.Count;
            View = new Menu();
            int slot = 0;
            foreach (var m in Bus.Mods) { string id = (string)m["id"]; View.AddModule(id, (string)m["icon"], slot++, () => Open(id)); }
            if (CheckerLink.Installed) View.AddModule("checker", "shield", slot, () => { Show(false); CheckerLink.MenuOpen = true; });
            View.Prev.Press = () => { scroll--; nextDraw = 0; };
            View.Next.Press = () => { scroll++; nextDraw = 0; };
            if (Find(module) == null) module = Find(last.V) != null ? last.V : Bus.Mods.Count > 0 ? (string)Bus.Mods[0]["id"] : null;
            Open(module);
            if (open) View.Show(true);
        }

        static Dictionary<string, object> Find(string id) { return Bus.Mods.Find(m => (string)m["id"] == id); }

        public void Open(string id)
        {
            var m = Find(id); if (m == null) return;
            if (module != null) pages[module] = page;
            module = id; if (last.V != id) last.V = id;
            var tabs = (string[])m["tabs"];
            string had; page = pages.TryGetValue(id, out had) && Array.IndexOf(tabs, had) >= 0 ? had : tabs[0];
            scroll = 0; nextDraw = 0; typing = false;
            View.SetTabs(tabs, Go);
        }

        void Go(string p) { page = p; scroll = 0; nextDraw = 0; }
        void Jump(string id, string p) { Open(id); if (!string.IsNullOrEmpty(p)) Go(p); Show(true); }

        public void Show(bool on)
        {
            if (on) { CheckerLink.MenuOpen = false; nextDraw = 0; }
            else typing = false;
            if (View.Visible != on) View.Show(on);
            Bus.Set("menu.open", on ? (object)true : null);
        }

        void Ask(string title, string start, bool hidden, Action<string> done) { typing = true; typed = start ?? ""; askTitle = title; askHidden = hidden; askDone = done; nextDraw = 0; }

        void Key(string k)
        {
            if (k == "OK") { typing = false; var d = askDone; askDone = null; if (d != null) d(typed.Trim()); }
            else if (k == "CANCEL") typing = false;
            else if (k == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
            else if (typed.Length < 120) typed += k == "SPACE" ? " " : k;
            nextDraw = 0;
        }

        public void Tick()
        {
            Suite.AutoSave(false);
            toasts.Tick(); Crew.Tick();
            if (look != Ui.Style.V + "|" + Ui.FontName.V + "|" + Bus.Mods.Count) Build();

            bool down = Buttons.Down(MenuButton.V);
            if (down && !wasDown) Show(!View.Visible);
            wasDown = down;
            // Two menus in one hand is never useful, so whichever opened last wins.
            if (View.Visible && CheckerLink.MenuOpen) Show(false);
            if (!View.Visible) return;

            View.Animate();
            Bus.Set("nav", (Action<string>)Go);
            Bus.Set("ask", (Action<string, string, bool, Action<string>>)Ask);
            var tagger = GorillaTagger.Instance;
            var tip = RightHand.V ? tagger.leftHandTriggerCollider : tagger.rightHandTriggerCollider;
            Vector3 at = tip.transform.position;
#if SELFTEST
            if (TestTip != null) at = TestTip.Value;
#endif
            if (View.Touch(at, Camera.main.transform)) { tagger.StartVibration(RightHand.V, 0.35f, 0.05f); nextDraw = 0; }
            if (Time.unscaledTime < nextDraw) return;
            nextDraw = Time.unscaledTime + 0.4f;
            Draw();
        }
#if SELFTEST
        internal Vector3? TestTip;
#endif

        void Draw()
        {
            var m = Find(module); if (m == null) return;
            if (typing) { View.Keyboard(askTitle, askHidden ? new string('*', typed.Length) : typed, Key); return; }
            object[] p;
            try { p = ((Func<string, object[]>)m["page"])(page); }
            catch (Exception e)
            {
                Suite.Log.LogError((string)m["name"] + " page " + page + ": " + e);
                p = new object[] { page, "This page had a problem.\n" + Suite.Safe(e.Message, 60) + "\nDetails are in LogOutput.log", 3, false, new List<object[]>() };
            }
            View.Set((string)m["name"], module, page, p, ref scroll);
        }

        public void Hold()
        {
            if (!View.Visible) return;
            var rig = GorillaTagger.Instance.offlineVRRig; bool right = RightHand.V;
            var map = right ? rig.rightHand : rig.leftHand;
            Transform controller = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(!right), hand = right ? rig.rightHandTransform : rig.leftHandTransform;
            float body = Mathf.Max(0.1f, rig.scaleFactor), scale = body * Mathf.Clamp(Size.V, 0.5f, 2f), side = right ? -1f : 1f;
            var head = Camera.main.transform; var t = View.Root.transform;
            if (Hold_.V == "Floating")
            {
                Vector3 across = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
                t.position = controller.position + (across * 0.17f * side + Vector3.up * 0.10f) * scale;
                t.rotation = Quaternion.LookRotation(t.position - head.position) * Quaternion.Euler(Tilt.V, 0, 0);
            }
            else
            {
                Quaternion upright = hand.rotation * Quaternion.Inverse(Quaternion.Euler(map.trackingRotationOffset));
                t.rotation = upright * Quaternion.Euler(PalmTilt.V, 0, 0);
                Vector3 palm = hand.position + upright * new Vector3(0.038f * side, 0f, 0.05f) * body;
                t.position = palm - t.rotation * new Vector3((-Menu.W / 2 - 0.012f) * side, -0.04f, 0) * scale;
            }
            t.position += t.rotation * new Vector3(MoveX.V, MoveY.V, MoveZ.V) * scale;
#if SELFTEST
            if (TestPose != null) { t.position = TestPose.position; t.rotation = TestPose.rotation; }
#endif
            View.Scale(scale);
        }
#if SELFTEST
        internal Transform TestPose;
        static int Count() { int n = 0; foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g.name == "FozzySuiteMenu" && g.activeInHierarchy) n++; return n; }
        bool TestTouch(string s) { if (s == null) { TestTip = null; return true; } var b = View.TestFind(s); if (b == null) return false; TestTip = b.T.position; return true; }
#endif

        public static void MenuPage(Page p)
        {
            string taken = CheckerLink.MenuButton.Trim().ToUpperInvariant();
            p.Button("Open button", MenuButton.V, () =>
            {
                int i = Array.IndexOf(Buttons.Names, MenuButton.V);
                do i = (i + 1) % Buttons.Names.Length; while (Buttons.Names[i] == taken || Buttons.Names[i] == "Y" && BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("org.iidk.gorillatag.iimenu"));
                MenuButton.V = Buttons.Names[i];
            });
            p.Choice("How you hold it", Hold_, "In your palm", "Floating");
            p.Toggle("Menu in right hand", RightHand);
            p.Slider("Size", Size, 0.6f, 1.8f, 0.05f, "0.00");
            if (Hold_.V == "Floating") p.Slider("Tilt", Tilt, -60, 60, 5, "0"); else p.Slider("Tilt", PalmTilt, -60, 90, 5, "0");
            p.Slider("Move sideways", MoveX, -0.3f, 0.3f, 0.01f, "0.00");
            p.Slider("Move up or down", MoveY, -0.3f, 0.3f, 0.01f, "0.00");
            p.Slider("Move closer or away", MoveZ, -0.3f, 0.3f, 0.01f, "0.00");
            p.Button("Reset position", "Back to normal", () => { MoveX.V = MoveY.V = MoveZ.V = 0; Size.V = 1; Tilt.V = 0; PalmTilt.V = 60; });
            p.Toggle("Touch sounds", Suite.Sounds);
        }
    }

    internal sealed class Toasts
    {
        readonly Queue<KeyValuePair<string, Color>> queue = new Queue<KeyValuePair<string, Color>>();
        TextMeshPro text; float until;
        public string Now = ""; public Color Color;
        public void Add(string s, float[] c) { if (queue.Count > 1) queue.Dequeue(); queue.Enqueue(new KeyValuePair<string, Color>(s, new Color(c[0], c[1], c[2]))); }
        public void Tick()
        {
            if (text == null) { text = Ui.Text(null, "FozzySuiteToast", 0.34f, new Vector2(0.62f, 0.16f), TextAlignmentOptions.Center); text.textWrappingMode = TextWrappingModes.Normal; text.enableAutoSizing = true; text.fontSizeMin = 0.12f; text.fontSizeMax = 0.24f; UnityEngine.Object.DontDestroyOnLoad(text.gameObject); text.gameObject.SetActive(false); }
            if (Time.unscaledTime >= until)
            {
                if (queue.Count == 0) { if (Now.Length > 0) { Now = ""; Bus.Set("toast.now", null); text.gameObject.SetActive(false); } return; }
                var i = queue.Dequeue(); Now = i.Key; Color = i.Value; until = Time.unscaledTime + (queue.Count > 0 ? 1.3f : 2.6f);
                Bus.Set("toast.now", Now);
                text.text = Now; text.color = Color; text.gameObject.SetActive(true);
            }
            var cam = Camera.main.transform;
            text.transform.position = cam.position + cam.forward * 0.9f - cam.up * 0.30f;
            text.transform.rotation = cam.rotation;
        }
    }

    internal sealed class Menu
    {
        public const int Lines = 7;
        public const float W = 0.21f, H = 0.30f;
        const int TileRows = 5, KeyCols = 7;
        const float RowW = 0.190f, RowH = 0.0250f, RowStep = 0.0285f, RowTop = 0.0735f, Thick = 0.014f, RowThick = 0.007f, StripW = 0.042f, TileW = 0.0930f, TileH = 0.0340f, TileStep = 0.0378f;

        public sealed class Button
        {
            public Transform T; public Vector3 Home; public Vector2 Size; public Action Press; public Action<float> Set; public float Min, Max, Step, Value;
            public Block Back; public bool On, Tab; public float Push; public int Look; public Color? Fill; public Material Icon; public TextMeshPro Text; public MeshRenderer Bar, Knob, Pic;
        }

        public readonly GameObject Root;
        readonly List<Button> buttons = new List<Button>();
        readonly Button[] rows = new Button[Lines], tiles = new Button[TileRows * 2], keys = new Button[KeyCols * 6], tops = new Button[6];
        public readonly Button Prev, Next;
        readonly TextMeshPro title, body, foot, sub, count;
        readonly Transform finger, strip;
        readonly MeshRenderer paper;
        readonly Dictionary<string, Button> modules = new Dictionary<string, Button>();
        public readonly Click Click = new Click();
        bool armed = true; float nextPress, opened, size = 1f; Button held;
        static readonly string[] KeyNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "_", ".", "SPACE", "DEL", "CANCEL", "OK" };

        public Menu()
        {
            Root = new GameObject("FozzySuiteMenu");
            UnityEngine.Object.DontDestroyOnLoad(Root);
            Ui.Themed(Root.transform, "Panel", W, H, Thick, 0.012f, Ui.Tone.Body);
            paper = Ui.Quad(Root.transform, "Background", 1f, null, 1);
            paper.transform.localPosition = new Vector3(0, 0, -0.0006f); paper.transform.localScale = new Vector3(W - 0.012f, H - 0.012f, 1f);
            strip = new GameObject("Strip").transform;
            strip.SetParent(Root.transform, false);
            strip.localPosition = new Vector3((W / 2 + 0.005f) * (Host.RightHand.V ? -1 : 1), 0f, 0);
            strip.localRotation = Quaternion.Euler(0, Host.RightHand.V ? -12f : 12f, 0);
            float side = Host.RightHand.V ? -1f : 1f;
            Ui.Themed(strip, "Back", StripW, H * 0.99f, Thick, 0.010f, Ui.Tone.Body).T.localPosition = new Vector3(side * StripW / 2, 0, 0);

            title = Ui.Text(Root.transform, "Title", 0.115f, new Vector2(RowW - 0.075f, 0.018f), TextAlignmentOptions.Left);
            title.transform.localPosition = new Vector3(-0.0375f, 0.0985f, -0.002f);
            count = Ui.Text(Root.transform, "Count", 0.08f, new Vector2(0.024f, 0.016f), TextAlignmentOptions.Center);
            count.transform.localPosition = new Vector3(0.0595f, 0.0985f, -0.002f);
            body = Ui.Text(Root.transform, "Body", 0.080f, new Vector2(RowW, 0.2f), TextAlignmentOptions.Top);
            for (int i = 0; i < Lines; i++)
            {
                rows[i] = Make(Root.transform, "Row" + i, new Vector3(0, RowTop - i * RowStep, -RowThick), new Vector2(RowW, RowH), null);
                rows[i].Text = Label(rows[i].T, RowW - 0.012f, RowH - 0.002f);
                rows[i].Bar = Ui.Quad(rows[i].T, "Bar", 1f, null, 3); rows[i].Knob = Ui.Quad(rows[i].T, "Knob", 1f, null, 4);
                rows[i].Pic = Ui.Quad(rows[i].T, "Pic", 1f, null, 5);
            }
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = Make(Root.transform, "Tile" + i, Vector3.zero, new Vector2(TileW, TileH), null);
                tiles[i].Text = Label(tiles[i].T, TileW - 0.006f, TileH - 0.004f);
                tiles[i].Pic = Ui.Quad(tiles[i].T, "Pic", 1f, null, 5);
            }
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = Make(Root.transform, "Key" + i, new Vector3((i % KeyCols - 3) * 0.0272f, 0.0440f - i / KeyCols * 0.0272f, -RowThick), new Vector2(0.0252f, 0.0252f), null);
                keys[i].Text = Label(keys[i].T, 0.0235f, 0.018f); Ui.Fit(keys[i].Text, KeyNames[i], 0.13f);
                if (KeyNames[i] == "OK") keys[i].Look = 1; else if (KeyNames[i] == "CANCEL") keys[i].Look = 3;
            }
            Prev = Make(Root.transform, "Prev", new Vector3(0.0365f, 0.0985f, -RowThick), new Vector2(0.0205f, 0.0195f), null);
            Next = Make(Root.transform, "Next", new Vector3(0.0835f, 0.0985f, -RowThick), new Vector2(0.0205f, 0.0195f), null);
            Label(Prev.T, 0.018f, 0.018f).text = "<"; Label(Next.T, 0.018f, 0.018f).text = ">";
            foot = Ui.Text(Root.transform, "Footer", 0.15f, new Vector2(W - 0.03f, 0.018f), TextAlignmentOptions.Center);
            foot.transform.localPosition = new Vector3(0, -H / 2 + 0.0255f, -0.002f);
            sub = Ui.Text(Root.transform, "Under", 0.075f, new Vector2(W - 0.03f, 0.010f), TextAlignmentOptions.Center);
            sub.transform.localPosition = new Vector3(0, -H / 2 + 0.0115f, -0.002f);
            var f = Ui.Quad(null, "FozzySuiteFingertip", 0.012f, Icons.Dot, 14);
            UnityEngine.Object.DontDestroyOnLoad(f.gameObject);
            finger = f.transform;
            Show(false);
        }

        public void Destroy() { UnityEngine.Object.Destroy(Root); UnityEngine.Object.Destroy(finger.gameObject); }

        static TextMeshPro Label(Transform on, float w, float h)
        {
            var t = Ui.Text(on, "Text", 0.1f, new Vector2(w, h), TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0, 0, -0.0015f); t.lineSpacing = -14f;
            return t;
        }

        Button Make(Transform parent, string name, Vector3 at, Vector2 size, Action press)
        {
            var back = new Block(parent, name, size.x, size.y, Ui.Depth(RowThick), Ui.Radius(size.x, size.y, 0.0040f), Ui.Button);
            back.T.localPosition = at;
            var b = new Button { T = back.T, Home = at, Size = size, Press = press, Back = back };
            buttons.Add(b);
            return b;
        }

        Button IconButton(Transform parent, string name, string icon, Vector3 at, float s, Action press)
        {
            var b = Make(parent, name, at, new Vector2(s, s), press);
            var q = Ui.Quad(b.T, "Icon", s * 0.72f, Icons.Get(icon), 5);
            q.transform.localPosition = new Vector3(0, 0, -0.0015f);
            b.Tab = true; b.Icon = q.sharedMaterial;
            return b;
        }

        public void AddModule(string id, string icon, int slot, Action press)
        {
            modules[id] = IconButton(strip, "Module " + id, icon, new Vector3((Host.RightHand.V ? -1 : 1) * StripW / 2, 0.1290f - slot * 0.0365f, -RowThick), 0.0305f, press);
        }

        public void SetTabs(string[] tabs, Action<string> go)
        {
            for (int i = 0; i < tops.Length; i++)
            {
                if (tops[i] != null) { buttons.Remove(tops[i]); UnityEngine.Object.Destroy(tops[i].Icon.mainTexture); UnityEngine.Object.Destroy(tops[i].T.gameObject); tops[i] = null; }
                if (i * 2 + 1 >= tabs.Length) continue;
                string name = tabs[i * 2];
                tops[i] = IconButton(Root.transform, name, tabs[i * 2 + 1], new Vector3(-0.0800f + i * 0.0320f, H / 2 - 0.0235f, -RowThick), 0.0285f, () => go(name));
            }
        }

        public bool Visible { get { return Root.activeSelf; } }
        public void Show(bool on) { Root.SetActive(on); finger.gameObject.SetActive(on); armed = false; held = null; nextPress = Time.unscaledTime + 0.3f; opened = Time.unscaledTime; }

        float part = 1f;
        public void Animate() { part = Ui.Move.V == "None" ? 1f : Mathf.Clamp01((Time.unscaledTime - opened) * 5f); }
        public void Scale(float scale)
        {
            size = scale;
            float x = part - 1f, pop = 1f + 2.2f * x * x * x + 1.2f * x * x, ease = 1f + x * x * x;
            Vector3 s = Vector3.one;
            if (part < 1f)
            {
                if (Ui.Move.V == "Pop") s = Vector3.one * Mathf.Max(0.02f, pop);
                else if (Ui.Move.V == "Unfold") s = new Vector3(1f, Mathf.Max(0.02f, ease), 1f);
                else if (Ui.Move.V == "Slide") Root.transform.position -= Root.transform.up * (1f - ease) * 0.12f * scale;
            }
            Root.transform.localScale = s * scale;
        }

        void Tops(string page) { foreach (var t in tops) if (t != null) t.On = t.T.name == page; }

        public void Keyboard(string heading, string typed, Action<string> key)
        {
            Head(heading, 1, 1);
            body.gameObject.SetActive(true); body.rectTransform.sizeDelta = new Vector2(RowW, RowH); body.transform.localPosition = new Vector3(0, RowTop, -0.002f);
            Ui.Fit(body, Suite.Safe(typed, 60) + "_", 0.13f);
            foreach (var r in rows) Hide(r); foreach (var t in tiles) Hide(t);
            for (int i = 0; i < keys.Length; i++) { string k = KeyNames[i]; keys[i].T.gameObject.SetActive(true); keys[i].Press = () => key(k); }
        }

        static void Hide(Button b) { b.T.gameObject.SetActive(false); b.Press = null; b.Set = null; }

        void Head(string heading, int now, int all)
        {
            Ui.Fit(title, Suite.Safe(heading, 40).ToUpperInvariant(), 0.115f); title.color = Ui.Ink;
            Prev.T.gameObject.SetActive(all > 1); Next.T.gameObject.SetActive(all > 1); count.gameObject.SetActive(all > 1);
            if (all > 1) Ui.Fit(count, now + "/" + all, 0.08f);
            title.rectTransform.sizeDelta = new Vector2(all > 1 ? RowW - 0.075f : RowW, 0.018f);
            title.transform.localPosition = new Vector3(all > 1 ? -0.0375f : 0f, 0.0985f, -0.002f);
            var pic = Ui.BackPicture;
            paper.enabled = pic != null; if (pic != null) { paper.sharedMaterial.mainTexture = pic; paper.sharedMaterial.color = new Color(1, 1, 1, 0.55f); }
        }

        public void Set(string name, string module, string page, object[] p, ref int scroll)
        {
            var items = (List<object[]>)p[4]; int slots = (int)p[2]; bool grid = (bool)p[3]; string text = (string)p[1];
            int room = grid ? 2 * Mathf.Min(TileRows, Mathf.FloorToInt((Lines * RowStep - slots * RowStep + 0.002f) / TileStep)) : Lines - slots;
            room = Mathf.Max(1, room);
            int all = Mathf.Max(1, (items.Count + room - 1) / room); scroll = ((scroll % all) + all) % all;
            Head((string)p[0], scroll + 1, all);
            Ui.Fit(foot, name.ToUpperInvariant(), 0.15f); Ui.Fit(sub, page.ToUpperInvariant(), 0.075f);
            foot.color = Color.Lerp(Ui.Accent, Color.white, 0.25f); sub.color = Color.Lerp(Ui.Accent, Color.white, 0.45f);
            body.gameObject.SetActive(slots > 0);
            body.rectTransform.sizeDelta = new Vector2(RowW, Mathf.Max(0.01f, slots * RowStep - 0.003f));
            body.transform.localPosition = new Vector3(0, RowTop + RowH / 2 - slots * RowStep / 2, -0.002f); body.color = Ui.Ink;
            Ui.Fit(body, text ?? "", 0.080f);
            foreach (var k in keys) Hide(k);
            for (int i = 0; i < Lines; i++) Fill(rows[i], grid || i < slots ? -1 : scroll * room + i - slots, items, false);
            float top = RowTop + RowH / 2 - slots * RowStep - TileH / 2;
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].Home = new Vector3((i % 2 - 0.5f) * (RowW - TileW), top - i / 2 * TileStep, -RowThick);
                Fill(tiles[i], grid && i < room ? scroll * room + i : -1, items, true);
            }
            Tops(page);
            foreach (var t in modules) t.Value.On = t.Key == module;
        }

        void Fill(Button b, int k, List<object[]> items, bool tile)
        {
            if (k < 0 || k >= items.Count) { Hide(b); return; }
            b.T.gameObject.SetActive(true);
            var r = items[k];
            string kind = (string)r[0], label = ((string)r[1]).ToUpperInvariant(), status = (string)r[2];
            b.Press = (Action)r[3]; b.Set = (Action<float>)r[4]; b.Value = (float)r[5]; b.Min = (float)r[6]; b.Max = (float)r[7]; b.Step = (float)r[8]; b.Look = (int)r[9];
            var rgb = (float[])r[10]; Color? color = rgb == null ? (Color?)null : new Color(rgb[0], rgb[1], rgb[2]);
            b.Fill = kind == "swatch" ? color : null;
            bool slider = kind == "slider" && b.Bar != null;
            if (b.Bar != null) { b.Bar.gameObject.SetActive(slider); b.Knob.gameObject.SetActive(slider); if (slider) Bar(b); }
            var pic = (Texture)r[11];
            b.Pic.gameObject.SetActive(pic != null);
            float left = 0;
            if (pic != null)
            {
                float s = b.Size.y - 0.004f; left = s + 0.003f;
                b.Pic.sharedMaterial.mainTexture = pic; b.Pic.transform.localScale = new Vector3(s, s, 1); b.Pic.transform.localPosition = new Vector3(-b.Size.x / 2 + s / 2 + 0.003f, 0, -0.0012f);
            }
            b.Text.rectTransform.sizeDelta = new Vector2(b.Size.x - 0.008f - left, b.Size.y - 0.002f);
            b.Text.transform.localPosition = new Vector3(left / 2, slider ? 0.0035f : 0, -0.0015f);
            b.Text.color = kind == "swatch" && color != null && color.Value.grayscale > 0.6f ? Color.black : Ui.Ink;
            string say;
            if (kind == "tile") say = status.Length == 0 ? label : label + "\n<size=80%><color=" + Ui.Hex(color ?? Color.white) + ">" + status + "</color></size>";
            else if (status.Length == 0) say = label;
            else if (slider || label.Length + status.Length <= 24 && label.IndexOf('\n') < 0) say = label + ": " + status.ToUpperInvariant();
            else say = label + "\n<size=78%>" + status.ToUpperInvariant() + "</size>";
            Ui.Fit(b.Text, say, slider ? 0.095f : tile ? 0.098f : 0.108f);
        }

        static void Bar(Button b)
        {
            float w = b.Size.x - 0.016f, k = Mathf.Clamp01((b.Value - b.Min) / Mathf.Max(0.0001f, b.Max - b.Min)), y = -b.Size.y / 2 + 0.0058f;
            b.Bar.transform.localScale = new Vector3(Mathf.Max(0.0005f, w * k), 0.0030f, 1); b.Bar.transform.localPosition = new Vector3(-w / 2 + w * k / 2, y, -0.0011f);
            b.Knob.transform.localScale = new Vector3(0.0030f, 0.0072f, 1); b.Knob.transform.localPosition = new Vector3(-w / 2 + w * k, y, -0.0012f);
            b.Bar.sharedMaterial.color = Color.Lerp(Ui.Accent, Color.white, 0.25f); b.Knob.sharedMaterial.color = Color.white;
        }

        static Color Paint(Button b)
        {
            Color c = b.Tab ? b.On ? Color.white : Ui.Accent : b.Fill != null ? b.Fill.Value : b.Set != null ? Color.Lerp(Ui.Body, Ui.Button, 0.45f) : b.Look == 1 ? Ui.Accent : b.Look == 3 ? new Color(0.72f, 0.13f, 0.2f) : b.Look == 2 ? Color.Lerp(Ui.Body, Color.white, 0.09f) : Ui.Button;
            return b.Push > 0.05f ? Color.Lerp(c, Color.white, 0.35f) : c;
        }

        public bool Touch(Vector3 tip, Transform head)
        {
            finger.position = tip;
            if ((tip - head.position).sqrMagnitude > 0.0001f) finger.rotation = Quaternion.LookRotation(tip - head.position);
            finger.localScale = Vector3.one * size;
            Button hit = null; float along = 0;
            foreach (var b in buttons)
            {
                b.Push = Mathf.MoveTowards(b.Push, 0f, Time.unscaledDeltaTime * 5f);
                b.T.localPosition = b.Home + new Vector3(0, 0, b.Push * 0.6f * RowThick);
                b.Back.SetColor(Paint(b));
                if (b.Icon != null) b.Icon.color = b.On ? Color.Lerp(Ui.Accent, Color.black, 0.35f) : Color.white;
                if (hit != null || b.Press == null && b.Set == null || !b.T.gameObject.activeInHierarchy) continue;
                Vector3 p = b.T.InverseTransformPoint(tip);
                if (Mathf.Abs(p.z) < 0.018f && Mathf.Abs(p.x) < b.Size.x / 2 && Mathf.Abs(p.y) < b.Size.y / 2) { hit = b; along = p.x; }
            }
            if (hit == null) { armed = true; held = null; return false; }
            if (Time.unscaledTime < nextPress) return false;
            if (hit.Set != null)
            {
                // A slider follows the finger for as long as it stays on the row.
                if (held != hit && !armed) return false;
                held = hit; armed = false;
                float w = hit.Size.x - 0.016f, to = Mathf.Lerp(hit.Min, hit.Max, along / w + 0.5f);
                to = Mathf.Clamp(Mathf.Round(to / hit.Step) * hit.Step, hit.Min, hit.Max);
                if (Mathf.Abs(to - hit.Value) < hit.Step * 0.5f) return false;
                hit.Value = to; Bar(hit); hit.Set(to); Click.Play("keyboardclick", false, 0.03f);
                return true;
            }
            if (!armed) return false;
            armed = false; nextPress = Time.unscaledTime + 0.18f; hit.Push = 1f;
            Click.Play(hit.Tab ? "keyboardclick" : "buttonpress", false);
            hit.Press();
            return true;
        }
#if SELFTEST
        internal Button TestFind(string name) { foreach (var b in buttons) if (b.T != null && b.T.gameObject.activeInHierarchy && (b.T.name == name || b.Text != null && b.Text.text.StartsWith(name))) return b; return null; }
        internal int TestRows { get { int n = 0; foreach (var b in rows) if (b.T.gameObject.activeSelf) n++; foreach (var b in tiles) if (b.T.gameObject.activeSelf) n++; return n; } }
#endif
    }
}
