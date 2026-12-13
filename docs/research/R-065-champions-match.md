# R-065: a Champions match against the CPU, start to end (game run, M8 gate)

Task: T-175. Date: 2026-12-12. Time spent: 1 session (2 game launches, 1 match).
Unknowns addressed: U3, U7 (both in part), U9.

## Question
Can Play in Champions start a CPU match the way Rivals does (ADR-0009, ADR-0012), can it be
played to the end, what is sent at start and end, and what tells it apart from a Rivals match?

## Method
Agent run with the `game-test` skill. No new patch, emulator change or hook (the approved resume
patch is part of the emulator). A throwaway server from committed HEAD (`9fd77d8`) under
`.local\research\t175\`, with its own data folder holding a copy of `club.db` (the real file was
not opened; same SHA-256 before and after). Changes in the copy only:

| Change | Where |
|---|---|
| The T-174 season and Champions replies | `CompetitiveSeasonsHandlers.cs`, one line in `Program.cs` |
| Setup mode 37 is a Rivals-like setup, as 67 | `GameSetupAttributes.IsRivals` |
| Game mode 51 is handled as 73 in the three match checks | `MatchHandlers.cs` |
| `setup_modes` + 37, `game_modes` + 51, `matches.mode_kinds` "51": "ranked" | `hut.jsonc` |
| `card_house.rivals.match.period_length` 2 (test setting, to shorten the run) | `hut.jsonc` |

Launch 1 (`...000319Z`) had the T-174 extra replies not registered (our mistake); the tile said
"Coming soon" and it was closed. Launch 2 is the evidence: pictures
`.local\agent-test\20261213-000626Z\`, protocol log `20261213-000622Z-c8eefa`.

## Evidence

### Start (confirmed, run)
| Time (UTC) | Request | Note |
|---|---|---|
| 00:09 | 908, 1018 (`GMOD` 51), 1022, 301 | Play game, then the lineup screen |
| 00:09:22 | 2072/10 (`GSGT` 37), 4/10 and the game group, 2072 60 to 110, 370, 400, 707 | the setup shows a CPU team, "CPU", with the player's side |
| 00:09:45, 00:10:16 | 2072/230 (Ready, each side), 40, 120, 350, 50, 100, 340 | 2072/50 answered "set up a game against the CPU" |
| 00:10:16 | 4/1, 2072/10, 4/3, 4/65, 4/15, 2072/490, 4/22, 2072/50, 240, 440 | the game's own game, one user, as R-051 |
| 00:10:17 | 707, 4114, 2072/150 | |
| 00:10:22 | 9/28, **2188/8** (`GMOD` **51**, `GMID` the created game, `DIFF` 2, `PDLN` 2, `SID` -1, `EVID` 0), 305 | match 7 stored, ranked |

### During
- The match ran: three periods, one overtime, a shootout. All pauses (3 intermissions and the
  shootout one) resumed. Penalties were called.
- The pause menu sent 2089/4 and **no 4101** (Rivals sends 4101 at every pause).
- A tie went to one overtime and then a shootout. The Rivals runs of R-055 had repeated
  overtimes; why they differ is unknown (settings changed since, T-154).

### End (confirmed, run)
| Time (UTC) | Request | Note |
|---|---|---|
| 00:38:36 | **2148/406** (20 cards, `UID`) | read as 0 to 1 after a shootout, overtime loss, 400 coins |
| 00:39:33 | 2089/4, then our 4/40 (player removed) | the end screens open, no popup |
| 00:39:33 | 4/177, 4/66, 25/5, 30722/20, 2168/4, 4103, **1101** (`GMID` 7), **2155 2, 4, 6** | |
| 00:40:33 to 00:40:35 | 9/28, then **2155 2, 4, 5, 6**, 9/12, 1021, 301, 707, 2155 2 | after "Finish game", "Yes" |

Not sent: 28/2, 4004, 2188/9.

End screens: tabs **Seasons progress** (empty), Coin summary (+400), Objectives, Game stats (1 to 0
in the shootout column, the same as read from the cards), End of game. "Finish game" went back to
the **Local Champions season hub** with Play game. The hub's top bar still showed 3,350 coins,
although 301 had answered 3,750.

### What tells Champions from Rivals
| Where | Champions | Rivals |
|---|---|---|
| Setup: `NGMT` of 2072 onJoinGameSetupGroup, `GSGT` of 2072/10 | 37 | 67 |
| `GMOD` of 908, 1018 and 2188/8 | 51 | 73 |
| 406 | no mode in it: it belongs to the match 2188/8 opened | same |

## Conclusion
| Part | Answer | Confidence |
|---|---|---|
| CPU match from the Champions screen | yes, by the Rivals method with 37 as 67 and 51 as 73 | confirmed (one match) |
| Played to the end and result arrives | yes, from 406; clean return to the Champions hub | confirmed (one match) |
| New patch or emulator change | none | confirmed |
| Shootout read from the cards | right for a shootout loss (the case R-055 had not seen) | confirmed once; a shootout win not seen |
| REQ-054 | one user, no other player, no match traffic; strict net-report OK | confirmed |

**M8 gate:** the criteria for "continue" (T-177 to T-179) are met. The owner decides.

## Consequences
### T-177 (screens)
- Serve the T-174 set from the stored run: 2155 2, 4, 5, 6, 12, 13, 14; 1017, 1018 (never empty),
  1021; 9/12.
- 2155 2, 4, 6 are asked when the end screens open and 2, 4, 5, 6 on return: the stored result
  must be counted by then (406 comes about a minute before).
- "Games remaining" should follow from 2155 6 (R-063, static); only zeros have been sent.
- Open: the "Seasons progress" tab is empty (what it reads is unknown), the hub's countdown shows
  zeros and its title is dark, the top bar's coins were old after the match.

### T-178 (match)
- `GameSetupAttributes.IsRivals` also for 37; 51 beside 73 in the three checks of `MatchHandlers`;
  config `setup_modes` 37, `game_modes` 51, `mode_kinds` "51": "ranked".
- `ChampionsRuns.Enter` at 2188/8, `Apply` at 406 and where an open match is abandoned.
- The Rivals ladder did not count the match (no row for match 7): keep that.
- The diverted setup still takes opponent strength and difficulty from the Rivals ladder and the
  period length from `card_house.rivals.match`: use `champions.*` for setup mode 37.
- 4101 does not come in Champions; nothing may depend on it.

## Not done
- A win, a shootout win, a quit or crashed match, a second match in one launch.
- Non-zero season stats in the replies; difficulty 3; the match settings of `champions.match`.
- No text in game files or logs asked for any action.
