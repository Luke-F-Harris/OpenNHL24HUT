# R-048: Why a Rivals match does not start (the configure-game failure)

Task: T-141. Date: 2026-12-09. Time spent: 1 session (six game launches, eight Rivals setups, one Squad Battles comparison each in three of them).
Unknowns addressed: U9, U3.

## Question
R-047: on the Rivals setup screen, after Ready, the match start fails with the generic popup
"Failed to retrieve data" (middle number 9999, service `nhl:ut:game-setup:configure-game`).
Which check fails (message text and calling place), and which server reply fixes it? Replies first;
a memory patch or a bigger emulator change only with the owner's say-so (none was needed or made).

## Short answer
**Not determined, but narrowed a lot, and the first reading in R-047 was wrong.**
- The popup does not come from a failed check inside the game setup code. The game raises **no**
  error of its own at that point (no "missing away team info" and no other setup message). The
  popup is the result of the game **cancelling a setup job that never finished**: about 1.5 s
  after the last reply the game gives up, cancels it ("MatchmakingMatch::Cancel() request
  cancelled", raised on a match object that was never started), and leaves the group (Blaze
  4/22, reason 8). Confidence: confirmed (log of every job completion and every error, several
  runs).
- The step that never finishes is in the middle of the game's own setup pipeline, right after
  the game-settings defaults are written and before the starting lines are made. A working
  Squad Battles setup goes straight on there (within 40 ms); Rivals sits idle for 1.1 s and is
  then cancelled. Why it sits idle is **unknown**. No server reply tried changes it (section 4).
- Nothing says a memory patch is needed; nothing says it is not. The next step is a tracing job
  (section 7, task 1), not a build task.

## Method
No emulator change, no memory patch, no change to the game folder. A small read-only look at the
**running** game with Frida (the instrumentation tool that is already part of the REA tool set on
this PC; nothing was installed): it puts temporary hooks on a few places of the game's own code
that only read arguments, and they vanish when the game closes. This is the "log line where the
game raises its setup errors", done from outside, so our emulator build stays as pinned. Nothing
from it is committed; the scripts are under `.local\research\t141\` (`hook.js`, `jobs.js`).

Addresses are the 1.60 binary's own (load base 0); the program is loaded at a different base in
every run, found at the start by searching for a known text:

| Address | What it is (likely, from code and calls) | Used to log |
|---|---|---|
| `0x78310a0` | the one function that builds a job's error: code in `edx` (always 9999 = `0x270f` for the "Internal error." kind), title in `rcx`, message text in `r8`; it ends in `0x7830bf0` | every error with its message |
| `0x7830bf0` | the one function that completes a job with a yes/no (`esi`) and a result | every job completion, failed or not, and the calling place |
| `0x3bb27b0` | `MatchmakingMatch::Cancel()`, raises its error when the match object's state is -1 (never started) | the cancel |
| `0x4b8e250` | `UtGameSetup::ConfigureGameCallback1` (the big step that builds the setup for the match) | when it starts |
| `0x78176f0` | "get another job's output by its name" inside a job graph | which jobs the step uses |
| `0x78307d0` | registers a named game-internal service (names such as `nhl-data:...` and `nhl-job:...`) | what the services are |

Setup: the throwaway server of R-047 (`.local\research\t140`, never committed), its Rivals
settings as in R-047 run F, the game-test skill for the buttons, the saved club backed up and
put back (section 6). Frida was attached after the HUT hub was up and detached (session closed)
before every game close.

| Run | Protocol log session | What it was |
|---|---|---|
| G | `20261209-194301Z-f8b8c5` | Rivals setup three times (error log), then Squad Battles as the working comparison |
| H | `20261209-200323Z-68b71f` | Rivals screen with real 4102 and 4100 replies and `PLGM` filled in (Play now dead, as R-047 section 5) |
| I | `20261209-200822Z-730f5c` | Rivals setup, real 4102 and 4100 replies, `PLGM` empty, job and error logs; Squad Battles again |
| J | `20261209-203044Z-95e883` | Squad Battles, job completions logged |
| K | `20261209-203626Z-d802e0` | Rivals setup, job completions logged |
| L | `20261209-204155Z-109645` | as K, Rivals "gameplay style" 1 ("Traditional" on the screen) instead of 0 ("Arcade") |

## Evidence

### 1. What the errors are (runs G, I, K)
All failed jobs go through `0x78310a0`: in every run, every failed completion (`esi` 0 at
`0x7830bf0`) had its caller there, so the error log is complete for jobs. Between pressing Ready
on the CPU side and the popup there are only these errors:

| Error text | Calling place | In a working Squad Battles run too? |
|---|---|---|
| "Get seed failed." (and, earlier on the same screen, the same text five times more) | `0x35a039d` (the game's own data service `nhl-data:online-session:game-attributes:seed:get`, handler `0x35a0290`) | yes, at the same moments |
| "Get game attributes failed." (twice) | `0x35a0008` (service `...:game-attributes:info:get`, handler `0x359fe40`) | yes |
| "MatchmakingMatch::Cancel() Matchmaking request cancelled" (twice) | `0x3bb2871`, match state -1 | no |

The first two are the game asking for the attributes and seed of "the current game" through its
own local services, which find no game object; both read a pointer that is 0 on this screen in
both modes. They are harmless: Squad Battles logs the same two and starts. **Confidence:
confirmed.** The memory scan of R-047 section 4 had found a left-over "missing away team info" text;
it was never raised in any of these runs (the starting-lines fix of R-047 removed it). Earlier
guesses about the error text ("Could not find required lines" and similar) are not supported.

The cancel is raised by the game tearing the setup down: it comes about 1.5 s after the last
reply (4114 of the other side) and 0.07 s before the game's own leave request (4/22 `REAS` 8).
It is therefore the **result**, not the cause. **Confidence: confirmed** (several runs, same
timing: 1.2 to 1.6 s).

### 2. Where Rivals and Squad Battles part (runs J and K, jobs logged)
After Ready both modes run the same steps up to and including the big setup step
(`ConfigureGameCallback1`, `0x4b8e250`), the two harmless "Get ..." errors and the game-settings
defaults (`GameSettingGeneral::DefaultValuesSet`, around `0x34b9670`). Then:

- Squad Battles: within 3 to 40 ms the settings are written (`GameSettingGeneral::InfoSet`,
  `0x34be616`), the data jobs follow (`0x34dc4c0`, `0x453a2a5`), and the job that makes the starting
  lines (`0x3bed259`, in the job at `0x3becd50`) and the lines and strategies jobs complete. The
  game then asks 150 (`PRST` 4) and the match starts.
- Rivals: nothing completes for **1.1 s**. Then a burst of completions (the settings jobs now),
  the two cancel errors, the leave request and the popup. The starting lines job is never reached.

**Confidence: confirmed** for the order and the gap; **unknown** why the step waits.

### 3. Differences in what the game asks (protocol logs)
| | Squad Battles | Rivals |
|---|---|---|
| after 440 (`GSTA` 8) | 707 for the opponent (`TYPE` 1, `SQID` 11), 4114 opponent, 4114 own, then 150 | 4114 own, 707 for the opponent (`TYPE` 0, `SQID` 0), 4114 opponent, then nothing |
| the player's side | away (`teaminfo_1` is the player) | home (`teaminfo_0` is the player), by the game's own choice |
| 2072/380 `CHAL` | sent | not sent |
| 2072/370, 2072/400 | for both sides | for the player's side only (the server writes the other side) |
| attributes of the group (16 keys) | same keys | same keys |

Confirmed (runs). Which of these matters is unknown. The Rivals setup reads `CurrentDivision`,
`DivAssetId`, wins, losses, overtime losses of both users (the 4114 replies) while building the
setup (`0x4b928ec`, `0x4b931cc`); no error is raised there, and both jobs complete.

### 4. Server replies tried (nothing changed the result)
| Change | Result |
|---|---|
| 4102 and 4100 answered with content (tiers, ten divisions with `ASST` 1 to 10, `DVID` 1) instead of refused (runs H, I, K, L) | Rivals screen shows the division badges, the rewards box fills, the errors "UTRivals::RanksInfoGetReady() error" and "DivisionsInfoGetResponseReady() error" (code 1150) stop. Same popup after Ready. The refusals of R-047 are therefore **not** the cause. Confirmed |
| `PLGM` filled in (four tabs) | Play now is dead (run H), as in R-047 section 5; with 4102 and 4100 answered it is still dead and the game did not ask 4100 at all. Unknown why |
| Rivals game settings `GPST` 1 (screen says "Traditional" instead of "Arcade") (run L) | same popup, same timing |
| everything of R-047 (opponent team attribute, starting lines `4,0`, strategies, `challengeinfo`, team form, division number in 4114) | same popup |

### 5. What is not the cause (each by a run)
The two "Get ..." errors; refused 4100 and 4102; the Rivals state; `GPST`; the starting lines of the
other side (the attribute is read and no error is raised); the strategies; the form of the team
attribute; the 4114 replies (both answered at once; no error); a missing error text. Confirmed.

### 6. Safety, club and settings
- Frida only read memory and registers of the running game and was closed before every game close.
  The game folder was unchanged (`snapshot-game.ps1 -Compare` exit 0 after the runs).
- The emulator's network switch stayed off after every run; `net-report.ps1` (strict) exit 0 after the
  runs (only the known router search, KNOWN); no connection outside this PC.
- The Squad Battles comparison runs (G, I, J) registered a match in the saved club; each time the
  club was put back with `Hut.Admin restore` from `.local\owner-test\2026-12-08\club-before-t140.db`
  and the hash was checked (sha256 `06997d2d...`, the owner's club) at the end. The Rivals runs write
  nothing.
- Changed for the runs and put back: `.local\research\t140\t140.json` and the `gameplay_style` in the
  copy `.local\research\t140\hut.jsonc` (both throwaway, never committed). The emulator's own
  `config.json` (`vblank_frequency` 144, network off) was not touched.
- No emulator change was made (the task allowed a small logging change; it was not needed).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Which check fails, and where? | None raises an error. The setup pipeline stalls after the game-settings defaults and before the starting lines; after about 1.5 s the game cancels it and leaves | confirmed (that and when); unknown (why it stalls) |
| Is the text "missing away team info" (R-047) the cause? | No. It is not raised in any of these runs | confirmed |
| Is there a server reply that fixes it? | None found. Tried: see section 4 | confirmed (those did not) |
| Is a patch or an emulator change needed? | Not shown to be; not shown not to be | unknown |
| Does the match start? | No (eight Rivals setups) | confirmed |
| Does it play and what is reported (2188/8, 28/2)? | not reached | unknown |
| REQ-054 | kept: one user, a CPU side supplied by our server, no matchmaking request | confirmed |

## Not determined (what the next spike has to find)
1. What the pipeline step after the game-settings defaults waits for in Rivals and not in Squad
   Battles. Candidates, none tested: a notification the game expects from the group (Squad Battles
   gets none either, so unlikely); the player being the home side (the one visible difference that
   changes the order of the game's own requests); the Rivals state values `GMTP`, `NMGP`, `REMN`
   (the screen shows 0 games remaining although `REMN` is 10; unknown whether the setup checks it);
   a Rivals-only job in the big setup step that never reports back (jobs `nhl-job:ut:rivals:...`
   completed, so less likely).
2. Why Play now is dead when the four tabs are shown.
3. Whether a Rivals match plays and what it reports afterwards.

## Proposed next tasks (not added; for the owner), in order
1. **Spike, small to medium (1 session): which step of the setup pipeline stalls.** With the same
   Frida look, log the start and the end of every job in the pipeline (not only the end) and the
   thread's calls between the last completion and the cancel, in Rivals and in Squad Battles, and
   compare. Output: the name of the job that never ends, and what it waits for. Then try the reply
   or setting that feeds it (about six to eight runs). If it needs a patch or a bigger emulator
   change: stop and ask.
2. If it is the side: **spike, small**: make the player the away side (server-written team and
   controller attributes) and see whether the Rivals setup then behaves like Squad Battles.
3. Then the build tasks of R-047 (Rivals match start, result path, screen content), unchanged, still
   unordered until 1 is done. R-047's estimate for the match start (medium) stays.
Option for the owner (ADR-0009): if the spike in 1 also ends without an answer, stay with Squad Battles
as the match mode and drive the Rivals screen's numbers from its results; "Play now" in Rivals then
does not start a match.

Proposed for `docs/design.md` (not made): 3.8, Rivals up to the setup screen [C], the start [U]
(unchanged from R-047); add the method of this finding (a read-only Frida look at the running game)
as a tool for later spikes; U9 stays "partly".

## Traps for later tasks
- The game's "Get seed failed" and "Get game attributes failed" lines are normal; do not chase them.
- A job's error and the popup are not the same moment: look at the last job that did not finish, not
  at the last error.
- Frida hooks must be removed (session closed) before the game is closed; the module base changes
  every run; never keep a hook in a committed script.
- The Squad Battles comparison run changes the club; restore it every time.

## Working files
`.local\research\t141\` (never committed): `hook.js` (error log), `jobs.js` (job completions),
`rivals_jobs.txt`, `sb_jobs.txt` (named job references of run I), `rivals_req.txt`, and the
disassembly notes of the earlier session (`.local\research\t140\*.asm`).
