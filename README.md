# Sky Squad

A 3-minute roguelite for the Cloud9 booth: scout five rookies, draft heroes, watch your squad play,
make the big calls, and climb from the Open Qualifier to the Global Championship Final.

Built for the Cloud9 x JetBrains "Sky's The Limit" hackathon (Category 3: Event Mini Game) with
JetBrains Rider and its AI agents. See [`JETBRAINS_USAGE.md`](JETBRAINS_USAGE.md) for what each tool did.

> Inspired by pro MOBA play. Heroes, objectives, rival teams and art are original (rivals are parodies); Cloud9 alumni appear by their gamer tags. Not affiliated with Riot Games.

## Status

| Milestone | State |
| --- | --- |
| M0: repo, solution, Godot project, licence, docs | done |
| M1: deterministic match sim + event log + tests + balance runner | in progress (sim, tests, match-level runner, scoring, leaderboard done) |
| M2–M4 | not started |

## Requirements

- [JetBrains Rider](https://www.jetbrains.com/rider/) 2026.3 or later
- [.NET SDK](https://dotnet.microsoft.com/download) 10.0 or later
- [Godot Engine 4.8, **.NET edition**](https://godotengine.org/download) (only needed to run the game window; the core, tests and balance runner need just .NET)

## Quick start

```bash
git clone <this repo>
cd "Sky Squad"
dotnet test "Sky Squad.slnx"                                       # tests: determinism, sanity, scoring, leaderboard, rosters, data
dotnet run --project tools/SkySquad.BalanceRunner                  # win rates per stage over 2000 matches
dotnet run --project tools/SkySquad.BalanceRunner -- --log promotion --seed 3   # print one match's event log
```

In Rider: open `Sky Squad.slnx`, then run tests from the **Unit Tests** tool window, or run the
`SkySquad.BalanceRunner` configuration from the run widget at the top right.

### Running the game window (Godot)

1. Install the Godot 4.8 **.NET** build and a .NET SDK (10.0+) using the official installer.
2. Start Godot, click **Import**, choose `game/project.godot`, then **Import & Edit**.
3. Press **F5** (or the ▶ button at the top right). Godot builds the C# code and opens the match screen.
4. Optional: in Godot, **Editor → Editor Settings → Dotnet → Editor → External Editor → JetBrains Rider**,
   so double-clicking a script opens it in Rider.

The current screen is a test slice: it simulates a Promotion Match, plays the log back over ~20 seconds,
and pauses with a 5-second timer for each shotcall.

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

[MIT](LICENSE). Cloud9 branding belongs to Cloud9.
