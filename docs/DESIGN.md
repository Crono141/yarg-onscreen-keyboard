# YARG On-Screen Keyboard: design

Text entry in YARG with a 5-fret guitar, a gamepad or drums, without touching a computer keyboard. This is Crono141's concept (sketch of 2026-12-19) with the gaps filled in; items marked **Decide** need Crono141's call. The rules below are implemented and unit-tested in `src/Model/KeyboardModel.cs` (`tests/`).

YARG has no on-screen keyboard of its own (checked in YARG v0.15.0 and the dev branch, 2026-12-19).

## What the keyboard receives

It listens only to YARG's **menu actions**, never to raw devices. YARG already turns every instrument into the same actions, so one keyboard works for all of them, with the player's own bindings:

| Action | 5-fret guitar | Gamepad | 4-lane pro drums | 5-lane drums |
|---|---|---|---|---|
| `Up` / `Down` | strum up / down, d-pad | stick, d-pad | **yellow pad / blue pad**, d-pad | d-pad only |
| `Left` / `Right` | d-pad (if the guitar has one) | stick, d-pad | d-pad | d-pad |
| `Green` | green fret | A | green pad, green cymbal | green pad |
| `Red` | red fret | B | red pad | red pad |
| `Yellow` | yellow fret | Y | **yellow cymbal** | yellow cymbal |
| `Blue` | blue fret | X | **blue cymbal** | blue pad |
| `Orange` | orange fret | LB | **kick** | orange cymbal, kick |
| `Start` / `Select` | Start / Select (star power) button | Start / Back | Start / Select | Start / Select |

These are YARG's default menu bindings, the same in v0.15.0 (`Assets/Script/Input/Bindings/Defaults/BindingCollection.*.cs`) and nightly (`Assets/Script/Input/Bindings/Reusable/Defaults/ReusableBindingSetDefaults.*.cs`). **MIDI drum kits have no default menu bindings**: the player binds them in YARG's profile settings. The handler gets the player with each action (`NavigationContext.Player`), so the keyboard can also tell which instrument pressed it if a layout ever needs to differ per instrument.

Drums must work **without cymbals** (Crono141, 2026-12-19): a plain kit has four pads and a kick, and with YARG's default bindings that's Red (back), Up (yellow pad), Down (blue pad), Green (accept) and Orange (kick). So the kick is the only spare input, and it moves between columns (see [Input styles](#input-styles)). On a pro kit the yellow and blue cymbals still send Yellow and Blue, which open those columns directly as a shortcut.

## Layout

Three views, each three rows tall, matching the strum bar's up / middle / down.

```
 ROOT                    LETTERS GRID                    GROUP
                         Yellow  Blue   Orange
 > LETTERS               [ABC]   [DEF]  [GHI]            [A]
   DONE                  [JKL]   [MNO]  [PQR]     ->     [B]
   NUMBERS & SYMBOLS     [STU]   [VWX]  [YZ␣]            [C]
```

- **Letters:** `ABC DEF GHI / JKL MNO PQR / STU VWX YZ␣`. (The sketch's `FGI` should be `GHI`.) `YZ` has a free third slot, so space goes there.
- **Numbers and symbols** (proposed; the sketch left it open). These are the characters that turn up in song titles, artists and charter names:

  ```
  [1 2 3]  [4 5 6]  [7 8 9]
  [0 . ,]  [' - &]  [! ? :]
  [( ) /]  [+ # @]  [␣ _ $]
  ```

  **Decide:** keep this, or a phone-style grid where each digit carries symbols (the sketch's `1 ! ,` cell).

## Controls

The same in every view:

| Input | Does |
|---|---|
| `Up` / `Down` | Move the row highlight. Each view opens with the **middle row** highlighted, so any row is at most one strum away. No wrap-around, so an extra strum is harmless. |
| `Green` | Activate the highlighted cell: open a view, pick a character, or Done. |
| `Yellow` / `Blue` / `Orange` | In a grid: open that column's cell in the highlighted row (the sketch's "strum + colored fret"). In a group: pick the first / second / third character directly (optional shortcut; strum + Green also works). |
| `Left` / `Right` | Optional: move a column highlight (gamepads, guitars with a d-pad). `Green` then opens the highlighted cell. The column highlight starts in the middle. Guitars without a d-pad (like Crono141's GH3 Santroller) never need it. |
| `Red` | Back one view. From a group back to the grid; **from the grid to the root with DONE highlighted**, so **Red + Green finishes** and **Red twice cancels** (restoring the text as it was). |
| `Select` | Backspace, from any view, at once. That's star power on a guitar, Back/View on a gamepad, the kit's Select button on plastic drums; a MIDI kit can bind any spare pad or the hi-hat pedal to Menu Select. (On a computer keyboard, YARG's default menu binding for Select is already Backspace.) |
| Hold `Red` | Backspace after 0.5 s, repeating while held (Crono141, 2026-12-19: Select isn't always handy). A short Red goes back when it's released. **Not on drums**: there Red acts at once, because pads can't be held and some MIDI kits never report a release. |
| Kick, drums, first screen | Backspace. The kick has no other job there: to fix a typo, Red (back to the first screen), kick once per letter, then yellow pad + Green to return to the letters. |
| `Start` | Also finishes, if it gets through. On nightly, YARG's overshell takes the Start button (Crono141, b4509), so nothing relies on it. |

**After a character is picked, the keyboard goes back to the grid, not the root**, so the next letter takes two steps: row + color, then row + Green. That's 2 to 4 inputs per character. For example, `M` is: Blue (middle row is already highlighted, opens `MNO`), then strum up and Green (or just Yellow with the shortcut).

## Input styles

Decided by Crono141 on 2026-12-19, so that one keyboard UI works on every instrument. **Which button sends which menu action is always the player's own YARG menu bindings**; the style only decides what those actions mean, because the bindings can't say it: a strum and a d-pad both send Up, but a strum is a tap and a d-pad is held; the kick and the orange fret both send Orange.

| Style | Who (with `[Input] Style = Auto`) | Up / Down | Left / Right | Orange | Yellow / Blue |
|---|---|---|---|---|---|
| **Strum** | a guitar (PlasticBand guitar device), and the computer keyboard | step the row highlight | step the column (if the guitar has a d-pad) | open the right column | open the left / middle column |
| **Drums** | any profile whose instrument is drums (four-lane, five-lane, elite), plastic or MIDI | step the row (yellow / blue pads) | step the column (kit d-pad) | **kick: move the column highlight right, wrapping around** | cymbals, if present: open the left / middle column |
| **Pointer** | everything else: gamepads, keys, MIDI-pro adapters | **the held d-pad or stick points at a cell**: up+left is top-left, neutral is the middle; release snaps back to the middle | (part of the pointing) | open the right column | open the left / middle column |

Green opens or types, Red goes back, Select deletes, in every style. `[Input] Style` in the config forces one style for everyone if Auto guesses wrong. A drums player with only pads and kick types `Go` like this: yellow pad, Green (letters); yellow pad, kick, Green (GHI); yellow pad, Green (G); Green (MNO); blue pad, Green (o); Red, Green (done). The tests cover both drums and pointing.

**Capitals** (decided by Crono141, 2026-12-19). A quick press of the button that types a letter types it lowercase; holding it for 0.4 s types it as a capital, which appears as soon as the time is up. That works for Green and, on a guitar, for Yellow / Blue / Orange in a group. The letter is fixed when the button goes down, so on a gamepad letting go of the d-pad first can't change it. Drum pads can't be held, so on drums **the kick types the highlighted letter as a capital** (the kick has no other job while a group is open). Letters are shown lowercase on the keyboard, as a quick press types them. Settings: `[Typing] CapitalHoldSeconds` (0.4), and `AutoCapitalize` (off) to also capitalize word starts automatically.

**Live updates.** Each typed character goes straight into the text field (raising its change event), so a page that searches as you type updates while the player types. YARG's music library does; the Rhythmverse browser will, waiting for a short pause before each search so Rhythmverse gets one request per pause, never one per key.

## A computer keyboard still works

If a computer keyboard is connected, the player can type into the search box directly. In nightly, YARG blocks menu navigation while a text field has focus, except for schemes pushed with `Navigator.PushTextInputScheme`. YARG's own music-library search uses it so the player can leave the search field. Stable uses a `TextFieldNavigationDisabler` component instead.

## How it fits into YARG

- **Its own plugin and repo.** It works on **every** text field in YARG, not just ours: when any `TMP_InputField` gets focus (the music library's search via the `Search` menu action, YARG's rename dialogs, the browser's search box), the keyboard opens over it, types into it, and submits it on Done. While it's open it takes input through `Navigator.PushTextInputScheme` (nightly), which YARG made for letting menu actions through while a text field has focus.
- **It needs no other plugin, and no plugin needs it.** Crono141's [Rhythmverse browser](https://github.com/Crono141/yarg-rhythmverse-browser) uses a plain text field for its search box: with this plugin installed, controllers can type into it; without it, a computer keyboard (or Steam's keyboard, Steam + X) still works.
- **Opening it: when a text field gets focus** (a mouse click, or a dialog focusing its own field), unless the computer keyboard was used in the last 1.5 s (Tab is YARG's Search key; that player types for real). **Or hold Select** (star power on a guitar). Both are settings (`[Open]` in `BepInEx/config/dev.yargonscreenkeyboard.cfg`), and the hold button can be Select, Start, Yellow, Blue, Orange or None: Crono141's first test guitar had a broken Select, and its mouse click didn't open K1's first build, which only had the hold. If a computer-keyboard character is typed while the keyboard is open, it closes and gives the field back with that character. Original hold design: On a screen with a text field (the music library's search, a rename dialog, the browser's search box), holding Select focuses the field and opens the keyboard. Decided by Crono141 2026-12-19: Start is taken by the overshell, and YARG's own `Search` menu action has no guitar or drum binding by default (only Tab on a computer keyboard). A short press of Select keeps doing whatever YARG does with it; inside the keyboard, a short press is backspace.
- **Not a YARG pull request.** YARG's `CONTRIBUTING.md` requires the submitter to understand and defend all AI-written code, and all human-facing text in a PR to be written by a person. Crono141 isn't a coder, so instead the plugin is published openly (MIT), with a clear note that it was written with Claude, and YARG's maintainers are welcome to take any of it. Once YARG has its own on-screen keyboard, this plugin should step aside. Many players have asked for an on-screen keyboard (YARG's issue tracker and Discord, checked by Crono141 on 2026-12-19); nobody is working on one.
- **Built from scratch at runtime** on its own canvas, like Setlist-Bridge's QR overlay, borrowing YARG's font. That way it doesn't depend on YARG's prefab layouts, which change between versions.
- **`KeyboardModel`** (views, cursor, text, and what each menu action does) has no Unity or YARG references, so all the input logic is unit-tested outside the game.

## Stages

Each stage ends with something Crono141 can check. Don't start a stage before the previous one's check passes.

- **K0: logic and tests (passed 2026-12-19 on nightly b4509).** `KeyboardModel`, the layouts, unit tests (including typing "Iron Maiden" input by input). The plugin builds against nightly b4507 and stable v0.15.0 and logs that it loaded. *Check:* the BepInEx log shows `YARG On-Screen Keyboard 0.0.1 loaded.`
- **K1: typing with a guitar (passed 2026-12-19 on nightly, version 0.2.0: opened by clicking the search box, typed with the guitar).** How it works: holding Select for 0.5 s (from a guitar, drums or gamepad, never the computer keyboard, whose Select is Backspace) opens the keyboard over the focused text field, else the music library's search box, else the screen's only text field. While open, a `Navigator` input interceptor takes every menu press (strum repeats included); the field is unfocused first because YARG ignores menu input while a text field has focus. Every change is written into the field, which raises its change event, so the music library filters as you type. The overlay is its own canvas built in code. Originally planned: watch for a focused `TMP_InputField`; open the overlay over it (own canvas, YARG's font); feed menu actions through `Navigator.PushTextInputScheme`; write the text into the field and submit it on Done; restore it on cancel. Add the plugin's hook targets and startup check (the browser's `HookTargets` pattern). *Check:* in nightly, open the music library's search and type a word with only the guitar.
- **K2: drums, gamepad and polish.** Built so far (version 0.3.0): the three input styles above, chosen per player, with a config override, and hints for each. Also built (0.4.0): capitals by long press, or the kick on drums; **guitar typing with capitals confirmed by Crono141 on nightly, 2026-12-19** ("takes a little getting used to", like any non-QWERTY on-screen keyboard). 0.5.0: hold Red to delete, the kick deletes on drums' first screen, and the hints show delete for every instrument; gamepad pointing confirmed by Crono141. Still to do: the symbols grid decision, sounds, help-bar labels. *Check:* type a search with a gamepad (Linux), and with the drum kit (Crono141's Windows install, which needs BepInEx for Windows; see the README).
- **K3: release.** GitHub release with the DLL, install notes, and Crono141's own post on YARG's Discord.
