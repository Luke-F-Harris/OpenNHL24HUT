# R-063: how HUT Champions works in the game (static)

Task: T-172. Date: 2026-12-12. Time spent: 1 session.
Unknowns addressed: U3, U7 (both in part).

## Question
Which Champions screens NHL 24 has (Online tab tile, Rivals champions details, qualifier), which
requests each sends (CompetitiveSeasons 2, 4, 5, 6; CardHouse 1017, 1021, 4103 champion fields,
4104), what its Play action starts, and how a result would come back.

## Method
No game run, no code change, nothing installed. The game folder was only read.
1. Screen scripts unpacked in T-070 (`.local\research\t070\out\uicommon_nhluidata\`):
   `competitiveseasons.nav`, its `vvms\` and `services\vvms\` scripts, `hutcompetitive.nav`,
   `hubs.nav`, `hubs.lua`, `hubservices.lua`, `playgameonline.lua`, `qualifierpopup.lua`,
   `rivalsweeklystab.lua`, `rivalsservices.lua`, `gamesetupenums.lua`,
   `hutgamesetupcontainer.nav`, `validateactivelineups*`, `hutendofgamehub.lua`,
   `hutpostgameservice.lua`.
2. 1.60 binary: message fields with `t034\extract.py ... type`, command names with its
   `commands` mode (R-034), strings and their users with `t083\sref.py`, job trees with
   `t103\walk.py`, disassembly with `t103\fn.sh` (copy in `.local\research\t172\`).

Addresses are the binary's own (load base 0). Confidence: **confirmed** (read in a screen script
or program code, or seen in an earlier run), **likely** (follows from names or structure; a
deciding step was not read), **unknown**. "Confirmed (code)" does not mean it was run.

## Evidence

### 1. The screens
| Screen | How it is reached | Confidence |
|---|---|---|
| "HUT Champions" tile, Online tab | the tile's action opens `hutcompetitive.nav` with the season number and mode type of the tile's data. The action is off while the tile shows its "coming soon" fallback or the season state is `SEASON_UPCOMING` | confirmed (`playgameonline.lua`) |
| Champions rules page ("more info") | second action of the same tile; `competitiveseasons\moreinfo.nav` | confirmed (script) |
| Season hub ("competitive seasons hub") | the main screen: Play tile with Play action, standings tiles, rewards ("season prizes"), rules, lineup, recent games | confirmed (`competitiveseasons.nav`, `competitiveseasonshub.lua`) |
| Season selection | only without a season number (the other "competitive seasons" tile). With one, its data is still loaded, then it is skipped to the hub | confirmed (`hutcompetitive.nav`, `selectseasonsservices.lua`) |
| Qualification popup on the hub | at hub start, for a season in the 1021 list that is not marked viewed | confirmed (`hubs.lua`) |
| Champions tile on Rivals, Weekly tab | state READY opens the same season hub; state REDEEMABLE opens a "redeem points" popup | confirmed (`rivalsweeklystab.lua`) |
| Season summary | opened by the season hub by itself when its data says `ShowSummary` | confirmed (script) |

### 2. Requests per screen
The screen scripts name data services; the service's code in the binary picks the server
command. Command names of component 2155 (binary table): 1 `getSeasonsConfig`, 2
`getSeasonConfig`, 3 `getSeasonsState`, 4 `getSeasonState`, 5 `getSeasonStats`, 6
`getRoundStats`, 12 `getSeasonStatsList`, 13 `getSeasonSummaryList`, 14 `getSeasonSelectInfo`.

| Screen or action | Data service | Server requests | Confidence |
|---|---|---|---|
| Online tab tile | `season-hub:season:info:get` with season -1, mode type CHAMPION (job `0x4336370`) | 2155 2 (`SCID` -1, `SEMT` 1, `SSET` 1, seen in runs), then 4, then 5, 6 and the user settings list | 2: confirmed (run). Order 4, 5, 6, settings: likely (job strings `0x4337580`, `0x4339470`, `0x4338140`) |
| Online tab tile, qualified mark | `qualifier-status:list:get` | CardHouse 1021 (seen at every hub start) | confirmed |
| Qualification popup | `eligibility:list:get` and `season-hub:config:info:get` | a tournament eligibility list (1018, likely) and 2155 2; "viewed" is saved with `user:settings:set` (command unknown) | as said |
| Season selection data | `season-selection:info:get`, `ut:seasons:cs:seasons-rewards:get` | 2155 14; CardHouse 1017 (likely) | 14: likely |
| Season hub | `season-hub:season:info:get` with the season number, `qualifier-status`, `ut:user-info:ticker:get` | 2, 4, 5, 6, settings; 1021 | likely |
| Rewards page | `ut:seasons:cs:rewards:get` (job `0x4bd4420`) | 4, 5 or 6, then CardHouse 1017 `getCompSeasonRewards` (`SID`, `RID`) | likely |
| Rivals Champions tile | `rivals:champions-details:get`, `champions-qualifier:details-get` | none of their own: built from the 4103 user state (the builder `0x4bb22d0` uses only that job) | likely |
| Rivals redeem popup | `champions-points:redeem` | CardHouse 4104 (`CHSI` season, `USER`); reply `CHQS` qualifier season | confirmed (names, fields); not run |

### 3. Reply fields that are read
Full field lists are in the binary's tables; only what the screens or their builders use is named.

| Reply | Fields that matter | Confidence |
|---|---|---|
| 2155 2 `SCSN` (season) | `SSID`, `SEMT`, `SFNA`, start and end info texts, `SSSD`, `SSED`, `SKSV` (-1 switches the leaderboard action off), `SBID`, `SLID`, `IIDM`, `SDMI` (picture and message numbers), `SIDL`, `SROL` rounds (`ROID`, `MXGM` games per round, `ROPD`, `RLOD`, `RPRD`, `RCOD`, `SNPG`, `RSPL`, `RDSP`, names), eligibility text `MIEH`/`MIEB` | fields confirmed; use: likely |
| 2155 4 `SSSS` (state) | `SSST` -1 to 5: 0 upcoming, 1 round upcoming, 2 round open, 3 locked, 4 processing, 5 complete. `SSID`, `SCRI` current round, `SPRI` previous, `SNRI` next, round dates, `NMGP` max games, `WRNK` | values confirmed |
| 2155 4, hazards | an empty success crashes the game (R-035). The current or previous round number must name a round of reply 2, else the job fails ("No valid Round found") | confirmed (run; code strings) |
| 2155 6 (round stats) | `SRID`, `SSWI`, `SSLO`, `SSOL`: games played, taken from the round's `MXGM` | confirmed (code `0x433a070`) |
| 1021 `CSQS` | list of `SID`, `QV`. The season hub and tile show "Qualified" only if the season's number is in the list; `QV` false opens the popup | confirmed (scripts) |
| 4103, champions fields | two season slots: `CHS1`/`CHS2` id, `CHN1`/`CHN2` name, `CHQ1`/`CHQ2` card, `UQC1`/`UQC2` qualified, `CST`/`CET` times; `CHPT` points, `CHMX` maximum, `CHRT` rollover | fields confirmed; which values give READY or REDEEMABLE: unknown |
| 908 (eligibility) | request `GMOD` 51, `SID`, `RID`, `TID`; reply `ELBL`, `MESG`, `TID`, `CAPT` | fields confirmed |
| 1018 (eligibility list) | request `GMOD`, `TPRS`, `UID`; reply `ELBL` list, read only when the lineup is not OK | likely |

### 4. What Play starts
The season hub's Play tile is enabled only when (a) the builder's `IsEnabled` is true and (b) on
a champions season, the season is in the 1021 list. `IsEnabled` is true when the state is
`SEASON_ROUND_OPEN`, a current round is named and games remain (`MXGM` minus wins, losses and
overtime losses is not 0) (confirmed, code `0x433a070`; upcoming, locked, processing and closed
states leave it off). `IsEligibleToPlay`, also needed, is set from a lookup in the same builder
(likely true for a single user; not traced).

Press Play (`_OnPlayGame`; the opt-in disclaimer is commented out):
1. play mode `HUT_COMPETITIVE_SEASONS` is initialised;
2. `season:validate-team:get` then `tournament:eligibility:list`: for this contest type the code
   goes to the tournament eligibility check, so 908 with `GMOD` 51 (likely), and 1018. `Status`
   must be `STATUS_OK`, else a "not eligible" popup;
3. the lineup validation screen (`validateactivelineups.nav`, same checks again), the crossplay
   privilege step, then `hutgamesetupcontainer.nav` entry `HutCompetitiveSeasons` with game
   context `ONLINE_HUT_COMPETITIVE_SEASONS_SETUP`: the shared HUT online setup screen, the one
   Rivals uses.

Steps 1 to 3: confirmed (scripts).

| Number | Value | Evidence |
|---|---|---|
| Setup mode (`GSGT` of 2072/10) | **37** | confirmed (code `0x3bf5b80`: a context to number table that gives 64 for Squad Battles and 67 for Rivals, both seen in runs; this context gives 0x25) |
| Game mode (`GMOD` of 908 and of the match registration) | **51** `GAME_MODE_HUT_COMPETITIVE_SEASONS` | confirmed (binary enum, `gamesetupenums.lua`) |
| Also set on entering the setup | `ChallengeId` and `InstanceId` = the season's mode type (1) | confirmed (`hutgamesetupservice.lua`) |

So a Play path exists. It is an online (human opponent) setup, like Rivals. Whether the server
can turn it into a CPU match the way of ADR-0009 is **likely** (same setup screen and the same
list of online modes) and **not proven**: our server now keys the diversion and the CPU side on
setup mode 67, and nothing was run. The resume patch (R-055) changes a general wait in the game,
so it probably applies.

### 5. How a result would come back
| Step | What | Confidence |
|---|---|---|
| Start | match registration with `GMOD` 51 and probably `SID` (`MatchRegisterStartRequest` has `GMOD`, `SID`, `TID`, `GMID`) | likely |
| Finish | the same finish request as other HUT modes, by game number; if the match ends as Rivals' does, from the cards (406), not from a game report | unknown until run |
| After the match | postgame reads `competitive-seasons:postgame:info:get` (2155 2 and 4, likely stats), season rewards, and for a champions season the Rivals user state (4103) | confirmed (`hutpostgameservice.lua`, job `0x432fb00`) |
| Record shown | wins and losses on the season hub come from 2155 5 and 6, which the server owns | confirmed (builder reads them); not run |

There is no separate "report result" request for Champions that was found: the server counts the
match it registered and answers the stats requests from its own store.

## Conclusion
| Part | Answer | Confidence |
|---|---|---|
| Screens | Online tab tile, season hub with Play, rules, rewards, season selection, qualification popup, Rivals Champions tile. All are shipped in 1.60 | confirmed (scripts); not one was seen |
| Requests | 2155 2, 4, 5, 6, 14; CardHouse 1017, 1018, 1021, 908; 4103 fields and 4104 for the Rivals tile | commands: see section 2 |
| Play | exists; leads to the shared online game setup with setup mode 37, game mode 51 | confirmed (scripts, code) |
| CPU match from it | not proven; the Rivals method is the likely way | likely |
| Result | from our own match registration; screens read it back as season and round stats | likely |

## Consequences
### Plan for the game run (T-174)
Throwaway server under `.local\research`, `club.db` copied aside, no emulator change or patch.
**Never answer 2155 4 with an empty success.** Answer with one season (number 1) and one round
(number 1); times are unix seconds (time base inferred).

| Request | Reply to try |
|---|---|
| 2155 2 | `SCSN`: `SSID` 1, `SEMT` 1, `SEET` 1, `SFNA` "Local Champions", `SSNA`, `SANA` short texts, `SSSD` now minus 1 day, `SSED` now plus 6 days, `SKSV` -1, `SISV` 1, one `SROL` entry: `ROID` 1, `MXGM` 5, `ROPD` now minus 1 day, `RLOD` now plus 5 days, `RPRD` and `RCOD` plus 6 days, names |
| 2155 4 | `SSSS`: `SSID` 1, `SSST` 2, `SEMT` 1, `SCRI` 1, `SPRI` -1, `SNRI` -1, `NMGP` 5, the same dates, `WRNK` -1 |
| 2155 5 | `SSRA` 0, `SSWI`, `SSLO`, `SSOL`, `SSPO` 0, `SSES` 1 |
| 2155 6 | `SRID` 1, `SSWI`, `SSLO`, `SSOL` 0, `SSES` 1, `MXGM` 0 |
| 2155 14 | `LVSL` one `SeasonInfo` (season 1), `TLSE` 1, `IPPG` 10, `PGNM` 0, other lists empty |
| 1021 | `CSQS` [`SID` 1, `QV` 1] (`QV` 1 avoids the popup on the first run) |
| 908 (`GMOD` 51), 1018 | `ELBL` eligible; 1018 an empty list |
| 2072/10 `GSGT` 37 | the setup configuration (add 37 to `setup_modes`) |
| 1017, user settings, others | watch `hut-admin unhandled`; add replies one at a time |

Order: (1) 2, 4, 1021: does the Online tab tile show "Local Champions", "Qualified" and open?
(2) add 5, 6, 14, 1017: does the season hub open with an enabled Play tile? Photograph it.
(3) Press Play only as far as the setup screen and record the requests (the match is T-175).
If the tile stays "coming soon", the emulator log and the popup code name the failing service
(R-035 section 1). Also worth one look: 4103 with `CHS1` 1 and `UQC1` 1, to see the Rivals
Champions tile.

### For other tasks
- ADR-0012 (proposed): Champions' mode number is 51, its setup mode 37. Build tasks need
  `match_setup` to list them, `matches.mode_kinds` "51", and the Rivals-only checks on mode 67 and
  73 to cover them.
- Nothing proposed for `docs/design.md`.

## Not done
- No run. The season builder's full failure conditions, the user settings command, how
  `IsEligibleToPlay` and the Rivals tile's states are computed, the 14 and 1017 reply fields'
  use, and the season summary's trigger were not traced.
- Which values of 4103 show the Champions tile.
- No text in game files asked for any action.
