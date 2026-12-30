using System;
using System.Collections.Generic;
using System.IO;
using GorillaNetworking;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace FozzysModChecker
{
    public sealed class Tracked
    {
        public EvidenceSubject Data = new EvidenceSubject();
        public VRRig Rig;
        public bool Present = true, AutoSaved, Reported, Faker;
        public int UnownedScans;
        public MotionTracker Motion = new MotionTracker();
        public ArmTracker Arms = new ArmTracker();
        public MoveReader Moves = new MoveReader();
        public BypassReader Hiding = new BypassReader();
        public readonly HashSet<string> Signs = new HashSet<string>();
        public int LackScans;
        public readonly StillReader Still = new StillReader();
        public readonly ReportReader Caught = new ReportReader();
        public double LastPacket;
        public Vector3 PacketPos, PacketLeft, PacketRight;
        public float CapUntil, CapHeld, RestUntil;
        public string DateNote;
        public int DateTries;
        public float NextDate;
        public Vector3 LastPos, LastLook;
        public string LastName, Badge;
        public bool AskedDate, Muted;
        public bool HasPos;
        public int Target;
        public readonly Dictionary<int, int> Beats = new Dictionary<int, int>();

        public Detection WorstDetection
        {
            get { Detection w = null; foreach (var d in Data.Detections) if (w == null || d.Severity > w.Severity) w = d; return w; }
        }

        public int Worst
        {
            get { int w = -1; foreach (var d in Data.Detections) w = Math.Max(w, (int)d.Severity); return w; }
        }
    }

    public sealed class Lobby
    {
        const float ScanEvery = 1f, MotionEvery = 0.1f, ArmsEvery = 0.05f;
        static readonly AccessTools.FieldRef<VRRig, int> FpsRef = AccessTools.FieldRefAccess<VRRig, int>("fps");
        static readonly AccessTools.FieldRef<VRRig, HashSet<string>> OwnedRef = AccessTools.FieldRefAccess<VRRig, HashSet<string>>("_playerOwnedCosmetics");

        readonly Checker owner;
        readonly Dictionary<string, Tracked> known = new Dictionary<string, Tracked>();
        public readonly List<Tracked> Present = new List<Tracked>();
        public readonly List<string> Log = new List<string>();
        public string Room = "", LastSaved = "", JoinStatus = "";
        float nextScan, nextMotion, lastMotion, nextArms, lastArms, joinAt = -1, joinDeadline;
        static readonly AccessTools.FieldRef<VRRig, Dictionary<string, int>> AgeRef = AccessTools.FieldRefAccess<VRRig, Dictionary<string, int>>("_playerOwnedCosmeticsAge");

        static readonly AccessTools.FieldRef<VRRig, bool> CosmeticsReady = AccessTools.FieldRefAccess<VRRig, bool>("initializedCosmetics");
        readonly Dictionary<int, Detection> heard = new Dictionary<int, Detection>();

        readonly Dictionary<int, HashSet<byte>> strange = new Dictionary<int, HashSet<byte>>();

        public Lobby(Checker c)
        {
            owner = c;
            PhotonNetwork.NetworkingClient.EventReceived += OnEvent;
            listening = this; Watch.Load(Plugin.DetectorsOff.Value);
            try { new Harmony("com.fozzy.modchecker.tags").Patch(AccessTools.Method(typeof(GorillaTagManager), "HandleTagBroadcast", new[] { typeof(NetPlayer), typeof(NetPlayer) }), postfix: new HarmonyMethod(typeof(Lobby), "AfterTag")); }
            catch (Exception ex) { Plugin.Log.LogWarning("Far tag check is off: " + ex.Message); }
            try { new Harmony("com.fozzy.modchecker.reports").Patch(AccessTools.Method(typeof(MonkeAgent), "SendReport", new[] { typeof(string), typeof(string), typeof(string) }), postfix: new HarmonyMethod(typeof(Lobby), "AfterReport")); }
            catch (Exception ex) { Plugin.Log.LogWarning("The game cheat checks are off: " + ex.Message); }
        }

        static void AfterReport(string susReason, string susId)
        {
            try { listening.GameReport(susReason, susId); }
            catch (Exception) { }
        }

        internal void GameReport(string reason, string id)
        {
            float now = Time.unscaledTime;
            if (string.IsNullOrEmpty(id) || now - roomSince < 10f) return;
            var t = Present.Find(x => x.Data.UserId == id);
            if (t != null) Report(t, t.Caught.Add(reason, now));
        }

        static Lobby listening;
        readonly BypassReader myself = new BypassReader();
        readonly Dictionary<int, HashSet<string>> told = new Dictionary<int, HashSet<string>>(), erased = new Dictionary<int, HashSet<string>>();

        static void AfterTag(NetPlayer taggedPlayer, NetPlayer taggingPlayer)
        {
            try { if (Plugin.MotionChecks.Value) listening.CheckTag(taggedPlayer, taggingPlayer); }
            catch (Exception) { }
        }

        BypassReader TrailOf(NetPlayer p)
        {
            if (p == null || p.IsNull) return null;
            if (p.IsLocal) return myself;
            var t = Present.Find(x => x.Data.Actor == p.ActorNumber);
            return t == null ? null : t.Hiding;
        }

        void CheckTag(NetPlayer victim, NetPlayer by)
        {
            if (by == null || by.IsNull || by.IsLocal) return;
            var t = Present.Find(x => x.Data.Actor == by.ActorNumber);
            BypassReader a = TrailOf(by), b = TrailOf(victim);
            if (t == null || a == null || b == null || a == b || t.Rig == null) return;
            float away = BypassReader.Closest(a, b, Time.unscaledTime);
            if (away >= 0f) Sign(t, a.Tagged(away / Mathf.Max(1f, t.Rig.scaleFactor), Time.unscaledTime));
        }

        void Sign(Tracked t, Detection found)
        {
            if (found == null) return;
            t.Signs.Add(found.Name);
            int same = 0;
            foreach (var o in Present) if (o.Signs.Contains(found.Name)) same++;
            if (!Signatures.LooksVanilla(same, Present.Count)) Report(t, found);
        }

        readonly Dictionary<int, HashSet<string>> planted = new Dictionary<int, HashSet<string>>();

        bool Planted(int actor, string key) { HashSet<string> fake; return planted.TryGetValue(actor, out fake) && fake.Contains(key); }

        int KnownMods(System.Collections.IEnumerable keys)
        {
            var names = new HashSet<string>();
            foreach (object k in keys) { var d = k is string && !Signatures.IsVanilla((string)k) ? owner.Signatures.MatchKey((string)k) : null; if (d != null && d.UnknownKey == null) names.Add(d.Name); }
            return names.Count;
        }

        internal void Changed(int by, int actor, System.Collections.IDictionary info)
        {
            if (info == null || actor <= 0) return;
            HashSet<string> had, fake;
            told.TryGetValue(actor, out had);
            int wiped = 0, put = 0, rest = 0;
            if (by <= 0 || by == actor)
            {
                var gone = new List<string>();
                planted.TryGetValue(actor, out fake);
                foreach (System.Collections.DictionaryEntry kv in info)
                {
                    string key = kv.Key as string;
                    if (key == null) continue;
                    if (kv.Value == null && !(fake != null && fake.Contains(key))) gone.Add(key);
                    else if (kv.Value != null && fake != null) fake.Remove(key);
                }
                TrafficOf(actor).Tamper.Own(KnownMods(gone));
                ReadInfo(actor, info);
                return;
            }
            if (!planted.TryGetValue(actor, out fake)) planted[actor] = fake = new HashSet<string>();
            foreach (System.Collections.DictionaryEntry kv in info)
            {
                string key = kv.Key as string;
                if (key == null) continue;
                var d = Signatures.IsVanilla(key) ? null : owner.Signatures.MatchKey(key);
                if (d == null || d.UnknownKey != null) rest++; else if (kv.Value == null) wiped++; else put++;
                if (kv.Value != null && (had == null || !had.Contains(key)) && fake.Count < 1500) fake.Add(key);
            }
            var me = PhotonNetwork.LocalPlayer;
            if (me == null || by != me.ActorNumber) TrafficOf(by).Tamper.Other(wiped, put, rest);
        }

        Photon.Realtime.LoadBalancingClient talking;
        void ListenToVoice()
        {
            var v = Photon.Voice.PUN.PhotonVoiceNetwork.Instance;
            var next = v == null ? null : v.Client as Photon.Realtime.LoadBalancingClient;
            if (next == talking) return;
            if (talking != null) talking.EventReceived -= VoiceEvent;
            talking = next;
            if (next != null) next.EventReceived += VoiceEvent;
        }

        void VoiceEvent(EventData e)
        {
            try
            {
                if (e.Code != 202 || e.Sender <= 0 || talking == null || talking.CurrentRoom == null || Time.unscaledTime - roomSince < 10f) return;
                var p = talking.CurrentRoom.GetPlayer(e.Sender);
                if (p == null || p.IsLocal || string.IsNullOrEmpty(p.UserId)) return;
                var t = Present.Find(x => x.Data.UserId == p.UserId);
                if (t != null) TrafficOf(t.Data.Actor).Tamper.Voice();
            }
            catch (Exception) { }
        }

#if SELFTEST
        internal TrafficReader TestTraffic(int actor) { return TrafficOf(actor); }
        internal bool TestTold(int actor, string key) { HashSet<string> had; return told.TryGetValue(actor, out had) && had.Contains(key); }
#endif
        internal void ReadInfo(int actor, System.Collections.IDictionary info)
        {
            if (actor <= 0 || info == null) return;
            HashSet<string> had, gone;
            if (!told.TryGetValue(actor, out had)) told[actor] = had = new HashSet<string>();
            if (!erased.TryGetValue(actor, out gone)) erased[actor] = gone = new HashSet<string>();
            foreach (System.Collections.DictionaryEntry kv in info)
            {
                string key = kv.Key as string;
                if (key == null || Signatures.IsVanilla(key) || Planted(actor, key)) continue;
                if (had.Count < 60) had.Add(key);
                if (kv.Value == null && gone.Count < 60) gone.Add(key);
            }
        }

        internal void CheckErased(Tracked t, int players, Dictionary<string, int> holders)
        {
            HashSet<string> had, gone;
            if (!told.TryGetValue(t.Data.Actor, out had)) return;
            erased.TryGetValue(t.Data.Actor, out gone);
            foreach (string key in had)
            {
                var found = owner.Signatures.MatchKey(key);
                if (found == null) continue;
                if (found.UnknownKey != null)
                {
                    int same = 0, now;
                    foreach (var s in told.Values) if (s.Contains(key)) same++;
                    if (holders.TryGetValue(key, out now)) same = Math.Max(same, now);
                    if (Signatures.LooksVanilla(same, players)) continue;
                }
                Report(t, found);
                if (found.Severity == Severity.Cheat && gone != null && gone.Contains(key)) Report(t, BypassReader.WipedName(found));
            }
        }

        void CheckMissing(Tracked t, ExitGames.Client.Photon.Hashtable info, Dictionary<string, int> holders)
        {
            string lacks = null;
            foreach (var h in holders)
                if (others >= 5 && h.Value >= others - 1 && Signatures.IsVanilla(h.Key) && !info.ContainsKey(h.Key)) { lacks = h.Key; break; }
            t.LackScans = lacks == null ? 0 : t.LackScans + 1;
            if (t.LackScans >= 45) Report(t, BypassReader.MissingInfo(lacks));
        }

        public readonly List<Record> History = new List<Record>();
        readonly Dictionary<int, TrafficReader> traffic = new Dictionary<int, TrafficReader>();
        readonly List<Detection> fresh = new List<Detection>();
        int host;
        float hostSince, roomSince;

        TrafficReader TrafficOf(int actor)
        {
            TrafficReader r;
            if (!traffic.TryGetValue(actor, out r)) traffic[actor] = r = new TrafficReader();
            return r;
        }

        void Traffic(EventData e)
        {
            if (e.Sender <= 0 || e.Code == 201 || e.Code == 206 || e.Code == 254 || e.Code == 255) return;
            var room = PhotonNetwork.CurrentRoom; float now = Time.unscaledTime;
            if (room == null || PhotonNetwork.LocalPlayer != null && e.Sender == PhotonNetwork.LocalPlayer.ActorNumber) return;
            if (room.MasterClientId != host) { host = room.MasterClientId; hostSince = now; }
            if (now - roomSince < 10f || Room.Length == 0) return;
            var r = TrafficOf(e.Sender);
            r.Channels.Hit(e.Code);
            if (e.Code == 202) r.Spawn();
            if (e.Code == 253) { r.Update(); return; }
            if (e.Code == 200) r.Call();
            if (e.Code == 203) { r.Tamper.Kicks++; return; }
            if (e.Code != 200 && e.Code != 202 && e.Code != 204 && e.Code != 207) return;
            var data = e.CustomData as ExitGames.Client.Photon.Hashtable;
            if (e.Sender == host || now - hostSince < 5f || data == null) return;
            object value;
            if (e.Code == 202) { if (data.TryGetValue((byte)7, out value) && value is int && (int)value / 1000 != e.Sender) r.Tamper.Spawned++; return; }
            if (e.Code == 204) { if (data.TryGetValue((byte)0, out value) && value is int && (int)value / 1000 != e.Sender) r.Deleted++; return; }
            if (e.Code == 207) { if (data.TryGetValue((byte)0, out value) && value is int && (int)value != e.Sender) r.Deleted++; return; }
            string name = null;
            var list = PhotonNetwork.PhotonServerSettings.RpcList;
            if (data.TryGetValue((byte)5, out value) && value is byte && (byte)value < list.Count) name = list[(byte)value];
            else if (data.TryGetValue((byte)3, out value)) name = value as string;
            if (name == "RPC_BroadcastTag") r.FakeHosts++;
            if (name != null && (ActionReader.IsKnown(name) || !list.Contains(name))) r.Acts.Hit(name);
        }

        public void SetDetectors(string saved)
        {
            Plugin.DetectorsOff.Value = saved;
            Watch.Load(saved);
            foreach (var t in Present) t.Data.Detections.RemoveAll(d => !Watch.On(Watch.DetectorOf(d)));
        }

        void OnEvent(EventData e)
        {
            try { Traffic(e); } catch (Exception) { }
            if (e.Sender > 0 && Signatures.StrangeEvent(e.Code))
            {
                HashSet<byte> codes;
                if (!strange.TryGetValue(e.Sender, out codes)) strange[e.Sender] = codes = new HashSet<byte>();
                if (codes.Count < 8) codes.Add(e.Code);
                return;
            }
            if (e.Code == 253 || e.Code == 255)
            {
                try
                {
                    object who, info;
                    if (e.Code == 253) { if (e.Parameters.TryGetValue(253, out who) && who is int && e.Parameters.TryGetValue(251, out info)) Changed(e.Sender, (int)who, info as System.Collections.IDictionary); }
                    else if (e.Sender > 0 && e.Parameters.TryGetValue(249, out info)) { told.Remove(e.Sender); erased.Remove(e.Sender); planted.Remove(e.Sender); ReadInfo(e.Sender, info as System.Collections.IDictionary); }
                }
                catch (Exception) { }
                return;
            }
            if (e.Code != 53 && e.Code != 74) return;
            try
            {
                var data = e.CustomData as object[];
                var d = data == null || data.Length == 0 ? null : Signatures.MatchEvent(e.Code, data[0] as string);
                if (d != null) { heard[e.Sender] = d; TrafficOf(e.Sender).Command(data[0] as string); }
            }
            catch (Exception) { }
        }
        public bool InRoom { get { return NetworkSystem.Instance.InRoom; } }

        public int DetectedCount { get { int n = 0; foreach (var t in Present) if (t.Data.Detections.Count > 0) n++; return n; } }

        public void Tick()
        {
            float now = Time.unscaledTime;
            TickJoin(now);
            if (now >= nextDate) { nextDate = now + 1.5f; AskNextDate(); }
            if (now >= nextScan) { nextScan = now + ScanEvery; Scan(); }
            if (now >= nextMotion)
            {
                float dt = now - lastMotion;
                lastMotion = now; nextMotion = now + MotionEvery;
                if (Plugin.MotionChecks.Value && dt < 0.5f) Motion(dt);
                else foreach (var t in Present) t.HasPos = false;
            }
            if (Plugin.MotionChecks.Value) foreach (var t in Present) WatchMoves(t, now);
            if (Plugin.MotionChecks.Value && now >= nextArms) { float dt = now - lastArms; lastArms = now; nextArms = now + ArmsEvery; WatchArms(dt); WatchMyself(now); }
        }

        float nextDate;
        public Tracked Wanted;
        static readonly AccessTools.FieldRef<VRRig, RigContainer> ContainerRef = AccessTools.FieldRefAccess<VRRig, RigContainer>("rigContainer");
        static readonly string[] Badges = { "LBAAD.", "Administrator badge", "LBAAK.", "Moderator stick", "LMAPY.", "Forest guide stick", "LBADE.", "Finger painter badge", "LBAGS.", "Illustrator badge", "LBANI.", "AA creator badge" };

        void AskNextDate()
        {
            if (!Plugin.AccountDates.Value || !InRoom || !PlayFabClientAPI.IsClientLoggedIn()) return;
            float now = Time.unscaledTime;
            Tracked t = Wanted != null && Wanted.Present && !Wanted.AskedDate && now >= Wanted.NextDate ? Wanted : Present.Find(x => !x.AskedDate && now >= x.NextDate);
            if (t != null) AskDate(t);
        }

        internal void AskDate(Tracked t)
        {
            t.AskedDate = true;
            if (t.Data.UserId.StartsWith("actor-")) { t.DateNote = "Player has no ID"; return; }
            PlayFabClientAPI.GetPlayerProfile(new GetPlayerProfileRequest { PlayFabId = t.Data.UserId, ProfileConstraints = new PlayerProfileViewConstraints { ShowCreated = true } },
                r =>
                {
                    if (r != null && r.PlayerProfile != null && r.PlayerProfile.Created != null) t.Data.Created = r.PlayerProfile.Created;
                    else t.DateNote = "The game hides it";
                },
                e =>
                {
                    bool busy = e.HttpCode == 0 || e.HttpCode == 429 || e.HttpCode >= 500;
                    if (busy && ++t.DateTries < 5) { t.NextDate = Time.unscaledTime + 10f * t.DateTries; t.AskedDate = false; }
                    else t.DateNote = busy ? "Service is busy" : "The game hides it";
                    if (dateErrors.Add(e.Error.ToString())) Plugin.Log.LogWarning("Account date: " + e.Error + " " + e.HttpCode);
                });
        }

        readonly HashSet<string> dateErrors = new HashSet<string>();

        static readonly System.Reflection.FieldInfo Packets = AccessTools.Field(typeof(VRRig), "velocityHistoryList");
        static readonly System.Reflection.MethodInfo PacketCount = AccessTools.PropertyGetter(Packets.FieldType, "Count"), PacketAt = AccessTools.Method(Packets.FieldType, "get_Item", new[] { typeof(int) });
        static readonly object[] Newest = { 0 };
#if SELFTEST
        internal static float TestCap;
#endif
        static readonly Collider[] nearby = new Collider[24];

        internal void WatchMoves(Tracked t, float now)
        {
            var rig = t.Rig;
            if (rig == null || !rig.gameObject.activeInHierarchy) { t.Moves.Break(); return; }
            Vector3 p = rig.syncPos, lh = rig.leftHand.syncPos, rh = rig.rightHand.syncPos;
            if (p == t.PacketPos && lh == t.PacketLeft && rh == t.PacketRight) return;
            t.PacketPos = p; t.PacketLeft = lh; t.PacketRight = rh;
            object packets = Packets.GetValue(rig);
            int kept = packets == null ? 0 : (int)PacketCount.Invoke(packets, null);
            if (kept == 0) return;
            double sent = ((VRRig.VelocityTime)PacketAt.Invoke(packets, Newest)).time;
            if (sent == t.LastPacket) return;
            t.LastPacket = sent;
            float size = rig.scaleFactor;
            Vector3 l = p + rig.syncRotation * lh, r = p + rig.syncRotation * rh;
            var spot = new Spot { T = sent, X = p.x, Y = p.y, Z = p.z, LX = l.x, LY = l.y, LZ = l.z, RX = r.x, RY = r.y, RZ = r.z };
            var seen = spot; seen.T = now;
            t.Hiding.Remember(seen);
            Report(t, t.Hiding.Edge(spot));
            if (rig.grabbedRopeIndex != -1 || size < 0.95f || size > 1.05f || rig.hoverboardVisual != null && rig.hoverboardVisual.IsHeld) t.RestUntil = now + 2f;
            float cap = JumpCap(rig.Creator);
#if SELFTEST
            if (TestCap > 0f) cap = TestCap;
#endif
            if (cap >= t.CapHeld || now > t.CapUntil) { t.CapHeld = cap; t.CapUntil = now + 3f; }
            if (t.Hiding.InOpenAir == null) { t.Hiding.InOpenAir = OpenAir; t.Hiding.Solid = Solid; }
            if (now < t.RestUntil) { t.Moves.Break(); t.Hiding.Break(); return; }
            Sign(t, t.Hiding.Add(spot, kept < 3));
            if (t.Moves.SpeedSurface == null) t.Moves.SpeedSurface = Slippery;
            Report(t, t.Moves.Add(spot, t.CapHeld));
        }

        void WatchMyself(float now)
        {
            var me = VRRig.LocalRig;
            if (me == null) return;
            Vector3 p = me.transform.position, l = me.leftHand.rigTarget.position, r = me.rightHand.rigTarget.position;
            myself.Remember(new Spot { T = now, X = p.x, Y = p.y, Z = p.z, LX = l.x, LY = l.y, LZ = l.z, RX = r.x, RY = r.y, RZ = r.z });
        }

        static bool Solid(Spot a, Spot b)
        {
            var player = GorillaLocomotion.GTPlayer.Instance;
            if (player == null) return false;
            Vector3 from = new Vector3(a.X, a.Y, a.Z), to = new Vector3(b.X, b.Y, b.Z), way = (to - from).normalized;
            RaycastHit into, back;
            if (!Physics.Linecast(from, to, out into, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) || !Physics.Linecast(to, from, out back, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) return false;
            if (into.collider.attachedRigidbody != null || back.collider.attachedRigidbody != null) return false;
            return Vector3.Dot(into.normal, way) < -0.6f && Vector3.Dot(back.normal, way) > 0.6f && (to - from).magnitude - into.distance - back.distance > 0.3f;
        }

        static GliderHoldable[] gliders = new GliderHoldable[0];
        static float nextGliders;

        static bool OpenAir(Spot s)
        {
            var player = GorillaLocomotion.GTPlayer.Instance;
            var mode = GorillaGameManager.instance;
            if (player == null || mode != null && mode.GameType().ToString().IndexOf("Super", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            Vector3 at = new Vector3(s.X, s.Y, s.Z);
            if (Physics.CheckSphere(at, 0.6f, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) || !Physics.Raycast(at, Vector3.down, 80f, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) return false;
            int n = Physics.OverlapSphereNonAlloc(at, 0.3f, zones, ~0, QueryTriggerInteraction.Collide);
            if (n == zones.Length) return false;
            for (int i = 0; i < n; i++)
                if (zones[i].isTrigger && (zones[i].GetComponentInParent<GravityOverrideVolume>() != null || zones[i].GetComponentInParent<ForceVolume>() != null
                    || zones[i].GetComponentInParent<GorillaTag.Gravity.BasicGravityZone>() != null || zones[i].GetComponentInParent<GorillaTag.Gravity.GravityZoneProxy>() != null || zones[i].GetComponentInParent<GliderWindVolume>() != null)) return false;
            if (Time.unscaledTime >= nextGliders) { nextGliders = Time.unscaledTime + 10f; gliders = UnityEngine.Object.FindObjectsByType<GliderHoldable>(FindObjectsSortMode.None); }
            foreach (var g in gliders) if (g != null && (g.transform.position - at).sqrMagnitude < 9f) return false;
            return true;
        }

        static readonly Collider[] zones = new Collider[48];

        static bool Slippery(Spot s)
        {
            var player = GorillaLocomotion.GTPlayer.Instance;
            return player != null && (Slippery(player, new Vector3(s.LX, s.LY, s.LZ)) || Slippery(player, new Vector3(s.RX, s.RY, s.RZ)));
        }

        static bool Slippery(GorillaLocomotion.GTPlayer player, Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at, 0.45f, nearby, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (nearby[i].attachedRigidbody != null) return true;
                var s = nearby[i].GetComponent<GorillaSurfaceOverride>();
                if (s != null && (s.extraVelMaxMultiplier > 1.01f || s.slidePercentageOverride > 0.1f)) return true;
            }
            return false;
        }

        const float NoCap = 100f;

        static float JumpCap(NetPlayer p)
        {
            var g = GorillaGameManager.instance;
            if (g == null || p == null || g.slowJumpLimit < 1f) return NoCap;
            string mode = g.GameType().ToString();
            if (mode == "Casual") return g.slowJumpLimit;
            var tag = g as GorillaTagManager;
            if (tag != null && (mode == "Infection" || mode == "InfectionCompetitive"))
            {
                if (tag.isCurrentlyTag) return tag.currentIt == p ? g.fastJumpLimit : g.slowJumpLimit;
                if (!tag.currentInfected.Contains(p)) return g.slowJumpLimit;
                var playing = GorillaGameModes.GameMode.ParticipatingPlayers;
                int all = playing == null ? 0 : playing.Count, caught = Math.Max(1, tag.currentInfected.Count - 1);
                return all < 3 ? g.fastJumpLimit : Mathf.Clamp(g.slowJumpLimit + (g.fastJumpLimit - g.slowJumpLimit) / (all - 1) * (all - caught), g.slowJumpLimit, g.fastJumpLimit);
            }
            if (mode == "HuntDown" || mode == "Paintbrawl" || mode == "Ambush" || mode == "FreezeTag" || mode == "PropHunt") return Mathf.Max(8.5f, g.fastJumpLimit);
            return NoCap;
        }

        void WatchArms(float dt)
        {
            foreach (var t in Present)
            {
                if (t.Rig == null || !t.Rig.gameObject.activeInHierarchy) { t.Arms.Reset(); continue; }
                Vector3 head = t.Rig.headMesh.transform.position;
                Quaternion body = Quaternion.Inverse(t.Rig.transform.rotation);
                Vector3 l = body * (t.Rig.leftHand.rigTarget.position - head), r = body * (t.Rig.rightHand.rigTarget.position - head);
                Report(t, t.Arms.Sample(dt, t.Rig.scaleFactor, l.x, l.y, l.z, r.x, r.y, r.z));
                t.Data.TopReach = t.Arms.Top;
            }
        }

        public float SpeedCap
        {
            get
            {
                var g = GorillaGameManager.instance;
                if (g == null || g.slowJumpLimit < 1f) return 8.5f;
                string mode = g.GameType().ToString();
                if (mode.IndexOf("Super", StringComparison.OrdinalIgnoreCase) >= 0) return 14f;
                return mode == "Casual" ? g.slowJumpLimit : Mathf.Max(g.slowJumpLimit, g.fastJumpLimit);
            }
        }

        public void ToggleMute(Tracked t)
        {
            if (!t.Present || t.Rig == null) return;
            var p = NetworkSystem.Instance.GetPlayer(t.Data.Actor);
            var box = ContainerRef(t.Rig);
            if (p == null || p.IsNull || p.UserId != t.Data.UserId || box == null) return;
            bool on = !box.IsMutedFor(RigContainer.MuteReason.Manual);
            PlayerPrefs.SetInt(p.UserId, on ? 1 : 0);
            PlayerPrefs.Save();
            box.hasManualMute = true;
            box.SetMuted(RigContainer.MuteReason.Manual, on);
            foreach (var l in GorillaScoreboardTotalUpdater.allScoreboardLines)
                if (l != null && l.linePlayer != null && l.linePlayer.ActorNumber == p.ActorNumber && l.muteButton != null) { l.muteButton.isOn = on; l.muteButton.UpdateColor(); }
            GorillaScoreboardTotalUpdater.ReportMute(p, on ? 1 : 0);
            t.Muted = on;
            AddLog((on ? "Muted " : "Unmuted ") + Clean.Text(t.Data.Name, 12));
        }

        void AddLog(string s)
        {
            Log.Insert(0, DateTime.Now.ToString("HH:mm") + " " + s);
            if (Log.Count > 60) Log.RemoveAt(Log.Count - 1);
        }

        bool quiet;
        public void Refresh()
        {
            foreach (var t in Present)
            {
                t.Data.Detections.RemoveAll(d => d.Name != "Name changed in the room");
                t.Motion = new MotionTracker(); t.Arms = new ArmTracker(); t.Moves.Reset(); t.Hiding.Reset(); t.Signs.Clear(); t.LackScans = 0; t.HasPos = false;
                t.Data.TopSpeed = t.Data.TopReach = 0; t.UnownedScans = 0; t.Beats.Clear();
                if (t.DateNote == "Service is busy") { t.DateNote = null; t.DateTries = 0; t.NextDate = 0; t.AskedDate = false; }
            }
            quiet = true;
            try { Scan(); } finally { quiet = false; }
            nextScan = Time.unscaledTime + ScanEvery;
        }

        public void Scan()
        {
            string room = InRoom ? NetworkSystem.Instance.RoomName ?? "" : "";
            if (room != Room)
            {
                foreach (var t in Present) { t.Present = false; t.Rig = null; }
                Present.Clear();
                known.Clear();
                heard.Clear(); strange.Clear(); told.Clear(); erased.Clear(); myself.Reset();
                Room = room; roomSince = Time.unscaledTime; traffic.Clear(); planted.Clear();
                AddLog(room.Length > 0 ? "Joined room " + Clean.Text(room, 12) : "Left room");
            }
            if (room.Length == 0) return;

            var rigs = new Dictionary<int, VRRig>();
            foreach (var r in VRRigCache.ActiveRigs)
                if (r != null && !r.isOfflineVRRig && r.Creator != null) rigs[r.Creator.ActorNumber] = r;

            var holders = CountKeys();
            var seen = new HashSet<string>();
            foreach (var p in NetworkSystem.Instance.AllNetPlayers)
            {
                if (p == null || p.IsNull || p.IsLocal) continue;
                string id = string.IsNullOrEmpty(p.UserId) ? "actor-" + p.ActorNumber : p.UserId;
                if (!seen.Add(id)) continue;
                Tracked t;
                bool isNew = !known.TryGetValue(id, out t);
                if (isNew) { t = new Tracked(); t.Data.UserId = id; t.Data.FirstSeen = DateTime.Now; known[id] = t; }
                if (isNew || !t.Present) { t.Present = true; t.HasPos = false; Present.Add(t); AddLog("+ " + Clean.Text(p.NickName, 12)); }
                VRRig rig;
                t.Rig = rigs.TryGetValue(p.ActorNumber, out rig) ? rig : null;
                Update(t, p, holders);
            }
            for (int i = Present.Count - 1; i >= 0; i--)
                if (!seen.Contains(Present[i].Data.UserId))
                {
                    AddLog("- " + Clean.Text(Present[i].Data.Name, 12));
                    Present[i].Present = false; Present[i].Rig = null;
                    Present.RemoveAt(i);
                }
            Present.Sort((a, b) => a.Worst != b.Worst ? b.Worst.CompareTo(a.Worst) : a.Data.Actor.CompareTo(b.Data.Actor));
        }

        int others;

        Dictionary<string, int> CountKeys()
        {
            var n = new Dictionary<string, int>();
            others = 0;
            foreach (var p in NetworkSystem.Instance.AllNetPlayers)
            {
                if (p == null || p.IsNull || p.IsLocal) continue;
                others++;
                var pun = p.GetPlayerRef();
                if (pun == null || pun.CustomProperties == null) continue;
                int budget = 60;
                foreach (var kv in pun.CustomProperties)
                {
                    string key = kv.Key as string;
                    if (key == null || budget-- <= 0) continue;
                    int c; n.TryGetValue(key, out c); n[key] = c + 1;
                }
            }
            return n;
        }

        void Update(Tracked t, NetPlayer p, Dictionary<string, int> holders)
        {
            var d = t.Data;
            d.Name = p.NickName ?? "";
            d.Actor = p.ActorNumber;
            if (t.LastName != null && t.LastName.Length > 0 && t.LastName != d.Name) Report(t, Oddities.NameChange(t.LastName, d.Name));
            t.LastName = d.Name;
            d.Fps = t.Rig != null ? FpsRef(t.Rig) : 0;
            Report(t, Oddities.Fps(d.Fps));
            if (!quiet) Report(t, t.Still.Fps(d.Fps, Headset.Nearest(d.Fps) != 0));
            if (t.Rig != null)
            {
                Report(t, Oddities.Color(t.Rig.playerColor.r, t.Rig.playerColor.g, t.Rig.playerColor.b));
                if (!quiet) Report(t, t.Still.Color(t.Rig.playerColor.r, t.Rig.playerColor.g, t.Rig.playerColor.b));
                var box = ContainerRef(t.Rig);
                if (box != null) ReadHeadset(t, box.PlayerStats);
                t.Muted = box != null && box.IsMutedFor(RigContainer.MuteReason.Manual);
                var owned = OwnedRef(t.Rig);
                var ages = AgeRef(t.Rig);
                if (ages != null) foreach (var days in ages.Values) d.OldestItem = Math.Max(d.OldestItem, days);
                t.Badge = null;
                for (int i = 0; owned != null && i < Badges.Length; i += 2) if (owned.Contains(Badges[i])) { t.Badge = Badges[i + 1]; break; }
            }
            d.Platform = Platforms.Describe(NetworkSystem.Instance.GetPlayerPlatform(p), t.Rig != null ? OwnedRef(t.Rig) : null);
            Report(t, Signatures.CheckName(d.Name));

            TrafficReader sent;
            if (!quiet && traffic.TryGetValue(d.Actor, out sent)) { fresh.Clear(); sent.Second(fresh); foreach (var f in fresh) Report(t, f); }

            var pun = p.GetPlayerRef();
            if (pun == null || pun.CustomProperties == null) return;
            try { ListenToVoice(); } catch (Exception) { }
            if (sentStrange(d.Actor, others) is string odd) Report(t, Signatures.Odd(ActionReader.Strange + ": " + ActionReader.Title(odd), "Sent a game action called \"" + Clean.Text(odd, 40) + "\" that the normal game does not have, so a mod is running"));
            HashSet<string> claims;
            if (!t.Faker && (KnownMods(pun.CustomProperties.Keys) >= TamperReader.TooMany && !planted.ContainsKey(d.Actor) || told.TryGetValue(d.Actor, out claims) && KnownMods(claims) >= TamperReader.TooMany)) t.Faker = true;
            if (t.Faker)
            {
                Report(t, new Detection { Severity = Severity.Cheat, Name = TamperReader.FakeList, Reason = "Shows a huge list of mods at once. ii's Stupid Menu does that to break mod checkers, so the names are not listed" });
                return;
            }
            Report(t, Oddities.PropertyCount(pun.CustomProperties.Count));
            foreach (var kv in pun.CustomProperties)
            {
                string key = kv.Key as string;
                if (key == null || Planted(d.Actor, key)) continue;
                if (!d.Properties.ContainsKey(key) && d.Properties.Count >= 60) continue;
                d.Properties[key] = kv.Value == null ? "null" : Clean.Text(kv.Value.ToString(), 120);
                var found = owner.Signatures.MatchKey(key);
                int have;
                if (found != null && found.UnknownKey != null && holders.TryGetValue(key, out have) && Signatures.LooksVanilla(have, others))
                {
                    t.Data.Detections.RemoveAll(x => x.UnknownKey == key);
                    continue;
                }
                Report(t, found);
            }
            ReadInfo(d.Actor, pun.CustomProperties);
            CheckErased(t, others, holders);
            CheckMissing(t, pun.CustomProperties, holders);
            HashSet<byte> codes;
            if (strange.TryGetValue(d.Actor, out codes))
                foreach (byte code in codes)
                {
                    int same = 0;
                    foreach (var s in strange.Values) if (s.Contains(code)) same++;
                    if (!Signatures.LooksVanilla(same, others)) Report(t, Signatures.Odd("Unknown mod message " + code, "Sent a network message the normal game does not use (code " + code + "), so some mod is running"));
                }
            Detection message;
            if (heard.TryGetValue(d.Actor, out message)) Report(t, message);
            CheckCosmetics(t);
            Report(t, BypassReader.Unnamed(d.Detections));
            if (!t.AutoSaved && Plugin.AutoEvidence.Value && t.Worst == (int)Severity.Cheat)
            {
                t.AutoSaved = true;
                Save(new[] { t }, d.Name);
            }
        }

        string sentStrange(int actor, int players)
        {
            TrafficReader r;
            if (!traffic.TryGetValue(actor, out r)) return null;
            foreach (var kv in r.Acts.Unknown)
            {
                if (kv.Value < 2) continue;
                int same = 0;
                foreach (var o in traffic.Values) if (o.Acts.Unknown.ContainsKey(kv.Key)) same++;
                if (!Signatures.LooksVanilla(same, players)) return kv.Key;
            }
            return null;
        }

        void ReadHeadset(Tracked t, PlayerStatsReadonly s)
        {
            var d = t.Data;
            d.Ping = s.Ping; d.HeadsetFlags = (int)s.SystemPropertiesFlags; t.Target = s.TargetFPS;
            Report(t, Headset.Check(d.HeadsetFlags));
            int near = Headset.Nearest(d.Fps), n;
            if (near == 0) return;
            t.Beats.TryGetValue(near, out n); t.Beats[near] = n + 1;
            int best = 0;
            foreach (var b in t.Beats) if (b.Value >= 8 && b.Key > best) best = b.Key;
            d.Hertz = best;
        }

        void CheckCosmetics(Tracked t)
        {
            var rig = t.Rig;
            var owned = rig != null ? OwnedRef(rig) : null;
            if (rig == null || rig.inTryOnRoom || !CosmeticsReady(rig) || owned == null || owned.Count == 0 || rig.cosmeticSet == null || rig.cosmeticSet.items == null)
            { t.UnownedScans = 0; return; }
            var names = new List<string>();
            foreach (var i in rig.cosmeticSet.items)
                if (!i.isNullItem && !string.IsNullOrEmpty(i.itemName) && !i.itemName.Equals("null", StringComparison.OrdinalIgnoreCase)
                    && !i.itemName.Equals("NOTHING", StringComparison.OrdinalIgnoreCase) && !rig.IsItemAllowed(i.itemName))
                    names.Add(Clean.Text(string.IsNullOrEmpty(i.overrideDisplayName) ? i.displayName : i.overrideDisplayName, 24));
            if (names.Count == 0) { t.UnownedScans = 0; return; }
            if (++t.UnownedScans < 20) return;
            int same = 0;
            foreach (var o in Present) if (o.UnownedScans >= 20) same++;
            if (Signatures.LooksVanilla(same, Present.Count)) return;
            Report(t, new Detection
            {
                Severity = Severity.Suspicious, Name = "Unowned cosmetics (CosmetX?)",
                Reason = "Wearing items the game does not list as owned: " + string.Join(", ", names.ToArray()) + ". Very recent purchases can also cause this"
            });
        }

        internal void Report(Tracked t, Detection found)
        {
            if (found == null || t.Data.Detections.Count >= 40) return;
            foreach (var d in t.Data.Detections) if (d.Name == found.Name) return;
            if (!Watch.On(Watch.DetectorOf(found))) return;
            found.FirstSeen = DateTime.Now;
            t.Data.Detections.Add(found);
            bool first = Watch.Add(History, new Record { Time = found.FirstSeen, Who = t.Data.Name, UserId = t.Data.UserId, Room = Room, Found = found });
            if (quiet || !first) return;
            string who = Clean.Text(t.Data.Name, 12);
            AddLog("! " + who + ": " + found.Name);
            if (Plugin.Alerts.Value) owner.Toast.Show(who + "\n" + found.Name, Ui.SeverityColor((int)found.Severity));
        }

        void Motion(float dt)
        {
            float cap = SpeedCap;
            foreach (var t in Present)
            {
                if (t.Rig == null || !t.Rig.gameObject.activeInHierarchy) { t.HasPos = false; continue; }
                Vector3 pos = t.Rig.transform.position;
                Transform skull = t.Rig.headMesh.transform;
                Vector3 look = skull.forward;
                if (t.HasPos)
                {
                    Vector3 move = pos - t.LastPos;
                    float rise = move.y; move.y = 0;
                    float size = t.Rig.scaleFactor;
                    Report(t, t.Motion.Sample(new MotionTracker.Input
                    {
                        Dt = dt, Horizontal = move.magnitude, Vertical = rise, Scale = size, SpeedCap = cap,
                        HeadTurn = Vector3.Angle(t.LastLook, look) * (0.1f / dt),
                        Hanging = t.Rig.grabbedRopeIndex != -1
                    }));
                    t.Data.TopSpeed = t.Motion.TopSpeed; t.Data.SpeedCap = cap;
                }
                else t.Motion.Reset();
                t.LastPos = pos; t.LastLook = look; t.HasPos = true;
            }
        }

        public void Save(IEnumerable<Tracked> who, string label)
        {
            try
            {
                var now = DateTime.Now;
                string folder = Path.Combine(Plugin.DataFolder, "evidence");
                Directory.CreateDirectory(folder);
                string shot = Evidence.BaseName(label, now) + ".png";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot));
                var data = new List<EvidenceSubject>();
                foreach (var t in who) data.Add(t.Data);
                LastSaved = Path.GetFileName(Evidence.Write(folder, label, now, Evidence.Build(now, Room, data, shot)));
                AddLog("Evidence saved");
            }
            catch (Exception e) { LastSaved = "Save failed"; Plugin.Log.LogError("Evidence: " + e); }
        }

        public void ReportToGame(Tracked t, GorillaPlayerLineButton.ButtonType why)
        {
            if (t.Reported || !t.Present) return;
            var p = NetworkSystem.Instance.GetPlayer(t.Data.Actor);
            if (p == null || p.IsNull || p.UserId != t.Data.UserId) return;
            t.Reported = true;
            GorillaPlayerScoreboardLine line = null;
            foreach (var l in GorillaScoreboardTotalUpdater.allScoreboardLines)
                if (l != null && l.linePlayer != null && l.linePlayer.ActorNumber == p.ActorNumber && l.parentScoreboard != null) { line = l; break; }
            if (line != null) line.SetReportState(false, why);
            else GorillaPlayerScoreboardLine.ReportPlayer(p.UserId, why, p.NickName);
            AddLog("Reported " + Clean.Text(t.Data.Name, 12) + " (" + why + ")");
            Save(new[] { t }, t.Data.Name);
        }

        public bool TeleportAllowed
        {
            get
            {
                if (!InRoom) return false;
                string mode = NetworkSystem.Instance.GameModeString;
                return NetworkSystem.Instance.SessionIsPrivate || mode != null && mode.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public void TeleportTo(Tracked t)
        {
            if (!TeleportAllowed || t.Rig == null || !t.Rig.gameObject.activeInHierarchy) return;
            var player = GorillaLocomotion.GTPlayer.Instance;
            Vector3 head = t.Rig.headMesh.transform.position;
            Vector3 back = -Vector3.ProjectOnPlane(t.Rig.headMesh.transform.forward, Vector3.up).normalized;
            Vector3 spot = head + back * 1.2f + Vector3.up * 0.2f;
            if (Physics.Linecast(head, spot, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)
                || Physics.CheckSphere(spot, 0.25f, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) spot = head + Vector3.up * 0.4f;
            player.TeleportTo(spot, player.transform.rotation, false, true);
        }

        public void Disconnect() { joinAt = -1; JoinStatus = ""; NetworkSystem.Instance.ReturnToSinglePlayer(); }

        public void JoinRandom()
        {
            if (joinAt >= 0) return;
            if (InRoom) NetworkSystem.Instance.ReturnToSinglePlayer();
            joinAt = Time.unscaledTime + 1.5f;
            joinDeadline = joinAt + 10f;
            JoinStatus = "Joining...";
        }

        void TickJoin(float now)
        {
            if (joinAt < 0)
            {
                if (JoinStatus == "Joining...") { if (InRoom) JoinStatus = ""; else if (now > joinDeadline + 15f) JoinStatus = "Join failed, try again"; }
                return;
            }
            if (now < joinAt) return;
            if (InRoom) { if (now > joinDeadline) { joinAt = -1; JoinStatus = "Could not leave"; } return; }
            joinAt = -1;
            var pnc = PhotonNetworkController.Instance;
            var trigger = pnc.currentJoinTrigger;
            if (trigger == null || trigger == pnc.privateTrigger) trigger = GorillaComputer.instance.GetJoinTriggerForZone("forest");
            if (trigger == null) { JoinStatus = "No map found"; return; }
            pnc.AttemptToJoinPublicRoom(trigger, JoinType.Solo, null, false);
        }
    }
}