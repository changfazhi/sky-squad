# Sky Squad

**You're the coach. Take Cloud9 from rookies to world champions in about 3 minutes.**

Sky Squad is a fast roguelite built for the Cloud9 booth. Scout five players, draft heroes, watch your squad fight
in pixel-art battles, make the big calls, land the clutch mini-games and climb seven stages to the Grand Final
against Tea One and the Unkillable Demon King.

Built for the Cloud9 x JetBrains "Sky's The Limit" hackathon (Category 3: Event Mini Game) with JetBrains Rider
and its AI agents. See [`JETBRAINS_USAGE.md`](JETBRAINS_USAGE.md) for what each tool did, and
[`AI_SHOWCASE.md`](AI_SHOWCASE.md) for the story of the AI-assisted workflow.

> Inspired by pro MOBA play. Heroes, objectives, rival teams and art are original (rivals are parodies); Cloud9
> alumni appear by their gamer tags as chibi tributes. Not affiliated with Riot Games.

| | |
| --- | --- |
| ![Title screen with legend chibis](docs/images/title.png) | ![Grand Final: the Unkillable Demon King rolls in](docs/images/demon-king.png) |
| ![A shotcall during the Grand Final](docs/images/shotcall.png) | ![Smite duel](docs/images/smite.png) |

---

## Contents

1. [Install and play (Windows)](#install-and-play-windows)
2. [How to play](#how-to-play)
3. [How the game works (diagrams)](#how-the-game-works)
4. [Features and how they change your chances](#features-and-how-they-change-your-chances)
5. [Build from source](#build-from-source)
6. [Project layout and design rules](#project-layout-and-design-rules)

---

## Install and play (Windows)

No install, no .NET runtime and no internet needed. Open the [**Releases**](https://github.com/changfazhi/sky-squad/releases)
page and pick the newest release (currently [v0.7.2](https://github.com/changfazhi/sky-squad/releases/tag/v0.7.2)).
Under **Assets** there are two downloads; either works.

**Option A: single file (easiest)**

1. Download **`SkySquad.exe`** (about 190 MB). Everything is packed inside it.
2. Double-click it.
3. If Windows shows **"Windows protected your PC"** (the exe isn't code-signed), click **More info → Run anyway**.

**Option B: zip (smaller download)**

1. Download **`SkySquad-windows.zip`** (about 75 MB).
2. Right-click the zip → **Extract All…** → **Extract**. Don't run the game from inside the zip:
   Windows then copies only the exe and you get *"Couldn't load project data … Is the .pck file missing?"*.
3. Open the extracted `windows` folder and double-click **`SkySquad.exe`**.
   Keep `SkySquad.pck` and the `data_SkySquad.Game_windows_x86_64` folder next to the exe.
4. SmartScreen warning: **More info → Run anyway**, as above.

If it still won't start, extract or save it to a plain local folder such as `C:\Games\SkySquad` (not a OneDrive-synced
Desktop or Documents folder) and check that antivirus hasn't quarantined a file.

The game starts fullscreen at 1920×1080.

| Key | What it does |
| --- | --- |
| Mouse / touch | Everything (built for a touch screen at a booth) |
| **SPACE** | Stop the smite needle; fire a skillshot at the mouse |
| **Q W E R** | Type the OUTPLAY combo (on-screen buttons work too) |
| **ENTER** | Start the run after typing your name |
| **F11** | Toggle fullscreen |
| **M** | Mute |

- Left alone on the title screen for 30 s, the game plays demo matches by itself (attract mode). Any tap ends the demo.
- The leaderboard and coach profiles are saved in `%APPDATA%\Godot\app_userdata\Sky Squad\`. They survive a crash or Alt-F4.
- **macOS / Linux:** there's no packaged build yet; follow [Build from source](#build-from-source) and press ▶ in Godot.

---

## How to play

A run takes about 2.5–3.5 minutes. Every screen has a timer, so nobody can hold up the queue.

1. **Title.** Tap a legend chibi (Jensen, Hai, Sneaky, …) and they'll jump and say something. Tap **TAP TO PLAY**.
2. **"What's your name, coach?"** Type a name (on-screen keyboard or real keyboard) → press **ENTER** or tap **OK**.
3. **Scouting.** Pick one player per role from the solo-queue ladder. Higher ranks are rarer and stronger; Cloud9
   legends turn up as rare picks. Tap **LOCK IN**.
4. **Draft (first match only).** Pick a hero for each role in 20 s. Every hero shows what it beats and what beats
   it; a green **COUNTER!** badge and a ★ mark the best picks. Your comp carries over to every later game.
5. **Watch the match.** Your squad (left) fights the rival (right). When **SHOTCALL!** appears, read the yellow line
   (gold lead, objective timer, which comp is stronger now) and tap one of the two calls.
6. **Mini-games.** From the Promotion Match on, a **"CHANCE TO …!"** card announces a mini-game: SMITE DUEL,
   OUTPLAY or SKILLSHOT. Win it for a big swing.
7. **Win → pick a training card** to make your squad stronger. Lose → you lose a life (or the run ends at knockout stages).
8. **Run end.** See your score, your rank on the leaderboard, your coach level, and how close you came.

![Result screen and training cards](docs/images/cards.png)

---

## How the game works

### 1. A run, start to finish

```mermaid
flowchart TD
    T([Title screen<br/>tap the legends]) --> N[What's your name, coach?]
    N --> S[Scouting<br/>pick 5 players]
    S --> D[Draft<br/>first match only, 20 s]
    D --> M{{Match<br/>watch, shotcall, mini-games}}
    M -->|win the series| W{Last stage?}
    W -->|no| C[Pick 1 of 3 training cards<br/>+ short cutscene]
    C --> M
    W -->|yes| CH([CHAMPIONS!<br/>trophy + leaderboard])
    M -->|lose| L{Knockout stage<br/>or no lives left?}
    L -->|no: lose a life| M
    L -->|yes| E([Run over<br/>score, rank, near-miss])
    CH --> T
    E --> T
```

### 2. The ladder: seven stages, harder and longer as you climb

Early stages are short and easy so everyone gets a few wins. From National Finals the music turns tense, matches
get longer and you make more decisions.

```mermaid
flowchart LR
    A[Amateur Open<br/>Bo1 · knockout<br/>1 call] --> B[Challengers Circuit<br/>Bo1 · lose a life<br/>1 call]
    B --> C[Promotion Match<br/>boss · 1 call<br/>+1 mini-game]
    C --> D[National Finals<br/>Bo3 · 2 calls<br/>mini-games + smite]
    D --> E[GC Qualifiers<br/>Bo3 · 2 calls<br/>mini-games + smite]
    E --> F[GC Semifinal<br/>Bo5 · knockout<br/>3 calls]
    F --> G[GC Grand Final<br/>vs Tea One<br/>3 calls, up to 3 mini-games]
```

| Stage | Opponent rating | Loss rule | Shotcalls | Mini-games | Playback | Music |
| --- | --- | --- | --- | --- | --- | --- |
| Amateur Open | 54 | run ends | 1 | — | fast (×1.6) | chill |
| Challengers Circuit | 60 | −1 life | 1 | — | ×1.5 | chill |
| Promotion Match (boss) | 64 | −1 life | 1 | 1 | ×1.25 | chill |
| National Finals | 70 | −1 life | 2 | up to 2 + smite duel | ×1.0 | tense |
| Global Championship: Qualifiers | 75 | −1 life | 2 | up to 2 + smite duel | ×1.0 | tense |
| Global Championship: Semifinal | 78 | run ends | 3 | up to 2 + smite duel | ×0.85 (longer) | final |
| Global Championship: Grand Final | 83 | run ends | 3 | up to 3 + smite duel | ×0.8 (longest) | final |

You start with **2 lives**. The source of truth is [`data/stages.json`](data/stages.json).

### 3. Inside a match

The match is simulated by a **deterministic engine**: the same seed and the same player inputs always give the
same match. The screen only *replays* the sim's event log, so animations, memes and the caster can never change
who wins.

```mermaid
sequenceDiagram
    participant P as Player (coach)
    participant UI as Godot screen
    participant Sim as Match sim (Core)
    Sim->>UI: events: lane kills, towers, objectives, fights
    UI->>P: pixel battle, damage numbers, caster lines
    Sim-->>UI: pause: SHOTCALL (two options)
    UI->>P: question + the read + 5 s timer
    P->>UI: tap a call (or time runs out = coin flip)
    alt contest the Leviathan, National Finals+
        UI->>P: CHANCE TO SMITE STEAL! then the needle ring
        P->>UI: SPACE / tap
    end
    UI->>Sim: choice (+ smite hit or miss)
    Sim-->>UI: pause: mini-game (OUTPLAY or SKILLSHOT)
    UI->>P: CHANCE TO ...! then the mini-game
    P->>UI: combo typed / shot fired
    UI->>Sim: success or failure
    Sim->>UI: the rest of the match, then VICTORY or DEFEAT
```

### 4. What decides who wins a fight

```mermaid
flowchart LR
    subgraph Squad[Your squad]
        ST[Player stats<br/>Mechanics · Macro · Teamwork · Mentality]
        TR[Traits<br/>Shotcaller, Clutch, Gambler...]
        TL[Tilt<br/>after losses and bad calls]
    end
    subgraph Draft
        CO[Counters<br/>class vs class]
        SY[Synergies<br/>from cards]
        PC[Power curve<br/>early · mid · late]
    end
    subgraph Coach[Your decisions in the match]
        SC[Shotcalls]
        MG[Mini-games]
        SM[Smite duel]
    end
    ST --> POW((Fight power))
    TR --> POW
    TL --> POW
    CO --> POW
    SY --> POW
    PC --> POW
    SC -->|momentum| POW
    MG -->|kills| POW
    SM -->|Leviathan buff| POW
    POW --> RNG{{seeded dice<br/>controlled randomness}}
    RNG --> OUT[Fight result → event log]
```

### 5. How the code fits together

```mermaid
flowchart TB
    DATA[(data/*.json<br/>heroes, stages, cards,<br/>rosters, pacing, caster lines)] --> CORE
    subgraph CORE[SkySquad.Core · plain C#, no engine]
        RUN[RunEngine<br/>stages, lives, cards, score]
        SIM[MatchSim<br/>deterministic, seeded]
        DRAFT[Draft AI + counter hints]
        META[Leaderboard + coach XP<br/>crash-safe saves]
    end
    CORE --> GAME[Godot 4 .NET game<br/>presentation only:<br/>pixel art, sound, input]
    CORE --> TESTS[xUnit tests<br/>211 tests]
    CORE --> BAL[Balance runner<br/>thousands of bot runs]
```

---

## Features and how they change your chances

All numbers below come from the headless balance runner: **3,000 whole runs per row**, played by a "decent" bot
(drafts sensibly, makes the right call 75% of the time, picks the best card), changing **one thing at a time**.
Reproduce them with `dotnet run --project tools/SkySquad.BalanceRunner -- --runs 3000` and `-- --matches 2000`.

### Summary: how far a run gets

| How you play | Reach National Finals | Reach Grand Final | Win it all |
| --- | --- | --- | --- |
| **Decent player** (baseline) | 72% | 15% | **6%** |
| Every shotcall right | 80% | 24% | 13% |
| Never answer shotcalls (timeouts) | 65% | 8% | 2% |
| Every shotcall wrong | 48% | 1% | 0.3% |
| Win every mini-game | 74% | 17% | 8% |
| Lose every mini-game | 64% | 8% | 2% |
| Random training cards instead of good ones | 69% | 9% | 3% |
| Great player (all calls right, sharp in mini-games) | 81% | 28% | **16%** |
| Idle player (never touches anything) | 52% | 2% | 0.4% |

In short, the coach's decisions roughly **triple** the chance of a title compared with a careless player, and
skill matters most where it should: in the finals.

### Shotcalls

1–3 times a match the game pauses: *"Enemy at the objective: contest or trade?"*, *"Map is quiet: force a fight or
farm?"*. The yellow **read** line gives you the facts (gold lead, objective timer, whose comp peaks now) and a hint.

- The right call depends on the game state, so a sharp coach can read it.
- A good call gives your squad momentum; a bad call costs momentum and **tilts** your players.
- No answer in 5 s is a **coin flip**, so answering always pays.

Win rate of a single match by the call you make (matches captured from real bot runs):

| Stage | Right call | Timer runs out | Wrong call |
| --- | --- | --- | --- |
| Amateur Open | 95% | 91% | 86% |
| Challengers Circuit | 82% | 73% | 62% |
| Promotion Match | 64% | 52% | 41% |
| National Finals | 51% | 35% | 19% |
| GC Qualifiers | 37% | 23% | 11% |
| GC Semifinal | 46% | 24% | 9% |
| GC Grand Final | 32% | 15% | 5% |

### Mini-games

Each one is announced by a 1.3 s **"CHANCE TO …!"** card, then the timer starts. All three get harder against
stronger opponents. A run gets roughly one mini-game every two matches (never in the first two stages), and the
finals get the most.

| Mini-game | When | How to play | Win | Lose | Harder later because… |
| --- | --- | --- | --- | --- | --- |
| **SMITE DUEL** | You choose **contest** at the Leviathan (National Finals on) | A needle spins round a ring; press **SPACE** or tap to stop it in the gold zone | Steal the Leviathan: empowered minions, faster recall, bonus power | Plays out as a normal contest | Needle spins faster (140 → 520°/s); a high-Mechanics jungler widens the zone |
| **OUTPLAY** | Any time from the Promotion Match | Type the **Q W E R** combo before the bar drains (or tap the buttons) | Your laner wins the duel and gets the kill | One wrong key: their laner gets the kill | Combo grows from 3 to 6 keys; time shrinks by up to 30% |
| **SKILLSHOT** | Any time from the Promotion Match | Click or tap where the dodging target will be (SPACE fires at the mouse); one shot | Pick-off kill | Miss | Target moves faster (180 → 500 px/s) and gets smaller |

![Skillshot mini-game](docs/images/skillshot.png)

Winning every mini-game instead of losing every one moves a decent player's title odds from **2% to 8%**. The smite
duel matters less over a whole run (5.7% → 6.5% champion) because it only appears in the late stages, but a
single steal swings that one match hard.

### Training cards

After each won series you pick **1 of 3 cards**. Rarity goes up after the Promotion Match. Two cards with the same
tag (Hands, Macro, Team, Mind, Roster, Meme) unlock a **synergy** bonus for the rest of the run, e.g. *Galaxy Brain*
(+3 Macro) or *C9 Always Finds a Way* (+2 to every stat).

| Card | Rarity | Effect |
| --- | --- | --- |
| Bootcamp | Common | +8 Mechanics to one player, +2 to the rest (lane duels) |
| Macro Drills | Common | +8 Macro to one player, +2 to the rest (best on your jungler: ganks) |
| Team Dinner | Common | +4 Teamwork to the squad (team fights) and half their tilt melts away |
| Sports Psych | Common | Clear all tilt, +4 Mentality |
| Scrim Block | Rare | Unlock a synergy between two roles |
| VOD Review | Rare | Next match: your squad comes in prepared (+2 power) |
| Roster Swap | Rare | Replace your weakest player with a better one |
| Pro Bootcamp | Epic | +10 Mechanics to one player, +3 to the rest |
| Analyst Hire | Epic | +5 Macro to the whole squad |
| Star Signing | Epic | Replace your weakest player with a Challenger |
| Cosplay Stream | Legendary | +8 Mentality, and the Pizza Delivery skin unlocks for good |
| The Shotcaller Called It | Legendary | Next match: every call resolves as the good call |
| Last Seed Miracle | Legendary | Only at 1 life: +5 to every stat and all tilt cleared |

Every card plays a short pixel cutscene (Team Dinner ends in a "CHEERS!"). Picking cards well instead of at
random doubles the title chance (3% → 6%). In a per-card test during the balance pass (3,824 real card-pick moments,
the next match replayed with each card in turn) every card helped, with next-match win rates from about 50% for the
plain stat cards up to 61% for Star Signing.

### Scouting, draft and tilt

- **Scouting:** rank tier is rarity (Diamond common, Master/Grandmaster uncommon, Challenger rare). Cloud9 legends
  appear as rare picks with their own quips, chibi outfits and a **LEGEND BURST** cut-in when their gauge fills.
- **Draft:** 14 original heroes in six classes (Tank, Bruiser, Assassin, Mage, Marksman, Enchanter) with a hidden
  counter matrix and early/mid/late power curves. Each hero has a meme nickname ("Big Rock", "Top Diff", "Wombo
  Combo"). The opponent's AI drafts better on later stages.
- **Tilt:** losses and bad calls tilt players with low Mentality, and tilted players fight worse. Sports Psych,
  Team Dinner and Zen Mode fix it.
- **Traits:** Shotcaller, Clutch, Gambler, Wall, Lane Bully and more each change how a player fights.

### Booth and fan features

- **Score and leaderboard:** stage points × series margin (3-0 beats 3-2) + style points + trophy bonus. The board
  flips between ALL-TIME and TODAY'S BEST and shows after every match.
- **Coach XP and levels** persist per name, with level-up bursts and a "next unlock" teaser, plus a near-miss
  line on the run-end screen that names the call or fight that cost you the next stage.
- **Trash-talk tweet** before boss matches; it comes back to haunt you if you lose.
- **Grand Final entrance:** the lights drop and **DemonKing**, Tea One's crowned mid, rolls onto the stage as *THE
  UNKILLABLE DEMON KING*. He wears the crown in the fight too.
- **Crowd and music:** original synthesised music (chill → tense → final) and a crowd that roars on steals and groans
  on throws. No audio files: it's all generated in code.
- **Attract mode, idle timeouts, crash-safe saves, fullscreen.** Built to run unattended on a booth PC.
- **CLEAR LEADERBOARD** (small button, bottom-right of the title): tap it, then tap **TAP AGAIN TO CLEAR** within 3 s
  to wipe the board for a new event day. Coach levels are kept.

![Run end: champions, score, coach level-up and the leaderboard](docs/images/run-end.png)

![Pixel battle at the Grand Final](docs/images/battle.png)

---

## Build from source

### Requirements

- [.NET SDK](https://dotnet.microsoft.com/download) 10.0 or later
- [Godot Engine 4.8, **.NET edition**](https://godotengine.org/download) (only for the game window; the core, tests
  and balance runner need just .NET)
- Recommended: [JetBrains Rider](https://www.jetbrains.com/rider/) 2026.3 or later

### Run the tests and the balance runner

```bash
git clone https://github.com/changfazhi/sky-squad.git "Sky Squad"
cd "Sky Squad"
dotnet test "Sky Squad.slnx"                                       # 211 tests: determinism, balance, data, booth time
dotnet run --project tools/SkySquad.BalanceRunner                  # win rates per stage and per call policy
dotnet run --project tools/SkySquad.BalanceRunner -- --runs 3000   # whole runs: stage reach %, score, run seconds
dotnet run --project tools/SkySquad.BalanceRunner -- --log promotion --seed 3   # one match's event log
```

In Rider: open `Sky Squad.slnx`, then run tests from the **Unit Tests** window, or the `SkySquad.BalanceRunner`
configuration from the run widget.

### Play it from the Godot editor

1. Install Godot 4.8 **.NET** and the .NET SDK.
2. Start Godot → **Import** → choose `game/project.godot` → **Import & Edit**.
3. Press **F5** (or ▶ at the top right). Godot builds the C# code and opens the title screen.
   *If you only hear music:* Godot 4.8 embeds the game in its **Game** tab. Either open that tab, or in its **⋮**
   menu untick **Embed Game on Next Play** to get a separate window.
4. Optional: **Editor → Editor Settings → Dotnet → Editor → External Editor → JetBrains Rider**.

Or from a terminal: `<Godot>/Contents/MacOS/Godot --path game` (macOS) / `Godot_v4.8-stable_mono_win64.exe --path game` (Windows).

### Automated checks

```bash
GODOT=/Applications/Godot_mono.app/Contents/MacOS/Godot           # or ~/Downloads/Godot_mono.app/...
dotnet build game/SkySquad.Game.sln
$GODOT --headless --path game --import                            # first time only
$GODOT --headless --path game --fixed-fps 60 -- --autoplay --seed 1 --runs 5     # bot plays whole runs, exit 0 = OK
$GODOT --headless --path game --fixed-fps 60 -- --demo-check 3 --speed 8         # attract mode
```

### Windows build and demo footage

```bash
tools/export-windows.sh     # → game/builds/SkySquad-windows.zip and game/builds/windows-single/SkySquad.exe
tools/record-clips.sh       # deterministic 1080p60 per-feature video clips (see docs/VIDEO.md)
tools/record-demo.sh        # one whole bot-played run as a single recording
```

The export needs Godot's export templates (**Editor → Manage Export Templates → Download and Install**).

---

## Project layout and design rules

```
Sky Squad.slnx                  Rider solution (all projects)
data/                           Balancing JSON: heroes, matchups, stages, cards, traits, rosters, pacing, caster
src/SkySquad.Core/              Engine-free game logic: run, sim, draft AI, mini-game rules, scoring, saves
tests/SkySquad.Core.Tests/      xUnit: determinism, log rules, balance targets, data checks, booth time
tools/SkySquad.BalanceRunner/   Headless console app for tuning difficulty
game/                           Godot 4 .NET project: presentation only (renders logs, collects input)
docs/                           Design notes, roadmap, Devpost draft, video plan, screenshots
```

- **Deterministic sim.** Same seed + same inputs (calls, smite, mini-game results) = identical event log. Only a
  seeded RNG is used. The renderer and caster only read the log; nothing outside the sim decides outcomes.
- **Data-driven balance.** Everything tunable lives in `data/*.json`, embedded in `SkySquad.Core.dll`. To tune
  without rebuilding, point `SKYSQUAD_DATA_DIR` at a folder of edited JSON files.
- **No Riot IP.** Original heroes, objectives, art and sound; parody rivals; Cloud9 alumni by gamer tag only, drawn
  as original chibi tributes. Tests fail the build if a real champion or rival-org name sneaks in.

The full build plan is in [`docs/ROADMAP.md`](docs/ROADMAP.md) and the design research in
[`docs/DESIGN.md`](docs/DESIGN.md).

## Licence

[MIT](LICENSE). Cloud9 branding belongs to Cloud9. Third-party assets (the OFL pixel font) are listed in
[`CREDITS.md`](CREDITS.md); all sprites, music and sound are original and made in code.
