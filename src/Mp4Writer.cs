using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace FozzysModChecker
{
    public sealed unsafe class Mp4Writer
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, uint size);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IntPtr s);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int size, out IntPtr b);
        [DllImport("mfreadwrite.dll")] static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr stream, IntPtr attributes, out IntPtr writer);
        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr r, uint mode);
        [DllImport("ole32.dll")] static extern void CoUninitialize();

        static readonly Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            BitRate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
            FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
            PixelAspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Stride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            Channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), SampleRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"),
            BitsPerSample = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), BlockAlign = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d"),
            BytesPerSecond = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731"), Hardware = new Guid("a634a91c-822b-41b9-a494-4de4643612b0"),
            Video = new Guid("73646976-0000-0010-8000-00AA00389B71"), Audio = new Guid("73647561-0000-0010-8000-00AA00389B71"),
            H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"), Rgb32 = new Guid("00000016-0000-0010-8000-00AA00389B71"),
            Pcm = new Guid("00000001-0000-0010-8000-00AA00389B71"), Aac = new Guid("00001610-0000-0010-8000-00AA00389B71");

        struct Item { public byte[] Data; public int Length; public long Time, Duration, At; public bool IsAudio; }

        readonly int width, height, fps, rate;
        readonly string path;
        readonly Queue<Item> queue = new Queue<Item>();
        readonly Stack<byte[]> spare = new Stack<byte[]>();
        readonly Queue<Item> held = new Queue<Item>();
        readonly VoiceMix voice;
        readonly int most;
        readonly Thread thread;
        int waitingFrames;
        long audioFrames;
        bool closing;
        public volatile string Error;
        public volatile bool Finished;
        public int Written, Dropped;

        public Mp4Writer(string file, int w, int h, int framesPerSecond, int audioRate)
        {
            path = file; width = w; height = h; fps = framesPerSecond; rate = audioRate;
            voice = rate == 0 ? null : new VoiceMix(rate);
            most = Math.Max(8, Math.Min(24, 100000000 / FrameBytes));
            thread = new Thread(Run) { IsBackground = true, Name = "Fozzys camera writer" };
            thread.Start();
        }

        public int FrameBytes { get { return width * height * 4; } }

        public byte[] Rent()
        {
            lock (queue)
            {
                if (closing || Error != null) return null;
                if (waitingFrames >= most) { Dropped++; return null; }
                return spare.Count > 0 ? spare.Pop() : new byte[FrameBytes];
            }
        }

        public void AddFrame(byte[] rented, long slot)
        {
            lock (queue)
            {
                if (closing) return;
                waitingFrames++;
                queue.Enqueue(new Item { Data = rented, Length = FrameBytes, Time = slot * 10000000L / fps, Duration = 10000000L / fps });
                Monitor.Pulse(queue);
            }
        }

        public void AddAudio(float[] data, int channels, double seconds)
        {
            if (rate == 0 || channels < 1) return;
            int n = data.Length / channels;
            var pcm = new byte[n * 4];
            for (int i = 0; i < n; i++)
            {
                short l = ToShort(data[i * channels]), r = ToShort(data[i * channels + (channels > 1 ? 1 : 0)]);
                pcm[i * 4] = (byte)l; pcm[i * 4 + 1] = (byte)(l >> 8); pcm[i * 4 + 2] = (byte)r; pcm[i * 4 + 3] = (byte)(r >> 8);
            }
            lock (queue)
            {
                if (closing || Error != null) return;
                long missing = (long)(seconds * rate) - n - audioFrames;
                if (missing > rate / 5) QueueAudio(new byte[Math.Min(missing, rate * 5L) * 4]);
                QueueAudio(pcm);
                Monitor.Pulse(queue);
            }
        }

        public void AddVoice(float[] data, int frames, int channels, int inputRate, double endSeconds, float volume)
        {
            if (voice != null) lock (queue) voice.Add(data, frames, channels, inputRate, endSeconds, volume);
        }

        void Flush(long keep)
        {
            while (held.Count > 0 && audioFrames - held.Peek().At - held.Peek().Length / 4 >= keep)
            {
                var item = held.Dequeue();
                voice.Mix(item.Data, item.At);
                queue.Enqueue(item);
            }
        }

        void QueueAudio(byte[] pcm)
        {
            long n = pcm.Length / 4;
            held.Enqueue(new Item { Data = pcm, Length = pcm.Length, Time = audioFrames * 10000000L / rate, Duration = n * 10000000L / rate, At = audioFrames, IsAudio = true });
            audioFrames += n;
            Flush(rate * 3L / 10);
        }

        static short ToShort(float f) { return (short)(Math.Max(-1f, Math.Min(1f, f)) * 32767f); }

        public bool Close(int waitMs)
        {
            lock (queue) { Flush(0); closing = true; Monitor.PulseAll(queue); }
            return waitMs <= 0 ? Finished : thread.Join(waitMs);
        }

        static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " failed (0x" + hr.ToString("X8") + ")"); }
        static void** Table(IntPtr p) { return *(void***)p; }
        static void Release(ref IntPtr p) { if (p != IntPtr.Zero) { ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Table(p)[2])(p); p = IntPtr.Zero; } }
        static void SetInt(IntPtr a, Guid k, uint v) { Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, int>)Table(a)[21])(a, &k, v), "SetUINT32"); }
        static void SetPair(IntPtr a, Guid k, uint high, uint low) { Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, ulong, int>)Table(a)[22])(a, &k, (ulong)high << 32 | low), "SetUINT64"); }
        static void SetGuid(IntPtr a, Guid k, Guid v) { Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, int>)Table(a)[24])(a, &k, &v), "SetGUID"); }

        IntPtr VideoType(bool output)
        {
            IntPtr t; Check(MFCreateMediaType(out t), "MediaType");
            SetGuid(t, Major, Video); SetGuid(t, Sub, output ? H264 : Rgb32);
            SetInt(t, Interlace, 2);
            SetPair(t, FrameSize, (uint)width, (uint)height); SetPair(t, FrameRate, (uint)fps, 1); SetPair(t, PixelAspect, 1, 1);
            if (output) SetInt(t, BitRate, (uint)Math.Min(40000000L, (long)width * height * fps / 5 + 1000000));
            else SetInt(t, Stride, unchecked((uint)(-width * 4)));
            return t;
        }

        IntPtr AudioType(bool output)
        {
            IntPtr t; Check(MFCreateMediaType(out t), "MediaType");
            SetGuid(t, Major, Audio); SetGuid(t, Sub, output ? Aac : Pcm);
            SetInt(t, BitsPerSample, 16); SetInt(t, SampleRate, (uint)rate); SetInt(t, Channels, 2);
            if (output) SetInt(t, BytesPerSecond, 20000);
            else { SetInt(t, BlockAlign, 4); SetInt(t, BytesPerSecond, (uint)rate * 4); }
            return t;
        }

        static uint AddStream(IntPtr writer, IntPtr output, IntPtr input, string what)
        {
            uint index;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, int>)Table(writer)[3])(writer, output, &index), what + " output");
            Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)Table(writer)[4])(writer, index, input, IntPtr.Zero), what + " input");
            Release(ref output); Release(ref input);
            return index;
        }

        static void Write(IntPtr writer, uint stream, Item item)
        {
            IntPtr buffer = IntPtr.Zero, sample = IntPtr.Zero;
            try
            {
                Check(MFCreateMemoryBuffer(item.Length, out buffer), "Buffer");
                IntPtr p; int max, cur;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int*, int*, int>)Table(buffer)[3])(buffer, &p, &max, &cur), "Lock");
                Marshal.Copy(item.Data, 0, p, item.Length);
                ((delegate* unmanaged[Stdcall]<IntPtr, int>)Table(buffer)[4])(buffer);
                Check(((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Table(buffer)[6])(buffer, item.Length), "Length");
                Check(MFCreateSample(out sample), "Sample");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Table(sample)[42])(sample, buffer), "AddBuffer");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Table(sample)[36])(sample, item.Time), "Time");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Table(sample)[38])(sample, item.Duration), "Duration");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int>)Table(writer)[6])(writer, stream, sample), "WriteSample");
            }
            finally { Release(ref sample); Release(ref buffer); }
        }

        void Run()
        {
            IntPtr writer = IntPtr.Zero, attributes = IntPtr.Zero;
            bool com = false, started = false;
            try
            {
                com = CoInitializeEx(IntPtr.Zero, 0) >= 0;
                Check(MFStartup(0x00020070, 0), "MFStartup"); started = true;
                Check(MFCreateAttributes(out attributes, 1), "Attributes");
                SetInt(attributes, Hardware, 1);
                Check(MFCreateSinkWriterFromURL(path, IntPtr.Zero, attributes, out writer), "Create file");
                uint video = AddStream(writer, VideoType(true), VideoType(false), "Video");
                uint audio = rate == 0 ? 0 : AddStream(writer, AudioType(true), AudioType(false), "Audio");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)Table(writer)[5])(writer), "BeginWriting");
                while (true)
                {
                    Item item;
                    lock (queue)
                    {
                        while (queue.Count == 0 && !closing) Monitor.Wait(queue);
                        if (queue.Count == 0) break;
                        item = queue.Dequeue();
                    }
                    Write(writer, item.IsAudio ? audio : video, item);
                    if (item.IsAudio) continue;
                    lock (queue) { waitingFrames--; Written++; spare.Push(item.Data); }
                }
                if (Written == 0) throw new InvalidOperationException("No frames were recorded");
                Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)Table(writer)[11])(writer), "Finalize");
            }
            catch (Exception e) { Error = e.Message; }
            finally
            {
                Release(ref writer); Release(ref attributes);
                if (started) MFShutdown();
                if (com) CoUninitialize();
                lock (queue) { queue.Clear(); spare.Clear(); }
                Finished = true;
            }
        }
    }
}