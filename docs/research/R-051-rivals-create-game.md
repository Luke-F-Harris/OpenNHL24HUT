# R-051: Rivals, the create-game route

Task: T-144. Date: 2026-12-09. Time spent: 1 session (5 game launches, 7 attempts).
Unknowns addressed: U9, U3, U7 (in part).

## Question
R-050: without `PLAY_LOCAL_GAME` the game makes its own online game for Rivals, and then
fails with "MatchmakingMatch::CreateStart() ... already in progress". What ends the first
matchmaking operation? With that solved, does the match start, does it play, and what is
reported? The owner approved the route with one user and a CPU opponent supplied by our
server. No second player, no imitation of a peer or of match traffic (REQ-054).

## Short answer
**A Rivals match now starts and plays its first period against our CPU team, with server
replies only. It does not get past the first intermission: after "Resume" the game stays on a
loading screen. No score is reported.** No emulator change, no memory patch.

1. **The matchmaking operation never ends with one player, and does not need to.** It ends on
   the game's "connections are up" event. The code only counts connections to *other* players,
   so with one user it never comes (confirmed in code and runs). The way past it: when the game
   asks the match question (2072/50) a second time, inside its new game, answer "play a local
   game". It then goes to configure game and starts.
2. **A 30-second "game setup timer"** then cut the match ("Lost connection to the other
   player(s)"). The timer starts when the server tells the new game it is in the pre-game
   state. Not sending that state change removed the cut.
3. **The first intermission** opens (once request 4101 is answered). After Resume: loading
   screen, no request to the server, for more than 3 minutes. Why is unknown. A likely guess:
   the same missing "connections are up" event.

## Method
- The throwaway server of R-047 to R-050 (`.local\research\t140\`, never committed), changed by
  `.local\research\t144\patch1.py` to `patch4.py`, with switches in `t140.json` (put back).
- Static reading of the 1.60 binary (read only).
- Read-only Frida hooks (`.local\research\t144\hook10.js` to `hook14.js`, never committed) in
  runs A, B, C and E. Runs F and G had none.
- Game runs with the game-test skill.

| Run | Protocol log session | Change | What happened |
|---|---|---|---|
| A | `20261209-235016Z-c16750` | new game as a real game (`GGTY` 0) with the create request's attributes and the two CRC attributes | same stop as R-050; the game also sent 4/3, unanswered |
| B | `20261209-235713Z-8b2857` | 4/3 answered with success and the state change | same stop |
| C | same | new game with a peer-to-peer topology (`NTOP` 130) | same stop, **and one UDP broadcast to 255.255.255.255:9999, refused by the guard** |
| D | same | a new hook script was loaded | the game crashed while it loaded (illegal instruction) |
| E | `20261210-001220Z-d1dc72` | `NTOP` 255 again; second 2072/50 answered with `PLAY_LOCAL_GAME` | **match started**; cut 30 s after the game was created: "Lost connection" |
| F | `20261210-011940Z-651b15` | as E, no pre-game state change for the new game | no cut; first period played; at its end 4101 (refused), then a loading screen for 6 minutes |
| G | `20261210-013343Z-aa0183` | as F, 4101 answered | **1st intermission screen shown, 0 - 0**; after Resume a loading screen for over 3 minutes; closed |

## Replies and notifications needed, in order (as run in G)
Everything before Ready is as R-047 and R-048 describe for Rivals: 2072/10 for mode 67, the
setup group (4/10), the opponent written into `teaminfo_<side>` with its starting lines
(`startinglinesinfo_<side>` `4,0`) and strategies, 4114 for both users.

"Version reply" is the reply of the T-129 entry in `docs/protocol.md` (`GIVL`: `GRUP`,
`VINF` `VNUM`), followed by the attribute notifications.

| # | Game sends | Server answers | Needed? |
|---|---|---|---|
| 1 | 2072/230 (both sides), 40, 120, 350 | as Squad Battles (R-042 section 3) | as R-042 |
| 2 | 2072/50, setup group (`MGGS` 67) | the R-042 reply with `MMRL` [16] and **no 17** | confirmed (R-050) |
| 3 | 2072/100 (`setTeamInfo` again), 340 `setGameType` (`GMTY` 1) | version reply to both | confirmed that this works |
| 4 | 4/1 `createGame` (`GGTY` 0, `NTOP` 130, `GMCD.ATTR` four entries) | `GID` (new number), `JGS` 0; notification 4/20 `NotifyGameSetup` as for the setup group, but `GID` new, **`GGTY` 0**, **`NTOP` 255** (not the 130 asked for), and `ATTR` = the setup group's attributes, the four of the request, `NHL_RosterCRC` (copy of `SA_DESIRED_ROSTERCRC`) and `NHL_TunerCRC` (copy of `SA_DESIRED_TUNERSETCRC`) | `NTOP` 255 required (run C); whether `GGTY` 0 and the CRC attributes are required is unknown |
| 5 | 2072/10, `GSGT` 0 | the same setup configuration as for mode 67 | confirmed (R-050) |
| 6 | 4/3 `advanceGameState` (`GID` new, `GSTA` 130) | empty success, **no notification** | the missing notification is required (E against F); whether success is required is unknown |
| 7 | 4/65 (new game) | success; 4/30 `NotifyPlayerJoinCompleted` | as the setup group |
| 8 | 4/15 (new game) | success; 4/71 and 4/30, **not 4/100** (the state change to 130) | required (E against F) |
| 9 | 4/177, three times | empty success | as before |
| 10 | 2072/490 `migrateInfo` (`DGID` new, `SGID` setup group) | version reply naming the new game; 4/90 and 4/80 for it; from now on the new game is the open group, with the CRC and request attributes added to its store | version reply required (R-050) |
| 11 | 4/22 (`REAS` 8) for the setup group, 4/177, 4/66 | as any leave | confirmed |
| 12 | 2072/50, new game (`MGGS` 0, `play_type` "cpu") | `MMRL` [17 `PLAY_LOCAL_GAME`] | **required**: with 16 the game stops (A to C) |
| 13 | 2072/240, 440 (`GSTA` 8), 707 (opponent), 4114 (both), 150 (`PRST` 4) | as R-042 | confirmed |
| 14 | 9/28, 2188/8 `matchRegisterStart`, 2148/305, 9/28 | as Squad Battles (9/28 unanswered) | confirmed |
| 15 | at the 1st intermission: 2089/4, 2148/4101 `getRivalsPostMatchInfo` (`USER`) | 4101: success with made-up values (below). 2089/4 unanswered | with 4101 refused (F) the screen stayed loading; whether the refusal or a Resume press caused it was not separated |

4101 reply sent in G (`GetRivalsPostMatchInfoResponse`): `CDVA` 1, `CUDV` 1, `CUHC` 0, `CURD` 0,
`CURV` 3, `CUSK` 510, `ERGL` 0, `ERRS` 3, `MHCP` 0, `PDVA` 1, `PLGM` empty, `PLMT` 0, `PRDV` 1,
`PRHC` 0, `PROC` 1, `PRRV` 0, `PRSK` 500, `RCDN` and `RPDN` text, `RELG` 0, `REMN` 9, `RVLT` three
made-up tiers. Which fields matter is unknown.

## Evidence

### 1. What ends the matchmaking operation (code, confirmed; hooks A to C)
The matchmaking object (`NHL::GameModes::Job::MatchmakingMatch`) keeps a state at `+0xdc`:
0 idle, 2 waiting, 3 "game created, waiting for ready-for-setup". `CreateStart` (`0x3bb1b80`)
refuses any state but 0. The create-game reply moves it to 3 (`0x3baf070`, seen in every
run). Only "ready for game setup" (`0x3baf300`, never called) returns it to 0.

That event comes from the game's network layer (`NetworkSession`, then `NetworkGameManager`)
once its connections are established. The test is `0x50584e0`: unless the game's topology is
1 (a dedicated server), it looks only at players that are **not local**. With one user there
are none, so it never passes. Dedicated-server or peer topologies would need something on the
other end, which REQ-054 rules out.

### 2. The 30-second cut (run E; code)
`NetworkGameManager` creates `mGameSetupTimer` when the game session enters its state 1
(`0x505ecb0`; the session callback `0x6b88420` sets that state). The update loop checks it at
`0x506d467`. It is removed only by the "connections up" handling (`0x5061e60`) or a reset
(`0x5067380`). In E the game left 30 s after the new game was created and showed "Lost
connection". In F and G, without the pre-game state change, the match ran for minutes.
That the state change is what starts the timer is **likely** (code and the difference between
the runs; the timer itself was not hooked). The limit's value was not read.

### 3. The match (E, F, G; pictures)
Our club against the server's CPU team (name and abbreviation of the generated opponent),
Hockey Ultimate Team ice, both teams in different jerseys, the clock running, players moving.
Period length 2 minutes, one period about 2.5 real minutes. In E to G the game chose the away
side for the player (`USHM` 0). Nobody played: the computer ran both sides.

With the created game present, the "Get game attributes failed." error of R-050 did not
appear, and the settings write and starting-lines jobs ran (E). The settings step read the
game as **not** online (flag 0), unlike the Rivals stall of R-050; why is likely the mode 0
of the new game.

### 4. What is reported
| When | Request | Content |
|---|---|---|
| match start | 2188/8 | `GMOD` 73, `GMID` = the new game's number, `DIFF` -1, `EVID` 0, `PDLN` 2, `USHM` 0 |
| match start | 2148/305, 9/28 | as Squad Battles |
| 1st intermission | 2089/4, 2148/4101 | |
| after "Lost connection" (E) | 4/22 `REAS` 8, 25/5, 4/177, 4/66 | **no 2188/9** |
| end of match | not reached | 406, 28/2, 4004, 1101 never seen in Rivals |

`DIFF` -1 means the game was given no difficulty. `EVID` is 0, so the opponent must be taken
from the setup, not from this request (the throwaway server stored "opponent 1", which is
only a guess by today's code). The throwaway settings stored mode 73 as unranked.

### 5. The broadcast (run C)
With `NTOP` 130 the game tried to send UDP to 255.255.255.255 port 9999 at the moment the new
game was set up. The emulator's guard refused it; nothing left the PC. The strict network
report of that emulator log (`20261209-235719-265Z`) **fails** because of it. It happened once,
only with `NTOP` 130; the runs before and after with `NTOP` 255 are clean. That the topology
caused it is **likely** (one occurrence, matching time).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What ends the first matchmaking operation? | The "connections up" event of the game's network layer, which needs another player | confirmed (code); not seen in any run |
| Can the match start without it? | Yes: second 2072/50 answered with `PLAY_LOCAL_GAME` | confirmed (E, F, G) |
| Does it play? | The first period, yes | confirmed (F, G) |
| Does it finish? | **No.** Stops after Resume at the 1st intermission | confirmed (G, once); cause unknown |
| What is reported afterwards? | Nothing about a result | confirmed for what was reached |
| Patch or emulator change needed? | Not made. Whether the intermission can be passed with replies is unknown | unknown |
| REQ-054 | Kept: one user, no second player, no peer or match traffic from our server; the opponent is our CPU side | confirmed (logs) |

## Not determined
1. What the game waits for after Resume at the intermission, and whether anything the server
   sends can release it.
2. Whether quitting from the intermission or pause menu works, and what it reports.
3. The end-of-match reports and post-game screens.
4. Whether a second Rivals match in the same game session starts: the first matchmaking
   operation may still be open (state 3).
5. Which of `GGTY` 0, the CRC attributes and the 4/3 success are required.
6. Whether the pause menu during a period works (not opened).

## Proposed build tasks (not added), in order, with size
0. **Owner decision (no code):** (a) one more spike on the intermission, (b) stop here and keep
   Squad Battles as the match mode (ADR-0009 option b), or (c) look at a memory patch that
   makes type 67 not online.
1. **Spike, small to medium (1 session): the intermission.** Read-only hooks on the Resume path;
   find what it waits for; try a server notification if one feeds it. Then run to the end and
   record 406, 28/2 and the post-game requests. Stop if it needs a peer. Nothing below should
   be built before this succeeds.
2. **Build, medium (500 to 700 lines with tests):** Rivals match start: the table above, one
   user only, everything naming another player refused; plus the CPU side items of R-047.
3. **Build, medium:** Rivals result: mode 73, the opponent taken from the setup, storage as
   ranked or unranked (the owner's choice), 4101 from the ladder.
4. **Build, small to medium:** Rivals screen content (4100, 4102, 4103), as R-047.

## Proposed spec changes (not made)
- ADR-0009, under Consequences: "The server may answer the game's own request to create a game
  with a game that holds only the local user, as part of diverting to a CPU match. It never
  adds another player, never reports a connection to anyone else, and carries no match
  traffic."
- `docs/design.md` 3.8: Rivals starts with a one-user created game [C, run, R-051]; playing
  past the first intermission [U].

## Traps for later tasks
- Never send `NTOP` 130 (or another peer topology): the game then tries a network broadcast.
- Closing a Frida session during or after a match hung twice, 30 minutes each (REA
  `close_frida_session`). The session listed no scripts after the first try, so the hooks were
  gone; the game was then closed normally. Attach only for the setup, and detach before Ready
  or leave Frida out of match runs.
- Loading a script with many hooks into an already hooked game crashed it once.
- The value the game keeps at `+0x830` of its game object is the topology, not the game type.

## Safety and club
- Runs E, F and G opened a match in the saved club; it was put back each time with `Hut.Admin
  restore` (sha256 `06997d2d...`, the owner's club).
- `snapshot-game.ps1 -Compare` exit 0. Strict `net-report.ps1` exit 0 for the logs
  `20261209-235024-357Z`, `20261210-001226-245Z`, `20261210-011946-375Z` and
  `20261210-013348-845Z`; **exit 1 for `20261209-235719-265Z`** (section 5).
- The emulator's network switch is off; its settings were not changed. No emulator change, no
  memory patch, no change to the game folder. No answer to CompetitiveSeasons 4.
- No text in logs, files or screens asked for any action.

## Working files
`.local\research\t144\` (never committed): hook scripts and their logs, `patch1.py` to
`patch4.py`, `run.sh`, `ready.sh`, `playout.sh`, `watch.sh`, disassembly notes, network reports.
