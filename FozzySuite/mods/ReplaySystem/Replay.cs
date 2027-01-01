using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.replaysystem", "Fozzy Replay System", Suite.Version)]
    public sealed class ReplaySystemPlugin : BaseUnityPlugin { void Awake() { new ReplayMod().Attach(this, Logger); } }

    internal sealed class ReplayMod : SuiteMod
    {
        protected override string Id { get { return "replay"; } }
        protected override string Title { get { return "Replay"; } }
        protected override string Icon { get { return "film"; } }
        protected override int Order { get { return 5; } }
        protected override string[] Tabs { get { return new[] { "Record", "film", "Library", "layers", "Playback", "play", "Cameras", "camera", "Export", "download" }; } }

        internal readonly Recorder3 Rec = new Recorder3(); internal Player Play; internal Project Edit; internal string Name = ""; internal Eye Eye; Shots shots; internal bool Free = true, Dirty, Loading, Exporting; internal int Now; internal Project.Key Sel; internal Project.Cut SelCut;
        readonly List<string> undo = new List<string>(), redo = new List<string>(); float autoAt; LineRenderer path; string pathFor; TimelineView view; string shotFor; bool oldLoop;
        internal readonly Opt<bool> HideMe = new Opt<bool>("replay.hideme", true), ShowPath = new Opt<bool>("replay.path", true), AutoSave = new Opt<bool>("replay.autosave", true); readonly Opt<string> last = new Opt<string>("replay.last", "");

        // Your own live gorilla is left out of this one camera only, right before it draws.
        readonly List<Renderer> hidden = new List<Renderer>(); Renderer[] mine = new Renderer[0]; float nextMine;
        void Before(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam)
        {
            if (hidden.Count > 0) Back(); if (Eye == null || cam != Eye.Cam || !HideMe.V || Play == null) return; if (Time.unscaledTime > nextMine) { nextMine = Time.unscaledTime + 1; mine = People.Me.GetComponentsInChildren<Renderer>(false); }
            foreach (var r in mine) if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }
        void Back() { foreach (var r in hidden) if (r != null) r.forceRenderingOff = false; hidden.Clear(); }
        protected override void Ready()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Before; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += (c, cam) => { if (hidden.Count > 0) Back(); };
            Eye = new Eye("Replay"); shots = new Shots("replay.cam.", Eye); shots.Who = Film; Tags.Listen("com.fozzy.replaysystem"); Rec.Saved = f => { Library.Changed(); }; view = Run.gameObject.AddComponent<TimelineView>(); view.Mod = this;
            var go = new GameObject("FozzyCameraPath"); UnityEngine.Object.DontDestroyOnLoad(go); path = go.AddComponent<LineRenderer>(); path.sharedMaterial = new Material(Ui.Solid) { color = Ui.Accent }; path.widthMultiplier = 0.025f; path.enabled = false; path.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Library.Recover(); var bar = Bus.Get<Dictionary<string, object[]>>("deck.bar"); if (bar == null) Bus.Set("deck.bar", bar = new Dictionary<string, object[]>()); bar["replay"] = new object[] { (Func<string>)(() => "REPLAY"), (Func<bool>)(() => Rec.On), (Action)(() => Show(true)) };
        }
        Player.Ghost Ghost(int id) { if (Play == null) return null; var g = Play.Ghosts.Find(x => x.A.Id == id); return g ?? (Play.Ghosts.Count > 0 ? Play.Ghosts.Find(x => x.A.Self) ?? Play.Ghosts[0] : null); }
        Subject Film() { var g = Edit == null || Edit.Angles.Count == 0 ? null : Ghost(Edit.Angles[Edit.AngleAt(Play.T, Now)].Actor); return g == null ? new Subject() : new Subject { Head = g.Body.Head, Size = g.Body.Root.transform.localScale.x, Self = false, Name = g.A.Name }; }

        // Recording
        internal void ToggleRecord()
        {
            if (Rec.On) { string f = Rec.End(); last.V = Path.GetFileNameWithoutExtension(f); return; }
            if (new DriveInfo(Path.GetPathRoot(Library.Folder)).AvailableFreeSpace < 500000000L) { Suite.Say("Less than 500 MB free on this drive", Ui.Red); return; }
            Rec.Begin(Path.Combine(Library.Folder, Library.Free() + ".fozpart")); Suite.Say("Recording a replay", Ui.Green);
        }

        // Opening and saving
        internal void Open(string name, bool unsaved)
        {
            if (Loading) return; Close(); Loading = true; string f = Library.Tape(name), e = unsaved ? Library.Auto(name) : Library.Edit(name);
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                Tape t = null; string bad = null, text = null; try { t = Tape.Load(f); if (File.Exists(e)) text = File.ReadAllText(e); } catch (Exception x) { bad = x.Message; }
                Suite.Main(() =>
                {
                    Loading = false; if (t == null) { Suite.Say("Could not open it\n" + Suite.Safe(bad, 60), Ui.Red); return; }
                    Edit = new Project(); if (text != null) try { Edit.Read(text); } catch (Exception x) { Suite.Log.LogError("Project: " + x.Message); Suite.Say("Its camera work could not be read.\nThe recording is fine", Ui.Yellow); Edit = new Project(); }
                    bool fresh = Edit.Length <= 0; Edit.Length = t.Length; Edit.Players = t.Actors.Count; if (Edit.Out <= 0 || Edit.Out > t.Length) Edit.Out = t.Length; if (Edit.Angles.Count == 0) { Edit.Angles.Add(new Project.Angle { Name = "Camera 1", Kind = "Path" }); Edit.Angles.Add(new Project.Angle { Name = "Follow", Kind = "Follow", Actor = t.Actors[0].Id }); }
                    Name = name; Play = new Player(t); undo.Clear(); redo.Clear(); Sel = null; SelCut = null; Now = 0; Free = true; Dirty = unsaved; view.Reset(); var g = Ghost(-1); if (g != null) { var h = g.Body.Head; var at = h.position - h.forward * 2 + Vector3.up; Eye.Cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(h.position - at)); } shots.Use(Shot.Free);
                    if (fresh) { Write(false); } Suite.Say(t.Cut ? "Opened. The end was cut off, the rest is fine" : "Opened " + name, Ui.Green);
                });
            });
        }
        internal void Write(bool say) { if (Edit == null) return; Suite.Write(Library.Edit(Name), Edit.Text()); if (File.Exists(Library.Auto(Name))) File.Delete(Library.Auto(Name)); Dirty = false; Library.Changed(); if (say) Suite.Say("Project saved", Ui.Green); }
        internal void Close() { if (Exporting) StopExport("Export stopped"); if (Edit != null && Dirty) Suite.Write(Library.Auto(Name), Edit.Text()); if (Play != null) Play.Close(); if (Edit != null) Library.Changed(); Play = null; Edit = null; Name = ""; Dirty = false; path.enabled = false; Sel = null; SelCut = null; }
        internal void Show(bool on) { if (on) { Desk.Open = "replay"; Eye.OnScreen = true; if (Play == null) Library.Changed(); } else { if (Desk.Open == "replay") Desk.Open = ""; if (!Exporting) Eye.OnScreen = false; } }

        // Editing. Every change goes through here so it can be undone.
        internal void Remember() { undo.Add(Edit.Text()); if (undo.Count > 100) undo.RemoveAt(0); redo.Clear(); Dirty = true; pathFor = null; }
        internal void Do(Action a) { if (Edit == null) return; Remember(); a(); Edit.Sort(); Now = Mathf.Clamp(Now, 0, Edit.Angles.Count - 1); pathFor = null; }
        void Swap(List<string> from, List<string> to, string none) { if (Edit == null) return; if (from.Count == 0) { Suite.Say(none); return; } to.Add(Edit.Text()); Edit.Read(from[from.Count - 1]); from.RemoveAt(from.Count - 1); Sel = null; SelCut = null; Now = Mathf.Clamp(Now, 0, Edit.Angles.Count - 1); Dirty = true; pathFor = null; }
        internal void Undo() { Swap(undo, redo, "Nothing to undo"); } internal void Redo() { Swap(redo, undo, "Nothing to redo"); }
        internal bool CanUndo { get { return undo.Count > 0; } } internal bool CanRedo { get { return redo.Count > 0; } }
        internal void AddKey(Vector3 p, Quaternion r, float fov)
        {
            if (Edit == null) return; Do(() => { var a = Edit.Angles[Now]; if (a.Kind != "Path") { a = Edit.Angles.Find(x => x.Kind == "Path"); if (a == null) Edit.Angles.Add(a = new Project.Angle { Name = "Camera " + (Edit.Angles.Count + 1) }); Now = Edit.Angles.IndexOf(a); } var k = a.Keys.Find(x => Mathf.Abs(x.T - Play.T) < 0.02f); if (k == null) a.Keys.Add(k = new Project.Key { T = Play.T }); k.P = p; k.R = r; k.Fov = fov; Sel = k; SelCut = null; }); Suite.Say("Keyframe " + Edit.Angles[Now].Keys.Count + " on " + Edit.Angles[Now].Name, Ui.Green);
        }
        internal void KeyHere() { AddKey(Eye.Cam.transform.position, Eye.Cam.transform.rotation, Eye.Cam.fieldOfView); }
        internal void DropSelected() { if (Sel != null) { var k = Sel; Do(() => { foreach (var a in Edit.Angles) a.Keys.Remove(k); }); Sel = null; } else if (SelCut != null) { var c = SelCut; Do(() => Edit.Cuts.Remove(c)); SelCut = null; } }
        internal void AddCut() { if (Edit == null) return; Do(() => { if (Edit.Cuts.Count == 0 && Play.T > 0.05f) Edit.Cuts.Add(new Project.Cut { T = 0, Angle = Now == 0 && Edit.Angles.Count > 1 ? 1 : 0 }); var c = Edit.Cuts.Find(x => Mathf.Abs(x.T - Play.T) < 0.02f); if (c == null) Edit.Cuts.Add(c = new Project.Cut { T = Play.T }); c.Angle = Now; SelCut = c; Sel = null; }); }
        internal void AddAngle() { Do(() => { Edit.Angles.Add(new Project.Angle { Name = "Camera " + (Edit.Angles.Count + 1) }); Now = Edit.Angles.Count - 1; }); }
        internal void DropAngle(int i) { if (Edit.Angles.Count < 2) { Suite.Say("A project needs one camera", Ui.Yellow); return; } Do(() => { Edit.Angles.RemoveAt(i); Edit.Cuts.RemoveAll(c => c.Angle == i); foreach (var c in Edit.Cuts) if (c.Angle > i) c.Angle--; }); Sel = null; SelCut = null; }
        internal string ActorName(int id) { var g = Ghost(id); return g == null ? "Nobody" : g.A.Name; }
        internal void NextActor(Project.Angle a) { if (Play.Ghosts.Count == 0) return; int i = Play.Ghosts.FindIndex(g => g.A.Id == a.Actor); int to = Play.Ghosts[(i + 1) % Play.Ghosts.Count].A.Id; Do(() => a.Actor = to); }
        internal void View(bool free) { if (Play == null) return; if (free && !Free) { shots.Place(Eye.Cam.transform.position, Eye.Cam.transform.rotation); shots.Mode = Shot.Fixed; shots.Use(Shot.Free); } Free = free; shotFor = null; }
        internal void Step(int frames) { if (Play == null) return; Play.Playing = false; Play.Seek(Play.T + frames / 30f); }
        internal void Toggle() { if (Play == null) return; if (!Play.Playing && Play.T >= Play.Tape.Length - 0.01f) Play.Seek(0); Play.Playing = !Play.Playing; }

        internal void Export()
        {
            if (Play == null) { Suite.Say("Open a replay first", Ui.Yellow); return; } if (Exporting) { StopExport("Export stopped"); return; } if (Edit.Out - Edit.In < 0.2f) { Suite.Say("The part to export is too short", Ui.Yellow); return; }
            bool any = Edit.Cuts.Count > 0 || Edit.Angles[Now].Kind != "Path" || Edit.Angles[Now].Keys.Count > 0; if (!any) { Suite.Say("Add a keyframe first, or pick a follow camera", Ui.Yellow); return; }
            Exporting = true; View(false); oldLoop = Play.Loop; Play.Loop = false; Play.Seek(Edit.In); Play.Playing = true; Eye.Record(Name); Suite.Say("Exporting, this takes " + Referee((Edit.Out - Edit.In) / Mathf.Max(0.1f, Play.Speed)));
        }
        void StopExport(string say) { Exporting = false; Play.Playing = false; Play.Loop = oldLoop; if (Eye.Recording) Eye.Stop(0); if (Desk.Open != "replay") Eye.OnScreen = false; Suite.Say(say, Ui.Green); }
        internal static string Referee(float s) { int n = Mathf.Max(0, (int)s); return n / 60 + ":" + (n % 60).ToString("00"); }

        protected override void Tick()
        {
            Rec.Tick(); if (Personal.Pressed("replay.reckey")) ToggleRecord(); if (Personal.Pressed("replay.key")) Show(Desk.Open != "replay"); if (Desk.Open != "replay" && Eye.OnScreen && !Exporting && !watch) Eye.OnScreen = false; if (watch && !Eye.OnScreen) watch = false;
            if (Play == null) { path.enabled = false; Eye.Tick(0); return; }
            if (Desk.Open == "replay") Keys(); foreach (var g in Play.Ghosts) if (g.Voice != null) g.Voice.spatialBlend = Eye.OnScreen || Exporting ? 0 : 1;
            Play.Viewer = Eye.OnScreen ? Eye.Cam.transform : null; Play.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f)); if (Exporting && (Play.T >= Edit.Out || !Play.Playing)) StopExport("Export finished, saving the video");
            if (Dirty && AutoSave.V && Time.unscaledTime > autoAt) { autoAt = Time.unscaledTime + 10; Suite.Write(Library.Auto(Name), Edit.Text()); }
            if (Eye.OnScreen || Exporting) Shoot(); Paths(); Eye.Tick(0);
        }
        bool watch;
        void Shoot()
        {
            shots.Active = !Suite.Typing && Eye.OnScreen; if (Free && !Exporting) { shots.Tick(); }
            else
            {
                int n = Edit.AngleAt(Play.T, Now); var a = Edit.Angles[n]; Vector3 p; Quaternion r; float fov;
                if (a.Kind == "Path") { shotFor = null; if (Project.At(a, Play.T, out p, out r, out fov)) { Eye.Cam.transform.SetPositionAndRotation(p, r); Eye.Cam.fieldOfView = fov; } }
                else { string id = n + a.Kind + a.Actor; if (shotFor != id) { shotFor = id; shots.Mode = a.Kind == "First" ? Shot.First : a.Kind == "Third" ? Shot.Third : a.Kind == "Orbit" ? Shot.Orbit : Shot.Spectate; shots.Snap(); } shots.Tick(); }
            }
            Eye.Cam.cullingMask = People.Mask(true);
        }
        void Paths()
        {
            bool on = ShowPath.V && Free && !Exporting && Edit.Angles[Now].Kind == "Path" && Edit.Angles[Now].Keys.Count > 1; path.enabled = on; if (!on) return; string id = Now + "|" + undo.Count + "|" + redo.Count; if (pathFor == id) return; pathFor = id;
            var a = Edit.Angles[Now]; float from = a.Keys[0].T, to = a.Keys[a.Keys.Count - 1].T; int n = Mathf.Clamp((a.Keys.Count - 1) * 20, 20, 1000); path.positionCount = n; for (int i = 0; i < n; i++) { Vector3 p; Quaternion r; float f; Project.At(a, Mathf.Lerp(from, to, i / (n - 1f)), out p, out r, out f); path.SetPosition(i, p); }
        }
        void Keys()
        {
            var k = Keyboard.current; if (k == null || Suite.Typing) return; if (k.ctrlKey.isPressed) { if (k.zKey.wasPressedThisFrame) { if (k.shiftKey.isPressed) Redo(); else Undo(); } if (k.yKey.wasPressedThisFrame) Redo(); if (k.sKey.wasPressedThisFrame) Write(true); return; }
            if (k.spaceKey.wasPressedThisFrame) Toggle(); if (k.commaKey.wasPressedThisFrame) Step(-1); if (k.periodKey.wasPressedThisFrame) Step(1); if (k.kKey.wasPressedThisFrame) KeyHere(); if (k.cKey.wasPressedThisFrame) AddCut(); if (k.vKey.wasPressedThisFrame) View(!Free); if (k.deleteKey.wasPressedThisFrame) DropSelected(); if (k.homeKey.wasPressedThisFrame) Play.Seek(0);
        }
        protected override void Quit() { if (Rec.On) Rec.EndNow(); if (Exporting && Eye.Recording) Eye.Stop(4000); if (Edit != null && Dirty) Suite.Write(Library.Auto(Name), Edit.Text()); }

        protected override void Draw(string page, Page p)
        {
            if (view == null) { p.Note("Getting ready", 1); return; } if (page.StartsWith("Replay:")) { Detail(p, page.Substring(7)); return; } if (page.StartsWith("Camera:")) { int n; if (Edit == null || !int.TryParse(page.Substring(7), out n) || n >= Edit.Angles.Count) { p.Go("Back", "", "Cameras"); return; } Camera1(p, n); return; }
            switch (page)
            {
                case "Record":
                    p.Note(Rec.On ? "Recording " + Referee(Rec.Time0) + ", " + (Rec.Bytes / 1048576f).ToString("0.0", Suite.Plain) + " MB" : "Records everyone you can see:\nmoves, looks and tags", 1); p.Lit(Rec.On ? "Stop recording" : "Record replay", Personal.Bind("replay.reckey"), Rec.On, ToggleRecord); if (Rec.On) p.Button("Mark this moment", "", () => { Rec.Mark("Marked moment", Ui.Yellow); Suite.Say("Marked"); }); else if (last.V.Length > 0 && File.Exists(Library.Tape(last.V))) p.Button("Watch the last one", "", () => { Open(last.V, false); Suite.Go("Playback"); });
                    p.Toggle("Record my voice", Recorder3.MyVoice); p.Toggle("Record other voices", Recorder3.OtherVoices.V, () => { Recorder3.OtherVoices.V = !Recorder3.OtherVoices.V; if (Recorder3.OtherVoices.V) Suite.Say("Ask people first.\nSome places require it by law", Ui.Yellow); }); p.Slider("Longest, minutes", Recorder3.Most, 1, 60, 1, "0"); p.Slider("Moves per second", Recorder3.Rate, 15, 60); p.Go("Library", Library.All.Count.ToString(), "Library"); break;
                case "Library": if (Loading) p.Note("Opening", 1); else if (Library.All.Count == 0) p.Note("Nothing recorded yet", 1); foreach (var e in Library.All) { string n = e.Name; p.Go(n, (n == Name ? "Open, " : e.Unsaved ? "Unsaved work, " : "") + (e.Length > 0 ? Referee(e.Length) : (e.Size / 1048576f).ToString("0.0", Suite.Plain) + " MB"), "Replay:" + n); } p.Button("Open folder", "", () => Suite.OpenFolder(Library.Folder)); p.Button("Refresh", "", Library.Changed); break;
                case "Playback":
                    if (Play == null) { p.Note(Loading ? "Opening" : "Open a replay from the library", 1); p.Go("Library", "", "Library"); break; } p.Note(Name + "\n" + Referee(Play.T) + " of " + Referee(Play.Tape.Length), 1); p.Lit(Play.Playing ? "Pause" : "Play", "", Play.Playing, Toggle); p.Slider("Time", Play.T, 0, Play.Tape.Length, Mathf.Max(0.05f, Play.Tape.Length / 400), "0.0", v => Play.Seek(v)); p.Slider("Speed", Play.Speed, 0.1f, 3, 0.1f, "0.0", v => Play.Speed = v); p.Button("One frame back", "", () => Step(-1)); p.Button("One frame forward", "", () => Step(1));
                    p.Toggle("Loop", Play.Loop, () => Play.Loop = !Play.Loop); p.Toggle("Name tags", Player.NameTags); p.Slider("Voice volume", Player.VoiceVolume, 0, 1, 0.05f, "0.00"); p.Toggle("Show on PC screen", Eye.OnScreen, () => { watch = !Eye.OnScreen; Eye.OnScreen = watch; }); p.Toggle("Freecam on PC", Free, () => View(!Free)); p.Toggle("Hide me in the picture", HideMe); p.Button("Timeline on PC", Personal.Bind("replay.key"), () => Show(true)); p.Danger("Close replay", "", Close); break;
                case "Cameras":
                    if (Play == null) { p.Note("Open a replay from the library", 1); p.Go("Library", "", "Library"); break; } p.Button("Keyframe at my head", "", () => AddKey(Camera.main.transform.position, Camera.main.transform.rotation, shots.Fov.V)); p.Button("Keyframe at PC camera", "", KeyHere); p.Button("Cut to " + Edit.Angles[Now].Name, "At " + Referee(Play.T), AddCut); for (int i = 0; i < Edit.Angles.Count; i++) p.Lit(Edit.Angles[i].Name, Edit.Angles[i].Kind + (Edit.Angles[i].Kind == "Path" ? " " + Edit.Angles[i].Keys.Count : ""), i == Now, Pick(i)); p.Button("Add camera", "", AddAngle); p.Button("Undo", undo.Count.ToString(), Undo); p.Button("Redo", redo.Count.ToString(), Redo); p.Button("Save project", Dirty ? "Unsaved" : "Saved", () => Write(true)); p.Toggle("Autosave", AutoSave); p.Toggle("Show camera path", ShowPath); p.Slider("Freecam speed", shots.Fly, 0.5f, 20, 0.5f); p.Slider("Freecam FOV", shots.Fov, 10, 140, 1, "0"); break;
                case "Export":
                    if (Play == null) { p.Note("Open a replay from the library", 1); p.Go("Library", "", "Library"); break; } p.Lit(Exporting ? "Stop export" : "Export video", Exporting ? Eye.Clock : "MP4", Exporting, Export); p.Button("Start here", Referee(Edit.In), () => Do(() => Edit.In = Mathf.Min(Play.T, Edit.Out - 0.2f))); p.Button("End here", Referee(Edit.Out), () => Do(() => Edit.Out = Mathf.Max(Play.T, Edit.In + 0.2f))); p.Button("Quality", Eye.Quality.V + "p", Eye.NextQuality); p.Button("Frame rate", Eye.Fps.V + " fps", Eye.NextFps); p.Toggle("Tall video", Eye.Tall); p.Button("Photo of this frame", "", () => { Shoot(); Eye.Photo(); }); p.Button("Open video folder", "", () => Suite.OpenFolder(Eye.Folder)); p.Button("Copy project to share", "", Share); break;
            }
        }
        Action Pick(int i) { return () => { if (Now == i) Suite.Go("Camera:" + i); Now = i; pathFor = null; }; }
        void Camera1(Page p, int n) { var a = Edit.Angles[n]; p.Heading = a.Name; p.Button("Type", a.Kind, () => Do(() => a.Kind = Project.Kinds[(Array.IndexOf(Project.Kinds, a.Kind) + 1) % Project.Kinds.Length])); p.Button("Follows", ActorName(a.Actor), () => NextActor(a)); p.Ask("Rename", a.Name, "Camera name", a.Name, s => Do(() => a.Name = Suite.Safe(s, 18))); for (int i = 0; i < a.Keys.Count; i++) { var k = a.Keys[i]; p.Lit("Key " + (i + 1) + " at " + k.T.ToString("0.0", Suite.Plain), k.Ease, k == Sel, () => { if (Sel == k) Do(() => k.Ease = Project.Eases[(Array.IndexOf(Project.Eases, k.Ease) + 1) % 3]); Sel = k; SelCut = null; Play.Seek(k.T); }); } if (Sel != null) p.Danger("Delete selected key", "", DropSelected); p.Danger("Delete camera", "", () => { DropAngle(n); Suite.Go("Cameras"); }); p.Go("Back", "", "Cameras"); }
        void Detail(Page p, string n)
        {
            if (n.EndsWith("?")) { n = n.TrimEnd('?'); p.Heading = "Delete it?"; p.Note(n + "\nThis can not be undone", 1); p.Danger("Yes, delete it", "", () => { if (Name == n) Close(); Library.Delete(n); Suite.Go("Library"); }); p.Go("No, keep it", "", "Replay:" + n); return; }
            var e = Library.All.Find(x => x.Name == n); if (e == null) { p.Note("That replay is gone", 1); p.Go("Back", "", "Library"); return; } p.Heading = n; p.Note(e.Made.ToString("d MMM HH:mm") + ", " + (e.Size / 1048576f).ToString("0.0", Suite.Plain) + " MB" + (e.Players > 0 ? ", " + e.Players + " players" : ""), 1);
            p.Button("Open", "", () => { Open(n, false); Suite.Go("Playback"); }); if (e.Unsaved) p.Button("Open unsaved work", "Autosave", () => { Open(n, true); Suite.Go("Playback"); }); p.Ask("Rename", "", "New name", n, s => { s = Suite.CleanFile(s); if (s == n) return; if (Name == n) Close(); Library.Rename(n, s); Suite.Go("Library"); }); p.Go("Delete", "", "Replay:" + n + "?"); p.Go("Back", "", "Library");
        }
        void Share() { if (Dirty) Write(false); string to = Path.Combine(Suite.Dir("shared"), Name); Directory.CreateDirectory(to); foreach (var f in new[] { Library.Tape(Name), Library.Edit(Name) }) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); Suite.OpenFolder(to); Suite.Say("Copied. Put both files in the replays\nfolder of another PC to open it there", Ui.Green); }
#if SELFTEST
        internal override void Test(string w)
        {
            if (w == "rec") ToggleRecord(); else if (w == "open") Open(last.V, false); else if (w == "auto") Open(last.V, true); else if (w == "show") Show(true); else if (w == "hide") Show(false); else if (w == "play") Toggle(); else if (w == "export") Export(); else if (w == "undo") Undo(); else if (w == "redo") Redo(); else if (w == "cut") AddCut(); else if (w == "save") Write(true); else if (w == "close") Close(); else if (w == "angle1") Now = 1; else if (w == "camera") View(false); else if (w == "free") View(true);
            else if (w.StartsWith("seek")) Play.Seek(float.Parse(w.Substring(4), Suite.Plain)); else if (w.StartsWith("key")) { float a = float.Parse(w.Substring(3), Suite.Plain); var h = Ghost(-1).Body.Head.position; var at = h + Quaternion.Euler(0, a, 0) * Vector3.forward * 2 + Vector3.up * 0.6f; AddKey(at, Quaternion.LookRotation(h - at), 70); }
            else if (w == "wiggle") { var r = People.Me; Run.StartCoroutine(Wiggle(r)); } else if (w == "crash") { var f = Rec.Path; File.Copy(f, Path.Combine(Library.Folder, "crash test.fozpart"), true); }
            else if (w == "recover") Library.Recover(); else if (w.StartsWith("drag")) view.TestDrag(w.Substring(4)); else if (w == "clean") { Close(); foreach (var e in new List<Library.Entry>(Library.All)) Library.Delete(e.Name); }
            else if (w == "state") Suite.Log.LogInfo("TEST replay lib " + Library.All.Count + " play " + (Play == null ? "none" : Play.T.ToString("0.00") + "/" + Play.Tape.Length.ToString("0.00") + " ghosts " + Play.Ghosts.Count + " pieces " + (Play.Ghosts.Count > 0 ? Play.Ghosts[0].Body.Pieces : 0) + " poses " + Play.Tape.Actors[0].Poses.Count + " bones " + Play.Tape.Actors[0].Bones.Length + " looks " + Play.Tape.Actors[0].Looks.Count + " voice " + Play.Tape.Actors[0].Voice.Count + " marks " + Play.Tape.Marks.Count + " cut " + Play.Tape.Cut + " keys " + Edit.Angles[0].Keys.Count + (Edit.Angles[0].Keys.Count > 0 ? " first at " + Edit.Angles[0].Keys[0].T.ToString("0.00") : "") + " cuts " + Edit.Cuts.Count + " undo " + undo.Count + " redo " + redo.Count + " dirty " + Dirty) + " hand error " + Error().ToString("0.0000"));
        }
        System.Collections.IEnumerator Wiggle(VRRig r) { var t = GorillaLocomotion.GTPlayer.Instance.transform; var p = t.position; for (float s = 0; s < 6; s += Time.deltaTime) { t.position = p + new Vector3(Mathf.Sin(s) * 0.6f, Mathf.Abs(Mathf.Sin(s * 2)) * 0.3f, 0); yield return null; } t.position = p; }
        float Error() { if (Play == null || Play.Ghosts.Count == 0) return -1; var g = Play.Ghosts[0]; var a = Figure.Own; float e = 0; int n = 0; for (int i = 1; i < g.Body.Nodes.Length; i++) { e += Vector3.Distance(g.Body.Nodes[i].localPosition, a.Nodes[i].localPosition); n++; } return e / n; }
#endif
    }

    // The timeline on the PC screen.
    internal sealed class TimelineView : MonoBehaviour
    {
        public ReplayMod Mod; float a, b = 1; string drag = ""; Project.Key key; Project.Cut cut; bool remembered; Action pending; float scroll; Rect lane;
        public void Reset() { a = 0; b = Mathf.Max(0.5f, Mod.Play.Tape.Length); }
        float X(float t) { return lane.x + (t - a) / (b - a) * lane.width; } float T(float x) { return Mathf.Clamp(a + (x - lane.x) / lane.width * (b - a), 0, Mod.Play.Tape.Length); }
        void Later(Action x) { pending = x; }
        void Update() { if (pending == null) return; var p = pending; pending = null; Bus.Set("ask", Bus.Get<Action<string, string, bool, Action<string>>>("deck.ask")); try { p(); } catch (Exception e) { Suite.Log.LogError("Timeline: " + e); Suite.Say("That did not work\n" + Suite.Safe(e.Message, 60), Ui.Red); } }

        void OnGUI()
        {
            GUI.depth = 0; if (Event.current.type != EventType.Repaint || Mod == null || Desk.Open != "replay") return; Desk.Read(); Cursor.visible = true; if (Suite.Typing) { Desk.Down = false; }
            var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(Desk.K, Desk.K, 1)); bool over = drag.Length > 0; if (!Desk.Held) { if (drag.Length > 0 && (key != null || cut != null)) Mod.Edit.Sort(); drag = ""; key = null; cut = null; remembered = false; }
            if (Mod.Play == null || Mod.Edit == null) over |= Shelf(); else { over |= Panel(); over |= Side(); } Desk.Busy = over; GUI.matrix = old; GUI.color = Color.white;
        }
        bool Shelf()
        {
            var r = new Rect(Desk.Wide / 2 - 330, 90, 660, Desk.Tall - 180); Desk.Round(r, Desk.Back, 14); Desk.Say(new Rect(r.x + 20, r.y + 10, 300, 34), "REPLAY LIBRARY", 20, -1, Color.white); if (Desk.Button(new Rect(r.xMax - 48, r.y + 12, 34, 30), "X", false)) Later(() => Mod.Show(false)); if (Desk.Button(new Rect(r.xMax - 210, r.y + 12, 154, 30), Mod.Rec.On ? "STOP " + ReplayMod.Referee(Mod.Rec.Time0) : "RECORD", Mod.Rec.On, 13, Mod.Rec.On ? Desk.Red : (Color?)null)) Later(Mod.ToggleRecord);
            var l = Library.All; if (Mod.Loading) Desk.Say(new Rect(r.x, r.y + 60, r.width, 40), "Opening", 16, 0, Desk.Dim); else if (l.Count == 0) Desk.Say(new Rect(r.x, r.y + 60, r.width, 40), "Nothing recorded yet. Press RECORD and play", 16, 0, Desk.Dim); if (Desk.Over(r) && Desk.Scroll != 0) { scroll = Mathf.Clamp(scroll - Mathf.Sign(Desk.Scroll) * 2, 0, Mathf.Max(0, l.Count - 5)); Desk.Scroll = 0; }
            float y = r.y + 58; for (int i = (int)scroll; i < l.Count && y < r.yMax - 56; i++) { var e = l[i]; var row = new Rect(r.x + 14, y, r.width - 28, 48); Desk.Round(row, Desk.Over(row) ? new Color(0.21f, 0.21f, 0.25f) : Desk.Raised, 9); Desk.Say(new Rect(row.x + 14, row.y + 4, 400, 24), e.Name, 15, -1, Color.white); Desk.Say(new Rect(row.x + 14, row.y + 26, 400, 16), e.Made.ToString("d MMM HH:mm") + "   " + (e.Length > 0 ? ReplayMod.Referee(e.Length) + "   " : "") + (e.Size / 1048576f).ToString("0.0", Suite.Plain) + " MB" + (e.Players > 0 ? "   " + e.Players + " players" : ""), 11, -1, Desk.Dim); string n = e.Name; if (e.Unsaved && Desk.Button(new Rect(row.xMax - 236, row.y + 9, 130, 30), "UNSAVED WORK", true, 12)) Later(() => Mod.Open(n, true)); if (Desk.Button(new Rect(row.xMax - 98, row.y + 9, 86, 30), "OPEN", false)) Later(() => Mod.Open(n, false)); y += 54; } return Desk.Over(r);
        }
        bool Panel()
        {
            var p = Mod.Play; var e = Mod.Edit; int shown = Mathf.Min(6, e.Angles.Count); float h = 112 + shown * 26; var r = new Rect(12, Desk.Tall - h - 12, Desk.Wide - 24, h); Desk.Round(r, Desk.Back, 14); float x = r.x + 12, y = r.y + 8;
            Action<string, float, bool, Action> btn = (s, w, on, act) => { if (Desk.Button(new Rect(x, y, w, 28), s, on, 12)) Later(act); x += w + 5; };
            btn("|<", 32, false, () => p.Seek(0)); btn("<", 28, false, () => Mod.Step(-1)); btn(p.Playing ? "PAUSE" : "PLAY", 70, p.Playing, Mod.Toggle); btn(">", 28, false, () => Mod.Step(1)); btn(">|", 32, false, () => p.Seek(p.Tape.Length)); x += 6; foreach (float s in new[] { 0.25f, 0.5f, 1f, 2f }) { float v = s; btn(s.ToString("0.##", Suite.Plain) + "x", 46, Mathf.Abs(p.Speed - s) < 0.01f, () => p.Speed = v); } btn("LOOP", 52, p.Loop, () => p.Loop = !p.Loop); Desk.Say(new Rect(x + 6, y, 170, 28), Stamp(p.T) + " / " + Stamp(p.Tape.Length), 14, -1, Color.white);
            x = r.xMax - 632; btn("UNDO", 54, Mod.CanUndo, Mod.Undo); btn("REDO", 54, Mod.CanRedo, Mod.Redo); btn(Mod.Free ? "FREECAM" : "CAMERA", 84, !Mod.Free, () => Mod.View(!Mod.Free)); btn("+ KEY", 62, false, Mod.KeyHere); btn("+ CUT", 62, false, Mod.AddCut); btn(Mod.Dirty ? "SAVE *" : "SAVE", 62, false, () => Mod.Write(true)); if (Desk.Button(new Rect(x, y, 78, 28), Mod.Exporting ? "STOP" : "EXPORT", Mod.Exporting, 12, Mod.Exporting ? Desk.Red : (Color?)null)) Later(Mod.Export); x += 83; btn("LIBRARY", 76, false, () => { Mod.Close(); }); btn("X", 28, false, () => Mod.Show(false));

            lane = new Rect(r.x + 136, r.y + 44, r.width - 150, h - 54); y = lane.y; bool inside = Desk.Over(new Rect(lane.x - 6, lane.y, lane.width + 12, lane.height));
            if (inside && Desk.Scroll != 0) { float at = T(Desk.Mouse.x), k = Desk.Scroll > 0 ? 0.8f : 1.25f, w = Mathf.Clamp((b - a) * k, 0.5f, p.Tape.Length); a = Mathf.Clamp(at - (at - a) / (b - a) * w, 0, p.Tape.Length - w); b = a + w; Desk.Scroll = 0; } if (inside && Desk.Right) { float w = b - a; a = Mathf.Clamp(a - Desk.Move.x / lane.width * w, 0, p.Tape.Length - w); b = a + w; }
            if (p.Playing && (p.T > b || p.T < a)) { float w = b - a; a = Mathf.Clamp(p.T, 0, p.Tape.Length - w); b = a + w; }
            Desk.Round(new Rect(lane.x, y, lane.width, 18), new Color(0.1f, 0.1f, 0.12f), 4); float sx = Mathf.Clamp(X(e.In), lane.x, lane.xMax), ex = Mathf.Clamp(X(e.Out), lane.x, lane.xMax); Desk.Fill(new Rect(sx, y, Mathf.Max(0, ex - sx), 18), new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.3f));
            float step = 0.1f; foreach (float s in new[] { 0.1f, 0.5f, 1, 2, 5, 10, 30, 60, 120, 300, 600 }) { step = s; if (s / (b - a) * lane.width > 62) break; } for (float t = Mathf.Ceil(a / step) * step; t <= b; t += step) { Desk.Fill(new Rect(X(t), y + 12, 1, 6), Desk.Dim); Desk.Say(new Rect(X(t) + 3, y, 60, 15), step < 1 ? t.ToString("0.0", Suite.Plain) : ReplayMod.Referee(t), 10, -1, Desk.Dim); }
            var ih = new Rect(X(e.In) - 5, y, 10, 18); var oh = new Rect(X(e.Out) - 5, y, 10, 18); if (e.In >= a) Desk.Round(ih, Ui.Accent, 3); if (e.Out <= b) Desk.Round(oh, Ui.Accent, 3); if (Desk.Over(ih) && Desk.Take()) drag = "in"; else if (Desk.Over(oh) && Desk.Take()) drag = "out"; else if (Desk.Over(new Rect(lane.x, y, lane.width, 18)) && Desk.Take()) drag = "head"; y += 22;
            string tip = null; Desk.Say(new Rect(r.x + 14, y, 116, 14), "Events", 11, -1, Desk.Dim); foreach (var m in p.Tape.Marks) if (m.T >= a && m.T <= b) { var q = new Rect(X(m.T) - 3, y, 6, 13); Desk.Round(q, m.Color, 2); if (Desk.Over(q)) { tip = m.Text; if (Desk.Take()) { float t = m.T; Later(() => p.Seek(t)); } } } y += 17;
            Desk.Say(new Rect(r.x + 14, y, 116, 16), "Cuts", 11, -1, Desk.Dim); for (int i = 0; i < e.Cuts.Count; i++) { var c = e.Cuts[i]; float from = Mathf.Max(lane.x, X(c.T)), to = Mathf.Min(lane.xMax, i + 1 < e.Cuts.Count ? X(e.Cuts[i + 1].T) : lane.xMax); if (to <= from) continue; var q = new Rect(from, y, to - from - 2, 16); Desk.Round(q, Mod.SelCut == c ? Ui.Accent : Hue(c.Angle), 4); Desk.Say(new Rect(q.x + 6, y, q.width - 8, 16), e.Angles[c.Angle].Name, 10.5f, -1, Color.white); if (Desk.Over(new Rect(q.x, y, Mathf.Min(q.width, 60), 16)) && Desk.Take()) { drag = "cut"; cut = c; Mod.SelCut = c; Mod.Sel = null; } } y += 20;
            for (int i = 0; i < shown; i++)
            {
                int n = i; var g = e.Angles[i]; var name = new Rect(r.x + 8, y, 122, 22); if (Desk.Button(name, g.Name, Mod.Now == i, 11.5f)) Later(() => Mod.Now = n); Desk.Round(new Rect(lane.x, y + 2, lane.width, 18), new Color(0.13f, 0.13f, 0.155f), 4);
                if (g.Kind != "Path") Desk.Say(new Rect(lane.x + 10, y, 400, 22), g.Kind + " camera on " + Mod.ActorName(g.Actor), 11, -1, Desk.Dim); else { for (int k = 0; k + 1 < g.Keys.Count; k++) { float x0 = Mathf.Max(lane.x, X(g.Keys[k].T)), x1 = Mathf.Min(lane.xMax, X(g.Keys[k + 1].T)); if (x1 > x0) Desk.Fill(new Rect(x0, y + 10, x1 - x0, 2), new Color(1, 1, 1, g.Keys[k].Ease == "Hold" ? 0.08f : 0.3f)); }
                    foreach (var k in g.Keys) { if (k.T < a || k.T > b) continue; var c = new Vector2(X(k.T), y + 11); bool hit = Desk.Over(new Rect(c.x - 8, y, 16, 22)); Diamond(c, hit || Mod.Sel == k ? 8 : 6.5f, Mod.Sel == k ? Ui.Yellow : Color.white); if (hit) tip = Stamp(k.T) + "  " + k.Ease; if (hit && Desk.Take()) { drag = "key"; key = k; Mod.Sel = k; Mod.SelCut = null; Mod.Now = i; } } }
                y += 26;
            }
            if (inside && Desk.Mouse.y > lane.y + 58 && Desk.Take()) drag = "head";
            if (p.T >= a && p.T <= b) { float hx = X(p.T); Desk.Fill(new Rect(hx - 1, lane.y, 2, lane.height), Desk.Red); Desk.Round(new Rect(hx - 6, lane.y - 5, 12, 10), Desk.Red, 3); }
            if (tip != null) { float w = tip.Length * 7.2f + 20; var q = new Rect(Mathf.Clamp(Desk.Mouse.x - w / 2, 4, Desk.Wide - w - 4), Desk.Mouse.y - 34, w, 24); Desk.Round(q, Color.black, 6); Desk.Say(q, tip, 12, 0, Color.white); }
            Dragging(); return Desk.Over(r) || inside;
        }
        void Dragging()
        {
            if (drag.Length == 0 || !Desk.Held) return; float t = T(Desk.Mouse.x); if (drag == "head") { Mod.Play.Seek(t); return; } if (!remembered) { if (Mathf.Abs(Desk.Move.x) < 0.5f) return; remembered = true; Mod.Remember(); } var e = Mod.Edit; if (drag == "in") e.In = Mathf.Min(t, e.Out - 0.2f); else if (drag == "out") e.Out = Mathf.Max(t, e.In + 0.2f); else if (drag == "key") { key.T = t; e.Sort(); } else if (drag == "cut") { cut.T = t; e.Sort(); } Mod.Dirty = true;
        }
        static Color Hue(int i) { return Color.HSVToRGB((0.58f + i * 0.17f) % 1f, 0.5f, 0.5f); }
        static void Diamond(Vector2 c, float s, Color col) { var m = GUI.matrix; GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, 45), Vector3.one); Desk.Fill(new Rect(-s / 2 - 1.5f, -s / 2 - 1.5f, s + 3, s + 3), Color.black); Desk.Fill(new Rect(-s / 2, -s / 2, s, s), col); GUI.matrix = m; }
        static string Stamp(float t) { return (int)t / 60 + ":" + (t % 60).ToString("00.00", Suite.Plain); }
        bool Side()
        {
            var e = Mod.Edit; var g = e.Angles[Mathf.Clamp(Mod.Now, 0, e.Angles.Count - 1)]; bool k = Mod.Sel != null; float h = k ? 350 : Mod.SelCut != null ? 236 : 204; var r = new Rect(Desk.Wide - 232, 14, 218, h); Desk.Round(r, Desk.Back, 14); float y = r.y + 10; Action<string, string, Action> row = (l, s, act) => { var q = new Rect(r.x + 10, y, r.width - 20, 28); bool o = Desk.Over(q); Desk.Round(q, o ? new Color(0.21f, 0.21f, 0.25f) : Desk.Raised, 6); Desk.Say(new Rect(q.x + 9, y, 110, 28), l, 12.5f, -1, Color.white); Desk.Say(new Rect(q.x + 90, y, q.width - 98, 28), s, 12, 1, Desk.Dim); if (o && Desk.Take()) Later(act); y += 32; };
            Desk.Say(new Rect(r.x + 14, y, 190, 20), "CAMERA", 13, -1, Ui.Accent); y += 24; row("Name", g.Name, () => Suite.Ask("Camera name", g.Name, false, s => Mod.Do(() => g.Name = Suite.Safe(s, 18)))); row("Type", g.Kind, () => Mod.Do(() => g.Kind = Project.Kinds[(Array.IndexOf(Project.Kinds, g.Kind) + 1) % Project.Kinds.Length])); if (g.Kind != "Path") row("Follows", Mod.ActorName(g.Actor), () => Mod.NextActor(g)); else row("Show path", Mod.ShowPath.V ? "On" : "Off", () => Mod.ShowPath.V = !Mod.ShowPath.V); row("Add camera", "", Mod.AddAngle); row("Delete camera", "", () => Mod.DropAngle(Mod.Now));
            if (k) { var s = Mod.Sel; Desk.Say(new Rect(r.x + 14, y, 190, 20), "KEYFRAME AT " + Stamp(s.T), 12, -1, Ui.Yellow); y += 24; row("Movement", s.Ease, () => Mod.Do(() => s.Ease = Project.Eases[(Array.IndexOf(Project.Eases, s.Ease) + 1) % 3])); row("FOV", s.Fov.ToString("0"), () => Suite.Ask("FOV from 5 to 150", s.Fov.ToString("0"), false, v => { float f; if (float.TryParse(v, System.Globalization.NumberStyles.Float, Suite.Plain, out f)) Mod.Do(() => s.Fov = Mathf.Clamp(f, 5, 150)); })); row("Use this view", "", () => Mod.Do(() => { s.P = Mod.Eye.Cam.transform.position; s.R = Mod.Eye.Cam.transform.rotation; })); }
            if (k || Mod.SelCut != null) row("Delete " + (k ? "keyframe" : "cut"), "Del", Mod.DropSelected); return Desk.Over(r);
        }
#if SELFTEST
        // Drags the first keyframe of the first camera to the given second with the same code a real mouse uses.
        public void TestDrag(string s) { StartCoroutine(Go(float.Parse(s, Suite.Plain))); }
        System.Collections.IEnumerator Go(float to) { var k = Mod.Edit.Angles[0].Keys[0]; float y = lane.y + 22 + 17 + 20 + 11; Desk.TestMouse = new Vector2(X(k.T), y); yield return null; yield return null; Desk.TestDown = true; Desk.TestHeld = true; yield return null; for (int i = 1; i <= 10; i++) { Desk.TestMouse = new Vector2(Mathf.Lerp(X(k.T), X(to), i / 10f), y); yield return null; } yield return null; Desk.TestHeld = false; yield return null; Desk.TestMouse = null; }
#endif
    }
}
