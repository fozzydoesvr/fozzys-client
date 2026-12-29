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
        public bool Present = true, AutoSaved, Reported;
        public int UnownedScans;
        public readonly MotionTracker Motion = new MotionTracker();
        public readonly ArmTracker Arms = new ArmTracker();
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
        readonly Collider[] around = new Collider[64];

        public Lobby(Checker c)
        {
            owner = c;
            PhotonNetwork.NetworkingClient.EventReceived += OnEvent;
        }

        void OnEvent(EventData e)
        {
            if (e.Sender > 0 && Signatures.StrangeEvent(e.Code))
            {
                HashSet<byte> codes;
                if (!strange.TryGetValue(e.Sender, out codes)) strange[e.Sender] = codes = new HashSet<byte>();
                if (codes.Count < 8) codes.Add(e.Code);
                return;
            }
            if (e.Code != 53 && e.Code != 74) return;
            try
            {
                var data = e.CustomData as object[];
                var d = data == null || data.Length == 0 ? null : Signatures.MatchEvent(e.Code, data[0] as string);
                if (d != null) heard[e.Sender] = d;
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
            if (Plugin.MotionChecks.Value && now >= nextArms) { float dt = now - lastArms; lastArms = now; nextArms = now + ArmsEvery; WatchArms(dt); }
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

        public void Scan()
        {
            string room = InRoom ? NetworkSystem.Instance.RoomName ?? "" : "";
            if (room != Room)
            {
                foreach (var t in Present) { t.Present = false; t.Rig = null; }
                Present.Clear();
                known.Clear();
                heard.Clear(); strange.Clear();
                Room = room;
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
            if (t.Rig != null)
            {
                Report(t, Oddities.Color(t.Rig.playerColor.r, t.Rig.playerColor.g, t.Rig.playerColor.b));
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

            var pun = p.GetPlayerRef();
            if (pun == null || pun.CustomProperties == null) return;
            Report(t, Oddities.PropertyCount(pun.CustomProperties.Count));
            foreach (var kv in pun.CustomProperties)
            {
                string key = kv.Key as string;
                if (key == null) continue;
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
            if (!t.AutoSaved && Plugin.AutoEvidence.Value && t.Worst == (int)Severity.Cheat)
            {
                t.AutoSaved = true;
                Save(new[] { t }, d.Name);
            }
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

        internal bool NothingNear(VRRig rig, Vector3 pos, float size, LayerMask ground)
        {
            if (size < 0.9f || size > 1.1f || Physics.CheckSphere(pos, 2f, ground, QueryTriggerInteraction.Ignore) || !Physics.Raycast(pos, Vector3.down, 80f, ground, QueryTriggerInteraction.Ignore)) return false;
            var mine = GorillaTagger.Instance.offlineVRRig;
            if (rig.zoneEntity == null || mine.zoneEntity == null || rig != mine && rig.zoneEntity.currentZone != mine.zoneEntity.currentZone) return false;
            if (rig.hoverboardVisual != null && rig.hoverboardVisual.IsHeld) return false;
            foreach (var o in VRRigCache.ActiveRigs) if (o != null && o != rig && (o.transform.position - pos).sqrMagnitude < 6.25f) return false;
            int n = Physics.OverlapSphereNonAlloc(pos, 3f, around, ~0, QueryTriggerInteraction.Collide);
            if (n == around.Length) return false;
            for (int i = 0; i < n; i++)
            {
                var a = around[i];
                if (a.GetComponentInParent<ForceVolume>() != null || a.GetComponentInParent<GliderWindVolume>() != null || a.GetComponentInParent<GliderHoldable>() != null || a.GetComponentInParent<GorillaLocomotion.Swimming.WaterVolume>() != null
                    || a.GetComponentInParent<GorillaTag.Gravity.BasicGravityZone>() != null || a.GetComponentInParent<GravityOverrideVolume>() != null || a.GetComponentInParent<GorillaLocomotion.Climbing.GorillaClimbable>() != null) return false;
            }
            return true;
        }

        static readonly string[] OwnMovement = { "Super", "Guardian", "Prop", "Custom", "Builder" };
        static bool NormalMovement
        {
            get
            {
                var g = GorillaGameManager.instance;
                string mode = g == null ? "" : g.GameType().ToString();
                foreach (var m in OwnMovement) if (mode.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0) return false;
                return true;
            }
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

        void Report(Tracked t, Detection found)
        {
            if (found == null || t.Data.Detections.Count >= 40) return;
            foreach (var d in t.Data.Detections) if (d.Name == found.Name) return;
            found.FirstSeen = DateTime.Now;
            t.Data.Detections.Add(found);
            string who = Clean.Text(t.Data.Name, 12);
            AddLog("! " + who + ": " + found.Name);
            if (Plugin.Alerts.Value) owner.Toast.Show(who + "\n" + found.Name, Ui.SeverityColor((int)found.Severity));
        }

        void Motion(float dt)
        {
            float cap = SpeedCap; bool normal = NormalMovement;
            var me = GorillaLocomotion.GTPlayer.Instance;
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
                        Hanging = t.Rig.grabbedRopeIndex != -1,
                        Gravity = Physics.gravity.y,
                        OpenAir = normal && NothingNear(t.Rig, pos, size, me.locomotionEnabledLayers)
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