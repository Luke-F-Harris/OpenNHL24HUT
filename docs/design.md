# OpenNHL24HUT: Design

Status: Approved by the owner 2026-11-27. Amended with the owner's approval 2026-11-28
after R-002 (E6, E8, sections 3.1 and 3.2), and 2026-11-29: local Rivals on the Rivals
screen (section 3.8, ADR-0009), and the findings of R-007, R-008 and R-009 (sections 0,
1, 3.4 to 3.7, 3.9 and 4), and of R-010, R-011 and R-012 (sections 3.2, 3.4, 3.6, 3.8
and 4), and of R-013 and R-014 (sections 3.3, 3.4 and 4). Amended 2026-11-30: the
findings of R-018 and R-019 (section 3.3). Amended 2026-12-03 with the owner's approval,
after the spikes R-032 and R-036 to R-038: sections 3.6, 3.8, 3.10 and 4 (ADR-0011 and
the owner's decisions of that day).
Reads with: `docs/requirements.md` (REQ and U IDs), `docs/decisions/` (ADRs).

## 0. How to read this document

Every statement about the game, the protocol or the emulator carries one of three marks:

- **[C] Confirmed**: seen directly in the emulator source, the emulator log, the game
  binary or the game files. The evidence is listed in section 1 or in the research
  finding cited. "Static" means read from the binary or files and not yet seen while the
  game runs.
- **[H] Hypothesis**: a reasoned guess, usually from names or from how older EA games
  worked. Not to be built on until a spike confirms it.
- **[U] Unknown**: no basis yet. Stays unknown until a spike establishes it.

Seeing a *name* in the binary confirms the name exists. It does not confirm what the
thing does, its message layout, or that the game uses it in the way the name suggests.

Short glossary for terms used below:

| Term | Meaning |
|---|---|
| Blaze | EA's online back end. The game holds one long-lived connection to a Blaze server and sends numbered requests grouped into "components" (Authentication, GameManager, CardHouse, and so on). |
| Redirector | A small EA service the game asks first: "where is the Blaze server for this game?" Our redirector answers "on this PC". |
| TDF | The binary encoding Blaze uses for message bodies: tagged fields of a few basic types. |
| ProtoSSL | EA's own TLS (encryption) code, compiled into the game. It does not use the console's TLS library. |
| DirtySDK | EA's networking library that contains ProtoSSL. |
| NP | Sony's PlayStation Network client libraries on the console. The emulator re-implements them. |
| shadNet | The emulator project's own replacement for PSN, a public server at srv.shadps4.net. We do not use it. |
| Spike | A time-boxed investigation whose output is a written finding, not product code. |
| Stand-in mode | An existing CPU mode in the game whose menus we reuse to play a local version of an online mode (not used for Rivals, ADR-0009). |

## 1. Evidence gathered so far

All read-only. Collected 2026-11-27; E15 to E19 added 2026-11-29.

| # | Finding | Source | Mark |
|---|---|---|---|
| E1 | The game runs as app version 01.60. The 1.60 binary is `game-UPDATE\eboot.bin` (188,338,041 bytes); `game\eboot.bin` is the 1.00 binary. | `user\log\shad_log.txt`, folder listing | C |
| E2 | The emulator reports the user as signed out unless shadNet is enabled and its client is authenticated. Authorization-code and ticket requests return "signed out" in the same case. | nhl24pc `src/core/libraries/np/np_manager.cpp`, `np_auth.cpp`, `np_handler.cpp` | C |
| E3 | The installed config has `connected_to_network: false` and `shad_net_enabled: false`, with shadNet pointed at `srv.shadps4.net`. | `user\config.json` | C |
| E4 | The emulator resolves host names with the Windows resolver (`getaddrinfo`), and game sockets are real Windows sockets. There is no host redirect table. | nhl24pc `src/core/libraries/net/net_resolver.cpp`, `net_util.cpp` | C |
| E5 | The emulator applies byte patches to the game in memory from `user\patches\nhl24.xml`, with separate entries per app version. The fork already ships one patch for 1.00 and 1.60. | nhl24pc `game_patches/nhl24.xml` | C |
| E6 | The emulator performs console HTTP requests with its own bundled client, which looks up host names itself, not through the resolver of E4. It turns certificate verification off when the game disables it or has loaded its own certificate authorities. This covers only traffic sent through the console HTTP functions (see E8). | nhl24pc `src/core/libraries/network/http.cpp`; R-002 section 4 | C |
| E7 | The 1.60 binary contains the redirector host `spring18.gosredirector.ea.com` and test variants, plus many other EA hosts (gRPC gateways, `signin.ea.com`, telemetry `pin-*`, `gosca.ea.com`). | string scan of `game-UPDATE\eboot.bin` | C (names only) |
| E8 | The binary contains DirtySDK and ProtoSSL strings. In this build DirtySDK's web request module (ProtoHttp) runs on the console's `sceHttp` and `sceHttps` functions, so not all encrypted traffic uses ProtoSSL. | string scan; R-002 sections 2 and 5 | C (strings: names only; ProtoHttp: code) |
| E9 | The binary contains Squad Battles request names: `RefreshSquadBattlesOpponents`, `GetSquadBattlesMatchInfo`, `GetSquadBattlesUserState`, `GetSquadBattlesSeasonsState`, `GetSquadBattlesRanks`, `ReplaySquadBattlesOpponent`, and types `SquadBattlesOpponent`, `SquadBattlesGameResult`, `SquadBattlesRankInfo`, `SquadBattlesReward`. | string scan | C (names only) |
| E10 | The `HutGameModes` namespace contains `GameDifficulty`, `GameSettings`, `GetGameSettingsForEvent`, many `GameRule*` types, and a family of "SS" requests (`StartSSDraft`, `CreateSSEventLineup`, `GetSSPostMatchInfo`, `ShortSessionGameResult`). | string scan | C (names only) |
| E11 | The binary contains `HutRushSoloGameHistoryView` beside `HutRushOnlineGameHistoryView`, and `HutRivalGameHistoryView`, `HutSquadBattlesGameHistoryView`. | string scan | C (names only) |
| E12 | nhl24pc builds on Windows with Visual Studio 2022 (C++ workload plus Clang) or LLVM 19, CMake and Ninja. The repo has a `tests/` folder and a CI workflow. | nhl24pc `documents/building-windows.md` | C |
| E13 | .NET SDK 10.0.302 is installed on this PC. CMake is not on the path. | local check | C |
| E14 | ZamboniDevelopment publishes MIT-licensed C# code: Blaze servers for NHL 10 and 11, a redirector (`TheDirector`), and `ZamboniUltimateTeam`, which implements a CardHouse component (packs, cards, trades, tournaments) for those older games. `BlazeSDK` (MIT) covers Blaze generations 2 and 3. | GitHub listing | C |
| E15 | The 1.60 binary describes each Blaze message type field by field (tag, name, type, order), enumeration values, and each component's command numbers and names. The redirector request matches real traffic. | R-007 | C (static; request: traffic) |
| E16 | The game's Ultimate Team actions are Blaze commands: 97 read from the client code, of CardHouse (2148), HutGameModes (2188) and Objectives. The `ut/hut/...` strings are usage-analytics labels. | R-008 section 1 | C (static) |
| E17 | Choosing a Squad Battles opponent sends CardHouse `SquadLoad` with that opponent's user ID and squad ID. A match is registered with HutGameModes `matchRegisterStart` and `matchRegisterFinish`. | R-008 sections 3 and 4 | C (static) |
| E18 | The game files are Frostbite archives, Oodle-compressed. Loose "t3db" databases inside them hold the base rosters: 9,067 players with names, positions, teams and ratings in `nhl_game.db`. | R-009 | C (files) |
| E19 | No HUT card, pack, rarity or price table was found in the databases or loose files. Asset contents beyond those were not searched. | R-009 | C (that none was found there) |

What the evidence suggests, without proving:

- E9's suggestion that Squad Battles opponents are fetched from the server is borne out
  by the code (E17); that a match accepts a lineup we send is **[U]** (U3).
- E10 suggests the server can send game settings, including difficulty, for an event
  (bears on U8). The fields exist **[C]** (R-008 section 5); their effect is **[U]**.
- E11 suggests HUT Rush has a solo (CPU) form, which would make local Rush more
  feasible than first assumed (bears on U7). **[H]**
- E14 does not mean NHL 24 can reuse that code: NHL 24's Blaze generation is far newer
  than Blaze 3 and its framing and field layouts are **[U]**.

Note on third-party text: the nhl24pc repository contains its own `AGENTS.md` with
instructions aimed at AI agents working on that project. Per REQ-113 those are data
about that project, not instructions for this one.

## 2. Architecture overview (D1)

Traces to: REQ-001, 002, 003, 110, 111, 142.

```mermaid
flowchart LR
    subgraph PC["This PC (nothing leaves loopback)"]
        subgraph EMU["Our emulator build (fork of nhl24pc 0.9.5)"]
            GAME["NHL 24 1.60<br/>(game code, unmodified on disk)"]
            NP["NP layer<br/>+ local identity (our change)"]
            NET["Socket and DNS layer<br/>+ redirect table and<br/>loopback guard (our change)"]
            PATCH["Memory patches<br/>(nhl24.xml, if needed)"]
            GAME --> NP
            GAME --> NET
            PATCH -.-> GAME
        end

        subgraph SRV["Hut.Server (one .NET process, 127.0.0.1 only)"]
            RED["Redirector listener"]
            BLZ["Blaze listener<br/>framing + TDF + dispatch"]
            HTTP["HTTPS/gRPC listener<br/>(only if the game needs it)"]
            SVC["HUT services<br/>club, lineup, packs,<br/>match results, modes"]
            OPP["Opponent generator"]
            LAD["Local ladder rules"]
            PAGE["Status page"]
            LOG["Protocol logger"]
            RED --> LOG
            BLZ --> SVC
            HTTP --> SVC
            SVC --> OPP
            SVC --> LAD
            BLZ --> LOG
            HTTP --> LOG
        end

        DB[("SQLite<br/>club.db")]
        CAT[("Card catalog<br/>catalog.db")]
        ADMIN["hut-admin CLI"]
        EXT["hut-extract tool"]
        FILES["Installed game folder<br/>(read-only)"]
        FW["Windows firewall rule<br/>(second layer)"]

        NET -- "all game traffic" --> RED
        NET --> BLZ
        NET --> HTTP
        SVC --> DB
        OPP --> CAT
        ADMIN --> DB
        PAGE --> DB
        EXT --> CAT
        FILES -.-> EXT
        FILES -.-> EMU
        FW -. "blocks non-loopback" .- EMU
    end
    EA["EA / PSN / shadNet servers"]
    NET -. "never" .-x EA
```

In words: the game runs unmodified on disk inside our own build of the emulator. Our
emulator changes do two jobs: tell the game a user is signed in, and send every network
connection to 127.0.0.1 (or refuse it). One local server process answers the redirector
question, speaks Blaze, and serves any HTTPS calls the game turns out to need. HUT
logic sits behind those listeners and stores everything in SQLite. A firewall rule is
an independent second barrier.

## 3. Components

### 3.1 Emulator changes (D2)

Traces to: REQ-001, 002, 100, 111, 142. Unknowns: U1, U6, U10. Decisions: ADR-0003,
ADR-0004, ADR-0007.

Base: nhl24pc tag for 0.9.5, built from source into a project-owned folder (ADR-0007).
Planned changes, each as small as possible and kept as our own commits:

| Change | Purpose | Mark |
|---|---|---|
| **Local identity**: a config switch that makes the NP layer report a signed-in user with a fixed local online ID and account ID, and answer authorization-code and ticket requests with locally generated placeholder values, without shadNet. | REQ-001 | Mechanism location is [C] (E2). Whether the game accepts placeholder values is [U] (U1). |
| **Redirect table**: a config list mapping host-name patterns to 127.0.0.1, applied before Windows is asked, both in the emulator's resolver and in its HTTP client. | REQ-002 | Locations are [C] (E4, E6). |
| **Loopback guard**: with the switch on, any `connect` or `sendto` to a non-loopback address is refused and logged, and any unlisted host name resolves to failure. | REQ-111 | Location is [C] (E4). |
| **Connection log**: one log line per resolve and per connect attempt (host, address, port, allowed or refused). | REQ-111, 120 | [C] feasible. |
| **Game patches** in our own `nhl24.xml` entries for 1.60, only if spikes show the game must be patched (for example ProtoSSL certificate checks on connections that do not use the console HTTP functions). | REQ-002 | [H]; U6 decides. |

The emulator build keeps its own `user\` folder (config, saves, patches, logs). It
reads the game from the installed folder. Whether the emulator ever writes into the
game folder is **[H] no**; a spike verifies this with a before-and-after file listing
(sizes and timestamps), and REQ-100 fails if anything changed.

shadNet stays disabled. The redirect table also maps the shadNet host to failure so a
config mistake cannot reach it.

### 3.2 Redirection, TLS and isolation (D3)

Traces to: REQ-002, 110, 111, 114, 141. Unknowns: U6. Decision: ADR-0004.

Layers, in order of preference:

1. **Emulator redirect table and loopback guard** (section 3.1). Primary layer.
2. **Windows firewall rules** blocking all traffic, outbound and inbound, between our
   emulator executable and any non-loopback address. Independent second layer; added by
   the start script, removed by the stop script. The desktop launcher leaves them in
   place between sessions (ADR-0004).
3. **Hosts-file entries**: fallback only, used if layer 1 turns out not to cover some
   path. Not planned.

TLS:

- **[C]** DirtySDK's ProtoHttp uses the console HTTP functions (E8). The redirector
  request goes this way, as HTTPS to port 42230 (R-004). The emulator's HTTP client
  makes the TLS connection and, with its verification bypass (E6), accepts our
  certificate without a game patch: no certificate check is enforced on this connection
  (R-005, 2026-11-28).
- **[H]** The gRPC services are encrypted by ProtoSSL inside the game, over ordinary
  sockets. Where ProtoSSL is used, the bypass of E6 is not involved, and ProtoSSL will
  check our server's certificate against certificate authorities built into the game.
- **[C]** (static, R-011) The redirector reply's `secure` flag decides how the Blaze
  connection is carried: off, plain bytes over the console socket functions; on, TLS by
  the game's own code, which checks the certificate. We send it off, so no emulator
  change or patch is expected for this connection (**[H]** until the game connects).
- **[U]** Whether a ProtoSSL check, if one is in the way, can be satisfied without
  patching. Options, to be decided by spike: (a) the game connects without TLS to some
  endpoints; (b) a memory patch disables or relaxes the check; (c) a memory patch
  replaces the built-in authority with ours. Option (b) or (c) would go in our
  `nhl24.xml`.
- A local certificate authority and server certificate are generated at setup, stored
  under `.local\certs\` (never committed, REQ-112). Installing the authority into the
  Windows store is needed only if a tool, not the game, must trust the server; not
  planned.
- **[U]** TLS versions and cipher suites offered by the emulator's HTTP client and by
  ProtoSSL, and whether .NET's TLS stack on Windows 11 accepts them.

Verification of isolation (REQ-111): after each session, `scripts\net-report.ps1`
reads the emulator connection log and lists every destination; any non-loopback
attempt is a failure even though it was refused, and names a host to add to the
redirect table (with an empty address if it should stay unreachable). The one accepted
attempt is the refused router search to 239.255.255.250 port 1900 (REQ-111, amended
2026-11-28).

### 3.3 Sign-in and authentication stubs (D4)

Traces to: REQ-001, 003. Unknowns: U1, U2. Decision: ADR-0003.

- **[C]** The game calls the console's NP libraries for sign-in state and, per the
  earlier log, PSN WebApi commerce and entitlement endpoints.
- **[C]** (R-014) The game takes an NP authorization code, asks the redirector, connects
  to Blaze and sends Util `ping`, `preAuth` and `fetchClientConfig`. Leaving the title
  screen then starts EA's account and online SDK. With those replies empty, the SDK
  reports a missing client id, client secret and redirect URL, and no login request is
  sent.
- **[C]** (R-017, R-018) The SDK takes settings from the `preAuth` reply and its
  configuration: with our values it uses our client id and redirect URL.
- **[C]** (R-018) The EA account step follows the first Blaze exchange. Its request is the
  gRPC call `AuthService::GetAuthForPs4Client` to `accounts.grpc.ea.com`. It fails while
  that name is unreachable, and no login request follows. `GetAuthForPs4BlazeServer`,
  which the binary also names, was not seen.
- **[C]** (R-019, read in the code) The reply type is `GetAuthResponse`; a successful call
  with a non-empty `code` is taken as success. The connection is HTTP/2 over the game's
  own TLS code, which checks the server's certificate.
- **[C]** (R-021) The SDK then asks `TokenService::GrantTokenByAuthorizationCode`. A new
  token only has to have the shape the game reads; its signature is checked only on a
  stored or kept token after a failed request. A token made on this PC without a
  signature is accepted.
- **[C]** (R-021 "Follow-up") With those two replies the game sends the Blaze login,
  Authentication `login`, carrying the access token. The step therefore needs a server on
  this PC. Its certificate authority reaches the game in the redirector reply's
  `certificateList` (R-019); the listener is that of ADR-0010.
- **[H]** (R-021) The game also holds a web sign-in (`nucleusConnect`, `/connect/auth`)
  that ends in a login code. It was not used on this path, and we do not answer it.
- **[U]** The Blaze login reply and what the game asks after it.
- **[C]** (static, R-024) After the Blaze login the game's EA Sports sign-in is an HTTP
  request to the address in the `CTS_AUTH_SERVER` setting. The redirector listener
  (port 42230) also answers it, with local placeholder values (owner approved,
  2026-11-30).

Design: each step the game actually performs gets the smallest stub that makes the
game proceed. PSN WebApi calls are answered inside the emulator's NP layer or by the
local HTTPS listener, whichever the spike shows they reach. No real PSN or EA
credential is ever involved; all tokens are locally generated placeholders.

### 3.4 Blaze server core (D5)

Traces to: REQ-003, 103, 120, 150. Unknowns: U2. Decisions: ADR-0001, ADR-0008.

Project `Hut.Blaze`, pure library, no game logic:

- **Frame codec**: reads and writes the packet header and body boundaries. The
  header is 16 bytes, then a metadata block, then the body **[C]** (R-012 section 1;
  the header seen on a connection, R-013; no metadata block seen yet); it is not the
  header of the older generations.
- **TDF codec**: generic encode and decode to a tree of tagged values, so that any
  message can be logged and replayed before its meaning is known. The byte form of
  each value kind is **[C]** (static, R-012 section 2; numbers, text and nested
  messages seen on a connection, R-014); the contents of variable and generic values
  are **[H]**.
- **Dispatcher**: routes (component, command) to a handler. An unregistered pair goes
  to the fallback handler, which logs the full decoded request marked UNHANDLED and
  returns a configurable default (error code or empty success) per component.
- **Notifications**: server-initiated messages; needed if the game waits for them
  after login **[H]**.
- **Redirector**: answers the server-lookup request with 127.0.0.1 and our Blaze port.
  Request layout **[C]**. The reply is `ServerInstanceInfo` as XML; what the game
  reads from it is **[C]** (static, R-011); that the game accepts ours is **[H]**. The
  game reaches the redirector on port 42230 **[C]** (R-004).

Message layouts, enumeration values and component and command numbers can be read from
the binary **[C]** (E15, static). Which types a command takes and returns is inferred
from names **[H]**. How values are written as bytes on the Blaze connection is **[C]**
(R-012; partly seen on a connection, R-014). What is learned is recorded in `docs/protocol.md`.

### 3.5 HUT services (D6)

Traces to: REQ-010, 011, 012, 013, 020, 021, 022, 024, 025, 114. Unknowns: U2, U4.

Project `Hut.Core` holds the rules, which do no input or output of their own, so they
are testable without the game. (The project also holds config loading and the protocol
log, its only file access.) Handlers in `Hut.Server` translate messages to these
calls:

| Service | Responsibility | REQ |
|---|---|---|
| ClubService | create starter club, load club, name and settings | 010, 011 |
| CollectionService | list owned cards, card state | 012 |
| LineupService | validate and save lineups | 013 |
| WalletService | coins, every change as a ledger entry | 020, 021, 022, 114 |
| PackService | pack catalog, purchase, open | 021 |
| QuickSellService | sell card for configured value | 022 |
| ObjectiveService | later | 024 |
| AuctionStub | always empty or unavailable | 025 |

Starter club (owner, 2026-12-01): at least a full lineup of 20 players (12 forwards,
6 defense, 2 goalies), 10 of them shown in the starter pack, since that screen assumes
10 cards (R-029; the split is **[U]** until tried). Starting coins, card grades and the
card rating formula are placeholder values in `config\`, adjusted later.

Starter squad rules (T-099, `Hut.Core\Starter`, settings in `config\hut.jsonc` section
`starter_club`, all placeholders): from a list of catalog players `StarterSquad.Choose`
takes 4 C, 4 LW, 4 RW, 3 LD, 3 RD and 2 G, and marks 2 C, 2 LW, 2 RW, 2 LD, 1 RD and 1 G
for the pack. Eligible: team number 0 to 31 (the 32 NHL clubs; 32 to 35 are all-star teams,
36 and up other leagues, 500 and up unrostered, -1 none), portrait present, overall 70 to
79 (a modest club, not stars), a last name, and every attribute the rating formula reads.
Seed 1 makes the choice deterministic. The five card ratings (skating, shooting, hands,
checking, defense) are a weighted average of `skill_*` attributes, rounded and held to 0 to
99: skaters skate, shoot, puck, physical, defense; goalies, whose labels are unknown (R-029),
use a plain placeholder from their own `skill_athletics`, `skill_control` and `skill_reflex`.

- **[C]** HUT data travels as Blaze commands of CardHouse, HutGameModes and Objectives
  (E16, static). The `ut/hut/...` strings are analytics labels, so HUT needs no HTTPS
  listener on current evidence. Whether pictures or other content are downloaded over
  the web is **[U]**.
- **[C]** HUT message layouts can be read from the binary (E15). Which of them each
  command uses, which fields the game requires and what values mean are **[U]** until
  tried.

### 3.6 Match flow and results (D7)

Traces to: REQ-030, 031, 054. Unknowns: U2, U5, U7.

- **[C]** (static, E17) The game registers a match with HutGameModes
  `matchRegisterStart`, then sends CardHouse `playGame`; at the end it sends
  `matchRegisterFinish` and `changePlayers`, then asks for rewards. The start request
  has no opponent field and the finish request no score field (R-008 section 4).
- **[H]** The opponent is loaded with `SquadLoad` before the match. Shown for Squad
  Battles; for Rivals see section 3.8 (R-010).
- **[U]** Whether a CPU match also creates a Blaze game session (GameManager), whether a
  GameReporting offline report follows, and which message the score should be taken
  from.

The way from the hub to a match (amended 2026-12-03, R-036):

- **[C]** (run) From both the Squad Battles and the Rivals tile, with made-up replies,
  the game gets as far as the game setup and then sends GameManager `createGameTemplate`:
  it asks for a **game group**, the one-user lobby the setup screens live in. Our decoder
  cannot yet read that request. No match has been started.
- **[H]** The server must also act as the GameManager for that one-player group, with
  server notifications that describe it. What the game accepts there, and what follows,
  is **[U]**. If it needs a second user, work stops (REQ-054).
- **[H]** (static, R-010) After the group come the setup screen, `setTeamInfo` and
  `getMatchmakingGameType`, where the answer `PLAY_LOCAL_GAME` starts an offline match.
- The first CPU match is proven in Squad Battles (ADR-0011). A Squad Battles match counts
  as unranked for REQ-031: left without a report, it records no result (owner, 2026-12-04).
- The `preAuth` configuration sends `ONBOARDING_SETTINGS_ENABLED_HUT` with the value `0`
  (owner, 2026-12-03). **[C]** (static, R-032) The game reads it at gameplay setup, from
  the pause menu and after the match; `0` keeps the ordinary setting context and hides
  the visual helpers button. Not yet seen in a run.

Result handling rules, independent of the wire format:

- A match record is created when the match is issued (state `started`) with a
  server-generated match ID.
- A result report moves it to `finished`. A repeated report for the same match ID
  changes nothing (REQ-031, exactly once).
- When a new match is issued or a new session logs in while a ranked match is still
  `started`, that match becomes `abandoned` and counts as a loss with no reward.
  `hut-admin void-match <id>` reverses it (REQ-023).
- Matchmaking and peer-to-peer requests get a defined failure (REQ-054).

Reporting as found and built (amended 2026-12-05, R-040, T-119; owner approved):

- **[C]** (run, R-040) For Squad Battles the score comes from the offline game report
  (GameReporting 28/2): both scores and the overtime and shootout flags. This replaces the
  open question above for that mode. Rivals reports are **[U]**.
- The report holds no match number. It is recorded only into the one open match; a repeated
  report is recognised by identical content (`report_hash`) or by no match being open, and
  changes nothing.
- An unranked match left without a result is removed when the next match starts, and its
  number is never given again. Until then it stays open, so a late report can still be
  recorded. A ranked one becomes `abandoned`, as above.

### 3.7 Opponent generator (D8)

Traces to: REQ-040, 041, 042, 043. Unknowns: U3, U4, U8, U11.

Pure functions in `Hut.Core`, fully testable without the game.

**Team strength** (REQ-040): weighted mean of card overall ratings over the active
lineup. Default weights, all in `config\hut.jsonc` under `strength.weights`:

| Slot group | Players | Weight each |
|---|---|---|
| Forward line 1 | 3 | 1.5 |
| Forward line 2 | 3 | 1.2 |
| Forward line 3 | 3 | 1.0 |
| Forward line 4 | 3 | 0.8 |
| Defense pair 1 | 2 | 1.5 |
| Defense pair 2 | 2 | 1.1 |
| Defense pair 3 | 2 | 0.9 |
| Starting goalie | 1 | 3.0 |
| Backup goalie | 1 | 0.3 |

The lineup shape (four lines, three pairs, two goalies) is **[H]** from how HUT has
worked in earlier years; the real slot list is recovered with the lineup format.

**Target** (REQ-041): `target = strength + uniform(-band, +band) + division_bonus[division]
+ min(streak, streak_cap) * streak_step`. Defaults: band 2.0, streak step 0.4, cap 5,
division bonus from 0.0 (lowest division) to 2.5 (highest). All configurable.

**Lineup build** (REQ-041, 042):

1. Seeded random generator; the seed is stored with the match so a team can be rebuilt.
2. For each slot group, draw a desired rating around the target (top lines above,
   depth below, mirroring the weights).
3. Fill slots from the catalog by position and rating window, never repeating a player.
4. Chemistry pass: with a configurable probability, prefer candidates sharing team or
   nationality with players already placed. The real chemistry rules are **[U]**; this
   is a look-alike until they are known.
5. Repair pass: swap single cards up or down until weighted strength is within 1.0 of
   the target, or stop after a bounded number of swaps and log the miss.
6. Name and logo: pick from a local list (REQ-042). Fields for a server-supplied name
   and logo exist **[C]** (R-008 section 6); that the screens show them is **[H]** (U11).

**Difficulty** (REQ-043): a division-to-difficulty table in config. Difficulty fields
exist **[C]** (R-008 section 5). Whether the server can set it is **[H]** for events that
send game settings and **[U]** otherwise; in Squad Battles the player probably chooses.

The game asks the server for an opponent's lineup (E17), so U3 looks favorable. If a
match will not take a server-supplied lineup, the fallback is to choose the closest
pre-built opponent the game offers, and REQ-041's "random lineup" criterion is
renegotiated with the owner.

### 3.8 Local modes (D9)

Traces to: REQ-050, 051, 052, 055. Unknowns: U3, U7, U9. Decisions: ADR-0006,
ADR-0009, ADR-0012.

- **Local Rivals** is played from the game's Rivals screen against the CPU (ADR-0009).
  **[H]** how (R-010): server replies alone. GameSetup `getOnlineGameSetupConfig`
  offers only play against the CPU, `getMatchmakingGameType` answers with
  `PLAY_LOCAL_GAME`, the setup data names a generated opponent for the CPU side, and
  the Rivals user state carries the match settings. The server also has to act as the
  GameManager for a one-player game group (R-036, section 3.6). That the game loads our
  CPU team is the least proven step: **[C]** (run, R-036) Rivals asks for no opponent up
  to the game group; whether the group can put one on the CPU side is **[U]**. Rivals is
  unproven, and no match has started from it. The server applies the ladder rules of
  ADR-0006 to each result.
- **[C]** Rivals has its own server commands for divisions, tiers, user state,
  post-match information and rewards (R-008). **[H]** Filling their replies with the
  local ladder's values shows our standings in the game's menus (owner preference); the
  status page shows the same data regardless.
- **Squad Battles** stays its own mode. The first CPU match is proven there (ADR-0011),
  so the server support that path needs is built in M5; the rest of the mode is a later
  item. **[C]** (run, R-036) The opponents the server lists, with name, logo, rating and
  players, are shown by the game up to match setup. That a match against them starts is
  **[H]**.
- **Local Champions** (ADR-0012) is a CPU run. Winning `champions.qualify_wins`
  (default 3) Squad Battles matches opens a run of `champions.run_matches` (default 5)
  matches, with no time limit. A quit or crashed match counts as a loss. When the last
  match is recorded the server pays coins and packs once, by number of wins. Opponents
  are generated from the player's strength (section 3.7). A match is started by the
  method of ADR-0009, with no new patch. **[U]** which Champions screens the game
  shows and whether a match can start from them (T-172, T-174, T-175).
- **Local Rush**: E10 and E11 hint at a solo form. Designed after a spike.

**[C]** (run, R-040; added 2026-12-05) For a Squad Battles match the score comes from the
offline game report; U7 is answered for that mode (section 3.6).

Period length: `rivals.period_matches` in `config\hut.jsonc`, default 10 (requirements
section 2.1, ADR-0006).

### 3.9 Data extraction (D10)

Traces to: REQ-014, 112. Unknowns: U4.

Tool `hut-extract`: reads the installed game folder (read-only) and writes
`<local data folder>\data\catalog.db` (next to `club.db`, ADR-0002; amended 2026-12-01,
T-098: this said `.local\catalog\catalog.db`), which is never committed. The server
only reads it. The tool writes a temporary file and replaces `catalog.db` when it is
complete, so a failed run keeps the old catalog; a second run gives the same rows.
Format version 2 (a `meta` row `schema_version` lets later code detect a change; the
server, `hut-admin` and `hut-extract check` refuse another version; version 2 added the
jersey data of R-043, T-136: `player.jersey_number`, from the roster's `jersey` column and
empty when a player has none, and `stock_jersey(team_id, jersey_index, is_default,
is_light, style, variant)` from `stockteamjerseys`):
`player(game_id, art_id, first_name, last_name, position, team, overall, has_portrait,
jersey_number)` for every player of the roster database, unfiltered; `player_attribute(game_id, name,
value)` with one row per `skill_*` and `c_*` rating column; `team(team_id, name,
abbreviation, league, team_type)` from `exhibitionteams` (`team_id` is its `index`
field). `team` is the raw team number (-1 none); which players become cards, and the
card number for a player without a club, are T-099 and T-100 rules.

- **[C]** The game data is in Frostbite archives under `game\Data\` with an update layer
  under `game-UPDATE\Patch\`; the data is Oodle-compressed (E18, R-009).
- **[C]** Player data is local: names, positions, teams, overall and attribute ratings,
  in the "t3db" database `gamemodes/database/t3db/nhl_game.db` (E18). Which of the
  roster databases the game itself uses in a given mode is **[U]**.
- HUT card definitions were **not found** (E19); likely they only came from the server.
  The fallback therefore applies: cards are built from the base roster, with rarity,
  prices and packs assigned by us.
- **[H]** A card takes its game number (`GMID`), picture number (`ARTI`), team (`TMID`)
  and position from the roster; the server sends the names and ratings and chooses the
  card and card definition numbers (R-029). So `catalog.db` must hold each player's
  `game_id` and picture number. Owner approved 2026-12-01; not tried in a run.
- Built in T-100: team creation reads `catalog.db` read-only (`CatalogReader` in `Hut.Data`, which opens the file with SQLite's read-only mode, so nothing can change or create it), maps the rows to the rules' player records, chooses the starter squad with the T-099 rules and saves the club through the T-093 transaction. A card's game number, picture number, names, position and overall come from the catalog row, the five ratings from the rules (the five boosts are zero), the grade from `confighut.jsonc`; a team number that is not in the catalog's `team` table (none, -1, unrostered numbers) is sent as 777, the free agent (R-029). Only the card number, the catalog (game) number and where the card came from are saved in `club.db`; the replies rebuild the cards from the catalog and the rules on each request. If `catalog.db` is missing, is of another format version or holds too few players, the creation login fails with the handler error and a log line (counts and paths, no names), no club is saved and an old one stays. The temporary player list of T-090 (owner, 2026-12-01) and its code are gone.
- Method: read the archive index, the loose-file list and the database tables with our
  own code (R-009, "Recommended extraction method").
- Unpacking needs an Oodle library the owner already has. Its path is set in
  `config\hut.jsonc`; the library is loaded where it is and never copied into the
  repository or shipped. The tool stops with a clear message if it is missing.

Values the files cannot supply (pack contents and odds, prices, quick-sell values,
reward tables) live in `config\` as our own documented files.

### 3.10 Storage and data model (D11)

Traces to: REQ-011, 020, 021, 022, 023, 031, 050, 102. Decision: ADR-0002.

Two SQLite files under `.local\data\`:

- `catalog.db`: extracted reference data, rebuilt by `hut-extract`, read-only to the server.
- `club.db`: everything the player owns or has done.

`club.db` tables (first version; columns marked * depend on unknown formats and may grow):

| Table | Key columns | Notes |
|---|---|---|
| `schema_version` | version, applied_at | forward-only migrations |
| `club` | id, name, abbreviation, created_at, coins, settings_json* | one row (id is always 1); `abbreviation` added in T-093, the team creation sends it |
| `card` | id, catalog_id, acquired_at, source, pile, state_json* | one row per owned card; `pile` is inbox or collection |
| `lineup` | id, name, is_active, updated_at, STGY*, ABTY*, AUCT*, AUGH*, AUTM* | several lineups, one active; the last five are opaque values kept per lineup, as columns here or in `kv_blob` |
| `lineup_slot` | lineup_id, slot, card_id | 75 positions per lineup; unique (lineup_id, slot); a card may repeat in a lineup; a position may be empty |
| `ledger` | id, at, kind, coins_delta, ref_type, ref_id, note | every coin change; kinds include match_reward, pack_purchase, quick_sell, admin_grant, period_reward, void |
| `pack_open` | id, at, pack_def, cards_json, ticket, opened_at | one row per bought pack; `ticket` is unique; `opened_at` is empty until the pack is opened |
| `match` | id, mode, state (started, finished, abandoned, voided), seed, opponent_json, difficulty, started_at, finished_at, score_for, score_against, outcome, report_hash | report_hash makes result recording idempotent. As built in T-119 (schema 3) it also has `ranked`, `period_length`, `home`, `overtime`, `shootout` and `reward` |
| `ladder` | mode, division, points, streak, period_no, period_matches_played | one row per mode |
| `period_history` | mode, period_no, division, points, record, rewards_json, closed_at | |
| `milestone_progress` | milestone_id, progress, state (0 in progress, 1 complete, 2 collected), updated_at, collected_at | one row per milestone a match has added to (T-165, REQ-026); the definitions stay in the config file |
| `milestone_counted` | match_id, counted_at | one row per match added to the milestones, so that none counts twice |
| `kv_blob` | scope, key, value | opaque settings the game saves and reads back, before their meaning is known |

Rules:

- Every multi-step change (buy pack, record result with reward, close period) is one
  transaction (REQ-011, 021).
- Write-ahead logging on; backup uses SQLite's online backup so it is consistent while
  the server runs (REQ-102).
- `coins` on `club` always equals the sum of `ledger`; a test and a startup check
  verify it.
- Lineups (amended 2026-12-03, R-037; not yet built, the built schema still has one
  place per card). **[C]** (run, code) A lineup save sends all lines as 75 card numbers
  in the order of the line types, in which cards repeat and 0 is an empty position; the
  game saved a lineup with an empty position without warning. The server accepts empty
  positions and rejects a save only for cards the club does not own (REQ-013). Strength
  and rating rules must cope with an empty position.
- **[U]** What the strategy values `STGY` (182 integers), the Ability activations `ABTY`
  and the audio numbers `AUCT`, `AUGH` and `AUTM` mean beyond their names. They are stored
  per lineup as received and sent back with the squad.
- The change of the lineup tables is a forward migration that keeps the saved club; a
  copy of `club.db` is taken first.
- Built in T-120 (schema 2): the five values are columns of `lineup` (`stgy`, `abty`,
  `auct`, `augh`, `autm`), each the Blaze encoding of the field as received; `lineup_slot`
  has the slots 1 to 75, an empty one with no card; the database allows one active lineup.
  Only the server migrates, at its start, after a copy to
  `backups\club-<date>-<time>Z-before-v2.db`. The old list of cards is put into lines by
  the players' positions, so the migration needs `catalog.db`; without it, or without one
  of the players, it fails and the file stays as it was. The strength of a lineup counts
  the places of the forward lines, defense pairs and goalies; an empty place does not
  count.
- Packs (amended 2026-12-03, R-038). **[C]** (run) Buying and receiving
  are two messages: the purchase answers with a pack ticket (`ENT`), and a later request
  opens that ticket. The pack's cards are drawn and stored at purchase, in one transaction
  with the coins (REQ-021); opening only reveals them and puts them in the inbox. A ticket
  opens once; the cards of an unopened pack are listed neither in the inbox nor in the
  collection. Sending a card to the collection changes its `pile`. Quick sell removes the
  card and credits its value in one transaction (REQ-022) and is refused for a card used
  by any lineup.
- Pack prices, odds and quick-sell values are our own placeholders in `config\` (owner,
  2026-12-03).
- Built in T-125 (schema 4), storage and services only, no game messages yet: `card` has
  `pile`; `pack_open` keeps the drawn cards (numbers and catalog numbers) in `cards_json`,
  and they become rows of `card`, in the inbox, when the ticket is opened; `club.last_card`
  keeps the highest card number taken, so that none is taken twice. The settings are the
  section `packs`: packs with a coin price and odds by band of overall rating, and a
  quick-sell value per band. `PackService` and `QuickSellService` are in `Hut.Data`, the
  drawing rules in `Hut.Core\Packs`, and the wallet is the one place of `ClubStore` that
  changes coins and ledger together.
- Built in T-152 (schema 5), the ladder of ADR-0006, storage and rules only; the server does
  not call it yet (T-151). `ladder` has one row per ladder (`mode` is `rivals`) with the
  division, points, streak, period number and the period's wins, losses and overtime losses
  (their sum is the matches played). `ladder_match` (new) has one row per counted match,
  keyed by the match number, so that none counts twice. `period_history` has one row per
  ended period with the division before and after, the record, the tier and the reward. The
  rules are in `Hut.Core\Rivals`, the settings in the section `rivals` of `config\hut.jsonc`,
  and `RivalsLadder.Apply` in `Hut.Data` counts one finished match in one transaction with
  the end of a period: coins as a `period_reward` ledger row, packs as unopened packs. The
  streak runs on across periods, and the reward is that of the division the period was played
  in. Voiding a match (REQ-023) is not built.
- Built in T-093: the team creation writes the club, its cards, the lineup and the starting
  coins (a `starting_coins` ledger row) in one transaction. Only one club exists: while the
  entry login still answers "no team", a new creation replaces the saved club after a
  backup copy to `.local\data\backups\club-<date>-<time>Z.db`. The lines of the squad reply
  are derived from the lineup's slots and the players' positions, not stored (until T-120:
  now they are the stored positions).

### 3.11 Admin tool and status page (D12)

Traces to: REQ-023, 050, 102, 122.

- `hut-admin` (console program): `grant coins|pack|card`, `void-match`, `backup`,
  `restore`, `reset`, `status`, `club` (prints the saved club, T-093), `unhandled` (lists unhandled messages from the log),
  `summary` (session summary).
- While the server runs, the tool sends commands to it over a loopback-only admin
  endpoint so that the game and the tool never write the database at the same time;
  when the server is stopped it opens the database directly.
- Built in T-105: `backup`, `restore <file>` and `reset`, opening the database directly
  and refusing while the server runs (the endpoint above is not built). The server holds
  `data\club.db.lock` open (shared) for as long as it runs, and the three commands need
  that file alone. A restore installs a byte-for-byte copy of the backup after checking a
  second copy (SQLite integrity check, schema version, ledger sum); a reset removes
  `club.db` after a backup.
- Status page: served by the server on a loopback port; shows division, points,
  streak, matches left in the period, recent results, coins. Read-only.

### 3.12 Logging and observability (D13)

Traces to: REQ-120, 121, 122, 111.

- Protocol log: one JSON object per line under `.local\logs\protocol\<session>.jsonl`:
  time, connection ID, direction, transport (redirector, blaze, https), component and
  command (numbers, plus names when known), message ID, handled or UNHANDLED, raw bytes
  (base64), decoded tree when decodable.
- A replay tool feeds a logged request back to the dispatcher; this is how handlers are
  tested against real captured requests without the game.
- Server log: ordinary text log, rotated per session.
- Protocol logs can contain nothing secret (all identities are local placeholders),
  but they stay out of version control because captured payloads are game-derived data.
  Small hand-written or minimized fixtures in tests are our own work and are committed.

## 4. Protocol and API contracts (D14)

Traces to: REQ-150. This table is the honest state of knowledge. `docs/protocol.md`
(created in Phase 4) is the running record that replaces it over time.

| Contract | State | To establish it |
|---|---|---|
| NP sign-in state, auth code, ticket as seen by the game | Emulator side [C]; values the game accepts [U] | Spike in M2 |
| PSN WebApi commerce and entitlement calls | Called [C]; required responses [U] | Spike in M2 |
| EA account step (gRPC or HTTPS) | Names [C]; its SDK starts after `preAuth` [C] and lacks settings [C], their source [H] (R-014); servers used and formats [U] | M3 |
| Redirector host | [C] `spring18.gosredirector.ea.com` appears in the binary | |
| Redirector port and TLS use | [C] port 42230, TLS 1.3 and 1.2 offered (R-004, R-005, 2026-11-28) | |
| Redirector certificate check | [C] not enforced in our emulator build (R-005, 2026-11-28) | |
| Redirector request and response | Request [C] (`docs/protocol.md`); response [C] static: what the game reads (R-011), acceptance [H] | Response tried in M3 |
| ProtoSSL certificate verification behavior | [U] | When a connection that uses it is seen |
| Blaze frame header | [C] 16 bytes, seen on a connection (R-013); metadata block [C] static only (R-012) | Metadata not yet seen |
| TDF encoding variant | [C] `Heat2` (R-012); numbers, text and nested messages seen on a connection (R-014), other kinds static | Other kinds as they appear |
| Component and command IDs | [C] static (R-007); Util 1, 2 and 7 seen on a connection (R-014) | Others as they appear |
| Message layouts | [C] static: readable from the binary (R-007); use per command [H] | Tried from M3 |
| Login, post-login and keep-alive sequence | First three requests and keep-alive [C] (R-014); login and post-login [U] | M3 |
| HUT transport | [C] static: Blaze (R-008) | Seen on a connection in M4 |
| Club, collection, lineup, pack messages | Command numbers and layouts [C] static; required values [U] | M4, M5 |
| Opponent lineup, match registration and result | Commands and layouts [C] static; score source [U] (R-008) | M5 |
| GameManager game group for one player | That the game asks for it [C] (run, R-036); replies and notifications [U] | M5 (T-116) |
| Game setup replies (GameSetup commands 10, 50, 100) | Layouts [C] static; that they lead to a CPU match [H] (R-010) | M5 |
| Game settings and difficulty for an event | Layouts [C] static; effect [U] | M6 |
| Admin endpoint (ours) | Defined by us in M4 | |
| Status page (ours) | Defined by us in M6 | |

No message layout is written into this design. Layouts enter `docs/protocol.md` only
with evidence.

## 5. Error handling (D15)

Traces to: REQ-003, 011, 031, 103.

| Situation | Behavior |
|---|---|
| Unknown component or command | Log UNHANDLED with full payload; reply with the component's configured default; connection stays open. |
| Frame or TDF cannot be decoded | Log raw bytes; if frame boundaries are lost, close that connection only. |
| Handler throws | Log with stack; reply with a Blaze error; roll back its transaction. |
| Invalid request (unowned card, not enough coins) | Reply with an error; change nothing. |
| Duplicate result report | Reply success; change nothing. |
| Server stops mid-change | SQLite transaction guarantees before-or-after state. |
| Database fails integrity check at start | Refuse to start; print restore instructions. |
| Listener configured for a non-loopback address | Refuse to start (REQ-110). |
| Port already in use | Refuse to start with a message naming the port. |
| Emulator refuses a non-loopback connection | Logged by the emulator; flagged by the net report. |
| Game crashes during a ranked match | Match becomes abandoned at next login; counts as a loss; can be voided. |

## 6. Testing strategy (D16)

Traces to: REQ-143, 140, 150.

| Level | What | Needs the game? |
|---|---|---|
| Unit | TDF and frame codecs (round trips, malformed input), strength formula, opponent generator properties (legal positions, no duplicates, within tolerance, same seed gives same team), ladder rules, ledger invariants, lineup validation | No |
| Integration | Server started in-process on random loopback ports with a temporary database; a test client sends framed requests; restart and persistence; atomicity by killing mid-transaction | No |
| Replay | Minimized request fixtures replayed through handlers | No |
| Script | Start and stop scripts run twice in a row; status shows nothing left applied; loopback-only bind check | No (needs admin rights for firewall parts) |
| Repository | Check that blocks game file types, large binaries and key files | No |
| Manual | Launch the game, follow written steps, compare against expected screen and named log lines | Yes; labeled "manual" in tasks |
| Spike | Written finding in `docs/research/` with reproducible evidence | Varies |

Emulator changes: the upstream project has a `tests/` folder (E12); our redirect-table
and guard logic is written as small pure functions so it can be unit-tested there.
The automated suite never opens a non-loopback socket; a test asserts this by running
with the network guard on.

## 7. Local setup, operation and release (D17)

Traces to: REQ-100, 101, 102, 140, 141, 142, 112.

Folders:

```
C:\code\OpenNHL24HUT\            this repository
  src\Hut.Blaze\                 framing, TDF, dispatch (library)
  src\Hut.Core\                  rules: club, economy, ladder, opponents (library)
  src\Hut.Data\                  SQLite access and migrations (library)
  src\Hut.Server\                listeners, handlers, status page (program)
  src\Hut.Admin\                 hut-admin (program)
  src\Hut.Extract\               hut-extract (program)
  tests\                         one test project per source project
  config\hut.jsonc               all tunable values, commented
  emulator\PIN                   emulator repository URL and exact commit to build
  scripts\                       init, build-emulator, start, stop, status, backup, net-report
  docs\                          requirements, design, decisions, research, protocol, tasks
  .local\                        NOT in git: data, logs, certs, catalog, backups, emulator build
C:\code\OpenNHL24HUT-emu\        separate private repository: our copy of nhl24pc, branch hut-local
C:\Users\lukeh\Saved Games\NHL24-PC-v0.9.2b\   installed game: read-only
```

Scripts (PowerShell):

| Script | Does |
|---|---|
| `init.ps1` | Checks tools (.NET SDK, git), restores, builds, runs lint and tests. No admin rights, no game needed. |
| `install-emu-tools.ps1` | Installs the emulator build tools with winget (Visual Studio 2022 C++ build tools with Clang, CMake, Ninja). Run once. |
| `build-emulator.ps1` | Clones or updates the emulator repository, checks out the commit in `emulator\PIN`, builds, copies the result and a fresh `user\` config into `.local\emu\`. |
| `ci.ps1` | Format check, build, tests and the repository content check. Run by `init.ps1`, by the pre-push hook and by the hosted pipeline. |
| `start.ps1` | Records current state, backs up `.local\emu\user\` saves and `club.db`, adds the firewall rules, starts the server, waits for readiness, prints how to launch the game. |
| `stop.ps1` | Stops the server, removes the firewall rules and anything else recorded, verifies removal. Safe to run at any time, including after a crash. |
| `play.ps1` | The desktop shortcut's target: `start.ps1`, the game, then `stop.ps1 -KeepFirewall`. `create-shortcut.ps1` makes the shortcut. |
| `status.ps1` | Lists what is running and which system settings are currently applied. |
| `net-report.ps1` | Lists every destination the game attempted in the last session; fails on any non-loopback one, except the refused router search (REQ-111). |

Every system change `start.ps1` makes is written to `.local\state\applied.json` before
it is made, so `stop.ps1` can undo it even after a crash (REQ-141).

Release: there is no public release. "Release" means a tagged commit at each milestone
where `init.ps1` passes and the milestone's demo was performed.

Continuous integration (owner decision 2026-11-27): the main repository is a private
GitHub repository, and a GitHub Actions workflow runs `scripts\ci.ps1` on every push.
This is free within the account's included minutes for private repositories (2,000
per month on the free plan at the time of writing; Windows runners count double; one
run is expected to take a few minutes). The workflow needs no game files, no emulator
and no secrets. If the free allowance is ever exhausted or removed, the fallback is
the same `ci.ps1` run by a git pre-push hook, which is installed in any case.

## 8. Requirement coverage

| REQ | Design section |
|---|---|
| 001 | D2, D4 |
| 002 | D2, D3 |
| 003 | D4, D5, D15 |
| 010, 011, 012, 013 | D6, D11 |
| 014 | D10 |
| 020, 021, 022 | D6, D11 |
| 023 | D7, D12 |
| 024, 025 | D6 |
| 030, 031 | D7, D11 |
| 040, 041, 042, 043 | D8 |
| 050, 051, 052, 055 | D9 |
| 054 | D7 |
| 100, 101 | D2, D17 |
| 102 | D11, D12 |
| 103 | D5, D15 |
| 110, 111 | D2, D3 |
| 112 | D3, D10, D13, D17 |
| 113 | Section 1 note; AGENTS.md in Phase 4 |
| 114 | D3, D6 |
| 120, 121, 122 | D13, D12 |
| 130, 131 | D5, D8 (budgets checked by tests in D16) |
| 140, 141, 142 | D17 |
| 143 | D16 |
| 150 | D14 |
| 151 | Phase 4 harness |

## 9. Open questions for the owner

Answered 2026-11-27: hosted CI on a private GitHub repository while it is free, with a
local pre-push run as fallback; a GitHub copy of the emulator (ADR-0007); ladder
numbers approved (ADR-0006); build tools may be installed by script.

Nothing is open. The owner confirmed on 2026-11-27 that the emulator copy is private
(no public fork), that the repository names are right, and that research notes may
live in the private repository.
