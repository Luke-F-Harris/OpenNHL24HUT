# Protocol record

Running record of everything learned about how NHL 24 (CUSA37933, app version 01.60)
talks to its servers, and how our local server answers. Required by REQ-150.

## Rules

- Every entry has a **status**:
  - **confirmed**: observed directly, and the evidence is cited (a research note, a
    protocol-log session and record, a test, or an address in the 1.60 binary).
  - **inferred**: reasoned from names, structure or older EA games; not yet observed.
  - **unknown**: needed, but nothing is established.
- Status only moves toward confirmed when new evidence is cited. If evidence
  contradicts an entry, correct it and say what changed and why.
- Describe formats in our own words and tables. No decompiled listings, no captured
  payload dumps beyond the few bytes needed to illustrate a field.
- A name seen in the binary confirms that the name exists, nothing more.
- Code must not rely on an entry that is not confirmed, except behind a clearly
  labeled experiment in a spike.

## Entry template

```
### <Layer>: <Message or behavior name>
- Status: confirmed | inferred | unknown
- Direction: game to server | server to game | both
- Transport: NP call | HTTPS | redirector | Blaze (component, command) | other
- Identifiers: <component and command numbers, path, port, as known>
- Layout: <table of fields: tag or name, type, meaning, status per field>
- Behavior: <when the game sends it, what it expects, what happens on error>
- Our answer: <what the local server replies, and since which task>
- Evidence: <R-00x section, protocol log session and record, test name, binary address>
- Last updated: YYYY-MM-DD (T-xxx)
```

## 1. Sign-in (console NP layer)

### NP: sign-in state
- Status: confirmed (emulator side only)
- Direction: game to emulator
- Transport: NP call
- Behavior: unchanged upstream, the emulator reports signed out unless shadNet is enabled
  and authenticated. Signed out with the network on, selecting Hockey Ultimate Team
  shows "SIGN IN REQUIRED" (confirmed, R-003). How the game reacts to a signed-in state
  is unknown.
- Our answer: with `hut_local_identity`, one local user is reported signed in with the
  configured online ID and account ID, and one state change is queued for the game's
  callback (since T-027; not yet seen with the game, T-029).
- Evidence: `docs/design.md` E2, E3; R-003; `emulator/README.md`.
- Last updated: 2026-11-28 (T-027)

### NP: authorization code and ID token
- Status: unknown (what values the game and later steps accept)
- Behavior: the game executable imports only the authorization-code request
  (`sceNpAuthGetAuthorizationCodeA`). The ID token request is imported by the shipped
  Toolkit module, whose functions the emulator currently stubs. Imports confirmed.
- Our answer: with `hut_local_identity`, a random placeholder starting `HUTLOCAL-` for
  the signed-in user (since T-028). Our own stand-in, not the real format; not yet seen
  with the game (T-029).
- Evidence: unchanged upstream, signed-out errors without shadNet, `docs/design.md` E2;
  R-002 section 1; `emulator/README.md`.
- Last updated: 2026-11-28 (T-028)

### PSN WebApi: commerce and entitlement calls
- Status: unknown (required responses). Confirmed: the game sends them even offline.
- Transport: NP call (console NP WebApi)
- Identifiers: GET `/v1/users/me/entitlements` (types `service` and `unified`) and GET
  `/v1/users/me/container/<product labels>`
- Evidence: T-013 emulator log, R-002 section 2.
- Last updated: 2026-11-28 (T-020)

## 2. EA account step

### Hosts contacted before sign-in
- Status: confirmed (names, from an observed run)
- Direction: game to server
- Transport: HTTPS for the error collectors (port 443, from the game's own messages);
  inferred for the other two
- Identifiers: `collector.errors.ea.com` (looked up repeatedly), `gcs.ea.com` (once),
  `freeform-river.data.ea.com` (repeatedly). `a-collector.errors.ea.com` is set up but
  was not looked up.
- Behavior: attempted during startup while signed out. With every lookup failing, the
  game still reaches its menus.
- Our answer: none; the names fail to resolve.
- Evidence: R-003.
- Last updated: 2026-11-28 (T-026)

### AuthService::GetAuthForPs4BlazeServer and gRPC gateway hosts
- Status: unknown (names exist in the binary; whether, when and how they are used is not established)
- Identifiers: gRPC path
  `/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4BlazeServer`; built-in default
  hosts include `gateway.grpc.ea.com` and `accounts.grpc.ea.com`, port 443. A template
  `%s/connect/auth?response_type=code` sits beside the key name `nucleusConnect`.
- Evidence: `docs/design.md` E7; R-002 sections 5 and 6.
- Last updated: 2026-11-28 (T-020)

## 3. Redirector

### Redirector host
- Status: confirmed (name only)
- Identifiers: `spring18.gosredirector.ea.com`; test variants with `.stest`, `.sdev`,
  `.scert` also appear.
- Evidence: string scan of the 1.60 binary, `docs/design.md` E7. Table of the four
  names, chosen by environment, at `0xa7c1440` (R-002 section 3).
- Last updated: 2026-11-28 (T-020)

### Redirector port and encryption
- Status: confirmed (defaults in code), not yet observed on the wire
- Direction: game to server
- Transport: redirector
- Identifiers: port 42230; secure (HTTPS) on by default. An override host can change
  both.
- Evidence: R-002 section 3; binary `0x775c250`.
- Last updated: 2026-11-28 (T-020)

### Redirector: getServerInstance request
- Status: inferred (every link is in the code; not yet observed)
- Direction: game to server
- Transport: HTTPS, through DirtySDK ProtoHttp on the console `sceHttp` functions
- Identifiers: POST `/redirector/getServerInstance`; component number 5
- Layout: unknown. Inferred: XML body; the request names a connection profile such as
  `standardSecure_v4`.
- Our answer: none yet.
- Evidence: R-002 sections 2 and 3; binary `0x7763360`, `0x775ae57`, `0xa7b7640`.
- Last updated: 2026-11-28 (T-020)

### Redirector response
- Status: unknown
- Last updated: 2026-11-27 (planning)

## 4. Transport security (ProtoSSL)

### Certificate verification
- Status: unknown. Inferred: where the game's own TLS code is used, it verifies the
  server certificate against authorities built into the game.
- Behavior: not all traffic uses it. DirtySDK's ProtoHttp runs on the console
  `sceHttp`/`sceHttps` functions (confirmed in code), and there the emulator turns
  certificate checking off once the game has loaded its own authorities (confirmed in
  emulator source; the loading call was seen in the T-013 log). Inferred: this covers
  the redirector request; the gRPC services use ProtoSSL.
- Evidence: `docs/design.md` E8; R-002 sections 2, 4 and 5. To be established in T-030.
- Last updated: 2026-11-28 (T-020)

## 5. Blaze framing and encoding

### Frame header
- Status: unknown
### TDF encoding variant
- Status: unknown. Older variants are publicly documented; applicability not checked.
### Component and command numbers
- Status: unknown. T-034 investigates whether tables can be read from the binary.

## 6. Blaze login and session

- Status: unknown.

## 7. HUT

### Transport for HUT data
- Status: unknown (Blaze CardHouse and HutGameModes components, HTTPS paths under
  `ut/hut/`, or both). Names of both kinds exist in the binary.
- Evidence: `docs/design.md` section 3.5. To be established in T-035.

### Squad Battles requests
- Status: confirmed (names only): RefreshSquadBattlesOpponents,
  GetSquadBattlesMatchInfo, GetSquadBattlesUserState, GetSquadBattlesSeasonsState,
  GetSquadBattlesRanks, ReplaySquadBattlesOpponent; types SquadBattlesOpponent,
  SquadBattlesGameResult, SquadBattlesRankInfo, SquadBattlesReward.
- Layout: unknown. Inferred: opponents and match information come from the server.
- Evidence: `docs/design.md` E9.

### HutGameModes
- Status: confirmed (names only): GameDifficulty, GameSettings,
  GetGameSettingsForEvent, GameRule* types, and "SS" requests (StartSSDraft,
  CreateSSEventLineup, GetSSPostMatchInfo, ShortSessionGameResult).
- Layout and meaning: unknown.
- Evidence: `docs/design.md` E10.

## 8. Our own interfaces

Defined by us; recorded here when they are built (admin endpoint in M4, status page in M6).
