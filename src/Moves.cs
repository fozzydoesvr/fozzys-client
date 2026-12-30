using System;
using System.Collections.Generic;

namespace FozzysModChecker
{
    public struct Spot
    {
        public double T;
        public float X, Y, Z, LX, LY, LZ, RX, RY, RZ;
    }

    public sealed class MoveReader
    {
        public const float Memory = 60f, FlightTime = 0.24f, Gravity = 9.81f, PullStep = 0.13f, BoostOver = 1.1f;
        const float Loose = 0.035f, LongestGap = 0.21f, TeleportGap = 4f;
        public const int LaunchesNeeded = 30, PullsNeeded = 8;

        sealed class Launch { public double T; public float Speed, Cap, Pull, X, Z; public bool Pushed; }

        readonly List<Spot> spots = new List<Spot>();
        readonly List<Launch> launches = new List<Launch>();
        readonly List<double> hitches = new List<double>();
        double doneUpTo = double.MinValue;
        int pulling, boosting, steady, late;
        float usualGap;

        public int Launches { get { return launches.Count; } }
        public int Pulls { get { int n = 0; foreach (var l in launches) if (l.Pull > PullStep) n++; return n; } }
        public int Hitches { get { return hitches.Count; } }
        public Func<Spot, bool> SpeedSurface;

        public void Break() { spots.Clear(); }
        public void Reset() { spots.Clear(); launches.Clear(); hitches.Clear(); pulling = boosting = 0; }

        void Count(float gap)
        {
            if (usualGap == 0f) usualGap = gap;
            if (gap > usualGap * 1.6f) late++; else { steady++; usualGap += (gap - usualGap) * 0.05f; }
            if (steady + late > 600) { steady /= 2; late /= 2; }
        }

        struct Fit { public double At; public float X, Y, Z, VX, VY, VZ, Error; }

        static float Height(Spot s, double at) { float t = (float)(s.T - at); return s.Y + 0.5f * Gravity * t * t; }

        Fit Line(int from, int to, int skip)
        {
            var f = new Fit { At = spots[from].T };
            double n = 0, st = 0, stt = 0, sx = 0, sy = 0, sz = 0, sxt = 0, syt = 0, szt = 0;
            for (int i = from; i <= to; i++)
            {
                if (i == skip) continue;
                var s = spots[i]; double t = s.T - f.At, y = Height(s, f.At);
                n++; st += t; stt += t * t; sx += s.X; sy += y; sz += s.Z; sxt += s.X * t; syt += y * t; szt += s.Z * t;
            }
            double d = n * stt - st * st;
            if (n < 3 || d < 1e-9) { f.Error = 99f; return f; }
            f.VX = (float)((n * sxt - sx * st) / d); f.VY = (float)((n * syt - sy * st) / d); f.VZ = (float)((n * szt - sz * st) / d);
            f.X = (float)((sx - f.VX * st) / n); f.Y = (float)((sy - f.VY * st) / n); f.Z = (float)((sz - f.VZ * st) / n);
            double sum = 0;
            for (int i = from; i <= to; i++) if (i != skip) { float off = Off(f, spots[i]); sum += off * off; }
            f.Error = (float)Math.Sqrt(sum / n);
            return f;
        }

        static float Off(Fit f, Spot s)
        {
            float t = (float)(s.T - f.At), x = s.X - f.X - f.VX * t, y = Height(s, f.At) - f.Y - f.VY * t, z = s.Z - f.Z - f.VZ * t;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        public Detection Add(Spot s, float cap)
        {
            if (spots.Count > 0)
            {
                var last = spots[spots.Count - 1];
                double gap = s.T - last.T;
                if (gap == 0) return null;
                if (gap > 0 && gap < 0.5) Count((float)gap);
                float dx = s.X - last.X, dy = s.Y - last.Y, dz = s.Z - last.Z;
                if (gap < 0 || gap > LongestGap || dx * dx + dy * dy + dz * dz > TeleportGap * TeleportGap) spots.Clear();
            }
            spots.Add(s);
            if (spots.Count > 40) spots.RemoveAt(0);
            launches.RemoveAll(l => s.T - l.T > Memory || l.T > s.T);
            hitches.RemoveAll(t => s.T - t > Memory || t > s.T);

            int end = spots.Count - 1, first = end;
            while (first > 0 && s.T - spots[first].T < FlightTime) first--;
            while (first > 0 && end - first < 3) first--;
            if (first < 1 || end - first < 3 || s.T - spots[first].T < FlightTime) return null;
            Hitch(first, end);
            if (spots[first].T <= doneUpTo && doneUpTo <= s.T) return null;
            var f = Line(first, end, -1);
            if (f.Error > Loose) return null;
            var before = spots[first - 1];
            if (Off(f, before) < Loose * 1.5f) return null;
            float flat = (float)Math.Sqrt(f.VX * f.VX + f.VZ * f.VZ);
            if (flat < 2.5f) return null;
            for (int i = first + 1; i <= end; i++) if (Planted(spots[i - 1], spots[i], flat)) return null;
            doneUpTo = s.T;
            if (SpeedSurface != null && SpeedSurface(before)) return null;

            float step = (float)(spots[first].T - before.T), ux = f.VX / flat, uz = f.VZ / flat, up = f.VY + Gravity * step * 0.5f;
            var now = spots[first];
            float body = (now.X - before.X) * ux + (now.Z - before.Z) * uz - flat * step;
            float left = (now.LX - before.LX) * ux + (now.LZ - before.LZ) * uz - flat * step;
            float right = (now.RX - before.RX) * ux + (now.RZ - before.RZ) * uz - flat * step;
            float aside = Math.Abs((now.X - before.X) * -uz + (now.Z - before.Z) * ux);
            launches.Add(new Launch
            {
                T = s.T, Speed = (float)Math.Sqrt(flat * flat + up * up), Cap = cap, X = now.X, Z = now.Z, Pushed = up > -0.5f && flat > cap * 0.45f,
                Pull = aside < 0.12f ? Math.Min(body, Math.Min(left, right)) : 0f
            });
            Detection pull = Pulling(), boost = Boosting();
            pulling = pull == null ? 0 : pulling + 1;
            boosting = boost == null ? 0 : boosting + 1;
            return pulling >= 8 ? pull : boosting >= 12 ? boost : null;
        }

        static bool Planted(Spot a, Spot b, float flat)
        {
            float least = flat * 0.5f * (float)(b.T - a.T);
            float lx = b.LX - a.LX, lz = b.LZ - a.LZ, rx = b.RX - a.RX, rz = b.RZ - a.RZ;
            return lx * lx + lz * lz < least * least || rx * rx + rz * rz < least * least;
        }

        void Hitch(int first, int end)
        {
            if (end - first < 4 && first > 0) first--;
            if (end - first < 4) return;
            int mid = (first + end) / 2;
            if (hitches.Count > 0 && hitches[hitches.Count - 1] >= spots[first].T) return;
            if (Line(first, end, -1).Error <= Loose) return;
            var f = Line(first, end, mid);
            if (f.Error < Loose && Off(f, spots[mid]) > PullStep * 0.75f) hitches.Add(spots[mid].T);
        }

        Detection Pulling()
        {
            var steps = new List<float>();
            foreach (var l in launches) if (l.Pull > PullStep) steps.Add(l.Pull);
            if (steps.Count < PullsNeeded || launches.Count < 24 || late * 16 > steady || steps.Count < launches.Count * 0.2f || hitches.Count * 3 > steps.Count) return null;
            steps.Sort();
            float usual = steps[steps.Count * 3 / 4];
            return Signatures.Odd("Pull Mod", "Gets dragged about " + usual.ToString("0.0") + " m forward right as the hands let go, " + steps.Count + " times in " + launches.Count
                + " pushes. Both hands move with the body, which a real push does not do. Read from movement, so watch them before you report");
        }

        Detection Boosting()
        {
            var speeds = new List<float>(); var places = new List<Launch>(); float cap = 0;
            foreach (var l in launches)
            {
                if (!l.Pushed) continue;
                speeds.Add(l.Speed / l.Cap); cap = l.Cap;
                bool fresh = true;
                foreach (var p in places) if ((p.X - l.X) * (p.X - l.X) + (p.Z - l.Z) * (p.Z - l.Z) < 1.5f) fresh = false;
                if (fresh) places.Add(l);
            }
            if (speeds.Count < LaunchesNeeded || places.Count < 4) return null;
            speeds.Sort();
            int n = speeds.Count;
            float usual = speeds[n * 5 / 8], low = speeds[n * 2 / 5], high = speeds[n * 7 / 8];
            if (usual < BoostOver || low < BoostOver * 0.97f || high - low > usual * 0.2f) return null;
            return Signatures.Odd("Speed Boost", "Keeps pushing off at about " + (usual * cap).ToString("0.0") + " m/s. The game stops this player at " + cap.ToString("0.0")
                + ". Seen over " + n + " pushes. Read from movement, so watch them before you report");
        }
    }
}
