using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Fozzy
{
    // Read-only look at who is in the room.
    internal static class People
    {
        static readonly List<VRRig> all = new List<VRRig>(); static float next;
        static readonly FieldInfo fps = AccessTools.Field(typeof(VRRig), "fps");
        sealed class Pace { public Vector3 At; public float Speed, When; }
        static readonly Dictionary<VRRig, Pace> pace = new Dictionary<VRRig, Pace>();

        public static VRRig Me { get { return GorillaTagger.Instance.offlineVRRig; } }
        // You first, then everyone else.
        public static List<VRRig> All
        {
            get
            {
                if (Time.unscaledTime < next && !all.Exists(r => r == null || !r.gameObject.activeInHierarchy)) return all;
                next = Time.unscaledTime + 0.25f; all.Clear(); all.Add(Me);
                if (Room) foreach (var r in VRRigCache.ActiveRigs) if (r != null && r != Me && !r.isOfflineVRRig && r.gameObject.activeInHierarchy && r.Creator != null && !all.Contains(r)) all.Add(r);
#if SELFTEST
                for (int i = 0; i < Fake; i++) all.Add(Me);
#endif
                return all;
            }
        }
#if SELFTEST
        public static int Fake;
#endif
        public static bool Room { get { return NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom; } }
        public static string RoomName { get { return Room ? NetworkSystem.Instance.RoomName ?? "" : ""; } }
        public static bool Here(VRRig r) { return r != null && All.Contains(r); }
        public static string Name(VRRig r)
        {
            if (r == null) return "Nobody";
            string n = r.Creator != null ? r.Creator.NickName : r == Me ? PlayerPrefs.GetString("playerName", "You") : r.playerNameVisible;
            return Suite.Safe(string.IsNullOrEmpty(n) ? "You" : n, 14);
        }
        public static int Fps(VRRig r) { if (r == Me) return Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)); object o = fps == null ? null : fps.GetValue(r); return o == null ? 0 : Convert.ToInt32(o); }
        public static bool It(VRRig r) { var g = GorillaGameManager.instance as GorillaTagManager; return g != null && r.Creator != null && g.IsInfected(r.Creator); }
        public static Color Tint(VRRig r) { return It(r) ? new Color(1f, 0.35f, 0.1f) : r.playerColor; }
        public static bool Muted(VRRig r)
        {
            if (r == Me) return false; foreach (var c in VRRigCache.ActiveRigContainers) if (c != null && c.Rig == r) return c.IsMuted; return false;
        }
        public static float Loud(VRRig r) { return r.SpeakingLoudness; }
        public static bool Talking(VRRig r) { return Loud(r) > 0.02f && !Muted(r); }
        public static float Speed(VRRig r)
        {
            Pace p; if (!pace.TryGetValue(r, out p)) pace[r] = p = new Pace { At = r.transform.position, When = Time.time };
            float dt = Time.time - p.When;
            if (dt > 0.1f) { p.Speed = Mathf.Lerp(p.Speed, Mathf.Min(30f, (r.transform.position - p.At).magnitude / dt), 0.5f); p.At = r.transform.position; p.When = Time.time; }
            if (pace.Count > 2 * All.Count + 20) { var gone = new List<VRRig>(); foreach (var k in pace.Keys) if (k == null || !All.Contains(k)) gone.Add(k); foreach (var k in gone) pace.Remove(k); }
            return p.Speed;
        }
        public static VRRig Step(VRRig from, int by) { var l = All; int i = Mathf.Max(0, l.IndexOf(from)); return l[((i + by) % l.Count + l.Count) % l.Count]; }
        public static string Mode { get { var g = GorillaGameManager.instance; return g == null ? "No game" : g.GameModeName(); } }
        // Moving yourself around by anything but your hands is only for private or modded rooms.
        public static bool FreeMove { get { if (!Room) return true; string m = NetworkSystem.Instance.GameModeString ?? ""; return NetworkSystem.Instance.SessionIsPrivate || m.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0; } }
        // The game keeps its own body off the headset view, this mask is the one its spectator camera uses.
        public static int Mask(bool self)
        {
            if (!self) return Camera.main.cullingMask;
            var t = GorillaTagger.Instance.thirdPersonCamera; var c = t != null ? t.GetComponentInChildren<Camera>(true) : null; return c != null ? c.cullingMask : Camera.main.cullingMask;
        }
    }

    internal static class Tags
    {
        public sealed class One { public string By, On; public float At; public Color ByColor, OnColor; public VRRig ByRig, OnRig; }
        public static readonly List<One> Feed = new List<One>();
        public static event Action<One> Happened;
        static bool on;
        public static void Listen(string id)
        {
            if (on) return; on = true;
            var m = AccessTools.Method(typeof(GorillaTagManager), "HandleTagBroadcast", new[] { typeof(NetPlayer), typeof(NetPlayer) });
            if (m == null) { Suite.Log.LogWarning("This game version has no tag broadcast to listen to, the tag feed stays empty"); return; }
            new Harmony(id + ".tags").Patch(m, postfix: new HarmonyMethod(typeof(Tags), nameof(After)));
        }
        static VRRig Rig(NetPlayer p) { if (p != null) { if (p.IsLocal) return People.Me; foreach (var c in VRRigCache.ActiveRigContainers) if (c != null && c.Rig != null && c.Rig.Creator == p) return c.Rig; } return null; }
        static void After(NetPlayer taggedPlayer, NetPlayer taggingPlayer)
        {
            try { if (taggedPlayer != null && taggingPlayer != null) Add(Rig(taggingPlayer), Rig(taggedPlayer), taggingPlayer.NickName, taggedPlayer.NickName); }
            catch (Exception e) { Suite.Log.LogError("Tag feed: " + e.Message); }
        }
        internal static void Add(VRRig by, VRRig who, string byName, string whoName)
        {
            var t = new One { By = Suite.Safe(byName, 14), On = Suite.Safe(whoName, 14), At = Time.unscaledTime, ByRig = by, OnRig = who, ByColor = by != null ? by.playerColor : Color.white, OnColor = who != null ? who.playerColor : Color.white };
            Feed.Add(t); if (Feed.Count > 60) Feed.RemoveAt(0);
            if (Happened != null) Happened(t);
        }
    }
}
