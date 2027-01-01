using System;
using System.Collections.Generic;
using System.Text;
using BepInEx;
using GorillaNetworking;
using Photon.Voice;
using Photon.Voice.Unity;
using TMPro;
using UnityEngine;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.utilitymenu", "Fozzy Utility Menu", Suite.Version)]
    public sealed class UtilityMenuPlugin : BaseUnityPlugin { void Awake() { new UtilityMod().Attach(this, Logger); } }

    internal sealed class UtilityMod : SuiteMod
    {
        protected override string Id { get { return "utility"; } }
        protected override string Title { get { return "Utility"; } }
        protected override string Icon { get { return "gear"; } }
        protected override int Order { get { return 2; } }
        protected override string[] Tabs { get { return new[] { "Lobby", "door", "Players", "person", "Voice", "mic", "World", "sun", "Sounds", "music", "More", "more" }; } }

        readonly Opt<string> mic = new Opt<string>("voice.mic", ""), time = new Opt<string>("world.time", ""), weather = new Opt<string>("world.weather", "Game");
        readonly Opt<bool> chatPanel = new Opt<bool>("chat.panel", false);
        readonly Spotify spotify = new Spotify(); SoundBoard sounds; VRRig picked; string lastRoom = ""; float nextCheck; Recorder tuned; TextMeshPro panel; string profileSeen;

        protected override void Ready() { sounds = new SoundBoard(); }
        protected override void Quit() { if (sounds != null) sounds.StopAll(); spotify.Close(); }

        static string Result(NetJoinResult r) { return r == NetJoinResult.Success ? "Joined" : r == NetJoinResult.FallbackCreated ? "Room made" : r == NetJoinResult.Failed_Full ? "That room is full" : r == NetJoinResult.AlreadyInRoom ? "You are already there" : "Could not join"; }
        static void Join(string code, JoinType how)
        {
            code = (code ?? "").Trim().ToUpperInvariant(); if (code.Length == 0) return;
            if (code.Length > 10 && how == JoinType.Solo) { Suite.Say("Room codes have 10 letters at most", Ui.Yellow); return; }
            if (how == JoinType.Solo && !GorillaComputer.instance.CheckAutoBanListForName(code)) { Suite.Say("The game does not allow that room name", Ui.Red); return; }
            Suite.Say("Joining " + code); PhotonNetworkController.Instance.AttemptToJoinSpecificRoomWithCallback(code, how, r => Suite.Main(() => Suite.Say(Result(r), r == NetJoinResult.Success || r == NetJoinResult.FallbackCreated ? Ui.Green : Ui.Yellow)), 0);
        }
        static void JoinPublic()
        {
            var c = PhotonNetworkController.Instance; var t = c.currentJoinTrigger != null ? c.currentJoinTrigger : GorillaComputer.instance.GetJoinTriggerForZone("forest");
            if (t == null) { Suite.Say("No public rooms from here", Ui.Yellow); return; } c.AttemptToJoinPublicRoom(t, JoinType.Solo, null, false); Suite.Say("Looking for a room");
        }
        static void Leave() { NetworkSystem.Instance.ReturnToSinglePlayer(); }

        // Microphone
        List<DeviceInfo> Mics() { var l = new List<DeviceInfo>(); var r = GorillaTagger.Instance.myRecorder; if (r != null && r.MicrophonesEnumerator != null) foreach (var d in r.MicrophonesEnumerator) l.Add(d); return l; }
        void UseMic(string name)
        {
            mic.V = name; var r = GorillaTagger.Instance.myRecorder; if (r == null) { Suite.Say("Will be used when you join a room"); return; }
            foreach (var d in Mics()) if (d.Name == name) { if (!r.MicrophoneDevice.Equals(d)) { r.MicrophoneDevice = d; r.RestartRecording(true); } Suite.Say("Microphone: " + Suite.Safe(name, 30), Ui.Green); tuned = r; return; }
            Suite.Say("That microphone is not plugged in", Ui.Yellow);
        }
        static void Talk(string mode) { GorillaComputer.instance.pttType = mode; PlayerPrefs.SetString("pttType", mode); PlayerPrefs.Save(); }

        // Sky
        static BetterDayNightManager Sky { get { return BetterDayNightManager.instance; } }
        static List<KeyValuePair<string, int>> Times() { var l = new List<KeyValuePair<string, int>>(); if (Sky == null) return l; int n = Mathf.Min(Sky.dayNightLightmapNames.Length, Sky.timeOfDayRange.Length); for (int i = 0; i < n; i++) { string s = Sky.dayNightLightmapNames[i]; if (!l.Exists(x => x.Key == s)) l.Add(new KeyValuePair<string, int>(s, i)); } return l; }
        void ApplyWorld(bool reset)
        {
            if (Sky == null) return;
            if (time.V.Length > 0) { var t = Times().Find(x => x.Key == time.V); if (t.Key != null) Sky.SetTimeOfDay(t.Value, true); } else if (reset) Sky.ClearTimeOfDay(true);
            if (weather.V == "Rain") Sky.SetFixedWeather(BetterDayNightManager.WeatherType.Raining, true); else if (weather.V == "Clear") Sky.SetFixedWeather(BetterDayNightManager.WeatherType.None, true); else if (reset) Sky.ClearFixedWeather(true);
        }

        protected override void Tick()
        {
            Chat.Tick(Id); sounds.Tick(); spotify.Tick(); Panel();
            if (Personal.Pressed("sound.stopkey")) sounds.StopAll();
            if (Time.unscaledTime < nextCheck) return; nextCheck = Time.unscaledTime + 2f;
            if (People.Room) lastRoom = People.RoomName;
            var r = GorillaTagger.Instance.myRecorder; if (r != null && r != tuned) { tuned = r; if (mic.V.Length > 0) foreach (var d in Mics()) if (d.Name == mic.V && !r.MicrophoneDevice.Equals(d)) { r.MicrophoneDevice = d; r.RestartRecording(true); } }
            string sky = time.V + weather.V; bool changed = profileSeen != null && profileSeen != sky; profileSeen = sky; if (changed || time.V.Length > 0 && Sky != null && (int)Sky.currentSetting != 0 || weather.V != "Game" && Sky != null && !Sky.overrideWeather) ApplyWorld(changed);
        }

        void Panel()
        {
            if (!chatPanel.V) { if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false); return; }
            if (panel == null) { panel = Ui.Text(null, "FozzyChatPanel", 0.16f, new Vector2(0.42f, 0.24f), TextAlignmentOptions.BottomLeft); UnityEngine.Object.DontDestroyOnLoad(panel.gameObject); panel.textWrappingMode = TextWrappingModes.Normal; }
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            var h = Camera.main.transform; panel.transform.position = h.position + h.forward * 0.75f - h.right * 0.30f - h.up * 0.08f; panel.transform.rotation = Quaternion.LookRotation(panel.transform.position - h.position, h.up);
            var b = new StringBuilder(); var l = Chat.Lines; for (int i = Mathf.Max(0, l.Count - 7); i < l.Count; i++) if (Time.unscaledTime - (float)l[i][4] < 40f) b.Append("<color=").Append(Chat.SafeColor((string)l[i][2])).Append('>').Append(l[i][1]).Append("</color> ").Append(l[i][3]).Append('\n'); string s = b.ToString(); if (panel.text != s) panel.text = s;
        }

        protected override void Draw(string page, Page p)
        {
            if (sounds == null) { p.Note("Getting ready", 1); return; }
            if (Personal.Profiles.DetailPage(p, page, "Profile", "Profiles")) return;
            var gc = GorillaComputer.instance;
            switch (page)
            {
                case "Lobby":
                    p.Note(People.Room ? "Room " + Suite.Safe(People.RoomName, 12) + (NetworkSystem.Instance.SessionIsPrivate ? " (private)" : " (public)") + "\n" + NetworkSystem.Instance.RoomPlayerCount + " players, " + Suite.Safe(People.Mode, 20) : "Not in a room", 1);
                    p.Ask("Join room by code", "Type a code", "Room code", "", s => Join(s, JoinType.Solo)); p.Button(People.Room ? "Change to another room" : "Join public room", "", JoinPublic); if (lastRoom.Length > 0 && lastRoom != People.RoomName) p.Button("Rejoin " + Suite.Safe(lastRoom, 12), "", () => Join(lastRoom, JoinType.Solo));
                    if (People.Room) p.Danger("Leave room", "", Leave); p.Go("Friends", "Join them", "Friends"); p.Go("Game mode", Suite.Safe(gc.currentGameMode.Value, 14), "Game mode"); if (People.Room) p.Button("Copy room code", "", () => { GUIUtility.systemCopyBuffer = People.RoomName; Suite.Say("Copied", Ui.Green); }); break;
                case "Friends": Friends(p); break;
                case "Game mode":
                    p.Note("Used for the next room you join", 1); foreach (var m in new[] { "Infection", "Casual", "HuntDown", "Paintbrawl", "FreezeTag", "Guardian" }) { string n = m; GorillaGameModes.GameModeType t; if (Enum.TryParse(n, true, out t)) p.Lit(n, "", string.Equals(gc.currentGameMode.Value, t.ToString(), StringComparison.OrdinalIgnoreCase), () => gc.SetGameModeWithoutButton(t.ToString())); } p.Go("Back", "", "Lobby"); break;
                case "Players": p.Grid = true; foreach (var r in People.All) { var x = r; p.Tile(People.Name(x), (Crew.Of(x) != null ? "Fozzy, " : "") + People.Fps(x) + " fps" + (People.It(x) ? ", tagged" : ""), People.Tint(x), () => { picked = x; Suite.Go("Player"); }); } break;
                case "Player": Player(p); break; case "Fozzy players": Crew.Page(p, "More"); break;
                case "Voice":
                    p.Note("Mic: " + Suite.Safe(mic.V.Length == 0 ? "Game default" : mic.V, 34), 1);
                    foreach (var m in new[] { "OPEN MIC", "PUSH TO TALK", "PUSH TO MUTE" }) { string n = m; p.Lit(n[0] + n.Substring(1).ToLowerInvariant(), "", gc.pttType == n, () => Talk(n)); }
                    p.Go("Choose microphone", "", "Microphone"); var rec = GorillaTagger.Instance.myRecorder; p.Button("Mic status", rec == null ? "Join a room first" : rec.IsCurrentlyTransmitting ? "Sending" : rec.TransmitEnabled ? "Ready" : "Quiet", null); break;
                case "Microphone": { var all = Mics(); if (all.Count == 0) p.Note("Microphones show up here after you\njoin a room", 2); foreach (var d in all) { string n = d.Name; p.Lit(Suite.Safe(n, 34), "", GorillaTagger.Instance.myRecorder.MicrophoneDevice.Name == n, () => UseMic(n)); } p.Go("Back", "", "Voice"); break; }
                case "World": p.Go("Time of day", time.V.Length == 0 ? "Game" : time.V, "Time of day"); foreach (var w in new[] { "Game", "Rain", "Clear" }) { string n = w; p.Lit(n == "Game" ? "Weather: game default" : "Weather: " + n.ToLowerInvariant(), "", weather.V == n, () => { weather.V = n; ApplyWorld(true); profileSeen = time.V + weather.V; }); } p.Note("Only you see these changes", 1); break;
                case "Time of day": p.Lit("Game default", "", time.V.Length == 0, () => { time.V = ""; ApplyWorld(true); profileSeen = time.V + weather.V; }); foreach (var t in Times()) { string n = t.Key; p.Lit(Suite.Safe(n, 20), "", time.V == n, () => { time.V = n; ApplyWorld(true); profileSeen = time.V + weather.V; }); } p.Go("Back", "", "World"); break;
                case "Sounds": sounds.Draw(p); break;
                case "More": p.Go("Fozzy players", "", "Fozzy players"); p.Go("Live chat", "", "Chat"); p.Go("Chat setup", "", "Chat setup"); p.Go("Music", "", "Music"); p.Go("Cosmetics", "", "Cosmetics"); p.Go("Profiles", "", "Profiles"); p.Go("Menu position", "", "Menu"); p.Go("Keys and buttons", "", "Inputs"); p.Go("Themes", "", "Themes"); p.Go("My 3 themes", "", "Theme slots"); break;
                case "Chat": Chat.ReadPage(p); p.Toggle("Show in front of me", chatPanel); p.Go("Setup", "", "Chat setup"); break;
                case "Chat setup": Chat.SetupPage(p); break;
                case "Music": spotify.Draw(p); break;
                case "Spotify setup": spotify.Setup(p); break;
                case "Search songs": spotify.Results(p); break;
                case "Cosmetics": Cosmetics(p); break;
                case "Profiles": Personal.ProfilesPage(p); break;
                case "Menu": Host.MenuPage(p); break;
                case "Inputs": Personal.InputPage(p); break;
                case "Themes": Personal.ThemesPage(p); break;
                case "Theme slots": Personal.SlotsPage(p); break;
            }
        }

        void Friends(Page p)
        {
            var back = FriendBackendController.Instance; p.Button("Refresh", "", () => { if (FriendSystem.Instance != null) FriendSystem.Instance.RefreshFriendsList(); });
            var l = back == null ? null : back.FriendsList; if (l == null || l.Count == 0) p.Button("No friends listed yet", "", null);
            else foreach (var f in l)
            {
                var x = f.Presence; if (x == null) continue; string room = x.RoomId ?? ""; bool open = x.IsPublic ?? false;
                p.Button(Suite.Safe(x.UserName, 14), room.Length == 0 ? "Offline or hidden" : "Join " + (open ? "public" : Suite.Safe(room, 10)), room.Length == 0 ? (Action)null : () => Join(room, open ? JoinType.FriendStationPublic : JoinType.FriendStationPrivate));
            }
            p.Go("Back", "", "Lobby");
        }
        void Player(Page p)
        {
            if (!People.Here(picked)) { p.Note("That player left", 1); p.Go("Back", "", "Players"); return; } var r = picked; var c = r.playerColor; p.Heading = People.Name(r);
            string far = r == People.Me ? "this is you" : Vector3.Distance(r.transform.position, Camera.main.transform.position).ToString("0.0") + " m away";
            p.Note(People.Fps(r) + " fps, " + far + "\nSpeed " + People.Speed(r).ToString("0.0") + ", size " + r.scaleFactor.ToString("0.00") + "\nColor " + Mathf.RoundToInt(c.r * 9) + " " + Mathf.RoundToInt(c.g * 9) + " " + Mathf.RoundToInt(c.b * 9) + (People.It(r) ? "\nTagged" : "\nNot tagged") + (r.Creator != null && r.Creator.IsMasterClient ? ", room host" : "") + (People.Talking(r) ? ", talking" : ""), 3);
            if (r != People.Me && r.Creator != null) p.Button("Send friend request", "", () => { if (FriendBackendController.Instance != null) { FriendBackendController.Instance.AddFriend(r.Creator); Suite.Say("Friend request sent"); } });
            p.Button("Use this color", "", () => GorillaTagger.Instance.UpdateColor(c.r, c.g, c.b)); p.Go("Back", "", "Players");
        }
        static void Cosmetics(Page p)
        {
            var cc = CosmeticsController.instance; if (!Worn.Ready) { p.Note("Not loaded yet", 1); return; } int on = 0;
            foreach (var i in cc.currentWornSet.items) { if (i.isNullItem) continue; on++; var item = i; string n = string.IsNullOrEmpty(i.overrideDisplayName) ? i.displayName : i.overrideDisplayName; p.Button(Suite.Safe(n, 20), "Take off", () => TakeOff(item)); }
            if (on == 0) p.Note("You are not wearing anything", 1); else p.Danger("Take everything off", "", () => { foreach (var i in (CosmeticsController.CosmeticItem[])cc.currentWornSet.items.Clone()) if (!i.isNullItem) TakeOff(i); });
            bool hide = Suite.Get("cosmetics.hide") == "1"; p.Toggle("Hide other players' cosmetics", hide, () => { cc.SetHideCosmeticsFromRemotePlayers(!hide); Suite.Put("cosmetics.hide", hide ? null : "1"); });
            bool more = false; foreach (var m in Bus.Mods) more |= (string)m["id"] == "wardrobe"; if (more) p.Button("Open Wardrobe", "", () => Bus.Get<Action<string, string>>("menu.page")("wardrobe", null));
        }
        static void TakeOff(CosmeticsController.CosmeticItem i) { if (Worn.Off(i)) Worn.Finish(); }
#if SELFTEST
        internal override void Test(string what) { if (what.StartsWith("time:")) { time.V = what.Substring(5); ApplyWorld(true); } else if (what == "sounds") sounds.Rescan(); else if (what.StartsWith("play:")) sounds.Play(what.Substring(5)); }
#endif
    }
}
