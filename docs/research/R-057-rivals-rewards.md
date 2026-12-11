# R-057: What NHL 24 Rivals paid, and what our ladder should pay

Task: T-155. Date: 2026-12-11. Time spent: 1 session of 1.
Unknowns addressed: none of U1 to U11 (input to REQ-050, REQ-055 and a later config change).

## Question
What did NHL 24 Hockey Ultimate Team Rivals give as rewards by division and tier (weekly
rank rewards, per-win or per-game rewards, Rivals milestones), how many games counted per
week, and how did divisions and tiers work? Compare with our placeholder ladder (ADR-0006,
`config\hut.jsonc` section `rivals`) and propose new values for six divisions and four tiers.

## Summary

| Question | Answer | Confidence |
|---|---|---|
| Per-division, per-tier reward table of NHL 24 | Not found in any public page that could be read | unknown |
| Six divisions, 6 lowest, 1 highest | Yes | confirmed (EA help text via search result, fan site NHL 23/24 page; both agree) |
| Week length, game cap | One week, 50 counted games | reported (one fan site page, copy of EA text); same cap in an NHL 20 EA article |
| Rank rewards come from your rank inside your division's weekly board; higher divisions give better choices | Yes | confirmed (EA help text via search result, fan site) |
| Weekly rank tiers (names, percentages) in NHL 24 | Not found; NHL 20 and NHL 22 used Bronze to Diamond (later with Ultimate), by top-percent | unknown for NHL 24 |
| Reward choice among options (tradable packs, untradable packs, coins) | Used in NHL 22; in NHL 24 EA reverted "option 2, the untradeable pack option" to last year's version after complaints | reported (search summary of an EA community post that I could not open) |
| "Weekly Win Rewards": three tiers of win-count objectives each week | Exists in NHL 24 | reported (EA help text via search result); the game binary has matching names (confirmed) |
| Per-game pay: coins and Champions points per game, more for a win | Yes, as a general statement; amounts unknown | reported |
| Week 2 of NHL 24 launch cut Rivals rewards (Premium Players Packs replaced by Gold Collectibles in higher tiers) | Yes | reported (one review, Dexerto) |
| Weekly window | Starts and ends Tuesday 2 pm Pacific; claim 24 hours after it ends | reported (EA help and community manager, via search results) |
| Why all our reward packs look the same | All three store packs share one picture name, and the screen shows packs by that picture | likely (code read) |

Bottom line: the exact NHL 24 rewards per division are not publicly findable from what I
could reach. What can be said is the structure and the pack and coin scale used by the
neighbouring game year (NHL 22), clearly marked as such. The proposal below is therefore a
design suggestion, not a copy of NHL 24.

## Method
- Read the repo: ADR-0006, `config\hut.jsonc` (`rivals`, `packs`), `src\Hut.Core\Rivals\`,
  `src\Hut.Server\RivalsReplies.cs`, R-047.
- Public web through WebSearch and WebFetch, a modest number of requests, no logins, no
  bypass of any block.
- Read-only look at the installed 1.60 game binary for names (exact-text search for
  "Rival"), nothing extracted or kept.
- R-058 (the pack research, T-156) was not on origin/main when I finished (checked with
  `git fetch`), so pack types beyond our three are named only as roles.

## Evidence

### Sources I could read
| URL | Used for | Year |
|---|---|---|
| https://nhlhutbuilder.com/NHL24/ and http://nhlhutbuilder.com/NHL23/ | general Rivals facts: one-week season, 50 game max, 6 divisions, coins and Champs points per game (wins more), weekly goals and rank rewards, rewards time 5 pm Eastern; no numbers | NHL 23 page (the NHL 24 page says the same in general terms) |
| https://diamondlobby.com/nhl-22/best-hut-rivals-rewards-to-pick/ | one player's weekly reward table with ranks, percentages, options, and points per result | NHL 22 |
| https://robertlmango.com/nhlhutguide/rivals.html | five reward levels, pick of three options at Gold or higher | NHL 21 |
| https://www.dexerto.com/gaming/nhl-24-review-a-clunky-skate-on-the-ice-2333145/ | week-2 reward cut in NHL 24 | NHL 24 |
| EA articles for NHL 20 (https://www.ea.com/games/battlefield/news/chel-notes-hut-rivals, mirror of the NHL 20 Rivals notes) | points per result, 50 game cap, percentages | NHL 20, only through search result text |

### Sources I could not read
- EA help pages (`help.ea.com` NHL HUT guide and Rivals pages): no answer or "unable to
  verify domain". Their content reaches me only as search-result summaries: six divisions,
  Division 6 lowest, "Weekly Win Rewards" with three tiers, rewards by division and rank at
  season end, claim 24 hours after the competition ends. Treat as reported.
- EA forum threads (forums.ea.com, answers.ea.com): all returned 403 (a block; I did not
  try to get around it). Search-result summaries mention: a community manager promising to
  adjust the running Rivals rewards, reverting "option 2" to the previous year's, play at
  least one match to qualify, Champs games do not count toward Rivals, "50 games" cap
  discussion. Reported only.
- https://www.ea.com/en-ca/news/chel-notes-hut-rivals (HTTP 500), trueachievements, psnprofiles
  (403), Reddit (search tool refuses it). The hut-deep-dive and hut-game-modes URLs gave 404.
- hutdb.app: not tried (search results did not suggest NHL 24 support).

### What the NHL 22 table looked like (not NHL 24, shown for scale and names only)
Seven weekly rank tiers by top percent of the division (Ultimate 5, Diamond 15, Platinum 30,
Gold 50, Silver 75, Bronze 90, Iron 100). Each of the upper tiers offered three options:
tradable packs, double the packs untradable, or coins (coins ran from about 17,500 for Silver to
40,000 for Ultimate, in that author's division). Pack names seen: Jumbo Elite, Mega,
Elite, Prime, Premium, Players (NHL Players, Premium Players) and Base packs; Diamond and
Ultimate also gave Champions points. The author said values depend on the division and
gave no per-division table. Points per result in NHL 20 and NHL 22: win 500, overtime win
400, overtime loss 200, loss 150, plus 90 per goal up to 5; a Champions game counted 400.
For NHL 24 the point values are unknown.

### What the game itself shows (confirmed, names only)
The 1.60 binary has these Rivals message and type names: tiers (`RivalsTierInfo`), a
reward made of options (`RivalsRewardOptionSet`, `RivalsRewardOption`, `RivalsReward`,
`RivalsRewardData`), a pick request (`SelectRivalsReward`), win-based tiers and objectives
(`RivalsWinBasedTierInfo`, `RivalsWinObjectiveInfo`, `RivalsWinRewardType`), a relegation
status, a divisions list, post-match info, and `RedeemRivalsChampionsPoints`. So the game
supports: several options per rank tier, a pick of one, a separate win-count reward track, and
Champions points. It does not tell the values. Reward text strings exist for the option
summary and "play a match for rewards".

### What our ladder does now
- ADR-0006: six divisions, win 3, overtime loss 1, loss 0 points, a period of 10 matches,
  four tiers (0 to 8, 9 to 14, 15 to 19, 20 or more at 10 matches), coins and packs per
  division and tier, "placeholders until the economy is tuned".
- Config: coins 500 to 8000; packs only ids 11 Basic (750 coins), 12 Silver (2000), 13 Gold
  (7500). The lowest tier of every division pays coins only. Match pay: 600 win, 400
  overtime loss, 300 loss, so a 10-match period earns about 3000 to 6000 coins before the
  period reward.
- The Rivals screen shows a pack by its picture; the three packs all use `card_pack_0_0`,
  and the tier text only reads "N coins + M packs". That is why every reward "looks like a
  basic pack" (likely; the cause is the shared picture, not the reward numbers). The coin
  amount appears only in the tier's text because the game shows other reward types as nothing
  (R-047, `RivalsReplies.cs`).

## Comparison
| Point | NHL 24 (as far as known) | Ours |
|---|---|---|
| Divisions | 6, Division 1 best | same (ADR-0006) |
| Placement | 5 placement games (reported by trophy text) | none: start in division 6 |
| Week and cap | 1 week, 50 games | 10 matches, no calendar |
| Rank basis | rank by weekly points inside your division (percent bands) | fixed points thresholds, no other players |
| Tiers | Bronze to Diamond style bands (NHL 20/22 percentages) | 4 tiers: relegation, stay low, stay high, promotion |
| Choice of reward | options (tradable, untradable, coins), then pick | one fixed reward |
| Win-count track | "Weekly Win Rewards", 3 tiers | none |
| Coins per game | yes, wins more | yes (600 / 400 / 300) |
| Champions points | yes | not modelled |

## Proposal (design suggestion; needs the owner's approval, no change made)

### Tier mapping
Our four tiers map to the real bands like this: relegation tier = Iron/Bronze (a small
reward, never nothing), stay-low = Silver, stay-high = Gold, promotion = Platinum/Diamond.
The percentages cannot be copied, because we have no other players.

### New reward values
Packs: ids 11, 12, 13 are what the store can give today (Basic, Silver, Gold).
Real NHL names for later (Prime, Premium, Elite, Mega, Jumbo Elite, "Players" packs) are
to be taken from R-058 if T-156 proposes them: I mark each slot with its role, and say
which are available now.

| Division | Tier 1 (relegation) | Tier 2 (stay, 9 to 14) | Tier 3 (stay high, 15 to 19) | Tier 4 (promotion, 20+) |
|---|---|---|---|---|
| 6 | 500 + Basic | 1000 + Basic | 1500 + Silver | 2000 + Silver |
| 5 | 750 + Basic | 1500 + Basic | 2000 + Silver | 3000 + Silver, Basic |
| 4 | 1000 + Basic | 2000 + Silver | 3000 + Silver | 4000 + Silver, Silver |
| 3 | 1500 + Silver | 2500 + Silver | 4000 + Silver, Silver | 5000 + Gold |
| 2 | 2000 + Silver | 3000 + Silver, Silver | 5000 + Gold | 6500 + Gold, Silver |
| 1 | 2500 + Silver | 4000 + Gold | 6000 + Gold | 8000 + Gold, Gold |

Available now: all of the above (Basic, Silver, Gold packs and coins). Needs T-156 packs:
none required for this table. When R-058 lists a mid pack (a "Prime"-like pack between
Silver and Gold) and a top pack ("Mega" or "Jumbo Elite"-like), use them in Division 2
and 1 tier 3 and 4, and a "Premium"-like pack in place of the Basic at tier 1 to 2. That is a
later, optional step.

Reasoning: the main change is that every tier from Division 3 up now pays a pack that is
visibly better than the lowest, packs grow with the division, and the coin amounts are
kept so the economy stays near what it is. Values are in 750/2000/7500 coin terms, so a top
period (Division 1, 20+ points) is worth about 8000 coins plus two Gold packs (about 15000
coins at store prices), against about 6000 coins of match pay: a strong but not silly reward.
Tier 4 of Division 6 pays about 2000 plus a Silver (about 4000 value), close to one
extra period of match pay. All numbers are our choice: confidence in them as "what NHL 24
gave" is unknown.

### Why packs look the same, and what to change (for a build task)
1. Config change only: replace the table above in `rivals.rewards`.
2. Likely needed for the screen to look different: give each pack its own `art` name if the
   game has other pack pictures (unknown; R-058 may find them). Not decided here.
3. Optionally show coins as a reward entry in the tier (not possible today: the game shows
   other reward types as nothing).

### Mapping our 10 matches to the real week (suggestion for the owner)
Real: 50 counted games a week, with the rank set by points. Ten matches are one fifth of
that, so a period is "one fifth of a week". Options: (a) keep 10 matches as one reward
period and pay as above; (b) make five periods a "week" and add a small weekly
bonus after the fifth (a weekly goal: for example 20 wins out of 50 gives an extra pack);
(c) keep 10 but add a "Weekly Win Rewards" ladder of 3 tiers by wins counted across
periods (3, 6 and 10 wins; support for that needs the game's win-reward tier messages,
unknown). I suggest (a) now and (b) when milestones (T-157) are supported. The three
tiers of weekly win rewards map naturally onto wins in a period.

## What is unknown, and what the owner must decide
- The real NHL 24 reward per division and tier (coins, named packs, picks): unknown; no
  public page I could read gives it. If it matters, the owner could read the numbers off the
  game's rewards tab on a real account, which I cannot do.
- Whether to accept the proposed table, and whether to add a pick between options and the
  week structure (a/b/c above).
- Pack names beyond the three: after R-058 on origin/main.

## Instruction-like text found
None in the pages read. (A fan site page offered donation links and login; ignored.)

## Conclusion
- Structure of NHL 24 Rivals (six divisions, one-week seasons, 50 games, rank by points
  within a division, reward options, weekly win rewards): reported, partly confirmed.
- Per-division reward values of NHL 24: unknown.
- Proposed table above: a design suggestion on our three packs; no code or config changed.
