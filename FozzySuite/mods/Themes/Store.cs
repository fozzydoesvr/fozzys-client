using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    // The mods on this PC. A mod is switched off by renaming its file, so the change counts from the next start of the game.
    internal sealed class Installed
    {
        public sealed class One { public string Path, Rel, Package = ""; public bool On; }
        public readonly List<One> All = new List<One>(); static string Root { get { return BepInEx.Paths.PluginPath; } } string applied = ""; readonly HashSet<string> atStart = new HashSet<string>();
        static string Self { get { return System.IO.Path.GetFileName(typeof(Installed).Assembly.Location); } }
        public void Ready() { Scan(); foreach (var m in All) if (m.On) atStart.Add(m.Rel); applied = Off(); Suite.Put("mods.off", applied.Length == 0 ? null : applied); }
        string Off() { var l = new List<string>(); foreach (var m in All) if (!m.On) l.Add(m.Rel); return string.Join("|", l.ToArray()); }
        public void Scan()
        {
            All.Clear(); foreach (var f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories)) { bool on = f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase), off = f.EndsWith(".dll.off", StringComparison.OrdinalIgnoreCase); if (!on && !off) continue; string rel = f.Substring(Root.Length).TrimStart('\\', '/'); if (off) rel = rel.Substring(0, rel.Length - 4); int c = rel.IndexOfAny(new[] { '\\', '/' }); string pack = c > 0 && File.Exists(System.IO.Path.Combine(Root, rel.Substring(0, c), "fozzy-install.json")) ? rel.Substring(0, c) : ""; All.Add(new One { Path = f, Rel = rel, On = on, Package = pack }); }
            All.Sort((a, b) => string.Compare(System.IO.Path.GetFileName(a.Rel), System.IO.Path.GetFileName(b.Rel), StringComparison.OrdinalIgnoreCase));
        }
        public bool Flip(One m)
        {
            if (System.IO.Path.GetFileName(m.Rel) == Self && m.On) { Suite.Say("Themes has to stay on,\nor you could not turn mods back on", Ui.Yellow); return false; } string to = m.On ? m.Path + ".off" : m.Path.Substring(0, m.Path.Length - 4);
            try { if (File.Exists(to)) { Suite.Say("There are two copies of this mod", Ui.Yellow); return false; } File.Move(m.Path, to); } catch (Exception e) { Suite.Log.LogError("Mod switch: " + e.Message); Suite.Say("Windows would not let me change it.\nClose the game and rename it by hand", Ui.Red); return false; } m.Path = to; m.On = !m.On; applied = Off(); Suite.Put("mods.off", applied.Length == 0 ? null : applied); return true;
        }
        // A profile that was loaded brings its own list of switched off mods.
        public void Tick() { string want = Suite.Get("mods.off"); if (want == applied) return; applied = want; var off = new HashSet<string>(want.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); Scan(); int n = 0; foreach (var m in All.ToArray()) if (m.On == off.Contains(m.Rel) && Flip(m)) n++; applied = Off(); Suite.Put("mods.off", applied.Length == 0 ? null : applied); if (n > 0) Suite.Say(n + (n == 1 ? " mod changes" : " mods change") + " when you restart the game", Ui.Yellow); }
        bool Waiting { get { foreach (var m in All) if (m.On != atStart.Contains(m.Rel)) return true; return false; } }
        public Dictionary<string, string> FromStore() { var d = new Dictionary<string, string>(); foreach (var f in Directory.GetDirectories(Root)) { string j = System.IO.Path.Combine(f, "fozzy-install.json"); if (File.Exists(j)) try { d[System.IO.Path.GetFileName(f)] = (string)JObject.Parse(File.ReadAllText(j))["version"] ?? "0"; } catch (Exception) { } } return d; }
        public void Draw(Page p)
        {
            p.Note(Waiting ? "Restart the game to finish the change" : "Turn mods on or off.\nIt counts from the next start", 1); foreach (var m in All) { var x = m; p.Toggle(Suite.Safe(System.IO.Path.GetFileNameWithoutExtension(m.Rel), 26), m.On, () => { if (Flip(x)) Suite.Say((x.On ? "On" : "Off") + " after a restart"); }); } foreach (var kv in FromStore()) p.Go("Remove " + Suite.Safe(kv.Key.Substring(kv.Key.IndexOf('-') + 1), 20), kv.Value, "Remove:" + kv.Key); p.Button("Look again", "", Scan); p.Button("Open mod folder", "", () => Suite.OpenFolder(Root)); p.Note(p.Text + "\nProfiles remember this list", 1);
        }
        public void RemovePage(Page p, string n) { p.Heading = "Remove it?"; p.Note(Suite.Safe(n, 40) + "\nIt goes to FozzySuite/removed, not deleted", 1); p.Danger("Yes, remove it", "", () => { Remove(n); Suite.Go("Mods"); }); p.Go("No", "", "Mods"); }
        public void Remove(string n) { n = System.IO.Path.GetFileName(n); string from = System.IO.Path.Combine(Root, n); if (n.Length == 0 || !File.Exists(System.IO.Path.Combine(from, "fozzy-install.json"))) return; try { Directory.Move(from, System.IO.Path.Combine(Suite.Dir("removed"), n + " " + DateTime.Now.ToString("yyyyMMddHHmmss"))); Suite.Say("Removed. It stops after a restart", Ui.Green); } catch (Exception e) { Suite.Log.LogError("Remove: " + e.Message); Suite.Say("It is in use. Turn it off,\nrestart, then remove it", Ui.Yellow); } Scan(); }
    }

    // The Gorilla Tag part of thunderstore.io. Nothing is downloaded until you confirm it.
    internal sealed class Store
    {
        public const string Index = "https://thunderstore.io/c/gorilla-tag/api/v1/package/";
        public sealed class One { public string Full, Name, Owner, About, Version, Url, Site; public DateTime Updated; public int Rating, Downloads; public long Size; public string[] Needs; public bool Sure; }
        public readonly List<One> All = new List<One>(); public readonly Opt<string> Search = new Opt<string>("store.search", ""), Order = new Opt<string>("store.order", "Popular"); readonly Opt<bool> recent = new Opt<bool>("store.recent", true); string state = ""; bool busy; string installing = "";
        static readonly string[] tools = { "ebkr-r2modman", "Kesomannen-GaleModManager" };
        public void Load(Action done)
        {
            if (All.Count > 0) { if (done != null) done(); return; } if (busy) return; busy = true; state = "Loading the list";
            Net.Get(Index, (text, code, bad) => { if (bad != null) { busy = false; state = "Thunderstore did not answer"; Suite.Log.LogWarning("Thunderstore: " + bad); return; } Suite.Background("Mod list", () => { List<One> l; try { l = Parse(text); } catch (Exception) { Suite.Main(() => { busy = false; state = "The list could not be read"; }); throw; } Suite.Main(() => { All.Clear(); All.AddRange(l); busy = false; state = ""; if (done != null) done(); }); }); });
        }
        static List<One> Parse(string text)
        {
            var l = new List<One>(); foreach (var t in JArray.Parse(text))
            {
                if ((bool?)t["is_deprecated"] == true || (bool?)t["has_nsfw_content"] == true || Array.IndexOf(tools, (string)t["full_name"]) >= 0) continue; bool skip = false; foreach (var c in (JArray)t["categories"] ?? new JArray()) { string s = (string)c ?? ""; if (s.IndexOf("modpack", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("tool", StringComparison.OrdinalIgnoreCase) >= 0) skip = true; } var vs = t["versions"] as JArray; if (skip || vs == null || vs.Count == 0) continue; var v = vs[0]; int all = 0; foreach (var x in vs) all += (int?)x["downloads"] ?? 0; var needs = new List<string>(); foreach (var d in (JArray)v["dependencies"] ?? new JArray()) needs.Add((string)d); if (needs.Exists(Other) || Other((string)t["full_name"])) continue; DateTime at; DateTime.TryParse(Convert.ToString(((JValue)t["date_updated"]).Value, Suite.Plain), Suite.Plain, System.Globalization.DateTimeStyles.None, out at);
                l.Add(new One { Full = (string)t["full_name"], Name = ((string)t["name"] ?? "").Replace('_', ' '), Owner = (string)t["owner"], About = (string)v["description"], Version = (string)v["version_number"], Url = (string)v["download_url"], Site = (string)t["package_url"], Rating = (int?)t["rating_score"] ?? 0, Downloads = all, Size = (long?)v["file_size"] ?? 0, Updated = at, Needs = needs.ToArray(), Sure = needs.Exists(Pack) });
            } return l;
        }
        static bool Other(string s) { return s.IndexOf("MelonLoader", StringComparison.OrdinalIgnoreCase) >= 0; } static bool Has(string file, string word) { return System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(file)).Contains(word); }
        static bool Pack(string s) { return s.IndexOf("BepInExPack", StringComparison.OrdinalIgnoreCase) >= 0 || s.StartsWith("BepInEx-BepInEx", StringComparison.OrdinalIgnoreCase); }
        public One Find(string full) { return All.Find(x => x.Full == full); }
        public List<One> Results(Installed mods) { var l = All.FindAll(x => !Pack(x.Full) && x.Size < 60000000 && (!recent.V || x.Updated > DateTime.UtcNow.AddMonths(-12)) && (Search.V.Length == 0 || (x.Name + " " + x.Owner + " " + x.About).IndexOf(Search.V, StringComparison.OrdinalIgnoreCase) >= 0)); if (Order.V == "New") l.Sort((a, b) => b.Updated.CompareTo(a.Updated)); else if (Order.V == "Name") l.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase)); else l.Sort((a, b) => b.Downloads.CompareTo(a.Downloads)); return l; }
        public List<One> Updates(Dictionary<string, string> have) { var l = new List<One>(); foreach (var kv in have) { var x = Find(kv.Key); Version a, b; if (x != null && System.Version.TryParse(x.Version, out a) && System.Version.TryParse(kv.Value, out b) && a > b) l.Add(x); } return l; }

        public void Browse(Page p, Installed mods)
        {
            if (All.Count == 0 && !busy && state.Length == 0) Load(null); p.Heading = "Get mods"; if (All.Count == 0) { p.Note(state.Length == 0 ? "Loading the list" : state, 1); p.Button("Try again", "", () => { state = ""; Load(null); }); p.Go("Back", "", "Community"); return; }
            var l = Results(mods); var have = mods.FromStore(); p.Note(l.Count + " mods on thunderstore.io", 1); p.Ask("Search", Search.V.Length == 0 ? "All" : Search.V, "Search mods", Search.V, s => Search.V = s); p.Choice("Sort", Order, "Popular", "New", "Name"); p.Toggle("Updated in the last year", recent); int n = 0; foreach (var x in l) { p.Go(Suite.Safe(x.Name, 22), have.ContainsKey(x.Full) ? "Installed" : Suite.Safe(x.Owner, 14), "Get:" + x.Full); if (++n >= 210) break; } p.Go("Back", "", "Community");
        }
        public void Detail(Page p, string full, Installed mods)
        {
            var x = Find(full); if (x == null) { p.Note("That mod is not in the list", 1); p.Go("Back", "", "Browser"); return; } string have; mods.FromStore().TryGetValue(full, out have); p.Heading = Suite.Safe(x.Name, 24); string about = Suite.Safe(x.About, 110), one = about.Length > 42 ? about.Substring(0, about.LastIndexOf(' ', 42) > 10 ? about.LastIndexOf(' ', 42) : 42) : about, two = about.Substring(one.Length).Trim(); p.Note("By " + Suite.Safe(x.Owner, 24) + ", " + x.Version + "\n" + one + (two.Length > 0 ? "\n" + Suite.Safe(two, 42) : "") + "\n" + x.Downloads.ToString("N0", Suite.Plain) + " downloads, " + x.Updated.ToString("d MMM yyyy", Suite.Plain), 2);
            if (have == x.Version) p.Button("Installed", have, null); else p.Go(have == null ? "Install" : "Update", (x.Size / 1048576f).ToString("0.0", Suite.Plain) + " MB", "Install:" + full); p.Button("Open its web page", "", () => { Uri u; if (Uri.TryCreate(x.Site, UriKind.Absolute, out u) && u.Scheme == "https") Application.OpenURL(u.AbsoluteUri); }); p.Go("Back", "", "Browser");
        }
        // Everything it needs, itself last. The loader is already here, so it is left out.
        List<One> Chain(One x, Dictionary<string, string> have, List<string> missing) { var l = new List<One>(); Add(x, l, have, missing, 0); return l; }
        void Add(One x, List<One> l, Dictionary<string, string> have, List<string> missing, int deep) { if (deep > 12 || l.Contains(x)) return; foreach (var d in x.Needs) { if (Pack(d)) continue; int c = d.LastIndexOf('-'); string full = c > 0 ? d.Substring(0, c) : d; if (have.ContainsKey(full)) continue; var n = Find(full); if (n == null) { if (Other(full)) missing.Add("another mod loader"); else if (!missing.Contains(full)) missing.Add(full); } else if (!l.Contains(n)) Add(n, l, have, missing, deep + 1); } if (!l.Contains(x)) l.Add(x); }
        public void Confirm(Page p, string full, Installed mods)
        {
            var x = Find(full); p.Heading = "Install?"; if (x == null) { p.Note("That mod is not in the list", 1); p.Go("Back", "", "Browser"); return; } if (installing.Length > 0) { p.Note(installing, 1); p.Go("Back", "", "Browser"); return; } var missing = new List<string>(); var l = Chain(x, mods.FromStore(), missing); long size = 0; string names = ""; foreach (var o in l) { size += o.Size; if (o != x) names += (names.Length > 0 ? ", " : "") + o.Name; }
            p.Note(Suite.Safe(x.Name, 24) + " by " + Suite.Safe(x.Owner, 16) + ", " + (size / 1048576f).ToString("0.0", Suite.Plain) + " MB\n" + (names.Length > 0 ? "Also installs " + Suite.Safe(names, 30) + "\n" : "") + (!x.Sure ? "It does not say which loader it is for\n" : "") + (missing.Count > 0 ? "Not found: " + Suite.Safe(string.Join(", ", missing.ToArray()), 30) + "\n" : "") + "Someone else made this. It can run\nanything on your PC. Only say yes if\nyou trust it", 3); p.Button("Yes, download and install", "", () => Install(l, mods)); p.Go("No", "", "Get:" + full);
        }
        void Install(List<One> l, Installed mods) { if (installing.Length > 0) return; Next(new Queue<One>(l), mods, l[l.Count - 1].Name); }
        void Next(Queue<One> q, Installed mods, string what)
        {
            if (q.Count == 0) { installing = ""; mods.Scan(); Suite.Say("Installed " + Suite.Safe(what, 24) + ".\nRestart the game to use it", Ui.Green); return; } var x = q.Dequeue(); installing = "Downloading " + Suite.Safe(x.Name, 24); Uri u; if (!Uri.TryCreate(x.Url, UriKind.Absolute, out u) || u.Scheme != "https" || !(u.Host == "thunderstore.io" || u.Host.EndsWith(".thunderstore.io"))) { installing = ""; Suite.Say("That download address looks wrong", Ui.Red); return; }
            Net.File(u.AbsoluteUri, (data, bad) => { if (data == null) { installing = ""; Suite.Say("The download failed\n" + Suite.Safe(bad, 40), Ui.Red); return; } if (x.Size > 0 && data.Length != x.Size) { installing = ""; Suite.Say("The download was not complete", Ui.Red); return; } Suite.Background("Install", () => { try { Unpack(data, x.Full, x.Version); } catch (Exception) { Suite.Main(() => installing = ""); throw; } Suite.Main(() => Next(q, mods, what)); }); });
        }
        // Everything goes into a folder of its own, and no file name in the zip can lead out of it.
        internal static List<string> Unpack(byte[] zip, string full, string version)
        {
            full = Path.GetFileName(full); if (full.Length < 3 || full.StartsWith(".")) throw new InvalidDataException("Bad name"); string root = Path.Combine(BepInEx.Paths.PluginPath, full), part = Path.Combine(Suite.Dir("downloads"), full); if (Directory.Exists(part)) Directory.Delete(part, true); Directory.CreateDirectory(part); var made = new List<string>(); long total = 0; bool dll = false; string safe = Path.GetFullPath(part) + Path.DirectorySeparatorChar;
            using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read)) foreach (var e in z.Entries)
            {
                string n = e.FullName.Replace('\\', '/'); if (n.EndsWith("/")) continue; if (n.StartsWith("BepInEx/", StringComparison.OrdinalIgnoreCase)) n = n.Substring(8); if (n.StartsWith("config/", StringComparison.OrdinalIgnoreCase) || n.StartsWith("patchers/", StringComparison.OrdinalIgnoreCase) || n.StartsWith("core/", StringComparison.OrdinalIgnoreCase)) { if (n.StartsWith("patchers/", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("This one changes the loader. Use a mod manager for it"); continue; } if (n.StartsWith("plugins/", StringComparison.OrdinalIgnoreCase)) n = n.Substring(8);
                string to = Path.GetFullPath(Path.Combine(part, n)); if (!to.StartsWith(safe, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The zip tries to write outside its folder"); total += e.Length; if (total > 400000000) throw new InvalidDataException("Too big"); Directory.CreateDirectory(Path.GetDirectoryName(to)); using (var a = e.Open()) using (var b = File.Create(to)) a.CopyTo(b); if (n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) dll = true; made.Add(n);
            }
            bool ours = false, melon = false; foreach (var f in made) if (f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) { string at = Path.Combine(part, f); ours |= Has(at, "BepInEx"); melon |= Has(at, "MelonLoader"); } if (melon && !ours) { Directory.Delete(part, true); throw new InvalidDataException("It is made for MelonLoader, not BepInEx"); }
            if (!dll) { Directory.Delete(part, true); throw new InvalidDataException("There is no mod inside"); } File.WriteAllText(Path.Combine(part, "fozzy-install.json"), new JObject { ["package"] = full, ["version"] = version, ["source"] = "thunderstore.io" }.ToString()); if (Directory.Exists(root)) Directory.Move(root, Path.Combine(Suite.Dir("removed"), full + " " + DateTime.Now.ToString("yyyyMMddHHmmss"))); Directory.Move(part, root); return made;
        }
    }
}
