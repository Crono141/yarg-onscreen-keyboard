# YARG On-Screen Keyboard

A BepInEx 5 plugin that lets you type in [YARG](https://github.com/YARC-Official/YARG) with a **guitar, drums or a gamepad**, without a computer keyboard. When a text field gets focus (the music library's search, a rename dialog), a keyboard opens over it:

```
 ROOT                    LETTERS                         GROUP
                         Yellow  Blue   Orange
   LETTERS               [ABC]   [DEF]  [GHI]            [A]
 > DONE                  [JKL]   [MNO]  [PQR]     ->     [B]
   NUMBERS & SYMBOLS     [STU]   [VWX]  [YZ␣]            [C]
```

On a **guitar**, strum picks a row and a colored fret (Yellow / Blue / Orange) opens that cell; strum + Green picks the character. On **drums**, the yellow and blue pads pick a row and the kick moves between columns; no cymbals needed. With a **gamepad or d-pad**, point at a cell by holding the direction (center = middle). Your own YARG menu bindings decide which button does what. A quick press types a lowercase letter; hold it for a capital (on drums, the kick types a capital). Red goes back (Red + Green finishes, Red twice cancels) and Select deletes. Click a text field, or hold Select on a screen with one, to open the keyboard. The full design is in [docs/DESIGN.md](docs/DESIGN.md).

**Status: stage K1, passed on nightly (2026-12-19).** Click a text field (such as the music library's search box), or hold Select (star power) on a screen with one, and the keyboard opens over it. Type with the guitar; the song list filters as you type. If you start typing on a computer keyboard instead, the keyboard gets out of the way.

Settings are in `BepInEx/config/dev.yargonscreenkeyboard.cfg` (created on first start): whether focusing a text field opens it, which held button opens it (Select, Start, Yellow, Blue, Orange or None), how long to hold, and the input style (Auto picks guitar, drums or pointer per player).

## Written with AI

This plugin was written with Claude (Anthropic's AI) for Crono141's own use, and shared in case it helps others: many YARG players have asked for an on-screen keyboard. It's MIT-licensed, so YARG's developers and anyone else are welcome to take any part of it. It is not a YARG pull request: YARG asks PR authors to be able to explain and defend every line, and Crono141 isn't a programmer.

## Install

1. Install BepInEx 5.4.23.6 (Mono build) into your YARG folder ([BepInEx releases](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)). On Linux, set `executable_name="YARG.x86_64"` in `run_bepinex.sh` and start YARG through that script, since the YARC Launcher's Play button starts YARG without BepInEx.
   On Windows, extract `BepInEx_win_x64_5.4.23.6.zip` next to `YARG.exe` instead; the launcher's Play button then works with BepInEx.
2. Put `YargOnscreenKeyboard.dll` in `<YARG folder>/BepInEx/plugins/YargOnscreenKeyboard/`. The same DLL works on Linux and Windows.
3. The YARC Launcher removes BepInEx and all plugins whenever it updates YARG, so repeat both steps after an update.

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
