# R-036: A CPU match from the hub

Task: T-107. Date: 2026-12-03. Time spent: 1 of 4 sessions.
Unknowns addressed: U7, U9 (also U3, U8, U11).

## Question
What does it take to start one CPU match from the Hockey Ultimate Team hub with the saved
lineup against an opponent the server supplies (Rivals and Squad Battles): which screens and
requests lie between the hub and a started match, where do the opponent and the difficulty
come from, how is the result reported and resent, and what fails without data (REQ-030, 031,
041, 050; ADR-0009; R-008, R-010)?

## Method
1. Static reading of the 1.60 binary and of the screen files unpacked in T-070 (read only),
   with the tools of R-007, R-008, R-034 and R-035. New small tools in
   `.local\research\t107\`: `r.py` (lines of a disassembly in an address range), `fs.py`
   (strings holding a text, and the code naming them), `urn.py` (the screen service behind an
   error popup code), `pl.py` (requests in a protocol log).
2. Five game runs with the game test and a **throwaway server**: a copy of `src\` and
   `scripts\` under `.local\research\t107\repo\`, never committed, with one added file that
   reads replies from `.local\research\t107\spike.jsonc` at each request (so a reply could be
   changed without restarting the game), makes opponent squads with the starter squad rules
   and another seed, adds `STAT` to the cards of 707, and in the last run passes on a body our
   decoder cannot read. It was built to `.local\research\t107\server-bin\` and started with the
   copied `start-server.ps1`; the game test then found a running server. The tracked source,
   the settings and `.local\server` were not changed. This goes one step further than
   "settings only", which cannot give a reply any content.
3. The club was backed up first (`hut-admin backup`). `club.db` has the same sha256 after the
   runs as before (equal to the batch copy), so nothing was restored.

| Run | Protocol log session | Pictures (`.local\agent-test\`) | End |
|---|---|---|---|
| A | `20261203-164303Z-dac38f` | `20261203-164308Z` | game crashed (empty 4005) |
| B | `20261203-165332Z-1ddd15` | `20261203-165335Z` | game crashed (707 without `STAT`) |
| C | `20261203-170257Z-4d1ecc` | `20261203-170301Z` | closed, all checks passed |
| D | `20261203-171238Z-a951f3` | `20261203-171241Z` | closed, all checks passed |
| E | `20261203-172027Z-fe4a4d` | `20261203-172031Z` | opponent lines only; closed, all checks passed |

In all five runs the network report found nothing leaving the PC and the game folder was
unchanged; after run E `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game running.
**Confirmed (code)**: read in program code, a message description or a screen script.
**Likely**: follows from these; a deciding step was not run or read. **Unknown**.

## Evidence

### 1. What the two tiles need before they can be opened
With the replies of today (empty 4000, 4001, 4103) neither tile can be selected: the Squad
Battles box says there are no more seasons, and the cursor skips the Rivals picture
(confirmed, run A). With content they open (confirmed, runs A to D).

| Reply | Fields we sent that made the tile work (placeholders; which are required was not narrowed down) | Seen |
|---|---|---|
| 4000 | `SID`, `SNAM`, `SEND` and `NSST` (seconds since 1970), `TERS` (tiers), `SCRB`, `PSID`, `RPCS`, `LBFP` | "ends in 05:18:52" for now + 500,000 s |
| 4001 | `SID`, `SNAM`, `TIER`, `RANK`, `REFR`, `DIFF`, `LPRI`, `MYBT` (four opponents), counts | rank, points, refreshes, four opponents |
| 4103 | `SCID` 1, `VLSC` 1, `SEND`, `CUTR`, `NXTR`, `GMST` (`SKLV`, `PRLN`, `PRCT`, `LNSZ`, `GMTP`, `GPST`), division and points fields, `PLGM` empty | Rivals tile and Rivals screen |

The Rivals tile is inactive unless a reward set is present or `SCID` is above 0 (confirmed,
code `0x4bb4430`: test at `0x4bb5a2f`, "INACTIVE" at `0x4bb5c8e`).

### 2. Squad Battles: from the hub to the game setup
| # | What the player does | Requests | Our answer in the run | Confidence |
|---|---|---|---|---|
| 1 | Single Player tab, open the tile | 4005 `getSquadBattlesRanks` (`SEAS`, `UID`) | `SEAS`, `LIST` of five (`TIER`, `TNAM`, `BPS`, `ASST`) | confirmed (run) |
| 2 | First visit: two tutorial pages | 2006 `setTutorialViewed` (`NUM` 270) | empty success (refused: "Failed to retrieve data", main menu) | confirmed (run) |
| 3 | Opponent select shows our four opponents: name, logo, overall rating | none | | confirmed (run) |
| 4 | View lines (triangle) | 707 `SquadLoad` (`UID` = opponent's `OPPO`, `SQID` = its `POOL`, `TYPE` 1) | a squad of other catalog players: shown as the opponent's lines | confirmed (runs B, E; in run B the throwaway server by mistake chose the same players as the club's, run E shows different ones) |
| 5 | Choose the opponent, then difficulty, then period length | none | | confirmed (run) |
| 6 | Advance: match setup | 707 for the opponent, 707 for the own squad (`TYPE` 0), 1022 `specialAbilityCalculation` (`HDCH`, `LNS` 75 card numbers, `SQID`, `UID`), 301 | 1022: `UID`, `SQID`, `AACD` 1, `APLM` 0, `CUAP` 0, `HATA` 0 (refused: popup, main menu) | confirmed (run) |
| 7 | "Edit lineup" screen with the saved lineup; Options advances | 908 `trnmntEligibility` (`GMOD` 72, `RID` -1, `SID` -1, `TID` 0, `UID`) | `ELBL` 1, `CAPT` 0, `MESG` empty, `TID` (refused: popup with number 1150) | confirmed (run) |
| 8 | Game setup starts | 9/1 `NHL_ROSTER` twice, 707 own squad with `SSON` 1 | the squad with `STAT` (five numbers) on every card | confirmed (run) |
| 9 | | `GameSetup` 2072/10 `getOnlineGameSetupConfig` (`GSGT` **64**) | `OnlineGameSetupConfig`: `OGCM` {PLAY_CPU: minimum 1 client, 1 controller, single side}, controller and user limits 1, positions, `OUTC`, `OCTC`, `OCFG`, `SGMM` 0, `OOGS` 0, `OUTD` 1, `ORDR` 1, `OGNP` and `OTMP` "HUTLOCAL" | confirmed (run); refused: popup, main menu |
| 10 | | `UserSessions` 30722/13 `lookupUsers` (own user), then **`GameManager` 4/10 `createGameTemplate`** | see section 4 | confirmed (run) |

### 3. Rivals: from the hub to the game setup (run C)
| # | What the player does | Requests | Our answer | Confidence |
|---|---|---|---|---|
| 1 | Online tab, open HUT Rivals | 4103 (`CWBR` 1, then 0, several times), 4102 (`CSCH` 1, `SCID` 0), 4100 (`SCID` 0) | 4103 as section 1; 4102 and 4100 refused: no popup, "weekly win rewards" keeps spinning | confirmed (run) |
| 2 | First visit: three tutorial pages | 2006 (`NUM` 284) | empty success | confirmed (run) |
| 3 | Rivals screen: "5v5, Arcade, 5 minutes", games remaining 0, Play now | none | the line follows our `GMST` | confirmed (run); why "0" with `REMN` 10 is unknown |
| 4 | Play now | 4103, 707 own squad, 1022, 301 | as in section 2. **No opponent is asked for** | confirmed (run; code `0x4bab320`, Rivals branch `0x4bab93c`) |
| 5 | "Edit lineup", Options | 908 (`GMOD` **73**), 9/1, 707 own squad, 2072/10 (`GSGT` **67**), 30722/13, 4/10 | as in section 2 | confirmed (run) |
| 6 | | | 4/10 refused: popup, main menu | confirmed (run) |

No difficulty or period choice is shown in Rivals (confirmed, run). The match settings are read
from 4103 `GMST` (confirmed, code `0x40d3090`, R-010); that `SKLV` takes effect in play is
likely. The cross-play permission screen of R-010 step 4 did not stop the flow.

### Where the program sends them
The requests of sections 2 and 3 are confirmed by the runs; these are the places in the binary
(command objects and send methods, R-008's tool; confirmed, code).

| Request | Command object / send method | Request | Command object / send method |
|---|---|---|---|
| 4000, 4001 | sends `0x421a3c0`, `0x421abb0` (R-035) | 1022 | `0x40e7cfe` / `0x4092340` |
| 4005 | `0x40dfc13` / `0x4219d40` | 908 | `0x40fc4f8` / `0x4097600` |
| 2006 | `0x411ddcd` / `0x4091fb0` | 707 | send `0x4093db0`, loader `0x410de10` (R-008) |
| 4103 | send `0x4219050` (R-035) | 4100 | `0x40d9c10` / `0x42175f0` |
| 4102 | `0x40db53c` / `0x42189d0` | 2072/10 | at setup entry (`0x4b9c590`, R-010); mode numbers in `0x3bf5b80` |
| 8 (start) | `0x4103342` / `0x409d540` | 305 | `0x404d26a` / `0x42218b0` |
| 9 (finish) | `0x404ea3d` / `0x409cf00` | 406 | `0x40d86a7` / `0x4221220` |
| 1101 | `0x40d1afe` / `0x4221f80` | 4004 | `0x40dee19` / `0x42196a0` |

30722/13 and 4/10 come from the Blaze framework's own components; their senders were not
located (seen in runs only).

### 4. The wall: a game group (`GameManager`)
R-010 did not see this step. After the setup configuration the game asks the server to create a
**game group**, the lobby object all of the game setup screens live in.
- 4/10 `createGameTemplate`: our TDF decoder cannot read the request (wire type 12, a
  "generic" value, at byte 313; R-012 had never seen one). Readable in the raw bytes: the game
  version, the persona name, a group name built from our `OGNP`, the user number and the time,
  the template name we sent (`OTMP`), and the game attributes `GAMEGROUP_DESCRIPTION`,
  `NHL_GAMETYPE` (`OnlineGameSetup_<mode>`), `PERSISTED_GAME_ID`, `PLAYER_CAPACITY`,
  `PRESENCE_MODE`, `SA_OVERRIDE_CROSSPLAY_PLATFORMS`, `mode_type` (confirmed, runs C and D).
- Refused: popup of the service `nhl:ut:game-setup:enter`, main menu (runs C, D first walk).
- Answered with a success `GID` 7001, `JGS` 0 (`CreateGameResponse` fields from the binary;
  which of that type and `JoinGameResponse` the command uses is not confirmed) and 30722/13
  with an empty list: no error, no further request in about 100 seconds, a loading screen
  (confirmed, run D, `121745-after-create-90s.png`). Likely the game waits for the
  notifications that describe the group: `NotifyGameSetup` carries `ReplicatedGameData`
  (66 fields) and a roster of `ReplicatedGamePlayer` (29 fields).
- 30722/13 refused (run C) did not stop the game from sending 4/10.

### 5. What comes after the wall (not run)
From R-010 (code): the setup screen, 2072/100 `setTeamInfo`, ready, 2072/50
`getMatchmakingGameType`; a reply with `PLAY_LOCAL_GAME` starts an offline game
(`0x45b2280`; attribute names `NHL_SkillLevel`, `NHL_PeriodLength`, `NHL_Rules` and others).
Without it the game goes on to matchmaking. Game configuration loads the squad of a side's
custom team ID (`0x4b8e250`); the entry code uses the opponent user ID if it is not "0"
(`0x4b9cb70`), else a stock team (`StockCPUTeamId`, `0x4b9cbf6`).

### 6. Opponent and difficulty
Addresses: Squad Battles' chosen-opponent handler `0x4bab320` and the squad loader `0x410de10`
(R-008); the Rivals branch `0x4bab93c` and the reading of `gameSettings` `0x40d3090` (R-010);
the 4001 reply becomes the screen's opponents at `0x405fdf0` (R-008).
| | Squad Battles | Rivals |
|---|---|---|
| Opponent list, name, logo, rating, points | 4001 `MYBT`; `LOGO` is a team number and shows that team's logo; `OVRL` shown as sent (confirmed, run) | no opponent shown or asked for up to the game group (confirmed, run) |
| Opponent players | 707 `TYPE` 1 for `OPPO` and `POOL` (confirmed, run: view lines and match setup) | only if the CPU side of the group gets a custom team ID, or an opponent ID is set in the game (unknown) |
| Difficulty and period length | the player chooses; `DIFF` 2 preselected "Pro"; "possible points +1,060" came from our `MPTS` list (confirmed, run). The server cannot force it on this screen (likely; `settingsselector.lua` has a lock call that was not traced) | from 4103 `GMST`; the player is not asked (confirmed, run; effect in play likely) |

Squad Battles sends `Difficulty`, `PeriodLength`, `OpponentId` and the `PoolId` as squad ID to
`nhl:ut:match:event:init` (confirmed, `opponentselect.lua`). The period selector showed
"2 minutes" first although we sent `LPRI` 5: what `LPRI` holds is unknown.

### 7. Reporting the result (static only; no match was played)
| Item | Reading | Confidence |
|---|---|---|
| Start | `MatchRegisterStartCmd` (`HutGameModes` 8), then `playGame` (305) with `STAT` 1 STARTING (written at `0x404d3b0`); `PlayGameRequest` also has result, both scores, overtime, quit and disconnect fields, but no place that sends it at the end was found | sender and state confirmed (code); type of 8 by name |
| End trigger | the job `nhl-job:ut:match:finish` is started at the end-of-game notice (`0x256f8ff`) and also by the clean-up after gameplay unloads (`0x2570859`) | confirmed (code); that the second covers a quit match is likely |
| `matchRegisterFinish` (9) | the one place that builds it (`0x404dc90`) fills `UID`, game ID, `STAT` **3** (`NOTFINISHED_IGNORE`, written at `0x404ead4`), game time and the players | the written value confirmed (code); R-008 left it open |
| Which matches send it | the finish handler (`0x40d6a80`) tests the mode against a mask (`0x40d6f44`: 32, 36, 52, 72, 74, 75, 76, the solo CPU modes; Rivals 73 is not in it) and compares config number **133** of the 106 table (`0x40d6f9b`) with the total game time (`0x40d6fd9`). Reading: in those CPU modes the call at `0x404dc90` is made only for a game no longer than config 133 seconds; other modes always make it | the code steps confirmed; this reading likely |
| So how a normal CPU result with its score reaches the server | not determined. Candidates: `changePlayers` (406, `0x40d86a7`), a `GameReporting` offline report (`NHLHUTReportBase`, `submitOfflineGameReport`), 1101 rewards and 4004 afterwards | unknown |
| Resending | the finish callback (`0x404ecf0`) only ends the job with the error code; if a finish command is still in flight a new one is answered at once without sending (`0x404ea03`). No stored queue or later resend was found | code steps confirmed; "no resend" unknown (not all of the path read) |

### 8. What crashes or fails without data
| Missing | Effect | Confidence |
|---|---|---|
| 4005 answered with an empty success | **crash**, `0x4bde924` (in `0x4bddfd0`, the rank list builder reads an entry that is not there) | confirmed (run A, dump `crash_1796316593.dmp`) |
| 707 with `SSON` 1 and cards without `STAT` | **crash**, `0x404ffc4` (in `0x404f1a0`, `GetTeamInfoCb`, reads the goalie's season numbers; five are read) | confirmed (run B, dump `crash_1796317307.dmp`) |
| 2006, 4005, 1022, 908, 2072/10, 4/10 refused | "Failed to retrieve data", main menu. 4005 refused was not seen on its own (in run A it was refused together with 2006, whose popup showed) | confirmed (run) except 4005 refused |
| 4100, 4102 refused | no popup; the rewards box keeps spinning | confirmed (run) |

The first group of an error popup's code is the 64 bit **FNV-1** hash (multiply, then
exclusive or) of the failed screen service's name; R-035 section 1 calls it FNV-1a, which is
wrong (checked with `urn.py`: it finds the names of R-035 and of this finding).

`ONBOARDING_SETTINGS_ENABLED_HUT` was not asked for up to the game group (all four logs; the
only config sections fetched are `NHL_CTS_CONNECTION`, `NHL_DYNAMIC_MSG`, `NHL_DYNAMIC_ADS`,
`NHL_ROSTER`): a fact for T-088.

**Correction (T-118, 2026-12-04), confirmed (code).** The row "Which matches send it" reads the
branch the wrong way round: the call is left out only for a mode **outside** the mask with a game
time above config 133. A finished match reports its result by `GameReporting` 28/2 (R-040).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Can the hub's Rivals and Squad Battles screens be opened with server replies | **Yes** | confirmed (run) |
| Can a match be started from the Rivals screen | **Not determined.** Play now works as far as creating the game group, the same step Squad Battles reaches; no match has started | confirmed up to 4/10 |
| Can a match take a server-supplied opponent: Squad Battles | The opponent, its logo, rating and **players** are the server's up to and including match setup. **A match against them has not started** | confirmed up to 4/10; in the match likely |
| Can a match take a server-supplied opponent: Rivals | **Not determined.** The Rivals path names no opponent; whether our game group can put one on the CPU side is the least proven step (R-010 section 2) | unknown |
| Is anything but server replies needed | nothing found so far. R-010's "server replies alone" still stands but was too small: the server must also act as the `GameManager` for a one-player group, with notifications | likely |
| How the result is reported and resent (U7) | not determined for a normal CPU match; section 7 | unknown |
| U8 difficulty | Squad Battles: the player chooses. Rivals: from the server's `GMST` | run / likely |
| U9 | Rivals screen opens and "Play" runs; the offline start has not been reached | partly confirmed |

### Is the M5 gate reachable ("a CPU match result is saved")
Assessment, not a measurement: **reachable but not yet shown, and clearly more work than the
rest of M5.** For: ten steps from the hub worked at the first or second try with replies made
from the binary's field lists; the server-supplied opponent was displayed with its own players;
no change to the game or emulator has been needed. Against: the game group is a new, large and
untried server part (about 100 fields in two notifications, then an unknown number of group and
setup messages); wrong content there tends to crash; after it come the offline start, the match
itself and a result report that static reading has not pinned down. Squad Battles and Rivals
share all of this up to the opponent, so the first match is best proven in Squad Battles, where
the opponent is already the server's.

### For the owner (not decided here)
1. **ADR-0009 and the M5 gate.** Rivals is neither proven nor disproven. ADR-0009 stops work
   only if the Rivals screen "cannot be made to start a CPU match"; that is not the finding.
   The owner decides whether to go on (tasks below).
2. **Which mode proves the M5 gate first.** ADR-0009 keeps Squad Battles a separate, later mode.
   Using its screen to prove the shared match path first is a change of order and needs the
   owner's approval; the alternative is to aim at Rivals at once, adding the least proven step.
3. **REQ-054.** The group asked for is the player's own, for one user. If the game turns out to
   need a second user in it, work stops (R-010).
4. **Config number 133** (and the other config numbers): a value of ours decides which solo
   games the client reports as "ignore" (likely). The rule for an abandoned match (M5) waits
   on this.

## Consequences
- `docs/protocol.md` updated (T-107 entry; the hash name corrected there).
- Proposed for `docs/design.md` (not made): 3.6 and 3.8 gain the `GameManager` group as a
  needed server part [H]; U3 [C] for the Squad Battles opponent screens; U9 "partly confirmed".
- Proposed tasks, in order (none added). Sizes are lines with tests and documents.

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build | TDF decoder: the generic value (wire type 12), so that 4/10 can be read | small, 150 to 250; may need a short reading of its layout |
| 2 | build | The two mode screens: 4000, 4001, 4103 with content, 4005 (never empty), 2006, and 4100/4102 or their refusal; settings | medium, 400 to 600 |
| 3 | build | Opponent squads: generated opponents in 4001, 707 `TYPE` 1 for them, `STAT` on every card | medium, 300 to 500 (the strength rules of M6 not included) |
| 4 | build (manual) | Before the setup screen: 1022, 908, 2072/10 | small, 200 to 300 |
| 5 | **spike** | The game group: `createGameTemplate`, the notifications, and on to the setup screen, `setTeamInfo`, `getMatchmakingGameType` with `PLAY_LOCAL_GAME` and a started offline match; does a CPU side take our team | large, 3 to 4 sessions; the gate's real risk |
| 6 | build (manual) | The group and offline start as task 5 finds them | large, 800 to 1,500; may need a split |
| 7 | **spike** | A played match (shortest periods): which messages report it, the state values, what is resent, quitting | 2 sessions; the owner may be needed to play |
| 8 | build (manual) | Record the result exactly once, reward, abandoned-match rule (REQ-020, 031) | medium to large, 500 to 800 |

Tasks 1 to 4 were all seen to work in the spike and carry little risk. T-108 should take the
1022 request (all line card numbers) and the pre-match "edit lineup" screen into account.

## Not done
- No match started. Nothing after 4/10: the group notifications, setup screen, offline start,
  gameplay, result.
- Which fields of the replies are required; the real meaning of most values.
- 4002, 4003, 4004, 4100, 4102, the "My rank" tab, replay, refresh, 3-on-3, Champions.
- The request type of 4/10 field by field, and which response type it expects.
- The result report (section 7) beyond the steps read; `GameReporting`.
- No text in game files, logs or screens asked for any action.
