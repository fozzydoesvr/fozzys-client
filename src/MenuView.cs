using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FozzysModChecker
{
    public static class Ui
    {
        public enum Tone { Body, Button, Accent }
        public static Color Panel, Body, Button, Accent;
        static readonly object[,] ThemeData =
        {
            { "Blossom", 0x7A2F9A }, { "Purple", 0x4A12B4 }, { "Pink", 0xC2257A }, { "Red", 0xA3141F }, { "Orange", 0xC2560A }, { "Gold", 0xA87B0C }, { "Green", 0x12752F },
            { "Teal", 0x0B7A78 }, { "Blue", 0x1546B8 }, { "Midnight", 0x263463 }, { "Black", 0x2B2B31 }, { "Grey", 0x5A5F6B }, { "Lavender", 0x7C5CC4 }
        };
        public const string Rainbow = "Rainbow";
        public static List<string> ThemeNames { get { var l = new List<string>(); for (int i = 0; i < ThemeData.GetLength(0); i++) l.Add((string)ThemeData[i, 0]); l.Add(Rainbow); return l; } }
        static Color Rgb(object o) { int v = (int)o; return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255); }
        public static Color ThemeColor(string name) { for (int i = 0; i < ThemeData.GetLength(0); i++) if ((string)ThemeData[i, 0] == name) return Rgb(ThemeData[i, 1]); return new Color32(150, 60, 160, 255); }
        static readonly List<KeyValuePair<Block, Tone>> themed = new List<KeyValuePair<Block, Tone>>();
        static string shown;

        public static void TickTheme()
        {
            string name = Plugin.Theme.Value;
            if (name == shown && name != Rainbow) return;
            shown = name;
            int at = 0;
            for (int i = 0; i < ThemeData.GetLength(0); i++) if ((string)ThemeData[i, 0] == name) at = i;
            Panel = name == Rainbow ? Color.HSVToRGB(Time.unscaledTime * 0.07f % 1f, 0.85f, 0.62f) : Rgb(ThemeData[at, 1]);
            Body = Color.Lerp(new Color(0.055f, 0.05f, 0.065f), Panel, 0.07f); Body.a = 1f;
            Button = Panel; Accent = Color.Lerp(Panel, Color.white, 0.34f);
            if (at == 0 && name != Rainbow) { Button = new Color32(86, 98, 214, 255); Accent = new Color32(226, 88, 164, 255); }
            foreach (var t in themed) t.Key.SetColor(Of(t.Value));
        }

        static Color Of(Tone t) { return t == Tone.Body ? Body : t == Tone.Button ? Button : Accent; }

        public static Block Themed(Transform parent, string name, float w, float h, float depth, float r, Tone tone)
        {
            var b = new Block(parent, name, w, h, depth, r, Of(tone));
            themed.Add(new KeyValuePair<Block, Tone>(b, tone));
            return b;
        }
        public static readonly Color Green = new Color32(20, 225, 80, 255), Red = new Color32(255, 72, 98, 255), Yellow = new Color32(255, 205, 60, 255);
        public static Shader Shader, Solid;
        static TMP_FontAsset font;
        public static TMP_FontAsset Font { get { return font; } }

        public static Color SeverityColor(int s) { return s >= 2 ? Red : s == 1 ? Yellow : s == 0 ? new Color32(90, 180, 255, 255) : (Color32)Green; }
        public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

        public static void Init()
        {
            Shader = Shader.Find("Sprites/Default");
            if (Shader == null) throw new InvalidOperationException("Sprites/Default shader is missing");
            Solid = Shader.Find("GorillaTag/UberShader") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (Solid == null) throw new InvalidOperationException("No solid shader found");
            TickTheme();
            var label = GorillaTagger.Instance.offlineVRRig.playerText1;
            font = label != null ? label.font : null;
            if (font == null) font = TMP_Settings.defaultFontAsset;
            if (font == null) throw new InvalidOperationException("No usable font");
        }

        public static TextMeshPro Text(Transform parent, string name, float size, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.rectTransform.sizeDelta = box;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Truncate;
            t.richText = true;
            t.sortingOrder = 12;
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

        public static MeshRenderer Rounded(Transform parent, string name, float w, float h, float r, Color c, int order)
        {
            const int Steps = 6;
            var verts = new List<Vector3> { Vector3.zero };
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = (corner == 0 || corner == 3 ? 1 : -1) * (w / 2 - r), cy = (corner < 2 ? 1 : -1) * (h / 2 - r);
                for (int i = 0; i <= Steps; i++)
                {
                    float a = (corner * 90f + 90f * i / Steps) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, 0));
                }
            }
            var tris = new List<int>();
            for (int i = 1; i < verts.Count; i++) { tris.Add(0); tris.Add(i + 1 < verts.Count ? i + 1 : 1); tris.Add(i); }
            return Build(parent, name, verts, tris, null, c, order, null);
        }

        public static MeshRenderer Quad(Transform parent, string name, float size, Texture tex, int order)
        {
            float s = size / 2;
            var v = new List<Vector3> { new Vector3(-s, -s, 0), new Vector3(-s, s, 0), new Vector3(s, s, 0), new Vector3(s, -s, 0) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            return Build(parent, name, v, new List<int> { 0, 1, 2, 0, 2, 3 }, uv, Color.white, order, tex);
        }

        static MeshRenderer Build(Transform parent, string name, List<Vector3> v, List<int> t, List<Vector2> uv, Color c, int order, Texture tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var m = new Mesh();
            m.SetVertices(v); m.SetTriangles(t, 0);
            if (uv != null) m.SetUVs(0, uv);
            var white = new Color[v.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            m.colors = white;
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(Shader) { color = c };
            if (tex != null) r.sharedMaterial.mainTexture = tex;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }
    }

    public static class Icons
    {
        static readonly Dictionary<string, string> Shapes = new Dictionary<string, string>
        {
            { "shield", "l 12 21 4 18;l 12 21 20 18;l 4 18 4 11;l 20 18 20 11;l 4 11 12 3;l 20 11 12 3;l 8 12 11 9;l 11 9 16 15" },
            { "layers", "l 3 3 14 3;l 14 3 14 13;l 14 13 3 13;l 3 13 3 3;l 7 17 18 17;l 18 17 18 7;l 11 21 22 21;l 22 21 22 11" },
            { "gun", "l 3 16 21 16;l 21 16 21 12;l 21 12 11 12;l 3 16 3 12;l 3 12 5 12;l 5 12 4 5;l 4 5 9 5;l 9 5 11 12;l 14 12 13 9;l 13 9 10 9" },
            { "folder", "l 3 4 21 4;l 21 4 21 17;l 21 17 11 17;l 11 17 9 20;l 9 20 3 20;l 3 20 3 4;l 7 12 17 12;l 7 8 13 8" },
            { "camera", "l 3 5 21 5;l 21 5 21 17;l 21 17 16 17;l 16 17 14 20;l 14 20 10 20;l 10 20 8 17;l 8 17 3 17;l 3 17 3 5;c 12 11 3.5" },
            { "person", "c 12 16 4.5;l 3 3 5 8;l 5 8 9 10;l 21 3 19 8;l 19 8 15 10;l 3 3 21 3" },
            { "door", "l 4 3 4 21;l 4 21 13 21;l 13 21 13 16;l 4 3 13 3;l 13 3 13 8;d 9 12 1;l 13 12 22 12;l 22 12 18 16;l 22 12 18 8" },
            { "calendar", "l 3 3 21 3;l 21 3 21 19;l 21 19 3 19;l 3 19 3 3;l 3 14 21 14;l 8 17 8 22;l 16 17 16 22;d 8 10 1;d 12 10 1;d 16 10 1;d 8 6.5 1;d 12 6.5 1" },
            { "sun", "c 12 12 4.5;l 12 19 12 22;l 12 2 12 5;l 2 12 5 12;l 19 12 22 12;l 5 5 7 7;l 17 17 19 19;l 5 19 7 17;l 17 7 19 5" },
            { "selfie", "c 8 16.5 3.5;l 2 3 4 9;l 4 9 12 9;l 12 9 14 3;l 12 9 19 17;l 17 18.5 21 15.5" },
            { "glasses", "c 6.5 11 4;c 17.5 11 4;l 10.5 12 13.5 12;l 2.5 12 5 18;l 21.5 12 19 18" },
            { "third", "c 17 16 3;l 12.5 4 14 10;l 14 10 20 10;l 20 10 21.5 4;l 1.5 8 7.5 8;l 7.5 8 7.5 14;l 7.5 14 1.5 14;l 1.5 14 1.5 8;l 7.5 11 11 13.5;l 7.5 11 11 8.5" },
            { "drone", "c 5 18.5 3;c 19 18.5 3;c 5 5.5 3;c 19 5.5 3;l 7 16.5 17 7.5;l 17 16.5 7 7.5;d 12 12 3" },
            { "more", "d 4.5 12 2.2;d 12 12 2.2;d 19.5 12 2.2" },
            { "mic", "l 9.5 11 9.5 19;l 14.5 11 14.5 19;l 9.5 19 12 21;l 12 21 14.5 19;l 9.5 11 12 9;l 12 9 14.5 11;l 5.5 12 5.5 9;l 5.5 9 9 5.5;l 9 5.5 15 5.5;l 15 5.5 18.5 9;l 18.5 9 18.5 12;l 12 5.5 12 2;l 8 2 16 2" },
            { "mute", "l 9.5 11 9.5 19;l 14.5 11 14.5 19;l 9.5 19 12 21;l 12 21 14.5 19;l 9.5 11 12 9;l 12 9 14.5 11;l 5.5 12 5.5 9;l 5.5 9 9 5.5;l 9 5.5 15 5.5;l 15 5.5 18.5 9;l 18.5 9 18.5 12;l 12 5.5 12 2;l 8 2 16 2;l 3 21 21 3" },
            { "rotate", "l 3 2 3 14;l 3 14 9.5 14;l 9.5 14 9.5 2;l 9.5 2 3 2;l 13 2 22 2;l 22 2 22 8;l 22 8 13 8;l 13 8 13 2;l 6 18 18 18;l 18 18 18 12;l 15 15 18 11.5;l 18 11.5 21 15" },
            { "timer", "c 12 11 7.5;l 12 11 12 16;l 12 11 15 11;l 9.5 21.5 14.5 21.5;l 12 18.5 12 21.5" },
            { "gear", "c 12 12 6.5;c 12 12 2.5;l 12 18.5 12 22;l 12 2 12 5.5;l 2 12 5.5 12;l 18.5 12 22 12;l 5 5 7.4 7.4;l 16.6 16.6 19 19;l 5 19 7.4 16.6;l 16.6 7.4 19 5" }
        };

        static Texture2D dot, leaf, ring;
        public static Texture2D Ring { get { return ring ?? (ring = Paint(128, (x, y) => 0.5f - (Mathf.Abs(new Vector2(x - 12, y - 12).magnitude - 9.5f) - 1.1f) * 4f)); } }
        public static Texture2D Dot { get { return dot ?? (dot = Paint(32, (x, y) => 1f - new Vector2(x - 12, y - 12).magnitude / 11f)); } }
        public static Texture2D Leaf { get { return leaf ?? (leaf = Paint(48, (x, y) => 13f - Mathf.Max(new Vector2(x - 5, y - 12).magnitude, new Vector2(x - 19, y - 12).magnitude))); } }

        public static Texture2D Get(string id)
        {
            var parts = Shapes[id].Split(';');
            var shapes = new List<KeyValuePair<char, float[]>>();
            foreach (var p in parts)
            {
                var s = p.Split(' ');
                var n = new float[s.Length - 1];
                for (int i = 0; i < n.Length; i++) n[i] = float.Parse(s[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                shapes.Add(new KeyValuePair<char, float[]>(s[0][0], n));
            }
            return Paint(96, (x, y) =>
            {
                float d = 99f;
                var pt = new Vector2(x, y);
                foreach (var s in shapes)
                {
                    var n = s.Value;
                    if (s.Key == 'l')
                    {
                        Vector2 a = new Vector2(n[0], n[1]), ab = new Vector2(n[2], n[3]) - a;
                        d = Mathf.Min(d, (pt - a - ab * Mathf.Clamp01(Vector2.Dot(pt - a, ab) / ab.sqrMagnitude)).magnitude - 0.85f);
                    }
                    else
                    {
                        float c = (pt - new Vector2(n[0], n[1])).magnitude - n[2];
                        d = Mathf.Min(d, s.Key == 'd' ? c : Mathf.Abs(c) - 0.85f);
                    }
                }
                return 0.5f - d * 3f;
            });
        }

        static Texture2D Paint(int size, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(alpha((x + 0.5f) * 24f / size, (y + 0.5f) * 24f / size)));
            t.SetPixels(px); t.Apply(true);
            return t;
        }
    }

    public enum Look { Button, On, Tile, Danger }

    public sealed class Row
    {
        public string Label, Status;
        public Color Color;
        public Action Press;
        public Look Look;
        public Color? Fill;
        public Row(string label, string status, Color color, Action press)
        {
            Label = label; Color = color; Press = press;
            Look = status == "Enabled" || status == "On" ? Look.On : Look.Button;
            Status = status == "Enabled" ? "On" : status == "Disabled" ? "Off" : status;
        }
    }

    public sealed class Block
    {
        const int Steps = 6;
        public readonly Transform T;
        readonly Material front, bevel, side;
        Color color;

        public Block(Transform parent, string name, float w, float h, float depth, float r, Color c)
        {
            var go = new GameObject(name);
            T = go.transform;
            T.SetParent(parent, false);
            float b = Mathf.Min(0.0022f, Mathf.Min(depth * 0.4f, r * 0.5f));
            var v = new List<Vector3>();
            Outline(v, w - 2 * b, h - 2 * b, r - b, 0f);
            Outline(v, w, h, r, b);
            Outline(v, w, h, r, depth);
            int n = v.Count / 3;
            v.Add(Vector3.zero); v.Add(new Vector3(0, 0, depth));
            List<int> f = new List<int>(), e = new List<int>(), s = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                f.Add(3 * n); f.Add(j); f.Add(i);
                Strip(e, i, j, n);
                Strip(s, n + i, n + j, n);
                s.Add(3 * n + 1); s.Add(2 * n + i); s.Add(2 * n + j);
            }
            var m = new Mesh { subMeshCount = 3 };
            m.SetVertices(v);
            m.SetTriangles(f, 0); m.SetTriangles(e, 1); m.SetTriangles(s, 2);
            var white = new Color[v.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            m.colors = white;
            m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            front = new Material(Ui.Solid); bevel = new Material(Ui.Solid); side = new Material(Ui.Solid);
            mr.sharedMaterials = new[] { front, bevel, side };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            color = new Color(-1, 0, 0);
            SetColor(c);
        }

        static void Outline(List<Vector3> v, float w, float h, float r, float z)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = (corner == 0 || corner == 3 ? 1 : -1) * (w / 2 - r), cy = (corner < 2 ? 1 : -1) * (h / 2 - r);
                for (int i = 0; i <= Steps; i++)
                {
                    float a = (corner * 90f + 90f * i / Steps) * Mathf.Deg2Rad;
                    v.Add(new Vector3(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, z));
                }
            }
        }

        static void Strip(List<int> t, int i, int j, int n) { t.Add(i); t.Add(j); t.Add(j + n); t.Add(i); t.Add(j + n); t.Add(i + n); }

        public void SetColor(Color c)
        {
            if (c == color) return;
            color = c;
            front.color = c;
            bevel.color = Color.Lerp(c, Color.white, 0.22f);
            side.color = new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 1f);
        }
    }

    public sealed class MenuView
    {
        public const int Rows = 7;
        public const float W = 0.21f, H = 0.30f;
        const int TileRows = 5;
        const float RowW = 0.190f, RowH = 0.0250f, RowStep = 0.0285f, RowTop = 0.0735f, Thick = 0.014f, RowThick = 0.007f, SideW = 0.215f, SideH = 0.305f, RefreshW = 0.050f, StripW = 0.042f, TileW = 0.0930f, TileH = 0.0340f, TileStep = 0.0378f;

        public sealed class Button { public Transform T; public Vector3 Home; public Vector2 Size; public Action Press; public Block Back; public bool On, Tab; public float Push; public Look Look; public Color? Fill; public Material Icon; }

        public readonly GameObject Root;
        readonly List<Button> buttons = new List<Button>();
        readonly Button[] rows = new Button[Rows], tiles = new Button[TileRows * 2];
        readonly TextMeshPro[] rowText = new TextMeshPro[Rows], tileText = new TextMeshPro[TileRows * 2];
        readonly TextMeshPro title, body, foot, sideTitle, sideText;
        readonly GameObject side;
        public readonly Button Refresh;
        readonly TextMeshPro refreshText;
        readonly Transform finger, strip;
        readonly Dictionary<string, Button> tabs = new Dictionary<string, Button>();
        public readonly Click Click = new Click();
        bool armed = true; float nextPress; int slotsShown = -1;

        public MenuView()
        {
            Root = new GameObject("FozzysModCheckerMenu");
            UnityEngine.Object.DontDestroyOnLoad(Root);
            Ui.Themed(Root.transform, "Panel", W, H, Thick, 0.012f, Ui.Tone.Body);
            strip = new GameObject("Strip").transform;
            strip.SetParent(Root.transform, false);
            strip.localPosition = new Vector3(W / 2 + 0.005f, 0.004f, 0);
            strip.localRotation = Quaternion.Euler(0, 12f, 0);
            Ui.Themed(strip, "Back", StripW, H * 0.90f, Thick, 0.010f, Ui.Tone.Body).T.localPosition = new Vector3(StripW / 2, 0, 0);

            title = Ui.Text(Root.transform, "Title", 0.115f, new Vector2(W - 0.02f, 0.018f), TextAlignmentOptions.Center);
            title.transform.localPosition = new Vector3(0, 0.0975f, -0.002f);
            body = Ui.Text(Root.transform, "Body", 0.080f, new Vector2(RowW, 0.2f), TextAlignmentOptions.Top);
           
            for (int i = 0; i < Rows; i++)
            {
                rows[i] = AddButton(Root.transform, "Row" + i, new Vector3(0, RowTop - i * RowStep, -RowThick), new Vector2(RowW, RowH), 0.0035f, null);
                rowText[i] = Label(rows[i].T, RowW - 0.008f, RowH - 0.002f, 0.108f);
            }
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = AddButton(Root.transform, "Tile" + i, Vector3.zero, new Vector2(TileW, TileH), 0.0035f, null);
                tileText[i] = Label(tiles[i].T, TileW - 0.006f, TileH - 0.004f, 0.098f);
            }
            Refresh = AddButton(Root.transform, "Refresh", new Vector3((RowW - RefreshW) / 2, 0.0985f, -RowThick), new Vector2(RefreshW, 0.0205f), 0.0035f, null);
            Refresh.Look = Look.On;
            refreshText = Label(Refresh.T, RefreshW - 0.006f, 0.018f, 0.1f);
            foot = Ui.Text(Root.transform, "Footer", 0.125f, new Vector2(W - 0.03f, 0.020f), TextAlignmentOptions.Center);
           
            foot.transform.localPosition = new Vector3(0, -H / 2 + 0.018f, -0.002f);
            Ui.Fit(foot, "fozzys mod checker", 0.125f);

            side = new GameObject("Details");
            side.transform.SetParent(Root.transform, false);
            side.transform.localPosition = new Vector3(W / 2 + StripW + 0.012f, 0, -0.008f);
            side.transform.localRotation = Quaternion.Euler(0f, 24f, -4f);
            Ui.Themed(side.transform, "Panel", SideW, SideH, Thick, 0.012f, Ui.Tone.Body).T.localPosition = new Vector3(SideW / 2, 0, 0);
            Ui.Themed(side.transform, "Header", SideW - 0.014f, 0.028f, 0.006f, 0.0035f, Ui.Tone.Accent).T.localPosition = new Vector3(SideW / 2, SideH / 2 - 0.021f, -0.006f);
            sideTitle = Ui.Text(side.transform, "Title", 0.10f, new Vector2(SideW - 0.02f, 0.026f), TextAlignmentOptions.Center);
           
            sideTitle.transform.localPosition = new Vector3(SideW / 2, SideH / 2 - 0.021f, -0.0075f);
            sideText = Ui.Text(side.transform, "List", 0.082f, new Vector2(SideW - 0.018f, SideH - 0.050f), TextAlignmentOptions.TopLeft);
           
            sideText.transform.localPosition = new Vector3(SideW / 2, -0.017f, -0.002f);

            var f = Ui.Quad(null, "FozzyFingertip", 0.012f, Icons.Dot, 14);
            UnityEngine.Object.DontDestroyOnLoad(f.gameObject);
            finger = f.transform;
            Show(false);
        }

        static TextMeshPro Label(Transform on, float w, float h, float size)
        {
            var t = Ui.Text(on, "Text", size, new Vector2(w, h), TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0, 0, -0.0015f);
            t.lineSpacing = -14f;
            return t;
        }

        Button AddButton(Transform parent, string name, Vector3 at, Vector2 size, float radius, Action press)
        {
            var back = new Block(parent, name, size.x, size.y, RowThick, radius, Ui.Button);
            back.T.localPosition = at;
            var b = new Button { T = back.T, Home = at, Size = size, Press = press, Back = back };
            buttons.Add(b);
            return b;
        }

        public bool Visible { get { return Root.activeSelf; } }
        public void Show(bool on) { Root.SetActive(on); finger.gameObject.SetActive(on); armed = false; nextPress = Time.unscaledTime + 0.3f; }

        public void AddTab(string page, string icon, bool strips, int slot, Action press)
        {
            var at = strips ? new Vector3(StripW / 2, (2 - slot) * 0.0515f, -RowThick) : new Vector3((slot - 2) * 0.0385f, H / 2 - 0.0235f, -RowThick);
            float s = strips ? 0.032f : 0.030f;
            var b = AddButton(strips ? strip : Root.transform, "Tab " + page, at, new Vector2(s, s), 0.0045f, press);
            var q = Ui.Quad(b.T, "Icon", s * 0.72f, Icons.Get(icon), 5);
            q.transform.localPosition = new Vector3(0, 0, -0.0015f);
            b.Tab = true; b.Icon = q.sharedMaterial;
            tabs[page] = b;
        }

        static string Words(Row r)
        {
            string a = r.Label.ToUpperInvariant(), b = string.IsNullOrEmpty(r.Status) ? "" : r.Status.ToUpperInvariant();
            if (b.Length == 0) return a;
            return a.Length + b.Length <= 22 && a.IndexOf('\n') < 0 ? a + ": " + b : a + "\n<size=78%>" + b + "</size>";
        }

        public static int Fits(int textSlots, bool grid) { return grid ? 2 * Mathf.Min(TileRows, Mathf.FloorToInt((Rows * RowStep - textSlots * RowStep + 0.002f) / TileStep)) : Rows - textSlots; }

        public void SetRefresh(bool on, string text)
        {
            Refresh.T.gameObject.SetActive(on);
            title.rectTransform.sizeDelta = new Vector2(on ? RowW - RefreshW - 0.006f : W - 0.02f, 0.018f);
            title.transform.localPosition = new Vector3(on ? -(RefreshW + 0.006f) / 2 : 0, 0.0975f, -0.002f);
            if (on) Ui.Fit(refreshText, text, 0.1f);
        }

        public void Set(string page, string heading, string text, int textSlots, IList<Row> items, bool grid)
        {
            Ui.Fit(title, heading.ToUpperInvariant(), 0.115f);
            int people = Checker.Instance == null || !Plugin.UserCounter.Value ? -1 : Checker.Instance.Counter.People;
            Ui.Fit(foot, people < 1 ? "fozzys mod checker" : "fozzys mod checker  -  " + CounterText.Short(people), 0.125f);
            foot.color = Color.Lerp(Ui.Accent, Color.white, 0.25f);
            body.gameObject.SetActive(textSlots > 0);
            body.rectTransform.sizeDelta = new Vector2(RowW, textSlots * RowStep - 0.003f);
            body.transform.localPosition = new Vector3(0, RowTop + RowH / 2 - textSlots * RowStep / 2, -0.002f);
            if (textSlots != slotsShown) { slotsShown = textSlots; body.text = ""; }
            Ui.Fit(body, text ?? "", 0.080f);
            for (int i = 0; i < Rows; i++) Fill(rows[i], rowText[i], grid ? -1 : i - textSlots, items, false);
            float top = RowTop + RowH / 2 - textSlots * RowStep - TileH / 2;
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].Home = new Vector3((i % 2 - 0.5f) * (RowW - TileW), top - i / 2 * TileStep, -RowThick);
                Fill(tiles[i], tileText[i], grid ? i : -1, items, true);
            }
            foreach (var t in tabs) t.Value.On = t.Key == page;
        }

        static void Fill(Button b, TextMeshPro label, int k, IList<Row> items, bool tile)
        {
            bool on = k >= 0 && k < items.Count;
            b.T.gameObject.SetActive(on);
            if (!on) { b.Press = null; return; }
            var r = items[k];
            b.Press = r.Press; b.Look = r.Look; b.Fill = r.Fill;
            Ui.Fit(label, r.Look == Look.Tile && !string.IsNullOrEmpty(r.Status) ? r.Label.ToUpperInvariant() + "\n<size=" + (tile ? 80 : 95) + "%><color=" + Ui.Hex(r.Color) + ">" + (tile ? Wrap(r.Status, 18) : r.Status) + "</color></size>" : Words(r), tile ? 0.098f : 0.108f);
        }

        static string Wrap(string s, int most)
        {
            int at = s.Length <= most ? -1 : s.LastIndexOf(' ', most);
            return at < 1 ? s : s.Substring(0, at) + "\n" + s.Substring(at + 1);
        }

        static Color Paint(Button b)
        {
            Color c = b.Tab ? b.On ? Color.white : Ui.Accent : b.Fill != null ? b.Fill.Value : b.Look == Look.On ? Ui.Accent : b.Look == Look.Danger ? new Color(0.72f, 0.13f, 0.2f) : b.Look == Look.Tile ? Color.Lerp(Ui.Body, Color.white, 0.09f) : Ui.Button;
            return b.Push > 0.05f ? Color.Lerp(c, Color.white, 0.35f) : c;
        }

        public void SetSide(bool on, string heading, string text)
        {
            if (side.activeSelf != on || on && sideTitle.text != heading) pop = 0f;
            if (side.activeSelf != on) side.SetActive(on);
            if (on) { Ui.Fit(sideTitle, heading, 0.11f); Ui.Fit(sideText, text, 0.095f); side.transform.localScale = Vector3.one * Pop; }
        }

        float pop;
        float Pop { get { float x = pop - 1f; return Mathf.Max(0.02f, 1f + 2.2f * x * x * x + 1.2f * x * x); } }

        static readonly Vector3 PalmOffset = new Vector3(0.038f, 0f, 0.05f);

        public void Animate()
        {
            if (side.activeSelf && pop < 1f) { pop = Mathf.Min(1f, pop + Time.unscaledDeltaTime * 4.5f); side.transform.localScale = Vector3.one * Pop; }
        }

        public void Place(Transform controller, Transform hand, Quaternion straighten, Transform head, float scale)
        {
            float bodyScale = scale;
            scale *= Mathf.Clamp(Plugin.MenuSize.Value, 0.5f, 2f);
            var t = Root.transform;
            t.localScale = Vector3.one * scale;
            switch (Plugin.MenuHold.Value)
            {
                case Plugin.HoldFloat:
                    Vector3 right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
                    t.position = controller.position + (right * 0.17f + Vector3.up * 0.10f) * scale;
                    t.rotation = Quaternion.LookRotation(t.position - head.position) * Quaternion.Euler(Plugin.MenuTilt.Value, 0, 0);
                    break;
                default:
                    Quaternion upright = hand.rotation * straighten;
                    t.rotation = upright * Quaternion.Euler(Plugin.PalmTilt.Value, 0, 0);
                    Vector3 palm = hand.position + upright * PalmOffset * bodyScale;
                    t.position = palm - t.rotation * new Vector3(-W / 2 - 0.012f, -0.04f, 0) * scale;
                    break;
            }
        }

        public bool Touch(Vector3 tip, Transform head)
        {
            finger.position = tip;
            finger.rotation = Quaternion.LookRotation(tip - head.position);
            finger.localScale = Root.transform.localScale;
            Button hit = null;
            foreach (var b in buttons)
            {
                b.Push = Mathf.MoveTowards(b.Push, 0f, Time.unscaledDeltaTime * 5f);
                b.T.localPosition = b.Home + new Vector3(0, 0, b.Push * 0.6f * RowThick);
                b.Back.SetColor(Paint(b));
                if (b.Icon != null) b.Icon.color = b.On ? Color.Lerp(Ui.Panel, Color.black, 0.2f) : Color.white;
                if (hit != null || b.Press == null || !b.T.gameObject.activeInHierarchy) continue;
                Vector3 p = b.T.InverseTransformPoint(tip);
                if (Mathf.Abs(p.z) < 0.018f && Mathf.Abs(p.x) < b.Size.x / 2 && Mathf.Abs(p.y) < b.Size.y / 2) hit = b;
            }
            if (hit == null) { armed = true; return false; }
            if (!armed || Time.unscaledTime < nextPress) return false;
            armed = false; nextPress = Time.unscaledTime + 0.2f; hit.Push = 1f;
            Click.Play(tabs.ContainsValue(hit) ? "keyboardclick" : "buttonpress", false);
            hit.Press();
            return true;
        }
    }
    public sealed class Click
    {
        readonly Dictionary<string, int> found = new Dictionary<string, int>();

        int Find(string clip)
        {
            int at;
            if (found.TryGetValue(clip, out at)) return at;
            var all = GorillaLocomotion.GTPlayer.Instance.materialData;
            at = -1;
            for (int i = 0; i < all.Count && at < 0; i++) if (all[i].audio != null && all[i].audio.name == clip) at = i;
            return found[clip] = at < 0 ? 67 : at;
        }

        public void Play(string clip, bool left, float volume = 0.08f)
        {
            if (Plugin.Sounds.Value) GorillaTagger.Instance.offlineVRRig.PlayHandTapLocal(Find(clip), left, volume);
        }
    }
}