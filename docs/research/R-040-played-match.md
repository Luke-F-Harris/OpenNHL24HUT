# R-040: A played match, its report and its end

Task: T-118. Date: 2026-12-04. Time spent: 2 of 2 sessions (three game runs; the agent was
stopped once between runs for a PC restart).
Unknowns addressed: U7 (reporting), U2 (in part).

## Question
With the shortest periods, how is a CPU match reported: which messages, which state values, what
is resent, what happens on quitting and when the game or server stops mid-match, and what do the
post-game screens need (REQ-020, 030, 031; R-036 section 7)?

## Method
1. Three game runs with the game test and a **throwaway server**, never committed: a copy of
   `src\` and `scripts\` of commit fc73a0d under `.local\research\t118\repo\`, with one added
   file that reads made-up replies from `.local\research\t118\spike.jsonc` at each request
   (a body, an error, or **no answer at all**, with notifications), and two changes in the
   dispatcher: "no answer", and a `GameReporting` request our decoder cannot read is still given
   to that file. Settings: a copy `.local\research\t118\hut.jsonc` whose only change is an
   absolute `paths.local_root`; no tracked setting was changed.
2. Matches against the CPU in Squad Battles, difficulty Pro, period "2 minutes" (the selector
   offers 2, 3 and 4; 2 is the shortest and preselected). Nobody played: the CPU and our own
   side's computer players did; the button sender pressed cross about every 40 s, which
   resumes an intermission. One match took about 11 to 16 real minutes.
3. A throwaway decoder (`dec.py`) for the one request our decoder cannot read.
4. Static reading of the 1.60 binary (read only), tools of R-007 and R-036.
5. Club: backed up before each series of runs and restored from the batch copy afterwards
   (sha256 32409f03..., schema 1).

| Run | Protocol log session | Pictures (`.local\agent-test\`) | Emulator log | Content, end |
|---|---|---|---|---|
| A | `20261204-234626Z-a891c9` | `20261204-234630Z` | `20261204-234632-540Z` | match 1; closed, all checks passed |
| B | `20261205-000516Z-445a37` | `20261205-000520Z` | `20261205-000522-886Z` | matches 2, 3, 4; closed on match 4's end screen when the agent was stopped; network report and game folder check passed |
| C | `20261205-013922Z-f9c293` | `20261205-013927Z` | copy of the live log, `.local\research\t118\emu-run-e.log` | two quits, match 5, match 6; **the emulator's picture hung** in match 6 and the process could not be ended (section 8) |

`net-report.ps1` (strict) exits 0 for the three emulator logs; `snapshot-game.ps1 -Compare`
exits 0 after the last run. Run C started after a PC restart (Windows build 26300);
`scripts\init.ps1` passed before it.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game running.
**Confirmed (code)**: read in program code or a message description. **Likely**: follows from
these; a deciding step was not read or run. **Unknown**. Every value we send is our own.

## Evidence

### 1. Matches played to the end
"We" is the saved club. The report is section 3.

| # | Run | Opponent, our side | Report: us - them, `OVRT`, `SHOO`, `GTIM` | End screen | Our replies to 406 / 28.2 |
|---|---|---|---|---|---|
| 1 | A | 1st, away | 1 - 0, 1, 0, 3850 | not pictured (0 - 0 with 5 s left in the 3rd, `190046-m1-c`) | success / refused |
| 2 | B | 1st, home | 0 - 5, 0, 0, 3600 | 0 - 5; periods 0, 5, 0 (`192554-m2-stats`, `192559-m2-eog`) | success / success and notification 28/114 |
| 3 | B | 2nd, home | 1 - 0, 1, 1, 3900 | 1 - 0 after a shootout, SO column 1 (`194246-m3-eog`, `194254-m3-box`) | refused / refused |
| 4 | B | 2nd, away | 0 - 1, 1, 0, 3792 | 0 - 1 in the screen's title (`195750-m4-a`) | not answered / not answered |
| 5 | C | 2nd, away | 0 - 1, 1, 1, 3900 | 0 - 1 after a shootout (`210734-u-box`) | not answered / not answered |

The report's score equals the end screen's in all four matches where the screen was pictured
(wins and losses, regulation and shootout). **A shootout adds one goal to the winner's score**,
on the screen and in the report. Confirmed (run).

### 2. Every request of a match (confirmed, runs A to C)
| When | Request | Content | Reply we sent; what a refusal did |
|---|---|---|---|
| start | 9/28 `setClientState` | `MODE` 0 (`MDMD`, `STAT` 0) | refused (default), harmless |
| start | 2188/8 `matchRegisterStart` | `CLNT` 0, `DIFF` 2, `EVID`, `GMID` 0, `GMOD` 72, `LTYP` "", `PDLN` 2, `PTS` 0, `SID` 4294967295, `TID`, `UID`, `USHM` (1 home, 0 away) | `ID` 880001. Refused (T-131 runs): the match runs, 305 is not sent |
| start | 2148/305 `playGame` | `STAT` 1, `ACID` our 20 cards, scores and flags 0, `TID` 0 | empty success. Refusal not tried |
| start | 9/28 | `MODE` 2 | as above |
| play | nothing but pings; 2168/4 (objectives) when the pause menu was opened | | |
| end | 2148/406 `changePlayers` | `CARD`: our 20 cards in full, `STAT` with the match's numbers (section 4), `UID` | section 6 |
| end, 1 to 3 s later, without waiting for the 406 reply | **28/2 `GameReporting submitOfflineGameReport`** | the result (section 3) | section 6 |
| after the 28/2 reply, or 10 to 17 s without one | 25/5 `getListForUser` (recent players) | | refused, harmless |
| when the post-game screens open (30 to 80 s after the end; at once if cross skips the closing scenes) | 2089/4, 2168/4, **2148/4004** `getSquadBattlesMatchInfo` (`BID`, `UID`), **2148/1101** `getGameRewards` (`GMID`, `UID`) | | section 5 |
| leaving: "Finish game", "Yes" | 9/28 (`MODE` 0, 0, 1), 4/22 `REAS` 8, 4/177, 4/66, then 707, 30722/20, 301, 4000, 4001, 2089/4, 4005, 2006 | | back on the Squad Battles opponent screen |

- No `playGame` is sent at the end, and **no `matchRegisterFinish` after a match whose reports
  were accepted** (match 2). Confirmed (run).
- `EVID` and `TID` of 2188/8, `BID` of 4004 and `CHAL` of the report are the **opponent's place
  in our 4001 list (`OPID`, from 1)**: 1 for the first opponent, 2 for the second, in all
  matches. Confirmed (run) for the values; the meaning is likely.
- `GMID` of 1101 and `ID` of 2188/9 are **the number our 2188/8 reply gave**. Confirmed (run).
- 406 and 28/2 carry **no match number**: the report's `GRID` is 0 (we never gave the group a
  report number). Confirmed (run).

### 3. The report, 28/2 (confirmed, run, five reports; names from the message)
**Our decoder cannot read it**: it uses TDF wire type **7**, "variable" (a value that names its
own type). Its form is the one `docs/protocol.md` gives for the generic value (type 12): a
present byte (0 ends it), the type number, one field with the same tag, a zero byte. With that
rule the whole body reads to its last byte (825 to 828 bytes). The request's fields are those of
`Blaze::GameReporting::SubmitGameReportRequest` in the binary (`FNSH`, `PRVT`, `RPRT`).

| Path | Seen |
|---|---|
| `FNSH` | 0 (`FINISHED_STATUS_DEFAULT`) |
| `PRVT` | variable, absent |
| `RPRT.GRID`, `RPRT.GTYP` | 0; "error_unknown" |
| `RPRT.GAME` (variable, type 0x721D6F6A) `.GAME` | holds `GAMR` and `PLYR` |
| `GAMR.CGRT` (variable, type 0xB4F63331) | `CHAL` 1 or 2 (above), `GMDF` 2 (as `DIFF`), `PLEN` 2 (as `PDLN`), `ROND` 0, `SCAT`, `SEAS` 0 |
| `GAMR` | `GTIM` game seconds played (3600; more after overtime), `ISGO` 1, **`OVRT`** 1 if overtime was played, **`SHOO`** 1 if a shootout, `PLEN` 1200 or 300 (the seconds of the last timed period, likely), `TYPE` 102, `GCAM` 100, `GRID` 0, `GTMF` |
| `PLYR[our user number]` | **`SCOR` our score, `OSCO` the opponent's**; `TSID` 0 when we were home, 1 away; `WINS`, `LOSS`, `OTL` **0 in every report, also in wins and losses: do not use**; further rating fields |
| `PLYR[...].CPRT` (variable, type 0xF2C28C8C) | team numbers (`SHTS` shots, `SHTA` shots against, `HITS`, `FOW`, `FOL`, `PIMS` penalty seconds, `PPG`, `PPGA`, `TOA`: equal to the end screen where compared), `PCL` our 20 card database numbers, `OPCL` the opponent's 20 |

`PCL` equals the set of player database numbers of the squad we sent for the club, and `OPCL`
that of the squad we sent for the chosen opponent, in all five reports (script `check.py`).
Confirmed (run).

### 4. The cards of 406 (and of 2188/9)
`STAT` of each card came back with five numbers; we had sent zeros (T-129).

| Card | Reading | Check |
|---|---|---|
| skater | games, goals, assists, plus/minus, penalty minutes | penalty minutes 2 + 2 = the screen's 4:00 (match 2); match 1's goal on one card, one in the 4th place on two others. Games and penalties confirmed; the rest likely |
| goalie | games, wins, seconds played, goals against, shots against | match 2: 2051 + 1549 = 3600 s, 5 and 0 against, 16 and 1 shots = the screen's 17 |

**A shootout appears in no card's goals or goals against** (matches 3, 5), so the score cannot
be taken from 406 alone after a shootout; only the goalie's "wins" tells the winner. The report
of section 3 is the one message with the score. What the game does with season numbers other
than zero is unknown.

### 5. What the post-game screens need (run, matches 2 to 5)
Screens: closing scenes (cross skips), then tabs "Squad Battles", "Coin summary", "Objectives",
"Game stats", "End of game" (r1; "Finish game" is preselected on the last), then "Quit game /
Are you sure" with "No" preselected.

| Reply | Fields sent (accepted) | Shown |
|---|---|---|
| 4004 | `ID` (the request's `BID`), `SEAS` 1, `MCMP` 22, `MRST` 33, `GOAL` 11, `SKIL` 44, `MODI` 1.0, `DIFF` 1.0, `PNTS` 321, `PRBP` 913, `FNBP` 1234, `RNKS` five of {`ASST`, `BPS`, `TIER`, `TNAM`} | "Match completion" 22, "Match result" 33, "Goals scored" 11, "Skill bonus" 44, "Modifier" 1.00, "Battle points earned" +321, a bar counting from 913 to 1,234 against the ranks (`192533-m2-sb`) |
| 1101 | `GMID` (the request's), `COML` 100, `SKIL` 0, `FANA` 0, `CONS` 750, `TTLC` 10750, `WONG` 0, `BONU` empty, `GMDF` 1.0, `HHIS` 0, `HHMO` 1.0, `PKID` 0 | "Completion" +100, "Skill bonus" +0, "Fan appreciation" +0, **"Total coin reward" +100**: neither `CONS` nor `TTLC` (`192546-m2-coins2`) |

- With success to 406, 28/2, 4004 and 1101 the screens run and lead back to the Squad Battles
  opponent screen, then circle to the hub: **no popup, no crash** (match 2). Confirmed (run).
- 4004 refused (match 1, by a mistake in our reply file; 1101 answered): **popup "Unexpected
  error", main menu** instead of the screens. In match 3 406 and 28/2 were refused, 4004 and
  1101 answered, and the screens ran. So the popup is from 4004 (likely). **Our server today
  refuses 4004**, so a match played to its end now probably ends in that popup (likely, not
  run).
- The coins in the top bar stayed 10,000: nothing is saved. After leaving, the game asks 301
  and 707 again. That a credited balance then shows is likely (T-106).
- Pause menu and post-game "Objectives" with the onboarding setting at 0 (R-032): no popup.
- Not tried: 1101 refused; empty successes to 4004 or 1101.

### 6. Refused and unanswered reports, resending
| Case | What followed (confirmed, run) |
|---|---|
| 406 and 28/2 refused (match 3) | screens as normal; no resend; **at "Finish game" a 2188/9 is sent** |
| 406 and 28/2 not answered (matches 4, 5) | the game does not wait for 406; it goes on from 28/2 after 10 to 17 s; screens as normal; no resend; at "Finish game" a 2188/9 (match 5) |
| 406 accepted, 28/2 refused, then the 4004 popup (match 1) | no resend, no 2188/9 |
| 406 and 28/2 accepted (match 2) | no 2188/9 |
| quit's 2188/9 not answered | the game leaves at once, no popup; no resend during the whole next match in the same run |
| the next run after run A, and after run B (closed with match 4's reports unanswered) | **nothing about the earlier match is sent**: no 406, 28/2 or 2188/9 before the next match's start |

The 2188/9 after a finished match holds `STAT` 3, our match number, the 20 cards as in 406
(but the goalie's "wins" 0 even in the won match 3) and **`GMTM` 76800**, which is not the game
time (`GTIM` 3900 in both); its meaning is unknown. Which of the two failures (406 or 28/2)
brings it is unknown; match 1 hints at 406. It carries no score.

### 7. Quitting (confirmed, run C)
Pause menu, "Quit", "Quit game". Sent: 9/28, **2188/9 `matchRegisterFinish`** (`ID` our
number, `STAT` 3 `NOTFINISHED_IGNORE`, `GMTM` 216 with 16:24 left in the first 20:00 period:
game seconds played, `PLRS` 20 cards, `UID`), 9/28 twice, 4/22, 4/177, 4/66, the mode's
reload. **No 406, 28/2, 4004 or 1101.** With an empty success, or no answer: opponent screen,
no popup. Refused: the same (T-131, R-042).

### 8. The server or the game stopping mid-match
| Case | Seen | Confidence |
|---|---|---|
| server stopped during match 6 | the game looked up the redirector again and tried 127.0.0.1 (ports 42230, 443), so it notices and tries to reconnect | confirmed (run), but see below |
| what the screen shows then; whether the match goes on; whether it is reported after the server is back | **unknown** | |
| game process ended mid-match | it can send nothing at that moment (the connection ends) | run B closed on an end screen: only the connection reset |
| next session after the game was closed mid-match | **not run**. Likely nothing about the match is sent: no run showed anything kept from an earlier match (section 6) | likely |

**The emulator's picture hung** after match 6 started and before the server was stopped: the
emulator log ends its graphics lines with "WaitRegMem spinning > 2s" for both graphics queues,
and no picture could be taken from then on, while the program went on logging. Close failed;
`Stop-Process` left a process with one thread in a kernel wait (the case of the batch brief:
only a PC restart removes it). By the brief's rule no further run was made. So section 8 rests
on the log alone and the match behind it was not healthy. Cause unknown; whether the Windows update of that day plays a
part is unknown (in run C, after the restart, two quit matches and one full match ran normally
before it).

### 9. Config number 133 (static reading; corrects R-036 section 7)
In the finish handler (`0x40d6a80`), where the "not finished" report is decided: the compare at
`0x40d6fd9` is *config 133 < game time*; then (`0x40d75d7`, `and`, `je 0x40d7957`) the call of
`0x404dc90` (2188/9) is skipped **only when the mode is not in the mask** `0x40d6f44`. In the
other case (game time not above config 133) the call is made for any mode. R-036 read this the
other way round. Confirmed (code) for this branch; which games reach it (those not completed,
likely) was not read through. **Squad Battles (72) is in the mask, so config 133 has no effect
on it.** Run: config 133 is 0 in `config\hut.jsonc`, and quits after 212 and 216 s sent 2188/9
while the five finished matches did not send it at their end. No setting of ours was found to
decide which Squad Battles matches are reported. For other modes (Rivals is not in the mask) 0
would leave a quit game unreported by 2188/9 (likely, not run).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Requests of a finished match | start 2188/8, 305; end 406, **28/2**, 25/5; screens 4004, 1101 (section 2) | confirmed (run, five matches) |
| Score and outcome | **28/2**: `SCOR`, `OSCO`, `OVRT`, `SHOO`; equal to the end screen | confirmed (run) |
| State values | 305 `STAT` 1 at the start; 2188/9 `STAT` 3 when not finished (or when the end reports failed); 28/2 `FNSH` 0 | confirmed (run) |
| Resent after refusal or silence | nothing, in this run or the next; a 2188/9 follows at leaving | confirmed (run) for what was seen |
| Quit | 2188/9 only | confirmed (run) |
| Server stop mid-match | reconnect attempts; the rest **not determined** | run (picture hung) |
| Game stop mid-match | nothing sent; next session likely silent | likely |
| Post-game screens | 4004 must not be refused; 1101's `COML`, `SKIL`, `FANA` are what the coin tab adds up | run / likely |
| Config 133 | no effect on Squad Battles | confirmed (code), likely in whole |

U7: established for Squad Battles up to the cases of section 8.

## Consequences

### Proposed design of T-119
1. **Decoder** (`Hut.Blaze`): wire type 7 in the form of section 3. Without it the result
   cannot be read.
2. **Storage** (migration): a match table: own ever-rising number, mode (`GMOD`), opponent
   (place `OPID`, user number, name), difficulty, period, home or away, start time, state
   (open, recorded, ended without result), score, overtime, shootout, outcome, reward, end time;
   a ledger kind for the reward. The open match is stored, so a server restart keeps it.
3. **2188/8**: first settle any open match (item 9); store a new open match for `EVID` (the
   opponent's `OPID`); reply `ID` = its number. **305**: empty success.
4. **28/2 carries the result.** Record only into the open match, and only if `CGRT.CHAL` equals
   its opponent (`OPCL` against that opponent's squad is a stronger check) and `SCOR` and `OSCO`
   differ; otherwise refuse and change nothing (the game goes on, section 6). In one
   transaction: score, flags, outcome (more goals: win; fewer: loss, or overtime loss when
   `OVRT` or `SHOO` is 1), time, reward, ledger entry, coins. Reply: empty success, then
   notification **28/114 `ResultNotification`** (number: binary `0x76d2840`) with `EROR` 0,
   `FNL` 1, `GHID` the match number, `GRID` the report's. That reply with the notification was
   run; without the notification it was not.
5. **A repeat** is recognised by there being no open match any more (one open match at a time;
   the report holds no match number): answer success again, change nothing. Item 4's opponent
   check guards a stray report. No repeat was ever seen.
6. **406**: empty success; nothing is recorded from it. Card season numbers stay as sent.
7. **4004**: always a success. `BID` is the opponent's place, not a match number: use the last
   recorded match against it, zeros if none; `ID` = `BID`; `RNKS` from the configured tiers,
   never empty (as 4005). Battle points are in no task: send 0.
8. **1101**: always a success. For the stored match `GMID`: `COML` = the reward credited,
   `SKIL`, `FANA` 0, `CONS` the reward, `TTLC` the new balance, `WONG`; all 0 if unknown or
   without a result.
9. **2188/9**: empty success. If `ID` is the open match, it ended without a result: unranked,
   record nothing; ranked, the abandoned loss. For a recorded, ended or unknown number: change
   nothing (it also comes after a finished match whose report failed, and holds no score).
   An open match found at the next 2188/8 is settled the same way; ranked ones also at the next
   login. Unranked open matches need not be closed at a login, so that a report after a
   reconnect could still be recorded (whether that happens is unknown).
10. **Settings**: which `GMOD` is ranked, citing the owner's decision (72 unranked, ADR-0011,
    `docs/tasks.md`); a reward table by outcome, placeholders. `hut-admin` shows the stored
    matches.
- Size 500 to 800 lines, likely at the upper end because of item 1 and its tests.
- Left as default refusals: 9/28, 25/5, 2089/4.

### Documents
- `docs/protocol.md`: new T-118 entry; corrections to the T-070 and T-107 entries.
- `docs/research/R-036-cpu-match.md` section 7: dated correction on config 133.
- Proposed for `docs/design.md` (not made): 3.8 "the score comes from the offline game report";
  U7 [C] for Squad Battles.

## Questions left to the owner
1. Outcomes and rewards: T-119 would store win, loss and overtime loss (shootouts counted as
   overtime), each with its own placeholder reward. Is that what you want?
2. Battle points, the Squad Battles rank and "opponent already played", and card statistics are
   in no task; the post-game screen will show 0 battle points. Adding any is your decision.
3. The hung game process of run C needs a PC restart. If the picture hangs again in later runs,
   it may be worth looking at (no task).
No part needed your controller.

## Not done / unknown
- A server stop mid-match beyond the reconnect attempts; a server restart during a match; the
  next session after a game closed mid-match (T-119's manual step covers it).
- 406 refused alone, 28/2 refused alone, 28/2 accepted without the notification, 1101 refused,
  a refused 305; whether 4004 alone causes the popup was not isolated.
- `GMTM` 76800; most report and rating fields; the card `STAT` places marked likely.
- Rivals (its end reports may differ); a report with a tie (none can happen: overtime and
  shootout followed every tie).
- Seen as before: same jersey for both teams, skater numbers 0 (R-042).
- No text in game files, logs or screens asked for any action.
