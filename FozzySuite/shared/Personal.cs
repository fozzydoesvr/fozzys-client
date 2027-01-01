using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace Fozzy
{
    // Named copies of a group of settings, kept inside the settings file itself.
    internal sealed class Snapshots
    {
        readonly string group; readonly Func<string, bool> covers;
        public Snapshots(string g, params string[] prefixes) { group = "saved." + g + "."; covers = k => Array.Exists(prefixes, p => k.StartsWith(p)); }
        public Snapshots(string g, Func<string, bool> wanted) { group = "saved." + g + "."; covers = wanted; }
        public List<string> Names { get { var l = new List<string>(); foreach (var k in Suite.Settings.Keys) if (k.StartsWith(group)) l.Add(k.Substring(group.Length)); l.Sort(StringComparer.OrdinalIgnoreCase); return l; } }
        public bool Has(string name) { return Suite.Get(group + name).Length > 0; }
        public string Text(string name) { return Suite.Get(group + name); }
        public void Save(string name) { Suite.Put(group + name, Suite.Pick(k => covers(k) && !Suite.Private(k) && !k.StartsWith("saved.")).ToString(Newtonsoft.Json.Formatting.None)); }
        public void Put(string name, JObject data) { var o = new JObject(); foreach (var kv in data) if (covers(kv.Key) && !Suite.Private(kv.Key) && !kv.Key.StartsWith("saved.") && kv.Value.Type != JTokenType.Object && kv.Value.Type != JTokenType.Array) o[kv.Key] = (string)kv.Value; Suite.Put(group + name, o.ToString(Newtonsoft.Json.Formatting.None)); }
        // Anything the saved copy does not mention goes back to its normal value.
        public void Load(string name)
        {
            string s = Text(name); if (s.Length == 0) return; var o = JObject.Parse(s);
            foreach (var k in new List<string>(Suite.Settings.Keys)) if (covers(k) && !Suite.Private(k) && !k.StartsWith("saved.") && o[k] == null) Suite.Put(k, null);
            foreach (var kv in o) if (covers(kv.Key) && !Suite.Private(kv.Key)) Suite.Put(kv.Key, (string)kv.Value);
        }
        public void Delete(string name) { Suite.Put(group + name, null); }
        public void Rename(string a, string b) { if (a == b || b.Length == 0) return; Suite.Put(group + b, Text(a)); Delete(a); }
        public string Free(string start) { for (int i = 1; ; i++) if (!Has(start + " " + i)) return start + " " + i; }

        public void ListPage(Page p, string what, string detail)
        {
            p.Ask("Save new " + what, "Give it a name", "Name for this " + what, Free(char.ToUpperInvariant(what[0]) + what.Substring(1)), n => { n = Suite.CleanFile(n); Save(n); Suite.Say("Saved " + n, Ui.Green); });
            foreach (var n in Names) { string name = n; p.Go(name, "Open", detail + ":" + name); }
        }
        public bool DetailPage(Page p, string page, string detail, string back)
        {
            if (!page.StartsWith(detail + ":")) return false;
            string n = page.Substring(detail.Length + 1); p.Heading = n;
            p.Button("Load", "Use it now", () => { Load(n); Suite.Say("Loaded " + n, Ui.Green); });
            p.Button("Save over it", "With current settings", () => { Save(n); Suite.Say("Saved " + n, Ui.Green); });
            p.Ask("Rename", n, "New name", n, x => { x = Suite.CleanFile(x); if (Has(x) && x != n) { Suite.Say("That name is taken", Ui.Yellow); return; } Rename(n, x); Suite.Go(detail + ":" + x); });
            p.Danger("Delete", "", () => { Delete(n); Suite.Go(back); });
            p.Go("Back", "", back); return true;
        }
    }

    internal static class Net
    {
        // Runs on the game's own thread, so the answer can touch anything. error is null when it worked.
        public static void Send(string method, string url, string body, string type, Action<string, long, string> done, params string[] headers)
        {
            var r = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 20 };
            if (body != null) { r.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body)); r.SetRequestHeader("Content-Type", type ?? "application/json"); }
            for (int i = 0; i + 1 < headers.Length; i += 2) r.SetRequestHeader(headers[i], headers[i + 1]);
            r.SendWebRequest().completed += _ =>
            {
                string text = r.downloadHandler.text; long code = r.responseCode; string bad = r.result == UnityWebRequest.Result.Success ? null : r.error; r.Dispose();
                try { done(text, code, bad); } catch (Exception e) { Suite.Log.LogError("Web answer: " + e); }
            };
        }
        public static void Get(string url, Action<string, long, string> done, params string[] headers) { Send("GET", url, null, null, done, headers); }
        public static void File(string url, Action<byte[], string> done)
        {
            var r = UnityWebRequest.Get(url); r.timeout = 120;
            r.SendWebRequest().completed += _ => { var b = r.result == UnityWebRequest.Result.Success ? r.downloadHandler.data : null; string bad = b == null ? r.error : null; r.Dispose(); try { done(b, bad); } catch (Exception e) { Suite.Log.LogError("Download: " + e); } };
        }
    }

    // Settings that belong to the whole suite. Utility Menu and Custom Themes both show these pages.
    internal static class Personal
    {
        public static readonly Snapshots Profiles = new Snapshots("profile", k => !k.StartsWith("saved.") && !k.StartsWith("deck.") && !k.StartsWith("menu.last"));
        static readonly string[] themeKeys = { "theme.accent", "theme.button", "theme.body", "theme.text", "theme.style", "theme.animation", "theme.font", "theme.background", "theme.rainbow", "theme.match" };
        public static readonly string[] ThemeNames = { "Blossom", "Ocean", "Forest", "Ember", "Midnight", "Candy", "Gold", "Mono" };
        static readonly string[,] themes = { { "#E258A4", "#5662D6", "#18141E" }, { "#22B8CF", "#1D6FB8", "#0E1A26" }, { "#5FCB5A", "#2F7D4A", "#101C14" }, { "#FF7A2F", "#B53A26", "#1E1210" }, { "#8A7CFF", "#3A3F78", "#0C0D16" }, { "#FF77C8", "#8B5CF6", "#231430" }, { "#F2C14E", "#8A6420", "#1A150C" }, { "#C9CCD6", "#4A4D58", "#141519" } };

        public static void UseTheme(int i) { Ui.Match.V = false; Ui.Rainbow.V = false; Suite.Put("theme.accent", themes[i, 0]); Suite.Put("theme.button", themes[i, 1]); Suite.Put("theme.body", themes[i, 2]); Suite.Put("theme.text", "#FFFFFF"); }
        public static void ThemesPage(Page p)
        {
            p.Heading = "Themes"; if (CheckerLink.Installed) p.Toggle("Match Mod Checker", Ui.Match);
            for (int i = 0; i < ThemeNames.Length; i++) { int n = i; Color c; ColorUtility.TryParseHtmlString(themes[i, 0], out c); p.Swatch(ThemeNames[i], c, () => UseTheme(n)); }
        }
        public static string SlotName(int i) { return Suite.Get("themeslot.name." + i, "Custom " + (i + 1)); }
        public static bool SlotUsed(int i) { return Suite.Get("themeslot.data." + i).Length > 0; }
        public static void SaveSlot(int i) { var o = new JObject(); foreach (var k in themeKeys) o[k] = Suite.Get(k); Suite.Put("themeslot.data." + i, o.ToString(Newtonsoft.Json.Formatting.None)); Suite.Say("Saved as " + SlotName(i), Ui.Green); }
        public static void LoadSlot(int i) { string s = Suite.Get("themeslot.data." + i); if (s.Length == 0) { Suite.Say("Nothing saved there yet", Ui.Yellow); return; } var o = JObject.Parse(s); foreach (var k in themeKeys) { string v = (string)o[k]; Suite.Put(k, string.IsNullOrEmpty(v) ? null : v); } if (Suite.Get("theme.match").Length == 0) Ui.Match.V = false; }
        public static void SlotsPage(Page p)
        {
            p.Heading = "My 3 themes"; p.Note("Save the look you have now into a slot", 1);
            for (int i = 0; i < 3; i++) { int n = i; p.Lit(SlotName(i), SlotUsed(i) ? "Use" : "Empty", false, () => LoadSlot(n)); }
            for (int i = 0; i < 3; i++) { int n = i; p.Button("Save to " + SlotName(i), SlotUsed(i) ? "Replace" : "", () => SaveSlot(n)); }
            for (int i = 0; i < 3; i++) { int n = i; p.Ask("Rename " + SlotName(i), "", "Name for this theme", SlotName(i), s => { if (s.Length > 0) Suite.Put("themeslot.name." + n, Suite.Safe(s, 16)); }); }
        }
        public static void ColorPage(Page p, string key, string title)
        {
            p.Heading = title; Color c = Ui.Parse(Suite.Get(key), key == "theme.accent" ? Ui.Accent : key == "theme.button" ? Ui.Button : key == "theme.body" ? Ui.Body : Color.white);
            Action<Color> put = x => { Ui.Match.V = false; Suite.Put(key, Ui.Hex(x)); };
            p.Swatch(Ui.Hex(c), c, null);
            p.Slider("Red", c.r * 255, 0, 255, 5, "0", v => { c.r = v / 255f; put(c); }); p.Slider("Green", c.g * 255, 0, 255, 5, "0", v => { c.g = v / 255f; put(c); }); p.Slider("Blue", c.b * 255, 0, 255, 5, "0", v => { c.b = v / 255f; put(c); });
            p.Ask("Type a color code", Ui.Hex(c), "Color like FF8800", Ui.Hex(c).Substring(1), s => { Color x; if (ColorUtility.TryParseHtmlString("#" + s.TrimStart('#'), out x)) put(x); else Suite.Say("Use six letters or numbers, like FF8800", Ui.Yellow); });
        }
        public static void ProfilesPage(Page p)
        {
            p.Heading = "Profiles"; string now = Suite.Get("menu.profile"); if (now.Length > 0) p.Note("Last used: " + now, 1);
            Profiles.ListPage(p, "profile", "Profile");
        }

        sealed class Bound { public string Title, Start; }
        static readonly Dictionary<string, Bound> binds = new Dictionary<string, Bound>
        {
            { "menu.deckkey", new Bound { Title = "Desktop window", Start = "F1" } }, { "replay.key", new Bound { Title = "Replay editor", Start = "F2" } }, { "cast.key.live", new Bound { Title = "Casting on or off", Start = "F3" } }, { "cast.key.hud", new Bound { Title = "Hide overlays", Start = "F8" } },
            { "replay.reckey", new Bound { Title = "Record replay", Start = "F9" } }, { "cast.key.record", new Bound { Title = "Record video", Start = "F10" } }, { "cast.key.photo", new Bound { Title = "Take photo", Start = "F11" } }, { "cast.key.next", new Bound { Title = "Next player", Start = "PageDown" } }, { "cast.key.prev", new Bound { Title = "Previous player", Start = "PageUp" } }, { "sound.stopkey", new Bound { Title = "Stop all sounds", Start = "End" } }
        };
        public static void Add(string key, string title, string start) { binds[key] = new Bound { Title = title, Start = start }; }
        public static string Bind(string key) { Bound b; return Suite.Get(key, binds.TryGetValue(key, out b) ? b.Start : "None"); }
        public static bool Pressed(string key) { return Suite.Pressed(Suite.KeyOf(Bind(key), Key.None)); }
        static string catching; static int since;
        public static void Row(Page p, string key) { p.Lit(binds[key].Title, catching == key ? "Press a key" : Bind(key), catching == key, () => { catching = catching == key ? null : key; since = Time.frameCount; }); }
        public static void InputPage(Page p)
        {
            p.Heading = "Keys and buttons"; p.Button("Menu button", Host.MenuButton.V, () => Suite.Go("Menu")); foreach (var k in binds.Keys) Row(p, k);
            p.Button("Reset all keys", "", () => { foreach (var k in binds.Keys) Suite.Put(k, null); });
        }
        public static void CatchTick()
        {
            if (catching == null || Time.frameCount <= since) return; var b = Keyboard.current; if (b == null) return;
            foreach (var k in b.allKeys) if (k != null && k.wasPressedThisFrame)
            {
                string put = k.keyCode == Key.Escape ? "None" : k.keyCode.ToString(), clash = null;
                if (put != "None") foreach (var kv in binds) if (kv.Key != catching && Bind(kv.Key) == put) clash = kv.Value.Title;
                if (put == "Tab" && CheckerLink.Installed) clash = "the Mod Checker camera";
                if (clash != null) Suite.Say(put + " is already used for\n" + clash, Ui.Yellow); else Suite.Put(catching, put);
                catching = null; return;
            }
        }
    }
}
