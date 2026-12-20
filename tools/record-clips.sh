#!/usr/bin/env bash
# Records the demo-video clips: short, per-feature gameplay clips at real speed (1920x1080, 60 fps, game sound) for
# an editor to cut to the voice-over. See docs/VIDEO.md for the clip list and the shot list.
#
#   tools/record-clips.sh              # record the four source runs, then cut the clips (about 20 minutes)
#   tools/record-clips.sh --cut-only   # re-cut the clips from the recordings already in game/builds/video/raw/
#   tools/record-clips.sh heartbreak   # re-record only some runs (showcase, heartbreak, comeback, attract), then re-cut
#
# How it works: four deterministic recordings with Godot's Movie Maker (raw/showcase.avi = seed 1507, a champion run
# with every mini-game and a posted tweet; raw/heartbreak.avi = seed 46, the Grand Final loss after a tweet;
# raw/comeback.avi = seed 92, a 36-s title, a lost life at National Finals and then a title run;
# raw/attract.avi = the idle title and a demo match). The game runs with --clip-log, which prints "[clip] <moment> f=<frame> t=<seconds>" at key
# moments; Movie Maker writes one frame per game frame at a fixed 60 fps, so t is the exact time in the recording.
# The clips are cut at those times: <name>.avi (lossless stream copy) and <name>.mp4 (H.264 + AAC) in
# game/builds/video/clips/.
#
# Godot runs with HOME set to game/builds/video/home, so the booth leaderboard and profiles on this machine are never
# touched. The leaderboard in the footage is filled with fictional names first (same seeds every time).
# Needs ffmpeg (brew install ffmpeg). Optional: GODOT=/path/to/Godot, SHOWCASE_SEED, HEARTBREAK_SEED,
# COMEBACK_SEED.
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$(pwd)"
CUT_ONLY=0
RUNS=(showcase heartbreak comeback attract)
if [[ "${1:-}" == "--cut-only" ]]; then CUT_ONLY=1; elif [[ $# -gt 0 ]]; then RUNS=("$@"); fi
GODOT="${GODOT:-}"
if [[ -z "$GODOT" ]]; then
  for app in /Applications/Godot_mono.app ~/Downloads/Godot_mono.app; do
    [[ -x "$app/Contents/MacOS/Godot" ]] && GODOT="$app/Contents/MacOS/Godot" && break
  done
fi
[[ -n "$GODOT" ]] || { echo "Godot not found: set GODOT=/path/to/Godot." >&2; exit 1; }
command -v ffmpeg >/dev/null || { echo "ffmpeg not found: brew install ffmpeg" >&2; exit 1; }

SHOWCASE_SEED="${SHOWCASE_SEED:-1507}"
HEARTBREAK_SEED="${HEARTBREAK_SEED:-46}"
COMEBACK_SEED="${COMEBACK_SEED:-92}"
OUT="$ROOT/game/builds/video"
RAW="$OUT/raw"
CLIPS="$OUT/clips"
SANDBOX="$OUT/home"
USERDATA="$SANDBOX/Library/Application Support/Godot/app_userdata/Sky Squad"
mkdir -p "$RAW" "$CLIPS"

godot() { HOME="$SANDBOX" "$GODOT" "$@"; }

# Fresh profiles and a leaderboard of 30 fictional bot runs (the autoplay board; attract mode reads the booth board,
# so it gets a copy).
prefill() {
  rm -rf "$SANDBOX"
  mkdir -p "$SANDBOX"
  godot --headless --path game --fixed-fps 60 -- --autoplay --seed 7000 --runs 30 \
    --user ORBIT,MOCHI,NOVA,PIXELPANDA,TACOTUESDAY,BLUEWAVE,KIWI,SKYHIGH,ZEDZ,LUNA > /dev/null
  cp "$USERDATA/autoplay/leaderboard.json" "$USERDATA/leaderboard.json"
}

# record NAME ARGS...: one Movie Maker recording plus its clip log.
record() {
  local name="$1"; shift
  echo "Recording $name..."
  godot --path game --fixed-fps 60 --write-movie "$RAW/$name.avi" -- "$@" --sound --clean --clip-log \
    | grep '^\[' | tee "$RAW/$name.log"
}

if [[ $CUT_ONLY == 0 ]]; then
  dotnet build game/SkySquad.Game.sln -v q
  # project.godot opens a 1280x720 window for desktop dev; record at the booth's 1920x1080 via a temporary override.
  printf '[display]\nwindow/size/window_width_override=1920\nwindow/size/window_height_override=1080\n' > game/override.cfg
  trap 'rm -f game/override.cfg' EXIT
  for run in "${RUNS[@]}"; do
    prefill
    case "$run" in
      showcase) record showcase --autoplay --seed "$SHOWCASE_SEED" --runs 1 --speed 1 --keep-saves --user C9FAN --showcase ;;
      heartbreak) record heartbreak --autoplay --seed "$HEARTBREAK_SEED" --runs 1 --speed 1 --keep-saves --user C9FAN ;;
      comeback) record comeback --autoplay --seed "$COMEBACK_SEED" --runs 1 --speed 1 --keep-saves --user C9FAN --showcase --title-seconds 36 ;;
      attract) record attract --demo-check 1 --speed 1 --showcase ;;
      *) echo "Unknown run: $run (showcase, heartbreak, comeback, attract)" >&2; exit 1 ;;
    esac
  done
fi

# ---- marker lookups in a clip log: times in seconds
# nth LOG NAME [N]: time of the Nth "[clip] NAME" line (default the first)
nth() { awk -v n="$2" -v k="${3:-1}" '$1=="[clip]" && $2==n { if (++c==k) { sub("t=","",$4); print $4; exit } }' "$RAW/$1.log"; }
# last LOG NAME: time of the last NAME line
last() { awk -v n="$2" '$1=="[clip]" && $2==n { sub("t=","",$4); t=$4 } END { print t }' "$RAW/$1.log"; }
# before LOG T PREFIX: the last line starting with PREFIX at or before time T
before() { awk -v t="$2" -v p="$3" '$1=="[clip]" && index($2,p)==1 { s=$4; sub("t=","",s); if (s+0 <= t+0) r=s } END { print r }' "$RAW/$1.log"; }
# after LOG T PREFIX: the first line starting with PREFIX after time T
after() { awk -v t="$2" -v p="$3" '$1=="[clip]" && index($2,p)==1 { s=$4; sub("t=","",s); if (s+0 > t+0) { print s; exit } }' "$RAW/$1.log"; }
calc() { awk "BEGIN { v = $1; if (v < 0) v = 0; printf \"%.3f\", v }"; }
length_of() { ffprobe -v error -show_entries format=duration -of csv=p=0 "$RAW/$1.avi"; }

# cut SOURCE CLIP START END: frame-accurate clip (MJPEG is all keyframes, so the .avi is a lossless stream copy).
cut() {
  local src="$RAW/$1.avi" clip="$CLIPS/$2" start dur
  start=$(calc "$3")
  dur=$(calc "$4 - $start")
  ffmpeg -loglevel error -y -ss "$start" -i "$src" -t "$dur" -c copy "$clip.avi"
  ffmpeg -loglevel error -y -ss "$start" -i "$src" -t "$dur" -c:v libx264 -crf 18 -preset medium -pix_fmt yuv420p \
    -c:a aac -b:a 192k -movflags +faststart "$clip.mp4"
  printf '%-16s %6.1f s  (%s.avi %s-%s s)\n' "$2" "$dur" "$1" "$start" "$(calc "$4")"
}

S=showcase H=heartbreak C=comeback A=attract
echo "Cutting clips into $CLIPS"
# 01-title-long: 36 s of the idle title, a legend tapped every few seconds (for a longer opening voice-over)
cut $C 01-title-long 0 "$(nth $C username)"
# 01 idle title, chibis chatting, three pokes; ends as name entry opens
cut $S 01-title 0 "$(nth $S username)"
# 02 name entry, scouting, draft; ends a moment into the first match
cut $S 02-setup "$(calc "$(nth $S username) - 0.3")" "$(calc "$(nth $S match) + 1.5")"
# 03 the first match: legend burst, SHOTCALL, the call, SKY BURST, the win
cut $S 03-shotcall "$(calc "$(nth $S match) - 0.3")" "$(calc "$(nth $S result) + 0.5")"
# 04 the win, result screen with meme chips, card gate, Team Dinner picked, CHEERS! cutscene
DINNER=$(nth $S cardscene-dinner)
cut $S 04-cards "$(calc "$(before $S "$DINNER" matchend) - 1")" "$(calc "$(after $S "$DINNER" match) + 0.2")"
# 05 CHANCE TO SMITE STEAL!, the needle ring, SMITE STEAL!, the follow-up SKY BURST
STEAL=$(nth $S smite-steal)
cut $S 05-smite "$(calc "$(before $S "$STEAL" chance) - 2")" "$(calc "$STEAL + 3.5")"
# 06 CHANCE TO OUTPLAY!, the combo typed, OUTPLAYED!
OUTPLAY=$(nth $S outplay-won)
cut $S 06-outplay "$(calc "$(before $S "$OUTPLAY" chance) - 2")" "$(calc "$OUTPLAY + 2.5")"
# 07 SKILLSHOT CHANCE!, the cast at the dodging target, PICKED OFF! (the 2nd hit in seed 1507 has a clean lead-in)
SHOT=$(nth $S skillshot-won "${SKILLSHOT_N:-2}")
cut $S 07-skillshot "$(calc "$(before $S "$SHOT" chance) - 2")" "$(calc "$SHOT + 2.5")"
# 08 the Grand Final: DemonKing roll-in, the final, CHAMPIONS!, level-up, leaderboard
cut $S 08-final "$(calc "$(nth $S bossintro) - 0.5")" "$(length_of $S)"
# 09 the Grand Final lost after the tweet, then the run end and REMEMBER THIS TWEET?
cut $H 09-heartbreak "$(calc "$(last $H matchend-WorldStage) - 4")" "$(length_of $H)"
# 10 the idle title, then a demo match with the DEMO badge
cut $A 10-attract 0 "$(calc "$(nth $A demo) + 14")"
# 11 a mid-run loss: the last seconds of the lost match, DEFEAT, the result with one life left, the replay starting
LOST=$(after $C 0 life-lost)
cut $C 11-loss "$(calc "$(before $C "$LOST" matchend) - 6")" "$(calc "$(after $C "$LOST" match) + 2.5")"
# 13 the trash-talk tweet prompt before a boss match, posted by the bot (the Promotion Match in seed 1507)
POSTED=$(nth $S tweet-posted)
cut $S 13-trashtalk "$(calc "$(before $S "$POSTED" tweet-prompt) - 0.3")" "$(calc "$POSTED + 5")"
echo "Done."
