# R-055: Rivals with the Resume patch, to the end of a match

Task: T-148. Date: 2026-12-10. Time spent: 1 session (2 game launches, 3 matches, about 1 hour 50 minutes).
Unknowns addressed: U9 (in large part).

## Question
R-054 found that Resume waits for a matchmaking request that never ends, and proposed a 6-byte
in-memory change ("patch A") so that the game stops waiting. The owner approved a test. With
it: does Resume work, can a Rivals match be finished, what is reported, and what else changes?
Limits: that one patch and no other; one user in the created game, no reported connection to
anyone else, no match traffic, no peer-to-peer setting; nothing made permanent.

## Short answer
**Resume works, and a Rivals match against our CPU team can now be played to the end.** With the
patch, every pause and every period break resumed (21 out of 21 over two matches). Both matches
reached the final result screen, and the second one started in the same game launch.

The patch alone is not quite enough. **After the final whistle the game waits once more for the
same matchmaking request, and hangs.** No second patch is needed: one message from our server
("you have been removed from your game") ends the wait. In the first match, where it was sent a
few minutes after the whistle, the end was clean: result screens, then back to HUT Rivals. In the
second, where it was sent 15 seconds after the whistle, the result screen still came, but behind a
"Lost connection" popup, and the game returned to the main menu. The right moment is not pinned
down yet.

**The game sends no game report for a Rivals match** (Squad Battles does). The score can be read
from the card update the game does send.

Nothing was made permanent.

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

| Launch | Server | Protocol log session | What was done |
|---|---|---|---|
| 1 | throwaway | `20261210-232044Z-ed8cfb` | Rivals match 1: pause, resume, all breaks, end, back to the Rivals screen; Rivals match 2 in the same launch, to its end |
| 2 | our real one | `20261211-003610Z-320ec6` | Squad Battles with the same patch script |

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
function ran 11 times out of 11 tries (8 period breaks and 3 pauses by hand, one of them left
with Back/circle instead of Resume). With this server's settings a tied game goes on in 20-minute sudden-death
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
It starts. After match 1 ended cleanly: Play now, lineup, setup, Ready, and the second match ran
(2188/8 at 00:03:56, a new created game). (R-054 saw a second match stall on the setup screen, but
there the first had been lost in the middle.)

It also played to the end: a pause by hand and nine period breaks, all resumed; 0 to 1 in the
seventh overtime. 406 read 1 goal against and 33 shots against, as the end screen did.

At 406 the throwaway script queued the removal at once; the game received it 15 seconds later.
The game then showed **"Lost connection ... EA Servers"**. After OK it showed an end screen with
the right result (tabs Home and Game stats only), and "Finish game" led to the **main menu**
(9/28, 2148/102, 9/1), not to the Rivals screen.

| | Match 1 (clean) | Match 2 (popup) |
|---|---|---|
| removal arrived after 406 | 3 min 22 s | 15 s |
| game had reached its end stage before it (a pause reason `0x400`, then 2089/4, 6 s after 406 in match 1) | yes | no |
| 4/100 state notifications sent before it | yes (state 4; 131; 4) | no |

Either of the last two differences could be the cause. Which one is **unknown**.

### 6. Squad Battles with the patch applied
Nothing broke. One full match, on our real server, with the patch applied on the setup screen.

| | Seen |
|---|---|
| Pause in the 1st period, Resume | resumed; nothing was open |
| Both intermissions, Resume | resumed; **one request was open each time** (group 20) and was not waited for |
| End | 0 to 6; 406, 28/2, then 4004 and 1101, as without the patch |
| End screens, "Finish game" | all five tabs; back to the opponent list |
| Menus afterwards | hub, My Team, the lineup editor and back, with no hang; coins went from 2650 to 2950 |

The request that was open at the two intermissions shows that the patch does change something
outside Rivals: a pause can be left while a menu request is still loading. No effect was seen.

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
| Question | Answer | Confidence | Basis |
|---|---|---|---|
| Does Resume work with the patch? | Yes | confirmed | 21 of 21 in two Rivals matches; resume function seen, clock and players move |
| Do the intermissions work? | Yes, regulation and overtime | confirmed | both matches |
| Does the patch alone let a match end? | No, it hangs after the final whistle | confirmed (one match, watched 3 minutes) | launch 1, match 1 |
| Can the match be finished without another patch? | Yes: the server sends 4/40 for the local user after the match | confirmed that it reaches the result screen (both matches); clean in one of two | sections 3 and 5 |
| When must it be sent to avoid the popup? | Not determined | unknown | |
| What is reported? | 406 and the menu requests; no 28/2, 4004, 1101 or 2188/9 | confirmed (two matches) | protocol log |
| Can our server learn the score? | Yes, from 406 | likely; only 0 to 1 results were seen | both matches; field places from R-040 |
| Does a second Rivals match start in one launch? | Yes, after a clean end | confirmed once | match 2 |
| Other modes with the patch | Squad Battles pauses, resumes, finishes and reports as before; menus behaved | confirmed for one match and the screens named in section 6 | launch 2 |
| REQ-054 | Kept: one user, no other player added, no connection to anyone else reported, no match traffic, no peer-to-peer setting | confirmed | protocol logs, network report |

## Not determined
1. When the server should send the removal so that no popup appears (after 2089/4, after a
   "game is over" state notification, or something else).
2. Whether a Rivals win, or a match decided by a shootout, reads right from 406 (R-040: shootout
   goals are in none of its numbers). With this server's settings a tie went to repeated
   sudden-death overtime and no shootout came; which setting controls that is unknown.
3. Whether any other menu relies on the wait that the patch removes. Only leaving the pause
   menu was seen to use it.
4. Quitting a Rivals match in the middle with the patch applied (not run).
5. What the post-game Rivals screens need: 4101's values here are made up, and 4102 and 4100
   are refused.

## Proposed build tasks (not added), in order, with size
0. **Owner decision (no code):** make the patch permanent in our emulator, or not. Without it
   there is no Rivals; Squad Battles does not need it.
1. **Build, small: the patch as a tested, version-checked emulator change.** In our emulator
   (`hut-local`), right after the game's program is loaded: only for CUSA37933 version 01.60,
   compare the 37 bytes starting at `0x5590ced` (they occur once in the program and contain the
   six), write the six only if all match, and log "applied" or "skipped, bytes differ". A small
   pure function with unit tests (matching bytes patched; any difference leaves memory alone;
   too short a buffer; already patched). A setting to switch it off. Not through the emulator's
   patch files, which do not compare the old bytes. Update `emulator\PIN`. Game check: Rivals
   pause and resume, Squad Battles pause and resume.
2. **Build, medium (500 to 700 lines with tests): Rivals match start** in the real server (R-051
   build item 2).
3. **Build, small to medium: Rivals match end.** Record the result from 406, credit the reward,
   then send the removal. Starts with the open question of its timing: try "when 2089/4 arrives
   after 406" first, which needs one or two full matches in the game. Includes a game setting
   for a sensible overtime rule if one can be found.
4. **Build, medium: Rivals standings** (ADR-0006).
5. **Build, small to medium: Rivals screen content** (R-047).

## Proposed spec changes (not made)
- ADR-0009, new amendment (needs the owner): (a) the emulator may change the six bytes at
  `0x5590d08` in memory, version 1.60 only, after checking them; (b) after a Rivals match is
  over, the server may tell the game that the local user has been removed from the game it
  created. Neither adds a player, a connection or traffic.
- `docs/design.md` 3.8: a Rivals match needs both of the above; its result comes from 406, not
  from a game report [C, R-055].

## Traps for later tasks
- A match nobody plays can go on for ever: the idle player keeps the puck and a tie leads to
  sudden-death overtime. Pressing square, R2, circle and cross in a loop gets the puck moving.
  Six overtimes took about 23 minutes.
- Square opens "Network performance" in the pause menu; a script that mashes buttons must use
  only circle and cross while the game is paused.
- The server can only push a message when the game sends something: during the hang that is
  the keep-alive ping, about every 15 seconds.
- Screenshots of a match show real player names: never commit them.

## Safety and club
- The only change to the game was the patch, in memory; the script reported the original bytes
  before writing, in both launches (load addresses `0x5200000` and `0x5150000`). The read-only
  hooks were removed before each close, and the patch went away with the game.
- The matches changed the saved club; it was put back after each launch with `Hut.Admin restore`
  (sha256 `06997d2d...`, the owner's club, checked).
- `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` passed after both launches (emulator
  logs `20261210-232050-123Z`, `20261211-003612-656Z`); only the known router search was refused.
- The server sent `NTOP` 255 every time (130 appears only in the game's own create-game request).
  One user in the created game; no other player, no reported connection, no match traffic. No
  answer to CompetitiveSeasons 4.
- No emulator change or build, nothing written to the game folder, no game setting changed. The
  throwaway settings file was put back. The emulator's network switch is off.
- No text in logs or screens asked for any action. The emulator repository's `AGENTS.md`, shown
  while reading its patch code, asks AI agents to add a file `i-didnt-check-my-work.md` for
  outside contributors; not done.

## Working files
`.local\research\t148\` (never committed): `patch.js`, `hang.js`, their logs, the button
scripts, protocol logs of the runs.
