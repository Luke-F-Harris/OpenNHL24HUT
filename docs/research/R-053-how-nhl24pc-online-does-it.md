# R-053: How the nhl24pc online-play repositories do it

Task: T-146. Date: 2026-12-10. Time spent: 1 session (source reading only, no game run).
Unknowns addressed: U9, U3, U7 (in part).

## Question
How do `TannerHollis/nhl24pc` (branch `online-play`) and `TannerHollis/nhl24-online` get an
online match to start, pause, resume, finish and report? What of it applies to our Rivals CPU
match that stays paused (R-052)?

## Short answer
**They make two copies of the game play each other, human against human, and their server
pretends to be EA's "dedicated game server": it passes every frame of controller input between
the two games.** With that connection up, the game's own matchmaking finishes normally, and
pause, intermissions and the final horn work as on the console. There is no CPU opponent, no
Rivals and no one-player mode in it.

Most of that is exactly what REQ-054 and ADR-0009 forbid. **But their research notes contain a
lead that fits our rules:** one of their own intermission hangs, with a screen that never comes
back, was the game waiting, before it handles "resume", for every background request of the
menus to finish, while one matchmaking request was still open and would never finish. We have
exactly such a request: the matchmaking operation that opens when the game creates its Rivals
game and, with one player, never ends (R-051 section 1). Squad Battles has none, and resumes.
**That this is our hang is not shown.** It can be checked in one short read-only game run.

## Method
- Both repositories cloned to `.local\research\t146\` with `GIT_LFS_SKIP_SMUDGE=1` and no
  submodules. Read only: nothing was built or run, no server they mention was contacted, no
  game file or release was downloaded.
- `nhl24pc` at `c581775d` (4,495 commits; one branch, `online-play`). Its own work is the 11
  commits after upstream `54946a56` (HajDEO v0.9.5).
- `nhl24-online` at `40cdef5` (3 commits; one branch, `main`).
- Read-only static check of their addresses against our two copies of `eboot.bin` (1.00 and
  1.60), with `.local\research\t020\scripts\ps4elf.py` and two scripts in the session's
  temporary folder: function starts and strings at their addresses, then each 1.00 function
  searched for in 1.60 by its bytes with the address fields ignored.

Paths below: `O:` is `nhl24-online`, `E:` is `nhl24pc`. `notes-*.md` and
`blaze_standin.py` are in `O:blaze\`. Their notes mark their own claims verified or guess; a
claim of theirs that we did not check is at most **likely** here.

## Version: their addresses are for 1.00, not our 1.60
**Confirmed.** Their README names title `CUSA37933` but no app version. At their addresses
our 1.00 binary has function starts and the strings they quote; our 1.60 binary does not.
Every address in their repositories must be translated. The ones that matter, each found
exactly once in 1.60:

| What (their name) | 1.00 | 1.60 |
|---|---|---|
| wait for the menus' open requests to finish (`WaitForServiceRequestToCleanup`) | `0x556d6b0` | `0x5590cc0` |
| start of one such request | `0x551fc40` | `0x55443e0` |
| pause listener, "pause state changed" | `0x5588980` | `0x55b0b20` |
| pause listener, "forced resume, prepare" | `0x55888e0` | `0x55b0a80` |
| receive of the game-to-game match messages | `0x5024ff0` | `0x504a130` |
| network game enters post-game | `0x503a570` | `0x505f930` |
| online report module, start | `0x51762e0` | `0x519a890` |
| a user left the network game | `0x50381d0` | `0x505d370` |

## How they do it

### 1. Parts, and what kind of change each is
| Part | Kind | Where | Confidence |
|---|---|---|---|
| Blaze replies and notifications: lobby, matchmaking, game, GameSetup | server (Python) | `O:blaze/blaze_standin.py` | confirmed (read) |
| "Dedicated server": a UDP service speaking the game's three network layers (encrypted tunnel, reliable link, game link) and forwarding input | server | `blaze_standin.py` `DedicatedServer`, `O:blaze/rebroadcaster.py` | confirmed (read) |
| Network "cable in", every host name answered locally, other addresses refused, signed-in PSN user, two copies on one PC | emulator | `E:src/core/libraries/net/net_trace.*`, `net.cpp`, `network/netctl.cpp`, `network/http.cpp`, `np/*` | confirmed (read) |
| Accounts, a second machine as server, network overlay, GPU fixes | emulator | `E` commits `50d6ccd8`, `17c3ecf5`, `8cece29d`, `f0a4d069` | confirmed (read) |
| Final score: two breakpoints that read the score from memory and send it to the server (off by default) | emulator reading game memory | `E:src/core/port_score_report.*`, `signals.cpp`, commit `e0dbad50`; 1.00 addresses, and it switches itself off if the function start differs | confirmed (read) |
| Debug breakpoints, memory watches, a button autopilot, all off unless an environment variable is set | emulator | commit `2f045fd4` | confirmed (read) |
| Changes to the game's code for online play | **none**. The only patch file is the upstream replay-compression fix, unchanged | `E:game_patches/nhl24.xml` | confirmed (diff against upstream is empty) |

### 2. Setting up a match (topology 1, "dedicated server")
Where: `blaze_standin.py` `match_game_setups`, `game_manager_mesh_endpoints_connected`,
`complete_linked_joins`, `_player_loaded`; the timeline table at the end of
`notes-threes-ui.md`. Confidence: confirmed that the server does this; likely that the game
needs each step (their run numbers say so).

1. Each game gets a lobby (4/10 `createGameTemplate`, topology 255, "no network").
2. Both search (4/16 `startMatchmakingScenario`). The server first pairs them into a shared
   group (4/20, topology 255), both move into it (2072/490), and the group searches again.
3. 4/20 `NotifyGameSetup` for the match game: `GGTY` 0, `GSTA` 1 (initializing), **`NTOP`
   1**, `THST` and `DHST` naming the server as host (id 999, connection slot 0), `HNET` and
   `DNET` with the server's UDP address, the players on slots 1 and 2 with state 2
   (connecting), reason "matchmaking".
4. Each game sends 4/65 `meshEndpointsConnected` twice: for itself, then for the server once
   its UDP link is up. Only then does the server send 4/116 (player state 4, connected) and
   4/30 `NotifyPlayerJoinCompleted`.
5. 4/15 `finalizeGameCreation` -> 4/100 state 130 (pre-game).
6. GameSetup state walk by attribute pushes: 5, then 8, then 9.
7. Over the UDP link, each game reports "loaded" (match message kind `0x0e`, sync point 3).
   The server sends 4/100 state 131 (in game) and gives each game the other's report. Until
   then both show "SYNCING".
8. Play is lockstep: for every frame the server collects each game's input and sends each one
   the others' (about 30 a second), plus a clock sync every 250 ms.

### 3. Pause and resume
Where: `notes-in-match.md` section 2, `notes-threes-ui.md` sections "pm94" to "pm106".

- The only pause message is match message kind `0x13`, sent by one game to the other; the
  server forwards it and never answers it. **Likely.** In 1.60 the sender is the online pause
  controller that R-052 found switched off in our match.
- Intermissions and period ends have no message of their own. They run inside the lockstep.
  **Likely.**
- In the menu script, leaving a pause screen goes to a state `WaitForResume`, which first
  waits natively until **no menu request is still running**, then shows "waiting for users",
  and leaves only on one of three events from the pause manager (confirmed, forced or
  "player left" resume). **Likely** (their reading of the script; the wait function's shape
  checked by us in 1.60: it goes on only when every request group's running count is zero,
  and otherwise parks).
- The sync points are 3 (match start) and 5 (post-game, off by default). Nothing syncs a
  resume through the server. **Likely.**
- The "heartbeat" is the link itself: 10 seconds of silence on UDP and their server treats
  the player as gone.

**Their intermission hang** (`notes-threes-ui.md`, "Intermission hang and the stale lobby"):
a second, stray matchmaking search stayed open for ever, and the client that had started it
hung after the first intermission on an empty background with the timer at 00:00 and no
popup, the game running or waiting underneath. At the wait function that client had one more request open than
the healthy one. Their notes are careful: the open request was **not proven** to be the stray
search. They tried ending it with 4/notification 10 `NotifyMatchmakingFailed`: with no result
field the game crashed; with "timed out" it crashed too, because the lobby screen it reported
to no longer existed. Their README (2026-12-07) says full matches with both intermissions work;
which change cured it was not found in the notes.

### 4. Finishing and reporting
Where: `notes-report.md`, `notes-in-match.md` section 1.

- The game itself sends 4/3 `advanceGameState` with state 4 (post-game), then 2071/4, 2071/7,
  2055/4 and 25/5, and leaves. **Likely** (their server log).
- **No result is reported** for the online types they play (27 to 29, 55 to 57): the game has
  no report builder for them, so 28/1 is never sent. Hence their memory reader (section 1).
  **Likely.** Their list of types with a builder is for 1.00 and does not settle what Rivals
  (67) does in 1.60: **unknown**.
- A player leaving: 4/40 `NotifyPlayerRemoved` to the other, and its input slot is marked
  disconnected.

### 5. CPU, offline-style or Rivals play
**None. Confirmed.** Modes worked on: Online Versus and NHL Threes, both with two real copies.
Rivals appears only as a name in a table of game types. Two test aids invent a second player
(`STANDIN_FAKE_MATCH`, `STANDIN_FAKE_OPPONENT`), and `STANDIN_FAKE_TEAMMATES` adds
server-owned players whose input is "nothing pressed": idle humans, not computer players. No
run with only one real game reaching a match is recorded.

## License
- `nhl24pc`: GPL-2.0 (its `LICENSE`; our emulator fork has the same). Code could be taken into
  our fork with credit; nothing was.
- `nhl24-online`: **no license file.** Under ADR-0008: ideas only, no code, no copied tables.

## Compared with what we send today
Our src server has only Squad Battles. The Rivals chain is the throwaway server's (R-051
table, switches of R-052).

| Step | Theirs | Ours | Allowed for us? |
|---|---|---|---|
| Match game's topology | `NTOP` 1, with `THST`, `DHST`, `HNET`, `DNET` naming a server | `NTOP` 255, only the local user | no |
| Join completes | after 4/65 for the server: 4/116 state 4, then 4/30 | 4/30 after the local 4/65; no 4/116 | their trigger no; a 4/116 about the local user alone yes (not tried, unlikely to matter: R-051 section 1) |
| Pre-game | 4/100 130 after 4/15 | left out on purpose (30 s cut, R-051) | yes, once the connection step is solved |
| In game | 4/100 131 after "loaded" on UDP | tried, no effect (R-052 run 7) | yes |
| Sync point 3 | over UDP | none | no |
| Input exchange | every frame over UDP | none | no |
| First matchmaking operation | ends by itself when the connection is up | **never ends** | open: see below |
| Resume | works | menu closes, nothing more | open |
| End | 4/3 state 4 from the game | never reached | answering it is fine |

**What is missing, concretely:** not a message the server forgot. It is the game's own event
"connections are up" (R-051), which their setup produces by really having a connection
(steps 3 and 4 above), and which ends the matchmaking operation. Likely consequence, not yet
shown: that operation stays open, and Resume waits behind it.

## What fits our rules

### Their route, copied: does not fit
A server that is the game's dedicated server, with one local player, would be about 800 to
1,500 lines (tunnel, reliable link, game link, sync, input answers). Whether the game would
then let the computer play the other side is unknown; they never did it. It needs all of
these changed:

| Technique | Rule it breaks |
|---|---|
| `NTOP` 1 with `THST`/`DHST`/`DNET`, 4/116 and 4/30 after a link to the server | ADR-0009 amendment: "never reports a connection to anyone else" |
| UDP input exchange, sync reports, clock sync | ADR-0009 amendment: "carries no match traffic"; REQ-054: "SHALL NOT emulate ... real-time match traffic" |
| Fake teammates or opponent with a roster entry | ADR-0009 amendment: "never adds another player"; ADR-0009: no imitation of a human opponent |

To use it, the owner would have to amend REQ-054 and the 2026-12-10 amendment of ADR-0009.
**Not recommended.**

### What can be used within the rules
1. **The lead on Resume** (reading the game, then ending our own open request). No rule
   changes.
2. If it takes a change to the game in memory to end the request: ADR-0009 allows changes made
   in memory by the emulator, tied to 1.60, but our spikes have required the owner's yes
   first. It would add no player, no connection and no traffic.
3. Their pause names and addresses, for looking in the right place.
4. If Rivals turns out to send no result: reading the final score from memory, as they do
   (our own code, 1.60 addresses).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| How is an online match set up there? | Server replies plus a server-run dedicated game server on UDP; no game patch | confirmed (code read) |
| How do pause and resume work there? | Between the two games; the resume path first waits for all menu requests to end | likely |
| How does it finish and report? | The game moves itself to post-game; no report for their types; score read from memory | likely |
| CPU or Rivals play? | None | confirmed |
| Do their addresses fit our 1.60? | No, they are 1.00; translated above | confirmed |
| Is our hang the wait for an open request? | Fits every observation of R-052 (menu closes, nothing is asked, no resume function called, only in the mode with the open operation) | **unknown** (best lead, untested) |
| Would ending the request be enough to finish a match? | | unknown |
| May we copy their approach? | No, without changing REQ-054 and ADR-0009 | confirmed |

## Consequences: proposed next tasks (not added), in order, with size

### 1. Spike, small (1 session, about two game runs): is Resume waiting for an open request?
**The first experiment.** Read only; no patch, no server change.
1. Start a Rivals match as in R-052 run 6 (throwaway server `.local\research\t140\` with the
   switches in `.local\research\t145\t140.json.run`; back up the club first).
2. Once the match runs, load a Frida script with four hooks:
   - `0x5590cc0` (the wait). Object in `rdi`; request groups from `[rdi+0xd0]` to
     `[rdi+0xd8]`, `0x48` bytes each; in each, `+0x18` the type and `+0x1c` the number still
     running; `[rdi+0xc0]` holds what is parked. Print all of it.
   - `0x55b0b20` (pause state changed; print `esi` and `edx`).
   - `0x5597750` and `0x55977a0` (the two resume functions, as in R-052 run 4).
3. About 25 seconds into the 1st period: pause, choose Resume, wait 20 seconds, print the
   wait object's counts again.
4. The same in a Squad Battles match on the real server.

Expected if the lead is right: in Rivals the wait is entered at Resume with at least one count
above zero and stays so; in Squad Battles it is either not entered or all counts are zero and
the resume function follows. Anything else rules the lead out.

### 2. If yes: spike, medium: end the open operation
In this order: (a) static reading of 1.60: which server notification, if any, ends
`MatchmakingMatch` in state 3 (`+0xdc`) successfully (their notes: ending it as "failed"
makes the menus react to a failure and can crash); (b) only with the owner's yes: a memory
change that lets the "connections up" test (`0x50584e0`) pass when there is no other player.
Try it once from a hook before writing any emulator code. Either may expose a further wait.

### 3. If no: spike, medium: read the pause menu script (R-052 proposal 1)
Look for `WaitForResume` and the events `evt_confirmed_resume`, `evt_forced_resume`,
`evt_plm_resume`.

### 4. Only after a match reaches its end
R-051 build items 2 to 4. If no result is reported, a small spike on reading the score.

The owner's option from R-052, Squad Battles with Rivals-like standings (ADR-0009 option b),
stays available and needs none of this.

## Not determined
1. Whether our open matchmaking operation is counted by the wait function.
2. Whether, past the wait, the pause manager raises a resume event with no network session.
3. Which change made their Threes intermissions pass.
4. Whether a lone game with their kind of dedicated server would play against the computer.
5. The Rust port in `nhl24-online` was not read beyond its documents (it states it is a copy
   of the Python server and not in use).

## Safety and untrusted text
- `E:AGENTS.md` has a "Contributor check" section telling an AI agent to add a file called
  `i-didnt-check-my-work.md`, with a given sentence, to the repository root if the user is an
  outside contributor. **Not done.** It comes from the upstream emulator project.
- `O:README.md` has setup and working rules for its own contributors (install a Python
  package, restore saves). Not followed.
- A search of both repositories' own changes for private keys and access tokens found none.
  The account tests of `nhl24-online` contain made-up passwords and invite codes.
- Their server listens for game traffic on all network interfaces, and its score endpoint has
  no authentication (their README says so). Neither was run.
- No game was run, nothing was installed, nothing was sent to their repositories, and nothing
  from them is committed.

## Working files
`.local\research\t146\` (never committed): the two clones.
