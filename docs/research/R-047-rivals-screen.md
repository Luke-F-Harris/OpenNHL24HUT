# R-047: The Rivals screen and a CPU match from it

Task: T-140. Date: 2026-12-08. Time spent: 1 session, WORK IN PROGRESS (this file is updated as runs finish).
Unknowns addressed: U9, U3, U8.

## Question
What does the Rivals screen ask the server, which replies open it and show a division and
standings, and can a CPU match against a server-supplied opponent be started from it and
its result reach us, by server replies first, a memory patch or emulator change only if
replies cannot? No imitation of a human opponent or of match traffic (REQ-054).

## Method
1. R-008, R-010, R-035, R-036, R-039, R-042 read first.
2. A throwaway copy of the server (`src\`, `scripts\` of commit 7b1c4aa) under
   `.local\research\t140\repo\`, changed by `patch.py` to `patch4.py`, with values read at each
   use from `.local\research\t140\t140.json` (opponent user number, period length, switches).
   Settings: a copy `hut.jsonc` whose only changes are an absolute `paths.local_root` and a
   `"73": "unranked"` entry in `matches.mode_kinds`. No tracked file was changed.
3. Game runs with the game-test skill (`boot.sh`, `s.sh`: press, wait, picture, list new
   requests). Read-only look at the running game's memory (R-042 tool) and static reading of
   the 1.60 binary (R-007 tools; addresses are the binary's own, load base 0).
4. Club: `club.db` (sha256 06997d2d...) was not written by the runs that are described here
   as far as the server log shows; it is to be restored from the copy under
   `.local\owner-test\2026-12-08\` and the hash checked at the end (see "Closing checks").

| Run | Protocol log session | What it got to |
|---|---|---|
| A | `20261208-172239Z-e79cbb` | Rivals screen, setup screen with our opponent, crash on Ready |
| B | `20261208-172856Z-*` | as A with the crash fixed; error popup after Ready |
| C | `20261208-174023Z-*` | Rivals screen with all four tabs; Play now did nothing |
| D | `20261208-174644Z-*` | as B with Squad Battles' team form; same popup |

## Evidence (confirmed in runs unless marked)

### 1. The Rivals screen's requests
Opening it from HUT, Online tab, HUT Rivals tile: 4103 `getRivalsUserState` (three or four
times), 2089/4, 4102 `getRivalsTiers` (`CSCH` 1, then 0), 2006 `setTutorialViewed` (`NUM` 284),
4100 `getRivalsDivisions` (`SCID` 0). Play now: 4103, 707 (own squad), 1022, 301; Options:
908 (`GMOD` 73), 9/1 twice, 707, 2072/10 (`GSGT` 67), 30722/13, then GameManager 4/10.

### 2. What the screen shows, by reply
| Reply | Effect |
|---|---|
| 4103 as the server sends today (`PLGM` empty, `QFRW` absent) | only the "Weekly Rivals" tab: "5v5, Arcade, 5 minutes", Rules, games remaining 0, Play now, a spinner in the weekly win rewards box |
| 4103 with `PLGM` a list of five non-zero numbers | four tabs (Weekly, Rank rewards, Win rewards, Division); the division badge and "Skill rating 500" (from `SKRT`) at the top right; "Time remaining" (from `SEND`); win rewards box says no tiers |
| 4102 success with `TRLS` (three tiers: `TIER`, `TNAM`, `TDSC`, `MNPT`, `MXPT`, `ASST`, empty `RWST`) and `USTR` 2 | Rank rewards tab lists the tiers with their points and marks the current one; the reward panel keeps a spinner (rewards lists empty) |
| 4100 | not asked in run C; its use for the Division tab (left empty in the picture) is unknown |

Why `PLGM`: the reply reader (`0x40576b0`) takes the state "PLAYING" if `QFRW` is set;
otherwise from `PLGM`: empty or first entry 0 is "NON_PLAYED", last entry 0 is
"PLACEMENT_IN_PROGRESS", else "PLACEMENT_COMPLETE". The hub shows the three extra tabs only
for the last and "PLAYING" (`rivalshub.lua`). Confirmed (code and run).

### 3. A server-supplied opponent in the Rivals setup (the key result)
- The Rivals setup screen is the same one Squad Battles uses (R-042). With the settings
  of T-131 it shows Select sides, then Ready team.
- The game sends `setTeamInfo` (2072/100) for the other side with custom team 0. If the
  server writes the game attribute `teaminfo_<side>` with `CTID` = the user number of one
  of our generated opponents, **the game asks `SquadLoad` (707) for that user** (TYPE 0,
  SQID 0; our existing reply for listed opponents serves it), shows the opponent's
  abbreviation, name and "CPU" on the setup screen after Ready, and asks 4114 for it.
  Nothing but server replies was changed. Confirmed (runs A, B, D: pictures of the screen).
- Rivals sends no starting lines (370) and no strategies (400) for that side. Without
  `startinglinesinfo_<side>` the game **crashes** in configure game (binary `0x4b938d4`: the
  away starting lines object is missing; run A, exit code -1073741819). Writing that
  attribute from the server (`4,0`, as the player's side sent) removes the crash. Confirmed.

### 4. Where it stops: "Failed to retrieve data", code ...9999, configure-game
After Ready on both sides the game sends the sequence of R-042 section 3 (230, 40, 120, 50,
350, 240, 440 `GSTA` 8), then 4114 and 707 for the sides, and shows the popup
`12041973D56ED33E-...9999-...` (service `nhl:ut:game-setup:configure-game`) about 2 s later,
leaves the group and goes to the main menu. No match starts. No second user is involved.
Run B left a pointer to the message "missing away team info" in memory
(`UtGameSetup::ConfigureGameCallback1`, binary `0x940c77b`, raised at `0x4b93a86` when the
away side's starting lines output has no `StartingOffenseLineId`); run D, with the team in
Squad Battles' own form (`-1,0,<user>,-1,0,-1,0,-1`) and a `challengeinfo` attribute, shows
the same code but its message was not caught. So the cause is **likely** the away side's
starting lines, **not confirmed**. The job that makes them (`0x3becd50`) reads
`startinglinesinfo_<side>` and, if there is none for the side, asks the stock team's lines.

### 5. Play now after visiting the Division tab
In run C, Play now did nothing (no request) and no button worked after the tabs had been
visited (circle, square, r1 too), while the clock kept running. Cause unknown (the Division
tab's data was never answered). Not repeated in runs B and D, which went straight to Play now.

## Conclusion (so far)
| Question | Answer | Confidence |
|---|---|---|
| Does the screen open and show a division and tiers with server replies alone? | Yes (section 2) | confirmed |
| Can a server-supplied CPU opponent get onto the setup screen from Rivals? | Yes, with server replies alone | confirmed |
| Does a match start? | Not yet: stops at configure game (section 4) | confirmed |
| Does the result reach us? | Not determined | unknown |
| Memory patch or emulator change needed? | None so far | |

## Not done yet
A started match, its reports (2188/8, 28/2) and the Rivals post-game requests; the cause of
section 4; 4100; build tasks (to be proposed here when the finding is complete).
