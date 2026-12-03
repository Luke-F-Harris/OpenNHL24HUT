# R-035: The rest of the hub loading

Task: T-103. Date: 2026-12-02. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
Which requests from 777 (`ahGetUserStateInfo`) to the hub's first screen does the game
need (4000, 4001, 4103, `CompetitiveSeasons` 2, 4, 13 and what follows), which replies
does it accept, and how large is building them?

## Method
No game run and no code change in this session. Used:
1. The protocol logs of the two diagnostic runs of T-101 (`20261202-231925Z-a72d98`:
   empty success to every unhandled `CardHouse` request; `20261202-232514Z-0745e2`: also to
   every `CompetitiveSeasons` request) and the normal run `20261202-231001Z-37a8de`, with
   their pictures under `.local\agent-test\`.
2. Screen scripts unpacked in T-070: `ultimateteam\hubs.nav`, `hubservices.lua`,
   `hubs.lua`, the six tab scripts (`hubsmain`, `playgamesolo`, `playgameonline`,
   `hubsstore`, `hubsmarket`, `hubsteam`), `auctionhouserestrctionservices.lua`,
   `squadbattlesservices.lua`, `vmadapter.lua`, `errorhandler.lua`.
3. Static reading of the 1.60 binary with the tools of R-008 and R-034
   (`t034\extract.py ... type <name>` for message fields, `t083\sref.py` for strings,
   `t035\calls.py`). New small tools in `.local\research\t103\`: `walk.py` (function tree
   with its strings), `reach.py` (commands reachable from a job), `urnhash.py` (below).

Addresses are the binary's own (load base 0). Confidence: **confirmed** (seen in a run,
or read in a script or program code; each row says which), **likely** (follows from names
or structure, or a deciding step was not run or read), **unknown**.

## Evidence

### 1. The error code names the screen service that failed
The first group of an error popup's code is the FNV-1a 64-bit hash of the name of the
screen service (a "URN" such as `nhl:ut:...:get:01.00.00`) that failed; the middle group
is the error number. Checked against all 3114 such names in the binary (confirmed,
`urnhash.py`):

| Popup seen (T-101) | Failed service | Request behind it |
|---|---|---|
| `B4184AE1468418E4-...9999` | `nhl:ut:auction-house:user-state:info:get:01.00.00` | `CardHouse` 777 |
| `8EF1B63C256C554A-...25202` | `nhl:competitive-seasons:season-hub:mode:info:get:01.00.00` | `CompetitiveSeasons` 13 |

### 2. How the hub loads (screen scripts)
| Step | What | Confidence |
|---|---|---|
| Loading | The hub's service object asks, all required (a failure opens the error popup): daily rewards, qualifier status, header bar, hub daily reward, footer (team bar), hub init info. These are answered since T-101 | confirmed (script; run `37a8de`) |
| Auction house check | `hubs.nav` state `CheckAHMessagesSeen`: asks the auction house user state (777). Only tier 2 or 3 leads to a message and a tooltip list; anything else goes on to the hub view | confirmed (script) |
| Hub view | The tabs load one after another, in the order Central, Single player, My team, Online, Store, Exchange (`Hubs:_CreateTabLoadingOrderList`). The next tab starts only when the one before has all its data | confirmed (script); the first four in this order also in run `0745e2` |
| After the tabs | A daily reward popup only if one is due (no, `HADR` false), a qualification popup only for an unviewed season (none, our 1021 list is empty). A first-time tutorial slideshow may show; it asks the server nothing that was found | scripts: confirmed; whether the slideshow shows: unknown |

### 3. Required and optional services after 777
"Required" means a failure opens "Failed to retrieve data" and leads to the main menu.

| Tab | Screen service | Server requests | If it fails | Confidence |
|---|---|---|---|---|
| (before the view) | auction house user state | 777 | required | confirmed (run `37a8de`) |
| Central | Squad Battles user state | 4000, 4001 | no popup (its failure handler only prints), but the tab never gets ready, so the later tabs are not loaded | script: confirmed; effect: likely |
| Central | Rivals user state | 4103 | required | confirmed (script) |
| Central | hub objectives list | `Objectives` 4 (twice) | required; answered since T-101 | confirmed (script, run) |
| Central, My team | team info, lineups, footer | none seen (the held squad) | required | likely |
| Central, others | dynamic message lists | none seen | | confirmed (runs) |
| Single player | Squad Battles user state again | 4000, 4001 | as above | confirmed (run) |
| Online | competitive seasons mode info (`GetCompetitiveSeasonsData`) | `CompetitiveSeasons` 13 | **required** (no own failure handler) | confirmed (script, run `a72d98`, section 1) |
| Online | HUT Champions tile (`GetHutChampionsData`) | `CompetitiveSeasons` 2, then 4, probably 5 and 6 | **optional**: its own failure handler shows a "coming soon" tile and no popup | confirmed (script); not run with only this one failing |
| Online | Rivals user state again | 4103 | required | confirmed (run) |
| Store, Exchange | unopened packs and inbox counts | none: the jobs return held values (`0x40e33e0`, `0x40c5570`), and the hub init info and header already used them with success | required | likely |
| Store, Exchange | auction house highlights (`0x4ba1480`) | 702 (`0x40bbe10`, `0x40bb840`) and 705 (`0x40bc430`), both answered since T-101 | required | commands: confirmed (code); empty lists accepted here: likely (the header bar uses two of these three jobs with success) |
| Store | auction house user state again | 777, or a held copy (check at `0x40bfa6d`) | required for the auction house tile | confirmed (script); whether it asks again: unknown |

Not loaded at start (marked "deferred" or only on a button): the store's pack list, the
collection overview, the other Squad Battles and Rivals screens, the competitive seasons
screens (confirmed, scripts).

### 4. The requests, in the order of run `0745e2`
777, 4000, 4001, 4103, `Objectives` 4, 4, 4000, 4001, `CompetitiveSeasons` 13, 2, `CardHouse`
4103, `CompetitiveSeasons` 4, crash. In run `a72d98` (2155 refused) 13 and 2 were asked and
**4 was not**: the champions tile service stops at the first refused request (confirmed,
logs). The order inside one tab is not fixed.

| Request | Reply type and fields | What the game reads | Required fields | Without a good reply | Confidence |
|---|---|---|---|---|---|
| 777 `ahGetUserStateInfo` | `AhGetUserStateInfoResponse`: `TIER`, `GETR` (seconds), `BPOK`, `BTOK`, `DISA` (auction house disabled), `CTXT`, message numbers `BMSG`, `TMSG`, `XMSG`, `KMSG`, `DMSG` | sent by `0x4018fc0` (command object `0x40bff52`); builder `0x4036eb0`: with `DISA` true the screen gets tier 1 (blocked), time 0, no buying or trading, `killswitchOn` true, and reads only `CTXT` and `DMSG` besides; with `DISA` false it passes `TIER`, `GETR`x1000, `BPOK`, `BTOK`, `CTXT` and the four messages. A message number 0 adds nothing | none: an empty success went on (run) | refused: popup 9999, main menu | fields and builder: confirmed (code); empty success: confirmed (run); `DISA` true: likely, not run |
| 4000 `getSquadBattlesSeasonsState` | 14 fields (`SID`, `SNAM`, `SEND`, `NSST`, `SCRB`, `TERS`, `RWRD` ...) | sent by `0x421a3c0` (`0x40de1b5`); Squad Battles tile | none | refused: tab loading stalls (likely) | empty success accepted: confirmed (runs, both tabs got ready) |
| 4001 `getSquadBattlesUserState` | 21 fields (`MYBT` opponents, `FEAT`, `TOTW`, points, tier ...) | sent by `0x421abb0` (`0x40de800`); the same tile (screen data `0x405fdf0`, R-008) | none | as 4000 | the same |
| 4103 `getRivalsUserState` | 48 fields (`STAT`, `SCID`, `SEND`, `GMST`, `CUTR` ...) | sent by `0x4219050` (`0x40daae4`), reply read at `0x40576b0`; the tile builder (`0x4bb4430`) sets `State` "REWARDS_AVAILABLE", a playing or placement state, or "INACTIVE" (`0x4bb5c8e`); the script disables the tile for "INACTIVE" | none | refused: popup (script) | empty success accepted: confirmed (runs); that it gives the inactive tile: likely |
| `Objectives` 4 `GetObjectivesInfo` (answered since T-101) | `GetObjectivesInfoResponse` (R-034) | command object at `0x3bd452f`, callback name `GetObjectivesInfoCb` (`0x3bc6cb0`); screen services `nhl:objectives:info:get` and `...:postgame:get` (`0x4574cd0`) | none | refused: popup (script) | empty success accepted: confirmed (runs) |
| 702 `isSearch`, 705 `isGetOffers` (answered since T-101) | R-034 section 4 | Store and Exchange highlights (jobs `0x40bbe10`, `0x40bb840` send 702, `0x40bc430` sends 705) | none found | refused: popup (script) | commands: confirmed (code); these tabs: likely |
| `CompetitiveSeasons` 13 `getSeasonSummaryList` | `GetSeasonSummaryListResponse`: `LIVS`, `UPCS`, `RFIS` counts; `LVSL`, `UPSL`, `RFSL` lists of (`SSID`, `SFNA`, `SEMT`) | sender `0x33a64e0`, reply `0x33a8240` | none | refused: popup 25202, main menu (confirmed) | empty success accepted: likely (run `0745e2` went on and showed no popup before the crash) |
| `CompetitiveSeasons` 2 `getSeasonConfig` | `SCSN`, a season with 23 fields and a round list | sender `0x33a3d00`, reply `0x33ac730`; then the tile asks the season's state | | refused: the champions tile service fails, silently by the script; 4 is not asked. Empty success: goes on to 4 | refused without crash: confirmed (run `a72d98`); silent: likely |
| `CompetitiveSeasons` 4 `getSeasonState` | `SSSS`, a state of 19 fields; `SSST` -1 to 5 | sender `0x33a4840`, reply `0x33aaf10`, builder `0x33aabe0`: the value "State" is set only for `SSST` 0 to 5 (jump table `0x9098e54`) | not asked while 2 is refused | **empty success: crash** reading `0x20` at `0x4339710` (confirmed, T-101). Refused: an error (confirmed, code `0x33ab0aa`) | |

### 5. Why the champions tile should be refused, not filled
Answering 2 and 4 with content is much more work and risk. After the state, `0x4339470`
needs a current or previous round id (which of the two the builder writes depends on
`SSST`), looks that round up in the season of reply 2 ("No valid Round found" otherwise),
then asks the season's and the round's statistics (`CompetitiveSeasons` 5 and 6, inferred
from the data service names) and user settings, and builds the tile at `0x433a070`.
(Names and strings confirmed; the whole path not traced.) The script already has a safe
tile for a failure.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What is still unanswered between 777 and the hub with all tabs loaded | 777, 4000, 4001, 4103, `CompetitiveSeasons` 13 (a success) and 2 (an error, which the default already gives). Nothing else was found: the Store and Exchange tabs use requests already answered or held values | up to the Online tab: confirmed (runs and scripts); Store and Exchange: likely, never run |
| Which replies must carry content | none was found to need a field. 777, 4000, 4001, 4103 and 13 as empty successes; 2 must be an error | confirmed for 777, 4000, 4001, 4103 (runs); 13 likely |
| What crashes | an empty success to `CompetitiveSeasons` 4 (reached only after a success to 2) | confirmed |
| Why settings alone cannot show the hub | `blaze.component_reply_error_codes` works per component: it cannot succeed 13 and refuse 2 (both 2155) | confirmed (code `Dispatcher.cs`, runs) |
| Does the hub's first screen appear with these replies | not determined: never run. The hub view is entered right after 777 (script), but a later refused required service replaces it with the error popup | unknown |

## Consequences
### Proposed content of T-104
It fits the one planned build task. No new task, design or ADR change is needed. Tests
first; every chosen value goes in `config\hut.jsonc` (`blaze.card_house.hub`) with a comment.

| Request | Reply | Placeholder |
|---|---|---|
| 2148 777 | success; `DISA` from config, nothing else | auction house disabled: true (REQ-025, the auction house is left out). If the Store tab or the hub then misbehaves, fall back to the empty success that was run |
| 2148 4000 | empty success | none |
| 2148 4001 | empty success | none |
| 2148 4103 | empty success | none |
| 2155 13 | success: `LIVS`, `UPCS`, `RFIS` 0 and `LVSL`, `UPSL`, `RFSL` empty lists | none |
| 2155 2 | an error reply from a handler, so that it is a decision and logged as handled | error number from config: 1, the number run |

2155 4 stays unhandled (the default refusal). Neither the default error code nor a
per-component setting may turn 2155 into empty successes: that crashes.

Size: 6 replies (5 successes, 4 of them empty or one field, and 1 deliberate error).
Estimate: about 100 lines of server code, 20 to 30 of settings, 120 to 180 of tests and
about 60 of documents: 300 to 400 lines, clearly less than T-101 (about 640 lines
changed). One build task.

Risk: the Store and Exchange tabs, the drawn hub itself and the two minutes of T-104's
manual step have never been seen. A further fault there would be new work; the error
code of section 1 and the log should then name it quickly. Season timers that read 0 may
make the game ask 4000, 4001 or 4103 again and again; record it, and only then give
`SEND` or `NSST` a future time (their time base is inferred from a script comment).

### Other
- `docs/protocol.md` has the entry of this task. Nothing proposed for `docs/design.md`.
- T-102 stays after T-104.

## Not done
- No reply was sent and no run made: existing settings could not go further than T-101's
  runs, and code changes were not part of this task.
- Meaning of the fields of 4000, 4001, 4103 and of the season messages; real content for
  the Squad Battles, Rivals, champions and auction house tiles.
- The Squad Battles view's own reading of an empty reply (accepted in runs, not read), and
  the requests behind buttons and other hub screens.
- No text in game files or logs asked for any action.
