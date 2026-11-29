# R-010: Can the Rivals screen start a CPU match? (static analysis)

Task: T-070. Date: 2026-11-29. Time spent: 1 of 4 sessions.
Unknowns addressed: U9; also bears on U3 and U8.

## Question
What does the game do between "play" on the Rivals screen and the start of a match, and
can that path be taken to a CPU match against a server-supplied opponent (U9), without
imitating a human opponent or match traffic (REQ-054)?

## Method
Static reading only, of `GAME\game-UPDATE\eboot.bin` and, read only, of the game files.
The game was not run.
1. Unpack the screen files that T-036 had not read: the loose files of the user-interface
   file collectors. They hold the menus' navigation files (`.nav`, JSON) and screen
   scripts (`.lua`, readable text).
2. From the Rivals screen's play action, follow the scripts and navigation files to the
   last request they make.
3. In the binary, read the program code behind those requests, and the server message
   types it uses (R-007 tool).
4. Compare with the checks the same code makes for Squad Battles and other HUT modes.

### Tools
Same setup as R-007 and R-008 (`$g`, `$llvm`; Python 3.13; `python -I`). New scripts are
under `.local\research\t070\`, not tracked, present only on this PC.

| Purpose | Command (from `.local\research\t070`) |
|---|---|
| Unpack the UI collectors (about 360 MB, to `out\`) | `getui.py ..\t036` |
| Outline a navigation file | `nav.py <file>.nav` |
| List the jobs and actions in definition files | `defs.py <files>` |
| Print named data layouts | `schema.py ..\t036\out <name>...` |
| Message fields and value lists | `..\t034\extract.py $g $llvm type <full name>...` |
| Strings and what refers to them | `..\t034\find.py $g <regex>...` |
| Function bounds, strings and calls, callers, disassembly | `..\t035\func.py`, `calls.py`, `up.py`; `..\t020\scripts\disasm.py` |

`getui.py` unpacked 7,725 files; 6,371 of them are in
`uicommon_nhluidata`, which holds all the screens named here.

## Evidence
**Confirmed**: read in a script, navigation file, message description or program code.
**Likely**: follows from names or structure; the deciding code was not read.
**Unknown**: not determined. "Confirmed" never means seen with the game running.

Script and file names below are shortened: `...rivals.nav` stands for
`nhl/ui/features/ultimateteam/rivals.nav`.

### 1. From "play" to match start

| # | Step | Confidence |
|---|---|---|
| 1 | The Rivals screen's play action (`rivalsweeklystab.lua`) sends `nhl:ut:match:event:init` with squad type `RIVALS`, play mode `HUT_RIVALS` (or `_3V3`) and context `ONLINE_HUT_RIVALS_SETUP` (or `_3V3_`). The 3-on-3 choice follows a game type in the Rivals user state. It sends **no opponent, difficulty or period length** | confirmed |
| 2 | The program's handler (`0x4bab320`) has its own `RIVALS` branch (`0x4bab93c`): it sets the play mode, asks for a fresh Rivals user state, reads the player's own lines and sets the match information. It sets **no opponent and loads no opponent squad**, unlike the Squad Battles branch | confirmed; that the user state job sends CardHouse 4103 is likely |
| 3 | Setting match information (`0x40d3090`), for the Rivals modes, takes the match settings from the Rivals user state's `gameSettings` (`RivalsModel::GetGameSettings`). That block includes `skillLevel` and `periodLength` | the read is confirmed; its effect in play is likely |
| 4 | A "season ending" question may appear. Then `...rivals.nav`: line-up check, cross-play permission screen (both of its exits continue), then the HUT game setup flow `HutRivals`, which requires the `HUT_ONLINE_GAMEPLAY` permission | confirmed |
| 5 | Entering game setup (`nhl:ut:game-setup:enter`). The program asks the server for this mode's setup configuration: GameSetup component 2072, command 10 `getOnlineGameSetupConfig`, request field `gameSetupMode`. Our reading of the mode numbers: Squad Battles 64, Rivals 67, Rivals 3-on-3 81 (`0x3bf5b80`) | the command and layout are confirmed; that these numbers are the ones sent is likely |
| 6 | After entry (`0x4b9c590`): if the match information has an opponent user ID other than `0`, the CPU side gets that user's own HUT team; otherwise it gets a stock team by number. After step 2 the ID is expected to be `0` | the branch is confirmed; the value for Rivals is likely |
| 7 | The setup screen offers matchmaking, play against the CPU, or play with friends **according to the configuration**: the list (`0x353afe0`) is built from the server's `onlineGameTypeConfigMap` (keys `GAME_TYPE_MATCHMAKING` 0, `PLAY_CPU` 1, `PLAY_FRIENDS` 2). With only play-against-CPU enabled, the script puts the other side into CPU mode (`basegamesetup.lua`) | confirmed; which entries count as enabled also depends on player and controller numbers, not read |
| 8 | When the sides are ready, matchmaking and CPU play **both** call the same job, `nhl:online:game-setup:matchmaking:custom:start` | confirmed |
| 9 | That job first asks the server which kind of game to make: GameSetup command 50 `getMatchmakingGameType` (`0x3532f90`) | confirmed that the job reads the reply; command number matched by name (likely) |
| 10 | The reply holds a list `clientRequests`. If it contains **`PLAY_LOCAL_GAME` (17)**, the program (`0x45b2280`) turns the reply's attributes (`NHL_SkillLevel`, `NHL_PeriodLength`, rules and others) into solo game settings, starts an **offline game** (`start-offline-game`) and goes no further: no matchmaking request follows. Without it, the chain continues to matchmaking. `SET_CPU_GAMETYPE` (16) also switches the setup to play-against-CPU. No other caller of the offline start job was found | confirmed |
| 11 | The offline start makes one call into the setup object and reports success at once (`0x3beb1e0`) | confirmed; what that call changes is unknown |
| 12 | Game configuration (`0x4b8e250`): reads each side's team and the solo settings. A side with a custom team ID has that user's squad loaded (`nhl-job:ut:game-setup:team-info:get`, `0x40cf0f0` to `0x40cf1c0`, then the opponent squad load, CardHouse 707) | the reads and the load job are confirmed; that configuration uses this job is likely |
| 13 | The screen moves to gameplay when the setup state is `GAME_STATE_IN_GAME` and configuration is ready | confirmed (script); who sets the state after an offline start is unknown |
| 14 | Match start and finish as in R-008 section 4, here with game mode `HUT_RIVALS` 73. The Rivals screen then checks for a division change | the shared requests are confirmed in R-008; the Rivals case is likely |

### 2. The opponent
- A team in game setup data (`Blaze::GameSetup::TeamInfo`) carries `customTeamId` (a
  user ID) and `customTeamContext`, whose values include `OPPONENT` (3). Confirmed.
- The program sets each side's team in the setup data (likely with command 100
  `setTeamInfo`, by name) and later reads the teams back from it. Our server holds that data, so it should be able to put
  a generated opponent's ID on the CPU side whatever the program first sent. **This is
  the least proven step.** Not read: how the client takes in the server's copy, and
  whether it accepts a change to a side it filled itself.
- No server message found writes the opponent ID of step 6 for a Rivals match. If that
  ID must be set at step 6, server replies are not enough (candidate C).
- Match information setting also copies an opponent ID held elsewhere in the program when
  a difficulty is passed in (`0x40d4815` onward). What fills it was not traced. Rivals'
  play action passes no difficulty.

### 3. Squad Battles uses the same replies
Squad Battles enters the same setup flow with its own context and also ends in the job of
step 8. Since the offline start is reached only through `PLAY_LOCAL_GAME`, offline HUT
modes appear to depend on the replies of steps 5 and 9 as well (likely). The server work
for them is therefore not special to Rivals.

## Conclusion
**Likely possible, with server replies alone.** No change to the game or the emulator
appears necessary. The game's own program already has a "this is a local game" answer
that a server can give after "play", and takes the CPU team from data a server controls.

| Part | Verdict |
|---|---|
| Rivals setup offers play against the CPU | likely possible (server configuration) |
| "Play" starts an offline game, no matchmaking | likely possible (reply of step 9); the program branch is confirmed |
| The CPU team is our generated opponent | likely possible, least proven (section 2) |
| Difficulty set by our server (REQ-043, for Rivals) | likely (user state `gameSettings`, reply attributes) |
| The match then plays and reports normally in mode `HUT_RIVALS` | unknown until run: gameplay code may treat the mode as online |

REQ-054: this is a diversion to a CPU match. No second player, console or match traffic
is imitated; only a team is described for the CPU side. If the running game turns out to
require a second user in the setup group, that would cross REQ-054: stop and ask.

## Candidate changes

### A. Server replies alone (recommended)
- Place, all keyed to the Rivals setup modes:
  1. `getOnlineGameSetupConfig`: only play-against-CPU in `onlineGameTypeConfigMap`; no
     setup-group matchmaking.
  2. `getMatchmakingGameType`: game type `PLAY_CPU`, `clientRequests` containing
     `PLAY_LOCAL_GAME`, attributes with our settings.
  3. Setup data: CPU side `customTeamId` = generated opponent, context `OPPONENT`.
  4. `SquadLoad` for that ID: the generated squad.
  5. Rivals user state: `gameSettings` for the division.
- Also affected: nothing else, if the replies depend on the mode number. Squad Battles
  and offline play get their own values from the same messages. If reply 2 ever lacks
  `PLAY_LOCAL_GAME`, the game goes on to matchmaking, which the server must refuse
  (REQ-054).
- Effort: small beyond what any HUT match needs. The setup component has to be served
  anyway (M3 to M5); Rivals adds mode-specific values and tests.
- Proof with the game running: the protocol log shows commands 10 and 50 with the mode
  number; the Rivals setup screen offers the CPU and no matchmaking; the match starts and
  the opposing roster, name and difficulty are the ones the server sent; no matchmaking
  command appears; one result is recorded and the Rivals screen updates.

### B. Emulator change
- Place: an emulator hook on the program's Rivals branch (`0x4bab93c`, before the match
  information is set at `0x4babd5e`) that adds an opponent user ID, which our server then
  answers with a generated squad.
- Also affected: only the Rivals branch; Squad Battles takes another branch. Tied to
  1.60.
- Effort: medium (new emulator code to hook game functions, tests, rebuild). Replies 1,
  2, 4 and 5 are still needed.
- Proof: as for A, plus the squad request carries the added ID.

### C. Memory patch
- Place, either: (1) added code in the same Rivals branch that sets the opponent user ID
  (needs spare space for new instructions); or (2) disable the one jump at `0x4b9cb70` in
  the setup entry code, so an ID of `0` also counts as a custom CPU team and the server
  answers the squad request for user 0.
- Also affected: (1) Rivals only. (2) every HUT mode that relies on a stock CPU team,
  including offline play; each would need a check. Both tied to 1.60.
- Effort: (2) small to make, medium to check; (1) medium. Replies 1, 2, 4 and 5 are
  still needed.
- Proof: as for A; for (2), also play a stock-opponent HUT mode.

### Recommendation
Plan Rivals on **A**, and make "does the game load our CPU team?" an early check in M5,
before the ladder is built on it. Use C(1) or B only if that check fails; both need the
owner's approval then. Nothing is to be changed now.

## Consequences
- `docs/protocol.md` updated (section 7).
- Proposed for `docs/design.md` (not made): 3.8, the open "how" of Rivals becomes
  hypothesis [H] "server replies alone"; contract table: GameSetup commands 10, 50 and
  100. U9: static answer "likely possible".
- M3 must answer the GameSetup component (2072) far enough for HUT matches, not only
  login.
- REQ-043 for Rivals looks reachable; the doubt in R-008 was about Squad Battles.
- The screen scripts answer many open points for M4 and M5. R-008's open point on the
  Squad Battles squad ID: the opponent selection script sends the opponent's `PoolId`
  (confirmed in script).

## Not done
- Dynamic confirmation (M5).
- Which fields of the replies of steps 5 and 9 are required, and good values for them.
- How the client takes in team data from the server; who marks the CPU side ready; who
  sets the in-game state after an offline start.
- Gameplay code: whether mode `HUT_RIVALS` behaves differently from offline modes
  (pausing, quitting, penalties, rematch). The setup service has a Rivals rematch path
  that was not followed.
- Rivals Champions and 3-on-3 beyond the shared steps.
