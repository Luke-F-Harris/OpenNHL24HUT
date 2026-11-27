# ADR-0003: Sign-in: a local identity mode in our emulator build

Status: Proposed, provisional until the M2 gate (2026-11-27).
Traces to: REQ-001, 003, 111. Unknown: U1.

## Context

The game asks the console's PlayStation Network (NP) libraries whether a user is
signed in. In nhl24pc those libraries answer "signed out" unless shadNet, the emulator
project's public PSN replacement, is enabled and logged in (design evidence E2, E3).
The game must see "signed in" without any outside server.

## Options considered

1. **Local identity mode in the emulator (our change).** A config switch makes the NP
   layer report a signed-in user with fixed local IDs and return locally generated
   placeholder authorization codes and tickets. No extra process.
2. **Run a shadNet-compatible server locally** and point the emulator's existing
   `shadnet_server` setting at 127.0.0.1. No emulator change for sign-in, but it means
   running and understanding a second server whose license is not stated in its
   repository, and it brings friend, matchmaking and signaling features we must then
   keep switched off.
3. **Use the public shadNet server.** Rejected: external traffic and an account,
   against REQ-111.
4. **Patch the game** to skip sign-in checks. Rejected as a first choice: many call
   sites, fragile, and the game still needs IDs and tokens from somewhere.

## Decision

Option 1. Option 2 is the fallback if the spike shows the NP surface the game needs is
much larger than expected and the existing shadNet client path already covers it.

The placeholder values are random or fixed local strings. They are never real PSN or
EA credentials and carry no meaning outside this PC.

## Consequences

- We maintain a small patch against the emulator's NP code and must re-apply it when
  moving to a newer emulator version.
- Whether the game, and later our own Blaze login handler, accept placeholder values is
  unknown U1 and is exactly what the M2 gate tests. If the game validates tickets
  locally in a way placeholders cannot satisfy, this ADR is revisited.
- The upstream project's rule against game-specific changes applies to contributions
  to upstream. Our change stays in our own build and is not submitted upstream.
