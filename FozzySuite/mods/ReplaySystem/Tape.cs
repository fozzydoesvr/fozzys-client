using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using GorillaNetworking;
using UnityEngine;

namespace Fozzy
{
    // Everything in one recorded moment. The file is a plain list of records, so one that was cut short by a crash still opens.
    internal sealed class Tape
    {
        public const int Format = 1; public const int VoiceRate = 16000;
        public sealed class Pose { public float T; public Vector3 At; public Quaternion Turn; public float Scale; public uint[] Bones; public byte[] MovedAt; public Vector3[] Moved; }
        public sealed class Look { public float T; public Color Color; public int Skin; public string[] Wears; }
        public sealed class Actor { public int Id; public string Name; public bool Self; public string[] Bones; public readonly List<Pose> Poses = new List<Pose>(); public readonly List<Look> Looks = new List<Look>(); public readonly List<KeyValuePair<int, short[]>> Voice = new List<KeyValuePair<int, short[]>>(); }
        public sealed class Mark { public float T; public string Text; public Color Color; }
        public string Room = "", Mode = ""; public DateTime Made = DateTime.Now; public readonly List<Actor> Actors = new List<Actor>(); public readonly List<Mark> Marks = new List<Mark>(); public float Length; public bool Cut;

        // A rotation in four bytes: the biggest part is left out and worked out again later.
        public static uint Pack(Quaternion q)
        {
            float[] v = { q.x, q.y, q.z, q.w }; int big = 0; for (int i = 1; i < 4; i++) if (Mathf.Abs(v[i]) > Mathf.Abs(v[big])) big = i; float s = v[big] < 0 ? -1 : 1; uint o = (uint)big; for (int i = 0; i < 4; i++) if (i != big) o = o << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((v[i] * s / 0.70710678f * 0.5f + 0.5f) * 1023f), 0, 1023); return o;
        }
        public static Quaternion Unpack(uint p)
        {
            int big = (int)(p >> 30); float a = Part(p >> 20), b = Part(p >> 10), c = Part(p), d = Mathf.Sqrt(Mathf.Max(0, 1 - a * a - b * b - c * c)); return big == 0 ? new Quaternion(d, a, b, c) : big == 1 ? new Quaternion(a, d, b, c) : big == 2 ? new Quaternion(a, b, d, c) : new Quaternion(a, b, c, d);
        }
        static float Part(uint v) { return ((v & 1023) / 1023f * 2 - 1) * 0.70710678f; }

        public static Tape Load(string path)
        {
            var t = new Tape(); using (var f = File.OpenRead(path)) { int a = f.ReadByte(), b = f.ReadByte(); f.Position = 0; if (a == 0x1f && b == 0x8b) using (var z = new GZipStream(f, CompressionMode.Decompress)) t.Read(z); else t.Read(f); }
            if (t.Actors.Count == 0 || t.Length <= 0) throw new InvalidDataException("There is nothing recorded in this file"); return t;
        }
        void Read(Stream s)
        {
            var r = new BinaryReader(s); var by = new Dictionary<int, Actor>(); if (r.ReadInt32() != 0x5A5A4F46) throw new InvalidDataException("This is not a replay file");
            while (true)
            {
                int kind, size; byte[] data; try { kind = r.ReadByte(); size = r.ReadInt32(); if (size < 0 || size > 20000000) { Cut = true; break; } data = r.ReadBytes(size); if (data.Length < size) { Cut = true; break; } } catch (EndOfStreamException) { if (!Ended) Cut = true; break; } catch (IOException) { Cut = true; break; }
                var m = new BinaryReader(new MemoryStream(data)); Actor a;
                if (kind == 1) { if (m.ReadInt32() > Format) throw new InvalidDataException("This replay was made by a newer version"); Made = new DateTime(m.ReadInt64()); Room = m.ReadString(); Mode = m.ReadString(); }
                else if (kind == 2) { a = new Actor { Id = m.ReadInt32(), Name = Suite.Safe(m.ReadString(), 14), Self = m.ReadBoolean() }; int n = m.ReadInt32(); if (n < 0 || n > 1000) throw new InvalidDataException("Damaged replay"); a.Bones = new string[n]; for (int i = 0; i < n; i++) a.Bones[i] = m.ReadString(); by[a.Id] = a; Actors.Add(a); }
                else if (kind == 3) { float t = m.ReadSingle(); int n = m.ReadByte(); for (int k = 0; k < n; k++) { int id = m.ReadInt32(); var p = new Pose { T = t, At = V(m), Turn = Unpack(m.ReadUInt32()), Scale = m.ReadSingle() }; p.Bones = new uint[m.ReadByte()]; for (int i = 0; i < p.Bones.Length; i++) p.Bones[i] = m.ReadUInt32(); int c = m.ReadByte(); p.MovedAt = new byte[c]; p.Moved = new Vector3[c]; for (int i = 0; i < c; i++) { p.MovedAt[i] = m.ReadByte(); p.Moved[i] = V(m); } if (by.TryGetValue(id, out a)) a.Poses.Add(p); } Length = Mathf.Max(Length, t); }
                else if (kind == 4) Marks.Add(new Mark { T = m.ReadSingle(), Text = Suite.Safe(m.ReadString(), 60), Color = new Color(m.ReadSingle(), m.ReadSingle(), m.ReadSingle()) });
                else if (kind == 5) { int id = m.ReadInt32(), at = m.ReadInt32(); var v = new short[m.ReadInt32()]; for (int i = 0; i < v.Length; i++) v[i] = m.ReadInt16(); if (by.TryGetValue(id, out a)) a.Voice.Add(new KeyValuePair<int, short[]>(at, v)); }
                else if (kind == 6) { int id = m.ReadInt32(); var l = new Look { T = m.ReadSingle(), Color = new Color(m.ReadSingle(), m.ReadSingle(), m.ReadSingle()), Skin = m.ReadInt32() }; l.Wears = new string[m.ReadByte()]; for (int i = 0; i < l.Wears.Length; i++) l.Wears[i] = m.ReadString(); if (by.TryGetValue(id, out a)) a.Looks.Add(l); }
                else if (kind == 9) Ended = true;
            }
        }
        bool Ended; static Vector3 V(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
    }

    internal sealed class Recorder3
    {
        sealed class One { public int Id; public VRRig Rig; public Figure.Skeleton Bones; public Vector3[] Rest; public string Look; public float NextLook; public VoiceEar Ear; public long EarAt = -1; }
        public static readonly Opt<bool> MyVoice = new Opt<bool>("replay.myvoice", true), OtherVoices = new Opt<bool>("replay.othervoices", false); public static readonly Opt<int> Rate = new Opt<int>("replay.rate", 30); public static readonly Opt<float> Most = new Opt<float>("replay.minutes", 10);
        readonly List<One> all = new List<One>(); FileStream file; BinaryWriter to; float next, began, flushAt; int number, size; public string Path; readonly MicTap mic = new MicTap(); double down; float carry; readonly List<short> spoken = new List<short>(); long spokenAt = -1; int meId; string room;
        public bool On { get { return file != null; } } public float Time0 { get { return UnityEngine.Time.unscaledTime - began; } } public long Bytes { get { return On ? file.Length : 0; } }
        void Write(byte kind, Action<BinaryWriter> fill) { var m = new MemoryStream(size + 64); var w = new BinaryWriter(m); fill(w); to.Write(kind); to.Write((int)m.Length); to.Write(m.GetBuffer(), 0, (int)m.Length); size = Math.Max(size, (int)m.Length); }
        static void V(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }

        public void Begin(string path)
        {
            Path = path; file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read); to = new BinaryWriter(file); began = UnityEngine.Time.unscaledTime; next = flushAt = 0; all.Clear(); number = 0; room = People.RoomName; to.Write(0x5A5A4F46);
            Write(1, w => { w.Write(Tape.Format); w.Write(DateTime.Now.Ticks); w.Write(People.Room && !NetworkSystem.Instance.SessionIsPrivate ? "Public room" : People.Room ? "Private room" : "No room"); w.Write(People.Mode ?? ""); }); spoken.Clear(); spokenAt = -1; down = 0; if (MyVoice.V) mic.Begin(); Tags.Happened += Tagged;
        }
        void Tagged(Tags.One t) { Mark(t.By + " tagged " + t.On, t.OnColor); }
        public void Mark(string s, Color c) { if (On) Write(4, w => { w.Write(Time0); w.Write(s); w.Write(c.r); w.Write(c.g); w.Write(c.b); }); }

        public void Tick()
        {
            if (!On) return; float t = Time0; if (t > Most.V * 60) { End(); Suite.Say("Replay stopped at " + Most.V.ToString("0") + " minutes"); return; }
            if (MyVoice.V) mic.Poll((d, frames, ch, rate, end, vol) => Hear(d, frames, ch, rate, end), t); if (t < next) return; next = t + 1f / Mathf.Clamp(Rate.V, 10, 60);
            if (room != People.RoomName) { room = People.RoomName; Mark(People.Room ? "Joined a room" : "Left the room", Color.white); }
            var now = People.All; for (int i = all.Count - 1; i >= 0; i--) if (all[i].Rig == null || !now.Contains(all[i].Rig) || !all[i].Bones.Alive) { Mark(all[i].Rig == null ? "A player left" : People.Name(all[i].Rig) + " left", Color.grey); if (all[i].Ear != null) UnityEngine.Object.Destroy(all[i].Ear); all.RemoveAt(i); }
            foreach (var r in now) if (!all.Exists(x => x.Rig == r) && r.mainSkin != null) Add(r);
            for (int from = 0; from < all.Count; from += 200) { int first = from, many = Mathf.Min(200, all.Count - from); Write(3, w => { w.Write(t); w.Write((byte)many); for (int i = first; i < first + many; i++) Frame(w, all[i]); }); } foreach (var o in all) { if (t > o.NextLook) Look(o, t); Ear(o); }
            if (spoken.Count > Tape.VoiceRate) FlushVoice(); if (t > flushAt) { flushAt = t + 2; to.Flush(); file.Flush(); }
        }
        void Add(VRRig r)
        {
            var o = new One { Id = ++number, Rig = r, Bones = new Figure.Skeleton(r) }; int n = Mathf.Min(250, o.Bones.Nodes.Count); o.Rest = new Vector3[n]; for (int i = 0; i < n; i++) o.Rest[i] = Vector3.one * 999; if (r == People.Me) meId = o.Id; all.Add(o); Write(2, w => { w.Write(o.Id); w.Write(People.Name(r)); w.Write(r == People.Me); w.Write(n); for (int i = 0; i < n; i++) w.Write(o.Bones.Nodes[i].name); }); if (Time0 > 1) Mark(People.Name(r) + " joined", r.playerColor);
        }
        static readonly List<int> moved = new List<int>();
        void Frame(BinaryWriter w, One o)
        {
            w.Write(o.Id); var b = o.Bones.Nodes; V(w, b[0].position); w.Write(Tape.Pack(b[0].rotation)); w.Write(b[0].lossyScale.x); int n = o.Rest.Length; w.Write((byte)n); w.Write(0u); for (int i = 1; i < n; i++) w.Write(Tape.Pack(b[i].localRotation));
            moved.Clear(); for (int i = 1; i < n; i++) if ((b[i].localPosition - o.Rest[i]).sqrMagnitude > 0.000004f) { o.Rest[i] = b[i].localPosition; moved.Add(i); } w.Write((byte)moved.Count); foreach (int i in moved) { w.Write((byte)i); V(w, b[i].localPosition); }
        }
        void Look(One o, float t)
        {
            o.NextLook = t + 0.5f; var r = o.Rig; var wears = new List<string>(); if (r.cosmeticSet != null && r.cosmeticSet.items != null) for (int i = 0; i < r.cosmeticSet.items.Length && i < 40; i++) { var it = r.cosmeticSet.items[i]; if (!it.isNullItem && !string.IsNullOrEmpty(it.itemName)) wears.Add(i + ":" + it.itemName); }
            string now = r.playerColor + "|" + r.setMatIndex + "|" + string.Join(",", wears.ToArray()); if (o.Look == now) return; o.Look = now; Write(6, w => { w.Write(o.Id); w.Write(t); w.Write(r.playerColor.r); w.Write(r.playerColor.g); w.Write(r.playerColor.b); w.Write(r.setMatIndex); w.Write((byte)wears.Count); foreach (var s in wears) w.Write(s); });
        }
        void Hear(float[] d, int frames, int ch, int rate, double end)
        {
            long at = (long)((end - frames / (double)rate) * Tape.VoiceRate); if (spokenAt >= 0 && Math.Abs(spokenAt + spoken.Count - at) > Tape.VoiceRate / 4) FlushVoice(); if (spokenAt < 0) { spokenAt = Math.Max(0, at); down = 0; } double step = rate / (double)Tape.VoiceRate;
            while (down < frames) { int i = (int)down; float a = d[i * ch], b = i + 1 < frames ? d[(i + 1) * ch] : a; spoken.Add((short)(Mathf.Clamp(Mathf.Lerp(a, b, (float)(down - i)), -1, 1) * 32767)); down += step; } down -= frames;
        }
        void FlushVoice() { if (spoken.Count > 0) { Voice(meId, (int)spokenAt, spoken); } spokenAt = spokenAt < 0 ? -1 : spokenAt + spoken.Count; spoken.Clear(); }
        void Voice(int id, int at, List<short> v) { bool loud = false; foreach (var s in v) if (s > 90 || s < -90) { loud = true; break; } if (loud && id > 0) Write(5, w => { w.Write(id); w.Write(at); w.Write(v.Count); foreach (var s in v) w.Write(s); }); }
        void Ear(One o)
        {
            if (!OtherVoices.V || o.Rig == People.Me) { if (o.Ear != null) UnityEngine.Object.Destroy(o.Ear); o.Ear = null; return; }
            if (o.Ear == null) { foreach (var c in VRRigCache.ActiveRigContainers) if (c != null && c.Rig == o.Rig && c.Voice != null && c.Voice.SpeakerInUse != null) { var src = c.Voice.SpeakerInUse.GetComponent<AudioSource>(); if (src != null) { o.Ear = src.gameObject.AddComponent<VoiceEar>(); o.EarAt = -1; } } return; }
            var got = o.Ear.Take(); if (got.Count == 0) return; int start = Mathf.Max(0, (int)(Time0 * Tape.VoiceRate) - got.Count); if (o.EarAt >= 0 && Math.Abs(o.EarAt - start) < Tape.VoiceRate / 4) start = (int)o.EarAt; o.EarAt = start + got.Count; Voice(o.Id, start, got);
        }
        // Squeezes the finished file on another thread. The rough copy only goes away once the good one exists.
        public string End()
        {
            if (!On) return null; if (MyVoice.V) { FlushVoice(); mic.End(); } Tags.Happened -= Tagged; foreach (var o in all) if (o.Ear != null) UnityEngine.Object.Destroy(o.Ear); all.Clear(); Write(9, w => w.Write(1)); to.Flush(); file.Dispose(); file = null; string rough = Path, good = System.IO.Path.ChangeExtension(rough, ".fozreplay"); Suite.Background("Saving the replay", () => { Squeeze(rough, good); Suite.Main(() => { Suite.Say("Replay saved", Ui.Green); if (Saved != null) Saved(good); }); }); return good;
        }
        // The game is closing, so there is no time for another thread. The rough file is complete and gets packed next time.
        public void EndNow() { if (!On) return; try { FlushVoice(); mic.End(); Write(9, w => w.Write(1)); to.Flush(); } finally { file.Dispose(); file = null; } }
        public Action<string> Saved;
        public static void Squeeze(string rough, string good) { string part = good + ".new"; using (var a = File.OpenRead(rough)) using (var b = File.Create(part)) using (var z = new GZipStream(b, System.IO.Compression.CompressionLevel.Fastest)) a.CopyTo(z); if (File.Exists(good)) File.Delete(good); File.Move(part, good); File.Delete(rough); }
    }

    internal sealed class VoiceEar : MonoBehaviour
    {
        readonly List<short> heard = new List<short>(); double at; int rate; void Awake() { rate = AudioSettings.outputSampleRate; }
        void OnAudioFilterRead(float[] d, int ch) { int frames = d.Length / ch; double step = rate / (double)Tape.VoiceRate; lock (heard) { if (heard.Count > Tape.VoiceRate * 5) heard.Clear(); while (at < frames) { heard.Add((short)(Mathf.Clamp(d[(int)at * ch], -1, 1) * 32767)); at += step; } at -= frames; } }
        public List<short> Take() { lock (heard) { var l = new List<short>(heard); heard.Clear(); return l; } }
    }

    // Plays a tape with ghosts. The real players are never touched.
    internal sealed class Player
    {
        public sealed class Ghost { public Tape.Actor A; public Figure Body; public int[] Map; public int At, LookAt = -1; public AudioSource Voice; public Vector3[] Rest; public int RestAt = -1; public bool Seen; public TMPro.TextMeshPro Tag; }
        public readonly Tape Tape; public readonly List<Ghost> Ghosts = new List<Ghost>(); public float T, Speed = 1; public bool Playing, Loop; public static readonly Opt<float> VoiceVolume = new Opt<float>("replay.volume", 1); public static readonly Opt<bool> NameTags = new Opt<bool>("replay.names", true);
        public Player(Tape t)
        {
            Tape = t; foreach (var a in t.Actors)
            {
                if (a.Poses.Count == 0) continue; var g = new Ghost { A = a, Body = new Figure("FozzyGhost " + a.Name) }; g.Map = new int[a.Bones.Length]; var used = new HashSet<int>(); g.Rest = new Vector3[a.Bones.Length];
                for (int i = 0; i < a.Bones.Length; i++) { g.Map[i] = -1; if (i == 0) { g.Map[0] = 0; continue; } if (i < g.Body.Nodes.Length && g.Body.Nodes[i].name == a.Bones[i]) { g.Map[i] = i; used.Add(i); continue; } for (int k = 1; k < g.Body.Nodes.Length; k++) if (!used.Contains(k) && g.Body.Nodes[k].name == a.Bones[i]) { g.Map[i] = k; used.Add(k); break; } }
                if (a.Voice.Count > 0) { var src = g.Body.Head.gameObject.AddComponent<AudioSource>(); src.spatialBlend = 1; src.minDistance = 2; src.maxDistance = 40; src.playOnAwake = false; src.clip = Clip(a, t.Length); g.Voice = src; }
                g.Tag = Ui.Text(g.Body.Root.transform, "FozzyGhostName", 1f, new Vector2(2.5f, 0.3f), TMPro.TextAlignmentOptions.Center); g.Tag.text = a.Name; Ghosts.Add(g);
            } Seek(0);
        }
        static AudioClip Clip(Tape.Actor a, float seconds)
        {
            int total = (int)(seconds * Tape.VoiceRate) + Tape.VoiceRate, at = 0; a.Voice.Sort((x, y) => x.Key.CompareTo(y.Key)); var parts = a.Voice.ToArray(); int hint = 0;
            return AudioClip.Create("Replay voice", total, 1, Tape.VoiceRate, true, d => { int from = at; Array.Clear(d, 0, d.Length); if (hint < parts.Length && parts[hint].Key > from) hint = 0; for (int p = hint; p < parts.Length; p++) { var k = parts[p]; if (k.Key >= from + d.Length) break; if (k.Key + k.Value.Length <= from) { hint = p; continue; } for (int i = Math.Max(0, k.Key - from); i < d.Length && from + i < k.Key + k.Value.Length; i++) d[i] = k.Value[from + i - k.Key] / 32768f; } at = from + d.Length; }, p => { at = p; hint = 0; });
        }
        public void Seek(float t) { T = Mathf.Clamp(t, 0, Tape.Length); Show(); Sync(true); }
        public void Tick(float dt) { if (Playing) { T += dt * Speed; if (T >= Tape.Length) { if (Loop) T = 0; else { T = Tape.Length; Playing = false; } } } Show(); Sync(false); foreach (var g in Ghosts) g.Body.Tick(); }
        void Sync(bool jump) { foreach (var g in Ghosts) { if (g.Voice == null) continue; bool on = Playing && g.Seen && Speed > 0.2f && Speed < 3; g.Voice.volume = VoiceVolume.V; g.Voice.pitch = Mathf.Clamp(Speed, 0.2f, 3); if (!on) { if (g.Voice.isPlaying) g.Voice.Stop(); continue; } if (!g.Voice.isPlaying) { g.Voice.Play(); jump = true; } if (jump || Mathf.Abs(g.Voice.time - T) > 0.15f) g.Voice.time = Mathf.Clamp(T, 0, g.Voice.clip.length - 0.05f); } }
        void Show()
        {
            foreach (var g in Ghosts)
            {
                var l = g.A.Poses; if (g.At >= l.Count || l[g.At].T > T) g.At = 0; if (l[Math.Min(l.Count - 1, g.At + 30)].T < T) { int lo = g.At, hi = l.Count - 1; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (l[mid].T <= T) lo = mid; else hi = mid - 1; } g.At = lo; } while (g.At + 1 < l.Count && l[g.At + 1].T <= T) g.At++;
                var a = l[g.At]; var b = l[Math.Min(l.Count - 1, g.At + 1)]; g.Seen = T >= l[0].T - 0.05f && T - a.T < 0.6f; if (g.Body.Root.activeSelf != g.Seen) g.Body.Root.SetActive(g.Seen); if (!g.Seen) continue; float k = b.T > a.T && b.T - a.T < 0.5f ? Mathf.Clamp01((T - a.T) / (b.T - a.T)) : 0; if ((a.At - b.At).sqrMagnitude > 9) k = 0; var n = g.Body.Nodes;
                n[0].SetPositionAndRotation(Vector3.Lerp(a.At, b.At, k), Quaternion.Slerp(a.Turn, b.Turn, k)); n[0].localScale = Vector3.one * Mathf.Lerp(a.Scale, b.Scale, k); if (g.RestAt > g.At) { g.RestAt = -1; } for (int i = g.RestAt + 1; i <= g.At; i++) for (int m = 0; m < l[i].MovedAt.Length; m++) g.Rest[l[i].MovedAt[m]] = l[i].Moved[m]; g.RestAt = g.At;
                for (int i = 1; i < g.Map.Length && i < a.Bones.Length; i++) { int to = g.Map[i]; if (to < 0) continue; n[to].localRotation = Quaternion.Slerp(Tape.Unpack(a.Bones[i]), Tape.Unpack(b.Bones[i]), k); n[to].localPosition = g.Rest[i]; } if (b != a && k > 0) for (int m = 0; m < b.MovedAt.Length; m++) { int i = b.MovedAt[m]; if (g.Map[i] > 0) n[g.Map[i]].localPosition = Vector3.Lerp(g.Rest[i], b.Moved[m], k); }
                int look = -1; for (int i = 0; i < g.A.Looks.Count && g.A.Looks[i].T <= T + 0.6f; i++) look = i; if (look >= 0 && look != g.LookAt) { var was = g.LookAt < 0 ? null : g.A.Looks[g.LookAt]; g.LookAt = look; var now = g.A.Looks[look]; g.Body.Paint(now.Color, now.Skin); if (was == null || string.Join(",", was.Wears) != string.Join(",", now.Wears)) { g.Body.Bare(); foreach (var w in now.Wears) { int c = w.IndexOf(':'), slot; if (c > 0 && int.TryParse(w.Substring(0, c), out slot)) g.Body.Wear(w.Substring(c + 1), (CosmeticsController.CosmeticSlots)slot); } } }
                bool tag = NameTags.V; if (g.Tag.gameObject.activeSelf != tag) g.Tag.gameObject.SetActive(tag); if (tag) { var eye = Viewer ?? Camera.main.transform; g.Tag.transform.position = g.Body.Head.position + Vector3.up * 0.42f * n[0].localScale.x; var d = g.Tag.transform.position - eye.position; if (d.sqrMagnitude > 0.01f) g.Tag.transform.rotation = Quaternion.LookRotation(d); }
            }
        }
        public Transform Viewer; public void Close() { foreach (var g in Ghosts) { if (g.Voice != null && g.Voice.clip != null) UnityEngine.Object.Destroy(g.Voice.clip); g.Body.Destroy(); } Ghosts.Clear(); }
    }
}
