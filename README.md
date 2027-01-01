# Touch versions of BTD6 mods

Five Bloons TD 6 mods by [doombubbles](https://github.com/doombubbles), changed to work on an Android phone with buttons in the game instead of a keyboard.

> **Not made or supported by doombubbles.** Please don't report problems with these versions to them. If you play on a PC, get the originals: the links are in the table.
>
> **Modified with Claude AI.** See [Credits](#credits) for who made what.

| Mod | Original | What it does on a phone |
| --- | --- | --- |
| Copy/Paste Towers | [copy-paste-towers](https://github.com/doombubbles/copy-paste-towers) | A Copy button in the tower menu, and a Paste button at the right that shows the price |
| Faster Forward | [faster-forward](https://github.com/doombubbles/faster-forward) | A speed button next to the play button |
| In-Game Hero Switch | [in-game-hero-switch](https://github.com/doombubbles/in-game-hero-switch) | A Change Hero button at the top right that opens a list of your heroes, until you place one |
| Time Machine | [time-machine](https://github.com/doombubbles/time-machine) | Go back to any round from the pause menu or the defeat screen |
| Useful Utilities | [useful-utilities](https://github.com/doombubbles/useful-utilities) | Bigger Charts button for damage meters and incoming bloons, and many small extras |

Made for BTD6 58.2 with BTD Mod Helper 3.6.15, and tested on one phone, a Galaxy Note 20 Ultra with Android 13.

## Install

1. Patch your game with the [BTD6 Mod Patcher](https://github.com/Profidence/btd6-android-modding).
2. Download the `.dll` files you want from the [Releases page](../../releases).
3. Put them in `Internal storage/MelonLoader/com.ninjakiwi.bloonstd6/Mods` and restart the game.
4. For less lag, also replace `BTD6AndroidSupport.dll` in that folder with the one from the Releases page. The patcher put an older version there.

Don't sign in to your main Ninja Kiwi account in a modded game. It can get accounts flagged.

## Good to know

- **Useful Utilities:** to use Upgrade Queueing without a Shift key, set its mode to "Any".
- **Fast Forward slows down by itself** when your phone can't keep up. To always use the full speed, turn off "Stay Smooth" in Faster Forward's settings.
- **Jukebox:** only `.ogg` and `.wav` files work on Android.

## Credits

**I didn't write any of this code.** It's the work of doombubbles and the people below, modified with Claude AI (made by Anthropic). I asked for what I wanted, tested it on my phone and reported what broke.

| Mod | Made by | What Claude AI was used for |
| --- | --- | --- |
| [Copy/Paste Towers](https://github.com/doombubbles/copy-paste-towers) | **doombubbles**, with a contribution from **AnakinSkywalker066** | Modified it: buttons in the game instead of keyboard shortcuts, new icons |
| [Faster Forward](https://github.com/doombubbles/faster-forward) | **doombubbles**, with a contribution from **FeeNiiX** | Modified it: a speed button and menu instead of keyboard shortcuts |
| [In-Game Hero Switch](https://github.com/doombubbles/in-game-hero-switch) | **doombubbles** | Modified it: a button and a menu instead of keyboard shortcuts |
| [Time Machine](https://github.com/doombubbles/time-machine) | **doombubbles** | Modified it: works from the pause menu, saves properly on Android, no stops when saving or pausing |
| [Useful Utilities](https://github.com/doombubbles/useful-utilities) | **doombubbles**, with a contribution from **oatsfx** and features ported from [Helpful Additions](https://github.com/Baydock/Helpful-Additions) by **Baydock** | Modified it: bigger charts button and icon, faster charts and upgrade queue, fixes |

They run on [BTD Mod Helper](https://github.com/gurrenm3/BTD-Mod-Helper) by **gurrenm3**, **doombubbles** and contributors, and [LemonLoader](https://github.com/LemonLoader/MelonLoader) by the **LemonLoader** team.

None of these people were involved in this project, so please don't ask them for help with it. [CHANGES.md](CHANGES.md) lists the changes, and [CREDITS.md](CREDITS.md) has the exact versions.

## License

[GNU GPL v3](LICENSE), like the originals.
