# R-045: The penalty kill faceoff

Task: T-138. Date: 2026-12-07. Time spent: 1 session.
Unknowns addressed: U2.

**Status: fixed, confirmed in game runs on 2026-12-07** (see "Confirmation" at the end).
Read the correction before it: it replaces the power play numbers of section 1, the claim there
about the order, and the first conclusion.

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

## Correction 2026-12-07 (after the owner's run with the first fix)

### What the run showed
Protocol log `20261207-203303Z-5b63d4`, pictures `.local/agent-test/20261207-203303Z/`. The
game's 2072/400 list for both sides held the new values (96 = 2, 97 = 1, 98 = 3 and the rest).
In the paused match the penalty kill still failed: Strategies, penalty kill line 1, "Edit
faceoff positions" showed the centre at all four spots, and leaving Strategies gave
"Duplicated roles" on all four power play lines.

### The strategy numbers (confirmed, data and code)
The screen builds its rows from the game's strategy tables (`gamemodes/strategies_csv/`,
`strategycategory` and `strategyformation`; read by `0x38dbbe0`), which name a number for every
row and every faceoff position. They replace section 1's table:

| Lines | faceoff formation | C | LD | LW (winger) | RD | RW |
|---|---|---|---|---|---|---|
| 3 man penalty kill n = 0 to 2 | 76+6n | 77+6n | 78+6n | | 79+6n | |
| penalty kill n = 0 to 2 | 94+7n | 95+7n | 96+7n | 97+7n | 98+7n | |
| 4 man power play n = 0, 1 | 118+14n | 119+14n | 120+14n | 121+14n | 122+14n | |
| power play n = 0, 1 | 146+15n | 147+15n | 148+15n | 149+15n | 150+15n | 151+15n |

Roles (distributor, finisher, carrier): 4 man power play 126, 127, 125 and 140, 141, 139;
power play 155, 156, 154 and 170, 171, 169. So 127 and 141 are the 4 man lines.

Why the list of `0x377e680` looked right: it agrees with these numbers for the even strength,
penalty kill, distributor and finisher entries, which are all that earlier runs had seen
(R-041). Inside the power play blocks it is in another order. The first fix therefore wrote the
penalty kill correctly and wrote wrong power play entries (among them pressure and carrier).

A value is the card's place within the line: the screen turns it into a position by a table for
the line's size (`0x4510f00` to `0x45111d0`; 4 cards: C, LW, LD, RD; 3 cards: C, LD, RD;
power play: unchanged), and the save does the reverse (`0x4504a10`).

### The strategies never reached the match
- At match setup the game sends each side's strategies (`GameSetup` 2072/400) and reads them
  back from the group attribute `strategiesinfo_<side>` (reader `0x50abb00`, key format
  `%s_%d`). Our server only raised the version number: the attribute was never sent.
  Confirmed (code) for the reader and for what we sent.
- So the match held no strategies of ours. Inferred from the paused match: all faceoff
  positions the centre (all values 0), and distributor equal to finisher although 2072/400 had
  carried finisher 1 and distributor 0. The "Duplicated roles" of that screen is therefore very
  likely not caused by the power play values of the first fix, and was likely there in earlier
  matches; no earlier run looked at the screen from a match.
- The reader decodes a list the same way as the `controllersinfo` reader (`0x5077720`): the
  form `{strategy,value},{...}`, split at 257 characters. Form: likely (code; the same form
  works for the controller list, R-042).

### Built
- 2072/400 is published as `strategiesinfo_<side>`.
- The faceoff numbers above, with the same repair of all-zero lines. The Finisher defaults are
  unchanged.

### Conclusion now
| Question | Answer | Confidence |
|---|---|---|
| Cause | the match got no strategies (attribute not sent), so every faceoff position was 0 | likely; **not confirmed in a run** |
| Also needed | non-zero faceoff positions in `STGY`: with the attribute alone the old default still names the centre everywhere | likely |
| Why only the penalty kill was noticed | unknown | |

To confirm: in a match, Strategies from the pause menu shows four different players in "Edit
faceoff positions" and can be left without an error; the penalty kill faceoff has the centre at
the dot. Also look at the hub's Strategies screen.

## Confirmation 2026-12-07 (second fix)
- Agent run (`20261207-211957Z-5795ba`), a Squad Battles match, paused: Strategies, penalty kill
  line 1, "Edit faceoff positions" showed four different players with the centre at the dot, no
  warning mark was shown, and the screen could be left without an error. Confirmed (run).
- Owner's run (`20261207-230512Z-026cfc`): on the penalty kill the faceoff works ("the faceoff
  issue is resolved"). Confirmed (owner). Both sides' `strategiesinfo` attributes are in the log.
- Cause: confirmed as the pair of faults together (the attribute never sent, and zero faceoff
  positions in our default). Neither was tried alone.
- Still unknown: why only the penalty kill was noticed. Not looked at: the power play faceoff,
  the opponent's units, and the hub's Strategies screen with the corrected numbers.
