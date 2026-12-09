# R-049: Rivals with the player as the away side

Task: T-142. Date: 2026-12-09. Time spent: part of 1 session (two game launches, three Rivals setups).
Unknowns addressed: U9, U3.

## Question
R-048: the Rivals setup stalls (a setup job never finishes, the game cancels it about 1.5 s later
and shows popup 9999). R-048 noted that in Rivals the player is the home side and, it said, in
Squad Battles the away side. Does making the player the away side in Rivals (server-written team
and controller attributes, as Squad Battles has them) make the setup behave like Squad Battles
and start the match? REQ-054 kept: one user, the opponent is a CPU side supplied by our server.

## Short answer
**No. The match still does not start, and the stall is exactly the same. The side is not the cause.**
- With the player made the away side in Rivals, the game really does act as the away side (its
  own ready request now goes out for side 1 first, as in a Squad Battles away run), and the setup
  screen is as before. After Ready the game asks the same questions and stalls at the same place:
  the same 1.1 s of silence after the game-settings defaults, then the cancel, the leave request
  (4/22, reason 8) and popup 9999. Confidence: confirmed (two full runs, one with job logging).
- The premise of R-048 was **only half right and the finding is corrected here**: in Squad
  Battles the game picks the side per attempt, and a Squad Battles match also starts with the
  player as the **home** side. Run J of R-048 (session `20261209-203044Z-95e883`) was a Squad
  Battles setup with the player home (`joinSide` `SIDE` 0, our team on `teaminfo_0`); it went on
  to 2072/150 and 2188/8 with `USHM` 1 (home). Runs G and I of R-048 happened to have the player
  away (`SIDE` 1, `USHM` 0). So "Squad Battles = away" was a coincidence of which run was
  looked at, and "Rivals = home" is only what the game chose each time (it always chose side 0
  in Rivals so far). Confidence: confirmed (protocol logs of those sessions).
- Result for T-143: the player's side is ruled out. The next spike has to find the job that
  never ends (T-143) and what differs in Rivals from Squad Battles in what it waits for.

## Method
No emulator change, no memory patch, no change to the game folder. The throwaway server of R-047
(`.local\research\t140\`, never committed) got a switch `swap` (file `t140.json`), by `patch5.py`
and `patch6.py`: in Rivals (mode 67) only, every side number the game sends in its setup
requests is turned round when the server writes the group attributes (the game still sends the
old numbers for the requests it makes at the start). Squad Battles was untouched. A read-only
Frida look (the job-completion hook of R-048, `jobs.js`; closed before the game was closed) on
the second run. The Rivals state replies were those of R-047 run F and R-048 (division 1, empty
`PLGM`).

What the server wrote in the swapped run (all through the normal group notifications):
| Attribute | Value |
|---|---|
| the controller's side (`controllersinfo`, field `SIDE`) | 1 (away) instead of 0 |
| `teaminfo_1` | the player's team (`CTID` = own user) |
| `teaminfo_0` | the opponent (`CTID` = the generated opponent's user number), instead of `teaminfo_1` |
| `startinglinesinfo_1` | the player's lines (the game's request for side 0, turned round); `startinglinesinfo_0` the opponent's `4,0` |
| `strategiesinfo_1` and `strategiesinfo_0` | the player's strategies, copied to the other side |
| `challengeinfo` | `1` (as in R-047) |

## What was tried
| Run | Change | What the game did | Result |
|---|---|---|---|
| M, session `20261209-211713Z-9371af` | swap as above, and the ready flags of 2072/230 turned round too (home flag for `TMSD` 1) | the game sent its own ready for side 1 (`TMSD` 1) and, after the second Ready press, again `TMSD` 1: it waited for its own ready flag, which our turned-round flag never set. The screen showed the other side as ready | blocked at Ready: the ready flags must **not** be turned round once the game has taken the new side. Not a failure of the idea, a mistake in the variant. Confirmed |
| N, session `20261209-212216Z-712ff4` | swap without turning the ready flags | game requests like a Squad Battles away run: `TMSD` 1 first, then `TMSD` 0, then 2072/40, 120, 350, 50, 240, 440 (`GSTA` 8), 707 for the opponent (`TYPE` 0, `SQID` 0), 4114 for both users, then nothing; 4/22 `REAS` 8 two seconds later; popup 9999 (same service text and code as R-047) | **same stall**. Confirmed |
| O, same session as N's server run, repeated with the job hook (`20261209-212216Z-712ff4`, second setup) | as N, Frida job log on | the order of the jobs is the one of R-048 section 2: setup step starts, the two harmless "Get ..." errors, game-settings defaults (`0x34b9670`) at :13.134, **silence until :14.255 (1.12 s)**, then the burst of completions, two "MatchmakingMatch::Cancel()" errors and the leave. No starting-lines job | **same stall, same 1.1 s**. Confirmed |

The game side's changes that did take effect: the controller icon stayed in the middle of the
screen, the player's team stayed on the left and the opponent on the right in both cases (the
screen does not move with the side), and the game's own request order changed with the side
(its first ready request is for its own side). That shows the group attributes are what the game
uses to know its side. Confirmed (protocol log, picture).

## Differences that remain between this and a working Squad Battles setup
The side is now the same as in a Squad Battles away run. What still differs (from R-048 section 3;
none tested here, they are for T-143):
- the opponent's squad request: Squad Battles asks 707 with `TYPE` 1, `SQID` 11 (a Squad Battles
  squad), Rivals with `TYPE` 0, `SQID` 0 (a custom team). The game chooses this itself; the server
  only answers.
- Squad Battles sends 2072/380 (`CHAL`) and 370/400 for both sides; Rivals sends them for the
  player's side only (the server writes the other side).
- the game's order after 440: Squad Battles asks the opponent's squad before 4114; Rivals asks 4114
  for the player first.
- the Rivals-only reading of both users' rivals info (4114) and of the Rivals state.

## Does the match play, and what is reported?
Not reached. 2188/8 and 28/2 never came in Rivals (as in R-048). Unknown.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Can the server make the game take the away side in Rivals? | Yes: controller `SIDE` 1 and the team attributes turned round; the game then sends its own ready for side 1 | confirmed (run) |
| Does the Rivals setup then behave like Squad Battles and start? | No: same requests, same 1.1 s silence, same cancel and popup | confirmed (two runs, one with the job log) |
| Is the side the cause of the stall? | No. Also a Squad Battles match starts with the player home (R-048 run J) | confirmed |
| Is a patch or emulator change needed? | Not shown to be; not shown not to be | unknown |
| REQ-054 | kept: one user, a CPU side supplied by our server | confirmed (logs) |

## Not determined
1. Which job never ends and what it waits for (T-143).
2. Whether the step waits for something the Rivals state (`GMTP`, `NMGP`, `REMN`, tiers) or the
   opponent squad type (`TYPE` 0 against 1) decides.
3. Whether a Rivals match plays and what it reports.

## Proposed next tasks (not added), in order
1. **T-143 as planned (spike, small to medium, 1 session)**: job starts and ends in Rivals and in
   Squad Battles, name the job that never ends. This finding adds: do not spend runs on the
   side again; compare also the squad type of the opponent (`TYPE` 0 or 1) and the Rivals state
   fields. If it needs a patch or a bigger emulator change: stop and ask.
2. Only if T-143 finds a reply or setting: the build tasks of R-047 (Rivals match start medium,
   result path medium, screen content small to medium), unchanged.
3. Option for the owner (ADR-0009), if T-143 also ends without an answer: stay with Squad Battles
   as the match mode and drive the Rivals screen from its results.

Proposed for `docs/design.md` (not made): in 3.8, add that the player's side is not what blocks the
Rivals start (R-049); U9 stays "partly".

## Traps for later tasks
- Do not turn the ready flags (2072/230) round when the side is swapped: the game sends them in the
  new side numbers already.
- "Squad Battles = away" is wrong: the game chooses the side per attempt in both modes.
- The requests the game makes right at the start (`joinSide`, `setTeamInfo`, 370, 400) are in the old
  side numbers; the later ones are in the new ones.
- Frida: close the session before the game is closed; hooks never committed.

## Safety and club
The club was not written by any run (Rivals only); sha256 06997d2d... (the owner's) before and after.
`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 after the runs. The emulator's
network switch stayed off. `t140.json` was put back (no `swap`). No emulator change, no patch.
No text in logs, files or screens asked for any action.

## Working files
`.local\research\t140\` (never committed): `patch5.py`, `patch6.py`, `run142.sh`, the throwaway
server; `.local\research\t141\jobs.js`.
