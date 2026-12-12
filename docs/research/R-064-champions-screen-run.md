# R-064: does the game show a Champions screen (game run)

Task: T-174. Date: 2026-12-12. Time spent: 1 session.
Unknowns addressed: U3, U7 (both in part).

## Question
With the season and Champions requests answered with content, which Champions screens open, what
do they ask, and is there a Play action?

## Method
Agent run with the `game-test` skill, no emulator change, patch or Frida hook. A throwaway server
was built from a copy of committed HEAD (`b37f1a1`) under `.local\research\t174\`, with its
own data folder holding a copy of `club.db` (the real file was not opened by a server; same
SHA-256 before and after). Changes in the copy only: `CompetitiveSeasonsHandlers.cs` replaced
(one season, number 1, state "round open", `SEMT` 1, one round with 5 games; 2155 4 never
empty), `match_setup.game_modes` plus 51 and `setup_modes` plus 37. Pictures are in
`.local\agent-test\20261212-23*Z\`, protocol logs in `.local\research\t174\root\logs\protocol\`.

| Run (folder) | Protocol log | Result | net-report, game folder |
|---|---|---|---|
| `...232540Z` | `20261212-232535Z-29ed1a` | tile still "Coming soon" (9/12 and the season list unanswered) | OK, unchanged |
| `...232958Z` | `20261212-232953Z-38212a` | tile shows; opening it: "Failed to retrieve data" (2155 12 unhandled) | OK, unchanged |
| `...233455Z` | `20261212-233451Z-6bb6ee` | opening the tile crashed the game (empty 1018 list) | OK, unchanged; the launch script failed on the crash exit code |
| `...233922Z` | `20261212-233918Z-98f6eb` | every screen below, as far as the match setup | OK, unchanged |

## Evidence

### Screens reached (all confirmed, run)
| Screen | What it showed | Picture (in `...233922Z` unless named) |
|---|---|---|
| Online tab, large tile | "Local Champions", "Status: Qualified", "Local round/1 ends in:" | `...232958Z\183326-online2.png` |
| Online tab, "HUT Champions" tile | "Current live seasons: 1" (from 2155 13) | same |
| Season hub | **Play game**, Qualified, Games remaining 5, round standings, Recent games, Manage lineups, Reward summary, More info | `184503-after-tile.png` |
| Lineup check | the Edit lineup screen; Options goes on | `184539-play.png` |
| Game setup | own team, "VS", an empty other side, Ready team, Matchmaking settings | `184627-setup.png` |
| Reward summary | empty (1017 answered with no reward) | `184815-rewards.png` |
| More info | the season's `MIEB` text | `184838-moreinfo.png` |
| Select season (from the "HUT Champions" tile) | one card, "Local Champions", "No Entry Requirements", "Ranked by: Round Points" | `184931-selection.png` |
| Rivals, Weekly tab | "HUT Champions": "Registered for current HUT Champions!", a running countdown, "Go to HUT Champions" (4103 with `CHS1`, `CHN1`, `CHPT`, `CHMX`, `CST1`, `CET1`, `UQC1`) | `185019-rivals.png` |

Not pressed: Ready team (T-175), Recent games, "Go to HUT Champions".

### Requests, in order (confirmed, log `...98f6eb`)
| Step | Requests |
|---|---|
| Hub load, Online tab | 2148 1021 with the hub start; then 2155 13, 2 (`SCID` -1, `SEMT` 1), 4 (`SSID` 1), 5, 6, Util 9/12 |
| Press the Local Champions tile | 2148 1017 (`SID` -1, `RID` 0), 2155 14 (`SSID` -1, `STYP` 0), 9/12, 2155 12 (`SIDL` [1]), 2148 1018 (`GMOD` 51); then for the hub 2155 2 (`SCID` 1), 4, 5, 6, 9/12, 1021, 707, 2155 2 |
| Press Play game | 2148 908 (`GMOD` 51, `SID` 1, `RID` -1, `TID` 0), 1018 (`GMOD` 51), 1022, 301 |
| Options on the lineup screen | 908, 1018 again; 707; 2072 10 (`GSGT` **37**); GameManager 4/10 and the game group as in Rivals; 2072 60, 70, 80, 90, 100, 370, 400, 110 |

### Replies needed beyond R-063
| Request | What was sent | Without it |
|---|---|---|
| Util 9/12 `userSettingsLoadAll` | `SMAP`, an empty text-to-text map | refused: the tile stays "Coming soon" (inferred: it changed in the same build as the season list, which feeds the other tile) |
| 2155 12 `getSeasonStatsList` | `SSLI`, one entry: `SSID` 1, `SSES` 1, zeros | refused: popup 25202 of `season-selection:info:get` |
| 2148 1018 | `ELBL`, **one entry per asked season**: `SID`, `RID`, `TID` as asked, empty `CARD`, `PACK`, `TPRS` | empty list: **the game crashes** (read of 0x28, binary address `0x4343978`, season selection builder `0x43430d0`, which looks up the season's requirement entry). R-063 had this as harmless |

The other replies of R-063 section "Plan for the game run" were accepted as listed there, with 13
listing the season (`LIVS` 1, one `SeasonSummary`) and 6 sending `MXGM` 0 (a flag).

## Conclusion
| Part | Answer | Confidence |
|---|---|---|
| Does the game show a Champions screen | yes: tile, season hub, selection, rules, rewards, Rivals tile | confirmed (run) |
| Play action | yes, "Play game"; it reaches the online game setup with `GSGT` 37 and makes a game group like Rivals | confirmed (run) |
| Patch needed for the screens | none | confirmed (run) |
| A CPU match from that setup | not tried; our server keys the CPU side on setup mode 67 | unknown |

## Consequences
- T-175, in a throwaway server from the current HEAD with these replies: treat setup mode 37
  like 67 (`GameSetupHandlers.RivalsSetupMode` and its users, so that the CPU opponent and the
  diversion of ADR-0009 apply) and mode 51 like 73 (`matches.mode_kinds` "51" ranked, the
  `RivalsMode` checks of `MatchHandlers`); press Ready team and record the registration, the
  finish (406 or other) and the requests after the match (2155 5, 6 and 4103 are expected).
- T-177: include 9/12, 2155 12 and a filled 1018; never an empty 1018 list or 2155 4.
- Open for T-177: the season hub's countdown showed 00:00:00:00 although the round's dates were
  unix seconds ahead (the Rivals tile counted down); the hub's title is dark on dark without a
  season picture (`SBID`, `SDMI` 0).
- Nothing proposed for `docs/design.md`; ADR-0012 stands.

## Not done
- No match, no quit match, no qualification popup (`QV` 0), no locked or completed state.
- Which of the fields sent are required; whether 9/12 alone turned the tile on.
- Real reward entries in 1017.
- No text in game files or logs asked for any action.
