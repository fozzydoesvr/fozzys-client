using System;
using System.Collections.Generic;
using System.Text;

namespace FozzysModChecker
{
    public static class Library
    {
        public const string CheatTags =
            "boom.menu.v2=Boom Menu;Gun_Active=Unnamed Menu;Gun_Left=Unnamed Menu;Gun_Sphere=Unnamed Menu;Gun_Style=Unnamed Menu;Gun_Width=Unnamed Menu;" +
            "LarryMenu=Larry Menu;LarryGun=Larry Menu;LarryMap=Larry Menu;LarryMatch=Larry Menu;LarrySkin=Larry Menu;riftix=Riftix;rplat=Riftix;rrole=Riftix;" +
            "UltimateMenu.Face2=Ultimate Menu;UltimateMenu.ObjectPoses1=Ultimate Menu;UltimateMenu.Objects1=Ultimate Menu;UltimateMenu.Ragdoll1=Ultimate Menu;" +
            "zetori=Zetori;iiAdminCosmetic=ii Reborn;iiReborn=ii Reborn;bvunt menu=Bvunt Menu;Haze_V=Haze;Juul_V=Juul;Nebular Paid=Nebular;UsingWraith=Wraith;" +
            "LozarosFREE=Lozaros;lozarosmod=Lozaros;PixelythMenu=Pixelyth;ElDorado=El Dorado Menu;MonkeMenu=Monke Menu;Mango=Mango;CFA=Console For All;" +
            "projlib_enable=Projectile Lib;spoofer by pulse=Property Spoofer;elysorpaid=Elysor;evicteduser=Evicted;ghosteliteuser=Ghost Elite;vantamenu=Vanta;" +
            "xyferuser=Xyfer;fysmenu=Fys Menu;blehuser=Bleh;slientcc=Slient CC;renwo=Renwo;lolmenu=LOL Menu;skidded menu=Skidded Menu;malachistemp=Malachi Menu;" +
            "org.cubic.gorillatag.void=Void;com.oxded.gorillatag.cosmetx=CosmetX;com.goldentrophy.gorillatag.console=Goldentrophy Menu;ObsidianMC=Obsidian;controlfree=Control Free;" +
            "ChqserFree=Chqser;org.Slkyy.gorillatag.menu=Saturn Client;com.deadcourtvr.Dead=Dead Court;com.euph.gorillatag.lol=Canvas GUI;com.nxo.nxoremastered.org=NXO;" +
            "com.f0.mods.nylox.wtf.menu=Nylox;com.alta.gorillatag.unlock=Unlock VIM;com.goldentrophy.gorillatag.forevercosmetx=Forever CosmetX;ASTRE_Temp_V2=Astre;" +
            "XENONTEMP=Xenon;GKongMenu=GKong Menu;ControlMod=Control Menu;org.seralyth.gorillatag.seralythmenu=Seralyth;Juul_=Juul;com.peanut.speedboost=Speed Boost Mod;" +
            "ProjectileLib=Projectile Lib;KahoMod=Kaho Menu;FuzeMod=Fuze Menu;FrizMod=Friz Mod;h1dd3n=Hidden Menu;CCM_V3=CCM V3;hgrhngio=Resurgence;seralythium=Seralyth;" +
            "ur actually so weird for making a mod checker LMAO get a life kid=Malachi Menu" +
            ";CosmeticX=Cosmetic X;ColossalCheatMenu=Colossal Cheat Menu;ColossalCheatMenu V2=Colossal Cheat Menu" +
            ";ShibaGTMenu=ShibaGT;ShibaGTMod=ShibaGT;shibagtv2=ShibaGT;ShibaGTPurple=ShibaGT;ShibaGTLight=ShibaGT;iimenuv2=ii's Stupid Menu;iiCustomMenu=ii's Stupid Menu" +
            ";iiMenuPlus=ii's Stupid Menu;iimenu_free=ii's Stupid Menu;iiMenuPaid=ii's Stupid Menu;iimenu2024=ii's Stupid Menu;Obsidian.lol=Obsidian" +
            ";Oblivion=Oblivion;Resurgence=Resurgence;Asteroid Lite=Asteroid;Coke Cosmetx=Coke CosmetX;Juul=Juul;ColossalCheatMenu V3=Colossal Cheat Menu;voidmenu=Void.Client" +
            ";VoidPro=Void.Client;orbitmenu=Orbit Menu;orbitsigma=Orbit Menu;OrbitPro=Orbit Menu;sigmacheat=Sigma Menu;resurgencemenu=Resurgence;resurgencev2=Resurgence" +
            ";ResurgenceSigma=Resurgence;ResurgenceReborn=Resurgence;violet=Violet Menu;violetv2=Violet Menu;Violet On Top V2=Violet Menu;VioletUser=Violet Menu;VioletFreePlus=Violet Menu" +
            ";atlasmenu=Atlas Menu;atlasreborn=Atlas Menu;AsteroidLiteV2=Asteroid;AsteroidPro=Asteroid;asteroid_plus=Asteroid;oblivionpro=Oblivion;oblivionrebirth=Oblivion" +
            ";oblivionv2=Oblivion;oblivion_menu=Oblivion;hiddenv2=Hidden Menu;hiddenmod=Hidden Menu;eyerockmenu=Eyerock;eyerocksigma=Eyerock;sigmamenu=Sigma Menu;sigmacheats=Sigma Menu" +
            ";sigma=Sigma;sigmav2=Sigma Menu;sigmamod=Sigma Menu;Poltergeist=Poltergeist;poltergeistmenu=Poltergeist;AuroraMenu=Aurora Menu;aurora=Aurora Menu;kaho=Kaho Menu" +
            ";kahomenu=Kaho Menu;KahoCheats=Kaho Menu;genesisv2=ShibaGT Genesis;DarkShiba=ShibaGT;ShibaGTDarkV2=ShibaGT;ShibaGT Premium=ShibaGT;ShibaGTSigma=ShibaGT" +
            ";EluxPro=Elux;EluxV2=Elux;EluxMenu=Elux;ObsidianPlus=Obsidian;obsidianv2=Obsidian;Obsidian.lol V2=Obsidian;HiddenV3=Hidden Menu;JuulPro=Juul;JuulV2=Juul" +
            ";fuzemenu=Fuze Menu;Scythe=Scythe Menu;scythemenu=Scythe Menu;Zenith=Zenith;zenithmenu=Zenith;SeralythPro=Seralyth;seralythv2=Seralyth;SeraylthLite=Seralyth" +
            ";iiMenu=ii's Stupid Menu;iiMenu_Loader=ii's Stupid Menu;iiMenu_Preferences=ii's Stupid Menu;Seralyth=Seralyth;shibex=Shibex;rexon=Rexon Menu" +
            ";Explicit Menu=Explicit Menu;Euphoria=Euphoria;RexonPAID=Rexon Menu;phantom=Phantom Menu;serum=Serum;nexussize=Prime Menu" +
            ";safelua=Seralyth Console;iiadmin=Admin Console;gorillatag.console=Admin Console;devconsole=Admin Console;debugconsole=Admin Console;exec-safe=Admin Console" +
            ";mrbg0hkghncyy4A1zcf7ahg78=Unknown Cheat Menu;eeeeeeee=Metadata Mod;lunar and oatmeal are sigma=Metadata Custom OS;frhiugvhrejughejuruij_fhbuijerbfjkvbrehjbv/uithbuyreghuyhvferwu_jrjegjuu.ireji/girenhguerhn=Resurgence" +
            ";PremiumModMenu=Premium Mod Menu;VipModMenu=Vip Mod Menu;VIPMenu=Vip Mod Menu;VipMods=Vip Mod Menu;Pay2Win=Pay2Win;Pay2WinModer=Pay2Win";

        public const string ModTags =
            "chudos.battleship.v1=Chud OS;chudos.cameraConsent.v1=Chud OS;chudos.draft.v1=Chud OS;chudos.hands.v1=Chud OS;chudos.highfive.v1=Chud OS;" +
            "chudos.holdables.enabled.v1=Chud OS;chudos.holdables.state.v2=Chud OS;chudos.menu.open.v1=Chud OS;chudos.projectiles.v1=Chud OS;chudos.ready.v1=Chud OS;" +
            "chudos.waypoint.v1=Chud OS;codex_legs_visual_v1=Gorilla Legs;purplemoonieee_legs_visual_v1=Gorilla Legs;LegsNotArms=Legs Not Arms;" +
            "currentIt=Clear Tag;matIndex=Clear Tag;FN_Color=Fancy Nametags;FNTIsSelected1=Friday Night Taggin;FNTIsSelected2=Friday Night Taggin;" +
            "github.com/poopooVR/NoLeaves=No Leaves;GorillaCosmetics::CustomHat=Gorilla Cosmetics;GorillaCosmetics::Material=Gorilla Cosmetics;" +
            "GorillaPad_FAck=Gorilla Pad;GorillaPad_FDec=Gorilla Pad;GorillaPad_FReq=Gorilla Pad;HP_Right=Holdable Pad;InstelsChecker=Instel's Checker;" +
            "parrot=Parrot Patcher;PineappleTerminal=Pineapple Terminal;Twisty=Twisty;WFGM=Water Fight;WalkSimulator=Walk Simulator;AceUtilsPad=Ace's Checker;" +
            "BarkSillyVersion=Silly Bark;Deez's GorillaMedia=Deez's Gorilla Media;FYS Epic Face Tracking Shit Mod=Fys Eye Tracking;Gemstone=Gemstone;" +
            "GorillaTrackPacked=Gorilla Track;Hose Nametags=Hose Nametags;kingbingus.oculusreportmenu=Oculus Report Menu;Silly.Net=Silly.Net;ZlothYNametag=ZlothY Nametag;" +
            "ThatUtilsPad=That Utils Pad;ThatUtilsPadGui=That Utils Pad;ThatUtilsPadFreeGui=That Utils Pad;Monkster Mod Checker=MonkEye Checker;" +
            "Monksters Mod Checker=MonkEye Checker;MonkEye Mod Checker=MonkEye Checker;com.Twilight.gorillatag.overlaytag=Overlay Tag;" +
            "KameColor=Bark;KameState=Bark;BarkEnabledModules=Bark;BarkState=Bark;BarkPlayerSize=Bark;KittyGui=Kitty Info;KittyInfoSync=Kitty Info;ki.gui=Kitty Info;" +
            "SpankyUI=Spanky UI;bp15's lobby gui=bp15's Lobby GUI;Blueyyy WASD=Blueyyy WASD;ShinyUtils=Shiny Utils;CastingShouldBeFree=Casting Should Be Free;" +
            "CustomPropertySetter=Property Setter;haslegmod=Leg Mod;struct.backflip=Backflip;evewatch=Eve Watch;GorillaTorsoEstimator=Torso Estimator;WhoIsCheating=Who Is Cheating;" +
            "com.user.micmod=Loud Mic Mod;com.mist.chaspullmod=Lusid Pull Mod;com.yourname.gtag.nametags=Astre Nametags;Creator.duv.ui4=UI4;yorha.databasechecker=Yorha Checker;" +
            "com.goldentrophy.gorillatag.fortniteemotewheel=Fortnite Emote Wheel;com.goldentrophy.gorillatag.librepad=LibrePad;com.imudtrust.gorillatag.librepad=LibrePad;" +
            "dev.gorillainfowatch=Gorilla Info Watch;GorillaBody 4.0.0=Gorilla Body;Open Body Tracking By Ivy ~ (2.1.0)=Open Body Tracking By Ivy;gphysversion=GPhys;" +
            "FPS-Nametages for Zlothy=FPS Tags;FPS-Nametags by Zlothy=FPS Tags;Zloth-RecRoomRig V2=Rec Room Rig;TooMuchInfo V2=Too Much Info;Za5fih=FPS Tags;LBjubZwL9=FPS Tags;" +
            "JSqLs2JEvXZJ6ei=FPS Tags;VJx0HKTY=FPS Tags;lfae3j=FPS Tags;va7bLsuhWVsqNkH=FPS Tags;WuC97WZ67=FPS Tags;Gw0ybcNDar=FPS Tags" +
            ";OverlayTAG=Overlay TAG;MonkeSmartphone=Monke Smartphone;Bark=Bark;Monke Click=Monke Click;Monke Realism=Monke Realism" +
            ";MonkeHavoc=Monke Havoc;BetterNametagsCN=Better Nametags;BetterNametagsPR=Better Nametags;BetterNametagsPC=Better Nametags;BetterNametagsFO=Better Nametags" +
            ";BetterNametags=Better Nametags;GorillaInfoWatch=Gorilla Info Watch;GorillaCraft=Gorilla Craft;GorillaVehicles=Gorilla Vehicles;Gorilla Media Display=Gorilla Media Display" +
            ";Room Utils IW=Room Utils IW;Simple Boards=Simple Boards;Custom Cosmetics=Custom Cosmetics;PlayerModels=Player Models;GorillaTrial=Gorilla Trial" +
            ";GorillaInfo=Gorilla Info;GorillaAmongUs=Gorilla Among Us;GorillaDrift=Gorilla Drift;Zlothy FPS Tags=ZlothY FPS Tags;Zloth Rec Room Rig=Rec Room Rig;Spectape=Spectape" +
            ";CosmeticXT=CosmeticXT;Kosmetics=Kosmetics;KosmeticsPro=Kosmetics;KosmeticsPlus=Kosmetics;ColorMod=Custom Player Color;CustomMaterialRGBA=Custom Player Color" +
            ";CustomRGBA=Custom Player Color;PlayerMaterialRGBA=Custom Player Color;GorillaCart=Gorilla Cart;GorillaKart=Gorilla Kart;GorillaBowling=Gorilla Bowling" +
            ";GorillaBoxing=Gorilla Boxing;GorillaWeightRoom=Gorilla Weight Room;BeerCanMod=Beer Can Mod;BeerCans=Beer Can Mod;GuitarMonke=Guitar Monke;PianoMonke=Piano Monke" +
            ";SockMonke=Sock Monke;MonkeTie=Monke Tie;SnowballMod=Snowball Mod;SnowballEnabled=Snowball Mod;SnowballThrower=Snowball Mod;BodyScale=Body Scaler;BodyScaler=Body Scaler" +
            ";GorillaBody=Gorilla Body;BodyTracker=Body Tracker;MonkeHeight=Monke Scale;MonkeScale=Monke Scale;FrienderPro=Friend Manager;FriendManager=Friend Manager" +
            ";FriendsListPro=Friend Manager;FriendsToFollow=Friend Manager;CustomGamemode=Custom Gamemode;VibeCheck=Vibe Check;VibecheckMod=Vibe Check;SpotifySync=Spotify Sync" +
            ";MonkeDiscord=Monke Discord;CustomMusic=Custom Music;CosmeticTrails=Cosmetic Trails;TrailMod=Trail Mod;RainbowTrail=Rainbow Trail;MonkeTrail=Monke Trail" +
            ";TagCounter=Tag Counter;LeaveCounter=Leave Counter;CustomTag=Custom Tag;AutoTag=Auto Tag;TagTime=Tag Time;TagTools=Tag Tools;StumpComputer=Stump Computer" +
            ";MonkePaint=Monke Paint;PaintBrush=Paint Brush;GorillaStatus=Gorilla Status;GorillaWatchPlus=Gorilla Watch Plus;WatchPlus=Gorilla Watch Plus;WhoIsCheatingPublic=Who Is Cheating Public" +
            ";HPDisplay=HP Display;FPSDisplay=FPS Display;gorillafps=Gorilla FPS;LatencyDisplay=Latency Display;SpectateMod=Spectate Mod;specmod=Spectate Mod;MonkeFollow=Monke Follow" +
            ";FollowTools=Follow Tools;AvatarMod=Avatar Mod;CustomAvatar=Custom Avatar;AvatarSync=Avatar Sync;EscapeRoom=Escape Room;LobbyUtilsPlus=Lobby Utils Plus" +
            ";GorillaLobby=Gorilla Lobby;ZlothY Dances=ZlothY Dances;Profile Pictures=Profile Pictures;BarkMenu=Bark;TooMuchInfo=Too Much Info" +
            ";zlothyfps=ZlothY FPS Tags;zlothytags=ZlothY FPS Tags;zlothv2=ZlothY FPS Tags;zlothypublic=ZlothY FPS Tags;fpsnametagszlothy=ZlothY FPS Tags;ybaloader=Ybaloader" +
            ";To2CheckMod=Sakuraa Checker;sakuraacheck=Sakuraa Checker;Skraa=Sakuraa Checker;sakuraamenu=Sakuraa Checker;tmi=Too Much Info;tmi_v2=Too Much Info;TooMuchInfoPro=Too Much Info" +
            ";SoundboardMod=Soundboard Mod;SoundBox=Soundboard Mod;VoiceChanger=Voice Changer;VoiceMod=Voice Changer;MonkeSoundboard=Monke Soundboard;AirShockMod=Air Shock" +
            ";AirShocked=Air Shock;BarkMenuPro=Bark;BarkMenuPlus=Bark;barkmenu_v2=Bark;BarkV2=Bark;SpriteMod=Sprite Mod;BedroomMod=Bedroom Mod;MonkeOS=Monke OS;MonkeSuite=Monke Suite" +
            ";MonkeSuitePlus=Monke Suite;RainMonke=Rain Monke;ProMonkeMod=Monke Pro;pro_monke=Monke Pro;MonkePro=Monke Pro;monkevip=Monke Pro";

        public const string Menus =
            "Advantage;AGtag;Atmosphere's Dumb Menu;Azrial's Cool Menu;Boolonx;Charas;Cinnamon;Coal;Colossal Cheat Menu;Dorteo;Ghosted Doreto;E-Client;External.lol;" +
            "Fatal Client;Fish Menu;Fly's Panel;Furback;Hertz;Hive;icy.client;Kova;Lambda;Lazii;Lithium;LOl.client;Lunar;Lymph;Maverick;Monke 231;MonkeSkid;Nado;" +
            "Nebula;Nexus Client;NonSense Menu;Nothing Menu;NotMonk.Client;Nova;Pixelyth;Project Dino;ShibaGT Dark;Singularity;Solar Eclipse;Sparkend Monke;" +
            "Supernova;TFOE's Cool Menu;ThatGuyVR;ThatVRKidd;Tiny Client;TragicLite;Vantira;Viva Menu;Vladyslav's Menu;Wizzy Client;Xonncz Reborn;Zach's Menu;Zenith;" +
            "AIOM Menu;Amethyst;ApeX Menu;Ashtra;ASYNC Menu;Axiom Utils;Axl's Menu;Bandage;BBlue;Bloodbath Cheat Panel;Bob's Menu;BORK Menu;c00lguy UI;Caden's Menu;" +
            "CardenVR;Charliez.Menu;Chicken.Client;Clith;Comet Menu;Crimson Client;Cybers Menu;Derallyth;DooDoo Fart 2000;Dusk Menu;Dynamic Space Menu;Ember Menu;" +
            "Freaken Menu;g00beRR X;Geeohh330 Menu;Ghost Troll;Glacier Menu;JaSC Menu;GTPROS Menu;gv-client;HQ.Q Client;HQMM Menu;Ice Menu;Ice's Cool Menu;" +
            "Idiot Cheat Menu;ii-chat's Menu;iiPixel;Infinity Client;Irises Menu;Jan's Menu;Jev's Menu;JokEr.LOL;Kaden;kha.client;Khaos Client;Kizz Menu;Lack Menu;" +
            "Lethal Diamond;Lilbob's Quest Menu;Livku;M0NSTER Menu;Midnight.Client;Mudstuds Client;Newton Menu;nnbio Menu;Nomodderzz;Nutsvr Menu;OG Wrist Menu;Oops Menu;" +
            "Pantheon Override;Penguin.Menu;Person Menu;Phoenix Menu;Plurple's Goofy Menu;PST Client;Quantum Menu;Raigharded;Rasp Menu;ReeTop Menu;Rex Menu;Rise Menu;" +
            "Rose883VR;Ruby Client;Run Menu;Salochin500;Saucy Menu;Selenite;Shade.lol;SharpZ;Shrimpy.Menu;Silence.LOL;Simian Menu;Skilz Menu;Snowy Client;Solaris.lol;" +
            "Speedy Menu;SSG's Random Menu;Strawberry Client;Classic Menu by SoldierVR;tiptop.lol;TLB.client;Tung Menu;TungTung Menu;Vanish Menu;Vapezyy;Verizon's Menu;" +
            "Vertex Client;ViperX1;Voak's Menu;Vortex Menu;Warning Menu;Whiteout Client;Wilbur's Menu;Wyndigo;Xentitled;Xentra;Xanite;XYren;Yonder;Zinux;Zoloz;Azurite;" +
            "Eclipse Menu;Signal Menu;Sodium Menu;Symex;Console-X-Stone;PixelCattt Console;Console Continued;Aspect Cheat Panel;Yellow Bot;J0ker Menu;gg2 Menu;xor's Menu;" +
            "Astre;Xenon;Canvas GUI;GKong Menu;Nylox;Control Menu;ME Universal;Tundra Client;Spider Client;Signal Safety Menu;Phaantom;Bobby's Mods;Breeze;FOAA;ARS;" +
            "Sharpz Reborn;Forever CosmetX;Sakura Admin Panel;Stupid Runners;Anarchy;Shibex;Athrion;" +
            "Phosphorite;Femject;Mrfreddy;Vyro;Magmarena;Valyx Jarvis;Destiny Banned Servers;galactic.cc;Ormbunke Executor;" +
            "W1NGZ Client;Gorilla Tag 2D Menu;Water Panel" +
            ";Aprill Fools Menu;Seal Client;HyperViper;Nitro Client;MrPug's Menu;Cheese Menu;Birus Menu;Emerald Menu;Chip Client;Crazy Chaos Menu;Aqua Menu" +
            ";Serally;EveCO;Echo Client;ELG Cheat Client;Eon.lol;Blur Menu;Gemini Menu;Blocky's Menu;Grassy Client;Rose Toy Menu;Linux Menu;Ic3yy Client;Quorix" +
            ";Undefined Menu;Lunarr Client;Karson's Cool Menu;Da Cool Kitcat64 Menu;Explin Menu;Good Night Menu;Korps Menu;Krozz Menu;United Menu;Luiki Menu" +
            ";Prism Menu;Paladin;Traverse Menu;PVTX Client;Project Pinky;Red Vector;Pluto Client;Neon Client;Deep Menu;Reapers Client;Rev-It-Up;Rube Fart Menu" +
            ";Xona;Smile Client;nanadotclient;Primal Client;Monarch;Glitch Menu;Dreamy Menu;Bus Client;Beyond OS;SPLH Client;Razor Client;Turbexz Menu;RexWare" +
            ";Velmax;NSP Dark;Native Client;XzorisX;Subzero Menu;Boredom;Peelerz Client;Angel Menu;Minion Menu;Clouds Client;Electric Menu;Greg's Menu" +
            ";Stitch Client;VortexNova;Visual.cc;Zorgers Menu;Major Fight;ADVPRIV;Slarksgt Glider Menu;Votoy;Moonlit;Jay Citne;Leyton's Menu;Cookir Menu" +
            ";Lunj Client;WinRar Menu;AMS Client;Elite Client;Fox Go;Blinked Next;Blackout Menu;Abufiheed's Menu;Saturn Client;Dead Court;Poltergeist" +
            ";Aurora Menu;Kaho Menu;Fuze Menu;Scythe Menu;Friz Mod;Joshua Mods;LibPaste Client;Liquid Menu;Readon's Menu;Idk Menu;Cube Client;Vip Mod Menu" +
            ";Flake Menu;Unlock VIM;Nanadoesntcheat;Macro Menu" +
            ";ii's Stupid Menu;ii's Stupid Template;Moon Panel;DOGE.LOL;Parrot.client;ShibaGT Genesis Reborn;GZZ6;LOL.client Lite;Axiom Standalone;Planci Template" +
            ";Unn4meD Menu;Banana Menu;Chillz Basic Menu;Dunno Menu;Menu For Babies;Soak Cheat Menu;Andromeda Menu;Astra Client;Atlas Menu;AvX Template;BananaSleep's Menu" +
            ";Brick Client;Canopy Menu;Chains Menu;Cheese Cheats;Chud Menu;Flow GTAG;Foxx Mod Menu;Galactic Mod Menu;Gamers Cheat Mod;gb2 Mod Menu;ggh Mod Menu;Grassy Client Reborn" +
            ";Bread Client;Satansolone Menu;Virus11 Mod Menu;GTAG Watch Menu;Hex Template;Hyper X NXLT;Hyper Menu;ii Dumb Menu;Jungle Menu;Lemon's Cheat Panel;Luiki's Hard Mod Menu" +
            ";Mango's Mods;Milax Menu;Minion Mods;Monke Mayhem;Monke Cheat Manager;Morphine Menu;MyDroneFlightModX;Nexus Lite Menu;Orbit Menu;Orex External;Overfall Temp" +
            ";Phantom Menu;Photon Client GTAG;Planet Services;Primal Hand Menu;PSI Menu;redk1d's Mods;Rexon Menu;RK Shadow;RYNX Menu;MoonBuddies" +
            ";ShibaGT Template;Shiba Template;Speed Slider;Storm Menu;Tag Aura;Titled Copies;u13.pub;Untitled Source;Violet Menu;Closet Cheats;GTAG Lua Executor" +
            ";Anti Tag Cheat;Known System;No Mods Peeping;Project LSD;Invisible Monke;ii Reborn Quest;5modMenu;Nebula Gtag Mod;Hyper X Cheats;ShibaGT Gold Reborn;Fly GTAG" +
            ";Tag Cheat Menu;Your Menu Name;Void.Client;Riftix;ii Reborn" +
            ";Astolfo Menu;504Brandon Mini Cheats;IGOR Menu;Vanilla Mod Menu;FudgerzX Menu;Interskid Panel;Stupid Menu Reborn;Explicit Menu;R3 Menu;Elixir Menu;Mist Menu" +
            ";Banana OS;Coke CosmetX;Raiju Injector;Metadata Mod;Monke Suite";

        public const string Mods =
            "Gorilla Pistol;The Gorilla Arsenal;AB Utils;Air Jump;Air Swim;Anarchy Casting;Antimute;Ape Aura;Argon;Argon Weather;Astra's NameTags;Auto Code Sender;Banana Dispenser;Better Computer Commands;" +
            "Better Logger;Bible Verse MOTD;Bingus Nametags;Blue Movement;Broken Controller;Casting Manager;Cat Clock;ClearMic;Pickup Lines;Color Nametags;Color Screen;" +
            "Colossal Emotes;Phantom Emotes;Vortex Emotes;Comp Manager;Computer Interface;Computer Plus Plus;Custom MOTD;Custom Sky;Dayz's Casting Mod;Dev Blink;Dev Camera;" +
            "Cloud In A Bottle;Dev Colour Interface;Dev Floater;Dev Holdable Engine;Dev Minecraft;Roblox Gear;Dev Trampoline;Dual Mouse Arms;Arm Length Mod;Embeddium;" +
            "Enthusiast Headphones;Face Scarf Patch;Fast Monke;Fern Watch;Fish Player Tracker;Mono Sandbox;Fly Fast Update;FNAF Jumpscare;Ghosty's Utils;Gilla Gore;" +
            "Goat Cam;Gorilla Achievements;Gorilla Bot;Gorilla BrainFuck;Gorilla Camera;Gorilla Cars;Gorilla Coconection;Gorilla Cosmetic Tweaks;Gorilla Custom Time;" +
            "Gorilla Desktop;Gorilla Edible Sticks;Gorilla Entertainment System;Gorilla Flags;Gorilla Hands;Gorilla Headpats;Gorilla Historical Teleporter;" +
            "Gorilla Holdable Hide;Gorilla Hurouf;Gorilla Invisibility;Gorilla KZ;Gorilla Advent Calendar;Gorilla Level Editor;Gorilla Library;Gorilla Lock;Gorilla LocoPlus;" +
            "Gorilla Map Teleporter;Gorilla Mirror;Gorilla Mocap;Gorilla Music Player;Gorilla Name Extension;Gorilla NextBots;Gorilla OG;Gorilla Optimizer;Gorilla Party Twirl;" +
            "Gorilla Phone;Gorilla Pirate;Gorilla Plus;Gorilla Pong;Gorilla Portraits;Gorilla Replay;Gorilla RPC;Gorilla Script;Gorilla Shot Force;Gorilla Signs;Gorilla Sounds;" +
            "Gorilla Speak Tweak;Gorilla Spectator GUI;Gorilla StartUp Sounds;Gorilla Steps;bHaptics;OWO Haptics;Competitive Mod;Custom Names;Ghost Entity;LIV Camera;" +
            "Minecraft Passthrough;Gorilla Passthrough;Gorilla Tank;Gorilla Tier List;Gorilla Time GUI;Gorilla Time;Gorilla Tracker;Grey Servers;Grip Monke;GSabers;" +
            "Gtag Clock;GTag Code Joiner;Pizza Sim;Pizza Delivery;GT Anti Crash;GT Terminal;GVR Metrics;Hacker Typer;Hand Controller;Hands Free;Haunted Mod Menu;Honey Lib;" +
            "Hoverboards Anywhere;Hush Monke;Jerald;Joystick Fly;LibrePad;Lights Camera Action;Lobby Logger;Lualt's Camera;Luna Drowning;Luna Mocap;Mario Monke Madness;Medic;" +
            "Megamind Nametags;Minecraft Nametags;Monke Draw;Monke Frames;Monke Game Modes;Monke Minimap;Monke Mirror;Monke Music;Monke Monke Music;Monke OS;Monke Rip;" +
            "Monke Spellbook;Monke Tags;Monke Tunes;Monke TV;Monkey Ragdoll;Movement Sound;Mute Lava Warning;NoClip;OG Monke Fur;Orca Notifications;OG Player Model;" +
            "Peek;Player Tracker;Power Arms;Practice Mod;Pretty Trakkar;Quick Leave;Ragdoll Mod;Rainbow Keyboard;Rainbow Monke;Rain Remover;Ranked Crossplay;" +
            "Rising Lava;Room Code Display;Room Joiner;Room Hopper;Scoreboard Attributes;Skeleton Fix;Self Tracker;Sentinel;Seventy's Camera;Sev's Better Nametags;" +
            "Sev's Mod Checker;Sev's Stupid Addons;Sev Verified Nametags;Size Monke;Slippery Water;Smooth Monke;Solid Monkeys;Space Monke;Spider Monke;Striker Cam;" +
            "Stupid Whatsapp Chickens;Teleprompter;Time Tab;Utility Board;Utilla;Venne Checker;Vel's Camera;Vibrainum Checker;Visible Gorilla;Voice Amp;VPhysics Locomotion;" +
            "Wardrobe Enhancements;WASD Fly;Weather Time;Who Dis;Wryser's Flamethrower;Spooder's Camera;Anarchy Checker;Cortex Checker;Midnight Checker;" +
            "ModLabs Checker;YMSVR Checker;Shrimpy.Checker;Silly's Mod Checker;Scopebyte;Sakuraa Checker;Pepsi-D Checker;Gorilla FOV Changer;Gorilla Go Small;Fart Fling;" +
            "Gorilla Tag Trails;Platform Tag;Tag Death;Bubbles Camera;Twilight's Pull Mod;Custom Boards;Wall Walking;Player Volume;Mini In Modded;Team Infection;" +
            "Get Blocked;Old Modes;Always On Campfire;Who Are My Friends;Gorilla Notifications;Chqser Media;Path Recorder;Red Lobbys;Auto Team Tracker;" +
            "Vanilla GUI;Verity Monster;Gorilla Crack;Interfrost Nametags;Monke Statistics;Day Night Manager;Dash Monke;Super Monke;Vxv Camera;" +
            "Lozaros NameTags;Monke RPC;Gorilla Texture Packs;ModMenuPatch;Tic Tac Toe" +
            ";Subtitlers;APit Geo;Astra's Overlay;Astra's Pull Mod;Board Bibles;Adem's Emote Wheel;Adexan's Casting;Azerilla Body Tracking;VR SIM;Paintball Gun" +
            ";Nuh-Uh;RGB Monke;No Socializing;Ceasium;GT Raw Jumps;Lyrics Plus;Dont Quit;Instel's Camera;Instel's Notifications;Which Map;Gorilla Twerk" +
            ";Leaves Be Gone;Computer Lib;Cosmetic Swaper;NoKID;Qwerty's Nametags;GTshirts;Bible Browser;Gorilla Web Swinging;Monke Messaging" +
            ";Monke the Hedgehog;Crash Tag;Second Look Skeleton Fix;Bad Tracker Monke;Simple Status;Cone Holdable;Chillinz Tagz;Rig Cloner;Gorilla Speed Boost" +
            ";Unpeeled;Monke Keys;Megamind Media;Monke Team Racing;Sp Utilities;Room Info GUI;Random Jumping;Blue Dogs Optimization;V1nne Checker;Yorha Checker" +
            ";Vexar Cosmetics;Lav Shaders;Night No Rain;Shoulder Cam;Subscribe Board;GRewind;Fantasia;Purple Fireball;Revertile;Gorilla Merge;Miku Miku Loader" +
            ";Chudlic's Pull Mod;Custom Click;DC Sandbox;Monkey Wall Walk;Player Role Mod;VeeTex;Gorilla Invulnerability;Beyond Gorilla Fingers;EEGT Camera" +
            ";Orbs Hands;Frost Streams;Gorilla Flux;Paper's Pull Mod;Self Rig Lerp;Zues Casting;MonkeForge Launchpad;Twisty FPS;Who Did That;City View" +
            ";Better Light;Totem Mod;Super Jump;MonkeDeck;TikTok Bubbles;Shop Index;Tilt Swapper;Gorilla Lovense;Liam's Casting Mod;Bring Back Bug Babies" +
            ";The World Machine;Wanderbot;Claude Checker;Deep Checker;Cheat Scan RIP;Rose Blocker;Overstocked;Lusid Pull Mod;Loud Mic Mod;Overlay TAG" +
            ";Gorilla Body;Open Body Tracking By Ivy;Kosmetics;Gorilla Kart;Gorilla Bowling;Gorilla Boxing;Profile Pictures;Soundboard Mod;Monke Soundboard" +
            ";Voice Changer;Air Shock;Ybaloader;Monke Paint;Spotify Sync;Monke Discord;Cosmetic Trails;Stump Computer;Controller Pairing Mod" +
            ";Bad Graphics;Big And Small;Canopy Anti-Cheat;Cabbage Portrait;Crackmunky;Custom Balloons;Discord Notifs;Drug Tag;Elis Camera Mod;Elis Competitive Settings" +
            ";Five Nights At Gorillas;Frogs Performance Helper;Generic Camera Mod;Goodbye Moon Monke;Gorilla Cam;Gorilla Chat Box;Gorilla Info;Gorilla Interface;Gorilla Jesus" +
            ";Gorilla Legacy Advent Calendar;Gorilla Ragdoll;Gorilla Tag AI;Gorilla Tag Checker;Gorilla Tag Poop Mod;Gorilla Tag Replay Viewer;Gorilla Tag Spectator" +
            ";Gorilla Time Changer;Gorilla Utilities;Gravity Monke;Green Monkeys Name Tag;Gtag Announcer;GTerminal;GT Name Tag;Info Menu GTAG;Melon OS;Minecraft Castle" +
            ";Monke Bot;Monke Calculator;Monke Cosmetics;Monke Dimensions;Monke Map Loader;Monke Monster;Monke Paint Ball;Monke Power;Monke Swim;Monke Texture Changer" +
            ";Ninyas Camera Mod;No Ambient;Orbit Checker;Original Player Model;Pass Through Leaderboard;PC Spectate;PokRD's Camera Mod;Random Textures;Realistic Temple Map" +
            ";Seventy's Banana Fiend;Seventy's Blossom Killer;Shiny Rock Clicker;Shoulder Cam Remake;Skeleton Mod;Sky Monke;Spect X Camera;Tag Cheat Detector;The Frame Mod" +
            ";This Mod Does Nothing;Hunt Watch Notifications;Liam's Camera Mod;Monke Mod Utils;Gorilla Soundboard;Gtag Walk Sim;Fortnite Emote Wheel;Water Fight;Gorilla Stats" +
            ";Raise A Gorilla;Cube Monke;Go Play Gtag;Gorilla Pets;Gorilla Speech;Screen Info;Stump Mirror;Who Is Talking;Always Night;Clay Textures;Seventy's Camera Settings" +
            ";Deez's Gorilla Media;Quit Gorilla Tag Now;Gorilla Avatar Catalog;Gorilla Board Customizer;Gorilla Pirate Representation;Gorilla Pronouns;Gorilla Shirts" +
            ";Monke Phone;Platform Monke;Devv Mod;Gorilla FPV;Ranked GTAG;Gorilla Body Server;Basketball Mod;Raw Jumps;Custom COC;Force Safety Mode" +
            ";Gorilla Earmuffs;Twisty;Easy Actions;Gorilla Media;Server Stats;Gorilla Server Stats;Gtag Pizza Sim;Nash No Gtag;Gorilla Cosmetics Mod;Bark;Computer++" +
            ";Gorilla Trials;Gorilla Tag Lovense;GTag Female Model;Shitbucket Mod;LIV Camera Linux Fix;Gorilla Tag LIV;Lualt's Gtag Camera;Custom Sky Box Mod;Am I Playing GTAG" +
            ";Summer In Australia;Gorilla Tag Ghost Entity;Custom Grabbable Mod;No Gtag Mod;Canyon Windswept;Pixel Bark;Walk Sim;Action Monke;Gorilla Chess;Gorilla Tag Twitch Integration" +
            ";Grapple Monke;Edit Arm Length;Friday Night Taggin;Join Private Lobby;Forever Silence;Shine GTAG;Mega Real Optimizer V1;Fps Counter;Kult's Ball;Custom Cosmetics" +
            ";Clear Mic REMASTER;Gorilla UI;High Field Of View Cam;Walk Simulator;TMPLoader;Dynamic Soundscapes;Upside Down Monke;No Gravity;Azerilla's Body Tracking Mod (ABM)" +
            ";Better Boards;Old Mirror;FPC Toggle;Random Kick;Gorilla Watch;Gravity Thingy;Nachts FOV;Sandstorm Anti Crash;Prop Wardrobe;PCGT;GTag Camera Mod;Top Maps" +
            ";Easy Ping;Unneeded Info;Sphere Buddy;Bible Verses;Bible Verse;Very Low Grav;Too Much Info;Gorilla Close Sounds;Gorilla Go Fast;Hit Boxes;LMS Music;Rebug" +
            ";QoL Tags;Are You Bored;Grav Grongle;Fancy Nametags;Is This A Loop;Knife Holdable;PC Button Click;Skip TOS;Cursed Forms;Remove Leaves;Monke Mod List;Banana Hook Lib" +
            ";Random Sound;Stream Overlays V2;Wher Gravity Goe;Breath Mod;Delay Quit;Oculus Report Menu" +
            ";Krep Mod Checker;Wes Checker;Plakos Mod Checker;DTASLOI;Boy Do I Love Information;Gorilla Music Pad;Music Board;Old City;Wide FOV;Witch Lobby;Utilla Button Hider" +
            ";Queuetilla;Monke Watch;Gorilla Unlocker;Sub Count Plugin;Anti Modded Crash;APreds UI;Info Pages;Shush All;GT Bubbler;Gorilla OS;Seralyth Lighting;Dynamic Bone Importer" +
            ";Monke Notification Lib;GTLegacy Prehistoric;Graze Health System;Dee Tags;Gorilla Cinema;Steam Auth On Oculus;Gorilla Craft;Room GUI";

        static readonly string[] Tails = { "modmenu", "menu", "client", "user", "paid", "free", "version", "enabled", "mod" };

        public static string Flat(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        public static string Root(string s)
        {
            string f = Flat(s);
            for (bool cut = true; cut;)
            {
                cut = false;
                string n = f.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                if (n.Length != f.Length && n.EndsWith("v", StringComparison.Ordinal)) n = n.Substring(0, n.Length - 1);
                if (n.Length >= 3 && n.Length != f.Length) { f = n; cut = true; }
                foreach (var t in Tails)
                    if (f.Length >= t.Length + 3 && f.EndsWith(t, StringComparison.Ordinal)) { f = f.Substring(0, f.Length - t.Length); cut = true; break; }
            }
            return f;
        }

        sealed class Title { public string Name, Flat; public bool Menu; }
        static readonly Dictionary<string, Title> titles = new Dictionary<string, Title>();
        static readonly List<Title> distinct = new List<Title>();
        static readonly Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        const int Distinct = 9;

        static Library() { Load(Mods, false); Load(Menus, true); LoadIds(PluginIds.All); }

        static void Load(string packed, bool menu)
        {
            foreach (var raw in packed.Split(';'))
            {
                string name = raw.Trim();
                if (name.Length == 0) continue;
                var t = new Title { Name = name, Flat = Flat(name), Menu = menu };
                titles[Root(name)] = t;
                if (t.Flat.Length >= Distinct) distinct.Add(t);
            }
            distinct.Sort((a, b) => b.Flat.Length.CompareTo(a.Flat.Length));
        }

        static void LoadIds(string packed)
        {
            foreach (var part in packed.Split(';'))
            {
                int i = part.IndexOf('=');
                if (i > 0) ids[part.Substring(0, i)] = part.Substring(i + 1);
            }
        }

        public static int TitleCount { get { return titles.Count; } }
        public static int IdCount { get { return ids.Count; } }
        public static IEnumerable<string> Names
        {
            get
            {
                foreach (var t in titles.Values) yield return t.Name;
                foreach (var n in ids.Values) yield return n;
            }
        }

        public static Detection Match(string key)
        {
            string shown = "\"" + Clean.Text(key, 80) + "\"";
            string name;
            if (ids.TryGetValue(key, out name))
            {
                Title known;
                bool menu = titles.TryGetValue(Root(name), out known) && known.Menu;
                return new Detection { Severity = menu ? Severity.Cheat : Severity.Mod, Name = name, Reason = "Property is the mod's own plugin ID: " + shown };
            }
            string flat = Flat(key);
            foreach (var t in distinct)
                if (flat.Contains(t.Flat))
                    return new Detection { Severity = t.Menu ? Severity.Cheat : Severity.Mod, Name = t.Name, Reason = "Property carries the mod's name: " + shown };
            Title hit;
            if (flat.Length >= 3 && titles.TryGetValue(Root(key), out hit))
                return new Detection { Severity = hit.Menu ? Severity.Suspicious : Severity.Mod, Name = hit.Name, Reason = "Property matches the mod's short name: " + shown };
            return null;
        }
    }

    public static class CounterText
    {
        static string Number(int n) { return n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Line(int people) { return people == 1 ? "1 person online" : Number(people) + " people online"; }
        public static string Short(int people) { return Number(people) + " online"; }
    }
}