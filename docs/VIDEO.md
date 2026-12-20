# Demo video plan (2:50, public on YouTube)

The roadmap asks for: start → username → scout → draft → match with a shotcall and SKY BURST → card → run end with
the leaderboard, plus Rider and agent footage. All the game footage is recorded for you, deterministically, as short
per-feature clips. Fa Zhi records the voice-over; an editor cuts the clips to it.

## Making the clips

```bash
tools/record-clips.sh              # records 4 runs and cuts 13 clips (about 20 minutes)
tools/record-clips.sh --cut-only   # re-cut from the existing recordings
tools/record-clips.sh heartbreak   # re-record one run (showcase, heartbreak, comeback or attract), then re-cut
```

Output: `game/builds/video/clips/NN-name.avi` (lossless MJPEG + PCM, straight from Godot) and `NN-name.mp4` (H.264 +
AAC, small). All 1920×1080, 60 fps, real speed, with game sound, no debug overlay and no mouse cursor (the bot clicks
through the real UI). Needs ffmpeg (`brew install ffmpeg`). The source recordings stay in `game/builds/video/raw/`.

How it works: Godot's Movie Maker records four bot-played runs, which are the same every time (seed + bot):

- `raw/showcase.avi` is seed **1507**, a champion run that has every mini-game, a Team Dinner card and two Cloud9
  legends in scouting. It's started with `--showcase`, so the bot waits on the title and taps three legend chibis first.
- `raw/heartbreak.avi` is seed **46**, a Grand Final loss to Tea One after a trash-talk tweet.
- `raw/comeback.avi` is seed **92**: 36 s on the title (`--title-seconds 36`, a legend tapped every few seconds), a lost
  life at National Finals, then a run all the way to the trophy.
- `raw/attract.avi` is attract mode: the idle title, then one demo match.

The game runs with `--clip-log`, which prints `[clip] <moment> f=<frame> t=<seconds>` at key moments (shotcall,
chance card, mini-game results, card scene, tweet prompt and post, lost life, boss intro, run end…). Movie Maker writes exactly one frame per game frame,
so the script cuts at exact times. Godot runs with its own HOME (`game/builds/video/home`), so the booth leaderboard on
this Mac is never touched. The leaderboard in the footage comes from 30 bot runs with made-up names.

## The clips

| File | Length | What's on screen | Starts / ends |
| --- | --- | --- | --- |
| `01-title` | 15.0 s | Title screen: CLOUD9 wordmark, SKY SQUAD logo, leaderboard flipping ALL-TIME / TODAY'S BEST, legend chibis hopping and chatting. Jensen (4.5 s), Sneaky (8 s) and Hai (11.5 s) get tapped: jump, spin, "!", their own line. | Starts on the title; ends as TAP TO PLAY opens name entry. |
| `01-title-long` | 36.0 s | The same idle title for a longer opening: chibis chatting, Sneaky's costumes and the guest legend rotating, seven taps (Jensen, Sneaky, Hai, LemonNation, Jensen, Sneaky, Hai). Seed 92. | Starts on the title; ends as TAP TO PLAY opens name entry. |
| `02-setup` | 30.9 s | Name entry (C9FAN typed, OK), scouting with two gold **C9 LEGEND** cards (Sneaky, Perkz) and the timer, then the draft: "YOUR PICK 1/5", COUNTER! hints, the timer bar, both teams filling in. | Starts on name entry; ends 1.5 s into the first match (the VS banner). |
| `03-shotcall` | 11.5 s | Match 1 vs Paper Tigers GG in the garage: lane kills, LEGEND BURST (Perkz), **SHOTCALL!** "Map is quiet. What's the plan?" with the 5-s countdown, FARM AND SCALE picked, **SKY BURST!**, the team fight, VICTORY! | Match start → the result screen appears. |
| `04-cards` | 10.3 s | National Finals win, result screen with meme chips (SWEEP, BIG BRAIN CALLS, **POGGERS ACE**, JUNGLE DIFF, 1v9 Perkz), "You beat 70% of players", PICK A TRAINING CARD, **Team Dinner** picked, the pixel dinner cutscene "**CHEERS!** Team bonding". | 1 s before the match ends → the next match starts. |
| `05-smite` | 8.9 s | Semifinal: SHOTCALL "Enemy at the Leviathan!" (CONTEST), **CHANCE TO SMITE STEAL!**, the SMITE DUEL needle ring, **SMITE STEAL!** + Leviathan buff, crowd roar, then SKY BURST (Perkz: CONTEST!). | 2 s before the chance card → 3.5 s after the steal. |
| `06-outplay` | 8.0 s | Promotion Match: LEGEND BURST (Perkz), **CHANCE TO OUTPLAY!**, Perkz vs LuckyKite, the W-R-Q-W combo typed key by key, **OUTPLAYED!**, the kill on the stage. | 2 s before the chance card → 2.5 s after the result. |
| `07-skillshot` | 8.1 s | Semifinal arena: **SKILLSHOT CHANCE!** "Line up the shot…", the dodging target, the cast homing in, **PICKED OFF!**, back to the stage. | 2 s before the chance card → 2.5 s after the hit. |
| `08-final` | 48.6 s | Grand Final: lights down, DemonKing (crowned) rolls in, "**THE UNKILLABLE DEMON KING**", the final on the world stage vs Tea One, SKY BURSTs, a smite duel, LEGEND BURST (Sneaky), **CHAMPIONS!**, score 13,326, +XP, **LEVEL UP! LV 6**, leaderboard (C9FAN #2 of 31). | 0.5 s before the boss intro → the end of the recording. |
| `09-heartbreak` | 13.2 s | The last seconds of a Grand Final lost to Tea One after the tweet (SHOTCALL, a SKY BURST that's too late), then **REMEMBER THIS TWEET?** "can't wait to clap Tea One :D" / "DemonKing: Saw your tweet. Smiled politely.", then ELIMINATED, LEVEL UP!, leaderboard (C9FAN #3). | 4 s before the final match ends → the end of the recording. |
| `10-attract` | 20.0 s | Idle title (chibis chatting), then a demo match with the gold **DEMO / TAP ANYWHERE TO PLAY** badge: a shotcall, a SKY BURST, VICTORY!. The demo picks a random stage, so this one changes per recording. | Recording start → 14 s into the demo. |
| `11-loss` | 13.7 s | National Finals game 4 lost to Team Solo Bot (a Leviathan shotcall, a smite duel, a late SKY BURST), then the short result: **GAME 4: DEFEAT: -1 LIFE (1 left)**, "Replay National Finals", CONTINUE, and the replay starting. The run goes on to win the trophy. Seed 92. | 6 s before the lost match ends → 2.5 s into the replay. |
| `13-trashtalk` | 8.1 s | Before the Promotion Match: **BOSS MATCH: CLOUD9 vs SUNSET PROTOCOL**, 'Post "can't wait to clap them :D"?' with the tweet preview, "Win: score ×1.25. Lose: … the internet remembers", the countdown, the bot taps **POST IT**, and the match starts. Seed 1507. | 0.3 s before the prompt → 5 s after the post. |

## Shot list (2:50, safely under the 3:00 limit)

The rules say the video must be **less than three minutes** and judges may stop at 3:00, so this plan ends at 2:50.
The judging criteria also ask the pitch to say **what problem is solved, who it's for and why it matters**, so the
first 10 seconds do that. Lines are casual on purpose: say them your way.

| Time | Picture | Voice-over (suggestion) |
| --- | --- | --- |
| 0:00–0:10 | `01-title` | "A Cloud9 booth has a queue. Fans want to feel like the coach, but the game has to be over in three minutes. This is Sky Squad." (Let a chibi poke land on a pause.) |
| 0:10–0:33 | `02-setup` (trim the draft wait) | "You're the coach. Type your name, scout five players. Rank is rarity, and the gold cards are Cloud9 legends. Then a quick draft: green COUNTER! tells you what beats their picks." |
| 0:33–0:44 | `03-shotcall` | "The match plays itself until it needs a call. Read the gold and the comps, call it right, and you get a SKY BURST. Wait too long and it's a coin flip." |
| 0:44–0:53 | `04-cards` | "Win and you pick a training card. Team Dinner: cheers, plus teamwork." |
| 0:53–1:00 | `06-outplay` | "Later stages throw mini-games at you. Type the combo to outplay your laner…" |
| 1:00–1:07 | `07-skillshot` | "…land a skillshot on a target that dodges…" |
| 1:07–1:15 | `05-smite` | "…or stop the needle to smite-steal the big objective. The crowd loves it." |
| 1:15–1:47 | `08-final` (trim the middle of the fight) | "And the Grand Final. The Unkillable Demon King rolls in. Win it and you're champions: score, XP, level up, and your name on the leaderboard." |
| 1:47–1:55 | `09-heartbreak` | "Talk trash before a boss match and lose? The internet remembers." |
| 1:55–2:04 | **Your phone video of someone playing on a Windows PC** (see below) | "It's built for a touch-screen PC at the booth: one exe, offline, fullscreen, and it plays demo matches when nobody's there." |
| 2:04–2:42 | **Your Rider screen recording (about 38 s)**, see below | "I built it in JetBrains Rider with the Claude agent. The game logic is plain C#, no engine, and fully deterministic, so 212 unit tests cover it. A balance runner plays thousands of runs in seconds to tune the difficulty, and it showed that calling right takes you from a 2% to a 13% title chance." |
| 2:42–2:50 | `10-attract` (the title part, then the DEMO badge) | "Sky Squad. Make the call." + repo URL on screen. |

### Your Windows footage (1:55–2:04)

The rules ask for footage of the game "functioning on the device for which it was built", and the booth runs on a
Windows PC. Our clips were recorded on a Mac by the bot, so add about 8 seconds of a real person playing the
release `SkySquad.exe` on a Windows PC, ideally a touch screen. A phone video is fine: the title, a tap on
TAP TO PLAY, a few seconds of a match. This also proves the Windows build works before you submit.

### Your Rider recording (2:04–2:42)

Record with QuickTime (**File → New Screen Recording**), 1080p, dark theme, font zoomed in so it reads on a phone:

1. **Unit Tests window** (about 8 s): right-click the solution → **Run Unit Tests**, show the green 212/212.
2. **Balance runner** (about 8 s): run `dotnet run --project tools/SkySquad.BalanceRunner -- --runs 2000` in Rider's
   terminal and show the per-stage table.
3. **Agent chat** (about 12 s): scroll an AI Assistant / Claude Agent session where the agent works on a phase
   (a plan, a diff, tests passing).
4. **`JETBRAINS_USAGE.md`** (about 8 s): scroll the phase-by-phase table of which tool did what.

## Checklist

- [ ] Game audio ducked about 10 dB under the voice-over.
- [ ] No Riot names, champions or art on screen (the game has none; check the Rider footage too).
- [ ] No real names on screen: the leaderboard in the clips only shows C9FAN and made-up booth names.
- [ ] Total length **under 3:00** (aim for 2:50).
- [ ] The first 10 seconds say the problem, who it's for and why it matters.
- [ ] Includes a few seconds of the game running on a Windows PC.
- [ ] No third-party music: use only the game's own sound under the voice-over.
- [ ] Upload to YouTube as **Public**, then paste the link in Devpost and the README.
