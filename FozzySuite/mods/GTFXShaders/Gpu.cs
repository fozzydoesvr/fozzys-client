using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fozzy
{
    // The order here has to match the cbuffer in Head().
    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct FxFrame { public Matrix4x4 P, InvP, InvV, PrevVP; public Vector4 Full, Half, Quarter, Time, Sun, Bolt, Count, On; public fixed float F[80]; public fixed float Glass[96]; public fixed float Water[32]; }

    // The same way of drawing as the Mod Checker's world light: our own Direct3D 11 steps in the middle of the game's frame.
    // The game's build has no post effects of its own to switch on, so nothing here depends on them.
    internal static unsafe class FxGpu
    {
        [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] code, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint flags, uint flags2, out IntPtr blob, out IntPtr errors);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Event(int id, IntPtr data);

        sealed class Room
        {
            public uint W, H, Format, Samples, DepthFormat; public int Used; public readonly IntPtr[] T = new IntPtr[8], V = new IntPtr[8], G = new IntPtr[8]; public IntPtr Copy, CopyView, Depth;
            public void Drop() { for (int i = 0; i < 8; i++) { Free(G[i]); Free(V[i]); Free(T[i]); } Free(CopyView); Free(Copy); Free(Depth); }
        }
        const int REye = 0, RLight = 1, RSoft = 2, RAir = 3, RAirSoft = 4, RGlowA = 5, RGlowB = 6, RComp = 7;
        const int Eye = 0, EyeMS = 1, Light = 2, Soften = 3, Air = 4, Bright = 5, Spread = 6, Final = 7, Lens = 8, Steps = 9, Slots = 48;
        static readonly string[] entries = { "EyePS", "EyeMSPS", "LightPS", "SoftenPS", "AirPS", "BrightPS", "SpreadPS", "FinalPS", "LensPS" };
        static Guid device1 = new Guid("a04bfb29-08ef-43d6-a49c-a9bdbdcbe686"), device0 = new Guid("db6f6ddb-ac77-4e88-8253-819df9bbf140");
        static readonly byte[][] code = new byte[Steps + 1][]; static readonly IntPtr[] pixel = new IntPtr[Steps]; static readonly Room[] rooms = new Room[5];
        static Event keep; static IntPtr ring, device, context, state, vertex, frame, way, smooth, point, raster, lut, lutView; static int next, clock; static bool made; static volatile bool compiled, stopped; static volatile string problem; static volatile int missed; static byte[] newLut; static int newLutSize; static readonly object lutLock = new object();
        public static IntPtr Callback; public static bool Ready { get { return compiled && !stopped; } } public static bool Failed { get { return stopped; } } public static string Problem { get { return problem; } } public static bool HeadsetFailed { get { return missed >= 240; } } public static void Missed() { if (missed < 240) missed++; } public static volatile int Draws, HeadsetDraws; public static volatile string Seen = "";

        static void* F(IntPtr o, int i) { return (*(void***)o)[i]; }
        static void Free(IntPtr o) { if (o != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(o, 2))(o); }
        static void Must(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " " + hr.ToString("X8")); }
        static void Stop(string why) { problem = why; stopped = true; }
        static string Head()
        {
            var s = new StringBuilder("cbuffer Frame : register(b0) { float4x4 _P, _InvP, _InvV, _PrevVP; float4 _Full, _Half, _Quarter, _Time2, _Sun, _Bolt, _Count, _On; float4 _F[20]; float4x4 _Glass[6]; float4 _Water[8]; }\n");
            foreach (var f in Looks.All) s.Append("#define fx_").Append(f.Key).Append(" _F[").Append(f.Index / 4).Append("].").Append("xyzw"[f.Index % 4]).Append('\n'); return s.ToString();
        }
        public static void Start()
        {
            if (keep != null || stopped) return; if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || IntPtr.Size != 8) { Stop("it needs Direct3D 11, this game is using " + SystemInfo.graphicsDeviceType); return; }
            var tex = new Texture2D(4, 4); IntPtr res = tex.GetNativeTexturePtr(), dev, one; if (res == IntPtr.Zero) { Stop("no graphics device"); return; }
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(res, 3))(res, &dev); int hr; fixed (Guid* id = &device1) hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)F(dev, 0))(dev, id, &one); Free(dev); UnityEngine.Object.Destroy(tex); if (hr < 0) { Stop("this Windows is too old"); return; }
            device = one; ring = Marshal.AllocHGlobal(sizeof(FxFrame) * Slots); keep = Run; Callback = Marshal.GetFunctionPointerForDelegate(keep); Application.quitting += () => stopped = true; string body; using (var s = new StreamReader(typeof(FxGpu).Assembly.GetManifestResourceStream("Gtfx.hlsl"))) body = s.ReadToEnd(); var source = Encoding.ASCII.GetBytes(Head() + body);
            string kept = Path.Combine(Suite.Dir("cache"), "gtfx.bin"); new Thread(() => { try { string mark; using (var h = System.Security.Cryptography.SHA256.Create()) mark = Convert.ToBase64String(h.ComputeHash(source)); if (!Load(kept, mark)) { var other = new Thread(() => { try { code[Last] = Compile(source, entries[Last], "ps_5_0"); } catch (Exception e) { Stop(e.Message); } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }; other.Start(); for (int i = 0; i < Steps; i++) if (i != Last) code[i] = Compile(source, entries[i], "ps_5_0"); code[Steps] = Compile(source, "vert", "vs_5_0"); other.Join(); if (stopped) return; Keep(kept, mark); } compiled = true; } catch (Exception e) { Stop(e.Message); } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }
        // Compiling takes several seconds, so the result is kept until the shader changes.
        static int Last { get { return Math.Max(0, Array.IndexOf(entries, "FinalPS")); } }
        static bool Load(string file, string mark)
        {
            try { if (!File.Exists(file)) return false; using (var r = new BinaryReader(File.OpenRead(file))) { if (r.ReadString() != mark || r.ReadInt32() != Steps + 1) return false; for (int i = 0; i <= Steps; i++) { int n = r.ReadInt32(); if (n < 32 || n > 4000000) return false; var b = r.ReadBytes(n); if (b.Length != n || b[0] != 68 || b[1] != 88 || b[2] != 66 || b[3] != 67) return false; code[i] = b; } return true; } }
            catch (Exception) { return false; }
        }
        static void Keep(string file, string mark) { try { using (var w = new BinaryWriter(File.Create(file + ".new"))) { w.Write(mark); w.Write(Steps + 1); for (int i = 0; i <= Steps; i++) { w.Write(code[i].Length); w.Write(code[i]); } } if (File.Exists(file)) File.Delete(file); File.Move(file + ".new", file); } catch (Exception) { } }
        static byte[] Compile(byte[] source, string entry, string target)
        {
            IntPtr blob, errors; int hr = D3DCompile(source, (IntPtr)source.Length, "Gtfx.hlsl", IntPtr.Zero, IntPtr.Zero, entry, target, 1u << 15, 0, out blob, out errors); string say = errors == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(errors, 3))(errors)); Free(errors); if (hr < 0) throw new InvalidOperationException(entry + ": " + say);
            var b = new byte[(int)((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(blob, 4))(blob)]; Marshal.Copy(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(blob, 3))(blob), b, 0, b.Length); Free(blob); return b;
        }
        public static IntPtr Store(ref FxFrame left, ref FxFrame right) { var at = (FxFrame*)ring + next; next = (next + 2) % Slots; at[0] = left; at[1] = right; return (IntPtr)at; }
        public static void SetLut(byte[] data, int size) { lock (lutLock) { newLut = data; newLutSize = size; } }

        static void Make()
        {
            IntPtr p; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(device, 43))(device, &p); context = p; uint level = ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(device, 37))(device), flags = ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(device, 38))(device) & 1, got;
            fixed (Guid* id = &device0) Must(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint*, uint, uint, Guid*, uint*, IntPtr*, int>)F(device, 47))(device, flags, &level, 1, 7, id, &got, &p), "state"); state = p;
            for (int i = 0; i <= Steps; i++) fixed (byte* b = code[i]) { Must(((delegate* unmanaged[Stdcall]<IntPtr, byte*, IntPtr, IntPtr, IntPtr*, int>)F(device, i == Steps ? 12 : 15))(device, b, (IntPtr)code[i].Length, IntPtr.Zero, &p), "shader"); if (i == Steps) vertex = p; else pixel[i] = p; }
            frame = Constants((uint)sizeof(FxFrame)); way = Constants(16); smooth = Sampler(0x15); point = Sampler(0); uint* r = stackalloc uint[10]; for (int i = 0; i < 10; i++) r[i] = 0; r[0] = 3; r[1] = 1; r[6] = 1; Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr*, int>)F(device, 22))(device, r, &p), "raster"); raster = p; made = true;
        }
        static IntPtr Constants(uint size) { IntPtr p; uint* d = stackalloc uint[6]; d[0] = size; d[1] = 0; d[2] = 4; d[3] = d[4] = d[5] = 0; Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, void*, IntPtr*, int>)F(device, 3))(device, d, null, &p), "constants"); return p; }
        static IntPtr Sampler(uint filter) { IntPtr p; uint* d = stackalloc uint[13]; for (int i = 0; i < 13; i++) d[i] = 0; d[0] = filter; d[1] = d[2] = d[3] = 3; d[5] = d[6] = 1; Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr*, int>)F(device, 23))(device, d, &p), "sampler"); return p; }
        static IntPtr Texture(uint w, uint h, uint format, uint samples, uint quality, uint bind) { IntPtr p; uint* d = stackalloc uint[11]; d[0] = w; d[1] = h; d[2] = d[3] = 1; d[4] = format; d[5] = samples; d[6] = quality; d[7] = 0; d[8] = bind; d[9] = d[10] = 0; Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, void*, IntPtr*, int>)F(device, 5))(device, d, null, &p), "texture"); return p; }
        static IntPtr View(IntPtr t, uint* desc) { IntPtr p; Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 7))(device, t, desc, &p), "view"); return p; }
        static void Sheet(Room r, int i, uint w, uint h, uint format) { IntPtr p; r.T[i] = Texture(w, h, format, 1, 0, 0x28); r.V[i] = View(r.T[i], null); Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 9))(device, r.T[i], null, &p), "target"); r.G[i] = p; }
        static Room Find(uint w, uint h, uint format, uint samples, uint depthFormat)
        {
            int old = 0; clock++; for (int i = 0; i < rooms.Length; i++) { var r = rooms[i]; if (r != null && r.W == w && r.H == h && r.Format == format && r.Samples == samples && r.DepthFormat == depthFormat) { r.Used = clock; return r; } if (rooms[old] != null && (r == null || r.Used < rooms[old].Used)) old = i; }
            if (rooms[old] != null) { rooms[old].Drop(); rooms[old] = null; } var n = new Room { W = w, H = h, Format = format, Samples = samples, DepthFormat = depthFormat, Used = clock }; uint hw = Math.Max(1, w / 2), hh = Math.Max(1, h / 2), qw = Math.Max(1, w / 5), qh = Math.Max(1, h / 5);
            try { n.Copy = Texture(w, h, format, 1, 0, 8); n.CopyView = View(n.Copy, null); Sheet(n, REye, hw, hh, 41); Sheet(n, RLight, hw, hh, 10); Sheet(n, RSoft, hw, hh, 10); Sheet(n, RAir, hw, hh, 10); Sheet(n, RAirSoft, hw, hh, 10); Sheet(n, RGlowA, qw, qh, 26); Sheet(n, RGlowB, qw, qh, 26); Sheet(n, RComp, w, h, 10); } catch (Exception) { n.Drop(); throw; } rooms[old] = n; return n;
        }
        static void Read(uint slot, IntPtr view) { ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 8))(context, slot, 1, &view); }
        static void Fill(IntPtr target, float w, float h, int step)
        {
            float* v = stackalloc float[6]; v[0] = v[1] = 0; v[2] = w; v[3] = h; v[4] = 0; v[5] = 1; ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 1, &target, IntPtr.Zero); ((delegate* unmanaged[Stdcall]<IntPtr, uint, float*, void>)F(context, 44))(context, 1, v);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)F(context, 9))(context, pixel[step], null, 0); ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)F(context, 13))(context, 3, 0); ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 0, null, IntPtr.Zero);
        }
        static void Put(IntPtr buffer, void* data, uint row = 0) { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)F(context, 48))(context, buffer, 0, null, data, row, 0); }
        static uint Loose(uint f) { return f == 19 || f == 20 ? 19u : f == 44 || f == 45 ? 44u : f == 39 || f == 40 ? 39u : f == 53 || f == 55 ? 53u : 0u; }
        static uint Plain(uint f) { return f == 19 ? 21u : f == 44 ? 46u : f == 39 ? 41u : 56u; }
        static void Lut() { byte[] b; int n; lock (lutLock) { b = newLut; n = newLutSize; newLut = null; } if (b == null) return; Free(lutView); Free(lut); lutView = lut = IntPtr.Zero; lut = Texture((uint)(n * n), (uint)n, 28, 1, 0, 8); lutView = View(lut, null); fixed (byte* p = b) Put(lut, p, (uint)(n * n * 4)); }

        static void Run(int id, IntPtr data)
        {
            if (stopped) return; bool headset = (id & 4) != 0, drawn = false; int views = id & 3; IntPtr target = IntPtr.Zero, depth = IntPtr.Zero, colorTex = IntPtr.Zero, depthTex = IntPtr.Zero, depthView = IntPtr.Zero, before = IntPtr.Zero, eyeTarget = IntPtr.Zero;
            try
            {
                if (!made) Make(); ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr*, void>)F(context, 89))(context, 1, &target, &depth); if (target == IntPtr.Zero || depth == IntPtr.Zero) return;
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(target, 7))(target, &colorTex); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(depth, 7))(depth, &depthTex); uint* c = stackalloc uint[11]; uint* d = stackalloc uint[11]; uint* t = stackalloc uint[5]; uint* v = stackalloc uint[6]; uint* z = stackalloc uint[6]; uint* one = stackalloc uint[5]; IntPtr* two = stackalloc IntPtr[2];
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(colorTex, 10))(colorTex, c); ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(depthTex, 10))(depthTex, d); ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(target, 8))(target, t); ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(depth, 8))(depth, z);
                uint loose = Loose(d[4]), first = t[1] == 5 ? t[3] : t[1] == 7 ? t[2] : 0, firstDepth = z[1] == 4 ? z[4] : z[1] == 6 ? z[3] : 0; if (first + views > c[3] || firstDepth + views > d[3] || loose == 0 || c[0] != d[0] || c[1] != d[1]) { Seen = "color " + c[0] + "x" + c[1] + " depth " + d[0] + "x" + d[1] + " format " + d[4]; return; }
                var r = Find(c[0], c[1], t[0], c[5], d[4]); float w = r.W, h = r.H, hw = Math.Max(1, r.W / 2), hh = Math.Max(1, r.H / 2), qw = Math.Max(1, r.W / 5), qh = Math.Max(1, r.H / 5); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, void>)F(context, 131))(context, state, &before); Lut();
                for (uint eye = 0; eye < views; eye++)
                {
                    var f = (FxFrame*)data + eye; uint slice = first + eye, colorPart = slice * c[2], depthPart = (firstDepth + eye) * d[2]; IntPtr goal = target; bool whole = d[3] == 1 && (d[8] & 8) != 0; ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 0, null, IntPtr.Zero); Free(eyeTarget); eyeTarget = IntPtr.Zero; Free(depthView); depthView = IntPtr.Zero;
                    if (c[3] > 1) { IntPtr p; one[0] = t[0]; one[1] = c[5] > 1 ? 7u : 5u; one[2] = c[5] > 1 ? slice : 0; one[3] = c[5] > 1 ? 1 : slice; one[4] = 1; Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 9))(device, colorTex, one, &p), "eye"); goal = eyeTarget = p; }
                    f->Full = new Vector4(w, h, 1f / w, 1f / h); f->Half = new Vector4(hw, hh, 1f / hw, 1f / hh); f->Quarter = new Vector4(qw, qh, 1f / qw, 1f / qh); if (lutView == IntPtr.Zero) f->Count.z = 0;
                    if (c[5] > 1) ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, uint, uint, void>)F(context, 57))(context, r.Copy, 0, colorTex, colorPart, t[0]); else ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, void*, void>)F(context, 46))(context, r.Copy, 0, 0, 0, 0, colorTex, colorPart, null);
                    IntPtr source = depthTex; if (!whole) { if (r.Depth == IntPtr.Zero) r.Depth = Texture(d[0], d[1], loose, d[5], d[6], 0x48); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, void*, void>)F(context, 46))(context, r.Depth, 0, 0, 0, 0, depthTex, depthPart, null); source = r.Depth; }
                    v[0] = Plain(loose); v[1] = d[5] > 1 ? 6u : 4u; v[2] = 0; v[3] = 1; v[4] = v[5] = 0; depthView = View(source, v);
                    Put(frame, f); two[0] = frame; two[1] = way; ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 16))(context, 0, 2, two); two[0] = smooth; two[1] = point; ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 10))(context, 0, 2, two); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)F(context, 11))(context, vertex, null, 0); ((delegate* unmanaged[Stdcall]<IntPtr, uint, void>)F(context, 24))(context, 4); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)F(context, 43))(context, raster);
                    Read(0, r.CopyView); Read(d[5] > 1 ? 5u : 4u, depthView); Fill(r.G[REye], hw, hh, d[5] > 1 ? EyeMS : Eye); Read(1, r.V[REye]);
                    if (f->On.x > 0.5f) { Fill(r.G[RLight], hw, hh, Light); Read(2, r.V[RLight]); Fill(r.G[RSoft], hw, hh, Soften); Read(2, IntPtr.Zero); }
                    if (f->On.y > 0.5f) { Fill(r.G[RAir], hw, hh, Air); Read(2, r.V[RAir]); Fill(r.G[RAirSoft], hw, hh, Soften); Read(2, IntPtr.Zero); }
                    if (f->On.z > 0.5f) { Fill(r.G[RGlowA], qw, qh, Bright); for (int i = 0; i < 2; i++) { float far = 1f + i * 1.5f; Vector4 k = new Vector4(far / qw, 0, 0, 0); Put(way, &k); Read(3, r.V[RGlowA]); Fill(r.G[RGlowB], qw, qh, Spread); Read(3, IntPtr.Zero); k = new Vector4(0, far / qh, 0, 0); Put(way, &k); Read(3, r.V[RGlowB]); Fill(r.G[RGlowA], qw, qh, Spread); Read(3, IntPtr.Zero); } Read(3, r.V[RGlowA]); }
                    Read(2, r.V[RSoft]); Read(7, r.V[RAirSoft]); Read(8, lutView); Fill(r.G[RComp], w, h, Final); Read(6, r.V[RComp]); Fill(goal, w, h, Lens); for (uint i = 0; i < 9; i++) Read(i, IntPtr.Zero); drawn = true; Draws++; if (headset) HeadsetDraws++;
                }
            }
            catch (Exception e) { Stop(e.Message); }
            finally
            {
                if (before != IntPtr.Zero) { IntPtr mine; ((delegate* unmanaged[Stdcall]<IntPtr, void>)F(context, 110))(context); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, void>)F(context, 131))(context, before, &mine); Free(mine); Free(before); }
                if (headset) { if (drawn) missed = 0; else Missed(); } Free(eyeTarget); Free(depthView); Free(depthTex); Free(colorTex); Free(depth); Free(target);
            }
        }
    }

    internal sealed unsafe class FxPass : ScriptableRenderPass
    {
        sealed class Data { public TextureHandle Color, Depth; public FxFrame Frame, Other; public int Views; }
        readonly BaseRenderFunc<Data, UnsafeGraphContext> draw; readonly Scene scene; readonly Dictionary<int, KeyValuePair<int, Matrix4x4>> was = new Dictionary<int, KeyValuePair<int, Matrix4x4>>();
        public FxPass(Scene s) { scene = s; draw = Draw; renderPassEvent = RenderPassEvent.BeforeRenderingTransparents; requiresIntermediateTexture = true; }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>(); var cam = frame.Get<UniversalCameraData>(); bool headset = cam.xr != null && cam.xr.enabled; if (res.isActiveTargetBackBuffer || !res.activeDepthTexture.IsValid()) { if (headset) FxGpu.Missed(); return; } Data p;
            using (var b = graph.AddUnsafePass<Data>("Fozzy GTFX", out p)) { p.Color = res.activeColorTexture; p.Depth = res.activeDepthTexture; int views = headset && cam.xr.singlePassEnabled ? Mathf.Clamp(cam.xr.viewCount, 1, 2) : 1; p.Views = views | (headset ? 4 : 0); p.Frame = Build(cam, 0, headset); p.Other = views > 1 ? Build(cam, 1, headset) : p.Frame; b.UseTexture(p.Color, AccessFlags.ReadWrite); b.UseTexture(p.Depth, AccessFlags.ReadWrite); b.AllowPassCulling(false); b.SetRenderFunc(draw); }
        }
        FxFrame Build(UniversalCameraData cam, int eye, bool headset)
        {
            var m = GL.GetGPUProjectionMatrix(cam.GetProjectionMatrix(eye), true); var view = cam.GetViewMatrix(eye); var vp = m * view; int id = cam.camera.GetInstanceID() * 2 + eye; KeyValuePair<int, Matrix4x4> old; var prev = was.TryGetValue(id, out old) && Time.frameCount - old.Key < 4 ? old.Value : vp; if (was.Count > 40) was.Clear(); was[id] = new KeyValuePair<int, Matrix4x4>(Time.frameCount, vp);
            var f = new FxFrame { P = m, InvP = m.inverse, InvV = view.inverse, PrevVP = prev, Time = new Vector4(Time.unscaledTime % 1000f, headset ? 0 : 1, scene.Flash, scene.Open), Sun = new Vector4(scene.Sun.x, scene.Sun.y, scene.Sun.z, scene.Ground), Bolt = new Vector4(scene.BoltAt, scene.BoltSeed, scene.Focus(cam.camera), scene.Day), Count = new Vector4(scene.Panes.Count, scene.Pools.Count / 2, scene.LutSize, scene.Under(cam.camera) ? 1 : 0), On = scene.On };
            var v = scene.Values; for (int i = 0; i < 80 && i < v.Length; i++) f.F[i] = v[i]; for (int g = 0; g < scene.Panes.Count && g < 6; g++) { var x = scene.Panes[g]; for (int i = 0; i < 16; i++) f.Glass[g * 16 + i] = x[i]; } for (int w = 0; w < scene.Pools.Count && w < 8; w++) for (int i = 0; i < 4; i++) f.Water[w * 4 + i] = scene.Pools[w][i]; return f;
        }
        void Draw(Data p, UnsafeGraphContext context) { var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd); cmd.SetRenderTarget(p.Color, p.Depth, 0, CubemapFace.Unknown, (p.Views & 3) > 1 ? -1 : 0); cmd.IssuePluginEventAndData(FxGpu.Callback, p.Views, FxGpu.Store(ref p.Frame, ref p.Other)); }
    }
}
