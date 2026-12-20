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
| 3 | Playable ugly run in Godot | 27 Dec | ✅ built (17 Dec); Fa Zhi playtest pending |
| 4 | Depth, memes, first balance pass | 30 Dec | ✅ built (17 Dec); Fa Zhi meme playtest pending |
| 5 | Pixel-art battle screen (Brave Frontier style) | 2 Jan | ✅ built (17 Dec); Fa Zhi 3 m read check pending |
| 6 | Hook and booth polish | 3 Jan | ✅ built (17 Dec) except the optional LLM caster; Windows test + 3-person playtest pending |
| 6b | Fan-service and meme pass (Fa Zhi's playtest requests, 17 Dec) | 26 Dec | ✅ built (17 Dec); Fa Zhi playtest pending |
| 7 | Freeze, video, submission | 4 Jan (buffer to 12 Jan) | 🟡 drafts and footage ready; video edit, repo, Devpost pending |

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
- [x] **Title:** "Press to play", plus the top 5 leaderboard.
- [x] **Username entry:** on-screen keyboard (works with touch), using `PlayerName` rules. Shows the Org Level for returning names.
- [x] **Scouting:** 15 candidate cards (3 per role). Pick 1 per role. Legends get a gold frame and their quip.
- [x] **Draft:** 15 s. Pick a hero per role from legal options, with the AI picking for the opponent. A timeout auto-picks.
- [x] **Match:** play back the event log (score, gold, event ticker), with a 5 s timer on shotcalls.
- [x] **Result:** series score, score chips (e.g. "SWEEP ×2.0"), and the leaderboard placement ("You beat 73%", "51 pts to pass X").
- [x] **Card pick:** 1 of 3 (shares the result screen, see time levers).
- [x] **Run end:** furthest stage, total score, Org XP bar animation, full leaderboard. Can't be skipped for 8 s, then goes back to Title.

**Also:**
- [x] Save the leaderboard and profiles to the user data folder (`user://` in Godot).
- [x] Add a debug overlay showing run time (debug builds; F3 toggles).

**Done when:**
- [x] A full run plays end to end (headless autoplay through every screen; see below). Fa Zhi still plays it on his Mac.
- [x] **Run time** (time model = the UI's own timings in `data/pacing.json`, checked against autoplay measurements):
  decent player: average 169 s, Grand Final runs 214 s, champion 213 s, first-match loss 48 s. Guarded by `BoothTime_GoodRunsFitTheBudget`.

**What was built:**
- `game/scenes/*.tscn` + `game/scripts/*Screen.cs`: title, username, scouting, draft, match, result (+ cards), run end.
  `GameFlow.cs` (root of `main.tscn`) owns the `RunState`, leaderboard and profiles, routes on `RunState.Phase`,
  and wraps all UI code in an error guard (an exception returns to the title instead of freezing the booth).
  `UiStyle.cs` holds every colour, font size and widget style (Phase 5 restyled there: pixel font and frames).
- **Autoplay** (`-- --autoplay [--seed S] [--runs N] [--speed X]`): bot-plays full runs through every screen's own
  button code paths, prints the measured run time next to the model's, exits 0 (or 1 on any exception). Uses its own
  `user://autoplay/` files. This is the base for Phase 6 attract mode and soak tests.
  `Godot --headless --path game --fixed-fps 60 -- --autoplay --seed 1 --runs 10`
- Core: `data/pacing.json` (`PacingConfig`), `BoothTime` (time model shared with the balance runner),
  `RunEngine.KeepComp`/`PreviousComp`, score chips (`Scoring.Chips`), `Leaderboard.Preview`, bots keep their comp after the first draft.
- 136 tests (9 new).

**Time levers applied** (from §"Time levers"; 3000-run estimate went from ~520 s to ~213 s for a champion run):
1. Playback 1.6 → **2.5** game minutes per second.
2. **Full draft only for a run's first match**; later matches show a 3 s "Keep comp?" prompt (REDRAFT opens the full draft).
3. **One shotcall per match except boss matches** (Promotion, Semifinal, Grand Final keep 2), in `stages.json`.
4. **Grand Final played as one match** (`seriesAsOneMatch: true`, `fearless: false`; the fearless code stays and is tested with a per-game final).
5. Not needed: Challengers Circuit stays.
- Plus pacing: result and card pick share one screen; intro/outro banners 1.0 s / 1.5 s; the last match goes straight to the run-end screen.

**Fa Zhi:**
- [x] Install the .NET 10 SDK and Godot 4.8 .NET.
- [ ] Play 5 runs and report the times (the debug overlay, bottom right, shows run seconds). Check `humanTimerShare` in `data/pacing.json` against reality.

**Junie task:** "Build the on-screen keyboard scene for username entry in `game/`: A–Z, 0–9, space, backspace, OK; at least 96 px keys; it calls `PlayerName.TryNormalize` and shows the error text."

## Phase 4: Depth, memes, first balance pass

**Goal:** choices matter, the game is funny, and the difficulty feels right.

**Shotcalls:**
- [x] Show the "read" on screen: gold lead, which objective is up (or the next spawn), and each comp's curve
  ("Your comp: scales LATE · Theirs: strong EARLY"), plus a one-line rule of thumb, so sharp players can call right.
- [x] Check that good calls clearly beat bad ones (target a gap of at least 12 points at Promotion and later).

**Meme content:**
- [x] **Trash-talk tweet:** before boss matches, choose "Post 'can't wait to clap them :D'?" Winning gives ×1.25 score. Losing replays the tweet in the end-of-run recap, and your mid tilts.
- [x] **Legendary cards:**
  - Cosplay Stream: squad Mentality up, and unlocks the "Pizza Delivery" skin for this username.
  - The Shotcaller Called It: next match's calls auto-resolve as good.
  - Last Seed Miracle: only at 1 life.
- [x] **Card tags and synergies:** 2 or more cards with the same tag trigger a named synergy flash.
- [x] **Caster template lines:** for kills, fights, objectives, calls and the end of a match. Use rival and legend quips. Add C9 culture lines ("you're so hot brother", "NA's hope").

**Balance targets** (balance runner, using a "decent player" policy):
- [x] First match win: about 85–90%.
- [x] Reach National Finals: about 45–55%.
- [x] Reach the Grand Final: **5–10%**.
- [x] Become champion: about 2–4%.

Tune in `data/*.json` only.

**What was built:**
- **Shotcall depth.** `ShotcallPrompt` carries the read (`OurCurve`/`TheirCurve` from `CompCurves`, gold and kill lead,
  next objective) and renders it as `Read` + `Hint`. A good call gives the calling side +3 rating for the rest of the
  match, a bad call −3 (`sim.json goodCallMomentum`/`badCallMomentum`), on top of the existing bad-call tilt.
  The balance runner's `--matches` mode now has a `read` policy (a fan who only uses the on-screen read: it agrees with
  the good call about 3 times in 4) and an **in-run** table that replays the matches decent bot runs really reached.
  In-run gap (good minus bad, 2000 matches per stage): Promotion 33, Nationals 18, Qualifiers 18, Semifinal 35, Grand Final 37 points.
  The fresh-squad table (no cards) is kept for difficulty steps; its late-stage gaps sit at the floor because fresh squads almost never win there.
- **Trash-talk tweet** (`RunEngine.CanTweet`/`PostTweet`, `SeriesState.Tweeted`): offered on `isBoss` stages before the
  series' first game. Won: `scoring.json tweetMultiplier` ×1.25 on that series (chip "CLAPPED AS PROMISED"). Lost:
  `run.json tweetLossTilt` on your Mid, and `RunState.BackfiredTweets` drives the run-end meme panel. In Godot the
  prompt replaces the boss match's intro banner (4 s, timeout = stay humble). Vs Tea One, DemonKing replies "Saw your tweet. Smiled politely."
- **Legendary meme cards** in `data/cards.json`: Cosplay Stream (+8 Mentality, unlocks the `pizza-delivery` cosmetic,
  saved in `OrgProfile.Unlocks` and shown as a badge on username entry and run end), The Shotcaller Called It
  (`AutoGoodCalls`: next match's calls resolve good without a prompt), Last Seed Miracle (`maxLives: 1`, +5 all stats, clears tilt).
- **Card tags and synergies:** every card has tags; `tagSynergies` in `cards.json` fire once per run at 2 cards
  (Hands Diff, Galaxy Brain, Brotherhood, Zen Mode, Superteam, C9 Always Finds a Way). Cards that would complete one
  flash a "+ SYNERGY" badge on the card screen; the next screen flashes "SYNERGY! NAME".
- **Caster templates:** `data/caster.json` (22 event keys × 2 lines, plus the tweet texts) read by `Caster/CasterLines`,
  which replaced `EventText`. Variants are picked from the match seed and event index. `CasterTests` check placeholders and banned names.
- **Balance** (`--runs 5000`, decent): first match 87.4%, reach National Finals 50.6%, reach Grand Final 6.6%, champion 2.9%.
  Opponent ratings 57/63/66/71/75/77/79. Estimated booth time: average 133 s, Grand Final runs 217 s, champion 216 s.
- **Pacing** (to pay for the tweet prompt): match outro 1.5 → 1.2 s, result + card timer 10 → 9 s.
- 161 tests (25 new). The balance runner also prints how often each meme feature shows up per run.

**Fa Zhi:**
- [ ] Play runs until you've seen each meme feature (tweet posted and lost, a legendary card, a synergy flash).
  Legendary cards are rare (about 3–6% of runs each). To see them quickly, copy `data/` to a folder, raise
  `"Legendary"` in `rarityWeights` (e.g. to 300) and launch with `SKYSQUAD_DATA_DIR` pointing at the copy.

**Junie task:** "Expand `data/caster.json` to at least 5 lines for each of its 22 event keys (about 110 lines), light-hearted,
Cloud9 culture welcome, no real non-Cloud9 player or org names, no Riot names. Only use each key's placeholders listed in
`CasterLines.Placeholders` (`src/SkySquad.Core/Caster/CasterLines.cs`); `CasterTests` must pass with `dotnet test "Sky Squad.slnx"`. Don't change `src/`."

## Phase 5: Pixel-art battle screen (Brave Frontier style) ✅

**Goal:** the match looks like a pixel RPG battle and reads from 3 metres away.

**Godot pixel settings** (changed while building, see "What was built"):
- [x] Pixel canvas 640×240 for the battle stage only, shown ×3 (1920×720); the rest of the UI stays crisp at 1080p.
- [x] Integer scale, texture filter Nearest, snap 2D transforms and vertices to pixel (on the battle `SubViewport`).

**Battle stage:**
- [x] Cloud9 on the left and the rival on the right, staggered, with a parallax backdrop that changes per stage (garage → LAN → arena → world stage).
- [x] **Lane kill:** the two units dash, clash, a damage number pops, the loser flashes and is knocked back.
- [x] **Team fight:** all units dash, a hit counter, "SYNC!" when synergy heroes hit together, and an "ACE!" banner.
- [x] **SKY BURST cut-in** when a good call lands: screen dims, the shotcaller's portrait slides in, giant text.

**Bottom panel:**
- [x] 5 player panels with portrait, handle, hero, a tilt bar and a burst gauge. The scoreboard sits in the centre.

**Card reveal:**
- [x] Summon-gate style, where the gate colour shows the rarity before the flip.

**Art:**
- [x] CC0/OFL only, recorded in `CREDITS.md`. Sprites are original and drawn in code (see below); the only third-party file is the OFL pixel font.
- [x] No Brave Frontier or Riot assets, and never the names "Brave Burst" or "Spark".

**Done when:**
- [x] A full run uses the pixel battle screen.
- [ ] Fa Zhi can read the score and shotcall text from about 3 m away on the target screen.

**What was built:**
- **Battle stage** (`game/scripts/battle/`): `BattleStage` renders only the battle in a 640×240 `SubViewport`
  (nearest filter, pixel snap) inside a `SubViewportContainer` with `stretch_shrink = 3`, so it fills the top 1920×720
  while the Phase 3/4 UI keeps its 1080p layout (the global `stretch/mode=viewport` from the plan would have blurred
  or broken every other screen). Text effects (damage numbers, HITS counter, SYNC!, ACE!, banners) are crisp labels on a
  layer above the stage at canvas position ×3, so they read from the queue.
- **Event animations** replay the log only: lane kills (dash, clash, spark, damage number, hit-flash, knockback, down,
  respawn; ganks bring the jungler), team fights (all dash, sparks, hit counter, SYNC! for the winner's class synergy or
  Scrim Block pair, ACE! on 5 kills; who drops comes from the sim's tilt log), objectives (Thunderbird/Leviathan appear
  and fly to the taker), towers (crack, then rubble), cores (explode at the end), winners hop and losers stay down.
  Every effect runs alongside playback and a new action replaces a running one, so `pacing.json` timing is unchanged.
- **SKY BURST** (`SkyBurstCutIn`, ~1.1 s): dim, band, the shotcaller's pixel portrait, giant text and the call. Events
  after it wait 0.55 s while the match clock keeps running, so the call's fight plays right after the cut-in.
- **Bottom third:** centre scoreboard (kills, clock, gold bar) and five `PlayerPanel`s (pixel portrait, handle, hero,
  tilt bar from `MatchSim.TiltAt`, a cosmetic burst gauge that fills with kills/fights and fires on the Sky Burst).
  Legends get a gold frame. The caster line sits on top of the stage.
- **Art:** `PixelArt` draws original chibi units in code: class silhouettes (Tank shield and helmet, Bruiser axe,
  Assassin hood and dagger, Mage hat and staff, Marksman cap and crossbow, Enchanter flower crown and wand), per-hero
  hair/accent colours, Cloud9 blue vs parody rival palettes, 1-px outline and shading; plus towers, cores, objectives,
  sparks. **Pizza Delivery** (Cosplay Stream unlock): the Cloud9 bot laner wears a yellow delivery uniform, red cap and
  a pizza box on the head, in the battle, the panel and the cut-in. Backdrops (`Backdrop`): garage, LAN hall, arena
  (crowd wave, big screen), world stage (LED wall, beams, trophy, confetti), three parallax layers.
- **Card reveal:** `SummonGate` glows grey/blue/purple/gold, then flips to the card (under 1 s, inside the card timer).
- **UI look** (`UiStyle`): Pixelify Sans (OFL) as the game font, square frames with a hard drop shadow everywhere.
- **Fix found on the way:** the match screen used to skip the events a shotcall logs (`ShotcallMade` and its fight or
  trade), so call results never showed and later caster lines were misaligned; it now reads `MatchSim.Events` directly.
- Dev tools: `-- --sprite-sheet out.png` (headless art check) and `-- --capture DIR` (windowed: screenshots of key
  moments). Core: `MatchSim.TiltAt(eventIndex, playerId)` (read-only, never affects outcomes). 162 tests.

**Fa Zhi:**
- [ ] On the booth screen, from about 3 m: can you read the score, the caster line and the shotcall buttons? Are the pixel sprites big enough?
- [ ] Play a run with the Cosplay Stream card (or a username that unlocked it) and check the Pizza Delivery bot laner.

**Junie task:** "Create `CREDITS.md` and an `AssetLicenceTests` test that fails if any file under `game/assets/` isn't listed in `CREDITS.md`."
(`CREDITS.md` now exists; the test is still Junie's. Ignore Godot's generated `*.import` files.)

## Phase 6: Hook and booth polish

**Goal:** people want to queue again, and the game survives a day at a booth.

**Juice:**
- [x] Hit-stop of 60–100 ms on kills and call results, screen shake, number count-ups.
- [x] SFX on every event, and music (made in code instead of a CC0 track, see below).

**Hook screens:**
- [x] Org XP bar with a level-up burst.
- [x] "Next unlock" teaser.
- [x] Near-miss line ("One good call from the Grand Final"), only when it's true.
- [x] Leaderboard neighbourhood and a Today's best tab.

**Attract mode:**
- [x] After 30 s idle, play demo matches plus the leaderboard, clear the username, and return to Title.

**Caster:**
- [ ] Optional LLM lines (background call, API key from an environment variable, silent fallback). Not built: first on the cut list, and the offline templates already cover every event.

**Booth hardening:**
- [x] Windows export, fullscreen.
- [x] Survives an Alt-F4 restart without losing the leaderboard.
- [x] No crash after 50 back-to-back runs (Core soak test, plus a 50-run Godot autoplay).

**Done when:**
- [ ] A Windows build runs on a Windows PC.
- [ ] 3 people who haven't seen it play it without help.
- [x] Run time is still about 3 minutes (autoplay measured = model; hit-stop never pauses the match clock).

**What was built:**
- **Juice** (`game/scripts/Juice.cs`, `BattleStage.HitStop`): hit-stop freezes only the battle stage's sprites,
  effects and text pops (their tweens are bound to them) for 70 ms on lane kills, 90 ms on fights, 100 ms on an ACE,
  120 ms on the core and the SKY BURST. The match clock keeps running, so booth pacing is unchanged. The stage shakes
  on fights, towers, cores and the SKY BURST. Kill counters punch when they change; the run score counts up with coin
  ticks on the result screen (from the score before the series) and the run-end screen; score chips, the result
  headline, leaderboard rows and the shotcall question pop in.
- **Sound** (`game/scripts/audio/`): a small chiptune synth (`Synth`) makes 23 effects at startup: click, timer
  tick (last 3 s), lane kill, fight, ACE, objective, tower, core, call prompt, good/bad call, SKY BURST, summon gate
  plus a rarity reveal (bigger for Legendary), coin, level-up, synergy, tweet, victory, defeat. Music is an original
  16-bar loop (140 bpm, I–V–vi–IV) made by the same synth, ducked under the battle. All original, so nothing to
  license and no audio files. **M** mutes. Autoplay runs muted unless `--sound`.
- **Hook screens:**
  - **Near-miss** (`Core/Run/NearMiss.cs`): at run end, the losing match is replayed (the sim is deterministic)
    with the player's calls, flipping bad calls to good. If flipping one call wins, the screen says "ONE good call
    from the Grand Final!"; if it takes all of them, "TWO good calls from…". Otherwise nothing. It shows in about
    13% of decent runs (balance runner `--runs`). Tests check that a replay with the original calls reproduces the
    loss, and that a player who made every call right is never told otherwise.
  - **Level-up burst:** the XP bar fires LEVEL UP + the new title, confetti and a fanfare once per level gained.
  - **Next unlock** (`OrgProfiles.NextUnlock`): "NEXT UNLOCK: Org Lv 4 "Promoted!" in 59 XP (one more run could do
    it!)", plus a hint about the secret Pizza Delivery skin while the name hasn't unlocked it.
  - **Today's best:** the title's leaderboard flips between ALL-TIME TOP 5 and TODAY'S BEST every 6 s (tap a tab to
    pick). Run end shows "TODAY: #2 of 14" next to the all-time rank and neighbourhood (`Leaderboard.RankOnDay`).
- **Attract mode** (`GameFlow`): 30 s with no input on the title (`pacing.json attractIdleSeconds`) plays a demo:
  a bot run is played headlessly up to a random stage, so demos show every venue and real card-built squads, and
  its next match plays on screen with the bot calling. A pulsing "DEMO | TAP ANYWHERE TO PLAY" badge; any tap goes
  straight to name entry. Nothing is recorded. After a demo the title and leaderboard show for 12 s
  (`attractTitleSeconds`), then the next demo. An abandoned name entry is cleared after 30 s (`usernameIdleSeconds`).
  Headless check: `-- --demo-check N`.
- **Booth hardening:**
  - Saves (`Core/Meta/SaveFile.cs`): write to a temp file and swap it in (as before), plus: a temp file left by a
    crash between the write and the swap is finished on the next start, and a damaged file is moved aside
    (`leaderboard.json.corrupt-…`) instead of crashing the game.
  - Soak: `BoothTests.Soak_FiftyRunsBackToBack` plays 50 runs (decent, perfect and idle players) and reloads the
    saves from disk before every run, as after an Alt-F4. A 50-run Godot autoplay passes too.
  - Windows: `game/export_presets.cfg` ("Windows Desktop", x86_64) and `tools/export-windows.sh`, which builds
    `game/builds/windows/SkySquad.exe` and a zip for the GitHub release. Exported builds start fullscreen
    (`--windowed` overrides); **F11** toggles fullscreen.
- 174 tests (12 new, in `BoothTests`).

**Fa Zhi:**
- [ ] Test on a Windows PC: unzip `SkySquad-windows.zip`, run `SkySquad.exe`. Check fullscreen, sound, touch (if the
  booth screen is a touchscreen), and that the leaderboard survives closing it with Alt-F4
  (saves: `%APPDATA%\Godot\app_userdata\Sky Squad\`).
- [ ] Run the 3-person playtest and write down where people got confused.
- [ ] Listen to the sound with headphones and speakers: is anything too loud or annoying after 10 runs? (Volumes are
  per sound in `game/scripts/audio/Sound.cs`.)
- [ ] Leave it idle for 30 s and watch a couple of demos.

**Junie task:** "Add a volume setting: on the title screen, a small speaker button cycles Sound ON / MUSIC OFF / ALL
OFF and remembers the choice in `user://settings.json`. Use `GameFlow.Instance.Sound` (`SetMuted`, and add a
`SetMusic(bool)`); don't touch `SkySquad.Core`. Run the headless autoplay check afterwards; it must exit with code 0."

## Phase 6b: Fan-service and meme pass (planned 17 Dec)

**Why:** Fa Zhi's first hands-on playtest. The title screen is bland, the draft timer cut him off halfway, the name
prompt read like "name your org" (the team is always Cloud9), and the game needs more moments fans recognise:
legends, community memes, crowd noise, a smite steal, a boss entrance and card cutscenes.

**Decisions (17 Dec, Fa Zhi; also in `CLAUDE.md` §0b):**
- Heroes keep their **original names**. They get meme personalities and catchphrases built on community-wide jokes
  (archetypes like "the rock tank that just presses R"), never a champion name, kit or look. `BannedNames` gains a
  champion-name list so tests catch slips.
- Legends appear as **original pixel chibi tributes** labelled with the gamer tag: signature colours, props and
  public bits (Sneaky's cosplay), never a drawn likeness of the real face, and no photos.
- The Grand Final boss entrance is **DemonKing** (our Tea One parody) rolling onto the stage. Never Faker's name or face.
- The title uses an **original pixel "CLOUD9" wordmark** (a cloud and the text in Cloud9 blue), not the real logo file.
- Community memes are text only ("POGGERS", "JUNGLE DIFF"…), never Twitch emote images.

**Build order** (small, safe fixes first; each step ends with the autoplay check and screenshots):

1. **Name and draft fixes**
   - [x] Username screen: "WHAT'S YOUR NAME, COACH?". Run end, results and leaderboard say "Coach NAME"; "ORG XP"
     becomes "COACH XP" and "Org Lv" becomes "Coach Lv". The team on screen is always Cloud9.
   - [x] Draft timer 15 → 20 s (Fa Zhi: 20, not 30) (`pacing.json draftTimer`), shown as a big draining bar plus seconds that turns red
     and ticks in the last 5 s. A "YOUR PICK: MID" banner says what's being picked. An **AUTO-FILL REST** button
     finishes the draft for you.
   - [x] Counter info on every hero button: "Strong vs: Mage · Weak vs: Assassin" (from `matchups.json`), and a
     green **COUNTER!** badge when the hero beats a class the opponent already picked. The counter matrix exists in
     the sim but is invisible today.
   - [x] Keep-comp prompt 3 → 5 s.
2. **Community memes and hero flavour** (text and data only)
   - [x] Each of the 14 heroes gets a nickname, a catchphrase and a meme archetype in `heroes.json`, shown on draft
     buttons and used by the caster. Researched from community jokes that aren't tied to one champion.
   - [x] League-community lines in `caster.json`: "POGGERS", "jungle diff", "1v9", "ff15? never", "the throw",
     "report jg (affectionately)", "outplayed", "hard stuck", "wombo combo". New score chips: **POGGERS** (an ace),
     **JUNGLE DIFF** (jungler MVP), **1v9** (one player carried).
   - [x] Pixel speech bubbles over units on big moments ("POG", "?", "gg", "EZ").
   - [x] `BannedNames.Champions` (all champion names) checked against every data file and caster line.
3. **Title screen**
   - [x] Pixel CLOUD9 wordmark with a drifting cloud and sparkle; "SKY SQUAD" under it.
   - [x] A line of legend chibis (Jensen, Hai, Sneaky, plus a rotating fourth) idling and hopping, with speech
     bubbles cycling their quips. Sneaky's outfit changes every few seconds (maid, pizza delivery, wizard…).
4. **Legend bursts**
   - [x] Each legend gets a burst look and a meme quote in `rosters.json` (`burstOutfit`, `burstQuote`), e.g.
     Sneaky in maid cosplay: "Ready to serve… the bot lane." Jensen: "Can't wait to clap them :D". Hai: "I'm making
     the call." Blaber: "Level 1 invade? Level 1 invade."
   - [x] When a legend's burst gauge fills, or a legend is the shotcaller on a SKY BURST, a **LEGEND BURST** cut-in
     (about 1.1 s) shows the chibi in the burst outfit with the quote. It never pauses the match clock (like SKY BURST).
5. **Crowd audio** (from National Finals on: arena and world stage venues)
   - [x] A synthesised crowd: a quiet murmur bed, cheers that swell on Cloud9 objectives (Leviathan, Thunderbird),
     team-fight wins, aces and SKY BURSTs, and an "ohhh" groan when the enemy steals one. The world stage is louder.
6. **Card cutscenes**
   - [x] After a card is picked, a 1.5 s pixel vignette (tap to skip), then the next screen. One small scene engine
     plus a scene per card (`cards.json "scene"`):
     - Team Dinner: the squad at a table, food arrives, glasses raised, "CHEERS!" (soft drinks, since a booth crowd
       includes kids).
     - VOD Review: the team on a couch, a replay on screen, the coach's laser pointer.
     - Bootcamp / Pro Bootcamp: keyboards clacking, sweat drops, an APM counter.
     - Macro Drills / Analyst Hire: a whiteboard with arrows.
     - Sports Psych: meditation and a zen glow.
     - Scrim Block: two players high-fiving.
     - Roster Swap / Star Signing: the door opens and the new player walks in.
     - Cosplay Stream: Sneaky's chibi in costume, chat hearts.
     - The Shotcaller Called It: a galaxy-brain glow.
     - Last Seed Miracle: rays of light.
7. **Grand Final entrance**
   - [x] Before the Grand Final (before the tweet prompt): the world stage lights drop, a spotlight, DemonKing rolls
     onto the stage, and the banner "THE UNKILLABLE DEMON KING" with a crowd roar. About 3.5 s, tap to skip.
8. **Smite steal mini-game** (the only change to game rules; Core + tests + balance)
   - [x] From National Finals on, when the Leviathan is contested, one shotcall becomes a **SMITE DUEL**: a ring
     with a highlighted segment and a spinning needle. Press SPACE or tap to stop it; land in the segment and Cloud9
     takes the Leviathan.
   - [x] Leviathan buff (the sim already has one) shown as "EMPOWERED MINIONS · FASTER RECALL · BONUS POWER",
     plus a "SMITE STEAL!" banner and a crowd roar.
   - [x] Fairness: the segment is wider with a high-Mechanics jungler, the needle is faster on later stages, and a
     timeout is a miss.
   - [x] Determinism: the sim gets the hit or miss as a player input, exactly like a shotcall answer. Bots hit with a
     seeded chance. Replays, autoplay and the near-miss line keep working.
   - [x] Re-run the balance targets.

**Booth time** (each item goes into `pacing.json` and the `BoothTime` model, so the balance runner keeps reporting
honest numbers):

| Change | Average run | Grand Final run |
| --- | --- | --- |
| Draft 15 → 20 s (first match only) and keep-comp 3 → 5 s | +7 s | +12 s |
| Card cutscenes, 1.5 s each (skippable) | +4 s | +9 s |
| DemonKing entrance | – | +3.5 s |
| Legend bursts, crowd, memes | 0 (no pauses) | 0 |
| Smite duel (replaces a shotcall) | about 0 | about 0 |
| **Estimate** | **about 150 s** | **about 250 s** |

Average runs stay inside the budget. Grand Final runs (about 6% of runs) go about 30 s over the 3.5-minute
ceiling. That's acceptable for a booth's showcase moments. If not, the next lever is dropping Challengers Circuit.

**Done when:**
- Autoplay and the attract-mode check pass. Screenshots of every new moment have been checked.
- Tests: the banned-names guard covers champion names, smite input determinism and pacing; balance targets still hold.
- Fa Zhi plays a run and the draft no longer cuts him off.

**What was built** (all 8 steps, 17 Dec):
- **Coach and draft:** "WHAT'S YOUR NAME, COACH?"; Coach XP / Coach Lv everywhere. Draft 20 s with a draining bar
  (red and ticking in the last 5 s), a "YOUR PICK 2/5: MID for …" banner, hero buttons with nickname, class, curve,
  what they beat and lose to, COUNTER! / RISKY / SYNERGY badges and a ★ best pick (`Core/Draft/DraftHints.cs`, the
  same numbers the sim and draft AI use), and AUTO-FILL REST. Keep-comp prompt 5 s.
- **Game numbers (Fa Zhi's extra request):** GAME N on the draft, match and result screens; the keep-comp prompt
  explains itself: "GAME 1 DONE: You beat X 1-0!", "UP NEXT: GAME 2 · stage vs Y", and why the heroes carry over.
- **Memes:** hero nicknames and catchphrases (`heroes.json`), League-community caster lines (POGGERS, jungle diff,
  1v9, ff15, the throw), chat bubbles over units (EZ, ?, POG, ff15?), JUNGLE DIFF / POGGERS ribbons, and meme chips on
  the result screen (POGGERS, JUNGLE DIFF, 1v9; flavour only, no points). `BannedNames.Champions` (every champion
  name) is checked against all data and game scripts.
- **Title:** an original pixel cloud + CLOUD9 wordmark, SKY SQUAD in gold, and legend chibi tributes (Jensen with a
  headset, Hai as captain, Sneaky cycling maid / cat / wizard / pizza cosplay, and a rotating guest: Meteos the
  farmer, Svenskeren the viking, LemonNation the professor…) hopping with speech bubbles of their quips.
- **Legend bursts:** each legend has an outfit and a burst quote (`rosters.json`); a full burst gauge, or a legend
  shotcaller's SKY BURST, cuts in with the costume chibi: "SNEAKY: 'Ready to serve... the bot lane.'"
- **Crowd:** a synthesised murmur bed plus cheers, a roar (Leviathan, aces, the win) and an "ohhh" groan, from
  National Finals on, louder at the arena and the world stage.
- **Card cutscenes:** 9 pixel scenes, two frames each (Team Dinner with soft-drink CHEERS!, VOD Review, Bootcamp,
  Sports Psych, Scrim Block high-five, New Signing through the door, Cosplay Stream, Galaxy Brain, Last Seed
  Miracle), 1.6 s, tap to skip. Dev check: `-- --scene-sheet out.png`.
- **Grand Final entrance:** lights down, a spotlight, Tea One's mid somersaults onto the stage, "THE UNKILLABLE DEMON
  KING", a crowd roar; 3.5 s, tap to skip (`RunEngine.HasBossIntro`).
- **SMITE DUEL:** from National Finals on, the last call of a match waits for the Leviathan's first spawn; choosing
  CONTEST opens the ring. A hit steals the Leviathan before the fight (+2 momentum on top of the buff, shown as
  EMPOWERED MINIONS · FASTER RECALL · BONUS POWER); a miss is exactly a normal contest. The hit/miss is a player input
  recorded as a `SmiteDuel` event, so replays, autoplay and the near-miss line stay deterministic. Bots land 45%
  (decent) / 75% (good). About a third of runs meet it.
- **Booth safety found on the way:** a rude test name had reached the booth leaderboard; the name filter is wider
  (with tests for names that only look close, like SKYSQUAD and CUMULUS) and names already saved are shown as
  "[hidden]".
- **Balance** (`--runs 3000`, decent): first match 87%, National Finals 50%, Grand Final 6.9%, champion 3.3%.
  Booth time: average 149 s, Grand Final and champion runs about 250 s (accepted in this plan). 194 tests.

**Choices matter (Fa Zhi asked "does any of it matter?", 17 Dec).** Measured first, then fixed:
- *Before:* letting a shotcall time out was almost as good as answering well (Promotion Match: 58% vs 63%; wrong
  calls 31%), because a Shotcaller-trait player always picked right on a timeout. Team Dinner, Bootcamp, Macro Drills
  and VOD Review were within a point or two of each other (47–49% next-match wins), and VOD Review was the weakest
  card: after the first match you keep your comp, so its hint went unused.
- *Fix 1:* a timeout is now always a coin flip (the Shotcaller trait keeps its +3 fight bonus); the prompt says
  "No answer = a coin flip!". Promotion Match now: right 65%, timeout 49%, wrong 32%. This overrides brief §5.4.
- *Fix 2:* VOD Review also preps the squad (+2 power next match, `run.json vodReviewEdge`, shown on the match bar),
  and the keep-comp prompt shows their whole planned comp lane by lane against yours (you counter / they counter /
  even), so REDRAFT is an informed choice.
- *Fix 3:* the common cards got distinct jobs: Bootcamp / Macro Drills +8 to one player and +2 to the rest
  (`splashAmount`), Pro Bootcamp +10/+3, Team Dinner +4 Teamwork and halves tilt (`tiltRelief`), Sports Psych
  still clears all tilt.
- *After* (next-match win rate, same 3,824 card moments): commons 50–56%, rares 55–57%, epics 52–61% (Star
  Signing top). Balance (`--runs 5000`, decent): first match 87%, National Finals 52%, Grand Final 8.2%,
  champion 4.0%. An idle player now reaches National Finals 38% of the time (was 47%). 199 tests.

### Mini-games (OUTPLAY, SKILLSHOT)

Fa Zhi asked for two mini-games that interrupt a match, and for all mini-games to get harder against better opponents.
- **OUTPLAY:** one of our laners duels theirs. Type the Q/W/E/R combo (keys or four big touch buttons) before the bar
  drains. Win: our laner gets the kill and momentum. A wrong key or the timeout: their laner gets the kill.
- **SKILLSHOT:** our caster stands at the bottom of a play area and the enemy dodges around the top. One cast: click or
  tap a spot (SPACE casts at the mouse). Hit: a pick-off kill and momentum. Miss or no cast: a little tilt.
- **Harder against better opponents** (`MinigameRules.Difficulty(opponentRating)`, 0 at the Amateur Open, about 0.96
  in the Grand Final): the combo grows from 3 to 6 keys and its timer shrinks from 3.4 s to 2.4 s; the target gets
  faster (260 to 700 px/s) and smaller (radius 72 to 43 px). The **SMITE DUEL** now scales the same way: narrower gold
  zone, faster needle, and bots land fewer smites (a mechanical jungler still widens the zone).
- **When:** random (`run.json minigameChance` 0.3, a second one 0.1), and a match after a match with none always gets
  one, so a player gets a chance at least every two matches. They happen between minutes 6 and 14, before any match
  can end, so a scheduled one is always played (a stomp ending earlier is the only exception; the test allows 1 in 200).
  The smite duel stays tied to contesting the Leviathan.
- **Deterministic:** the result is a player input logged as a `MinigamePlayed` event, then a `LaneKill`. Replays and the
  near-miss line keep the original results. Autoplay and demos play them with `RunBot.Player` (decent: 80% at
  difficulty 0, 35 points less at difficulty 1).
- **Measured:** over 1,468 matches a decent player really reaches that have a mini-game, winning every mini-game vs
  losing every one changes the win rate by 21 points (`MinigameTests`, target 20). Momentum: `sim.json`
  outplay/skillshot +4.5, failed outplay -2.5, missed skillshot +0.1 tilt.
- **Balance** (`--runs 5000`, decent): first match 89%, National Finals 54%, Grand Final 8.1%, champion 3.5%
  (opponent ratings +1 from the Circuit on, Grand Final 79 to 81). About 0.6 mini-games per match; 91% of runs see one.
- **Booth time:** average 162 s; Grand Final and champion runs about 266 s. The cap for those runs went from 255 to
  270 s, because the guarantee alone adds about one mini-game every two matches (about 3 s each). Timers:
  outplay 3.4 s (less against better opponents), skillshot 3.2 s, result banner 0.7 s. 208 tests.
- **Demo footage:** the balance changed, so seed 450 in `tools/record-demo.sh` may no longer be a champion run.

**Fa Zhi:**
- [ ] Play a run: is 20 s enough for the draft with the hints? Do you understand the keep-comp prompt now?
- [ ] Listen to the crowd at National Finals and the world stage (volumes: `SetCrowd` and `CrowdDb` in `Sound.cs`).
- [ ] Try the smite duel by hand: is the gold zone too small or the needle too fast? (`SmiteSegmentDegrees` and
  `SmiteNeedleSpeed` in `src/SkySquad.Core/Sim/Minigames.cs`.)
- [ ] Try OUTPLAY and SKILLSHOT by hand, on the keyboard and on the touch screen. Is a 6-key combo in 2.4 s fair in
  the Grand Final? Is the target too fast? (`MinigameRules` in `Minigames.cs`; timers in `data/pacing.json`.)
- [ ] Re-record the demo footage (`tools/record-demo.sh`): after the progression-curve rebalance the champion seed is
  1492 (3 tweets posted, Pizza Delivery); seed 15 still loses the Grand Final after the tweet.

**Junie task:** "Write the 14 hero catchphrases and meme archetypes in `data/heroes.json` (`nickname`,
`catchphrase`). Light-hearted MOBA-community humour, no champion names (the `BannedNames.Champions` test must
pass), no real non-Cloud9 players."

### Progression curve and music (17 Dec, Fa Zhi's second playtest)

Fa Zhi felt stuck at National Finals and wanted to meet the stronger opponents sooner. He asked for short, easy first
games with only 1 or 2 decisions, then longer and more intense games later (more calls, more mini-games), and tenser
music as the run goes on.

**What changed** (all per stage in `data/stages.json`, no stage ids in code):

| Stage | Opponent | Shotcalls | Mini-games (chance / extra / max) | Smite duel | Playback speed | Music |
| --- | --- | --- | --- | --- | --- | --- |
| Amateur Open | 57 → 54 | 1 | none | no | ×1.6 | chill |
| Challengers Circuit | 64 → 60 | 1 | none | no | ×1.5 | chill |
| Promotion Match | 67 → 64 | 2 → 1 | 0.5 / – / 1 (always 1 in practice: the guarantee) | no | ×1.25 | chill |
| National Finals | 72 → 70 | 1 → 2 | 0.5 / 0.15 / 2 | yes | ×1.0 | tense |
| GC Qualifiers | 76 → 75 | 1 → 2 | 0.6 / 0.3 / 2 | yes | ×1.0 | tense |
| GC Semifinal | 78 | 2 → 3 | 0.8 / 0.4 / 2 | yes | ×0.85 | final |
| GC Grand Final | 81 → 83 | 2 → 3 | 1.0 / 0.5 / 3 | yes | ×0.8 | final |

- **Mini-games per stage.** `minigameChance`, `extraMinigameChance` and `maxMinigames` replace `run.json`'s global
  `minigameChance` / `secondMinigameChance`. The every-two-matches guarantee now applies only at stages that have
  mini-games, so the first three matches stay calm and the Promotion Match introduces them. The window stays minutes
  6–14 and now also keeps one minute clear either side of each call minute.
- **Shotcall minutes** `sim.json` [16, 20] → [12, 16, 20]. A stage with N calls uses the first N; at smite stages the
  last call still waits for the Leviathan (minute 20), so 2-call stages call at 12 and 20, 3-call stages at 12, 16 and 20.
- **Playback speed** (`playbackSpeed`, on top of `pacing.json minutesPerSecond`): `BoothTime.MinutesPerSecond(pacing, stage)`
  is used by both the match screen and the booth-time model (`BotRunStats.PlaybackSeconds`). It never changes an
  outcome (`RunEngineTests.PlaybackSpeed_NeverChangesOutcomes`).
- **Music** (`music`: chill | tense | final). The chill loop stays for the title, username, scouting and the first three
  stages. Two new original loops made with `Synth`: **tense** (152 bpm, A minor, Am–F–Dm–E, sixteenth bass, kick on
  every beat, rising arpeggios, a snare build every 4 bars) from National Finals, and **final** (170 bpm, E minor,
  Em–C–D–B, high lead, constant arpeggio, crash and snare roll every 4 bars) for the Semifinal and Grand Final.
  `GameFlow.ShowScreen` picks the stage's loop; two players crossfade in 0.8 s; `Duck` and M still work; loops are
  built on first use. `--music-dump DIR` writes all three as WAV files for a listen check.

**New balance targets** (decent bot): first match 90–95%, reach National Finals 65–75%, reach GC Qualifiers 45–55%,
reach the Grand Final 12–18%, champion 4–7%. Good calls still beat bad calls by at least 12 points from the Promotion
Match on.

Measured (`--runs 5000`, base seed 1):

| Reached | decent | timeout (idle) | good |
| --- | --- | --- | --- |
| Challengers Circuit (won the first match) | 92.3% | 90.2% | 94.6% |
| Promotion Match | 83.9% | 77.4% | 88.8% |
| National Finals | 72.5% | 52.4% | 81.3% |
| GC Qualifiers | 51.8% | 23.0% | 66.4% |
| GC Semifinal | 29.0% | 6.7% | 44.7% |
| GC Grand Final | 14.6% | 1.6% | 28.7% |
| Champion | 6.4% | 0.4% | 16.2% |

In-run call gap (good minus bad, `--matches 2000`): Promotion 23, Nationals 32, Qualifiers 26, Semifinal 37, Grand
Final 27 points. An idle player wins the (easy) first match almost as often as a decent one, but falls far behind
from the Promotion Match on.

**Booth time** (decent, estimated): average 174 s (budget 180 s). By where the run ended: out at the Amateur Open
47 s (was 52 s), Circuit 92 s, Promotion 125 s, National Finals 161 s, Qualifiers 196 s, Semifinal 221 s, Grand Final
263 s; champion 262 s. The cap for Grand Final and champion runs goes from 270 to 300 s (Fa Zhi wants the late stages
longer). Deep runs barely got longer overall, because the faster early stages pay for the extra late calls and
mini-games; the late matches themselves are longer and busier. Autoplay's measured times match the model within
about 10 s.

**Tests:** 211 (was 208): progression shape (early stages have fewer decisions and faster playback, the busiest stage
has enough call minutes, music values valid), playback speed never changes outcomes, booth time uses each stage's
speed, later stages get more mini-games, the guarantee only where mini-games are on, first-stage exits under 60 s.

**Demo seeds:** seed 450 still wins but now posts only 1 of 3 tweets. A scan of seeds 1–1,900 (`--autoplay --runs N
--user C9FAN`) found **1492**: champion, 3 tweets posted, Cosplay Stream → Pizza Delivery, about 259 s. Seed 15 is still
a Grand Final loss after 3 tweets (about 270 s). Both verified alone; `tools/record-demo.sh` defaults to 1492.

**Fa Zhi:**
- [ ] Listen to the three loops (`<Godot> --headless --path game -- --music-dump /tmp/music`) and in a run: is the
  switch at National Finals and at the Semifinal noticeable but not jarring? Is the final loop too busy?
- [ ] Play a run: do the first three matches feel quick? Are 3 calls plus mini-games in the Grand Final too much?

## Phase 7: Freeze, video, submission (4 Jan, then buffer)

- [ ] Feature freeze: from here, only bug fixes. (The game is feature-complete for the brief now; the only open
  feature is the optional LLM caster.)
- [ ] Demo video, up to 3 min, public on YouTube: start → username → scout → draft → match with a shotcall and SKY BURST → card → run end with leaderboard. Show Rider and agents briefly.
  - [x] Shot list and voice-over: `docs/VIDEO.md`.
  - [x] Game footage recorded deterministically: `tools/record-demo.sh` (champion run, heartbreak run, attract mode).
  - [ ] **[Fa Zhi]** Rider footage, voice-over, edit, upload.
- [ ] Devpost text built from `JETBRAINS_USAGE.md` and `docs/DESIGN.md`.
  - [x] Draft: `docs/DEVPOST.md`.
  - [ ] **[Fa Zhi]** Fill the marked gaps (Rider moments, Junie, playtest notes, links) and paste into Devpost.
- [ ] Public GitHub repo, MIT licence, README setup steps checked on a clean machine. Windows build attached as a release.
  - [x] MIT licence; README quick start checked on a fresh clone (macOS with the SDKs installed): tests, balance runner, Godot import and autoplay all pass.
  - [x] Public repo: https://github.com/changfazhi/sky-squad (17 Dec).
  - [x] Windows build attached as pre-release v0.7.2 (single-file exe + zip; replaces v0.6.0 to v0.7.1): https://github.com/changfazhi/sky-squad/releases/tag/v0.7.2 (untested on Windows; re-export and publish a final release after the Windows test).
  - [ ] **[Fa Zhi]** Check the README on a machine without the SDKs (ideally the Windows booth PC).
- [ ] `JETBRAINS_USAGE.md` complete, with Rider, Claude Agent and Junie entries for every phase.
  - [ ] **[Fa Zhi]** Rider rows are still placeholders, and no Junie task has been done yet. Both matter for judging.
- [ ] 12 Jan: final check and submit before 11:00 PST.

**What was built:**
- `tools/record-demo.sh [champion|heartbreak SEED|attract]`: Godot Movie Maker footage at 1920×1080/60 fps with
  sound. It first fills the autoplay leaderboard with 30 bot runs under fictional booth names, so the board looks
  lived-in. Seeds were picked by scanning 600 autoplay runs: seed 450 is a champion run with three tweets that pay
  off, three tag synergies and the Pizza Delivery unlock; seed 15 loses the Grand Final after the tweet.
- Autoplay options for recording: `--user A,B,C` (names per run), `--keep-saves`, `--clean` (no debug overlay).
- `docs/DEVPOST.md` (submission draft) and `docs/VIDEO.md` (shot list).

---

## Time levers (if a run is too long)

Apply in this order until a good run is about 3 minutes (Phase 3 applied 1–4, see above):
1. ✅ Speed up playback: 1.6 → 2.5 game minutes per second.
2. ✅ Full draft once per run, then a "keep comp" prompt.
3. ✅ One shotcall per match, except boss matches.
4. ✅ Play the Grand Final as one match, like the other series.
5. Drop the Challengers Circuit stage (not applied).

## Cut list (if behind schedule)

Cut in this order: QR replay → LLM caster (keep templates) → card synergy tags → second shotcall → extra rival variety → parallax backdrops.

**Never cut:** username → scout → draft → match with shotcalls → cards → score → leaderboard → pixel battle screen.
