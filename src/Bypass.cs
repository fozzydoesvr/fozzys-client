using System;
using System.Collections.Generic;

namespace FozzysModChecker
{
    public sealed class BypassReader
    {
        public const string LowGravity = "Low gravity", Teleporting = "Teleporting", Walls = "Going through walls", FarTags = "Tags from far away", Outside = "Hiding outside the map",
            Wiped = "Wiped a mod name", Missing = "Missing game info", Hidden = "Hidden mod (bypasser?)";
        static readonly string[] Signs = { LowGravity, Teleporting, Walls, FarTags, Outside, "Speed Boost", "Pull Mod", ArmTracker.LongArms, ArmTracker.WorldScale };

        const float ArcTime = 0.5f, Memory = 90f, LongestGap = 0.21f, TrailTime = 1.5f;
        public const int ArcsNeeded = 18, WallsNeeded = 4, JumpsNeeded = 3, MarkedNeeded = 6, FarTagsNeeded = 3;
        public const float FarTag = 3.5f;

        sealed class Arc { public double T; public float G, Side; }
        sealed class Place { public double T; public float X, Y, Z; public bool Marked; }

        readonly List<Spot> path = new List<Spot>();
        readonly List<Spot> trail = new List<Spot>();
        readonly List<Arc> arcs = new List<Arc>();
        readonly List<Place> walls = new List<Place>(), jumps = new List<Place>();
        readonly List<double> far = new List<double>();
        double arcsDone = double.MinValue, away = -1;
        int floating;

        public Func<Spot, bool> InOpenAir;
        public Func<Spot, Spot, bool> Solid;
        public int Arcs { get { return arcs.Count; } }

        public void Break() { path.Clear(); }
        public void Reset() { path.Clear(); trail.Clear(); arcs.Clear(); walls.Clear(); jumps.Clear(); far.Clear(); away = -1; floating = 0; }

        static float Gap(Spot a, Spot b) { float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z; return (float)Math.Sqrt(x * x + y * y + z * z); }
        static bool Fresh(List<Place> all, Spot s, float apart)
        {
            foreach (var p in all) { float x = p.X - s.X, y = p.Y - s.Y, z = p.Z - s.Z; if (x * x + y * y + z * z < apart * apart) return false; }
            return true;
        }
        static Place At(Spot s, bool marked) { return new Place { T = s.T, X = s.X, Y = s.Y, Z = s.Z, Marked = marked }; }

        public void Remember(Spot s)
        {
            if (trail.Count > 0 && (s.T <= trail[trail.Count - 1].T || Gap(s, trail[trail.Count - 1]) > 4f)) trail.Clear();
            trail.Add(s);
            trail.RemoveAll(o => s.T - o.T > TrailTime);
        }

        public static float Closest(BypassReader tagger, BypassReader tagged, double now)
        {
            var a = tagger.trail; var b = tagged.trail;
            if (a.Count < 8 || b.Count < 8 || now - a[a.Count - 1].T > 0.35 || now - b[b.Count - 1].T > 0.35 || now - a[0].T < 1.0 || now - b[0].T < 1.0) return -1f;
            float best = float.MaxValue;
            foreach (var s in a)
                foreach (var o in b)
                {
                    best = Math.Min(best, Away(s.X, s.Y, s.Z, o));
                    best = Math.Min(best, Away(s.LX, s.LY, s.LZ, o));
                    best = Math.Min(best, Away(s.RX, s.RY, s.RZ, o));
                }
            return (float)Math.Sqrt(best);
        }
        static float Away(float x, float y, float z, Spot o) { x -= o.X; y -= o.Y; z -= o.Z; return x * x + y * y + z * z; }

        public Detection Tagged(float distance, double now)
        {
            if (distance < FarTag) return null;
            far.RemoveAll(t => now - t > 600);
            far.Add(now);
            return far.Count < FarTagsNeeded ? null : Signatures.Odd(FarTags, "Tagged " + far.Count + " players without getting near them, the last one from " + distance.ToString("0.0")
                + " m. That is what tag guns and tag auras do. Bad lag can also cause this");
        }

        public Detection Edge(Spot s)
        {
            const float Limit = 1000f;
            if (Math.Abs(s.X) < Limit && Math.Abs(s.Y) < Limit && Math.Abs(s.Z) < Limit) { away = -1; return null; }
            if (away < 0 || s.T < away) away = s.T;
            return s.T - away < 3 ? null : Signatures.Odd(Outside, "Their body is parked at the edge of the world, far outside every map. Invisible mods do that");
        }

        public Detection Add(Spot s, bool marked)
        {
            if (path.Count > 0)
            {
                var last = path[path.Count - 1];
                double gap = s.T - last.T;
                if (gap == 0) return null;
                float step = Gap(s, last);
                if (gap > 0 && gap <= LongestGap && step > 6f)
                {
                    path.Clear(); path.Add(s);
                    return Jump(s, marked);
                }
                if (gap < 0 || gap > LongestGap || marked && step > 1f) path.Clear();
            }
            path.Add(s);
            if (path.Count > 24) path.RemoveAt(0);
            return Through() ?? Float();
        }

        Detection Jump(Spot s, bool marked)
        {
            jumps.RemoveAll(j => s.T - j.T > 120 || j.T > s.T);
            if (!Fresh(jumps, s, 3f)) return null;
            jumps.Add(At(s, marked));
            int plain = 0; foreach (var j in jumps) if (!j.Marked) plain++;
            if (plain < JumpsNeeded && jumps.Count < MarkedNeeded) return null;
            return Signatures.Odd(Teleporting, "Jumped across the map in an instant to " + jumps.Count + " different places in 2 minutes" + (plain >= JumpsNeeded ? ", and the game did not do the teleporting" : "")
                + ". Portals land in the same spot every time");
        }

        Detection Through()
        {
            int n = path.Count;
            if (Solid == null || n < 4) return null;
            Spot a = path[n - 4], b = path[n - 1];
            float length = Gap(a, b);
            if (b.T - a.T > 0.5 || length < 0.5f || length > 5f) return null;
            for (int i = n - 3; i < n - 1; i++)
            {
                float t = (float)((path[i].T - a.T) / (b.T - a.T)), x = a.X + (b.X - a.X) * t - path[i].X, y = a.Y + (b.Y - a.Y) * t - path[i].Y, z = a.Z + (b.Z - a.Z) * t - path[i].Z;
                if (x * x + y * y + z * z > 0.15f * 0.15f) return null;
            }
            walls.RemoveAll(w => b.T - w.T > Memory || w.T > b.T);
            if (!Fresh(walls, b, 2.5f) || !Solid(a, b)) return null;
            walls.Add(At(b, false));
            return walls.Count < WallsNeeded ? null : Signatures.Odd(Walls, "Moved straight through solid walls in " + walls.Count + " different places in a minute and a half. Noclip does that. A map that looks different for them can also cause this");
        }

        Detection Float()
        {
            int end = path.Count - 1, first = end;
            while (first > 0 && path[end].T - path[first].T < ArcTime) first--;
            var s = path[end];
            if (end - first < 4 || s.T - path[first].T < ArcTime || path[first].T <= arcsDone && arcsDone <= s.T) return null;
            double at = (path[first].T + s.T) / 2, n = 0, m2 = 0, m4 = 0, m1 = 0, m3 = 0;
            var x = new double[3]; var y = new double[3]; var z = new double[3];
            for (int i = first; i <= end; i++)
            {
                double t = path[i].T - at, q = t * t;
                n++; m1 += t; m2 += q; m3 += q * t; m4 += q * q;
                x[0] += path[i].X; x[1] += path[i].X * t; x[2] += path[i].X * q;
                y[0] += path[i].Y; y[1] += path[i].Y * t; y[2] += path[i].Y * q;
                z[0] += path[i].Z; z[1] += path[i].Z * t; z[2] += path[i].Z * q;
            }
            double det = n * (m2 * m4 - m3 * m3) - m1 * (m1 * m4 - m3 * m2) + m2 * (m1 * m3 - m2 * m2);
            if (Math.Abs(det) < 1e-12) return null;
            x = Solve(x, n, m1, m2, m3, m4, det); y = Solve(y, n, m1, m2, m3, m4, det); z = Solve(z, n, m1, m2, m3, m4, det);
            double flat = Math.Sqrt(x[1] * x[1] + z[1] * z[1]), off = 0;
            if (flat < 1.5) return null;
            for (int i = first; i <= end; i++)
            {
                double t = path[i].T - at, a = x[0] + x[1] * t + x[2] * t * t - path[i].X, b = y[0] + y[1] * t + y[2] * t * t - path[i].Y, c = z[0] + z[1] * t + z[2] * t * t - path[i].Z;
                off += a * a + b * b + c * c;
                if (i > first && Planted(path[i - 1], path[i], (float)flat)) return null;
            }
            if (Math.Sqrt(off / n) > 0.045) return null;
            float g = (float)(-2 * y[2]), side = (float)(2 * Math.Sqrt(x[2] * x[2] + z[2] * z[2]));
            if (g < -2f || g > 20f) return null;
            if (InOpenAir != null && !(InOpenAir(path[first]) && InOpenAir(path[(first + end) / 2]) && InOpenAir(s))) return null;
            arcsDone = s.T;
            arcs.RemoveAll(o => s.T - o.T > Memory || o.T > s.T);
            arcs.Add(new Arc { T = s.T, G = g, Side = side });
            if (arcs.Count < ArcsNeeded) return null;
            var pulls = new List<float>(); var sides = new List<float>();
            foreach (var o in arcs) { pulls.Add(o.G); sides.Add(o.Side); }
            pulls.Sort(); sides.Sort();
            float usual = pulls[pulls.Count / 2], high = pulls[pulls.Count * 4 / 5];
            if (usual < 1.5f || usual > 6.4f || high > 7.7f || sides[sides.Count / 2] > 2.2f) { floating = 0; return null; }
            if (++floating < 6) return null;
            return Signatures.Odd(LowGravity, "Falls at about " + (int)Math.Round(usual / 9.81f * 100) + "% of normal gravity, seen in " + arcs.Count + " jumps. Read from movement, so watch them before you report");
        }

        static double[] Solve(double[] v, double n, double m1, double m2, double m3, double m4, double det)
        {
            return new[]
            {
                (v[0] * (m2 * m4 - m3 * m3) - m1 * (v[1] * m4 - m3 * v[2]) + m2 * (v[1] * m3 - m2 * v[2])) / det,
                (n * (v[1] * m4 - v[2] * m3) - v[0] * (m1 * m4 - m3 * m2) + m2 * (m1 * v[2] - v[1] * m2)) / det,
                (n * (m2 * v[2] - m3 * v[1]) - m1 * (m1 * v[2] - m2 * v[1]) + v[0] * (m1 * m3 - m2 * m2)) / det
            };
        }

        static bool Planted(Spot a, Spot b, float flat)
        {
            float least = flat * 0.5f * (float)(b.T - a.T);
            float lx = b.LX - a.LX, lz = b.LZ - a.LZ, rx = b.RX - a.RX, rz = b.RZ - a.RZ;
            return lx * lx + lz * lz < least * least || rx * rx + rz * rz < least * least;
        }

        public static Detection Unnamed(List<Detection> found)
        {
            var signs = new List<string>();
            foreach (var d in found)
            {
                if (d.Severity == Severity.Cheat || d.Name == Hidden) return null;
                if (Array.IndexOf(Signs, d.Name) >= 0) signs.Add(d.Name);
            }
            return signs.Count < 2 ? null : Signatures.Odd(Hidden, "Shows " + signs.Count + " signs of cheating (" + string.Join(", ", signs.ToArray()) + ") but no mod name. A bypasser that hides the name looks like this");
        }

        public static Detection WipedName(Detection mod)
        {
            return Signatures.Odd(Wiped, "Announced " + mod.Name + " and then erased it. Bypassers do that to hide the menu");
        }

        public static Detection MissingInfo(string key)
        {
            return Signatures.Odd(Missing, "Everyone else in the room shares \"" + Clean.Text(key, 30) + "\" and this player does not, so their game was changed or is hiding things");
        }
    }
}
