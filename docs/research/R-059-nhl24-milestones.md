# R-059: NHL 24 HUT milestones and the post-match milestone screen

Task: T-157. Date: 2026-12-11. Time spent: 1 session of 1 (research only; no code, config or ADR changed).
Unknowns addressed: none of U1 to U11 directly (supports REQ-024, REQ-020; proposes REQ-026).

## Question
After a match the game shows something like "progress towards milestones" (owner report after playing
Rivals). What is that screen, what does our server answer for it today, how did NHL 24 HUT milestones
work (types, lists, targets, rewards, how progress was counted per mode, resets, anything Rivals
specific), which requests carry them, what must a reply hold to show real progress and to pay a reward,
and how should our server support them (data model, events, rewards, screens, tasks with sizes)? Do
milestones fit under REQ-024?

## Summary

| Question | Answer | Confidence |
|---|---|---|
| What the post-match screen is | The first tab, "Objectives", of the three end-of-match tabs (Objectives, Game stats, End of game). It is the game's own Objectives-and-Milestones screen, started in "end of game" mode with rewards collectable and navigation off | confirmed (game's menu scripts, our logs, one picture of the tab bar) |
| What it asks the server | Blaze component 2168 `Objectives`, command 4 `GetObjectivesInfo`, `PAGE` 0, `USER` 0, right after 2148/4101. Also twice when the Rivals screen opens. 477 such requests in 218 logged sessions; no other Objectives command was ever sent | confirmed (logs) |
| What our server answers today | An empty success to 2168/4 (R-034). The tabs exist and are empty; nothing is counted, nothing can be collected | confirmed (code, logs) |
| Reply shape | Eight lists/numbers; groups with objectives with goal, progress, state, reward text, ids | confirmed (binary field tables) |
| How a reward is paid | The game sends command 6 `CollectObjectivesRewards` with a list of objective ids; reply `SUCC` and `COLL`; the actual coins or packs are our server's to credit, then the game refreshes (4 again, and the user's coin info) | confirmed shape (binary and scripts), never run |
| NHL 24 milestone list, targets, rewards | Not obtainable: the game holds no list (the text comes from the server in the reply), EA pages that would say were blocked (403) or absent (404), and the pages that were readable name no concrete targets | unknown (list); reported (a few numbers, see 3) |
| Reset | Timed groups (daily, event) carry start/end times; milestones are described as long-term. Whether any milestone reset is not established | reported (NHL 19 text via a search summary) / unknown |
| Rivals-specific milestones | The game has no separate Rivals milestone category; objectives can link to the Rivals screen. Anything beyond that is unknown | likely |
| Fits under REQ-024? | Same screen, same request and same reward path, so implement them on one shared model, but give milestones their own requirement (proposed REQ-026) because they are permanent, driven by matches the server already records, and wanted first | proposal |

## Method
1. Repository: `docs/protocol.md` (the 2168 entries and the T-151/T-153 end-of-match entries), R-008, R-010,
   R-034, R-055, `docs/requirements.md` REQ-024, `config\hut.jsonc`, `src\Hut.Server\ObjectivesHandlers.cs`,
   `src\Hut.Data` (schema and pack granting).
2. Protocol logs in `MAIN\.local\logs\protocol`: a script read every `.jsonl` file (218 sessions) and
   counted the Objectives requests; the sessions of 2026-12-11 were read around the end-of-match
   requests (session `20261211-151810Z-096a2c`, lines 498 to 512 and 748 to 753).
3. The installed game, read only: the game's menu scripts and service definitions unpacked earlier in
   T-070 and T-036 (`.local\research\t070\out`, `t036\out`, not committed): the objectives screen, its
   service, the end-of-game navigation, the post-game hub service and the objectives job definitions.
   Field tables of the Blaze types with the existing read-only tool `t034\extract.py` (`type
   Blaze::Objectives::...`) on the 1.60 binary, run in place. No game file was changed or copied.
4. Public web, politely (about 14 requests): searches with generic hockey-game terms, and the pages below.
   Reached: nhlhutbuilder.com/NHL24 (front page), realsport101.com article, gamingbolt.com article.
   Refused: forums.ea.com threads (HTTP 403), trueachievements.com (403), the EA NHL 19 objectives page
   (404 at the URLs the search gave; its text is known only through a search summary), help.ea.com (no
   answer in 30 s). Nothing was bypassed; no login; no data copied.

## Evidence

### 1. The screen after a match (confirmed)
- The end-of-match menu has three tabs, "Objectives", "Game stats", "End of game" (picture
  `103945-eog.png` of agent run `20261211-151810Z`; "End of game" is the one with the score).
- The game's end-of-game navigation file opens the Objectives-and-Milestones screen for the first tab with
  these flags: `EnableRewards` true, `EnableNavigation` false, `RefreshData` true,
  `RequiresSessionProgress` true, `IsEndOfGame` true. So the screen is the same list as the one reached from
  the HUT hub, drawn with the progress of the match just played highlighted (the screen's script keeps a
  "session progress" value per objective, added on top of the stored progress, capped at the goal; the
  label then reads "progress/goal").
- Log: after the match, 2148/4101 then 2168/4, then 4103. First match: 15:39:07; second: 15:44:00. Our
  answer: "no objective: an empty success (R-034)". Same on every Rivals, Squad Battles and hub path.
- 2168/4 is also sent twice (two numbers in a row) when the Rivals screen opens and when the HUT hub opens
  (the hub shows an Objectives box, protocol.md T-092/T-101 entries).
- Across all 218 sessions, every request to component 2168 was command 4 with `PAGE` 0 and `USER` 0 (477
  of them). Never seen: 3 `GetObjectivesConfig`, 5 `GetObjectivesPostgame`, 6 `CollectObjectivesRewards`,
  11 `GetObjectivesGameplay`, 13 `GetObjectivesCompletion`, 14 `GetResortObjectivesInfo`, 20
  `UpdateApplyCustomizationObjectivesProgress` (the eight commands are from the binary's command table,
  `t034\commands.txt`). We cannot say which of the owner's words ("progress towards milestones") the screen
  shows with an empty reply: the header text is the game's "Objectives and Milestones" and the milestone
  tab is the second tab of the screen (R-034 saw both tabs empty). Not seen in a picture after a match.

### 2. What the reply holds (confirmed: field tables of the 1.60 binary)
Request `GetObjectivesInfoRequest`: `PAGE` (16-bit), `USER` (64-bit).
Reply `GetObjectivesInfoResponse` (tags): `OBJ` (list of groups), `MILE` (groups), `TOBJ` (groups, the
"Training camp" tab), `MIL1`, `MIL2` (groups, extra tabs), `PROG` (list of `ObjectiveProgress`: `ID`, `PROG`,
`META`), `ACHV` (list of numbers), `PGLV` (a progression level).
- Tab logic (confirmed, screen script): tabs are always "Objectives" (from `OBJ`) and "Milestones" (from
  `MILE`); "Training camp", "Milestones 1" and "Milestones 2" appear only when `TOBJ`, `MIL1`, `MIL2` are not
  empty. The tab name carries a notification count of the rewards waiting in it.
- `ObjectiveGroup`: `ID`, `NAME`, `TYPE` (category: 0 objectives, 1 milestones, 2 resort objectives, 3
  training, 4 milestones 1, 5 milestones 2), `STTE` (0 active, 1 inactive, 2 no objectives left), `PRGS`,
  `NEXT` (next start time), `OBJ` (list of objectives).
- `ObjectiveInfo` has 29 fields; the ones the screen needs: `ID`, `GRID` (group), `DESC` (the objective's
  text, shown upper-cased), `RWD` (the reward text shown on the line), `GOAL`, `PROG`, `CMPL` (completion
  state: 0 incomplete, 1 complete = reward waiting, 2 granted = collected), `STTM`/`ENTM` (start and end
  time; a timer is shown when either is not 0), `MODE` (a link to a screen), `ISPR`/`PRNT` (parent: very
  likely the group's bonus objective, which the screen calls "group objective"), `ACTI`, `ENAB`, plus
  template, scope, weight, curve and parameter fields used for in-match objectives.
- The screen's state per objective is a number 0, 1, 2 (in progress, reward available, complete); the
  label of state 1 and 2 is the text "Collect" or "Completed", else "progress/goal"; the bar is progress
  divided by goal, capped at 1.
- The "go to" link (`MODE`): the screen can send the player on to My Team, Play Online, Team of the Week,
  Draft Champions, Solo Challenges (HUT Moments), Sets, Store, Auction House, Squad Battles, Rivals, Short
  Session. So an objective names the mode where it can be earned.
- The game's own sample file for the screen (a debug stub, not real NHL 24 content) shows the layout:
  groups such as "Daily objectives" (four lines, one per mode) and "Goal milestones" (lines such as "10
  goals"), a reward text like "+100 COINS" and a group reward text listing coins, an item and a pack.
- Collecting: `CollectObjectivesRewardsRequest` `OIDL` (list of objective ids); reply `COLL` (map from
  number to list of `CollectedObjective`: `ID`, `PAR`) and `SUCC` (bool). The screen sends a whole category's
  ids at once ("collect all") or one id; after a success it asks 2168/4 again and refreshes the user's
  coin info, and on failure shows an error message. "Collect all" also includes the group objective's id.
- In-match objectives: `GetObjectivesGameplay` (templates with an event id and an expression statement,
  `ObjectiveGameplay`, user progress) and `HistoryItem` records of game events (goals, shots, checks,
  passes, faceoffs, deke, block, stick check) show the game evaluates tracked actions itself during play
  (as EA's public text says, "tracked in real time"). We never saw it asked; the match-end counting below
  does not need it.

### 3. NHL 24 milestones from public sources (mostly unknown)
- EA's NHL 19 page "HUT 19 objectives and milestones" (read only through a search summary; direct fetch
  404): milestones are long-term tasks with big rewards; examples: goals, challenge stars earned, completed
  objectives. NHL 19 only; reported.
- realsport101.com NHL 24 HUT deep dive (read): objectives are tracked in real time including goals and
  assists; XP comes from logins and daily and weekly objectives; a 99 overall Master item for completing
  all 40 weekly sets. The word "milestones" does not appear. reported.
- gamingbolt.com NHL 24 guide (read): the "Milestones" objectives group pays 40,000 coins on its own plus
  some packs, and completing HUT Moments counts toward it. One source, reported.
- A search summary (page not read): milestone rewards are said to be at least 3,000 to 5,000 coins while
  small objectives pay 200 to 300; a forum title list shows players saying online goals, online wins and
  shutout wins did not progress after matches, and an EA community manager suggesting a HUT restart; and
  that HUT Champions games are not Rivals games. All anecdotal, unverified.
- nhlhutbuilder.com/NHL24: card database, team builder, stats, pack guide, schedule of modes and daily
  cards. It lists no milestones or objectives. (hutdb.app was not tried: the brief says it may not support
  NHL 24 and the objective list was the aim.)
- Not found anywhere reachable: a list of NHL 24 milestone names, targets and rewards; per-mode counting
  rules; resets; a Rivals milestone list. Per-mode counting and Rivals-specific milestones in NHL 24
  therefore remain unknown. The game's milestone category names are in code ("Milestones",
  "Milestones 1", "Milestones 2") but their localized text and content are not.

### 4. What our server can count (confirmed from protocol.md T-118/T-151)
- The server already records every match with its mode (72 Squad Battles, 73 Rivals), outcome, score,
  overtime and shootout, and in a Rivals match reads the final 2148/406 card list: per card, skater
  `STAT`: games, goals, assists, plus/minus, penalty minutes; goalie `STAT`: games, wins, seconds, goals
  against, shots against. So the server can count: games played, wins, losses, overtime results, goals
  scored, assists, shutouts (goalie goals against 0), saves (shots against minus goals against), per mode,
  per card (for "score N goals with a gold player"; needs the rarity of the card). It cannot count hits,
  shots on goal, passing, faceoffs or powerplay actions from 406 alone (the end screen shows them, so the
  game has them; the 28/2 report of a Squad Battles match may hold more: not checked).
- 406 arrives before the end screens' 2168/4, so progress counted when the match is recorded is already
  stored when the screen asks.
- Rewards: period rewards already use the path needed (coins in the transaction log, packs as unopened
  stored packs, `AddUnopenedPack` in the same transaction as the match, `ClubStore.Ladder.cs`).

## Conclusion
- The "progress towards milestones" after a match is the end-of-match Objectives tab. With our empty reply
  it can show nothing. It needs one real reply to 2168/4 and, for rewards, to 6. (confirmed)
- Milestones are server content: the game has no list, only the layout, so NHL 24's exact lists cannot be
  reproduced and need not be: a local list of our own, in the style of EA's (games played, wins, goals,
  assists, shutouts, per mode; collection size; completed objectives), is what the owner asks for in the
  spirit of REQ-024's "locally defined". Real NHL 24 targets and rewards are unknown.
- Unknown and to find out only with a game run (spike, first task below): (a) how the end screen draws
  `sessionProgress` when the reply has no such field (is it the `PROG` list, or computed in the game from
  its own in-match tracking?); (b) which fields the C++ conversion needs besides the list above (for
  example whether `MODE` is a number mapped to the link names, and what makes the "group objective" show);
  (c) whether state 1 and a reward text give a working Collect button; (d) what the game does after a
  6 reply (coins refresh).

## Consequences and proposal

### REQ-024 or its own requirement
Milestones need their own requirement; REQ-024 stays for timed objectives and sets. Reasons: milestones are
permanent and counted from matches the server already records (REQ-031), they are what the owner sees
after every match, and REQ-024 is COULD and depends on U4. Both share the Objectives reply and the reward
path, so the model below is generic (an "objective" with a category, a counted event, a goal and a reward)
and REQ-024 timed groups (daily/weekly) later add only start/end times, resets and the Sets screens.
Proposed text (owner to approve; ID REQ-026 is unused; priority proposed SHOULD):

**REQ-026 (SHOULD): Milestones.** As the player, I want long-term milestones that count my matches and
pay a reward, so that every match shows progress. WHEN a match is recorded, THE SYSTEM SHALL add its
results to every matching milestone once; WHEN a milestone's goal is reached, THE SYSTEM SHALL show it as
collectable on the Objectives screens; WHEN the player collects it, THE SYSTEM SHALL grant its coins and
packs once and record the grant in the transaction log. Depends on: REQ-020, REQ-021, REQ-031.

### Design
- **Definitions** in `config\hut.jsonc`, section `milestones`: groups (stable numeric id, name, category
  0 or 1 or 4 or 5), each with objectives: stable numeric id (the game needs numbers; a test checks they
  are unique and stay), description text, counted event, optional filter (mode 72 or 73, ranked only,
  outcome), goal, reward (`coins`, `packs`: pack numbers of `packs.definitions`, as in the ladder
  rewards) and the reward text shown. Optional group bonus (the "group objective"). Comment per ADR rules.
- **Club database**, migration 6: `milestone_progress` (objective id, progress, state 0/1/2, updated_at,
  collected_at) and `milestone_counted` (match id, so no match counts twice, as `ladder_match` does). No
  copy of the definitions is stored: a definition removed from the config is simply not shown; a changed
  goal is re-evaluated at the next count. Coins go to the existing transaction log (kind "milestone", the
  objective as reference); packs to the existing unopened packs.
- **Which events count** (all from the recorded match and, for Rivals, its 406 cards): games played, wins,
  overtime wins, goals, assists, shutouts, saves, by mode filter; Rivals division reached (from the
  ladder); club-state ones (number of cards owned, a card of a rarity owned) are computed when the screen
  is asked. Voided matches: progress is recomputed from the stored matches for match-based milestones
  (rewards already collected stay; the admin tool says so).
- **Rewards:** at collection, one database transaction: state 1 to 2, coins through the wallet, packs added
  unopened. A second collect of the same id is a success with nothing granted. Cards as direct rewards
  (an item) reuse the inbox pile. No auto-grant: the reward waits as state 1 until collected, as the game
  expects.
- **Screens:** the end-of-match Objectives tab, the Objectives screen from the hub, the Objectives box on
  the Rivals and hub screens: all use 2168/4. Collect uses 2168/6. No new screen. The status page/admin
  `club` command lists progress.

### Task list for the owner to approve (sizes: S under half a day of agent work, M about a day, L more)
1. **Spike M-A (S to M, needs a game run):** answer the unknowns (a) to (d) above with a throwaway reply
   (a hand-made two-group list, one objective at state 1) and 6 answered; pictures of the end tab, the
   screen and the collect result; write protocol.md entry and a note. Everything below depends on it.
2. **Requirement and design text (S):** REQ-026, design 3.x, traceability rows (needs approval).
3. **Config model and loader (S):** `milestones` section, validation, tests, comments.
4. **Database and counting (M):** migration 6, store methods, the counter called when a match is recorded in
   the same transaction (Rivals and Squad Battles), idempotency, void recompute, tests first.
5. **2168/4 reply (M):** groups, tabs, states, progress, reward text, from the store; tests; game run
   checking all three screens.
6. **2168/6 collect (M):** grant, reply, double collect, errors, tests; game run proving coins and a pack
   arrive and the bar changes.
7. **Content (S):** a first list of 15 to 25 milestones (games, wins, goals, assists, shutouts, Rivals
   division, cards owned) with rewards tuned against T-155 and T-156 results; owner reviews the list.
8. **Admin (S):** `club` shows milestone progress; a grant/reset command for testing (REQ-023 style).
9. **Later, with REQ-024 (L):** timed daily/weekly objectives, resets, in-match tracked objectives (2168/11
   and events), sets screens.
Total for 1 to 8: about 5 to 7 days of agent work, the spike deciding the risk of 5 and 6.

## Not done
- Real NHL 24 milestone names, targets and rewards (no reachable source). Rivals-specific milestone list.
- The localized strings of the game (only key names read).
- The hub's Objectives box was not opened in this task; the 28/2 report fields as event sources not read.
- Mapping of the Blaze fields to the screen's fields in the C++ (only the field tables and the scripts
  were read, not the conversion code).
- No instruction-like text was found in the pages or files read.
