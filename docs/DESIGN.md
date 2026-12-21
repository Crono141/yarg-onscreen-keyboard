# YARG On-Screen Keyboard: design

Text entry in YARG with a 5-fret guitar, a gamepad or drums, without touching a computer keyboard. This is Crono141's concept (sketch of 2026-12-19) with the gaps filled in; items marked **Decide** need Crono141's call. The rules below are implemented and unit-tested in `src/Model/KeyboardModel.cs` (`tests/`).

YARG has no on-screen keyboard of its own (checked in YARG v0.15.0 and the dev branch, 2026-12-19).

## What the keyboard receives

It listens only to YARG's **menu actions**, never to raw devices. YARG already turns every instrument into the same actions, so one keyboard works for all of them, with the player's own bindings:

| Action | 5-fret guitar | Gamepad | 4-lane pro drums | 5-lane drums |
|---|---|---|---|---|
| `Up` / `Down` | strum up / down, d-pad | stick, d-pad | **yellow pad / blue pad**, d-pad | d-pad only |
| `Left` / `Right` | Move the column highlight (d-pad, stick, a guitar's d-pad). `Green` then opens the highlighted cell. The column highlight starts in the middle. Guitars without a d-pad (like Crono141's GH3 Santroller) use the colored frets instead. |
| `Green` | green fret | A | green pad, green cymbal | green pad |
| `Red` | red fret | B | red pad | red pad |
| `Yellow` | yellow fret | Y | **yellow cymbal** | yellow cymbal |
| `Blue` | blue fret | X | **blue cymbal** | blue pad |
| `Orange` | orange fret | LB | **kick** | orange cymbal, kick |
| `Start` / `Select` | Start / Select (star power) button | Start / Back | Start / Select | Start / Select |

These are YARG's default menu bindings, the same in v0.15.0 (`Assets/Script/Input/Bindings/Defaults/BindingCollection.*.cs`) and nightly (`Assets/Script/Input/Bindings/Reusable/Defaults/ReusableBindingSetDefaults.*.cs`). **MIDI drum kits have no default menu bindings**: the player binds them in YARG's profile settings. The handler gets the player with each action (`NavigationContext.Player`), so the keyboard can also tell which instrument pressed it if a layout ever needs to differ per instrument.

**One player at a time (0.10.0).** YARG's menus take every player's buttons, and so did the keyboard until 0.10.0. Now it belongs to the player who opened it: the one holding the open button, or, when it opened on focus (a mouse click, a dialog), the first player to press a button on it. Other players' presses are swallowed (they don't reach the menus underneath either), and their releases don't finish the owner's long press. The computer keyboard (no player) always gets through. `[Input] OnlyWhoOpenedIt = false` goes back to everyone.

Drums must work **without cymbals** (Crono141, 2026-12-19): a plain kit has four pads and a kick, and with YARG's default bindings that's Red (back), Up (yellow pad), Down (blue pad), Green (accept) and Orange (kick). Drums have no left/right, so the kick moves the column highlight right, wrapping around (see [Input styles](#input-styles)); that's the only drum-specific rule. Space, delete and capitals (SHIFT) are on the bottom row, like for everyone else. Since 0.12.0 the yellow and blue cymbals step rows like the pads (they opened the Yellow and Blue columns before), so the hints' "Yellow: Up, Blue: Down" holds whichever a drummer hits (`Hints.ForDrums`).

## Layout

Three views. The grid is three rows tall (the strum bar's up / middle / down); **the root and a group are one row of three**, under the Yellow / Blue / Orange columns (the root since 0.9.0, Crono141, 2026-12-20: a fret opens the letters, CLEAR or numbers and symbols with one press; the cells read ABCDEF, CLEAR and 123!@# since 0.9.1, as "NUMBERS & SYMBOLS" didn't fit, so the hand stays on the three frets from the first screen; before, the root was one column chosen with the strum bar and Green). **Every view also has a bottom row: `SPACE | DELETE | SHIFT`**, each cell with a stripe of its fret color, so the colored buttons work there too (Crono141, 2026-12-19: one layout every instrument reaches the same way). The root's middle cell is **CLEAR** (it empties the field and keeps the keyboard open); the highlight starts on LETTERS, so Green alone never clears. Finishing is Red at the root, which keeps the text. On drums the kick moves along the root's cells.

```
 FIRST SCREEN                           LETTERS                         GROUP (MNO)
 Yellow    Blue    Orange               Yellow  Blue   Orange           Yellow Blue Orange
                                        [abc]   [def]  [ghi]
 [ABCDEF]  [CLEAR]  [123!@#]            [jkl]   [mno]  [pqr]     ->     [m]   [n]   [o]
                                        [stu]   [vwx]  [yz']
 [space]   [delete] [shift]             [space] [delete] [shift]        [space] [delete] [shift]
```

- **Letters:** `ABC DEF GHI / JKL MNO PQR / STU VWX YZ'`. (The sketch's `FGI` should be `GHI`.) `YZ` has a free third slot: space was there until 0.11.1 (a YARG developer's request, through Crono141, 2026-12-20: SPACE is on the bottom row in every view), and since 0.11.2 it's an apostrophe, for titles like "Don't Stop Believin'" (Crono141). A cell may still hold fewer than three characters; the group's highlight then stays on the ones it has.
- **Numbers and symbols** (proposed; the sketch left it open). These are the characters that turn up in song titles, artists and charter names:

  ```
  [1 2 3]  [4 5 6]  [7 8 9]
  [0 . ,]  [' - &]  [! ? :]
  [( ) /]  [+ # @]  [_ $ *]      (␣ _ $ until 0.10.0)
  ```

  **Decide:** keep this, or a phone-style grid where each digit carries symbols (the sketch's `1 ! ,` cell).

## Controls

The same in every view:

| Input | Does |
|---|---|
| `Up` / `Down` | Move the row highlight. Each view opens with the **middle row** highlighted, so any row is at most one strum away. No wrap-around, so an extra strum is harmless. |
| `Green` | Activate the highlighted cell: open a view, pick a character, CLEAR the field, or a bottom-row action. |
| `Yellow` / `Blue` / `Orange` | In a grid: open that column's cell in the highlighted row (the sketch's "strum + colored fret"). In a group: type the first / second / third character directly. On the bottom row: space / delete / shift. |
| `Left` / `Right` | Move the column highlight in the grid, a group or the bottom row (d-pad, stick, a guitar's d-pad). Drums use the kick instead (it moves right, wrapping). `Green` then activates the highlighted cell. Guitars without a d-pad use the colored frets. |
| `Red` | Back one view: from a group to the grid, from the grid to the root (with the grid's own cell highlighted, so Red then Green just re-enters it). **At the root, Red closes the keyboard and keeps the text** (Crono141, 2026-12-19): mashing Red leaves the search filter on, and Red on YARG's filtered list is what clears it. There's no cancel-and-restore any more. |
| `Select` | Backspace, from any view, at once. That's star power on a guitar, Back/View on a gamepad, the kit's Select button on plastic drums; a MIDI kit can bind any spare pad or the hi-hat pedal to Menu Select. (On a computer keyboard, YARG's default menu binding for Select is already Backspace.) |
| Hold `Red` | Backspace after 0.5 s, repeating while held. A short Red goes back when it's released. **Not on drums**: there Red acts at once, because pads can't be held and some MIDI kits never report a release; drums delete with DELETE on the bottom row (or Select). |
| `Down` past the last row | The bottom row: `SPACE | DELETE | SHIFT`. `Green` activates the highlighted cell, `Yellow` / `Blue` / `Orange` activate their cell directly, `Left` / `Right` (or the kick) move along it. The cursor stays there, so deleting three characters is Green, Green, Green. SHIFT is one-shot: the next letter is a capital. |
| `Start` | Also closes, keeping the text, if it gets through. On nightly, YARG's overshell takes the Start button (Crono141, b4509), so nothing relies on it. |

**After a character is picked, the keyboard goes back to the grid, not the root**, so the next letter takes two steps: row + color to open a group, then a color (or Left/Right + Green) to pick the letter. That's 2 to 3 inputs per character. For example, `m` is: Blue (the middle row is already highlighted; opens `mno`), then Yellow.

## Input styles

Decided by Crono141 on 2026-12-19, so that one keyboard UI works on every instrument. **Which button sends which menu action is always the player's own YARG menu bindings.** The style only covers what drums lack:

| Style | Who (with `[Input] Style = Auto`) | Up / Down | Left / Right | Orange |
|---|---|---|---|---|
| **Strum** | every profile that isn't drums: guitars, gamepads, keys, MIDI-pro adapters; also the computer keyboard | step the row (strum bar, d-pad, stick) | step the column | open the right column |
| **Drums** | any profile whose instrument is drums (four-lane, five-lane, elite), plastic or MIDI | step the row (yellow / blue pads) | step the column (kit d-pad, if any) | **kick: move the column highlight right, wrapping around** |

The style comes from the profile's instrument setting (Crono141's suggestion), not from detecting devices. Green opens or types, Red goes back, Select deletes, and the bottom row works the same in both styles. `[Input] Style` in the config forces one style for everyone. A drums player with only pads and kick types `Go` like this: yellow pad, Green (letters); yellow pad, kick, Green (opens ghi, h highlighted); blue pad (bottom row, on delete), kick (shift), Green (shift on); yellow pad (back to the letters, on i), kick (g), Green (G); Green (opens mno), kick (o), Green (o); Red, Red (closed, text kept). A test types it exactly this way.

An earlier build (0.3.0 to 0.5.0) also had a snap-to-center pointer style for gamepads, a kick-types-a-capital rule and a kick-deletes-at-the-root rule for drums; Crono141 replaced all three with the bottom row and plain stepping, because the drum rules strayed too far from the other instruments.

**Capitals** (decided by Crono141, 2026-12-19). A quick press of the button that types a letter types it lowercase; holding it for 0.4 s types it as a capital, which appears as soon as the time is up. That works for Green and, on a guitar, for Yellow / Blue / Orange in a group, and the letter is fixed when the button goes down. **SHIFT** on the bottom row also makes the next letter a capital; it's the drums' way, since pads can't be held. Letters are shown lowercase on the keyboard, as a quick press types them. Settings: `[Typing] CapitalHoldSeconds` (0.4), and `AutoCapitalize` (off) to also capitalize word starts automatically.

**Live updates.** Each typed character goes straight into the text field (raising its change event), so a page that searches as you type updates while the player types. YARG's music library does; Crono141's Song Browser will, waiting for a short pause before each search so a song site gets one request per pause, never one per key.

## A computer keyboard still works

If a computer keyboard is connected, the player can type into the search box directly. In nightly, YARG blocks menu navigation while a text field has focus, except for schemes pushed with `Navigator.PushTextInputScheme`. YARG's own music-library search uses it so the player can leave the search field. Stable uses a `TextFieldNavigationDisabler` component instead.

## How it fits into YARG

- **Its own plugin and repo.** It works on **every** text field in YARG, not just ours: when any `TMP_InputField` gets focus (the music library's search via the `Search` menu action, YARG's rename dialogs, the browser's search box), the keyboard opens over it, types into it, and submits it on Done. While it's open it takes input through `Navigator.PushTextInputScheme` (nightly), which YARG made for letting menu actions through while a text field has focus.
- **It needs no other plugin, and no plugin needs it.** Crono141's [Song Browser](https://github.com/Crono141/yarg-rhythmverse-browser) uses a plain text field for its search box: with this plugin installed, controllers can type into it; without it, a computer keyboard (or Steam's keyboard, Steam + X) still works.
- **Opening it: when a text field gets focus** (a mouse click, or a dialog focusing its own field), unless the computer keyboard was used in the last 1.5 s (Tab is YARG's Search key; that player types for real). **Or hold Select** (star power on a guitar). Both are settings (`[Open]` in `BepInEx/config/dev.yargonscreenkeyboard.cfg`), and the hold button can be Select, Start, Yellow, Blue, Orange or None: Crono141's first test guitar had a broken Select, and its mouse click didn't open K1's first build, which only had the hold. If a computer-keyboard character is typed while the keyboard is open, it closes and gives the field back with that character. Original hold design: On a screen with a text field (the music library's search, a rename dialog, the browser's search box), holding Select focuses the field and opens the keyboard. Decided by Crono141 2026-12-19: Start is taken by the overshell, and YARG's own `Search` menu action has no guitar or drum binding by default (only Tab on a computer keyboard). A short press of Select keeps doing whatever YARG does with it; inside the keyboard, a short press is backspace.
- **Not a YARG pull request.** YARG's `CONTRIBUTING.md` requires the submitter to understand and defend all AI-written code, and all human-facing text in a PR to be written by a person. Crono141 isn't a coder, so instead the plugin is published openly (MIT), with a clear note that it was written with Claude, and YARG's maintainers are welcome to take any of it. Once YARG has its own on-screen keyboard, this plugin should step aside. Many players have asked for an on-screen keyboard (YARG's issue tracker and Discord, checked by Crono141 on 2026-12-19); nobody is working on one.
- **Built from scratch at runtime** on its own canvas, like Setlist-Bridge's QR overlay, borrowing YARG's font. That way it doesn't depend on YARG's prefab layouts, which change between versions.
- **`KeyboardModel`** (views, cursor, text, and what each menu action does) has no Unity or YARG references, so all the input logic is unit-tested outside the game.

## Stages

Each stage ends with something Crono141 can check. Don't start a stage before the previous one's check passes.

- **K0: logic and tests (passed 2026-12-19 on nightly b4509).** `KeyboardModel`, the layouts, unit tests (including typing "Iron Maiden" input by input). The plugin builds against nightly b4507 and stable v0.15.0 and logs that it loaded. *Check:* the BepInEx log shows `YARG On-Screen Keyboard 0.0.1 loaded.`
- **K1: typing with a guitar (passed 2026-12-19 on nightly, version 0.2.0: opened by clicking the search box, typed with the guitar).** How it works: holding Select for 0.5 s (from a guitar, drums or gamepad, never the computer keyboard, whose Select is Backspace) opens the keyboard over the focused text field, else the music library's search box, else the screen's only text field. While open, a `Navigator` input interceptor takes every menu press (strum repeats included); the field is unfocused first because YARG ignores menu input while a text field has focus. Every change is written into the field, which raises its change event, so the music library filters as you type. The overlay is its own canvas built in code. Originally planned: watch for a focused `TMP_InputField`; open the overlay over it (own canvas, YARG's font); feed menu actions through `Navigator.PushTextInputScheme`; write the text into the field and submit it on Done; restore it on cancel. Add the plugin's hook targets and startup check (the browser's `HookTargets` pattern). *Check:* in nightly, open the music library's search and type a word with only the guitar.
- **K2: drums, gamepad and polish.** Built so far (version 0.3.0): the three input styles above, chosen per player, with a config override, and hints for each. Also built (0.4.0): capitals by long press, or the kick on drums; **guitar typing with capitals confirmed by Crono141 on nightly, 2026-12-19** ("takes a little getting used to", like any non-QWERTY on-screen keyboard). 0.5.0: hold Red to delete; gamepad pointing confirmed by Crono141. 0.6.0: the bottom row (SPACE / DELETE / SHIFT) in every view, plain stepping for gamepads, and drums differ only in the kick moving between columns; bottom row confirmed by Crono141. 0.7.0: fret-color stripes on the bottom row, a group's letters side by side (two rows with the bottom row), Red at the root closes keeping the text, and DONE became CLEAR. **0.7.0 confirmed by Crono141 on nightly ("feels right"), 2026-12-19.** 0.9.0: the root is one row of three that Yellow / Blue / Orange open directly; 0.9.1: its cells read ABCDEF / CLEAR / 123!@#. 0.10.0 (asked for by a YARG developer, through Crono141, 2026-12-20): no space in the symbols grid (its last cell is `_ $ *`; SPACE is on the bottom row), the Yellow / Blue / Orange stripes read from YARG's help-bar icon colors (`MenuData.NavigationIcons.GetColor`, which has one color per menu action for every instrument; the keyboard keeps a copy of b4513's values in case it can't read them), a near-white highlight instead of yellow so it isn't mistaken for the Yellow column, and only the player who opened the keyboard can use it (`[Input] OnlyWhoOpenedIt`, below). 0.11.0 (Crono141, 2026-12-20): the hint line is built like YARG's help bar, from its own glyphs (`NavigationIcons.GetIcon`, and the up/down glyph from a `HelpBarButton`'s `_verticalDirectionalIcon`), colored like it, in capitals, with what holding does under each label in smaller type; and it follows whoever opened the keyboard (`src/Model/Hints.cs`): drums show yellow up, blue down, the kick for the next column and Green to select; gamepads (YARG's `LayoutHelper.GetFamily` says every controller on the profile is a gamepad) only the d-pad, Green and Red; guitars the frets. The computer keyboard gets the gamepad's. The highlighted cell is the music library's selected song row: its `TrackSelectedBackground` bar under its `MusicLibraryGradient` fade, found by name among the game's loaded sprites, or rebuilt from their colors if they aren't loaded. Each of these fails soft: no glyphs, the hints name the buttons; no gamepad check, gamepads get the guitar hints. 0.12.0 (Crono141, 2026-12-20), brought back from the version written for YARG itself (YARC-Official/YARG#1907): the panel sits under the page's header, clear of the help bar and the players' strip; the music library's search box keeps its focused look (the screen dimmed around it) while the keyboard types into it, which also ends a flicker on clicking it, since the keyboard takes the box's focus away and YARG undims on that; the hints follow the instrument's button order (Green, Red, Yellow, Blue, Orange on guitar; the pads left to right with the kick last on drums) and name what each button does where the highlight is (Letters / Clear / Symbols on the first screen, Space / Delete / Shift on the bottom row, Type with Capital on hold in a group); any controller that isn't an instrument gets the gamepad's hints; the bottom row reads Space / Delete / Shift. 0.12.1 (Crono141, 2026-12-21): the keyboard stays away from YARG's profile screen. Clicking a profile's (or binding set's) name to rename it showed the keyboard for one frame and cancelled the rename: those fields end their edit when they lose focus (ProfileCenterPane.SetNameEditMode), and the keyboard takes the focus to get menu input. Profiles are edited with a mouse and computer keyboard for now anyway. The check (`YargBridge.OnProfileScreen`) looks for YARG's `ProfilesMenu` above the field, by name like the file picker's. Still to do: sounds. *Check:* type a search with a gamepad (Linux), and with the drum kit (Crono141's Windows install, which needs BepInEx for Windows; see the README).
- **K3: release.** GitHub release with the DLL, install notes, and Crono141's own post on YARG's Discord.

## Where the keyboard stays closed (0.7.1)

Found in game (Crono141, 2026-12-19): YARG's folder picker has its own path box, the keyboard opened on it, and the player was stuck. While the picker is open YARG holds an input blocker (`Navigator.PushInputBlocker`), and then it drops every menu press before the keyboard's interceptor sees it, so the keyboard was open but deaf. Typing a letter on a computer keyboard got out of it.

So the keyboard now:

- never opens on the folder and file picker's own fields (SimpleFileBrowser), which are for a mouse and a real keyboard;
- never opens while YARG ignores menu input (an input blocker is held, or menu input is switched off), and closes itself if that starts while it's open.

In YARG nightly b4509 only the folder and file pickers, the loading screen and the overshell hold input blockers; ordinary dialogs (rename and so on) don't, so the keyboard still works in them.
