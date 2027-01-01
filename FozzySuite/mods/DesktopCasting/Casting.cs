using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.desktopcasting", "Fozzy Desktop Casting", Suite.Version)]
    public sealed class DesktopCastingPlugin : BaseUnityPlugin { void Awake() { new CastMod().Attach(this, Logger); } }

    internal sealed class CastMod : SuiteMod
    {
        protected override string Id { get { return "cast"; } }
        protected override string Title { get { return "Casting"; } }
        protected override string Icon { get { return "monitor"; } }
        protected override int Order { get { return 3; } }
        protected override string[] Tabs { get { return new[] { "Cast", "monitor", "Players", "person", "Overlays", "layers", "Match", "trophy", "Stream", "chat", "Saved", "save" }; } }
        Eye eye; Shots shots; AutoDirector director; Hud hud; Referee judge; readonly Obs obs = new Obs(); VRRig target; bool walk; float pitch, nextObs;
        readonly Opt<float> glide = new Opt<float>("cast.players.smooth", 0); readonly Dictionary<VRRig, Vector2> normal = new Dictionary<VRRig, Vector2>(); readonly Snapshots saved = new Snapshots("casting", "cast.", "camera.");
        static readonly Shot[] modes = { Shot.Free, Shot.Drone, Shot.Spectate, Shot.First, Shot.Third, Shot.Follow, Shot.Track, Shot.Orbit, Shot.Director };

        protected override void Ready()
        {
            eye = new Eye("Cast"); shots = new Shots("cast.", eye); director = new AutoDirector("cast."); shots.Who = Film; Tags.Listen("com.fozzy.desktopcasting"); judge = new Referee(); hud = Run.gameObject.AddComponent<Hud>(); hud.Shots = shots; hud.Ref = judge; hud.Fill(); hud.Eye = eye;
            director.Extra = r => { float s = 0; foreach (var t in Tags.Feed) if (Time.unscaledTime - t.At < 6 && (t.ByRig == r || t.OnRig == r)) s += 4; return s; }; shots.Place(Camera.main.transform.position, Camera.main.transform.rotation);
            foreach (var m in modes) Personal.Add("cast.shot." + m, Shots.Names[(int)m], "None"); Personal.Add("cast.key.live", "Casting on or off", "F3");
            var bar = Bus.Get<Dictionary<string, object[]>>("deck.bar"); if (bar == null) Bus.Set("deck.bar", bar = new Dictionary<string, object[]>()); bar["record"] = new object[] { (Func<string>)(() => eye.Recording ? "STOP " + eye.Clock : "RECORD"), (Func<bool>)(() => eye.Recording), (Action)Record }; bar["cast"] = new object[] { (Func<string>)(() => "CAST"), (Func<bool>)(() => eye.OnScreen), (Action)(() => Live(!eye.OnScreen)) };
        }
        Subject Film() { var r = shots.Mode == Shot.Director ? director.Star : target; if (!People.Here(r)) r = null; bool me = r == null || r == People.Me; return new Subject { Head = me ? Camera.main.transform : r.headMesh.transform, Size = me ? People.Me.scaleFactor : r.scaleFactor, Self = me, Name = me ? People.Name(People.Me) : People.Name(r) }; }
        void Live(bool on) { if (on && !eye.OnScreen) { if (eye.Cam.transform.position == Vector3.zero) { eye.Cam.transform.SetPositionAndRotation(Camera.main.transform.position, Camera.main.transform.rotation); shots.Use(Shot.Free); } } else if (!on && eye.Recording) eye.Stop(0); if (!on) Walk(false); eye.OnScreen = on; }
        void Use(Shot s) { Live(true); if (s == Shot.Director) director.Reset(); shots.Use(s); }
        void Record() { Live(true); eye.ToggleRecording(); }
        void Next(int by) { target = People.Step(target ?? People.Me, by); if (shots.Mode == Shot.Director || shots.Mode == Shot.Free || shots.Mode == Shot.Drone || shots.Mode == Shot.Fixed) Use(Shot.Spectate); shots.Snap(); }

        // Saved camera spots
        static string F(float f) { return f.ToString("0.###", CultureInfo.InvariantCulture); }
        void SaveSpot(int i) { var t = eye.Cam.transform; Suite.Put("cast.spot." + i, F(t.position.x) + " " + F(t.position.y) + " " + F(t.position.z) + " " + F(t.eulerAngles.x) + " " + F(t.eulerAngles.y) + " " + F(t.eulerAngles.z) + " " + F(eye.Cam.fieldOfView)); Suite.Say("Saved camera spot " + i, Ui.Green); }
        void GoSpot(int i)
        {
            var s = Suite.Get("cast.spot." + i).Split(' '); if (s.Length < 7) { Suite.Say("Camera spot " + i + " is empty", Ui.Yellow); return; } var f = new float[7]; for (int k = 0; k < 7; k++) if (!float.TryParse(s[k], NumberStyles.Float, CultureInfo.InvariantCulture, out f[k])) return;
            shots.FixedPos = new Vector3(f[0], f[1], f[2]); shots.FixedRot = Quaternion.Euler(f[3], f[4], f[5]); shots.FixedFov = f[6]; Live(true); shots.Use(Shot.Fixed);
        }

        void Smooth()
        {
            if (glide.V <= 0) { if (normal.Count > 0) { foreach (var kv in normal) if (kv.Key != null) { kv.Key.lerpValueBody = kv.Value.x; kv.Key.lerpValueFingers = kv.Value.y; } normal.Clear(); } return; }
            foreach (var r in People.All) { if (r == People.Me) continue; if (!normal.ContainsKey(r)) normal[r] = new Vector2(r.lerpValueBody, r.lerpValueFingers); float k = 1f - glide.V * 0.08f; r.lerpValueBody = normal[r].x * k; r.lerpValueFingers = normal[r].y * k; }
        }

        // Desktop Control: walk with the keyboard. Off in public rooms, where it would be unfair.
        void Walk(bool on) { if (on && !People.FreeMove) { Suite.Say("Desktop Control works outside of rooms and\nin private or modded rooms", Ui.Yellow); return; } if (walk == on) return; walk = on; pitch = 0; if (on) { if (Desk.Open == "columns") Desk.Open = ""; eye.OnScreen = false; Suite.Say("WASD walks, right mouse looks, Space jumps,\nleft click presses buttons"); } }
        void WalkTick()
        {
            if (!walk) return; if (!People.FreeMove) { Walk(false); Suite.Say("Desktop Control is off in public rooms", Ui.Yellow); return; } if (Suite.Typing || Desk.Open.Length > 0) return;
            var gp = GorillaLocomotion.GTPlayer.Instance; var k = Keyboard.current; var m = Mouse.current; if (k == null || m == null) return; var head = Camera.main.transform;
            if (m.rightButton.isPressed) { var d = m.delta.ReadValue() * 0.12f * shots.LookSpeed.V; gp.Turn(d.x); if (!UnityEngine.XR.XRSettings.isDeviceActive) { pitch = Mathf.Clamp(pitch - d.y, -85, 85); head.localRotation = Quaternion.Euler(pitch, head.localEulerAngles.y, 0); } }
            var go = new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), 0, (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); var body = gp.GetComponent<Rigidbody>(); if (body == null) return; var v = body.linearVelocity; var ahead = Quaternion.Euler(0, head.eulerAngles.y, 0) * Vector3.ClampMagnitude(go, 1) * (k.leftShiftKey.isPressed ? 6.5f : 3.5f) * People.Me.scaleFactor;
            RaycastHit ground; bool stand = Physics.Raycast(head.position, Vector3.down, out ground, 1.3f * People.Me.scaleFactor, gp.locomotionEnabledLayers, QueryTriggerInteraction.Ignore); if (go != Vector3.zero || stand) v = new Vector3(ahead.x, v.y, ahead.z); if (stand && k.spaceKey.wasPressedThisFrame) v.y = 5.5f; body.linearVelocity = v;
            if (m.leftButton.wasPressedThisFrame) { var ray = Camera.main.ScreenPointToRay(m.position.ReadValue()); foreach (var h in Physics.RaycastAll(ray, 4f, ~0, QueryTriggerInteraction.Collide)) { var b = h.collider.GetComponentInParent<GorillaPressableButton>(); if (b != null) { b.ButtonActivation(); b.ButtonActivationWithHand(false); GorillaTagger.Instance.offlineVRRig.PlayHandTapLocal(67, false, 0.05f); break; } } }
        }

        protected override void Tick()
        {
            Chat.Tick(Id); judge.Tick(Time.unscaledDeltaTime); Smooth(); if (target != null && !People.Here(target)) target = null;
            if (Obs.Auto.V && !obs.Ready && obs.State != "Connecting" && Time.unscaledTime > nextObs) { nextObs = Time.unscaledTime + 20; obs.Connect(); }
            if (Personal.Pressed("cast.key.live")) Live(!eye.OnScreen); if (Personal.Pressed("cast.key.record")) Record(); if (Personal.Pressed("cast.key.photo")) { Live(true); eye.Photo(); } if (Personal.Pressed("cast.key.next")) Next(1); if (Personal.Pressed("cast.key.prev")) Next(-1); if (Personal.Pressed("cast.key.hud")) hud.Hidden = !hud.Hidden; foreach (var m in modes) if (Personal.Pressed("cast.shot." + m)) Use(m);
            var b = Keyboard.current; if (b != null && eye.OnScreen && !Suite.Typing) for (int i = 1; i <= 9; i++) if (b[Key.Digit1 + (i - 1)].wasPressedThisFrame) { if (b.ctrlKey.isPressed) SaveSpot(i); else GoSpot(i); }
            WalkTick(); if (Desk.Open.Length == 0) hud.Edit = false; if (!eye.OnScreen && !eye.Recording) { eye.Tick(0); return; }
            if (eye.OnScreen && !Desk.Busy && Mouse.current != null) { float s = Mouse.current.scroll.ReadValue().y; if (s != 0 && !hud.Edit) shots.Fov.V = Mathf.Clamp(shots.Fov.V - Mathf.Sign(s) * 3, 10, 140); }
            if (shots.Mode == Shot.Director) director.Tick(shots); shots.Active = eye.OnScreen && !Suite.Typing && !hud.Edit && !walk; shots.Tick(); eye.Tick(30);
        }
        protected override void Quit() { if (eye != null && eye.Recording) eye.Stop(4000); obs.Close(); }

        protected override void Draw(string page, Page p)
        {
            if (hud == null) { p.Note("Getting ready", 1); return; } if (saved.DetailPage(p, page, "Setup", "Saved")) return; if (page.StartsWith("Overlay:")) { Widget(p, page.Substring(8)); return; }
            switch (page)
            {
                case "Cast":
                    p.Toggle("Casting view on PC", eye.OnScreen, () => Live(!eye.OnScreen)); foreach (var m in modes) { var s = m; p.Lit(Shots.Names[(int)s], "", eye.OnScreen && shots.Mode == s, () => Use(s)); }
                    p.Lit(eye.Recording ? "Stop recording" : "Record video", eye.Recording ? eye.Clock : "", eye.Recording, Record); p.Button("Take photo", "", () => { Live(true); eye.Photo(); }); p.Go("Camera spots", "1 to 9", "Spots"); p.Go("Camera settings", "", "Camera settings"); p.Go("Drone settings", "", "Drone"); p.Go("Shortcuts", "", "Shortcuts"); p.Toggle("Desktop Control", walk, () => Walk(!walk)); break;
                case "Spots": p.Note("On the keyboard: 1 to 9 goes there,\nCtrl and the number saves it", 1); for (int i = 1; i <= 9; i++) { int n = i; bool has = Suite.Get("cast.spot." + i).Length > 0; p.Lit("Go to spot " + i, has ? "Saved" : "Empty", false, () => GoSpot(n)); p.Button("Save spot " + i, "Here", () => SaveSpot(n)); } p.Go("Back", "", "Cast"); break;
                case "Camera settings": p.Slider("FOV", shots.Fov, 10, 140, 1, "0"); p.Slider("Smoothing", shots.Smooth, 0, 10, 1, "0"); p.Slider("Fly speed", shots.Fly, 0.5f, 20, 0.5f); p.Slider("Mouse sensitivity", shots.LookSpeed, 0.1f, 3, 0.1f); p.Slider("Stick sensitivity", shots.StickSpeed, 0.1f, 3, 0.1f); p.Slider("Distance", shots.Distance, 0.8f, 6, 0.1f); p.Slider("Sideways", shots.Side, -4, 4, 0.1f); p.Slider("Height", shots.High, -2, 4, 0.1f); p.Slider("Behind", shots.Back, -4, 8, 0.1f); p.Slider("Orbit speed", shots.OrbitSpeed, -90, 90, 5, "0"); p.Slider("Director cut time", director.Cut, 2, 20, 1, "0"); p.Toggle("Headset sticks move it", shots.Sticks); p.Button("Quality", Eye.Quality.V + "p", eye.NextQuality); p.Button("Frame rate", Eye.Fps.V + " fps", eye.NextFps); p.Go("Back", "", "Cast"); break;
                case "Drone": p.Note("W S power, A D turn, arrow keys lean.\nA gamepad works too", 1); p.Toggle("Levels itself", shots.DroneLevel); p.Slider("Power", shots.DroneSpeed, 0.3f, 3, 0.1f); p.Slider("Turn speed", shots.DroneTurn, 0.3f, 3, 0.1f); p.Slider("Camera tilt", shots.DroneTilt, 0, 60, 5, "0"); p.Button("Bring drone to me", "", () => { Use(Shot.Drone); shots.Place(Camera.main.transform.position + Camera.main.transform.forward, Camera.main.transform.rotation); }); p.Go("Back", "", "Cast"); break;
                case "Shortcuts": foreach (var m in modes) Personal.Row(p, "cast.shot." + m); foreach (var k in new[] { "cast.key.live", "cast.key.record", "cast.key.photo", "cast.key.next", "cast.key.prev", "cast.key.hud" }) Personal.Row(p, k); p.Go("Back", "", "Cast"); break;
                case "Players": p.Slider("Smooth other players", glide, 0, 10, 1, "0"); foreach (var r in People.All) { var x = r; p.Tile(People.Name(r), (People.It(r) ? "Tagged, " : "") + People.Fps(r) + " fps", People.Tint(r), () => { target = x; if (shots.Mode == Shot.Director || shots.Mode == Shot.Free || shots.Mode == Shot.Drone || shots.Mode == Shot.Fixed || !eye.OnScreen) Use(Shot.Spectate); shots.Snap(); }, null, r == target); } break;
                case "Overlays":
                    p.Toggle("Hide all overlays", hud.Hidden, () => hud.Hidden = !hud.Hidden); p.Toggle("Move them with the mouse", hud.Edit, () => { if (Desk.Open.Length == 0) Desk.Open = "columns"; Live(true); hud.Edit = !hud.Edit; }); p.Toggle("Name tags", hud.Names); foreach (var w in hud.All) p.Go(w.Title, w.On.V ? "On" : "Off", "Overlay:" + w.Key); p.Toggle("Overlays in my videos", hud.InVideo);
                    p.Ask("Title text", hud.Text.V, "Banner text", hud.Text.V, s => hud.Text.V = Suite.Safe(s, 40)); p.Ask("Second line", hud.Under.V, "Smaller text under it", hud.Under.V, s => hud.Under.V = Suite.Safe(s, 60)); p.Button("Overlay picture", hud.Image.V.Length == 0 ? "None" : Suite.Safe(hud.Image.V, 18), NextImage); p.Button("Open overlay folder", "PNG files", () => Suite.OpenFolder(Suite.Dir("overlays"))); break;
                case "Match":
                    p.Note(judge.Running ? "Round " + judge.Round + ", " + Referee.Time(judge.Minutes.V * 60 - judge.Clock) + " left, " + judge.Safe + " safe" : judge.Log.Count > 0 ? judge.Log[judge.Log.Count - 1] : "Auto-Ref watches tags and keeps the score.\nIt never changes the game", 1);
                    if (!judge.Running) p.Button("Start match", "", judge.Start); else { p.Danger("End match", "", () => judge.Stop("Match ended")); p.Toggle("Pause", judge.Paused, () => judge.Paused = !judge.Paused); p.Button("Next round", "", judge.NextRound); } p.Slider("Minutes", judge.Minutes, 1, 30, 1, "0"); p.Slider("Rounds", judge.Rounds, 1, 15); p.Toggle("Rounds change by themselves", judge.AutoRound); p.Go("Results", "", "Results"); p.Button("Save results to a file", "", () => Suite.Say("Saved " + Path.GetFileName(judge.Save()), Ui.Green)); break;
                case "Results": { int n = 1; foreach (var c in judge.Ranked()) p.Tile(n++ + ". " + c.Name, c.Wins + " wins, " + c.Tags + " tags, " + Referee.Time(c.Best), c.Color, null); p.Go("Back", "", "Match"); break; }
                case "Stream": p.Go("OBS", obs.State, "OBS"); p.Go("Chat setup", "", "Chat setup"); p.Go("Read chat", "", "Chat"); p.Toggle("Chat on the cast", hud.All.Find(w => w.Key == "chat").On); break;
                case "OBS": obs.Draw(p); break; case "Chat setup": Chat.SetupPage(p); break; case "Chat": Chat.ReadPage(p); p.Go("Setup", "", "Chat setup"); break; case "Saved": saved.ListPage(p, "setup", "Setup"); break;
            }
        }
        void Widget(Page p, string key) { var w = hud.All.Find(x => x.Key == key); if (w == null) return; p.Heading = w.Title; p.Toggle("Show it", w.On); p.Slider("Size", w.Size, 0.4f, 2.5f, 0.05f, "0.00"); p.Slider("Left to right", w.X, 0, 1, 0.01f, "0.00"); p.Slider("Top to bottom", w.Y, 0, 1, 0.01f, "0.00"); p.Slider("See-through", w.Alpha, 0.1f, 1, 0.05f, "0.00"); if (key == "map") p.Slider("Map range", hud.MapSize, 5, 80, 1, "0"); p.Button("Reset", "", w.Reset); p.Go("Back", "", "Overlays"); }
        void NextImage() { var l = new List<string> { "" }; foreach (var f in Directory.GetFiles(Suite.Dir("overlays"))) { string x = Path.GetExtension(f).ToLowerInvariant(); if (x == ".png" || x == ".jpg") l.Add(Path.GetFileName(f)); } if (l.Count == 1) Suite.Say("Put a PNG in the overlay folder first", Ui.Yellow); hud.Image.V = l[(l.IndexOf(hud.Image.V) + 1) % l.Count]; }
#if SELFTEST
        internal override void Test(string what)
        {
            if (what.StartsWith("fake ")) People.Fake = int.Parse(what.Substring(5)); else if (what == "live") Live(true); else if (what == "off") Live(false); else if (what == "record") Record(); else if (what == "obs") { obs.Connect(); } else if (what == "obsrec") obs.Ask("StartRecord"); else if (what == "match") judge.Start(); else if (what == "edit") hud.Edit = true; else if (what == "tag") Tags.Add(People.Me, People.Me, "MOSSY", "PEBBLE"); else if (what == "allon") foreach (var w in hud.All) w.On.V = true; else if (what.StartsWith("spot")) { SaveSpot(3); GoSpot(3); } else if (what == "state") Suite.Log.LogInfo("TEST obs " + obs.State + " rec " + obs.Recording + " scenes " + string.Join(",", obs.Scenes)); else Use((Shot)Enum.Parse(typeof(Shot), what));
        }
#endif
    }
}
