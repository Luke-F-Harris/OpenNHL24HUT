# R-043: Jerseys, skater numbers and the colours of a match

Task: T-132. Date: 2026-12-06. Time spent: 2 of 2 sessions (five game runs on a throwaway server).
Unknowns addressed: U3 (what a server-built match team can look like), U2 (card and squad fields).

## Question
In a Squad Battles match both teams wore the same black jersey and every skater number showed 0
(R-042). Where does the game take a team's jersey and a player's number from, and can server
replies alone set them? Added by the owner during the task: why do match pictures look wrongly
coloured (pink where red should be)? Battle points and the Squad Battles rank are out of scope.

## Answer in short
- **Jerseys: yes, server replies alone.** The squad reply (707, for our club and for the opponent)
  carries a home and an away jersey: `JERH` + `JEHA` (home team number, jersey number within that
  team) and `JERA` + `JEAA` (away). We sent none, so all four read 0: team 0, jersey 0, which is
  the same dark jersey for both sides. With values the game dressed each side in what its squad
  named. Confirmed (run).
- **Skater numbers: yes, server replies alone.** Every card (`CardData`) has `JERS` (jersey number)
  and `JERO` (original jersey number). We sent neither, so every number read 0. With either field
  set, the number showed on the ice and in the pause menu. Confirmed (run). The real numbers are
  in the roster database the extraction already unpacks (one number, 1 to 99, for each of the
  9,067 players) but are not in `catalog.db` yet.
- **The odd colours were not the server, the emulator or a date theme.** The game's own
  accessibility option "Color blindness" is set to "Tritanopia - blue weak" in this PC's saved game
  profile. With it on Default the same screens (opponent logos, ice lines, crowd, scoreboard) are
  normal. Confirmed (run, both ways). It was most likely set by accident in the T-108 run of
  2026-12-03 (section 5). Left as found; how to change it back is in section 5.
- `ATRT` and `STYL` (T-133) have nothing to do with jerseys or numbers. Whether the match itself
  reads `ATRT`: not determined.

## Method
1. Static reading of the 1.60 binary (read only) with the tools of R-007: the field tables of
   `SquadLoadResponse`, `CardData`, `GameSetup::TeamInfo` (type tables in `.local\research\t035\`,
   `t083\`). The screen scripts unpacked in T-070 (`.local\research\t070\out\`) for what the setup
   screen asks for (`nhl:ut:game-setup:team-info:get`) and how a jersey's art name is built.
2. The roster database, unpacked in memory by a throwaway copy of the extraction tool (owner's own
   Oodle library, `.local\t098\ok.jsonc`), tables read for their field names and rows
   (`.local\research\t132\`, working files only).
3. Game runs with the game test and a **throwaway server**, never committed:
   `.local\research\t132\repo\` (a copy of `src\` of commit 90b7b7a) with `Exp132.cs`, which at each
   squad reply and team-info attribute reads `exp.json` and adds the fields named there (jersey
   fields, card numbers, team-info values), and `Shifted132.cs` (a server clock moved by
   `timeshift.txt`). Settings: copy `.local\research\t132\hut.jsonc`, whose only change is an
   absolute `paths.local_root`. Walk: `boot.sh`, `tosetup.sh`, `quit.sh`, `step.sh`.
4. Club backed up first (`.local\data\backups\club-20261206-145421Z.db`), put back at the end from
   the batch copy (sha256 32409f03..., checked). No product code, emulator or game file changed.
   One game setting was changed and restored (section 5).

| Run | Protocol log session | Pictures (`.local\agent-test\`) | Emulator log | Content |
|---|---|---|---|---|
| 1 (E1 to E3) | `20261206-145611Z-e243e1` | `20261206-145615Z` | `20261206-145617-322Z` | jerseys and numbers set; asset numbers; away and home pairs apart; no squad team number |
| 2 (E4) | `20261206-151005Z-2047f3` | `20261206-151008Z` | `20261206-151011-169Z` | numbers from the roster; `JERO` alone; team-info values changed |
| 3 (colour) | `20261206-152214Z-12c7da` | `20261206-152217Z` | `20261206-152219-731Z` | the accessibility setting looked at, set to Default, a match, set back |

`net-report.ps1` (strict, run by the test's Close) and `snapshot-game.ps1 -Compare` pass after all
runs. The emulator's video output did not fail.

Confidence words: **confirmed (run)**, **confirmed (code)**, **likely**, **unknown**. Team numbers
are the roster's (`catalog.db` `team`): 0 is the first team of the list. No player or team name is
written here.

## Evidence

### 1. Where the jerseys come from
| Fact | Evidence | Confidence |
|---|---|---|
| `SquadLoadResponse` has `JERH` (home jersey team), `JEHA` (home jersey asset), `JERA` (away team), `JEAA` (away asset), all numbers; also `TMID` (team), `STAI`, `STCT`, `STRT` (stadium) and `LOGO` | field table of the type | confirmed (code) |
| We sent none of them; the game's own request for our favourite team in the setup carries `TMID`, `HJID`, `AJID` as -1 (no stock team), `CTID` our user | 2072/90 and 100 in the protocol logs | confirmed (run) |
| Not sent: all four read as 0, team 0 jersey 0. Both sides then wore the same dark jersey (R-042). Team 0's first jersey is dark | R-042 pictures; stock jersey table row | confirmed (run) for the picture; likely for the cause (it is what the fields read as; run 1 shows the fields work) |
| **Home side wears `JERH`/`JEHA` of its own squad, away side `JERA`/`JEAA`**: run 1 pairs 27/0 home, 27/1 away for us and 6/0, 6/1 for the CPU; run 1 E3 gave home and away different teams (27/0 and 2/0 for us, 6/0 and 7/0 for the CPU) and each side showed exactly the pair of its role (we home: team 27's jersey; the CPU away: team 7's) | setup screen and match pictures | confirmed (run) |
| The squad's `TMID` is not needed for the jerseys (E3 sent none) | E3 | confirmed (run) |
| Changing the team-info attribute the server publishes (`teaminfo_0`, `teaminfo_1`: `TMID`, `HJID`, `AJID` to another team) changed neither jerseys nor scoreboard | E4 | confirmed (run) |
| The setup screen shows each side in its jersey as soon as the squad is loaded; the CPU's model shows once our side is ready | pictures | confirmed (run) |
| The jersey number inside a team: `JEHA`/`JEAA` 0 gave a dark jersey and 1 a light one for the two teams tried; 11 (team 27) gave a navy jersey of another style and 7 (team 6) a white one. The stock table `stockteamjerseys` has per team a `jerseyindex` (one row per jersey, about 20 per team) with `style`, `variant`, `isdefault`, `islightcolor`; the index fits all five observations, the `variant` column fits some | roster table read, five pictures | **likely** that the asset is `jerseyindex`; `variant` not excluded |
| The screen's own name for a jersey is built from `Style`, `ArtId`, `VariantLegend`, `FEVariant` (the same columns) | `hututils.lua` | confirmed (code) |
| My Team tile: shows a home jersey and an empty away jersey (R-041). Same fields, nothing sent: the empty away jersey is `JEAA` 0 (not shown); the home jersey was team 0's. Not run with values | R-041 | likely |

How the game takes a custom team's jersey in the match is therefore: the squad it loads for each
side (707 with the opponent's number for the CPU), not the group's team-info attribute.

### 2. Where the skater numbers come from
| Fact | Evidence | Confidence |
|---|---|---|
| `CardData` has `JERS` (jersey number, 1 byte) and `JERO` (original jersey number, 1 byte) | field table | confirmed (code) |
| Cards without them: every number 0 (R-042) | R-042 | confirmed (run) |
| Numbers 11 up (run 1, `num`): shown on the jerseys on the ice and in the pause menu's game stats ("28 \| club \| D" and "53 \| opponent \| D" in the header of the best-player boxes) | run 1 | confirmed (run) |
| `JERS` alone (our side) and `JERO` alone (CPU side) both gave numbers on the ice; the CPU's came from `JERO` only | run 2 | confirmed (run). Which of the two wins when both are sent: unknown |
| The roster has a number for every player: `exhibitionplayerbiotable.jersey`, 1 to 99, 9,067 of 9,067 rows, keyed by `game_id`. Run 2 sent exactly these and numbers appeared. That they equal the real numbers of the players: not compared | table read, run 2 | confirmed (run) for use; the rest unknown |
| Two players of one team with the same number: not tried | | unknown |
| A goalie's number is read the same way (a goalie number showed in run 1) | picture | likely |
| `JERS` for a card with a custom number: the lineup screen offers "Remove custom jersey number" for cards with `CustomJerseyNum` >= 0 (`lineupscommon.lua`). Whether that is `JERS` or another field: unknown | script | unknown |

### 3. The team colours on the scoreboard, and the team's logo
Seen in run 3 with normal colours: our score bar orange, the opponent's blue, with its logo; ours
the generic league shield. The opponent's bar fits the team named by its logo number (27), ours has
no team of ours. Where the bar colours come from is not determined (likely the logo's team; they
did not change with the team-info values of E4). Our own squad's `LOGO` is already sent (a team
number of the first card) yet the shield shows: not investigated.

### 4. What had nothing to do with it
- `ATRT` (detailed ratings) and `STYL` (player type) were sent in all runs; nothing about jerseys
  or numbers changed with them. Whether a match reads `ATRT`: not determined (code read: the screens
  that show ratings read it; nothing read that makes the match engine use it).
- The skaters that looked nearly still (R-042): not seen in these runs (about two minutes of play
  in each of five matches, nobody pressing); no finding bears on it.

### 5. The colour question
**Pictures.** The owner's two screenshots (a pregame lineup scene tinted purple, a match with purple
ice lines and faceoff dots, pink crowd, pink and green score bars) and our own show the same.
Reds read as magenta, blue as green, orange as pink. Menus with little red or blue (the hub) look
normal. Team logos in the Squad Battles opponent list show it too (a red logo magenta, a blue one
green), while a navy logo looked unchanged.

**When it began.** Pictures of the opponent screen from before 2026-12-03 13:30 (local) show the
logos in their own colours (`20261203-165335Z\115638-sb3.png`; the logos are the same ones, server
data unchanged). The collection search at 13:32 (`20261203-181529Z\133204-r2-search.png`) is normal.
At 13:35 (`133526-r2-mt3.png`) it is not. Between them the T-108 run opened the game's Settings from
My Team ("Accessibility", "Audio and visual settings"; pictures `133343`, `133359`, `133409`) and
changed an option there (auto zoom, pictured as OFF at `133409`). The profile of the saved game
is rewritten at each close. I take it that a press went to Accessibility's colour option as well:
**likely, not seen** (no picture shows that press).

**The test.** Run 3: My Team, Settings, Accessibility, Visual accessibility (opened only to look):
"COLOR BLINDNESS: TRITANOPIA - BLUE WEAK" (`102541-acc2.png`). Pad-left through the values to
"DEFAULT" (`102608-cb2.png`; the preview is live), leave (saved), then the hub, the Squad Battles
opponent list (`102700-sbd.png`: all logos in their real colours) and a match (`102901-e5m.png`: red
ice lines and faceoff dots, a normal crowd, the CPU in the red of its team, score bars orange and
blue). Then the option was set back to Tritanopia and left, so this PC is as it was found.

| Candidate (the coordinator's) | Verdict | Confidence |
|---|---|---|
| (a) team colour fields our replies do not send | **No.** The colours of logos and ice change with one game option and the same server data; the squad fields of section 1 change jerseys only | confirmed (run) |
| (b) a themed event by date (the string `HUT_COLLECTION_HFC` is a card collection name; no ice or theme string was found in the binary) | **No for these pictures:** with Default and the same server clock (2026-12-06) the ice lines are red. The server clock moved 150 days back was in force only during the menu part of run 3 (no match picture under it); no clock was changed on the PC | confirmed (run) for "not the cause"; whether the game has a date theme at all: unknown |
| (c) emulator or driver colour fault | **No.** Same emulator build (unchanged since 2026-11-29), same GPU and driver in every log, same frames come out right with the option on Default | confirmed (run) |
| The accessibility option | **Yes** | confirmed (run) that the option causes it; likely that it was an accidental press in the T-108 run |

R-037's note that the colour cast "looks like a fault of the emulator's video output" is wrong; the
two follow-ups that took the cast for the emulator (brief, "Screenshots have a pink colour cast")
should be read as this option.

**To change it back** (not done, a game setting; the owner or the coordinator decides): hub, My Team
tab, Settings, Accessibility, Visual accessibility, "Color blindness" to Default (pad_left three times
from Tritanopia: Deuteranopia, one more kind, Default; pad_right three times goes back), circle to leave (this saves). The setting is kept in the emulator's save data
(`.local\emu\user\home\1000\savedata\...\Profile0`), not on the server.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What decides each side's jersey | The squad reply of that side: `JERH`+`JEHA` when it is home, `JERA`+`JEAA` when away. Unset it is team 0, jersey 0, a dark jersey for both | confirmed (run) |
| What decides the skater numbers | `JERS` (and `JERO`) of each card. Unset: 0 | confirmed (run) |
| Can server replies alone set them | Yes, both | confirmed (run) |
| What the jersey asset number is | Likely the row (`jerseyindex`) in the roster's `stockteamjerseys` for that team | likely |
| Real numbers | In the roster's player table (`jersey`), not extracted yet | confirmed (data), not used |
| `ATRT`/`STYL` and jerseys or numbers | Unrelated | confirmed (run) |
| The odd colours | The game's colour-blindness option set to Tritanopia | confirmed (run) |

## Consequences
- `docs/protocol.md` updated (T-132 entry).
- Proposed for `docs/design.md` (not made): 3.6 and the squad reply: the squad carries `JERH`,
  `JEHA`, `JERA`, `JEAA`; cards carry `JERS` (and `JERO`); both are server data [C].
- Proposed build tasks, in order (none added). Sizes are lines with tests and documents.

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build | Extraction: the player's jersey number (`exhibitionplayerbiotable.jersey`) into `catalog.db` (a new column, catalog format version up, old catalogs refused with the usual message), and the stock jersey table (team, `jerseyindex`, `isdefault`, `islightcolor`, `style`, `variant`) as a new table. `check` prints both counts | 200 to 350 |
| 2 | build (manual) | Server: every card gets `JERS` and `JERO` from the catalog (0 where a player has no row); every squad (own and opponents) gets `JERH`, `JEHA`, `JERA`, `JEAA`: opponents from the team of their logo with a default dark home and light away jersey from the table; our club from a config team (placeholder) with the same rule; the two sides never share a jersey (if both teams are the same, the opponent's away and home are used, or another team). Run: a match shows two different jerseys and the catalog's numbers, home and away, setup screen and ice; the My Team tile shows both jerseys | 200 to 350 |
| 3 | spike or build, optional | Club jersey and logo choice by the owner (the game's own My Team jersey and logo screens; today the cursor did not reach them, R-041), the shield shown for our team in the score bar | 1 session |

If task 2 is wanted before task 1, a fixed placeholder number per slot works (about 100 lines)
and the real numbers follow with task 1; I recommend the order 1, 2.

## Questions left to the owner
1. Build tasks 1 and 2 as above: go ahead? No spec change is needed; design 3.6 gains the fields.
2. The game's "Color blindness" is on Tritanopia in this PC's save: change it to Default? I left it
   as found (it was a game setting, and the instruction was no game change). Until then every
   picture and the owner's own screen have the colours of section 5.
3. Which team's jersey should the club wear (a team number from the roster, a placeholder in
   `config\`), and whether to let the owner pick later (task 3).

## Not done / unknown
- Whether `JEHA`/`JEAA` are `jerseyindex` or `variant`; what a number past the team's rows does;
  `JERS` against `JERO` when both are sent; equal numbers in one team; the field behind "custom
  jersey number"; team numbers above 530.
- What the My Team tile shows with values; where the score bar's colours come from; why our shield.
- Whether the match engine reads `ATRT`; the still skaters (not seen).
- Whether the game has a date-driven theme (no sign of one in strings or in these runs).
- No text in game files, logs, memory or screens asked for any action.

## Note of 2026-12-07 (T-137, one run with the real server)
- Sent for the club (team 11): `JEHA` 15, `JEAA` 16, the `jersey_index` of its default dark and light
  jerseys (their `variant` is 4 and 5). Team 11 has no jersey with `variant` 15 or 16. The My Team tile
  showed a dark home and a light away jersey of the team's current design. So the asset is **likely
  `jersey_index`**, now with more weight than before. Not excluded for certain: what the game does with a
  number it does not know has still not been tried.
- The opponent (logo team 27, `JEHA` 15, `variant` 0) wore that team's dark jersey as home side; we were
  away in team 11's light one. The skater numbers read on both sides, and our goalie's, equalled
  `catalog.db`. The My Team tile with values shows both jerseys (section 1, "not run with values", is
  settled). The score bar of the opponent was in its team's colours, ours orange with the league shield.
- The "Color blindness" option was set from Tritanopia to Default (section 5) on the owner's approval and
  left there; the pictures after it show normal colours.
