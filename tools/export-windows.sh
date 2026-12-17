#!/usr/bin/env bash
# Builds the Windows booth build (fullscreen, x86_64) into game/builds/windows/ and zips it for a GitHub release.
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

rm -rf game/builds/windows && mkdir -p game/builds/windows
"$GODOT" --headless --path game --export-release "Windows Desktop" builds/windows/SkySquad.exe
(cd game/builds && rm -f SkySquad-windows.zip && zip -qr SkySquad-windows.zip windows)
echo "Done: game/builds/windows/SkySquad.exe and game/builds/SkySquad-windows.zip"
