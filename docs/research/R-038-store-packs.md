# R-038: The Store tab, packs and quick sell

Task: T-109. Date: 2026-12-03. Time spent: 1 of 3 sessions.
Unknowns addressed: U2 (also U4).

## Question
What do the store, buying and opening a pack, and quick sell need, with earned coins only
(REQ-021, 022, 025, 114)?

## Method
1. Static reading of the 1.60 binary (read only) and of the screen files unpacked in T-036 and
   T-070 (`ultimateteam\store.nav`, `storeservices.lua`, `store.lua`, `packselected.lua`,
   `hubsstore.lua`, `nhlpoints.lua`, `storeopennowservices.lua`, `storeopennow.lua`,
   `cardsservices.lua`; service definitions `gamemodes\service-defs\...\ut\store.json`), with
   the tools of R-007, R-008 and R-034 to R-037. New small tools in `.local\research\t109\`
   (`d.sh` disassemble a range, `w2.py` code that refers to a data range).
2. Two game runs with the game test and a **throwaway server**, as in T-107 and T-108: a copy of
   `src\` and `scripts\` under `.local\research\t109\repo\`, never committed. One added file
   reads replies from `.local\research\t109\spike.jsonc` at each request and keeps a small store
   **in memory only** (coins, unopened packs, loose cards). It drew "pack" cards from the club's
   own cards, gave them quick-sell values we chose (100, 200, 300; 150 on squad cards) and
   offered three packs (500, 1,500 and 50,000 coins). The tracked source, the settings and
   `.local\server` were not changed.
3. The club was backed up first (`hut-admin backup`). The throwaway server never wrote the club:
   `club.db` has the same sha256 after the runs as before (equal to the batch copy), so nothing
   was restored.
4. **No real-money path was followed.** "Purchase NHL Points" (the Store tab's tile and the
   store screen's square button) was never selected or pressed; what it does is read from
   scripts and code only.

| Run | Protocol log session | Pictures (`.local\agent-test\`) | What |
|---|---|---|---|
| A | `20261203-212007Z-fa407a` | `20261203-212010Z` | today's refusal, store, purchase and its refusals, opening, inbox, quick sell and its refusals, auction item |
| B | `20261203-213921Z-af4904` | `20261203-213925Z` | open refused after a purchase, unopened packs, duplicate mark, quick sell after opening, collection |

Both runs were closed normally: network report OK (strict; only the KNOWN refused router
search), game folder unchanged, emulator exit code 0.

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game running.
**Confirmed (code)**: read in program code, a message description or a screen script.
**Likely**: follows from these; a deciding step was not run or read. **Unknown**. "CardHouse"
numbers are component 2148. Every reply with content was our own invention from the binary's
field lists; what EA sent is unknown.

## Evidence

### 1. With today's server
| Action | Seen | Confidence |
|---|---|---|
| Opening the Store tab | only 702, 705, 702 (answered since T-101); tiles Store, Item inbox 0, Unopened packs 0, Purchase NHL Points | confirmed (run A) |
| Store tile | 301, then 808 refused: "Failed to retrieve data" (service `nhl:ut:store:card-pack:info-list:get`), main menu | confirmed (run A) |
| 808 answered, 2067/17 not | the same popup | confirmed (run A) |
| Item inbox (414), selecting a card (700), quick sell (403) | today unhandled, so the same popup | 700: confirmed (run A, with the store answered); others likely |

### 2. The requests
Send addresses: where the command object is created / its send method (confirmed, code).

| Step | Request | Fields seen | Job / reply handling | Confidence |
|---|---|---|---|---|
| Open the store | 301, then CardHouse 808 `storeGetPackTypes` | `GPID` 0, `LANG` 0, `ST` 0, `UID` | job `0x40e1030`; `0x41055ea` / `0x4095ce0`; reply stored at `0x4105780` | confirmed (run) |
| right after | **component 2067 `FirstPartyCommerce`, command 17 `GetConsumables`** | no fields | command names of the component: `0x51fa450`; the request's sender not traced | confirmed (run) |
| Buy with coins | 412 `purchasePack` | `PID` pack id, `CURC` 1 (coin), `AMOU` 0, `DID` 0, `SSSC` empty, `TRID` 0, `UID` | job `0x40e1b00`; `0x40e22c3` / `0x4222620`; reply `0x4106560`, status `0x4067ea0` | confirmed (run) |
| Open (at once after a purchase, no choice offered) | 401 `createPack` | `ENT` the id from the 412 reply, `PTYP` pack id, `CLNT` 0, `DCID` 0, `FVTM` -1, `UID` | job `0x40e2540`; `0x4104eed` / `0x420fce0`; reply `0x41050d0` | confirmed (run) |
| Unopened packs tile | 413 `getUnopenedPacks` | `PAGE` 0, `LANG` 0, `UID`; "Open now" then sends 401 as above | job `0x40e36f0`; `0x40e3a8a` / `0x421cca0`; reply `0x4106040` | confirmed (run B) |
| Item inbox | 414 `getCards` | `DECK` 6 (unassigned), `EXFR` 0, `PAGE` 0, `UID`; asked again after each card action there | job `0x40c4280`; `0x40c46ab` / `0x42132c0` | confirmed (run) |
| Selecting a card (opening screen, inbox, collection) | 700 `getAHPrice`, then 777 | 700: `CARD` list of card definition numbers, `UID` | `0x40be472` / `0x4212580` | confirmed (run) |
| "Send to collection" | 307 `moveCards` | `LIST` of {`CID`, `CSTT` 1, `DPOS` 1, `DTYP` 7 (collection), `FID` 0, `MKA` 0, `SRTP` 0}, `FFTP` 0, `FID` 0, `UID` | `0x40ca256` / `0x401abb0` | confirmed (run) |
| "Quick sell", then "Confirm" (the popup starts on "Cancel") | 403 `discardCard` | `CID` list of card ids, **`CRED` 0** (the game sends no price), `UID` | job `0x40c3250`; `0x40c3593` / `0x42111a0`; reply `0x41008d0` | confirmed (run) |
| Pack with choices (not offered by us) | 402 (choose), 404 (confirm picks) | `CRDS`, `ENT`, `UID` | `0x40e2a62` / `0x401b610`; `0x40e4186` / `0x401be00` | code; not run |

No request came with "View pack probabilities" in code (job `0x40e2c90` reaches no command); not
pressed.

### 3. Replies: what we sent and what is read
| Reply | What we sent (accepted) | Read by the game | Confidence |
|---|---|---|---|
| 808 `StoreGetPackTypesResponse` | `CRED`, `PREC` 0, `PTPS` list of `StorePackTypeData`, `SVTM` server time, `TOTL` unopened packs | each entry is copied into a held list by `FOLD`: **1 essentials, 2 special packs, 3 unopened, 4 NHL points** (table `0x90a1f40`); other values are dropped | 1 and 2: confirmed (run); 3, 4: code |
| 2067/17 `GetConsumablesResponse` | `CONS` empty list, `GATE` 0 (`isStoreGated`) | accepted: the store screen opens | confirmed (run); `GATE` 1 and consumables: not tried |
| 412 `PurchasePackResponse` | `CRED`, `ENT` new id, `NUPK`, `PID`, `PKQT` -1, `PREC` 0, `SRVT` | `CRED` and `PREC` become the coins and points shown; `NUPK` the unopened count; with `ENT` and `PID` the pack is added to the held unopened list; the screen gets status "OK", the pack id and `ENT` | confirmed (run: coins 10,000 to 8,500, then opening; code) |
| 401 `CreatePackResponse` | `CDAT` three cards (as in 707, plus `PRIC` and `STAT`), `CRED`, `ENT`, `NUM`, `NUPK`, `PKQT` -1, `SRVT`, in run B `DUPL` | the reveal screen shows as many cards as sent (three; the starter pack screen of R-029 assumes ten), "reveal all", then actions per card | confirmed (run) |
| `DUPL` list of {`CACT`, `CID` new card, `DBID`, `DCID` owned card} | one entry | the card carries a "duplicate" mark; its menu is the same ("Send to collection" stays and sends a normal 307). On the opening screen the menu starts at "Auction item" for any card, in the inbox at "Send to collection" | confirmed (runs) |
| 413 `GetUnopenedPacksResponse` | `CPGE`, `PAGE` 20, `TOTL`, `UNOP` list of `StorePackTypeData` with `ENT`, `FOLD` 3 | name, description and picture shown; "Open now" / "Open later" | confirmed (run B); paging: not tried |
| 414 `GetCardsResponse` | `CDAT`, `CPGE`, `PAGE` 20, `TOTL` | the inbox lists the cards | confirmed (run) |
| 700 | **empty success** | the card's menu opens: Send to collection, Quick sell (value), Auction item, Send to trade pile, Player info | confirmed (run); content: unknown (no description found) |
| 307 | empty success | accepted, then 414 in the inbox; on the opening screen the card leaves the row | confirmed (run) |
| 403 `DiscardCardResponse` | `CID` the cards removed, `CRED` the new coin total, `NMUA` cards left in the inbox | the listed cards are removed from the game's card table, `CRED` becomes the coins shown (8,500 to 8,600), `NMUA` the inbox count | confirmed (run; code) |
| 301 `DeckInfoResponse` (existing) | added `NUPK`, `NMUA` | `NUPK` 1 showed as "1" on the Unopened packs tile and the Store tab after entering again; `NMUA` is the matching inbox count | `NUPK`: confirmed (run B); `NMUA`: likely. The reply also has `UCDL` and `DUPU` (unassigned and duplicate cards), not sent |

`StorePackTypeData` as sent, and what showed:

| Fields | Value tried | Effect | Confidence |
|---|---|---|---|
| `ID`, `NAME`, `DSCR`, `ARTS` | 11 to 13, texts, `card_pack_0_0` | pack id sent back in 412 and 401; name, description (unopened packs), picture | confirmed (run) |
| `CCST` | 500, 1,500, 50,000 | the price on the one coin button; confirm popup "It will cost you ... Coins" | confirmed (run) |
| `PREC`, `DIME` | 0, 0 | **no points button and no money button** | confirmed (run; section 5) |
| `NMTL`, `NMRR` | 3, 1 | "3 Items"; rare count not seen | confirmed / unknown |
| `STRT`, `END` | 0, 0 | "No time limit" | confirmed (run) |
| `GQTY`, `USQU`, `USQR` | -1, -1, -1 | "No quantity limit". With zeros the quantity left would be 0 and the buy button disabled (`0x406713b` to `0x40671b9`, `store.lua`) | -1: confirmed (run); zero: likely |
| `FOLD`, `LEVL` | 1 or 2; 3 or 4 | list; no visible effect of `LEVL` | confirmed (run) / unknown |
| `ENT`, `AVL`, `ANIM`, `BOND`, `DCEX`, `ODDS` empty, `ODTM`, `NCRD`, `NRND`, `NSEL`, `NHLP`, `RWD`, `UOPD`, `STTE` | 0 or empty, `AVL` 1 | accepted; which are required was not tried | confirmed as a set (run) |

Card field `PRIC` (`discardPrice` in `CardData`) is the quick-sell value shown on the card's menu
and in the confirm popup (confirmed, run). The amount credited is whatever the 403 reply's
`CRED` says.

### 4. Client-side limits
Console variables registered in the binary (`0x4aed100` to `0x4aed400`), read by the Store tab's
pack and inbox counts (`0x4ba4110`): unopened packs limit 50, warning 40
(`gHut_collection_unopened_limit`, `_threshold`); inbox limit 100, warning 80
(`gHut_collection_inbox_limit`, `_threshold`). Before a purchase the store script refuses when a
count is above its limit (`store.lua`). Confirmed (code); the limits were not reached.

The game does not check the price against the coins: a 50,000 pack was sent to the server with
10,000 coins (confirmed, run). The server must.

### 5. Real money: where it could appear and why it does not
| Path | What switches it on | What we do / saw | Confidence |
|---|---|---|---|
| Money button on a pack | the pack's `CurrencyCost` text, filled only when the console store adapter says it has a product for the pack's `DIME` (`0x40672d5` to `0x40672f2`); otherwise empty (`0x4067410`) | `DIME` 0: only the coin button | confirmed (code, script `packselected.lua`, run) |
| Points button | `PremiumCurrencyCostValue` (`PREC` of the pack) not 0 | 0: no button | confirmed (script, run) |
| Console checkout | a purchase whose input holds `CardPackDimeId`, given only by the money button and the points screen; the purchase job then takes the consumable path (`0x40e1dcc`, `OnPurchaseConsumableCb`) instead of 412 | coin purchases give `CurrencyId` and no `CardPackDimeId`; 412 came with `CURC` 1, `DID` 0 | confirmed (script, code, run) |
| List of NHL points packs | only entries with `FOLD` 4 whose `DIME` the console store adapter knows (`0x4105d83`) | none sent, so the list is empty | code; likely |
| "Purchase NHL Points" (tile, square button) | opens the store's points view with that list. With an empty list on PS4 the script shows the console's "empty store" system dialog and goes back, with no purchase call (`nhlpoints.lua`); the emulator's commerce dialog is a local stub (`np_commerce.cpp`) | **not selected or pressed**. The button and the tile stay visible; nothing found removes them | script, emulator source; not run |
| Balance of points | `PREC` of 808, 412, 301 | 0: "0" points in the top bar | confirmed (run) |
| Console store web requests | made at sign-in (`/v1/users/me/container/...`, entitlements), refused inside the emulator (R-004) | both runs: none after sign-in (none when the store was opened or used), and no commerce dialog call; network reports OK | confirmed (emulator logs) |
| 2067/17 consumables | asked at every store opening | answered with an empty list | confirmed (run) |
| 1102 `synchronizeConsumables` (sends a console ticket; `0x4106b62` / `0x4096330`), 2067/6 `GetBalance`, 2067/16 `SynchronizeConsumables` | not asked in either run | leave unanswered (refused) | confirmed (runs) for not asked |

So REQ-114 can be met by the server alone: send `DIME` 0, `PREC` 0, no `FOLD` 4, an empty
consumables list, and refuse any 412 whose `CURC` is not 1 or whose `DID` is not 0.

### 6. Errors
| Refused | Effect | Confidence |
|---|---|---|
| 412 with error 329828 (`CardHouse` 5) | popup "Insufficient coin balance", back to the store | confirmed (run A) |
| 412 with error 1 | popup "Transaction incomplete ... try again later", back to the store | confirmed (run A) |
| 412 other codes | `CardHouse` 36 or 47 "out of stock", 46 "offer expired", 128 "insufficient NHL points", 461 / 462 user or device ban (`0x4067ea0`) | code |
| 401 with error 1 after a purchase | "Failed to retrieve data", main menu; the pack is still offered under Unopened packs after entering again and opens there | confirmed (run B) |
| 403 with error 198756 (`CardHouse` 3 `CARDHOUSE_ERR_PERMISSION_DENIED`) | popup "Cannot quick sell an active team item", back to the cards, nothing changes | confirmed (run A) |
| 403 with error 1 | "Failed to retrieve data", main menu | confirmed (run A) |
| 808, 2067/17, 700 | "Failed to retrieve data", main menu | confirmed (run A) |
| 413, 414, 307 | not run; likely the same popup | likely |
| 403 other codes | handled by the discard job (`0x40c7640`) and the script: ban messages and "champions points limit" | code |

No crash in either run.

### 7. Other things seen
- A card of the active lineup has a check mark and its menu in My Collection offers only
  "Player info": the game itself does not offer to sell it (confirmed, run B).
- Auction House (REQ-025), with 777 `DISA` true: the Exchange tab's tile is locked ("temporarily
  disabled") and "Auction item" on a card shows the popup "Auction House disabled", then returns
  (confirmed, runs). "Send to trade pile" is still listed; not tried (likely a 307 with another
  `DTYP`, which the server should refuse).
- After the last card of a pack opened from Unopened packs the game asks 413 again and shows "You
  have no unopened packs"; OK leads to the hub, which asks its requests again, 707 included
  (confirmed, run B).
- 30722/20 (a `UserSessions` message of the game's library) came once, unhandled, with no effect.

### 8. The three store settings (for T-089; not concluded here)
`GROUP_NAME`, `PROJECT_ID_HUT` and `CARD_PACKS` are not in our settings, so they were not sent.
With them missing, the pack list was shown, packs were bought, opened and listed as unopened.
808 carried `GPID` 0; whether that number comes from one of the three names was not traced. The
console entitlement requests at sign-in were refused as always. When the reader of R-020
(`0x8b15c10`) runs was not examined.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What does the store need | 808 with the pack list and 2067/17 with an empty consumables list | confirmed (run) |
| Buying | 412; the server checks the price, takes the coins and answers with a pack entitlement id (`ENT`) | confirmed (run) |
| Opening | 401 with that `ENT`, answered with the cards; later opening through 413 | confirmed (run) |
| Cards after opening | inbox (414) until sent to the collection (307) or sold (403); selecting one needs an answer to 700, an empty success is enough | confirmed (run) |
| Quick sell | 403 with card ids only; the server decides the value, removes the cards, credits the coins and answers with the new total; the shown value is the card's `PRIC` | confirmed (run) |
| No real money (REQ-114) | met by what the server sends (section 5); the "Purchase NHL Points" entry points remain on screen and were not tried | coin path: confirmed (run); points screen: code only |
| Can REQ-021 be met | yes, in two messages: the game separates buying (412) from receiving the cards (401) | confirmed |
| Can REQ-022 be met | yes | confirmed (run, with a throwaway store) |
| Anything but server replies needed | nothing found: no setting, no emulator change | confirmed for what was run |

### For the owner (not decided here)
1. **Buying and receiving are two messages.** REQ-021 asks for coins and cards "in one atomic
   change". Proposed: at 412, in one transaction, take the coins and **draw and store** the
   pack's cards as an unopened pack; 401 only reveals them (and moves them to the inbox). Asking
   again for an opened or unknown pack is refused. Design 3.10 then needs: `pack_open` with an
   entitlement id and an opened time, and a pile (inbox or collection) on `card`.
2. **Pack list, prices, odds and quick-sell values** are ours to invent (design 3.9): they go in
   `config\` as placeholders.
3. **"Purchase NHL Points" stays visible.** Our replies give it nothing to sell; what happens
   when it is chosen is read from the script only. Should a build task's manual run select it
   once to show it is harmless (REQ-114 "any purchase path"), or should it stay untried?
4. A card in the active lineup cannot be sold in the game; the server should still refuse it
   (error 198756), and must refuse unknown cards and cards used by any lineup.

## Consequences
- `docs/protocol.md` updated (T-109 entry).
- Proposed for `docs/design.md` (not made): 3.10 as in point 1; the PackService and
  QuickSellService take the messages of section 2; AuctionStub also covers 700 (empty success).
- Proposed tasks, in order (none added). Sizes are lines with tests and documents.

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build | Pack definitions in `config\` (price, card count, contents, quick-sell values), drawing cards from the catalog, storage: unopened packs, card pile, ledger kinds `pack_purchase` and `quick_sell`, migration; wallet and pack services with property tests (not enough coins changes nothing) (needs point 1) | medium to large, 500 to 750 |
| 2 | build (manual) | Store and buying: 808, 2067/17, 412 with the guards of section 5 and error 329828, 401 for an entitlement, 413, `NUPK` and `NMUA` in 301; run: buy, not enough coins, open, restart, unopened pack kept | medium, 400 to 600 |
| 3 | build (manual) | Inbox and quick sell: 414, 700 empty success, 307 to the collection, 403 in one transaction with error 198756 for a lineup card, `PRIC` on every card sent (707, 802, 401, 414); run: send to collection, quick sell, auction item popup, trade pile refused (REQ-022, 025) | medium, 350 to 550 |

Task 3 needs the club's card list to hold more than the starter squad, which task 1 gives. The
collection search (802) of R-037's task 3 must then list the collection pile only.

## Not done
- "Purchase NHL Points" (tile and button): not selected, by this task's rule.
- Not run: pack probabilities, choice packs (402, 404), quick sell of several cards at once
  ("multi-select", "quick options" on L3, which the test cannot press), "Send to trade pile",
  quick sell of a collection card outside the lineup, refusals of 413, 414 and 307, the pack and
  inbox limits, a restart of the game with cards in the inbox.
- The content of the 700 reply; `UCDL` and `DUPU` of 301; the sender of 2067/17; what `GATE`
  does.
- The screen pictures have a pink colour cast on cards (a fault of the emulator's video output,
  as in R-037; not investigated).
- No text in game files, logs or screens asked for any action.

## Added 2026-12-05 (T-126, the real server)
Nothing above turned out wrong. Seen beyond it:
- The opening screen cannot be left with the back button: its script (`storeopennow.lua`) switches
  the back action off and leaves only when no card is left on it. So the cards must each be sent to
  the collection, quick sold or moved elsewhere (or an error takes the player to the main menu).
- Five cards are revealed as well as three; `NMRR` 0 and an opening reply without `DUPL` were
  accepted.
- After the last card of a pack bought in the store, the game asks 301, 808 and 2067/17 and shows
  the store again.

## Added 2026-12-06 (T-127, the real server)
Nothing above turned out wrong. Seen beyond it:
- "Send to trade pile" sends no request and shows the same popup as "Auction item" ("Auction House
  disabled"). So section 7's guess of a 307 with another `DTYP` was wrong for this build: the game stops
  it before the server (the server still refuses any other `DTYP`).
- The 414 reply with `CDAT`, `CPGE`, `PAGE` 20, `TOTL` was accepted: the inbox listed the cards with the
  quick-sell value in their menu. Empty, the game shows "Inbox empty".
- The 403 reply with `CID`, `CRED`, `NMUA` was accepted: the cards left the inbox list (the game asked 414
  again) and the coins changed by the value the menu showed.
- In the inbox the card menu starts at "Send to collection", then "Quick sell" with the value.
- Cards left on the opening screen when the game is closed stay in the inbox of the saved club.
