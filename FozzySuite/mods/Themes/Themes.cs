using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.themes", "Fozzy Custom Themes", Suite.Version)]
    public sealed class ThemesPlugin : BaseUnityPlugin { void Awake() { new ThemesMod().Attach(this, Logger); } }

    internal sealed class ThemesMod : SuiteMod
    {
        protected override string Id { get { return "themes"; } }
        protected override string Title { get { return "Themes"; } }
        protected override string Icon { get { return "palette"; } }
        protected override int Order { get { return 7; } }
        protected override string[] Tabs { get { return new[] { "Themes", "star", "Colors", "palette", "Style", "layers", "Profiles", "save", "Community", "cloud", "Mods", "gear" }; } }
        readonly Installed mods = new Installed(); readonly Store store = new Store(); readonly Opt<string> presetList = new Opt<string>("community.presets", ""), repo = new Opt<string>("update.repo", ""); readonly Opt<bool> check = new Opt<bool>("update.auto", true); readonly List<JObject> shared = new List<JObject>(); string sharedState = "", updateState = "Not checked yet", updatePage = "";

        protected override void Ready() { mods.Ready(); if (check.V) Run.StartCoroutine(Later()); }
        System.Collections.IEnumerator Later() { yield return new WaitForSecondsRealtime(12); CheckUpdates(false); }
        protected override void Tick() { mods.Tick(); }

        // Only asks the internet when there is something to ask about.
        void CheckUpdates(bool say)
        {
            if (mods.FromStore().Count > 0) store.Load(() => { int n = store.Updates(mods.FromStore()).Count; if (n > 0) Suite.Say(n == 1 ? "1 mod has an update" : n + " mods have updates", Ui.Yellow); else if (say) Suite.Say("Your community mods are up to date", Ui.Green); });
            string r = repo.V.Trim(); if (!System.Text.RegularExpressions.Regex.IsMatch(r, @"^[\w.-]+/[\w.-]+$")) { updateState = "No update page set for Fozzy mods"; if (say && mods.FromStore().Count == 0) Suite.Say(updateState, Ui.Yellow); return; }
            updateState = "Checking"; Net.Get("https://api.github.com/repos/" + r + "/releases/latest", (text, code, bad) => { if (bad != null) { updateState = code == 404 ? "No release found there" : "Could not check"; if (say) Suite.Say(updateState, Ui.Yellow); return; } var o = JObject.Parse(text); string tag = ((string)o["tag_name"] ?? "").TrimStart('v', 'V'); Version a, b; if (!Version.TryParse(tag, out a) || !Version.TryParse(Suite.Version, out b)) { updateState = "Newest is " + Suite.Safe(tag, 14); return; } updatePage = "https://github.com/" + r + "/releases/latest"; updateState = a > b ? "Version " + a + " is out" : "Up to date"; if (a > b || say) Suite.Say("Fozzy mods: " + updateState, a > b ? Ui.Yellow : Ui.Green); }, "User-Agent", "mod-update-check", "Accept", "application/vnd.github+json");
        }
        void LoadShared()
        {
            Uri u; if (!Uri.TryCreate(presetList.V, UriKind.Absolute, out u) || u.Scheme != "https") { sharedState = "Set an https address first"; return; } sharedState = "Loading"; shared.Clear();
            Net.Get(u.AbsoluteUri, (text, code, bad) => { if (bad != null) { sharedState = "Could not load it"; return; } try { var t = JToken.Parse(text); var l = t as JArray ?? t["presets"] as JArray; if (l == null) throw new FormatException("no list"); foreach (var x in l) { var o = x as JObject; if (o != null && shared.Count < 200 && (o["values"] is JObject || o["code"] != null)) shared.Add(o); } sharedState = shared.Count + " presets"; } catch (Exception e) { sharedState = "That address has no preset list"; Suite.Log.LogWarning("Presets: " + e.Message); } });
        }
        void UseShared(string text) { try { int n = Looks.Use(Looks.Decode(text)); Looks.Changed(); Looks.On.V = true; Suite.Say(Bus.Mods.Exists(m => (string)m["id"] == "gtfx") ? "Preset on, " + n + " settings" : "Saved, but GTFX Shaders is not installed", Ui.Green); } catch (Exception e) { Suite.Log.LogWarning("Preset: " + e.Message); Suite.Say("That preset could not be read", Ui.Red); } }

        static string Exports { get { return Suite.Dir("exports"); } }
        void Export() { string f = Path.Combine(Exports, "Fozzy settings " + DateTime.Now.ToString("yyyy-MM-dd HHmmss") + ".json"); Suite.Write(f, new JObject { ["type"] = "fozzy-settings", ["version"] = Suite.Version, ["settings"] = Suite.Pick(k => !Suite.Private(k)) }.ToString()); Suite.Say("Saved in the exports folder.\nPasswords and keys are left out", Ui.Green); }
        void Import(string f)
        {
            JObject o; try { o = JObject.Parse(File.ReadAllText(f)); if ((string)o["type"] != "fozzy-settings" || !(o["settings"] is JObject)) throw new FormatException("not a settings file"); } catch (Exception e) { Suite.Log.LogWarning("Import: " + e.Message); Suite.Say("That is not a Fozzy settings file", Ui.Red); return; }
            Suite.Write(Path.Combine(Exports, "Before import.json"), new JObject { ["type"] = "fozzy-settings", ["version"] = Suite.Version, ["settings"] = Suite.Pick(k => !Suite.Private(k)) }.ToString()); int n = 0; foreach (var k in new List<string>(Suite.Settings.Keys)) if (!Suite.Private(k)) Suite.Put(k, null); foreach (var kv in (JObject)o["settings"]) if (!Suite.Private(kv.Key) && kv.Value is JValue) { Suite.Put(kv.Key, Convert.ToString(((JValue)kv.Value).Value, Suite.Plain)); n++; } Suite.Say("Imported " + n + " settings.\nYour old ones are in Before import", Ui.Green);
        }

        protected override void Draw(string page, Page p)
        {
            if (Personal.Profiles.DetailPage(p, page, "Profile", "Profiles")) { if (page.StartsWith("Profile:")) Suite.Put("menu.profile", page.Substring(8)); return; } if (page.StartsWith("Color:")) { string k = page.Substring(6); Personal.ColorPage(p, "theme." + k, k == "accent" ? "Accent color" : k == "button" ? "Button color" : k == "body" ? "Panel color" : "Text color"); p.Go("Back", "", "Colors"); return; }
            if (page.StartsWith("Get:")) { store.Detail(p, page.Substring(4), mods); return; } if (page.StartsWith("Install:")) { store.Confirm(p, page.Substring(8), mods); return; } if (page.StartsWith("Import:")) { string f = Path.Combine(Exports, Path.GetFileName(page.Substring(7))); p.Heading = "Import"; p.Note("This replaces all your Fozzy settings.\nA backup is made first", 1); p.Button("Yes, import it", "", () => { Import(f); Suite.Go("Files"); }); p.Go("No", "", "Files"); return; } if (page.StartsWith("Remove:")) { mods.RemovePage(p, page.Substring(7)); return; }
            switch (page)
            {
                case "Themes": Personal.ThemesPage(p); p.Go("My 3 themes", "", "My 3 themes"); break; case "My 3 themes": Personal.SlotsPage(p); p.Go("Back", "", "Themes"); break;
                case "Colors": if (CheckerLink.Installed) p.Toggle("Match Mod Checker", Ui.Match); p.Swatch("Accent color", Ui.Accent, () => Suite.Go("Color:accent")); p.Swatch("Button color", Ui.Button, () => Suite.Go("Color:button")); p.Swatch("Panel color", Ui.Body, () => Suite.Go("Color:body")); p.Swatch("Text color", Ui.Ink, () => Suite.Go("Color:text")); p.Toggle("Rainbow accent", Ui.Rainbow); p.Go("Save to a slot", "", "My 3 themes"); break;
                case "Style": p.Choice("Buttons", Ui.Style, Ui.Styles); p.Choice("Opening animation", Ui.Move, Ui.Moves); p.Go("Font", Ui.FontName.V.Length == 0 ? "Gorilla Tag" : Suite.Safe(Ui.FontName.V, 16), "Font"); p.Go("Background", Ui.Background.V.Length == 0 ? "None" : Suite.Safe(Ui.Background.V, 16), "Background"); p.Go("Menu position", "", "Menu position"); p.Go("Keys and buttons", "", "Keys"); p.Toggle("Click sounds", Suite.Sounds); p.Slider("Desktop window size", Desk.Size, 0.6f, 1.6f, 0.05f, "0.00"); break;
                case "Font": p.Lit("Gorilla Tag", "", Ui.FontName.V.Length == 0, () => Ui.FontName.V = ""); foreach (var f in Ui.Fonts()) { string n = f.name; p.Lit(Suite.Safe(n, 24), "", Ui.FontName.V == n, () => Ui.FontName.V = n); } p.Go("Back", "", "Style"); break;
                case "Background": p.Lit("None", "", Ui.Background.V.Length == 0, () => Ui.Background.V = ""); foreach (var f in Directory.GetFiles(Suite.Dir("backgrounds"))) { string n = Path.GetFileName(f), e = Path.GetExtension(f).ToLowerInvariant(); if (e == ".png" || e == ".jpg" || e == ".jpeg") p.Lit(Suite.Safe(n, 24), "", Ui.Background.V == n, () => Ui.Background.V = n); } p.Button("Open the folder", "PNG or JPG", () => Suite.OpenFolder(Suite.Dir("backgrounds"))); p.Go("Back", "", "Style"); break;
                case "Menu position": Host.MenuPage(p); p.Go("Back", "", "Style"); break; case "Menu": Host.MenuPage(p); break; case "Keys": Personal.InputPage(p); p.Go("Back", "", "Style"); break;
                case "Profiles": Personal.ProfilesPage(p); p.Go("Import and export", "", "Files"); break;
                case "Files": p.Note("Everything saves by itself.\nHere you can move it to another PC", 1); p.Button("Export my settings", "", Export); foreach (var f in Directory.GetFiles(Exports, "*.json")) { string n = Path.GetFileName(f); p.Go("Import " + Suite.Safe(Path.GetFileNameWithoutExtension(n), 28), "", "Import:" + n); } p.Button("Open the folder", "", () => Suite.OpenFolder(Exports)); p.Go("Back", "", "Profiles"); break;
                case "Fozzy players": Crew.Page(p, "Community"); break; case "Community": p.Go("Fozzy players here", "", "Fozzy players"); p.Go("Get mods", "Thunderstore", "Browser"); p.Go("Shader presets", "", "Presets"); p.Go("Updates", updateState.StartsWith("Version") ? "New" : "", "Updates"); break;
                case "Browser": store.Browse(p, mods); break;
                case "Presets":
                    p.Note(sharedState.Length > 0 ? sharedState : "Put .fozshader files in the folder,\nor set the web address of a list", 1); foreach (var f in Directory.GetFiles(Suite.Dir("shaders"), "*.fozshader")) { string x = f; p.Button(Suite.Safe(Path.GetFileNameWithoutExtension(f), 24), "File", () => { if (new FileInfo(x).Length < 100000) UseShared(File.ReadAllText(x)); }); } foreach (var o in shared) { var x = o; p.Button(Suite.Safe((string)o["name"] ?? "Preset", 22), Suite.Safe((string)o["author"], 14), () => UseShared(x["values"] is JObject ? x["values"].ToString() : (string)x["code"])); }
                    p.Button("Load the web list", "", LoadShared); p.Ask("Web list address", presetList.V.Length == 0 ? "Not set" : "Set", "https address of a preset list", presetList.V, s => presetList.V = s); p.Button("Open the folder", "", () => Suite.OpenFolder(Suite.Dir("shaders"))); p.Go("Back", "", "Community"); break;
                case "Updates": p.Note("Fozzy mods " + Suite.Version + "\n" + updateState, 1); p.Button("Check now", "", () => CheckUpdates(true)); p.Toggle("Check when the game starts", check); foreach (var e in store.Updates(mods.FromStore())) { string n = e.Full; p.Go("Update " + Suite.Safe(e.Name, 20), e.Version, "Install:" + n); } if (updatePage.Length > 0) p.Button("Open the download page", "", () => Application.OpenURL(updatePage)); p.Ask("Fozzy update page", repo.V.Length == 0 ? "Not set" : repo.V, "GitHub page as owner/name", repo.V, s => repo.V = s.Trim()); p.Go("Back", "", "Community"); break;
                case "Mods": mods.Draw(p); break;
            }
        }
#if SELFTEST
        internal override void Test(string w)
        {
            if (w == "store") store.Load(() => Suite.Log.LogInfo("TEST store " + store.All.Count + " mods, first " + (store.All.Count > 0 ? store.All[0].Full + " " + store.All[0].Version : ""))); else if (w.StartsWith("find ")) { store.Search.V = w.Substring(5); var l = store.Results(mods); Suite.Log.LogInfo("TEST search " + store.Search.V + " " + l.Count + (l.Count > 0 ? " first " + l[0].Full : "")); }
            else if (w.StartsWith("zip ")) { var l = Store.Unpack(File.ReadAllBytes(w.Substring(4)), "Tester-Sample", "1.0.0"); Suite.Log.LogInfo("TEST unpack " + string.Join(" | ", l.ToArray())); mods.Scan(); } else if (w == "mods") { mods.Scan(); foreach (var m in mods.All) Suite.Log.LogInfo("TEST mod " + m.Rel + " on " + m.On + " store " + m.Package); } else if (w.StartsWith("toggle ")) { mods.Scan(); var m = mods.All.Find(x => x.Rel.Contains(w.Substring(7))); if (m == null) Suite.Log.LogInfo("TEST FAIL no mod"); else mods.Flip(m); } else if (w == "remove") mods.Remove("Tester-Sample");
            else if (w == "export") Export(); else if (w == "import") { var f = Directory.GetFiles(Exports, "Fozzy settings*.json"); Import(f[f.Length - 1]); } else if (w == "profile a") Personal.Profiles.Save("A"); else if (w == "load a") Personal.Profiles.Load("A"); else if (w == "values") Suite.Log.LogInfo("TEST values accent " + Suite.Get("theme.accent") + " style " + Ui.Style.V + " off [" + Suite.Get("mods.off") + "] secret in export " + Suite.Pick(k => !Suite.Private(k)).ToString().Contains("secret.")); else if (w.StartsWith("theme ")) Personal.UseTheme(int.Parse(w.Substring(6))); else if (w.StartsWith("slot ")) { if (w[5] == 's') Personal.SaveSlot(w[6] - '0'); else Personal.LoadSlot(w[6] - '0'); }
            else if (w == "font") { var l = Ui.Fonts(); if (l.Count > 1) Ui.FontName.V = l[1].name; Suite.Log.LogInfo("TEST fonts " + l.Count + " using " + Ui.FontName.V); }
        }
#endif
    }
}
