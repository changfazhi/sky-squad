#!/usr/bin/env bash
# Records demo-video footage with Godot's Movie Maker: a bot-played run at real speed, 1920x1080, 60 fps, with the
# game's sound, into game/builds/video/<name>.avi (MJPEG + PCM; any editor or ffmpeg reads it).
# The run is deterministic (seed + bot), so the same footage comes out every time.
#
#   tools/record-demo.sh                 # champion run: 3 tweets, synergies, Cosplay Stream -> Pizza Delivery (seed 1492)
#   tools/record-demo.sh heartbreak 46   # Grand Final loss to Tea One after the tweet: the meme recap (seed 46)
#   tools/record-demo.sh attract         # attract mode: idle title, then two demo matches
#
# For the short per-feature clips used in the video, see tools/record-clips.sh and docs/VIDEO.md.
# Optional 3rd argument: path to the Godot binary. ffmpeg (if installed) also writes a smaller .mp4 next to the .avi.
set -euo pipefail
cd "$(dirname "$0")/.."
NAME="${1:-champion}"
SEED="${2:-1492}"
GODOT="${3:-${GODOT:-}}"
if [[ -z "$GODOT" ]]; then
  for app in /Applications/Godot_mono.app ~/Downloads/Godot_mono.app; do
    [[ -x "$app/Contents/MacOS/Godot" ]] && GODOT="$app/Contents/MacOS/Godot" && break
  done
fi
[[ -n "$GODOT" ]] || { echo "Godot not found: pass its path as the third argument." >&2; exit 1; }

OUT="game/builds/video"
mkdir -p "$OUT"
AVI="$(pwd)/$OUT/$NAME.avi"
dotnet build game/SkySquad.Game.sln -v q
# project.godot opens a 1280x720 window for desktop dev; record at the booth's 1920x1080 via a temporary override.
cat > game/override.cfg <<'CFG'
[display]
window/size/window_width_override=1920
window/size/window_height_override=1080
CFG
trap 'rm -f game/override.cfg' EXIT
# Fill the autoplay leaderboard first (30 quick headless bot runs, fictional booth names), so the footage shows a
# real-looking board and leaderboard neighbourhood. Same seeds every time.
"$GODOT" --headless --path game --fixed-fps 60 -- --autoplay --seed 7000 --runs 30 \
  --user ORBIT,MOCHI,NOVA,PIXELPANDA,TACOTUESDAY,BLUEWAVE,KIWI,SKYHIGH,ZEDZ,LUNA > /dev/null
if [[ "$NAME" == "attract" ]]; then
  ARGS=(--demo-check 2 --speed 1 --sound --clean)  # demos read the booth board, not the autoplay one
else
  ARGS=(--autoplay --seed "$SEED" --runs 1 --speed 1 --sound --clean --keep-saves --user C9FAN)
fi
"$GODOT" --path game --fixed-fps 60 --write-movie "$AVI" -- "${ARGS[@]}"
echo "Recorded $AVI"
if command -v ffmpeg >/dev/null; then
  ffmpeg -loglevel error -y -i "$AVI" -c:v libx264 -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k "${AVI%.avi}.mp4"
  echo "Converted ${AVI%.avi}.mp4"
fi
