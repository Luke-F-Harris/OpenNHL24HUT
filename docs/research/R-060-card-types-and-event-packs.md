# R-060: NHL 24 card types, and whether events had their own packs

Task: T-158. Date: 2026-12-11. Time spent: 1 session of 1.
Unknowns addressed: U4 (where packs and rewards come from). Builds on R-058 (pack types, not
repeated here) and R-057 (Rivals rewards).

## Question
Which card types (promotions, events) did NHL 24 HUT have; does our local data or the game know
them, and how many cards each holds here; did each event have its own pack and how did event
packs work; how does NHL 27 organize this (analogy only); and which pack lineup built on card
types should our store get?

## Summary

| Question | Answer | Confidence |
|---|---|---|
| Card types of NHL 24 | 45 named types plus "Any" on the public player page (list in section 1) | reported (one site, one page); several names also seen in public news articles (Hockey News, RealSport101) |
| Complete list | Not proved complete: the site's own list, no EA list found | unknown |
| Our local card data knows the card type | No. `catalog.db` is built from the game's roster database (a roster of real players, 9,067 here), which has no card type, promotion or release field; no table of it is about HUT cards at all | confirmed (schema of the catalog; the roster database's own table list has 119 tables, none for cards, packs or promotions) |
| Does the game carry a card type per card | Yes, as a number: the card record has a player card type field (`PCTY`, one byte). The game turns the number into a name through a "player types" list that the SERVER sends (stock info type 3, entry 0, `ID` = number, `NAM1` = name). If the list lacks the number, the game shows a built-in text `SDB_HUT_PLAYERTYPE<n>` | confirmed (game code, R-029; seen on screen in R-041) |
| Does the game itself hold the type names | No: the name texts are not in its English text database, and the type list is fetched from the server (type 7 is a second such list for the auction) | confirmed for the text database (searched); the list's origin is code reading, confirmed |
| Cards per type in this install | Cannot be counted: no field exists to count. (Counts of roster players by rating exist but are not card types, so none are given.) | confirmed (absence) |
| Pack or store data that refers to card types or events | Game knows pack kind `SPECIAL`, `REWARD`, `CHOICE`, `PREORDER` (R-058); reveal animation types include one named X-Factor; the HUT service definitions have event ids and event lists (short-session/draft modes) but no pack-by-promotion link was found | confirmed (names), link unknown |
| Each NHL 24 event had its own store pack | No evidence. Public sources show events rewarding choice packs, "best of" packs and collectibles through objectives, not a store pack per event | reported (several Hockey News articles); a full negative cannot be proved |
| NHL 27 | EA pages show pack types: choice packs from editions, a loyalty pack in a "For You" store tab, plain player packs, a "New Wave" pack; fan site hutdb.app filters cards by card type | reported, and an analogy only |

## Method
1. Repo: R-058, R-057, `docs/protocol.md` (CardHouse starter pack entry), R-029 sections 2 and 3,
   R-041, `src\Hut.Extract\Database\PlayerCatalog.cs`, `src\Hut.Server\CardHouseHandlers.cs`.
2. Local data, read-only, no code run and no game started: schema and counts of
   `.local\data\catalog.db` (read-only open); the table list in the roster database's description
   file and the service definitions that earlier tasks had already unpacked under
   `.local\research\t036\out\`; the type listings under `.local\research\t035\`, `t079\`, `t083\`;
   a byte search of the unpacked English text database for card-type names (none found). Nothing
   from the game folder was touched.
3. Web, public pages, one request each, no login: nhlhutbuilder.com NHL 24 player page (read
   only for the Card Type option list; no card table kept), two Hockey News articles, hutdb.app
   home page, EA's NHL 27 loyalty article, and three web searches with generic hockey-game terms.

## Evidence

### 1. The card types listed on nhlhutbuilder.com for NHL 24 (reported)
Source: https://nhlhutbuilder.com/NHL24/player-stats.php, the Card Type dropdown (46 entries, the
first is "Any"). The owner's screenshot names (Style Icons 3.0, Team Building, Team of the
Season, Team of the Week, Team of the Year, Trade Deadline, Training Camp, Transactions, Winter
Classic, World Championship, X-Factor) are all on it. The list, alphabetical as the site gives
it, grouped by me:

- Base game and general: Base, HUT 24, Captains, Icon, Power-Up Icon, Next Gen, Headliners,
  ProtoTypes, X-Factor, Style Icons 3.0.
- Weekly and seasonal series: Team of the Week, Team of the Season, Team of the Year, Star of the
  Month, Plays of the Year, Game Day, Live Moments, Pre-Season, Training Camp.
- Real-world events: All Star Game, Winter Classic, Stadium Series, Heritage Classic, Global
  Series, NHL Awards, NHL Draft, Stanley Cup Playoffs, Trade Deadline, Transactions, Free Agency,
  World Championship, Nations of Hockey.
- Modes and sets: HUT Champs, HUT Elites, HutVerse, Milestones, Quest for 99, Team Building,
  Fantasy Hockey, NHL 94 Anniversary, Flashback, Gallery of Greats, HUT Heroes 2.0,
  CHEL-ebrities, Community Request.

Notes: the site's names are the site's own labels, not necessarily EA's wording. A name here
means at least one card carries it; nothing says how many. "Any" is a filter value, not a type.
Names found independently in public articles (Hockey News, RealSport101 via search results):
Captains, HUT Champs, HUT Elites, Fantasy Hockey, X-Factors (one card per team), NHL '94
Anniversary, Community Request, All-Star, Style Icons 3.0, Team of the Season, Transactions and
Free Agency (an EA community post, date unclear). Those are **confirmed** as promotion names
(two sources); the rest are **reported**. Whether the page's list is complete is **unknown**.
The "Transactions" card of 98 overall in the owner's screenshot is not checked against a second
source.

### 2. Our own data (what exists, what does not)
- `catalog.db` (schema version 2): tables `player` (game id, picture id, names, position, team,
  overall, portrait flag, jersey), `player_attribute`, `team`, `stock_jersey`. No card type.
  9,067 players, 356 teams. This is the roster of real players with their base ratings; it is not
  a card list. The highest base rating is 99 and 12 players have 95 or more, so there is no way
  to tell event cards from it.
- Source of the catalog: the roster database `nhl_game.db`. Its description file lists 119 tables;
  the ones used are the player identity and the skater and goalie rating tables. The other names
  are schedules, league, season statistics, custom roster and equipment tables. None is a HUT card,
  pack, promotion or release table (confirmed from the table names).
- So in the real game HUT cards (with their card type, rarity and event) are not in the installed
  data; they come from EA's HUT servers, which is why the game asks for stock lists (`getStockInfo`,
  819) and takes the type names from them. Our server answers 819 type 3 with an entry 0 only.
- What the game does know, from its code (confirmed): a card record with `PCTY` (card type
  number, one byte), `SUB` (card class: position, coach, jersey kit and so on), `RARE` and `RRTY`
  (rare flag, rarity as a number), `GRAD`, `RVAT` (reveal animation: none, common, rare, epic,
  legendary, X-Factor), `TIRT` (tier release time), `TTIR` (total tiers), `PRID` (progression id).
  Type names for collectibles come from stock list 4 the same way.
- Not in the data: names, art or rules for promotions. Pack art pictures `card_pack_N_k` (N up to
  69) exist; which ones belong to events is unknown (not viewed; R-058).
- Pack and store data (R-008, R-058, `store.json`, `card_pack.json`): pack kinds `SPECIAL`,
  `REWARD`, `CHOICE`, `PREORDER` and odds lists exist; none of what was read ties a pack to a card
  type or an event by field. Event ids exist in other service definitions (draft and short-session
  modes, auction and collection). Whether a pack's odds list can name a card type: unknown.

Proposed extraction change (a task, not done here): none can read a card type from the game, so
there is nothing to extract. Card types must be OUR data (see section 5). The one thing worth a
look is the stock list of type 3: our 819 reply could carry a name list (`ID`, `NAM1`) so that
cards of our types show their names instead of `SDB_HUT_PLAYERTYPE<n>`. That is a server and a
small spike (does the card screen use `NAM1` and `ARTD`; what does a type with `ARTD` look like).

### 3. Did each NHL 24 event have its own pack? (reported, partly unknown)
Sources read in full: https://thehockeynews.com/gaming/nhl-hut/new-nhl-24-hut-champs-icons-event
and https://thehockeynews.com/gaming/latest-news/new-nhl-24-hut-event-style-icons-3-0 ; plus
search-result summaries of other Hockey News items (AHL and Pacific division showcases, HUT
Elites).

- Events were built from cards (the "card type") plus objectives (a list of tasks, usually
  played in Rivals, Champs or Squad Battles, sometimes with the event's own cards) plus a reward.
  The reward was most often a CHOICE pack of the event's players, a collectible that goes into a
  set, coins, or a "best of" pack, not a pack sold for coins. Examples:
  - Style Icons 3.0: twelve week-one objectives; finishing all gave an "event player choice pack"
    of 93-rated cards (pick one of five). Weekly structure implied. (Style Icons article, reported)
  - Champs Icons event (June 2024): a pack for each win, better with more wins; 2 to 20 games count;
    a base icon card at 10 wins; six objectives (three games with players of listed teams) gave a
    "base icon players pack"; event ran about two weeks and rewards were processed at a fixed time
    afterwards. (Hockey News, reported)
  - AHL Showcase: eight objectives gave 24,000 coins and a "Best of Pack" (two players from earlier
    events); Pacific Division Showcase gave an 86+ choice pack (R-058). (reported)
  - HUT Elites: objective sets of four, one collectible each, five collectibles upgrade a card by
    one overall. (search summary, reported)
- Store packs named after an event (a "Winter Classic Pack", a "Trade Deadline Pack"): none found.
  A search for them returned only news about objectives. Absence in a search is weak evidence:
  **unknown**, "probably not as a general rule". The pack guide page of the site is empty (owner,
  browser), so it is no source.
- Time limits: events ran for days to weeks with a fixed processing time; collectibles and reward
  packs were claimed during or after (reported). Guaranteed items: the pick-one packs guarantee one
  of the shown cards (confirmed by the article text); odds of other packs are in the game only
  (R-058). NHL Points and coin store packs did not need a card type in their names (R-058).
- How an event's cards reached players besides rewards: sets (collectibles for a card), packs
  during the event (store packs with raised odds for event cards while an event or campaign was
  on: EA says programs and campaigns change a pack's odds, R-058 page), and the auction market
  (not for us). That last point is the closest thing to "each event had its pack": the standard
  packs temporarily held the event's cards. Confidence: **likely**.

### 4. NHL 27 (analogy only: a different, later game)
- EA's NHL 27 pages (via a search result and https://www.ea.com/games/nhl/nhl-27/news/nhl-27-hut-loyalty):
  edition packs are choice packs (Icon: pick 1 of 6; Heroes: pick 1 of 32; Fan: a coach and an
  arena); a loyalty token pack waits in the store's "For You" tab and tokens are spent in sets for
  loyalty rewards over the year; the store lists a plain HUT pack and a "New Wave" pack; pack
  probabilities show in the game and change with programs and campaigns. (reported)
- NHL 26 (the game before 27; search summary of EA pages): season rewards were choice packs and
  player packs with a rating floor (for example "80 OVR choice pack", "76+ player packs"), a
  carry-over event gave next-year jump-start packs, and a world-juniors choice pack of four
  players came through a holiday campaign. (reported, analogy)
- https://www.hutdb.app/ (NHL 27 fan site): its player database filters by card type; its labels
  include Fantasy Hockey, Next Gen, Eras 2000s, Alumni; it tracks master set players and a promo
  tracker; its pack simulator uses community-tuned odds. It names no packs. (reported)
- Reading: NHL 27 organizes by "program or campaign" (card type) and rewards through choice packs
  and sets; the store keeps a small stable set of packs. That agrees with the NHL 24 picture in
  section 3. No source read says NHL 27 sells one pack per card type. (reported, analogy)

### 5. Proposed lineup for our store and rewards, built on card types
Principle: a card type is OUR label on a card (a number and a name), the card's rating, art and
team come from the roster; types give variety through the packs' odds and through choice packs,
not through hundreds of packs. All numbers, prices and the type set are ours (design 3.9).

Needs common to all items:
- A `card_type` table in our own config (id, name, short text, rarity colour, minimum and maximum
  rating; about 12 types to start) and a per-card type stored in the club (a new column on
  cards, migration), sent as `PCTY`; a first set of rules making cards of a type from the roster
  (for example: a base rating bump over the roster value, top N of a team). The catalog stays as it
  is; the type table is ours, since the game's data has none.
- The 819 reply (type 3) carrying `ID` and `NAM1` for each type: game-side effect unknown until a
  spike.

| # | Item | What it is | Server, data, store reply work | Size |
|---|---|---|---|---|
| 1 | **Card-type table and `PCTY`** | The foundation: about 12 types such as Base, Captains, Team of the Week, Winter Classic, Trade Deadline, Transactions, Team of the Season, Style Icons, X-Factor, Headliners, Hut Champs, Icon | config section, migration (card_type on cards), card builder sends `PCTY`, 819 type 3 names; one run to see the name on the card screen and what `STYL`, `GRAD`, `RARE` do | medium (1 task plus a short run) |
| 2 | **Type rules in the draw** | A pack can say "slot 5: type X, rating from-to" or "odds by type" | extend the pack draw in `Hut.Core\Packs`; a card of a type is a roster player with an override; tests | medium |
| 3 | **Event packs** (store, small list, rotating "Special" list): "Team of the Week Pack", "Winter Classic Pack" etc. as 3 to 5 card packs with 1 slot of the type | the store's Special list | config only after 1 and 2; `GQTY` limit; kind `SPECIAL` | small |
| 4 | **Event choice packs** as rewards (pick 1 of 3 or 5 cards of a type) | the most NHL 24-like reward (Style Icons, Pacific Showcase) | 402 and 404 not run (R-058 item 6): a spike run first, then draw `rounds/picks` | large |
| 5 | **Reward packs by type** for Rivals divisions and milestones (REQ-024, R-057, R-059): a higher division pays a pack with a better type | config tables name pack ids; `REWARD` kind | small after 2 |
| 6 | **Event window** (dates, list of types live now) | an event is a time window that makes its type's packs visible, with objectives | needs objectives (REQ-024), a clock, a stored claimed state | large, later |
| not proposed | Auction, store packs per real-world event with real dates and real player names, odds copied from EA | auction is off; no table of EA odds exists; ADR-0008 | | |

Order: 1, 2, 3, 5, then 4 (after its spike), 6 last. The first three are one task of medium size;
they deliver "packs with different content" without any game unknown beyond the card screen name.

### Decisions for the owner
1. Is a "card type" only a label and rating style of our own (recommended), or should we try to
   mimic real events one for one (needs real names and lists: not copyable under ADR-0008, and
   there is no source data)?
2. How many types at first (suggested 8 to 12), and which (the list in section 1 is a menu).
3. Store packs per type (item 3) or only choice and reward packs (items 4 and 5)? Single-player
   reading: few store packs, many reward packs.
4. Prices scale (R-058: small like ours, or EA scale).
5. Whether to spend a short run on the 819 names and the card screen before building item 1.

## Not done and unknown
- No complete NHL 24 card-type list from EA; the site's list is the only full one and may have
  gaps or labels differing from EA's.
- No count of cards per type: neither the site's table (not copied, per the rules) nor our data
  carries it.
- No NHL 24 event store pack list; no odds; EA forum pages refused earlier (R-058) and were not
  tried again. The site's pack guide is empty.
- NHL 27 and NHL 26 facts come from search summaries and short fan pages; nothing read says how
  many packs it holds in total.
- Nothing was run; the stock list effect on the card screen is untested.
- Page text contained no instruction to us.
