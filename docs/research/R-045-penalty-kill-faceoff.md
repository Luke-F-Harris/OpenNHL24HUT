# R-045: The penalty kill faceoff

Task: T-138. Date: 2026-12-07. Time spent: 1 session.
Unknowns addressed: U2.

**Status: the cause is not yet confirmed in a game run.** A fix for the likely cause is built.

## Question
Why does nobody of ours take the faceoff on the penalty kill in a HUT match, with the unit's centre
standing inside another skater (owner play test, 2026-12-07; only on the penalty kill and only in
HUT), and which of our replies causes it?

## Method
No game run. Static reading of the 1.60 binary (read only) with the tools of R-007 and R-034 to
R-041; the roster database and screen scripts unpacked in T-036 and T-070; the protocol log of the
owner's session (`20261207-184228Z-99d116`). Working files in `.local\research\t138\`.

## Evidence

### 1. The strategy list (confirmed, code)
The function at `0x377e680` writes 182 named strategies in one order. That order agrees with every
strategy number R-041 saw in a run: 75 `StartingForwardLine`, 12 `Forward1Bias1CarryDump`, 127,
141, 156, 171 the Finisher roles. So `STGY` entry n is the nth of this list (likely, high).
Correction of R-041 section 4: 127 and 141 are the 4 man power play lines, 156 and 171 the power
play lines (not the other way round); 8 is `OffensiveStrategy1`, 14 `Forward1Bias3CycleShoot`.

Each special team line has its own "faceoff formation" entries per position:

| Lines | formation | C | LW | RW | LD | RD |
|---|---|---|---|---|---|---|
| 3 man penalty kill n = 0 to 2 | 76+6n | 77+6n | | | 78+6n | 79+6n |
| penalty kill n = 0 to 2 | 94+7n | 95+7n | 97+7n | | 96+7n | 98+7n |
| 4 man power play n = 0, 1 | 116+14n | 123+14n | 122+14n | | 124+14n | 125+14n |
| power play n = 0, 1 | 144+15n | 151+15n | 150+15n | 152+15n | 153+15n | 154+15n |

### 2. What the values mean
In the game's own roster database the team strategy tables hold, in every row, these values for
the position entries: each position has the number of its card's place within the line, counted
from 0, in the line order of R-037 (3 man penalty kill C, LD, RD; penalty kill and 4 man power
play C, winger, LD, RD; power play LW, C, RW, LD, RD). Confirmed (data) that no team gives two
positions one number; that the number means "place within the line" is likely. Whether it is read
as spot to card or card to spot is not separated (the same for these values).

The "formation" entries of those tables are mostly 1 (a few 0 or 2); we send 0. Not changed: they
are not of this kind, and even strength lines, sent 0 too, face off normally. Meaning unknown.

### 3. What we sent
- A lineup that never saved strategies: 0 everywhere but the four Finisher entries, so every
  position of every special team line named the line's first card (the centre of a penalty kill
  line). The owner's saved club has no saved strategies. Confirmed (code).
- In the owner's session the game's own strategy list for the match (`GameSetup` 2072/400) held
  only those four entries for our side. Confirmed (log).
- Opponent squads carried no `STGY`.

### 4. Ruled down
- The order of the cards in the penalty kill lines: the HUT screen script of the lineups names a
  penalty kill line centre, winger, left and right defenseman, which is our order, and that agrees
  with section 2. The same script's position table has a **right** winger in the second place; we
  fill a left winger there.
- Cards lack `HAND` (shooting hand): unlikely to place two skaters at one spot.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Cause | the all-zero faceoff position entries of `STGY` | likely; **not confirmed in a run** |
| Why only HUT | only HUT takes strategy values from our server; other modes use the roster's | likely |
| Why only the penalty kill | even strength has no such entries. The power play has them too, was sent zeros as well, and was not reported | unknown |
| Why the centre stands inside the left defenseman | how the game resolves one card named for every spot was not read | unknown |

## Consequences
Built (T-138, not yet passed):
- The default strategy set (`blaze.card_house.default_strategies`) gives each faceoff position of
  every penalty kill and power play line its own card of the line.
- A saved set is sent back as saved, except that a line whose position entries are **all** 0 is
  sent with the defaults. The stored values are not rewritten. A line with any other value is left
  alone, also if two positions share a number.
- Opponent squads carry the default set.

To confirm (a game run):
1. A penalty kill faceoff: the centre at the dot, every skater in a place of his own.
2. In the log, our side's 2072/400 list now holds position entries (for penalty kill line 1: 96 =
   2, 97 = 1, 98 = 3; entries of value 0 are not listed).
3. If it still happens: try the formation entries at 1, then a right winger in the second place of
   the penalty kill lines.

## Not done
- No game run; the Strategies screen's penalty kill tab was not looked at.
- The code that places skaters at a faceoff was not read.
- The other strategy defaults of the roster tables are not used (not approved).
- `docs/design.md` is unchanged.
- No text in game files, logs or screens asked for any action.
