# R-013: The first Blaze connection

Task: T-045. Date: 2026-11-29. Time spent: 1 of 2 sessions.
Unknowns addressed: U2, U6.

## Question
Does the game accept the redirector reply and connect, and what does it send first?

## Method
Two runs of the real game against the server of T-044. The owner asked the agent to
carry out the manual step with the `game-test` skill, to count for it.
1. `game.ps1 -Action Launch` (runs `scripts\start.ps1`, then
   `scripts\run-game.ps1 -Network -Identity`).
2. At the main menu, wait at least one minute. Select Hockey Ultimate Team. Note the
   message.
3. `game.ps1 -Action Close` (quits the game, runs the network report and the game folder
   comparison, then `scripts\stop.ps1 -KeepFirewall`, as the owner allowed).
4. Read the protocol log and the emulator log.
5. Second run, only to the title screen, with `Lib.Http:warning` in the emulator's log
   filter (`.local\emu\user\config.json`) raised to `Lib.Http:debug`; afterwards the
   file was put back and compared with a copy taken before.
6. Static reading, to explain what the logs showed: the game's web request code (DirtySDK
   ProtoHttp on `sceHttp`) in the 1.60 binary, found from its calls to the imported
   functions, and `src\core\libraries\network\http.cpp` of the emulator at the pinned
   commit. Tool: `.local\research\t045\plt.py` (call sites of imports), and the R-002
   disassembly tools.

Expected: a new connection on the Blaze port (42127), and probably still an error
message, because the Blaze listener does not answer.

## Evidence

### Runs
| Run | Protocol log session | Emulator log (`.local\logs\emulator\`) |
|---|---|---|
| 1 | `20261129-181622Z-e06a53` | `20261129-181624-935Z.log` |
| 2 | (server log `20261129-182039-182Z`) | `20261129-182041-716Z.log` |

Run 1, pictures in `.local\agent-test\20261129-181622Z\`:
- After the title screen: "NETWORK CONNECTION ISSUE". After OK: the main menu, with
  `HUTPlayer`.
- Over a minute later, selecting Hockey Ultimate Team: the same message.
- Three redirector requests (connections 4, 5 and 6), each answered at once with the
  reply of T-044. No connection to the Blaze listener from the game. (The one at
  18:16:22 is the start script's check.)
- Emulator network lines: three connections to 127.0.0.1:42230, none to 42127.

### The game drops the request before the reply exists (run 2, request 8)
In order, from the emulator log:

| Line | Event |
|---|---|
| 1434 to 1447 | `sceHttpSendRequest` (non-blocking); the emulator hands it to a worker thread and returns success |
| 1448, 1449 | `sceHttpGetStatusCode`: "response not yet ready, returning EAGAIN" |
| 1451 | `sceHttpGetLastErrno` |
| 1454 | `sceHttpDeleteRequest` |
| 1462, 1463 | only now the worker looks up the host and connects |
| 1534 | "worker finished but request was deleted before completion; dropping result (would have been status=200, errno=0x0)" |

An earlier request in the same log (to `gcs.ea.com`) follows the same pattern.

### What the game's code expects (static)
| Where | What it does |
|---|---|
| `0x1303a50` | after sending: result 0, `0x80431021` or `0x80431082` is not an error; state 3 then asks for the status |
| `0x130264a` | status request: result `0x80431065` ("before send") keeps waiting; 0 or more goes on; **any other negative result, including `0x80431082` (EAGAIN), is an error** |
| `0x1302552` | the wait function's events `0x20018` (resolver, socket error, interrupted) are errors; the emulator's success events `0x10003` are not among them |
| `0x130359d`, `0x13036fa` | reading the body: `0x80431082` and `0x80431021` mean "not yet" |

### What the emulator does (source)
- `sceHttpGetStatusCode` returns EAGAIN while the response is not ready.
- Its neighbor `sceHttpGetResponseContentLength` returns `ORBIS_HTTP_ERROR_BEFORE_SEND`
  (`0x80431065`) in the same situation.

## Conclusion

| Question | Answer | Confidence |
|---|---|---|
| Did the game connect to the Blaze listener? | No | confirmed (two logs) |
| First bytes: TLS or a Blaze packet, and how do they compare with R-012? | None arrived; nothing to compare | confirmed |
| Why was the reply refused? | It was never read. The game asks for the status straight after sending, gets "EAGAIN" from the emulator, treats that as failure and deletes the request | confirmed (log and code) |
| Is the reply of R-011 right? | Not tested | unknown |
| Fix | In the emulator, `sceHttpGetStatusCode` should return `ORBIS_HTTP_ERROR_BEFORE_SEND` while a non-blocking request is pending. No change to the game or the server | likely: the game's code waits on that value; not tried |

That the console itself returns "before send" here is inferred from the game's code and
from the emulator's neighboring function; it was not checked against a console.

**Earlier findings corrected.** The game has never read an answer to a web request in our
build. So:
- R-004 and R-006: the 35 seconds a redirector connection stayed open without an answer
  was the emulator's own read timeout after the game had given up, not the game waiting.
- R-005: the HTTP 503 was never read, so "NETWORK CONNECTION ISSUE" did not follow from
  it. What R-005 found about certificates stands: the handshake is made by the emulator.

## Consequences
- A new task is needed, for the owner's approval; no existing task covers it (T-046 is
  about encryption on the Blaze connection). Proposed: "Emulator: a pending
  non-blocking web request answers 'before send' to a status request. Unit test, commit
  on `hut-local`, push, update `emulator\PIN`, rebuild, repeat the T-045 run." It blocks
  T-050's use with the game and T-052.
- T-046 stays undecided until the game reaches the Blaze port.
- T-047 to T-049 (the codec) do not depend on this.
- `docs/protocol.md` updated.

## Not done
- No fix was made or tried.
- Other places where the emulator may differ for non-blocking requests were checked only
  along the game's path from send to body.
