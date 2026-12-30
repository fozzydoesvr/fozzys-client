using System;
using System.Collections.Generic;

namespace FozzysModChecker
{
    public sealed class Record
    {
        public DateTime Time;
        public string Who, UserId, Room;
        public Detection Found;
    }

    public static class Watch
    {
        public const string Menus = "Known menus", Mods = "Known mods", Messages = "Menu messages", Unknown = "Unknown property";
        public const string Installed = "Mod found", MenuFound = "Menu found", Suspicious = "Suspicious", InUse = "Being used", Confirmed = "Confirmed exploit";

        static readonly HashSet<string> Used = new HashSet<string>
        {
            "Speed Boost", "Pull Mod", "Over the speed cap", "Extreme speed", ArmTracker.LongArms, ArmTracker.WorldScale, "Spinning head", BypassReader.LowGravity, BypassReader.Teleporting,
            BypassReader.Walls, BypassReader.FarTags, BypassReader.Outside, TrafficReader.Flood, TrafficReader.Objects, TrafficReader.Info, Colors, ActionReader.Repeats, TamperReader.VoiceCrash, TamperReader.Editor
        };
        static readonly HashSet<string> Proven = new HashSet<string> { TrafficReader.Platforms, TrafficReader.Projectiles, TrafficReader.Rig, TrafficReader.FakeHost, TrafficReader.Deletes, TamperReader.Bypasser, TamperReader.Eraser, TamperReader.Framer, TamperReader.Kick, TamperReader.Spawner };
        static readonly HashSet<string> Weak = new HashSet<string>
        {
            "Changed headset timing", "Unowned cosmetics", "Name changed in the room", "Name too long", "Over the speed cap", FrozenFps, BypassReader.Missing, TrafficReader.Objects
        };
        public const string FrozenFps = "Faked FPS", Colors = "Flashing color";

        public static readonly string[] All = Build();
        static HashSet<string> off = new HashSet<string>();
        static string read;

        static string[] Build()
        {
            var all = new List<string> { Menus, Mods, Messages };
            all.AddRange(Signatures.Checks);
            return all.ToArray();
        }

        public static readonly string[] Groups = { "Menus and mod names", "Bypass and tampering", "Movement", "Network", "Game cheat checks", "Spam", "Player info" };
        static readonly HashSet<string> Names = new HashSet<string> { Menus, Mods, Messages, Unknown, "Unknown mod message", BypassReader.Wiped, BypassReader.Missing, BypassReader.Hidden };
        static readonly HashSet<string> Net = new HashSet<string> { TrafficReader.Platforms, TrafficReader.Projectiles, TrafficReader.Rig, TrafficReader.Flood, TrafficReader.FakeHost, TrafficReader.Deletes, TrafficReader.Objects, TrafficReader.Info };

        public static string GroupOf(string detector)
        {
            if (Array.IndexOf(TamperReader.All, detector) >= 0 || detector == BypassReader.Wiped || detector == BypassReader.Missing || detector == BypassReader.Hidden) return Groups[1];
            if (Array.IndexOf(ChannelReader.Names, detector) >= 0 || detector == ActionReader.Repeats) return Groups[5];
            if (detector == ActionReader.Strange) return Groups[3];
            return Names.Contains(detector) ? Groups[0] : Net.Contains(detector) ? Groups[3] : Array.IndexOf(ReportReader.GameNames, detector) >= 0 ? Groups[4]
                : Array.IndexOf(ReportReader.SpamNames, detector) >= 0 ? Groups[5] : detector != Colors && Used.Contains(detector) ? Groups[2] : Groups[6];
        }

        public static string DetectorOf(Detection d)
        {
            if (d.UnknownKey != null) return Unknown;
            foreach (string check in Signatures.Checks) if (d.Name.StartsWith(check, StringComparison.Ordinal)) return check;
            if (d.Reason != null && d.Reason.StartsWith("Sent the menu's", StringComparison.Ordinal)) return Messages;
            return d.Severity == Severity.Mod ? Mods : Menus;
        }

        public static string StageOf(Detection d)
        {
            string by = DetectorOf(d);
            if (by == Messages || Proven.Contains(by)) return Confirmed;
            if (Used.Contains(by) || Array.IndexOf(ReportReader.All, by) >= 0 || Array.IndexOf(ChannelReader.Names, by) >= 0) return InUse;
            if (by == Mods) return Installed;
            return by == Menus && d.Severity == Severity.Cheat ? MenuFound : Suspicious;
        }

        public static string SureOf(Detection d)
        {
            string by = DetectorOf(d);
            if (by == Messages || Proven.Contains(by)) return "High";
            if (by == Menus || by == Mods) return d.Severity == Severity.Suspicious ? "Low" : d.Reason != null && d.Reason.StartsWith("Known signature", StringComparison.Ordinal) || d.Reason != null && d.Reason.Contains("own plugin ID") ? "High" : "Medium";
            return Weak.Contains(by) || by == Unknown ? "Low" : "Medium";
        }

        public static string Verdict(List<Detection> found)
        {
            bool menu = false, used = false, proven = false, odd = false;
            foreach (var d in found)
            {
                string stage = StageOf(d);
                menu |= stage == MenuFound; used |= stage == InUse; proven |= stage == Confirmed; odd |= stage == Suspicious;
            }
            return proven ? "Confirmed exploit" : menu && used ? "Has a menu and seems to use it" : menu ? "Has a menu, not seen using it" : used ? "Seems to use cheats, no menu name" : odd ? "Suspicious, not proven" : found.Count > 0 ? "Normal mods only" : "Nothing found";
        }

        public static void Load(string saved)
        {
            if (saved == read) return;
            read = saved;
            var next = new HashSet<string>();
            foreach (string part in (saved ?? "").Split(';')) if (Array.IndexOf(All, part.Trim()) >= 0) next.Add(part.Trim());
            off = next;
        }

        public static bool On(string detector) { return !off.Contains(detector); }
        public static int OffCount { get { return off.Count; } }

        public static string Flip(string detector)
        {
            var list = new List<string>();
            foreach (string d in All) if (off.Contains(d) != (d == detector)) list.Add(d);
            return string.Join(";", list.ToArray());
        }

        public static string FlipGroup(string group, bool on)
        {
            var list = new List<string>();
            foreach (string d in All) if (GroupOf(d) == group ? !on : off.Contains(d)) list.Add(d);
            return string.Join(";", list.ToArray());
        }

        public static string FlipAll() { return off.Count > 0 ? "" : string.Join(";", All); }

        public static bool Add(List<Record> history, Record r)
        {
            foreach (var o in history) if (o.UserId == r.UserId && o.Room == r.Room && o.Found.Name == r.Found.Name) return false;
            history.Insert(0, r);
            if (history.Count > 200) history.RemoveAt(history.Count - 1);
            return true;
        }
    }

    public sealed class TrafficReader
    {
        public const string Platforms = "Menu platforms", Projectiles = "Projectile spawner", Rig = "Ghost rig", Flood = "Message flood", FakeHost = "Fake host message", Deletes = "Deletes other players", Objects = "Object spam", Info = "Info spam";
        const int FloodRate = 60, InfoRate = 10, ObjectRate = 15;

        int calls, updates, spawned, floodFor, infoFor, second, worst;
        readonly int[] spawns = new int[10];
        public int FakeHosts, Deleted;
        public readonly HashSet<string> Features = new HashSet<string>();

        public readonly ActionReader Acts = new ActionReader();
        public readonly ChannelReader Channels = new ChannelReader();
        public readonly TamperReader Tamper = new TamperReader();
        public void Call() { calls++; }
        public void Update() { updates++; }
        public void Spawn() { spawned++; }
        public void Command(string command)
        {
            if (command == "platformSpawn" || command == "platformDespawn") Features.Add(Platforms);
            else if (command == "sendProjectile" || command == "sendSnowball") Features.Add(Projectiles);
            else if (command == "rig") Features.Add(Rig);
        }

        public void Second(List<Detection> found)
        {
            floodFor = calls > FloodRate ? floodFor + 1 : 0; worst = Math.Max(worst, calls);
            infoFor = updates > InfoRate ? infoFor + 1 : 0;
            spawns[second++ % spawns.Length] = spawned;
            int objects = 0; foreach (int n in spawns) objects += n;
            if (floodFor >= 3) found.Add(Signatures.Odd(Flood, "Sent up to " + worst + " game actions a second for 3 seconds. Lag and crash mods do that"));
            if (infoFor >= 3) found.Add(Signatures.Odd(Info, "Changed their player info over " + InfoRate + " times a second for 3 seconds. The normal game rarely changes it"));
            if (objects > ObjectRate) found.Add(Signatures.Odd(Objects, "Spawned " + objects + " network objects in 10 seconds"));
            if (FakeHosts >= 2) found.Add(new Detection { Severity = Severity.Cheat, Name = FakeHost, Reason = "Sent tag messages that only the room host may send, " + FakeHosts + " times, while someone else was host" });
            if (Deleted >= 1) found.Add(new Detection { Severity = Severity.Cheat, Name = Deletes, Reason = "Told the room to delete another player's objects without being the host. Kick and invisibility exploits do that" });
            foreach (string f in Features) found.Add(new Detection { Severity = Severity.Cheat, Name = f, Reason = "ii's Stupid Menu sent the network message for this feature, so it was used" });
            Acts.Second(found); Channels.Second(found); Tamper.Second(found);
            calls = updates = spawned = 0;
        }
    }

    public sealed class StillReader
    {
        int fps, same, changes, scans;
        float r, g, b;
        bool started;

        public Detection Fps(int now, bool usual)
        {
            same = now == fps ? same + 1 : 0; fps = now;
            return now <= 5 || usual || same < 90 ? null : Signatures.Odd(Watch.FrozenFps, "Reported exactly " + now + " FPS for a minute and a half. Real FPS moves around, so this may be a fake number");
        }

        public Detection Color(float x, float y, float z)
        {
            if (started && (Math.Abs(x - r) + Math.Abs(y - g) + Math.Abs(z - b)) > 0.02f) changes++;
            started = true; r = x; g = y; b = z;
            if (++scans >= 15) { int n = changes; scans = changes = 0; if (n >= 12) return Signatures.Odd(Watch.Colors, "Changed color " + n + " times in 15 seconds. Color strobe mods do that"); }
            return null;
        }
    }
}
