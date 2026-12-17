# Junie guidelines for Sky Squad

Read `CLAUDE.md` in the repo root first. It is the full project brief and applies to every agent.

Key rules:

- `src/SkySquad.Core` must stay engine-free (no Godot references). The Godot project in `game/` only renders event logs and collects input.
- The match sim must stay deterministic: use `SkySquad.Core.Random.SeededRng`, never `System.Random`; no `Math.Exp`/`Math.Pow` in outcome maths; never let `Dictionary` iteration order affect RNG draws.
- Balancing numbers belong in `data/*.json`, not in code.
- No Riot Games IP: no champion, league or objective names from League of Legends, no real player names. `GameDataTests.NoRiotNames_InData` guards the data folder.
- Run `dotnet test "Sky Squad.slnx"` before finishing; every test must pass.
- Log what you did in `JETBRAINS_USAGE.md` under the current milestone, tagged "Junie".
