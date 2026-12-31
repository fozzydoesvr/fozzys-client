using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FozzysModChecker
{
    public sealed class CameraMod
    {
        public enum Shot { Held, FirstPerson, ThirdPerson, Follow, Spectate, Free, Orbit, Director }
        public static readonly string[] ShotNames = { "In your hand", "First person", "Third person", "Follow player", "Spectate", "Freecam", "Orbit", "Auto director" };
        const float BodyW = 0.32f, BodyH = 0.205f, ScreenX = -0.0510f, ScreenY = 0.0105f, SideX = 0.1050f, SideWide = 0.0980f, SideHigh = 0.0275f, SideTop = 0.0830f, SideStep = 0.0290f, Grip = BodyW / 2 + 0.047f;

        sealed class Key { public Block Back; public Vector3 Home; public Vector2 Size; public TextMeshPro Label; public Func<string> Text; public Action Press; public int Page; public Func<bool> On, Show; public float Push, Most; public Color Plain, Bright; public Material Icon; public Func<string> IconName; public string IconNow; }
        static readonly Color White = new Color(0.93f, 0.93f, 0.91f), Grey = new Color(0.72f, 0.72f, 0.71f), Dark = new Color(0.045f, 0.045f, 0.05f), Ink = new Color(0.05f, 0.05f, 0.06f), Orange = new Color32(255, 158, 28, 255);
        readonly List<Key> keys = new List<Key>();
        readonly bool[] armed = { true, true };
        float nextPress, nextLabels, nearShown;
        int page;
        GameObject cover, backdrop;
        TextMeshPro clock;
        Tracked target;
        public static readonly Vector3 HomeOffset = new Vector3(0f, 0.6f, -2.2f);
        Vector3 offset = HomeOffset;
        public float FlySpeed = 3f;
        public Vector3 Offset { get { return offset; } set { offset = value; if (Mode != Shot.Spectate) Use(Shot.Spectate); } }
        internal Tracked Target { get { return target; } }
        internal List<Tracked> Players() { var l = owner.Lobby.Present.FindAll(x => x.Rig != null); l.Insert(0, null); return l; }
        internal void Film(Tracked who) { target = who; snap = true; if (Mode == Shot.Held || Mode == Shot.Free || Mode == Shot.Director) Use(Shot.Follow); }
        public void Step(int by) { var l = Players(); Film(l[(Mathf.Max(0, l.IndexOf(target)) + by + l.Count) % l.Count]); }
        public bool Live { get; private set; }
        public bool Films { get { return Mode != Shot.Held && Mode != Shot.Free; } }
        public bool IsSelfie { get { return Mode == Shot.Held && Flipped; } }
        public void Selfie() { if (IsSelfie) { HandCam(); return; } Use(Shot.Held); Flipped = true; PlaceLens(); snap = true; }
        public void HandCam() { Use(Shot.Held); Flipped = false; PlaceLens(); snap = true; }
        public void GameView() { Live = false; }
        public void Look(Vector2 by) { freeYaw += by.x * 0.15f; freePitch += by.y * 0.15f; }
        public void OpenFolder() { Directory.CreateDirectory(Folder); Application.OpenURL("file:///" + Folder.Replace('\\', '/')); }
        Vector3 freePos; float freeYaw, freePitch;
        const float FlyGlide = 0.6f, TurnGlide = 0.35f;
        Vector3 flyA, flyB, lastAt; Quaternion lastTurn = Quaternion.identity;
        float yawA, yawB, pitchA, pitchB, frameTime = 0.014f, heavyUntil;
        double flownAt; float flownFor; bool flying;
        MonitorUi monitor;

        readonly Checker owner;
        GameObject model;
        Transform lens;
        Camera cam;
        RenderTexture picture;
        MeshRenderer screen, light;
        TextMeshPro status;
        AudioTap tap;
        readonly MicTap mic = new MicTap();
        long slot, drawnSlot;
        Mp4Writer writer;
        string file;
        double started;
        float nextFrame, flash;
        bool drew, wantPhoto, wasLeft, wasRight, wasTrigger, snap;
        int holding;
        Vector3 holdPos; Quaternion holdRot;
        readonly Smoother glide = new Smoother();
        float sharpUntil, timerAt, timerTick, shownFov, blendAt = -9f, orbit, cutAt, cutStyle;
        Vector3 blendPos; Quaternion blendRot;
        Tracked star;
        const float BlendTime = 0.7f, PhotoHeight = 1440f;
#if SELFTEST
        public bool TestOld, TestIgnoreView;
#endif

        public Shot Mode { get; private set; }
        public bool Flipped { get; private set; }
        public string Message = "Ready";
        public CameraMod(Checker c) { owner = c; monitor = c.gameObject.AddComponent<MonitorUi>(); monitor.Cam = this; monitor.enabled = false; }
        public Texture Picture { get { return Shown ? picture : null; } }
        public bool GreenScreen { get { return backdrop != null && backdrop.activeSelf; } }
        public string TargetName { get { return Filmed == null ? "You" : Clean.Text(Filmed.Data.Name, 12); } }
        Tracked Filmed { get { return Mode == Shot.Director ? star : target; } }
        VRRig TargetRig { get { return Filmed == null ? GorillaTagger.Instance.offlineVRRig : Filmed.Rig; } }
        Transform TargetHead { get { return Filmed == null ? Camera.main.transform : Filmed.Rig.headMesh.transform; } }
        public bool Shown { get { return model != null && model.activeSelf; } }
        public bool Recording { get { return writer != null; } }
        public bool HeldRight { get { return holding == 1; } }
        static double Now { get { return System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency; } }
        public string Clock { get { int s = Recording ? (int)(Now - started) : 0; return s / 60 + ":" + (s % 60).ToString("00"); } }
        public static string Folder
        {
            get
            {
                string v = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                return Path.Combine(v.Length > 0 ? v : Plugin.DataFolder, "Fozzys Camera");
            }
        }

        public void Toggle() { if (Shown) Hide(); else Show(); }

        public void Show()
        {
            if (model == null) Create();
            model.SetActive(true);
            Bring();
        }

        public void Bring()
        {
            if (!Shown) { Show(); return; }
            var head = Camera.main.transform;
            float s = GorillaTagger.Instance.offlineVRRig.scaleFactor;
            holding = 0; snap = true;
            model.transform.position = head.position + (Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 0.5f - Vector3.up * 0.1f + head.right * 0.1f) * s;
            model.transform.rotation = Quaternion.LookRotation(model.transform.position - head.position);
        }

        bool spawned; float nextSpawn;
        void SpawnAtComputer()
        {
            if (spawned || Shown) { spawned = true; return; }
            Renderer nearest = null;
            float best = 15f;
            foreach (var pc in UnityEngine.Object.FindObjectsByType<GorillaComputerTerminal>(FindObjectsSortMode.None))
            {
                Renderer r = pc.monitorMesh != null ? pc.monitorMesh : pc.myScreenText != null ? pc.myScreenText.GetComponent<Renderer>() : null;
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                float away = Vector3.Distance(r.bounds.center, Camera.main.transform.position);
                if (away < best) { best = away; nearest = r; }
            }
            if (nearest == null) return;
            Vector3 screenAt = nearest.bounds.center, keysAt = Vector3.zero;
            int count = 0;
            foreach (var b in UnityEngine.Object.FindObjectsByType<GorillaNetworking.GorillaKeyboardButton>(FindObjectsSortMode.None))
                if (Vector3.Distance(b.transform.position, screenAt) < 1.5f) { keysAt += b.transform.position; count++; }
            if (count == 0) return;
            spawned = true;
            Vector3 view = Vector3.ProjectOnPlane(screenAt - keysAt / count, Vector3.up).normalized;
            if (view == Vector3.zero) return;
            Show();
            model.transform.position = screenAt + Vector3.Cross(Vector3.up, view) * SpawnSide + Vector3.up * 0.05f - view * 0.2f;
            model.transform.rotation = Quaternion.LookRotation(view);
            Plugin.Log.LogInfo("Camera waiting next to the computer");
        }
#if SELFTEST
        public static float SpawnSide = -0.7f;
#else
        const float SpawnSide = -0.7f;
#endif

        public void Hide()
        {
            if (Recording) StopRecording(0);
            holding = 0; wantPhoto = false; drew = false; timerAt = 0; Live = false;
            cam.enabled = false;
            if (backdrop != null) backdrop.SetActive(false);
            model.SetActive(false);
        }

        void Create()
        {
            model = new GameObject("FozzyCamera");
            UnityEngine.Object.DontDestroyOnLoad(model);
            var t = model.transform;
            Ui.Themed(t, "Body", BodyW, BodyH, 0.022f, 0.012f, Ui.Tone.Body);
            for (int side = -1; side <= 1; side += 2)
            {
                Ui.Themed(t, "Handle", 0.044f, 0.215f, 0.044f, 0.0215f, Ui.Tone.Accent).T.localPosition = new Vector3(side * Grip, 0, -0.011f);
                for (int y = -1; y <= 1; y += 2)
                    Ui.Themed(t, "Bracket", 0.040f, 0.017f, 0.014f, 0.003f, Ui.Tone.Body).T.localPosition = new Vector3(side * (BodyW / 2 + 0.013f), y * 0.056f, 0.004f);
            }
            var label = Ui.Text(t, "Name", 0.062f, new Vector2(BodyW - 0.05f, 0.011f), TextAlignmentOptions.Center);
            label.transform.localPosition = new Vector3(0, -0.0925f, -0.002f);
            label.text = "FOZZYS CAMERA MOD";

            new Block(t, "Face", 0.310f, 0.1815f, 0.002f, 0.003f, Dark).T.localPosition = new Vector3(0, 0.0075f, -0.002f);
            screen = Ui.Quad(t, "Screen", 1f, null, 3);
            screen.transform.localPosition = new Vector3(ScreenX, ScreenY, -0.0035f);
            var c = new Block(t, "Cover", 0.2067f, 0.1165f, 0.002f, 0.003f, Dark);
            c.T.localPosition = new Vector3(ScreenX, ScreenY, -0.0065f);
            cover = c.T.gameObject;
            status = Ui.Text(t, "Status", 0.052f, new Vector2(0.195f, 0.010f), TextAlignmentOptions.Left);
            status.transform.localPosition = new Vector3(ScreenX, -0.0415f, -0.0085f);
            clock = Ui.Text(t, "Clock", 0.085f, new Vector2(0.046f, 0.020f), TextAlignmentOptions.Center);
            clock.transform.localPosition = new Vector3(0.0285f, -0.0665f, -0.0045f);
            light = Ui.Quad(t, "Light", 0.008f, Icons.Dot, 6);
            light.transform.localPosition = new Vector3(0.147f, -0.0925f, -0.002f);

            Tab(0, "selfie", "SELFIE", () => { if (Mode != Shot.Held) Selfie(); }, () => Mode == Shot.Held);
            Tab(1, "glasses", "FIRST PERSON", () => Use(Shot.FirstPerson), () => Mode == Shot.FirstPerson);
            Tab(2, "third", "THIRD PERSON", () => Use(Shot.ThirdPerson), () => Mode == Shot.ThirdPerson);
            Tab(3, "drone", "DRONE", () => Use(Shot.Free), () => Mode == Shot.Free);
            Tab(4, "more", "MORE", () => page = (page + 1) % 4, () => page != 0);

            Count(0, "FOV", () => Plugin.CamFov.Value.ToString("0"), Fov, 5, null);
            Count(1, "SMOOTHNESS", () => Plugin.CamSmooth.Value == 0 ? "OFF" : Plugin.CamSmooth.Value.ToString(), Smooth, 1, null);
            Count(2, "DISTANCE", () => Plugin.CamDistance.Value.ToString("0.0"), Distance, 1, () => Mode == Shot.ThirdPerson);
            Side(3, () => "FLIP", Flip, () => Flipped, () => Mode == Shot.ThirdPerson);
            Side(2, () => "FLIP", Flip, () => Flipped, () => Mode == Shot.Held);
            Side(3, () => "FOLLOW ME", () => Plugin.CamFollow.Value = !Plugin.CamFollow.Value, () => Plugin.CamFollow.Value, () => Mode == Shot.Held);
            Count(2, "FLY SPEED", () => FlySpeed.ToString("0.0"), by => FlySpeed = Mathf.Clamp(FlySpeed + by * 0.5f, 0.5f, 15f), 1, () => Mode == Shot.Free);
            Side(3, () => "FILM " + TargetName, NextTarget, null, () => Mode != Shot.Held && Mode != Shot.Free && Mode != Shot.ThirdPerson);
            Side(4, () => "FILM " + TargetName, NextTarget, null, () => Mode == Shot.ThirdPerson);
            Count(2, "NEAR CLIP", () => Plugin.CamNear.Value.ToString("0.00"), Near, 1, () => Mode != Shot.Held && Mode != Shot.Free && Mode != Shot.ThirdPerson);

            Low(0, () => Plugin.CamVoice.Value > 0 ? "mic" : "mute", () => "", () => Plugin.CamVoice.Value = Plugin.CamVoice.Value > 0 ? 0f : 1.5f, null);
            Low(1, () => "rotate", () => "", ToggleTall, () => Plugin.CamTall.Value);
            Low(2, null, () => Plugin.CamHeight.Value >= 1080 ? "HD" : "SD", NextQuality, null);
            Low(3, () => "camera", () => "", Photo, null);
            Low(4, () => "timer", () => "", Timer, () => timerAt > 0);
            var rec = Add(-1, new Vector2(SideX, -0.0665f), new Vector2(SideWide, 0.030f), () => Recording ? "STOP" : "RECORD", ToggleRecording, () => Recording);
            rec.Bright = Ui.Red; rec.Most = 0.15f;

            Grid(1, 0, () => Recording ? "STOP " + Clock : "RECORD", ToggleRecording, () => Recording);
            Grid(1, 1, () => "PHOTO", Photo, null);
            Grid(1, 2, () => "BACK CAM", HandCam, () => Mode == Shot.Held && !Flipped);
            Grid(1, 3, () => "THIRD\nPERSON", () => Use(Shot.ThirdPerson), () => Mode == Shot.ThirdPerson);
            Grid(1, 4, () => "FREECAM", () => Use(Shot.Free), () => Mode == Shot.Free);
            Grid(1, 5, () => "SPECTATE", () => Use(Shot.Spectate), () => Mode == Shot.Spectate);
            Grid(1, 6, () => "SMOOTH -\n" + Plugin.CamSmooth.Value, () => Smooth(-1), null);
            Grid(1, 7, () => "SMOOTH +\n" + Plugin.CamSmooth.Value, () => Smooth(1), null);
            Grid(1, 8, () => "GREEN\nSCREEN", ToggleGreen, () => GreenScreen);
            Grid(1, 9, () => Plugin.CamHeight.Value + "P", NextQuality, null);
            Grid(1, 10, () => Plugin.CamFps.Value + " FPS", NextFps, null);
            Grid(1, 11, () => "SHOW ON\nPC", ToggleMonitorView, () => Live);
            Grid(2, 0, () => "PLAYER\n" + TargetName, NextTarget, null);
            Grid(2, 1, () => "UP", () => Move(0, 0.2f, 0), null);
            Grid(2, 2, () => "CLOSER", () => Move(0, 0, 0.2f), null);
            Grid(2, 3, () => "LEFT", () => Move(-0.2f, 0, 0), null);
            Grid(2, 4, () => "RESET", () => Move(0, 0, 0), null);
            Grid(2, 5, () => "RIGHT", () => Move(0.2f, 0, 0), null);
            Grid(2, 6, () => "BRING HERE", Bring, null);
            Grid(2, 7, () => "DOWN", () => Move(0, -0.2f, 0), null);
            Grid(2, 8, () => "FARTHER", () => Move(0, 0, -0.2f), null);

            Grid(2, 9, () => "3 SEC\nTIMER", Timer, () => timerAt > 0);
            Grid(2, 10, () => "LEVEL\nHORIZON", ToggleLevel, () => Plugin.CamLevel.Value);
            Grid(2, 11, () => "PHONE\nVIDEO", ToggleTall, () => Plugin.CamTall.Value);
            Grid(3, 0, () => "ORBIT", () => Use(Shot.Orbit), () => Mode == Shot.Orbit);
            Grid(3, 1, () => "AUTO\nDIRECTOR", () => Use(Shot.Director), () => Mode == Shot.Director);
            Grid(3, 2, () => "PLAYER\n" + TargetName, NextTarget, null);
            Grid(3, 3, () => "ORBIT -\n" + OrbitSpeed, () => OrbitSpeed = Mathf.Max(-90f, OrbitSpeed - 10f), null);
            Grid(3, 5, () => "FIRST\nPERSON", () => Use(Shot.FirstPerson), () => Mode == Shot.FirstPerson);
            Grid(3, 6, () => "MY VOICE\n" + VoiceName, NextVoice, () => Plugin.CamVoice.Value > 0);
            Grid(3, 4, () => "ORBIT +\n" + OrbitSpeed, () => OrbitSpeed = Mathf.Min(90f, OrbitSpeed + 10f), null);

            lens = new GameObject("Lens").transform;
            lens.SetParent(t, false);
            Ui.Themed(t, "Mount", 0.016f, 0.014f, 0.012f, 0.003f, Ui.Tone.Body).T.localPosition = new Vector3(0, BodyH / 2 + 0.005f, 0.005f);
            Ui.Themed(lens, "Shell", 0.056f, 0.036f, 0.026f, 0.0175f, Ui.Tone.Accent).T.localPosition = new Vector3(0, 0, -0.013f);
            new Block(lens, "Ring", 0.028f, 0.028f, 0.006f, 0.0139f, new Color(0.07f, 0.07f, 0.09f)).T.localPosition = new Vector3(0, 0, -0.018f);
            new Block(lens, "Glass", 0.019f, 0.019f, 0.002f, 0.0094f, new Color(0.10f, 0.24f, 0.46f)).T.localPosition = new Vector3(0, 0, -0.0195f);
            var shine = Ui.Quad(lens, "Shine", 0.005f, Icons.Dot, 4);
            shine.transform.localPosition = new Vector3(-0.004f, 0.004f, -0.0205f);

            var go = new GameObject("FozzyCameraView");
            UnityEngine.Object.DontDestroyOnLoad(go);
            cam = go.AddComponent<Camera>();
            cam.enabled = false; cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.farClipPlane = 600f; cam.depth = -49f;
            var extra = go.AddComponent<UniversalAdditionalCameraData>();
            extra.allowXRRendering = false; extra.renderPostProcessing = false; extra.renderShadows = false;
            PlaceLens();
            MakePicture();
        }

        Key Add(int onPage, Vector2 at, Vector2 size, Func<string> text, Action press, Func<bool> on)
        {
            var home = new Vector3(at.x, at.y, onPage < 0 ? -0.007f : -0.012f);
            var b = new Block(model.transform, "Key", size.x, size.y, 0.005f, 0.0022f, White);
            b.T.localPosition = home;
            var l = Ui.Text(b.T, "Text", 0.075f, new Vector2(size.x - 0.004f, size.y - 0.002f), TextAlignmentOptions.Center);
            l.transform.localPosition = new Vector3(0, 0, -0.0012f);
            l.lineSpacing = -14f; l.color = Ink;
            var k = new Key { Back = b, Home = home, Size = size, Label = l, Text = text, Press = press, Page = onPage, On = on, Plain = White, Bright = Orange, Most = 0.088f };
            keys.Add(k);
            return k;
        }

        void Paint(Key k, Func<string> icon, float size, float up)
        {
            var q = Ui.Quad(k.Back.T, "Icon", size, Icons.Get(icon()), 5);
            q.transform.localPosition = new Vector3(0, up, -0.0009f);
            k.Icon = q.sharedMaterial; k.Icon.color = Ink; k.IconName = icon; k.IconNow = icon();
        }

        void Tab(int slot, string icon, string name, Action press, Func<bool> on)
        {
            var k = Add(-1, new Vector2(ScreenX + (slot - 2) * 0.0414f, 0.0835f), new Vector2(0.0400f, 0.0265f), () => name, press, on);
            Paint(k, () => icon, 0.0165f, 0.0042f);
            k.Label.rectTransform.sizeDelta = new Vector2(0.0375f, 0.0065f);
            k.Label.transform.localPosition = new Vector3(0, -0.0088f, -0.0012f);
            k.Most = 0.046f;
        }

        void Low(int slot, Func<string> icon, Func<string> text, Action press, Func<bool> on)
        {
            var k = Add(-1, new Vector2(-0.1390f + slot * 0.0315f, -0.0665f), new Vector2(0.0300f, 0.030f), text, press, on);
            if (icon != null) Paint(k, icon, 0.021f, 0);
            k.Most = 0.13f;
        }

        void Side(int slot, Func<string> text, Action press, Func<bool> on, Func<bool> show)
        {
            var k = Add(-1, new Vector2(SideX, SideTop - slot * SideStep), new Vector2(SideWide, SideHigh), text, press, on);
            k.Most = 0.125f; k.Show = show;
        }

        void Count(int slot, string name, Func<string> value, Action<int> change, int by, Func<bool> show)
        {
            float y = SideTop - slot * SideStep;
            var tile = Add(-1, new Vector2(SideX, y), new Vector2(SideWide, SideHigh), value, null, null);
            tile.Label.rectTransform.sizeDelta = new Vector2(0.048f, 0.017f);
            tile.Label.transform.localPosition = new Vector3(0, -0.0035f, -0.0012f);
            tile.Most = 0.14f; tile.Show = show;
            var small = Ui.Text(tile.Back.T, "Name", 0.046f, new Vector2(SideWide - 0.008f, 0.007f), TextAlignmentOptions.Left);
            small.transform.localPosition = new Vector3(0, 0.0092f, -0.0012f);
            small.text = name; small.color = Ink;
            for (int side = -1; side <= 1; side += 2)
            {
                int step = side * by;
                string sign = side < 0 ? "-" : "+";
                var k = Add(-1, new Vector2(SideX + side * 0.0365f, y - 0.0035f), new Vector2(0.0185f, 0.0165f), () => sign, () => change(step), null);
                k.Home.z = -0.0106f; k.Plain = Grey; k.Most = 0.13f; k.Show = show;
            }
        }

        void Grid(int onPage, int slot, Func<string> text, Action press, Func<bool> on)
        {
            Add(onPage, new Vector2(ScreenX + (slot % 3 - 1) * 0.0685f, ScreenY + 0.0435f - slot / 3 * 0.0290f), new Vector2(0.0660f, 0.0270f), text, press, on);
        }

        public List<Row> Rows()
        {
            var r = new List<Row>();
            Action<string, string, bool, Action> add = (a, b, good, press) => r.Add(new Row(a, b, good ? Ui.Green : Ui.Red, press));
            add("Camera", Shown ? "Enabled" : "Disabled", Shown, Toggle);
            r.Add(new Row(Recording ? "Stop recording" : "Record video", Recording ? Clock : "Start", Recording ? Ui.Red : Ui.Green, ToggleRecording) { Look = Recording ? FozzysModChecker.Look.Danger : FozzysModChecker.Look.Button });
            add("Take photo", "Save picture", true, Photo);
            add("Photo timer", timerAt > 0 ? "Counting down" : "3 seconds", true, Timer);
            add("View", ShotNames[(int)Mode], true, NextShot);
            add("Level horizon", Plugin.CamLevel.Value ? "Enabled" : "Disabled", Plugin.CamLevel.Value, ToggleLevel);
            add("Phone video (9:16)", Plugin.CamTall.Value ? "Enabled" : "Disabled", Plugin.CamTall.Value, ToggleTall);
            add("Player to film", TargetName, true, NextTarget);
            add("FOV -", Plugin.CamFov.Value.ToString("0"), true, () => Fov(-5));
            add("FOV +", Plugin.CamFov.Value.ToString("0"), true, () => Fov(5));
            add("Third person distance -", Plugin.CamDistance.Value.ToString("0.0"), true, () => Distance(-1));
            add("Third person distance +", Plugin.CamDistance.Value.ToString("0.0"), true, () => Distance(1));
            add("Selfie camera follows me", Plugin.CamFollow.Value ? "Enabled" : "Disabled", Plugin.CamFollow.Value, () => Plugin.CamFollow.Value = !Plugin.CamFollow.Value);
            add("Near clip -", Plugin.CamNear.Value.ToString("0.00"), true, () => Near(-1));
            add("Near clip +", Plugin.CamNear.Value.ToString("0.00"), true, () => Near(1));
            add("Smoothing -", Plugin.CamSmooth.Value + " / 10", true, () => Smooth(-1));
            add("Smoothing +", Plugin.CamSmooth.Value + " / 10", true, () => Smooth(1));
            add("Flip to front", Flipped ? "Enabled" : "Disabled", Flipped, Flip);
            add("Green screen", GreenScreen ? "Enabled" : "Disabled", GreenScreen, ToggleGreen);
            add("Move left", "Spectator", true, () => Move(-0.2f, 0, 0));
            add("Move right", "Spectator", true, () => Move(0.2f, 0, 0));
            add("Move up", "Spectator", true, () => Move(0, 0.2f, 0));
            add("Move down", "Spectator", true, () => Move(0, -0.2f, 0));
            add("Move closer", "Spectator", true, () => Move(0, 0, 0.2f));
            add("Move farther", "Spectator", true, () => Move(0, 0, -0.2f));
            add("Reset position", "Spectator", true, () => Move(0, 0, 0));
            add("Quality", Plugin.CamHeight.Value + "p", true, NextQuality);
            add("Video speed", Plugin.CamFps.Value + " FPS", true, NextFps);
            add("My voice in videos", VoiceName, Plugin.CamVoice.Value > 0, NextVoice);
            add("Show on PC screen", Live ? "Enabled" : "Disabled", Live, ToggleMonitorView);
            add("Bring camera here", "In front of you", true, Bring);
            return r;
        }

        public float OrbitSpeed = 20f;
        public bool Counting { get { return timerAt > 0; } }
        public void Timer()
        {
            if (!Shown) Show();
            timerAt = timerAt > 0 ? 0 : Time.unscaledTime + 3f; timerTick = 0;
            if (timerAt == 0) Message = "Timer off";
        }
        public void ToggleLevel() { Plugin.CamLevel.Value = !Plugin.CamLevel.Value; }
        public void ToggleTall() { if (Recording) return; Plugin.CamTall.Value = !Plugin.CamTall.Value; if (model != null) MakePicture(); }

        void Countdown()
        {
            if (timerAt <= 0) return;
            float left = timerAt - Time.unscaledTime;
            if (left <= 0) { timerAt = 0; Photo(); return; }
            int second = Mathf.CeilToInt(left);
            Message = "Photo in " + second;
            if (second != (int)timerTick) { timerTick = second; owner.View.Click.Play("keyboardclick", false); }
        }

        void Direct()
        {
            var all = owner.Lobby.Present;
            bool gone = star != null && (!star.Present || star.Rig == null || !star.Rig.gameObject.activeInHierarchy);
            if (gone) star = null;
            if (!gone && Time.unscaledTime < cutAt) return;
            Tracked best = null; float top = -1f;
            foreach (var t in all)
            {
                if (t.Rig == null || !t.Rig.gameObject.activeInHierarchy) continue;
                float near = Vector3.Distance(t.Rig.transform.position, Camera.main.transform.position);
                foreach (var o in all) if (o != t && o.Rig != null && o.Rig.gameObject.activeInHierarchy) near = Mathf.Min(near, Vector3.Distance(o.Rig.transform.position, t.Rig.transform.position));
                float score = t.Motion.Speed + 6f / (near + 0.7f) + UnityEngine.Random.value * 2f - (t == star ? 3f : 0f);
                if (score > top) { top = score; best = t; }
            }
            star = best;
            cutStyle = (cutStyle + 1) % 3; cutAt = Time.unscaledTime + UnityEngine.Random.Range(4.5f, 7.5f);
            orbit = UnityEngine.Random.Range(0f, 360f); snap = true; blendAt = -9f;
        }

        public void Fov(int by) { Plugin.CamFov.Value = Mathf.Clamp(Plugin.CamFov.Value + by, 30f, 130f); }
        public void Distance(int by) { Plugin.CamDistance.Value = Mathf.Clamp(Mathf.Round((Plugin.CamDistance.Value + by * 0.2f) * 10f) / 10f, 0.8f, 6f); }
        public void Smooth(int by) { Plugin.CamSmooth.Value = Mathf.Clamp(Plugin.CamSmooth.Value + by, 0, 10); }
        public void Near(int by)
        {
            float n = Plugin.CamNear.Value, step = by > 0 ? (n < 0.095f ? 0.01f : 0.1f) : (n <= 0.105f ? 0.01f : 0.1f);
            Plugin.CamNear.Value = Mathf.Clamp(Mathf.Round((n + by * step) * 100f) / 100f, 0.01f, 3f);
        }
        void Move(float x, float y, float z)
        {
            offset = x == 0 && y == 0 && z == 0 ? new Vector3(0f, 0.6f, -2.2f) : Vector3.Max(new Vector3(-6, -3, -10), Vector3.Min(new Vector3(6, 6, 6), offset + new Vector3(x, y, z)));
            if (Mode != Shot.Spectate) Use(Shot.Spectate);
        }

        public void Use(Shot s)
        {
            if (!Shown) Show();
            Live = true;
            if (Flipped && s != Shot.Held && s != Mode) { Flipped = false; PlaceLens(); }
            if (s == Shot.Free)
            {
                freePos = cam.transform.position; freeYaw = cam.transform.eulerAngles.y; freePitch = Mathf.DeltaAngle(0, cam.transform.eulerAngles.x);
                yawA = yawB = freeYaw; pitchA = pitchB = freePitch; flyA = flyB = Vector3.zero; flownAt = 0; flying = false;
            }
            if (s != Mode) { blendPos = cam.transform.position; blendRot = cam.transform.rotation; blendAt = Time.unscaledTime; }
            if (s == Shot.Orbit && s != Mode) { Vector3 gap = cam.transform.position - TargetHead.position; orbit = Mathf.Atan2(gap.x, gap.z) * Mathf.Rad2Deg; }
            Mode = s; cutAt = 0;
            if (s == Shot.Director) star = null;
            snap = s != Shot.Follow && s != Shot.Free;
        }

        public void NextTarget()
        {
            var all = owner.Lobby.Present.FindAll(x => x.Rig != null);
            int i = target == null ? 0 : all.IndexOf(target) + 1;
            target = i < all.Count ? all[i] : null;
            snap = Mode != Shot.Follow;
        }

        public void ToggleGreen()
        {
            if (!Shown) Show();
            if (GreenScreen) { backdrop.SetActive(false); return; }
            if (backdrop == null)
            {
                backdrop = new GameObject("FozzyGreenScreen");
                UnityEngine.Object.DontDestroyOnLoad(backdrop);
                var green = new Color(0f, 0.9f, 0.1f);
                new Block(backdrop.transform, "Wall", 9f, 5f, 0.05f, 0.05f, green).T.localPosition = new Vector3(0, 2.4f, 1.8f);
                var floor = new Block(backdrop.transform, "Floor", 9f, 7f, 0.02f, 0.05f, green).T;
                floor.localPosition = new Vector3(0, 0.02f, -1.6f); floor.localRotation = Quaternion.Euler(90f, 0, 0);
            }
            var rig = TargetRig; if (rig == null) return;
            Vector3 stand = TargetHead.position, away = Vector3.ProjectOnPlane(stand - cam.transform.position, Vector3.up);
            RaycastHit ground;
            float y = Physics.Raycast(stand, Vector3.down, out ground, 6f, GorillaLocomotion.GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? ground.point.y : stand.y - 0.8f;
            backdrop.transform.position = new Vector3(stand.x, y, stand.z);
            backdrop.transform.rotation = Quaternion.LookRotation(away.sqrMagnitude > 0.01f ? away : TargetHead.forward);
            backdrop.SetActive(true);
        }

        public void ToggleMonitorView() { bool on = !Live; if (on && !Shown) Show(); Live = on; }

        void Keys()
        {
            var tagger = GorillaTagger.Instance;
            if (cover.activeSelf != (page != 0)) cover.SetActive(page != 0);
            if (status.gameObject.activeSelf != (page != 1 && page != 2)) status.gameObject.SetActive(page != 1 && page != 2);
            bool labels = Time.unscaledTime >= nextLabels;
            if (labels)
            {
                nextLabels = Time.unscaledTime + 0.2f;
                clock.text = Recording ? Clock : timerAt > 0 ? Mathf.CeilToInt(timerAt - Time.unscaledTime).ToString() : "0:00";
                clock.color = Recording ? Ui.Red : timerAt > 0 ? Ui.Yellow : new Color(0.55f, 0.55f, 0.58f);
            }
            Vector3 right = tagger.rightHandTriggerCollider.transform.position, left = tagger.leftHandTriggerCollider.transform.position;
            #if SELFTEST
            if (TestTip != null) foreach (var k in keys) if (k.Text() == TestTip) right = k.Back.T.position;
#endif
            Key hitR = null, hitL = null;
            foreach (var k in keys)
            {
                bool show = (k.Page < 0 || k.Page == page) && (k.Show == null || k.Show());
                if (k.Back.T.gameObject.activeSelf != show) k.Back.T.gameObject.SetActive(show);
                if (!show) continue;
                if (labels) Ui.Fit(k.Label, k.Text(), k.Most);
                k.Push = Mathf.MoveTowards(k.Push, 0, Time.unscaledDeltaTime * 5f);
                bool on = k.On != null && k.On();
                k.Back.SetColor(on ? k.Bright : k.Plain);
                if (k.IconName != null && k.IconNow != k.IconName()) { k.IconNow = k.IconName(); var was = k.Icon.mainTexture; k.Icon.mainTexture = Icons.Get(k.IconNow); UnityEngine.Object.Destroy(was); }
                k.Back.T.localPosition = k.Home + new Vector3(0, 0, (on ? 0.0018f : 0) + k.Push * 0.003f);
                if (k.Press == null) continue;
                if (hitR == null && holding != 1 && Inside(k, right)) hitR = k;
                if (hitL == null && holding != -1 && !owner.View.Visible && Inside(k, left)) hitL = k;
            }
            Press(hitR, 0); Press(hitL, 1);
        }

        static bool Inside(Key k, Vector3 tip)
        {
            Vector3 p = k.Back.T.InverseTransformPoint(tip);
            return Mathf.Abs(p.z) < 0.02f && Mathf.Abs(p.x) < k.Size.x / 2 + 0.001f && Mathf.Abs(p.y) < k.Size.y / 2 + 0.001f;
        }

        void Press(Key k, int hand)
        {
            if (k == null) { armed[hand] = true; return; }
            if (!armed[hand] || Time.unscaledTime < nextPress) return;
            armed[hand] = false; nextPress = Time.unscaledTime + 0.18f; nextLabels = 0; k.Push = 1f;
            owner.View.Click.Play("buttonpress", hand == 1);
            GorillaTagger.Instance.StartVibration(hand == 1, 0.35f, 0.05f);
            k.Press();
        }

        void Fly()
        {
            double clock = Now;
            float dt = Mathf.Min(Recording && flownAt > 0 ? (float)(clock - flownAt) : Time.unscaledDeltaTime, 0.1f), speed = FlySpeed;
            flownAt = clock; flownFor = dt;
            Vector3 go = Vector3.zero; Vector2 look = Vector2.zero;
            var k = Keyboard.current;
            if (k != null)
            {
                go += new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                look += new Vector2((k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0), (k.upArrowKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed ? 1 : 0));
                if (k.leftShiftKey.isPressed) speed = FlySpeed * 3f;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) { var d = mouse.delta.ReadValue(); freeYaw += d.x * 0.15f; freePitch -= d.y * 0.15f; }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 a = pad.leftStick.ReadValue();
                go += new Vector3(a.x, pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue(), a.y);
                look += pad.rightStick.ReadValue();
                if (pad.leftStickButton.isPressed) speed = FlySpeed * 3f;
            }
            Vector2 vr = ControllerInputPoller.instance.leftControllerPrimary2DAxis;
            if (vr.magnitude > 0.2f) go += new Vector3(vr.x, 0, vr.y);
            freeYaw += look.x * 90f * dt; freePitch = Mathf.Clamp(freePitch - look.y * 90f * dt, -89f, 89f);
            freePitch = Mathf.Clamp(freePitch, -89f, 89f);
            float turn = 1f - Mathf.Exp(-2f * dt / TurnGlide), move = 1f - Mathf.Exp(-2f * dt / FlyGlide);
#if SELFTEST
            if (TestRaw) turn = move = 1f;
#endif
            yawA = Mathf.Lerp(yawA, freeYaw, turn); yawB = Mathf.Lerp(yawB, yawA, turn);
            pitchA = Mathf.Lerp(pitchA, freePitch, turn); pitchB = Mathf.Lerp(pitchB, pitchA, turn);
            flyA = Vector3.Lerp(flyA, Quaternion.Euler(pitchB, yawB, 0) * Vector3.ClampMagnitude(go, 1f) * speed, move);
            Vector3 before = flyB;
            flyB = Vector3.Lerp(flyB, flyA, move);
            freePos += (before + flyB) * 0.5f * dt;
        }

        void PlaceLens()
        {
            lens.localPosition = new Vector3(0, BodyH / 2 + 0.027f, 0.011f);
            lens.localRotation = Flipped ? Quaternion.identity : Quaternion.Euler(0, 180f, 0);
        }
        void MakePicture()
        {
            bool sharp = Recording || wantPhoto || Time.unscaledTime < sharpUntil;
            int h = wantPhoto && !Recording ? (int)PhotoHeight : sharp ? (Plugin.CamHeight.Value >= 1080 ? 1080 : 720) : Live ? 720 : 360, w = h * 16 / 9;
            if (Plugin.CamTall.Value) { int side = h; h = w; w = side; }
#if SELFTEST
            if (TestOld) { h = 1080; w = 1920; sharp = true; }
#endif
            if (picture != null && picture.height == h && picture.width == w) return;
            if (picture != null) { cam.targetTexture = null; picture.Release(); UnityEngine.Object.Destroy(picture); }
            picture = new RenderTexture(w, h, 24, RenderTextureFormat.BGRA32, RenderTextureReadWrite.sRGB) { name = "FozzyCamera", antiAliasing = sharp ? 2 : 1 };
            picture.Create();
            cam.targetTexture = picture;
            screen.sharedMaterial.mainTexture = picture;
            screen.transform.localScale = new Vector3(0.11625f * w / h, 0.11625f, 1f);
        }

        public void NextShot() { Use((Shot)(((int)Mode + 1) % ShotNames.Length)); }
        public void Flip() { Flipped = !Flipped; if (model != null) PlaceLens(); snap = true; }
        public void NextQuality() { if (Recording) return; Plugin.CamHeight.Value = Plugin.CamHeight.Value >= 1080 ? 720 : 1080; if (model != null) MakePicture(); }
        public static string VoiceName { get { return Plugin.CamVoice.Value <= 0 ? "Off" : Mathf.RoundToInt(Plugin.CamVoice.Value * 100) + "%"; } }
        public void NextVoice() { float v = Plugin.CamVoice.Value; Plugin.CamVoice.Value = v <= 0 ? 1f : v < 1.45f ? 1.5f : v < 1.95f ? 2f : v < 2.95f ? 3f : 0f; }
        public void NextFps() { if (!Recording) Plugin.CamFps.Value = Plugin.CamFps.Value >= 60 ? 30 : 60; }
        public void Photo() { if (!Shown) Show(); wantPhoto = true; nextFrame = 0; drew = false; owner.View.Click.Play("SFX_FishingReelClick01", false, 0.2f); }
        public void ToggleRecording() { if (Recording) StopRecording(0); else StartRecording(); }

#if SELFTEST
        public void StartTest() { StartRecording(); } public MicTap TestMic { get { return mic; } }
        public void TestPress(string label) { foreach (var k in keys) if (k.Text() == label) { k.Press(); nextLabels = 0; return; } throw new Exception("no button " + label); }
        public static bool TestRaw; public List<Vector4> TestPath;
        public string TestTip; public bool TestOpen { get { return monitor.Open; } } public Vector3 TestPos { get { return freePos; } }
        public MonitorUi TestWindow { get { return monitor; } }
        public void TestTab() { monitor.Open = !monitor.Open; }
#endif
        void StartRecording()
        {
            if (!Shown) Show();
            Live = true;
            Directory.CreateDirectory(Folder);
            file = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".mp4");
            int rate = AudioSettings.outputSampleRate;
            if (rate != 44100 && rate != 48000) rate = 0;
            if (tap == null)
            {
                var ear = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
                if (ear != null) tap = ear.gameObject.AddComponent<AudioTap>();
            }
            if (tap == null) rate = 0;
            sharpUntil = Time.unscaledTime + 1.5f; wantPhoto = false; MakePicture();
            writer = new Mp4Writer(file, picture.width, picture.height, Plugin.CamFps.Value, rate);
            started = Now; nextFrame = 0; drew = false; slot = drawnSlot = -1;
            if (rate != 0) { tap.Begin(writer, started); mic.Begin(); }
            Message = "Recording";
        }

        public void StopRecording(int waitMs)
        {
            if (writer == null) return;
            var w = writer; string name = Path.GetFileName(file);
            mic.Poll(w, Now - started); mic.End();
            writer = null; sharpUntil = Time.unscaledTime + 1.5f;
            if (tap != null) tap.End();
            Message = "Saving...";
            if (waitMs > 0) { w.Close(waitMs); return; }
            w.Close(0);
            closing = w; closingName = name;
        }

        Mp4Writer closing; string closingName;

        public void Tick()
        {
            if (closing != null && closing.Finished)
            {
                Message = closing.Error == null ? "Saved " + closingName : "Video failed: " + closing.Error;
                if (closing.Error == null) Plugin.Log.LogInfo("Video saved: " + closingName + ", " + closing.Written + " frames, " + closing.Dropped + " skipped, voice from " + mic.From + (mic.Blocks > 0 ? ", loudest " + mic.Loudest.ToString("0.000") : ""));
                else Plugin.Log.LogError("Video: " + closing.Error);
                closing = null;
            }
            var board = Keyboard.current;
            if (board != null && board.tabKey.wasPressedThisFrame) monitor.Open = !monitor.Open;
            bool window = monitor.Open || Live && Shown;
            if (monitor.enabled != window) monitor.enabled = window;
            if (!spawned && Plugin.CamAtComputer.Value && Time.unscaledTime > nextSpawn) { nextSpawn = Time.unscaledTime + 1f; SpawnAtComputer(); }
            if (!Shown) return;
            if (writer != null && writer.Error != null) StopRecording(0);

            if (Recording) mic.Poll(writer, Now - started);
            if (drew)
            {
                drew = false;
                if (Recording) GrabVideo();
                if (wantPhoto) { wantPhoto = false; GrabPhoto(); }
            }
            if (target != null && (!target.Present || target.Rig == null || !target.Rig.gameObject.activeInHierarchy)) target = null;
            if (Mode == Shot.Director) Direct();
            Countdown();
            Hold();
            Keys();
            Aim();
            MakePicture();
            int fps = Recording || Live ? Plugin.CamFps.Value : holding != 0 || window || Mode != Shot.Held ? 30 : 15;
            float now = Time.unscaledTime;
            Vector3 toScreen = model.transform.position - Camera.main.transform.position;
            bool idle = holding == 0 && !Recording && !wantPhoto && timerAt == 0 && !window && (toScreen.sqrMagnitude > 16f || Vector3.Dot(Camera.main.transform.forward, toScreen.normalized) < 0.45f);
#if SELFTEST
            if (TestIgnoreView) idle = false;
            if (TestOld) fps = 20;
#endif
            bool draw = !idle && now >= nextFrame;
            frameTime = Mathf.Lerp(frameTime, Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0.05f);
            if (Mode == Shot.Free && Live && !Recording)
            {
                if (frameTime > 0.02f) heavyUntil = now + 5f;
                if (now >= heavyUntil) draw = true;
            }
            if (Recording)
            {
                long due = (long)((Now - started) * fps);
                draw = due > slot;
                if (draw) slot = drawnSlot = due;
            }
            if (draw) nextFrame = Mathf.Max(nextFrame + 1f / fps, now);
            cam.enabled = draw;
            drew = draw;
#if SELFTEST
            if (draw && TestPath != null) TestPath.Add(new Vector4(cam.transform.position.x, cam.transform.position.y, cam.transform.position.z, Recording ? slot / (float)fps : now));
#endif

            bool blink = Recording && now % 1f < 0.6f;
            light.sharedMaterial.color = blink || flash > now ? (Recording ? Ui.Red : Color.white) : new Color(1, 1, 1, 0.18f);
            status.text = timerAt > 0 ? "<color=" + Ui.Hex(Ui.Yellow) + ">" + Message + "</color>" : Recording ? "<color=" + Ui.Hex(Ui.Red) + ">REC " + Clock + "</color>   " + ShotNames[(int)Mode] : ShotNames[(int)Mode] + (Films ? ": " + TargetName : "");
        }

        void GrabVideo()
        {
            var w = writer; long at = drawnSlot;
            AsyncGPUReadback.Request(picture, 0, r =>
            {
                if (r.hasError || w.Finished) return;
                var data = r.GetData<byte>();
                if (data.Length != w.FrameBytes) return;
                var b = w.Rent();
                if (b == null) return;
                data.CopyTo(b);
                w.AddFrame(b, at);
            });
        }

        void GrabPhoto()
        {
            int w = picture.width, h = picture.height;
            flash = Time.unscaledTime + 0.25f;
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff") + ".png");
            Message = "Saving photo...";
            AsyncGPUReadback.Request(picture, 0, r =>
            {
                if (r.hasError) { Message = "Photo failed"; return; }
                var b = r.GetData<byte>().ToArray();
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        for (int i = 3; i < b.Length; i += 4) b[i] = 255;
                        File.WriteAllBytes(path, ImageConversion.EncodeArrayToPNG(b, UnityEngine.Experimental.Rendering.GraphicsFormat.B8G8R8A8_SRGB, (uint)w, (uint)h));
                        Message = "Saved " + Path.GetFileName(path);
                    }
                    catch (Exception e) { Message = "Photo failed"; Plugin.Log.LogError("Photo: " + e.Message); }
                });
            });
        }

        void Hold()
        {
            var input = ControllerInputPoller.instance;
            var player = GorillaLocomotion.GTPlayer.Instance;
            float s = GorillaTagger.Instance.offlineVRRig.scaleFactor;
            model.transform.localScale = Vector3.one * s;
            bool left = input.leftControllerGripFloat > 0.5f, right = input.rightControllerGripFloat > 0.5f;
            if (right && !wasRight) TryGrab(player.GetControllerTransform(false), 1, s);
            if (left && !wasLeft && !owner.View.Visible) TryGrab(player.GetControllerTransform(true), -1, s);
            wasLeft = left; wasRight = right;
            if (holding == 1 && !right || holding == -1 && !left) holding = 0;
            bool trigger = holding == 1 ? input.rightControllerIndexFloat > 0.6f : holding == -1 && input.leftControllerIndexFloat > 0.6f;
            if (trigger && !wasTrigger) { ToggleRecording(); owner.View.Click.Play("keyboardclick", holding == -1); GorillaTagger.Instance.StartVibration(holding == -1, 0.4f, 0.08f); }
            wasTrigger = trigger;
            if (holding == 0) { Float(s); return; }
            var hand = player.GetControllerTransform(holding == -1);
            model.transform.position = hand.TransformPoint(holdPos);
            model.transform.rotation = hand.rotation * holdRot;
        }

        Vector3 drift;
        void Float(float s)
        {
            if (!Plugin.CamFollow.Value || Mode != Shot.Held) { drift = Vector3.zero; return; }
            Vector3 head = Camera.main.transform.position, at = model.transform.position, away = at - head;
            Vector3 flat = Vector3.ProjectOnPlane(away, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
            if (away.sqrMagnitude > 400f * s * s) { model.transform.position = head + flat.normalized * 1.1f * s; drift = Vector3.zero; return; }
            Vector3 want = head + flat.normalized * Mathf.Clamp(flat.magnitude, 0.6f * s, 1.4f * s) + Vector3.up * Mathf.Clamp(away.y, -0.25f * s, 0.35f * s);
            at = Vector3.SmoothDamp(at, want, ref drift, 0.35f, Mathf.Infinity, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            Quaternion face = Quaternion.LookRotation(at - head + Vector3.up * 0.001f);
            model.transform.SetPositionAndRotation(at, Quaternion.Slerp(model.transform.rotation, face, 1f - Mathf.Exp(-6f * Mathf.Min(Time.unscaledDeltaTime, 0.1f))));
        }

        void TryGrab(Transform hand, int which, float s)
        {
            Vector3 near = model.transform.InverseTransformPoint(hand.position);
            if (Mathf.Abs(Mathf.Abs(near.x) - Grip) > 0.09f || Mathf.Abs(near.y) > 0.17f || Mathf.Abs(near.z) > 0.13f) return;
            holding = which; Live = true;
            wasTrigger = true;
            holdPos = hand.InverseTransformPoint(model.transform.position);
            holdRot = Quaternion.Inverse(hand.rotation) * model.transform.rotation;
            GorillaTagger.Instance.StartVibration(which == -1, 0.3f, 0.05f);
        }

        static Quaternion LookAt(Vector3 from, Vector3 at) { return Quaternion.LookRotation(at - from + Vector3.up * 0.001f); }

        static Vector3 Clear(Vector3 from, Vector3 to)
        {
            RaycastHit wall;
            return Physics.Linecast(from, to, out wall, GorillaLocomotion.GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? Vector3.Lerp(from, wall.point, 0.85f) : to;
        }

        void Aim()
        {
            var head = Camera.main.transform;
            Vector3 pos; Quaternion rot;
            int mask = Camera.main.cullingMask;
            if (Mode == Shot.FirstPerson && target == null) { pos = head.position; rot = head.rotation; }
            else
            {
                var other = GorillaTagger.Instance.thirdPersonCamera != null ? GorillaTagger.Instance.thirdPersonCamera.GetComponentInChildren<Camera>(true) : null;
                if (other != null) mask = other.cullingMask;
                Transform who = TargetHead;
                float size = TargetRig.scaleFactor;
                Vector3 facing = Vector3.ProjectOnPlane(who.forward, Vector3.up).normalized;
                if (facing.sqrMagnitude < 0.5f) facing = Vector3.forward;
                switch (Mode)
                {
                    case Shot.Free:
                        Fly();
                        pos = freePos; rot = Quaternion.Euler(pitchB, yawB, 0);
                        break;
                    case Shot.FirstPerson:
                        pos = who.position + who.forward * 0.16f * size; rot = who.rotation;
                        break;
                    case Shot.Follow:
                        Vector3 gap = cam.transform.position - who.position; gap.y = 0;
                        if (gap.sqrMagnitude < 0.01f || gap.sqrMagnitude > 900f) gap = -facing;
                        pos = Clear(who.position, who.position + (gap.normalized * Mathf.Clamp(gap.magnitude, 1.6f * size, 2.6f * size) + Vector3.up * 0.5f * size));
                        rot = LookAt(pos, who.position);
                        break;
                    case Shot.Orbit:
                        orbit += OrbitSpeed * Time.unscaledDeltaTime;
                        pos = Clear(who.position, who.position + (Quaternion.Euler(0, orbit, 0) * Vector3.forward * 2.3f + Vector3.up * 0.55f) * size);
                        rot = LookAt(pos, who.position);
                        break;
                    case Shot.Director:
                        orbit += 14f * Time.unscaledDeltaTime;
                        Vector3 from = cutStyle == 0 ? facing * -2.1f + Vector3.up * 0.65f : cutStyle == 1 ? Quaternion.Euler(0, orbit, 0) * Vector3.forward * 2.6f + Vector3.up * 0.9f : facing * 1.6f + Vector3.Cross(Vector3.up, facing) * 0.7f + Vector3.up * 0.1f;
                        pos = Clear(who.position, who.position + from * size);
                        rot = LookAt(pos, who.position);
                        break;
                    case Shot.Spectate:
                        pos = Clear(who.position, who.position + Quaternion.LookRotation(facing) * offset * size);
                        rot = LookAt(pos, who.position);
                        break;
                    case Shot.ThirdPerson:
                        pos = Clear(who.position, who.position + (facing * (Flipped ? 1f : -1f) + Vector3.up * 0.27f) * Mathf.Clamp(Plugin.CamDistance.Value, 0.8f, 6f) * size);
                        rot = LookAt(pos, who.position);
                        break;
                    default:
                        pos = lens.TransformPoint(0, 0, -0.022f); rot = lens.rotation * Quaternion.Euler(0, 180f, 0);
                        break;
                }
            }
            if (Plugin.CamNear.Value != nearShown) { nearShown = Plugin.CamNear.Value; cam.nearClipPlane = Mathf.Clamp(nearShown, 0.01f, 3f); }
            cam.cullingMask = mask;
            if (Plugin.CamLevel.Value && (Mode == Shot.Held || Mode == Shot.FirstPerson))
            {
                Vector3 ahead = rot * Vector3.forward;
                float steep = Mathf.InverseLerp(0.95f, 0.8f, Mathf.Abs(ahead.y));
                if (steep > 0f) rot = Quaternion.Slerp(rot, Quaternion.LookRotation(ahead), steep);
            }
            float wantFov = Mathf.Clamp(Plugin.CamFov.Value, 30f, 130f);
            shownFov = shownFov < 1f ? wantFov : Mathf.Lerp(shownFov, wantFov, 1f - Mathf.Exp(-7f * Mathf.Min(Time.unscaledDeltaTime, 0.1f)));
            cam.fieldOfView = shownFov;
            float wait = Smoother.Seconds(Mathf.Clamp(Plugin.CamSmooth.Value, 0, 10)), dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool chase = Mode == Shot.Follow || Mode == Shot.Spectate || Mode == Shot.ThirdPerson || Mode == Shot.Orbit || Mode == Shot.Director;
            Vector3 subject = chase ? TargetHead.position : Mode == Shot.Held && holding != 0 ? head.position : Vector3.zero;
            glide.Move(pos, subject, chase ? 2 : subject != Vector3.zero ? 1 : 0, wait, dt, snap || wait <= 0f);
            Vector3 at = Mode == Shot.FirstPerson ? pos : glide.Position;
            if (chase) rot = LookAt(at, glide.Subject);
            glide.Turn(rot, chase ? wait * 0.25f : wait, dt, snap || wait <= 0f);
            snap = false;
            Quaternion turn = glide.Rotation;
            float part = (Time.unscaledTime - blendAt) / BlendTime;
            if (part < 1f && (blendPos - at).sqrMagnitude < 225f)
            {
                part = part * part * (3f - 2f * part);
                at = Vector3.Lerp(blendPos, at, part); turn = Quaternion.Slerp(blendRot, turn, part);
            }
            if (Mode == Shot.Free)
            {
                Vector3 wasAt = lastAt; Quaternion wasTurn = lastTurn;
                lastAt = at; lastTurn = turn;
                bool even = flying && Recording && flownFor > 0.0001f;
#if SELFTEST
                if (TestRaw) even = false;
#endif
                if (even)
                {
                    double slots = (flownAt - started) * Plugin.CamFps.Value;
                    float late = Mathf.Clamp01((float)(slots - Math.Floor(slots)) / Plugin.CamFps.Value / flownFor);
                    at = Vector3.Lerp(at, wasAt, late); turn = Quaternion.Slerp(turn, wasTurn, late);
                }
                flying = true;
            }
            cam.transform.SetPositionAndRotation(at, turn);
        }
    }

    public sealed class AudioTap : MonoBehaviour
    {
        volatile Mp4Writer writer;
        double started;
        public void Begin(Mp4Writer w, double at) { started = at; writer = w; }
        public void End() { writer = null; }
        void OnAudioFilterRead(float[] data, int channels)
        {
            var w = writer;
            if (w != null) w.AddAudio(data, channels, System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency - started);
        }
    }

    public sealed class MiniPlayer
    {
        sealed class Part { public Renderer From; public GameObject Go; public MeshFilter Filter; public MeshRenderer Skin; public Mesh Baked; }

        const int Most = 90;
        readonly Transform spot, body;
        readonly List<Part> parts = new List<Part>();
        readonly MaterialPropertyBlock look = new MaterialPropertyBlock();
        VRRig shown;
        float nextPose, nextList, opened;
        int used;
        public int Pieces { get { return used; } }

        public MiniPlayer(Transform menu)
        {
            spot = new GameObject("MiniPlayer").transform;
            spot.SetParent(menu, false);
            spot.localPosition = new Vector3(0, MenuView.H / 2 + 0.085f, 0.008f);
            var stand = Ui.Themed(spot, "Stand", 0.09f, 0.09f, 0.008f, 0.0449f, Ui.Tone.Body);
            stand.T.localRotation = Quaternion.Euler(90f, 0, 0);
            stand.T.localPosition = new Vector3(0, -0.066f, 0);
            body = new GameObject("Body").transform;
            body.SetParent(spot, false);
            spot.gameObject.SetActive(false);
        }

        static bool Wanted(Renderer r, VRRig rig)
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer) || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) return false;
            int layer = r.gameObject.layer;
            if (layer == 5 || layer == 14 || layer == 18 || r.name.StartsWith("Fozzy") || r.GetComponent<TMP_Text>() != null) return false;
            var skin = r as SkinnedMeshRenderer;
            Mesh mesh = skin != null ? skin.sharedMesh : null;
            if (skin == null) { var f = r.GetComponent<MeshFilter>(); mesh = f != null ? f.sharedMesh : null; }
            if (mesh == null || mesh.vertexCount == 0 || r.sharedMaterial == null) return false;
            return (r.transform.position - rig.transform.position).sqrMagnitude < 4f * rig.scaleFactor * rig.scaleFactor;
        }

        void Collect(VRRig rig)
        {
            used = 0;
            foreach (var r in rig.GetComponentsInChildren<Renderer>(false))
            {
                if (used >= Most) break;
                if (!Wanted(r, rig)) continue;
                if (used == parts.Count)
                {
                    var go = new GameObject("Piece");
                    go.transform.SetParent(body, false);
                    var made = new Part { Go = go, Filter = go.AddComponent<MeshFilter>(), Skin = go.AddComponent<MeshRenderer>() };
                    made.Skin.shadowCastingMode = ShadowCastingMode.Off;
                    parts.Add(made);
                }
                parts[used++].From = r;
            }
            for (int i = 0; i < parts.Count; i++)
            {
                if (i >= used) parts[i].From = null;
                if (parts[i].Go.activeSelf != i < used) parts[i].Go.SetActive(i < used);
            }
        }

        void Pose(VRRig rig)
        {
            Quaternion back = Quaternion.Inverse(rig.transform.rotation);
            for (int i = 0; i < used; i++)
            {
                var p = parts[i];
                if (p.From == null) { p.Go.SetActive(false); continue; }
                var skin = p.From as SkinnedMeshRenderer;
                if (skin != null)
                {
                    if (p.Baked == null) p.Baked = new Mesh();
                    skin.BakeMesh(p.Baked, true);
                    p.Filter.sharedMesh = p.Baked;
                }
                else p.Filter.sharedMesh = p.From.GetComponent<MeshFilter>().sharedMesh;
                p.Skin.sharedMaterials = p.From.sharedMaterials;
                p.From.GetPropertyBlock(look);
                p.Skin.SetPropertyBlock(look);
                var at = p.From.transform;
                p.Go.transform.localPosition = back * (at.position - rig.transform.position);
                p.Go.transform.localRotation = back * at.rotation;
                p.Go.transform.localScale = skin != null ? Vector3.one : at.lossyScale;
            }
        }

        public void Tick(Tracked t, bool on)
        {
            var rig = on && Plugin.Mini.Value && t != null && t.Rig != null && t.Rig.gameObject.activeInHierarchy ? t.Rig : null;
            if (spot.gameObject.activeSelf != (rig != null)) spot.gameObject.SetActive(rig != null);
            if (rig == null) { shown = null; return; }
            float now = Time.unscaledTime;
            if (rig != shown) opened = now;
            if (rig != shown || now >= nextList) { shown = rig; nextList = now + 1f; nextPose = 0; Collect(rig); }
            if (now >= nextPose) { nextPose = now + 0.08f; Pose(rig); }
            float scale = 0.135f / Mathf.Max(0.05f, rig.scaleFactor);
            Quaternion turn = Quaternion.Euler(0, 180f + Mathf.Max(0f, now - opened - 1.5f) * 35f % 360f, 0);
            body.localScale = Vector3.one * scale;
            body.localRotation = turn;
            body.localPosition = new Vector3(0, -0.010f, 0);
        }
    }
}