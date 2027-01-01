# Fozzys Client

Gorilla Tag mods for the PC version of the game with BepInEx 5: seven mods and Fozzys Mod Checker. Install only the ones you want, or everything in one DLL.

**[Download the latest version](https://github.com/fozzydoesvr/fozzys-client/releases/latest)** · **[How to use](FozzySuite/HOW-TO-USE.md)** · **[Join the Discord](https://discord.gg/C9UBPk4Qkm)**

| File | What it does |
| --- | --- |
| `FozzysAllInOne.dll` | Everything below in one file |
| `FozzyCameraTablet.dll` | Camera in your hand: GoPro, selfie, first and third person, follow, photos and videos |
| `FozzyUtilityMenu.dll` | Join rooms, player info, microphone, time and weather, soundboard, live chat, music |
| `FozzyDesktopCasting.dll` | Casting on your PC: freecam, drone, auto director, name tags, scoreboard, minimap, OBS |
| `FozzyGTFXShaders.dll` | Shader looks: color, bloom, fog, clouds, rain, grass and presets you can share |
| `FozzyReplaySystem.dll` | Record a round and film it again with a timeline editor |
| `FozzyWardrobe.dll` | Search and wear cosmetics you own, six outfits, colors, your own 3D items |
| `FozzyThemes.dll` | Menu themes, fonts, backgrounds, profiles, mod on/off switches |
| `FozzysModChecker.dll` | Shows which mods players in your room have |

## Install

**The easy way:** download `InstallFozzysClient.bat` from the [latest version](https://github.com/fozzydoesvr/fozzys-client/releases/latest), close the game and double-click it. It finds your Gorilla Tag folder, installs BepInEx 5 if it's missing, and installs `FozzysAllInOne.dll`. It checks each download before installing, keeps your settings and other mods, and moves older Fozzy DLLs to `BepInEx\replaced-by-fozzy` instead of deleting them. Windows may warn you because the file isn't signed. You can open it in Notepad to read what it does.

**By hand:**

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (64-bit) in your Gorilla Tag folder and start the game once.
2. Download either `FozzysAllInOne.dll` or the separate DLLs you want. You don't need both.
3. Put them in `Gorilla Tag\BepInEx\plugins` and start the game.
4. Press **B** in VR or **F1** on your PC. The Mod Checker opens with X.

## Source code

All of the source code is in this repository.

- `FozzySuite/mods`: one folder for each of the seven mods
- `FozzySuite/shared`: the menu and other parts that every one of them uses
- `FozzySuite/InstallFozzysClient.bat`: the installer
- `FozzySuite/test`: a test tool, never part of a release
- `src`: Fozzys Mod Checker

To build it yourself you need Gorilla Tag with BepInEx 5 and a .NET SDK. This makes the seven mods and the all-in-one DLL in `FozzySuite\dist`:

```powershell
powershell -ExecutionPolicy Bypass -File FozzySuite\build.ps1
```

If your game is somewhere else, add `-Game "D:\path\to\Gorilla Tag"`. The SHA-256 of every file is on the release page.

## What the seven mods send and save

- **To your room:** a short text with the Fozzy mods you have, your menu color, your shader look and your worn custom items, so players with these mods can find each other. Only in private and modded rooms unless you change "Share in". Off sends nothing. The code is in `Crew.cs`.
- **To the internet:** Twitch, YouTube, Spotify and OBS only when you set them up. The mod browser and the update check use thunderstore.io, and GitHub if you set an update page.
- **On your PC:** settings in `BepInEx\config\FozzySuite.json`, passwords and keys in `BepInEx\config\FozzySuite.private.json`, and your replays, outfits and pictures in `BepInEx\FozzySuite`.
- **Your microphone:** your voice is added to videos and replays that you record. You can turn it off for both. Replays can also record other players' voices, which is off unless you turn it on.
- **Cosmetics:** the Wardrobe never unlocks anything. It only wears what the game says you own.

They were tested on a PC screen, alone in a private room. They haven't been tested in a headset or with other real players yet.

# Fozzys Mod Checker

A Gorilla Tag mod checker you hold in your hand, with a camera mod built in.

![The menu, with a player open](pictures/menu.jpg)

All of its source code is in `src`, so you can read what it does before you install it.

### Install

**The easy way:** download `InstallFozzysClient.bat` from the [latest version](https://github.com/fozzydoesvr/fozzys-client/releases/latest), close the game and double-click it. It finds your Gorilla Tag folder, installs BepInEx 5 if it's missing, and installs `FozzysAllInOne.dll`. It checks each download before installing, keeps your settings and other mods, and moves older Fozzy DLLs to `BepInEx\replaced-by-fozzy` instead of deleting them. Windows may warn you because the file isn't signed. You can open it in Notepad to read what it does.

**By hand:**

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (64-bit) in your Gorilla Tag folder.
2. Download `FozzysModChecker.dll` from this repository's Releases page.
3. Put it in `Gorilla Tag\BepInEx\plugins`.
4. Start the game and press X on your left controller. TAB opens the camera on your PC.

### Check that the download matches this code

The SHA-256 of `FozzysModChecker.dll` 2.4.5 is:

```
A5B3411A874809BD4B5636E2B505F7AA0C6F1849F06EC4D374B9AE2881285E5F
```

Check the file you downloaded:

```powershell
Get-FileHash FozzysModChecker.dll
```

You can also build it yourself. You need Gorilla Tag with BepInEx 5 and a .NET SDK installed:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

If your game is somewhere else, add `-Game "D:\path\to\Gorilla Tag"`. The result is in `dist`. The same code, game version and .NET SDK should give the same hash. A different game update or SDK can change it.

### What it touches

**Files it writes**

- `BepInEx\FozzysModChecker`: saved evidence, your own signatures file, and a small file that notices a failed startup
- `BepInEx\config\com.fozzy.modchecker.cfg`: your settings
- `Videos\Fozzys Camera`: your photos and videos

**Your microphone**

- While you record a video, `MicTap.cs` adds your own voice to that video on your PC. It isn't sent anywhere, and it does nothing when you aren't recording. Your voice is recorded even if you're muted in the game. Turn it off with `MyVoice = 0` or the voice button in the camera.

**What it sends**

- It asks the game's own account service (PlayFab) when players in your room made their accounts. Turn this off with `AccountDates`.
- The Discord buttons open the invite in your PC's browser, and only when you press them.
- Reports go through the game's own system, and only when you press the button.
- `Counter.cs` counts how many people have the mod open right now. While the game runs, it stays connected to a free public message service (`broker.hivemq.com`, encrypted) and shares one random code that changes every start. It never sends your name, account or room, but like any website the service can see your internet address. The number is not protected against someone faking it. Turn it off with `UserCounter` or "People online now" in Settings.

**Things worth looking at in the code**

- `Mp4Writer.cs` calls Windows Media Foundation (`mfplat.dll`, `mfreadwrite.dll`) to save videos.
- `Core.cs`, `Library.cs`, `PluginIds.cs`, `Watch.cs`, `Reports.cs` and `Actions.cs` hold the names and checks for other mods. Names of cheat menus there are what it looks for, not things it contains.
- `Logos.cs` draws the Steam, Meta and Oculus logos from outlines, taken from the CC0 [Simple Icons](https://github.com/simple-icons/simple-icons) set.
- `WorldLight.cs` and `World.hlsl` are the Normal and Horror world shaders. The mod compiles `World.hlsl` with the shader compiler that comes with Windows (`d3dcompiler_47.dll`) and draws it straight through Direct3D 11. Nothing extra is downloaded or installed.
- `SelfTest.cs` is test code. It's left out of the normal build.

### What it can't do

- It can't look inside anyone's plugins folder. It only sees what a player's game sends to the room, so a mod that hides its name can only be caught by what it does.
- Speed Boost and Pull Mod are named from how a player moves (`Moves.cs`). It takes about half a minute of running, and very weak settings look like normal play. It hasn't been tried on a real cheater yet.
- `Bypass.cs` looks for hidden mods: low gravity, teleporting, going through walls, tagging from far away, hiding outside the map, and erasing a mod name after sharing it. A mod that hides everything and is used gently can still be missed. Bad lag can look like some of these. This was tested with simulated players, not real cheaters.
- `Actions.cs`, `Watch.cs` and `Reports.cs` read network messages: erased or faked mod names, message spam, kick messages, and the reports the game's own cheat checks make. They only read, and never block or change anything. Bad lag can set some of them off. A mod that erased its name before you joined can't be seen this way.
- World scale is a guess from how someone's hands move. Some long arm mods look exactly the same.
- The detector total counts every way of catching someone. It isn't the number of mods. It knows 1,287 mods and menus by name.
- A `?` next to a platform logo means it's a best guess, because that player's game didn't say.
- "Suspicious" doesn't prove someone is cheating. Watch them before you report them.
- The world shaders are screen effects, not real ray tracing: reflections, soft shadows and glow only use what's already on your screen. Only you see them. They can lower your FPS, most of all in the headset, and they show in both eyes when you play through SteamVR. That was tested with SteamVR's pretend headset, not a real one yet. They don't work in the standalone Quest version of the game, because this is a PC mod.
- PC players don't share prediction settings, and their hertz is an estimate.

## Disclaimer

We are not liable for any of your bans. If you get banned with these mods, it's your fault.

These are fan-made mods. They aren't connected to Another Axiom, Gorilla Tag, Valve or Meta. The Steam, Meta and Oculus logos belong to their owners.
