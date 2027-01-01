using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using UnityEngine;

namespace Fozzy
{
    // Lets people with these mods find each other in a room, however many there are. Each player puts one short text on
    // themselves, the room hands it to everyone. It holds the mods in use, a menu color, a shader look and worn custom items.
    internal static class Crew
    {
        internal const string Key = "FozzySuite"; const int Longest = 4000;
        public static readonly Opt<string> Where = new Opt<string>("crew.share", "Private and modded");
        public static readonly Opt<bool> Look = new Opt<bool>("crew.look", true), Items = new Opt<bool>("crew.items", true);
        public sealed class Item { public string File, Mark, Place; public readonly float[] N = new float[7]; }
        public sealed class Card { public string Version = "", Look = ""; public Color? Color; public readonly List<string> Mods = new List<string>(); public readonly List<Item> Wears = new List<Item>(); }
        sealed class Seen { public string Text; public Card Card; }
        static readonly Dictionary<int, Seen> cards = new Dictionary<int, Seen>(); static string sent, look = ""; static float next; static int lookAt = -1;
#if SELFTEST
        public static bool Mirror;
#endif
        static bool Allowed { get { if (!People.Room || Where.V == "Off") return false; return Where.V == "Every room" || People.FreeMove; } }

        // Only the DLL that runs the menu sends, so several mods never send twice.
        public static void Tick()
        {
            if (!Allowed)
            {
                // The game would carry the text into the next room, so it has to be gone before that.
                sent = null; var me = PhotonNetwork.LocalPlayer; if (me == null || !me.CustomProperties.ContainsKey(Key)) return;
                if (!People.Room) me.CustomProperties.Remove(Key); else if (Time.unscaledTime >= next) { next = Time.unscaledTime + 1; Put(null); } return;
            }
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 2;
            string s = Mine(); if (s == sent || s.Length > Longest) return; sent = s; Put(s);
        }
        static void Put(string s) { if (PhotonNetwork.LocalPlayer != null) PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Key, s } }); }
        static string Mine()
        {
            var mods = new JArray(); bool fx = false; foreach (var m in Bus.Mods) { mods.Add((string)m["id"]); fx |= (string)m["id"] == "gtfx"; }
            var o = new JObject { ["v"] = Suite.Version, ["m"] = mods, ["c"] = Ui.Hex(Ui.Accent) };
            if (fx && Look.V && Looks.On.V) { if (lookAt != Suite.Changes) { lookAt = Suite.Changes; look = Looks.Code(); } if (look.Length < 1500) o["l"] = look; }
            string wear = Bus.Get<string>("crew.wear"); if (Items.V && wear != null && wear.Length < 2000) o["w"] = JArray.Parse(wear);
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        // Null when that player has none of these mods, or keeps it to themselves.
        public static Card Of(VRRig r)
        {
            if (r == null || !People.Room) return null;
#if SELFTEST
            if (r == People.Me && !Mirror) return null;
#else
            if (r == People.Me) return null;
#endif
            var who = r == People.Me ? PhotonNetwork.LocalPlayer : r.Creator != null && PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.GetPlayer(r.Creator.ActorNumber) : null; if (who == null) return null;
            object t; string s = who.CustomProperties.TryGetValue(Key, out t) ? t as string : null; if (s == null) return null;
            Seen c; if (cards.TryGetValue(who.ActorNumber, out c) && c.Text == s) return c.Card;
            if (cards.Count > 400) cards.Clear(); cards[who.ActorNumber] = c = new Seen { Text = s, Card = Read(s) }; return c.Card;
        }
        static string Word(JToken t) { var v = t as JValue; return v == null ? "" : v.Value as string ?? ""; }
        // Written by someone else, so nothing in it is trusted.
        internal static Card Read(string s)
        {
            if (s == null || s.Length > Longest) return null;
            try
            {
                var o = JObject.Parse(s); var c = new Card { Version = Suite.Safe(Word(o["v"]), 10) }; Color col; string hex = Word(o["c"]), l = Word(o["l"]);
                if (hex.Length == 7 && ColorUtility.TryParseHtmlString(hex, out col)) { col.a = 1; c.Color = col; }
                if (l.Length < 1500 && l.StartsWith("GTFX1-")) c.Look = l;
                var m = o["m"] as JArray; if (m != null) foreach (var x in m) if (c.Mods.Count < 12 && Word(x).Length > 0) c.Mods.Add(Suite.Safe(Word(x), 12));
                var w = o["w"] as JArray; if (w != null) foreach (var x in w)
                {
                    var a = x as JArray; if (a == null || a.Count != 10 || c.Wears.Count >= 6) continue;
                    var i = new Item { File = Word(a[0]), Mark = Word(a[1]), Place = Word(a[2]) }; if (i.File.Length == 0 || i.File.Length > 60) continue; bool ok = true;
                    for (int k = 0; k < 7; k++) { float f = a[k + 3].Type == JTokenType.Float || a[k + 3].Type == JTokenType.Integer ? (float)a[k + 3] : float.NaN; if (float.IsNaN(f) || float.IsInfinity(f)) { ok = false; break; } i.N[k] = k < 3 ? Mathf.Clamp(f, -0.5f, 0.5f) : k < 6 ? Mathf.Clamp(f, -180, 180) : Mathf.Clamp(f, 0.05f, 3); }
                    if (ok) c.Wears.Add(i);
                }
                return c;
            }
            catch (Exception) { return null; }
        }

        public static void Page(Page p, string back)
        {
            int n = 0; foreach (var r in People.All) if (Of(r) != null) n++;
            p.Note(!People.Room ? "Join a room to find others\nwith Fozzy mods" : n == 0 ? "Nobody else here shares Fozzy mods" + (Allowed ? "" : "\nYou are not sharing in this room") : n == 1 ? "1 player here has Fozzy mods" : n + " players here have Fozzy mods", 1);
            foreach (var r in People.All)
            {
                var c = Of(r); if (c == null) continue; string name = People.Name(r);
                if (c.Color.HasValue) { var col = c.Color.Value; p.Swatch(name + ": use menu color", col, () => { Ui.Match.V = false; Ui.Rainbow.V = false; Suite.Put("theme.accent", Ui.Hex(col)); Suite.Say("Using " + name + "'s menu color", Ui.Green); }); }
                if (c.Look.Length > 0 && Bus.Mods.Exists(m => (string)m["id"] == "gtfx")) p.Button("Use " + name + "'s shaders", "", () => { try { Looks.Use(Looks.Decode(c.Look)); Looks.Changed(); Looks.On.V = true; Suite.Say("Using " + name + "'s shader look", Ui.Green); } catch (Exception) { Suite.Say("Their look could not be read", Ui.Yellow); } });
            }
            p.Choice("Share in", Where, "Off", "Private and modded", "Every room"); p.Toggle("Share my shader look", Look); p.Toggle("Share my custom items", Items); p.Go("Back", "", back);
        }
    }
}
