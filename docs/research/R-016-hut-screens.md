# R-016: Do the Hockey Ultimate Team screens run stably in the emulator?

Task: T-040. Date: 2026-11-30. Time spent: 1 of 2 sessions.
Unknowns addressed: U5 (the menu half; matches are not covered).

## Question
Do the HUT screens that can be reached run stably in our build (U5)?

## Method
"Stable" here means: the screen appears when asked for, stays up, answers the next
button press, shows no visible rendering fault, and the emulator log shows nothing that
the same run did not already show outside HUT.

1. List of screens from R-028 section 1, written before the runs (welcome, name your
   team, both keyboard uses, the field message, the error popup).
2. Three agent runs with the `game-test` skill at commit `1f67fd7`. No code was changed.
   - Run A, normal settings: main menu for about 5 minutes as the comparison, then the
     screens, with long waits and 16 entries and exits.
   - Runs B and C: only `blaze.card_house.login_error_code` of `config\hut.jsonc` was
     changed, to 5834852 (B) and 5769316 (C), two numbers R-027 read in the code as
     leading to other entry screens. Restored with `git checkout` afterwards.
3. Pictures: the skill's screenshot, one per step and every 15 to 30 s during waits; the
   keyboard with a session script that sends the emulator hotkey `lalt, f12`.
4. A session script sampled the game process every 2 s (alive, "responding" to Windows,
   memory, threads, handles, log length). Repeated steps were driven by a script that
   pressed one button, took pictures until the expected screen matched a reference
   picture, and stopped if it did not. Part of the pictures was looked at by eye (every
   screen of section 2 at least once, many as contact sheets: several pictures on one
   page, reduced in size); the rest only by pixel comparison, or not at all (some of
   the popup cycles and the waits after them).
5. Emulator log: Warning, Error and Critical lines grouped by the source line that wrote
   them, per time span; spans after the HUT entry compared with start-up plus main menu
   of run A. Game's own output lines (`[Tty]`) and the protocol log were read too.

The session scripts are in the session's scratch folder and are not kept.

## Evidence

### 1. Runs
| Run | Protocol log session | Emulator log (`.local\logs\emulator\`) | Pictures (`.local\agent-test\`) | Time (UTC, 2026-12-01) |
|---|---|---|---|---|
| A | `20261201-004528Z-9c8791` | `20261201-004530-678Z.log` | `20261201-004528Z\` (182) | 00:45 to 01:22 |
| B | `20261201-012233Z-97c978` | `20261201-012235-939Z.log` | `20261201-012233Z\` (13) | 01:22 to 01:27 |
| C | `20261201-012712Z-4eaf14` | `20261201-012715-406Z.log` | `20261201-012713Z\` (49) | 01:27 to 01:40 |

After each run `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0.

### 2. Screens visited
"Longest" is the longest single stay. No visit had a crash or a hang. "Fault" means a
visible rendering fault (missing or broken text or pictures, wrong colours, black or
garbled areas) in the pictures looked at.

| Screen | Run | Times shown | Longest | Crash or hang | Fault |
|---|---|---|---|---|---|
| Welcome to Hockey Ultimate Team | A, B | A 16, B 1 | 5 min | none | none |
| Name your team | A, B, C | A 16, B 1, C 1 | 2 min 30 s | none | none |
| On-screen keyboard, team name (emulator's own) | A, B | A 20, B 1 | about 90 s | none | none; see 4 (circle) |
| On-screen keyboard, abbreviation | A, B | A 4, B 1 | about 20 s | none | none |
| Field message "Team name too short" | A | 1 | seconds | none | none |
| Popup "Failed to retrieve data" (9999) after "Open starter pack" | A, B | A 4, B 1 | 2 min 50 s | none | none; see 4 (height) |
| Welcome with "Upgrade from Gen4" / "Create new HUT team" | C | 5 | 70 s | none | none |
| Popup "Create new HUT team" | C | 2 | seconds | none | none |
| "Transfer progress", page 1 | C | 3 | 60 s | none | none |
| "Transfer progress", page 2 (three choices) | C | 3 | 45 s | none | none |
| Popup "Confirm progress transfer" | C | 1 | seconds | none | none |
| Popup "Attention: transfer has failed" | C | 3 | 30 s | none | none |
| Popup "Skip progress transfer" | C | 1 | seconds | none | none |

The last seven exist only because of the changed setting of run C; a normal run today
never shows them.

Repeated entry and exit (run A): 16 entries from the main menu and 16 returns to it (10
with circle on the name screen, 4 through the error popup, 2 through circle on the
keyboard). 10 plain and 3 popup cycles ran under the checking script; its one stop was
the popup's height (4), not a missing screen. In the cycles the welcome screen matched
within about 10 s of the press, the name screen, popup and menu within about 7 s. These
times include taking the picture, so they are upper limits.

### 3. Process and log
| What | Seen |
|---|---|
| "Responding" samples | all, in all runs, after the first 20 s or so of each start (before the first picture is drawn) |
| Game ended | only when closed by the test; emulator exit code 0 in all runs |
| Memory, run A | private 4.2 GB on the main menu before HUT, then between 3.2 and 4.2 GB, 3.6 GB at the end; working set 3.7 to 4.4 GB; no steady growth |
| Handles, run A | 8300 to 10500, back to 8700 at the end (8600 before HUT) |
| Processor, run A | 0.9 to 1.1 cores on HUT screens, 1.2 on the main menu before, 1.3 after |
| `Critical` lines | none in any run |
| Warning or Error from a source not seen before the HUT entry (run A) | none |
| Sources in runs B and C not in run A | none |
| Graphics (`Render`, `Render.Vulkan`) warnings and errors | start-up only; none after the main menu appeared |
| Words "assert", "unreachable", "access violation", "device lost", "exception" | none |
| Server logs | no error, exception, fail or warn line |

Run A, `Error` and `Warning` lines per span (the log skips repeated lines, so these are
lower limits):

| Span | Length | Error | Warning |
|---|---|---|---|
| start-up | 80 s | 168 | 279 |
| main menu before HUT (comparison) | 5 min 20 s | 739 | 36 |
| welcome | 5 min 20 s | 1050 | 22 |
| name screen | 2 min 40 s | 155 | 10 |
| keyboard and typing | 4 min 40 s | 616 | 19 |
| error popup | 2 min 50 s | 431 | 12 |
| entry and exit cycles | 12 min | 2798 | 63 |
| main menu after HUT | 2 min | 695 | 8 |

Where they come from, in HUT and on the main menu alike:

| Source | Meaning |
|---|---|
| `sceNpPartyCheckCallback` (`Lib.NpParty`), most lines | a console function the emulator does not provide, asked all the time |
| `Lib.Http`, `Lib.Ssl2` | stand-in functions used by the game's own web requests |
| `Lib.Net` `[HutNet]` warnings | EA names deliberately left unresolved |
| `Kernel.Fs` "file does not exist" for `.lreq` files under `/temp0` and `/download0` | the game looks for a loose copy of a screen file before its packed one; likely harmless (start-up does the same). In HUT this includes the HUT and keyboard files |

In run A the game's own `ERROR` lines from the HUT entry on are all failed uploads of
usage data to an EA address (blocked). Other such lines are about further refused EA
lookups before it; runs B and C show the same kind.

### 4. Things noticed
| What | Detail | Confidence |
|---|---|---|
| **Circle on the keyboard sometimes also leaves the screen behind** | 4 tries in run A: twice only the keyboard closed (01:19:03, 01:19:33), twice the game also left the name screen for the main menu (01:01:49, 01:19:51; each sent `CardHouse` 102 `logout`). The log says "ImeDialog Cancel" all four times. No crash | seen; cause likely: the emulator closes the keyboard on the press (`ime_dialog_ui.cpp`, `FinishDialog`) while the button is still held, and the game may then read it. Not shown; a real controller was not tried |
| Popup drawn at two heights | the same error popup sits 27 pixels (of 1080) lower in some showings (3 of the 5 measured in A and B at the lower place) than in others (R-028's run: higher). Text complete both ways | seen; cause unknown |
| Main menu, outside HUT | the bottom tile draws the "NHL 24" logo across the word "ACCESSIBILITY", in every picture | seen; whether the game or the emulator intends it is unknown |
| Screenshot not delivered, outside HUT | once on the main menu (run A, 00:48:54, game responding, next try worked) and once during start-up of run B | seen; cause unknown |

### 5. What runs B and C showed about the entry (protocol)
| What | Confidence |
|---|---|
| 5834852: welcome, name screen and the creation error as with 67684; **no warning popup**. `nameyourteam.lua` shows it only when an old team name was handed over, which our empty replies do not do. This corrects R-028 section 1, which lists the warning as leading to the name screen | run; script (the condition) |
| 5769316: welcome with the two transfer choices | run |
| "Transfer" and "Skip" send `CardHouse` 109 (`TRAC` 1 and 0, `UID`), refused by our default error | run; meaning of `TRAC` inferred |
| Refused 109: from the welcome screen's "Create new" popup the game goes on to the name screen; from the transfer pages (transfer or skip) it shows "transfer has failed", whose cancel returns to the main menu. "Transfer later" sends no 109 and returns to the main menu | run |

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Do the reachable HUT screens run without crashing or hanging? | **Yes**, for the screens of section 2, in about 40 minutes of HUT use over three runs (with the short returns to the main menu), including repeated entry and exit | confirmed for these runs |
| Rendering faults? | None seen in the pictures | confirmed for what still pictures can show |
| Does the emulator log show HUT-specific trouble? | No new warning or error source, no `Critical` line | confirmed, within the limits below |
| Anything unstable? | No crash. One input fault: circle on the keyboard can leave team creation (2 of 4) | seen; cause likely |
| U5 as a whole | **Not determined.** The screens with real card data (starter pack, preview, hub) and HUT matches were not reached | |

What this evidence cannot show:
- **Animation, frame rate, flicker, stutter, sound and control feel.** Pictures were
  seconds apart. They show that the welcome screen and menu change over time and that
  screens answer presses, no more. The name screen and popups gave identical pictures
  while idle, which looks like a still background; that it should be still is not shown.
- Small faults, or faults in pictures not looked at: many were checked reduced in size,
  by a similarity script, or not at all.
- Graphics errors that are not logged: the log's Vulkan validation (an extra checker of
  graphics calls) was off (`vkValidation: false`).
- Long use: the longest stay was 5 minutes, the longest run 37 minutes, one PC, one
  controller input method (keys sent to the window).

The one HUT crash seen so far (R-027 section 5) happened with empty success replies on
the way to the hub; it is explained there by missing data and was not repeated here.

## Consequences
Proposed follow-ups (each needs owner approval; none added):

1. **Spike: repeat this check on the data-heavy screens** (starter pack and card reveal,
   team preview, hub) once the server can show them. This is where U5's risk is.
2. **Spike (small): circle on the on-screen keyboard.** Repeat with a real controller
   (owner) and, if it also leaves the screen there, find where the emulator lets the
   press through.
3. R-028's optional task (the game test pictures the keyboard) would have replaced the
   session script used here.

Optional for the owner: watch the welcome screen once while playing, to judge
smoothness and sound, which these runs cannot.

`docs/protocol.md` is updated (the two error numbers, 109). No design or ADR change.

## Not done
| Screen | Why not reached |
|---|---|
| Starter pack, card reveal | needs a successful team creation login; one setting answers both logins, so it cannot differ from the entry (R-028) |
| Team preview, card profile, tutorial popup, objectives, hub | after the starter pack; a successful entry login with empty data crashes the game (R-027) |
| Banned popups | need a success reply holding a code; no setting sends that |
| Invalid-team popup | R-027: no error number leads to it |
| Old-console warning popup | needs a transferred team name (section 5) |
| Successful transfer | needs a reply to 109 that no one has read |
| Name screen popups for profanity, name exists, account limit, ban; the checking spinner as a stay | need another reply to the creation login only |
| HUT matches | cannot be reached; second half of U5 |

R-015's and R-028's other ways into HUT (the Online tab) were not used; every entry was
from the main menu's first tile.
