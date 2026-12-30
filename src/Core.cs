using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace FozzysModChecker
{
    public enum Severity { Mod = 0, Suspicious = 1, Cheat = 2 }

    public sealed class Detection
    {
        public Severity Severity;
        public string Name;
        public string Reason;
        public string UnknownKey;
        public DateTime FirstSeen;
    }

    public static class Clean
    {
        public static string Text(string s, int max = 40)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (sb.Length >= max) { sb.Append("..."); break; }
                if (c == '<') sb.Append('(');
                else if (c == '>') sb.Append(')');
                else if (c == '\\') sb.Append('/');
                else if (!char.IsControl(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        public static string FileName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
                if (sb.Length < 24 && (char.IsLetterOrDigit(c) || c == '-' || c == '_')) sb.Append(c);
            return sb.Length == 0 ? "player" : sb.ToString();
        }
    }

    public sealed class Signatures
    {
        public sealed class Entry { public string Key, Name; public Severity Severity; }

        static readonly HashSet<string> Vanilla = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "didTutorial", "mothershipId", "platform", "giftDeploy", "gtfcExpirationTime", "isRedTeam", "matchId"
        };

        const string Cheats =
            "iisStupidMenu=ii's Stupid Menu;iiStupidMenu=ii's Stupid Menu;cokecosmetics=Coke CosmetX;Track Track Track Sahur=Track Sahur Tracker;genesis=ShibaGT Genesis;void=Void;void_menu_open=Void;cronos=Cronos;ORBIT=Orbit;\u00D8\u01A6\u0181\u0196\u01AC=Orbit;" +
            "Violet On Top=Violet;violetpaiduser=Violet Paid;violetfree=Violet Free;VioletFreeUser=Violet Free;" +
            "obsidianmc=Obsidian;dark=ShibaGT Dark;hidden menu=Hidden Menu;oblivionuser=Oblivion;eyerock reborn=Eye Rock;" +
            "asteroidlite=Asteroid Lite;elux=Elux;6XpyykmrCthKhFeUfkYGxv7xnXpoe2=CCM V2;6p72ly3j85pau2g9mda6ib8px=CCM V2;" +
            "Vivid=Vivid;untitled=Untitled;Atlas=Atlas;AtlasNetworkedConsent=Atlas;ElixirMenu=Elixir;Elixir=Elixir;MistUser=Mist;" +
            "Euphoric=Euphoria;Explicit=Explicit Menu;envision build transform flourish=Envision;https://chqser.lol/=Chqser;" +
            "y u lookin in here weirdo=Malachi Menu Reborn;1y u lookin in here weirdo=Malachi Menu;y u lookin in here wei=Malachi Menu;" +
            "R3_MENU=R3 Menu;UsingGalacticMenu=Galactic Menu;ShizukuModMenu=Shizuku Menu;Chud menu=Chud Menu;" +
            "Stop using mods that promote harassment=Resurgence;hgrehngio889584739_hugb=Resurgence;Femboy Client=Femboy Client;" +
            "Seralyth NetworkMenu=Seralyth Fork;Skidalyth NetworkMenu=Skidalyth Fork;silliness=Silliness";

        const string Mods =
            "HP_Left=Holdable Pad;GrateVersion=Grate;BANANAOS=Banana OS;GC=GorillaCraft;CarName=Gorilla Vehicles;" +
            "FPS-Nametags for Zlothy=FPS Tags;MP25=Monke Phone;monkephone=Monke Phone;GorillaWatch=Gorilla Watch;InfoWatch=Info Watch;" +
            "BananaPhone=Banana Phone;RGBA=Custom Cosmetics;CustomMaterial=Custom Cosmetics;colour=Custom Cosmetics;" +
            "cheese is gouda=WhoIsThatMonke;WhoIsThatMonke=WhoIsThatMonke;WhoIsThatMonke Version=WhoIsThatMonke;" +
            "shirtversion=Gorilla Shirts;ShirtProperties=Gorilla Shirts;GorillaShirts=Gorilla Shirts;GS=Gorilla Shirts;" +
            "gpronouns=Gorilla Pronouns;gfaces=Gorilla Faces;pmversion=Player Models;gtrials=Gorilla Trials;msp=Monke Smartphone;" +
            "gorillastats=Gorilla Stats;using gorilladrift=Gorilla Drift;monkehavocversion=Monke Havoc;tictactoe=Tic Tac Toe;" +
            "ccolor=Index;imposter=Gorilla Among Us;spectapeversion=Spec Tape;cats=Cats;made by biotest05 :3=Dogs;" +
            "fys cool magic mod=Fys Magic Mod;chainedtogether=Chained Together;ChainedTogetherActive=Chained Together;" +
            "goofywalkversion=Goofy Walk;DTAOI=DTAOI;DTASLOI=DTASLOI;Fusioned=Fusioned;Dingus=Dingus;Graze Heath System=Health System;" +
            "GorillaChatBox=Gorilla Chat Box;fallmonke_prop=Fall Monke;GorillaShirtsFeb26=Gorilla Shirts;BarkVersion=Bark;" +
            "FN_Vertex=Fancy Nametags;Deez's Nametags=Deez's Nametags;github.com/DeezVrOfficial/FortniteEmoteWheel=Deez's Emote Wheel;" +
            "github.com/DeezVrOfficial/GorillaMedia=Deez's Gorilla Media;MediaPad=Media Pad;GorillaCinema=Gorilla Cinema;CSVersion=Custom Skin;" +
            "Body Tracking=Body Track;Body Estimation=Body Estimation;Gorilla Track=Gorilla Track;Gorilla Track Packed=Gorilla Track;" +
            "Gorilla Track 2.3.0=Gorilla Track;GorillaTorsoEstimator=Torso Estimator;I like cheese=Rec Room Rig;EmoteWheel=Emote Wheel;" +
            "CurrentEmote=Vortex Emotes;GorillaShop=Gorilla Shop;WalkSimulator=Walk Simulator;Lexi's WalkSimulator=Walk Simulator;" +
            "ZlothYDances=ZlothY Dances;GorillaNametags=Gorilla Nametags;NametagsPlusPlus=Nametags++;DeeTags=Dee Tags;" +
            "BoyDoILoveInformation Public=BoyDoILoveInformation;Boy Do I Love Information=BoyDoILoveInformation;" +
            "drowsiiiGorillaInfoBoard=Info Board;MonkeCosmetics::Material=Monke Cosmetics;usinggphys=GPhys;" +
            "github.com/maroon-shadow/SimpleBoards=Simple Boards;github.com/ZlothY29IQ/GorillaMediaDisplay=Media Display;" +
            "github.com/ZlothY29IQ/TooMuchInfo=Too Much Info;github.com/ZlothY29IQ/RoomUtils-IW=Room Utils;" +
            "github.com/ZlothY29IQ/MonkeClick=Monke Click;github.com/ZlothY29IQ/MonkeClick-CI=Monke Click;" +
            "github.com/ZlothY29IQ/MonkeRealism=Monke Realism;github.com/ZlothY29IQ/Zloth-RecRoomRig=Rec Room Rig;" +
            "github.com/arielthemonke/GorillaCraftAutoBuilder=GorillaCraft Auto Builder";

        readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        public IEnumerable<Entry> All { get { return entries.Values; } }
        public int Count { get { return entries.Count; } }

        public Signatures() { AddPacked(Library.ModTags, Severity.Mod); AddPacked(Library.CheatTags, Severity.Cheat); AddPacked(Mods, Severity.Mod); AddPacked(Cheats, Severity.Cheat); }

        void AddPacked(string packed, Severity sev)
        {
            foreach (var part in packed.Split(';'))
            {
                int i = part.LastIndexOf('=');
                if (i > 0) Add(part.Substring(0, i), part.Substring(i + 1), sev);
            }
        }

        public void Add(string key, string name, Severity sev)
        {
            entries[key.Trim()] = new Entry { Key = key.Trim(), Name = name.Trim(), Severity = sev };
        }

        public int AddCustom(IEnumerable<string> lines)
        {
            int n = 0;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split('|');
                Severity sev;
                if (p.Length != 3 || p[1].Trim().Length == 0 || !Enum.TryParse(p[0].Trim(), true, out sev)) continue;
                Add(p[1], p[2], sev);
                n++;
            }
            return n;
        }

        static readonly string[] MenuNames =
        {
            "stupidmenu", "ii's Stupid Menu", "iireborn", "ii Reborn", "malachi", "Malachi Menu", "cosmetx", "CosmetX", "cosmeticx", "CosmetX",
            "seralyth", "Seralyth", "skidalyth", "Skidalyth", "shibagt", "ShibaGT", "rexon", "Rexon", "hamburbur", "Hamburbur", "nxoremastered", "NXO",
            "nxomenu", "NXO", "azmenu", "AZ Menu", "jokerclient", "Joker Client", "bananamenu", "Banana Menu", "barkmenu", "Bark Menu", "juulmenu", "Juul",
            "mangomenu", "Mango", "spectralmenu", "Spectral", "phantommenu", "Phantom", "destinymenu", "Destiny", "cyclonemenu", "Cyclone",
            "wyvernmenu", "Wyvern", "elixirmenu", "Elixir", "shizuku", "Shizuku Menu", "galacticmenu", "Galactic Menu", "obsidianmenu", "Obsidian",
            "violetmenu", "Violet", "oblivionmenu", "Oblivion", "resurgencemenu", "Resurgence", "euphoriamenu", "Euphoria", "xyfer", "Xyfer",
            "chudmenu", "Chud Menu", "femboyclient", "Femboy Client", "vividmenu", "Vivid", "untitledmenu", "Untitled", "atlasmenu", "Atlas",
            "67uractuallysoweird", "Malachi Menu", "goldentrophy", "Goldentrophy Menu", "nuggetpad", "Nugget Pad", "simplicitymenu", "Simplicity",
            "clickbaitmenu", "Clickbait", "zlothssimplemenu", "Zloth's Simple Menu", "gorillabuddies", "Gorilla Buddies", "morphinemenu", "Morphine",
            "hyperionmenu", "Hyperion", "tenacitymenu", "Tenacity", "solsticemenu", "Solstice", "sakuramenu", "Sakura", "illusionmenu", "Illusion",
            "riftmenu", "Rift", "usamenu", "USA Menu", "blazemenu", "Blaze", "bloodlustmenu", "Bloodlust", "quickuimenu", "Quick UI", "voidmenu", "Void",
            "orbitmenu", "Orbit", "cronosmenu", "Cronos", "eluxmenu", "Elux", "mistmenu", "Mist", "explicitmenu", "Explicit Menu", "envisionmenu", "Envision",
            "asteroidmenu", "Asteroid", "eyerockmenu", "Eye Rock", "genesismenu", "ShibaGT Genesis", "chqser", "Chqser", "hiddenmenu", "Hidden Menu", "r3menu", "R3 Menu"
        };

        public static readonly string[] Checks = Every();
        static string[] Every()
        {
            var list = new List<string>(Own);
            list.AddRange(ReportReader.All); list.AddRange(TamperReader.All); list.AddRange(ChannelReader.Names); list.Add(ActionReader.Repeats); list.Add(ActionReader.Strange); list.Add(ArmTracker.WorldScale);
            return list.ToArray();
        }
        static string[] Own { get { return new[]
        {
            "Speed Boost", "Pull Mod", "Over the speed cap", "Extreme speed", "Long arms / world scale", "Changed predictions", "Changed headset timing", "Unknown mod message", "Spinning head", "Unowned cosmetics",
            "Name too long", "Empty name", "Name changed in the room", "Impossible color", "Impossible FPS", "Property flood", "Unknown property",
            BypassReader.LowGravity, BypassReader.Teleporting, BypassReader.Walls, BypassReader.FarTags, BypassReader.Outside, BypassReader.Wiped, BypassReader.Missing, BypassReader.Hidden,
            TrafficReader.Platforms, TrafficReader.Projectiles, TrafficReader.Rig, TrafficReader.Flood, TrafficReader.FakeHost, TrafficReader.Deletes, TrafficReader.Objects, TrafficReader.Info, Watch.FrozenFps, Watch.Colors
        }; } }
        static readonly string[] EventCommands = { "rig", "platformSpawn", "platformDespawn", "sendProjectile", "sendSnowball" };

        public int NameCount { get { return MenuNames.Length / 2 + Library.TitleCount; } }
        public int IdCount { get { return Library.IdCount; } }
        public int WordCount { get { return MenuWords.Length; } }
        public int MessageCount { get { return EventCommands.Length + 1; } }
        public int DetectorCount { get { return Count + IdCount + NameCount + WordCount + MessageCount + Checks.Length + ActionReader.Actions.Length; } }
        public int ModCount
        {
            get
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in entries.Values) names.Add(Library.Root(e.Name));
                foreach (var n in Library.Names) names.Add(Library.Root(n));
                for (int i = 1; i < MenuNames.Length; i += 2) names.Add(Library.Root(MenuNames[i]));
                return names.Count;
            }
        }
        static readonly string[] MenuWords = { "menu", "cheat", "hack", "client", "paiduser", "freeuser", "solstice", "hyperion", "tenacity", "morphine", "modded" };

        static Detection MatchMenuName(string key)
        {
            var sb = new StringBuilder();
            foreach (char c in key) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            string flat = sb.ToString();
            for (int i = 0; i < MenuNames.Length; i += 2)
                if (flat.Contains(MenuNames[i]))
                    return new Detection { Severity = Severity.Cheat, Name = MenuNames[i + 1], Reason = "Property carries the menu's name: \"" + Clean.Text(key, 80) + "\"" };
            var listed = Library.Match(key);
            if (listed != null) return listed;
            foreach (var w in MenuWords)
                if (flat.Contains(w))
                    return new Detection { Severity = Severity.Suspicious, Name = "Menu? " + Clean.Text(key, 22), UnknownKey = key, Reason = "Unlisted property that sounds like a menu: \"" + Clean.Text(key, 80) + "\"" };
            return null;
        }

        public static Detection MatchEvent(byte code, string command)
        {
            bool hit = code == 53 && Array.IndexOf(EventCommands, command) >= 0
                || code == 74 && command == "indicator";
            return !hit ? null : new Detection
            {
                Severity = Severity.Cheat, Name = "ii's Stupid Menu",
                Reason = "Sent the menu's own network message (event " + code + ", \"" + command + "\")"
            };
        }

        public static bool StrangeEvent(byte code) { return code > 20 && code < 50 || code > 53 && code < 100 && code != 74 || code > 103 && code < 170; }

        public Detection MatchKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string k = key.Trim();
            if (k.Length == 0 || Vanilla.Contains(k)) return null;
            Entry e;
            if (entries.TryGetValue(k, out e))
                return new Detection { Severity = e.Severity, Name = e.Name, Reason = "Known signature: property \"" + Clean.Text(k, 80) + "\"" };
            var named = MatchMenuName(k);
            if (named != null) return named;
            return new Detection
            {
                Severity = Severity.Suspicious,
                Name = "Unknown: " + Clean.Text(k, 22),
                UnknownKey = key,
                Reason = "Property the base game does not set: \"" + Clean.Text(k, 80) + "\""
            };
        }

        public static bool IsVanilla(string key) { return Vanilla.Contains(key); }

        public static bool LooksVanilla(int holders, int players) { return holders >= 3 && holders * 2 > players; }

        public static Detection Odd(string name, string reason) { return new Detection { Severity = Severity.Suspicious, Name = name, Reason = reason }; }

        public static Detection CheckName(string nick)
        {
            if (nick != null && nick.Trim().Length == 0) return Odd("Empty name", "Nickname is blank, which the game does not allow");
            if (nick == null || nick.Length <= 12) return null;
            return new Detection
            {
                Severity = Severity.Suspicious,
                Name = "Name too long",
                Reason = "Nickname has " + nick.Length + " characters, the game allows 12"
            };
        }
    }

    public static class Headset
    {
        const int Prediction = 256 | 512 | 1024 | 8192, Timing = 1 | 2;
        static readonly int[] Rates = { 60, 72, 80, 90, 100, 120, 144 };

        static bool OnPc(string platform) { return platform != null && (platform.StartsWith("Steam") || platform.IndexOf("PC", StringComparison.OrdinalIgnoreCase) >= 0); }
        public static string Predictions(int flags, int target, string platform)
        {
            return (flags & Prediction) != 0 ? "Changed" : OnPc(platform) ? "Hidden on PC" : target <= 0 ? "Checking..." : "Normal";
        }
        public static Detection Check(int flags)
        {
            if ((flags & Prediction) != 0) return Signatures.Odd("Changed predictions", "Their headset reports that hand prediction is not the default. That takes developer tools or a tweaking app");
            return (flags & Timing) != 0 ? Signatures.Odd("Changed headset timing", "Their headset reports changed frame timing. That takes developer tools or a tweaking app") : null;
        }
        public static int Nearest(int fps) { foreach (int r in Rates) if (Math.Abs(fps - r) <= 2) return r; return 0; }
        public static string Rate(int hertz, int target, string platform)
        {
            if (!OnPc(platform) && target > 0) return target + " Hz";
            return hertz > 0 ? "About " + hertz + " Hz" : "Checking...";
        }
    }

    public static class Oddities
    {
        public static Detection Color(float r, float g, float b)
        {
            const float Lo = -0.01f, Hi = 1.01f;
            return r >= Lo && r <= Hi && g >= Lo && g <= Hi && b >= Lo && b <= Hi ? null
                : Signatures.Odd("Impossible color", "Player color is outside what the game allows (" + r.ToString("0.0") + ", " + g.ToString("0.0") + ", " + b.ToString("0.0") + ")");
        }
        public static Detection Fps(int fps) { return fps >= 0 && fps <= 255 ? null : Signatures.Odd("Impossible FPS", "Reports " + fps + " FPS, so the number is faked"); }
        public static Detection PropertyCount(int n) { return n <= 25 ? null : Signatures.Odd("Property flood", "Publishes " + n + " properties. The game uses fewer than 10"); }
        public static Detection NameChange(string from, string to)
        {
            return Signatures.Odd("Name changed in the room", "Was \"" + Clean.Text(from, 20) + "\", now \"" + Clean.Text(to, 20) + "\"");
        }
        static string Span(int days) { return days < 60 ? days + (days == 1 ? " day" : " days") : days < 730 ? days / 30 + " months" : days / 365 + "y " + days % 365 / 31 + "m"; }
        public static string AtLeast(int days) { return "At least " + Span(days) + " old"; }
        public static string Age(DateTime created, DateTime now)
        {
            int days = Math.Max(0, (int)(now - created).TotalDays);
            string age = Span(days);
            return created.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + " (" + age + ")";
        }
    }

    public sealed class MotionTracker
    {
        public struct Input
        {
            public float Dt, Horizontal, Vertical, Scale, SpeedCap, HeadTurn;
            public bool Hanging;
        }

        public const float ExtremeSpeed = 16f, TeleportMetres = 8f, Window = 1f;
        readonly Queue<float[]> recent = new Queue<float[]>();
        float time, across, fast, extreme, spin;
        public float Speed { get; private set; }
        public float TopSpeed { get; private set; }

        public void Reset() { recent.Clear(); time = across = fast = extreme = spin = 0; Speed = 0; }

        public Detection Sample(Input s)
        {
            if (s.Dt <= 0f) return null;
            float scale = s.Scale < 0.05f ? 1f : s.Scale;
            if (s.Horizontal > TeleportMetres || Math.Abs(s.Vertical) > TeleportMetres) { Reset(); return null; }

            recent.Enqueue(new[] { s.Dt, s.Horizontal });
            time += s.Dt; across += s.Horizontal;
            while (time > Window + 0.05f && recent.Count > 1) { var o = recent.Dequeue(); time -= o[0]; across -= o[1]; }
            bool full = time > Window * 0.8f;
            Speed = full ? across / time / Math.Max(1f, scale) : 0f;
            TopSpeed = Math.Max(TopSpeed, Speed);

            fast = full && !s.Hanging && Speed > s.SpeedCap * 1.15f + 0.4f ? fast + s.Dt : 0;
            extreme = full && Speed > ExtremeSpeed ? extreme + s.Dt : 0;
            spin = s.HeadTurn > 60f ? spin + s.Dt : 0;

            if (extreme >= 1.5f) { extreme = 0; return Signatures.Odd("Extreme speed", "Held " + Speed.ToString("0.0") + " m/s, far over the cap of " + s.SpeedCap.ToString("0.0") + ". Gliders and launchers can also cause this"); }
            if (fast >= 1.5f) { fast = 0; return Signatures.Odd("Over the speed cap", "Held " + Speed.ToString("0.0") + " m/s, the cap here is " + s.SpeedCap.ToString("0.0") + ". Gliders, slides and launchers can also cause this"); }
            if (spin >= 2f) { spin = 0; return Signatures.Odd("Spinning head", "Head turned over 600 degrees a second for 2 seconds"); }
            return null;
        }
    }

    public sealed class ArmTracker
    {
        public const float Limit = 1.12f, Memory = 45f, LongestReach = 1.2f, SwingSpeed = 1.2f, Jump = 0.8f, Alike = 0.25f;
        public const int Needed = 4;

        sealed class Arm
        {
            float x, y, z, still, settle, outside, peak, quick;
            bool has, reaching, spoiled;
            readonly List<float[]> reaches = new List<float[]>();
            public bool Lost { get { return still > 1f || settle > 0f || outside > LongestReach; } }
            public int Count { get { return reaches.Count; } }
            public float Top;

            public void Forget() { has = reaching = spoiled = false; still = settle = outside = 0; reaches.Clear(); }

            public bool Sample(float now, float dt, float px, float py, float pz)
            {
                float d = (float)Math.Sqrt(px * px + py * py + pz * pz);
                float dx = px - x, dy = py - y, dz = pz - z, moved = has ? (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) : 0f;
                x = px; y = py; z = pz; has = true;
                reaches.RemoveAll(r => now - r[0] > Memory);
                still = moved / dt < 0.02f ? still + dt : 0f;
                settle = moved > Jump ? 1.5f : Math.Max(0f, settle - dt);
                quick = Math.Max(moved / dt, quick - 6f * dt);
                if (settle > 0f) spoiled = true;
                if (d > Limit)
                {
                    if (!reaching) { reaching = true; peak = 0; spoiled = settle > 0f || still > 0.3f; }
                    peak = Math.Max(peak, d); outside += dt;
                    if (outside > LongestReach || still > 0.4f) spoiled = true;
                    return false;
                }
                outside = 0f;
                if (!reaching) { if (!Lost) Top = Math.Max(Top, d); return false; }
                if (d > Limit * 0.93f) return false;
                reaching = false;
                if (spoiled || quick < SwingSpeed) return false;
                reaches.Add(new[] { now, peak });
                Top = Math.Max(Top, peak);
                return true;
            }

            public bool Steady(out float usual)
            {
                usual = 0;
                if (reaches.Count < Needed) return false;
                var p = new List<float>();
                foreach (var r in reaches) p.Add(r[1]);
                p.Sort();
                for (int i = p.Count - Needed; i < p.Count; i++) usual += p[i] / Needed;
                return p[p.Count - 1] - p[p.Count - Needed] < Alike;
            }
        }

        public const string WorldScale = "World scale", LongArms = "Long arms / world scale";
        const int Enough = 600;
        readonly int[] reach = new int[80];
        int samples;
        string named;
        void Note(float d) { reach[Math.Min(reach.Length - 1, (int)(d / 0.05f))]++; samples++; }
        float Usual { get { int sum = 0; for (int i = 0; i < reach.Length; i++) { sum += reach[i]; if (sum * 5 >= samples) return (i + 0.5f) * 0.05f; } return 0f; } }

        public int Guess(out float times)
        {
            float l, r; times = 1f;
            bool far = left.Steady(out l) & right.Steady(out r) && Math.Abs(l - r) <= Alike;
            if (!far) return samples < Enough ? 0 : 1;
            float top = (l + r) / 2; times = top / Limit;
            return samples < Enough ? 0 : Usual / top < 0.48f ? 3 : 2;
        }

        readonly Arm left = new Arm(), right = new Arm();
        float now;
        public float Top { get { return Math.Max(left.Top, right.Top); } }
        public int Reaches { get { return Math.Min(left.Count, right.Count); } }
        public string Tracking { get { return left.Lost && right.Lost ? "Hands not moving" : left.Lost ? "Left hand lost" : right.Lost ? "Right hand lost" : "Both hands ok"; } }
        public bool Lost { get { return left.Lost || right.Lost; } }
        public void Reset() { left.Forget(); right.Forget(); }

        public Detection Sample(float dt, float scale, float lx, float ly, float lz, float rx, float ry, float rz)
        {
            if (dt <= 0f || dt > 0.3f) { Reset(); return null; }
            if (scale < 0.05f) scale = 1f;
            now += dt;
            bool a = left.Sample(now, dt, lx / scale, ly / scale, lz / scale), b = right.Sample(now, dt, rx / scale, ry / scale, rz / scale);
            if (!Lost) { Note((float)Math.Sqrt(lx * lx + ly * ly + lz * lz) / scale); Note((float)Math.Sqrt(rx * rx + ry * ry + rz * rz) / scale); }
            float l, r;
            if (!a && !b || !left.Steady(out l) || !right.Steady(out r) || Math.Abs(l - r) > Alike) return null;
            int times = left.Count + right.Count;
            float size;
            int kind = Guess(out size);
            if (kind == 0) return null;
            if (named == null) named = kind == 3 ? WorldScale : LongArms;
            return Signatures.Odd(named, (named == WorldScale ? "Every hand movement is bigger, not only the far ones, which fits world scale. Some long arm mods look the same. " : "") + "Both hands swung out to about " + ((l + r) / 2).ToString("0.00") + " m from the head, " + times + " times in " + (int)Memory
                + " seconds. Normal is under " + Limit.ToString("0.00") + ". Frozen, jumping and lost hands are not counted. Stilts can also cause this");
        }
    }

    public static class Platforms
    {
        public static string Describe(string reported, ICollection<string> ownedItems)
        {
            string p = (reported ?? "").Trim().ToLowerInvariant();
            if (p.Contains("steam")) return "Steam";
            if (p.Contains("quest") || p.Contains("android")) return "Meta Quest";
            if (p.Contains("oculus") || p.Contains("rift") || p.Contains("meta")) return "Meta PC";
            if (p.Contains("ps")) return "PlayStation";
            if (p.Contains("pico")) return "Pico";
            if (p.Length > 0) return Clean.Text(reported, 12);
            if (ownedItems == null || ownedItems.Count == 0) return "Unknown";
            foreach (var i in ownedItems) if (i.StartsWith("S. FIRST LOGIN", StringComparison.OrdinalIgnoreCase)) return "Steam?";
            return "Meta?";
        }
    }

    public sealed class EvidenceSubject
    {
        public string Name, UserId, Platform;
        public int Fps, Actor;
        public DateTime FirstSeen;
        public DateTime? Created;
        public float TopSpeed, SpeedCap, TopReach;
        public int OldestItem, Hertz, Ping, HeadsetFlags;
        public List<Detection> Detections = new List<Detection>();
        public Dictionary<string, string> Properties = new Dictionary<string, string>();
    }

    public static class Evidence
    {
        public static string Build(DateTime now, string room, IEnumerable<EvidenceSubject> people, string screenshot)
        {
            var sb = new StringBuilder();
            sb.AppendLine("FOZZYS MOD CHECKER - EVIDENCE REPORT");
            sb.AppendLine("Saved:      " + now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            sb.AppendLine("Room:       " + (string.IsNullOrEmpty(room) ? "(not in a room)" : Clean.Text(room)));
            sb.AppendLine("Screenshot: " + (screenshot ?? "none"));
            foreach (var p in people)
            {
                sb.AppendLine().AppendLine("----------------------------------------");
                sb.AppendLine("Player:     " + Clean.Text(p.Name));
                sb.AppendLine("Player ID:  " + Clean.Text(p.UserId, 80));
                sb.AppendLine("Platform:   " + p.Platform + "    FPS: " + p.Fps + "    Actor: " + p.Actor);
                sb.AppendLine("Account:    " + (p.Created == null ? p.OldestItem > 0 ? Oddities.AtLeast(p.OldestItem) : "creation date unknown" : "created " + Oddities.Age(p.Created.Value, now.ToUniversalTime())));
                if (p.SpeedCap > 0) sb.AppendLine("Movement:   top speed " + p.TopSpeed.ToString("0.0") + " m/s (cap " + p.SpeedCap.ToString("0.0") + "), longest reach " + p.TopReach.ToString("0.00") + " m");
                sb.AppendLine("First seen: " + p.FirstSeen.ToString("HH:mm:ss"));
                sb.AppendLine("Detections: " + (p.Detections.Count == 0 ? "none" : ""));
                foreach (var d in p.Detections)
                    sb.AppendLine("  [" + d.Severity.ToString().ToUpperInvariant() + "] " + d.Name + " @ " + d.FirstSeen.ToString("HH:mm:ss") + " - " + d.Reason);
                sb.AppendLine("Player properties:" + (p.Properties.Count == 0 ? " none" : ""));
                foreach (var kv in p.Properties) sb.AppendLine("  " + Clean.Text(kv.Key, 80) + " = " + Clean.Text(kv.Value, 120));
            }
            sb.AppendLine().AppendLine("Notes for moderators: CHEAT and MOD entries are signature matches on properties the player's client");
            sb.AppendLine("published. Those can be faked. SUSPICIOUS entries are hints that have innocent explanations.");
            return sb.ToString();
        }

        public static string Write(string folder, string label, DateTime now, string text)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, BaseName(label, now) + ".txt");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return path;
        }

        public static string BaseName(string label, DateTime now) { return now.ToString("yyyy-MM-dd_HHmmss_fff") + "_" + Clean.FileName(label); }
    }
}
