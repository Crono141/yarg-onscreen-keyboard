# YARG On-Screen Keyboard

BepInEx 5 plugin (`netstandard2.1`) that opens an on-screen keyboard over any focused text field in YARG, driven by guitar, drums or gamepad through YARG's menu actions. **Nightly YARG only** (late 2026 on): it relies on `Navigator.AddInputInterceptor`, which stable v0.15.0 lacks. On stable the startup hook check switches it off. Design and stages: `docs/DESIGN.md`. Sister project: YARG Song Browser, Crono141/yarg-rhythmverse-browser (same author; its `docs/HOOKS.md` documents YARG's menus, navigation and text input in depth).

## Build and test

```bash
dotnet build src -c Release   # needs local.props (copy local.props.example)
dotnet test tests             # the Unity-free typing logic
dotnet run --project tools/HookAudit -- "<YARG>/YARG_Data/Managed"   # every YARG internal used, offline
```

- The build compiles against an installed YARG's `YARG_Data/Managed`, never YARG's source. Never commit those DLLs; every reference is `Private="false"`. `BepInExCoreDir` builds without `nuget.bepinex.dev`.
- There's no YARG in CI or the cloud sandbox: in-game behavior is checked by Crono141 at each stage's check.

## Layout

- `src/Model/`: the typing logic (no Unity or YARG references), unit-tested in `tests/`.
- `src/Game/`: everything that touches YARG. `YargBridge` (all YARG calls, `NoInlining`), `HookTargets` / `HookChecker`.
- `src/UI/KeyboardOverlay.cs`: the on-screen panel, its own canvas built in code, YARG's font borrowed.
- `src/KeyboardController.cs`: hold-Select detection, choosing the text field, routing presses, writing the text back.
- `installer/`: the Windows (`install.ps1` + `.bat`) and Linux (`install.sh`) installers and `package.sh`, which builds `dist/YargOnscreenKeyboard-<version>.zip`. The two installer scripts are shared with YARG Song Browser and must stay identical to `Crono141/yarg-rhythmverse-browser`'s `installer/install.sh` and `install.ps1`: change them there and copy them here (raise `INSTALLER_VERSION` / `$InstallerVersion` when they change). Test `install.ps1` with `pwsh` (dotnet tool) against a mock `LOCALAPPDATA`, and `install.sh` against a mock `HOME`, before shipping.

## Rules

- `src/Model/` has no Unity or YARG references, and every input rule there has a unit test. Behavior changes start with a test.
- The plugin only listens to YARG's menu actions (`MenuAction`), never raw devices, so the player's own bindings work for every instrument.
- Never modify YARG's files or install folder, except BepInEx and the plugin's own folder.
- Every YARG internal used is checked at startup and fails soft: a missing target switches the keyboard off and is logged (the browser's `HookTargets`/`HookChecker` pattern).
- Touch YARG and Unity objects on the main thread only.
- A file that starts from another project's code gets a header comment naming the source, and `THIRD_PARTY_NOTICES.md` is updated in the same commit.
- Crono141 isn't a programmer and this is published as AI-written. Don't present it as a YARG contribution; never open PRs against YARG.
- Commit at the end of each checklist item. Don't start a stage before Crono141 has passed the previous stage's check.
- Crono141 runs Linux (CachyOS, Bazzite): test paths and scripts on Linux first; keep Windows working.
