# R-037: My Team, the collection and lineups

Task: T-108. Date: 2026-12-03. Time spent: 1 of 3 sessions (interrupted once: the PC was
switched off after the last game run; the work was finished in a resumed session).
Unknowns addressed: U2 (also U4, U5).

## Question
What do the My Team screens ask, how is a lineup saved, and what else does the game ask the
server to keep (REQ-012, 013)?

## Method
1. Static reading of the 1.60 binary and of the screen files unpacked in T-070 (read only),
   with the tools of R-007, R-008 and R-034 to R-036. New small tools in
   `.local\research\t108\`: `j.py` (job and service names with their functions), `f.py`
   (callers of a function), `vt.py` (command number of a command object's table); the job
   and command walk with `t103\reach.py`.
2. Five game runs with the game test and a **throwaway server**, as in T-107: a copy of
   `src\` and `scripts\` under `.local\research\t108\repo\`, never committed, built into
   `.local\research\t108\server-bin\`. One added file reads replies from
   `.local\research\t108\spike.jsonc` at each request. It also: adds five season numbers
   (`STAT`) to every card of 707 (R-036), keeps the lines of the last 708 **in memory** and
   returns them in 707, answers a collection search from the club's own cards, answers 708
   with a squad reply on request, and adds card fields on request. The tracked source, the
   settings and `.local\server` were not changed.
3. The club was backed up first (`hut-admin backup`). The throwaway server never wrote the
   club: `club.db` has the same sha256 after the runs as before (equal to the batch copy),
   so nothing was restored.

| Run | Protocol log session | Pictures (`.local\agent-test\`) | How it ended |
|---|---|---|---|
| A | `20261203-180312Z-afaa0a` | `20261203-180315Z` | game crashed opening Strategies |
| B | `20261203-181525Z-deb294` | `20261203-181529Z` | game crashed opening the My Team tile (empty 2089/2) |
| C | `20261203-183847Z-c5d525` | `20261203-183850Z` | game crashed there again (2089/2 with an empty list) |
| D | `20261203-184639Z-6ac80d` | `20261203-184643Z` | game crashed opening Strategies (cards with `STYL`) |
| E | `20261203-185034Z-b882f7` | `20261203-185039Z` | emulator failed ("Device lost during submit", its video part), just after Edit lineup was opened |

Every run therefore ends with the emulator exit code of a failure. In all five the network
report found nothing leaving the PC and the game folder was unchanged; after run E, and
again in the resumed session, `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare`
exit 0.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game
running. **Confirmed (code)**: read in program code, a message description or a screen
script. **Likely**: follows from these; a deciding step was not run or read. **Unknown**.
All "CardHouse" numbers below are component 2148. Every reply with content was our own
invention from the binary's field lists; what EA sent is unknown.

## Evidence

### 1. With today's server, none of the My Team tiles gets far
The tab itself asks nothing (confirmed, run A; it shows the held squad). Settings is the
exception to the table: it is the game's own settings menu.

| Tile | First requests | Today | Confidence |
|---|---|---|---|
| Edit lineup | 707 own squad, **1022**, 301 | 1022 refused: "Failed to retrieve data", main menu | confirmed (run A) |
| My Collection | **799** | the same popup | confirmed (run B) |
| Manage lineups | 707, **709** | the same popup | confirmed (run B) |
| Ability limits | **5004** | the same popup (number 1150) | confirmed (run E) |
| My Team | 707, **`ContentReporter` 2089/2** | the same popup | confirmed (run B) |
| Strategies | 707 | **the game crashes** (section 7) | run with the throwaway server; with today's cards likely |
| Settings | none for HUT | opens (accessibility, audio and visual, controller, on-ice trainer, calibration) | confirmed (run B) |

### 2. Requests of the collection and lineup screens
Send addresses: the command object that is created / its send method (confirmed, code).

| Request | Where it was asked | Request fields seen | Reply we sent, and the effect | Binary | Confidence |
|---|---|---|---|---|---|
| 707 `SquadLoad` | opening any lineup screen | `SQID` 0, `TYPE` 0, `UID`, `EMPT`, `LOAN`, `SQAU`, `SQST`, `SSON`, `STAT`, `URWC` 0; after "make active" `SQID` of that lineup | the saved squad | `0x410d572` / `0x4093db0` | confirmed (run) |
| 1022 `specialAbilityCalculation` | entering Edit lineup and **after every change** | `UID`, `SQID`, `HDCH`, `LNS` (75 card numbers) | `UID`, `SQID`, `AACD` 1, `APLM` 0, `CUAP` 0, `HATA` 0: accepted | `0x40e7cfe` / `0x4092340` | confirmed (run A) |
| 301 `deckInfo` | entering Edit lineup | as before | the existing reply | `0x4100e2e` / `0x4210780` | confirmed (run) |
| 777 | opening a card's action menu | `CARD` 0, `UID` 0 | the existing reply | `0x40bff52` / `0x4018fc0` | confirmed (run) |
| 708 `SquadSave` | save, make active, new lineup (section 3) | section 3 | section 4 | `0x410e5b2`, `0x40eed70`, `0x40f09c8`, `0x40edf90` / `0x4094c10` | confirmed (run; the last, assign coach, code) |
| 709 `SquadList` | Manage lineups, and after every lineup action | `UID` | `ACTV` (active squad id), `SQDS` list of `ATV`, `RTNG`, `SQID`, `SQNM`: names and ratings shown | `0x407257b` / `0x4093750` | confirmed (run B, C) |
| 710 `SquadRename` | rename (at least 5 characters) | `SQID`, `NAME`, `UID` | empty success: accepted, then 709 | `0x40f11fc` / `0x4094600` | confirmed (run C) |
| 712 `SquadDelete` | delete, after a "are you sure" popup (not offered for the active lineup) | `SQID`, `UID` | empty success: accepted, then 709 | `0x40ee83f` / `0x4093150` | confirmed (run C) |
| `Util` 9/20 `filterForProfanity` | before a rename and before a new lineup | `CTDT` 0, `TLST` list of `DIRT` 2, `ISCR` 0, `UTXT` the name | `CTDT` 0, `TLST` with `DIRT` 0 (passed): the game goes on and sends its own text. Refused: popup | Blaze framework; sender not located | confirmed (run B, C) |
| 799 `getCollectionInfo` | My Collection | `UID`, `CAID`, `FID`, `FLTR`, `PAGE`, `STOK` 0 | empty success: the screen opens with nothing listed (search and inbox buttons) | `0x40cc95e` / `0x42146c0` | confirmed (run B); reply fields unknown (no description found) |
| 802 `collectionSearch` | search in the collection; Substitute; Apply customization item | 31 filter fields; `CAT` 1 players (20: jersey numbers for the customization item), `POS` (-1 any, 1 left wing), `STRT`, `NUMR` 12, `UID` | `SRES` (cards as in 707), `TOTC`: 20 players listed 12 a page ("20 ITEMS", page 1; R1 asks `STRT` 12). An empty list: "no results" / "the consumables pile is empty". Refused: popup | `0x4102250` / `0x4095600` | confirmed (run A, B) |
| 700 `getAHPrice` | selecting a card in the search results | `CARD` list (card definition numbers), `UID` | refused: popup, main menu. No success was tried | `0x40be472` / `0x4212580` | confirmed (run B) |
| 5004 `GetSuperstars` | Ability limits | `UID` | empty success: popup "No superstars" (edit lines / go back). Reply type holds `ADAT`, `ABMP`, `PLIM` | `0x41215b0` / `0x421b880` | confirmed (run E; fields code) |
| `ContentReporter` 2089/2 `getUGCRestrictions` | My Team tile | `MODE` 1 (HUT) | **a success crashes** (empty body, and `RSTR` as an empty list): `0x4687bdd`. Refused: popup, main menu | builder `0x4687670` | confirmed (run B, C) |

The lineup actions that stay inside the game, with no request but the 1022 that follows
(confirmed, run A, B, for quick swap, substitute search and remove; code for the jobs:
`0x40ec700` swap, `0x40ed430` replace and remove, `0x40f4b40` add, none of which reaches a
server command):
- Quick swap (square on one card, square on the other).
- Substitute: the 802 search above. Choosing a player who is already in the lineup is
  refused **by the game** ("Substitution error"); our 20-card club has no other player.
- Remove from lineup: the slot becomes 0.

### 3. What a lineup save holds (708 `SquadSaveRequest`)
Built from the squad held in memory at `0x410e6f0` and sent at `0x410e560`; the save job is
`nhl-job:ut:team:mysquad:active:save` (`0x40f13f0`), started by the screen's save service
(`0x4c0ce90`).

| Field | Content | Saving the edited lineup (run A, B) | Make active (run C) | New lineup, copy (run B, C) | Confidence |
|---|---|---|---|---|---|
| `UID` | user | ours | ours | ours | confirmed (run) |
| `SQID` | squad id from the last 707 | 1 | the chosen squad, 2 | 0 | confirmed (run) |
| `TYPE` | 0 regular (2 for short sessions, with the event id as `SQID`) | 0 | 0 | 0 | confirmed (code, run for 0) |
| `LNS` | **all lines as 75 card numbers**, 0 for an empty slot | yes | absent | absent | confirmed (run) |
| `STGY` | **182 integers**, the strategy values held | yes, all 0 (our 707 sends none) | absent | absent | confirmed (code, run) |
| `MNGR` | head coach card id | 0 | 0 | 0 | confirmed (code, run) |
| `AUCT`, `AUGH`, `AUTM` | audio city, goal horn, team (copied from the last 707) | 0 | 0 | 0 | confirmed (code, run) |
| `ABTY` | map card id to a list of `ABID`, `COST`, `TYPE` | filled from the lines; not sent while empty | absent | absent | confirmed (code); content: unknown |
| `NAME` | lineup name | empty | empty | the typed name | confirmed (run) |
| `NEWS`, `COPY`, `MACT` | new lineup, copy from the active one, make active | 0, 0, 0 | 0, 0, 1 | 1, 1, 1 | confirmed (run); "create" without copy not run (`COPY` 0 likely) |

The 75 numbers are the lines in the order of the line types of 707, each line's cards in its
own order (confirmed: the numbers sent equal the `CDS` we sent):

| Positions in `LNS` (from 0) | 0-11 | 12-17 | 18-27 | 28-35 | 36-47 | 48-56 | 57-61 | 62-63 | 64-65 | 66-74 |
|---|---|---|---|---|---|---|---|---|---|---|
| `LT` | 0 forwards | 1 defense | 2 PP5 | 3 PP4 | 4 PK4 | 5 PK3 | 6 shootout | 7 extra attackers | 8 goalies | 9 OT3 |
| lines x cards | 4x3 | 3x2 | 2x5 | 2x4 | 3x4 | 3x3 | 1x5 | 1x2 | 1x2 | 3x3 |

The game saved a lineup with an empty first-line slot without a warning (confirmed, run B).

### 4. The reply to a save, and the next load
The reply to 708 is read as a **`SquadLoadResponse`**, the type of 707, not as the
`SquadSaveResponse` (`SQID`) that the binary also describes. The save's reply callback
(`0x410c240`) copies it into the held squad only if its `ACTV` is 1 (confirmed, code; and
run B: a squad reply with `RTNG` 55 to 708 changed the hub's "OVR" to 55, picture
`132125-r2-save.png`).

| Our reply to 708 | Effect | Confidence |
|---|---|---|
| A full squad reply (as 707, with the saved lines) | saved, back to the hub; the held squad is the reply's | confirmed (run B message 89; run C messages 75 and 96: make active went on to 707 and 709, new lineup opened Edit lineup) |
| Empty success | saved, back to the hub; nothing is copied, the game keeps what it holds | confirmed (run A message 232) |
| Error | "Failed to retrieve data" (number 9999), main menu; nothing copied | confirmed (run A message 180, `131117-save-refused.png`; code `0x40fa6f0`: any error becomes the same "Internal error") |

The next load is 707. Edit lineup asks it **every time it is opened** (confirmed, run). The
copy of the reply (`0x410a9c0`) takes `SQID`, `NAME`, `TMAB`, `LN`, `STGY` (up to 182
integers, zeros when absent), `AUCT`, `AUGH`, `AUTM`, `PLRS` and, with `IGNC`, the coach
(confirmed, code); the other fields of a save have the same tags in this reply.

Round trips seen (lines only, kept in the throwaway server's memory):
- swap, save, open Edit lineup again: the swapped players are shown (run A,
  `131337-edit5.png`);
- remove a player, save, leave Hockey Ultimate Team, enter again: the slot is still empty
  (run B, `132349-r2-manage2.png`);
- after a refused save the next 707 without the change shows the old lineup (run A).

Not run: a restart of the game or the server between save and load (the throwaway server
saved nothing to disk).

Going back from a changed lineup offers "Discard changes", "Save changes", "Go back"
(confirmed, run). Discard starts the squad load and line jobs again (`0x4c0cb30`), so the
server's lineup returns (code; likely; not run). Leaving Edit lineup reloads the hub's
requests (817, 819, 106, 705, 702, ...), not 707 (confirmed, run).

### 5. Errors
| Case | Effect | Confidence |
|---|---|---|
| 707, 1022, 708, 709, 799, 802, 700, 9/20, 2089/2 refused | "Failed to retrieve data", then the main menu; no crash | confirmed (run), 707 code (R-029) |
| 5004 refused | the same with number 1150 | confirmed (run) |
| 710, 712 refused | not run; likely the same popup | likely |
| A message of our own for a rejected save | none found: the save callback maps every error to 9999. The screen has an "invalid lineup" event; what raises it was not traced | code; unknown |

### 6. What else the game asks the server to keep
| Data | How it arrives | How it is read back | Meaning known? | Confidence |
|---|---|---|---|---|
| Lines of each lineup | 708 `LNS` | 707 `LN` | yes | confirmed (run) |
| Head coach | 708 `MNGR` (also from "assign coach", `0x40edc60`) | 707 `MNGR` card | yes | code |
| **Strategy values** (182 integers) | in every lineup save; "set strategies" is the same full save (`0x40f4680` → `0x410e6f0`) | 707 `STGY` | **no** | confirmed (code, run) |
| **Audio choices** | `AUCT`, `AUGH`, `AUTM` in the save | 707, same tags | only the names | confirmed (code) |
| **Ability activations** | `ABTY` in the save (and in 1022) | 707 `ABTY` | **no** | code |
| Lineup list: names, which is active | 708 (new, make active), 710, 712 | 709, 707 | yes | confirmed (run) |
| Team name and abbreviation change | `CardHouse` 4106 `changeTeamName` (`NAME`, `ABBR`, `USER`; object `0x40ec418`, send `0x401b240`) | 707, 104, 301 | yes | code; screen not reached |
| Tutorial pages seen | 2006 `setTutorialViewed` (`NUM`, R-036; `0x411ddcd` / `0x4091fb0`) | not found (no list in `LoginResponse`) | the numbers only | run; read back: unknown |
| Card state: activate (jerseys and the like), apply or remove an item, discard, assign from the inbox | 803 (`0x4039979` / `0x40182e0`), 405 (`0x40c2693` / `0x4019d40`), 411 (`0x40c30e9` / `0x4090960`), 403 quick sell, T-109 (`0x40c3593` / `0x42111a0`), 307 (`0x40ca256` / `0x401abb0`) | 802, 414, 707 | partly | code (command objects); not run |
| Game settings (the Settings tile) | **nothing**: changing "auto zoom" and back sent no request that stores it | | | confirmed (run B) for the one setting tried |
| `Util` 9/10 to 9/15 user settings | never asked in any run so far | | | unknown whether any screen uses them |

**For "opaque storage for unknown settings"** (M5, `docs\tasks.md`): what is found to need
it is per lineup: `STGY`, `ABTY` and the three audio numbers, stored as received and sent
back in 707. The design's `kv_blob` (scope: the lineup, key: the field) or columns on
`lineup` can hold them. The tutorial numbers are a small set to keep if their way back is
found. No free-form "settings blob" request was seen.

### 7. What crashes
| Where | Cause as far as read | Binary | Confidence |
|---|---|---|---|
| Strategies tile, cards without `STYL` (today's cards) | the roster builder of the strategies screen looks up the name of the card's player type and finds none | `0x45151fc` in `0x4514180` | crash: confirmed (run A, with `STAT` and a zero `STGY` added to the squad); cause likely (code) |
| Strategies tile, cards with `STYL` 1 | further on, it reads a rating named `OffensiveAwareness` that the built player data does not hold | `0x4516b2a` | confirmed (run D, code); which reply field would supply it: unknown |
| My Team tile, a success to 2089/2 | the enforcement-flags builder reads a list that is not there | `0x4687bdd` in `0x4687670` | confirmed (run B, C, code) |

The strategies crash comes after 707 with no further request, so the server cannot avoid it
by refusing something. `STYL` is shown on the card as the player type (with 1: "DFD" where
the card otherwise repeats the position; confirmed, run C).

## Corrections (2026-12-05, T-121, agent runs with the real server)
- Section 2, 802 `POS`: besides -1 (any) and the positions 0 to 5 the game sends **-2** for "FWD"
  (all forwards) and **-3** for "DEF" (all defensemen).
- Section 2, "Remove from lineup: the slot becomes 0": every position that held the card becomes 0,
  not only the selected one.
- Sections 2 and 4, adding a player: the game takes every card of the squad reply's `PLRS` to be in
  the lineup. With all cards of the club listed (as this spike and the server then did) a removed
  player cannot be added again; the reply must list the lineup's cards only (inferred from two
  runs). "Our 20-card club has no other player" did not show this.

## Corrections (2026-12-05, T-124)
- Section 7, Strategies with `STYL`: the missing rating comes from the card's detailed ratings,
  `CardData` `ATRT`, not sent by us. With `STYL` and `ATRT` the screen opens (R-041).
- Section 7, My Team: with one entry in `RSTR` the tile opens; HUT reads the first entry without
  checking (R-041).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What do the collection and lineup screens ask | section 2: 707, 1022, 301, 709, 799, 802 for the core; 700, 5004, 2089/2 at the edges | confirmed (run) |
| How is a lineup saved | one 708 with all 75 line slots, the strategy values, coach, audio and abilities; swaps and substitutes are local until then | confirmed (run, code) |
| How is it loaded again | 707; the 708 reply is itself read as a 707 reply | confirmed (run, code) |
| Can REQ-013 be met | yes: the game takes the saved lines back. The server must check every number of `LNS` (0 or a card of the club) and answer an error otherwise; the game then shows the generic popup and keeps nothing | round trip: confirmed (run); rejection of an unowned card: likely (any error behaves the same) |
| Can REQ-012 be met | yes for players: the search shows the club's cards with paging. The browse-by-set view stays empty with an empty 799, and selecting a card needs a reply to 700 that was not tried | search: confirmed (run); the rest unknown |
| Anything but server replies needed | none found for lineups and search. Strategies needs card data we do not have yet | confirmed / unknown |

### For the owner (not decided here)
1. **A design change is needed** (design 3.10): `lineup_slot` holds each card once per
   lineup (`UNIQUE (lineup_id, card_id)`), but a lineup is 75 slots in which cards repeat
   (power play, penalty kill ...). The rows must become the 75 positions without that
   constraint, with a migration of the saved club.
2. **Empty slots.** The game saves them without warning. Proposed: the server accepts 0 and
   rejects only unknown cards (REQ-013 asks for no more). Strength and "usable club" rules
   must then cope with a gap.
3. **Strategies** crashes the game today. Task 5 below; until then the player has to leave
   that tile alone.

## Consequences
- `docs/protocol.md` updated (T-108 entry).
- Proposed for `docs/design.md` (not made): 3.10 lineup rows as above and `kv_blob` (or
  columns) for `STGY`, `ABTY` and audio; U2: lineup save and load known.
- Proposed tasks, in order (none added). Sizes are lines with tests and documents.

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build | Lineup storage: 75 positions per lineup, migration of the saved club, the opaque per-lineup values, several lineups; 707, 104, strength and `hut-admin club` read it (needs point 1 above) | medium, 500 to 700 |
| 2 | build (manual) | Edit lineup: 1022; 708 save with validation in one transaction, reply a squad reply; substitute search (802 over own cards); run: swap, save, restart game and server, same lineup; refused save keeps the old one (REQ-013) | medium, 400 to 600 |
| 3 | build (manual) | My Collection: 799 empty success, 802 with the filters and paging (other categories empty); first a short look at 700, or its refusal (REQ-012) | small to medium, 250 to 450 |
| 4 | build (manual) | Manage lineups: 709, 708 new and make active, 710, 712, 9/20; Ability limits: 5004 empty success | medium, 350 to 550 |
| 5 | **spike** | Strategies and the My Team tile: the card data the strategies screen needs (`STYL`, the ratings behind `0x4516b2a`), what `STGY` holds, the content of 2089/2 and what follows | medium, 1 to 2 sessions |

Tasks 2 to 4 were seen to work in the spike (700 apart). If 2006 and the pre-match 1022 are
built under R-036 task 2 or 4, they need not be repeated. For T-109: selecting a card in the
search asks 700; quick sell is 403 `discardCard` (`CID` list, `CRED`, `UID`; not run).

## Not done
- Strategies screen and its save (crash); the My Team tile's content (crash on success).
- Not run: discard changes, auto fill (L3, not among the test's buttons; code: `HutGameModes`
  112 `SquadAutofill`, reply `LN`, `MNGR`, `PLRS`), assigning a coach, creating a lineup
  without copying, player info (R3), the collection's inbox (414, 307) and set rewards (798),
  items on cards (405, 411, 803), the team name change (4106).
- The content of 799, 700 and 5004 replies; how many lineups the game allows; whether a match
  accepts a lineup with a gap (908 and the setup screens, R-036).
- A pink colour cast in some pictures of runs B and C and the emulator failure of run E look
  like faults of the emulator's video output; not investigated.
- No text in game files, logs or screens asked for any action.
