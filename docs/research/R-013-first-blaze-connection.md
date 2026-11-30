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

This table is the result of T-045. What the T-061 runs changed is in "After the fix".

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
(As of T-045.)
- No fix was made or tried.
- Other places where the emulator may differ for non-blocking requests were checked only
  along the game's path from send to body.

## After the fix (T-061, 2026-11-29)

### The change
Emulator commit `cf2a8403`: while a non-blocking request is pending,
`sceHttpGetStatusCode` returns `0x80431065` ("before send"). Nothing else changed. The
test `HutHttpPendingTest` (`shadps4_hut_http_test`) failed on the old source with
`0x80431082` and passes with the change.

### Method
Same server and `game-test` skill as above; the owner asked for the agent to carry out
the manual step. The emulator's log filter was raised for each run and the settings file
put back and compared afterwards.

| Run | Log filter at debug | Steps | Emulator log | Protocol log session |
|---|---|---|---|---|
| 3 | `Lib.Http` | title screen, main menu, wait, Hockey Ultimate Team | `20261130-000604-498Z.log` | `20261130-000601Z-1f9226` |
| 4 | `Lib.Http`, `Lib.Net` | title screen only | `20261130-001159-411Z.log` | `20261130-001156Z-7b1ed4` |

Run 4 was added to find out why run 3 showed no Blaze connection. A third check, without
the game: a short Python program on this PC that opens a listener on 127.0.0.1 and
connects to it from sockets bound in different ways.

### The game now reads the redirector reply (confirmed)
Runs 3 and 4, requests 8 and 16: the status request on the pending request returns
"before send", the game waits, then reads status 200 and all 213 bytes of the body, and
only then deletes the request.

### The game tries the Blaze port, and the connection fails (confirmed)
Pictures of run 3 in `.local\agent-test\20261130-000601Z\`: "NETWORK CONNECTION ISSUE"
after the title screen and again on Hockey Ultimate Team. Three connect attempts to
127.0.0.1:42127. The server's protocol log has no connection from them (the only one on
the `blaze` listener is the start script's check).

Run 4, the same on both attempts (log lines from 2166 and from 5537):

| Order | Call | Value |
|---|---|---|
| 1 | `sceNetSocket` | TCP socket, then set non-blocking |
| 2 | `sceNetBind` | this PC's network (LAN) address, port 0 |
| 3 | `sceNetConnect` | 127.0.0.1:42127 |
| 4 | `sceNetGetsockopt` `SO_ERROR` | 49, "address not available" |
| 5 | socket closed | 0 bytes sent, 0 received |

The local check gave the same on Windows: not bound, bound to "any address" and bound to
127.0.0.1 all connected; bound to the PC's network address failed with 10049, "address
not available".

### Conclusion after the fix

| Question | Answer | Confidence |
|---|---|---|
| Does the game read the redirector reply? | Yes | confirmed (two logs) |
| Is the address and port in our reply used? | Yes: it connects to 127.0.0.1:42127 | confirmed |
| Did a connection reach the Blaze listener? | No | confirmed (server and emulator logs) |
| First bytes: TLS or a Blaze packet, and how do they compare with R-012? | None were sent; nothing to compare | confirmed |
| Why? | The game first ties its socket to the PC's network address, and Windows does not let such a socket connect to 127.0.0.1 | confirmed (log and local check) |
| Where does the game get that address? | From the emulator's answer for the local address (T-039) | inferred, not traced |
| Is `secure` 0 honoured? | Not observable yet | unknown |

**Corrected:** "the game accepts the reply" is proven only as far as the connect attempt.

### Proposed next step (needs the owner's approval; nothing was changed)
- Recommended: in the emulator, only with `hut_local_mode` on, treat a TCP socket's
  request to bind to the PC's own network address on port 0 as a bind to "any address".
  Windows then picks the right source address for 127.0.0.1. Unit test, commit, push,
  pin, rebuild, repeat run 4. Likely to let the connection through (the local check shows
  such a socket connects); not tried with the game.
- Alternative: report 127.0.0.1 as the PC's own address in local mode (changes T-039).
  Not tried; the game might treat that address as having no network.
- Not suitable: pointing the game at the PC's network address, because the server listens
  on loopback only (REQ-110).

## The Blaze connection (T-062, 2026-11-29)

### The change
Emulator commit `8e78e111`: with `hut_local_mode` on, a TCP socket bound to the address
the emulator reports as this PC's own, on port 0, is bound to "any address" instead.
That address comes from the same lookup in both places, now in
`src\core\net\hut_local_ip.h`. `HutBindTest` (`shadps4_net_lib_test`) shows the connect
failing with the game's error on the old source and succeeding with the change; a bind
with the switch off, on a UDP socket, with a given port or to another address behaves as
before.

### Method
Run 5, as run 4 but with Hockey Ultimate Team selected too: `Lib.Net` and `Lib.Http` at
debug, restored afterwards. Emulator log `20261130-003135-856Z.log`, protocol log session
`20261130-003133Z-a8bacf`, pictures in `.local\agent-test\20261130-003133Z\`. The agent
carried out the manual step, as the owner asked.

### Evidence
Three attempts (after the title screen, again about a minute later, and after selecting
Hockey Ultimate Team), all alike:

| Step | Observed |
|---|---|
| Bind to the PC's address, port 0; connect to 127.0.0.1:42127 | `SO_ERROR` 0: connected |
| `blaze` listener (connections 5, 7, 9) | one packet of 16 bytes, right after connecting |
| Our answer | none (the listener only records) |
| 10.0 s later | the connection ends; the game's socket sent 16 bytes in 1 call, received 0 |
| Screen | "NETWORK CONNECTION ISSUE" |

The packet, read with R-012:

| Offset | Field | Connection 5 | 7 | 9 |
|---|---|---|---|---|
| 0 | body length | 0 | 0 | 0 |
| 4 | metadata length | 0 | 0 | 0 |
| 6 | component | 9 (Util) | 9 | 9 |
| 8 | command | 2 (`ping`) | 2 | 2 |
| 10 | message number | 0 | 1 | 2 |
| 13 | kind; user index | 0; 0 | 0; 0 | 0; 0 |
| 14 | two bytes | 0 | 0 | 0 |

### Conclusion

| Question | Answer | Confidence |
|---|---|---|
| Does the connection reach the Blaze listener? | Yes | confirmed (server and emulator logs) |
| TLS or a Blaze packet? | A plain Blaze packet; `secure` 0 is honoured | confirmed |
| Does it match R-012? | Yes: 16-byte header, big-endian, every field where R-012 puts it. Kind 0 is a request (R-012: likely) | confirmed |
| What does the game ask first? | Util `ping` (component 9, command 2; names from R-007), with an empty body. Not the keep-alive of R-012, which is kind 4 on component 0 | confirmed (numbers); names from the binary |
| Why does it stop? | Nothing answers; the connection ends after 10 s | likely: not yet tried with an answer |
| What reply does it need? | Not established | unknown |
| Does the game use the address its socket now reports? | Not visible: the emulator does not log a successful `sceNetGetsockname`. The packets carry no address | unknown |

### Consequences
- T-046 (encryption on the Blaze connection) has nothing to do: the server already reads
  the game's bytes. It can be closed with that evidence.
- T-047 to T-050 are needed next: the server must read the packet and answer it.
- R-012 section 1 is confirmed on a running connection; no body has been seen yet, so
  section 2 (TDF) is still from code only.
