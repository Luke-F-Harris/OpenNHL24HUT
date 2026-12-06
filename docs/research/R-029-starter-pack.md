# R-029: What the starter pack must hold

Task: T-083. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2, U4.

## Question
Which replies to `createPack`, `SquadLoad`, `deckInfo` and `gamerGetInfo` does the game
accept after team creation, and which stock entries and card numbers do they need
(R-009, R-028 section 4)?

## Method
1. Static reading of the 1.60 binary, from the reply handlers of R-028 into what they
   call: the command objects that store each reply, the card factory, the builders of the
   screen data. Message fields: `t034\extract.py ... type Blaze::CardHouse::<name>`.
   Tools of R-008 and R-028; small new ones in `.local\research\t083\` (`gref.py`: who
   uses a global; `jt.py`: jump tables and class tables).
2. Screen scripts unpacked in T-070 (`starterpackteampreview*`, `starterpack*`,
   `teampreview*`, `vmadapter.lua`) and the sample cards in a screen script, whose
   numbers were compared with the local roster database of R-009 (`t083\ids.py`, run
   from the `t036` folder).
3. One agent run with the `game-test` skill, with only
   `blaze.component_reply_error_codes` of `config\hut.jsonc` set to `{ "2148": 0 }`
   (an empty success for every `CardHouse` request nothing handles) and restored
   afterwards. Prediction, written before the run: an empty success to `createPack` has
   no cards, so the card step fails; "Failed to retrieve data" shows, neither 707 nor
   301 for the preview follows, and nothing crashes.

Addresses are the binary's own (load base 0). Confidence: **confirmed** (seen in a game
run, or read in a script or program code; each row says which), **likely** (follows from
names, structure or sample data; a deciding step was not read), **unknown**. "Confirmed
(code)" was not seen on screen. No code was changed.

## Evidence

### 1. The order of the requests
| What | Where | Confidence |
|---|---|---|
| The preview's services are sorted by `order`; one without it goes last. So: starter pack (stock lists, then 401), then team lines (707), then team bar (301, 104). R-028 section 4 listed the team bar second: that was wrong | `vmadapter.lua` (`_SortServiceDefinition`), `starterpackteampreviewservices.lua` | confirmed (scripts) |
| A refused or failed `createPack` ends the chain: no 707 or further 301 follows | T-082 run; section 6 | confirmed (run) |
| Stock replies are kept by type, and the command does not ask again for a type it holds. After team creation 3, 4, 5 and 7 were asked again all the same, 0 was not: answer every time with the same content | `0x4113530`, `0x4113750`; section 6 | confirmed (code, run); why they were dropped: unknown |

### 2. Stock lists: type 3 must have an entry numbered 0
`GetStockInfoResponse` is `INTY` and `STIF`, a map from a number to a list of
`StockInfo` (`ARTD`, `ID`, `META`, `NAM1`, `NAM2`).

| What | Where | Confidence |
|---|---|---|
| A successful reply is stored per `INTY` and marked as held | `0x4113750` (marks at data `+0x20b` + type) | confirmed (code) |
| Building a player card (type 0 to 5) looks up entry **0** of the type 3 map and reads the list it names without checking that it exists. With the empty replies the server sends today, or an error, there is no such entry: the game reads a bad address | `0x401f43a` to `0x401f4a5` | confirmed (code), not run |
| That list is searched for `ID` equal to the card's `PCTY`; its `NAM1` is the card's type name. Nothing found (an empty list too): a built-in text `SDB_HUT_PLAYERTYPE<n>` | `0x401f4ac` to `0x401f56a` | confirmed (code) |
| Other card kinds do the same with type 4 (collectibles), entry 0 | `0x402272a` to `0x402283d` | confirmed (code); which kinds get there: unknown |
| Type 5 (synergy) is looked up with a check, and used for cards that carry synergy data or slots | `0x40200cd`, `0x4021670`, `0x4024128` | likely |
| Types 0 and 7: no use found on the starter pack path | | unknown |

### 3. What a card must hold
The store of a reply creates a card object per `CardData`, keyed by `CID`; the class
comes from `SUB` (`0x40a4c40`, jump table `0x90a1a64`). A number with no class (anything
but 0 to 5, 7, 11 to 13, 71 to 81, 83 to 85, 240 to 244, 250) gives no card. The screen
data is built by `0x401e9c0` and `0x40232b0`. As far as the code read goes, a field not
listed may be absent.

| Field | Content | Needed? | Confidence |
|---|---|---|---|
| `CID` card id | our number of this owned card, not 0; squad lines refer to it | **yes** (id 0 in a line is an empty slot) | confirmed (code) |
| `SUB` card type | 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie (the numbers of the roster's `positionprimary`) | **yes** | confirmed (code, R-009) |
| `DBID` card definition id | only tested for being above 0; otherwise no name and no ratings | **yes**, above 0 | confirmed (code, `0x401f79d`) |
| `STRD` text list | entry 0 **last** name, entry 1 first name. The server sends the names | **yes** for names | confirmed (code, `0x401f7a3` to `0x401f856`) |
| `ATTR` and `TRNG` | the five card ratings (skaters: skating, shooting, hands, checking, defense) and five boosts added to them, held to 0 to 99. The count is taken from `TRNG`, as many `ATTR` values are read, then five results without a check | **yes**, when `DBID` is above 0: at least 5 each (`TRNG` zeros). Fewer reads bad memory | confirmed (code, `0x401f85b` to `0x401f925`) |
| `RTNG` | overall rating shown | yes in practice | confirmed (code) |
| `POSI` | position shown | yes in practice | confirmed (code) |
| `TMID` | team; 777 means free agent | yes in practice | confirmed (code) |
| `ARTI` | number sent to the screen as `AssetId` (player picture) | yes for the picture | sent: confirmed (code); that it picks the picture: likely |
| `CAID`, `GMID` | sent to the screen as `CardAssetId` and `GameId` | optional for the screen; a match probably needs `GMID` | sent: confirmed (code); meaning: likely |
| `GRAD`, `RARE` | grade and rare flag (card look) | optional | confirmed (code); look: unknown |
| `PCTY`, `STYL`, `HAND` | type name look-up, player type, shooting hand (0 left) | optional | confirmed (code) |
| `PTID`, `STTM`, `RTMN`, `RTMX`, `SCAP`, `STAT`, `GKMI`, `CTCY` | other things shown (second team, rating range, salary, 5 season numbers, goalie mask, captaincy) | optional | confirmed (code) |
| `SYNR`, `SSLL`, `ASLL`, `PROG`, `UREQ`, `TTIR` | synergies, abilities, upgrade tiers | leave empty | likely |

#### What the numbers refer to
A screen script holds made-up sample cards of well-known players
(`xfactorslimitsserviceshelper.lua`). Eight were compared with the local roster database
(R-009):

| Sample value | Matches | Result | Confidence |
|---|---|---|---|
| `GameId` | roster `game_id` | 8 of 8 | likely |
| `AssetID` | roster `artid` (picture number, `playerportraits/p<number>`) | 8 of 8 | likely |
| `CardAssetId` | 100000 + `game_id` | 8 of 8 | likely |
| `teamLogoAssetId` | roster team number | 7 of 8 (the other: a team numbered above 100) | likely |
| `CardDbId` (such as 71317) | no roster number: a card definition number of EA's | ours to choose | likely |

The card layouts pick pictures by such names (`cardstyle.constants`: `player_head` from
`AssetID`; team logo styles from `teamLogoAssetId`). That a card built from our reply
shows the right picture is not tested. Whether a match needs `GMID`, and in which roster
it must be, is unknown (M5).

### 4. `createPack` (401)
Request seen: `CLNT` 0, `DCID` 0, `ENT` 0, `FVTM` 29, `PTYP` 1001, `UID` ours.

| What | Where | Confidence |
|---|---|---|
| On success the whole reply is copied into the store and every card of `CDAT` is created | `0x41050d0` | confirmed (code) |
| The screen then shows the cards of `CDAT`, found by `CID`. **With an empty list the card step reports failure** | `0x4065e10`, `0x41016e0`, `0x40665c0` | confirmed (code, run) |
| `CRED` and `PREC` go to the user data, `NUPK` to the store, `ENT` removes a held pack, `ACHV` marks achievements; all may be absent | `0x41050d0`, `0x4066345` | confirmed (code) |
| `RUND` absent or false: one round with all cards. With it true, `NRND` equal to `CRRD` divides by zero: leave `RUND`, `NRND`, `CRRD`, `NSEL` out | `0x40668c0` to `0x40668fe` | confirmed (code) |
| The reveal screen assumes 10 cards, whatever the reply holds | `starterpack.lua` | confirmed (script); other counts: unknown |
| Errors: 3016804 (offer expired) is job result 6, others result 1. Seen with error 1: "Failed to retrieve data", then the main menu | `0x4065e10`; T-082 | confirmed (code; error 1 run) |

### 5. `SquadLoad` (707), `deckInfo` (301), `gamerGetInfo` (104)
The squad loader (`0x410d040`) asks only when it holds no current squad, then with squad
id 0 and type 0.

| `SquadLoadResponse` field | Content | Needed? | Confidence |
|---|---|---|---|
| `ACTV` | **1**. Only then is the squad marked as loaded. A success without it makes the preview's lines builder read through an empty pointer (`0x406f9e9`, `0x4071399`) | **yes** | confirmed (code, `0x410d8f4`), not run |
| `PLRS` | the squad's cards (`CardData` as above); the first 20 ids are also used to count upgradable cards | **yes** | confirmed (code) |
| `LN` | lines: `LT` type, `LI` number from 1, `CDS` card ids | yes for a lineup; an empty slot is skipped | confirmed (code, `0x410b290`) |
| `SQID`, `UID` | squad id (kept, sent back in later loads), user | `SQID` yes in practice | confirmed (code) |
| `NAME`, `TMAB`, `LOGO` | team name (16 characters kept), abbreviation, logo number (`TeamLogoId`) | yes in practice | confirmed (code); `LOGO` is a team number: likely |
| `MNGR` with `IGNC` true | head coach card | optional; what a coach card needs was not read | confirmed (code) / unknown |
| ratings (`RTNG`, `ROFF`, `RDEF`, `RGK`), `TMSR`, jerseys, arena, audio, `STGY`, `SYNR`, `ABTY` | shown or used later | may be absent | likely |

Lines (`LT`): how many numbers `LI` may take and cards per line. A shorter `CDS` is
ignored. `LI` is not range-checked: never send 0 or more than listed.

| `LT` | 0 forwards | 1 defense | 2 PP5 | 3 PP4 | 4 PK4 | 5 PK3 | 6 shootout | 7 extra attackers | 8 goalies | 9 OT3 |
|---|---|---|---|---|---|---|---|---|---|---|
| lines | 4 | 3 | 2 | 2 | 3 | 3 | 1 | 1 | 1 | 3 |
| cards | 3 | 2 | 5 | 4 | 4 | 3 | 5 | 2 | 2 | 3 |

| `deckInfo` and `gamerGetInfo` | Where | Confidence |
|---|---|---|
| A successful 301 is kept: it is not asked again | `0x40eb6d7`; section 6 | confirmed (code, run) |
| Team bar: a 301 error is a job error. After a 301 success, 104 is sent unless its data is held; a 104 success first loads the squad if none is held | `0x406b6c0`, `0x410cdf0` | confirmed (code) |
| With the squad loaded (`ACTV` 1) the bar's data is complete, `LogoTeamId` included. Without it, successes crash the bar (R-027) | `0x406b940`, `0x4c35a1e` | confirmed (code; crash seen in R-027) |
| After 104 the bar takes the team name and abbreviation from `INFO.NAME` and `INFO.TMAB`; the coins come from `CRED` | `0x406ba4a`, `0x406bb07`, `0x410cf5e` | confirmed (code) |
| So send: 301 `UID`, `HNME`, `HABR` (the welcome and name screens read name, abbreviation and coins from this reply, R-028); 104 `UID`, `CRED`, `INFO` with `NAME`, `TMAB`. Empty successes did not crash their own handlers | `0x4080d20`, `0x410cdf0`; R-027, R-028, section 6 | likely |

| On error | Where | Confidence |
|---|---|---|
| 707 error: the lines job fails with that error | `0x406f950` | confirmed (code) |
| 301 or 104 error: the team bar job fails | `0x406b6c0`, `0x406b940` | confirmed (code) |
| What the screen then shows (the preview's `FailCallback` calls the error handler), and whether the flow goes on | `starterpackteampreviewservices.lua` | unknown |

### 6. The run
Agent run, protocol log session `20261201-034528Z-ca2d13`, emulator log
`20261201-034531-340Z.log`, pictures `.local\agent-test\20261201-034529Z\`. Connection
6; times in UTC.

| Time | Done | Seen |
|---|---|---|
| 03:47:21 | Hockey Ultimate Team | 819 (0), 101 (`CP` 0, answered 67684), 819 (3, 4, 5, 7), 5002, then 301 as number 39, answered with an empty success; welcome screen |
| | cross | name screen; **no second 301** (R-028 saw one there when it was refused) |
| 03:49:01 | "ggggg", "GGG", "Open starter pack" | 101 number 46 (`CP` 1), 819 (3, 4, 5, 7), 401 as number 51, answered with an empty success; "Failed to retrieve data" (...9999...) |
| | cross (OK) | main menu. No 707, 104 or further 301 |

The prediction held. No crash, no `Critical` line. `net-report.ps1` (strict) and
`snapshot-game.ps1 -Compare` exit 0, in the run's close and again afterwards. The setting
was restored with `git checkout -- config/hut.jsonc`. The keyboard picture used the
overlay script of an earlier session (outside the repository).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Stock lists | **Empty ones are not enough.** Type 3 needs entry 0 (its list may be empty) before any player card is built | confirmed (code), not run |
| `createPack` | success with at least one valid card in `CDAT`; nothing else required | confirmed (code); that an empty success fails: run |
| A card | `CID`, `SUB`, `DBID` above 0, `STRD` names, five `ATTR` and five `TRNG`; for a sensible card also `RTNG`, `POSI`, `TMID`, `ARTI` | confirmed (code), not run |
| `SquadLoad` | success with `ACTV` 1, the cards and the lines | confirmed (code), not run |
| `deckInfo`, `gamerGetInfo` | success, only once the squad reply above is right | confirmed (code), not run |
| Card numbers | position, picture, team and game numbers come from the local roster; card ids and definition ids are ours | likely |
| Can the starter pack and preview be shown with settings alone? | no: they need replies with content, so server code | confirmed |

## Consequences
Proposed build tasks, in order (each needs owner approval; none added):

1. **`hut-extract`, first version** (R-009; several tasks): players with names,
   position, overall, attributes, `game_id`, `artid` and team into `catalog.db`. Needs
   the owner's Oodle library.
2. **Club storage** (ADR-0002): club (name, abbreviation, coins), cards, lineup. The club
   and its starter cards are written in one step, so a half-made club cannot remain.
3. **Starter roster rules** in `Hut.Core`: choose a legal squad from the catalog and
   derive the five card ratings from the roster's attributes (our own formula, values in
   `config\`).
4. **Stock and card replies**: 819 type 3 with entry 0; one `CardData` writer with the
   fields of section 3; `login` with `CP` 1 saves the name; `createPack` answers with
   the starter cards. Tests with made-up players check every required field.
5. **Squad and team replies**: 707 (`ACTV` 1, cards, lines), 301, 104. Ship together
   with 4: after a successful 401 the game asks these next, and the code shows that an
   empty 707 success or a missing stock entry crashes it.
6. Then T-085 (starter pack and preview), and only after it a spike and build for `login`
   with `CP` 0 answered with success (the hub: 817, 106, 918, 1021, 705, 702 not
   studied). Until then the entry keeps saying "no team", also with a saved club.

A quicker first look, if the owner wants it before task 1: tasks 4 and 5 reading a small
card list from an uncommitted file under `.local\` that names a few real players.

For the owner:
- How large is the starter club, and is the pack all of it or a part? A full lineup uses
  20 players (12 forwards, 6 defense, 2 goalies); the reveal screen assumes 10 cards.
- Starting coins, card grades and the rating formula (REQ-010; design 3.9 puts such
  values in `config\`).
- Proposed for `docs/design.md` 3.9 (not made): a card takes `GMID`, `ARTI`, `TMID` and
  its position from the roster; names, ratings and `DBID` are sent by the server; so
  `catalog.db` must hold `game_id` and the picture number.

`docs/protocol.md` is updated. No design or ADR change.

## Not done
- No reply with content was sent: sections 2 to 5 are from the code, apart from the rows
  marked "run".
- The coach card, goalie rating labels, and the pictures and logos our numbers give.
- What the starter pack screen does with other than 10 cards; the pack animation, the
  card profile, the tutorial popup, the objectives screen and the hub.
- What `PTYP` 1001 and `FVTM` 29 mean (29 is probably the favourite team).
- The synergy stock use in detail, the squad data flags `+0x74b` and `+0x74c`, and how a
  filled 301 reply is stored.

## Correction 2026-12-06 (T-134)
Section 3 says `STRD` entry 0 is the last name. For the Strategies and Player Stats lists the game reads entry 0
as the first name (R-041, note of 2026-12-06); the server sends first name, last name since T-134.
