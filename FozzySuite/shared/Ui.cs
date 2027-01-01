using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace Fozzy
{
    // Talks to Fozzys Mod Checker when it is installed. Both sides stay separate DLLs, so this only uses names.
    internal static class CheckerLink
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static bool looked; static Assembly dll; static FieldInfo instance;
        static Type Kind(string n) { return dll == null ? null : dll.GetType("FozzysModChecker." + n); }
        public static bool Installed
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    
#if ALLINONE
                    BepInEx.PluginInfo p; if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.fozzy.modchecker", out p) && p.Instance != null) dll = p.Instance.GetType().Assembly;
#else
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "FozzysModChecker") dll = a;
#endif

                    var c = Kind("Checker"); if (c != null) instance = c.GetField("Instance", Any);
                }
                return instance != null;
            }
        }
        static object Checker { get { return Installed ? instance.GetValue(null) : null; } }
        static object Field(object o, string n) { if (o == null) return null; var f = o.GetType().GetField(n, Any); return f == null ? null : f.GetValue(o); }
        static object Prop(object o, string n) { if (o == null) return null; var f = o.GetType().GetProperty(n, Any); return f == null ? null : f.GetValue(o, null); }
        static void Call(object o, string n, params object[] a) { if (o == null) return; var m = o.GetType().GetMethod(n, Any); if (m != null) m.Invoke(o, a); }

        static object view, cam, window; static float nextLook;
        static void Look()
        {
            if (view != null && cam != null || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            var c = Checker; view = Field(c, "View"); cam = Field(c, "Cam"); window = Field(cam, "monitor");
        }
        public static bool MenuOpen { get { Look(); return view != null && (bool)Prop(view, "Visible"); } set { Look(); if (view != null && MenuOpen != value) Call(view, "Show", value); } }
        public static bool WindowOpen { get { Look(); var o = Field(window, "Open"); return o != null && (bool)o; } set { Look(); if (window != null) window.GetType().GetField("Open", Any).SetValue(window, value); } }
        public static void ReleaseScreen() { Look(); if (cam != null && (bool)Prop(cam, "Live")) Call(cam, "GameView"); }
        public static bool CameraLive { get { Look(); return cam != null && (bool)Prop(cam, "Live"); } }
        public static void HideCamera() { Look(); if (cam != null && (bool)Prop(cam, "Shown") && !(bool)Prop(cam, "Recording")) Call(cam, "Hide"); }
        static object Setting(string n) { var k = Kind("Plugin"); var f = k == null ? null : k.GetField(n, Any); return f == null ? null : f.GetValue(null); }
        public static string MenuButton { get { return Installed ? Prop(Setting("MenuButton"), "Value") as string ?? "" : ""; } }
        public static string Shader { get { return Installed ? Prop(Setting("Shader"), "Value") as string ?? "Off" : "Off"; } set { var s = Setting("Shader"); if (s != null) s.GetType().GetProperty("Value").SetValue(s, value, null); } }
        public static bool Colors(out Color body, out Color button, out Color accent)
        {
            body = button = accent = Color.black;
            var u = Kind("Ui"); if (Checker == null || u == null) return false;
            body = (Color)u.GetField("Body", Any).GetValue(null); button = (Color)u.GetField("Button", Any).GetValue(null); accent = (Color)u.GetField("Accent", Any).GetValue(null);
            return accent.a > 0f;
        }
    }

    internal static class Ui
    {
        public enum Tone { Body, Button, Accent }
        public static Color Body, Button, Accent, Ink = Color.white;
        public static readonly Color Green = new Color32(20, 225, 80, 255), Red = new Color32(255, 72, 98, 255), Yellow = new Color32(255, 205, 60, 255), Blue = new Color32(90, 180, 255, 255);
        public static Shader Shader, Solid;
        public static TMP_FontAsset Font { get; private set; }
        public static readonly string[] Styles = { "Rounded", "Pill", "Square", "Flat" }, Moves = { "Pop", "Slide", "Unfold", "None" };
        public static readonly Opt<string> Style = new Opt<string>("theme.style", "Rounded"), Move = new Opt<string>("theme.animation", "Pop"), FontName = new Opt<string>("theme.font", ""), Background = new Opt<string>("theme.background", "");
        public static readonly Opt<bool> Match = new Opt<bool>("theme.match", true), Rainbow = new Opt<bool>("theme.rainbow", false);
        static readonly List<KeyValuePair<Block, Tone>> themed = new List<KeyValuePair<Block, Tone>>();
        static TMP_FontAsset first; static int seen = -1; static float next; static bool started;

        public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
        public static Color Parse(string s, Color other) { Color c; return !string.IsNullOrEmpty(s) && ColorUtility.TryParseHtmlString(s, out c) ? c : other; }
        public static string Paint(Color c, string s) { return "<color=" + Hex(c) + ">" + s + "</color>"; }

        public static void Init()
        {
            if (started) return;
            Shader = Shader.Find("Sprites/Default");
            if (Shader == null) throw new InvalidOperationException("Sprites/Default shader is missing");
            Solid = Shader.Find("GorillaTag/UberShader") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (Solid == null) throw new InvalidOperationException("No solid shader found");
            var label = GorillaTagger.Instance.offlineVRRig.playerText1;
            first = label != null ? label.font : null;
            if (first == null) first = TMP_Settings.defaultFontAsset;
            if (first == null) throw new InvalidOperationException("No usable font");
            Font = first; started = true; Tick();
        }

        public static List<TMP_FontAsset> Fonts()
        {
            var l = new List<TMP_FontAsset>(); var names = new HashSet<string>();
            foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f != null && f.atlasTexture != null && f.material != null && f.HasCharacter('A') && f.HasCharacter('0') && names.Add(f.name)) l.Add(f);
            l.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            return l;
        }

        public static void Tick()
        {
            bool changed = seen != Suite.Changes;
            if (!changed && !Rainbow.V && (!Match.V || Time.unscaledTime < next)) return;
            next = Time.unscaledTime + 0.25f;
            if (changed)
            {
                seen = Suite.Changes;
                if (Font == null || FontName.V != (Font == first ? "" : Font.name)) Font = FontName.V.Length == 0 ? first : Fonts().Find(f => f.name == FontName.V) ?? first;
            }
            Color body, button, accent;
            if (!Match.V || !CheckerLink.Colors(out body, out button, out accent))
            {
                accent = Parse(Suite.Get("theme.accent"), new Color32(226, 88, 164, 255));
                button = Parse(Suite.Get("theme.button"), new Color32(86, 98, 214, 255));
                body = Parse(Suite.Get("theme.body"), new Color32(24, 20, 30, 255));
            }
            Ink = Match.V ? Color.white : Parse(Suite.Get("theme.text"), Color.white);
            if (Rainbow.V) { accent = Color.HSVToRGB(Time.unscaledTime * 0.07f % 1f, 0.7f, 0.9f); button = Color.HSVToRGB(Time.unscaledTime * 0.07f % 1f, 0.8f, 0.55f); }
            Body = body; Button = button; Accent = accent;
            themed.RemoveAll(t => t.Key.T == null);
            foreach (var t in themed) t.Key.SetColor(Of(t.Value));
        }

        static Color Of(Tone t) { return t == Tone.Body ? Body : t == Tone.Button ? Button : Accent; }
        public static float Radius(float w, float h, float plain) { return Style.V == "Pill" ? Mathf.Min(w, h) * 0.495f : Style.V == "Square" ? 0.0008f : plain; }
        public static float Depth(float plain) { return Style.V == "Flat" ? plain * 0.35f : plain; }

        public static Block Themed(Transform parent, string name, float w, float h, float depth, float r, Tone tone)
        {
            var b = new Block(parent, name, w, h, depth, r, Of(tone));
            themed.Add(new KeyValuePair<Block, Tone>(b, tone));
            return b;
        }

        public static TextMeshPro Text(Transform parent, string name, float size, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = Font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.rectTransform.sizeDelta = box;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Truncate;
            t.richText = true; t.sortingOrder = 12;
            return t;
        }

        public static void Fit(TextMeshPro t, string text, float most, float least = 0.03f)
        {
            if (t.text == text && !t.enableAutoSizing) return;
            t.enableAutoSizing = false;
            t.fontSize = most * 100f;
            Vector2 need = t.GetPreferredValues(text, 100000f, 100000f) / 100f, room = t.rectTransform.sizeDelta;
            float k = Mathf.Min(1f, Mathf.Min(room.x / Mathf.Max(need.x, 0.0001f), room.y / Mathf.Max(need.y, 0.0001f)));
            t.fontSize = Mathf.Max(least, most * k * 0.99f);
            t.text = text;
        }

        public static MeshRenderer Quad(Transform parent, string name, float size, Texture tex, int order)
        {
            float s = size / 2;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-s, -s, 0), new Vector3(-s, s, 0), new Vector3(s, s, 0), new Vector3(s, -s, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(Shader) { color = Color.white };
            if (tex != null) r.sharedMaterial.mainTexture = tex;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static Texture2D Picture(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            if (ImageConversion.LoadImage(t, File.ReadAllBytes(path))) return t;
            UnityEngine.Object.Destroy(t); return null;
        }

        static string shownBack; static Texture2D back;
        public static Texture2D BackPicture
        {
            get
            {
                if (shownBack == Background.V) return back;
                shownBack = Background.V;
                if (back != null) UnityEngine.Object.Destroy(back);
                back = null;
                if (shownBack.Length > 0)
                    try { string p = Path.Combine(Suite.Dir("backgrounds"), Path.GetFileName(shownBack)); if (File.Exists(p)) back = Picture(p); }
                    catch (Exception e) { Suite.Log.LogWarning("Background: " + e.Message); }
                return back;
            }
        }
    }
}
