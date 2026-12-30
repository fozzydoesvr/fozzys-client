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

The SHA-256 of `FozzysModChecker.dll` 2.4.1 is:

```
A8F5ECC90323F8A13FD8F2E852F051749EBAC3D71B45B95A3DBC4EAD62B4F716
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
- `Counter.cs` can count how many people are using the mod by sending a random code that changes every start. No address is set in this version, so it sends nothing. Turn it off with `UserCounter`.

**Things worth looking at in the code**

- `Mp4Writer.cs` calls Windows Media Foundation (`mfplat.dll`, `mfreadwrite.dll`) to save videos.
- `Core.cs`, `Library.cs` and `PluginIds.cs` hold the names and checks for other mods. Names of cheat menus there are what it looks for, not things it contains.
- `SelfTest.cs` is test code. It's left out of the normal build.

## What it can't do

- It can't look inside anyone's plugins folder. It only sees what a player's game sends to the room, so a fully hidden mod won't show.
- "Suspicious" doesn't prove someone is cheating. Watch them before you report them.
- PC players don't share prediction settings, and their hertz is an estimate.

## Disclaimer

We are not liable for any of your bans. If you get banned with this, it's your fault.

This is a fan-made mod. It isn't connected to Another Axiom or Gorilla Tag.
