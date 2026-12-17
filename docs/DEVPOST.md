# Devpost submission draft: Sky Squad

Draft text for the Devpost form (Cloud9 x JetBrains "Sky's The Limit", **Category 3: Event Mini Game**).
Copy each section into the matching Devpost field. Lines marked **[Fa Zhi]** need your input before submitting;
everything else is true of the build as of Phase 6. Keep this file in sync with `JETBRAINS_USAGE.md`.

---

## Tagline (one line)

Take Cloud9 from solo queue to world champions in three minutes: scout, draft, make the call, and argue about it in the queue.

## Inspiration

Booth games have a queue behind the player, so they need to be quick, readable from a few metres away, and still
worth a second try. We wanted the feeling of being a Cloud9 coach on the biggest stage: picking the roster,
calling the fight, and living with the call. We borrowed the look of side-view pixel RPG battles, because a
pixel squad dashing into a team fight reads from across a convention hall in a way a minimap never will.

## What it does

Sky Squad is a roguelite that runs in about three minutes:

1. **Enter a name** on a touch keyboard. Your Org level carries over between runs.
2. **Scout** five players, one per role, from a solo-queue ladder. Rank tier acts as rarity, and real Cloud9
   alumni show up as rare legend picks.
3. **Draft** heroes from an original roster of 14 against an AI opponent. Counters and synergies matter.
4. **Watch** the match play out as a pixel battle, and **make the call** when it pauses: contest the objective or
   trade across the map? The on-screen "read" (gold lead, which objective is up, each comp's power curve) tells a
   sharp player what to do. Land a good call and the screen erupts into a SKY BURST cut-in.
5. **Pick a training card** after each win (1 of 3, revealed through a rarity-coloured summon gate). Two cards
   with the same tag trigger a named synergy.
6. Climb eight stages, from Solo Queue Scouting through the Amateur Open, Challengers Circuit, the Promotion Match
   and National Finals to the Global Championship Grand Final against the final boss, **Tea One** and its mid
   laner DemonKing. Rivals are affectionate parodies (G3 Samurai, Frantic, Team Solo Bot, 99 Thieves…).

Before boss matches you can post "can't wait to clap them :D". Win and the series scores ×1.25. Lose and your Mid
reads the replies (tilt), and the run-end recap replays the tweet that aged like milk.

**Built for the booth:**
- A run is about 3 minutes; an idle player still finishes, because every screen has a timer.
- Score rewards going further and winning cleanly (3-0 beats 3-2). The leaderboard shows after every match:
  "You beat 73% of players", "51 pts to pass ORBIT", plus a Today's best board so late visitors have a shot.
- The run-end screen gives reasons to queue again: Org XP with level-ups, the next unlock, and a near-miss line
  that is **only shown when it's true**. The game replays your losing match with your bad calls flipped. If one
  good call would have won it, it tells you: "ONE good call from the Grand Final!"
- Attract mode: left alone, it plays demo matches and shows the leaderboard. Tap anywhere to play.
- Works offline, starts fullscreen on Windows, and keeps the leaderboard through a crash or Alt-F4.

## How we built it

- **Engine:** Godot 4.8 (.NET) with C#, developed in **JetBrains Rider**.
- **Architecture:** all game rules live in `SkySquad.Core`, a plain C# library with no engine dependency. The match
  simulation is deterministic and seeded: same seed + same calls = same match, on every machine. The sim writes an
  event log, and the Godot project only replays it. That one decision made the rest possible:
  - **174 xUnit tests** (determinism, run rules, every card, scoring, saves, a 50-run soak).
  - A **headless balance runner** that plays thousands of whole runs in seconds. We tuned difficulty in JSON
    against targets: about 92% win the first match, about 70% reach National Finals, 12–18% reach the Grand
    Final, 4–7% become champions (early games short and easy, later ones longer and more intense). It also checks that good calls clearly beat bad ones (by 18–37 points from the
    Promotion Match on) and estimates booth time per run.
  - An **autoplay mode** that bot-plays full runs through every real screen, used as a headless end-to-end test
    and to record the demo footage.
  - The **near-miss line** is a counterfactual replay of the actual match.
- **Art and sound, all original and made in code:** chibi pixel units (six class silhouettes, per-hero colours,
  parody team palettes), four venues with parallax, and a tiny chiptune synthesiser for every sound effect and the
  music loop. The only third-party asset is an OFL pixel font.
- **Balancing data** (heroes, matchups, cards, stages, pacing, caster lines) lives in JSON, so it can be tuned
  without recompiling.

## How we used JetBrains tools

**[Fa Zhi]** Check this section against `JETBRAINS_USAGE.md` at submission time; only claim what happened.

- **Rider** was the IDE for the whole solution: the C# core, the xUnit suite (Unit Tests window), the balance runner
  (run configurations), and the Godot C# project. The `.idea` folder is committed as evidence.
  **[Fa Zhi]** Add 2–3 concrete Rider moments (debugger, refactorings, test runner, Godot integration).
- **Claude Agent in Rider** worked phase by phase from a written brief (`CLAUDE.md`) and roadmap
  (`docs/ROADMAP.md`): it designed the Core/presentation split, wrote the deterministic sim and run engine, the
  balance runner, the Godot screens, the pixel battle stage, the sound synth and the booth hardening. It verified each
  phase with tests, headless autoplay runs and screenshots it captured and inspected itself. It also ran design
  research with parallel sub-agents (`docs/DESIGN.md`).
- **Junie:** **[Fa Zhi]** each phase in `JETBRAINS_USAGE.md` ends with a self-contained Junie task (card-effect
  tests, a gamepad cursor for the keyboard, 110 caster lines, an asset-licence test, a volume button). Describe the
  ones Junie actually did; delete this bullet if none.
- **[Fa Zhi]** Air: only if used.

## Challenges we ran into

- **Three minutes is very little time.** The first full run took about 9 minutes. The balance runner's time
  model (shared with the game's pacing file) showed where the time went. We sped up playback, offered "Keep comp"
  instead of a full redraft, kept the first games short (one shotcall, fast playback) and played series as one
  decisive match. An average run takes under 3 minutes; a champion run, with its busier finals, about 4.5.
- **Making calls matter without making them obvious.** A call that always wins is a button; a call that never
  matters is noise. We gave calls rest-of-match momentum and put the "read" on screen, then measured the gap
  between good and bad callers in runs that bots actually reached.
- **Juice without slowing the booth.** Hit-stop normally pauses the game. Ours freezes only the battle sprites,
  so the match clock and booth pacing don't move.
- **IP rules.** No Riot names, champions, events or art, and no real non-Cloud9 players. Rivals are parodies,
  every hero and objective is original, and a test fails if banned names creep into the data.

## Accomplishments that we're proud of

- A deterministic sim, so every claim the game makes is checkable. The near-miss line is a replay, not a guess.
- Original art and audio, all made in code: nothing to license, and the repo stays clean.
- The booth details: attract mode, a hand-over moment at run end, crash-safe saves, and a 50-run soak test.

## What we learned

- Write the rules engine first and keep it engine-free. Tests, balancing and the video recorder all came from that.
- A shared time model between the balance tool and the UI made "3 minutes" a number we could test, not a hope.

## What's next for Sky Squad

- **[Fa Zhi]** Fill in from the booth playtest (what confused people, what they asked for).
- Hand-drawn sprites can replace the code-drawn ones without touching the battle code.
- A QR code linking to a replay of your run (possible because runs are seeded).
- Optional AI caster lines generated from the event log, with the offline templates as the fallback.

## Built with

C#, .NET 10, Godot 4.8 (.NET), JetBrains Rider, Claude Agent (Rider), Junie **[Fa Zhi: if used]**, xUnit.

## Links

- Repository: https://github.com/changfazhi/sky-squad (MIT licence)
- Demo video (YouTube, public, about 3 minutes): **[Fa Zhi]**
- Windows build: https://github.com/changfazhi/sky-squad/releases (`SkySquad-windows.zip`; **[Fa Zhi]** link the final release, not the v0.6.0 / v0.7.0 pre-releases)
