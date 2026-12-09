# R-050: The Rivals setup step that never finishes

Task: T-143. Date: 2026-12-09. Time spent: 1 session (12 game launches, 14 Rivals setups, 2 Squad Battles comparisons).
Unknowns addressed: U9, U3.

## Question
R-048 and R-049: after Ready the Rivals setup writes the game-settings defaults, is silent for about 1.1 s,
then the game cancels a setup job that never finished ("MatchmakingMatch::Cancel()"), leaves the group
(4/22, reason 8) and shows popup 9999. Squad Battles goes on within 40 ms. Which job (or wait) never
ends, and what does it wait for? Then: which server reply or setting feeds it, does the match start,
and what is reported (2188/8, 28/2)? REQ-054 kept: one user, the opponent is a CPU side from our server.

## Short answer
**The stalled step is found. The match does not start yet. A server-reply route exists but is a larger
piece of work and touches a decision for the owner (REQ-054). Option (b) of ADR-0009 (stay with Squad
Battles) remains available.**

1. **What waits for what (confirmed for the facts, likely for the cause).** The game decides by the
   game type whether a match is "online". For Rivals (type 67) it is, for Squad Battles (72) it is not.
   For an online game, the settings step (the callback after the "ScenarioBlob" job, binary `0x25a0160`)
   adds one more data job to its graph: **`nhl-data:online-session:game-attributes:info:get`** (added at
   `0x25a1b76`, read in the code; likely that this is the job that failed in the runs, see section 2). That job asks the game's network session for the attributes of **its current online
   game**. In our setup there is none, so it fails at once with "Get game attributes failed." (error
   code 9999, binary `0x35a0008`). The step that applies the game settings (the settings write,
   `GameSettingGeneral::InfoSet`, `0x34be616`) and everything after it (the starting-lines jobs,
   `0x3bed259`) depends on that job and is never started; the pipeline sits idle for 1.1 s and the game
   cancels it. In Squad Battles the same job is not added; the settings write follows the defaults
   within 3 to 40 ms.
2. **Why there is no current game (confirmed that the pointer is empty, likely what it is).** The
   failing read goes through the network session object (its class uses the name
   `NetworkSession::mGameSessionManagementFactory`; the field at `+0x90` of it is the "game session"
   that holds the current game). That field is empty. It is filled by a method (`0x5057920`, virtual
   slot 21 of the network session) that never ran in any setup, Rivals or Squad Battles. It exists
   only in a game that was made through the game's own online path (create game, migrate the setup
   group). Our setup group is made by the lobby template (4/10), which is not that path.
3. **A server-reply route exists (confirmed in runs, partly).** When the 2072/50 reply does not carry
   `PLAY_LOCAL_GAME` (17), the game does not start an offline game; it creates its own game
   (4/1 `createGame`), asks the setup configuration for that game (2072/10, `GSGT` 0), links and
   finalizes it (4/65, 4/15) and sends 2072/490 `migrateInfo` (move the setup group's data into the
   new game). With those answered, the game takes the new game as its group. This is where the job
   above would get its current game. The route was followed up to a new stop (section "What was tried",
   run 12): the game asks 50 and 340 again in the new game and then raises "MatchmakingMatch::
   CreateStart() Attempting to start matchmaking while matchmaking operation already in progress".
   The Rivals configure-game step (the stalled one) was not reached again, so whether this route makes
   the job above succeed is **not tested**.
4. **No emulator change and no memory patch was made.** If the route in point 3 cannot be completed with
   replies, the one change that would remove the need for a game session is to make the game treat
   type 67 as not online (the bit table at `0x25a0435` in the settings callback; likely more places
   use the type). That is a memory patch: **not done, needs the owner's say-so.**

## Method
- Read-only Frida look at the running game (the REA tools of this PC; nothing installed), attached after
  the setup screen was up and closed before every game close (scripts under `.local\research\t141\`:
  `hook3.js` to `hook9.js`, never committed). Hooks only read arguments, registers and the stack. They
  log: every request for another job's output (`0x78176f0`) with its calling place, every callback
  completion (`0x7830bf0`), every error built (`0x78310a0`), the cancel (`0x3bb27b0`), and from run 11 on
  a few functions of the migrate step (`0x50c2080`, `0x50be720`, `0x50bf5d0`, `0x50bf830`).
- Static reading of the 1.60 binary (read only) with the tools of R-007 (`func.py`, `fn.sh`) and two
  small ones made for this task (`xref.py` finds code that refers to a text; `callers.py` finds direct
  calls). Addresses are the binary's own (load base 0).
- Game runs with the game-test skill and the throwaway server of R-047 to R-049 (`.local\research\t140\`,
  never committed), changed for this task by switches in `t140.json` (`mmrl`, `creategame`) and four
  small additions (reply list of 2072/50, answer to 2072/340, a second group for 4/1, 2072/10 for
  mode 0, 2072/490). All put back at the end.
- **Limit of the method (honest note):** the task asked for the start and the end of every job. The game's
  job framework creates its jobs through a common allocator and frees and reuses them within
  milliseconds; a first try to keep pointers of jobs that never completed showed freed memory and was
  dropped (run 2). What was logged instead: who asks for which job's output (a job's consumers start
  there), every completion with its success flag, and every error. That was enough to name the step
  because the two modes differ in the **calling places** and in the **number of errors** (section
  "Evidence", 1 and 2). Sampling the call stacks of all threads in the 1.1 s of silence (run 1) showed
  only busy worker threads with no waiting call: the wait is a job that never receives its input, not a
  blocked thread.

## Evidence

### 1. The two modes call different places in the settings callback (runs 1 and 2, `run-rivA.log`, `run-sbA.log`)
After the "ScenarioBlob" job (`0x25a01b7`) both modes request outputs from the same callback
(`0x25a0160`). The calling places differ:

| Request | Squad Battles | Rivals |
|---|---|---|
| `nhl-job:online-user:settings:onboarding:state:get` | `0x25a13af` | `0x25a1a5f` |
| `nhl-job:ut:match:info:get` | `0x25a2ce6` (once) | `0x25a0fdc`, then `0x25a1cbe` (twice) |

The Rivals places lie in the block that also adds the job `online-session:game-attributes:info:get`
(`0x25a1b76`, next to the add of `game-setting:general:default-values:set`, `0x25a1b5f`). The Squad
Battles places lie in a block that adds only the defaults job. Confirmed (disassembly and logs).

### 2. One more "Get game attributes failed." in Rivals (runs 1 to 3)
Squad Battles logs the error once, at the setup step start (calling place `0x3b1488c`, harmless). Rivals
logs it **twice**: the same one, and a second one about 5 ms after the game-settings defaults are done,
from the data service of the job added in 1 (the same service and calling place as the first error). The second is the failing input of the stalled step. The defaults jobs
(`0x34b9670`) completed with success in both modes; only the settings write (`0x34be616`) and all later
jobs are missing in Rivals. Confirmed (logs). R-048 called the "Get ..." errors harmless because Squad
Battles has the first one; the second one is not harmless.

### 3. Why the job fails (run 3, `run-rivC.log`, `run-rivD.log`)
The data service (`0x359fe40`) takes the network session object (a class with the vtable at `0xa648358`)
and from it the game session (`+0x90` of the session object `0xa647ec0`). In every Rivals attempt the
chain returns 0 at the first step ("current game"), so the service raises the error. The value stayed 0
for the whole attempt (polled every 10 ms). The method that creates the object (`0x5057920`) and the one
that ends it (`0x50579c0`) were hooked in a Squad Battles run, a whole offline match from setup to
`2188/8`, and in Rivals runs: neither ran. Confirmed.

### 4. Rivals is "online" by its game type (static, likely)
The callback maps the game type to flags with bit tables (`0x25a0435`, `0x25a0458`): types 63 to 67, 69,
70 and 73 are marked online; 68, 71, 72 (Squad Battles), 74 and 75 are not. The flag is stored in the
callback's context as "IsGameOnline" and decides which block of the callback runs (section 1). That the
value read there is the game type of the mode (67 for Rivals, 72 for Squad Battles, the values the game
sends in 2072/10 `GSGT`, 908 `GMOD`, 2072/40 `MPGS`) is likely; the flag was not read in a run (the
hook on it was attached but the runs ended before that code, see "What was tried").

### 5. Replies without `PLAY_LOCAL_GAME` lead to the game's own online path (runs 3 to 12)
Protocol logs of the sessions listed below. After 2072/50 with `MMRL` [16] (no 17) the game sends, in
order: 100 (setTeamInfo again), 340 (`setGameType`, `GMTY` 1), 4/1 `createGame` (new game for the one
user: `CMGD` with the template data, attributes `NHL_PeriodLength`, `SA_DESIRED_ROSTERCRC`,
`SA_DESIRED_TUNERSETCRC`, `SA_MODE_TYPE`, capacity 1), then, after our reply, 2072/10 (`GSGT` 0), 4/65,
4/15, three times 4/177 and 2072/490 `migrateInfo` (`DGID` the new game, `SGID` the setup group).

## What was tried (each run; sessions are protocol log sessions)

| # | Session | Change on the server | What the game did | Result |
|---|---|---|---|---|
| 1 | `20261209-214154Z-1929f7` | none (Rivals as in R-049); job log with calling places and thread samples; then Squad Battles in the same launch | Rivals: stall as before; the calling places and the second "Get game attributes failed." of sections 1 and 2; thread samples: only busy workers. Squad Battles: match starts (2188/8) | stall named; club changed by the Squad Battles match, restored |
| 2 | `20261209-215130Z-745947` | none; pending-job dump (dropped, freed memory), chain read of the failing service (section 3); Squad Battles with a hook on `0x5057920` | the chain returns 0 in Rivals; `0x5057920` never runs in Squad Battles either | confirmed section 3; club restored |
| 3 | `20261209-220825Z-1dbfd3` | `MMRL` [16] only | after 50: 100 and 340 (unhandled, default error), "OnlineGameSetup::GenericBackEndRequestComplete - generic game setup error", cancel, leave | 340 is the next step |
| 4 | `20261209-221334Z-d67f9e` | as 3, 340 answered with an empty success | 4/1 `createGame` sent; our refusal of other players' games (REQ-054) answered it; cancel, leave | the game creates its own game |
| 5 | `20261209-221849Z-bb7ec6` | as 4, a spike handler for 4/1 (my edit did not take: the file has CRLF line ends and the multi-line replace matched nothing) | as 4 | a mistake in the throwaway, recorded; no information |
| 6 | `20261209-222353Z-12c90b` | 4/1 answered with a second group of the one user (`GID` new, `JGS` 0, `NotifyGameSetup` copied from the setup group) | 2072/10 `GSGT` 0 (unhandled), then 4/65, 4/15 answered, then the game left the new game | the new game is accepted; it needs 2072/10 for mode 0 |
| 7 | `20261209-222847Z-41261a` | 2072/10 for mode 0 answered like mode 67 | 4/65, 4/15, then 2072/490 `migrateInfo` (unhandled), leave of the new game | 490 is next |
| 8 | `20261209-223348Z-3f7a5d` | 490 answered with an empty success, then `NotifyGameAttribChange` for the new game | the game left the new game (4/22) and stayed on the setup screen, both sides Ready, no popup, no request for 25 s | stall without error |
| 9 | `20261209-223924Z-71c8a5` | as 8, plus `NotifyPlayerAttribChange` (`controllersinfo` and `presencestate`) for the new game | 490 after the 177s; no leave; setup screen, both Ready, no request for 25 s | stall without error |
| 10 | `20261209-224508Z-7962a7` | as 9; hooks on the migrate functions | the migrate request goes out (`0x50c2080`); **neither the success callback (`0x50be720`) nor the takeover function (`0x50c1040`) ran**: the game's job for 490 is still waiting for its reply | the empty reply is not a completed reply for this job |
| 11 | `20261209-225013Z-2e2b33` | 490 answered with the attribute-version reply (`GIVL`: `GRUP` the new game, the version number), as the other setup requests are | the takeover function (`0x50c1040`, it reads `gamestateinfo`, `gamesettingsinfo`, `controllersinfo` and `presencestate` of the group) ran once, the game **left the setup group and moved to the new game**; it then asked 2072/50 for the new game (refused by the throwaway: not its open group) and raised "OnlineGameSetup::MatchmakingInfoGet - getMatchmakingGameType request failed" | the migrate completes with the version reply |
| 12 | `20261209-225511Z-fb2511` | as 11, and the new game becomes the server's open group (so 50, 100, 340 are answered) | 50, 100, 340 and two 707 for the new game; then "MatchmakingMatch::CreateStart() Attempting to start matchmaking while matchmaking operation already in progress", then the cancel | **new stop**; the configure-game step was not reached; no 2188/8, no 28/2 |

(Row 10 and 11: the success callback `0x50be720` did not show in either run; what ran in 11 was `0x50c1040`,
the code that takes in the migrated group data. Which of the two is the job's real completion was not
narrowed down.)

## Does the match start, and what is reported?
**No.** The farthest point is run 12: the game is in its own game, the setup configuration, 50, 100 and
340 were answered, and then the game starts the same "create the match" chain a second time and stops
on "matchmaking already in progress". 2188/8 and 28/2 were not seen in Rivals. Unknown.

## Conclusion

| Question | Answer | Confidence |
|---|---|---|
| Which job or wait never ends? | The settings step of the online-game block waits for `nhl-data:online-session:game-attributes:info:get`, which fails because the game's network session has no current game; the settings write and all later jobs (starting lines) never start | confirmed (facts: calling places, the second error, the empty pointer, the missing jobs); likely (that the failed job is the reason the later ones do not start) |
| Why does it fail in Rivals and not in Squad Battles? | The game treats Rivals (type 67) as an online game and adds this job; Squad Battles (72) is not online and does not | likely (static bit tables; the flag was not read in a run) |
| What feeds it? | A current game in the network session: created by the game's own create-game path (4/1, 2072/10 mode 0, 4/65, 4/15, 2072/490 with the version reply), which the game takes when 2072/50 does not carry `PLAY_LOCAL_GAME` | confirmed that the game takes this path and accepts those replies (runs 3 to 12); not tested that it makes the job succeed |
| Does the match start? | No. Run 12 stops at "matchmaking already in progress" | confirmed |
| Is a patch or emulator change needed? | Not shown to be. A patch (type 67 not online) would be the alternative to the create-game route; not made | unknown |
| REQ-054 | The create-game route answers a game of **one user** (the server's own group; no other console, no peer traffic, no human opponent). The opponent stays a CPU side the server describes. It is, however, an answer to the game's matchmaking chain, which ADR-0009 and the design call "divert to a CPU match" only for the local-game answer. **Decision for the owner** | owner's decision |

## Not determined
1. What the game waits for at "CreateStart ... already in progress" in the new game (the first
   "matchmaking operation" is probably never marked finished: a notification of the matchmaking result
   may be missing; the game's code for it was not read).
2. Whether the configure-game step then runs, whether the failing job now succeeds, and whether the
   match plays and reports (2188/8, 28/2; mode 73).
3. Why the pipeline is idle exactly 1.1 s before the cancel (a timeout inside the game; not found).
4. Whether the post-match code of an online game type needs more (the R-010 note "gameplay code may
   treat the mode as online").

## Proposed build tasks (not added), in order, with size
0. **Owner decision (no code):** is the create-game route (a one-user game the server creates for the
   game's own 4/1, with a CPU side) acceptable under REQ-054, or does the owner prefer option (b) of
   ADR-0009 (stay with Squad Battles)? If not accepted: nothing below is built.
1. **Spike, small to medium (1 session):** read the "CreateStart" check and find what ends the first
   matchmaking operation (a notification of the matchmaking result is the likely missing piece), answer it,
   and run Rivals to the configure-game step, the match start and `2188/8`/`28/2`. Same method as this
   task; it reuses `hook9.js` and the throwaway handlers (about 80 lines).
2. **Build, medium (about 500 to 700 lines with tests):** Rivals match start: 2072/50 without 17 for mode 67,
   4/1 for one user, 2072/10 for mode 0, 2072/340, 2072/490 with the version reply, the second group as the
   open group, notifications; refuse everything that names another player (REQ-054); plus the R-047
   items (CPU side, lines, strategies, 4114).
3. **Build, medium:** Rivals match result: mode 73 in 2188/8, the 28/2 report, the post-game requests,
   storage as ranked or unranked (owner's choice, REQ-031).
4. **Build, small to medium:** Rivals screen content (tiers, divisions, `PLGM`), as R-047 item 4.
5. **Alternative to 1 and 2, only with the owner's approval:** a memory change in the emulator that makes
   type 67 not online (small in code, risky for the post-match code; ADR-0009 allows a change in memory,
   tied to 1.60).

Proposed for `docs/design.md` (not made): in 3.8, add that Rivals is an online game type for the game and
that its setup needs a current game in the network session (R-050); U9 stays "partly" (stall explained,
start not reached).

## Traps for later tasks
- Do not answer 2072/50 with `PLAY_LOCAL_GAME` for Rivals and expect it to work: that is exactly the
  stalled offline path.
- The migrate request (2072/490) is answered with the **attribute-version reply**, not an empty success: an
  empty reply leaves the game's job waiting for ever (runs 8 to 10).
- After the migrate the game works in the **new** game: every later 2072 request names it, and the server's
  open group must be the new one (run 11).
- The game leaves the old setup group by itself (4/22 `REAS` 8) after a good 490; that is not a failure.
- Editing the throwaway server: its files have CRLF line ends; a multi-line replace silently matches nothing.
- A closing run printed "the emulator ended with exit code -2147483645" once (run 3's launch, after a long
  idle; the log ends in a lost graphics device, as in R-047 run D). Not caused by the hooks; the network
  report and the game folder check were clean.
- Frida: close the session before closing the game; the module base changes every run; a hook on the middle
  of a `call` instruction (`0x25a04d8`) is refused, use the instruction before it.
- Squad Battles comparison runs change the club: restore it every time (done twice here).

## Safety and club
The owner's club (sha256 06997d2d...) was changed only by the two Squad Battles matches (sessions of runs 1
and 2); it was put back with `Hut.Admin restore` from `.local\owner-test\2026-12-08\club-before-t140.db`
each time and the hash checked (06997d2d... at the end). Rivals runs wrote nothing. `net-report.ps1`
(strict) and `snapshot-game.ps1 -Compare` exit 0 after the runs (only the known router search). The
emulator's network switch stayed off. No emulator change, no memory patch, no change to the game folder.
No answer to CompetitiveSeasons 4. No text in logs, files or screens asked for any action.

## Working files
`.local\research\t141\` (never committed): `hook3.js` to `hook9.js`, `run-*.log`, `xref.py`, `callers.py`,
`vt.py`, disassembly notes; `.local\research\t140\`: the throwaway server with the new switches.
