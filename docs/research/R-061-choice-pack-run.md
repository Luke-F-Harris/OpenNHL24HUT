# R-061: how the game runs a pick-one pack

Task: T-162. Date: 2026-12-11. Time spent: 1 of 1 session.
Unknowns addressed: R-058 item 6 (choice packs, commands 402 and 404).

## Question
What does the game send for a choice (pick-one) pack, what does it need back, and what makes the game treat a pack as one?

## Method
Read the game's own pack-list mapping code (disassembly kept under `.local\research\t109\`), then two agent runs of the game (game-test skill) with one made-up pick pack placed in the club's unopened packs. The club file was copied aside first and put back after. The server log of each run holds the requests.

## Evidence
- Code (confirmed): the unopened-pack and store entries are turned into the screen's pack data in one function. The pack kind is a number in the entry's `LEVL` field (our guess in R-058 was right); the game's kinds are 0 invalid, 1 bronze, 2 silver, 3 gold, 4 special, 5 points, 6 pre-order, 7 reward, 8 choice. The screen's "is a choice pack" is true exactly when the kind is 8; its rounds come from `NRND` and its picks from `NSEL`.
- Run 1 (`LEVL` 3, `NRND` 1, `NSEL` 1; the 401 reply had the choice flag `RUND` 1, `NRND` 1, `CRRD` 0, `NSEL` 1, `NCRD` 3 and all three cards): the game opened it as an ordinary pack. So `NRND` and `NSEL` alone do not make it a choice pack. (confirmed, run)
- Run 2 (same, with `LEVL` 8): the pack tile says "Choose 1 Items, 1 Selection Round"; Open now shows the three cards with the heading "Round 1 of 1 | Picks remaining: n of 1" (n counts the picks made), a pick button, then "Confirm picks" and a "Verify selection" question. (confirmed, run)
- Requests, in this order after "Yes": 404 with `CRDS` (the picked card numbers), `ENT` (the pack's ticket), `UID`; then 402 with exactly the same three fields. (confirmed, run). Our reply to 404 (the same fields as a 401 reply, with only the kept cards) was accepted. An error to 402 gave "Failed to retrieve data". The reply to 402, the same shape as the 404 one, was accepted and the kept card showed alone on the reveal screen. (confirmed, run)
- Result: only the picked card is in the club (inbox); the other two are dropped; the pack is marked opened. (confirmed, club file read after the run)

## Conclusion
- A choice pack needs `LEVL` 8 in its list entry, `NRND` and `NSEL` in the entry and in the 401 reply, `RUND` true in the 401 reply, `CRRD` 0 (R-029: not equal to `NRND`). All cards of the pack are in the 401 reply's `CDAT`.
- 404 confirms (store the picks, once); 402 follows with the same picks and wants the kept cards again, so it must be answered without changing anything. A pack that is not a choice pack gets an error to both.
- Only one round with one pick was run. Several rounds, several picks and a pick that is not the first card were not run.

## Consequences
- T-162 built as described: `choice` and `reward_only` in a pack definition, pack 31 "Player Pick Pack" (pick 1 of 3) given by the upper Rivals tiers of the top three divisions. protocol.md has the entry.

## Not done
- More than one round or pick; a choice pack in the store list (reward packs are not listed); the game's pack art for a reward pack (the picture used shows a reward-style pack art, by chance).
