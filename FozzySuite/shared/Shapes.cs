// Reused from Fozzys Mod Checker.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Fozzy
{
    internal static class Icons
    {
        static readonly Dictionary<string, string> Shapes = new Dictionary<string, string>
        {
            { "film", "l 2 5 22 5;l 22 5 22 19;l 22 19 2 19;l 2 19 2 5;l 7 5 7 19;l 17 5 17 19;l 2 12 7 12;l 17 12 22 12" },
            { "save", "l 4 4 20 4;l 20 4 20 16;l 20 16 16 20;l 16 20 4 20;l 4 20 4 4;l 8 4 8 11;l 8 11 16 11;l 16 11 16 4;l 9 20 9 16;l 9 16 15 16" },
            { "music", "c 7 6 3;c 18 8 3;l 10 6 10 19;l 21 8 21 21;l 10 19 21 21;l 10 15 21 17" },
            { "chat", "l 3 8 3 20;l 3 20 21 20;l 21 20 21 8;l 21 8 11 8;l 11 8 6 3;l 6 3 6 8;l 6 8 3 8;l 7 16 17 16;l 7 12 14 12" },
            { "palette", "c 12 12 9.5;d 8 15.5 1.6;d 13 17.5 1.6;d 17 13.5 1.6;d 7.5 10 1.6;c 14 7.5 2.2" },
            { "shirt", "l 8 21 3 17;l 3 17 5 12;l 5 12 7 13;l 7 13 7 3;l 7 3 17 3;l 17 3 17 13;l 17 13 19 12;l 19 12 21 17;l 21 17 16 21;l 8 21 12 18;l 12 18 16 21" },
            { "play", "l 6 3 6 21;l 6 21 20 12;l 20 12 6 3" },
            { "key", "c 7 12 4.5;l 11.5 12 22 12;l 22 12 22 8;l 18 12 18 8.5" },
            { "star", "l 12 22 15 15;l 15 15 22 14.5;l 22 14.5 16.5 10;l 16.5 10 18.5 3;l 18.5 3 12 7;l 12 7 5.5 3;l 5.5 3 7.5 10;l 7.5 10 2 14.5;l 2 14.5 9 15;l 9 15 12 22" },
            { "search", "c 10 14 6.5;l 15 9.5 21.5 3" },
            { "cloud", "c 8 11 4.5;c 14.5 13.5 5.5;l 5 7 20 7;l 6 4 5 2;l 12 4 11 2;l 18 4 17 2" },
            { "bulb", "c 12 14 6.5;l 9 7.5 9 4;l 15 7.5 15 4;l 9 4 15 4;l 10 2 14 2" },
            { "trophy", "l 6 21 18 21;l 6 21 7 12;l 18 21 17 12;l 7 12 12 9;l 17 12 12 9;l 12 9 12 4;l 7 3.5 17 3.5;l 6 19 2 18;l 2 18 6 13;l 18 19 22 18;l 22 18 18 13" },
            { "map", "l 3 4 9 7;l 9 7 15 4;l 15 4 21 7;l 21 7 21 20;l 21 20 15 17;l 15 17 9 20;l 9 20 3 17;l 3 17 3 4;l 9 7 9 20;l 15 4 15 17" },
            { "grid", "l 3 3 10 3;l 10 3 10 10;l 10 10 3 10;l 3 10 3 3;l 14 3 21 3;l 21 3 21 10;l 21 10 14 10;l 14 10 14 3;l 3 14 10 14;l 10 14 10 21;l 10 21 3 21;l 3 21 3 14;l 14 14 21 14;l 21 14 21 21;l 21 21 14 21;l 14 21 14 14" },
            { "monitor", "l 2 8 22 8;l 22 8 22 21;l 22 21 2 21;l 2 21 2 8;l 12 8 12 3;l 7 3 17 3" },
            { "spark", "l 12 22 14 14;l 14 14 22 12;l 22 12 14 10;l 14 10 12 2;l 12 2 10 10;l 10 10 2 12;l 2 12 10 14;l 10 14 12 22" },
            { "download", "l 12 21 12 8;l 12 8 7 13;l 12 8 17 13;l 3 8 3 3;l 3 3 21 3;l 21 3 21 8" },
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

    internal sealed class Block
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

    internal sealed class Click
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
            if (Suite.Sounds.V) GorillaTagger.Instance.offlineVRRig.PlayHandTapLocal(Find(clip), left, volume);
        }
    }

    sealed class PixelText
    {
        readonly TMP_FontAsset font;
        readonly Texture2D sheet;

        public PixelText(TMP_FontAsset f)
        {
            font = f;
            var all = new System.Text.StringBuilder();
            for (char c = ' '; c < 127; c++) all.Append(c);
            string missing;
            if (f.atlasPopulationMode == AtlasPopulationMode.Dynamic) f.TryAddCharacters(all.ToString(), out missing);
            var atlas = f.atlasTexture;
            var rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var before = RenderTexture.active;
            Graphics.Blit(atlas, rt);
            RenderTexture.active = rt;
            sheet = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear };
            sheet.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var px = sheet.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)Mathf.Clamp((px[i].a - 128) * 8 + 128, 0, 255));
            sheet.SetPixels32(px);
            sheet.Apply(true);
        }

        TMP_Character Find(char c)
        {
            TMP_Character found;
            return font.characterLookupTable.TryGetValue(c, out found) || font.characterLookupTable.TryGetValue('?', out found) ? found : null;
        }

        public void Draw(Rect r, string s, float size, int side, Color color)
        {
            float width = 0, scale = size / font.faceInfo.pointSize;
            foreach (char c in s) { var ch = Find(c); if (ch != null) width += ch.glyph.metrics.horizontalAdvance; }
            if (width * scale > r.width - 4) scale = (r.width - 4) / width;
            float x = side < 0 ? r.x : side > 0 ? r.xMax - width * scale : r.center.x - width * scale / 2;
            float line = r.center.y + font.faceInfo.capLine * scale / 2;
            GUI.color = color;
            foreach (char c in s)
            {
                var ch = Find(c);
                if (ch == null) continue;
                var m = ch.glyph.metrics; var g = ch.glyph.glyphRect;
                if (g.width > 0)
                    GUI.DrawTextureWithTexCoords(new Rect(x + m.horizontalBearingX * scale, line - m.horizontalBearingY * scale, m.width * scale, m.height * scale), sheet,
                        new Rect((float)g.x / sheet.width, (float)g.y / sheet.height, (float)g.width / sheet.width, (float)g.height / sheet.height), true);
                x += m.horizontalAdvance * scale;
            }
        }
    }

    internal sealed class AudioTap : MonoBehaviour
    {
        volatile Mp4Writer writer;
        double started;
        public void Begin(Mp4Writer w, double at) { started = at; writer = w; }
        public void End() { writer = null; }
        void OnAudioFilterRead(float[] data, int channels)
        {
            var w = writer;
            if (w != null) w.AddAudio(data, channels, System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency - started);
        }
    }
}
