# R-006: M2 gate, a readable request reaches our server

Task: T-033. Date: 2026-11-28. Time spent: 1 session (one run).
Unknowns addressed: U1, U6.

## Question
With everything from M2 in place, does the game show a signed-in user and send a request
to our redirector listener that the server records in readable form, with no traffic off
this PC and the game folder unchanged?

## Method
MANUAL, one run by the owner: `scripts\start.ps1`, then `scripts\run-game.ps1 -Network
-Identity`, check the name on the main menu, select Hockey Ultimate Team, quit,
`scripts\stop.ps1`. No code was changed for the run. Emulator `hut-local` at `7077d55f`
(`emulator\PIN`), our server with the TLS listener of T-031, settings with the redirect
list of T-041.

Afterwards: text searches of the kept emulator log; the protocol log's records decoded
from base64; `net-report.ps1` (strict) on the emulator log and on the kept copy;
`snapshot-game.ps1 -Compare`.

## Evidence
- Emulator log: `.local\logs\emulator\20261129-041347-551Z.log` (1569 lines).
- Protocol log: `.local\logs\protocol\20261129-041238Z-f6cb2c.jsonl`.

### On screen (owner's screenshots and report)
- Main menu: `HUTPlayer` at the top right.
- "NETWORK CONNECTION ISSUE. Unable to connect to the EA servers at this time. ..." with
  an OK button, as in T-029 and T-030.
- The owner selected Hockey Ultimate Team during the run, then quit and ran
  `stop.ps1`. Checked afterwards with `status.ps1`: server stopped, nothing applied.

### Emulator log
| Line | Event |
|---|---|
| 41 | app version 01.60 |
| 121, 831, 1254 | `[HutNp]` state SignedIn (sign-in, state query, state callback) |
| 1259 | authorization code answered with a `HUTLOCAL-` placeholder |
| 1262 | UDP to 239.255.255.250:1900 refused (router search) |
| 1328, 1453, 1557 | `[HutNet] connect` 127.0.0.1:42230, allowed |
| 1439, 1471 | the redirector POST fails: "Failed to read connection" |

Guard on, no "SSL connection failed", no `Critical` line.

### Protocol log, redirector listener
| Connection | Opened (UTC) | Handshake | Received, decrypted | Closed |
|---|---|---|---|---|
| 2 | 04:12:39 | failed | nothing (`start.ps1`'s own port check) | at once |
| 3 | 04:14:20 | TLS 1.3 | 1068 bytes | after 35.0 s |
| 4 | 04:15:02 | TLS 1.3 | 1068 bytes | after 35.0 s |
| 5 | 04:17:32 | TLS 1.3 | 1068 bytes | reset after 32.4 s |

Each of the three requests is `POST /redirector/getServerInstance HTTP/1.1`, and is
byte for byte the request recorded in T-030 (R-005; fields in `docs/protocol.md`,
section 3). The server sent nothing back.

### Safety checks
- `net-report.ps1` (strict): exit 0 on the emulator log and on the kept copy. Allowed:
  only 127.0.0.1:42230. Refused: the router search, shown as KNOWN (REQ-111, amended).
  The three other EA names failed to resolve, as the settings ask.
- `snapshot-game.ps1 -Compare`: unchanged (9949 files), also checked by the run itself.
- `run-game.ps1`: "every check passed".

## Conclusion
- Signed-in name shown: confirmed.
- The game's request reaches our listener and is recorded in readable form: confirmed.
- No traffic off this PC, game folder unchanged: confirmed for this run.
- Without a reply the game gives up after 35 seconds and shows the network error:
  the timing is confirmed; that the message follows from it is likely.
- **Proposed gate outcome: continue.** The criteria of `docs/tasks.md` ("Gate after M2")
  are met, with one note: its wording "no non-loopback attempt" now carries the
  exception of REQ-111 for the refused router search. None of the change-approach or
  stop conditions occurred.
- **Owner's decision (2026-11-28): continue.**

## Consequences
- U1 is answered as far as the gate needs: the local identity takes the game to the
  redirector. U6: redirection in the emulator alone is enough for this connection.
- The next obstacle is the redirector response, whose format is unknown. M3 needs it
  recovered before the game can go further; T-034 (message layouts from the binary) is
  the planned way in.
- M3 tasks are to be written after this decision, with the owner's approval.
- `docs/protocol.md` updated.

## Not done
- No reply was sent, so nothing is known about what follows the redirector.
- Whether the authorization code is ever checked, and whether the refused PSN WebApi
  requests matter later: unknown.
