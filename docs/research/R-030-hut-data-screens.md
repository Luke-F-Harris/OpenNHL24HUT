# R-030: Do the starter pack, preview and hub screens run stably?

Task: T-085. Date: 2026-12-01. Time spent: 1 of 2 sessions.
Unknowns addressed: U5 (the screens with card data; the hub and matches are not reached).

## Question
As R-016 for the screens that need card data (U5): do the starter pack, the card reveal,
the starting lineup ("team preview") and the screens after it run stably in our build,
and which of them can be reached today?

## Method
"Stable" is as in R-016: the screen appears when asked for, stays up, answers the next
button press, shows no visible rendering fault, and the emulator log shows nothing that
start-up did not already show.

1. List of screens, written before the runs: starter pack; card reveal (card by card, and
   "reveal all"); the starting lineup with every tab (R-029 and T-091 said ten, the screen
   has eleven, see 2); the tutorial popup; "Skip tutorial"; "Start tutorial" and the
   objectives screen; the hub (expected not reachable, R-034).
2. Two agent runs with the `game-test` skill at commit `c116afe`, no code changed, name
   "ggggg" and abbreviation "GGG" typed each run (R-028 section 7; nothing is saved, so
   each run starts at team creation).
   - Run A, normal settings. Two full passes: starter pack, card by card (the right
     direction button moves to the next card), lineup with every tab, popup, "Start
     tutorial" (refused, error, main menu); then Hockey Ultimate Team entered again,
     name fields, starter pack, "reveal all", lineup, popup, "Skip tutorial" (refused,
     error, main menu). 14 minutes 30 seconds of use after the first press.
   - Run B: only `blaze.component_reply_error_codes` of `config\hut.jsonc` changed, to
     `{ "2148": 0, "2168": 0 }` (R-034: empty successes for every unhandled `CardHouse`
     and `Objectives` request), restored with `git checkout` (git status clean). Starter
     pack, reveal all, lineup, popup, "Start tutorial", the objectives screen for about
     2 minutes 20 seconds, then back (circle) on purpose to record the hub crash once.
3. Pictures: the skill's screenshot, one after each step and every 40 s during waits.
   75 pictures in run A, 13 in run B. Looked at one by one (full size): the starter
   pack, the first and the last card, the lineup first and last tab, the tutorial popup,
   the second entry's screens, the errors. Looked at only as contact sheets of 3 to 7
   pictures at one third size: cards 2 to 9, lineup tabs 2 to 9, the dwell pictures, the
   objectives pictures. The picture script's sheets are session scratch, not kept.
4. A sampler (`Get-Process` every 2 s: responding, private and working-set memory,
   threads, handles, size of the emulator log) in `.local\research\t085\`.
5. Emulator log: Warning, Error and Critical lines grouped by the source line that wrote
   them, per time span, spans cut by the log size at the time of each press (the log has
   no time stamps and is written in blocks, so span edges are about 10 s off). Compared
   with the start-up span of the same run. The game's own `[Tty]` lines and the protocol
   log (`dotnet run --project src\Hut.Admin -- unhandled --log <file>`, and a short
   script listing requests) were read too.
6. After each run: `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` (both as
   part of the skill's Close, and again after run A).

The sampler and cut scripts are in `.local\research\t085\` and are not committed.

## Evidence

### 1. Runs
| Run | Protocol log session | Emulator log (`.local\logs\emulator\`) | Pictures (`.local\agent-test\`) | Time (UTC, 2026-12-01) |
|---|---|---|---|---|
| A | `20261201-200808Z-38e740` | `20261201-200811-162Z.log` | `20261201-200808Z\` (75) | 20:08 to 20:24 |
| B | `20261201-202600Z-a5696b` | `20261201-202603-181Z.log` | `20261201-202600Z\` (13) | 20:26 to 20:32 |

After run A the Close printed `run-game: OK`, exit code 0; `net-report.ps1` (strict) and
`snapshot-game.ps1 -Compare` exit 0. After run B the Close printed `net-report: OK` and
`snapshot-game: unchanged`, and `run-game: FAILED` only for the emulator's exit code
-1073741819 (the crash of section 3); the game was closed, the server stopped.

### 2. Screens visited
"Longest" is the longest single stay in one visit. "Fault" is a visible rendering fault
(missing or broken text or pictures, wrong colours, black or garbled areas) in the
pictures looked at. Card ratings (82) and the grade "Bronze" are our placeholders.

| Screen | Run | Times shown | Longest | Crash or hang | Fault |
|---|---|---|---|---|---|
| Name your team (with typed name and abbreviation) | A, B | 3 | about 1 min | none | none |
| Starter pack ("Open pack") | A, B | 3 | about 1 min | none | none; the sparks move between pictures |
| Card reveal, card by card (10 cards, goalie last) | A | 1 | about 2 min | none | none seen; see 4 |
| Card reveal, "reveal all" | A, B | 3 | 15 s | none | none seen |
| Starting lineup, tab Offense | A, B | 4 | about 3 min (4 pictures 40 s apart) | none | none seen; see 4 |
| Lineup tabs 2 to 10: Defense, Power Play, 4 Man Powerplay, Penalty Kill, 3 Man PK, 3 Man OT / 3v3 Match, Shootout, Extra Attacker, Goalies | A | each once in order (and back, with L1) | 3 to 5 s each | none | none seen at the sizes looked at; see 4 |
| Lineup tab 11, Head Coach (L1 from the first tab wraps to it) | A | 1 | a few seconds | none | a grey empty card, no name: no coach in our data; see 4 |
| Lineup, moving the highlight with the direction buttons (within a tab) | A | 3 | seconds | none | none; cards of lines 2 to 4 show other players |
| Lineup, circle (back) | A | 1 | 5 s | none | nothing happens (the screen has no back) |
| "Welcome to Hockey Ultimate Team!" popup (start / skip tutorial) | A, B | 4 | 30 s | none | none |
| "Skip tutorial": error "Failed to retrieve data" (817 refused), OK to main menu | A | 1 | 10 s | none | none |
| "Start tutorial" with 2168 refused: same error, OK to main menu | A | 1 | 10 s | none | none |
| Objectives screen (empty tabs OBJECTIVES, MILESTONES; R1 and L1 switch) | B | 1 | about 2 min 20 s | none | empty content is expected with an empty reply |
| Welcome screen and name screen entered a second time (after the main menu) | A | 1 | 1 min | none | none |
| Hub (after the popup or after back from the objectives) | B | 1 attempt | - | crash within 4 s of the press | not reached, see 3 |

Repeated entry and exit: run A went through team creation twice (the second time with
the name fields still filled in from the first), through the lineup tabs once in each
direction with a wrap-around, and left Hockey Ultimate Team twice through an error popup
to the main menu. There was no crash or hang in any of this. Each time the screen the
step expected showed within the pause of the step (the shortest pause that worked is
4 s); the pauses were not timed finer than that.

### 3. The hub: crash, once (run B)
With empty successes for every `CardHouse` and `Objectives` request, "back" on the
objectives screen starts the hub. At 20:32:22 the game sent, in 0.7 s and all answered
within 1 ms, 817, 817, 705, 702, 819 three times, 106, 918, 1021, 777 and 817 again;
at 20:32:24 the game crashed: Windows access violation, read at `0x91a07e5` with the
program loaded at `0x5120000`, which is binary address `0x40807e5`, the same as R-034
(cause there: the reply to 106 has no `CFGL` list of 145 numbers). Crash dump
`.local\emu\user\log\crash_1796157143.dmp`; the log has two `Critical` lines
(`SignalHandler`, `WriteCrashDump`). The emulator ended with exit code -1073741819 and
the skill closed the rest. 777 (`CARD` 0, `UID`) is a request R-034's list for the same
step does not hold; it is recorded in `docs/protocol.md`.
This is the only crash seen in this task. The hub itself was not shown.

### 4. Pictures: what was seen
| What | Detail | Confidence |
|---|---|---|
| Cards | name, portrait, team logo, team colours, position, five ratings and the grade text show on every card looked at; skater and goalie cards use different rating labels (the goalie's differ, as expected) | seen |
| Portraits and logos | on some cards the player's portrait shows a jersey of another team than the logo on the card (several of the ten starter cards). That is the data (portrait art against team), not a drawing fault; a different jersey colour is not what a rendering fault looks like | seen; cause not checked |
| Starting lineup tabs | eleven tabs, not ten: Offense, Defense, Power Play, 4 Man Powerplay, Penalty Kill, 3 Man PK, 3 Man OT / 3v3 Match, Shootout, Extra Attacker, Goalies, Head Coach. T-091 and R-029 said ten | seen |
| Lineup content | the same ten players appear again and again across tabs and lines (our placeholder squad); several tabs have fewer slots filled than a real lineup (for example Defense shows one left and one right defence column). Line 2 to 4 cards of the offense tab differ from line 1 | seen; placeholder data |
| Head Coach tab | an empty grey card, label "CO", no name or rating: our reply has no coach | seen |
| Animations | the glow around the selected card, the sparks on the starter pack and the reveal, the background swirl on the popup all differ between pictures taken seconds apart, so they are running | seen (that they move); smoothness not judged |
| Objectives screen | only the two tab names and an empty panel with the header and footer; no text outside the tabs | seen |
| Main menu, outside HUT | the "NHL 24" logo across "ACCESSIBILITY" as in R-016 | seen |

### 5. Process and memory
| What | Run A (14.5 min from the first press) | Run B (about 5 min) |
|---|---|---|
| "Responding" samples | all (the first 20 s of start-up, before a picture is drawn, "not responding" 7 of 39 samples, as R-016) | all |
| Private memory | 3.5 to 4.9 GB, 4.9 GB at the end of the second pass; no steady growth (up and down with the screens) | 4.2 to 4.3 GB |
| Working set | 4.1 to 4.6 GB | 3.8 to 4.4 GB |
| Threads | 77 to 86 | 78 to 85 |
| Handles | 8400 to 11300; 8900 after the last screen | 8100 to 11100 |
| Game ended | only when closed by the test (exit code 0) | crash (section 3) |

### 6. Emulator log
| What | Seen |
|---|---|
| `Critical` lines | none in run A; two in run B, at the crash |
| Warning or Error from a source that start-up of the same run did not already show | none in any span of run A (ten spans); none in the four spans of run B before the crash; the crash adds only the two `Critical` sources |
| Run A, Error and Warning lines per span | start-up 255 and 293; title to name screen 64 and 9; card reveal 54 and 10; lineup tabs 152 and 22; popup and error 45 and 5; main menu 51 and 5; second pass 39 and 4, 15 and 1, 59 and 5 (the log skips repeated lines; spans are cut about 10 s off, see Method) |
| Main sources, all spans | `Core.Linker` Resolve (start-up only), `Lib.NpParty` `sceNpPartyCheckCallback` (a console function not provided, asked all the time), `Kernel.Fs` open of loose `.lreq` screen files under `/temp0` and `/download0` (the game looks for a loose copy before the packed one; includes the lineup and card list files, as in R-016), `Lib.Net` `[HutNet]` (EA names deliberately unresolved), `Lib.Http` and `Lib.Ssl2` stand-in functions | seen |
| Words "assert", "unreachable", "access violation", "device lost", "exception" | none in run A; the crash line of run B says "Unhandled Exception code 0xc0000005" |
| The game's own `ERROR` lines | failed uploads of usage data to an EA address, blocked (as R-016) |
| Protocol log | run A: after 707, 301 and 104 only the periodic `UserSessions` 30722 command 20 (unhandled, every 5 min, before this task), then 2168 and 817 when the tutorial choices were pressed; second entry as the first |

### 7. Network and game folder
`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 after both runs: every
connection to an EA name was refused, only the usual refused router search is shown as
KNOWN, and the game folder is unchanged (9949 files).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Do the starter pack, the card reveal and the starting lineup (eleven tabs) run without crash or hang in our build? | **Yes**, in about 15 minutes of use in run A (two full passes, repeated entry and exit, each lineup tab visited, wrap-around, waits up to about 3 min) and about 5 minutes in run B | confirmed for these runs |
| Rendering faults? | None seen in the pictures looked at (the starter pack, the first and last cards, tab 1 and 11 at full size; the others at one third size). Placeholder content (82, Bronze, repeated players, an empty coach card) shows as placeholder, not as breakage | confirmed for what still pictures can show |
| Anything HUT-specific in the emulator log? | No new Warning or Error source, no `Critical` line (apart from the hub crash) | confirmed, within the limits below |
| The objectives screen with an empty reply | stable for about 2 min 20 s; refused, it shows the error and returns to the main menu | confirmed |
| The hub | **not reached**: the crash of R-034 repeats with the same address; a hub reply set is needed first | confirmed (repeat) |
| U5 as a whole | **Not determined.** The hub, the screens after it, the Auction House, packs bought later and HUT matches are not reached | |

What this evidence cannot show:
- **Animation, frame rate, flicker, stutter, sound and control feel.** Pictures were
  seconds apart; moving glow and sparks show the scenes run, not that they run smoothly.
  Nothing about sound was checked.
- Faults small enough to be missed at one third size, or in pictures not looked at
  (lineup tabs 2 to 9 and cards 2 to 9 were seen only in contact sheets, and not every
  dwell picture was compared).
- Graphics errors that are not logged (the Vulkan validation was off).
- Long use: the longest run was about 15 minutes, on one PC, with keys sent to the window.
- Behaviour with real card data (these cards are ten placeholders from a local list;
  other rarities, card types, and long names were not shown).

## Consequences
Proposed follow-ups (each needs owner approval; none added):

1. **R-034's first proposed build task (hub replies, in memory)** is still the gate for
   everything after the lineup. After it, repeat this check for the hub and its first
   screens (T-093 as planned); the starter pack screens need no work for stability.
2. **Build (small): give the starting lineup a coach card and fuller lines.** The
   Head Coach tab shows an empty grey card and Defense, Power Play and the others show few
   slots. That is a content question for T-091's placeholder squad, not an emulator fault.
3. **Spike (small): why the second entry shows team creation again.** After the
   creation the game, entered again, still shows the welcome and creation screens even
   though 301 now returns the team; the entry login's reply (R-034: success without
   `ERMC`) is the likely cause.
4. **Update the notes that say ten tabs.** R-029 and T-091's note say ten; the screen
   has eleven. Left unedited here (earlier entries are append-only).

Optional for the owner: watch the card reveal and the lineup once while playing, to judge
smoothness and sound, which these runs cannot.

`docs/protocol.md` is updated (one entry). No design or ADR change; U5 stays open.

## Not done
| Screen | Why not reached |
|---|---|
| Hub, daily reward popup, the hub's tabs, card profile and player info (R3 is not in the skill's button list), squad and lineup editing, Auction House, store, packs bought later | the hub crashes (section 3); the others lie behind it |
| Objectives with content (lists, a tutorial or milestone entry) | needs a real reply to 2168 |
| Starter pack with more than ten cards, other card types or rarities | the placeholder reply has one pack of ten Bronze cards |
| Lineup "Get started" button as a separate action | the Continue button is the same press and leads to the popup |
| HUT matches | cannot be reached; second half of U5 |
| The keyboard picture for the name | not needed; the overlay script was not used |
