# ADR-0008: Blaze codec: our own implementation, informed by MIT-licensed prior work

Status: Accepted by the owner 2026-11-29 (proposed 2026-11-27; R-012 supports it).
Traces to: REQ-003, 103, 112, 120, 150. Unknown: U2.

## Context

The server needs to frame Blaze packets and encode and decode TDF bodies. Existing
libraries (BlazeSDK, the Zamboni projects; both MIT) target Blaze generations 2 and 3
from 2009 to 2013. NHL 24 uses a much newer generation whose header and field types
are not yet known. OpenFUT20-Local contains recovered compiled code with no license
and must not be copied.

## Options considered

1. **Depend on BlazeSDK as a package.** Fast start if formats match; but it is tied to
   old generations and uses typed classes per message, which does not help when
   layouts are unknown.
2. **Write our own small codec** with a generic tagged-tree model first (decode
   anything, log everything), adding typed message classes only as layouts are
   confirmed. Study BlazeSDK, Zamboni and public protocol notes for the parts that have
   not changed between generations.
3. **Fork one of the Zamboni servers.** Brings much NHL 10 and 11 specific logic that
   does not apply.

## Decision

Option 2. Rules for using prior work:

- MIT-licensed code (BlazeSDK, Zamboni) may be read freely. If any non-trivial portion
  is adapted, the file carries the original copyright and license notice and the
  source is listed in `THIRD_PARTY.md`.
- OpenFUT20-Local and any other source without a clear license: architecture ideas
  only, no code, no copied tables.
- Nothing is assumed to carry over to NHL 24 until checked against the game.

## Consequences

- More initial work than adopting a library, but the generic decoder is exactly the
  tool the reverse-engineering phases need, and it is fully testable without the game.
- If a spike shows NHL 24's framing and TDF match a generation an existing library
  supports, this ADR can be revisited to adopt it.
