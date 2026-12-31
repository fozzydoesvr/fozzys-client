# Fozzys Mod Checker

A Gorilla Tag mod checker you hold in your hand, with a camera mod built in. For the PC version of the game with BepInEx 5.

**[Join the Discord](https://discord.gg/C9UBPk4Qkm)**

![The menu, with a player open](pictures/menu.jpg)

All of the mod's source code is in this repository, so you can read what it does before you install it.

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (64-bit) in your Gorilla Tag folder.
2. Download `FozzysModChecker.dll` from this repository's Releases page.
3. Put it in `Gorilla Tag\BepInEx\plugins`.
4. Start the game and press X on your left controller. TAB opens the camera on your PC.

## Check that the download matches this code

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

## What it touches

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

## What it can't do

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

We are not liable for any of your bans. If you get banned with this, it's your fault.

This is a fan-made mod. It isn't connected to Another Axiom, Gorilla Tag, Valve or Meta. The Steam, Meta and Oculus logos belong to their owners.
