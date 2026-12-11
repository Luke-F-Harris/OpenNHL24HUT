# R-058: Every pack type of NHL 24 Hockey Ultimate Team

Task: T-156. Date: 2026-12-11. Time spent: 1 of 1 session.
Unknowns addressed: U4 (where packs, prices and rewards come from).

## Question
Which pack types did NHL 24 HUT have (store packs for coins and for points, reward and
objective packs, event and promotional packs, player picks and similar), what did each give
(cards, guaranteed rarity, odds, price, tradable or not), what does the game itself support,
how do our three store packs compare, and which pack types should we add, in what order, with
what server work (REQ-021, REQ-024)?

## Summary

Confidence words: **confirmed** = the game itself, or two or more independent sources;
**reported** = one public source; **unknown** = not found.

| Pack kind | What it gave in NHL 24 | Source and confidence |
|---|---|---|
| Store pack, coins or NHL Points (early access: Premium, Mega, Mega Players) | Premium: 12 items, 8 of them players, 20,000 coins / 400 points, no cap. Mega: 30 items, at least 15 gold players and 4 rated 80+, 37,500 / 750, cap 6. Mega Players: 30 items, all gold players, at least 5 rated 80+, 55,000 / 1,100, cap 4 | reported (one search summary of a launch-week article; its page refused us) |
| Store pack, later "power-up collectible" packs (April 2024) | 1 collectible for 30,000 coins or 600 points (cap 10); 3 collectibles for 100,000 or 1,500 (cap 5); time-limited | reported (one article read in full; search summaries only repeat it) |
| Store pack types the game knows | `BRONZE`, `SILVER`, `GOLD`, `SPECIAL`, `POINTS`, `PREORDER`, `REWARD`, `CHOICE` | confirmed (the game's own data) |
| Starter pack | 10 players, once | confirmed (R-029, runs) |
| Daily reward pack | one per about 23 to 24 hours; gives XP collectibles | confirmed (two public pages; the game asks 817) |
| Objective / reward packs | player packs (e.g. a team's players), "Mini NHL Players Pack", "Best of Pack" (2 event players), coins | reported (forum text and news, unclear details) |
| Choice (player pick) pack | "free 86+ overall choice pack" for eight objectives; the game supports rounds and picks | reported (one news item) plus confirmed (game code) |
| Pre-order / edition packs | "Team Building Player Choice Pack" and 4,600 NHL Points in the X-Factor edition | reported (one search summary of a store listing) |
| Rank rewards (Rivals, Champs, Squad Battles) | packs, coins and collectibles by division or rank; only the final rank counts | reported; no NHL 24 table found |
| Tradable or not | untradable reward packs are said to be better than tradable ones (player opinion) | reported (forum text), not an EA statement |
| Published odds | shown only in the game ("View Pack Probabilities", by overall rating, player item and item type, dated); never found as a table on the web | confirmed (EA page); the numbers are unknown |

Our three packs (Basic 750 coins, Silver 2,000, Gold 7,500, 3 or 5 players) are invented
placeholders (owner's decision, 2026-12-03). They are far cheaper and smaller than EA's
store packs and hold only players. See section 4.

## Method

1. Read this repository: `docs/protocol.md` (the T-109 and T-126 entries), R-008, R-010,
   R-038, `config\hut.jsonc` (section `packs`), `src\Hut.Core\Packs\*`,
   `src\Hut.Server\StoreReplies.cs`.
2. Read, with no tool that changes anything, the files that earlier tasks had already unpacked
   from the installed game into `.local\research\` (the service definitions
   `gamemodes\service-defs\...\ut\store.json`, `card_pack.json`, `daily_rewards.json`, and the
   screen scripts under `t070\out\...\ultimateteam\`, plus the name list of the game's
   archives, `t036\names.txt`). Nothing was unpacked again and nothing in the game folder was
   touched. Only names, field names and short facts are quoted here.
3. Public web pages, a few requests each, no login, no bypass: EA's pack probability news page,
   nhlhutbuilder.com (home, NHL 24 cards page, pack guide page, privacy page), hutdb.app (home
   page), The Hockey News (four NHL 24 articles), Dexerto (XP collectibles), Deku Deals (one
   listing), and web searches with generic hockey-game terms. Search results are summaries by
   a search tool; where a fact rests only on such a summary it is marked reported.
4. Sites that refused (HTTP 403: EA forums, Stevivor; 404: two EA pages; a timeout: EA's help
   page) were not tried again or worked around.

## Evidence

### 1. What the game itself knows (confirmed, from its data and scripts)

**Pack kinds.** The game's store data names the pack kind `PackType` with the values
`INVALID`, `BRONZE`, `SILVER`, `GOLD`, `SPECIAL`, `POINTS`, `PREORDER`, `REWARD` and `CHOICE`
(service definition `nhl-set:ut:pack:type`). The store screen picks the tile background by
the kind: bronze, silver and gold have their own, special, points and invalid share a fourth.
Which Blaze field of a store entry carries the kind is not proved; `LEVL` (we send 3) is the
likely one, and R-038 saw "no visible effect" of 3 and 4 only.

**What a store entry can say** (names of the game's store-pack record; the Blaze field we
send for each is in brackets where R-038 or the T-126 entry gives it):
id (`ID`), name (`NAME`), description (`DSCR`, up to 200 characters), art id (`ARTS`), item
count (`NMTL`), number of rare cards (`NMRR`), a text such as "12 cards / 2 rares", coin price
(`CCST`), points price (`PREC`), console store product (`DIME`), time remaining (`STRT`,
`END`), quantity left (`GQTY`, `USQU`, `USQR`), a choice-pack flag with number of rounds and
selections per round (likely `NRND`, `NSEL`), an animation number (`ANIM`), an odds list and
an odds date (likely `ODDS`, `ODTM`) and a bonus text (likely `BOND`). The "View Pack
Probabilities" screen shows a list of {name, pool size, chance} lines and a date text.
Confirmed for the record; which Blaze tags carry which are likely, not proved, except those
R-038 ran.

**Opening screen.** A pack's cards carry a card type. The list includes `PLAYER`, `HEADCOACH`,
`JERSEY`, `STADIUM`, `LOGO`, `TROPHY`, `CONTRACT`, `TRAINING`, `HEALING`, `CAPTAINCY`, `COIN`,
`GOLDENTICKET`, `GOALIEMASK`, `STAFF`, `CELEBRATION`, `CONSUMABLE`, `VANITY` and others
(confirmed, the card-type set of the game). Cards can be loans (games remaining, time
remaining) and can be marked "already owned". So the game can reveal coin cards, consumables
and cosmetics in a pack, as well as players.

**Choice packs.** The game has a full flow: a store entry with the choice flag, rounds of cards,
picks per round, a separate screen (`storecardpackchoices`), CardHouse 402 `choicePack` and 404
(confirm picks; `CRDS`, `ENT`, `UID`). R-038 found them in code only; not run.

**Pack art.** The game holds about 70 families of pack pictures
(`card_pack_N_0` to `card_pack_N_4`, N up to 69, with `_fr` French versions); our store sends
only `card_pack_0_0`. Which picture is bronze, silver, gold or an event is unknown (not
viewed).

**Other commands that give packs or items** (CardHouse unless noted; names from the game's
command tables, R-008 and `.local\research\t034\commands.txt`): 817 `getDailyRewardsInfo`
(already answered with "no daily reward"), 818 `storePackRewards`, 798 `getCollectionReward`,
410 `SetSpecialReward`, 1101 `getGameRewards` (post-match), 1017 `getCompSeasonRewards`,
4104 `redeemRivalsChampionsPoints`, 4105 `selectRivalsReward`; `Objectives` (2168) 6
`CollectObjectivesRewards`; `Rewards` (2159) 2 `getPacks`, 3 `openPack`, 11 `previewPack`,
2 `getUserEntitlementRewards`; `FirstPartyCommerce` (2067) 16 and 17; a "redeem a code"
service (`nhl:ut:store:code:redeem`). None of 402, 404, 798, 818, 410 and the `Rewards`
component appears in our protocol logs, so what they send and expect is unknown (confirmed
absence from the logs).

**Client limits.** Unopened packs: limit 50, warning 40; item inbox: limit 100, warning 80
(R-038 section 4, confirmed in code).

**What we already ran** (R-038, T-126, confirmed): the Store tab with two lists (Essentials,
Special packs), coin purchase (412), opening (401), unopened list (413), inbox (414), quick
sell (403); packs of 3 and 5 cards revealed; the game does not check price against coins; with
`DIME` 0 and `PREC` 0 no money or points button shows. The auction is disabled, and "Send to
trade pile" is stopped by the game itself, so tradability does not exist locally.

### 2. Public sources, by pack kind

**Store packs and prices.**
- Launch-week offers for buyers of the X-Factor edition (three days of early access from 4
  October 2023): Premium Pack 20,000 coins or 400 NHL Points, 12 items with 8 player items,
  unlimited; Mega Pack 37,500 or 750, 30 items, at least 15 gold and 4 rated 80+, limit 6;
  Mega Players Pack 55,000 or 1,100, 30 items, all gold players, at least 5 rated 80+, limit 4.
  Source: a Stevivor article, as summarised by a web search (the page itself returned 403);
  Deku Deals independently lists "Hockey Ultimate Team Mega Players Pack" (PS4, 30 items, all
  gold, at least 5 rated 80+; release date shown 18 April 2024, no price). **reported** for
  Premium and Mega; Mega Players is **confirmed** for contents (two sources), the price and
  limit are reported. https://stevivor.com/news/nhl-24-hut-early-access-loot-boxes-are-as-bad-as-in-ea-sports-fc/
  and https://www.dekudeals.com/items/nhl-24-hockey-ultimate-team-mega-players-pack
- "Power-up collectible" store packs, April 2024: 1 collectible for 30,000 coins or 600 NHL
  Points (limit 10); 3 collectibles for 100,000 coins or 1,500 points (limit 5); a few days only;
  the article does not say whether anything is tradable. **reported** (the article was read in
  full by us; other search results only repeat its numbers). https://thehockeynews.com/gaming/nhl-hut/power-up-collectible-packs-available-in-the-hut-store
- The names Bronze, Silver, Gold and Jumbo for NHL 24 store packs were **not found** in any
  page or search summary. The game's own kinds (`BRONZE`, `SILVER`, `GOLD`) exist, so such
  packs very probably existed; their prices and contents are **unknown**.
- NHL Points bundles on PlayStation from 250 points at about 2.49 USD up to 20,000 points
  (price comparison site summary). **reported**. Not used by us (REQ-114).

**Published odds.** EA says the odds are in the game, "HUT Store, View Pack Probabilities":
percentages by overall rating, player item and item type, per pack, not cumulative, with a
timestamp, changing with programs and campaigns; a 100% chance in an 80+ category is a
guarantee of one 80+ player. The page names no pack and gives no number, and its year is not
stated (its links point to NHL 25 to 27). **confirmed** for the rules (page read + the game's
own screen), numbers **unknown**. https://www.ea.com/games/nhl/news/nhl-pack-probability

**Daily reward and XP collectibles.** NHL 24 replaced seasonal collectibles with XP
collectibles, earned from a Daily Reward pack (claimable about once every 23 hours, one source
says 24) and from objectives; they unlock "Quest for #HUT99" level sets that give a player or a
pack plus a #HUT99 collectible, redeemable for a free 99 overall card (40 for the final prize
set). **confirmed** (Dexerto read in full; a second search result, RealSport101, agrees on the
daily pack and the sets). https://www.dexerto.com/gaming/what-are-xp-collectibles-in-nhl-24-2325043/
The game's own data has a daily-rewards service (info, returning-user reward, sponsored-video
reward, which grant coins) and we already answer 817.

**Objective, challenge and event packs.** Reported examples: the Pacific Division Showcase
(eight objectives) gave a free "86+ overall choice pack" (5 March 2024); the AHL Showcase (eight
objectives, 27 March 2024) gave 24,000 coins and a "Best of Pack" holding two players from any
event released before the NHL '94 Anniversary event, without Fantasy Hockey players; forum
users mention a team's random player pack in an objective (a goalie can come out of it), a
"Mini NHL Players Pack" and a Champs event with 98 and 99 rated reward players. **reported**
each (one news item or one forum summary). None says whether the reward is tradable. Sources:
https://thehockeynews.com/gaming/nhl-hut/new-hut-challenge-gets-you-a-free-86-overall-choice-pack
and https://thehockeynews.com/gaming/nhl-hut/new-ahl-showcase-challenge-in-nhl-24 ; the forum
items come from search summaries only (the forum pages returned 403).

**Rank rewards.** Rivals has six divisions (1 highest); rewards come at the end of the period
by division and rank, only the final rank counts, at least one Rivals match is needed.
Squad Battles pays on Thursdays by a top-100 list plus about twelve tiers (this layout is
from NHL 20 text, "may still apply"). Champs: 2 to 20 games count, rewards are collected from
the Completed Seasons view. A community manager said top-value packs return for each
tier/division. No NHL 24 table of what each tier gave was found. **reported**, tables
**unknown**. (Rivals rewards in detail are R-057.)

**Pre-order and edition content.** The X-Factor edition listing mentions 4,600 NHL Points and
a "HUT Team Building Player Choice Pack" (reported, one search summary of a store page).

**Tradable or not.** Only forum opinion: untradable packs are better than tradable ones, which
protects the auction market. **reported**. In our build the auction house is switched off, so
we need no such flag (we may keep an "untradable" label only as text).

### 3. The two sites the owner named

| Site | Reached | NHL 24 | Offers | Packs or rewards | Use for us |
|---|---|---|---|---|---|
| https://nhlhutbuilder.com/NHL24/ | yes | yes (selector NHL 20 to NHL 27) | card database (cards page `/NHL24/cards.php` with filters by card type, team, league, nationality, position, shoots, synergies, abilities and stat ranges), team builder, player and goalie stats and compare, glossaries, game-mode and card release schedule | text on Rivals and Champs rewards in general terms; a "HUT Pack Guide" page `/NHL24/hut-packs.php` whose table has the columns name and description, points, coins, gold players, 80+ to 86+ counts, icon and power-up icon; its rows load by script and were not in the page text we got, so we saw no pack | see below |
| https://www.hutdb.app/ | yes (home page only) | no: the home page speaks only of NHL 27 / HUT 27 (player database, market, squad builder, pack simulator, set rewards) | none for NHL 24 seen | NHL 27 only; its pack simulator uses community-tuned odds | no |

nhlhutbuilder.com: no terms of use, no licence, no robots statement and no download or API
was found; the footer says it is not affiliated with EA, and the privacy page says nothing about
reuse. Under ADR-0008 its data is therefore "ideas only": we copy nothing. The card database is
not needed: our cards come from the game's own roster data (`catalog.db`, T-098), which is
authoritative for what the game shows. The site can be used by eye, by the owner, as a
cross-check of an event card's look or of a pack's published guarantees, and as a list of
card-type names (Base, Captains, Headliners, HUT Champs, Team of the Week, Team of the Year,
Stanley Cup Playoffs, Winter Classic and so on) when choosing names for our own pack kinds.
Whether the pack guide table has NHL 24 rows is **unknown** (not visible to us). Contact and
Discord links on the page were not followed.

Page text contained no instruction to us.

### 4. Our three packs, and how they compare

From `config\hut.jsonc` section `packs` and `StoreReplies.cs` (confirmed, read):

| | Basic Pack | Silver Pack | Gold Pack |
|---|---|---|---|
| id, list | 11, Essentials | 12, Essentials | 13, Special |
| price | 750 coins | 2,000 coins | 7,500 coins |
| cards | 3 players | 5 players, the last at least silver | 5 players, the last at least gold |
| odds | per card, by rating band (bronze 0 to 79, silver 80, gold 85, elite 90 and up), weights in the file | same | same |
| extras | none: no coins, no consumables, no cosmetics | none | none |
| points price, money price | 0 (no points, no money button, REQ-114) | 0 | 0 |
| limits, time | none (`GQTY`, `USQU`, `USQR` -1; `STRT`, `END` 0) | none | none |
| shown odds screen | none (`ODDS` empty) | none | none |
| picture | `card_pack_0_0` for all | same | same |
| tradable | not applicable (auction off) | | |

Comparison with EA (reported numbers above): EA's launch packs had 12 or 30 items, ours 3 or 5;
EA prices were 20,000 to 55,000 coins, ours 750 to 7,500, so our packs are an order of
magnitude cheaper and smaller. EA's guarantees were stated as counts of "80+" or "gold"
players; ours as one better card. EA's packs carried non-player items; ours do not. Nothing
of ours is wrong in the game's eyes: the replies are accepted (R-038, T-126). The one real
gap against the game's own model is that every pack uses one picture and one tile background,
and that the kind (`BRONZE`, `SILVER`, `GOLD`, ...) is not set on purpose.

## Conclusion

1. EA's published rule set for odds is known (by rating, item and item type, per pack), but no
   odds table and no full NHL 24 pack catalogue is on the public web in a form we could read. A
   faithful copy of EA's lineup is therefore not possible; we invent a lineup in the game's own
   shapes. (confirmed)
2. The game itself supports: coin and points store packs, timed and limited packs, pack kinds
   bronze / silver / gold / special / reward / choice / pre-order / points, choice packs with
   rounds and picks, non-player items in packs (coins, consumables, cosmetics, contracts,
   loans), an odds screen, a daily reward, a redeem-code screen. (confirmed, game data; only the
   coin store path has been run)
3. Real EA examples we have for modelling (reported): 12 and 30-item packs, "at least N players
   rated 80+" guarantees, purchase limits per pack, a 2-player "Best of Pack", a free choice
   pack from objectives.
4. Tradability is irrelevant while the auction is off. (confirmed)

## Consequences and proposal (for the owner to approve)

No code, config or ADR is changed by this task. Proposed order, smallest and most useful first.
"Server work" says what each needs; every price, count and odds figure is ours (design 3.9).

| # | Pack type to add | Why | Server work | Game-side unknowns |
|---|---|---|---|---|
| 1 | **Names, pictures, kinds for the three we have**: give Basic, Silver and Gold their kind (bronze, silver, gold) and different pictures; keep the two lists | cheap, looks like the game, the tile backgrounds exist | `kind` and `art` per pack in config; send the kind in the field we believe is `LEVL` (0 to 2); one run to see which field changes the tile and which `card_pack_N_k` pictures are bronze, silver, gold (view the art, read-only) | which field is the kind (run) |
| 2 | **Reward packs** (the ones Rivals periods, daily and later milestones give), not sold in the store | the owner's complaint: all period rewards are a basic pack; REQ-024 | `reward` flag in a pack definition (not listed in 808, still opened through 413 and 401); `PackType` REWARD with its own picture; rewards tables in config name them; no new request | none for the opening; 818 and 1101 content unknown |
| 3 | **Bigger store packs**: a Premium-like (12 items), a Mega-like (30 items), a "Players pack" (all gold) | the real lineup; tests 12 and 30 cards on the opening screen | mostly config (counts up to the existing limit of 50), per-pack purchase limit (`GQTY` and a stored count per club), a "guarantee at least N rated X+" rule in the draw, price scale; one run opening 12 and 30 cards | does the reveal screen cope with 30 cards (only 3 and 5 seen); client unopened limit of 50 |
| 4 | **Best-of / mini packs** (2 or 3 cards, higher floor) as objective and milestone rewards | matches reported "Best of Pack", "Mini NHL Players Pack" | config only, after 2 | none |
| 5 | **Daily reward pack** (one free pack per 23 hours) | the game already asks 817; Dexerto and the game's data agree it exists | answer 817 with a reward and its claim request (unknown: the claim command is not in our logs, the daily-rewards service lists "returning-user reward" and "sponsored videos", which grant coins); a stored last-claim time; probably needs a spike run to see the claim request | the claim request and the 817 reply shape beyond what we send |
| 6 | **Choice / player-pick pack** (pick 1 of N cards, rounds) | reported for objectives and edition bonus; the game has the whole screen | 402 and 404 (not run); store the offered rounds with the pack; a draw with `rounds`, `choices`, `picks`; mark the pack as choice (`IsChoicePack`, `NRND`, `NSEL`); needs a spike run first (R-038 section 2 gives field names only) | the 402 and 404 replies, what the game wants for the cards of each round |
| 7 | **Odds screen** ("View Pack Probabilities") | the real game has it; ours would be honest numbers from our config | fill `ODDS` and `ODTM` from the odds in the config, the request that the button sends is not found (R-038: none in code), so it needs a spike | request and layout |
| 8 | **Items besides players in a pack** (coins, a quick-sell coin card, cosmetics) | EA's 12-item packs held 4 non-player items | needs the card kinds our club does not store (coin card, jersey, etc.) | out of scope until the club stores items |
| 9 | Timed or event packs (start and end, countdown) | EA had many | `STRT`/`END` in config and a clock; low value for a single-player club | the "expired" popup path (`CardHouse` 46, code only) |
| not proposed | NHL Points packs, console store purchases, redeem codes, pre-order packs, power-up collectible packs, XP and #HUT99 sets | REQ-114 (no real money), no server of codes, and collectibles need sets (T-157 and REQ-024) | | |

Items 1 to 4 need only config and small changes to the existing draw and store reply code (the
game accepts the replies we already send), so they can be built as one task. Items 5 to 7 each
need a short research run first, as R-038 did. The owner decides whether 3 should follow EA's
prices (20,000 to 55,000) or stay at our small scale, and whether a "kind" is shown at all.

## Not done
- No NHL 24 table of store packs (Bronze, Silver, Gold, Jumbo and others), no list of rewards by
  Rivals, Champs or Squad Battles tier, and no pack odds numbers were found; the likely homes
  are in the game (pack probabilities screen), in EA's forum and help pages (which refused or
  timed out) and in nhlhutbuilder's pack guide (rows not visible to us).
- The pack pictures were not viewed, so which art is which kind is unknown.
- Nothing was run in the game; no request that gives packs other than the coin store was
  traced.
- hutdb.app was read only on its home page; whether it still has NHL 24 pages is unknown (its
  home page showed only NHL 27).
- Several web claims rest on search-tool summaries of pages that refused us (EA forums,
  Stevivor); they are marked reported.
