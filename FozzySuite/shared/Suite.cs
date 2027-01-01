using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    // Every DLL carries its own copy of this kit, so any of them works alone. They find each other through one
    // dictionary that only ever holds plain .NET types, because two DLLs can not share a class of their own.
    internal static class Bus
    {
        const string Name = "fozzy.suite.v1";
        static Dictionary<string, object> all;
        public static Dictionary<string, object> All
        {
            get
            {
                if (all != null) return all;
                all = AppDomain.CurrentDomain.GetData(Name) as Dictionary<string, object>;
                if (all == null) AppDomain.CurrentDomain.SetData(Name, all = new Dictionary<string, object>());
                return all;
            }
        }
        public static T Get<T>(string key) where T : class { object o; return All.TryGetValue(key, out o) ? o as T : null; }
        public static void Set(string key, object value) { if (value == null) All.Remove(key); else All[key] = value; }
        public static bool Flag(string key) { object o; return All.TryGetValue(key, out o) && o is bool && (bool)o; }
        public static List<Dictionary<string, object>> Mods
        {
            get { var l = Get<List<Dictionary<string, object>>>("mods"); if (l == null) Set("mods", l = new List<Dictionary<string, object>>()); return l; }
        }
    }

    internal static class Suite
    {
        public const string Version = "1.0.0";
        public const int Kit = 1;
        public static ManualLogSource Log;
        public static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        public static readonly string Folder = Path.Combine(Paths.BepInExRootPath, "FozzySuite");
        static readonly string file = Path.Combine(Paths.ConfigPath, "FozzySuite.json"), secretFile = Path.Combine(Paths.ConfigPath, "FozzySuite.private.json");

        public static readonly Opt<bool> Sounds = new Opt<bool>("menu.sounds", true);
        public static readonly Opt<float> MyVoice = new Opt<float>("camera.voice", 1.5f);

        static Dictionary<string, string> cfg;
        static int[] marks;
        public static Dictionary<string, string> Settings { get { Load(); return cfg; } }
        public static int Changes { get { if (marks == null) Load(); return marks[0]; } }

        static void Load()
        {
            if (cfg != null) return;
            cfg = Bus.Get<Dictionary<string, string>>("cfg"); marks = Bus.Get<int[]>("cfgmarks");
            if (cfg != null && marks != null) return;
            cfg = new Dictionary<string, string>(); marks = new int[2];
            Read(file); Read(secretFile);
            Bus.Set("cfg", cfg); Bus.Set("cfgmarks", marks);
        }

        static void Read(string path)
        {
            foreach (string p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                try { foreach (var kv in JObject.Parse(File.ReadAllText(p))) cfg[kv.Key] = (string)kv.Value; return; }
                catch (Exception e)
                {
                    if (Log != null) Log.LogError("Settings file " + Path.GetFileName(p) + " could not be read: " + e.Message);
                    try { File.Copy(p, p + ".broken", true); } catch (Exception) { }
                }
            }
        }

        public static bool Private(string key) { return key.StartsWith("secret."); }
        public static string Get(string key, string fallback = "") { string s; return Settings.TryGetValue(key, out s) ? s : fallback; }
        public static void Put(string key, string value)
        {
            string had;
            if (Settings.TryGetValue(key, out had) ? had == value : value == null) return;
            if (value == null) cfg.Remove(key); else cfg[key] = value;
            marks[0]++; marks[1] = 1;
        }

        static float nextSave;
        public static void AutoSave(bool now)
        {
            if (marks == null || marks[1] == 0 || !now && Time.unscaledTime < nextSave) return;
            nextSave = Time.unscaledTime + 2f; marks[1] = 0;
            try { Write(file, Pick(k => !Private(k)).ToString()); Write(secretFile, Pick(Private).ToString()); }
            catch (Exception e) { marks[1] = 1; nextSave = Time.unscaledTime + 15f; Log.LogError("Settings were not saved: " + e.Message); }
        }

        public static JObject Pick(Func<string, bool> want)
        {
            var keys = new List<string>(Settings.Keys); keys.Sort(StringComparer.Ordinal);
            var o = new JObject(); foreach (var k in keys) if (want(k)) o[k] = cfg[k];
            return o;
        }

        // Written next to the old file first, so a crash half way never leaves an empty file behind.
        public static void Write(string path, string text) { Write(path, new UTF8Encoding(false).GetBytes(text)); }
        public static void Write(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string next = path + ".new";
            File.WriteAllBytes(next, data);
            if (File.Exists(path)) File.Replace(next, path, path + ".bak"); else File.Move(next, path);
        }

        public static string Dir(string name) { string d = Path.Combine(Folder, name); Directory.CreateDirectory(d); return d; }
        public static void OpenFolder(string path) { Directory.CreateDirectory(path); Application.OpenURL("file:///" + path.Replace('\\', '/')); }
        public static string CleanFile(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (sb.Length < 40 && (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ')) sb.Append(c);
            string r = sb.ToString().Trim(); return r.Length == 0 ? "untitled" : r;
        }
        // Names and chat come from other people, so nothing in them may turn into text formatting.
        public static string Safe(string s, int most = 40)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (sb.Length >= most) { sb.Append(".."); break; }
                sb.Append(c == '<' ? '(' : c == '>' ? ')' : c == '\\' ? '/' : char.IsControl(c) ? ' ' : c);
            }
            return sb.ToString();
        }

        public static void Say(string text) { Say(text, Color.white); }
        public static void Say(string text, Color c)
        {
            Log.LogInfo(text);
            var t = Bus.Get<Action<string, float[]>>("toast"); if (t != null) t(text, new[] { c.r, c.g, c.b });
        }
        public static void Go(string page) { var n = Bus.Get<Action<string>>("nav"); if (n != null) n(page); }
        public static void Ask(string title, string start, bool hidden, Action<string> done) { var a = Bus.Get<Action<string, string, bool, Action<string>>>("ask"); if (a != null) a(title, start, hidden, done); }
        public static bool Typing { get { return Bus.Flag("typing"); } }
        public static bool Pressed(UnityEngine.InputSystem.Key k)
        {
            var b = UnityEngine.InputSystem.Keyboard.current;
            return b != null && !Typing && k != UnityEngine.InputSystem.Key.None && b[k].wasPressedThisFrame;
        }
        public static bool Held(UnityEngine.InputSystem.Key k)
        {
            var b = UnityEngine.InputSystem.Keyboard.current;
            return b != null && !Typing && k != UnityEngine.InputSystem.Key.None && b[k].isPressed;
        }
        public static UnityEngine.InputSystem.Key KeyOf(string name, UnityEngine.InputSystem.Key other)
        {
            UnityEngine.InputSystem.Key k; return Enum.TryParse(name, true, out k) ? k : other;
        }

        // Work that finished on another thread and has to touch the game.
        static readonly Queue<Action> later = new Queue<Action>();
        public static void Main(Action a) { lock (later) later.Enqueue(a); }
        public static void RunLater()
        {
            while (true)
            {
                Action a; lock (later) { if (later.Count == 0) return; a = later.Dequeue(); }
                try { a(); } catch (Exception e) { Log.LogError(e); }
            }
        }
        public static void Background(string what, Action work)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { work(); } catch (Exception e) { Main(() => { Log.LogError(what + ": " + e); Say(what + " failed\n" + Safe(e.Message, 60), Ui.Red); }); } });
        }
    }

    internal sealed class Opt<T>
    {
        readonly string key; readonly T start; T value; int seen = -1;
        public Opt(string k, T d) { key = k; start = d; }
        public string Key { get { return key; } }
        public T V
        {
            get
            {
                int now = Suite.Changes;
                if (seen == now) return value;
                seen = now;
                string s = Suite.Get(key, null);
                value = start;
                if (s != null) try { value = (T)Convert.ChangeType(s, typeof(T), Suite.Plain); } catch (Exception) { }
                return value;
            }
            set { Suite.Put(key, Convert.ToString(value, Suite.Plain)); }
        }
    }

    // One screen of the menu. Rows travel between DLLs as object arrays:
    // kind, label, status, press, set, value, min, max, step, look, color, picture
    internal sealed class Page
    {
        public string Heading = "", Text = "";
        public int Slots;
        public bool Grid;
        public readonly List<object[]> Rows = new List<object[]>();
        public object[] Pack() { return new object[] { Heading, Text, Slots, Grid, Rows }; }

        public static float[] Rgb(Color c) { return new[] { c.r, c.g, c.b }; }
        void Add(string kind, string label, string status, Action press, Action<float> set, float v, float min, float max, float step, int look, Color? color, Texture pic)
        {
            Rows.Add(new object[] { kind, label, status ?? "", press, set, v, min, max, step, look, color == null ? null : Rgb(color.Value), pic });
        }
        public void Note(string text, int slots) { Text = text; Slots = slots; }
        public void Button(string label, string status, Action press) { Add("button", label, status, press, null, 0, 0, 0, 0, 0, null, null); }
        public void Danger(string label, string status, Action press) { Add("button", label, status, press, null, 0, 0, 0, 0, 3, null, null); }
        public void Lit(string label, string status, bool on, Action press) { Add("button", label, status, press, null, 0, 0, 0, 0, on ? 1 : 0, null, null); }
        public void Tile(string label, string status, Color color, Action press, Texture pic = null, bool on = false) { Add("tile", label, status, press, null, 0, 0, 0, 0, on ? 1 : 2, color, pic); }
        public void Swatch(string label, Color fill, Action press) { Add("swatch", label, "", press, null, 0, 0, 0, 0, 0, fill, null); }
        public void Toggle(string label, bool on, Action press) { Add("toggle", label, on ? "On" : "Off", press, null, on ? 1 : 0, 0, 1, 1, on ? 1 : 0, null, null); }
        public void Toggle(string label, Opt<bool> o) { Toggle(label, o.V, () => o.V = !o.V); }
        public void Slider(string label, float v, float min, float max, float step, string format, Action<float> set) { Add("slider", label, v.ToString(format, Suite.Plain), null, set, v, min, max, step, 0, null, null); }
        public void Slider(string label, Opt<float> o, float min, float max, float step, string format = "0.0") { Slider(label, o.V, min, max, step, format, v => o.V = v); }
        public void Slider(string label, Opt<int> o, int min, int max) { Slider(label, o.V, min, max, 1, "0", v => o.V = Mathf.RoundToInt(v)); }
        public void Go(string label, string status, string page) { Button(label, status, () => Suite.Go(page)); }
        public void Choice(string label, Opt<string> o, params string[] all) { Button(label, o.V, () => o.V = all[(Array.IndexOf(all, o.V) + 1) % all.Length]); }
        public void Ask(string label, string status, string title, string start, Action<string> done, bool hidden = false) { Button(label, status, () => Suite.Ask(title, start, hidden, done)); }
    }

    internal abstract class SuiteMod
    {
        protected abstract string Id { get; }
        protected abstract string Title { get; }
        protected abstract string Icon { get; }
        protected abstract int Order { get; }
        // name, icon, name, icon ...
        protected abstract string[] Tabs { get; }
        protected abstract void Draw(string page, Page p);
        protected virtual void Early() { }
        protected virtual void Ready() { }
        protected virtual void Tick() { }
        protected virtual void BeforeRender() { }
        protected virtual void Quit() { }
        protected Runner Run;

        internal void Attach(BaseUnityPlugin plugin, ManualLogSource log)
        {
#if ALLINONE
            if (Suite.Log == null) Suite.Log = BepInEx.Logging.Logger.CreateLogSource("Fozzys All In One"); var info = plugin.Info;
#else
            Suite.Log = log; var info = plugin.Info;
#endif
            var me = new Dictionary<string, object>
            {
                { "id", Id }, { "name", Title }, { "icon", Icon }, { "order", Order }, { "tabs", Tabs }, { "kit", Suite.Kit }, { "version", info.Metadata.Version.ToString() }, { "file", info.Location }, { "guid", info.Metadata.GUID },
                { "page", (Func<string, object[]>)(name => { var p = new Page { Heading = name }; Draw(name, p); return p.Pack(); }) }
            };
#if SELFTEST
            me["test"] = (Action<string>)Test;
#endif
            Bus.Mods.Add(me);
            Bus.Mods.Sort((a, b) => ((int)a["order"]).CompareTo((int)b["order"]));
            var go = new GameObject("Fozzy" + Id) { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            Run = go.AddComponent<Runner>();
            Run.Set(this, me);
            Run.Safe("Early", Early);
        }

#if SELFTEST
        internal virtual void Test(string what) { }
#endif
        internal void GameReady() { Ready(); }
        internal void Frame() { Tick(); }
        internal void Late() { BeforeRender(); }
        internal void Bye() { Quit(); }
    }

    internal sealed class Runner : MonoBehaviour
    {
        SuiteMod mod; Dictionary<string, object> me;
        readonly HashSet<string> told = new HashSet<string>();
        internal bool Up { get; private set; }
        bool failed;
        Host host;
        internal Host Host { get { return host; } }

        internal void Set(SuiteMod m, Dictionary<string, object> entry) { mod = m; me = entry; }

        internal static bool GameUp
        {
            get
            {
                return GorillaTagger.hasInstance && GorillaLocomotion.GTPlayer.hasInstance && NetworkSystem.Instance != null && ControllerInputPoller.instance != null
                    && Camera.main != null && GorillaTagger.Instance.offlineVRRig != null;
            }
        }

        void LateUpdate()
        {
            Suite.RunLater();
            if (failed || !GameUp) return;
            if (!Up)
            {
                try { Ui.Init(); mod.GameReady(); Up = true; me["ready"] = true; Suite.Log.LogInfo("Ready"); }
                catch (Exception e) { failed = true; Suite.Log.LogError("This mod could not start and is off: " + e); Bus.Mods.Remove(me); return; }
            }
            if (host == null && !Bus.All.ContainsKey("host")) Claim();
            Safe("Theme", Ui.Tick);
            if (host != null) Safe("Menu", host.Tick); Safe("Keys", Personal.CatchTick);
            Safe("Tick", mod.Frame);
        }

        // Exactly one DLL runs the menu, the settings file and the pop-ups for all of them.
        void Claim()
        {
            foreach (var m in Bus.Mods) if ((int)m["kit"] > Suite.Kit) return;
            Bus.Set("host", me["id"]);
            try { host = new Host(this); Suite.Log.LogInfo("Running the shared menu for " + Bus.Mods.Count + " mods"); }
            catch (Exception e) { host = null; failed = true; Bus.Set("host", null); Suite.Log.LogError("The shared menu could not start: " + e); }
        }

        void OnEnable() { Application.onBeforeRender += Late; }
        void OnDisable() { Application.onBeforeRender -= Late; }
        [BeforeRenderOrder(32000)]
        void Late() { if (!Up || !GameUp) return; if (host != null) Safe("Hold", host.Hold); Safe("Late", mod.Late); }
        void OnApplicationQuit() { if (Up) Safe("Quit", mod.Bye); Suite.AutoSave(true); }

        internal void Safe(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { if (told.Add(what + e.GetType().Name + (e.TargetSite == null ? "" : e.TargetSite.Name))) Suite.Log.LogError(what + " failed: " + e); }
        }
    }
}
