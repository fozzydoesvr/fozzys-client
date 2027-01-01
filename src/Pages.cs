using System;
using System.Collections.Generic;
using UnityEngine;

namespace FozzysModChecker
{
    public sealed class Pages
    {
        readonly Checker c;
        string page = "Detections";
        int scroll;
        Tracked selected;
        Record opened;
        string onlyId, group;
        bool wasButton;
        float nextRefresh, refreshed = -9f;

        public Pages(Checker checker)
        {
            c = checker;
            c.View.Refresh.Press = Refresh;
            Tab("Detections", "shield", true, 0);
            Tab("Mod list", "layers", true, 1);
            Tab("Scan gun", "gun", true, 2);
            Tab("Camera", "camera", true, 3);
            Tab("Evidence", "folder", true, 4);
            Tab("Players", "person", false, 0);
            Tab("Room", "door", false, 1);
            Tab("Lobby log", "calendar", false, 2);
            Tab("Customize", "sun", false, 3);
            Tab("Settings", "gear", false, 4);
        }

        void Tab(string name, string icon, bool left, int slot) { c.View.AddTab(name, icon, left, slot, () => Go(name)); }
        void Go(string p) { page = p; scroll = 0; }
        void Refresh() { refreshed = Time.unscaledTime; c.Lobby.Refresh(); }

#if SELFTEST
        public void TestGo(string p) { Go(p); nextRefresh = 0; }
        public void TestGroup(string g) { group = g; TestGo("Group"); }
        public void TestOpen(Record r) { opened = r; TestGo("Details"); }
#endif
        public void OpenPlayer(Tracked t)
        {
            selected = t;
            Go("Player");
            if (!c.View.Visible) c.View.Show(true);
            nextRefresh = 0;
        }

        public void Tick()
        {
            var input = ControllerInputPoller.instance;
            bool down = Plugin.MenuButton.Value.Trim().ToUpperInvariant() == "Y" ? input.leftControllerSecondaryButton : input.leftControllerPrimaryButton;
            if (down && !wasButton) { c.View.Show(!c.View.Visible); nextRefresh = 0; }
            wasButton = down;
            if (!c.View.Visible) return;

            var tagger = GorillaTagger.Instance;
            var head = Camera.main.transform;
            c.View.Animate();
            if (c.View.Touch(tagger.rightHandTriggerCollider.transform.position, head))
            {
                tagger.StartVibration(false, 0.35f, 0.05f);
                nextRefresh = 0;
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.5f;
            Draw();
        }

        public void Hold()
        {
            if (!c.View.Visible) return;
            var rig = GorillaTagger.Instance.offlineVRRig;
            Transform controller = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(true);
#if SELFTEST
            if (SelfTest.Hand != null) controller = SelfTest.Hand;
#endif
            c.View.Place(controller, rig.leftHandTransform, Quaternion.Inverse(Quaternion.Euler(rig.leftHand.trackingRotationOffset)), Camera.main.transform, Mathf.Max(0.1f, rig.scaleFactor));
        }

        static BepInEx.Configuration.ConfigEntry<float> Tilt { get { return Plugin.MenuHold.Value == Plugin.HoldFloat ? Plugin.MenuTilt : Plugin.PalmTilt; } }

        static Row Toggle(string label, BepInEx.Configuration.ConfigEntry<bool> e)
        {
            return new Row(label, e.Value ? "Enabled" : "Disabled", e.Value ? Ui.Green : Ui.Red, () => e.Value = !e.Value);
        }

        static Row Do(string label, string status, Action a) { return new Row(label, status, Ui.Green, a); }

        Row PlayerRow(Tracked t)
        {
            var d = t.Data;
            string status = d.Detections.Count == 0 ? "Clean" : t.WorstDetection.Name + (d.Detections.Count > 1 ? " +" + (d.Detections.Count - 1) : "");
            return new Row(Clean.Text(d.Name, 14), Clean.Text(status, 40), Ui.SeverityColor(t.Worst), () => OpenPlayer(t)) { Look = Look.Tile };
        }

        void Draw()
        {
            var rows = new List<Row>();
            string text = null; int slots = 0; bool grid = page == "Players" || page == "Themes" || page == "Shaders";
            var lobby = c.Lobby;
            string heading = page;

            switch (page)
            {
                case "Detections":
                    foreach (var t in lobby.Present) if (t.Data.Detections.Count > 0) rows.Add(PlayerRow(t));
                    slots = 1;
                    text = !lobby.InRoom ? "Join a room to scan players." : lobby.Present.Count + " players scanned\n" + lobby.DetectedCount + " with detections";
                    break;
                case "Players":
                    foreach (var t in lobby.Present) rows.Add(PlayerRow(t));
                    if (rows.Count == 0) { slots = 1; text = "No other players here."; }
                    break;
                case "Mod list":
                    ModList(rows);
                    if (rows.Count == 0) { slots = 2; text = "No mods seen in this room.\n" + c.Signatures.DetectorCount + " detectors running."; }
                    break;
                case "Player":
                    PlayerPage(rows, out text, out slots, out heading);
                    break;
                case "Report":
                    ReportPage(rows, out text, out slots);
                    break;
                case "Scan gun":
                    slots = 3;
                    text = "Hold RIGHT GRIP to aim.\nPull RIGHT TRIGGER on a player\nto open them here.\nBeam: green clean, red cheat,\nyellow suspicious, blue mod.";
                    rows.Add(Toggle("Scan gun", Plugin.Gun));
                    rows.Add(Do("Beam tilt", Plugin.GunPitch.Value.ToString("0") + " degrees", () => Plugin.GunPitch.Value = Plugin.GunPitch.Value >= 60 ? -30 : Plugin.GunPitch.Value + 15));
                    break;
                case "Camera":
                    CameraPage(rows, out text, out slots, out heading);
                    break;
                case "Themes":
                    foreach (var n in Ui.ThemeNames)
                    {
                        string name = n; bool on = Plugin.Theme.Value == n;
                        rows.Add(new Row(on ? "> " + n + " <" : n, "", Color.white, () => Plugin.Theme.Value = name) { Fill = Ui.ThemeColor(n) });
                    }
                    break;
                case "Shaders":
                    for (int i = 0; i < Shaders.Count; i++)
                    {
                        string name = Shaders.NameOf(i); bool on = Plugin.Shader.Value == name;
                        rows.Add(new Row(on ? "> " + name + " <" : name, "", Color.white, () => Plugin.Shader.Value = name) { Fill = Shaders.SwatchOf(i) });
                    }
                    break;
                case "Evidence":
                    slots = 2;
                    text = "Saved to BepInEx/\nFozzysModChecker/evidence\nLast: " + (lobby.LastSaved.Length == 0 ? "none" : Clean.Text(lobby.LastSaved, 26));
                    rows.Add(Do("Save whole lobby", lobby.Present.Count + " players", () => { if (lobby.Present.Count > 0) lobby.Save(lobby.Present.ToArray(), "lobby"); }));
                    if (selected != null) rows.Add(Do("Save selected", Clean.Text(selected.Data.Name, 14), () => lobby.Save(new[] { selected }, selected.Data.Name)));
                    rows.Add(Toggle("Auto save cheaters", Plugin.AutoEvidence));
                    if (selected != null) rows.Add(Do("Why flagged", Clean.Text(selected.Data.Name, 14), () => { onlyId = selected.Data.UserId; Go("History"); }));
                    break;
                case "Room":
                    slots = 1;
                    text = lobby.InRoom ? "Room " + Clean.Text(lobby.Room, 14) + "\n" + (lobby.Present.Count + 1) + " players" : "Not in a room\n" + lobby.JoinStatus;
                    rows.Add(new Row("Disconnect", lobby.InRoom ? "Leave this room" : "Not connected", Ui.Red, () => { if (lobby.InRoom) lobby.Disconnect(); }) { Look = lobby.InRoom ? Look.Danger : Look.Button });
                    rows.Add(Do("Join random room", lobby.JoinStatus.Length > 0 ? lobby.JoinStatus : "Public", lobby.JoinRandom));
                    rows.Add(Do("Mic", Mic, NextMic));
                    break;
                case "Lobby log":
                    LogPage(rows, out text, out slots);
                    break;
                case "Detectors":
                    DetectorPage(rows, out text, out slots);
                    break;
                case "Group":
                    GroupPage(rows, out text, out slots, out heading);
                    break;
                case "History":
                    HistoryPage(rows, out text, out slots, out heading);
                    break;
                case "Details":
                    DetailPage(rows, out text, out slots, out heading);
                    break;
                case "Customize":
                    Customize(rows);
                    break;
                case "Settings":
                    var sig = c.Signatures;
                    slots = 2;
                    text = "<size=125%>" + sig.DetectorCount + " detectors</size>\nDetects " + sig.ModCount + " mods and menus\n" + (sig.Count + sig.IdCount) + " tags, " + (sig.NameCount + sig.WordCount) + " names\n"
                        + sig.MessageCount + " messages, " + Signatures.Checks.Length + " checks\n" + ActionReader.Actions.Length + " game actions watched";
                    rows.Add(new Row("People online now", c.Counter.Short, Plugin.UserCounter.Value ? Ui.Green : Ui.Red, () => Plugin.UserCounter.Value = !Plugin.UserCounter.Value));
                    rows.Add(Do("Join the Discord", Plugin.JustOpened ? "Opened on your PC" : "Opens on your PC", Plugin.OpenInvite));
                    rows.Add(Do("Detectors", (Watch.All.Length - Watch.OffCount) + " of " + Watch.All.Length + " on", () => Go("Detectors")));
                    rows.Add(Toggle("Name tags", Plugin.NameTags));
                    rows.Add(Toggle("Alerts", Plugin.Alerts));
                    rows.Add(Toggle("Hidden mod checks", Plugin.MotionChecks));
                    rows.Add(Toggle("Auto save cheaters", Plugin.AutoEvidence));
                    rows.Add(Toggle("Scan gun", Plugin.Gun));
                    rows.Add(Toggle("Touch sounds", Plugin.Sounds));
                    rows.Add(Do("How you hold the menu", Plugin.MenuHold.Value, () => Plugin.MenuHold.Value = Plugin.MenuHold.Value == Plugin.HoldFloat ? Plugin.HoldInPalm : Plugin.HoldFloat));
                    rows.Add(Do("Menu tilt", Tilt.Value.ToString("0") + " degrees", () => Tilt.Value = Tilt.Value >= 60 ? -60 : Tilt.Value + 15));
                    rows.Add(Do("Menu size", (Plugin.MenuSize.Value * 100).ToString("0") + "%", () => Plugin.MenuSize.Value = Plugin.MenuSize.Value >= 1.45f ? 0.7f : Mathf.Round(Plugin.MenuSize.Value * 10 + 1) / 10f));
                    rows.Add(Toggle("Player side panel", Plugin.SidePanel));
                    rows.Add(Toggle("Mini player", Plugin.Mini));
                    rows.Add(Toggle("Account dates", Plugin.AccountDates));
                    break;
            }

            int room = MenuView.Fits(slots, grid);
            var view = rows;
            if (rows.Count > room)
            {
                int per = room - 1, pageCount = (rows.Count + per - 1) / per;
                scroll %= pageCount;
                view = rows.GetRange(scroll * per, Math.Min(per, rows.Count - scroll * per));
                view.Add(new Row("Next page", (scroll + 1) + " / " + pageCount, Color.white, () => scroll++));
            }
            c.View.SetRefresh(page == "Detections" || page == "Players" || page == "Mod list" || page == "Player", Time.unscaledTime - refreshed < 1.5f ? "DONE" : "REFRESH");
            c.View.Set(page == "Player" || page == "Report" ? "Players" : page == "Themes" || page == "Shaders" ? "Customize" : page == "Detectors" || page == "Group" ? "Settings" : page == "History" || page == "Details" ? "Lobby log" : page, heading, text, slots, view, grid);
            Side();
        }

        static readonly string[] MicModes = { "OPEN MIC", "PUSH TO TALK", "PUSH TO MUTE" };
        static string Mic { get { var pc = GorillaNetworking.GorillaComputer.instance; return pc == null || string.IsNullOrEmpty(pc.pttType) ? "Unknown" : pc.pttType; } }
        static void NextMic()
        {
            var pc = GorillaNetworking.GorillaComputer.instance;
            if (pc == null) return;
            pc.pttType = MicModes[(Array.IndexOf(MicModes, pc.pttType) + 1) % MicModes.Length];
            PlayerPrefs.SetString("pttType", pc.pttType); PlayerPrefs.Save();
        }

        static string Shade(Tracked t)
        {
            if (t.Rig == null) return "";
            Color c = t.Rig.playerColor;
            return "COLOR " + Mathf.RoundToInt(c.r * 9) + " " + Mathf.RoundToInt(c.g * 9) + " " + Mathf.RoundToInt(c.b * 9);
        }

        public bool OnPlayer { get { return page == "Player" || page == "Report"; } }
        public Tracked Selected { get { return selected; } }

        static string Paint(Color color, string s) { return "<color=" + Ui.Hex(color) + ">" + s + "</color>"; }

        void Side()
        {
            var sb = new System.Text.StringBuilder();
            if (OnPlayer && selected != null)
            {
                var d = selected.Data;
                sb.Append("<b>MODS FOUND</b>\n");
                if (d.Detections.Count == 0) sb.Append(Paint(Ui.Green, "None found")).Append("\n<size=75%>Some mods hide themselves.</size>\n");
                var sorted = new List<Detection>(d.Detections);
                sorted.Sort((a, b) => b.Severity.CompareTo(a.Severity));
                for (int i = 0; i < sorted.Count && i < 9; i++)
                    sb.Append(Paint(Ui.SeverityColor((int)sorted[i].Severity), Clean.Text(sorted[i].Name, 40))).Append("\n");
                if (sorted.Count > 9) sb.Append("+").Append(sorted.Count - 9).Append(" more in the evidence file\n");
                sb.Append("\n<b>ACCOUNT MADE</b>\n");
                bool isNew = d.Created != null && (DateTime.UtcNow - d.Created.Value).TotalDays < 7;
                sb.Append(d.Created == null ? (!Plugin.AccountDates.Value ? "Turned off" : d.OldestItem > 0 ? Oddities.AtLeast(d.OldestItem) : selected.DateNote ?? "Checking...") : Paint(isNew ? Ui.Yellow : Color.white, Oddities.Age(d.Created.Value, DateTime.UtcNow))).Append('\n');
                string guess = Headset.Predictions(d.HeadsetFlags, selected.Target, d.Platform);
                sb.Append("\n<b>HEADSET</b>\n").Append(Headset.Rate(d.Hertz, selected.Target, d.Platform)).Append("  ").Append(d.Ping > 0 ? d.Ping + " ms" : "").Append("\nPredictions ").Append(Paint(guess == "Changed" ? Ui.Yellow : guess == "Normal" ? Ui.Green : Color.white, guess)).Append('\n');
                float cap = c.Lobby.SpeedCap, limit = ArmTracker.Limit;
                sb.Append("\n<b>SPEED</b> (cap ").Append(cap.ToString("0.0")).Append(")\nNow ").Append(selected.Motion.Speed.ToString("0.0")).Append("  Top ").Append(Paint(d.TopSpeed > cap * 1.15f + 0.4f ? Ui.Yellow : Color.white, d.TopSpeed.ToString("0.0")))
                  .Append("\n\n<b>ARMS</b> (limit ").Append(limit.ToString("0.00")).Append(" m)\n").Append(Paint(selected.Arms.Lost ? Ui.Yellow : Ui.Green, selected.Arms.Tracking)).Append("\nLongest ").Append(Paint(limit > 0 && d.TopReach > limit ? Ui.Yellow : Color.white, d.TopReach.ToString("0.00") + " m")).Append(' ');
                float times; int scale = selected.Arms.Guess(out times);
                sb.Append("\n\n<b>WORLD SCALE</b>\n").Append(scale == 0 ? "Checking..." : scale == 1 ? Paint(Ui.Green, "Looks normal") : Paint(Ui.Yellow, (scale == 3 ? "Likely, at least " + times.ToString("0.0") + "x" : "Maybe, or long arms")));
                if (selected.Badge != null) sb.Append("\n\n").Append(Paint(Ui.Yellow, selected.Badge));
                c.View.SetSide(Plugin.SidePanel.Value, Clean.Text(d.Name, 14), sb.ToString());
                return;
            }
            c.View.SetSide(false, "", "");
        }

        void CameraPage(List<Row> rows, out string text, out int slots, out string heading)
        {
            var m = c.Cam;
            heading = "fozzys camera mod"; slots = 1;
            text = Clean.Text(m.Message, 34) + "\nSaves to Videos/Fozzys Camera";
            rows.AddRange(m.Rows());
        }

        void ModList(List<Row> rows)
        {
            var by = new SortedDictionary<string, List<Tracked>>();
            var sev = new Dictionary<string, int>();
            foreach (var t in c.Lobby.Present)
                foreach (var d in t.Data.Detections)
                {
                    List<Tracked> l;
                    if (!by.TryGetValue(d.Name, out l)) by[d.Name] = l = new List<Tracked>();
                    l.Add(t); sev[d.Name] = (int)d.Severity;
                }
            foreach (var kv in by)
            {
                var names = new List<string>();
                foreach (var t in kv.Value) names.Add(Clean.Text(t.Data.Name, 12));
                var first = kv.Value[0];
                rows.Add(new Row(Clean.Text(kv.Key, 40), Clean.Text(string.Join(", ", names.ToArray()), 40), Ui.SeverityColor(sev[kv.Key]), () => OpenPlayer(first)) { Look = Look.Tile });
            }
        }

        void PlayerPage(List<Row> rows, out string text, out int slots, out string heading)
        {
            heading = "Player"; slots = 2;
            if (selected == null) { text = "Pick a player first."; return; }
            var d = selected.Data;
            heading = Clean.Text(d.Name, 14);
            var sb = new System.Text.StringBuilder();
            sb.Append(d.Platform.ToUpperInvariant()).Append(" | ").Append(d.Fps).Append(" FPS | ").Append(Shade(selected)).Append(selected.Present ? "" : "   (left)").Append('\n');
            sb.Append("ID ").Append(Clean.Text(d.UserId, 20)).Append('\n');
            sb.Append(d.Detections.Count == 0 ? Paint(Ui.Green, "Nothing detected") : Paint(Ui.SeverityColor(selected.Worst), Clean.Text(selected.WorstDetection.Name, 40) + (d.Detections.Count > 1 ? " +" + (d.Detections.Count - 1) : "")));
            text = sb.ToString();
            var who = selected;
            c.Lobby.Wanted = who;
            rows.Add(new Row("Mute", who.Muted ? "Muted" : "Not muted", who.Muted ? Ui.Red : Ui.Green, () => c.Lobby.ToggleMute(who)) { Look = who.Muted ? Look.On : Look.Button });
            rows.Add(Do("Save evidence", c.Lobby.LastSaved.Length == 0 ? "Report + screenshot" : "Last: " + Clean.Text(c.Lobby.LastSaved, 18), () => c.Lobby.Save(new[] { who }, who.Data.Name)));
            var mode = c.Spectator.Watching(who) ? c.Spectator.Mode : Spectator.View.Off;
            rows.Insert(0, new Row("Spectate", mode == Spectator.View.Off ? "Off" : mode == Spectator.View.Behind ? "Behind them" : "Their eyes",
                mode == Spectator.View.Off ? Ui.Red : Ui.Green, () => c.Spectator.Cycle(who)) { Look = mode == Spectator.View.Off ? Look.Button : Look.On });
            bool can = c.Lobby.TeleportAllowed;
            rows.Insert(3, new Row("Teleport to player", can ? "Go" : "Private / modded only", can ? Ui.Green : Ui.Red, () => c.Lobby.TeleportTo(who)));
            rows.Insert(2, new Row("Report player", who.Reported ? "Reported" : who.Present ? "Choose a reason" : "Player left", who.Reported ? Ui.Green : Ui.Yellow,
                () => { if (!who.Reported && who.Present) Go("Report"); }) { Look = who.Reported || !who.Present ? Look.Button : Look.Danger });
        }

        void ReportPage(List<Row> rows, out string text, out int slots)
        {
            slots = 2;
            if (selected == null || selected.Reported) { Go("Player"); text = "Report sent."; return; }
            var who = selected;
            text = "Report " + Clean.Text(who.Data.Name, 14) + "?\nThis sends a real report to the\ngame and saves your evidence.\nOnly report what you have seen.";
            rows.Add(new Row("Cheating", "Send report", Ui.Red, () => Send(who, GorillaPlayerLineButton.ButtonType.Cheating)) { Look = Look.Danger });
            rows.Add(new Row("Toxicity", "Send report", Ui.Red, () => Send(who, GorillaPlayerLineButton.ButtonType.Toxicity)) { Look = Look.Danger });
            rows.Add(new Row("Hate speech", "Send report", Ui.Red, () => Send(who, GorillaPlayerLineButton.ButtonType.HateSpeech)) { Look = Look.Danger });
            rows.Add(Do("Cancel", "Go back", () => Go("Player")));
        }

        void Send(Tracked who, GorillaPlayerLineButton.ButtonType why) { c.Lobby.ReportToGame(who, why); Go("Player"); }

        void LogPage(List<Row> rows, out string text, out int slots)
        {
            const int Per = 13;
            slots = 5;
            var log = c.Lobby.Log;
            int pages = Math.Max(1, (log.Count + Per - 1) / Per);
            scroll %= pages;
            var part = log.GetRange(scroll * Per, Math.Min(Per, log.Count - scroll * Per));
            text = part.Count == 0 ? "Nothing yet." : string.Join("\n", part.ToArray());
            rows.Add(new Row("Older", (scroll + 1) + " / " + pages, Color.white, () => scroll++));
            rows.Add(Do("Detection history", c.Lobby.History.Count + " saved", () => { onlyId = null; Go("History"); }));
        }

        void DetectorPage(List<Row> rows, out string text, out int slots)
        {
            slots = 1;
            text = (Watch.All.Length - Watch.OffCount) + " of " + Watch.All.Length + " on";
            bool all = Watch.OffCount == 0;
            rows.Add(new Row("All detectors", all ? "On" : "Turn all on", all ? Ui.Green : Ui.Yellow, () => c.Lobby.SetDetectors(Watch.FlipAll())) { Look = all ? Look.On : Look.Button });
            var hits = new Dictionary<string, int>();
            foreach (var t in c.Lobby.Present)
                foreach (var d in t.Data.Detections) { int n; string by = Watch.DetectorOf(d); hits.TryGetValue(by, out n); hits[by] = n + 1; }
            foreach (string name in Watch.Groups)
            {
                string one = name; int total = 0, on = 0, found = 0, n;
                foreach (string d in Watch.All) if (Watch.GroupOf(d) == one) { total++; if (Watch.On(d)) on++; if (hits.TryGetValue(d, out n)) found += n; }
                rows.Add(new Row(one, on + " of " + total + " on" + (found > 0 ? ", " + found + " found" : ""), on == 0 ? Ui.Red : found > 0 ? Ui.Yellow : Ui.Green, () => { group = one; Go("Group"); }) { Look = Look.Tile });
            }
        }

        void GroupPage(List<Row> rows, out string text, out int slots, out string heading)
        {
            slots = 1; heading = "Detectors"; int on = 0, total = 0;
            var hits = new HashSet<string>();
            foreach (var t in c.Lobby.Present) foreach (var d in t.Data.Detections) hits.Add(Watch.DetectorOf(d));
            foreach (string name in Watch.All)
            {
                if (Watch.GroupOf(name) != group) continue;
                string one = name; bool live = Watch.On(one); total++; if (live) on++;
                rows.Add(new Row(one, live ? hits.Contains(one) ? "On, found" : "On" : "Off", live ? Ui.Green : Ui.Red, () => c.Lobby.SetDetectors(Watch.Flip(one))) { Look = live ? Look.On : Look.Button });
            }
            bool all = on == total;
            rows.Insert(0, new Row("This group", all ? "Turn all off" : "Turn all on", all ? Ui.Green : Ui.Yellow, () => c.Lobby.SetDetectors(Watch.FlipGroup(group, !all))));
            rows.Add(Do("Back", "Go back", () => Go("Detectors")));
            text = group + "\n" + on + " of " + total + " on";
        }

        void HistoryPage(List<Row> rows, out string text, out int slots, out string heading)
        {
            slots = 1; heading = "History";
            foreach (var r in c.Lobby.History)
            {
                if (onlyId != null && r.UserId != onlyId) continue;
                var one = r;
                rows.Add(new Row(Clean.Text(r.Who, 12) + ": " + Clean.Text(r.Found.Name, 24), r.Time.ToString("HH:mm:ss") + "  " + Watch.StageOf(r.Found), Ui.SeverityColor((int)r.Found.Severity), () => { opened = one; Go("Details"); }) { Look = Look.Tile });
            }
            var who = onlyId == null || selected == null || selected.Data.UserId != onlyId ? null : selected;
            text = who != null ? Clean.Text(who.Data.Name, 14) + "\n" + Watch.Verdict(who.Data.Detections) : rows.Count == 0 ? "Nothing found yet." : rows.Count + " found since you started";
            if (rows.Count > 0 && who == null) rows.Add(new Row("Clear history", "Empties this list", Ui.Red, () => { c.Lobby.History.Clear(); scroll = 0; }) { Look = Look.Danger });
            rows.Add(Do("Back", "Go back", () => Go(who != null ? "Evidence" : "Lobby log")));
        }

        void DetailPage(List<Row> rows, out string text, out int slots, out string heading)
        {
            slots = 5; heading = "Details";
            if (opened == null) { text = "Pick one from the history."; rows.Add(Do("Back", "Go back", () => Go("History"))); return; }
            var d = opened.Found;
            text = Clean.Text(opened.Who, 14) + "  " + opened.Time.ToString("HH:mm:ss") + "\n" + Paint(Ui.SeverityColor((int)d.Severity), Clean.Text(d.Name, 34)) + "\n" + Watch.StageOf(d) + "\nHow sure: " + Watch.SureOf(d)
                + "\n\n<size=85%>" + Wrap(Clean.Text(d.Reason, 290), 36) + "</size>";
            var t = c.Lobby.Present.Find(x => x.Data.UserId == opened.UserId);
            rows.Add(t == null ? new Row("Open player", "Not in this room", Ui.Red, () => { }) : Do("Open player", Clean.Text(t.Data.Name, 14), () => OpenPlayer(t)));
            rows.Add(Do("Back", "Go back", () => Go("History")));
        }

        static string Wrap(string s, int width)
        {
            var sb = new System.Text.StringBuilder(); int line = 0;
            foreach (string word in s.Split((char)32))
            {
                if (line > 0 && line + word.Length + 1 > width) { sb.Append((char)10); line = 0; }
                else if (line > 0) { sb.Append((char)32); line++; }
                sb.Append(word); line += word.Length;
            }
            return sb.ToString();
        }

        void Customize(List<Row> rows)
        {
            var w = c.World;
            rows.Add(new Row("Menu theme", Plugin.Theme.Value, Color.Lerp(Ui.ThemeColor(Plugin.Theme.Value), Color.white, 0.45f), () => Go("Themes")));
            rows.Add(Do("World shader", Plugin.Shader.Value, () => Go("Shaders")));
            rows.Add(new Row("Daytime", w.TimeIndex == 4 ? "Enabled" : "Disabled", w.TimeIndex == 4 ? Ui.Green : Ui.Red, () => w.SetTime(w.TimeIndex == 4 ? -1 : 4)));
            rows.Add(new Row("Nighttime", w.TimeIndex == 0 ? "Enabled" : "Disabled", w.TimeIndex == 0 ? Ui.Green : Ui.Red, () => w.SetTime(w.TimeIndex == 0 ? -1 : 0)));
            rows.Add(Toggle("Signs in theme color", Plugin.PurpleSigns));
            rows.Add(Toggle("My update board", Plugin.UpdateBoard));
            rows.Add(Do("Time of day", w.TimeName, w.CycleTime));
            rows.Add(new Row("Rain", w.Rain == null ? "Game default" : w.Rain.Value ? "Enabled" : "Disabled", w.Rain == false ? Ui.Red : Ui.Green, w.CycleRain));
            rows.Add(Do("Tree leaves", w.LeafStatus, w.CycleLeaves));
            rows.Add(new Row("Falling effect", World.Falling[w.FallingMode], w.FallingMode == 0 ? Ui.Red : Ui.Green, w.CycleFalling));
        }
    }
}