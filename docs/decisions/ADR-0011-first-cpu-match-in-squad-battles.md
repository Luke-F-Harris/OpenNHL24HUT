# ADR-0011: The first CPU match is proven in Squad Battles

Status: Accepted by the owner 2026-12-03. Amends ADR-0009 (the order of work and where
the M5 gate is proven; its decision that local Rivals runs from the Rivals screen
stands). Traces to: REQ-030, 031, 041, 050, 054. Unknowns: U3, U7, U9.

## Context

T-107 (R-036) took both mode tiles of the hub, Squad Battles and Rivals, as far as the
game setup, with made-up server replies. Both then ask the server to create a **game
group** (the lobby the game setup screens live in), which we cannot answer yet. No match
was started.

- Squad Battles: the opponent, its logo, rating and players are the server's up to and
  including match setup.
- Rivals: no opponent is named or asked for up to the game group. Whether our game group
  can put one on the CPU side is the least proven step (R-010).

So Rivals is neither proven nor disproven. ADR-0009 stops work only if the Rivals screen
cannot be made to start a CPU match, and that is not the finding. ADR-0009 also keeps
server support for Squad Battles a later item that does not delay Rivals.

## Options considered

1. **Prove the first match from the Rivals screen.** Keeps the order of ADR-0009, but
   adds the least proven step to a path whose shared part (game group, offline start,
   result) is itself untried.
2. **Prove it in Squad Battles first.** The shared part is proven with an opponent that
   is already the server's. Server work for Squad Battles comes earlier than planned.
3. **Stop at the finding.** Not chosen.

## Decision

1. **M5 gate and ADR-0009.** Rivals is unproven. Work continues through the game group
   investigation (T-116); the owner then decides again.
2. **Order.** The first CPU match is proven in Squad Battles, before Rivals. The M5 gate,
   "a CPU match result is saved", may be met by a Squad Battles match. Rivals stays the
   mode for local Rivals; no Rivals work is dropped.

## Consequences

- The server support for Squad Battles that the match path needs (mode screen content,
  opponents, setup replies, game group, offline start, result and reward) is built in M5.
  Anything more of Squad Battles as a mode of its own stays a later item that still needs
  a requirement and a priority from the owner.
- Squad Battles stays its own mode: its matches are not recorded as local Rivals matches
  (REQ-050).
- That the Rivals screen can start a CPU match, with or without an opponent of ours (U9),
  is still to be proven. No task for that proof has been added yet.
- REQ-054 stands: if the game group turns out to need a second user, work stops.
- Not decided here: whether a Squad Battles match counts as ranked or unranked for the
  abandoned-match rule of REQ-031. The owner is asked before that rule is closed (T-119).
- T-117 (building the game group) starts only after the owner has seen the finding of
  T-116 and decided to go on.

## Update 2026-12-04

After the finding of T-116 (R-039: the game setup screen is reached with the server's
opponent, no match started yet) the owner decided to go on with the match path and to split
T-117 into T-128 to T-131 (`docs/tasks.md`). A Squad Battles match counts as unranked for
REQ-031: the owner answered "go" to a message recommending it, having been told this would be
read as accepting it unless they said otherwise.
