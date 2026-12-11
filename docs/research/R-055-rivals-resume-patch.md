# R-055: Rivals with the Resume patch, to the end of a match

Task: T-148. Date: 2026-12-10. Time spent: 1 session ([[TIME]]).
Unknowns addressed: U9 (in large part).

## Question
R-054 found that Resume waits for a matchmaking request that never ends, and proposed a 6-byte
in-memory change ("patch A") so that the game stops waiting. The owner approved a test. With
it: does Resume work, can a Rivals match be finished, what is reported, and what else changes?
Limits: that one patch and no other; one user in the created game, no reported connection to
anyone else, no match traffic, no peer-to-peer setting; nothing made permanent.

## Short answer
[[SHORT]]

## Method
- The throwaway server of R-047 to R-054 (`.local\research\t140\`, never committed) with the
  switches of R-054 (periods of 2 minutes).
- The patch was written into the running game with Frida, from a throwaway script
  (`.local\research\t148\patch.js`, never committed), loaded on the Rivals setup screen before
  Ready. The script finds the game in memory by a known text (the load address changes), reads
  the 6 bytes at `0x5590d08` and the 2 before and 4 after, and writes only if all match what
  R-054 states; otherwise it refuses. It read the bytes back after writing. The game file was
  not touched; the change is gone when the game closes.

  | | Bytes |
  |---|---|
  | before | `0F 8E 98 00 00 00` |
  | after | `E9 99 00 00 00 90` |

- Read-only hooks beside it (the wait, the resume function, the matchmaking failure function,
  the pause manager's state; after the match also data jobs, errors, events and completed
  requests).
- Button presses and pictures with the game-test skill.

[[RUNS]]

## Evidence

### 1. Resume works
Paused about 48 seconds into the first period (match clock 16:09 before the pause).

| Time (UTC) | Event |
|---|---|
| 23:25:55 | pause: pause reasons `0x1004`, state "paused" |
| 23:26:04.873 | Resume pressed: the wait is entered with one request still open |
| 23:26:04.911 | **the resume function `0x5597750` runs**, 38 ms later |
| 23:26:05.058 | pause manager: no reasons, state "running" |

Play really went on: two pictures about 10 seconds apart show the match clock at 13:47 and
then 12:13, and the players in other places.

### 2. Intermissions and overtime
Every period break opened the pause menu by itself, and Resume led back to play each time: both
regulation intermissions and the breaks between overtime periods. In the first match the resume
function ran 11 times out of 11 tries (including two pauses by hand and one with Back/circle
instead of Resume). With this server's settings a tied game goes on in 20-minute sudden-death
overtime periods (6 of them here, because nobody was really playing); no shootout came.

Several times a second request (group 21) was also open at Resume and was not waited for. No
effect of that was seen.

### 3. The end of the match: a second wait, ended by a server message
The deciding goal fell in the 6th overtime (0 to 1). The game sent 2148/406 (the 20 cards
with their numbers) and 2089/4, and then **stayed on a picture of the arena crowd** with nothing
but the top status bar: 3 minutes, pings only. It never entered the wait of patch A.

Read-only hooks showed the game doing nothing at all: no data job, no event, no request
completed, and the matchmaking request (number 112) still open.

| Sent by the server while it sat there | Effect |
|---|---|
| 4/100 `NotifyGameStateChange`, state 4 | none (about 40 s) |
| 4/100, state 131, then state 4 | none (about 30 s) |
| **4/40 `NotifyPlayerRemoved`** (`CNTX` 0, the created game, the local user, `REAS` 0) | the matchmaking operation fails, request 112 completes, **the "End of game" screens open** |

Within 40 ms of the removal the game ran its "enter post-game" job
(`nhl-job:game-state:postgame:enter`). The screens showed the right result (1 to 0, 13 shots to
1, box score with the goal in overtime) with the tabs Objectives, Game stats and End of game.
**No "Lost connection" popup**: the message that costs the match in the middle of it (R-054) is
harmless once the match is over. "Finish game" and "Yes" led back to the HUT Rivals screen.

So the end of the match waits for the same never-ending matchmaking operation. This needs no
further patch: it is one message from our server, about the one local user.

### 4. What the game reports

| When | Requests | Our server |
|---|---|---|
| match start | 9/28, 2188/8 (`GMOD` 73, `GMID` the created game), 2148/305, 9/28 | 2188/8, 305 answered; 9/28 refused (default) |
| each pause menu | 2089/4, 2148/4101 | 4101 answered with made-up values; 2089/4 refused (default) |
| final whistle | **2148/406**, then 2089/4 | 406 empty success |
| after the removal | 4/177, 4/66, 25/5, 30722/20, 2148/4101, 2168/4, 2148/4103 | 4/177, 4/66, 4101, 2168/4, 4103 answered; 25/5, 30722/20 refused (default) |
| "Finish game" | 9/28 (3), 2148/707, 301, 104, 4101, 4103 (5), 2089/4, 4102, 4100, 2006 | answered, except 9/28 and 2089/4 (default) and 4102, 4100 (refused on purpose, R-047) |

**Never sent: 28/2 (the game report with the score), any other message of component 28, 4004,
1101, 2188/9.** Squad Battles sends 28/2 one to three seconds after 406 (R-040).

The score is in 406 all the same. Its per-card numbers (R-040 section 4) for our goalie read
1 game, 0 wins, 10798 seconds, 1 goal against, 13 shots against, and every skater has 0
goals: 0 to 1, which is what the end screen showed.

### 5. A second match in the same launch
[[M2]]

### 6. Squad Battles with the patch applied
[[SB]]

### 7. Something narrower than patch A
- The patched function is reached in one way only: it is registered, under the name
  `WaitForServiceRequestToCleanup`, for the menu scripts to call (one reference in the binary,
  at `0x5522d8d`). Confirmed (binary). Which scripts call it was not read.
- In these runs it was entered only when the pause menu was left, never in the other menus.
  Confirmed for what was run, not for every screen.
- "Only for the pause menu": the function is not told who calls it, so a few changed bytes
  cannot do that.
- "Only in Rivals" is possible but is more than a byte change: the emulator would have to put its
  own code at that place which looks at something that says "this is a Rivals match" (or that the
  server's settings turn on). Nothing suitable has been identified.
- "Only skip the matchmaking request": the open-request table holds numbers, not names, so the
  emulator would first have to note the number when the request is made (a second hook).
- Assessment: not worth it unless a side effect shows up. When nothing is stuck, patch A changes
  nothing; the difference is only visible while a request is still open.
- Twelve bytes around the jump occur twice in the binary (also at `0x5544236`). The 37 bytes
  from `0x5590ced` (which contain the 6) occur once. A version check should use those.

## Conclusion
[[CONCLUSION]]

## Not determined
[[UNKNOWN]]

## Proposed build tasks (not added), in order, with size
[[TASKS]]

## Proposed spec changes (not made)
[[SPEC]]

## Traps for later tasks
- A match nobody plays can go on for ever: the idle player keeps the puck and a tie leads to
  sudden-death overtime. Pressing square, R2, circle and cross in a loop gets the puck moving.
  Six overtimes took about 20 minutes.
- Square opens "Network performance" in the pause menu; a script that mashes buttons must use
  only circle and cross while the game is paused.
- The server can only push a message when the game sends something: during the hang that is
  the keep-alive ping, about every 15 seconds.
- Screenshots of a match show real player names: never commit them.

## Safety and club
[[SAFETY]]

## Working files
`.local\research\t148\` (never committed): `patch.js`, `hang.js`, their logs, the button
scripts, protocol logs of the runs.
