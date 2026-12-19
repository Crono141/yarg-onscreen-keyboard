#!/usr/bin/env bash
# Builds dist/YargOnscreenKeyboard-Windows.zip: the Windows installer (double-click the .bat), the plugin DLL from the
# last Release build, the license and notices. Build first: dotnet build src -c Release
set -euo pipefail
cd "$(dirname "$0")/.."

dll="src/bin/Release/netstandard2.1/YargOnscreenKeyboard.dll"
[ -f "$dll" ] || { echo "No Release build at $dll. Run: dotnet build src -c Release" >&2; exit 1; }

stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
cp "installer/install.ps1" "installer/Install YARG On-Screen Keyboard.bat" "$dll" "$stage/"
cp LICENSE "$stage/LICENSE.txt"
cp THIRD_PARTY_NOTICES.md "$stage/THIRD_PARTY_NOTICES.txt"
cat > "$stage/README.txt" <<'TXT'
YARG On-Screen Keyboard, Windows installer

1. Close YARG.
2. Double-click "Install YARG On-Screen Keyboard.bat".
   It finds your YARG installs from the YARC Launcher, asks which one if there are several,
   installs BepInEx 5.4.23.6 there if it's missing, and copies the keyboard plugin.
3. Start YARG from the YARC Launcher as usual.

Use it: click a text field (like the music library's search box), or hold Select, and the keyboard opens.
It needs a recent nightly YARG; on stable it loads but stays off.

After every YARG update from the launcher, run the installer again (the update removes BepInEx and plugins).
Log file: <YARG folder>\BepInEx\LogOutput.log
To remove the keyboard: powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall

Written with Claude (AI) for Crono141's own use; MIT licensed. See LICENSE.txt.
TXT
# Windows line endings for the text files people open in Notepad.
sed -i 's/$/\r/' "$stage/README.txt"

mkdir -p dist
out="dist/YargOnscreenKeyboard-Windows.zip"
rm -f "$out"
python3 - "$stage" "$out" <<'PY'
import os, sys, zipfile
stage, out = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for name in sorted(os.listdir(stage)):
        z.write(os.path.join(stage, name), name)  # flat, forward-slash names: fine for Windows' own unzip
PY
echo "Wrote $out"
