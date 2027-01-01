using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using GorillaNetworking;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Item = GorillaNetworking.CosmeticsController.CosmeticItem;
using Slot = GorillaNetworking.CosmeticsController.CosmeticSlots;

namespace Fozzy
{
    [BepInPlugin("com.fozzy.wardrobe", "Fozzy Wardrobe", Suite.Version)]
    public sealed class WardrobePlugin : BaseUnityPlugin { void Awake() { new WardrobeMod().Attach(this, Logger); } }

    // What you own comes only from the game's own list. This mod never adds to it and never puts on anything that is not in it.
    internal sealed class WardrobeMod : SuiteMod
    {
        protected override string Id { get { return "wardrobe"; } }
        protected override string Title { get { return "Wardrobe"; } }
        protected override string Icon { get { return "shirt"; } }
        protected override int Order { get { return 6; } }
        protected override string[] Tabs { get { return new[] { "Wearing", "shirt", "Browse", "search", "Favorites", "star", "Outfits", "save", "Color", "palette", "Custom", "folder" }; } }
        const int Outfits = 6, Swatches = 12;
        readonly Opt<bool> ownedOnly = new Opt<bool>("wardrobe.owned", true), spin = new Opt<bool>("wardrobe.spin", true); readonly Opt<string> search = new Opt<string>("wardrobe.search", ""), favorites = new Opt<string>("wardrobe.favorites", "");
        readonly HashSet<string> owned = new HashSet<string>(); int ownedCount = -1; readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>(); int budget; Figure doll; float turn; string trying; bool bodyDirty; readonly CustomShelf custom = new CustomShelf();
        static CosmeticsController Cc { get { return CosmeticsController.instance; } }
        static bool Loaded { get { return Worn.Ready; } }

        protected override void Ready() { custom.Ready(); }
        static string NameOf(Item i) { return Suite.Safe(!string.IsNullOrEmpty(i.overrideDisplayName) ? i.overrideDisplayName : !string.IsNullOrEmpty(i.displayName) ? i.displayName : i.itemName, 26); }
        void Refresh() { var l = Cc.unlockedCosmetics; if (l == null || l.Count == ownedCount) return; ownedCount = l.Count; owned.Clear(); foreach (var i in l) if (!i.isNullItem) owned.Add(i.itemName); }
        bool Owns(string item) { Refresh(); return owned.Contains(item); }
        static bool Wearing(string item) { foreach (var i in Cc.currentWornSet.items) if (!i.isNullItem && i.itemName == item) return true; return false; }
        static bool Real(Item i) { return !i.isNullItem && !string.IsNullOrEmpty(i.itemName) && i.itemName != "NOTHING" && i.itemCategory != CosmeticsController.CosmeticCategory.None && i.itemCategory != CosmeticsController.CosmeticCategory.Set && i.itemCategory != CosmeticsController.CosmeticCategory.Count; }
        static bool Get(string name, out Item i) { return Cc.allCosmeticsDict.TryGetValue(name, out i) && !i.isNullItem; }

        internal bool Wear(string name, bool left, bool finish = true)
        {
            Item i; if (!Loaded || !Get(name, out i)) return false; if (!Owns(name)) { Suite.Say("You do not own " + NameOf(i), Ui.Yellow); return false; }
            if (!Wearing(name)) Cc.ApplyCosmeticItemToSet(Cc.currentWornSet, i, left, true); if (finish) Finish(); return true;
        }
        void Off(string name, bool finish = true) { Item i; if (Get(name, out i)) Worn.Off(i); if (finish) Finish(); }
        void Finish() { Worn.Finish(); bodyDirty = true; }

        // Outfits
        string Key(int n) { return "wardrobe.outfit." + n; } JObject Outfit(int n) { string s = Suite.Get(Key(n)); return s.Length == 0 ? null : JObject.Parse(s); } string OutfitName(int n) { var o = Outfit(n); return o == null ? "Outfit " + (n + 1) : Suite.Safe((string)o["name"], 18); }
        void Save(int n) { if (!Loaded) return; var worn = new JArray(); var s = Cc.currentWornSet.items; for (int k = 0; k < s.Length; k++) if (!s[k].isNullItem && !string.IsNullOrEmpty(s[k].itemName)) worn.Add(k + ":" + s[k].itemName); var c = People.Me.playerColor; Suite.Put(Key(n), new JObject { ["name"] = OutfitName(n), ["items"] = worn, ["r"] = c.r, ["g"] = c.g, ["b"] = c.b }.ToString(Newtonsoft.Json.Formatting.None)); Suite.Say("Saved " + OutfitName(n), Ui.Green); }
        void Use(int n)
        {
            if (!Loaded) return; var o = Outfit(n); if (o == null) { Suite.Say("That outfit is empty", Ui.Yellow); return; } var want = new List<KeyValuePair<int, string>>(); int missing = 0; foreach (var x in (JArray)o["items"]) { string s = (string)x; int c = s.IndexOf(':'), k; if (c < 1 || !int.TryParse(s.Substring(0, c), out k)) continue; string item = s.Substring(c + 1); if (Owns(item)) want.Add(new KeyValuePair<int, string>(k, item)); else missing++; }
            Only(want); if (o["r"] != null) Paint(new Color((float)o["r"], (float)o["g"], (float)o["b"])); Suite.Say(missing == 0 ? "Wearing " + OutfitName(n) : "Wearing " + OutfitName(n) + "\n" + missing + " items left out, you do not own them", missing == 0 ? Ui.Green : Ui.Yellow);
        }
        void Only(List<KeyValuePair<int, string>> want) { foreach (var i in (Item[])Cc.currentWornSet.items.Clone()) if (!i.isNullItem && !want.Exists(w => w.Value == i.itemName)) Off(i.itemName, false); foreach (var w in want) Wear(w.Value, w.Key >= 0 && ((Slot)w.Key).ToString().EndsWith("Left"), false); Finish(); }
        void Move(int n, int by) { int m = n + by; if (m < 0 || m >= Outfits) return; string a = Suite.Get(Key(n)), b = Suite.Get(Key(m)); Suite.Put(Key(n), b.Length == 0 ? null : b); Suite.Put(Key(m), a.Length == 0 ? null : a); Suite.Go("Outfit:" + m); }
        // Ready-made looks built from what you already own.
        void Preset(string kind)
        {
            Refresh(); var by = new Dictionary<CosmeticsController.CosmeticCategory, List<Item>>(); var fav = Favorites(); foreach (var i in Cc.unlockedCosmetics) { if (!Real(i) || i.isHoldable || kind == "Favorites" && !fav.Contains(i.itemName)) continue; List<Item> l; if (!by.TryGetValue(i.itemCategory, out l)) by[i.itemCategory] = l = new List<Item>(); l.Add(i); }
            var want = new List<KeyValuePair<int, string>>(); if (kind != "Plain") foreach (var kv in by) { if (kind == "Surprise" && UnityEngine.Random.value < 0.45f) continue; var l = kv.Value; if (kind == "Fancy") l.Sort((a, b) => b.cost.CompareTo(a.cost)); want.Add(new KeyValuePair<int, string>(-1, l[kind == "Surprise" ? UnityEngine.Random.Range(0, l.Count) : 0].itemName)); }
            if (want.Count == 0 && kind != "Plain") { Suite.Say(kind == "Favorites" ? "No favorites that you own yet" : "Nothing owned to pick from", Ui.Yellow); return; } Only(want);
        }

        // Your color. The game saves it the same way when you change it on its computer.
        void Paint(Color c) { c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); PlayerPrefs.SetFloat("redValue", c.r); PlayerPrefs.SetFloat("greenValue", c.g); PlayerPrefs.SetFloat("blueValue", c.b); GorillaTagger.Instance.UpdateColor(c.r, c.g, c.b); PlayerPrefs.Save(); bodyDirty = true; }

        List<string> Favorites() { return new List<string>(favorites.V.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); }
        void Favorite(string n) { var l = Favorites(); if (!l.Remove(n)) l.Add(n); favorites.V = string.Join(",", l.ToArray()); }

        // The mannequin
        void Doll(bool on)
        {
            if (!on) { if (doll != null) doll.Destroy(); doll = null; trying = null; return; } if (doll != null) return; doll = new Figure("FozzyMannequin"); doll.PoseLike(People.Me); var me = People.Me.transform; var cam = Camera.main.transform; var f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized; if (f.sqrMagnitude < 0.5f) f = Vector3.forward; var side = Vector3.Cross(Vector3.up, f); doll.Root.transform.localScale = me.lossyScale;
            doll.Root.transform.position = me.position + (f * 1.25f - side * 0.55f) * People.Me.scaleFactor; turn = Quaternion.LookRotation(cam.position - doll.Root.transform.position).eulerAngles.y; bodyDirty = true;
        }
        void Dress() { bodyDirty = false; doll.Paint(People.Me.playerColor, 0); doll.Bare(); var s = Cc.currentWornSet.items; for (int k = 0; k < s.Length; k++) if (!s[k].isNullItem) doll.Wear(s[k].itemName, (Slot)k); Item i; if (trying != null && Get(trying, out i)) { var at = CosmeticsController.CategoryToNonTransferrableSlot(i.itemCategory); doll.Wear(i.itemName, at); } }
        void Try(string name) { trying = trying == name ? null : name; if (trying != null) Doll(true); bodyDirty = true; }

        protected override void Tick() { budget = 16; if (doll != null) { if (!Loaded) return; if (bodyDirty) Dress(); if (spin.V) turn += Time.unscaledDeltaTime * 22; doll.Root.transform.rotation = Quaternion.Euler(0, turn, 0); doll.Tick(); if ((doll.Root.transform.position - Camera.main.transform.position).sqrMagnitude > 100) Doll(false); } custom.Tick(); }

        // The item pictures sit together on big sheets, so each one is cut out once.
        Texture Picture(Item i)
        {
            Texture t; if (pictures.TryGetValue(i.itemName, out t)) return t; var s = i.itemPicture; if (s == null || s.texture == null || budget <= 0) return null; budget--; var r = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = "FozzyItem" }; Rect a; try { a = s.textureRect; } catch (Exception) { a = s.rect; } float w = s.texture.width, h = s.texture.height; var old = RenderTexture.active; Graphics.Blit(s.texture, r, new Vector2(a.width / w, a.height / h), new Vector2(a.x / w, a.y / h)); RenderTexture.active = old;
            if (pictures.Count > 500) { foreach (var x in pictures.Values) ((RenderTexture)x).Release(); pictures.Clear(); } pictures[i.itemName] = r; return r;
        }
        void Tile(Page p, Item i) { string n = i.itemName; bool mine = Owns(n), on = Wearing(n); p.Tile(NameOf(i), on ? "Wearing" : mine ? "Owned" : "NOT OWNED", mine ? Ui.Green : new Color(0.65f, 0.55f, 0.5f), () => Suite.Go("Item:" + n), Picture(i), on); }

        protected override void Draw(string page, Page p)
        {
            if (page == "Custom" || page.StartsWith("Custom:")) { custom.Draw(page, p); return; } if (page == "Color" || page == "Swatches") { Colors(page, p); return; } if (!Loaded) { p.Note("The game is still loading your cosmetics.\nThis needs you to be online", 1); return; } Refresh();
            if (page.StartsWith("Item:")) { One(p, page.Substring(5)); return; } if (page.StartsWith("Outfit:")) { OneOutfit(p, page[7] - '0'); return; } if (page.StartsWith("Category:")) { List(p, page.Substring(9)); return; }
            switch (page)
            {
                case "Wearing": { int n = 0; p.Toggle("Mannequin", doll != null, () => Doll(doll == null)); foreach (var i in Cc.currentWornSet.items) if (!i.isNullItem) { n++; Tile(p, i); } p.Toggle("Mannequin turns", spin); if (n > 0) p.Danger("Take everything off", "", () => Preset("Plain")); p.Go("Ready-made looks", "", "Looks"); break; }
                case "Looks": p.Note("Made from things you own", 1); foreach (var k in new[] { "Plain", "Favorites", "Surprise", "Fancy" }) { string x = k; p.Button(k == "Surprise" ? "Surprise me" : k == "Fancy" ? "Most expensive" : k, "", () => Preset(x)); } p.Go("Back", "", "Wearing"); break;
                case "Browse": p.Ask("Search", search.V.Length == 0 ? "By name" : search.V, "Search all cosmetics", search.V, s => { search.V = s; if (s.Length > 0) Suite.Go("Category:*"); }); p.Toggle("Only what I own", ownedOnly); if (search.V.Length > 0) p.Go("Results for " + Suite.Safe(search.V, 14), "", "Category:*"); { var count = new SortedDictionary<string, int>(); foreach (var i in Cc.allCosmetics) if (Real(i) && (!ownedOnly.V || owned.Contains(i.itemName))) { int c; string k = i.itemCategory.ToString(); count.TryGetValue(k, out c); count[k] = c + 1; } foreach (var kv in count) p.Go(kv.Key, kv.Value.ToString(), "Category:" + kv.Key); if (count.Count == 0) p.Note("You do not own any yet.\nTurn off Only what I own to look around", 1); } break;
                case "Favorites": { var l = Favorites(); int n = 0; p.Grid = true; foreach (var f in l) { Item i; if (Get(f, out i)) { Tile(p, i); n++; } } if (n == 0) { p.Grid = false; p.Note("Open an item and press Favorite", 1); p.Go("Browse", "", "Browse"); } break; }
                case "Outfits": for (int n = 0; n < Outfits; n++) { int k = n; var o = Outfit(n); if (o == null) p.Button((n + 1) + ". Empty", "Save here", () => Save(k)); else p.Swatch((n + 1) + ". " + OutfitName(n), new Color((float)o["r"], (float)o["g"], (float)o["b"]), () => Use(k)); } for (int n = 0; n < Outfits; n++) if (Outfit(n) != null) p.Go("Edit " + OutfitName(n), "", "Outfit:" + n); p.Go("Ready-made looks", "", "Looks"); break;
            }
        }
        void List(Page p, string kind)
        {
            p.Grid = true; bool all = kind == "*"; p.Heading = all ? "Search: " + Suite.Safe(search.V, 14) : kind; int n = 0; var l = new List<Item>(); foreach (var i in Cc.allCosmetics) { if (!Real(i) || ownedOnly.V && !owned.Contains(i.itemName) || !all && i.itemCategory.ToString() != kind || all && NameOf(i).IndexOf(search.V, StringComparison.OrdinalIgnoreCase) < 0) continue; l.Add(i); }
            l.Sort((a, b) => { int o = owned.Contains(b.itemName).CompareTo(owned.Contains(a.itemName)); return o != 0 ? o : string.CompareOrdinal(NameOf(a), NameOf(b)); }); foreach (var i in l) { Tile(p, i); if (++n >= 600) break; } if (n == 0) { p.Grid = false; p.Note(ownedOnly.V ? "You own nothing that matches" : "Nothing matches", 1); p.Go("Back", "", "Browse"); }
        }
        void One(Page p, string name)
        {
            Item i; if (!Get(name, out i)) { p.Note("The game does not know this item", 1); return; } bool mine = Owns(name), on = Wearing(name); p.Heading = NameOf(i); p.Note(i.itemCategory + "\n" + (mine ? "You own this" : "NOT OWNED" + (i.cost > 0 ? ", costs " + i.cost + " in the game's shop" : "")), 1);
            if (mine) { if (on) p.Lit("Take it off", "", true, () => Off(name)); else { p.Button("Wear it", i.isHoldable ? "Right side" : "", () => Wear(name, false)); if (i.isHoldable) p.Button("Wear it on the left", "", () => Wear(name, true)); } }
            p.Lit(trying == name ? "Stop trying it" : "Try on the mannequin", mine ? "" : "Only you see it", trying == name, () => Try(name)); if (trying == name && doll != null && doll.Failed(name)) p.Button("This item has no model to show", "", null); p.Lit("Favorite", Favorites().Contains(name) ? "Yes" : "No", Favorites().Contains(name), () => Favorite(name)); p.Go("Back to " + i.itemCategory, "", "Category:" + i.itemCategory);
        }
        void OneOutfit(Page p, int n) { var o = Outfit(n); if (o == null) { p.Note("Empty", 1); p.Go("Back", "", "Outfits"); return; } p.Heading = OutfitName(n); p.Note(((JArray)o["items"]).Count + " items, place " + (n + 1), 1); p.Button("Wear it", "", () => Use(n)); p.Button("Save over it", "With what I wear", () => Save(n)); p.Ask("Rename", "", "Outfit name", OutfitName(n), s => { if (s.Length == 0) return; o["name"] = Suite.Safe(s, 18); Suite.Put(Key(n), o.ToString(Newtonsoft.Json.Formatting.None)); }); if (n > 0) p.Button("Move up", "", () => Move(n, -1)); if (n < Outfits - 1) p.Button("Move down", "", () => Move(n, 1)); p.Danger("Delete", "", () => { Suite.Put(Key(n), null); Suite.Go("Outfits"); }); p.Go("Back", "", "Outfits"); }
        void Colors(string page, Page p)
        {
            var c = People.Me.playerColor; if (page == "Swatches") { for (int k = 0; k < Swatches; k++) { int n = k; string s = Suite.Get("wardrobe.swatch." + k); if (s.Length == 0) p.Button("Save my color here", (k + 1).ToString(), () => Suite.Put("wardrobe.swatch." + n, Ui.Hex(c))); else p.Swatch(s, Ui.Parse(s, Color.white), () => Paint(Ui.Parse(s, Color.white))); } p.Danger("Clear all swatches", "", () => { for (int k = 0; k < Swatches; k++) Suite.Put("wardrobe.swatch." + k, null); }); p.Go("Back", "", "Color"); return; }
            p.Swatch("My color " + Ui.Hex(c), c, null); p.Slider("Red", c.r * 9, 0, 9, 1, "0", v => Paint(new Color(v / 9, c.g, c.b))); p.Slider("Green", c.g * 9, 0, 9, 1, "0", v => Paint(new Color(c.r, v / 9, c.b))); p.Slider("Blue", c.b * 9, 0, 9, 1, "0", v => Paint(new Color(c.r, c.g, v / 9))); p.Ask("Type a color code", "", "Color like FF8800", Ui.Hex(c).Substring(1), s => { Color x; if (ColorUtility.TryParseHtmlString("#" + s.TrimStart('#'), out x)) Paint(x); else Suite.Say("Use six letters or numbers", Ui.Yellow); }); p.Go("Saved swatches", "", "Swatches"); if (People.Room) p.Note("Others see it when you join the next room", 1);
        }
#if SELFTEST
        internal override void Test(string w)
        {
            if (w == "state") { Refresh(); int n = 0; string worn = ""; foreach (var i in Cc.currentWornSet.items) if (!i.isNullItem) { n++; worn += i.itemName + "=" + NameOf(i) + " "; } Suite.Log.LogInfo("TEST wardrobe all " + Cc.allCosmetics.Count + " owned " + owned.Count + " worn " + n + ": " + worn + " doll " + (doll == null ? "none" : doll.Pieces + " pieces, loading " + doll.Loading) + " color " + People.Me.playerColor + " pictures " + pictures.Count); }
            else if (w == "ownership") { Item no = default(Item); bool found = false; foreach (var i in Cc.allCosmetics) if (Real(i) && !Owns(i.itemName)) { no = i; found = true; break; } int before = Cc.unlockedCosmetics.Count; bool did = found && Wear(no.itemName, false); Suite.Log.LogInfo("TEST not owned item " + (found ? no.itemName : "none") + " refused " + !did + " wearing it " + Wearing(no.itemName) + " owned list same " + (before == Cc.unlockedCosmetics.Count)); }
            else if (w == "takeoff") { foreach (var i in (Item[])Cc.currentWornSet.items.Clone()) if (!i.isNullItem) { string n = i.itemName; Off(n); bool gone = !Wearing(n); Wear(n, false); Suite.Log.LogInfo("TEST took off " + n + " " + gone + " back on " + Wearing(n)); break; } } else if (w == "doll") Doll(true); else if (w == "nodoll") Doll(false); else if (w == "trynew") { foreach (var i in Cc.allCosmetics) if (Real(i) && !Owns(i.itemName) && i.itemCategory == CosmeticsController.CosmeticCategory.Hat) { Try(i.itemName); Suite.Log.LogInfo("TEST trying " + NameOf(i)); break; } }
            else if (w.StartsWith("save")) Save(w[4] - '0'); else if (w.StartsWith("use")) Use(w[3] - '0'); else if (w.StartsWith("look ")) Preset(w.Substring(5)); else if (w.StartsWith("paint ")) Paint(Ui.Parse(w.Substring(6), Color.red)); else if (w == "custom") custom.TestWear(); else if (w == "mirror") Crew.Mirror = !Crew.Mirror;
            else if (w == "crew") { var c = Crew.Of(People.Me); Suite.Log.LogInfo("TEST crew room " + People.Room + " private " + (People.Room && NetworkSystem.Instance.SessionIsPrivate) + " card " + (c == null ? "none" : c.Version + " mods " + c.Mods.Count + " look " + c.Look.Length + " color " + c.Color + " wears " + c.Wears.Count) + " items shown " + custom.Shown); object o; Photon.Pun.PhotonNetwork.LocalPlayer.CustomProperties.TryGetValue(Crew.Key, out o); Suite.Log.LogInfo("TEST own text " + (o == null ? "none" : ((string)o).Length + " letters")); }
            else if (w == "bad") { int kept = 0; foreach (var s in new[] { "", "[", "{\"m\":5,\"w\":[[1,2,3]],\"c\":{}}", "{\"w\":[[\"a/b\",\"a\",\"Head\",1e30,0,0,0,0,0,99]]}", new string('[', 3900), "{\"w\":[[\"a\",\"b\",\"Head\",\"q\",0,0,0,0,0,1]]}" }) { var c = Crew.Read(s); if (c != null) foreach (var i in c.Wears) { kept++; if (i.N[6] > 3 || Mathf.Abs(i.N[0]) > 0.5f) Suite.Log.LogInfo("TEST FAIL not limited"); } } Suite.Log.LogInfo("TEST bad data survived, items kept " + kept); }
            else if (w == "join") PhotonNetworkController.Instance.AttemptToJoinSpecificRoomWithCallback("FZT" + UnityEngine.Random.Range(1000, 9999), JoinType.Solo, r => Suite.Log.LogInfo("TEST join " + r), 0); else if (w == "leave") NetworkSystem.Instance.ReturnToSinglePlayer();
        }
#endif
    }

    // Your own 3D models as cosmetics: an OBJ file with an optional PNG of the same name. Players with this mod and the same file see them too.
    internal sealed class CustomShelf
    {
        static readonly string[] places = { "Head", "Face", "Chest", "Back", "Left hand", "Right hand" }; readonly Dictionary<string, GameObject> worn = new Dictionary<string, GameObject>(); readonly Dictionary<string, string> marks = new Dictionary<string, string>(); static readonly Opt<bool> others = new Opt<bool>("wardrobe.others", true); string told; readonly HashSet<string> failed = new HashSet<string>(); string sample;
        static string Dir { get { return Suite.Dir("cosmetics"); } } static string K(string f, string x) { return "custom." + f + "." + x; } static float N(string f, string x, float d) { float v; return float.TryParse(Suite.Get(K(f, x)), System.Globalization.NumberStyles.Float, Suite.Plain, out v) ? v : d; } static void P(string f, string x, float v) { Suite.Put(K(f, x), v.ToString("0.###", Suite.Plain)); }
        public void Ready() { if (Directory.GetFiles(Dir).Length > 0) return; File.WriteAllText(Path.Combine(Dir, "Party Hat.obj"), Hat()); var t = new Texture2D(32, 32, TextureFormat.RGB24, false); for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) t.SetPixel(x, y, (x + y) / 5 % 2 == 0 ? new Color(0.95f, 0.45f, 0.2f) : new Color(1, 0.9f, 0.7f)); File.WriteAllBytes(Path.Combine(Dir, "Party Hat.png"), ImageConversion.EncodeToPNG(t)); UnityEngine.Object.Destroy(t); }
        static string Hat() { var s = new System.Text.StringBuilder("# A sample made by Fozzy Wardrobe\nv 0 0.24 0\nvt 0.5 1\n"); int n = 16; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; s.Append("v " + (Mathf.Cos(a) * 0.085f).ToString("0.####", Suite.Plain) + " 0 " + (Mathf.Sin(a) * 0.085f).ToString("0.####", Suite.Plain) + "\nvt " + (i / (float)n * 2).ToString("0.###", Suite.Plain) + " 0\n"); } for (int i = 0; i < n; i++) { int a = i + 2, b = (i + 1) % n + 2; s.Append("f 1/1 " + b + "/" + b + " " + a + "/" + a + "\n"); } return s.ToString(); }
        List<string> Files() { var l = new List<string>(); foreach (var f in Directory.GetFiles(Dir, "*.obj")) l.Add(Path.GetFileNameWithoutExtension(f)); l.Sort(StringComparer.OrdinalIgnoreCase); return l; }

        internal static Mesh Load(string path)
        {
            if (new FileInfo(path).Length > 30000000) throw new FormatException("Bigger than 30 MB"); var v = new List<Vector3>(); var t = new List<Vector2>(); var ov = new List<Vector3>(); var ot = new List<Vector2>(); var tri = new List<int>(); var made = new Dictionary<long, int>(); Func<string, float> f = s => float.Parse(s, System.Globalization.NumberStyles.Float, Suite.Plain);
            foreach (var raw in File.ReadLines(path))
            {
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length < 3) continue; if (p[0] == "v" && p.Length > 3) v.Add(new Vector3(-f(p[1]), f(p[2]), f(p[3]))); else if (p[0] == "vt") t.Add(new Vector2(f(p[1]), f(p[2])));
                else if (p[0] == "f") { var c = new int[p.Length - 1]; for (int i = 1; i < p.Length; i++) { var q = p[i].Split('/'); int a = int.Parse(q[0], Suite.Plain), b = q.Length > 1 && q[1].Length > 0 ? int.Parse(q[1], Suite.Plain) : 0; a = a < 0 ? v.Count + a : a - 1; b = b < 0 ? t.Count + b : b - 1; if (a < 0 || a >= v.Count) throw new FormatException("A face points at nothing"); long key = ((long)a << 32) | (uint)(b + 1); int at; if (!made.TryGetValue(key, out at)) { made[key] = at = ov.Count; ov.Add(v[a]); ot.Add(b >= 0 && b < t.Count ? t[b] : Vector2.zero); } c[i - 1] = at; } for (int i = 1; i + 1 < c.Length; i++) { tri.Add(c[0]); tri.Add(c[i + 1]); tri.Add(c[i]); } if (tri.Count > 300000) throw new FormatException("More than 100000 triangles"); }
            }
            if (tri.Count == 0) throw new FormatException("No faces in the file"); var m = new Mesh { name = "FozzyCustom", indexFormat = ov.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(ov); m.SetUVs(0, ot); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        static Transform Place(VRRig r, string where) { return where == "Head" || where == "Face" ? r.headMesh.transform : where == "Left hand" ? r.leftHandTransform : where == "Right hand" ? r.rightHandTransform : r.bodyTransform; }
        static Vector3 Start(string where) { return where == "Head" ? new Vector3(0, 0.17f, 0) : where == "Face" ? new Vector3(0, 0.02f, 0.13f) : where == "Chest" ? new Vector3(0, 0, 0.14f) : where == "Back" ? new Vector3(0, 0, -0.15f) : Vector3.zero; }
        void Drop(string f) { GameObject g; if (worn.TryGetValue(f, out g)) { if (g != null) { UnityEngine.Object.Destroy(g.GetComponent<MeshFilter>().sharedMesh); var m = g.GetComponent<MeshRenderer>().sharedMaterial; UnityEngine.Object.Destroy(m.mainTexture); UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(g); } worn.Remove(f); } }
        string Mark(string f)
        {
            string m; if (marks.TryGetValue(f, out m)) return m; if (marks.Count > 300) marks.Clear(); if (f.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return marks[f] = ""; string path = Path.Combine(Dir, f + ".obj"); if (!File.Exists(path) || new FileInfo(path).Length > 30000000) return marks[f] = "";
            using (var h = System.Security.Cryptography.SHA1.Create()) using (var s = File.OpenRead(path)) return marks[f] = BitConverter.ToString(h.ComputeHash(s), 0, 5).Replace("-", "");
        }
        GameObject Make(string f)
        {
            string path = Path.Combine(Dir, f + ".obj"); var mesh = Load(path); var g = new GameObject("FozzyCustom " + f); g.AddComponent<MeshFilter>().sharedMesh = mesh; var m = new Material(Ui.Shader); string pic = Path.ChangeExtension(path, ".png");
            if (File.Exists(pic)) { var t = Ui.Picture(pic); t.wrapMode = TextureWrapMode.Repeat; m.mainTexture = t; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); m.EnableKeyword("_USE_TEXTURE"); } m.color = Color.white; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
        void Show(string key, VRRig rig, Crew.Item i)
        {
            GameObject g; if (failed.Contains(i.File)) return; if (!worn.TryGetValue(key, out g)) try { worn[key] = g = Make(i.File); } catch (Exception e) { failed.Add(i.File); Suite.Log.LogError("Custom cosmetic " + i.File + ": " + e.Message); Suite.Say(Suite.Safe(i.File, 24) + " could not be loaded\n" + Suite.Safe(e.Message, 50), Ui.Red); return; }
            var to = Place(rig, i.Place); if (g.transform.parent != to) g.transform.SetParent(to, false); g.layer = to.gameObject.layer; g.transform.localPosition = Start(i.Place) + new Vector3(i.N[0], i.N[1], i.N[2]); g.transform.localRotation = Quaternion.Euler(i.N[3], i.N[4], i.N[5]); g.transform.localScale = Vector3.one * i.N[6];
        }
        float next; public void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.25f; var keep = new HashSet<string>(); var tell = new JArray(); foreach (var f in new List<string>(worn.Keys)) if (worn[f] == null) worn.Remove(f);
            foreach (var k in new List<string>(Suite.Settings.Keys))
            {
                if (!k.StartsWith("custom.") || !k.EndsWith(".on") || Suite.Get(k) != "1") continue; string f = k.Substring(7, k.Length - 10); if (Mark(f).Length == 0) { Suite.Put(k, null); continue; }
                var i = new Crew.Item { File = f, Mark = Mark(f), Place = Suite.Get(K(f, "place"), "Head") }; int c = 0; foreach (var x in new[] { "x", "y", "z", "rx", "ry", "rz", "size" }) i.N[c++] = N(f, x, x == "size" ? 1 : 0); keep.Add("me|" + f); Show("me|" + f, People.Me, i);
                if (failed.Contains(f) || tell.Count >= 6) continue; var a = new JArray(f, i.Mark, i.Place); foreach (var n in i.N) a.Add(Math.Round(n, 3)); tell.Add(a);
            }
            string now = tell.Count == 0 ? null : tell.ToString(Newtonsoft.Json.Formatting.None); if (now != told) { told = now; Bus.Set("crew.wear", now); }
            if (others.V) foreach (var r in People.All) { var c = Crew.Of(r); if (c == null) continue; foreach (var i in c.Wears) { if (i.Mark.Length == 0 || Mark(i.File) != i.Mark) continue; string key = r.GetInstanceID() + "|" + i.File; keep.Add(key); Show(key, r, i); } }
            foreach (var f in new List<string>(worn.Keys)) if (!keep.Contains(f)) Drop(f);
        }
        public void Draw(string page, Page p)
        {
            if (page == "Custom") { p.Note("Your own models. Players with this mod\nand the same file see them too", 1); p.Toggle("See other players' items", others); p.Go("Who shares here", "", "Custom:?"); foreach (var f in Files()) p.Go(f, Suite.Get(K(f, "on")) == "1" ? "On" : "Off", "Custom:" + f); p.Button("Open the folder", "", () => Suite.OpenFolder(Dir)); p.Button("Look again", "", () => { failed.Clear(); marks.Clear(); foreach (var f in new List<string>(worn.Keys)) Drop(f); }); return; }
            string n = page.Substring(7); if (n == "?") { Crew.Page(p, "Custom"); return; } p.Heading = n; bool on = Suite.Get(K(n, "on")) == "1"; p.Toggle("Wear it", on, () => Suite.Put(K(n, "on"), on ? null : "1")); string where = Suite.Get(K(n, "place"), "Head"); p.Button("Place", where, () => Suite.Put(K(n, "place"), places[(Array.IndexOf(places, where) + 1) % places.Length])); p.Slider("Size", N(n, "size", 1), 0.05f, 5, 0.05f, "0.00", v => P(n, "size", v)); foreach (var a in new[] { "x:Left and right", "y:Up and down", "z:Back and forth" }) { string k = a.Substring(0, 1); p.Slider(a.Substring(2), N(n, k, 0), -0.5f, 0.5f, 0.01f, "0.00", v => P(n, k, v)); } foreach (var a in new[] { "rx:Tilt", "ry:Turn", "rz:Roll" }) { string k = a.Substring(0, 2); p.Slider(a.Substring(3), N(n, k, 0), -180, 180, 5, "0", v => P(n, k, v)); } p.Go("Back", "", "Custom");
        }
#if SELFTEST
        public int Shown { get { return worn.Count; } } public void TestWear() { Suite.Put(K("Party Hat", "on"), "1"); }
#endif
    }
}
