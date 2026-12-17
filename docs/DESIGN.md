# Sky Squad: design notes (17 Dec 2026)

Research and decisions behind the look, the "hook", scoring and tone. `CLAUDE.md` is the brief; this file explains the why.

## 1. Look: pixel RPG in the style of Brave Frontier

**What makes Brave Frontier look like Brave Frontier** (not just "pixel art"):
- **Side-view battle.** Your squad stands in a staggered formation on the left, the enemy on the right.
- **Large detailed sprites with smooth motion.** Sprites are about 140–180 px tall, animated as cut-out parts, so there are many frames.
- **Melee units dash across, hit and dash back.**
- **Big effects.** A hit counter, huge damage numbers, "SPARK" when two hits land on the same frame, and a **Brave Burst** where the screen dims, a name banner appears, and a big additive glow effect plays.
- **Rarity everywhere.** Stars and colour-coded frames, plus a summon gate whose colour reveals the rarity.

Sources: [Spriters Resource](https://www.spriters-resource.com/mobile/bravefrontier/), [BF wiki: Spark](https://bravefrontierglobal.fandom.com/wiki/Spark), [Brave Burst](https://bravefrontierglobal.fandom.com/wiki/Unit_Brave_Bursts), [BFFrameAnimator](https://github.com/BluuArc/BFFrameAnimator).

**How we adapt it to a 1920×1080 booth screen.** Brave Frontier is portrait; the booth screen is landscape.

- **Top two-thirds: battle stage.**
  - The Cloud9 squad stands on the left and the opponents on the right, as pixel chibis with simple parallax backdrops (arena, LAN hall, world-championship stage).
  - Lane kills: the two laners dash, clash, a damage number pops, and the loser flashes and is knocked back.
  - Team fights: everyone dashes, with a hit counter, and "SYNC!" plays when synergy heroes hit together (our Spark).
  - Shotcalls: when the right call lands, a **SKY BURST** cut-in plays: screen dim, the shotcaller's portrait slides in, and the call's name appears in giant letters (our Brave Burst).
- **Bottom third: five player panels.** Each shows a portrait, handle, hero, a tilt or morale bar and a Burst gauge. The scoreboard sits in the centre.
- **Between matches:**
  - Upgrade cards are revealed like a summon gate: the gate colour shows the rarity before the card flips.
  - Scouting looks like a unit list with star rarity.
- **Sprite size.** About 48–64 px characters on a 640×360 canvas, scaled ×3 to 1080p.
- **Naming.** We never use Brave Frontier's names ("Brave Burst", "Spark"), art, or UI.

**Engine: stay on Godot 4.8 .NET.** It handles pixel art well: integer scaling, nearest-neighbour filtering, pixel snapping, AnimatedSprite2D/AnimationPlayer for parts-based animation, CPUParticles2D for effects, and a one-line hit-flash shader. It also plugs straight into our C# core.
- **Unity 2D** would work, but switching costs days and gains nothing.
- **GameMaker** would mean rewriting the C# core in GML.

Pixel setup (as built in Phase 5):
- Only the battle stage is low-res: a 640×240 `SubViewport` (texture filter Nearest, snap 2D transforms and vertices
  to pixel) inside a `SubViewportContainer` with `stretch_shrink = 3`, filling the top 1920×720.
- The rest of the UI stays at 1080p (`stretch/mode=canvas_items`), with a pixel font and square pixel frames, so text
  stays sharp and the earlier screens keep their layouts. A global `stretch/mode=viewport` at 640×360 (the original
  plan) would have forced every screen to be redesigned at 1/3 resolution.
- Text effects over the battle (damage numbers, SYNC!, ACE!) are crisp labels placed at canvas position ×3.
- Source for the settings: [GDQuest pixel art setup](https://www.gdquest.com/library/pixel_art_setup_godot4/).

**Art as built (Phase 5):** sprites, props and backdrops are original pixel art drawn in code
(`game/scripts/battle/PixelArt.cs`, `Backdrop.cs`): class silhouettes, per-hero colours, team palettes, a 1-px outline
and shading. That needs no licence checks and keeps the public repo clean; hand-drawn sprites can replace them later
without changing the battle code. The only third-party asset is the Pixelify Sans font (OFL). See `CREDITS.md`.

**Art pipeline (original plan, still valid for hand-drawn replacements):**
- **Editor:** Pixelorama (free, MIT, itself built in Godot).
- **Placeholders and UI:** CC0 packs, which can be committed to the public repo:
  - [Kenney Pixel UI Pack](https://kenney.nl/assets/pixel-ui-pack)
  - [Ninja Adventure](https://pixel-boy.itch.io/ninja-adventure-asset-pack): characters, UI, font, SFX
  - [PVFX Foundry](https://nerijs.itch.io/pvfx-foundry): burst and hit effects
- **Avoid:** packs whose licence forbids redistributing the raw files. They can't go in a public repo.
- **Never use:** ripped Brave Frontier or League sprites.

## 2. The hook: why people want to queue again

Research summary. Sources are at the end of each line.

| Principle | Mechanic in Sky Squad |
| --- | --- |
| **Every run counts** (Hades: "every run counts"; Rogue Legacy) | Every run earns **Org XP** for your username, even a first-match loss. The Org Level title goes up from "Garage Team" to "Beyond the Clouds". ([Tom's Guide](https://www.tomsguide.com/features/hades-exclusive-interview-supergiant)) |
| **Endowed progress**: a bar that's already started gets finished (Nunes & Drèze 2006: 34% vs 19% completion) | New names start at **20% of level 1**, labelled "Welcome bonus". Tuned so a decent first run levels up. ([paper](https://www.researchgate.net/publication/23547282_The_Endowed_Progress_Effect_How_Artificial_Advancement_Increases_Effort)) |
| **Goal gradient**: people speed up near a goal (Kivetz 2006) | Results screen: "**312 pts to pass FAZHI**" and "Next unlock at Org Lv 3: 80/100 XP". ([paper](https://business.columbia.edu/faculty/research/goal-gradient-hypothesis-resurrected-purchase-acceleration-illusionary-goal)) |
| **Near-miss**: only works when the player's own choice caused it (Clark et al. 2009) | On a loss: "Lost 2-3. One good call from the Grand Final." It's tied to real shotcalls. We never fake a near-miss by rigging the sim. ([ScienceDaily](https://www.sciencedaily.com/releases/2009/02/090211122130.htm)) |
| **Variable rewards and rarity** | Card rarity: grey (common), blue (rare), purple (epic), gold (legendary), with a summon-gate reveal. Legendary cards are meme cards (§4). |
| **Synergy discovery** (Balatro: set up, fire, hope it's enough) | Cards have tags. Two or more cards with the same tag trigger a named synergy flash, and the team power number counts up on screen. ([GamesRadar](https://www.gamesradar.com/exploring-balatros-hype-its-ingenious-twists-on-poker-and-its-mysterious-creator/)) |
| **Power fantasy** (Vampire Survivors) | The squad's power visibly doubles from the first match to the Grand Final. |
| **Juice** (Jonasson & Purho, GDC 2012; Nijman, "The Art of Screenshake") | Hit-stop of 60–100 ms on kills and call results, screen shake, big numbers, an "ACE!" banner, sound on everything. ([GDC Vault](https://www.gdcvault.com/play/1016487/juice-it-or-lose)) |
| **Social comparison**: feels good at the top and in the middle, bad at the bottom (CHI 2017) | After every run, show the top 5 **plus your neighbourhood** (2 above, 2 below), "You beat 73% of players", and a **Today's best** board so late visitors can still top a board. ([paper](https://www.researchgate.net/publication/316651227_Designing_Leaderboards_for_Gamification_Perceived_Differences_Based_on_User_Ranking_Application_Domain_and_Personality_Traits)) |
| **Attract mode** | When idle, play a demo match plus the leaderboard. After 30 s idle, reset and clear the name. ([Kitfox](https://medium.com/kitfox-games/game-demos-convention-build-guidelines-e7ea97367716)) |

**Booth tension: hooked vs hogging.**
- The hackathon's mini-game guidance says a session should be quick, "ideally under 3 minutes". Arcade cabinets aim for 2–4 minutes a credit.
- So the hook works **between** runs, not by stretching one run. Short, punchy runs ending on a "so close" results screen with an XP bar make people **re-queue and bring friends**. The queue itself becomes spectators watching the battle screen.
- Practical rules:
  - Losing a knockout series ends the run.
  - Lives are limited.
  - The results screen can't be skipped for 8 s, which is the natural moment to hand over the controller.
- Sources: [Bootdisk Revolution](https://www.bootdiskrevolution.com/NEW_BLOG/making-a-demo/), [Raw Thrills default game time](https://www.wilcoxarcade.com/single-post/aliens-armageddon-arcade-review).

**Lines we don't cross.**
- No faked near-misses and no rigged outcomes.
- No "recruit a friend" or "give your email" to get progress.
- Nothing monetised.
- These are the dark patterns named by Zagal et al. ([FDG 2013](http://www.fdg2013.org/program/papers/paper06_zagal_etal.pdf)).

## 3. Score

Implemented in `src/SkySquad.Core/Meta/Scoring.cs`; tuning lives in `data/scoring.json`.

- **Stage points** grow the further you get: 100, 200, 400, 700, 1000, 1500, 2500.
- **Margin multiplier** for a won series:
  - Each game you could have dropped but didn't adds ×0.5.
  - **Bo5 3-0 = ×2.0, 3-1 = ×1.5, 3-2 = ×1.0. Bo3 2-0 = ×1.5. Bo1 = ×1.0.**
- **Style points:**
  - +10 per kill of margin in a won game.
  - +75 per good shotcall. These still count in a lost series.
- **Trophy bonus:** +3000 for winning the Grand Final.
- **Ranking:** score first; a faster run breaks ties.
- The results screen shows each part as a stacking chip (for example "SWEEP ×2.0" and "BIG BRAIN CALLS +150"), so players see *why* they scored.

## 4. Tone and memes (light-hearted)

Two memes so far have been checked against sources:
- **Sneaky's cosplay.** It started as a stream joke about a maid outfit in 2016. Pizza Delivery Sivir followed in April 2018. Sneaky is proud of it, and Cloud9 replies "you're so hot brother".
  - Sources: [Newsweek](https://www.newsweek.com/sneaky-cosplay-cloud9-pizza-sivir-lol-league-legends-twitch-960248), [Know Your Meme](https://knowyourmeme.com/memes/people/sneaky).
- **Jensen: "cant wait to clap faker :D"** (10 Sep 2016). He was then solo-killed and finished laning 4 deaths down. Jensen plays along with it himself ("SURELY today is the day").
  - Sources: [tweet](https://x.com/c9jensen/status/774674112832737280), [Rift Herald](https://www.riftherald.com/lol-worlds/2016/9/30/13127958/jensen-faker-worlds-solo-kill).

Names: real Cloud9 alumni and parody rivals (decided; see `data/rosters.json`). Proposed meme mechanics follow. The cosplay memes reference League champions, so we use our own heroes, e.g. "Pizza Delivery Petalwind".

- **Trash-talk tweet** (pre-match, boss stages): "Post 'can't wait to clap them :D'?"
  - **Yes:** ×1.25 score if you win.
  - **Lose:** the caster replays your tweet, your mid gets tilted, and the meme screen shows.
  - This is a risk/reward choice that is also the joke.
- **Legendary card: Cosplay Stream.** Whole-squad Mentality up. It also unlocks the "Pizza Delivery" skin for that username, as a cosmetic that persists across runs.
- **Legendary card: The Shotcaller Called It.** Your next match's calls auto-resolve as good calls.
- **Comeback card: Last Seed Miracle.** Only offered at 1 life left: big boost ("from last place to the world semis").
- **Caster lines:** "you're so hot brother" when your support lands a Sky Burst, plus "NA's hope" and "C9 always finds a way" style lines.

## 5. Stage path (implemented in `data/stages.json`)

| # | Stage | Format | Loss |
| --- | --- | --- | --- |
| 0 | Solo Queue Scouting | pick 5 | — |
| 1 | Amateur Open | Bo1 | run ends |
| 2 | Challengers Circuit | Bo1 | −1 life |
| 3 | Promotion Match (boss) | Bo1 | −1 life |
| 4 | National Finals | Bo3 | −1 life |
| 5 | Global Championship: Qualifiers | Bo3 | −1 life |
| 6 | Global Championship: Semifinal (boss) | Bo5 | run ends |
| 7 | Global Championship: Grand Final (boss) | Bo5 (one match decides it, Phase 3 time lever) | run ends; win = trophy |

The Swiss stage was dropped. It was the biggest run-length problem, and the new path is the one you described.
