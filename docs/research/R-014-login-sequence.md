# R-014: The login sequence

Task: T-052. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
What does the game ask the Blaze server, in what order, and what stops it first on the
way to the online menu and Hockey Ultimate Team?

## Method
Runs of the real game against the dispatcher of T-050. The owner asked the agent to
carry out the manual step with the `game-test` skill, to count for it, allowed the
emulator's `Lib.Net` and `Lib.Http` log levels to be raised for a run (file backed up,
restored and compared), and allowed different default replies to be tried.

1. Copy `.local\emu\user\config.json`; raise `Lib.Net:warning` and `Lib.Http:warning` in
   its log filter to `debug`.
2. `game.ps1 -Action Launch`. Take pictures; at the main menu wait at least a minute;
   select Hockey Ultimate Team; note what appears.
3. `game.ps1 -Action Close` (network report, game folder comparison, server stopped,
   firewall rules kept). Put the settings file back and compare it with the copy.
4. `dotnet run --project src\Hut.Admin -- unhandled --log <session file>`, then read the
   protocol log and the emulator log.
5. Repeat with another default reply in `config\hut.jsonc` where the result calls for
   it; every setting tried and its result is recorded below.
6. Static reading of what the requests' replies hold, with the tool of R-007
   (`extract.py ... type <name>`), and of the crash address, with `func.py` (R-008) and
   `disasm.py` (R-002). Output under `.local\research\t052\`.

Expected: the game gets an answer to its first `ping`. An empty reply may not be enough,
because the reply type has a field (`serverTime`).

## Evidence

### Runs
All times in the file names are UTC. Settings file restored afterwards and identical to
its copy. "Reply" is the default for every request nothing handles.

| Run | Reply | Protocol log session | Emulator log (`.local\logs\emulator\`) | Result |
|---|---|---|---|---|
| 1 | empty success (0) | `20261130-014819Z-3b4a71` | `20261130-014821-916Z.log` | three requests; message after the title screen; crash on OK |
| 2 | empty success (0) | `20261130-015233Z-afd978` | `20261130-015235-923Z.log` | the same, crash included |
| 3 | error, code 1 | `20261130-015512Z-ad34e5` | `20261130-015514-529Z.log` | dropped at the first request; main menu works |

Pictures are under `.local\agent-test\` in folders `20261130-014819Z`, `-015233Z` and
`-015512Z`.

### Requests with empty replies (runs 1 and 2, one connection, the same in both)

| Order | Time after the first | Request | Decoded body | Our reply |
|---|---|---|---|---|
| 1 | 0 | 9.2 Util `ping`, number 0 | no fields | empty |
| 2 | 33 ms | 9.7 Util `preAuth`, number 1 | below | empty |
| 3 | 61 ms | 9.1 Util `fetchClientConfig`, number 2 | `CFID` = `NHL_CTS_CONNECTION` | empty |
| 4 on | every 15 s | keep-alive (kind 4, component 0, command 0), numbers 3, 4, ... | no fields | ping reply |

No request had metadata; all had user index 0. Nothing else arrived on the connection
(about 75 s). It ended with a reset when the emulator process died.

`preAuth` body (names of the types are from the binary):

| Tag | Content |
|---|---|
| `CDAT` | message: `CTRY` 21843 ("US" as a number), `IITO` 0, `LANG` 1701729619 ("enUS"), `SVCN` `nhl-2024-ps4-gen4`, `TYPE` 0 |
| `CINF` | message: `BSDK` `16.1.0`, `BTIM` `Mar 13 2024 21:30:15`, `CLNT` `NHL2024`, `CPFT` 20, `CSKU` `74736`, `CTRY` 21843, `CVER` `1.60_4760162`, `DSDK` `16.1.1`, `ENV` `prod`, `LOC` 1701729619, `PTVR` `1.1`, `PUSH` empty, `TTID` `CUSA37933_00` |
| `FCCR` | message: `CFID` `BlazeSDK` (a configuration section, asked for inside preAuth) |
| `LADD` | a number: this PC's network address with its bytes reversed |

### With an error reply (run 3)
`ping` gets kind 3 with `ERRC` 1; the connection closes 25 ms later, with no further
request. The game asked the redirector again, and connected and pinged again, twice more:
after the title screen was left and on selecting Hockey Ultimate Team (message numbers
0, 1, 2).

### What appeared on screen (the manual step)

| Step | Empty replies (runs 1, 2) | Error replies (run 3) |
|---|---|---|
| Title screen, Cross | "NETWORK CONNECTION ISSUE" | "NETWORK CONNECTION ISSUE" |
| OK | the game closes (crash) | main menu with `HUTPlayer` |
| Hockey Ultimate Team | not reachable | "NETWORK CONNECTION ISSUE"; OK returns to the main menu |

### Between the replies and the message (runs 1 and 2, emulator log)
The game's own diagnostic lines (`[Tty]`) show that leaving the title screen starts EA's
account and online SDK ("EADP"). Run 1, from line 11724:

| Line | The game reports |
|---|---|
| 11725 | `DirectorService`: a `clientId` is required for creating its hub |
| 11835 to 11837 | `ID20AuthService` (sign-in): empty redirect URL, no client secret, not initialized |
| 11859 | no valid `appId` or `clientId` |
| 11885 | its request to `gcs.ea.com` fails; the address has an empty application id (`/application_id/?...`) |

The same lines are in run 2 (from line 12674). Run 3 logs none of them: its 26 `[Tty]`
lines stop at start-up. The log also prints default addresses of EA's gRPC services
(`accounts.grpc.ea.com`, `gateway.grpc.ea.com` and others). No name lookup for any of
those was seen.

New name lookups in runs 1 and 2, all answered "fail" by the emulator:
`update.layer.ea.com`, `assets.layer.ea.com`, `assets.layer2.ea.com` (web requests for
EA's in-game web layer). Nothing left the PC. The strict report failed on run 1 because
the names were not listed; as design section 3.2 says, they were added to
`config\hut.jsonc` with an empty address. The strict report on runs 2 and 3: OK, with
the accepted router search; run again on run 1's log with the three names listed: OK.
The report reads the list from the emulator's settings (`-Config`), so with the restored
copy, which predates the names, it fails on runs 1 and 2 until the next launch writes
the new list. `snapshot-game.ps1 -Compare`: unchanged after all three.

### PSN and sign-in calls (all three runs)
Before the redirector request: one authorization code, answered by the emulator with its
local placeholder. 8 PSN WebApi sends (`commerce`): 4 before the redirector request, 4
just after the Blaze connect. No second code was asked for after the Blaze connection.

### The crash (runs 1 and 2)
- Emulator log: unhandled exception `0xc0000005` (memory access violation) in a game job
  thread, right after OK; a dump is in `.local\emu\user\log\`.
- Address in the binary: `0x3BA988F` both times (`0x8D5988F` less load address
  `0x51B0000`; `0x8E1988F` less `0x5270000`).
- The function (`0x3BA5240` to `0x3BABE60`) refers to the names
  `MainHubFeatures::ModeInfoGetCallback2...`, `nhl-data:main-hub:features:mode:options:get`
  and `nhl-job:online-config:featured-tiles:list:get`: it builds the main menu. The
  failing instruction reads through a pointer, in a loop over three entries, shortly
  after the featured-tiles list is used.
- Earlier runs (T-045, T-062) pressed OK on the same message and reached the main menu,
  as run 3 did.

### What the replies can hold (static, from the binary's type descriptions)

| Reply type | Fields |
|---|---|
| `Blaze::Util::PingResponse` | `STIM` serverTime (uint32) |
| `Blaze::Util::PreAuthResponse` | `ASRC` authenticationSource, `CIDS` componentIds (list), `CLID` clientId, `CONF` config (`FetchConfigResponse`), `ESRC` entitlementSource, `INST` serviceName, `MAID` machineId, `MINR` underageSupported, `NASP` personaNamespace, `PILD` legalDocGameIdentifier, `PLAT` platform, `QOSS` qosSettings (`QosConfigInfo`), `RELT` releaseType, `RSRC` registrationSource, `SVER` serverVersion |
| `Blaze::Util::FetchConfigResponse` | `CONF` config (map of text to text) |

`PingResponse` and `PreAuthResponse` go with their commands by name, as does
`FetchConfigResponse` with `fetchClientConfig` (no `FetchClientConfigResponse` is
described). Which fields the game needs was not read.

## Conclusion

| Question | Answer | Confidence |
|---|---|---|
| What does the game ask, in order? | `ping`, `preAuth`, `fetchClientConfig` (`NHL_CTS_CONNECTION`), then keep-alives | confirmed (two runs) |
| Is the empty reply accepted? | For `ping` the game goes on; so it does after empty `preAuth`. Whether either is enough for later steps is unknown | confirmed (it goes on) |
| Is an error reply to `ping` accepted? | No: the game drops the connection at once | confirmed (one run, three attempts) |
| Is R-012's body encoding right on a real connection? | Yes: `preAuth` and `fetchClientConfig` decode completely, nested messages included | confirmed |
| Keep-alive | Kind 4 after 15 s; our kind 5 answer keeps the connection | confirmed (two runs) |
| Where does it stop? | After `fetchClientConfig`: no login request is sent. Leaving the title screen then shows the message | confirmed |
| Why does it stop? | EA's SDK starts without a client id, secret and redirect URL. These very likely come from the `preAuth` reply or the configuration it asks for, which we sent empty | the errors are confirmed; the source of the values is inferred (`CLID` matches by name only) |
| Why does it crash? | The main menu is built as if online and meets missing online data | likely: crashes only with empty replies; the missing item is unknown |
| Is an EA account step in the way? | Yes, in the sense that the EA SDK must be configured first. Whether it then needs its own server (web or gRPC) before the game sends a login is unknown | inferred |
| Is a PSN WebApi step in the way? | Not up to this point: the same calls are made in every run, also in those where the game goes on to send `preAuth` | likely; later need unknown |

## Consequences

### Setting left in place
`blaze.default_reply_error_code` is now 1 (it was 0 in T-050), in the code's default and
in `config\hut.jsonc`: with empty replies the owner's game would crash after the title
screen. This is a setting choice, within design 3.4 ("error code or empty success").

### Proposed answer tasks (need the owner's approval; none added)

| ID | Type | Proposal |
|---|---|---|
| T-053 | spike | Static: which fields of the `preAuth` reply and which keys of the `BlazeSDK` and `NHL_CTS_CONNECTION` sections the game reads, where EADP's client id, secret and redirect URL come from, and which missing item causes the crash |
| T-054 | build | Handlers for `ping` and `preAuth`, with local placeholder values only |
| T-055 | build | Handler for `fetchClientConfig`, the values kept in a file with comments |
| T-056 | spike (manual) | Run again with empty replies for the rest; record the next requests and any web or gRPC request of the EA SDK; propose what follows |
| T-057 | build (conditional) | Local stand-in for the EA account step, if T-056 shows one (design 3.3: local placeholders, no real credentials) |
| T-058 | build | `Authentication` login, `postAuth` and the notifications the game waits for, as T-056 and static reading establish them |

T-059 stays free. T-060 (the gate) follows.

Approved by the owner and added 2026-11-29, with the design note below.

### Other
- `docs\protocol.md` updated.
- Proposed for `docs\design.md` (owner approval): in 3.3, record that the EA SDK is
  configured after the Blaze `preAuth` exchange (inferred) and that the Blaze connection
  precedes it; mark the Blaze header and body as seen on a connection.

## Not done
- No reply with contents was tried: that is answer-task work.
- Different defaults per command are not possible (the setting is per component, and all
  three requests belong to Util).
- The crash dump was not analyzed beyond the address and the names in the function.
- Which `preAuth` or configuration field the SDK reads was not traced.
