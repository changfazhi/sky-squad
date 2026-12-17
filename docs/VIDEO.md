# Demo video plan (about 3 minutes, public on YouTube)

The roadmap asks for: start → username → scout → draft → match with a shotcall and SKY BURST → card → run end with
the leaderboard, plus brief Rider and agent footage. Most game footage is recorded for you, deterministically.

## Footage

`tools/record-demo.sh` records with Godot's Movie Maker at 1920×1080, 60 fps, with game sound, into
`game/builds/video/` (AVI, about 2 GB each; install ffmpeg (`brew install ffmpeg`) to get an `.mp4` too):

| Clip | Command | What's in it |
| --- | --- | --- |
| `champion.avi` (~4:20, seed 1492) | `tools/record-demo.sh` | Name entry (C9FAN), scouting, draft, 7 series, 3 trash-talk tweets that pay off, card gates (incl. the Legendary Cosplay Stream), synergy flashes, SKY BURSTs, the tense and final music, a win over Tea One in the Grand Final, CHAMPIONS!, Pizza Delivery unlock, level-up, leaderboard. |
| `heartbreak.avi` (~4:30) | `tools/record-demo.sh heartbreak 15` | A Grand Final loss to Tea One after posting the tweet: the "REMEMBER THIS TWEET?" recap. |
| `attract.avi` | `tools/record-demo.sh attract` | The idle title flipping between leaderboards, then two demo matches with the DEMO badge. Uses the booth leaderboard on this Mac. |

The bot clicks through the real UI, so there is no mouse cursor in the footage. Either say "here the player…" in the
voice-over, or record yourself playing one run with QuickTime (**File → New Screen Recording**) and use that for the
first 40 seconds.

## Shot list (target 2:50–3:00)

| Time | Picture | Voice-over / caption (suggestion) |
| --- | --- | --- |
| 0:00–0:08 | `attract.avi`: title, leaderboard flipping, DEMO badge | "Sky Squad: a 3-minute Cloud9 roguelite built for a booth with a queue behind it." |
| 0:08–0:20 | `champion.avi`: name entry → scouting (a gold legend card) | "Enter a name, scout five players. Rank is rarity, and Cloud9 legends are the rare pulls." |
| 0:20–0:30 | draft (first match) | "Draft from 14 original heroes; counters and synergies matter." |
| 0:30–0:55 | first match: lane kill, team fight, SHOTCALL prompt, SKY BURST | "The match plays itself, until it needs a call. Read the gold and the comps, call it right, and you get a SKY BURST." |
| 0:55–1:10 | result screen: score chips, "You beat X%", card gate reveal | "Win and pick a training card. Two of a kind trigger a synergy." |
| 1:10–1:30 | boss match tweet prompt → win → CLAPPED AS PROMISED chip | "Before boss matches you can trash-talk them. Win: ×1.25. Lose…" |
| 1:30–1:40 | `heartbreak.avi`: "REMEMBER THIS TWEET?" | "…the internet remembers." |
| 1:40–2:05 | `champion.avi`: Grand Final vs Tea One (world stage), final team fight, CHAMPIONS!, level-up, leaderboard | "From solo queue to world champions in about four minutes." |
| 2:05–2:40 | Screen recording of Rider: the solution, Unit Tests window (all 211 green), the balance runner output, the agent chat working on a phase, `JETBRAINS_USAGE.md` | "Built in JetBrains Rider with Claude Agent [and Junie]: an engine-free, deterministic core, 200+ tests, and a balance runner that plays thousands of runs in seconds to tune difficulty." |
| 2:40–2:55 | Rider: `NearMiss.cs` next to the run-end line "ONE good call from…" | "Because the sim is deterministic, the near-miss line is a real replay of your match, not a guess." |
| 2:55–3:00 | Title screen | "Sky Squad. Make the call." + repo URL |

## Checklist

- [ ] Music and SFX level under the voice-over (duck the game audio by about 10 dB).
- [ ] No Riot names, champions or art on screen (the game has none; check any Rider footage too).
- [ ] Upload to YouTube as **Public**, then paste the link in Devpost and the README.
