using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    // The edit on top of a recording: camera angles, keyframes, cuts and the part that gets exported.
    internal sealed class Project
    {
        public sealed class Key { public float T; public Vector3 P; public Quaternion R = Quaternion.identity; public float Fov = 70; public string Ease = "Smooth"; }
        public sealed class Angle { public string Name = "Camera"; public string Kind = "Path"; public int Actor; public readonly List<Key> Keys = new List<Key>(); }
        public sealed class Cut { public float T; public int Angle; }
        public static readonly string[] Kinds = { "Path", "Follow", "Third", "First", "Orbit" }, Eases = { "Smooth", "Linear", "Hold" };
        public float In, Out, Length; public int Players; public readonly List<Angle> Angles = new List<Angle>(); public readonly List<Cut> Cuts = new List<Cut>();

        static JArray A(params float[] f) { var a = new JArray(); foreach (var x in f) a.Add(Math.Round(x, 5)); return a; }
        public string Text()
        {
            var angles = new JArray(); foreach (var a in Angles) { var keys = new JArray(); foreach (var k in a.Keys) keys.Add(new JObject { ["t"] = k.T, ["p"] = A(k.P.x, k.P.y, k.P.z), ["r"] = A(k.R.x, k.R.y, k.R.z, k.R.w), ["fov"] = k.Fov, ["ease"] = k.Ease }); angles.Add(new JObject { ["name"] = a.Name, ["kind"] = a.Kind, ["actor"] = a.Actor, ["keys"] = keys }); }
            var cuts = new JArray(); foreach (var c in Cuts) cuts.Add(new JObject { ["t"] = c.T, ["angle"] = c.Angle });
            return new JObject { ["format"] = 1, ["length"] = Length, ["players"] = Players, ["in"] = In, ["out"] = Out, ["angles"] = angles, ["cuts"] = cuts }.ToString();
        }
        public void Read(string s)
        {
            var o = JObject.Parse(s); Length = (float?)o["length"] ?? 0; Players = (int?)o["players"] ?? 0; In = (float?)o["in"] ?? 0; Out = (float?)o["out"] ?? Length; Angles.Clear(); Cuts.Clear();
            foreach (var a in (JArray)o["angles"] ?? new JArray())
            {
                var x = new Angle { Name = Suite.Safe((string)a["name"], 18), Kind = Array.IndexOf(Kinds, (string)a["kind"]) >= 0 ? (string)a["kind"] : "Path", Actor = (int?)a["actor"] ?? 0 };
                foreach (var k in (JArray)a["keys"] ?? new JArray()) x.Keys.Add(new Key { T = (float)k["t"], P = new Vector3((float)k["p"][0], (float)k["p"][1], (float)k["p"][2]), R = new Quaternion((float)k["r"][0], (float)k["r"][1], (float)k["r"][2], (float)k["r"][3]).normalized, Fov = (float)k["fov"], Ease = Array.IndexOf(Eases, (string)k["ease"]) >= 0 ? (string)k["ease"] : "Smooth" }); Angles.Add(x);
            }
            foreach (var c in (JArray)o["cuts"] ?? new JArray()) { int n = (int)c["angle"]; if (n >= 0 && n < Angles.Count) Cuts.Add(new Cut { T = (float)c["t"], Angle = n }); } Sort();
        }
        public void Sort() { foreach (var a in Angles) a.Keys.Sort((x, y) => x.T.CompareTo(y.T)); Cuts.Sort((x, y) => x.T.CompareTo(y.T)); }
        public int AngleAt(float t, int fallback) { int n = Mathf.Clamp(fallback, 0, Mathf.Max(0, Angles.Count - 1)); if (Cuts.Count == 0) return n; n = Cuts[0].Angle; foreach (var c in Cuts) if (c.T <= t + 0.0005f) n = c.Angle; return Mathf.Clamp(n, 0, Angles.Count - 1); }

        // A smooth curve through every key. The speed at a key is worked out from its neighbours.
        public static bool At(Angle a, float t, out Vector3 p, out Quaternion r, out float fov)
        {
            p = Vector3.zero; r = Quaternion.identity; fov = 70; var k = a.Keys; if (k.Count == 0) return false; int i = 0; while (i + 1 < k.Count && k[i + 1].T <= t) i++;
            var x = k[i]; if (t <= x.T || i + 1 >= k.Count || x.Ease == "Hold") { p = x.P; r = x.R; fov = x.Fov; return true; }
            var y = k[i + 1]; float d = Mathf.Max(0.0001f, y.T - x.T), u = Mathf.Clamp01((t - x.T) / d); if (x.Ease == "Linear") { p = Vector3.Lerp(x.P, y.P, u); r = Quaternion.Slerp(x.R, y.R, u); fov = Mathf.Lerp(x.Fov, y.Fov, u); return true; }
            var w = i > 0 && k[i - 1].Ease != "Hold" ? k[i - 1] : null; var z = i + 2 < k.Count && y.Ease != "Hold" ? k[i + 2] : null; float a2 = u * u, a3 = a2 * u, h0 = 2 * a3 - 3 * a2 + 1, h1 = a3 - 2 * a2 + u, h2 = -2 * a3 + 3 * a2, h3 = a3 - a2;
            Vector3 m0 = w == null ? Vector3.zero : (y.P - w.P) / Mathf.Max(0.0001f, y.T - w.T) * d, m1 = z == null ? Vector3.zero : (z.P - x.P) / Mathf.Max(0.0001f, z.T - x.T) * d; p = x.P * h0 + m0 * h1 + y.P * h2 + m1 * h3;
            Vector4 q0 = V(x.R), q1 = Near(q0, V(y.R)), n0 = w == null ? Vector4.zero : (q1 - Near(q0, V(w.R))) / Mathf.Max(0.0001f, y.T - w.T) * d, n1 = z == null ? Vector4.zero : (Near(q1, V(z.R)) - q0) / Mathf.Max(0.0001f, z.T - x.T) * d; var q = q0 * h0 + n0 * h1 + q1 * h2 + n1 * h3; r = q.sqrMagnitude < 0.0001f ? x.R : new Quaternion(q.x, q.y, q.z, q.w).normalized;
            fov = Mathf.Lerp(x.Fov, y.Fov, u * u * (3 - 2 * u)); return true;
        }
        static Vector4 V(Quaternion q) { return new Vector4(q.x, q.y, q.z, q.w); }
        static Vector4 Near(Vector4 a, Vector4 b) { return Vector4.Dot(a, b) < 0 ? -b : b; }
    }

    internal static class Library
    {
        public sealed class Entry { public string Name; public DateTime Made; public long Size; public float Length; public int Players; public bool Unsaved; }
        public static string Folder { get { return Suite.Dir("replays"); } }
        public static string Tape(string n) { return Path.Combine(Folder, n + ".fozreplay"); }
        public static string Edit(string n) { return Path.Combine(Folder, n + ".fozproject"); }
        public static string Auto(string n) { return Edit(n) + ".auto"; }
        static List<Entry> all; public static void Changed() { all = null; }
        public static List<Entry> All
        {
            get
            {
                if (all != null) return all; all = new List<Entry>();
                foreach (var f in Directory.GetFiles(Folder, "*.fozreplay")) { var e = new Entry { Name = Path.GetFileNameWithoutExtension(f), Made = File.GetLastWriteTime(f), Size = new FileInfo(f).Length, Unsaved = File.Exists(Auto(Path.GetFileNameWithoutExtension(f))) }; try { if (File.Exists(Edit(e.Name))) { var o = JObject.Parse(File.ReadAllText(Edit(e.Name))); e.Length = (float?)o["length"] ?? 0; e.Players = (int?)o["players"] ?? 0; } } catch (Exception x) { Suite.Log.LogWarning("Project " + e.Name + ": " + x.Message); } all.Add(e); }
                all.Sort((a, b) => b.Made.CompareTo(a.Made)); return all;
            }
        }
        // A recording that was still going when the game closed or crashed.
        public static void Recover()
        {
            foreach (var f in Directory.GetFiles(Folder, "*.fozpart")) { string rough = f; Suite.Background("Recovering a replay", () => { if (new FileInfo(rough).Length < 200) { File.Delete(rough); return; } Recorder3.Squeeze(rough, Path.ChangeExtension(rough, ".fozreplay")); Suite.Main(() => { Changed(); Suite.Say("Recovered a replay that was cut off", Ui.Green); }); }); }
        }
        public static void Rename(string a, string b) { if (File.Exists(Tape(b))) { Suite.Say("That name is taken", Ui.Yellow); return; } File.Move(Tape(a), Tape(b)); if (File.Exists(Edit(a))) File.Move(Edit(a), Edit(b)); if (File.Exists(Auto(a))) File.Move(Auto(a), Auto(b)); Changed(); }
        public static void Delete(string n) { foreach (var f in new[] { Tape(n), Edit(n), Auto(n), Edit(n) + ".bak", Auto(n) + ".bak" }) if (File.Exists(f)) File.Delete(f); Changed(); }
        public static string Free() { string n = "Replay " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"); return n; }
    }
}
