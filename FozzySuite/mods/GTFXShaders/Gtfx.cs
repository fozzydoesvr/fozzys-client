using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.gtfxshaders", "Fozzy GTFX Shaders", Suite.Version)]
    public sealed class GTFXShadersPlugin : BaseUnityPlugin { void Awake() { new GtfxMod().Attach(this, Logger); } }

    // What the shader has to know about the place you are in.
    internal sealed class Scene
    {
        public float[] Values = new float[80]; public Vector4 On; public Vector3 Sun = Vector3.up; public float Ground, Open = 1, Day = 1, Flash, BoltAt, BoltSeed; public int LutSize; public readonly List<Matrix4x4> Panes = new List<Matrix4x4>(); public readonly List<Vector4> Pools = new List<Vector4>();
        readonly Dictionary<int, float> focus = new Dictionary<int, float>(); readonly List<Renderer> gameWater = new List<Renderer>(); Vector3 looked = Vector3.one * 9999; float lookAgain, sense, nextBolt, open = 1, ground; int seen = -1; readonly List<Matrix4x4> allPanes = new List<Matrix4x4>(); readonly List<Vector4> allPools = new List<Vector4>(); public string Found = "";
        static readonly System.Reflection.FieldInfo plane = AccessTools.Field(typeof(WaterVolume), "surfacePlane");
        static bool Any(params string[] k) { foreach (var x in k) if (Looks.V(x) > 0) return true; return false; }

        public void Tick()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime; if (seen != Suite.Changes) { seen = Suite.Changes; foreach (var f in Looks.All) Values[f.Index] = f.V.V; On = new Vector4(Any("ao", "shadows", "bounce", "wet", "metal") ? 1 : 0, Any("fog", "clouds", "godrays") ? 1 : 0, Any("bloom", "emissive", "flare") ? 1 : 0, 0); Sun = Quaternion.Euler(-Looks.V("sunheight"), Looks.V("sunturn"), 0) * Vector3.forward; }
            var head = Camera.main.transform.position; int solid = GTPlayer.Instance.locomotionEnabledLayers;
            if (now > sense)
            {
                sense = now + 0.25f; open = Physics.Raycast(head, Vector3.up, 9, solid, QueryTriggerInteraction.Ignore) ? 0 : 1; float low = head.y; foreach (var h in Physics.RaycastAll(head + Vector3.up * 0.1f, Vector3.down, 40, solid, QueryTriggerInteraction.Ignore)) low = Mathf.Min(low, h.point.y); ground = low;
                var day = BetterDayNightManager.instance; string t = day == null ? "" : (day.currentTimeOfDay ?? "").ToLowerInvariant(); Day = t.Contains("night") ? 0.12f : t.Contains("dawn") || t.Contains("dusk") || t.Contains("set") || t.Contains("rise") || t.Contains("evening") ? 0.5f : 1f;
            }
            Open = Mathf.MoveTowards(Open, open, dt * 0.8f); Ground = Mathf.Abs(Ground - ground) > 60 ? ground : Mathf.Lerp(Ground, ground, 1 - Mathf.Exp(-dt));
            // One soft flash at a time and never close together.
            float storm = Looks.V("lightning"); Flash = Flash > 0.004f ? Flash * Mathf.Exp(-dt * 5f) : 0; if (storm <= 0) nextBolt = now + 2; else if (now > nextBolt) { nextBolt = now + UnityEngine.Random.Range(0.6f, 1.4f) * Mathf.Lerp(24, 6, storm); Flash = 0.4f + 0.5f * storm; BoltAt = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI); BoltSeed = UnityEngine.Random.Range(0f, 90f); }
            bool need = Looks.V("glass") > 0 || Looks.V("water") > 0; if (need && now > lookAgain && ((head - looked).sqrMagnitude > 400 || now > lookAgain + 25)) { lookAgain = now + 5; looked = head; Search(); } if (need) Nearest(head); else { Panes.Clear(); Pools.Clear(); } Hide(Looks.On.V && Looks.V("water") > 0);
        }
        void Hide(bool on) { foreach (var r in gameWater) if (r != null && r.forceRenderingOff != on) r.forceRenderingOff = on; }
        public void Off() { Hide(false); }

        void Search()
        {
            Hide(false); allPanes.Clear(); allPools.Clear(); gameWater.Clear(); var pools = new List<Bounds>();
            foreach (var v in UnityEngine.Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None)) { bool any = false; var b = new Bounds(); foreach (var c in v.GetComponentsInChildren<Collider>()) { if (!c.isTrigger && !(c is MeshCollider)) continue; if (!any) b = c.bounds; else b.Encapsulate(c.bounds); any = true; } if (!any || b.size.x < 0.5f || b.size.z < 0.5f) continue; var s = plane == null ? null : plane.GetValue(v) as Transform; float y = s != null ? s.position.y : b.max.y; pools.Add(b); allPools.Add(new Vector4(b.center.x, y, b.center.z, b.min.y)); allPools.Add(new Vector4(b.extents.x, 0, b.extents.z, 0)); }
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial; if (m == null || !r.enabled) continue; string n = m.name; var b = r.bounds;
                if (allPanes.Count < 200 && (n.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0) && b.size.magnitude > 0.25f && b.size.magnitude < 14 && !r.transform.IsChildOf(People.Me.transform)) { var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; var l = f.sharedMesh.bounds; var size = Vector3.Max(l.size, Vector3.one * 0.002f); allPanes.Add((r.transform.localToWorldMatrix * Matrix4x4.TRS(l.center, Quaternion.identity, size)).inverse); }
                else if (n.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 && b.size.y < 1.5f && b.size.x * b.size.z > 3) foreach (var p in pools) if (Mathf.Abs(b.center.x - p.center.x) < p.extents.x + b.extents.x && Mathf.Abs(b.center.z - p.center.z) < p.extents.z + b.extents.z && Mathf.Abs(b.center.y - p.max.y) < 2.5f) { gameWater.Add(r); break; }
            }
            Found = pools.Count + " pools, " + gameWater.Count + " water surfaces, " + allPanes.Count + " panes";
        }
        void Nearest(Vector3 at)
        {
            if (Time.frameCount % 20 != 0 && Panes.Count + Pools.Count > 0) return; Panes.Clear(); Pools.Clear(); if (Looks.V("glass") > 0) { allPanes.Sort((a, b) => a.MultiplyPoint3x4(at).sqrMagnitude.CompareTo(b.MultiplyPoint3x4(at).sqrMagnitude)); for (int i = 0; i < allPanes.Count && i < 6; i++) Panes.Add(allPanes[i]); }
            if (Looks.V("water") > 0) { var order = new List<int>(); for (int i = 0; i < allPools.Count; i += 2) order.Add(i); order.Sort((a, b) => Away(a, at).CompareTo(Away(b, at))); for (int i = 0; i < order.Count && i < 4; i++) { Pools.Add(allPools[order[i]]); Pools.Add(allPools[order[i] + 1]); } }
        }
        float Away(int i, Vector3 p) { Vector4 a = allPools[i], b = allPools[i + 1]; return new Vector2(Mathf.Max(0, Mathf.Abs(p.x - a.x) - b.x), Mathf.Max(0, Mathf.Abs(p.z - a.z) - b.z)).magnitude + Mathf.Abs(p.y - a.y); }
        public bool Under(Camera c) { if (Looks.V("underwater") <= 0) return false; if (c == Camera.main) return GTPlayer.Instance.HeadInWater; var p = c.transform.position; for (int i = 0; i < Pools.Count; i += 2) if (Mathf.Abs(p.x - Pools[i].x) < Pools[i + 1].x && Mathf.Abs(p.z - Pools[i].z) < Pools[i + 1].z && p.y < Pools[i].y && p.y > Pools[i].w) return true; return false; }
        public float Focus(Camera c)
        {
            float want = Looks.V("focus"); if (Looks.V("dof") <= 0) return 5; if (want <= 0) { RaycastHit h; want = Physics.SphereCast(c.transform.position, 0.06f, c.transform.forward, out h, 60, ~(1 << 2), QueryTriggerInteraction.Ignore) ? Mathf.Max(0.4f, h.distance) : 60; } int id = c.GetInstanceID(); float f; if (!focus.TryGetValue(id, out f)) f = want; focus[id] = f = Mathf.Lerp(f, want, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime)); return f;
        }

        string lutShown = null;
        public void LutTick()
        {
            string want = Looks.Lut.V; if (want == lutShown) return; lutShown = want; LutSize = 0; if (want.Length == 0) return; string path = Path.Combine(GtfxMod.LutDir, Path.GetFileName(want)); if (!File.Exists(path)) { Suite.Say("LUT file is missing: " + Suite.Safe(want, 30), Ui.Yellow); return; }
            try { int n; byte[] b = path.EndsWith(".cube", StringComparison.OrdinalIgnoreCase) ? Cube(File.ReadAllLines(path), out n) : Strip(path, out n); FxGpu.SetLut(b, n); LutSize = n; } catch (Exception e) { Suite.Log.LogError("LUT: " + e.Message); Suite.Say("That LUT could not be read\n" + Suite.Safe(e.Message, 50), Ui.Red); }
        }
        internal static byte[] Cube(string[] lines, out int n)
        {
            n = 0; byte[] b = null; int i = 0; foreach (var raw in lines) { string l = raw.Trim(); if (l.Length == 0 || l[0] == '#') continue; if (l.StartsWith("LUT_1D")) throw new FormatException("Only 3D LUTs work"); if (l.StartsWith("LUT_3D_SIZE")) { n = int.Parse(l.Substring(11).Trim(), Suite.Plain); if (n < 2 || n > 64) throw new FormatException("Size has to be 2 to 64"); b = new byte[n * n * n * 4]; continue; } char c = l[0]; if (!char.IsDigit(c) && c != '-' && c != '.' && c != '+') continue; if (b == null) throw new FormatException("No size in the file"); if (i >= n * n * n) break; var p = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); int r = i % n, g = i / n % n, bl = i / (n * n), at = (g * n * n + bl * n + r) * 4; for (int k = 0; k < 3; k++) b[at + k] = (byte)Mathf.RoundToInt(Mathf.Clamp01(float.Parse(p[k], System.Globalization.NumberStyles.Float, Suite.Plain)) * 255); b[at + 3] = 255; i++; }
            if (b == null || i < n * n * n) throw new FormatException("The file is not complete"); return b;
        }
        static byte[] Strip(string path, out int n) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); try { if (!ImageConversion.LoadImage(t, File.ReadAllBytes(path))) throw new FormatException("Not a picture"); n = t.height; if (n < 2 || n > 64 || t.width != n * n) throw new FormatException("A picture LUT is a strip, like 1024 x 32"); var c = t.GetPixels32(); var b = new byte[n * n * n * 4]; for (int y = 0; y < n; y++) for (int x = 0; x < n * n; x++) { var p = c[(n - 1 - y) * n * n + x]; int at = (y * n * n + x) * 4; b[at] = p.r; b[at + 1] = p.g; b[at + 2] = p.b; b[at + 3] = 255; } return b; } finally { UnityEngine.Object.Destroy(t); } }
    }

    internal sealed class GtfxMod : SuiteMod
    {
        protected override string Id { get { return "gtfx"; } }
        protected override string Title { get { return "GTFX"; } }
        protected override string Icon { get { return "spark"; } }
        protected override int Order { get { return 4; } }
        protected override string[] Tabs { get { return new[] { "Presets", "star", "Color", "palette", "Lens", "camera", "Light", "sun", "Weather", "cloud", "World", "map" }; } }
        internal static string LutDir { get { return Suite.Dir("luts"); } } readonly Snapshots saved = new Snapshots("shaders", k => k.StartsWith("fx.v.") && k != "fx.v.quality"); readonly Opt<bool> headset = new Opt<bool>("fx.headset", true), pc = new Opt<bool>("fx.pc", true); readonly Opt<string> took = new Opt<string>("fx.checker", "");
        readonly Scene scene = new Scene(); FxPass pass; bool told, broken; int stamp = -1; string last = "";

        protected override void Ready()
        {
            if (Suite.Get("fx.preset").Length == 0) { Looks.UsePreset("Cinematic"); Looks.On.V = false; } pass = new FxPass(scene); RenderPipelineManager.beginCameraRendering += Before; if (Directory.GetFiles(LutDir).Length == 0) Suite.Background("Sample LUTs", () => Samples(LutDir));
        }
        // Real .cube files, so the LUT part has something to try right away.
        static void Samples(string dir)
        {
            Func<float, float> sm = x => x * x * (3 - 2 * x); var all = new Dictionary<string, Func<float, float, float, Vector3>> { { "Teal and Orange", (r, g, b) => { float l = r * 0.3f + g * 0.59f + b * 0.11f; return new Vector3(Mathf.Lerp(r, sm(r), 0.6f) + (l - 0.5f) * 0.16f, g * 0.98f + 0.01f, b * 0.9f + (0.5f - l) * 0.16f + 0.05f); } }, { "Faded Film", (r, g, b) => new Vector3(0.09f + r * 0.84f, 0.08f + g * 0.84f, 0.11f + b * 0.76f) }, { "Cold Night", (r, g, b) => { float l = r * 0.3f + g * 0.59f + b * 0.11f; return new Vector3(Mathf.Lerp(l, r, 0.55f) * 0.62f, Mathf.Lerp(l, g, 0.6f) * 0.76f, Mathf.Lerp(l, b, 0.7f) * 1.02f + 0.03f); } } };
            foreach (var kv in all) { var s = new System.Text.StringBuilder("TITLE \"" + kv.Key + "\"\nLUT_3D_SIZE 17\n"); for (int b = 0; b < 17; b++) for (int g = 0; g < 17; g++) for (int r = 0; r < 17; r++) { var c = kv.Value(r / 16f, g / 16f, b / 16f); s.Append(Mathf.Clamp01(c.x).ToString("0.0000", Suite.Plain)).Append(' ').Append(Mathf.Clamp01(c.y).ToString("0.0000", Suite.Plain)).Append(' ').Append(Mathf.Clamp01(c.z).ToString("0.0000", Suite.Plain)).Append('\n'); } File.WriteAllText(Path.Combine(dir, kv.Key + ".cube"), s.ToString()); }
        }

        bool Wanted(Camera c)
        {
            if (c.cameraType != CameraType.Game || c.name == "SuiteMapView") return false;
#if SELFTEST
            if (c.name == "TestEye") return true;
#endif
            if (c == Camera.main) return headset.V; return pc.V && (c.name.StartsWith("Fozzy") || c.targetTexture == null);
        }
        void Before(ScriptableRenderContext x, Camera c)
        {
            if (broken || !Looks.On.V || !FxGpu.Ready) return; try { if (!Wanted(c) || c.stereoEnabled && FxGpu.HeadsetFailed) return; var d = c.GetUniversalAdditionalCameraData(); if (d != null && d.renderType == CameraRenderType.Base && d.scriptableRenderer != null) d.scriptableRenderer.EnqueuePass(pass); } catch (Exception e) { broken = true; Suite.Log.LogError("GTFX is off: " + e); }
        }
        protected override void Tick()
        {
            // The Mod Checker has its own simple shader. Both at once would shade everything twice.
            if (CheckerLink.Installed) { string s = CheckerLink.Shader; if (Looks.On.V && s != "Off") { took.V = s; CheckerLink.Shader = "Off"; } else if (!Looks.On.V && took.V.Length > 0) { if (s == "Off") CheckerLink.Shader = took.V; Suite.Put("fx.checker", null); } }
            if (!Looks.On.V) { scene.Off(); return; } FxGpu.Start(); if (FxGpu.Failed && !told) { told = true; Suite.Log.LogError("GTFX could not start: " + FxGpu.Problem); Suite.Say("GTFX does not work on this PC\n" + Suite.Safe(FxGpu.Problem, 60), Ui.Red); }
            scene.Tick(); scene.LutTick();
        }
        protected override void Quit() { if (took.V.Length > 0 && CheckerLink.Installed && CheckerLink.Shader == "Off") { CheckerLink.Shader = took.V; } }

        void Sliders(Page p, string page) { foreach (var f in Looks.All) { if (f.Page != page) continue; var x = f; if (f.Names != null) p.Button(f.Title, f.Names[Mathf.Clamp(Mathf.RoundToInt(f.V.V), 0, f.Names.Length - 1)], () => { x.V.V = (Mathf.RoundToInt(x.V.V) + 1) % x.Names.Length; if (x.Key != "quality") Looks.Changed(); }); else p.Slider(f.Title, f.V.V, f.Min, f.Max, f.Step, f.Step >= 1 ? "0" : f.Step >= 0.1f ? "0.0" : "0.00", v => { x.V.V = v; Looks.Changed(); }); } p.Button("Reset this page", "", () => { foreach (var f in Looks.All) if (f.Page == page) Suite.Put(f.V.Key, null); Looks.Changed(); }); }
        string[] Luts() { var l = new List<string> { "" }; foreach (var f in Directory.GetFiles(LutDir)) { string e = Path.GetExtension(f).ToLowerInvariant(); if (e == ".cube" || e == ".png") l.Add(Path.GetFileName(f)); } return l.ToArray(); }
        void Bring(string text, string from) { try { int n = Looks.Use(Looks.Decode(text)); Looks.Changed(); Looks.On.V = true; Suite.Say("Loaded " + n + " settings" + from, Ui.Green); } catch (Exception e) { Suite.Log.LogWarning("Preset: " + e.Message); Suite.Say("That is not a GTFX preset", Ui.Red); } }
        protected override void Draw(string page, Page p)
        {
            if (saved.DetailPage(p, page, "Preset", "Saved")) { if (page.StartsWith("Preset:")) { string n = page.Substring(7); p.Button("Make a share file", "", () => { var was = Looks.Now(); string pre = Looks.Preset.V; saved.Load(n); string f = Path.Combine(Suite.Dir("shaders"), n + ".fozshader"); File.WriteAllText(f, Looks.FileText(n)); Looks.Use(was); Looks.Preset.V = pre; Suite.Say("Saved " + Path.GetFileName(f), Ui.Green); }); } return; }
            switch (page)
            {
                case "Presets": p.Toggle("GTFX", Looks.On); for (int i = 0; i < Looks.Names.Length; i++) { string n = Looks.Names[i]; p.Tile(n, "", Looks.Colors[i], () => Looks.UsePreset(n), null, Looks.On.V && Looks.Preset.V == n); } p.Go("My presets", saved.Names.Count.ToString(), "Saved"); p.Go("Share", "", "Share"); p.Go("Options", "", "Options"); break;
                case "Color": Sliders(p, page); p.Button("LUT file", Looks.Lut.V.Length == 0 ? "None" : Suite.Safe(Path.GetFileNameWithoutExtension(Looks.Lut.V), 18), () => { var l = Luts(); Looks.Lut.V = l[(Array.IndexOf(l, Looks.Lut.V) + 1) % l.Length]; if (Looks.Lut.V.Length > 0 && Looks.V("lut") <= 0) Looks.Of("lut").V.V = 1; Looks.Changed(); }); p.Button("Open LUT folder", ".cube", () => Suite.OpenFolder(LutDir)); break;
                case "Lens": case "Light": case "Weather": case "World": Sliders(p, page); break;
                case "Saved": saved.ListPage(p, "preset", "Preset"); p.Go("Back", "", "Presets"); break;
                case "Share": p.Note("A code or a file holds a whole look", 1); p.Button("Copy my code", "Clipboard", () => { GUIUtility.systemCopyBuffer = Looks.Code(); Suite.Say("Copied. Send it to a friend", Ui.Green); }); p.Button("Use code from clipboard", "", () => Bring(GUIUtility.systemCopyBuffer, "")); foreach (var f in Directory.GetFiles(Suite.Dir("shaders"), "*.fozshader")) { string x = f; p.Button("Load " + Suite.Safe(Path.GetFileNameWithoutExtension(f), 22), "File", () => { if (new FileInfo(x).Length < 100000) Bring(File.ReadAllText(x), ""); }); } p.Button("Open preset folder", "", () => Suite.OpenFolder(Suite.Dir("shaders"))); p.Go("Back", "", "Presets"); break;
                case "Options": p.Note(FxGpu.Failed ? "Not working: " + Suite.Safe(FxGpu.Problem, 50) : FxGpu.HeadsetFailed ? "The headset view could not be shaded" : FxGpu.Ready ? "Working" : Looks.On.V ? "Getting ready" : "Off", 1); p.Toggle("In my headset", headset); p.Toggle("On PC view and cameras", pc); Sliders(p, "Setup"); p.Go("Back", "", "Presets"); break;
            }
        }
#if SELFTEST
        internal override void Test(string w)
        {
            if (w == "on") Looks.On.V = true; else if (w == "off") Looks.On.V = false; else if (w.StartsWith("preset ")) Looks.UsePreset(w.Substring(7)); else if (w == "none") { Looks.Use(new JObject()); Looks.On.V = true; } else if (w == "state") Suite.Log.LogInfo("TEST gtfx ready " + FxGpu.Ready + " failed " + FxGpu.Problem + " draws " + FxGpu.Draws + " headset " + FxGpu.HeadsetDraws + " open " + scene.Open.ToString("0.0") + " ground " + scene.Ground.ToString("0.0") + " day " + scene.Day + " lut " + scene.LutSize + " found " + scene.Found + " seen " + FxGpu.Seen + " checker " + CheckerLink.Shader + " at " + Camera.main.transform.position + " time " + BetterDayNightManager.instance.currentTimeOfDay);
            else if (w == "code") { var a = Looks.Now().ToString(); string c = Looks.Code(); Looks.Use(new JObject()); Looks.Use(Looks.Decode(c)); Suite.Log.LogInfo("TEST share code " + (Looks.Now().ToString() == a ? "OK" : "FAIL") + " length " + c.Length); } else if (w == "bolt") { Looks.Of("lightning").V.V = 1; }
            else if (w == "outside") { var t = GTPlayer.Instance.transform; int solid = GTPlayer.Instance.locomotionEnabledLayers; var from = Camera.main.transform.position; for (float r = 14; r < 60; r += 3) for (int a = 0; a < 360; a += 20) { var at = from + Quaternion.Euler(0, a, 0) * Vector3.forward * r + Vector3.up * 25; RaycastHit h; if (!Physics.Raycast(at, Vector3.down, out h, 90, solid, QueryTriggerInteraction.Ignore) || h.normal.y < 0.8f) continue; GTPlayer.Instance.TeleportTo(h.point + Vector3.up * 1.2f, t.rotation, false, true); Suite.Log.LogInfo("TEST outside at " + h.point + " on " + h.collider.name); return; } Suite.Log.LogInfo("TEST FAIL nothing outside"); }
            else if (w == "pool") { foreach (var v in UnityEngine.Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None)) { var c = v.GetComponentInChildren<Collider>(); if (c == null || c.bounds.size.x < 4) continue; var to = new Vector3(c.bounds.center.x, c.bounds.max.y + 2.2f, c.bounds.min.z + c.bounds.size.z * 0.2f); GTPlayer.Instance.transform.position += to - Camera.main.transform.position; Suite.Log.LogInfo("TEST pool " + v.name + " " + c.bounds); return; } Suite.Log.LogInfo("TEST no pool loaded"); }
            else if (w.StartsWith("set ")) { Looks.On.V = true; foreach (var part in w.Substring(4).Split(' ')) { int e = part.IndexOf('='); var f = Looks.Of(part.Substring(0, e)); if (f == null) Suite.Log.LogInfo("TEST FAIL no effect " + part); else f.V.V = float.Parse(part.Substring(e + 1), Suite.Plain); } } else if (w.StartsWith("lut ")) { Looks.Lut.V = w.Substring(4); Looks.Of("lut").V.V = 1; Looks.On.V = true; }
        }
#endif
    }
}
