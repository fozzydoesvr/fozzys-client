using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Fozzy
{
    // Every shader setting there is. The menu, the presets, the share codes and the graphics card all read this one list.
    internal static class Looks
    {
        public sealed class Fx { public string Key, Title, Page; public float Min, Max, Step, Start; public string[] Names; public int Index; public Opt<float> V; }
        public static readonly List<Fx> All = new List<Fx>(); public static readonly Opt<string> Preset = new Opt<string>("fx.preset", "Cinematic"), Lut = new Opt<string>("fx.v.lutfile", ""); public static readonly Opt<bool> On = new Opt<bool>("fx.on", false);
        static void A(string page, string key, string title, float min, float max, float step, float start = 0, params string[] names) { All.Add(new Fx { Page = page, Key = key, Title = title, Min = min, Max = max, Step = step, Start = start, Names = names.Length > 0 ? names : null, Index = All.Count, V = new Opt<float>("fx.v." + key, start) }); }
        static Looks()
        {
            A("Color", "exposure", "Exposure", -3, 3, 0.1f); A("Color", "warmth", "White balance", -1, 1, 0.05f); A("Color", "tint", "Tint", -1, 1, 0.05f); A("Color", "contrast", "Contrast", 0.5f, 1.8f, 0.05f, 1); A("Color", "saturation", "Saturation", 0, 2, 0.05f, 1); A("Color", "vibrance", "Vibrance", -1, 1, 0.05f); A("Color", "gamma", "Gamma", 0.5f, 1.8f, 0.05f, 1); A("Color", "shadowlift", "Shadows", -1, 1, 0.05f); A("Color", "highlights", "Highlights", -1, 1, 0.05f); A("Color", "hue", "Hue", -180, 180, 5); A("Color", "filmic", "Film curve", 0, 1, 0.05f); A("Color", "lut", "LUT strength", 0, 1, 0.05f); A("Color", "toon", "Toon shading", 0, 1, 0.05f); A("Color", "outline", "Outlines", 0, 1, 0.05f); A("Color", "retro", "Retro colors", 0, 1, 0.05f); A("Color", "pixels", "Big pixels", 0, 1, 0.05f);
            A("Lens", "bloom", "Bloom", 0, 2, 0.05f); A("Lens", "glowstart", "Bloom starts at", 0.1f, 1, 0.05f, 0.5f); A("Lens", "dof", "Depth of field", 0, 1, 0.05f); A("Lens", "focus", "Focus distance", 0, 30, 0.5f); A("Lens", "motionblur", "Motion blur", 0, 1, 0.05f); A("Lens", "grain", "Film grain", 0, 1, 0.05f); A("Lens", "sharpen", "Sharpen", 0, 1, 0.05f); A("Lens", "aa", "Smooth edges", 0, 1, 0.05f); A("Lens", "vignette", "Vignette", 0, 1, 0.05f); A("Lens", "chroma", "Color fringe", 0, 1, 0.05f); A("Lens", "flare", "Lens flare", 0, 1, 0.05f);
            A("Light", "godrays", "God rays", 0, 1.5f, 0.05f); A("Light", "shadows", "Sun shadows", 0, 1, 0.05f); A("Light", "ao", "Corner shadows", 0, 2, 0.05f); A("Light", "emissive", "Glowing lights", 0, 1.5f, 0.05f); A("Light", "bounce", "Light bounce", 0, 2, 0.05f); A("Light", "specular", "Highlights on surfaces", 0, 2, 0.05f); A("Light", "sunheight", "Sun height", 5, 85, 5, 40); A("Light", "sunturn", "Sun direction", 0, 355, 5, 50);
            A("Weather", "sky", "Sky", 0, 5, 1, 0, "Game", "Day", "Sunset", "Night", "Space", "Storm"); A("Weather", "clouds", "Clouds", 0, 1, 0.05f); A("Weather", "fog", "Volume fog", 0, 1, 0.05f); A("Weather", "foglevel", "Fog height", 0.5f, 25, 0.5f, 4); A("Weather", "haze", "Haze", 0, 1, 0.05f); A("Weather", "rain", "Rain", 0, 1, 0.05f); A("Weather", "splashes", "Rain splashes", 0, 1, 0.05f); A("Weather", "lightning", "Lightning", 0, 1, 0.05f); A("Weather", "dust", "Dust in the air", 0, 1, 0.05f); A("Weather", "wind", "Wind", 0, 2, 0.1f, 0.5f);
            A("World", "wet", "Wet ground", 0, 1, 0.05f); A("World", "grass", "Grass", 0, 1, 0.05f); A("World", "grassheight", "Grass height", 0.03f, 0.4f, 0.01f, 0.14f); A("World", "grassany", "Grass grows on", 0, 1, 1, 0, "Green ground", "Any ground"); A("World", "leaves", "Glowing leaves", 0, 1.5f, 0.05f); A("World", "water", "Custom water", 0, 1, 0.05f); A("World", "waves", "Waves", 0, 1, 0.05f, 0.4f); A("World", "metal", "Metal reflections", 0, 1, 0.05f); A("World", "glass", "Glass", 0, 1, 0.05f); A("World", "underwater", "Underwater", 0, 1, 0.05f);
            A("Setup", "quality", "Quality", 0, 2, 1, 1, "Low", "Medium", "High");
        }
        public static Fx Of(string key) { return All.Find(f => f.Key == key); } public static float V(string key) { return Of(key).V.V; }

        public static readonly string[] Names = { "Cinematic", "Realistic", "Vibrant", "Retro", "Toon", "Dark", "Custom" };
        public static readonly Color[] Colors = { new Color(0.85f, 0.5f, 0.25f), new Color(0.35f, 0.65f, 0.4f), new Color(0.95f, 0.3f, 0.65f), new Color(0.55f, 0.5f, 0.2f), new Color(0.3f, 0.65f, 0.95f), new Color(0.25f, 0.25f, 0.35f), new Color(0.6f, 0.6f, 0.65f) };
        static readonly string[] sets =
        {
            "contrast=1.12 warmth=0.12 saturation=1.05 filmic=0.45 exposure=0.25 bloom=0.6 ao=0.9 shadows=0.7 godrays=0.6 bounce=0.5 dof=0.3 grain=0.15 vignette=0.35 aa=1 haze=0.2 dust=0.25 specular=0.3 leaves=0.4 chroma=0.1",
            "filmic=0.3 exposure=0.2 contrast=1.05 bloom=0.35 ao=1 shadows=0.8 bounce=0.8 godrays=0.4 specular=0.5 sky=1 clouds=0.5 haze=0.2 grass=0.7 leaves=0.6 water=1 underwater=0.8 metal=0.25 glass=0.7 aa=1 sharpen=0.25 wet=0.1",
            "saturation=1.25 vibrance=0.4 contrast=1.08 exposure=0.15 bloom=0.5 ao=0.5 bounce=0.6 godrays=0.35 sky=1 clouds=0.45 leaves=0.6 grass=0.6 aa=1 sharpen=0.3 water=1 emissive=0.4",
            "retro=0.75 pixels=0.6 saturation=0.9 contrast=1.15 warmth=0.15 vignette=0.3 grain=0.1 chroma=0.2",
            "toon=1 outline=0.9 saturation=1.3 vibrance=0.2 exposure=0.15 ao=0.3 aa=1 sky=1 clouds=0.4 bloom=0.2",
            "exposure=-1.1 saturation=0.6 contrast=1.15 warmth=-0.2 sky=3 fog=0.45 foglevel=5 ao=1.4 shadows=0.6 bloom=0.5 emissive=0.9 vignette=0.6 grain=0.25 haze=0.35 aa=1"
        };
        public static JObject Now() { var o = new JObject(); foreach (var f in All) if (f.Key != "quality" && Math.Abs(f.V.V - f.Start) > 0.0001f) o[f.Key] = Math.Round(f.V.V, 3); if (Lut.V.Length > 0) o["lutfile"] = Lut.V; return o; }
        // Unknown names are skipped and numbers are held inside their range, so a shared code can not do anything odd.
        public static int Use(JObject o)
        {
            int n = 0; foreach (var f in All) { if (f.Key == "quality") continue; float v; var t = o[f.Key]; if (t != null && float.TryParse(Convert.ToString(((JValue)t).Value, Suite.Plain), System.Globalization.NumberStyles.Float, Suite.Plain, out v) && !float.IsNaN(v)) { f.V.V = Mathf.Clamp(v, f.Min, f.Max); n++; } else Suite.Put(f.V.Key, null); }
            string lut = (string)o["lutfile"]; Suite.Put("fx.v.lutfile", string.IsNullOrEmpty(lut) ? null : Path.GetFileName(lut)); return n;
        }
        public static void UsePreset(string name)
        {
            int i = Array.IndexOf(Names, name); if (i < 0) return; if (i == Names.Length - 1) { string s = Suite.Get("fx.custom"); if (s.Length > 0) Use(JObject.Parse(s)); } else { var o = new JObject(); foreach (var part in sets[i].Split(' ')) { int e = part.IndexOf('='); o[part.Substring(0, e)] = part.Substring(e + 1); } Use(o); } Preset.V = name; On.V = true;
        }
        public static void Changed() { Preset.V = "Custom"; Suite.Put("fx.custom", Now().ToString(Newtonsoft.Json.Formatting.None)); }

        public static string Code() { var m = new MemoryStream(); using (var z = new DeflateStream(m, CompressionMode.Compress, true)) { var b = Encoding.UTF8.GetBytes(Now().ToString(Newtonsoft.Json.Formatting.None)); z.Write(b, 0, b.Length); } return "GTFX1-" + Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        public static JObject Decode(string s)
        {
            s = (s ?? "").Trim(); if (s.StartsWith("{")) return Values(JObject.Parse(s)); if (!s.StartsWith("GTFX1-") || s.Length > 6000) throw new FormatException("That is not a GTFX code"); s = s.Substring(6).Replace('-', '+').Replace('_', '/'); s = s.PadRight((s.Length + 3) / 4 * 4, '=');
            using (var z = new DeflateStream(new MemoryStream(Convert.FromBase64String(s)), CompressionMode.Decompress)) { var b = new byte[40000]; int n = 0, got; while (n < b.Length && (got = z.Read(b, n, b.Length - n)) > 0) n += got; return Values(JObject.Parse(Encoding.UTF8.GetString(b, 0, n))); }
        }
        static JObject Values(JObject o) { var inner = o["values"] as JObject; return inner ?? o; }
        public static string FileText(string name) { return new JObject { ["type"] = "gtfx-preset", ["name"] = name, ["values"] = Now() }.ToString(); }
    }
}
