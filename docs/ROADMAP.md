# Sky Squad build blueprint

The phases an agent works through to finish the game. Do them **in order**. Each phase ends with something
Fa Zhi can run and see. Don't start a phase until the previous one's "Done when" list is true.
Decisions live in `CLAUDE.md` (§0b wins over older sections). The why is in `docs/DESIGN.md`.

**Timeline:** today is 17 Dec 2026. Feature freeze is **4 Jan 2027** (Fa Zhi is away 5–11 Jan). Submission is due 12 Jan, 11:00 PST.
**Rule of thumb:** an ugly game you can play beats a pretty game you can't. Art comes *after* the full run works.

| Phase | Goal | Target date | Status |
| --- | --- | --- | --- |
| 1 | Game logic foundations | 17 Dec | ✅ done |
| 2 | Run rules in Core (a whole run, headless) | 22 Dec | ✅ done (17 Dec) |
| 3 | Playable ugly run in Godot | 27 Dec | ⬜ |
| 4 | Depth, memes, first balance pass | 30 Dec | ⬜ |
| 5 | Pixel-art battle screen (Brave Frontier style) | 2 Jan | ⬜ |
| 6 | Hook and booth polish | 3 Jan | ⬜ |
| 7 | Freeze, video, submission | 4 Jan (buffer to 12 Jan) | ⬜ |

---

## Phase 1: Game logic foundations ✅

**What was built:**
- Solution layout and the Godot project.
- A deterministic match sim with an event log and shotcall pauses.
- A draft AI.
- Player generation: rare Cloud9 legends in scouting, parody rival teams.
- The stage path.
- Scoring with series-margin multipliers.
- The leaderboard, per-username Org XP, and username validation.
- The balance runner (per match).
- 96 tests.

## Phase 2: Run rules in Core ✅

**Goal:** `SkySquad.Core` can play a complete run from start to finish with no UI, and the balance runner reports how far runs get.

**Tasks:**
- [x] **`RunEngine`:** moves a `RunState` through stages.
  - Scouting pick → per-stage series (Bo1/Bo3/Bo5).
  - Lives: a loss costs a life at stages 2–5; stages 1, 6 and 7 are knockout.
  - Tilt carries between matches.
  - Run ends with Eliminated or Champion.
  - Pure functions: `(state, input) → new state`.
- [x] **Series flow:** `seriesAsOneMatch` stages play one match plus a derived series score. The Grand Final plays each game.
- [x] **Training cards:** offer 3 cards after each win, with rarity gated by card tier and the rarity colours grey, blue, purple, gold. Apply every effect in `data/cards.json`.
- [x] **Fearless rule:** after each Grand Final game, the hero your MVP played is locked. The full fearless rule can't work with 14 heroes.
- [x] **Run timer:** the score's tie-breaker. Track run seconds as reported by the UI.
- [x] **Balance runner:** add `--runs N`. Report the % of runs reaching each stage, the % that become champion, and average score.
- [x] **Tests:**
  - Same seed + same inputs gives the same run.
  - Lives and knockout rules work.
  - Every card effect works.
  - The fearless lock works.

**What was built** (`src/SkySquad.Core/Run/`):
- `RunEngine`: pure `(state, input) → state` transitions. The UI switches screens on `RunState.Phase`
  (Scouting → Draft → Match → CardPick → … → Ended) and calls `PickScout`/`AutoScout`/`FinishScouting`,
  `LegalPicks`/`DraftPick`/`AutoDraftPick`, plays `PendingMatch` with `MatchSim` itself, then `CompleteMatch`, `ChooseCard`/`TimeoutCard`.
- Decisions: a lost life **replays the stage** against a new opponent (`run.json retryStageAfterLostLife`);
  the run ends when lives hit 0 (2 lives = one loss survived). Tilt carries at 50% (`tiltCarry`).
  A VOD Review reveals one opponent pick, which the AI then makes unless you take the hero first.
  Scrim Block synergies add flat fight power (the roles are cosmetic in the sim for now).
- `SeriesRules`: series derivation from one match, and the Grand Final MVP for the fearless lock.
- `RunAdvisor` (team-power estimate, best card) and `RunBot` (whole runs headlessly; reusable for attract mode and soak tests).
- Balance data: `data/run.json` (run rules), `rarityWeights` in `data/cards.json`, `Legendary` rarity.
- First `--runs 5000` result (decent policy): 31% reach the Grand Final, 14% champion. Too easy against the
  Phase 4 targets, and runs estimate at ~6 min average, ~9 min for a full run. Phase 3 measures real times; Phase 4 tunes.

**Done when:**
- `dotnet run --project tools/SkySquad.BalanceRunner -- --runs 5000` prints a stage-reach table.
- All tests pass.

**Junie task:** "Add `CardEffectTests` covering every card in `data/cards.json`: apply it to a fixed `RunState` and assert the exact stat or flag change. Don't modify `src/`."

## Phase 3: Playable ugly run in Godot

**Goal:** someone at the PC can play a full run with the mouse, using plain boxes and text. Then we time it.

**Screens:** each screen is its own scene, and one `GameFlow` node switches between them.
1. **Title:** "Press to play", plus the top 5 leaderboard.
2. **Username entry:** on-screen keyboard (works with touch), using `PlayerName` rules. Shows the Org Level for returning names.
3. **Scouting:** 15 candidate cards (3 per role). Pick 1 per role. Legends get a gold frame and their quip.
4. **Draft:** 15 s. Pick a hero per role from legal options, with the AI picking for the opponent. A timeout auto-picks.
5. **Match:** play back the event log (score, gold, event ticker), with a 5 s timer on shotcalls.
6. **Result:** series score, score chips (e.g. "SWEEP ×2.0"), and the leaderboard placement ("You beat 73%", "51 pts to pass X").
7. **Card pick:** 1 of 3.
8. **Run end:** furthest stage, total score, Org XP bar animation, full leaderboard. Can't be skipped for 8 s, then goes back to Title.

**Also:**
- Save the leaderboard and profiles to the user data folder (`user://` in Godot).
- Add a debug overlay showing run time.

**Done when:**
- A full run plays end to end on Fa Zhi's Mac.
- **Measured run time:** about 3 min for a good run, under 1 min for an early loss. If it's longer, cut per §"Time levers" below.

**Fa Zhi:**
- Install the .NET 10 SDK and Godot 4.8 .NET.
- Play 5 runs and report the times.

**Junie task:** "Build the on-screen keyboard scene for username entry in `game/`: A–Z, 0–9, space, backspace, OK; at least 96 px keys; it calls `PlayerName.TryNormalize` and shows the error text."

## Phase 4: Depth, memes, first balance pass

**Goal:** choices matter, the game is funny, and the difficulty feels right.

**Shotcalls:**
- Show the "read" on screen: gold lead, objective timer, and comp curve icons, so sharp players can call right.
- Check that good calls clearly beat bad ones (target a gap of at least 12 points at Promotion and later).

**Meme content:**
- **Trash-talk tweet:** before boss matches, choose "Post 'can't wait to clap them :D'?" Winning gives ×1.25 score. Losing replays the tweet in the end-of-run recap, and your mid tilts.
- **Legendary cards:**
  - Cosplay Stream: squad Mentality up, and unlocks the "Pizza Delivery" skin for this username.
  - The Shotcaller Called It: next match's calls auto-resolve as good.
  - Last Seed Miracle: only at 1 life.
- **Card tags and synergies:** 2 or more cards with the same tag trigger a named synergy flash.
- **Caster template lines:** for kills, fights, objectives, calls and the end of a match. Use rival and legend quips. Add C9 culture lines ("you're so hot brother", "NA's hope").

**Balance targets** (balance runner, using a "decent player" policy):
- First match win: about 85–90%.
- Reach National Finals: about 45–55%.
- Reach the Grand Final: **5–10%**.
- Become champion: about 2–4%.

Tune in `data/*.json` only.

**Done when:**
- Balance targets are met.
- Every meme feature appears in at least one playtest.

**Junie task:** "Write 40 caster template lines in `data/caster.json` (5 per event type), light-hearted, no real non-Cloud9 player or org names, no Riot names; add a test that every template's placeholders exist."

## Phase 5: Pixel-art battle screen (Brave Frontier style)

**Goal:** the match looks like a pixel RPG battle and reads from 3 metres away.

**Godot pixel settings:**
- Viewport 640×360, window 1920×1080.
- `stretch/mode=viewport`, `scale_mode=integer`.
- Texture filter Nearest; snap 2D to pixel.

**Battle stage:**
- Cloud9 on the left and the rival on the right, staggered, with a parallax backdrop that changes per stage (garage → LAN → arena → world stage).
- **Lane kill:** the two units dash, clash, a damage number pops, the loser flashes and is knocked back.
- **Team fight:** all units dash, a hit counter, "SYNC!" when synergy heroes hit together, and an "ACE!" banner.
- **SKY BURST cut-in** when a good call lands: screen dims, the shotcaller's portrait slides in, giant text.

**Bottom panel:** 5 player panels with portrait, handle, hero, a tilt bar and a burst gauge. The scoreboard sits in the centre.

**Card reveal:** summon-gate style, where the gate colour shows the rarity before the flip.

**Art:**
- CC0 only (Kenney Pixel UI, Ninja Adventure characters, PVFX effects). Hero recolours in Pixelorama.
- Record every asset and its licence in `CREDITS.md`.
- Never use Brave Frontier or Riot assets, and never use the names "Brave Burst" or "Spark".

**Done when:**
- A full run uses the pixel battle screen.
- Fa Zhi can read the score and shotcall text from about 3 m away on the target screen.

**Junie task:** "Create `CREDITS.md` and an `AssetLicenceTests` test that fails if any file under `game/assets/` isn't listed in `CREDITS.md`."

## Phase 6: Hook and booth polish

**Goal:** people want to queue again, and the game survives a day at a booth.

**Juice:** hit-stop of 60–100 ms on kills and call results, screen shake, number count-ups, and SFX on every event. Add music with a CC0 track.

**Hook screens:**
- Org XP bar with a level-up burst.
- "Next unlock" teaser.
- Near-miss line ("One good call from the Grand Final"), only when it's true.
- Leaderboard neighbourhood and a Today's best tab.

**Attract mode:** after 30 s idle, play demo matches plus the leaderboard, clear the username, and return to Title.

**Caster:** offline templates always work. LLM lines are optional: run them in the background, take the API key from an environment variable, and fall back silently on failure. Cut this first if time is short.

**Booth hardening:**
- Windows export, fullscreen.
- Survives an Alt-F4 restart without losing the leaderboard.
- No crash after 50 back-to-back runs (add an automated soak test that runs headless via Core).

**Done when:**
- A Windows build runs on a Windows PC.
- 3 people who haven't seen it play it without help.
- Run time is still about 3 minutes.

**Fa Zhi:**
- Test on a Windows PC.
- Run the 3-person playtest and write down where people got confused.

## Phase 7: Freeze, video, submission (4 Jan, then buffer)

- [ ] Feature freeze: from here, only bug fixes.
- [ ] Demo video, up to 3 min, public on YouTube: start → username → scout → draft → match with a shotcall and SKY BURST → card → run end with leaderboard. Show Rider and agents briefly.
- [ ] Devpost text built from `JETBRAINS_USAGE.md` and `docs/DESIGN.md`.
- [ ] Public GitHub repo, MIT licence, README setup steps checked on a clean machine. Windows build attached as a release.
- [ ] `JETBRAINS_USAGE.md` complete, with Rider, Claude Agent and Junie entries for every phase.
- [ ] 12 Jan: final check and submit before 11:00 PST.

---

## Time levers (if a run is too long)

Apply in this order until a good run is about 3 minutes:
1. Speed up playback: 1.6 → 2.2 game minutes per second.
2. Draft once per stage, with a "keep comp" button.
3. One shotcall per match before Promotion.
4. Play the Grand Final as one match, like the other series.
5. Drop the Challengers Circuit stage.

## Cut list (if behind schedule)

Cut in this order: QR replay → LLM caster (keep templates) → card synergy tags → second shotcall → extra rival variety → parallax backdrops.

**Never cut:** username → scout → draft → match with shotcalls → cards → score → leaderboard → pixel battle screen.
