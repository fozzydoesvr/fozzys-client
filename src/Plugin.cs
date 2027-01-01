using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace FozzysModChecker
{
    [BepInPlugin("com.fozzy.modchecker", "Fozzys Mod Checker", "2.4.5")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> NameTags, Alerts, Gun, AutoEvidence, MotionChecks, Sounds, SidePanel, Mini, AccountDates, CamAtComputer, CamLevel, CamTall, CamFollow, PurpleSigns, UpdateBoard, UserCounter;
        internal static ConfigEntry<string> MenuButton, Theme, Shader, MenuHold, Discord, DetectorsOff;
        internal static ConfigEntry<float> GunPitch, MenuTilt, PalmTilt, MenuSize, CamFov, CamNear, CamVoice, CamDistance;
        internal static ConfigEntry<int> CamSmooth, CamHeight, CamFps;
        internal const string HoldInPalm = "In your palm", HoldFloat = "Floating";
        const string BuiltInInvite = "discord.gg/C9UBPk4Qkm";
        internal static string Invite
        {
            get
            {
                string s = Discord.Value.Trim();
                if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8);
                return s.StartsWith("discord.gg/", StringComparison.OrdinalIgnoreCase) || s.StartsWith("discord.com/invite/", StringComparison.OrdinalIgnoreCase) ? s : BuiltInInvite;
            }
        }
        internal static float InviteOpened = -10f;
        internal static bool JustOpened { get { return Time.unscaledTime - InviteOpened < 4f; } }
        internal static void OpenInvite()
        {
            if (JustOpened) return;
            InviteOpened = Time.unscaledTime;
#if SELFTEST
            Log.LogInfo("LOOK would open https://" + Invite);
#else
            Application.OpenURL("https://" + Invite);
#endif
        }
        internal static string DataFolder;
        internal static string StartupMarker { get { return Path.Combine(DataFolder, "startup_in_progress.txt"); } }

        void Awake()
        {
            Log = Logger;
            MenuButton = Config.Bind("Controls", "MenuButton", "X", "Left controller button that opens the menu: X or Y. (ii's Stupid Menu uses Y.)");
            GunPitch = Config.Bind("Controls", "GunPitch", 0f, "Tilts the scan gun beam down by this many degrees.");
            MenuHold = Config.Bind("Menu", "Hold", HoldInPalm, "In your palm or Floating.");
            if (MenuHold.Value != HoldFloat) MenuHold.Value = HoldInPalm;
            MenuTilt = Config.Bind("Menu", "Tilt", 0f, "Tilts the top of the floating menu, in degrees.");
            PalmTilt = Config.Bind("Menu", "PalmTilt", 60f, "Tilts the top of the menu while it sits in your hand, in degrees.");
            MenuSize = Config.Bind("Menu", "Size", 0.9f, "1 is full size.");
            Theme = Config.Bind("Menu", "Theme", "Blossom", "Name of the color theme.");
            Shader = Config.Bind("World", "Shader", Shaders.Off, "Color effect for the headset, the camera and your videos.");
            SidePanel = Config.Bind("Menu", "SidePanel", true, "Tilted panel on the right that pops up when you open a player.");
            Mini = Config.Bind("Menu", "MiniPlayer", true, "Small copy of the open player above the menu.");
            AccountDates = Config.Bind("Features", "AccountDates", true, "Ask the game's account service when each player in the room made their account.");
            CamFov = Config.Bind("Camera", "FOV", 80f, "Field of view.");
            CamSmooth = Config.Bind("Camera", "Smoothness", 4, "0 is off, 3 is smooth, 10 is very slow and floaty.");
            CamNear = Config.Bind("Camera", "NearClip", 0.04f, "Anything closer to the lens than this is not drawn.");
            CamAtComputer = Config.Bind("Camera", "WaitAtComputer", true, "The camera is next to the computer when the game starts.");
            CamLevel = Config.Bind("Camera", "LevelHorizon", false, "Keep the picture straight when your hand or head tilts.");
            CamTall = Config.Bind("Camera", "TallVideo", false, "Upright 9:16 pictures and videos for phones.");
            CamFollow = Config.Bind("Camera", "FollowMe", false, "The camera floats along with you when you let go of it.");
            CamDistance = Config.Bind("Camera", "Distance", 2.2f, "How far away the third person view is.");
            CamHeight = Config.Bind("Camera", "Height", 720, "720 or 1080.");
            CamFps = Config.Bind("Camera", "FPS", 30, "30 or 60.");
            CamVoice = Config.Bind("Camera", "MyVoice", 1.5f, "How loud your own voice is in your videos. 0 leaves it out.");
            PurpleSigns = Config.Bind("Features", "ThemeSigns", true, "Paint the screens and signs in your theme color.");
            UpdateBoard = Config.Bind("Features", "UpdateBoard", true, "Show the thank you message on the update board.");
            Discord = Config.Bind("Features", "Discord", "", "A different Discord invite for the menu and the update board. Empty uses the built-in one.");
            UserCounter = Config.Bind("Features", "UserCounter", true, "Count this copy in the live number on the update board and the menu. Sends one random code that changes every start, nothing about you or your account.");
            Sounds = Config.Bind("Features", "Sounds", true, "The game's own button sounds when a menu button is touched.");
            NameTags = Config.Bind("Features", "NameTags", true, "Name, FPS and platform above every player.");
            Alerts = Config.Bind("Features", "Alerts", true, "Pop-up when a player is detected.");
            Gun = Config.Bind("Features", "ScanGun", false, "Hold right grip to aim, right trigger to select a player.");
            AutoEvidence = Config.Bind("Features", "AutoEvidence", true, "Save a report and screenshot the first time a cheat signature is seen on a player.");
            DetectorsOff = Config.Bind("Features", "DetectorsOff", "", "Detectors you turned off in the menu, separated by semicolons.");
            MotionChecks = Config.Bind("Features", "MotionChecks", true, "Name speed boosts and pull mods, and catch hidden mods by what they do: low gravity, teleporting, going through walls, tagging from far away and impossible speed or reach.");
            DataFolder = Path.Combine(Paths.BepInExRootPath, "FozzysModChecker");

            var sigs = new Signatures();
            try
            {
                Directory.CreateDirectory(DataFolder);
                string custom = Path.Combine(DataFolder, "custom_signatures.txt");
                if (!File.Exists(custom))
                    File.WriteAllText(custom, "# Add your own signatures, one per line:  cheat | property key | display name\r\n# The first word can be cheat, mod or suspicious.\r\n");
                Log.LogInfo("Custom signatures loaded: " + sigs.AddCustom(File.ReadAllLines(custom)));
            }
            catch (Exception e) { Log.LogError("Could not read custom signatures: " + e.Message); }

            if (File.Exists(StartupMarker))
            {
                try { Log.LogError("Last startup did not finish (stopped at: " + File.ReadAllText(StartupMarker).Trim() + "). Mod is off for this launch."); File.Delete(StartupMarker); }
                catch (Exception e) { Log.LogError(e.Message); }
                return;
            }

            var go = new GameObject("FozzysModChecker") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Checker>().Signatures = sigs;
        }
    }

    public sealed class Checker : MonoBehaviour
    {
        static void Step(string name) { File.WriteAllText(Plugin.StartupMarker, name); }
        int framesOk;

        internal Signatures Signatures;
        internal Lobby Lobby;
        internal Pages Pages;
        internal World World;
        internal ScanGun ScanGun;
        internal NameTags Tags;
        internal Toast Toast;
        internal Signs Signs;
        internal static Checker Instance;
        internal readonly Counter Counter = new Counter();
        internal CameraMod Cam;
        internal Shaders Shaders;
        internal MiniPlayer Mini;
        internal Spectator Spectator;
        internal MenuView View;
        readonly HashSet<string> logged = new HashSet<string>();
        bool ready;

        void Init()
        {
            Step("font"); Ui.Init();
            Step("lobby"); Lobby = new Lobby(this);
            Step("world"); World = new World();
            Step("alerts"); Toast = new Toast();
            Step("tags"); Tags = new NameTags();
            Step("menu"); View = new MenuView();
            Step("spectate"); Spectator = new Spectator(View.Root.transform); Mini = new MiniPlayer(View.Root.transform);
            Instance = this;
            Step("signs"); Signs = new Signs();
            Step("camera"); Cam = new CameraMod(this);
            Step("shaders"); Shaders = new Shaders(Cam);
            Step("pages"); Pages = new Pages(this);
            Step("gun"); ScanGun = new ScanGun(this);
            Step("first frames");
            ready = true;
            Plugin.Log.LogInfo("Ready with " + Signatures.DetectorCount + " detectors, " + Signatures.ModCount + " named mods (" + (Signatures.Count + Signatures.IdCount) + " tags, " + (Signatures.NameCount + Signatures.WordCount) + " names, " + Signatures.MessageCount + " messages, " + Signatures.Checks.Length + " checks)");
        }

        void LateUpdate()
        {
            if (!GorillaTagger.hasInstance || !GorillaLocomotion.GTPlayer.hasInstance || NetworkSystem.Instance == null
                || ControllerInputPoller.instance == null || Camera.main == null) return;
            if (!ready)
            {
                if (GorillaTagger.Instance.offlineVRRig == null) return;
                Safe("Init", Init);
                if (!ready) { File.Delete(Plugin.StartupMarker); enabled = false; return; }
            }
            Safe("Lobby", Lobby.Tick);
            Safe("Theme", Ui.TickTheme);
            Safe("World", World.Tick);
            Safe("Counter", Counter.Tick);
            Safe("Signs", Signs.Tick);
            Safe("Camera", Cam.Tick);
            Safe("Shaders", Shaders.Tick);
            Safe("Gun", ScanGun.Tick);
            Safe("Menu", Pages.Tick);
            Safe("Spectate", () => Spectator.Tick(View.Visible));
            Safe("Mini", () => Mini.Tick(Pages.Selected, View.Visible && Pages.OnPlayer && Spectator.Mode == FozzysModChecker.Spectator.View.Off));
            Safe("Tags", () => Tags.Tick(Lobby));
            Safe("Toast", Toast.Tick);
            if (framesOk < 120 && ++framesOk == 120) { File.Delete(Plugin.StartupMarker); Plugin.Log.LogInfo("Startup finished"); StartTests(); }
        }

        void OnEnable() { Application.onBeforeRender += Late; }
        void OnDisable() { Application.onBeforeRender -= Late; }
        [BeforeRenderOrder(32000)]
        void Late() { if (ready && GorillaTagger.hasInstance && Camera.main != null) Safe("Hold", Pages.Hold); }

        void OnApplicationQuit() { if (File.Exists(Plugin.StartupMarker)) File.Delete(Plugin.StartupMarker); if (Cam != null) Cam.StopRecording(4000); var bye = new System.Threading.Thread(Counter.Leave) { IsBackground = true }; bye.Start(); bye.Join(1000); }

        [System.Diagnostics.Conditional("SELFTEST")]
        void StartTests()
        {
#if SELFTEST
            StartCoroutine(SelfTest.Run(this));
#endif
        }

        internal void Safe(string what, Action a)
        {
#if SELFTEST
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { a(); }
            finally { double had; Cost.TryGetValue(what, out had); Cost[what] = had + watch.Elapsed.TotalMilliseconds; }
        }
        internal readonly System.Collections.Generic.Dictionary<string, double> Cost = new System.Collections.Generic.Dictionary<string, double>();
        internal void SafeOld(string what, Action a)
        {
#endif
            try { a(); }
            catch (Exception e) { if (logged.Add(what + e.GetType().Name)) Plugin.Log.LogError(what + " failed: " + e); }
        }
    }
}