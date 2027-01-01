using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fozzy
{
    // A camera that can show on the PC screen, take photos and record video with sound.
    internal sealed class Eye
    {
        public static readonly Opt<int> Quality = new Opt<int>("camera.height", 1080), Fps = new Opt<int>("camera.fps", 60);
        public static readonly Opt<bool> Tall = new Opt<bool>("camera.tall", false);
        public readonly Camera Cam; public readonly string Id;
        public RenderTexture Picture { get; private set; }
        public string Message = ""; public bool PhotoTaken; public string LastFile;
        public Texture Over;
        AudioTap tap; readonly MicTap mic = new MicTap(); Mp4Writer writer, closing; string file, closingName; double started; long slot, drawnSlot; float nextFrame, sharpUntil, tookAt; bool drew, wantPhoto;
        readonly EyeScreen screen;
        static double Now { get { return System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency; } }
        public bool Recording { get { return writer != null; } }
        public double Seconds { get { return Recording ? Now - started : 0; } }
        public string Clock { get { int s = (int)Seconds; return s / 60 + ":" + (s % 60).ToString("00"); } }
        public static string Folder { get { string v = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); return Path.Combine(v.Length > 0 ? v : Suite.Folder, "Fozzys Camera"); } }

        // One camera at a time owns the PC screen, whichever mod it belongs to.
        public bool OnScreen
        {
            get { return Bus.Get<string>("screen") == Id; }
            set { if (value) { if (!OnScreen) { Bus.Set("screen", Id); tookAt = Time.unscaledTime; CheckerLink.ReleaseScreen(); } } else if (OnScreen) Bus.Set("screen", null); }
        }

        public Eye(string id)
        {
            Id = id; var go = new GameObject("Fozzy" + id + "View"); UnityEngine.Object.DontDestroyOnLoad(go);
            Cam = go.AddComponent<Camera>(); Cam.enabled = false; Cam.stereoTargetEye = StereoTargetEyeMask.None; Cam.farClipPlane = 600f; Cam.nearClipPlane = 0.05f; Cam.depth = -49f;
            var extra = go.AddComponent<UniversalAdditionalCameraData>(); extra.allowXRRendering = false; extra.renderPostProcessing = false; extra.renderShadows = false;
            screen = go.AddComponent<EyeScreen>(); screen.Eye = this;
            Resize();
        }

        void Resize()
        {
            bool sharp = Recording || wantPhoto || Time.unscaledTime < sharpUntil;
            int h = wantPhoto && !Recording ? 1440 : sharp ? (Quality.V >= 1080 ? 1080 : 720) : OnScreen ? 720 : 360, w = h * 16 / 9; if (Tall.V) { int x = h; h = w; w = x; }
            if (Picture != null && Picture.width == w && Picture.height == h) return;
            if (Picture != null) { Cam.targetTexture = null; Picture.Release(); UnityEngine.Object.Destroy(Picture); }
            Picture = new RenderTexture(w, h, 24, RenderTextureFormat.BGRA32, RenderTextureReadWrite.sRGB) { name = "Fozzy" + Id, antiAliasing = sharp ? 2 : 1 }; Picture.Create();
            Cam.targetTexture = Picture; drew = false;
        }

        public void Photo() { wantPhoto = true; nextFrame = 0; drew = false; }
        public void ToggleRecording() { if (Recording) Stop(0); else Record(); }
        public void NextQuality() { if (!Recording) Quality.V = Quality.V >= 1080 ? 720 : 1080; }
        public void NextFps() { if (!Recording) Fps.V = Fps.V >= 60 ? 30 : 60; }
        public static string VoiceName { get { return Suite.MyVoice.V <= 0 ? "Off" : Mathf.RoundToInt(Suite.MyVoice.V * 100) + "%"; } }
        public static void NextVoice() { float v = Suite.MyVoice.V; Suite.MyVoice.V = v <= 0 ? 1f : v < 1.45f ? 1.5f : v < 1.95f ? 2f : v < 2.95f ? 3f : 0f; }

        public void Record(string name = null)
        {
            if (Recording) return;
            Directory.CreateDirectory(Folder); file = Path.Combine(Folder, (name == null ? "" : Suite.CleanFile(name) + " ") + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".mp4");
            int rate = AudioSettings.outputSampleRate; if (rate != 44100 && rate != 48000) rate = 0;
            if (tap == null) { var ear = UnityEngine.Object.FindFirstObjectByType<AudioListener>(); if (ear != null) tap = ear.gameObject.AddComponent<AudioTap>(); }
            if (tap == null) rate = 0;
            wantPhoto = false; sharpUntil = Time.unscaledTime + 1.5f; Resize();
            writer = new Mp4Writer(file, Picture.width, Picture.height, Fps.V, rate); started = Now; nextFrame = 0; drew = false; slot = drawnSlot = -1;
            if (rate != 0) { tap.Begin(writer, started); mic.Begin(); }
            Message = "Recording";
        }

        public void Stop(int waitMs)
        {
            if (writer == null) return;
            var w = writer; mic.Poll(w.AddVoice, Now - started); mic.End(); writer = null; sharpUntil = Time.unscaledTime + 1.5f; if (tap != null) tap.End(); Message = "Saving...";
            LastFile = file; if (waitMs > 0) { w.Close(waitMs); return; }
            w.Close(0); closing = w; closingName = Path.GetFileName(file);
        }

        // Call once a frame after the camera has been placed. idleFps 0 means nobody is looking at it.
        public void Tick(int idleFps)
        {
            if (closing != null && closing.Finished)
            {
                Message = closing.Error == null ? "Saved " + closingName : "Video failed: " + closing.Error;
                if (closing.Error == null) Suite.Log.LogInfo("Video saved: " + closingName + ", " + closing.Written + " frames, " + closing.Dropped + " skipped"); else Suite.Log.LogError("Video: " + closing.Error);
                Suite.Say(Message, closing.Error == null ? Ui.Green : Ui.Red); closing = null;
            }
            if (writer != null && writer.Error != null) Stop(0);
            if (OnScreen && Time.unscaledTime - tookAt > 1f && CheckerLink.CameraLive) OnScreen = false;
            if (Recording) mic.Poll(writer.AddVoice, Now - started);
            if (drew) { drew = false; if (Recording) GrabVideo(); if (wantPhoto) { wantPhoto = false; GrabPhoto(); } }
            Resize();
            int fps = Recording ? Fps.V : OnScreen ? Mathf.Max(30, Fps.V) : idleFps; float now = Time.unscaledTime;
            bool draw = wantPhoto || fps > 0 && now >= nextFrame;
            if (Recording) { long due = (long)((Now - started) * fps); draw = due > slot; if (draw) slot = drawnSlot = due; }
            if (draw && fps > 0) nextFrame = Mathf.Max(nextFrame + 1f / fps, now);
            Cam.enabled = draw; drew = draw;
        }
        public void Off() { if (Recording) Stop(0); OnScreen = false; Cam.enabled = false; drew = wantPhoto = false; }

        void GrabVideo()
        {
            var w = writer; long at = drawnSlot;
            AsyncGPUReadback.Request(Picture, 0, r =>
            {
                if (r.hasError || w.Finished) return;
                var data = r.GetData<byte>(); if (data.Length != w.FrameBytes) return;
                var b = w.Rent(); if (b == null) return;
                data.CopyTo(b); w.AddFrame(b, at);
            });
        }

        void GrabPhoto()
        {
            int w = Picture.width, h = Picture.height; Directory.CreateDirectory(Folder); PhotoTaken = true; screen.Flash = 1f;
            string path = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff") + ".png"); Message = "Saving photo...";
            AsyncGPUReadback.Request(Picture, 0, r =>
            {
                if (r.hasError) { Message = "Photo failed"; Suite.Say("Photo failed", Ui.Red); return; }
                var b = r.GetData<byte>().ToArray();
                Suite.Background("Photo", () =>
                {
                    for (int i = 3; i < b.Length; i += 4) b[i] = 255;
                    File.WriteAllBytes(path, ImageConversion.EncodeArrayToPNG(b, UnityEngine.Experimental.Rendering.GraphicsFormat.B8G8R8A8_SRGB, (uint)w, (uint)h));
                    Suite.Main(() => { LastFile = path; Message = "Saved " + Path.GetFileName(path); Suite.Say("Photo saved", Ui.Green); });
                });
            });
        }
    }

    internal sealed class EyeScreen : MonoBehaviour
    {
        public Eye Eye; public float Flash;

        void OnGUI()
        {
            GUI.depth = 40; if (Event.current.type != EventType.Repaint || !Eye.OnScreen || Eye.Picture == null) return;
            var all = new Rect(0, 0, Screen.width, Screen.height); bool tall = Eye.Tall.V;
            if (tall) Desk.Fill(all, Color.black);
            GUI.color = Color.white; GUI.DrawTexture(all, Eye.Picture, tall ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop, false);
            if (Eye.Over != null) GUI.DrawTexture(all, Eye.Over, ScaleMode.StretchToFill, true);
            if (Flash > 0) { Desk.Fill(all, new Color(1, 1, 1, Flash * 0.7f)); Flash = Mathf.MoveTowards(Flash, 0, Time.unscaledDeltaTime * 3f); }
            if (Eye.Recording) { float k = Screen.height / 900f; var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1)); float w = Screen.width / k; if (Time.unscaledTime % 1f < 0.6f) Desk.Round(new Rect(w - 110, 867, 14, 14), Desk.Red, 7); Desk.Shadow(new Rect(w - 90, 858, 74, 32), Eye.Clock, 20, 1, Color.white); GUI.matrix = old; }
        }
    }

    internal enum Shot { Held, Selfie, GoPro, First, Third, Follow, Track, Spectate, Free, Drone, Orbit, Director, Fixed }

    // Who the camera films: a player in the room or a ghost from a replay.
    internal struct Subject { public Transform Head; public float Size; public bool Self; public string Name; }

    internal sealed class Shots
    {
        public static readonly string[] Names = { "In your hand", "Selfie stick", "GoPro", "First person", "Third person", "Follow", "Player tracking", "Spectate", "Freecam", "FPV drone", "Orbit", "Auto director", "Saved spot" };
        public static readonly string[] Mounts = { "Head", "Chest", "Left hand", "Right hand" };
        public readonly Opt<float> Fov, Smooth, Distance, Side, High, Back, Fly, LookSpeed, StickSpeed, OrbitSpeed, Near, DroneSpeed, DroneTurn, DroneTilt, GoProFov;
        public readonly Opt<bool> Level, Flip, DroneLevel, Sticks; public readonly Opt<string> Mount;
        public Shot Mode; public Func<Subject> Who; public Transform Hand; public bool Active = true;
        public Vector3 FreePos; public float Yaw, Pitch; float yawA, yawB, pitchA, pitchB; Vector3 flyA, flyB;
        readonly Smoother glide = new Smoother(); bool snap = true; float shownFov, orbit, blendAt = -9f; Vector3 blendPos; Quaternion blendRot; float blendFov;
        Vector3 droneV; Quaternion droneR = Quaternion.identity; public Vector3 FixedPos; public Quaternion FixedRot = Quaternion.identity; public float FixedFov;
        public Action Director; public int CutStyle; public float Roll;
        readonly Eye eye;

        public Shots(string at, Eye e)
        {
            eye = e; Fov = new Opt<float>(at + "fov", 80); Smooth = new Opt<float>(at + "smooth", 4); Distance = new Opt<float>(at + "distance", 1.8f); Side = new Opt<float>(at + "side", 0); High = new Opt<float>(at + "height", 0.6f); Back = new Opt<float>(at + "back", 2.2f);
            Fly = new Opt<float>(at + "fly", 3); LookSpeed = new Opt<float>(at + "mouse", 1); StickSpeed = new Opt<float>(at + "stick", 1); OrbitSpeed = new Opt<float>(at + "orbit", 20); Near = new Opt<float>(at + "near", 0.05f);
            DroneSpeed = new Opt<float>(at + "drone.power", 1); DroneTurn = new Opt<float>(at + "drone.rate", 1); DroneTilt = new Opt<float>(at + "drone.tilt", 20); GoProFov = new Opt<float>(at + "gopro.fov", 110);
            Level = new Opt<bool>(at + "level", false); Flip = new Opt<bool>(at + "flip", false); DroneLevel = new Opt<bool>(at + "drone.level", true); Sticks = new Opt<bool>(at + "vrsticks", true); Mount = new Opt<string>(at + "gopro.mount", "Head");
        }

        public void Use(Shot s)
        {
            var t = eye.Cam.transform;
            if (s != Mode) { blendPos = t.position; blendRot = t.rotation; blendFov = shownFov; blendAt = Time.unscaledTime; }
            if (s == Shot.Free || s == Shot.Track) { FreePos = t.position; Yaw = yawA = yawB = t.eulerAngles.y; Pitch = pitchA = pitchB = Mathf.DeltaAngle(0, t.eulerAngles.x); flyA = flyB = Vector3.zero; }
            if (s == Shot.Drone) { FreePos = t.position; droneR = Quaternion.Euler(0, t.eulerAngles.y, 0); droneV = Vector3.zero; }
            if (s == Shot.Orbit) { var h = Who().Head; if (h != null) { var g = t.position - h.position; orbit = Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg; } }
            Mode = s; snap = s != Shot.Follow && s != Shot.Free;
        }
        public void Snap() { snap = true; }
        public void Place(Vector3 p, Quaternion r) { FreePos = p; Yaw = yawA = yawB = r.eulerAngles.y; Pitch = pitchA = pitchB = Mathf.DeltaAngle(0, r.eulerAngles.x); flyA = flyB = Vector3.zero; droneR = Quaternion.Euler(0, Yaw, 0); droneV = Vector3.zero; }
        public void Look(Vector2 by) { Yaw += by.x * 0.15f * LookSpeed.V; Pitch += by.y * 0.15f * LookSpeed.V; }

        static float Axis(Key plus, Key minus) { return (Suite.Held(plus) ? 1 : 0) - (Suite.Held(minus) ? 1 : 0); }

        void FlyTick(float dt)
        {
            float speed = Fly.V; Vector3 go = Vector3.zero; Vector2 look = Vector2.zero;
            if (Active)
            {
                go = new Vector3(Axis(Key.D, Key.A), Axis(Key.E, Key.Q), Axis(Key.W, Key.S)); look = new Vector2(Axis(Key.RightArrow, Key.LeftArrow), Axis(Key.UpArrow, Key.DownArrow)); if (Suite.Held(Key.LeftShift)) speed *= 3f;
                var mouse = Mouse.current; if (mouse != null && !Desk.Busy && (mouse.rightButton.isPressed || mouse.leftButton.isPressed)) { var d = mouse.delta.ReadValue(); Yaw += d.x * 0.15f * LookSpeed.V; Pitch -= d.y * 0.15f * LookSpeed.V; }
                var pad = Gamepad.current; if (pad != null) { var a = pad.leftStick.ReadValue(); go += new Vector3(a.x, pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue(), a.y); look += pad.rightStick.ReadValue() * StickSpeed.V; if (pad.leftStickButton.isPressed) speed *= 3f; }
                if (Sticks.V) { Vector2 vr = ControllerInputPoller.instance.leftControllerPrimary2DAxis; if (vr.magnitude > 0.2f) go += new Vector3(vr.x, 0, vr.y); }
            }
            Yaw += look.x * 90f * dt; Pitch = Mathf.Clamp(Pitch - look.y * 90f * dt, -89f, 89f);
            float turn = 1f - Mathf.Exp(-2f * dt / 0.3f), move = 1f - Mathf.Exp(-2f * dt / 0.5f);
            yawA = Mathf.Lerp(yawA, Yaw, turn); yawB = Mathf.Lerp(yawB, yawA, turn); pitchA = Mathf.Lerp(pitchA, Pitch, turn); pitchB = Mathf.Lerp(pitchB, pitchA, turn);
            flyA = Vector3.Lerp(flyA, Quaternion.Euler(pitchB, yawB, 0) * Vector3.ClampMagnitude(go, 1f) * speed, move); var was = flyB; flyB = Vector3.Lerp(flyB, flyA, move); FreePos += (was + flyB) * 0.5f * dt;
        }

        // A small quadcopter: it only pushes along its own up, so it has to lean to go anywhere.
        void DroneTick(float dt)
        {
            float lift = 0, yaw = 0, pitch = 0, roll = 0;
            if (Active)
            {
                lift = Axis(Key.W, Key.S); yaw = Axis(Key.D, Key.A); pitch = Axis(Key.UpArrow, Key.DownArrow); roll = Axis(Key.RightArrow, Key.LeftArrow);
                var pad = Gamepad.current; if (pad != null) { var a = pad.leftStick.ReadValue(); var b = pad.rightStick.ReadValue(); lift += a.y; yaw += a.x; pitch += b.y; roll += b.x; }
                if (Sticks.V) { Vector2 a = ControllerInputPoller.instance.leftControllerPrimary2DAxis, b = ControllerInputPoller.instance.rightControllerPrimary2DAxis; if (a.magnitude > 0.15f) { lift += a.y; yaw += a.x; } if (b.magnitude > 0.15f) { pitch += b.y; roll += b.x; } }
            }
            lift = Mathf.Clamp(lift, -1, 1); yaw = Mathf.Clamp(yaw, -1, 1); pitch = Mathf.Clamp(pitch, -1, 1); roll = Mathf.Clamp(roll, -1, 1);
            float rate = 160f * DroneTurn.V * dt;
            if (DroneLevel.V)
            {
                float heading = Quaternion.LookRotation(Vector3.ProjectOnPlane(droneR * Vector3.forward, Vector3.up).normalized + Vector3.forward * 0.0001f).eulerAngles.y + yaw * rate;
                droneR = Quaternion.Slerp(droneR, Quaternion.Euler(pitch * 38f, heading, -roll * 38f), 1f - Mathf.Exp(-6f * dt));
            }
            else droneR = droneR * Quaternion.Euler(pitch * rate, yaw * rate, -roll * rate);
            float power = 9.81f + lift * 11f * DroneSpeed.V; Vector3 up = droneR * Vector3.up;
            if (DroneLevel.V) power /= Mathf.Max(0.5f, up.y);
            droneV += (up * power + Vector3.down * 9.81f) * dt; droneV *= Mathf.Exp(-0.9f * dt);
            Vector3 to = FreePos + droneV * dt; RaycastHit hit; Vector3 way = to - FreePos;
            if (way.sqrMagnitude > 0 && Physics.SphereCast(FreePos, 0.08f, way.normalized, out hit, way.magnitude + 0.02f, GorillaLocomotion.GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) { droneV = Vector3.Reflect(droneV, hit.normal) * 0.35f; to = FreePos + hit.normal * 0.01f; }
            FreePos = to;
        }

        static Quaternion LookAt(Vector3 a, Vector3 b) { return Quaternion.LookRotation(b - a + Vector3.up * 0.001f); }
        static Vector3 Clear(Vector3 a, Vector3 b) { RaycastHit w; return Physics.Linecast(a, b, out w, GorillaLocomotion.GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? Vector3.Lerp(a, w.point, 0.85f) : b; }

        public void Tick()
        {
            var who = Who(); var cam = eye.Cam; float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); Vector3 pos = cam.transform.position; Quaternion rot = cam.transform.rotation; float fov = Fov.V; bool chase = false, self = true;
            if (who.Head == null) { var h = Camera.main.transform; who = new Subject { Head = h, Size = People.Me.scaleFactor, Self = true, Name = "You" }; }
            var head = who.Head; float s = who.Size; Vector3 facing = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized; if (facing.sqrMagnitude < 0.5f) facing = Vector3.forward;
            switch (Mode)
            {
                case Shot.Held: if (Hand != null) { pos = Hand.position; rot = Hand.rotation * (Flip.V ? Quaternion.identity : Quaternion.Euler(0, 180, 0)); } break;
                case Shot.Selfie: if (Hand != null) { pos = Hand.position; rot = LookAt(pos, Camera.main.transform.position); } break;
                case Shot.GoPro:
                    fov = GoProFov.V; var rig = People.Me;
                    if (Mount.V == "Chest") { var body = Quaternion.Euler(0, Camera.main.transform.eulerAngles.y, 0); pos = Camera.main.transform.position + body * new Vector3(0, -0.24f, 0.17f) * s; rot = Quaternion.Euler(4, body.eulerAngles.y, 0); }
                    else if (Mount.V == "Left hand" || Mount.V == "Right hand") { bool left = Mount.V == "Left hand"; var hand = GorillaLocomotion.GTPlayer.Instance.GetControllerTransform(left); pos = hand.position + hand.up * 0.09f * s; rot = hand.rotation; }
                    else { pos = Camera.main.transform.position + Camera.main.transform.up * 0.11f * s + Camera.main.transform.forward * 0.13f * s; rot = Camera.main.transform.rotation; }
                    if (Flip.V) rot *= Quaternion.Euler(0, 180, 0);
                    break;
                case Shot.First: if (who.Self) { pos = Camera.main.transform.position; rot = Camera.main.transform.rotation; self = false; } else { pos = head.position + head.forward * 0.16f * s; rot = head.rotation; } break;
                case Shot.Third: pos = Clear(head.position, head.position + (facing * (Flip.V ? 1f : -1f) + Vector3.up * 0.27f) * Distance.V * s); chase = true; break;
                case Shot.Follow: var gap = cam.transform.position - head.position; gap.y = 0; if (gap.sqrMagnitude < 0.01f || gap.sqrMagnitude > 900f) gap = -facing; pos = Clear(head.position, head.position + gap.normalized * Mathf.Clamp(gap.magnitude, 0.9f * Distance.V * s, 1.4f * Distance.V * s) + Vector3.up * 0.5f * s); chase = true; break;
                case Shot.Track: FlyTick(dt); pos = FreePos; rot = LookAt(pos, head.position); break;
                case Shot.Spectate: pos = Clear(head.position, head.position + Quaternion.LookRotation(facing) * new Vector3(Side.V, High.V, -Back.V) * s); chase = true; break;
                case Shot.Free: FlyTick(dt); pos = FreePos; rot = Quaternion.Euler(pitchB, yawB, Roll); break;
                case Shot.Drone: DroneTick(dt); pos = FreePos; rot = droneR * Quaternion.Euler(-DroneTilt.V, 0, 0); break;
                case Shot.Orbit: orbit += OrbitSpeed.V * dt; pos = Clear(head.position, head.position + (Quaternion.Euler(0, orbit, 0) * Vector3.forward * Distance.V * 1.3f + Vector3.up * 0.55f) * s); chase = true; break;
                case Shot.Director:
                    orbit += 14f * dt; var from = CutStyle == 0 ? facing * -2.1f + Vector3.up * 0.65f : CutStyle == 1 ? Quaternion.Euler(0, orbit, 0) * Vector3.forward * 2.6f + Vector3.up * 0.9f : facing * 1.6f + Vector3.Cross(Vector3.up, facing) * 0.7f + Vector3.up * 0.1f;
                    pos = Clear(head.position, head.position + from * s); chase = true; break;
                case Shot.Fixed: pos = FixedPos; rot = FixedRot; if (FixedFov > 1) fov = FixedFov; break;
            }
            if (chase) rot = LookAt(pos, head.position);
            if (Level.V && !chase && Mode != Shot.Drone && Mode != Shot.Free) { var ahead = rot * Vector3.forward; rot = Quaternion.Slerp(rot, Quaternion.LookRotation(ahead), Mathf.InverseLerp(0.95f, 0.8f, Mathf.Abs(ahead.y))); }
            bool direct = Mode == Shot.Free || Mode == Shot.Drone || Mode == Shot.Fixed; float wait = direct ? 0 : Smoother.Seconds(Mathf.Clamp(Smooth.V, 0, 10));
            Vector3 about = chase ? head.position : Mode == Shot.Held || Mode == Shot.Selfie || Mode == Shot.GoPro ? Camera.main.transform.position : Vector3.zero;
            glide.Move(pos, about, chase ? 2 : about != Vector3.zero ? 1 : 0, wait, dt, snap || wait <= 0); Vector3 at = Mode == Shot.First || Mode == Shot.GoPro ? pos : glide.Position; if (chase) rot = LookAt(at, glide.Subject);
            glide.Turn(rot, chase ? wait * 0.25f : wait, dt, snap || wait <= 0); snap = false; Quaternion turn = glide.Rotation;
            shownFov = shownFov < 1f ? fov : Mathf.Lerp(shownFov, fov, 1f - Mathf.Exp(-7f * dt));
            float part = (Time.unscaledTime - blendAt) / 0.7f; float lens = shownFov;
            if (part < 1f && Mode != Shot.Director && (blendPos - at).sqrMagnitude < 225f) { part = part * part * (3f - 2f * part); at = Vector3.Lerp(blendPos, at, part); turn = Quaternion.Slerp(blendRot, turn, part); }
            cam.fieldOfView = Mathf.Clamp(lens, 5f, 150f); cam.nearClipPlane = Mathf.Clamp(Near.V, 0.01f, 3f); cam.cullingMask = People.Mask(self); cam.transform.SetPositionAndRotation(at, turn);
        }
    }

    // Picks who is worth watching: movement, crowding and fresh tags.
    internal sealed class AutoDirector
    {
        public VRRig Star; float cutAt; public readonly Opt<float> Cut; public Func<VRRig, float> Extra;
        public AutoDirector(string at) { Cut = new Opt<float>(at + "cut", 6f); }
        public bool Tick(Shots shots)
        {
            var all = People.All; bool gone = !People.Here(Star); if (!gone && Time.unscaledTime < cutAt) return false;
            VRRig best = null; float top = -99;
            foreach (var r in all)
            {
                float near = 30; foreach (var o in all) if (o != r) near = Mathf.Min(near, Vector3.Distance(o.transform.position, r.transform.position));
                float score = People.Speed(r) + 6f / (near + 0.7f) + UnityEngine.Random.value * 2f - (r == Star ? 3f : 0f) + (Extra == null ? 0 : Extra(r)); if (score > top) { top = score; best = r; }
            }
            Star = best; shots.CutStyle = (shots.CutStyle + 1) % 3; cutAt = Time.unscaledTime + Cut.V * UnityEngine.Random.Range(0.75f, 1.25f); shots.Snap(); return true;
        }
        public void Reset() { Star = null; cutAt = 0; }
    }
}
