#!/usr/bin/env bash
# Builds the Windows booth build (fullscreen, x86_64) twice for a GitHub release: a zipped folder build and a
# single self-contained SkySquad.exe.
# Needs Godot 4.8 .NET and its export templates (Godot: Editor > Manage Export Templates > Download and Install).
# Usage: tools/export-windows.sh [path-to-Godot-binary]
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT="${1:-${GODOT:-}}"
if [[ -z "$GODOT" ]]; then
  for app in /Applications/Godot_mono.app ~/Downloads/Godot_mono.app; do
    [[ -x "$app/Contents/MacOS/Godot" ]] && GODOT="$app/Contents/MacOS/Godot" && break
  done
fi
[[ -n "$GODOT" ]] || { echo "Godot not found: pass its path as the first argument." >&2; exit 1; }

rm -rf game/builds/windows game/builds/windows-single && mkdir -p game/builds/windows game/builds/windows-single
# 1. The usual folder build (exe + SkySquad.pck + .NET data folder), zipped.
"$GODOT" --headless --path game --export-release "Windows Desktop" builds/windows/SkySquad.exe
(cd game/builds && rm -f SkySquad-windows.zip && zip -qr SkySquad-windows.zip windows)
# 2. One self-contained SkySquad.exe (pack and C# assemblies embedded): nothing to keep next to it, so it also
#    survives being run straight from a zip or a download folder.
"$GODOT" --headless --path game --export-release "Windows Single File" builds/windows-single/SkySquad.exe
echo "Done: game/builds/SkySquad-windows.zip and game/builds/windows-single/SkySquad.exe"
