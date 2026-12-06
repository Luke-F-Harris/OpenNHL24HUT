# R-041: Strategies and the My Team tile

Task: T-124. Date: 2026-12-05. Time spent: 1 of 2 sessions.
Unknowns addressed: U2 (also U4).

## Question
Why do the Strategies tile and the My Team tile crash the game (R-037 sections 1 and 7), which
data and replies do they need, what do the strategy values (`STGY`) hold, and what do
`ContentReporter` 2089/2 and what follows it need?

## Method
As T-108.
1. Static reading of the 1.60 binary (read only) with the tools of R-007, R-008 and R-034 to R-037,
   and of the strategies screen scripts unpacked in T-070. New small tools in
   `.local\research\t124\`: `s.py` and `xs.py` (functions referring to a string), `tbl.py` and
   `init.py` (the attribute order, read from the code that fills two tables at start).
2. One game run (agent run) with a **throwaway server**: a copy of `src\` and `scripts\` under
   `.local\research\t124\repo\`, never committed. One added file reads `spike.jsonc` and (a) adds
   `ATRT` and `STYL` to every player card of a squad or search reply, `ATRT` from the attributes
   in `catalog.db`, and (b) answers 2089/2 with a list of one made-up entry. Everything else,
   including the save of a lineup and its storage, was the real server's code.
3. The club was backed up before the run and put back after it from
   `.local\batch-m5\club-before-batch.db` (sha256 `32409f03...`, the same as before the run).

Run: protocol log session `20261206-002309Z-b47f53`, emulator log `20261206-002315-572Z`,
pictures `.local\agent-test\20261206-002313Z\`. The run ended by the test's Close with no crash and
no emulator failure. `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0. No tracked
setting was changed.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game running.
**Confirmed (code)**: read in program code, a message description or a screen script. **Likely**:
follows from these; a deciding step was not run or read. **Unknown**. What EA sent is unknown;
every reply with content is our own, built from the binary's field lists.

## Evidence

### 1. Why the two screens crashed
| Screen | Cause | Binary | Confidence |
|---|---|---|---|
| Strategies, cards without `STYL` | the screen's roster builder looks up the name of the card's player type and finds none | `0x45151fc` in `0x4514180` | crash: confirmed (R-037 run A); cause likely (code); gone with `STYL` (R-037 run D) |
| Strategies, cards without `ATRT` | the same builder copies the rating `OffensiveAwareness` (and `Defense`) of every skater without checking that it exists. The data comes from the card's **detailed ratings**, `CardData` field `ATRT` (`attributeRatings`, a list of bytes), which we never sent | read at `0x4516b2a`; made at `0x3b9d0e2` to `0x3b9d23d` in `0x3b86eb0` from the card's rating list; that list made at `0x401e5b0` (called at `0x4020a69`) from `CardData` `ATRT` | confirmed (code, run) |
| My Team tile, a success to 2089/2 | the builder reads the **first entry** of the restriction list without checking the list. Absent or empty, it reads through a null pointer | `0x4687bdd` in `0x4687670`; the check for the mode string `WOC` at `0x4687b81`: only that mode loops over the list, every other (HUT) takes entry 0 | confirmed (code; R-037 runs B, C; run here) |

### 2. The detailed ratings (`ATRT`)
`0x401e5b0` names the entries of `ATRT` by their place, from two tables that `0x401c1a0` fills at
start (skaters at `0xba61570`, 27 places; goalies, card type 5, at `0xba61720`, 23 places).

| Place | Skater | Goalie |
|---|---|---|
| 0-4 | Acceleration, Aggression, Agility, Balance, bodychecking | 5hole, Aggression, Agility, Breakaway, Consistency* |
| 5-9 | DefensiveAwareness, Deking, Discipline, Durability, Endurance | Durability, Endurance, Fighting*, GloveHigh, GloveLow |
| 10-14 | Faceoffs, Fighting*, fightingskill, HandEye, OffensiveAwareness | PaddleDown*, Passing, Poise, PokeCheck, Positioning |
| 15-19 | Passing, Poise, Potential*, PuckControl, ShotBlocking | Potential*, PuckPlayFrequency*, ReboundControl, ShotRecovery, Speed |
| 20-26 | SlapShotAccuracy, SlapShotPower, Speed, stickchecking, Strength, WristShotAccuracy, WristShotPower | (20-22) StickHigh, StickLow, Vision |

\* the table marks the place as not shown; it must still be sent so that later places keep theirs.

- Order: confirmed (code). The catalog holds an attribute for every place (`c_acceleration` ...
  `c_wristshotpower`; for goalies `c_5hole`, `c_gsh` GloveHigh, `c_gsl` GloveLow, `c_ssh`
  StickHigh, `c_ssl` StickLow, `c_shotrecover` ShotRecovery and so on).
- Confirmed (run): with `ATRT` built from the catalog in this order, the game's player info page
  showed all 24 skater values of one card and all 17 goalie values of another equal to the
  catalog's (pictures `193531-r3.png`, `193607-goalieinfo.png`). Several of the goalie's values
  are equal to each other, so for those places the code is the stronger evidence.
- The five numbers on a card face stay those of `ATTR` and `TRNG` (R-029).
- Unknown: whether a match uses `ATRT`. No match was played. This is a possible lead for the
  skaters that mostly stood still (R-042), nothing more; our cards in every match so far had no
  `ATRT`.

### 3. The Strategies screen with these fields
Opening it asked **707 only**; strategies and lines are built inside the game (confirmed, run:
`192634-strat.png`). It lists the 20 dressed players, and per tab: starting line, offensive
strategy, four sliders 0 to 10, power play roles, formations. L2 (even strength, power play,
penalty kill) and R2 (the line) are drop-down lists open **only while the trigger is held**; the
d-pad chooses (confirmed, run).

Names in this screen's list and in Player Stats read the wrong way round (initial of the last
name, then the first name), while card faces, player info and the hub tiles are right.
Cause unknown (confirmed, run, that it happens).

### 4. The strategy values (`STGY`)
| What | Where | Confidence |
|---|---|---|
| `STGY` is a list of 182 integers, and **the place is the strategy's number** (`StrategyId` 0 to 181): the screen's read returns for each number `StrategyValue` = entry of that number, from the held squad | `OnGetStrategiesCb` `0x40749c0` (job `nhl-job:ut:team:my-team:strategies:info:get`, `0x40f4410`), held array at user data + `0x7b8` | confirmed (code) |
| A change writes the value at that number and sends the full lineup save (708) | job `...strategies:info:set` `0x40f4680` to `0x410e6f0`; screen service `nhl:ut:team:strategies:values:set` | confirmed (code, run) |
| Values seen: 75 = starting line (0 = line 1; 1 and 2 saved for lines 2 and 3) | saves of messages 214 and 274 | confirmed (run) |
| Offense line 1: 12 = Carry/Dump (slider value as shown, 3); 8 and 14 are Offensive Strategy (0 "Overload", 1 "Crash the Net") and Cycle/Shoot (value 1) | message 214 | 12: confirmed (run); which of 8 and 14 is which: unknown |
| 127, 141, 156, 171: the Finisher role of power play line 1, line 2, 4-man line 1, 4-man line 2. The value is a place within the line (1, 1, 2, 2 after one press each) | message 214, the order the four were changed in | likely |
| Everything else in `STGY` | not changed in the run, all 0 | unknown. The meaning and ranges come from the game's own strategy tables (`nhl-data:strategy:general:structure:get`, `0x38d9e80`), not read |

**All zeros is not a valid set.** Distributor and Finisher are then the same player on all four
power play lines. The screen marks it, and leaving it answers "You cannot continue without fixing
these errors. Duplicated roles on: ..." with only "Back to edit lines" (confirmed, run,
`192751-back2.png`). The player can fix the four lines, after which the screen can be left. The
server sends no `STGY` for a lineup that never saved one, so today every lineup starts like this.
Whether the game has default values of its own for HUT: unknown (none appeared).

### 5. The My Team tile and 2089/2
| What | Detail | Confidence |
|---|---|---|
| Opening asks | 707, then `ContentReporter` 2089/2 `getUGCRestrictions` (`MODE` 1) | confirmed (run) |
| Reply that opens the screen | `RSTR`: a list of one `UGCRestriction` with `LOCK` 0, `RCNT` 0, `REST` 0, `TYPE` 0 | confirmed (run) |
| What HUT reads of it | entry 0's `LOCK` as "team name locked" and `REST` as "team name reset" (`0x4687c71` to `0x4687cb6`) | confirmed (code). `LOCK` or `REST` 1 not sent; their effect unknown |
| The screen | team name, rating, record 0-0-0, top player, logo, home jersey (an Anaheim jersey), an empty away jersey; Player Stats, Audio Settings, "Delete team" (triangle) | confirmed (run, `193304-myteam-tile.png`) |
| 2089/2 again | asked each time the screen is shown again after one of its pages | confirmed (run) |
| Player Stats | no new request; a list from the squad (`STAT`), R3 opens player info (physical data and nationality come from the game; synergies and abilities "none"). A box there reads `SDB_HUT_PLAYERTYPE0` (a text name the game did not find) | confirmed (run); which field the box reads: unknown |
| Audio Settings | "Commentary team name" and "Arena goal horn"; changing the horn and leaving sent 708 with the full lineup, `AUCT` -1, `AUGH` 22, `AUTM` 0 | confirmed (run) |
| Logo and jerseys | the cursor did not move to them (one press tried) | not determined |
| Delete team | **not pressed**. Job `nhl-job:ut:user-team:team:delete` (`0x41182c0`); command `UT::DeleteTeamCommand`, CardHouse 108 `resetUser` (`0x411b0d9`). Today the server would refuse it | command: confirmed (code); fields and effect: unknown |

### 6. Saves and requests that follow
| Action | Requests | What today's server did | Confidence |
|---|---|---|---|
| Leave Strategies after changes, no errors | 708 save of the active lineup: `LNS`, `STGY` (182), `AUCT`, `AUGH`, `AUTM`, `MNGR`, `NAME` empty, `NEWS`, `COPY`, `MACT` 0; then the hub's usual requests | stored it and answered the squad; no popup | confirmed (run) |
| Open Strategies again | 707; the reply's `STGY` is shown (starting line 2, "Crash the Net", sliders as left, no errors) | sent the stored values | confirmed (run) |
| Change the horn | 708 as above | stored (`hut-admin club` listed `STGY`, `AUCT`, `AUGH`, `AUTM` as kept) | confirmed (run) |
| Leave with errors | nothing sent | | confirmed (run) |
| Leave with no change | | | not determined |

A restart of server and game between a strategy save and the next load was not run; the storage
is the one T-121 tested across restarts (likely).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Why did Strategies crash | the cards lacked a player type (`STYL`) and the detailed ratings (`ATRT`) | confirmed (code, run) for `ATRT`; likely for `STYL` |
| Why did My Team crash | 2089/2 succeeded without a first restriction entry | confirmed (code, run) |
| Was Strategies opened | **yes**, edited, saved and reloaded | confirmed (run) |
| Was the My Team tile opened | **yes**, with Player Stats, player info and Audio Settings | confirmed (run) |
| What does `STGY` hold | one value per strategy number 0 to 181; a few numbers identified | layout confirmed (code); meanings mostly unknown |
| What is understood of 2089/2 | request `MODE`; reply `RSTR` entries of `LOCK`, `RCNT`, `REST`, `TYPE`; HUT needs entry 0 | confirmed (code, run) |
| Anything but server replies needed | no. The catalog already holds every detailed rating; a player type per player is not in it | confirmed |

## Consequences
- `docs/protocol.md` updated (T-124 entry).
- Proposed for `docs/design.md` (not made): U2: strategies and the My Team tile known; cards carry
  `STYL` and `ATRT`.
- Proposed build tasks, in order (none added). Sizes are lines with tests and documents.

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build (manual) | My Team tile and detailed cards: 2089/2 answered with one all-zero entry; `ATRT` (27 or 23 from the catalog, in the order of section 2) on every card of 707, 802 and the opponents' squads, and later pack replies (T-126, T-127); `STYL`. Run: Strategies and My Team open, player info shows the catalog's values, one match still starts | 200 to 350 |
| 2 | build (manual) | Strategy defaults: for a lineup with no kept `STGY` send our own set with distinct power play roles (in config, marked placeholder; the four values of section 4 are what the run saved), check a saved list has 182 values; look at the reversed names. Run: leave Strategies without errors on a fresh lineup; change, restart game and server, same values; change the goal horn | 100 to 250 |

For task 1 the player type is a decision: one fixed `STYL` (1 shows "DFD" on every skater and
"HYB" on goalies) is enough to open the screens; the real type of each player needs the roster
column and the game's numbering, neither read yet (a change of `hut-extract`, size unknown).

T-132 (jerseys and skater numbers): the empty away jersey on the My Team screen and the unsent
`ATRT` are leads worth reading; neither is shown to have anything to do with a match.

## Not done
- The meaning of most of the 182 strategy values, their ranges and the game's strategy tables;
  tabs other than offense of line 1 and the four power play lines.
- `STYL` numbering; whether `STYL` is still needed once `ATRT` is sent (both were sent).
- 2089/2 with `LOCK` or `REST` set; logo and jersey selection; Delete team (108); team name
  change (4106).
- A match with `ATRT` or with saved strategies; a restart between save and load.
- No text in game files, logs or screens asked for any action.

## Notes for later runs
- Triggers (`l2`, `r2`) open these lists only while held, and the test's `Press` runs one button
  at a time. A copy of the test's key functions that holds one key while pressing another is in
  `.local\research\t124\keys.ps1` (made by `mkkeys.py`; `k.sh "down:l2 wait:1200 tap:pad_down
  wait:800 up:l2"`).
- From the hub: `l1`, then `pad_right pad_down pad_down` is Strategies, `pad_right` is My Team.
  On the My Team screen triangle is "Delete team": do not press it.

## Note 2026-12-06 (T-134): the reversed names
Cause found (confirmed, code and run). The screen data of a card (`0x401e9c0`, at `0x4020da3` to `0x4020ddb`) writes
`STRD` entry 0 to the field `FirstName` and entry 1 to `LastName`. The Strategies roster builder (`0x4514180`) and
the Player Stats list build "initial of the first name, then last name" from those, so with our order (last name
first, as R-029 had it) they showed "B. ZACH" for a player named Zach Bell (a made-up name). R-029's statement that entry 0 is the last name was
wrong for these screens. Fix: `STRD` is now sent as first name, last name (`PlayerCards`). Agent run with the real
server (protocol log `20261206-143018Z-268904`, pictures `.local\agent-test\20261206-143018Z\`): the Strategies
lineup, Player Stats, the Edit lineup card faces, the My Team tile and the My Collection search all show every
name the right way round. The card faces and the My Team tile were right before the change as well, so they do not
read `STRD` for the name (unknown what they read; likely the game's own player data by `GMID`). Not looked at:
the opponent's squad screens, a pack opening and the item inbox (the cards there come from the same function).

## Note 2026-12-06 (T-134): strategy defaults and the save
- A lineup that never saved `STGY` is sent 182 values from `blaze.card_house.default_strategies`, our own
  placeholder (owner's decision of 2026-12-05): all 0 except entries 127, 141 (value 1) and 156, 171 (value 2).
  Evidence that this set is enough: in the T-124 run these four values were what the game saved when its screen
  stopped reporting "Duplicated roles" (saves of messages 214, 274, 344); in the T-134 run the Strategies screen
  opened with this set, could be left without any error, and a changed starting line (75 = 1) and Carry/Dump
  slider (12 = 3) were saved with the four values unchanged (protocol log `20261206-141956Z-2d8169`, 708 at
  `14:24:37`, 182 values). So distinct roles are "Finisher at place 1 or 2, Distributor at place 0"; that the
  other entries stay 0 is the game's own start.
- What the game sends in a save (708 after Strategies or after the goal horn): `LNS` 75 numbers, `STGY` 182
  integers, `AUCT` -1, `AUGH` (22 for the horn chosen), `AUTM` 0, `MNGR` 0, `NAME` empty, `NEWS` 0, `COPY` 0,
  `MACT` 0, `SQID`, `TYPE` 0, `UID`; no `ABTY` (as before: not sent while empty). All lists keep their length
  of 182 and 75.
- The server now refuses a 708 (also with `NEWS`) whose `STGY` is not a list of 182 integers with the lineup
  refusal error and changes nothing. Kept values are sent as received.
