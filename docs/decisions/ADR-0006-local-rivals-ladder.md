# ADR-0006: Local Rivals ladder rules and period length

Status: Accepted by the owner 2026-11-27. Traces to: REQ-031, 040, 041, 043, 050, 055.
Records the owner decisions in requirements section 2 and 2.1.

## Context

The owner chose a simple local ladder first, with a closer copy of NHL 24's real rules
as a later option (REQ-055); a period that ends after a fixed number of matches; and
an abandoned ranked match counting as a loss.

## Options considered

1. **Simple fixed ladder (this ADR).** Few rules, all in configuration, easy to test.
2. **Authentic NHL 24 rules.** The real structure (six divisions, weekly periods,
   percentile-based reward tiers, Champions qualification points) depends on a
   population of other players for percentiles and could only be partly established
   from public sources. Deferred to REQ-055.
3. **Rating-based (Elo-style) ladder.** Smooth, but unlike the mode it imitates.

For period length: calendar week, fixed match count, or on demand. The owner chose a
fixed match count.

## Decision

All values below are defaults in `config\hut.jsonc`.

**Divisions.** Six, numbered 6 (lowest, starting division) to 1 (highest), matching
the number NHL 23 and later used.

**Points per match.**

| Outcome | Points |
|---|---|
| Win (regulation, overtime or shootout) | 3 |
| Loss in overtime or shootout | 1 |
| Loss in regulation | 0 |
| Abandoned (quit or crash) | 0, counts as a regulation loss |

**Period.** A period ends when `rivals.period_matches` matches have been recorded.
Default **10**. Maximum points per period at the default: 30.

**Movement at period end** (thresholds scale with period length; shown for 10):

| Period points | Result |
|---|---|
| 20 or more | Promoted one division (stays in Division 1) |
| 9 to 19 | Stays |
| 8 or fewer | Relegated one division (stays in Division 6) |

**Rewards at period end.** Coins and packs from a table indexed by division and by
points tier (four tiers: 0-8, 9-14, 15-19, 20+). Values are placeholders until the
economy is tuned in M5 and M6.

**Opponent target bonus by division** (added to the player's strength, REQ-041):
Division 6: 0.0, 5: 0.5, 4: 1.0, 3: 1.5, 2: 2.0, 1: 2.5.

**Streak.** Consecutive wins add 0.4 each to the opponent target, capped at 5 wins. A
loss resets the streak.

**CPU difficulty by division** (REQ-043, if the server can set it): Division 6 and 5:
Pro; 4 and 3: All-Star; 2 and 1: Superstar. The names assume the game's usual levels
(Rookie, Semi-Pro, Pro, All-Star, Superstar) and are confirmed when the setting is
found.

**Why 10 matches.** No published average for weekly Rivals games was found. Reference
points: EA described a cap of 50 counted games per week (an upper bound); community
posts describe Squad Battles as about 20 games per period; a match takes about 15 to
20 minutes. Ten is about three hours of play. It is a judgment call.

**Where to change it.** `config\hut.jsonc`, key `rivals.period_matches`. The key
carries this comment:

```jsonc
// Matches per Rivals period. Decision record: docs/requirements.md section 2.1
// and docs/decisions/ADR-0006-local-rivals-ladder.md. Promotion and relegation
// thresholds below are fractions of the period maximum, so they follow this value.
"period_matches": 10
```

## Consequences

- Thresholds are stored as fractions of the period maximum (promotion at two thirds,
  relegation at or below 0.27), so changing the period length needs no other edit.
- Changing `period_matches` in the middle of a period takes effect at once: if the new
  value is at or below the matches already played, the period closes on the next
  recorded match.
- Voiding an abandoned match (REQ-023) reverses its points, streak effect and period
  count; if the period had already closed because of it, the void is refused with an
  explanation.
- The ladder is independent of the wire format, so it can be built and tested before
  the game can reach it.
