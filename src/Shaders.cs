using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
            Make("Normal", C(0.16f, 0.52f, 0.85f), new Layer(Mix.Punch, C(0.8f, 0.8f, 0.8f), C(0.8f, 0.8f, 0.8f))),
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
        bool broken, real, said;
        readonly WorldPass pass;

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
            if (Array.Find(All, a => a.Name == Plugin.Shader.Value) == null) Plugin.Shader.Value = Off;
            try { Gpu.Start(); pass = new WorldPass(); } catch (Exception e) { pass = null; Plugin.Log.LogWarning("World light: " + e.Message); }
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
            real = pass != null && Gpu.Ready;
            if (Gpu.Failed && !said) { said = true; Plugin.Log.LogWarning("Using the simple world colors on this PC: " + Gpu.Problem); }
            if (want == shown) return;
            shown = want;
            var p = Array.Find(All, a => a.Name == want) ?? All[0];
            used = p.Layers.Length;
            if (pass != null) pass.Style(p.Name == "Horror");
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
                bool best = real && !(cam.stereoEnabled && Gpu.HeadsetFailed), wanted = Wanted(cam), on = wanted && !best;
                if (wanted && best)
                {
                    var data = cam.GetUniversalAdditionalCameraData();
                    if (data != null && data.renderType == CameraRenderType.Base && data.scriptableRenderer != null) data.scriptableRenderer.EnqueuePass(pass);
#if SELFTEST
                    AllSeen++; if (cam == Camera.main) MainSeen++;
#endif
                }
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
