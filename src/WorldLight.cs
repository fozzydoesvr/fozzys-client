using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace FozzysModChecker
{
    [StructLayout(LayoutKind.Sequential)]
    struct LightFrame { public Matrix4x4 P, InvP, InvV; public Vector4 Full, Half, Quarter, Tune, Time; }

    static unsafe class Gpu
    {
        [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] code, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint flags, uint flags2, out IntPtr blob, out IntPtr errors);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Event(int id, IntPtr data);

        sealed class Room
        {
            public uint W, H, Format, Samples, DepthFormat; public int Used;
            public IntPtr Copy, CopyView, Eye, EyeView, EyeTarget, Light, LightView, LightTarget, Soft, SoftView, SoftTarget, GlowA, GlowAView, GlowATarget, GlowB, GlowBView, GlowBTarget, Depth;
            public IntPtr[] Everything() { return new[] { CopyView, Copy, EyeTarget, EyeView, Eye, LightTarget, LightView, Light, SoftTarget, SoftView, Soft, GlowATarget, GlowAView, GlowA, GlowBTarget, GlowBView, GlowB, Depth }; }
        }

        const int Eye = 0, EyeMS = 1, Light = 2, Soften = 3, Bright = 4, Spread = 5, Final = 6, Slots = 64;
        static readonly string[] Entries = { "EyePS", "EyeMSPS", "LightPS", "SoftenPS", "BrightPS", "SpreadPS", "FinalPS" };
        static Guid device1 = new Guid("a04bfb29-08ef-43d6-a49c-a9bdbdcbe686"), device0 = new Guid("db6f6ddb-ac77-4e88-8253-819df9bbf140");

        static readonly byte[][] code = new byte[8][];
        static readonly IntPtr[] pixel = new IntPtr[7];
        static readonly Room[] rooms = new Room[5];
        static Event keep;
        static IntPtr ring, device, context, state, vertex, frame, way, smooth, point, raster;
        static int next, clock;
        static bool made;
        static volatile bool compiled, stopped;
        static volatile string problem;
        static volatile int missed;
        public static bool HeadsetFailed { get { return missed >= 240; } }
        public static void Missed() { if (missed < 240) missed++; }
        public static IntPtr Callback { get; private set; }
        public static bool Ready { get { return compiled && !stopped; } }
        public static bool Failed { get { return stopped; } }
        public static string Problem { get { return problem; } }
#if SELFTEST
        public static volatile int Draws, HeadsetDraws;
        public static volatile string Seen = "";
#endif

        static void* F(IntPtr o, int i) { return (*(void***)o)[i]; }
        static void Free(IntPtr o) { if (o != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(o, 2))(o); }
        static void Must(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " " + hr.ToString("X8")); }
        static void Stop(string why) { problem = why; stopped = true; }

        public static void Start()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || IntPtr.Size != 8) { Stop("needs Direct3D 11"); return; }
            var tex = new Texture2D(4, 4);
            IntPtr res = tex.GetNativeTexturePtr(), dev, one;
            if (res == IntPtr.Zero) { Stop("no graphics device"); return; }
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(res, 3))(res, &dev);
            int hr; fixed (Guid* id = &device1) hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)F(dev, 0))(dev, id, &one);
            Free(dev); UnityEngine.Object.Destroy(tex);
            if (hr < 0) { Stop("Windows is too old"); return; }
            device = one;
            ring = Marshal.AllocHGlobal(sizeof(LightFrame) * Slots);
            keep = Run; Callback = Marshal.GetFunctionPointerForDelegate(keep);
            Application.quitting += () => stopped = true;
            byte[] source;
            using (var s = typeof(Gpu).Assembly.GetManifestResourceStream("World.hlsl"))
            using (var m = new MemoryStream()) { s.CopyTo(m); source = m.ToArray(); }
            new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < 7; i++) code[i] = Compile(source, Entries[i], "ps_5_0");
                    code[7] = Compile(source, "vert", "vs_5_0");
                    compiled = true;
                }
                catch (Exception e) { Stop(e.Message); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        static byte[] Compile(byte[] source, string entry, string target)
        {
            IntPtr blob, errors;
            int hr = D3DCompile(source, (IntPtr)source.Length, "World.hlsl", IntPtr.Zero, IntPtr.Zero, entry, target, 1u << 15, 0, out blob, out errors);
            string say = errors == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(errors, 3))(errors));
            Free(errors);
            if (hr < 0) throw new InvalidOperationException(entry + ": " + say);
            var bytes = new byte[(int)((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(blob, 4))(blob)];
            Marshal.Copy(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)F(blob, 3))(blob), bytes, 0, bytes.Length);
            Free(blob);
            return bytes;
        }

        public static IntPtr Store(ref LightFrame left, ref LightFrame right)
        {
            var at = (LightFrame*)ring + next;
            next = (next + 2) % Slots;
            at[0] = left; at[1] = right;
            return (IntPtr)at;
        }

        static void Make()
        {
            IntPtr p;
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(device, 43))(device, &p); context = p;
            uint level = ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(device, 37))(device), flags = ((delegate* unmanaged[Stdcall]<IntPtr, uint>)F(device, 38))(device) & 1, got;
            fixed (Guid* id = &device0) Must(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint*, uint, uint, Guid*, uint*, IntPtr*, int>)F(device, 47))(device, flags, &level, 1, 7, id, &got, &p), "state");
            state = p;
            for (int i = 0; i < 8; i++)
                fixed (byte* b = code[i])
                {
                    Must(((delegate* unmanaged[Stdcall]<IntPtr, byte*, IntPtr, IntPtr, IntPtr*, int>)F(device, i == 7 ? 12 : 15))(device, b, (IntPtr)code[i].Length, IntPtr.Zero, &p), "shader");
                    if (i == 7) vertex = p; else pixel[i] = p;
                }
            frame = Constants((uint)sizeof(LightFrame)); way = Constants(16);
            smooth = Sampler(0x15); point = Sampler(0);
            uint* r = stackalloc uint[10]; for (int i = 0; i < 10; i++) r[i] = 0;
            r[0] = 3; r[1] = 1; r[6] = 1;
            Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr*, int>)F(device, 22))(device, r, &p), "raster"); raster = p;
            made = true;
        }

        static IntPtr Constants(uint size)
        {
            IntPtr p; uint* d = stackalloc uint[6]; d[0] = size; d[1] = 0; d[2] = 4; d[3] = 0; d[4] = 0; d[5] = 0;
            Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, void*, IntPtr*, int>)F(device, 3))(device, d, null, &p), "constants");
            return p;
        }

        static IntPtr Sampler(uint filter)
        {
            IntPtr p; uint* d = stackalloc uint[13]; for (int i = 0; i < 13; i++) d[i] = 0;
            d[0] = filter; d[1] = d[2] = d[3] = 3; d[5] = 1; d[6] = 1;
            Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr*, int>)F(device, 23))(device, d, &p), "sampler");
            return p;
        }

        static IntPtr Texture(uint w, uint h, uint format, uint samples, uint quality, uint bind)
        {
            IntPtr p; uint* d = stackalloc uint[11];
            d[0] = w; d[1] = h; d[2] = 1; d[3] = 1; d[4] = format; d[5] = samples; d[6] = quality; d[7] = 0; d[8] = bind; d[9] = 0; d[10] = 0;
            Must(((delegate* unmanaged[Stdcall]<IntPtr, uint*, void*, IntPtr*, int>)F(device, 5))(device, d, null, &p), "texture");
            return p;
        }

        static IntPtr View(IntPtr texture, uint* desc)
        {
            IntPtr p; Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 7))(device, texture, desc, &p), "view"); return p;
        }

        static void Sheet(uint w, uint h, uint format, out IntPtr texture, out IntPtr view, out IntPtr target)
        {
            IntPtr p; view = target = IntPtr.Zero;
            texture = Texture(w, h, format, 1, 0, 0x28); view = View(texture, null);
            Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 9))(device, texture, null, &p), "target"); target = p;
        }

        static Room Find(uint w, uint h, uint format, uint samples, uint depthFormat)
        {
            int old = 0; clock++;
            for (int i = 0; i < rooms.Length; i++)
            {
                var r = rooms[i];
                if (r != null && r.W == w && r.H == h && r.Format == format && r.Samples == samples && r.DepthFormat == depthFormat) { r.Used = clock; return r; }
                if (rooms[old] != null && (r == null || r.Used < rooms[old].Used)) old = i;
            }
            if (rooms[old] != null) { foreach (var o in rooms[old].Everything()) Free(o); rooms[old] = null; }
            var n = rooms[old] = new Room { W = w, H = h, Format = format, Samples = samples, DepthFormat = depthFormat, Used = clock };
            uint hw = Math.Max(1, w / 2), hh = Math.Max(1, h / 2), qw = Math.Max(1, w / 5), qh = Math.Max(1, h / 5);
            n.Copy = Texture(w, h, format, 1, 0, 8); n.CopyView = View(n.Copy, null);
            Sheet(hw, hh, 41, out n.Eye, out n.EyeView, out n.EyeTarget);
            Sheet(hw, hh, 10, out n.Light, out n.LightView, out n.LightTarget);
            Sheet(hw, hh, 10, out n.Soft, out n.SoftView, out n.SoftTarget);
            Sheet(qw, qh, 26, out n.GlowA, out n.GlowAView, out n.GlowATarget);
            Sheet(qw, qh, 26, out n.GlowB, out n.GlowBView, out n.GlowBTarget);
            return n;
        }

        static void Read(uint slot, IntPtr view) { ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 8))(context, slot, 1, &view); }
        static void Fill(IntPtr target, float w, float h, int step)
        {
            float* v = stackalloc float[6]; v[0] = 0; v[1] = 0; v[2] = w; v[3] = h; v[4] = 0; v[5] = 1;
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 1, &target, IntPtr.Zero);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, float*, void>)F(context, 44))(context, 1, v);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)F(context, 9))(context, pixel[step], null, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)F(context, 13))(context, 3, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 0, null, IntPtr.Zero);
        }
        static void Put(IntPtr buffer, void* data) { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)F(context, 48))(context, buffer, 0, null, data, 0, 0); }

        static uint Loose(uint f) { return f == 19 || f == 20 ? 19u : f == 44 || f == 45 ? 44u : f == 39 || f == 40 ? 39u : f == 53 || f == 55 ? 53u : 0u; }
        static uint Plain(uint f) { return f == 19 ? 21u : f == 44 ? 46u : f == 39 ? 41u : 56u; }

        static void Run(int id, IntPtr data)
        {
            if (stopped) return;
            bool headset = (id & 4) != 0, drawn = false; int views = id & 3;
            IntPtr target = IntPtr.Zero, depth = IntPtr.Zero, colorTex = IntPtr.Zero, depthTex = IntPtr.Zero, depthView = IntPtr.Zero, before = IntPtr.Zero, eyeTarget = IntPtr.Zero;
            try
            {
                if (!made) Make();
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr*, void>)F(context, 89))(context, 1, &target, &depth);
                if (target == IntPtr.Zero || depth == IntPtr.Zero) { Say("nothing bound"); return; }
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(target, 7))(target, &colorTex);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, void>)F(depth, 7))(depth, &depthTex);
                uint* c = stackalloc uint[11]; uint* d = stackalloc uint[11]; uint* t = stackalloc uint[5]; uint* v = stackalloc uint[6]; uint* z = stackalloc uint[6]; uint* one = stackalloc uint[5]; IntPtr* two = stackalloc IntPtr[2];
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(colorTex, 10))(colorTex, c);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(depthTex, 10))(depthTex, d);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(target, 8))(target, t);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, void>)F(depth, 8))(depth, z);
                uint loose = Loose(d[4]), first = t[1] == 5 ? t[3] : t[1] == 7 ? t[2] : 0, firstDepth = z[1] == 4 ? z[4] : z[1] == 6 ? z[3] : 0;
                Say("color " + c[0] + "x" + c[1] + " format " + c[4] + " view " + t[0] + " samples " + c[5] + " slices " + c[3] + " first " + first + " kind " + t[1] + " views " + views + " headset " + headset + " | depth " + d[0] + "x" + d[1] + " format " + d[4] + " samples " + d[5] + " bind " + d[8] + " slices " + d[3]);
                if (first + views > c[3] || firstDepth + views > d[3] || loose == 0 || c[0] != d[0] || c[1] != d[1]) return;
                var r = Find(c[0], c[1], t[0], c[5], d[4]);

                float w = r.W, h = r.H, hw = Math.Max(1, r.W / 2), hh = Math.Max(1, r.H / 2), qw = Math.Max(1, r.W / 5), qh = Math.Max(1, r.H / 5);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, void>)F(context, 131))(context, state, &before);
                for (uint eye = 0; eye < views; eye++)
                {
                var f = (LightFrame*)data + eye; uint slice = first + eye, colorPart = slice * c[2], depthPart = (firstDepth + eye) * d[2];
                IntPtr goal = target; bool whole = d[3] == 1 && (d[8] & 8) != 0;
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)F(context, 33))(context, 0, null, IntPtr.Zero);
                Free(eyeTarget); eyeTarget = IntPtr.Zero; Free(depthView); depthView = IntPtr.Zero;
                if (c[3] > 1)
                {
                    IntPtr p; one[0] = t[0]; one[1] = c[5] > 1 ? 7u : 5u; one[2] = c[5] > 1 ? slice : 0; one[3] = c[5] > 1 ? 1 : slice; one[4] = 1;
                    Must(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, IntPtr*, int>)F(device, 9))(device, colorTex, one, &p), "eye"); goal = eyeTarget = p;
                }
                f->Full = new Vector4(w, h, 1f / w, 1f / h); f->Half = new Vector4(hw, hh, 1f / hw, 1f / hh); f->Quarter = new Vector4(qw, qh, 1f / qw, 1f / qh);

                if (c[5] > 1) ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, uint, uint, void>)F(context, 57))(context, r.Copy, 0, colorTex, colorPart, t[0]);
                else ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, void*, void>)F(context, 46))(context, r.Copy, 0, 0, 0, 0, colorTex, colorPart, null);
                IntPtr source = depthTex;
                if (!whole)
                {
                    if (r.Depth == IntPtr.Zero) r.Depth = Texture(d[0], d[1], loose, d[5], d[6], 0x48);
                    ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, void*, void>)F(context, 46))(context, r.Depth, 0, 0, 0, 0, depthTex, depthPart, null);
                    source = r.Depth;
                }
                v[0] = Plain(loose); v[1] = d[5] > 1 ? 6u : 4u; v[2] = 0; v[3] = 1; v[4] = 0; v[5] = 0;
                depthView = View(source, v);

                Put(frame, f);
                two[0] = frame; two[1] = way; ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 16))(context, 0, 2, two);
                two[0] = smooth; two[1] = point; ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)F(context, 10))(context, 0, 2, two);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)F(context, 11))(context, vertex, null, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, void>)F(context, 24))(context, 4);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)F(context, 43))(context, raster);

                Read(0, r.CopyView); Read(d[5] > 1 ? 5u : 4u, depthView);
                Fill(r.EyeTarget, hw, hh, d[5] > 1 ? EyeMS : Eye);
                Read(1, r.EyeView); Fill(r.LightTarget, hw, hh, Light);
                Read(2, r.LightView); Fill(r.SoftTarget, hw, hh, Soften);
                Fill(r.GlowATarget, qw, qh, Bright);
                for (int i = 0; i < 2; i++)
                {
                    float far = 1f + i * 1.5f; Vector4 k;
                    k = new Vector4(far / qw, 0, 0, 0); Put(way, &k); Read(3, r.GlowAView); Fill(r.GlowBTarget, qw, qh, Spread); Read(3, IntPtr.Zero);
                    k = new Vector4(0, far / qh, 0, 0); Put(way, &k); Read(3, r.GlowBView); Fill(r.GlowATarget, qw, qh, Spread); Read(3, IntPtr.Zero);
                }
                Read(2, r.SoftView);
                Read(3, r.GlowAView);
                Fill(goal, w, h, Final);
                for (uint i = 0; i < 6; i++) Read(i, IntPtr.Zero);
                drawn = true;
#if SELFTEST
                Draws++; if (headset) HeadsetDraws++;
#endif
                }
            }
            catch (Exception e) { Stop(e.Message); }
            finally
            {
                if (before != IntPtr.Zero)
                {
                    IntPtr mine;
                    ((delegate* unmanaged[Stdcall]<IntPtr, void>)F(context, 110))(context);
                    ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, void>)F(context, 131))(context, before, &mine);
                    Free(mine); Free(before);
                }
                if (headset) { if (drawn) missed = 0; else Missed(); }
                Free(eyeTarget); Free(depthView); Free(depthTex); Free(colorTex); Free(depth); Free(target);
            }
        }

        [System.Diagnostics.Conditional("SELFTEST")]
        static void Say(string what)
        {
#if SELFTEST
            if (Seen.Length < 3000 && !Seen.Contains(what)) Seen += " || " + what;
#endif
        }
    }

    sealed class WorldPass : ScriptableRenderPass
    {
        sealed class Data { public TextureHandle Color, Depth; public LightFrame Frame, Other; public int Views; }
        readonly BaseRenderFunc<Data, UnsafeGraphContext> draw;
        bool horror;
#if SELFTEST
        static readonly System.Collections.Generic.HashSet<string> told = new System.Collections.Generic.HashSet<string>();
#endif

        public WorldPass()
        {
            draw = Draw;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
        }

        public void Style(bool scary) { horror = scary; }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>();
            var cam = frame.Get<UniversalCameraData>();
#if SELFTEST
            if (told.Add(cam.camera.name)) Plugin.Log.LogInfo("SHADE pass " + cam.camera.name + " back " + res.isActiveTargetBackBuffer + " depth " + res.activeDepthTexture.IsValid() + " xr " + (cam.xr != null && cam.xr.enabled));
#endif
            bool headset = cam.xr != null && cam.xr.enabled;
            if (res.isActiveTargetBackBuffer || !res.activeDepthTexture.IsValid()) { if (headset) Gpu.Missed(); return; }
            Data p;
            using (var b = graph.AddUnsafePass<Data>("Fozzy world light", out p))
            {
                p.Color = res.activeColorTexture; p.Depth = res.activeDepthTexture;
                int views = headset && cam.xr.singlePassEnabled ? Mathf.Clamp(cam.xr.viewCount, 1, 2) : 1;
                p.Views = views | (headset ? 4 : 0);
                p.Frame = Light(cam, 0, headset); p.Other = views > 1 ? Light(cam, 1, headset) : p.Frame;
                b.UseTexture(p.Color, AccessFlags.ReadWrite); b.UseTexture(p.Depth, AccessFlags.ReadWrite);
                b.AllowPassCulling(false);
                b.SetRenderFunc(draw);
            }
        }

        LightFrame Light(UniversalCameraData cam, int eye, bool headset)
        {
            var m = GL.GetGPUProjectionMatrix(cam.GetProjectionMatrix(eye), true);
            return new LightFrame
            {
                P = m, InvP = m.inverse, InvV = cam.GetViewMatrix(eye).inverse,
                Tune = horror ? new Vector4(1.25f, 1.3f, 0f, 0.35f) : new Vector4(1f, 1f, 0f, 0.5f),
                Time = new Vector4(Time.unscaledTime % 600f, horror ? 1f : 0f, headset ? 0f : 1f, 0f)
            };
        }

        void Draw(Data p, UnsafeGraphContext context)
        {
            var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
            cmd.SetRenderTarget(p.Color, p.Depth, 0, CubemapFace.Unknown, (p.Views & 3) > 1 ? -1 : 0);
            cmd.IssuePluginEventAndData(Gpu.Callback, p.Views, Gpu.Store(ref p.Frame, ref p.Other));
        }
    }
}
