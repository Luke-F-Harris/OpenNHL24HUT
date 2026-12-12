# ADR-0012: Local Champions rules and how a match starts

Status: Proposed 2026-12-12 (T-173). Not in force until the owner accepts it. Traces to:
REQ-031, 041, 043, 051, 054. Unknowns: U3, U7.

## Context

REQ-051 asks for a run of a fixed number of matches against the CPU, opened by a local
qualification rule, with rewards by record. design.md 3.8 says only that it is designed
after Rivals works. The owner paused Rivals on 2026-12-12, so qualifying should not
depend on Rivals wins.

Not yet known: whether the game has a Champions screen that can start a match, what it
sends and what it shows (T-172, T-174, T-175). The rules below do not depend on the
answer. The match method does, and the M8 gate after T-175 still applies.

The rules and numbers are our own design. They do not claim to be NHL 24's.

For scale: a match pays 600 coins for a win, 400 for an overtime loss and 300 for a
loss. Store prices are 750 (Basic, pack 11), 2,000 (Silver, 12) and 7,500 (Gold, 13).
Pack 31 is the reward-only "pick 1 of 3 players". A match takes about 15 to 20 minutes
(ADR-0006).

## Options and recommendations

### 1. Qualifying

| Option | For | Against |
|---|---|---|
| **A. Win 3 Squad Battles matches (recommended)** | Earned by playing; uses a mode that already records results; no Rivals | Needs Squad Battles first |
| B. Pay an entry fee in coins | Simple | Buying a run is not qualifying |
| C. Always open | Simplest | REQ-051 asks for a qualification rule |
| D. Points from any mode | Closer to the idea of Champions points | More rules, storage and screen values |

Recommendation: A.

- Wins in the modes of `champions.qualify_modes` (default: `[72]`, Squad Battles) count,
  `champions.qualify_wins` of them (default **3**). Overtime and shootout wins count.
- Stored wins from before Champions was built count towards the first run.
- The run opens by itself at the third win. One run at a time. Wins during an open run do
  not count towards the next one; counting starts again when the run ends.
- Losing or quitting a Squad Battles match changes nothing (it stays unranked).
- Rivals wins can be added to the list later without a code change.

### 2. Matches in a run

Options: 5, 10, or an early end after a number of losses. Recommendation: **5**
(`champions.run_matches`), about 1.5 hours.

- All matches of the run are played; losses do not end it early.
- No time limit. An unfinished run waits, also across sessions.
- A change of `run_matches` applies from the next run.

### 3. Rewards

Options: a payment per win; or one payment at the end by number of wins. Recommendation:
one payment at the end (REQ-051 says tiers by record), once, with packs given unopened.
Each match also pays the normal match coins above.

`champions.rewards`, by wins out of 5:

| Wins | Coins | Packs |
|---|---|---|
| 0 | 500 | none |
| 1 | 750 | Basic |
| 2 | 1,000 | Basic |
| 3 | 2,000 | Silver |
| 4 | 4,000 | Gold |
| 5 | 6,000 | Gold and player pick (31) |

The table has one entry for every possible number of wins (0 to `run_matches`), so a
longer run needs a longer table; the config is refused otherwise. The top tier is a
little below the best Rivals reward (8,000 coins and three packs) because a run is half
as long as a Rivals period.

### 4. Quitting and crashes

Options: a loss; not counted (play the match again); end the whole run.

Recommendation: **a loss** that uses up one of the 5 matches, with no match coins. This
is the rule of Rivals and of the requirements (section 2): a ranked match with no result
is a loss. "Not counted" would let a losing match be quit and replayed. The server
cannot tell a quit from a crash, so both count the same; the admin void (REQ-023, not
built yet) is the remedy for a crash.

- Champions matches are `ranked` in `matches.mode_kinds`. Its mode number is found by
  T-175.
- If the result comes the way Rivals' does (from the cards, R-055), a match counts as
  played out from `matches.rivals_finished_after_seconds` (3480) of goalie time.

### 5. Opponent and CPU difficulty

Not asked for by the task, but the build needs a default. Options: reuse the Rivals
ladder values, which would tie Champions to a paused mode; or fixed values of its own.
Recommendation: its own.

- Opponent strength: player's strength plus `champions.opponent_bonus` (default **1.5**)
  plus `champions.win_step` (default **0.5**) for each win already in the run (REQ-040,
  041).
- CPU difficulty `champions.cpu_difficulty` default **3** (All-Star), REQ-043. So far a
  server-set difficulty has been seen in a match only for Rivals division 6 (T-153).
- Match settings `champions.match`: the same default values as `rivals.match`.

### 6. How a match starts: may Champions use the Rivals method?

| Option | Meaning |
|---|---|
| **A. Allow all of the ADR-0009 method (recommended)** | Champions may use everything already approved for Rivals |
| B. Server replies only, no in-memory patch for Champions | Not practical: the patch is already on for the whole game, and without it a paused match of this kind could not be resumed |
| C. Not allowed; find another way | No other known way to start such a match |

Recommendation: A. If accepted, the following apply to Champions as to Rivals, and
nothing more:

- the server diverts to a CPU match by its replies, and answers the game's create-game
  request with a game holding only the local user (ADR-0009, amendment of 2026-12-10);
- after the match the server may tell the game the local user was removed from that
  game (amendment of 2026-12-11);
- the existing six-byte in-memory patch at `0x5590d08` (same amendment) is relied on for
  resuming a paused match. It is already applied whatever the mode (Squad Battles ran
  with it, R-055 section 6), so nothing in the emulator changes.

Not covered: any **new** patch or emulator change. That needs another owner decision.
Never allowed: another player, a connection reported to anyone, or match traffic
(REQ-054).

Whether the method works from a Champions screen is unproven; T-175 tests it. If the
screens open but no match can start from them, this ADR is amended or REQ-051 is dropped
(M8 gate).

## Config defaults

Section `champions` of `config\hut.jsonc` (added by T-176, which cites this ADR):

```jsonc
"champions": {
  "qualify_modes": [72], "qualify_wins": 3,
  "run_matches": 5,
  "rewards": [
    { "coins": 500, "packs": [] },     { "coins": 750, "packs": [11] },
    { "coins": 1000, "packs": [11] },  { "coins": 2000, "packs": [12] },
    { "coins": 4000, "packs": [13] },  { "coins": 6000, "packs": [13, 31] }
  ],
  "opponent_bonus": 1.5, "win_step": 0.5, "cpu_difficulty": 3
  // "match": as "rivals.match"
}
```

## Proposed wording for docs/design.md (section 3.8)

Replaces the "Local Champions" bullet, only after this ADR is accepted:

> - **Local Champions** (ADR-0012) is a CPU run. Winning `champions.qualify_wins`
>   (default 3) Squad Battles matches opens a run of `champions.run_matches` (default 5)
>   matches, with no time limit. A quit or crashed match counts as a loss. When the last
>   match is recorded the server pays coins and packs once, by number of wins. Opponents
>   are generated from the player's strength (section 3.7). A match is started by the
>   method of ADR-0009, with no new patch. **[U]** which Champions screens the game
>   shows and whether a match can start from them (T-172, T-174, T-175).

Accepting also means "Decisions:" of section 3.8 gains ADR-0012.

## Consequences

- Champions does not need Rivals, and leaves Rivals and Squad Battles rules as they are.
- T-176 can be built before the game screens are understood.
- A Champions win or shootout read from the cards is as unproven as in Rivals (R-055):
  neither has been seen in the real game.
