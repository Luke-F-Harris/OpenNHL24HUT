# R-052: Rivals, the hang after the intermission

Task: T-145. Date: 2026-12-10. Time spent: 1 session (9 game launches, about 2 hours).
Unknowns addressed: U9 (in part).

## Question
R-051: with our server's replies a Rivals match starts and plays its first period against our
CPU team. After "Resume" at the first intermission the game stays on a loading screen for ever.
Why? Can server replies get it past? Then: play to the end and record what is reported.
Limits: the created game holds only the local user (ADR-0009 amendment), no other player or
reported connection, no match traffic, no peer-to-peer setting, no patch or emulator change.

## Short answer
**It is not a loading screen. The match is still paused: "Resume" closes the pause menu but
never un-pauses the game.** At the intermission there is no ice to show behind the menu, so only
the menu background stays. The same happens when the game is paused in the middle of the first
period: the menu closes and a frozen picture of the ice stays, the clock stopped. So this is not
about the intermission. **No Rivals match with a pause or a period end in it can be finished.**

**Why the pause menu never asks the game to resume is not determined.** No server reply tried
changed it. The match was not played to the end, and no result is reported.

## Method
- The throwaway server of R-047 to R-051 (`.local\research\t140\`, never committed) with
  R-051's switches (run G), plus one new switch for run 7 (`.local\research\t145\patch1.py`).
- Read-only Frida hooks, loaded only once the match was running and unloaded before each close
  (`.local\research\t145\hook1.js` to `hook8.js`, never committed).
- Static reading of the 1.60 binary (read only).
- Game runs with the game-test skill. Period length 2 minutes (a server value, as in R-051).
- Run 9: a Squad Battles match on the real server, as the comparison.

| Run | Protocol log session | What was done | What happened |
|---|---|---|---|
| 1 | `20261210-184010Z-37a40d` | hooks on one of the game's pause parts (the online pause controller), then Resume at the intermission; later circle and options | hang reproduced; that part is switched off; nothing asked of the server; circle and options do nothing |
| 2 | `20261210-185049Z-4c2f05` | hooks on eight of the nine pause parts, then Resume | none of them is asked anything after Resume; the pause manager still says "paused" |
| 3 | `20261210-190056Z-748cb0` | a hook script with many hooks | **the game crashed while it loaded** (illegal instruction) |
| 4 | `20261210-190856Z-61ff92` | hooks on the two "resume" functions and the pause manager, then Resume | neither function is called; the pause stays |
| 5 | `20261210-191819Z-1365fa` | circle (Back) instead of Resume; hooks on data jobs | same hang; no data job is started |
| 6 | `20261210-192711Z-8837bf` | pause in the middle of the 1st period, then Resume | pausing works; after Resume the menu closes and **the picture stays frozen** |
| 7 | `20261210-193455Z-cc99a3` | server also tells the game it is "in game" (`NotifyGameStateChange` 131) at match start; no hooks | no change: frozen after Resume |
| 8 | `20261210-194056Z-16bb88` | server refuses 4101 (post-match information); no hooks | no change: frozen after Resume |
| 9 | `20261210-194703Z-c58bb5` | Squad Battles, real server, pause in the 1st period, Resume, hooks of run 4 | resume function called, reasons cleared, **play goes on** |

## Evidence

### 1. The game stays paused (runs 1, 2, 4, 5, 6)
The game has one "pause manager" (`NHL::PauseManager`, update function `0x5265140`). It keeps a
set of pause reasons (bits, at `+0x1c`), a state (`+0x10`, 2 = paused) and a step number for a
change in progress (`+0xc`, 0 = none).

| When | Reasons | State | Step |
|---|---|---|---|
| playing | none | 0 | 0 |
| pause pressed in the 1st period (run 6) | `0x1004` | 0, then 2 | 0, 1, 2, 0 |
| at the intermission menu (runs 2, 4, 5) | `0x200` | 2 | 0 |
| after Resume, both cases, watched 15 s and more | unchanged | 2 | 0 |

So pausing goes through completely, and after Resume nothing changes. It is not waiting half-way
through a change: no change was ever started.

Pictures (run 6, and again in runs 7 and 8): after Resume the ice is shown without a menu and
without the score bar; two pictures 12 to 14 seconds apart show every player in the same place.
In run 8 the arena clock reads the same time as the pause menu did.

### 2. The menu never calls the game's resume function (runs 4, 5, 6)
The binary registers two functions for the pause menu to call, by name:
`UIFullPauseResumeHandler` (`0x5597750`, which clears pause reasons 2, 3, 7 to 15 and 30, so
both values seen above) and `UILimitedPauseResumeHandler` (`0x55977a0`). Neither was called
when Resume or circle was pressed, no pause reason was cleared, no data job was started and
nothing was sent to the server.

The menu itself is a script in the game's files (the emulator log shows it looking for files
under `nhl/ui/features/gameplay/vvms/pausemenu/`). The script was not read. It does react to the
button (the menu closes), so it takes some path that does not end in a resume.

The same hooks in Squad Battles do fire (section 4), so they are on the right functions.

### 3. Parts that were looked at and are not the cause
- The game-modes online pause controller (`0x25cc810`, class name
  `NHLGameModesOnlinePauseController`), which in an online match sends each side's changes to
  the other and waits for theirs: **switched off** in this match (its "active" byte is 0).
- The pause manager's wait for all machines to be ready: never entered (step stays 0).
- Our reply to 4101: refused (run 8) or answered with made-up values (runs 1 to 7), same result.
- The Blaze game state: left as "initializing" (R-051) or set to "in game" (run 7), same result.

### 4. Comparison: Squad Battles (run 9)
Same moment (paused in the 1st period), same hooks:

| | Rivals (run 6) | Squad Battles (run 9) |
|---|---|---|
| pause reasons after pausing | `0x1004`, state 2 | `0x1004`, state 2 |
| Resume pressed | menu closes | menu closes |
| `UIFullPauseResumeHandler` | **not called** | called; it clears the reasons |
| pause manager afterwards | still `0x1004`, state 2 | no reasons, state 0 |
| picture | frozen | playing: score bar back, clock running |
| pause menu's button row | has "Network performance" | does not have it |
| asked of the server when pausing | 2089/4, 2148/4101 | neither |

So the pause itself is the same in both; the difference is what the menu does on Resume.

### 5. R-051's guess: the missing "other players connected" event
Not confirmed and not ruled out. What can now be said: the game is not waiting for a message
after Resume, because the resume is never requested. It is **possible** that the menu script
chooses its path from something that only exists once the game's connections are up (the pause
menu offers "Network performance", so it treats the match as an online one). Testing that by
reporting a connection to another player is outside the limits (REQ-054), and with one user
there is nothing the server could truthfully report.

### 6. What is reported
| When | Request |
|---|---|
| match start | 9/28, 2188/8 (`GMOD` 73, `GMID` the created game, `DIFF` -1), 2148/305, 9/28 |
| pause menu opened, in a period or at the intermission | 2089/4, 2148/4101 |
| Resume | nothing |
| end of match | **never reached**: no 406, 28/2, 4004 or 1101, and no 4103 after the match began |

The game's own names for the Rivals post-game data (`nhl:ut:rivals:post-match:*`, in the binary)
belong to the screens after a match; they were not seen at work.

R-051 listed 2089/4 and 4101 as the intermission's requests. They are sent whenever the pause
menu opens (run 6).

## Conclusion
| Question | Answer | Confidence | Basis |
|---|---|---|---|
| What is the "loading screen"? | The match, still paused, with the menu gone | confirmed | pause manager read in runs 2, 4, 6; frozen pictures in runs 6 to 8 |
| Is it only the intermission? | No, any pause | confirmed | runs 6 to 8 |
| Why does Resume not resume? | The pause menu does not call the game's resume function | confirmed | not called in Rivals (runs 4 to 6), called in Squad Battles (run 9) |
| Why does the menu not call it? | Not determined | unknown | the menu script was not read |
| Can a server reply fix it? | None found. Two tried | unknown | runs 7 and 8 |
| Was the match finished? | No | confirmed | all runs |
| Patch or emulator change needed? | Not made; not shown to be enough | unknown | |
| REQ-054 | Kept: one user, no second player, no reported connection, no match traffic | confirmed | protocol logs |

## Not determined
1. What the pause menu script checks, and what it calls instead of the resume function.
2. Whether a match that is never paused would get to the end: a period end opens the pause menu
   by itself, so every full match is paused at least twice.
3. The end-of-match reports and post-game screens.
4. Whether "Quit" from the pause menu works and what it reports (not tried).
5. Whether the end of the match has a further online wait once the pause is solved.

## Proposed tasks (not added), in order, with size
0. **Owner decision (no code).** (a) Keep Squad Battles as the match mode and give it Rivals-like
   standings (ADR-0009 option b; needs a spec change); (b) one more spike, item 1; (c) allow a
   change in memory, item 2.
   Recommendation: (a). Rivals has now taken six spikes (T-140 to T-145), and each step has
   found a further place where the game expects a real opponent.
1. **Spike, medium (1 session):** read the pause menu script from the owner's game files (read
   only, working copy under `.local\`, never committed) and find the condition on Resume. If it
   is something the server sends, send it. Limit: the script format has not been looked at.
2. **Spike, small to medium, only with the owner's approval (changes the emulator):** a memory
   change tied to 1.60 that makes the pause menu's Resume run `0x5598470` (clear the pause
   reasons), or that makes game type 67 count as not online (the bit table at `0x25a0435`,
   R-050). Neither was tried; either may expose further online waits at the end of the match.
3. R-051's build items 2 to 4 (match start, result, screen content) only after 1 or 2 has taken
   a match to its reports.

## Proposed spec changes (not made)
- `docs/design.md` 3.8: Rivals starts with a one-user created game; it cannot be finished,
  because Resume does not resume [C for the symptom, U for the cause, R-052].

## Traps for later tasks
- A frozen game after Resume looks like a loading screen at the intermission. Pause during the
  first period (about 25 s in) to test a fix in 5 minutes instead of 8.
- Loading a Frida script with about 20 hooks crashed the game (run 3); 5 or 6 hooks were fine.
  One tiny function cannot be hooked at all (`0x5290960`).
- Closing the Frida session after the game had exited returned at once, every time. Order used:
  unload the script, close the game, then close the session.
- A match with no pause was not tried; do not assume the clock runs to the end.
- Screenshots of a match show real player names on jerseys and line cards: never commit them.

## Safety and club
- Every run started a match in the saved club; it was put back after each with `Hut.Admin
  restore` (sha256 `06997d2d...`, the owner's club, checked at the end).
- Strict `net-report.ps1` exit 0 for all nine emulator logs (`20261210-184020-285Z`,
  `185059-486Z`, `190106-138Z`, `190906-233Z`, `191829-219Z`, `192722-098Z`, `193504-722Z`,
  `194106-546Z`, `194707-518Z`); only the known router search was refused.
  `snapshot-game.ps1 -Compare` exit 0.
- Run 3 ended with the emulator crash (exit code -1073741819), so `run-game.ps1` reported that
  run as failed; its network report and game-folder check passed.
- No peer-to-peer setting was sent (`NTOP` 255 throughout). No other player was named as part of
  the game and no connection to anyone else was reported. No answer to CompetitiveSeasons 4.
- The throwaway settings file was put back. The emulator's network switch is off; no emulator
  change, no memory patch, no change to the game folder, no game setting changed.
- No text in logs, files or screens asked for any action.

## Working files
`.local\research\t145\` (never committed): hook scripts and their logs, protocol logs of the
runs, `patch1.py`, `run.sh`, `ready.sh`, `pausetest.sh`, `sb.sh`, network reports.
