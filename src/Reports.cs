using System;
using System.Collections.Generic;

namespace FozzysModChecker
{
    public sealed class ReportReader
    {
        const string Spam = "too many rpc calls!";
        public const string OtherGame = "Other game check", OtherSpam = "Action spam";

        static readonly string[] Game =
        {
            "extremely far tag", "Impossible tag", "3", "Tagged someone from farther away than the game allows",
            "game manager", "Game mode hijack", "1", "Tried to create or replace the room's game mode",
            "creating rigs", "Fake player bodies", "1", "Tried to create a player body that isn't theirs",
            "multiple vrrigs", "Fake player bodies", "1", "Tried to create more than one player body",
            "bad net obj creation", "Fake game objects", "2", "Tried to create an object the game does not allow",
            "rc instantiate", "RC vehicle exploit", "2", "Created an RC vehicle that isn't theirs",
            "nan rc hit", "RC vehicle exploit", "2", "Sent an impossible RC vehicle hit",
            "Non Cosmetic Hand Item", "Hand item exploit", "2", "Forced a hand item with bad data",
            "update cosmetics", "Cosmetic exploit", "2", "Changed cosmetics with bad data",
            "geode effect", "Geode exploit", "2", "Forced a geode effect with bad data",
            "hand tap", "Hand tap exploit", "3", "Played tap sounds with bad data",
            "sent drum", "Drum exploit", "3", "Played the drums with bad data",
            "self only instrument", "Instrument exploit", "3", "Played an instrument with bad data",
            "splash effect", "Splash exploit", "3", "Made water splashes with bad data",
            "native size", "Size exploit", "2", "Changed player size with bad data",
            "LaunchPlayer when", "Launching players", "2", "Launched players without being the guardian",
            "ShowSlamEffect when", "Fake guardian slam", "2", "Used the guardian slam without being the guardian",
            "ShowSlapEffects when", "Fake guardian slap", "2", "Used the guardian slap without being the guardian",
            "SetOwnershipFromMasterClient", "Ownership stealing", "2", "Took control of game objects like only the host may",
            "TriggerAttractAnim", "Fortune teller exploit", "2", "Controlled the fortune teller like only the host may",
            "Fortune when", "Fortune teller exploit", "2", "Controlled the fortune teller like only the host may",
            "invalid sound effect", "Broken sounds", "2", "Sent a sound that does not exist",
            "invalid status", "Fake status effect", "2", "Sent a status effect that does not exist",
            "invalid projectile state", "Broken projectiles", "3", "Threw something with impossible data",
            "invlProj", "Broken projectiles", "3", "Threw something with impossible data",
            "projectile error", "Broken projectiles", "3", "Threw something with impossible data",
            "invalid catch state", "Broken catches", "3", "Caught something with impossible data",
            "invalid impact state", "Broken impacts", "3", "Hit something with impossible data",
            "possible kick attempt", "Kick attempt", "2", "Sent group join messages the way kick mods do",
            "evading the name ban", "Name ban evasion", "1", "Uses a name trick to get around a banned name",
            "reactor", "Reactor exploit", "3", "Used a reactor from too far away or one that does not exist",
            "Reason:", "Ball game exploit", "3", "Broke the rules of the ball game's messages"
        };

        static readonly string[] Actions =
        {
            "handtap", "Tap sound spam", "ontap", "Tap sound spam", "drum", "Drum spam", "instrument", "Instrument spam", "splash", "Splash spam", "geode", "Geode spam",
            "slam", "Guardian spam", "slap", "Guardian spam", "guardian", "Guardian spam", "launchplayer", "Guardian spam", "tag", "Tag spam", "cosmetic", "Cosmetic spam", "tryon", "Cosmetic spam",
            "noobmaterial", "Color spam", "materialcolor", "Color spam", "projectile", "Projectile spam", "slingshot", "Projectile spam", "balloon", "Projectile spam", "party", "Party spam", "nearby", "Party spam",
            "friend", "Friend request spam", "critter", "Critter spam", "creature", "Critter spam", "piece", "Building block spam", "shelf", "Building block spam", "plot", "Building block spam",
            "ball", "Ball spam", "velocity", "Rope spam", "rope", "Rope spam", "door", "Door and button spam", "button", "Door and button spam", "elevator", "Door and button spam", "press", "Door and button spam",
            "ownership", "Ownership spam", "entity", "Entity spam", "item", "Entity spam", "race", "Race and timer spam", "timer", "Race and timer spam",
            "weather", "Weather and time spam", "timeofday", "Weather and time spam", "fortune", "Fortune teller spam", "status", "Status effect spam", "sound", "Sound effect spam"
        };

        static readonly string[] Ignore = { "NmError", "empty rig", "gorvity", "wack rad", "invalid RPC stuff", "missing player", "too many players", "room host", "invalid room", "invalid game mode" };

        public static readonly string[] GameNames = Names(Game, 4, OtherGame), SpamNames = Names(Actions, 2, OtherSpam);
        public static readonly string[] All = Join();

        static string[] Names(string[] from, int step, string last)
        {
            var list = new List<string>();
            for (int i = 1; i < from.Length; i += step) if (!list.Contains(from[i])) list.Add(from[i]);
            list.Add(last);
            return list.ToArray();
        }

        static string[] Join()
        {
            var list = new List<string>(GameNames);
            list.AddRange(SpamNames);
            return list.ToArray();
        }

        sealed class Tally { public int Count, Second = int.MinValue; public double First; }
        readonly Dictionary<string, Tally> seen = new Dictionary<string, Tally>();

        public Detection Add(string reason, double now)
        {
            if (string.IsNullOrEmpty(reason) || reason.Trim().Length < 3) return null;
            foreach (string skip in Ignore) if (Has(reason, skip)) return null;
            string name, what; int need;
            if (reason.StartsWith(Spam, StringComparison.OrdinalIgnoreCase))
            {
                string action = reason.Substring(Spam.Length).Trim();
                name = OtherSpam; need = 3; what = "Sent \"" + Clean.Text(action, 40) + "\" far more often than the game allows, in several different seconds";
                for (int i = 0; i < Actions.Length; i += 2) if (Has(action, Actions[i])) { name = Actions[i + 1]; break; }
            }
            else
            {
                name = OtherGame; need = 3; what = "The game reported: " + Clean.Text(reason, 60);
                for (int i = 0; i < Game.Length; i += 4) if (Has(reason, Game[i])) { name = Game[i + 1]; need = int.Parse(Game[i + 2]); what = Game[i + 3]; break; }
            }
            Tally t;
            if (!seen.TryGetValue(name, out t) || now - t.First > 120) seen[name] = t = new Tally { First = now };
            int second = (int)Math.Floor(now);
            if (second == t.Second) return null;
            t.Second = second;
            return ++t.Count < need ? null : Signatures.Odd(name, what + ". Found by the game's own cheat check" + (need > 1 ? ", " + t.Count + " times" : "") + ". Bad lag can sometimes cause this");
        }

        static bool Has(string text, string part) { return text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
    }
}
