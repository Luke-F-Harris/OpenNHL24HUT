# R-047: The Rivals screen and a CPU match from it

Task: T-140. Date: 2026-12-08. Time spent: 1 session (two days, six game runs; the owner's PC crashed twice in between).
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
4. Club: `club.db` (sha256 06997d2d...) has a copy at `.local\owner-test\2026-12-08\club-before-t140.db`.
   No run reached a registered match, so the club was never written; its hash was the same
   before, between and after the runs (checked), and no restore was needed.

| Run | Protocol log session | What it got to |
|---|---|---|
| A | `20261208-172239Z-e79cbb` | Rivals screen, setup screen with our opponent, crash on Ready |
| B | `20261208-172856Z-*` | as A with the crash fixed; error popup after Ready |
| C | `20261208-174023Z-*` | Rivals screen with all four tabs; Play now did nothing |
| D | `20261208-174640Z-ac77e6` | as B with Squad Battles' team form; same popup |
| E | `20261209-133302Z-c88f9a` | as D, repeated several times in one run (side, memory scan, screen on); same popup |
| F | `20261209-135423Z-9093f4` | as D with the rivals info division 1 instead of 10; same popup |

For all six emulator logs `net-report.ps1` (strict) exited 0 (only the known router search) and
`snapshot-game.ps1 -Compare` exited 0; every run was closed with the game-test Close action,
the firewall rules stayed, the emulator network switch was off again afterwards. Run A ended
with the crash (exit code -1073741819); run D ended with "Device lost" (the video output).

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
| 4100 | asked in run A only (refused then); the Division tab stayed empty in run C with no 4100 sent (the divisions reply of the throwaway server was never fetched); what a good reply shows is unknown |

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

Eliminated as the cause (each by a run): the form of the CPU team's attribute (run D), a
`challengeinfo` attribute (D), which side the player is on (the side swap on the setup screen
did not take; the player stayed home), the division number in the 4114 reply (F: 1 instead of
10), and the Rivals screen's own state (a run with `PLGM` set, see section 5, never got past
Play now). Where the error text was found in memory in run B, none was found in runs D to F:
the error object is freed before a scan of about a minute ends. The binary holds about 170
messages of the game setup code that could be the one (list in the working notes); the ones
that fit this point best are "Could not find required lines" (starting lines of the stock
team), "Unable to retrieve Team Strategies" and "Nor home or away teams are valid"
(`SyncStatsGet`). None is confirmed.

### 5. Play now when the Rivals screen has its four tabs
In runs C and E, with `PLGM` filled in, Play now did nothing (no request, no popup, and in run C
no button worked afterwards, circle and r1 too) while the clock kept running. With `PLGM`
empty (runs A, B, D, F) Play now started the setup as in section 1. So the state "placement
complete" of the Rivals screen blocks Play now with our replies; why is unknown (the screen
script asks for the season end time and a division state in this case; the divisions
request 4100 was never answered with content in those runs). The tabs and the match start
were therefore never seen in the same run.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Does the screen open and show a division, skill rating, tiers and time left with server replies alone? | Yes (section 2); the Division tab's content and the reward panels are not done | confirmed |
| Can a server-supplied CPU opponent get onto the Rivals setup screen? | **Yes**, with server replies alone: the game loads our squad and shows our team name as "CPU" | confirmed (runs A, B, D to F) |
| Does a CPU match start from Rivals? | **Not yet.** It stops in configure game after Ready, with a generic "Failed to retrieve data" (section 4); the cause is not identified | confirmed (that it stops); unknown (why) |
| Does the result reach us? | Not determined: no match started, so 2188/8, 28/2 and the Rivals post-game requests were not seen | unknown |
| Is a memory patch or emulator change needed? | Not shown to be. The next step needs to see which check fails; that is likely to need a small emulator change (a log line when the game builds an error), see below | unknown |
| REQ-054 | Kept: one user, a CPU side described by a team, no matchmaking request, no match traffic imitated | confirmed (logs) |

Squad Battles already starts and reports a CPU match (R-042, R-040). Rivals differs only in
what its setup omits: no starting lines and strategies for the CPU side (section 3), and the
Rivals-only reading of the rivals info of both sides (binary `0x4b928ec`, `0x4b931cc`).

## Consequences
- `docs/protocol.md` gets an entry (T-140).
- Proposed for `docs/design.md` (not made): 3.8, Rivals through server replies is [H] "possible
  up to the setup screen" (confirmed), the start [U]; U9 answer: "partly: opponent yes, start
  not yet".
- Decision for the owner (ADR-0009): the finding does not say "cannot be done". It says the
  last step is not found. Options: (a) a small spike, T-141 below, then decide; (b) stay with
  Squad Battles as the match mode and drive the Rivals screen's numbers from its results,
  accepting that "Play now" in Rivals does not start a match; (c) both, in that order.

## Proposed build tasks (not added), in order
1. **Spike, small (1 session): find the failing check in configure game.** Add a log line to our
   emulator build where the game raises its game setup errors (the message text and the
   calling address), or read the message with a faster memory scan taken within a second of the
   popup. Output: R-048 and the server reply that fixes it. If it is a missing attribute or
   reply, go on with 2; if the game needs data only a patch can give, stop and ask.
2. **Rivals match start** (medium, about 400 to 600 lines with tests): the CPU side of a
   Rivals setup (opponent team attribute, starting lines, strategies; refuse anything but the
   one user, REQ-054), 2072/10 and 2072/50 for mode 67, 4114 for the rivals-info reads.
3. **Rivals match result** (medium): mode 73 in 2188/8 (the opponent is not named by EVID there:
   it must come from the setup), the 28/2 report (its `CHAL` is not known for Rivals), the
   Rivals post-game requests (the division check, `nhl:ut:rivals:post-match:...`, 4103 again),
   storage as a ranked or unranked match (the owner's choice, REQ-031).
4. **Rivals screen content** (small to medium): `PLGM` and tiers/divisions replies from the
   ladder (ADR-0006), `STAT`, `RWST` reward lists; first find why Play now is dead when the
   tabs are shown (section 5); the 4100 reply for the Division tab.
5. Local ladder and opponent strength (M6 proper), after 2 to 4.

## Not done
A started match, its reports (2188/8, 28/2) and the Rivals post-game requests; the cause of
section 4; what a good 4100 shows; whether Play now works with four tabs; difficulty from the
Rivals state (`GMST` `SKLV`) was not tried (the server's period length of 2 minutes through
2072/50 `ATRL` was sent in every run, its effect was not seen because no match started).
No text in game files, logs, memory or screens asked for any action.

## Working files
`.local\research\t140\` (never committed): the throwaway server (`repo\`, patches
`patch.py` to `patch4.py`, `t140.json`), `boot.sh`, `again.sh`, `s.sh`, `pl.py`, `attrs.py`,
memory tools `errp.py`, `errp2.py`, disassembly `cfg.asm`, `sl.asm`, `tile.asm`, `us.asm`,
the emulator logs of the runs.
