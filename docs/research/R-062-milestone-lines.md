# R-062: why the Objectives screen showed a milestone group with no lines

Task: T-169. Date: 2026-12-11. Time spent: 1 session.
Unknowns addressed: none of U1 to U11 (answers R-059 "unknown" (a) to (d) in part).

## Question
The game showed the milestone group "CAREER" but none of its lines (first T-169 runs). What does the
game need in the 2168/4 reply, and what does the post-match "Objectives" tab show?

## Method
1. Static, 1.60 binary and the game's screen scripts, read only (working files under
   `.local\research\t169\`, using the existing `t020`, `t034`, `t035` tools and the scripts unpacked in
   T-036 and T-070): the code that turns the reply into the screen's groups (function at 0x3bc7c00;
   second pass at 0x4579b70), the field offsets of `ObjectiveInfo`, the view registration (0x4574cd0)
   and the post-match view (0x45751f0), and the scripts `hutendofgamehub.lua` and
   `hutpostgameservice.lua`.
2. One agent game run with the fixed reply (protocol session `20261212-035100Z-dd0655`, pictures
   `.local\agent-test\20261212-035100Z\`): hub, Milestones tab, two collects, one Rivals match to the
   end.

## Evidence and conclusion

### The lines (cause found and fixed; confirmed by the game run)
- An objective whose `PRNT` (parent number, offset 0x1c) is 0 is taken as the group's own objective
  (the header above the lines). Only objectives with a `PRNT` other than 0 become lines. We sent
  `PRNT` 0 for every milestone, so all of them were headers and the line list was empty; the screen
  then shows the group's "check the other groups" message.
- A group with no header objective has its lines removed too, with the text key
  `TXT_HUT_OBJ_GROUP_DATA_INVALID`. So each group needs one header and lines that name it.
- A header with `CMPL` 2 (collected) sets "no objectives left" and, unless the group is number 4 (the
  game's tutorial group), also removes the lines when the group's `STTE` is not 2.
- Fix (server only): one header of our own per group, number 1000000000 plus the group number, goal =
  number of milestones, progress = how many are finished, no reward, never "complete" (so no Collect),
  "collected" when all are. Milestones carry `PRNT` = the header's number.
- Seen in the game: header "2/8" with a bar, lines with reward text, bars and "Collect", the badge on
  the tab; collect of milestone 101 (coins 3,050 to 3,550) and 106 (to 5,050 and a Basic pack, shown
  as a badge on Store); collected lines move to the bottom as "Completed".

### The post-match "Objectives" tab (not solved; likely a game-side limit)
- After the match the tab showed only "Complete objectives to earn extra rewards!", no lines. The
  match itself was counted (play milestones went up by one).
- The screen's script asks `nhl:objectives:info:postgame:get` and reads a flat list `Objectives` from
  the answer. In the binary that view starts the job `nhl-job:objectives:info:pause:get` (the pause
  menu's), not the registered post-game job. That job asks 2168/4 and returns groups
  (`ObjectiveGroups`, `MilestoneGroups`, ...), with no flat `Objectives` list. (likely: read from the
  code, not traced while running)
- This matches the logs: command 5 `GetObjectivesPostgame`, the only reply with such a flat list, was
  never sent in any session (R-059: 218 sessions; also not in this one). At the match end only 2168/4
  came.
- So no reply or setting of ours is expected to put lines on that tab. Making it list them would need
  a change to the running game (a patch in the emulator) or a change to the game's screen files, which
  we do not touch. A patch needs the owner's approval (ADR) and a spike that first traces the path
  while running.

## Consequences
- `docs/protocol.md`: 2168/4 parent rule and the post-match finding.
- Decided by the owner, 2026-12-12: the limitation is accepted. The post-match tab shows only its
  banner and does not list milestones; they are seen and collected on the HUT Objectives screen. No
  patch and no emulator change. T-169 is closed on that basis (its check asks for the tab to be shown
  and photographed, not for it to list lines).

## Not done
- No run-time trace of the post-match view. The hub's Objectives box after collecting everything
  claimable shows empty bars (why is not read). "Collect all" (triangle) was not pressed.
- A group with all milestones collected was covered by tests only, not seen in the game.
