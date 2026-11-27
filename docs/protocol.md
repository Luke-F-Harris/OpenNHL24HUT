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
- Behavior: the emulator reports signed out unless shadNet is enabled and
  authenticated. How the game reacts to a signed-in state is unknown.
- Our answer: none yet (planned: T-027).
- Evidence: `docs/design.md` E2, E3.
- Last updated: 2026-11-27 (planning)

### NP: authorization code and ID token
- Status: unknown (what values the game and later steps accept)
- Evidence: emulator returns signed-out errors today, `docs/design.md` E2.
- Last updated: 2026-11-27 (planning)

### PSN WebApi: commerce and entitlement calls
- Status: unknown (the game was seen calling them; required responses unknown)
- Evidence: owner's initial log review; to be re-established in T-026 and T-029.
- Last updated: 2026-11-27 (planning)

## 2. EA account step

### AuthService::GetAuthForPs4BlazeServer and gRPC gateway hosts
- Status: unknown (names exist in the binary; whether, when and how they are used is not established)
- Evidence: owner's initial string review; `docs/design.md` E7.
- Last updated: 2026-11-27 (planning)

## 3. Redirector

### Redirector host
- Status: confirmed (name only)
- Identifiers: `spring18.gosredirector.ea.com`; test variants with `.stest`, `.sdev`,
  `.scert` also appear.
- Evidence: string scan of the 1.60 binary, `docs/design.md` E7.
- Last updated: 2026-11-27 (planning)

### Redirector port, encryption, request and response
- Status: unknown
- Last updated: 2026-11-27 (planning)

## 4. Transport security (ProtoSSL)

### Certificate verification
- Status: unknown. Inferred: the game's own TLS code verifies the server certificate
  against authorities built into the game.
- Evidence: ProtoSSL and DirtySDK strings in the binary, `docs/design.md` E8. To be
  established in T-030.
- Last updated: 2026-11-27 (planning)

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
