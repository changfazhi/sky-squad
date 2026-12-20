# How Sky Squad uses JetBrains tools

The hackathon scores how thoroughly the project uses JetBrains tools. This log records which tool did
what, milestone by milestone. The Devpost write-up is drawn from it, and [`AI_SHOWCASE.md`](AI_SHOWCASE.md) tells the
story behind it for the Best AI-Powered Workflow Story bonus prize.

Tools in use:

- **Rider**: IDE for the whole solution (C# core library, xUnit tests, console tool, Godot project).
- **JetBrains Air**: every agent session ran in Air, with the Claude agent working on the Rider solution: architecture, core sim, tests, balance runner, the Godot game, verification, the demo video and the docs. Larger features went to sub-agents started from the Air session.
- **Junie** (JetBrains' coding agent): self-contained tasks handed off per milestone (see below).

---

## M0: repo and solution structure (17 Dec 2026)

| Tool | What it did |
| --- | --- |
| Rider | Created the solution and repo (New Solution wizard); the `.idea` folder is committed as evidence (per-user files like `workspace.xml` excluded). |
| Claude agent (JetBrains Air) | Proposed the layout (engine-free `SkySquad.Core` + tests + balance runner + Godot presentation project). Wrote the `.slnx` solution, the Godot 4.8 .NET project (`game/`), README, MIT licence, and `CLAUDE.md` (the project brief, so every agent session starts with the same decisions). Added `.junie/guidelines.md` so Junie follows the same rules. |

## M1 (started 17 Dec 2026): deterministic match sim

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air) | Data models (Player, Hero, Team, Stage, Card, RunState) and JSON balancing data with an original hero roster and objective names. A cross-platform deterministic RNG (SplitMix64) and a win-chance curve that avoids `Math.Exp`, so replays match on every CPU. The event-log match sim with pausable shotcalls, a simple draft AI, player generation, and plain-text event descriptions (seed of the offline caster). 67 xUnit tests (same seed gives the same log, stepping vs one-shot gives the same result, JSON round-trip, log well-formedness, balance sanity, data checks, a guard for Riot names in data). A headless balance runner (about 42,000 matches in about 3 s). Used the runner to find and fix two sim problems: games ending on a single fight, and too many kills to follow on screen. |
| Claude agent (JetBrains Air) | Design research with parallel sub-agents (Brave Frontier's visual style and the Godot pixel-art setup; the psychology of roguelites and booth games; Cloud9 memes and the hackathon's IP rules), written up in `docs/DESIGN.md`. Built the score system (series-margin multipliers), the booth leaderboard (rank, "you beat X%", points to the next player, Today's best), per-username Org XP with a welcome head start, and username validation for a public screen. Reworked the stage path to end in Qualifiers → Semifinal → Grand Final. 91 tests. |
| Claude agent (JetBrains Air) | Added rosters: real Cloud9 alumni (gamer tags only) as rare legend scouting picks, plus parody rival teams for the late stages. Tests check that legends appear at the right rate and that rival data contains no real org or player names. 96 tests. |
| Rider | *(Fa Zhi: fill in as you use it, e.g. ran or debugged the suite in the Unit Tests window, ran the balance runner from the run widget, edited data with JSON highlighting.)* |

**Suggested Junie task (M1):** *"In `tests/SkySquad.Core.Tests`, add `PlayerFactoryTests` and
`DraftAiTests`. Cover: the scouting pool has exactly 3 players per role; over 10,000 draws the rank-tier
frequencies are within ±2 percentage points of the weights in `data/scouting.json`; handles in a pool
are unique; every generated stat is within the tier's `statMin`/`statMax`; `Opponent(rating)` players
average within ±3 of the rating; `DraftAi.Legal` never returns a taken hero, and a draft with 6 heroes
locked still completes. Don't change anything under `src/`. All tests must pass with
`dotnet test "Sky Squad.slnx"`."*

## Phase 2 (17 Dec 2026): run rules in Core

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), via a sub-agent | Built the run engine (`src/SkySquad.Core/Run/`): pure, seeded state transitions for a whole run (scouting, per-stage opponent, snake draft with AI picks, match hand-off for the UI, Bo1/Bo3/Bo5 series, lives and knockout rules, tilt carry-over, card offers by rarity and tier, all five card effects, the Grand Final fearless MVP lock, score and leaderboard entry). Sub-seeds are hashed per stage, attempt, game and pick, so one choice doesn't reshuffle unrelated randomness. Added `--runs N` to the balance runner (bot policies, stage-reach table, score, estimated booth time; 15,000 runs in about 8 s). 127 tests (31 new). |

**Suggested Junie task (Phase 2):** *"Add `CardEffectTests` covering every card in `data/cards.json`: apply it with
`RunEngine.ApplyCard` to a fixed `RunState` and assert the exact stat or flag change. Don't modify `src/`."*

## Phase 3 (17 Dec 2026): playable run in Godot

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), via a sub-agent | Built the whole booth flow in Godot 4.8 .NET: title with top 5, username entry with an on-screen keyboard, scouting (legend gold frames and quips), draft with a "Keep comp" prompt, event-log playback with live kills, gold and a ticker, the 5-second shotcall prompt, a combined result + card screen (score chips, "you beat X%", "N pts to pass NAME", rarity-coloured cards with target picking), and the run-end screen (Org XP bar, leaderboard neighbourhood, 8-second lock). One `GameFlow` node owns the run; every rule stays in `SkySquad.Core`. Cut the estimated run time from ~520 s to ~213 s for a champion run by applying the roadmap's time levers, with the UI's timings moved into `data/pacing.json` so the balance runner's estimate and the game share one source. Added a headless `--autoplay` mode that bot-plays full runs through every screen and fails with exit code 1 on any exception; its measured run times match the model within a few seconds. Checked the layout by recording frames with Godot's `--write-movie`. 136 tests. |

**Suggested Junie task (Phase 3):** *"In `game/scripts/UsernameScreen.cs`, add a gamepad/arrow-key cursor to the
on-screen keyboard (D-pad moves a highlighted key, A/Enter presses it, B deletes), without changing how touch and mouse
work. Run `Godot --headless --path game --fixed-fps 60 -- --autoplay --seed 1` afterwards; it must exit with code 0."*

## Phase 4 (17 Dec 2026): depth, memes, first balance pass

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), via a sub-agent | Gave shotcalls a readable "read" (gold lead, objective, each comp's power curve, a rule of thumb) and made calls matter with rest-of-match momentum; added an in-run measurement to the balance runner that replays the matches bot runs really reached (good vs bad calls: 18 to 37 points apart from the Promotion Match on). Built the meme layer: the "can't wait to clap them :D" tweet before boss matches (×1.25 score, or a tilted Mid and a meme panel in the recap; Tea One's DemonKing replies), three Legendary cards (Cosplay Stream with a persistent Pizza Delivery unlock per username, The Shotcaller Called It, Last Seed Miracle at 1 life), card tags with named synergies and a flash. Moved caster text to `data/caster.json` templates with deterministic variants. First balance pass in data only: 87% first-match wins, 51% reach National Finals, 6.6% reach the Grand Final, 2.9% champions, booth time still within budget. 161 tests. |

**Suggested Junie task (Phase 4):** *"Expand `data/caster.json` to at least 5 lines for each of its 22 event keys
(about 110 lines), light-hearted, Cloud9 culture welcome, no real non-Cloud9 player or org names, no Riot names.
Use only each key's placeholders from `CasterLines.Placeholders`; `CasterTests` must pass. Don't change `src/`."*

## Phase 5 (17 Dec 2026): pixel-art battle screen

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), via a sub-agent | Turned the match screen into a Brave Frontier-style pixel battle without touching the game rules: a 640×240 pixel `SubViewport` shown ×3 above crisp 1080p UI, original chibi sprites drawn in code (six class silhouettes, 14 hero colourways, parody rival palettes, the Pizza Delivery skin), per-stage parallax venues (garage, LAN hall, arena, world stage), event animations replayed from the sim's log (lane kills with hit-flash shader and knockback, team fights with hit counter, SYNC! and ACE!, objectives, towers, cores), the SKY BURST cut-in on good calls, player panels with tilt and burst gauges, and a summon-gate card reveal. Switched the UI to an OFL pixel font with square pixel frames, recorded assets in `CREDITS.md`, and kept booth timing unchanged (autoplay times match the model). Found and fixed a playback bug that hid shotcall results. Checked the art with a headless sprite-sheet export and screenshots captured from autoplay runs. 162 tests. |

**Suggested Junie task (Phase 5):** *"Add `AssetLicenceTests` to `tests/SkySquad.Core.Tests`: it fails if any file
under `game/assets/` (ignoring Godot's `*.import` files) isn't named in `CREDITS.md`. Find the repo root by walking up
from the test's base directory to `Sky Squad.slnx`. Don't change `src/` or `game/`."*

## Phase 6 (17 Dec 2026): hook and booth polish

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air) | Made the game feel good and survive a booth day. **Juice:** a visual-only hit-stop (it freezes the battle stage's sprites, not the match clock, so booth timing didn't move), screen shake, punching kill counters, count-ups with coin ticks. **Sound:** wrote a small chiptune synthesiser so all 23 effects and an original music loop are made in code, with nothing to license. **Hook:** a near-miss line that is only shown when it's true (the losing match is replayed deterministically with the bad calls flipped; "ONE good call from the Grand Final!" in about 13% of runs), a level-up burst, a next-unlock teaser, and a Today's best leaderboard. **Attract mode:** idle demos of bot runs at random stages, tap to play. **Hardening:** crash-safe saves with recovery and quarantine of damaged files, a 50-run soak test in Core and in Godot, a Windows export preset and script (exported from macOS), fullscreen. Checked with headless autoplay and attract-mode runs, and with screenshots captured from windowed runs (found and fixed a level-up banner that showed the wrong title, and a run-end layout that pushed CONTINUE off-screen). 174 tests. |

**Suggested Junie task (Phase 6):** *"Add a volume setting: on the title screen, a small speaker button cycles Sound
ON / MUSIC OFF / ALL OFF and remembers the choice in `user://settings.json`. Use `GameFlow.Instance.Sound` (`SetMuted`,
and add a `SetMusic(bool)`); don't touch `SkySquad.Core`. Run the headless autoplay check afterwards; it must exit with code 0."*

## Phase 7 (17 Dec 2026): submission prep

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air) | Scanned 600 headless autoplay runs to find seeds that show every feature, then built `tools/record-demo.sh`, which records deterministic 1080p60 footage with sound through Godot's Movie Maker (champion run, heartbreak run, attract mode). Checked the recordings by pulling frames out of the AVI, and fixed two problems that showed up: a 720p window override and the debug overlay in shot. Checked the README quick start on a fresh clone, and drafted the Devpost text (`docs/DEVPOST.md`) and the video shot list (`docs/VIDEO.md`), marking what only Fa Zhi can fill in. |
| Rider | *(Fa Zhi: e.g. recorded the Rider footage for the video, reviewed the Phase 6 diff in the Commit tool window.)* |

## Phase 6b (17 Dec 2026): fan-service and meme pass (from Fa Zhi's first playtest)

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air) | Turned a playtest wish list into a plan (`docs/ROADMAP.md` Phase 6b), checked it against the hackathon's IP rules first, and asked Fa Zhi to decide the risky parts (champion references, real players' faces, the Faker reference, the Cloud9 logo). Then built all of it: a coach name prompt, a 20 s draft with counter hints computed from the sim's own numbers, game numbers and an explained keep-comp prompt, hero meme personalities and League-community caster lines (with a test that blocks every champion name), a pixel CLOUD9 wordmark and legend chibi tributes on the title, LEGEND BURST cut-ins, a synthesised crowd, nine card cutscenes, the Grand Final DemonKing entrance, and a deterministic SMITE DUEL mini-game in the core sim with bots, booth-time model, near-miss replay and tests. Checked every screen with captured screenshots and a scene sheet, fixed what they showed (monitors covering faces, an overflowing chip row, a title that ran off-screen), and spotted a rude name on the booth leaderboard, which led to a stricter name filter. 194 tests; balance targets unchanged. |

## Phase 6b follow-up (17 Dec 2026): do the choices matter?

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air) | Answered Fa Zhi's question with measurements instead of opinions: the balance runner's in-run call table, plus a throwaway experiment that gave every card to the same 3,824 real card-pick moments and replayed the same next match. Found that timing out was nearly as good as calling right and that four cards barely mattered (VOD Review least of all), proposed three fixes, implemented them in Core and data with tests, then re-measured until each card had a clear effect and the balance targets still held. |

## Phase 6b mini-games (17 Dec 2026): OUTPLAY and SKILLSHOT

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), sub-agent | The main agent handed the mini-games to a sub-agent with the half-finished Core work. The sub-agent found why the test run hung (hand-written loops that stepped a match never answered the new mini-game pause), fixed them, wrote `MinigameTests` (the every-two-matches guarantee, determinism, who gets the kill, difficulty, and "winning every mini-game adds at least 20 points of win rate"), measured match lengths to move the mini-games before any match can end, tuned momentum and opponent ratings back to the balance targets, built both overlays in Godot (keycaps and touch buttons for OUTPLAY, a drawn play area for SKILLSHOT), made the smite duel scale with opponent strength, and checked the layout from windowed screenshots. |

## Phase 6b progression curve and music (17 Dec 2026)

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), sub-agent | Turned Fa Zhi's playtest notes ("stuck at National Finals", "first games should be short", "music too chill late on") into per-stage data in `stages.json` (calls, mini-game chances, playback speed, music), tuned opponent ratings with the balance runner until the new targets held for decent, idle and good bots, extended the booth-time model with per-stage playback and checked it against measured autoplay times, wrote tests for the curve and for "playback speed never changes outcomes", composed two new procedural chiptune loops (tense, final) with a crossfade, and found new demo-video seeds by scanning thousands of headless autoplay runs. |

## Video clips (20 Dec 2026)

| Tool | What it did |
| --- | --- |
| Claude agent (JetBrains Air), sub-agent | Added presentation-only autoplay flags (`--clip-log` frame-exact moment markers, `--showcase` title pokes), searched seeds headlessly for one run that shows every mini-game win and a Team Dinner card (1507) and a Grand Final tweet backfire (46), and wrote `tools/record-clips.sh`, which records three runs with Movie Maker and cuts ten per-feature 1080p60 clips with ffmpeg. Checked every clip from contact sheets of its frames and rewrote `docs/VIDEO.md` as a clip table plus a 3:00 shot list. |
