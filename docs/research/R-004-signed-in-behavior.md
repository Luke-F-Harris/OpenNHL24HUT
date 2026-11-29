# R-004: What the game does once signed in

Task: T-029. Date: 2026-11-28. Time spent: 1 of 2 sessions (two runs).
Unknowns addressed: U1.

## Question
With local identity on, does the game show a signed-in user, and what does it contact
next, in what order, on which ports?

## Method
Preparation:
- `config\hut.jsonc` maps the four redirector names of R-002 to 127.0.0.1
  (`emulator.redirects`) and the server listens on 42230 as well as the test port.
- `scripts\run-game.ps1 -Network -Identity` copies that table into the emulator
  settings, switches on `hut_local_identity` for the run, and fails the run if the log
  shows no sign-in.
- Emulator `hut-local` at `7077d55f`: local identity (T-027), placeholder authorization
  code (T-028), no outside probe for the local address (T-039).
- Not redirected: the three names the game tries while signed out (R-003).

Runs (two, with the same settings): each time the owner ran `scripts\start.ps1`, then
`scripts\run-game.ps1 -Network -Identity`, selected Hockey Ultimate Team, quit and ran
`scripts\stop.ps1`.

Afterwards, on the kept logs: text searches for `[HutNp]`, `[HutNet]`, `[Lib.Np` and
`[Lib.Http]`; the protocol log's records decoded from base64, and the TLS client hello
fields read from them; `net-report.ps1 -Log <log> -AllowDenied` and
`snapshot-game.ps1 -Compare`.

## Evidence
- Emulator log: `.local\logs\emulator\20261129-021404-484Z.log` (1581 lines). App
  version 01.60, `hut_local_mode` on, shadNet off, no `Critical` line, exit code 0.
- Protocol log: `.local\logs\protocol\20261129-021346Z-516bba.jsonl`.

### On screen (owner's screenshot)
When the game opened, and again on selecting Hockey Ultimate Team: "NETWORK CONNECTION
ISSUE. Unable to connect to the EA servers at this time. In order to access the online
features for this title, please verify that your network connection is working and you
are signed in to your account for PlayStation Network, or try again later. See
ea.com/unable-to-connect for additional information." with an OK button. The message
seen signed out (R-003, "SIGN IN REQUIRED") was not reported.

The user name `HUTPlayer` is shown at the top right of the main menu, beside the EA
Sports logo, on the For You, Online, Offline and More tabs (owner's screenshots, second
run).

### Second run
Emulator log `.local\logs\emulator\20261129-022609-507Z.log` (1542 lines), protocol
log `.local\logs\protocol\20261129-022554Z-a3bb66.jsonl`. The same pattern: signed
in, state callback delivered, authorization code answered, two connections to the
redirector (each a TLS client hello of the same shape, the one watched to its end by
timeout closed after 35.0 s), "SSL connection failed", no `Critical` line.
`net-report.ps1 -AllowDenied` exit 0 with the same 4 warnings;
`snapshot-game.ps1 -Compare` unchanged (9949 files). Afterwards the server was stopped,
no firewall rule was applied, and network and identity were off.

The tables below are from the first run.

### NP and network events, in order
Only calls the emulator logs at its Info level or higher appear; others may have been
made.

| Log line | Event | Answer |
|---|---|---|
| 121 | local user signed in (emulator) | `HUTPlayer`, account 1000000001 |
| 830 | `sceNpGetState` (first call) | SignedIn |
| 918 | lookup `collector.errors.ea.com` | refused |
| 1097 | `sceNpSetContentRestriction` | placeholder, OK |
| 1251 | `sceNpRegisterStateCallbackA` | registered |
| 1252, 1254 | `sceNpGetNpId` | `HUTPlayer` |
| 1253 | state callback delivered | SignedIn, to 1 receiver |
| 1256 | NP request `0x20000001` polled (which call made it is not logged) | 0 |
| 1258, 1259 | authorization code, asynchronous, scope `psn:s2s`, then polled | placeholder, 0 |
| 1260 | NP request `0x20000002` polled | 0 |
| 1261 | UDP to `239.255.255.250:1900` (router discovery) | refused |
| 1263 | NpWebApi push event filter, service `sessionInvitation` | see below |
| 1266 to 1277 | NpWebApi GET `/v1/users/me/container/...` (4 requests) | see below |
| 1314 | lookup `gcs.ea.com` | refused |
| 1326, 1327 | lookup and connect `spring18.gosredirector.ea.com:42230` | 127.0.0.1, allowed |
| 1336 | lookup `freeform-river.data.ea.com` | refused |
| 1354 to 1365 | NpWebApi GET `/v1/users/me/entitlements?...` (`service` and `unified`, labels 0 and 2) | see below |
| 1449, 1496, 1556 | further connects to the redirector | allowed |
| 1500, 1526, 1530 | `POST https://spring18.gosredirector.ea.com:42230/redirector/getServerInstance` fails: "SSL connection failed" | |

PSN WebApi: the 8 requests were each sent and deleted at once. By the emulator source,
a send answers "not signed in" whenever shadNet is off; the log does not print the
result. No web request left the emulator for them. The game still contacted the
redirector.

### Connections that reached our server
All on the redirector listener, port 42230. Each sent one block of 1543 bytes and
nothing more. (Connections 1 and 2 are `start.ps1`'s own checks.)

| Connection | Opened (UTC) | Closed | First 32 bytes (hex) |
|---|---|---|---|
| 3 | 02:14:37.775 | after 35.0 s | `16 03 03 06 02 01 00 05 fe 03 03 45 d7 78 eb 49 fd ea 3e 6e 65 f7 2f cc 36 0b 62 e9 38 83 0a c3` |
| 4 | 02:14:51.616 | after 35.0 s | `16 03 03 06 02 01 00 05 fe 03 03 8e 88 a0 aa f7 8c 91 5a 11 2a 2b cf 73 c6 a7 7b 5b 44 5f 72 c8` |
| 5 | 02:14:57.101 | after 35.0 s | `16 03 03 06 02 01 00 05 fe 03 03 1e 68 fd 50 43 e3 de 46 e6 c2 8e c4 38 42 2d 95 0e cd 49 fd fb` |
| 6 | 02:16:02.668 | reset after 12.6 s | `16 03 03 06 02 01 00 05 fe 03 03 01 20 e1 b1 0b e5 63 c4 ad 7d 4e 61 e2 5d b9 ff 8f df ca f0 8e` |

Classification: **TLS client hello** (all four). Server name
`spring18.gosredirector.ea.com`; offers TLS 1.3 and 1.2; 46 cipher suites; extensions
0, 10, 11, 13, 35, 43 and 51.

Before each of these requests the game loaded its own certificate authorities
(`sceHttpsLoadCert`), and the emulator logged that it will skip certificate checks for
that context.

### Other destinations
`net-report.ps1 -AllowDenied`: exit 0, 4 warnings (three refused names, one refused
destination). The only allowed destination is 127.0.0.1:42230.
`snapshot-game.ps1 -Compare`: unchanged (9949 files). No `1.1.1.1` attempt (T-039).

## Conclusion
- The game takes the local identity as a signed-in user: it registers for and receives
  the SignedIn state, reads the online ID and asks for an authorization code: confirmed.
  The main menu shows the configured online ID: confirmed.
- It accepts the placeholder code far enough to go on to the redirector: confirmed.
  Whether any later step checks the code: unknown.
- The first login-path server is `spring18.gosredirector.ea.com:42230`, over TLS, an
  HTTP POST to `/redirector/getServerInstance`, sent through the console HTTP functions:
  confirmed. This confirms the chain R-002 rated likely.
- The error on screen follows from our listener not completing the TLS handshake:
  likely.
- No other port was dialed, so no further round of this spike is needed: confirmed for
  both runs.
- The router discovery packet is the game's own: likely. Every place the emulator starts
  its own discovery is switched off under `hut_local_mode`.
- Refused PSN WebApi requests do not stop the connection to the redirector: confirmed.
  Whether Ultimate Team needs them later: unknown.

## Consequences
- U1: sign-in works as far as the redirector. Next is TLS on the listener (T-030,
  T-031).
- T-030: the hello comes from the emulator's TLS library, and certificate checks are
  skipped for these requests, so conclusion (a), no game change, looks likely. A
  handshake must confirm it.
- Problem for T-033, for the owner to decide there: it requires a strict
  `net-report.ps1`, which would fail today on the three refused names and the discovery
  packet. Listing the names in the redirect table with an empty address would cover the
  names, not the packet.
- `docs/protocol.md` updated.
- Design section 7 lists the redirector's port and TLS use as unknown: propose marking
  them confirmed.

## Not done
- NP calls the emulator logs only at debug level are not listed.
- The request body was not seen: the handshake did not complete.
- `gcs.ea.com` and the telemetry names were left failing.
