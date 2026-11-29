# R-008: How HUT data travels, and the Squad Battles flow (static analysis)

Task: T-035. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U3, U7, U8, U11.

## Question
Does HUT data travel over Blaze components (CardHouse, HutGameModes), over HTTPS paths
such as `ut/hut/...`, or both? In Squad Battles, does the opponent's lineup come in a
server response (U3)? Which requests start a match and report its result (U7)? Is there a
field for difficulty (U8) and for opponent name and logo (U11)? Which CPU-capable HUT
modes exist (Squad Battles, solo Rush, Moments, Challenges)?

## Method
Static reading only, of `GAME\game-UPDATE\eboot.bin`; the game is not run and nothing is
written under the game folder.
1. With the T-034 tool, list the CardHouse and HutGameModes commands, then the fields of
   the Squad Battles and HutGameModes request and response types and of every type they
   contain.
2. Search all type and field names for lineup, match result, difficulty, opponent name
   and logo, and the other CPU modes.
3. Find the `ut/hut/` strings, what refers to them, and what the referring code does.
4. Where names leave a question open, follow the code that sends or reads the message.

## Evidence
How strong each statement is: **confirmed** (read from the binary's tables or code),
**likely** (follows from names or structure; the code step was not read), **unknown**.
"Confirmed" here never means seen on a connection: dynamic confirmation is in M5.

### Tools
Same setup as R-007 (`$g`, `$llvm`; Python 3.13; `python -I`). New scripts are under
`.local\research\t035\`, not tracked, present only on this PC.

| Purpose | Command | Output |
|---|---|---|
| Type names of the two components | string search for `Blaze::(CardHouse\|HutGameModes)::...` | `names.txt` (470) |
| Fields of types | `.local\research\t034\extract.py $g $llvm type <full name>...` | `types.txt`, `types2.txt` |
| Values of named enumerations | `t035\enums.py $g $llvm <enum name>...` | |
| Command number sent by each client command object | `t035\rpc.py $g` | `rpc.txt` |
| Callers of a function; strings and calls of a function | `t035\up.py $g <depth> <address>`, `t035\calls.py $g <address>...` | |
| Function bounds; disassembly | `t035\func.py $g <address>`, `t020\scripts\disasm.py` | `fn_*.txt` |

### 1. Transport
- The client code has one named command object per Ultimate Team action (such as
  `UT::SquadLoadCommand`). Its send method writes a command number into a Blaze request
  job. `rpc.py` recovered 97 distinct commands: 80 of CardHouse, 15 of HutGameModes and
  2 of Objectives. Every number carries the matching name in that component's own command
  table (R-007), for example `GetSquadBattlesMatchInfoCmd` sends CardHouse 4004
  `getSquadBattlesMatchInfo`, and `MatchRegisterStartCommand` sends HutGameModes 8
  `matchRegisterStart`. They cover login, cards, packs, store, squads, collection,
  auction house, tournaments, challenges, Squad Battles, Rivals, short sessions and
  match registration. Confirmed.
- The only `ut/hut` strings are `ut/hut` (`0x9204303`) and `ut/hut/lineup`, `/store`,
  `/sets`, `/auction`, `/objectives` (`0x92042bb` to `0x92042f1`). They are referred to
  only by the functions at `0x2606750` and `0x25aaae0`. Both pass the string to
  `0x257f0f0`, which fills the "mode context" of EA's usage analytics (names there:
  `PinHeaderUtil::UpdateModeContext`, `pin_mode_context`, `mode_type`); the first picks
  one by screen name (`LINEUP`, `STORE`, ...), beside names like `h2h/season` and
  `career/franchise` in the second. They are analytics labels, not web paths. Confirmed.
- No gRPC service name in the binary (`/eadp.<service>/...`) mentions HUT, squads or
  clubs. Two could sound related, `eadp.playercard.v1.PlayerCardService` and
  `eadp.crossplaycontentmart.v1.CrossplayContentMartService`; by name and company they
  keep (friends, presence, sign-in) they are EA's general social and platform services
  (likely; their use was not traced).
- Not examined: whether pictures or other content that CardHouse messages name by path
  (`assetPath` fields) are fetched over the web. Unknown.

### 2. Squad Battles messages
CardHouse, commands 4000 to 4005. Every request carries `userId`; extra fields shown.

| Command | Request adds | Response holds |
|---|---|---|
| 4000 getSquadBattlesSeasonsState | | season id, name, end and next start; tier list; reward data; replay cost; score multipliers; scrubbing and leaderboard flags (14 fields) |
| 4001 getSquadBattlesUserState | `refreshOpponents` | `resultsList` (list of opponents), `featuredSquadInfo`, `totwSquadInfo`; points, tier, rank, wins, losses, overtime losses, refreshes left, last difficulty and period length, rewards (21 fields) |
| 4002 refreshSquadBattlesOpponents | season, `refreshIndex` | `count` only |
| 4003 replaySquadBattlesOpponent | opponent `id` | no response type by that name |
| 4004 getSquadBattlesMatchInfo | `battleId` | points earned and their parts, difficulty and other modifier, totals, ranking list (12 fields) |
| 4005 getSquadBattlesRanks | `seasonId` | list of rank (tier id, name, picture path, points) |

`SquadBattlesOpponent` (22 fields): `id`, `userId`, `poolId`, `seasonId`, `refreshIndex`,
`activeSlot`, `name`, `teamName`, `abbreviation`, `teamLogo`, `teamOverall`,
`teamDifficulty`, `difficulty`, `strategies`, `synergies`, `homeScore`, `awayScore`,
`result`, `battlePoints`, `maxBattlePoints` (list), `datePlayed`, `isReplayable`.
It holds **no players**.

Values: match result UNPLAYED 0, STARTED 1, WON 2, LOST 3, OTL 4; team state READY 0,
DEFAULT 1, FEATURED 2, TOTW 3; season state NOT_STARTED 0, IN_PROGRESS 1, SCRUBBING 2,
COMPLETED 3. Which field each enumeration belongs to is likely from names.

### 3. Where the opponent's lineup comes from (U3)
The code chain, from choosing an opponent to the request:
1. The user-state reply is turned into screen data at `0x405fdf0` (`Opponents`, each with
   `UserId`, `TeamName`, `TeamLogo`, `MatchDifficulty`, ... ).
2. The handler for the chosen opponent (`0x4bab320`) takes `OpponentId`,
   `OpponentSquadId`, `Difficulty` and `PeriodLength` from the screen, sets match
   parameters (`OpponentUserId` from `OpponentId`, `OpponentSquadId`, `PlayMode`
   `HUT_SQUAD_BATTLES`) and starts the job `nhl-job:ut:opponentsquad:load` with that user
   ID, that squad ID and squad type `SQUAD_BATTLES`.
3. The job (`0x40f71d0`) passes them to the squad loader (`0x410de10`), taking the squad
   ID in Squad Battles from the match parameters that `0x4053560` fills from
   `OpponentSquadId`.
4. The loader builds a request with the user ID at `+0x10`, the squad ID at `+0x18` and
   the squad type at `+0x78`: the layout of `SquadLoadRequest`. The send method
   (`0x4093db0`) sends CardHouse **707 `SquadLoad`**.

All four steps confirmed. The reply type (likely `SquadLoadResponse`, by name; 34 fields)
holds `players` (list of full cards), `linesInfo`, `manager`, strategies, ratings, team
name, abbreviation, logo, jerseys and arena.

`CardData` (69 fields) gives each card a `cardDbId` and `gameDbId` as well as ratings and
attributes. Which of these the match uses, and which values the game accepts, is unknown
(depends on its own player database: T-036).

Not found: which `SquadBattlesOpponent` field becomes the screen's `OpponentSquadId`
(`activeSlot`, `id` and `poolId` are candidates). The screen scripts that decide it are
outside the code read.

### 4. Starting and reporting a match (U7)
The match flow (`0x40d0810`) registers named jobs, among them `ut:match:info:set`,
`:myteam:get`, `:opponentteam:get`, `:start`, `:finish`, `:reward:get`.

| Step | Request | What was read | Confidence |
|---|---|---|---|
| Start | HutGameModes 8 `matchRegisterStart` | job handler `0x40d1bd0` | confirmed |
| After the start reply | CardHouse 305 `playGame` | callback `0x404cf50` sends it with state STARTING (1) and a card list. The handler picks a second callback that sends nothing in modes 40 and 86 (friend and private matches) or when an ID check against the signed-in user fails; the first callback also skips modes 74 to 79 (short sessions). The only place found that creates it | confirmed; that the ID check passes in a solo Squad Battles match is likely |
| End | HutGameModes 9 `matchRegisterFinish` | handler `0x40d6a80` reads game type, total time, both teams' results and score, and each skater's and goalie's statistics; `0x404dc90` builds the request | confirmed |
| End, same handler | CardHouse 406 `changePlayers` | command object created there | confirmed |
| Rewards | CardHouse 1101 `getGameRewards` | job `ut:match:reward:get` | confirmed |
| Squad Battles result screen | CardHouse 4004 `getSquadBattlesMatchInfo` | job `ut:squad-battles:post-match:details:get` | confirmed |

The requests (types matched by name, likely):
- `MatchRegisterStartRequest`: `userId`, `gameId`, `gameMode`, `difficulty`,
  `periodLength`, `isUserHome`, `seasonId`, `eventId`, `tournamentId`, `points`,
  `cardList`, `lineupType`, `synergies`, `gameSettings`, `clientType`. It has **no
  opponent field**. The reply (`MatchRegisterStartResponse`) holds one `id`.
- `MatchRegisterFinishRequest`: `userId`, `gameId`, `state` (START 0, NOTFINISHED 1,
  FINISHED_OK 2, NOTFINISHED_IGNORE 3), `gameTime`, `players`. It has **no score
  field**; the code reads goals and goals against per player.

A general end-of-game report probably also exists for HUT (likely, not traced):
`NHLHUTReportBase` report types hold `gameDiffLevel`, `gamePeriodLength`, `eventId`,
`seasonId`, `opponentPlayerId` and both card lists; GameReporting has command 2
`submitOfflineGameReport`; the short-session post-match request takes a
`gameReportingId`. Whether the game sends it after an offline HUT match, and which of
the two reports a server should score from, is unknown.

### 5. Difficulty (U8)
Fields exist (confirmed):

| Where | Field |
|---|---|
| `SquadBattlesOpponent` | `difficulty`, `teamDifficulty` |
| `GetSquadBattlesUserStateResponse` | `lastDifficulty` |
| `GetSquadBattlesMatchInfoResponse` | `difficultyModifier` |
| `MatchRegisterStartRequest` | `difficulty` (game to server) |
| `HutGameModes::GameSettings` (in challenges and short-session events) | `skillLevel`, with period, rule and start-score settings |

`GameDifficulty` values: ROOKIE 0, SEMIPRO 1, PRO 2, ALLSTAR 3, SUPERSTAR 4.
In Squad Battles the chosen-opponent handler takes `Difficulty` from the screen, so the
player probably picks it there (likely). The match setup also reads a settings list with
an `IsLocked` flag (confirmed at `0x40d4dd0`). Whether the server can force the
difficulty of a Squad Battles match is **unknown**. For challenges and events, where the
server sends `GameSettings`, it is likely.

### 6. Opponent name and logo (U11)
Fields exist (confirmed): `SquadBattlesOpponent` `name`, `teamName`, `abbreviation`,
`teamLogo`; `SquadLoadResponse` `squadName`, `squadAbbr`, `teamLogo`, home and away
jersey ids, arena ids, `localizeTeamNameAndAbbreviation`. Logos and jerseys are numbers,
so they pick pictures the game already knows (likely). That the screens show the
server's text and logo is likely; not seen.

### 7. CPU-capable HUT modes
`HutGameModes::GameMode` values and the `PlayMode` names in `0x40d29f0` (names
confirmed). "CPU" is read from the names; none was played.

| Mode | `GameMode` | CPU |
|---|---|---|
| Squad Battles | `HUT_SQUAD_BATTLES` 72 | likely |
| Single match, team of the week (`HUT_OFFLINE`, `HUT_TEAM_OF_THE_WEEK`) | `SOLO` 32 (mapping confirmed at `0x4053560`) | likely |
| Offline seasons, solo tournament | `SOLO_SEASON` 36, `SOLO_TOURNAMENT` 33 | likely |
| Solo challenges | `HUT_SOLO_CHALLENGES` 52 | likely |
| Co-op challenges | `HUT_COOP_CHALLENGES` 53 | likely (two humans) |
| Rush and other short sessions, solo | `SS_5V5_SOLO` 74, `SS_3V3_SOLO` 75, `SS_THREES_SOLO` 76 | likely |

- Moments: no `GameMode` of that name. "Live moment" names exist (`LiveMoment` match
  parameter beside starting score, period and time left; `HutLiveMomentsIntro`), so
  Moments are probably challenges or events with a prepared starting situation (likely).
- Challenges are server-defined: `Challenge` carries `opponentTeamId`, `opponentUserId`,
  logo ids, `difficultyRating`, `gameSettings`, objectives and rewards (confirmed;
  commands 1019 and 1020).
- Solo short sessions (Rush) have their own season, draft, lineup and post-match
  commands (HutGameModes 100 to 114).

## Conclusion

| Question | Answer |
|---|---|
| Transport | **Blaze** (CardHouse, HutGameModes, Objectives): confirmed for the 97 commands read. `ut/hut` paths are analytics labels: confirmed. Web downloads of pictures or content: unknown. |
| U3: opponent lineup from the server? | **Yes, the game requests it**: CardHouse `SquadLoad` with the opponent's user and squad ID (confirmed). The reply carrying the players is likely; that a match accepts any lineup we send is unknown. |
| Match start and result requests | Start `matchRegisterStart` then `playGame`; end `matchRegisterFinish`, `changePlayers`; then rewards and Squad Battles match info: confirmed. An extra game report: likely. How the score reaches the server: unknown (per-player statistics or the report). |
| CPU-capable modes | Squad Battles, single and season play, solo challenges, solo Rush and other solo short sessions: names confirmed, CPU play likely. Moments: likely a kind of challenge. |
| U8: difficulty field | Fields exist (confirmed). Server control in Squad Battles: unknown, and the player probably chooses. |
| U11: name and logo fields | Exist (confirmed). Shown on screen: likely. |

### Recommendation on ADR-0005: amend
Keep Squad Battles as the stand-in; its main risk (opponents from game files) is mostly
removed. Amend the text to record:
1. The server supplies each opponent twice: the summary in the user state (4001) and the
   lineup through `SquadLoad` (707) for that user ID.
2. A result arrives through `matchRegisterFinish` (and perhaps a game report); the game
   then asks for points (4004). The ladder must be driven from the former, since the
   latter only reads.
3. Difficulty: probably chosen by the player. REQ-043 (server picks difficulty by
   division) may need renegotiating for this stand-in; decide after the M5 or M6 test.
4. Fallback if Squad Battles fails dynamically: solo challenges, where the server sends
   opponent and settings, ahead of other options.

## Consequences
- `docs/protocol.md` updated (section 7).
- Proposed for `docs/design.md` (not made): 3.5 and section 7, HUT transport is Blaze
  [C]; 3.6, match registration commands [C]; E9 hypothesis (opponents from the server)
  confirmed statically; E10 difficulty fields [C], effect [U]; the HTTPS listener for
  `ut/hut` in the diagram is not needed on current evidence.
- M4 and M5 need the Blaze connection first (M3): nothing found here can be served over
  plain HTTPS.
- T-036 should check how `cardDbId` and `gameDbId` relate to local player data, and
  where team logo and jersey numbers come from.
- M5 dynamic checks: opponent lineup accepted; which field is the squad ID; which report
  carries the score; whether difficulty can be locked.

## Not done
- Dynamic confirmation (M5).
- Which request and reply type each command uses was checked in code only for the
  `SquadLoad` request; the others are matched by name.
- The `matchRegisterFinish` state value chosen for each outcome was not read.
- The offline game report was not traced to its sender.
- How the screens fill `OpponentSquadId`.
- Field lists of the other HUT types (club, packs, store) beyond those named here; read
  them with the R-007 tool when M4 and M5 need them.
