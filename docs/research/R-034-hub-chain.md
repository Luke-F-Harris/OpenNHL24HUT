# R-034: From the tutorial popup to the hub

Task: T-092. Date: 2026-12-01. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
After the tutorial popup the game asks 817 `getDailyRewardsInfo`; which requests and
replies lead from there to the objectives screen and the hub (R-027: 106, 918, 1021, 705,
702), and what must the entry login answer so that a saved club opens the hub instead of
team creation, without the crash of R-027?

## Method
1. Screen scripts unpacked in T-070 (`creationflow.nav`, `ultimateteam.nav`,
   `ultimateteamservices.lua`, `hubservices.lua`, `objectivesandmilestonesservices.lua`).
2. Static reading of the 1.60 binary with the tools of R-008, R-017 and R-027: from the
   reply callbacks (`OnGetDailyRewardsInfoCb`, `OnGetConfigCb`, `OnEnterCb`) into what
   they store and read; message fields with `t034\extract.py ... type
   Blaze::CardHouse::<name>` and `Blaze::Objectives::<name>`. New small tools in
   `.local\research\t092\` (`callers.py`; the rest reused from `t079` and `t081`).
3. Three agent runs with the `game-test` skill, each walking team creation as in R-028
   section 7 (name "ggggg", abbreviation "GGG"). The only setting changed was
   `blaze.component_reply_error_codes` of `config\hut.jsonc`, restored with
   `git checkout` after each run (git status clean):
   - run 1: `{ "2148": 0 }` (an empty success for every `CardHouse` request nothing
     handles); at the popup, "Skip tutorial". Prediction written before: 817 and the hub
     requests are answered, and the game crashes later in the hub (R-027).
   - run 2: `{ "2148": 0, "2168": 0 }` (also the `Objectives` component); "Start
     tutorial", then `circle` (back).
   - run 3: `{ "2148": 0 }`; "Start tutorial" (the `Objectives` component refused).
   After every run: `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0.
   Runs 1 and 2 ended in a crash (below), so their `run-game.ps1` check says FAILED for
   the emulator's exit code only; the two scripts above were clean.

No code was changed. Addresses are the binary's own (load base 0). Module base in the
runs: `0x5190000`, `0x5150000` (it moves from run to run; crash address minus base is the
binary address). Confidence: **confirmed** (seen in a run, or read in a script or program
code; each row says which), **likely** (follows from names or structure; a deciding step
was not read), **unknown**.

## Evidence

### 1. What happens after the tutorial popup
| Step | Seen | Confidence |
|---|---|---|
| "Skip tutorial" sends the tutorial-choice jobs (`nhl:ut:user-info:tutorial:choice:set`, a tooltip set) and waits for their end, then goes on to the hub. **No request of any component followed them**: the first request after the press was 817, 0.1 s after the popup closed. The choice is probably kept locally (the success callback saves the profile) | `creationflow.nav` (`evt_skip_tutorial`), `ultimateteamservices.lua`; run 1 | confirmed (scripts, run); where the choice is kept: likely |
| "Start tutorial" goes to the objectives screen (`SimpleObjectivesExternal`, with `StartInTutorialCategory`), not to the hub. Back from it goes on to the hub | `creationflow.nav` (`evt_goto_tutorial`); run 2 | confirmed |
| After the popup (skip) or after back from the objectives (start) the hub starts: first the hub's init request 817 `getDailyRewardsInfo`, then the others of section 2, then the hub's script files are loaded (the last one the emulator log shows is the competitive seasons helper) and the game **crashes** | runs 1 and 2 | confirmed |
| The objectives screen asks one request, `Objectives` 4 `GetObjectivesInfo` (`PAGE` 0, `USER` 0). Answered with an empty success it shows the tabs "OBJECTIVES" and "MILESTONES" with an empty list (R1 switches tabs, L1 back); no crash. Refused (error 1): "ERROR / Failed to retrieve data" (code `...9999...`), OK returns to the main menu, no crash | runs 2 and 3, pictures `.local\agent-test\20261201-194936Z\145351-tutorial-1.png`, `145404-milestones.png`, `20261201-195517Z\145922-objectives-error.png` | confirmed |
| What the objectives screen shows with real content (the lists `OBJ`, `MILE`, `MIL1`, `MIL2`, `TOBJ`, `PROG`, `ACHV`, `PGLV` of the reply) | | unknown |

### 2. The requests of the hub start, in order (runs 1 and 2)
Run 1 (protocol log session `20261201-193935Z-7d5400`, connection 6, messages 57 to 66);
run 2 (`20261201-194935Z-e11aa4`, messages 58 to 65). All answered with empty successes
within 1 ms. `CardHouse` (2148) throughout.

| Message (run 1) | Request | Body seen | Started by (script) | Confidence |
|---|---|---|---|---|
| 57 | 817 `getDailyRewardsInfo` | `UID` 0 | `hubservices.lua` init service `nhl:ut:daily-rewards:info:get` | confirmed (run); source: confirmed (script) |
| 58 | 1021 `getCompSeasonQualifierStatus` | `UID` ours | `nhl:competitive-seasons:qualifier-status:list:get` (`ChampionsQualifierViewed`) | confirmed (run); source: confirmed (script, job registration `0x4335d90`) |
| 59 to 61 | 819 `getStockInfo` | `INTY` 4, 5, 7 | job `nhl-job:ut:stockinfo:all:get`, started by `nhl:ut:hub:init-info:get` (`0x4ba36a0`). 0 and 3 are held | confirmed (run, code) |
| 62 | 106 `getConfig` | `CLNT` 0, `FAVT` 0, `RUSH` 0, `RVAL` 0, `SQBT` 0 | job `nhl-job:ut:user:config:get`, also started by init-info | confirmed (run); source: confirmed (code `0x4ba36a0`) |
| 63 | 918 `trnmntReqList` | `UID` ours | probably `nhl-job:ut:tournament:paf:requirements:get` | likely |
| 64 | 705 `isGetOffers` | `NOAC` 0, `NUMR` 12, `OTRD` 0, `OWIT` 0, `STRT` 0 | probably the auction house services of the hub's header and highlights | likely |
| 65 | 702 `isSearch` | `ABTY` 255, `AHSD` 1, `CAT` -1, `CTYP` -1 ... | probably the same | likely |
| 66 | 817 again | `UID` 0 | probably the hub's `daily-reward` and header services | likely |

In run 2 705 and 702 had not arrived when the crash came: the order between the requests
is not fixed. No 707, 301 or 104 followed (the squad and team bar are held since T-091),
no 2006, no other component. With the entry login answered with success and no club held
(R-027), 301, 707 (three times) and 104 were asked as well.

### 3. The crash (confirmed, code and two dumps)
Runs 1 and 2, dumps `.local\emu\user\log\crash_1796154233.dmp` and
`crash_1796154851.dmp`: access violation, **read of address 7**, at binary address
`0x40807e5` (exception address minus the module base). Same place both times; register
`rax` was `-1`. It is **not** the `LogoTeamId` crash of R-027 (`0x4c35a1e`).

Reading `OnGetDailyRewardsInfoCb` (`0x4080590`), which builds the data the hub shows for
the daily reward:

| What | Where | Confidence |
|---|---|---|
| The game keeps a table of "config numbers": a hash table from a number to a 32-bit value. It is filled only by the reply to 106: **one entry per element of the reply's `CFGL` list, the key being the element's position (0, 1, 2 ...), the value the number**. Entries already present are not replaced. After the fill a flag (store `+0x20a`) says the config is loaded, with the time; the flag is cleared after one hour (3600 s) and 106 is then asked again | `0x4112fd0` (reply handler), `0x411b2e0` (the job, TTL at `0x411b3e9`) | confirmed (code) |
| Reading a number does **not** check that the key exists: when the flag is set and the key is missing, the lookup ends on the table's end marker (-1) and reads from address 7. That is the crash | `0x40807b5` to `0x40807e5`; dump registers | confirmed (code, dumps) |
| `OnGetDailyRewardsInfoCb` reads number **144** (seconds between daily rewards: it shows hours and minutes of it as `DailyRewardsTimeInterval` and `...Minutes`). So a reply to 106 needs a `CFGL` of **at least 145 entries**. The first 817 is answered before 106's reply, flag unset: no read, no crash. The second 817 (after 106) crashes | `0x4080590`; runs 1 and 2 (106 answered before the second 817) | confirmed (code); the repair is not run |
| Other numbers the game reads the same way (same unchecked lookup, flag `+0x20a`): 52 to 59, 63, 67, 70 (price, step, tax and similar settings of the auction house: strings `BuyNowPrice`, `StartingPrice`, `AHBidPrice`, `AHTax`, `Step`, `Default`, `Minimum`, `Maximum`), 133, 134, 136, 143 (card search lists, squad requests) | `0x4030120`, `0x40303d0`, `0x40bcce0`, `0x40c8390`, `0x40d6a80`, `0x40ef2f0`, `0x40f23b0`, `0x40f87f0` | numbers: confirmed (code); meanings: likely |
| What the values mean and their sensible ranges | | unknown |

### 4. What each hub request reads from its reply
| Request / reply | Fields (`extract.py`) | What the game does with it | Confidence |
|---|---|---|---|
| 817 `GetDailyRewardsInfoResponse` | `DRAN` pack name, `DRAS` asset, `DREI` entitlement id, `DRPI` pack id, `DRTR` time remaining, `HADR` has reward, `PCHC` choice pack, `RWDS` list of 16-bit numbers (the reward of each day) | The whole reply is kept in the store (`+0xd0`) and, only when `HADR` is true, marked cached; not asked again until then. The callback hands the screen: `HasDailyRewards`, `DailyRewardsTimeRemaining`, `RewardPackId`, `RewardPackName`, `RewardPackAssetId`, `IsChoicePack`, `RewardPackEntitlementId`, `TotalNumberDays` (the list's length), `RewardList` (`Value`, `DayNumber`, `Check`: day number not above `CurrentDay`), `CurrentDay` (from the entry login's `COND`) and the interval of section 3. An empty reply is accepted | confirmed (code `0x4112c30`, `0x4080590`); screen use: likely |
| 106 `GetConfigResponse` | `CFGL` list of 64-bit numbers, `FAVT`, `RUSH`, `RVAL`, `SQBT` season ids and favourite team | `CFGL`: section 3. The rest of the reply is copied into the store at `+0x170`; its readers were not followed. The screen gets an empty object | confirmed (code); `FAVT` and the season ids: unknown |
| 1021 `CompSeasonQualifierStatusResponse` | `CSQS`: list of `SID` season number and `QV` has viewed | `ChampionsQualifierViewed` (`_DecodeQualifierViewed`) takes the list | fields confirmed (types); use: likely; an empty reply: unknown |
| 918 `TrnmntReqListResponse` | `TPRS` list of `TrnmtsParam` | not read | fields confirmed; use: unknown |
| 705 `ISGetOffersResponse` | `CRED`, `LIST` offers, `NOAC`, `OTRD`, `TOAC`, `TOTC` | not read | fields confirmed; use: unknown |
| 702 `ISSearchResponse` | `AHST`, `EDES`, `SDES`, `SRES` lists and the counts `TOAC`, `TOEC`, `TOSC`, `TOTC` | not read | fields confirmed; use: unknown |
| What the hub does with empty replies to 1021, 918, 705, 702 | | In run 1 all four were answered empty before the crash, and the crash came from 817 alone (section 3) | accepted until then: likely; beyond: unknown |
| `Objectives` 4 `GetObjectivesInfoResponse` | `ACHV`, `MIL1`, `MIL2`, `MILE`, `OBJ`, `PGLV`, `PROG`, `TOBJ` | an empty reply shows empty tabs | confirmed (run) |

The daily reward popup: the scripts treat "time until the next reward" `<= 0` as "a reward
is available" and open the daily reward view (`ultimateteamservices.lua`
`_GetTimeUntilNextReward`, `hubs.nav`). Our 301 reply has no `DRTR` (0), and the team bar's
own builder also puts `DailyRewardsTimeRemaining` in its output (`0x4c35d30`), so the hub
would probably offer a daily pack at once: likely; not run.

### 5. The entry login and a saved club
| Question | Answer | Confidence |
|---|---|---|
| What decides "hub" or "team creation" | only the `login` result (R-027): success with `ERMC` absent or 0 gives status 0 (hub); error 67684 gives team creation. The entry callback `OnEnterCb` (`0x407eb50`) builds `errorcode`, `userdata` (= the reply's `TNOW`, passed on) and `AttributeList` (the `WLST` numbers as `MsgType` messages), and nothing else | confirmed (code); success to the hub: confirmed by R-027's run |
| What the entry reply must hold | nothing: an empty success was accepted (R-027). For a saved club, send success with the fields the hub later reads: `UID` (our user number: with the empty creation reply the 817 request carried `UID` 0, the others our number, so 817 takes it from this reply: likely), `COND` (consecutive days: becomes `CurrentDay` of the daily rewards, `0x4080590` reads the stored reply at `+0x62`: confirmed code), `TNOW` (server time), `NAME` and `ABBR`; `WLST` empty, `ERMC` absent | `UID`, `COND`, `TNOW` use: confirmed (code) / likely; `NAME`, `ABBR`, `DLRW`, `DRR*`, `RWRD`, `TIER`, `GETR`, `TRBS`, `BNUS`, `CONS`, `WMSG`: not read for the hub, unknown |
| Success also sets the "logged in" mark (store `+0x208`) and keeps the reply; without it 817 is not sent, its callback is called with an error | `0x4120811` (the login command, `0x4120390`), `0x41196b0` | confirmed (code) |
| The success is not enough alone | the hub reads 106, 817 and the squad (below) | confirmed |
| Behavior on error | 67684 and the listed numbers: R-027. A different error: "Failed to retrieve data" | confirmed |

### 6. The `LogoTeamId` crash of R-027
| What | Where | Confidence |
|---|---|---|
| `UTUserTeam::BarInfoGetResponseReady` (`0x4c35730`) looks up a named field "LogoTeamId" in the output of the job `nhl-job:ut:user-team:info:get` with the same unchecked table lookup and reads garbage when it is missing (read at `0xf` in R-027's dump) | `0x4c359d0` to `0x4c35a1e` | confirmed (code) |
| The field is written by the job's builder `0x406b940` (`0x406bc57`) from the squad data held in memory. It is there when the squad was loaded with `ACTV` 1 and a `LOGO` (our 707 reply, T-091). R-027's empty 707 held no squad | `0x406b940`; R-029 section 5 | confirmed (code) |
| With the squad loaded the same service `nhl:ut:user-team:bar:info:get` ran without a crash: the starter pack preview's team bar (T-091, session `20261201-191640Z-dc47c9`); the hub asks the same service as "Footer" | `starterpackteampreviewservices.lua`, `hubservices.lua`; T-091 | confirmed (run) for the preview; the hub's use: likely |
| In runs 1 and 2 the hub died earlier (section 3), so the hub's own team bar was not seen | | not determined |
| A saved club must therefore give 707 `ACTV` 1, the cards, the lines and `LOGO` before or when the hub starts | | likely |

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What the game asks after the tutorial popup | skip: no request for the choice, then 817, 1021, 819 (4, 5, 7), 106, 918, 705, 702, 817; start: `Objectives` 4, then (back) the same hub chain | confirmed (runs) |
| Why settings alone cannot go further | an empty success to 106 leaves the config table empty and the second 817 crashes the game at `0x40807e5` (read of address 7); only a reply with content fixes it | confirmed (code, two dumps); fix not run |
| What 106 must hold | `CFGL` with at least 145 numbers (index 144 is the daily reward interval in seconds); more entries are safer (the game reads up to 144 in the CardHouse code and later screens may read others) | confirmed for 145; values unknown |
| Objectives screen | needs `Objectives` 4 answered; an empty success shows empty tabs, an error shows "Failed to retrieve data" and returns to the main menu | confirmed (runs) |
| Entry login for a saved club | success, `ERMC` absent, with `UID`, `COND`, `TNOW` (and name and abbreviation); the hub then needs the replies of section 4 and the squad | likely |
| `LogoTeamId` crash | caused by a missing squad data field (`LOGO`) when the squad is not loaded; a loaded squad (T-091) has it and the same service worked | confirmed (code), run for the preview |
| Does the hub open | not determined: the first screen of the hub was never shown | unknown |

## Consequences
Proposed build tasks, in order (none added; each needs owner approval). They need no
design or ADR change; the in-memory team of T-091 is enough for the first two.

1. **Hub replies, in memory.** 106 with a `CFGL` of 160 entries from `config\hut.jsonc`
   (a table with a comment; zeros, number 144 = 86400 as our choice), season ids and
   `FAVT` 0; 817 with `HADR` false, `DRTR` large (no popup), empty texts and a reward
   list; 301 with `DRTR` large; 1021, 918, 705, 702 with empty lists and zero counts;
   `Objectives` 4 with an empty success. Tests first. Run: creation, "Skip tutorial",
   record how far the hub gets and the next crash or screen; "Start tutorial" with the
   objectives screen. This is the quickest way to see the hub.
2. **Objectives content** (a spike after 1): which groups and progress the tutorial
   category needs; a small fixed set from `config\`.
3. **T-093 club storage** (already planned): the saved club answers 707, 301, 104.
4. **Entry login as success when a club exists** (the number 67684 stays for no club):
   fields of section 5, `UID` from the session, `COND` 1, `TNOW` the time of the PC.
   Run: close the game, enter HUT again, the hub opens without team creation.
5. Hub screens one by one (tabs, collection, lineups) as later M4 tasks; each one a
   spike of its requests first.

Proposed for `docs/protocol.md` (made): the entry of this task. Nothing for `docs/design.md`.

## Not done
- No reply with content was sent (the task forbids code changes), so the 106 repair, the
  hub's first screen, the team bar in the hub, the daily reward popup and the empty
  replies of 1021, 918, 705 and 702 are untested.
- The readers of the other config numbers, of the season ids and of `FAVT`, and the
  sources of 918, 705, 702 and the second 817 (job names are likely, not followed).
- Where the tutorial choice is kept and why no request is sent; the dynamic message
  ("Aruba") check of the hub entry sent no request either.
- The objectives content and what "Collect rewards" asks.
- No text in game files, logs or screens asked for any action.
