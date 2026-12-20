# AI showcase: how Sky Squad was built with JetBrains Rider and AI agents

Entry for the **Best AI-Powered Workflow Story** bonus prize (Cloud9 x JetBrains "Sky's The Limit" 2026).
The milestone-by-milestone log of which tool did what is in [`JETBRAINS_USAGE.md`](JETBRAINS_USAGE.md); this file
tells the story behind it: how the work was split, how the agents were kept honest, and what went wrong.

> **[Fa Zhi]** Read this through before submitting and change anything that doesn't match your experience. Add
> the Junie and Air parts only if they happened.

## The setup

- **One developer, one product owner:** Fa Zhi (me). I decided what the game should be, played every build and
  made the calls on taste and on rules.
- **JetBrains Rider** as the IDE for the whole solution: an engine-free C# core, an xUnit test project, a
  console balance runner and a Godot 4.8 .NET game project, all in one `.slnx`.
- **Claude Agent in Rider** as the main coding agent, with **sub-agents** for large self-contained features
  (the mini-games, the progression curve, the demo-video clips) so the main session's context stayed clean.
- **Junie:** **[Fa Zhi]** describe what you handed to Junie, if anything. Each milestone in
  `JETBRAINS_USAGE.md` ends with a self-contained task written for it.

From the first commit (17 Dec 2026) to a public release with a Windows build took **[Fa Zhi: days]** days.

## The workflow, in five habits

### 1. Write the decisions down where every agent reads them

Before any code, the agent and I wrote [`CLAUDE.md`](CLAUDE.md), a brief of every decision: the booth
constraints (3-minute runs, readable from 3 m, offline), the hackathon's IP rules, the architecture, and the
build order. [`docs/ROADMAP.md`](docs/ROADMAP.md) split the work into phases with checkboxes. Every agent
session, and every sub-agent, starts by reading them, so a decision made on day one is still respected later.
When I changed my mind after a playtest (for example "a shotcall timeout should be a coin flip, not an automatic
good call"), the agent recorded it in `CLAUDE.md` as an override with the reason, so later sessions wouldn't undo
it.

### 2. Make the game testable before making it pretty

The agent proposed the most important design decision of the project: keep all game rules in a plain C# library
with no engine, and make the match simulation **deterministic** (seeded RNG only; no `Math.Exp`, no dictionary
iteration that affects random draws). The Godot game only replays the sim's event log. That one choice paid off
over and over:

- **212 xUnit tests**, run in Rider's Unit Tests window, cover determinism, run rules, every card, scoring,
  crash-safe saves, the booth-time model and the IP rules.
- A **headless balance runner** plays thousands of whole runs in seconds.
- An **autoplay mode** bot-plays complete runs through every real screen: a headless end-to-end test, and later
  the camera for the demo video.
- The run-end **near-miss line** ("ONE good call from the Grand Final!") is a real replay of your match with
  your bad calls flipped, so the game never lies to a player.

### 3. Measure, don't argue

When I asked "do the choices even matter?", the agent didn't give an opinion. It ran an experiment: it took
3,824 real card-pick moments from bot runs, gave the team each card in turn and replayed the same next match. The
result was uncomfortable: letting the shotcall timer run out was almost as good as answering, and VOD Review was
the worst card in the game. It proposed three fixes, implemented them, and re-measured until every card helped
and the balance targets still held. The same habit produced the numbers in our README: one change at a time, 3,000
runs per row.

| How you play | Win the title |
| --- | --- |
| Decent player | 6% |
| Every shotcall right | 13% |
| Never answering | 2% |
| Great player | 16% |

### 4. Let the agent check its own work, with its own eyes

The agent didn't stop at "it compiles". After every feature it:

- ran the full test suite and a headless bot run through every screen (exit code 0 or it's not done);
- captured **screenshots** of real moments from a windowed run and looked at them. This caught bugs no test
  would: a level-up banner running off the screen, a button anchored off-screen, cutscene props covering faces,
  a rude name on the booth leaderboard (which led to a stricter name filter);
- for the demo video, pulled frames out of every recorded clip to confirm each one showed what its name said.

### 5. Keep the human in charge of taste and risk

The agent asked before anything risky or hard to undo, and it stopped me from making mistakes too:

- **IP rules.** When I asked for real League champions as references, real players' faces, Faker himself and the
  real Cloud9 logo, the agent checked each against the hackathon's rule on Riot content and gave me options. We
  chose original heroes with meme personalities, chibi *tributes* instead of likenesses, a parody "DemonKing" and
  an original pixel wordmark. It also drew an original smite icon instead of copying the real one.
- **Public actions.** Creating the public repo, rewriting commit authorship, and publishing each Windows release
  were all done only after I said yes.
- **Playtests drove the backlog.** My notes after playing ("the draft cut me off", "I'm stuck at National
  Finals", "the music is too chill late on", "the skillshot is too fast", "changing comp mid-series has no
  strategy") each became a measured change.

## What went wrong (and how we caught it)

- **A run took 9 minutes, not 3.** A booth-time model shared by the balance runner and the game's pacing file
  made the time measurable; tests now fail if an average run goes over budget.
- **A test hung** after mini-games were added: hand-written test loops never answered the new pause. A sub-agent
  found and fixed it.
- **A recording was ruined** by a test run that reset the leaderboard mid-recording. Since then, recordings run
  with their own save folder and nothing else runs at the same time.
- **A friend couldn't start the Windows build** ("is the .pck file missing?"). The cause was running the exe from
  inside the zip, so we added a single self-contained `SkySquad.exe` and clearer install steps.

## By the numbers

- **212** automated tests; every commit kept them green.
- **3,000** simulated runs per balance experiment, in seconds.
- **10** per-feature demo clips recorded automatically, frame-exact, from deterministic runs.
- **0** third-party art or audio files: every sprite, cutscene, sound and music loop is made in code (the only
  asset is an OFL pixel font).

## What I'd tell another team

1. Put your decisions in a file the agent reads every time. It's the cheapest way to keep a long project coherent.
2. Ask the agent to make the core testable first. Determinism turned "is it balanced?" and "is it 3 minutes?"
   into questions a test can answer.
3. Ask for measurements, not opinions, when you're unsure about a design.
4. Make the agent look at the real screen. Screenshots caught the bugs that mattered to players.
5. Hand big self-contained features to sub-agents with a written brief, and verify their work yourself before
   accepting it.
