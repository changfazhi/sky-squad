# Devpost submission draft: Sky Squad

Draft text for the Devpost form (Cloud9 x JetBrains "Sky's The Limit", **Category 3: Event Mini Game**).
Copy each section into the matching Devpost field. Lines marked **[Fa Zhi]** need your input before submitting;
everything else is true of the build as of v0.7.2 (20 Dec 2026). Keep this file in sync with `JETBRAINS_USAGE.md`
and `AI_SHOWCASE.md`.

Submission checklist (from the official rules):

- [ ] Repository URL (public, MIT licence visible in About): https://github.com/changfazhi/sky-squad
- [ ] Judge-accessible build: the newest release on https://github.com/changfazhi/sky-squad/releases, **tested on a
      Windows PC** before submitting (the rules require it to install and run consistently on its platform).
- [ ] Demo video **under 3:00**, uploaded to YouTube as **Public**, showing the game running on a Windows PC
      (see `docs/VIDEO.md`).
- [ ] Text description (sections below), **Methodology write-up** (below), and the bonus-prize link to
      [`AI_SHOWCASE.md`](../AI_SHOWCASE.md).
- [ ] **[Fa Zhi]** Clarification from Devpost on the parody rival names, the "Unkillable Demon King" title and
      the Cloud9 alumni gamer tags (rules §4 trademarks / publicity rights). Swap to original names if asked.

---

## Tagline (one line)

Take Cloud9 from solo queue to world champions in three minutes: scout, draft, make the call, land the smite.

## The problem: who it's for and why it matters

A Cloud9 booth has a queue. Most booth games are either over in 20 seconds (a spin-the-wheel with a logo on it)
or too deep to learn while people wait behind you. Fans at an esports event want to *feel* the game they came to
watch: picking the roster, calling the fight, the smite steal that wins the final. The booth needs something
that:

- is understood in **5 seconds** and finished in about **3 minutes**, so the queue keeps moving;
- reads from **3 metres away**, so the people waiting are entertained too;
- makes people **queue again**, with a leaderboard, levels and a reason to think "one more run";
- runs **unattended and offline** all day on a touch-screen PC.

Sky Squad is that game, made for Cloud9 fans at Cloud9 events.

## Inspiration

We wanted the feeling of being a Cloud9 coach on the biggest stage: picking the roster, calling the fight, and
living with the call. We borrowed the look of side-view pixel RPG battles, because a pixel squad dashing into a
team fight reads from across a convention hall in a way a minimap never will. And we filled it with the things
Cloud9 fans love about their team: legends, cosplay jokes, trash talk that ages badly, and never giving up.

## What it does

Sky Squad is a roguelite run of about three minutes:

1. **"What's your name, coach?"** Type it, press Enter. Your coach level carries over between runs.
2. **Scout** five players, one per role, from a solo-queue ladder. Rank tier is rarity, and Cloud9 alumni
   (Sneaky, Jensen, Hai, Perkz…) turn up as rare gold legend picks with their own quips and chibi tributes.
3. **Draft** heroes from an original roster of 14 against an AI opponent, once per run. Every hero shows what it
   beats; a green COUNTER! badge and a star mark the best picks.
4. **Watch** the match as a pixel battle and **make the call** when it pauses: contest the objective or trade
   across the map? The on-screen "read" (gold lead, objective timer, whose comp peaks now) tells a sharp player
   what to do. A good call sets off a SKY BURST; no answer in 5 seconds is a coin flip.
5. **Mini-games** from the Promotion Match on, each announced by a "CHANCE TO …!" card:
   - **SMITE DUEL:** contest the Leviathan and stop a spinning needle in the gold zone to steal it.
   - **OUTPLAY:** type the Q/W/E/R combo before the bar drains to win the lane duel.
   - **SKILLSHOT:** hit a target that dodges around the arena.
   All three get harder against stronger opponents.
6. **Pick a training card** after each win (1 of 3, revealed through a rarity-coloured summon gate), with a short
   pixel cutscene (Team Dinner ends in a "CHEERS!"). Two cards with the same tag trigger a named synergy.
7. **Climb seven stages**, from the Amateur Open to the Global Championship Grand Final. Early stages are short
   and easy; from National Finals the music turns tense and the matches get longer, with more calls and
   mini-games. The final boss is **Tea One**, whose crowned mid laner DemonKing rolls onto the stage as "THE
   UNKILLABLE DEMON KING". Rivals are affectionate parodies (G3 Samurai, Frantic, Team Solo Bot, 99 Thieves…).

Before boss matches you can tweet "can't wait to clap them :D". Win and the series scores ×1.25. Lose and the
run-end recap replays the tweet that aged like milk.

**Your decisions change the odds** (3,000 bot runs per row, one thing changed at a time):

| How you play | Reach the Grand Final | Win it all |
| --- | --- | --- |
| A decent player | 15% | 6% |
| Every shotcall right | 24% | 13% |
| Never answering | 8% | 2% |
| Win every mini-game / lose every one | 17% / 8% | 8% / 2% |
| Random cards instead of good ones | 9% | 3% |

**Built for the booth:**
- A run averages about 2:40; every screen has a timer, so an idle player still finishes.
- The score rewards going further and winning cleanly (3-0 beats 3-2). The leaderboard shows after every match
  ("You beat 73% of players", "51 pts to pass ORBIT"), with a Today's best board so late visitors have a shot.
- The run-end screen gives reasons to queue again: coach XP with level-ups, the next unlock, and a near-miss line
  that is **only shown when it's true**. The game replays your losing match with your bad calls flipped, and if one
  good call would have won it, it says so.
- Attract mode: left alone, it plays demo matches. Tap anywhere to play. Tap the legend chibis on the title and
  they answer back.
- Works offline, starts fullscreen on Windows, keeps the leaderboard through a crash or Alt-F4, and has a two-tap
  CLEAR LEADERBOARD button for staff at the start of an event day.

## Methodology

**Approach.** We treated the booth as the spec. Every design decision was checked against four numbers: the rules
fit in 5 seconds, a run takes about 3 minutes, the screen reads from 3 metres, and a good player beats a careless
one clearly but not every time. To make those numbers testable instead of hopeful, we built the game in two halves:

1. **An engine-free, deterministic core** (`SkySquad.Core`, plain C#). The match simulation is seeded: the same
   seed and the same inputs (calls, smite timing, mini-game results) give the same match on every machine. It
   writes an event log, and the Godot game only replays that log, so animations and memes can never change who
   wins.
2. **A thin Godot presentation layer** that draws the log as a pixel battle and collects taps and key presses.

That split gave us three tools that shaped the design:

- **212 xUnit tests** for determinism, run rules, every card, scoring, saves, the booth-time model and the IP
  rules (a test fails if a real champion or rival-org name appears in the data).
- **A headless balance runner** that plays thousands of whole runs in seconds. We tuned difficulty in JSON
  against written targets (about 92% win the first match, 65–75% reach National Finals, 12–18% reach the Grand
  Final, 4–7% become champions) and measured how much each choice matters, then fixed the ones that didn't (for
  example, timing out used to be almost as good as calling right; now it's a coin flip).
- **A booth-time model** shared by the balance runner and the game's pacing file, so "3 minutes" is a number the
  tests check, and an **autoplay mode** that bot-plays full runs through every real screen as an end-to-end test
  and to record the demo footage.

**How it solves the category's problem.** A booth mini game has to be quick, readable and replayable, and it has
to survive a day with no staff and no Wi-Fi. Sky Squad keeps runs short with timers on every screen and a
progression curve (short early stages, longer finals), stays readable with big pixel art, cut-ins and a crowd,
brings people back with a leaderboard, coach levels, near-misses and unlockable skins, and runs unattended with
attract mode, idle timeouts, crash-safe saves and an offline-only design. Playtests drove the changes: the draft
timer, the "CHANCE TO …!" warnings before mini-games, a slower skillshot target, dropping the mid-series redraft
nobody used, and an easier path past National Finals.

## How we built it

- **Engine:** Godot 4.8 (.NET) with C# and .NET 10, developed in **JetBrains Rider**.
- **Core and tests:** see Methodology. The near-miss line is a counterfactual replay of the actual match.
- **Art and sound, all original and made in code:** chibi pixel units (six class silhouettes, per-hero colours,
  parody team palettes), legend chibi tributes, four venues, card cutscenes, an original smite icon, and a tiny
  chiptune synthesiser for every sound effect, the crowd and three music loops (chill, tense, final). The only
  third-party asset is an OFL pixel font.
- **Data:** heroes, matchups, cards, stages, pacing, rosters and caster lines live in JSON, so they can be tuned
  without recompiling.
- **Windows build:** exported from macOS as a single self-contained `SkySquad.exe`, plus a zipped folder build.

## How we used JetBrains tools

**[Fa Zhi]** Check this section against `JETBRAINS_USAGE.md` at submission time; only claim what happened.

- **Rider** was the IDE for the whole solution: the C# core, the xUnit suite (Unit Tests window), the balance runner
  (run configurations), and the Godot C# project. The `.idea` and `.junie` folders are committed as evidence.
  **[Fa Zhi]** Add 2–3 concrete Rider moments (debugger, refactorings, test runner, Godot integration).
- **Claude Agent in Rider** worked phase by phase from a written brief (`CLAUDE.md`) and roadmap
  (`docs/ROADMAP.md`). It designed the core/presentation split and wrote the sim, the run engine, the balance
  runner, the Godot screens, the mini-games and the booth hardening, verifying each step with tests, headless
  autoplay runs and screenshots it captured and inspected. Larger features went to sub-agents. The full story is
  in [`AI_SHOWCASE.md`](../AI_SHOWCASE.md).
- **Junie:** **[Fa Zhi]** each phase in `JETBRAINS_USAGE.md` ends with a self-contained Junie task. Describe the
  ones Junie actually did; delete this bullet if none.
- **Air:** **[Fa Zhi]** only if used (for example, if the agent sessions ran in JetBrains Air).

## Challenges we ran into

- **Three minutes is very little time.** The first full run took about 9 minutes. The booth-time model showed
  where the time went. We sped up playback, played series as one decisive match, kept the first games short (one
  shotcall, fast playback) and moved the depth into the finals. An average run is now about 2:40; a run to the
  Grand Final about 4 minutes.
- **Making choices matter without making them obvious.** A call that always wins is a button; a call that never
  matters is noise. We measured instead of guessing: the win rate after a right call, a wrong call and a timeout
  at every stage, and the effect of every card on the next match. Where a choice didn't matter, we changed it.
- **Juice without slowing the booth.** Hit-stop normally pauses the game. Ours freezes only the battle sprites,
  so the match clock and booth pacing don't move.
- **IP rules.** No Riot names, champions, events or art. Every hero, objective, sprite and sound is original,
  rivals are parodies, and a test fails if banned names creep into the data.

## Accomplishments that we're proud of

- A deterministic sim, so every claim the game makes is checkable. The near-miss line is a replay, not a guess.
- Original art and audio, all made in code: nothing to license, and the repo stays clean.
- The booth details: attract mode, timers everywhere, crash-safe saves, a 50-run soak test, a staff clear button.

## What we learned

- Write the rules engine first and keep it engine-free. Tests, balancing and the video recorder all came from that.
- A shared time model between the balance tool and the UI made "3 minutes" a number we could test, not a hope.
- Measure the player's choices. Several cards, and letting the shotcall timer run out, mattered far less than we thought until we checked.

## What's next for Sky Squad

- **[Fa Zhi]** Fill in from the booth playtest (what confused people, what they asked for).
- Hand-drawn sprites can replace the code-drawn ones without touching the battle code.
- A QR code linking to a replay of your run (possible because runs are seeded).
- Optional AI caster lines generated from the event log, with the offline templates as the fallback.

## Built with

C#, .NET 10, Godot 4.8 (.NET), JetBrains Rider, Claude Agent (Rider), Junie **[Fa Zhi: only if used]**, xUnit, ffmpeg.

## Links

- Repository: https://github.com/changfazhi/sky-squad (MIT licence)
- Demo video (YouTube, public, under 3 minutes): **[Fa Zhi]**
- Windows build: https://github.com/changfazhi/sky-squad/releases (`SkySquad.exe` single file, or
  `SkySquad-windows.zip`; **[Fa Zhi]** link the release you tested on Windows)
- Bonus prize (Best AI-Powered Workflow Story): https://github.com/changfazhi/sky-squad/blob/main/AI_SHOWCASE.md
