# R-056: Why Rivals called no penalty, offside or icing

Task: T-154. Date: 2026-12-11. Time spent: 1 of 1 session (agent runs, no Frida needed).
Unknowns addressed: U8 (settings of the Rivals match).

## Question
The owner played Rivals: an offside was not called and a slash drew no penalty. Penalties do
happen in Squad Battles (T-138, R-045). What differs for Rivals, and what must the server send?

## Method
1. Compare the match start of both modes in the protocol logs (2072/50, 2072/240, 2148/4103).
2. Look for the game's own rule names in the binary (strings, read only) and its type table of
   the Rivals "game settings" with the T-034 tool (`extract.py type Blaze::HutGameModes::GameSettings`).
3. Agent runs (our emulator, local server, Rivals, club kept and put back): read the game's own
   Rules page of the Rivals screen and the pause and setup settings screens; play one match.

## Evidence
- In Squad Battles the reply to 2072/50 carries no attributes, so the game keeps its own saved
  game rules (those of the player; the Squad Battles screens only ask for difficulty and period
  length). Penalties are called there. In Rivals the player is never asked for rules, and the
  game takes the match settings from the user state of 4103, field `GMST` (R-010, R-036).
- The type of `GMST` is `HutGameModes::GameSettings`, 37 fields. We sent six of them (`GMTP`,
  `GPST`, `LNSZ`, `PRCT`, `PRLN`, `SKLV`). The rules are separate fields we never sent:
  `ICNG` icing, `OFFS` offsides, `PENS` penalties (signed), also `FGHT` fighting, `INJR` injuries,
  `PWRL` post-whistle rules, `PNSC`/`CNSC` penalty time scaling, `TBRK` tie break, `TRZD`
  trapezoid, `MNPK` money puck rule, `WBTW` win by two, `EGCR`/`EGLM` end of game criteria. A
  field that is not sent is 0. Confirmed (type table).
- The game's Rules page (the Rules button of the Rivals screen: Gameplay style, Period length,
  Line-up size, Icing, Offside) with the old reply: Arcade, 2 minutes, 5v5, **Icing OFF,
  Offside OFF** (picture 111629-rules of run 20261211-161214Z). Changing only `GPST` to 1 gave
  "Traditional" and icing and offside stayed OFF: so the style alone does not turn them on.
  Confirmed (run).
- With `GPST` 2, `ICNG` 3, `OFFS` 1 the page showed **Competitive, Icing HYBRID, Offside ON**
  (picture 132558-rules of run 20261211-182238Z). This gives the numbers: style 0 Arcade,
  1 Traditional, 2 Competitive (3 Full sim by the order of the game's names); icing 0 off, 1 on,
  2 no-touch, 3 hybrid (order of `ICING_OFF`, `ICING_ON`, `ICING_NO_TOUCH_ICING`,
  `ICING_HYBRID`); offsides 0 off, 1 on, 2 delayed. Confirmed for icing 0 and 3, offsides 0 and 1,
  styles 0, 1, 2 (runs); the rest is the order of the names (likely). Penalties are named
  `PENALTY_SHOT`, `PENALTY_0` to `PENALTY_4`; the page does not show them. That 0 means none is
  likely (the pattern of the other fields).
- The Rivals banner of the game itself (the picture on the Rivals screen) has the small print
  "Game style: Competitive". Confirmed (picture).
- The pause menu of a Rivals match has Settings with Accessibility, Audio and visual,
  Controller, Calibration only; the setup screen's Settings has the same plus On-ice trainer.
  Neither shows game rules, so in Rivals they cannot be read there (pictures 131350, 131825 of
  runs 20261211-180806Z and 20261211-181419Z).
- Run with the fix (session `20261211-182238Z`; 2 minute periods for speed): the match started
  and ran through three periods and four overtimes with the resume patch, the clock and the
  scoreboard working, 0-0 when stopped (only "cross" was pressed; the match was not played, so
  it did not end by itself).

## Conclusion
- Cause (confirmed): the server sent a Rivals `GMST` without icing, offside and penalty fields,
  so the game used 0: Arcade style, icing off, offsides off, and (likely) penalties 0.
- Fix (T-154): the `GMST` of 4103 now also holds `ICNG`, `OFFS` and `PENS`, from new settings
  `blaze.card_house.rivals.match.icing`, `offsides`, `penalties`, and the style is 2
  (Competitive, as the game's own banner says). Values: icing 3 (hybrid, the NHL rule),
  offsides 1, penalties 2 (middle of 0 to 4). These three are a choice, see below.
- Not shown in a run: that a penalty or an offside is actually called in play (the agent cannot
  make one happen), and what `PENS` 2 means for how often. That the match uses `GMST` rather
  than the player's own settings is likely (R-010, `0x40d3090`) and fits the Rules page.
- Decision for the owner: whether hybrid icing, offsides on, penalties 2 are what they want
  (all are in `config\hut.jsonc`, section `rivals.match`).
- To confirm: play a Rivals match; in the first period slash or hook a CPU skater and let the
  puck cross the blue line ahead of the play; expect the whistle with a penalty (the penalty box
  and the power play) and an offside stop. Report if penalties come too often or too rarely;
  `penalties` can be 1 to 4.
