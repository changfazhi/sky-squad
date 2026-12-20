# Project brief: Cloud9 booth roguelite (working title: Sky Squad)

You are the coding agent for this project, running in JetBrains Air sessions on the Rider solution. Read this whole file before doing anything. It holds every decision made so far. When something here is unclear or seems wrong, ask me (Fa Zhi) before building on a guess.

## 0. Working notes for agents (kept up to date)

- .NET: the .NET 10 SDK is installed system-wide (`/usr/local/share/dotnet`, on PATH). Godot 4.8 .NET is at `~/Downloads/Godot_mono.app` (may later move to `/Applications`; check both). CLI: `<app>/Contents/MacOS/Godot`; headless smoke run: `<CLI> --headless --path game --quit-after 600`.
- Build/test everything: `dotnet test "Sky Squad.slnx"`. Balance runner: `dotnet run --project tools/SkySquad.BalanceRunner -- --help`.
- Game: `dotnet build game/SkySquad.Game.sln`, then the headless end-to-end check `<CLI> --headless --path game --fixed-fps 60 -- --autoplay --seed 1 --runs 5` (exit 0 = OK). UI pacing lives in `data/pacing.json`; UI styling in `game/scripts/UiStyle.cs`.
- Layout: `src/SkySquad.Core` (engine-free logic), `tests/SkySquad.Core.Tests` (xUnit), `tools/SkySquad.BalanceRunner` (console), `game/` (Godot 4 .NET project, presentation only), `data/*.json` (balancing, embedded into Core; override with env `SKYSQUAD_DATA_DIR`).
- The sim must stay deterministic: only `SeededRng` for randomness, no `System.Random`, no `Math.Exp`/`Math.Pow` in outcome maths, never iterate a `Dictionary` where order affects RNG draws.
- **Build order: follow `docs/ROADMAP.md` phase by phase** and tick off its checkboxes as you go.
- Caster lines are templates in `data/caster.json` (read by `Caster/CasterLines`; allowed placeholders per key are in `CasterLines.Placeholders`). Banned-name lists for tests: `tests/SkySquad.Core.Tests/BannedNames.cs`.
- Balance runner `--matches N` prints fresh-squad win rates and an in-run table (matches decent bot runs really reached); the shotcall-gap target is read from the in-run table. `--runs N` also prints how often each meme feature shows up.
- Battle screen: `game/scripts/battle/` (pixel stage in a 640×240 SubViewport ×3, sprites drawn in code by `PixelArt`). Art checks: `<CLI> --headless --path game -- --sprite-sheet /tmp/s.png`; windowed screenshots of key moments: `<CLI> --path game --resolution 1920x1080 --always-on-top -- --autoplay --seed 15 --speed 5 --capture /tmp/cap`. Every third-party asset goes in `CREDITS.md`.
- Attract mode check: `<CLI> --headless --path game --fixed-fps 60 -- --demo-check 3 --speed 8`. Windows build: `tools/export-windows.sh` (export templates for 4.8 mono are installed). Sound and music are synthesised in code (`game/scripts/audio/`), no audio files; autoplay runs muted unless `--sound`. Demo footage: `tools/record-demo.sh` (Movie Maker, 1080p; autoplay `--user`, `--keep-saves`, `--clean`). Card cutscene check: `<CLI> --headless --path game -- --scene-sheet /tmp/scenes.png`.
- Per-stage pacing lives in `data/stages.json` (shotcalls, minigameChance/extraMinigameChance/maxMinigames, playbackSpeed, music). Music loops: `game/scripts/audio/Sound.cs`; `<CLI> --headless --path game -- --music-dump /tmp/music` writes them as WAV.
- Update `JETBRAINS_USAGE.md` after each milestone.

## 0b. Decisions after the brief (17 Dec 2026). Where these conflict with older sections, these win.

Rationale and research: `docs/DESIGN.md`.

- **Look:** a pixel RPG in the style of Brave Frontier.
  - Side-view battle with Cloud9 on the left and the opponent on the right.
  - Chibi pixel sprites, dash-and-hit animations, big damage numbers.
  - A "SKY BURST" cut-in when a shotcall lands.
  - Rarity colours, and a summon-gate style card reveal.
  - This replaces the top-down map in §2/§5.3. Engine stays Godot 4.8 .NET. Never use Brave Frontier's own names or art.
- **Stage path:** Solo Queue Scouting → Amateur Open → Challengers Circuit → Promotion Match → National Finals → Global Championship Qualifiers → Semifinal → Grand Final → trophy. Swiss is removed. Source of truth: `data/stages.json`.
- **Username and score:**
  - The player enters a username before the run.
  - Score = stage points × series-margin multiplier (3-0 beats 3-2) + style points + trophy bonus.
  - The leaderboard shows after every match result and at run end.
  - Per-username Org XP and levels persist between runs. This replaces "3-letter initials" in §5.7.
- **Tone:** light-hearted and meme-friendly (Cloud9 culture, trash talk, cosplay jokes), not corporate.
- **Hook:** use progress psychology (XP bars, near-miss, rarity, juice, leaderboard neighbourhood) *between* short runs. Runs stay about 3 minutes.
- **Difficulty:** not too easy, not too hard.
- **Names (decided 17 Dec 2026):** use **real Cloud9 alumni** and **parody rival teams**.
  - Cloud9 alumni appear by gamer tag only (Sneaky, Jensen, Hai, Blaber…), as rare "legend" scouting picks with affectionate quips. Source: `data/rosters.json`.
  - Rival teams are always **parody**, never real orgs or rival players. They must be **recognisable puns** on the real team, so players know who they're facing: Tea One (T1), G3 Samurai (G2), Frantic (Fnatic), Gen.Z (Gen.G), Team Solid (Team Liquid), Team Solo Bot (TSM), 99 Thieves, FlyQueso, Billy Billy Gaming (BLG).
  - The Grand Final boss is "Tea One" with "DemonKing" mid.
  - `RosterTests.Rivals_ArePARODY_NotRealOrgsOrPlayers` guards this.
  - Riot content (champions, league and event names, objectives, art) stays original, per the official Category 3 rule.
  - This overrides "no real pro player names" in §1 rule 4 and §5.1, for Cloud9 alumni only.
- **Fan-service pass (decided 17 Dec 2026, Phase 6b in the roadmap):**
  - Heroes keep original names; they get meme personalities from community-wide jokes, never a champion name, kit or look. `BannedNames` gets a champion list.
  - Legends are original pixel chibi *tributes* (gamer tag, signature colours, props and public bits like Sneaky's cosplay), never a drawn face likeness or photo.
  - The Grand Final entrance is DemonKing (parody) rolling onto the stage; never Faker's name or face. DemonKing wears an original gold pixel crown everywhere he is drawn (`PixelArt.Crowned`).
  - Title uses an original pixel "CLOUD9" wordmark, not the real logo file.
  - The player is the **coach** ("What's your name, coach?"); the team is always Cloud9.
  - League-community memes are text only (no Twitch emote images). Drinks in cutscenes are non-alcoholic (family booth).
  - A shotcall timeout is a **coin flip** even with a Shotcaller (the trait keeps its fight bonus). This overrides §5.4 "the Shotcaller picks automatically": answering has to pay.
  - **No comp change between games** (Fa Zhi's third playtest): only a run's first match is drafted; the comp carries over with no KEEP COMP / REDRAFT prompt. VOD Review is now just the +2 prep edge. Each mini-game opens with a 1.3 s "CHANCE TO ...!" banner (`minigameIntroSeconds`); the SKILLSHOT target is 30% slower; the smite icon is an original pixel storm-and-bolt, never Riot's Smite art.
  - **Progression curve** (Fa Zhi's second playtest): early stages short and easy (1 call, no OUTPLAY/SKILLSHOT, faster playback), more calls, mini-games and slower playback from National Finals on, and music from chill to tense to final. Per-stage fields in `data/stages.json`. Balance targets (decent bot): first match 90–95%, reach National Finals 65–75%, Qualifiers 45–55%, Grand Final 12–18%, champion 4–7%; average run ≤ 180 s, Grand Final runs ≤ 300 s. This overrides "roughly 5–10% of runs reach the final" in §6.

## 1. What this is for

- **Hackathon:** Cloud9 x JetBrains "Sky's The Limit" 2026 (Devpost: cloud9.devpost.com).
- **Category 3: Event Mini Game.** A game that fans play at a Cloud9 booth or event. The winning game may be used at a real Cloud9 x JetBrains booth.
- **Deadline:** 12 Jan 2027, 11:00 AM PST (13 Jan, 3:00 AM Singapore time).
- **My availability:** I'm away from 5 to 11 Jan with no dev time. Treat **4 Jan as the real feature freeze.**

### Hard rules from the hackathon

1. The game must be built with JetBrains tools. We use Rider plus its AI agents (you and Junie).
2. Judges score "how thoroughly and skillfully the project uses JetBrains tools". **Keep `JETBRAINS_USAGE.md` up to date** as we go: which tool (Rider feature, Claude Agent, Junie, Air) did what. The Devpost write-up comes from this file.
3. Commit the `.idea` folder (and `.junie` / `.air` if they exist) as evidence. Don't gitignore them, except for user-specific files like `workspace.xml`.
4. **No Riot Games IP.** The game is inspired by League of Legends pro play, so it must use **original names, art, assets and presentation**. That means no champion names, no Riot league names (LCS, NACL, LEC, MSI, Worlds, First Stand), no Riot art or sounds, and no real pro player names or likenesses. Cloud9 branding is fine because Cloud9 is the host.
5. Submission needs a public repo with an OSI-approved licence (use MIT), clear setup instructions, and a ~3-minute public demo video.

## 2. The game in one paragraph

A fast roguelite where the fan manages a Cloud9 squad from rookies to world champions. Each run starts with 5 weak players. You climb a ladder of stages based on the real path to pro play. Matches play out automatically on a simplified top-down map, and you make 1 or 2 shotcalls during each match. Between matches you pick training upgrades. Lose too many times and the run ends. The leaderboard ranks how far you got. **One run takes about 3 minutes**, because it's played at a booth with a queue behind the player.

Inspiration: a buildathon winner where you design a 3D pop-up store and then watch simulated visitors walk through it. We keep that "design it, then watch agents play it out" loop, and add intervening mid-match and an opponent you can lose to.

## 3. Design constraints for the booth

- One run: 2.5–3.5 minutes. One match: about 20–30 seconds of sim.
- Rules understandable within 5 seconds. Controls: mouse/touch or a gamepad, at most a few buttons.
- Fun to watch from 3 metres away: big readable UI, a clear score, and dramatic moments.
- **Attract mode:** when idle, the game plays demo matches by itself.
- Must work **offline**, because booth Wi-Fi fails. Any online feature (the LLM caster) needs an offline fallback.
- Target display: 1920×1080 fullscreen on a Windows PC.

## 4. The run structure (based on the real path to pro)

Real-world basis: solo queue ranks → amateur team → open qualifier → tier-2 league (with promotion and relegation) → promotion into the top league → domestic season → world championship (Play-In → Swiss stage → knockout bracket). Use **original names in-game.**

| # | In-game stage (placeholder names) | Real equivalent | Format | Mechanic |
| --- | --- | --- | --- | --- |
| 0 | **Scouting** | Solo queue ladder | — | Pick 5 players from a ladder pool. Rank tier acts as rarity: Diamond is common, Master and Grandmaster uncommon, Challenger rare. |
| 1 | **Open Qualifier** | Amateur → tier-2 qualifier | Bo1 | A loss ends the run immediately, which keeps the queue moving. |
| 2 | **Challengers Circuit** | Tier-2 league | Bo1 | A loss costs 1 life (relegation pressure). |
| 3 | **Promotion Match** | Promotion tournament / getting signed | Bo1 boss match | Beat the weakest top-league team. A win unlocks the higher-tier training cards. |
| 4 | **Sky League** | Top domestic league | Bo3, shown as a series | Stronger opponents. |
| 5 | **Global Championship: Play-In** | Worlds Play-In | Bo3 |  |
| 6 | **Global Championship: Swiss** | Worlds Swiss stage | Win 3 before losing 3 | **3 losses ends the run**, which is the same rule as the real format and works as the lives system. |
| 7 | **Global Championship: Final** | Worlds knockout/final | Bo5 with **fearless draft** | Heroes you've picked can't be picked again in the series. Only this series plays every game in full. |

**Run length:** for stages 4–6, simulate a whole series as one ~20-second match plus a series-score result, unless timing tests show there's room. Adjust the stage count once we can measure real run times. 3 minutes is the requirement; the table is not.

**Lives:** start with 2 lives (or whatever balances well), lost in stages 2–5. Swiss has its own 3-loss rule. Stage 1 and the final are knockout.

## 5. Core systems

### 5.1 Players

- 5 roles: Top, Jungle, Mid, Bot (carry), Support. Use original role names if we want; for now these are generic MOBA terms.
- Stats (0–100): `Mechanics`, `Macro`, `Teamwork`, `Mentality`.
- `Mentality` drives **tilt**. After a loss or a bad shotcall, low-mentality players play worse.
- Each player has 1–2 **traits** with gameplay effects, like "Gambler" (high variance, aggressive), "Wall" (tanky, protects carries), "Shotcaller" (better results on your calls) or "Choker" (worse in Bo5s).
- Players have an original handle, a rank tier and a small generated portrait or icon. No real people.

### 5.2 Heroes and draft

- An **original roster of about 12–16 heroes**, each with a class (e.g. Tank, Assassin, Mage, Marksman, Enchanter, Bruiser) and a power curve (early, mid, late).
- A hidden **counter matrix** (class vs class) and **synergy pairs** (e.g. an Enchanter boosts a Marksman). Good drafting should matter more than luck.
- Draft UI: a quick pick phase of about 15 seconds. Opponent picks come from a simple AI with difficulty set by the stage.
- The final uses fearless draft: a hero picked earlier in the series is locked out.

### 5.3 Match simulation (the heart of the game)

- **Deterministic and seeded.** The same seed and the same inputs always produce the same match. This is needed for balancing, testing and replays.
- An event-driven sim on an abstract map: 3 lanes, a jungle, 2–3 objectives (original names for the dragon/baron equivalents), and bases.
- The sim outputs an **event log** (kills, objectives taken, team fights, gold swings, winner). The renderer only replays that log.
- Fight resolution uses player stats + hero class + counters + synergies + traits + tilt + a controlled amount of randomness.
- **The LLM must never decide outcomes.** Only the sim decides who wins.

### 5.4 Shotcalls (what the fan does during a match)

- 1–2 times per match the sim pauses and offers a binary choice with a ~5-second timer, for example "Enemy at the objective: **Contest** or **Trade the top tower**?"
- The right answer depends on the game state (gold lead, objective timers, hero power curves). A sharp player can read it, and luck still plays a part.
- If time runs out, the team's best "Shotcaller" trait player picks automatically.

### 5.5 Training cards (the progression between matches)

- After each won match, choose **1 of 3 cards**. Examples:
  - *Bootcamp*: +Mechanics to one player.
  - *Scrim Block*: unlocks a synergy for two roles.
  - *Sports Psych*: less tilt for the whole team.
  - *VOD Review*: next match, see one of the opponent's planned picks.
  - *Roster Swap*: replace your weakest player with a random better one.
- Rarity goes up after the Promotion Match.

### 5.6 AI caster

- A short commentary line at key events, plus a 2–3 sentence recap at the end of each match, generated from the **event log**.
- Call an LLM API asynchronously while the match plays, so there's no waiting on screen.
- **Offline fallback:** template lines filled in from event data. The game must be fully playable with no network.
- Keep the API key out of the repo (environment variable or a local config file that's gitignored).

### 5.7 End of run and leaderboard

- An end screen showing how far you got, plus a "hero moment" recap.
- A local leaderboard stored in a JSON file: 3-letter initials, the furthest stage reached, and run time as the tie-breaker.
- Stretch goal: a QR code linking to a shareable replay (possible because matches are seeded).

## 6. Technical direction

- **Engine: Godot 4 (.NET version) with C#, developed in Rider.** If you see a strong reason to use Unity instead, raise it before scaffolding. Don't switch quietly.
- **Architecture:**
  - `SkySquad.Core`: a plain C# class library with **no engine dependencies**. Contains the sim, draft logic, cards, run state, balancing data and the caster templates.
  - `SkySquad.Core.Tests`: xUnit tests covering determinism (same seed → same log), balance sanity checks, and stage progression.
  - The Godot project: presentation only. It renders event logs and collects input.
  - Balancing data (heroes, players, cards, stages) lives in JSON so it can be tuned without recompiling.
- Include a **headless balance runner** (a console app) that simulates thousands of runs and reports how far runs get per stage. We'll use it to tune difficulty so roughly 5–10% of runs reach the final.

## 7. Milestones (brief written 17 Dec 2026)

| By | Milestone |
| --- | --- |
| 18 Dec | M0: repo, solution structure, Godot project, MIT licence, README, `JETBRAINS_USAGE.md` |
| 22 Dec | M1: headless core sim with an event log and tests; the balance runner working |
| 27 Dec | M2: a complete run is playable end to end with basic UI: scout → draft → watch → result |
| 31 Dec | M3: shotcalls, training cards, lives/Swiss rules, a first balance pass |
| 3 Jan | M4: AI caster + fallback, leaderboard, attract mode, visual polish, booth playtest |
| 4 Jan | **Feature freeze.** Record the demo video and write the Devpost text |
| 12 Jan | Buffer only: bug fixes and submit |

**Cut list if behind schedule (cut in this order):** QR replay → LLM caster (keep the templates) → the second shotcall per match → Play-In stage → trait variety. **Never cut:** scout → draft → sim → shotcall → cards → leaderboard.

## 8. How to work with me

- Build in small steps that run, and tell me how to run each one. Prefer working vertical slices over finished-but-disconnected parts.
- I'm new to Rider and Godot. When something needs a Rider or Godot action from me (installing, configuring, running), give me exact steps.
- Explain important design choices in a sentence or two. Skip long lectures.
- After each milestone, add an entry to `JETBRAINS_USAGE.md`, and suggest one self-contained task I could give **Junie**, so the project really uses more than one JetBrains agent.
- Never add Riot IP, real player names or copyrighted assets. Use placeholder shapes and colours until we have original art.
