# Sky Squad

A 3-minute roguelite for the Cloud9 booth: scout five rookies, draft heroes, watch your squad play,
make the big calls, and climb from the Open Qualifier to the Global Championship Final.

Built for the Cloud9 x JetBrains "Sky's The Limit" hackathon (Category 3: Event Mini Game) with
JetBrains Rider and its AI agents. See [`JETBRAINS_USAGE.md`](JETBRAINS_USAGE.md) for what each tool did.

> Inspired by pro MOBA play. Heroes, objectives, rival teams and art are original (rivals are parodies); Cloud9 alumni appear by their gamer tags. Not affiliated with Riot Games.

## Status

| Milestone | State |
| --- | --- |
| Phase 1: deterministic match sim, scoring, leaderboard, rosters | done |
| Phase 2: whole runs in Core + balance runner `--runs` | done |
| Phase 3: playable run in Godot | done |
| Phase 4: depth, memes, first balance pass | done |
| Phase 5: pixel-art battle screen | done |
| Phase 6: hook and booth polish (sound, juice, attract mode, Windows build) | done (LLM caster not built) |
| Phase 6b: fan-service and meme pass (legends, memes, crowd, cutscenes, smite duel) | done |
| Phase 7: submission | in progress (`docs/DEVPOST.md`, `docs/VIDEO.md`) |

The build plan is in [`docs/ROADMAP.md`](docs/ROADMAP.md).

## Requirements

- [JetBrains Rider](https://www.jetbrains.com/rider/) 2026.3 or later
- [.NET SDK](https://dotnet.microsoft.com/download) 10.0 or later
- [Godot Engine 4.8, **.NET edition**](https://godotengine.org/download) (only needed to run the game window; the core, tests and balance runner need just .NET)

## Quick start

```bash
git clone https://github.com/changfazhi/sky-squad.git "Sky Squad"
cd "Sky Squad"
dotnet test "Sky Squad.slnx"                                       # tests: determinism, sanity, scoring, leaderboard, rosters, data
dotnet run --project tools/SkySquad.BalanceRunner                  # win rates per stage over 2000 matches
dotnet run --project tools/SkySquad.BalanceRunner -- --log promotion --seed 3   # print one match's event log
dotnet run --project tools/SkySquad.BalanceRunner -- --runs 3000   # whole runs: stage reach %, score, estimated booth seconds
```

In Rider: open `Sky Squad.slnx`, then run tests from the **Unit Tests** tool window, or run the
`SkySquad.BalanceRunner` configuration from the run widget at the top right.

### Running the game window (Godot)

1. Install the Godot 4.8 **.NET** build and a .NET SDK (10.0+) using the official installer.
2. Start Godot, click **Import**, choose `game/project.godot`, then **Import & Edit**.
3. Press **F5** (or the ▶ button at the top right). Godot builds the C# code and opens the title screen.
4. Optional: in Godot, **Editor → Editor Settings → Dotnet → Editor → External Editor → JetBrains Rider**,
   so double-clicking a script opens it in Rider.

A run: **TAP TO PLAY** → type a name on the on-screen keyboard (or your keyboard) → **OK** → tap one player per
role → **LOCK IN** → tap a hero for each role (first match only; later matches offer **KEEP COMP** / **REDRAFT**) →
watch the match and tap one of the two buttons when a **SHOTCALL** appears → tap a training card (and a player or
two roles if it asks) → … → run end. Every screen has a timer, so an idle player still finishes.
The leaderboard and Org profiles are saved in Godot's user folder
(macOS: `~/Library/Application Support/Godot/app_userdata/Sky Squad/`). In debug builds the bottom-right corner
shows the run time (F3 toggles it). Pacing (timers, playback speed) is in `data/pacing.json`.

Keys: **M** mutes, **F11** toggles fullscreen, **F3** the debug overlay, **SPACE** (or a tap) stops the smite needle. Left alone on the title for 30 s, the game
plays demo matches (attract mode); any tap ends the demo and opens name entry.

**Headless check** (no window; bot-plays whole runs through every screen, exit code 0 = OK):

```bash
GODOT=~/Downloads/Godot_mono.app/Contents/MacOS/Godot      # or /Applications/Godot_mono.app/...
dotnet build game/SkySquad.Game.sln
$GODOT --headless --path game --import                    # first time only: builds Godot's .godot cache
$GODOT --headless --path game --fixed-fps 60 -- --autoplay --seed 1 --runs 5
$GODOT --headless --path game --fixed-fps 60 -- --demo-check 3 --speed 8   # attract mode: 3 demo matches
```

**Windows booth build** (from macOS, Linux or Windows; needs Godot's export templates: in Godot,
**Editor → Manage Export Templates → Download and Install**):

```bash
tools/export-windows.sh            # → game/builds/windows/SkySquad.exe and game/builds/SkySquad-windows.zip
```

**Demo footage** (deterministic, 1080p60 with sound, into `game/builds/video/`): `tools/record-demo.sh` (see
`docs/VIDEO.md`).

On the booth PC, unzip and run `SkySquad.exe`; it starts fullscreen. Saves live in
`%APPDATA%\Godot\app_userdata\Sky Squad\` and survive Alt-F4 (a damaged save is set aside, never a crash).

## Layout

```
Sky Squad.slnx                  Rider solution (all projects)
data/                           Balancing JSON: heroes, matchups, stages, cards, traits, sim tuning
src/SkySquad.Core/              Engine-free game logic: models, sim, draft AI, generation, caster text
tests/SkySquad.Core.Tests/      xUnit: determinism, log rules, balance sanity, data checks
tools/SkySquad.BalanceRunner/   Headless console app for tuning difficulty
game/                           Godot 4 .NET project: presentation only (renders logs, collects input)
```

**Design rules**

- The match sim is deterministic: same seed + same shotcall choices = identical event log. The
  renderer and caster only *read* the log; nothing outside the sim decides outcomes.
- Balancing lives in `data/*.json`, embedded in `SkySquad.Core.dll`. To tune without rebuilding,
  point `SKYSQUAD_DATA_DIR` at a folder of edited JSON files:
  `SKYSQUAD_DATA_DIR=$PWD/data dotnet run --project tools/SkySquad.BalanceRunner`

## Licence

[MIT](LICENSE). Cloud9 branding belongs to Cloud9. Third-party assets (the OFL pixel font) are listed in [`CREDITS.md`](CREDITS.md); all sprites are original and drawn in code.
