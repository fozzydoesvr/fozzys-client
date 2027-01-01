using System;
using System.Collections.Generic;
using BepInEx;
using TMPro;
using UnityEngine;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.cameratablet", "Fozzy Camera Tablet", Suite.Version)]
    public sealed class CameraTabletPlugin : BaseUnityPlugin
    {
        void Awake() { var t = new TabletMod(); t.Attach(this, Logger); }
    }

    internal sealed class TabletMod : SuiteMod
    {
        protected override string Id { get { return "tablet"; } }
        protected override string Title { get { return "Camera"; } }
        protected override string Icon { get { return "camera"; } }
        protected override int Order { get { return 1; } }
        protected override string[] Tabs { get { return new[] { "Camera", "camera", "Modes", "third", "Adjust", "gear", "Lens", "glasses", "Video", "film", "Saved", "save" }; } }

        const float BodyW = 0.32f, BodyH = 0.205f, Grip = BodyW / 2 + 0.047f;
        Eye eye; Shots shots; AutoDirector director; VRRig target; GameObject model, stick; Transform lens, pole, head, stickTip; MeshRenderer screen, lamp; TextMeshPro status; readonly Click click = new Click();
        sealed class Key { public Block Back; public Vector3 Home; public Vector2 Size; public TextMeshPro Label; public Func<string> Text; public Action Press; public Func<bool> On; public float Push; }
        readonly List<Key> keys = new List<Key>(); readonly bool[] armed = { true, true }, was = new bool[2]; float nextPress, nextLabels; int holding, stickHand; bool trigger; Vector3 holdPos; Quaternion holdRot;
        readonly Opt<float> length = new Opt<float>("tablet.stick.length", 0.9f), timer = new Opt<float>("tablet.timer", 3f), size = new Opt<float>("tablet.size", 1f); readonly Opt<bool> green = new Opt<bool>("tablet.grid", false);
        readonly Snapshots saved = new Snapshots("camera", "tablet.", "camera."); float timerAt; int ticked; Transform shutter;

        bool Shown { get { return model != null && model.activeSelf; } }

        protected override void Ready()
        {
            eye = new Eye("Tablet"); shots = new Shots("tablet.", eye); director = new AutoDirector("tablet."); shots.Who = Film;
            Build(); model.SetActive(false);
            var bar = Bus.Get<Dictionary<string, object[]>>("deck.bar"); if (bar == null) Bus.Set("deck.bar", bar = new Dictionary<string, object[]>());
            if (!bar.ContainsKey("record")) bar["record"] = new object[] { (Func<string>)(() => eye.Recording ? "STOP " + eye.Clock : "RECORD"), (Func<bool>)(() => eye.Recording), (Action)(() => { Show(true); eye.ToggleRecording(); }) };
        }

        Subject Film()
        {
            var r = shots.Mode == Shot.Director ? director.Star : target; if (!People.Here(r)) r = null; bool me = r == null || r == People.Me;
            return new Subject { Head = me ? Camera.main.transform : r.headMesh.transform, Size = me ? People.Me.scaleFactor : r.scaleFactor, Self = me, Name = me ? "You" : People.Name(r) };
        }

        void Build()
        {
            model = new GameObject("FozzyTablet"); UnityEngine.Object.DontDestroyOnLoad(model); var t = model.transform;
            Ui.Themed(t, "Body", BodyW, BodyH, 0.020f, 0.012f, Ui.Tone.Body);
            for (int s = -1; s <= 1; s += 2) { Ui.Themed(t, "Handle", 0.044f, 0.205f, 0.040f, 0.0215f, Ui.Tone.Accent).T.localPosition = new Vector3(s * Grip, 0, -0.010f); for (int y = -1; y <= 1; y += 2) Ui.Themed(t, "Bracket", 0.040f, 0.017f, 0.014f, 0.003f, Ui.Tone.Body).T.localPosition = new Vector3(s * (BodyW / 2 + 0.013f), y * 0.056f, 0.004f); }
            new Block(t, "Face", 0.2100f, 0.1230f, 0.002f, 0.003f, new Color(0.03f, 0.03f, 0.035f)).T.localPosition = new Vector3(-0.0460f, 0.0110f, -0.002f);
            screen = Ui.Quad(t, "Screen", 1f, null, 3); screen.transform.localPosition = new Vector3(-0.0460f, 0.0110f, -0.0035f);
            status = Ui.Text(t, "Status", 0.055f, new Vector2(0.195f, 0.011f), TextAlignmentOptions.Left); status.transform.localPosition = new Vector3(-0.0460f, -0.0410f, -0.0045f);
            lamp = Ui.Quad(t, "Lamp", 0.008f, Icons.Dot, 6); lamp.transform.localPosition = new Vector3(0.0500f, 0.0650f, -0.0045f);

            string[] tabs = { "HAND", "SELFIE", "GOPRO", "1ST", "3RD", "FREE", "ORBIT" }; Shot[] to = { Shot.Held, Shot.Selfie, Shot.GoPro, Shot.First, Shot.Third, Shot.Free, Shot.Orbit };
            for (int i = 0; i < 7; i++) { var s = to[i]; string n = tabs[i]; Add(-0.1300f + i * 0.0434f, 0.0870f, 0.0410f, 0.0210f, () => n, () => Use(s), () => shots.Mode == s); }
            float x = 0.1080f; int row = 0; Action<Func<string>, Action, Func<bool>> side = (n, a, on) => Add(x, 0.0600f - row++ * 0.0250f, 0.0900f, 0.0230f, n, a, on);
            side(() => "FILM " + Film().Name, () => Next(1), null); side(() => "FLIP", Flip, () => shots.Flip.V);
            Stepper(ref row, x, "FOV", shots.Fov, 20, 140, 5, "0"); Stepper(ref row, x, "SMOOTH", shots.Smooth, 0, 10, 1, "0"); Stepper(ref row, x, "DISTANCE", shots.Distance, 0.8f, 6, 0.2f, "0.0");
            Add(-0.1230f, -0.0755f, 0.0560f, 0.0300f, () => "PHOTO", TakePhoto, null); Add(-0.0640f, -0.0755f, 0.0560f, 0.0300f, () => timerAt > 0 ? Mathf.CeilToInt(timerAt - Time.unscaledTime).ToString() : "TIMER " + timer.V.ToString("0"), Timer, () => timerAt > 0);
            Add(-0.0050f, -0.0755f, 0.0560f, 0.0300f, () => eye.OnScreen ? "ON PC" : "PC VIEW", () => eye.OnScreen = !eye.OnScreen, () => eye.OnScreen);
            Add(0.0900f, -0.0755f, 0.1260f, 0.0300f, () => eye.Recording ? "STOP " + eye.Clock : "RECORD", eye.ToggleRecording, () => eye.Recording);

            lens = new GameObject("Lens").transform; lens.SetParent(t, false); lens.localPosition = new Vector3(0, BodyH / 2 + 0.024f, 0.010f); shutter = lens;
            Ui.Themed(lens, "Shell", 0.056f, 0.036f, 0.026f, 0.0175f, Ui.Tone.Accent).T.localPosition = new Vector3(0, 0, -0.013f); new Block(lens, "Ring", 0.028f, 0.028f, 0.006f, 0.0139f, new Color(0.07f, 0.07f, 0.09f)).T.localPosition = new Vector3(0, 0, -0.018f); new Block(lens, "Glass", 0.019f, 0.019f, 0.002f, 0.0094f, new Color(0.10f, 0.24f, 0.46f)).T.localPosition = new Vector3(0, 0, -0.0195f);
            var look = new GameObject("Look").transform; look.SetParent(lens, false); look.localPosition = new Vector3(0, 0, -0.022f); shots.Hand = lookout = look;

            stick = new GameObject("FozzySelfieStick"); UnityEngine.Object.DontDestroyOnLoad(stick);
            Ui.Themed(stick.transform, "Handle", 0.030f, 0.030f, 0.13f, 0.0148f, Ui.Tone.Accent).T.localPosition = new Vector3(0, 0, -0.03f);
            var p = new Block(stick.transform, "Pole", 0.010f, 0.010f, 1f, 0.0049f, new Color(0.55f, 0.56f, 0.6f)); pole = p.T; pole.localPosition = new Vector3(0, 0, 0.09f);
            head = new GameObject("Head").transform; head.SetParent(stick.transform, false); Ui.Themed(head, "Phone", 0.080f, 0.050f, 0.010f, 0.006f, Ui.Tone.Body); new Block(head, "Lens", 0.014f, 0.014f, 0.003f, 0.0069f, new Color(0.10f, 0.24f, 0.46f)).T.localPosition = new Vector3(0, 0.012f, -0.003f);
            stickTip = new GameObject("Tip").transform; stickTip.SetParent(head, false); stickTip.localPosition = new Vector3(0, 0.012f, -0.006f); stick.SetActive(false);
        }
        Transform lookout;

        void Stepper(ref int row, float x, string name, Opt<float> o, float min, float max, float by, string format)
        {
            float y = 0.0600f - row++ * 0.0250f; Add(x, y, 0.0440f, 0.0230f, () => name + "\n" + o.V.ToString(format), null, null);
            Add(x - 0.0340f, y, 0.0210f, 0.0230f, () => "-", () => o.V = Mathf.Clamp(o.V - by, min, max), null); Add(x + 0.0340f, y, 0.0210f, 0.0230f, () => "+", () => o.V = Mathf.Clamp(o.V + by, min, max), null);
        }
        void Add(float x, float y, float w, float h, Func<string> text, Action press, Func<bool> on)
        {
            var b = new Block(model.transform, "Key", w, h, 0.005f, 0.0025f, Color.white); b.T.localPosition = new Vector3(x, y, -0.006f);
            var l = Ui.Text(b.T, "Text", 0.07f, new Vector2(w - 0.004f, h - 0.003f), TextAlignmentOptions.Center); l.transform.localPosition = new Vector3(0, 0, -0.0012f); l.lineSpacing = -14f;
            keys.Add(new Key { Back = b, Home = b.T.localPosition, Size = new Vector2(w, h), Label = l, Text = text, Press = press, On = on });
        }

        void Show(bool on)
        {
            if (on == Shown) return;
            if (!on) { eye.Off(); holding = 0; stickHand = 0; timerAt = 0; model.SetActive(false); stick.SetActive(false); return; }
            CheckerLink.HideCamera(); model.SetActive(true); Bring();
        }
        void Bring()
        {
            model.SetActive(true); holding = 0; var h = Camera.main.transform; float s = People.Me.scaleFactor;
            model.transform.position = h.position + (Vector3.ProjectOnPlane(h.forward, Vector3.up).normalized * 0.5f - Vector3.up * 0.1f + h.right * 0.1f) * s; model.transform.rotation = Quaternion.LookRotation(model.transform.position - h.position); shots.Snap();
        }
        void Use(Shot s) { Show(true); shots.Hand = s == Shot.Selfie ? stickTip : lookout; shots.Use(s); stick.SetActive(s == Shot.Selfie); if (s == Shot.Selfie) PlaceStick(); if (s == Shot.Director) director.Reset(); }
        void Flip() { shots.Flip.V = !shots.Flip.V; shots.Snap(); }
        void Next(int by) { target = People.Step(target ?? People.Me, by); shots.Snap(); }
        void TakePhoto() { Show(true); eye.Photo(); click.Play("SFX_FishingReelClick01", false, 0.2f); }
        void Timer() { Show(true); timerAt = timerAt > 0 ? 0 : Time.unscaledTime + timer.V; ticked = -1; }

        void PlaceStick()
        {
            var hand = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(stickHand < 0); float s = People.Me.scaleFactor; var t = stick.transform;
            t.SetPositionAndRotation(hand.position, hand.rotation); t.localScale = Vector3.one * s; pole.localScale = new Vector3(1, 1, Mathf.Max(0.01f, length.V - 0.09f)); head.localPosition = new Vector3(0, 0, length.V);
            var away = head.position - Camera.main.transform.position; if (away.sqrMagnitude > 0.001f) head.rotation = Quaternion.LookRotation(away);
        }

        void Touch()
        {
            var g = GorillaTagger.Instance; bool labels = Time.unscaledTime >= nextLabels; if (labels) nextLabels = Time.unscaledTime + 0.2f;
            for (int hand = 0; hand < 2; hand++)
            {
                bool left = hand == 1, free = holding != (left ? -1 : 1) && !(Bus.Flag("menu.open") && left != Host.RightHand.V); Vector3 tip = (left ? g.leftHandTriggerCollider : g.rightHandTriggerCollider).transform.position; Key hit = null;
                foreach (var k in keys)
                {
                    if (hand == 0) { if (labels) Ui.Fit(k.Label, k.Text(), 0.075f); k.Push = Mathf.MoveTowards(k.Push, 0, Time.unscaledDeltaTime * 5f); bool on = k.On != null && k.On(); k.Back.SetColor(k.Press == null ? Color.Lerp(Ui.Body, Color.white, 0.08f) : on ? Ui.Accent : Ui.Button); k.Back.T.localPosition = k.Home + new Vector3(0, 0, k.Push * 0.003f); }
                    if (hit != null || !free || k.Press == null) continue; var p = k.Back.T.InverseTransformPoint(tip); if (Mathf.Abs(p.z) < 0.02f && Mathf.Abs(p.x) < k.Size.x / 2 && Mathf.Abs(p.y) < k.Size.y / 2) hit = k;
                }
                if (hit == null) { armed[hand] = true; continue; }
                if (!armed[hand] || Time.unscaledTime < nextPress) continue; armed[hand] = false; nextPress = Time.unscaledTime + 0.18f; nextLabels = 0; hit.Push = 1; click.Play("buttonpress", left); g.StartVibration(left, 0.35f, 0.05f); hit.Press();
            }
        }

        void Hold()
        {
            var i = ControllerInputPoller.instance; float s = People.Me.scaleFactor; model.transform.localScale = Vector3.one * s * size.V;
            for (int h = 0; h < 2; h++)
            {
                bool left = h == 1, grip = (left ? i.leftControllerGripFloat : i.rightControllerGripFloat) > 0.5f; int me = left ? -1 : 1; var hand = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(left);
                if (grip && !was[h] && !(Bus.Flag("menu.open") && left != Host.RightHand.V))
                {
                    var n = model.transform.InverseTransformPoint(hand.position);
                    if (Mathf.Abs(Mathf.Abs(n.x) - Grip) < 0.09f && Mathf.Abs(n.y) < 0.17f && Mathf.Abs(n.z) < 0.13f) { holding = me; trigger = true; holdPos = hand.InverseTransformPoint(model.transform.position); holdRot = Quaternion.Inverse(hand.rotation) * model.transform.rotation; GorillaTagger.Instance.StartVibration(left, 0.3f, 0.05f); }
                    else if (stick.activeSelf) stickHand = me;
                }
                was[h] = grip; if (holding == me && !grip) holding = 0;
            }
            bool pull = holding == 1 ? i.rightControllerIndexFloat > 0.6f : holding == -1 ? i.leftControllerIndexFloat > 0.6f : false; if (pull && !trigger) { eye.ToggleRecording(); GorillaTagger.Instance.StartVibration(holding < 0, 0.4f, 0.08f); } trigger = pull;
            if (holding != 0) { var hand = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(holding < 0); model.transform.SetPositionAndRotation(hand.TransformPoint(holdPos), hand.rotation * holdRot); }
            if (stick.activeSelf) PlaceStick();
        }

        protected override void Tick()
        {
            if (!Shown) return;
            if (target != null && !People.Here(target)) target = null;
            if (shots.Mode == Shot.Director) director.Tick(shots);
            if (timerAt > 0) { int left = Mathf.CeilToInt(timerAt - Time.unscaledTime); if (left != ticked) { ticked = left; click.Play("keyboardclick", false); } if (Time.unscaledTime >= timerAt) { timerAt = 0; TakePhoto(); } }
            Hold(); Touch(); shots.Active = !Suite.Typing; shots.Tick();
            Vector3 to = model.transform.position - Camera.main.transform.position; bool seen = holding != 0 || to.sqrMagnitude < 16f && Vector3.Dot(Camera.main.transform.forward, to.normalized) > 0.45f;
            eye.Tick(seen ? 30 : 0);
            if (screen.sharedMaterial.mainTexture != eye.Picture) { screen.sharedMaterial.mainTexture = eye.Picture; float a = eye.Picture.width / (float)eye.Picture.height; screen.transform.localScale = a > 1 ? new Vector3(0.2060f, 0.2060f / a, 1) : new Vector3(0.1190f * a, 0.1190f, 1); }
            lamp.sharedMaterial.color = eye.Recording && Time.unscaledTime % 1f < 0.6f ? Ui.Red : new Color(1, 1, 1, 0.18f);
            status.text = eye.Recording ? "REC " + eye.Clock : Shots.Names[(int)shots.Mode]; status.color = eye.Recording ? Ui.Red : Color.white;
        }
        protected override void Quit() { if (eye != null && eye.Recording) eye.Stop(4000); }

        protected override void Draw(string page, Page p)
        {
            if (eye == null) { p.Note("Getting ready", 1); return; }
            if (saved.DetailPage(p, page, "Setup", "Saved")) return;
            switch (page)
            {
                case "Camera":
                    p.Toggle("Camera tablet", Shown, () => Show(!Shown)); p.Button("Bring it here", "", Bring); p.Lit(eye.Recording ? "Stop recording" : "Record video", eye.Recording ? eye.Clock : "", eye.Recording, () => { Show(true); eye.ToggleRecording(); }); p.Button("Take photo", "", TakePhoto); p.Lit("Photo timer", timerAt > 0 ? "Counting" : timer.V.ToString("0") + " sec", timerAt > 0, Timer);
                    p.Toggle("Show on PC screen", eye.OnScreen, () => { Show(true); eye.OnScreen = !eye.OnScreen; }); p.Button("Player to film", Film().Name, () => Next(1)); p.Button("Open my videos", "", () => Suite.OpenFolder(Eye.Folder)); break;
                case "Modes":
                    foreach (Shot s in Enum.GetValues(typeof(Shot))) { if (s == Shot.Drone || s == Shot.Fixed) continue; var m = s; p.Lit(Shots.Names[(int)s], "", Shown && shots.Mode == s, () => Use(m)); } break;
                case "Adjust":
                    p.Slider("Smoothing", shots.Smooth, 0, 10, 1, "0"); p.Slider("Distance", shots.Distance, 0.8f, 6, 0.1f); p.Slider("Selfie stick length", length, 0.3f, 2.5f, 0.1f); p.Slider("Move sideways", shots.Side, -4, 4, 0.1f); p.Slider("Move up or down", shots.High, -2, 4, 0.1f); p.Slider("Move back", shots.Back, -4, 8, 0.1f);
                    p.Slider("Orbit speed", shots.OrbitSpeed, -90, 90, 5, "0"); p.Slider("Fly speed", shots.Fly, 0.5f, 15, 0.5f); p.Slider("Mouse sensitivity", shots.LookSpeed, 0.1f, 3, 0.1f); p.Slider("Stick sensitivity", shots.StickSpeed, 0.1f, 3, 0.1f); p.Slider("Tablet size", size, 0.6f, 1.6f, 0.05f, "0.00"); p.Slider("Director cut time", director.Cut, 2, 20, 1, "0"); break;
                case "Lens":
                    p.Slider("FOV", shots.Fov, 20, 140, 1, "0"); p.Slider("GoPro FOV", shots.GoProFov, 60, 150, 1, "0"); p.Choice("GoPro mount", shots.Mount, Shots.Mounts); p.Toggle("Flip camera", shots.Flip.V, Flip); p.Toggle("Level horizon", shots.Level); p.Slider("Near clip", shots.Near, 0.01f, 1, 0.01f, "0.00"); break;
                case "Video":
                    p.Button("Quality", Eye.Quality.V + "p", eye.NextQuality); p.Button("Frame rate", Eye.Fps.V + " fps", eye.NextFps); p.Toggle("Phone shape 9:16", Eye.Tall.V, () => { if (!eye.Recording) Eye.Tall.V = !Eye.Tall.V; }); p.Button("My voice in videos", Eye.VoiceName, Eye.NextVoice); p.Slider("Photo timer", timer, 1, 15, 1, "0"); if (eye.Message.Length > 0) p.Button("Last", eye.Message, null); break;
                case "Saved": saved.ListPage(p, "setup", "Setup"); break;
            }
        }
#if SELFTEST
        internal override void Test(string what) { if (what == "show") Show(true); else if (what == "hide") Show(false); else if (what == "photo") TakePhoto(); else if (what == "record") eye.ToggleRecording(); else if (what == "screen") eye.OnScreen = true; else Use((Shot)Enum.Parse(typeof(Shot), what)); }
#endif
    }
}
