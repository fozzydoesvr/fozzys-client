using System;

namespace FozzysModChecker
{
    public sealed class VoiceMix
    {
        readonly int rate;
        readonly float[] ring;
        long first = -1, written;
        double phase;
        float last;
        public int Jumps;

        public VoiceMix(int outputRate) { rate = outputRate; ring = new float[outputRate * 3]; }

        public void Add(float[] data, int frames, int channels, int inputRate, double endSeconds, float volume)
        {
            if (frames < 1 || channels < 1 || inputRate < 1) return;
            double step = inputRate / (double)rate;
            long due = (long)((endSeconds - frames / (double)inputRate) * rate);
            if (first < 0) { first = written = Math.Max(0, due); }
            else if (Math.Abs(written - due) > rate / 8)
            {
                Jumps++;
                long to = Math.Max(0, due);
                for (long i = Math.Max(written, to - ring.Length); i < to; i++) ring[i % ring.Length] = 0f;
                if (to < first) first = to;
                written = to; phase = 0; last = 0;
            }
            while (phase < frames)
            {
                int at = (int)phase;
                float now = data[at * channels], before = at == 0 ? last : data[(at - 1) * channels];
                ring[written++ % ring.Length] = (before + (now - before) * (float)(phase - at)) * volume;
                phase += step;
            }
            phase -= frames;
            last = data[(frames - 1) * channels];
        }

        public void Mix(byte[] pcm, long start)
        {
            if (first < 0) return;
            int n = pcm.Length / 4;
            for (int i = 0; i < n; i++)
            {
                long at = start + i;
                if (at < first || at >= written || at < written - ring.Length) continue;
                float voice = ring[at % ring.Length];
                Put(pcm, i * 4, voice); Put(pcm, i * 4 + 2, voice);
            }
        }

        static void Put(byte[] pcm, int at, float voice)
        {
            float sum = (short)(pcm[at] | pcm[at + 1] << 8) / 32767f + voice, size = Math.Abs(sum);
            if (size > 0.7f) sum = Math.Sign(sum) * (0.7f + 0.3f * (float)Math.Tanh((size - 0.7f) / 0.3f));
            short s = (short)(sum * 32767f);
            pcm[at] = (byte)s; pcm[at + 1] = (byte)(s >> 8);
        }
    }
}
