# R-042: The setup screen and the start of an offline CPU match

Task: T-130. Date: 2026-12-04. Time spent: 1 session of the 3-session box (three game runs).
Unknowns addressed: U3, U9 (in part), U7 (first sight of the start and quit messages).

## Question
Why does the game setup screen show no teams and no leading controller, and what takes the
game from a usable screen through ready (`GameSetup` 2072/230) and `getMatchmakingGameType`
(2072/50) with `PLAY_LOCAL_GAME` to a started offline match (R-039 sections 6 and 7)?

## Answer in short
- **An offline CPU match started from Squad Battles and gameplay ran.** Three matches, two of
  them with no hand intervention after the game was launched and walked there. No change to the
  emulator or the game, no second user, no crash.
- **The empty screen was our own mistake.** A list inside a group attribute is written
  `[...]`, not `[...]]` (R-039 section 3 was wrong). With the extra bracket the game could not
  read our controller data at all.
- **After that, eight more things were needed**, each a server reply or a value in one
  (section 3). One of them is a workaround: the lookup of our own user must not carry a PSN
  account number while a match is being set up, or the game asks PSN for the profile, which
  our emulator cannot answer, and gives up.

## Method
1. Static reading of the 1.60 binary (read only) and of the screen scripts unpacked in T-070,
   with the tools of R-007, R-034 to R-036 and R-039. Working files in `.local\research\t130\`.
2. Read-only reading of the running game's memory (as in T-089: open the process for reading,
   find the program's place by a known string, search; nothing written): `memr.py` (finds error
   texts the game built), `grp.py`, `grp2.py`, `obj.py` (reads the setup object's fields).
3. Three game runs with the game test and a **throwaway server**, never committed: a copy of
   `src\` and `scripts\` of commit b15a301 under `.local\research\t130\repo\`, changed by
   `patch.py`, `patch2.py`, `patch3.py`, plus T-116's file-driven replies (`Spike.cs`:
   `spike.jsonc` for replies, `push.jsonc` for attributes changed while a screen was open,
   `solo.jsonc` for the settings of 2072/50). Settings: a copy `.local\research\t130\hut.jsonc`
   whose only change is an absolute `paths.local_root`; no tracked setting was changed. Walks:
   `boot.sh`, `sb.sh`, `ready.sh`.
4. Club: backed up first (`.local\data\backups\club-20261204-220559Z.db`). The server moved it
   to schema 2 at each start (after its own copy); after the runs it was restored from the
   batch copy, which it had equalled (sha256 32409f03...).

| Run | Protocol log session | Pictures (`.local\agent-test\`) | What it got to |
|---|---|---|---|
| A | `20261204-220606Z-630bd8` | `20261204-220610Z` | usable screen, ready, CPU team shown, up to 2072/240 |
| B | `20261204-222617Z-61f79d` | `20261204-222621Z` | configure-game, the first match (last two steps pushed by hand), pause, intermission, quit |
| C | `20261204-225520Z-a1ad6b` | `20261204-225523Z` | two matches started with no hand steps; pause; quit |

For the three emulator logs (`20261204-220612-304Z`, `20261204-222623-420Z`,
`20261204-225526-050Z`) `net-report.ps1` (strict) exits 0 (only the known router search), and
`snapshot-game.ps1 -Compare` exits 0. All three closed normally. The video output did not fail.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game running.
**Confirmed (code)**: read in program code, a message description or a screen script.
**Likely**: follows from these; a deciding step was not read or run. **Unknown**. "Version
reply" means the reply and notifications of T-129 (`GIVL`, then 4/90 and 4/80). Every value we
send is our own; what EA sends is unknown everywhere.

## Evidence

### 1. Why the screen had no controller: the list form
The reader of a list attribute (`0x5077d90`) stops at the closing bracket and leaves it
unconsumed; the step after a nested list (`0x50789b0`) then reads that same bracket (token
state `+0x214`, set at `0x5077e20`). One `]` closes a list. With `[]]` the second bracket is
read as the next value (display name, text), which fails (`0x50783c0`, text case `0x507856c`),
and the whole `controllersinfo` list is dropped (`0x5077720` returns false; `0x50bcd40` then
adds no controller). Confirmed (code).

| Server | Screen |
|---|---|
| `[...]]` (T-129, `20261204-214447Z`) | empty controller entry, no teams, no input |
| `[...]`, nothing else changed (run A, `171011-sb-after`) | controller with our name and a captain mark, own team, buttons Settings, Change controls, Lock position, X-Factor; X-Factor and Back work |

Confirmed (run). The same form is used by `startinglinesinfo_<side>` (it holds no list: `4,0`).
R-039's other leads were not the cause: the 13 controller settings of 2072/80 are still not
written, no strategy attribute is sent, and a match runs.

### 2. Why there was no "Ready" and no opponent: two configuration values
The setup object keeps the 2072/10 reply at `+0x60`.

- `ORDR` `isReadyRequired` (config `+0x120`). When set, only a controller whose presence is
  1 or 2 (ready) counts towards a kind of game (`0x50a6ab0`, test at `0x50a6be8`). We sent 1
  with presence 0, so play against the CPU was never "enabled", and the screen script then
  neither offers Ready nor shows the CPU side (`basegamesetup.lua`, `_GetIsVsCPUEnabled`,
  `_GetAreGameTypesAvailable`). Confirmed (code).
- `OTMR` `minRequiredUsers` (config `+0x124`). When not 0, the search for a side leader skips
  controllers not marked required (`0x5094af0`), and the mark is overwritten from a group
  attribute `requiredusers` that we do not send (`0x50bcd40`, `0x50bd1d0`). Confirmed (code);
  whether it blocked anything here is unknown.

With `ORDR` 0 and `OTMR` 0 (changed together, run A): "Ready team" appears (`171647-setup3`).
After Ready the other side shows the chosen server opponent with "CPU" (`171711-ready1`).
Confirmed (run). Each value alone was not run.

### 3. From Ready to the match (confirmed, runs B and C, in this order)
| # | Game sends (2072 unless said) | Answer that worked | Without it (confirmed, run, unless said) |
|---|---|---|---|
| 1 | 230 `setReadyFlag` `GSTI`, `IRDY`, `TMSD` | version reply; `gamestateinfo` `HRFL` (side 0) or `ARFL` (side 1) = `IRDY` | not run refused |
| 2 | the player readies the CPU side: 230 for the other side | as row 1 | |
| 3 | 40 `getMatchmakingPreviewSettings` (`MPGT` 1) | `MMJS` 0, `MMPC` 0, `MMSI` 1, `MMSL` empty | "Failed to retrieve data", main menu |
| 4 | 120 `setGameSettingsInfo` `GMSI` {`GSTK` "1", `STAF` 0} | version reply; game attribute `gamesettingsinfo` = `"1",[],0` | the screen waits (run A, until the attribute was pushed) |
| 5 | 350 `updateGameType` | version reply | not run refused |
| 6 | 50 `getMatchmakingGameType` (`MGSV` `play_type` "cpu") | `MMRL` [17 `PLAY_LOCAL_GAME`], `MPGT` 1, `ATRL` empty, `MPTH`, `MPTL`, `TEAM`, `XPLY` 0, `SCNR` empty | not run refused |
| 7 | 240 `setSoloGameSettings` `GRUP`, `HSTM` | version reply | not run refused |
| 8 | 440 `setGameState` `GSTA` 8 (configure game) | version reply; `gamestateinfo` `GMST` 8, `PVGS` the old state | sent only when 2072/10 has `OOGS` 1 (below) |
| 9 | 2148/707 (opponent), 2148/4114 `getRivalsInfoForUser` `USER`, once for each side | 4114: `DVID` 10, `LOSS`, `OTLS`, `WINS` 0, `USER` as asked | 4114 refused: popup, middle code 1150, service `nhl:ut:game-setup:configure-game` |
| 10 | 30722/13 `lookupUsers` (own user) | a user **without PSN account data** (section 4) | with it: popup, middle code 9999, same service |
| 11 | 150 `setPresenceState` `GRUP`, `PRST` 4 (in game), `USRI` | version reply; player `presencestate` 4; `gamestateinfo` `GMST` 9 (in game), `PVGS` 8 | the screen waits: presence alone did not move it (run B, 30 s); `GMST` 9 did |
| 12 | 9/28 `setClientState`, 2188/8 `matchRegisterStart` | **not answered** (default error) | the match runs all the same |

**`OOGS` `isOfflineGameSetup`** (config `+0x1b8`): the offline start (`0x3beb1e0`, then
`0x50b32b0`) does nothing unless it is set; set, it asks for game state 8 (`0x50c05f0`).
We sent 0 in run A: after row 7 nothing more came (`172348-settings2`, over 2 minutes).
With 1 (runs B, C) row 8 follows at once. Confirmed (code and run).

**Settings of the match.** With `ATRL` empty the game keeps what the player chose on the
Squad Battles screens: chosen Superstar and 2 minutes, `matchRegisterStart` says `DIFF` 4,
`PDLN` 2, and `HSTM` is empty (run C, log lines 487, 509). With `ATRL` `NHL_SkillLevel` "1",
`NHL_PeriodLength` "3" the server's values won, over a chosen 4 minutes too (`HSTM` {0: 1,
3: 3}, `DIFF` 1, `PDLN` 3; run C, line 317); the clock ran 20:00 per period in about 3 real
minutes. Confirmed (run). The difficulty scale (4 = Superstar) beyond these values: unknown.

### 4. The lookup of our own user and PSN
While configuring, the game loads "session user info" for the controllers
(`RequestSessionUserInfo`, `0x50adf70`; callback `0x3c21ae0`): `UserInfoProvider`
(`0x5075820`), `NHLEntityInfoProvider` (`0x5053f90`),
`GetUserProfilesCrossPlatformOperation` (`0x6bc2740`). With our normal lookup reply (the
login's `AIDS` and `EXID` with a PSN account number, `PLAT` 20) the load failed; the text the
game built, read from its memory in run B:
`ConfigureGameControllersInfoCallback1 - RequestSessionUserInfo gameSetupError: 29`.
The emulator log shows PSN web requests for the profile of that account number
(`sdk:userProfile`, `/v1/profiles?accountIds=...`), and our emulator answers every such web
request "not signed in" while shadNet is off (`np_web_api_internal.cpp`, `sendRequest`).

| Reply to 30722/13 while configuring | Result (confirmed, run) |
|---|---|
| the user with `AIDS`/`EXID` (T-129's reply) | popup 9999 (run B) |
| `ULST` empty | passes; match (run B, from the ready step on; run C first match, from game state 8 on) |
| one user with `FLGS` 1, `EDAT` empty, `USER` {`ID`, `ISPP` 1, `NAME`} only | passes; match (run C second match, from the ready step on) |

That the failing part is the PSN profile request is **likely**. The server can avoid it; **no
emulator change is needed**. The lookups at login and during the setup were left as they are
and have caused no failure; whether the reduced reply is also accepted there is unknown.

### 5. The match
| Observation (confirmed, run) | Where |
|---|---|
| Rink with the Squad Battles ice logo, score bar with our club's and the opponent's abbreviation | B `174849-m1`, C `180046-start`, `180550-start` |
| Skaters named on the line cards, in the pause menu's "Manage teams" and "Game stats" are all in the saved lineup on our side (checked against `hut-admin club`) and all in the squad our server sent for the chosen opponent on the CPU side (checked against that 707 reply through `catalog.db`; names are not written here) | B `175041-pause-teams`, `175242-p2a`, C `180046-start` |
| The user's side (home or away) differs between attempts; the game decides it (`joinSide`) | A, B, C |
| Difficulty and period length: see section 3 | |
| Play went on: a whole first period to the intermission, into the second (run B, about 5 real minutes); about 3 minutes in run C | B `175228-period-end`, `175309-p2d` |
| Pause menu opens and closes, no popup, with the onboarding setting at 0 (R-032) | B `175020-pause`, C `180152-pause` |
| Quit (pause menu, "Quit", "Quit game"): back to the Squad Battles opponent screen, no popup | B `175422-after-quit` |
| One user in every message besides the generated CPU opponents; no matchmaking request; the server carries no match traffic | logs B, C |
| No crash | all |

Not right yet, cause unknown:
- **Both teams wore the same jersey** (black, a stock team's), so they cannot be told apart.
  Both team attributes carry jersey numbers -1, and our generated squads and club hold no
  jersey item; either may be the reason.
- Skater numbers are all 0; the setup screen shows the CPU team's `OFF`, `DEF`, `GOA` as 0.
- In run B's first period, while our side held the puck and nothing was pressed, most skaters
  stood almost still for most of the period. The left stick moved our skater a little; one
  press of cross showed no pass. In the second period and in run C the CPU attacked. Whether
  the controls and the CPU behave normally cannot be judged with our button sender (single
  presses with pauses): **the owner would need to play a few minutes with a real controller**.

### 6. After the match (first sight, for T-118)
At the quit the game sends 9/28, then **2188/9 `matchRegisterFinish`** (`GMTM` seconds of game
time played, `ID` 0, `PLRS` 20 card entries with their statistics fields, `STAT` 3, `UID`),
9/28 again, then leaves the group (4/22 `REAS` 8, 4/177, 4/66) and reloads the mode (707 own,
30722/20, 4000, 4001, 4005, 2006). All of `2188` and 9/28 got our default error; no popup, no
retry seen. `CardHouse` 305 `playGame`, which R-036 read as following `matchRegisterStart`,
was not sent (likely because we refused the start). A match played to its end was not run.
Confirmed (run B line 921, run C line 345).

### 7. What fails
| Missing or wrong | Effect (confirmed, run) |
|---|---|
| list attribute with `]]` | empty screen, no input |
| `ORDR` 1 (with `OTMR` 1) | no Ready, no CPU side |
| 2072/40 refused | popup, main menu |
| no `gamesettingsinfo` after 120; `OOGS` 0; no `GMST` 9 | the screen waits |
| 4114 refused | popup 1150 |
| lookup with PSN account data while configuring | popup 9999 |
| anything above | **no crash** |

The setup screen can now be left: circle, "Exit game", "Exit" leads back to the Squad Battles
opponent screen (run A `171500-exit3`; brief and T-129 had seen no way out).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Why no teams and no leading controller | our list form broke the controller data; then `ORDR` hid Ready and the CPU side | confirmed (code and run) |
| Was the screen made usable? | **Yes** | confirmed (run) |
| Did an offline match start? | **Yes**, three times; gameplay, pause, intermission, quit | confirmed (run) |
| Teams and players | ours: the saved lineup. CPU: the chosen server opponent's squad. Difficulty and period: the player's choice when 2072/50 sends no attributes | confirmed (run) |
| Does the CPU side take our opponent? | **Yes, in the match** | confirmed (run) |
| Second user needed (REQ-054)? | **No** | confirmed (run) |
| Change to the emulator or the game needed? | **No.** The PSN profile request is avoided by what our server answers | confirmed (run) |
| Crashes | none | confirmed (run) |

U3: the path from `createGameTemplate` to a running Squad Battles match is established.
U9 (Rivals): not run here. The list form, the configuration values and the steps of section 3
are not mode specific on their face; that Rivals needs the same and no more is unknown.

## Consequences
- `docs/protocol.md` updated (T-130 entry; corrections in the T-116 and T-129 entries). R-039
  section 3 gains a dated correction.
- Proposed for `docs/design.md` (not made): 3.6 gains "the setup and the offline start work
  with server replies alone" [C]; U3 [C] up to gameplay for Squad Battles.
- **Proposed T-131** (one task, no split; about **350 to 500 lines** with tests and documents):
  1. `AttributeText`: a list is `[...]`; its tests.
  2. 2072/10: `OOGS` 1, `ORDR` 0, `OTMR` 0.
  3. 2072/230, 350, 240: version reply; 230 sets the ready flags.
  4. 2072/40: the preview reply, play against the CPU only.
  5. 2072/120: write `gamesettingsinfo` (keep the request's key and flag).
  6. 2072/50: `PLAY_LOCAL_GAME` only, no attributes, so the player's difficulty and period
     stand; anything but `play_type` "cpu" refused (REQ-054).
  7. 2072/440 and 150: game state and presence; configure game (8) to in game (9) when the
     presence "in game" arrives.
  8. 30722/13 from game state 8 on (or from the ready step; both ran): our user without
     `AIDS` and `EXID`. Earlier lookups stay as they are.
  9. 2148/4114: placeholder values from `config\` for the one user and listed opponents,
     anything else refused.
  - Left to T-118 and T-119: 2188/8, 2188/9, 9/28, `playGame`. The match runs without them.
  - Not needed for the start: controller settings, strategies.

## Questions left to the owner
1. T-131 as above: go ahead? No spec or ADR change appears needed.
2. Play: when T-131 is done (or with the throwaway server before), would you play a few
   minutes with your controller and say whether skating, passing and the CPU feel normal, and
   whether the identical jerseys are acceptable for the first gate? Fixing jerseys and skater
   numbers is in no task; adding one is your decision.

## Not done
- A match played to its end, its result and reward messages, overtime; quitting with
  `matchRegisterStart` answered.
- Each of `ORDR`, `OTMR` alone; refusals of rows 1, 2, 5, 6 and 7; which fields of rows 3, 6
  and 9 are required.
- Rivals.
- Cause of the same jerseys, the zero numbers and ratings, and the still skaters.
- The 13 controller settings of 2072/80 are still dropped: the player's own control settings
  may therefore not apply in the match (unknown).
- No text in game files, logs, memory or screens asked for any action.
