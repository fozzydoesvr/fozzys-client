# Fozzy mods: how to use

Seven separate mods for the PC version of Gorilla Tag. Install one, a few, or all of them. None of them needs another one.

| File | What it does |
| --- | --- |
| `FozzysAllInOne.dll` | All seven below and Fozzys Mod Checker in one file |
| `FozzyCameraTablet.dll` | A camera tablet in your hand: GoPro, selfie, first and third person, follow, photos and videos |
| `FozzyUtilityMenu.dll` | Join rooms, player info, microphone, time and weather, soundboard, live chat, music, profiles |
| `FozzyDesktopCasting.dll` | Casting on your PC: freecam, drone, auto director, name tags, scoreboard, minimap, OBS, match tools |
| `FozzyGTFXShaders.dll` | Shader looks: color, bloom, fog, clouds, rain, grass, shadows and presets you can share |
| `FozzyReplaySystem.dll` | Record a round, then watch and film it again with a timeline editor |
| `FozzyWardrobe.dll` | Search and wear cosmetics you own, six outfits, colors, your own 3D items |
| `FozzyThemes.dll` | Menu themes, fonts, backgrounds, profiles, mod on/off switches, mod browser |

## Install

The easy way: close the game and double-click `InstallFozzysClient.bat`. It finds your game, installs BepInEx 5 if it's missing, and installs `FozzysAllInOne.dll` with everything in it. If it can't find the game, drag your Gorilla Tag folder onto it. Older Fozzy DLLs are moved to `BepInEx\replaced-by-fozzy`, not deleted.

By hand:

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (64-bit) in your Gorilla Tag folder and start the game once.
2. Download only the DLLs you want, or just `FozzysAllInOne.dll` for everything. You don't need both.
3. Close the game and put them in `Gorilla Tag\BepInEx\plugins`.
4. Start the game.

To remove one, close the game and delete its DLL.

## Open the menu

- **In VR:** press **B**. The menu opens in your left palm. Touch the buttons with your right hand.
- **On your PC:** press **F1** for the same menu in a window.

However many of these mods you have, there is only one menu. The icons down the side switch between them. If you also use Fozzys Mod Checker, it gets an icon there too, and only one of the two menus is open at a time.

You can change the button, hand, size and position in "Menu position" and "Keys and buttons" (Utility Menu or Themes).

## Keyboard shortcuts

These work when the mod they belong to is installed.

| Key | What it does |
| --- | --- |
| F1 | Desktop window |
| F2 | Replay editor |
| F3 | Casting on or off |
| F8 | Hide the casting overlays |
| F9 | Start or stop recording a replay |
| F10 | Record a casting video |
| F11 | Casting photo |
| Page Up / Page Down | Watch the previous or next player |
| 1 to 9 | Go to a saved camera spot (Ctrl and the number saves it) |
| End | Stop all sounds |

## Each mod in short

**Camera Tablet.** Open the tablet from the Camera tab and pick a mode: hand, selfie, GoPro, first person, third person, free or orbit. Lens changes the field of view and smoothing. Saved keeps your favorite setups. Photos and videos go to `Videos\Fozzys Camera`.

**Utility Menu.** Lobby joins rooms by code. Voice picks your microphone and push to talk. World changes the time and weather, only for you. For the soundboard, put mp3, wav or ogg files in the sounds folder (there is a button that opens it).

**Desktop Casting.** Press F3. Choose a view in the menu, then turn on the overlays you want. Turn on editing to drag them around with the mouse, and scroll over one to resize it. Lists with more players than fit turn their own pages.

**GTFX Shaders.** Turn it on in Presets and pick Cinematic, Realistic, Vibrant, Retro, Toon or Dark. Change any slider to make your own, then save it or share its code. The very first time takes a few seconds to get ready. If your game runs slower, set Quality to Low in Options.

**Replay System.** Press F9 to record and F9 again to stop. Press F2 to open the editor: drag the keyframes on the timeline, cut, change the speed, and export an MP4. Your work saves itself.

**Wardrobe.** You can only wear what you own. Anything else says NOT OWNED and can only be tried on the mannequin, which nobody else sees. Save up to six outfits. For your own 3D items, put an OBJ file and a PNG with the same name in the custom folder.

**Themes.** Pick a theme or make your own and keep three of them. Profiles remember your settings and which mods are on. Turning a mod on or off counts from the next time you start the game.

## Playing with others

Everything works with any number of players in the room.

If other players have these mods too, you can find them under "Fozzy players". You can copy their menu color or shader look, and you see their custom items if you both have the same file.

For this, your game shares a short text with the room: which Fozzy mods you have, your menu color, your shader look and the names of your custom items. It is only shared in **private and modded rooms** unless you change that. Set "Share in" to Off to share nothing.

Time, weather, shaders and themes are only ever seen by you.

## Things that need your own setup

- **OBS:** in OBS, open Tools, WebSocket Server Settings, turn the server on and copy the password. Type it in Desktop Casting, Stream, OBS.
- **Twitch chat:** type the channel name in Chat setup.
- **YouTube chat:** needs your own free YouTube Data API key from Google Cloud.
- **Spotify:** needs your own free app from developer.spotify.com. The menu shows the address to add to it. Spotify only allows play, pause and skip with Premium.

Passwords and keys stay on your PC in `BepInEx\config\FozzySuite.private.json`. Never send anyone that file. Exported settings leave them out.

## If something does not work

- **No menu:** wait until you can move in the game, then press B again. Check that the DLL is directly in `BepInEx\plugins`.
- **Cosmetics say they are loading:** the game has to be online and finish loading your items first.
- **Something else:** look for "Fozzy" in `BepInEx\LogOutput.log` and share those lines on the [Discord](https://discord.gg/C9UBPk4Qkm).

Other people's mods can get accounts banned, especially in public rooms. Use mods in private or modded rooms.
