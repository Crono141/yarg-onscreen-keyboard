#!/usr/bin/env bash
# Builds dist/YargOnscreenKeyboard-<version>.zip: the Windows installer (double-click the .bat), the Linux installer
# (install.sh), the plugin in plugins/YargOnscreenKeyboard/ (its DLL, name.txt and usage.txt, read by the installers),
# the license and notices, all in one YargOnscreenKeyboard-<version> folder. The installers are the same as YARG Song
# Browser's (Crono141/yarg-rhythmverse-browser, installer/). Build first: dotnet build src -c Release
set -euo pipefail
cd "$(dirname "$0")/.."

dll="${1:-src/bin/Release/netstandard2.1}/YargOnscreenKeyboard.dll"
[ -f "$dll" ] || { echo "No Release build at $dll. Run: dotnet build src -c Release" >&2; exit 1; }
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/YargOnscreenKeyboard.csproj | head -n 1)"

name="YargOnscreenKeyboard-$version"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
dir="$stage/$name"
plugin="$dir/plugins/YargOnscreenKeyboard"
mkdir -p "$plugin"
cp "$dll" "$plugin/"
echo "YARG On-Screen Keyboard" > "$plugin/name.txt"
echo "click a text field, or hold Select on a screen with one, and the keyboard opens." > "$plugin/usage.txt"
cp installer/install.sh installer/install.ps1 "installer/Install YARG On-Screen Keyboard.bat" "$dir/"
cp LICENSE "$dir/LICENSE.txt"
cp THIRD_PARTY_NOTICES.md "$dir/THIRD_PARTY_NOTICES.txt"
cat > "$dir/README.txt" <<TXT
YARG On-Screen Keyboard $version

Type in YARG with a guitar, drums or a gamepad: click a text field (like the music library's search
box), or hold Select on a screen with one, and the keyboard opens.
It needs a recent nightly YARG; on stable it loads but stays off.

WINDOWS
  1. Close YARG.
  2. Double-click "Install YARG On-Screen Keyboard.bat".
     It finds your YARG installs from the YARC Launcher, asks which one if there are several,
     installs BepInEx 5.4.23.6 there if it's missing, and copies the plugin. It offers an
     auto-reinstall (say yes, see below).
  3. Start YARG from the YARC Launcher as usual.

LINUX (native YARG; also YARG.exe under Wine/Proton)
  1. Close YARG.
  2. Open a terminal in this folder and run:   bash install.sh
     It needs unzip, and curl or wget.
  3. Start YARG from the new "YARG (with plugins) Nightly b####" app shortcut, not the launcher's
     Play button: on Linux BepInEx only loads when YARG starts through run_bepinex.sh, and the
     launcher doesn't do that. The shortcut also puts everything back if a YARG update removed it.
     Bazzite / SteamOS Game Mode: add that shortcut to Steam as a non-Steam game.

AFTER A YARG UPDATE
  A launcher update replaces the YARG folder, which removes BepInEx and every plugin (and their
  settings). The installer keeps a copy of each install's BepInEx\plugins and BepInEx\config.
  With the auto-reinstall on, it puts BepInEx, the keyboard and that copy back by itself
  (Windows: a hidden watcher started at logon; Linux: a systemd user service). Otherwise, run the
  installer again. YARG Song Browser comes with the same installer; installing both shares one
  auto-reinstall and one app shortcut.

REMOVE
  Windows: powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall
  Linux:   bash install.sh --uninstall
  (Removes the keyboard only: BepInEx and other plugins stay.)
  Just the auto-reinstall: -RemoveAutoReinstall (Windows) or --remove-auto-reinstall (Linux).

Log file: <YARG folder>/BepInEx/LogOutput.log
Settings: <YARG folder>/BepInEx/config/dev.yargonscreenkeyboard.cfg

Written with Claude (AI) for Crono141's own use; MIT licensed. See LICENSE.txt and THIRD_PARTY_NOTICES.txt.
TXT
# Windows line endings for the files people open in Notepad or that cmd.exe runs.
sed -i 's/$/\r/' "$dir/README.txt" "$dir/Install YARG On-Screen Keyboard.bat"

mkdir -p dist
out="dist/$name.zip"
rm -f "$out"
python3 - "$stage" "$name" "$out" <<'PY'
import os, sys, zipfile
stage, name, out = sys.argv[1], sys.argv[2], sys.argv[3]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for root, dirs, files in os.walk(os.path.join(stage, name)):
        dirs.sort()
        for f in sorted(files):
            path = os.path.join(root, f)
            info = zipfile.ZipInfo.from_file(path, os.path.relpath(path, stage))
            # Unix permissions, so install.sh is executable after unzip on Linux.
            info.external_attr = (0o755 if f.endswith(".sh") else 0o644) << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            with open(path, "rb") as src:
                z.writestr(info, src.read())
PY
echo "Wrote $out"
