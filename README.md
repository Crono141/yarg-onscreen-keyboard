# YARG On-Screen Keyboard

A BepInEx 5 plugin that lets you type in [YARG](https://github.com/YARC-Official/YARG) with a **guitar, drums or a gamepad**, without a computer keyboard. When a text field gets focus (the music library's search, a rename dialog), a keyboard opens over it:

```
 FIRST SCREEN                           LETTERS                         GROUP (MNO)
 Yellow    Blue    Orange               Yellow  Blue   Orange           Yellow Blue Orange
                                        [abc]   [def]  [ghi]
 [ABCDEF]  [CLEAR]  [123!@#]            [jkl]   [mno]  [pqr]     ->     [m]   [n]   [o]
                                        [stu]   [vwx]  [yz']
 [space]   [delete] [shift]             [space] [delete] [shift]        [space] [delete] [shift]
```

| First screen | Letters (ABCDEF) |
|---|---|
| ![The first screen: ABCDEF, CLEAR and 123!@# under Yellow, Blue and Orange, with space, delete and shift below](docs/images/first-screen.webp) | ![The letters grid over YARG's music library](docs/images/letters.webp) |
| **One group (MNO)** | **Numbers and symbols (123!@#)** |
| ![The MNO group, its letters under Yellow, Blue and Orange](docs/images/group.webp) | ![The numbers and symbols grid](docs/images/symbols.webp) |

On the first screen, **Yellow opens the letters (ABCDEF), Blue is CLEAR and Orange opens numbers and symbols (123!@#)**, so a guitar player's hand stays on those three frets from the start. In the grid, strum, the d-pad or stick (or the yellow and blue pads on drums) moves the row; a colored fret (or Left/Right and Green) opens a cell, then a colored fret picks the character. On drums, which have no left/right, the kick moves between columns. Every screen has a bottom row with **space, delete and shift**. A quick press types a lowercase letter; hold it for a capital (or use shift). Red goes back, and on the first screen closes the keyboard, keeping what you typed. CLEAR empties the field. Your own YARG menu bindings decide which button does what. It's drawn with YARG's own look: the Yellow, Blue and Orange stripes are the help bar's button colors, the highlighted cell is the song list's selected-row highlight, and the instructions along the bottom use YARG's button glyphs, like its help bar. They follow whoever opened the keyboard: on drums, Yellow up, Blue down, the kick to the next column and Green to select; on a gamepad, the d-pad or stick to move, Green to select and Red to go back; on a guitar, the frets to open and type.

**With more than one player,** the keyboard belongs to whoever opened it (by holding Select, or, after a mouse click, the first player to press a button on it). Other players' buttons do nothing until it closes, so nobody else can type or back out of it by accident. A computer keyboard always works. To let everyone drive it, set `OnlyWhoOpenedIt = false` under `[Input]` in `BepInEx/config/dev.yargonscreenkeyboard.cfg`.

**Status: version 0.12.1.** Guitar and gamepad typing work on nightly; drums are built but not yet tested. Click a text field (such as the music library's search box), or hold Select (star power) on a screen with one, and the keyboard opens just under the page's header, with the rest of the screen dimmed like YARG does while you type. The song list filters as you type. If you start typing on a computer keyboard instead, the keyboard gets out of the way.

It doesn't open on YARG's profile screen: renaming a profile or binding set there is done with a mouse and computer keyboard, and the keyboard would cancel the rename.

Settings are in `BepInEx/config/dev.yargonscreenkeyboard.cfg` (created on first start): whether focusing a text field opens it, which held button opens it (Select, Start, Yellow, Blue, Orange or None), how long to hold, and the input style (Auto goes by each profile's instrument: drums, or everything else).

## Written with AI

This plugin was written with Claude (Anthropic's AI) for Crono141's own use, and shared in case it helps others: many YARG players have asked for an on-screen keyboard. It's MIT-licensed, so YARG's developers and anyone else are welcome to take any part of it. It is not a YARG pull request: YARG asks PR authors to be able to explain and defend every line, and Crono141 isn't a programmer.

## Install

Get the release zip (`YargOnscreenKeyboard-<version>.zip`), unzip it and **close YARG**.

- **Windows:** double-click `Install YARG On-Screen Keyboard.bat`. Then start YARG from the YARC Launcher as usual.
- **Linux:** open a terminal in the unzipped folder and run `bash install.sh` (needs `unzip`, and `curl` or `wget`). Then start YARG from the new **"YARG (with plugins)"** app shortcut: the launcher's Play button starts YARG without BepInEx on Linux. On Bazzite or SteamOS Game Mode, add that shortcut to Steam as a non-Steam game. `install.sh` also handles `YARG.exe` under Wine or Proton (start it with `WINEDLLOVERRIDES="winhttp=n,b"`).

The installer finds your YARC Launcher installs (it asks which one if there are several), installs BepInEx 5.4.23.6 if it's missing (checksum-verified), and copies the plugin.

**After a YARG update:** the launcher replaces the YARG folder, which removes BepInEx and every plugin and their settings. The installer offers to put everything back automatically (Windows: a hidden watcher started at logon; Linux: a systemd user service and the app shortcut), from a copy it keeps of each install's `BepInEx/plugins` and `BepInEx/config`. Otherwise, run it again.

**With YARG Song Browser:** both plugins ship the same installer ([Crono141/yarg-rhythmverse-browser](https://github.com/Crono141/yarg-rhythmverse-browser)). Installing both shares one kept copy (`%LOCALAPPDATA%\YargPlugins` or `~/.local/share/YargPlugins`), one auto-reinstall and one app shortcut, which bring both back.

**Remove:** `powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall` (Windows) or `bash install.sh --uninstall` (Linux), from the unzipped release. That removes the keyboard only; BepInEx and other plugins stay. To turn off only the auto-reinstall: `-RemoveAutoReinstall` or `--remove-auto-reinstall`.

**Build the zip:** `dotnet build src -c Release`, then `installer/package.sh`.

**By hand:** install BepInEx 5.4.23.6 (Mono build) into your YARG folder ([BepInEx releases](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)); on Linux set `executable_name="YARG.x86_64"` in `run_bepinex.sh` and start YARG through that script. Put `YargOnscreenKeyboard.dll` in `<YARG folder>/BepInEx/plugins/YargOnscreenKeyboard/`. The same DLL works on Linux and Windows.

**Needs a recent nightly YARG** (late 2026 on): the keyboard takes button presses through YARG's input interceptors, which stable v0.15.0 doesn't have. On stable the plugin loads, logs why, and stays off.

## Build and test

```bash
cp local.props.example local.props   # then set YargManagedDir to <YARG folder>/YARG_Data/Managed
```

```bash
dotnet build src -c Release
```

```bash
dotnet test tests
```

The tests cover the typing logic only (`src/Model/`), which has no Unity or YARG references. To check a YARG build for everything the plugin uses, without starting the game:

```bash
dotnet run --project tools/HookAudit -- "<YARG folder>/YARG_Data/Managed"
```

## Credits

- [YARG](https://github.com/YARC-Official/YARG) (LGPL-3.0), the game this extends. Nothing in YARG is changed or redistributed.
- [BepInEx](https://github.com/BepInEx/BepInEx) and [HarmonyX](https://github.com/BepInEx/HarmonyX).
- [YARG-Setlist-Bridge](https://github.com/d4g/YARG-Setlist-Bridge) (Unlicense): the build setup against an installed YARG. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- The keyboard layout is Crono141's design.

## License

MIT, see [LICENSE](LICENSE).
