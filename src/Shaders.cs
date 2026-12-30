using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FozzysModChecker
{
    public sealed class Shaders
    {
        enum Mix { Tint, Punch, Glow }
        sealed class Layer
        {
            public Mix Mix; public Color Top, Bottom; public float Edge;
            public Layer(Mix mix, Color top, Color bottom, float edge = 0f) { Mix = mix; Top = top; Bottom = bottom; Edge = edge; }
        }
        sealed class Preset { public string Name; public Color Swatch; public Layer[] Layers; }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
        static Preset Make(string name, Color swatch, params Layer[] layers) { return new Preset { Name = name, Swatch = swatch, Layers = layers }; }

        public const string Off = "Off";
        static readonly Preset[] All =
        {
            Make(Off, C(0.35f, 0.36f, 0.42f)),
            Make("Vibrant", C(0.13f, 0.62f, 0.3f), new Layer(Mix.Punch, C(0.8f, 0.8f, 0.8f), C(0.8f, 0.8f, 0.8f))),
            Make("Sunset", C(0.85f, 0.4f, 0.15f), new Layer(Mix.Punch, C(0.85f, 0.6f, 0.42f), C(0.8f, 0.55f, 0.5f)), new Layer(Mix.Glow, C(0.05f, 0.014f, 0f), C(0.012f, 0f, 0.018f))),
            Make("Ice", C(0.25f, 0.6f, 0.85f), new Layer(Mix.Tint, C(0.4f, 0.52f, 0.7f), C(0.42f, 0.52f, 0.66f)), new Layer(Mix.Glow, C(0.003f, 0.014f, 0.032f), C(0.003f, 0.009f, 0.018f))),
            Make("Dream", C(0.85f, 0.5f, 0.75f), new Layer(Mix.Punch, C(0.85f, 0.75f, 0.9f), C(0.85f, 0.75f, 0.9f)), new Layer(Mix.Glow, C(0.045f, 0.018f, 0.05f), C(0.035f, 0.014f, 0.032f))),
            Make("Retro", C(0.6f, 0.45f, 0.25f), new Layer(Mix.Tint, C(0.62f, 0.5f, 0.34f), C(0.6f, 0.47f, 0.33f), 0.55f), new Layer(Mix.Glow, C(0.016f, 0.01f, 0.008f), C(0.016f, 0.01f, 0.008f))),
            Make("Neon", C(0.6f, 0.1f, 0.85f), new Layer(Mix.Punch, C(0.7f, 0.35f, 1f), C(0.4f, 0.55f, 1f)), new Layer(Mix.Glow, C(0.05f, 0f, 0.06f), C(0f, 0.022f, 0.05f))),
            Make("Night vision", C(0.1f, 0.5f, 0.12f), new Layer(Mix.Tint, C(0.08f, 1f, 0.12f), C(0.08f, 1f, 0.12f), 0.85f), new Layer(Mix.Glow, C(0f, 0.014f, 0.001f), C(0f, 0.014f, 0.001f))),
            Make("Moonlight", C(0.16f, 0.22f, 0.48f), new Layer(Mix.Tint, C(0.15f, 0.21f, 0.4f), C(0.13f, 0.18f, 0.34f), 0.3f)),
            Make("Horror", C(0.45f, 0.05f, 0.06f), new Layer(Mix.Punch, C(0.3f, 0.2f, 0.2f), C(0.3f, 0.2f, 0.2f)), new Layer(Mix.Tint, C(0.45f, 0.3f, 0.3f), C(0.45f, 0.28f, 0.28f), 0.92f))
        };

        public static int Count { get { return All.Length; } }
        public static string NameOf(int i) { return All[i].Name; }
        public static Color SwatchOf(int i) { return All[i].Swatch; }

        const int Cells = 16;
        readonly Transform root;
        readonly MeshRenderer[] screens = new MeshRenderer[2];
        readonly Mesh[] meshes = new Mesh[2];
        readonly CameraMod cameras;
        readonly bool overAll;
        string shown;
        int used;
        bool broken;

        public Shaders(CameraMod cam)
        {
            cameras = cam;
            var shader = Shader.Find("Hidden/Internal-Colored");
            root = new GameObject("FozzyShader").transform;
            UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            for (int i = 0; i < screens.Length; i++)
            {
                var go = new GameObject("Screen" + i);
                go.transform.SetParent(root, false);
                meshes[i] = Sheet();
                go.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var r = screens[i] = go.AddComponent<MeshRenderer>();
                var m = new Material(shader) { color = Color.white, renderQueue = 4500 };
                m.SetInt("_Cull", 0); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)CompareFunction.Always);
                overAll = m.HasProperty("_ZTest");
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.sortingOrder = 32000 + i;
                r.enabled = false;
            }
            RenderPipelineManager.beginCameraRendering += Before;
        }

        static Mesh Sheet()
        {
            int side = Cells + 1;
            var v = new Vector3[side * side];
            var t = new int[Cells * Cells * 6];
            for (int y = 0, i = 0; y < side; y++)
                for (int x = 0; x < side; x++, i++)
                {
                    float px = x * 2f / Cells - 1f, py = y * 2f / Cells - 1f;
                    v[i] = new Vector3(px * (x == 0 || x == Cells ? 5f : 1f), py * (y == 0 || y == Cells ? 5f : 1f), 0f);
                }
            for (int y = 0, k = 0; y < Cells; y++)
                for (int x = 0; x < Cells; x++)
                {
                    int a = y * side + x;
                    t[k++] = a; t[k++] = a + side; t[k++] = a + 1;
                    t[k++] = a + 1; t[k++] = a + side; t[k++] = a + side + 1;
                }
            return new Mesh { name = "FozzyShader", vertices = v, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 1000f) };
        }

        static void Colour(Mesh mesh, Layer l)
        {
            int side = Cells + 1;
            var c = new Color[side * side];
            for (int y = 0, i = 0; y < side; y++)
                for (int x = 0; x < side; x++, i++)
                {
                    float px = x * 2f / Cells - 1f, py = y * 2f / Cells - 1f;
                    float dark = 1f - l.Edge * Mathf.SmoothStep(0f, 1f, (new Vector2(px, py).magnitude - 0.45f) / 0.85f);
                    Color k = Color.Lerp(l.Bottom, l.Top, (py + 1f) / 2f) * dark;
                    k.a = 1f;
                    c[i] = k;
                }
            mesh.colors = c;
        }

        public void Tick()
        {
            string want = Plugin.Shader.Value;
            if (want == shown) return;
            shown = want;
            var p = Array.Find(All, a => a.Name == want) ?? All[0];
            used = p.Layers.Length;
            for (int i = 0; i < screens.Length; i++)
            {
                screens[i].enabled = false;
                if (i >= used) continue;
                var l = p.Layers[i]; var m = screens[i].sharedMaterial;
                m.SetInt("_SrcBlend", (int)(l.Mix == Mix.Glow ? BlendMode.OneMinusDstColor : BlendMode.DstColor));
                m.SetInt("_DstBlend", (int)(l.Mix == Mix.Tint ? BlendMode.SrcColor : l.Mix == Mix.Punch ? BlendMode.DstColor : BlendMode.One));
                Colour(meshes[i], l);
            }
        }

#if SELFTEST
        public static int MainSeen, AllSeen;
#endif
        bool Wanted(Camera cam)
        {
            if (used == 0 || cam.cameraType != CameraType.Game) return false;
            bool mine = cam.name.StartsWith("Fozzy");
            if (mine && cameras.GreenScreen) return false;
#if SELFTEST
            if (cam.name == "TestEye") return true;
#endif
            return mine || cam == Camera.main || cam.targetTexture == null;
        }

        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (broken) return;
            try
            {
                bool on = Wanted(cam);
                for (int i = 0; i < screens.Length; i++) if (screens[i].enabled != (on && i < used)) screens[i].enabled = on && i < used;
                if (!on) return;
#if SELFTEST
                AllSeen++; if (cam == Camera.main) MainSeen++;
#endif
                float away = overAll ? Mathf.Max(1f, cam.nearClipPlane * 1.5f) : cam.nearClipPlane * 1.5f + 0.001f;
                float high = cam.stereoEnabled ? 1.25f : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                var t = cam.transform;
                root.SetPositionAndRotation(t.position + t.forward * away, t.rotation);
                root.localScale = new Vector3(high * (cam.stereoEnabled ? 1f : cam.aspect), high, 1f) * away;
            }
            catch (Exception e)
            {
                broken = true;
                foreach (var s in screens) if (s != null) s.enabled = false;
                Plugin.Log.LogError("Shaders are off: " + e.Message);
            }
        }
    }
}
