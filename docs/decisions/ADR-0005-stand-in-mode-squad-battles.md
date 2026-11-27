# ADR-0005: Stand-in mode for local Rivals: Squad Battles

Status: Proposed, provisional until the spike before M5 (2026-11-27).
Traces to: REQ-030, 031, 041, 050, 051. Unknowns: U3, U7, U11.

## Context

Approach A plays "local Rivals" inside an existing CPU mode. The stand-in must let the
server choose the opponent, start a match with the player's lineup against the CPU,
and report a result. Its menus should, if possible, show standings.

Evidence so far is names only (design evidence E9, E10, E11): the game contains
requests named `RefreshSquadBattlesOpponents`, `GetSquadBattlesMatchInfo`,
`GetSquadBattlesUserState`, `GetSquadBattlesRanks`, and types `SquadBattlesOpponent`,
`SquadBattlesGameResult`, `SquadBattlesRankInfo`, `SquadBattlesReward`.

## Options considered

1. **Squad Battles.** Built for exactly this: a list of opponent teams refreshed from
   the server, CPU matches, points, ranks and period rewards. The request names suggest
   the server supplies opponents and rank data.
2. **HUT Challenges or Moments.** CPU matches, but scenario-based with fixed opponents
   and objectives; a poor fit for a ladder.
3. **HUT Rush solo** (if it exists). Different rules and team sizes; a candidate for
   local Rush, not Rivals.
4. **An offline non-HUT mode with a custom roster.** Would not use the HUT lineup;
   rejected.

## Decision

Squad Battles is the stand-in for local Rivals, and the first candidate for local
Champions. The server answers Squad Battles requests with generated opponents and maps
the local ladder's division, points and rewards onto Squad Battles rank, points and
reward fields wherever those screens allow.

## Consequences

- If the spike shows opponents are not server-supplied, or that the game sends only an
  opponent identifier and takes the lineup from its own files, REQ-041 must be
  renegotiated (closest available pre-built opponent) or another stand-in chosen.
- Menus will say "Squad Battles". The owner has accepted stand-in names.
- Squad Battles as a mode in its own right is displaced by local Rivals unless both
  can be offered through different opponent slots; decided when the screens are known.
