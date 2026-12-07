# R-044: A match with an incomplete or empty lineup

Task: T-135. Date: 2026-12-07. Time spent: 1 of 1 session (two game runs).
Unknowns addressed: U7 (in part), U2 (in part).

## Question
What does the game do on a Squad Battles match when the active lineup has some positions
empty, and when it has none filled (a new lineup made active): blocked, played or crashed?
What is recorded, and what should the server do about it?

## Answer in short
- **The game blocks it itself.** If any even-strength position is empty (the 12 forwards, the
  6 defensemen, the starting and the backup goalie), "advance" on the match's lineup screen
  shows "Your lineup requires attention", names every empty one of those positions and offers
  "Edit lines" or "Go back". No match starts and nothing is sent to the server.
- An empty lineup gives the same message with all 20 positions. No crash.
- **Empty special-team positions do not block it** (power play, penalty kill, shootout, extra
  attackers, 3 on 3 overtime). One match with all of them empty was played to the end,
  through overtime and a shootout, and was recorded as usual.
- **The server needs no change.**

## Method
1. The real server and the tracked settings (commit e25c32d). No code, no throwaway server.
2. The first case was made in the game (Edit lineup, "Remove from lineup", save). The others
   were made by writing the lineup's positions into `.local\data\club.db`
   (`.local\research\t135\setl.py`) and then opening Edit lineup once, because the game keeps
   the squad it holds until it asks for it again. The empty lineup was a second, active lineup
   with 75 empty positions and no kept values, which is what the server stores for "Create new
   lineup" without a copy (T-123).
3. Each case: Squad Battles, first opponent, difficulty Pro, 2-minute periods, then "advance"
   (options) on the lineup screen. Nobody played.
4. Club backed up first (`.local\data\backups\club-20261207-173530Z.db`), put back afterwards
   from `.local\batch-m5\club-before-batch.db` (sha256 32409f03..., equal before and after).

| Run | Protocol log session | Pictures (`.local\agent-test\`) | Emulator log | Content, end |
|---|---|---|---|---|
| 1 | `20261207-173538Z-dce6f8` | `20261207-173539Z` | `20261207-173541-367Z` | all partial cases, the played match; the emulator's video output then failed (below) |
| 2 | `20261207-181219Z-e1cd95` | `20261207-181219Z` | `20261207-181222-246Z` | the empty lineup; closed normally |

`net-report.ps1` (strict) exits 0 for both emulator logs and `snapshot-game.ps1 -Compare`
exits 0. The game's "Color blindness" option was not touched.

**Emulator faults, not the game's.** Run 1 ended when the emulator failed an assertion in its
picture thread ("Failed allocating buffer", `buffer.cpp`), at the moment a picture with
overlays was asked for on the "Create new lineup" keyboard; the process exited by itself. In
run 2, after the last result below, the emulator stopped writing pictures while its process
kept running; the run was closed there (it ended with exit code 0). The cause of both is
unknown.

## Evidence

**Confirmed (run)**: seen with the game running.

### 1. Cases (all confirmed, run)
Positions are counted from 0 in the 75 of R-037 section 3.

| Case | Emptied | "Advance" on the match's lineup screen | Pictures |
|---|---|---|---|
| one forward removed in the game | 0, 18, 37, 58, 67 (every place of that player) | blocked: "LW1" | `124114-a-advance` |
| starting goalie | 64 | blocked: "Starter" | `124502-b2-advance` |
| backup goalie | 65 | blocked: "Backup" | `130748-b4-advance` |
| four places | 9, 13, 64, 65 | blocked: "LW4, RD1, Starter, Backup" | `131017-b5-advance` |
| all special teams | 18 to 63 and 66 to 74 (55 places) | **not blocked**: setup screen, match played | `124730-b3-advance`, `124902-b3-play1` |
| empty lineup | all 75 | blocked: all of "LW1 ... RW4, LD1 ... RD3, Starter, Backup" | run 2, `131628-c-advance` |

- The message reads: "The following lines are invalid. You must complete the lines before
  advancing". It sent no request. "Go back" returns to the difficulty choice.
- The empty lineup could be opened up to that screen: the server answered 707 with an empty
  `PLRS`, and the game sent 1022 with 75 zeros.
- The one-forward case shows that only LW1 is named although the same player's power play,
  penalty kill, shootout and overtime places were empty too.

### 2. The played match (all special-team positions empty)
- Gameplay ran. In overtime our side had three skaters and the goalie on the ice although all
  its overtime places were empty (`125850-p4`); in the shootout our skaters took their turns
  (`130118-p5`). So the game takes players from elsewhere; by which rule is unknown.
- **No penalty was called against either side** (report: `PIMS` 0, `PPO` 0, `PPG` 0, `PPGA` 0),
  so what the game does on a power play or penalty kill with empty units was not seen.
- End: the usual requests (406, 28/2 with 20 player numbers in `PCL`, 4004, 1101), the usual
  screens, "Finish game", back to the hub with 10,400 coins. No popup, no crash.
- `hut-admin club`: match 1, unranked, overtime loss 0-1 after a shootout, 400 coins,
  coins equal to the ledger sum.
- Quitting from the pause menu was not tried with this lineup; the match was finished instead.

### 3. Hub and team bar (confirmed, run)
| Lineup | "OVR" in the team bar |
|---|---|
| full | 77 |
| one forward removed (saved in the game) | 76 |
| empty | 0 |

The number is ours (T-106): the weighted mean over the filled even-strength places, so a gap
is left out and not counted as 0. The hub and the Single Player tab open as usual with the
empty lineup.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Some even-strength positions empty | blocked by the game, with the positions named | confirmed (run) for forwards, one defenseman and both goalie places; likely for every even-strength place |
| Empty lineup | blocked the same way, no crash | confirmed (run) |
| Only special-team positions empty | played | confirmed (run) for the all-empty case, even strength, overtime and shootout |
| Power play or penalty kill with empty units | **not determined** | unknown |
| Recorded | blocked: nothing (nothing is sent). Played: result and reward as for a full lineup | confirmed (run) |
| What the server should do | nothing: REQ-013's rule (accept empty places, reject unowned cards) stands | likely |

The server sees no lineup when a match is registered, and the game's own check already covers
the places a match cannot do without.

## Consequences
- `docs/protocol.md` updated (T-135 entry).
- No design or ADR change. No build task is needed for this question.
- For M6 (strength-matched opponents): a match can only start with all 20 even-strength places
  filled, so the strength at a match start is never lowered or raised by gaps.
- Optional, only if wanted: the lineup screen offers "Auto fill" (L3), the quick way out of
  the message. The server does not answer its request (`HutGameModes` 112 `SquadAutofill`,
  R-037, from the binary), so it likely ends in an error popup. Not run. A build task would be
  about 150 to 300 lines with a manual run, and needs a rule for which cards to pick.

## Questions left to the owner
1. Is "Auto fill" wanted? (Recommendation: not now; filling by hand with "Substitute" works.)
No part needed your controller.

## Not done / unknown
- A penalty with empty power play or penalty kill units.
- What "Edit lines" opens and whether adding a player to an empty place fills only that place
  (the picture after it could not be taken).
- Auto fill; quitting a match with empty special teams; other modes (Rivals).
- A match with a lineup made empty through the game's own keyboard in the same run (the
  content is the same; T-123 showed that such a lineup is created and opens).
- A gap in the extra attackers or overtime alone (covered only by the all-empty case).
- No text in game files, logs or screens asked for any action.
