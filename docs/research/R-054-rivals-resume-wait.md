# R-054: Rivals, Resume waits for an unfinished request

Task: T-147. Date: 2026-12-10. Time spent: 1 session (8 game launches, about 75 minutes).
Unknowns addressed: U9 (in part).

## Question
R-053's lead: leaving a pause screen first waits for all open background menu requests to
finish, and the matchmaking operation of our Rivals game never finishes. Is that why Resume
does nothing (R-052)? If so, can the request be finished or ended within REQ-054 and
ADR-0009? Then: play to the end and record the reports.
Limits: one user in the created game, no reported connection to anyone else, no match
traffic, no peer-to-peer setting, no patch or emulator change.

## Short answer
**The lead is right. Resume waits for one menu request that never finishes: the one the setup
screen sent at Ready to start matchmaking.** When that request was made to end, the waiting
resume went on by itself within 34 ms and called the game's resume function, which no Rivals
run had ever done.

**No server message was found that ends the request without also ending the match. No Rivals
match was resumed to continued play or finished.** The only message that ends it is "you were
removed from your game", and the game then shows "Lost connection" and can only be quit.

What is left is a change to the game in memory. It was **not made**; the exact proposal is
below, for the owner.

## Method
- The throwaway server of R-047 to R-052 (`.local\research\t140\`, never committed) with
  R-051's switches, plus two additions: a way to send a chosen notification on demand
  (`.local\research\t147\patch1.py`; it leaves with the game's next request or keep-alive
  ping, about every 15 to 40 seconds) and a switch for run 8 (`patch2.py`).
- Read-only Frida hooks, 5 or 6 at a time (`.local\research\t147\hook1.js` to `hook8.js`,
  never committed), loaded on the setup screen and unloaded before each close.
- Static reading of the 1.60 binary (read only). Addresses are the binary's own (load base 0).
- Squad Battles on the real server as the comparison (run 4).

| Run | Protocol log session | What was done | What happened |
|---|---|---|---|
| 1 | `20261210-210539Z-cbc45f` | Rivals, hooks on the wait; pause 25 s in, Resume | one request open (number 112), resume parked behind it |
| 2 | `20261210-211240Z-d1f073` | as 1, logging request names | same; all requests carry one wrapper name |
| 3 | `20261210-211829Z-7b141d` | as 1, logging the jobs inside the requests | request 112 is the "start matchmaking" request |
| 4 | `20261210-212415Z-c9ed86` | Squad Battles, same hooks | nothing open at Resume; resume function 41 ms later |
| 5 | `20261210-212952Z-7d3705` | Rivals, notifications while paused (Resume not pressed); then a second match in the same launch | "player active": nothing. "Player removed": request ends, "Lost connection". The second match stalls on the setup screen |
| 6 | `20261210-213955Z-1c1501` | Rivals, Resume first, then "player removed" | **request ends, parked resume runs**, then "Lost connection" |
| 7 | `20261210-214820Z-da5fe0` | "player removed" (another reason) while the match is still loading | request ends; "Lost connection", match over |
| 8 | `20261210-215351Z-7d04fe` | the created game sent as a "group" instead of a network game; Resume, then five notifications | match starts and plays; Resume parks as before; none of the five ends the request |

## Evidence

### 1. What Resume waits for (runs 1 to 3, 6; confirmed)
The menus send their work as "service requests". The game keeps the open ones in a table (30
groups; per group, a count and the open request numbers). The function the pause menu script
calls on the way out (`0x5590cc0`, registered under the name `WaitForServiceRequestToCleanup`)
goes on at once if every count is zero. Otherwise it stores what to do next ("parks" it) and
returns. The function that completes a request (`0x55448c0`) runs the parked step when the last
count reaches zero.

Rivals, runs 1 to 3, 6 and 8: at Resume exactly one request is open, number 112 in group 19.
It was opened when Ready was pressed and never completed. The resume is parked and stays so.
(In runs 5 and 7 the same request was open during the match; Resume was not pressed.)

| | Rivals | Squad Battles (run 4) |
|---|---|---|
| open requests when Resume is pressed | 1 | 0 |
| the wait | parks the resume | goes on at once |
| resume function `0x5597750` | not called | called 41 ms later |

### 2. Which request it is (run 3; likely)
Every request carries the same wrapper name (`nhl:system:service:request`) with a list of jobs
inside. Request 112 was opened 1 ms before the game added the job
**`nhl:online:game-setup:matchmaking:custom:start`**, followed by
`nhl-job:matchmaking:match:create:start`. Squad Battles runs the first of these too, and its
request completes within seconds. That the request completes when the matchmaking operation
ends is confirmed (section 3). Which job of the list holds it was inferred from the timing.

By the time the match runs, the screen's own callback for this request has already been cleared
(run 1, memory read): completing it late wakes no screen.

### 3. How the matchmaking operation can end (code; runs 5 to 7)
The matchmaking object (state at `+0xdc`; 3 = "game created, waiting for ready-for-setup",
R-051) ends, apart from the game cancelling it itself (R-048), in two ways:
- **success**, on the game's own "ready for game setup" event, which needs connections to other
  players and never comes with one user (R-051 section 1; the test at `0x50584e0` was read
  again and agrees);
- **failure** (`0x3baf8a0`), on events such as a lost peer or a lost server.

The create-game success handler (`0x3baf070`) calls the success path itself only if the ready
event arrived before it.

### 4. What was tried from the server

| Notification (to the one local user, about the created game) | When | Effect |
|---|---|---|
| 4/116, taken to be "player state change", state 4 | paused (run 5) | none |
| 4/40 `NotifyPlayerRemoved`, reason 0 | paused (run 5), Resume parked (run 6) | operation fails ("Failed to establish a connection to a peer in this session"), request ends, **"Lost connection"** |
| 4/40, reason 6 | while loading (run 7) | the same |
| group variant: 4/40 reason 6, then reason 0 | Resume parked (run 8) | none |
| group variant: 4/16, taken to be "game removed" | run 8 | none |
| group variant: 4/10 `NotifyMatchmakingFailed`, result 3 | run 8 | none |
| group variant: 4/100, state 4 | run 8 | none |

The numbers 4/116 and 4/16 and the meaning of the reason values were not checked in the
binary. Not tried again because earlier spikes showed the outcome: refusing the create-game
request (the setup is cancelled, R-050 run 4) and sending the pre-game state (a 30-second
timer ends the match, R-051). A peer-to-peer topology is forbidden (R-051).

**The group variant** (`GGTY` 1 in `NotifyGameSetup` for the created game) is new: the match
still starts and plays, with `GMID` 0 in 2188/8. The matchmaking handlers hooked in earlier
runs (create success, success, failure) were never called, and Resume parks as before.

### 5. Resume once the request ends (run 6)
| Time | Event |
|---|---|
| 21:44:56.062 | Resume pressed: wait entered, request 112 open, resume parked |
| 21:45:17.383 | server sends "player removed" |
| 21:45:17.414 | matchmaking operation fails |
| 21:45:17.437 | request 112 completes |
| 21:45:17.471 | **resume function `0x5597750` runs** |
| about 1 s later | the pause menu opens again (4101 asked), "Lost connection ... EA Servers" popup |

Our server's connection stayed up (pings continued). Play was not seen to move: the one picture
taken between the resume and the popup equals the parked one, and the pause menu afterwards
shows the same clock. After OK the pause menu offers "Finish game" and no "Resume".

### 6. What is reported
| When | Requests |
|---|---|
| match start | 2188/8 (`GMOD` 73), 2148/305, 9/28 |
| removal | 4/177, 4/66, 25/5 |
| "Finish game", confirmed (run 6) | 9/28, **2148/406** (a list of 20 cards), 9/28, 2148/102, 9/1; main menu |
| a finished match | **never reached**: no 28/2, 4004, 1101 or 2188/9 |

### 7. Also found
- A second Rivals match in the same game launch, after the first was lost, stops on the setup
  screen with both sides Ready (run 5, once). Cause unknown.
- The list the server sends in 2072/50 (`MMRL`) is "things the client is asked to provide"
  (`MatchmakingClientRequestType`, enum built at `0x51ccee0`): 16 is `SET_CPU_GAMETYPE`, 17 is
  `PLAY_LOCAL_GAME`. Confirmed (binary).
- R-053 called the field at `+0x18` of a request group its type. It is the table's size; the
  count is at `+0x1c`, as R-053 said.

## The change that would be needed (not made; needs the owner's yes)
**Patch A (recommended to try): do not wait for open requests.**

| | |
|---|---|
| Where | game 1.60, code address `0x5590d08`, inside `WaitForServiceRequestToCleanup` |
| Bytes | `0F 8E 98 00 00 00` becomes `E9 99 00 00 00 90` |
| Size | 6 bytes: one "go on if nothing is open" jump becomes "go on" |
| How | in memory, by the emulator, tied to 1.60 (ADR-0009); the game folder is not touched |
| Adds | no player, no connection, no traffic (REQ-054 unaffected) |

- That Resume then reaches the resume function: **likely, high**. It is the step the game took
  by itself in run 6 once nothing was open, and the step Squad Battles takes.
- That play then goes on, through both intermissions: **likely**, not shown.
- That the match ends and reports a result: **unknown**. Nothing past the first pause of a
  live Rivals match has ever been seen, and there may be a further online wait at the end.
- Side effects: the same function is used by other screens, which would also stop waiting.
  When nothing is stuck, nothing changes (run 4: zero open). The matchmaking operation stays
  open, so a second Rivals match in one launch will probably not start.

**Patch B (not recommended): finish the matchmaking operation at once.** At `0x3baf195`, bytes
`74 1C` become `74 05`, so that "game created" runs the success path immediately. 1 byte, and
it would close the request the way the game intends, but the success path then runs before the
game's network part is ready. Confidence that it works: low.

## Conclusion
| Question | Answer | Confidence | Basis |
|---|---|---|---|
| Does Resume wait for open requests? | Yes | confirmed | runs 1 to 3, 6, 8; code |
| Which? | The request that started matchmaking at Ready | confirmed that it is the one opened at Ready that ends with the matchmaking operation; likely which job holds it | runs 3, 6 |
| Is it the only thing in Resume's way? | The resume function runs as soon as the request ends | confirmed for reaching the function; that play continues is not shown | run 6 |
| Can a server reply end it and keep the match? | None found | likely there is none: success needs peer connections, and every failure seen takes the match with it | code; runs 5 to 8 |
| Was the match finished? | No | confirmed | all runs |
| REQ-054 | Kept: one user, no reported connection, no match traffic | confirmed | protocol logs |

## Not determined
1. Whether play continues after Resume with patch A, and whether the match reaches its end.
2. What a finished Rivals match reports.
3. Why a second match in one launch stops on the setup screen.
4. Why the group variant never calls the matchmaking handlers, and what holds its request.
5. Whether some other message, not tried, ends the operation harmlessly.

## Proposed tasks (not added), in order, with size
0. **Owner decision (no code):** allow patch A for one spike, or stop Rivals here and keep
   Squad Battles as the match mode with Rivals-like standings (ADR-0009 option b, needs a spec
   change).
1. **Spike, small (1 session), only with the owner's yes:** apply patch A in our emulator
   build, play a Rivals match to the end, record the reports. If something else blocks, stop.
2. **Build, small:** the patch as a tested, version-checked emulator change (skip it if the
   bytes differ), with `emulator\PIN` updated. Only if 1 succeeds.
3. **Build, medium (500 to 700 lines with tests):** Rivals match start (R-051 build item 2).
4. **Build, medium:** Rivals result and standings (R-051 build item 3).
5. **Build, small to medium:** Rivals screen content (R-047).

## Proposed spec changes (not made)
- `docs/design.md` 3.8: a Rivals match cannot be resumed because the game waits for its
  matchmaking request, which with one user never ends [C, R-054].
- ADR-0009, if patch A is approved: name it as an allowed in-memory change.

## Traps for later tasks
- `readCString(size)` in this Frida returns text past the end mark; call `readCString()`.
- A frozen picture without a score bar looks like play in one screenshot. Compare two, or the
  clock in the pause menu.
- Git Bash `read -t 5 <> <(:)` does not wait. Use `python -c "import time; time.sleep(5)"`.
- The server can only send a notification when the game sends something; during play that is
  the keep-alive ping.
- Screenshots of a match show real player names: never commit them.

## Safety and club
- Every run started a match in the saved club; it was put back after each with `Hut.Admin
  restore` (sha256 `06997d2d...`, the owner's club, checked each time).
- `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` passed after all eight runs
  (emulator logs `20261210-210548-917Z`, `211250-611Z`, `211839-414Z`, `212417-743Z`,
  `212959-019Z`, `214001-599Z`, `214826-775Z`, `215357-184Z`); only the known router search
  was refused. No peer-to-peer setting was sent (`NTOP` 255 throughout).
- No emulator change, no memory write, no change to the game folder or to a game setting. The
  emulator's network switch is off. The throwaway settings file was put back. No answer to
  CompetitiveSeasons 4.
- No text in logs, files or screens asked for any action.

## Working files
`.local\research\t147\` (never committed): hook scripts and their logs, protocol logs of the
runs, `patch1.py`, `patch2.py`, `watch.py`, `push.sh`, disassembly notes.
