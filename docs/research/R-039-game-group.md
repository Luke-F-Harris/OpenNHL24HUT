# R-039: The game group, to a started offline CPU match

Task: T-116. Date: 2026-12-04. Time spent: 1 session of the 4-session box (one long session,
five game runs).
Unknowns addressed: U3, U9 (also U7: not reached).

## Question
What takes the game from `createGameTemplate` (reply and notifications) through the setup
screen, `setTeamInfo` and `getMatchmakingGameType` with `PLAY_LOCAL_GAME` to a started
offline match, and does the CPU side take our opponent (R-036 sections 4 and 5, R-010)? What
does it mean for Rivals?

## Answer in short
- **The game setup screen was reached**, from Squad Battles and from Rivals, with server
  replies and one more configuration name. No change to the game or the emulator.
- **No offline match was started: not determined.** The screen stays empty of teams and
  takes (in Squad Battles) no input, so the ready step and `getMatchmakingGameType` were
  never sent. The cause is not found.
- **The CPU side takes our opponent as far as the setup screen.** In Squad Battles the game
  itself puts the chosen server opponent on the other side and loads its squad from us. In
  both modes a team the server writes there is taken over and its squad is asked from us.
- **No second user was needed** (REQ-054 not triggered). Nothing crashed.

## Method
1. Static reading of the 1.60 binary (read only) and of the screen files unpacked in T-070,
   with the tools of R-007, R-034 to R-036 and T-088. New small tools in
   `.local\research\t116\`: `jt.py` and `jtm.py` (jump tables), `imm.py`, `strs.py`, `vt.py`,
   `vtd.py`, `rel.py` (strings, constants, method tables), `hs.py` (which name an error popup
   code holds). Message layouts: `t034\extract.py` (`types.txt`, `types2.txt`,
   `gs_types.txt`). GameManager notification numbers: the name function `0x76cdd60`, table
   `0x90b8cd4` (`gm_notif.txt`).
2. Five game runs with the game test and a **throwaway server**, never committed: a copy of
   `src\` and `scripts\` under `.local\research\t116\repo\` with one added file that reads
   replies and notifications from `.local\research\t116\spike.jsonc` at each request, keeps
   the group's attributes, and sends the notifications of `push.jsonc` at the next ping (so
   attributes could be changed while a screen was open). Settings: a copy
   `.local\research\t116\hut.jsonc` with one added configuration pair (section 2) and an
   absolute `paths.local_root`; `config\hut.jsonc` was not changed. Walks: `boot.sh`, `sb.sh`,
   `re.sh`, `try.sh`, `mkpush.py` in the same folder.
3. The club was backed up first (`.local\data\backups\club-20261204-191349Z.db`).
   `club.db` has the same sha256 after the runs as before (equal to the batch copy), so
   nothing was restored.

| Run | Protocol log session | Pictures (`.local\agent-test\`) | What it got to |
|---|---|---|---|
| A | `20261204-191356Z-dd4f66` | `20261204-191400Z` | the group is accepted and left again: popup 21026 |
| B | `20261204-192915Z-ad4569` | `20261204-192920Z` | `onJoinGameSetupGroup`, the version wait, `addController` |
| C | `20261204-195504Z-8c5703` | `20261204-195508Z` | the setup screen (`145912`) |
| D | `20261204-200350Z-b34c9d` | `20261204-200354Z` | the setup screen; attributes changed while open |
| E | `20261204-201125Z-348760` | `20261204-201129Z` | the CPU team changed by the server; Rivals setup screen |

For all five runs `net-report.ps1` (strict) exits 0 (only the known router search) and
`snapshot-game.ps1 -Compare` exits 0 afterwards. All five closed normally.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game
running. **Confirmed (code)**: read in program code, a message description or a screen
script. **Likely**: follows from these; a deciding step was not read or run. **Unknown**.
Which message type a command uses is taken from names and matching field tags; where the run
accepted our reply or the request decoded with those tags this is called confirmed (run).
What EA sends is unknown everywhere; every value below is our own.

## Evidence

### 1. The group: `createGameTemplate` and what follows
Words: a **game group** is Blaze's lobby object. The game setup screens live in one. A
**notification** is a message the server sends without being asked.

| # | Game sends (component 4 `GameManager`) | Server answered | Confidence |
|---|---|---|---|
| 1 | 10 `createGameTemplate` (R-036) | reply `GID` (new number), `JGS` 0; then notification 20 `NotifyGameSetup` | confirmed (run). The reply type is likely `JoinGameResponse` |
| 2 | 65 `meshEndpointsConnected` | empty success; notification 30 `NotifyPlayerJoinCompleted` (`GID`, `PID`, `TIME`) | confirmed (run) |
| 3 | 15 `finalizeGameCreation` (`GID`, `NPSI` empty) | empty success; 71 `NotifyPlatformHostInitialized` (`GID`, `PHID`, `PHST` 0), 100 `NotifyGameStateChange` (`GSTA` 130 pre-game), 30 again | confirmed (run); which of the three are needed is unknown |
| 4 | 177 `updatePrimaryExternalSessionForUser`, three times | empty success (refused in run A) | confirmed (run) that the flow went on with success; effect of refusing unknown |
| 5 | on leaving: 22 `leaveGameByGroup` (`REAS` 8), 177, 66 `meshEndpointsDisconnected` | empty successes; 40 `NotifyPlayerRemoved` | confirmed (run) |
| 6 | 2 `destroyGame` (`GID`, `REAS` 1), when a new group was given the number of an earlier one | reply `GID` | confirmed (run): **every group needs a new number** |

`NotifyGameSetup` that was accepted at the first try (type names from the binary; which
fields are required was not narrowed down):

| Part | Fields |
|---|---|
| `GAME` (`ReplicatedGameData`, 66 fields) | `ADMN` [user], `ATTR` (the text and number entries of the request's `TMPA`, numbers as text), `BCPL` [20], `CAP` [1,0,0,0], `CPLY` 0, `CPOV` [20], `CTIM`, `GGTY` 1 (group), `GID`, `GNAM` and `PGID` (the request's `PERSISTED_GAME_ID`), `GPVH` 1, `GSET` 0, `GSID`, `GSTA` 1 (initializing), `MCAP` 1, `MNCP` 1, `NTOP` 255 (network disabled), `PHST` and `THST` (`CONG`, `CSID` 0, `HPID`, `HSES`, `HSLT` 0), `PRES` 0, `QCAP` 0, `RNFO` (`CRIT` {"": {`RCAP` 1}}), `SEED`, `TAME` (template name), `TCAP` [1], `TIDS` [65534], `UUID`, `VOIP` 0, `VSTR` (the request's `GVER`) |
| `PROS` (one `ReplicatedGamePlayer`) | `AIDS` and `PNET` (copied from the request), `CONG`, `CSID` 0, `EXID`, `GID`, `NAME`, `PID`, `SID` 0, `SLOT` 0, `STAT` 2 (connecting), `TIDX` 0, `TIME`, `UID` |
| `REAS` | union member 0 `DLSC` (`DCTX` 0, create game) |

`CONG`, `HPID`, `HSES`, `PID`, `UID` were all our user number.

### 2. A configuration name the game needs: `GAMESETUP_MODE_KEY`
After steps 1 to 3 the game checks the group's mode (`0x50b9bd0`, "playgroup join
completed"): it reads the game attribute whose **name** is the online setting
`GAMESETUP_MODE_KEY` (read at `0x509dba9`, listed in R-020) and requires its value to be
`OnlineGameSetup_<mode>` (format at `0x509dca8` and `0x50b6c84`; comparison
`0x50b9e6d` to `0x50b9ea3`, failure code 22 at `0x50b9ec0`). Confirmed (code).

| `preAuth` configuration | Result (confirmed, run) |
|---|---|
| name not sent (run A) | the group is left at once; "Failed to retrieve data", middle code 21026 |
| `GAMESETUP_MODE_KEY` = `NHL_GAMETYPE` (runs B to E) | the game sends GameSetup `onJoinGameSetupGroup` |

`NHL_GAMETYPE` is our choice: it is the attribute of the request that already holds that
value. Error popup codes: the middle group is a **decimal** number (21026 = `0x5222`, "the
group may be valid but the mode is not", mapping at `0x3c32810`; a refused request shows 9999,
the game's "internal error").

### 3. GameSetup (component 2072): requests, a version number, and attributes
Each change the game asks for is answered with `GameAttributeVersionResponse`: `GIVL`
[{`GRUP` group, `VINF` {`VNUM` n}}]. The game then waits until the game attribute `version`
of that group is at least n (reply handler `0x507e880`, attribute listener `0x5080750`,
reader `0x507fd90`); the server publishes it with notification 4/80
`NotifyGameAttribChange` (`ATTR`, `GID`). Confirmed (code and run).

**Time limit.** The wait ends after `GSOT` of the 2072/10 reply, **in milliseconds**
(confirmed, run: with 30 the group was left within about 70 ms and the game showed "Invite
failed: This session cannot be joined"; with 30000 the same happened after 30.0 s when no
usable version arrived). Our setting `blaze.match_setup.operation_timeout` is 30 and its
comment says "likely seconds": it is wrong and must be fixed in the build (not changed here).

**Attribute text form** (reader `0x5077d90`, `0x50783c0`, `0x5078160`, `0x50789b0`): the
values of a message in tag order, separated by commas, without names; numbers, booleans and
enumerations as decimal numbers; text in quotes; a message inside another as `{...}`; a list
inside a message as `[...]]`; a long value is split over several attributes (see the
correction below). The outer message has no brackets.

**Correction (T-129, 2026-12-04), confirmed (code).** This note first said that a value longer
than 256 characters is split over `name_1`, `name_2` and so on. The readers do otherwise: they
read the attribute `name`, and only if that piece is exactly **257** characters long (`strlen`
compared with `0x101`) do they append `name_0`, then, if that piece is 257 long too, `name_1`,
and so on. The index starts at **0** (register cleared before the first formatting with
`"%s_%d"`, `0x9457042`). Seen alike at `0x507797d` (`controllersinfo`), `0x5079a9e`
(`gamestateinfo`), `0x507ff5e` (`version`), `0x507d3dc`, `0x50811de`, `0x508223d`,
`0x5088da5`, `0x5099b5d`, `0x50a497e`, `0x50ab2ce`. The readers also skip a leading `<...>`
of a piece (meaning unknown). Not run: no value our server sends is that long.

**Correction (T-130, 2026-12-04), confirmed (code and run).** A list inside a message is
written `[...]`, not `[...]]`. The second bracket made the game drop the whole controller list,
which is why the screen of section 6 was empty (R-042 section 1).

| Part of the form | Confidence |
|---|---|
| outer message without brackets, comma-separated numbers | confirmed (run: `version`, `teaminfo_<side>`) |
| text, inner messages, inner lists, splitting | confirmed (code) only; our one use of them (`controllersinfo`) showed no effect |

| Attribute | Of | Message type | Value sent | Seen |
|---|---|---|---|---|
| `version` | game | `VersionInfo` (`VNUM`) | `n` | works (run) |
| `teaminfo_0`, `teaminfo_1` (home, away) | game | `TeamInfo`: `AJID`, `CTCX`, `CTID`, `HJID`, `ICSL`, `LGID`, `TGEN`, `TMID` | as the game's own `joinSide` and `setTeamInfo` | works (run, section 5) |
| `gamestateinfo` | game | `GameStateInfo`: `ARFL`, `GGTP`, `GIVR`, `GMST`, `GMTY`, `GVDS`, `HRFL`, `HTOB`, `IJAB`, `ISRL`, `MMUI`, `NGMT`, `PVGS`, `SAGR`, `TGT`, `TSTM`, `XPLE` | `0,0,0,2,1,2,0,0,1,0,<user>,<mode>,0,0,0,0,0` | sent; no effect observed |
| `challengeinfo`, `startinglinesinfo_<side>` | game | | from the requests (key forms guessed) | no effect observed |
| `controllersinfo` | player (4/90 `NotifyPlayerAttribChange`) | list of `ControllerInfo` (23 fields), each `{...}`; key confirmed (code, `0x5077720`) | one controller | **no effect observed** |
| `presencestate`, `userinfo` | player | | `0`; a `GameSetupGroupUserInfo` | no effect observed |
| other names in the binary (`0x943f877` to `0x943f992`): `arenainfo`, `linesinfo`, `strategiesinfo`, `gamesettingsinfo`, `groupstatsinfo`, `playerstatsinfo`, `requiredusers`, `gamestipulationinfo`, `objectiveinfo`, and others | | | not sent | unknown whether needed |

### 4. The sequence reached (confirmed, runs C to E)
| Order | Request (2072 unless said) | What it carried | Squad Battles | Rivals |
|---|---|---|---|---|
| 1 | 60 `onJoinGameSetupGroup` | group, mode (`NGMT` 64 or 67), controller, user, empty home and away team | yes | yes |
| 2 | 70 `addController` | device 0, platform 20, our user; empty display name | yes | yes |
| 3 | 30722/13 `lookupUsers` | own user (answered with one user) | yes | yes |
| 4 | 80 `setControllerSettings` | 13 settings | yes | yes |
| 5 | 90 `joinSide` | `SIDE` 0, `FVTI.CTID` = own user | yes | yes |
| 6 | 100 `setTeamInfo` | `SIDE` 1 | `CTID` = **the chosen opponent's user number** | `CTID` 0, `TMID` 0, jerseys 10 and 11: no custom team |
| 7 | 380 `setChallengeGameInfo` | `CHAL` {`CHAL` 1} | yes | no |
| 8 | 370 `setStartingLinesInfo`, 400 `setStrategyInfoList` | side | both sides | side 0 |
| 9 | 110 `setValidityFlag` | `HOPV` 1, `VLDS` 2 | yes | yes |
| 10 | 2148/707 `SquadLoad` | opponent, `SQID` 11 (its pool), `TYPE` 1 | three times | not asked |

Every one of 60 to 110 and 370 to 400 was answered with a version reply and the attribute
notification. Nothing else was sent while the screen stayed open.

### 5. Whose team the CPU side gets
| Test (while the setup screen was open) | Result (confirmed, run) |
|---|---|
| D: `teaminfo` of both sides changed to stock team numbers | no squad request |
| D: `teaminfo_1` back to the opponent | 707 for that opponent, twice |
| E: `teaminfo_1` changed to **another** listed opponent (2000000102) | 707 for 2000000102 with `SQID` 11 (the squad number of the first, not its pool), `TYPE` 1. Our server refused the unlisted pair; popup of the screen service `nhl:ut:game-setup:team-info:get`, group left |
| E, Rivals: server wrote `teaminfo_1` with `CTID` 2000000101, `CTCX` 3 | 707 for 2000000101 with `SQID` 0, **`TYPE` 0**. Our server answered type 0 with the club's own squad, so which team that side would then show was not tested |

So the other side's team is what the group's attributes say, and the server writes them. In
Squad Battles the squad number comes from the game's own match information, so the server
cannot swap opponents there without matching it; it does not need to.

### 6. The setup screen
Both modes reach "Hockey Ultimate Team game setup" with "VS" and "Select sides"
(`20261204-195508Z\145912-after.png`; Rivals `20261204-201129Z\151812-rv-after.png`).

| Observation (confirmed, run) |
|---|
| No team panel on either side (own or opponent); one controller entry with no name |
| Squad Battles buttons Back, Mute, R3; left, right, cross, Options and circle sent nothing and changed nothing |
| Rivals also offers L2 "Matchmaking settings"; pressing it shows **"Game leader preparing settings"** and hides Back |
| Removing the player by notification removes "Select sides" and "Mute": the screen does react to the group |
| Changing `controllersinfo` (name, side, a second controller) changed nothing |
| No error popup and no crash while idle |

Reading (**likely, not shown**): the game does not see a controller of ours that leads the
group, so it neither takes input nor continues. The most likely cause is that our
`controllersinfo` is not accepted (wrong form or not applied); other attributes of section 3
that we did not send, or `gamestateinfo`, are also possible. Whether the empty team panels
have the same cause is unknown. The screen's data services (`hutgamesetupservice.lua`,
`basegamesetupservice.lua`) are the ultimate team team-info job for each side, controller
info, team selection, game state and configuration; a failing team-info job ends the screen
with an error (run E), so it did not fail while idle.

### 7. After the screen (not reached)
Ready flag (230), `getMatchmakingGameType` (50), a reply with `PLAY_LOCAL_GAME`, the offline
start (`0x45b2280`), gameplay, pause and result stay as R-010 read them. Nothing of it was
run. The onboarding setting of R-032 could not be watched.

### 8. What fails without data
| Missing or wrong | Effect (confirmed, run) |
|---|---|
| `NotifyGameSetup` | loading screen, nothing more (R-036) |
| `GAMESETUP_MODE_KEY` or the attribute it names | popup 21026 |
| 2072/60 refused, or no version in time | "Invite failed: This session cannot be joined" |
| `GSOT` 30 (today's setting) | the same, at once |
| a group number used before | the game destroys the new group, popup 21026 |
| 707 for the team on a side refused | "Failed to retrieve data" (`team-info:get`), main menu |
| anything above | **no crash** in any of the five runs |

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Requests, replies and notifications from `createGameTemplate` on | established up to `setValidityFlag` (sections 1 to 4); the ready step and later unknown | confirmed (run) up to there |
| Was the setup screen reached? | **Yes**, both modes; not yet usable | confirmed (run) |
| Did an offline match start? | **Not determined.** No match started; no reason found why it could not | |
| Team and players of each side | no match, so none on the ice. On the way: own side = own user's custom team (saved club; its lines were asked just before, 707 with `SSON` 1); Squad Battles CPU side = the chosen server opponent, whose squad of generated catalog players (T-113) the game loaded; the setup screen displayed neither | confirmed (run) for the requests |
| Does the CPU side take our opponent? | **Yes up to the setup screen**; in a started match likely | confirmed (run) / likely |
| Second user needed (REQ-054)? | **No.** One user, `PLAYER_CAPACITY` 1, one controller, network topology disabled; the only offered game type is play against the CPU. The two "mesh" requests report the game's link to its own group; the server sends no match traffic | confirmed (run) up to the screen |
| Change to the emulator or the game needed? | **None so far** | confirmed (run) up to the screen |
| Crashes | none | confirmed (run) |

### What it means for Rivals (U9)
Rivals uses the same group and the same requests and reaches the same screen (confirmed,
run). The game puts no opponent on the CPU side (`CTID` 0), but **a custom team the server
writes there is taken over and its squad asked from the server** (confirmed, run E). This was
R-010's least proven step; no emulator change or memory patch appears needed for it. Still
open: the squad request comes as `TYPE` 0 for the opponent's user (the server must answer by
user number, not by type); setting it right after the game's own `setTeamInfo` instead of
later was not tried; a started Rivals match is unproven; "Game leader preparing settings"
shows the same missing piece as Squad Battles.

### Is the M5 gate reachable
Assessment: **clearly more likely than after R-036.** The part that was "new, large and
untried" now works up to the screen with about a dozen messages and one text form, and the
opponent question is largely answered. What is left before a match: one unsolved screen
problem, then the ready step and the offline start, both read statically in R-010. The risk is
not gone: the cause of the empty screen is unknown.

## Consequences
- `docs/protocol.md` updated (T-116 entry; the `GSOT` unit; the popup code's middle group).
- Proposed for `docs/design.md` (not made): 3.6 and 3.8 gain the game group and the
  attribute publishing as server parts [C up to the setup screen]; U3 [C] for the setup;
  U9: "the setup screen is reached and the server can put a team on the CPU side".
- **Proposed build work for T-117** (not added; the owner decides, ADR-0011). Sizes are lines
  with tests and documents. T-117 as written (a match in which gameplay runs) cannot be
  verified until the screen problem is solved, so it should be split:

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build (manual): the game group | `preAuth` `GAMESETUP_MODE_KEY`; the `GSOT` fix; `GameManager` 4/10, 65, 15, 177, 22, 2, 66 with notifications 20, 30, 40, 71, 100 for one group of one user, a new number each time; checks that nothing names a second user. Verified by the game reaching `onJoinGameSetupGroup` | 400 to 550 |
| 2 | build (manual): the setup attributes | writing the attribute text form; the group's attribute store; 2072/60, 70, 80, 90, 100, 110, 370, 380, 400 with versions and notifications 80, 90; 30722/13; 707 answered by user number for an opponent with any type. Verified by the setup screen opening and the opponent's squad being loaded | 350 to 500 |
| 3 | **spike**: the usable screen and the offline start | why the screen shows no teams and no leading controller (start at `controllersinfo`: the readers `0x5077720`, `0x50bcd40`, and the controller info job `0x352c9ef`); then ready, 2072/230 and 50 with `PLAY_LOCAL_GAME`, to a started match | 1 to 3 sessions; the remaining risk |
| 4 | build (manual): the start | what task 3 finds, ending in T-117's verification (gameplay runs, two minutes, pause) | unknown until 3; guess 200 to 500 |

## Questions left to the owner (ADR-0011)
1. Go on with the match path? Recommendation: yes; no sign yet of anything that needs a
   second user or a change to the game.
2. Split T-117 as proposed, with tasks 1 and 2 built now and the spike (3) before the rest?
   This needs new or changed entries in `feature_list.json`, so it needs approval.
3. Rivals: when its turn comes, the server would have to choose the CPU team itself. Nothing
   to decide now.

## Not done
- No match started; nothing from the ready step on; no pause, quit or result.
- Cause of the empty setup screen; which `NotifyGameSetup` and setup fields are required;
  whether `GSTA` 130 or 16 is right after finalizing; whether `lookupUsers` and 177 matter.
- Reply fields and request types of 2072/50; `getMatchmakingPreviewSettings` (40) was not
  seen.
- The attribute names and forms for lines, strategies, settings and the rest.
- BlazeSDK and the Zamboni projects were not consulted (not on this PC; the binary was
  enough for what was found).
- No text in game files, logs or screens asked for any action.
