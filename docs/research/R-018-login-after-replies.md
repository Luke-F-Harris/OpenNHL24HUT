# R-018: What the game asks after the login replies

Task: T-056. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U1, U2.

## Question
With `ping`, `preAuth` and the configuration answered (T-054, T-055), what does the game
ask next, of our Blaze server or of the EA SDK's servers, and where does it stop?

## Method
Runs of the real game as in R-014, carried out by the agent with the `game-test` skill,
which the owner asked to count for the manual step.

1. Copy `.local\emu\user\config.json`; raise `Lib.Net` and `Lib.Http` in its log filter
   to `debug`.
2. Set `blaze.default_reply_error_code` in `config\hut.jsonc` as the run table says.
3. `game.ps1 -Action Launch`; pictures at each step; leave the title screen, select OK
   and Hockey Ultimate Team, note what appears.
4. `game.ps1 -Action Close` (network report, game folder comparison, server stopped).
5. `dotnet run --project src\Hut.Admin -- unhandled --log <session file>`; read the
   protocol log and the emulator log.
6. Restore both settings and compare the emulator settings with the copy.

Expected: the game accepts `preAuth`, no crash at the main menu, and either a login
request or a request of the EA SDK to a server.

Between runs 1 and 2, the cause of run 1's crash was read from the binary (as in R-017)
and 16 names were added to the `preAuth` configuration (below).

## Evidence

### Runs
| Run | Default reply | `preAuth` names | Protocol log session | Emulator log (`.local\logs\emulator\`) | Result |
|---|---|---|---|---|---|
| 1 | 0 | 7 (T-054) | `20261130-025455Z-b41950` | `20261130-025458-059Z.log` | message after the title screen; crash on OK |
| 2 | 0 | 23 | `20261130-025905Z-61a938` | `20261130-025907-560Z.log` | main menu after OK; HUT shows the message; no crash |
| 3 | 1 | 23 | `20261130-030348Z-af56e7` | `20261130-030351-371Z.log` | main menu; Play Now opens team selection; no crash |

Pictures: `.local\agent-test\` folders `20261130-025455Z`, `-025905Z`, `-030349Z`.

### Requests to our Blaze server (runs 2 and 3; run 1 the same up to the crash)
| Order | Request | Decoded fields | Our reply |
|---|---|---|---|
| 1 | 9.2 Util `ping`, number 0 | none | `STIM` |
| 2 | 9.7 Util `preAuth`, number 1 | `CDAT`, `CINF`, `FCCR` (`CFID` `BlazeSDK`), `LADD`, as in R-014 | `CLID`, `CONF` |
| 3 | 9.1 Util `fetchClientConfig`, number 2 | `CFID` `NHL_CTS_CONNECTION` | the five `CTS_` names, empty |
| 4 on | keep-alive every 15 s | none | ping reply |

No other request arrived, in any run: **no login and no `postAuth`**. Nothing was
UNHANDLED, so the default reply was never used and runs 2 and 3 behave alike. The one
connection stayed open until the game was closed (about 4 minutes in run 2).

### What appeared on screen (the manual step)
| Step | Run 2 |
|---|---|
| Title screen, X | "NETWORK CONNECTION ISSUE" |
| OK | main menu, `HUTPlayer`; the three "Recommended" entries all read "Play Now" |
| Hockey Ultimate Team | "NETWORK CONNECTION ISSUE" |
| OK | main menu |

### The EA SDK (emulator log, run 2; run 1 the same up to the crash)
The three SDK complaints of R-014 (missing client id, client secret, redirect URL) are
gone. After the title screen, and again on selecting Hockey Ultimate Team, the SDK sends:

**gRPC** `/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client` to
`https://accounts.grpc.ea.com` (port 443 by the address's scheme). It fails at the name
lookup ("DNS failure"), so nothing was sent. The SDK logs the request it built:

| Field | Value | Where the value comes from |
|---|---|---|
| `clientId` | `HUTLOCAL-client-id` | our `preAuth` reply |
| `redirectUri` | `http://127.0.0.1/hutlocal-redirect` | our `preAuth` configuration |
| `ps4Ticket` | `HUTLOCAL-` and random digits | the emulator's placeholder authorization code |
| `responseType` | `code` | the SDK |
| `swapXo` | empty | |
| `locale` | `en_US` | |
| `nativeUi` | 1 | |
| `ps4Environment` | `prod` | |
| `releaseType` | `unknown` | |

The name lookup is made by the game directly (`sceNetResolverStartNtoa`), with no
`sceHttp` request: the connection would use the game's own sockets and, likely, its own
encryption.

**Web requests** (through the console's `sceHttp` functions; all fail at the name
lookup):

| Address | When |
|---|---|
| POST `gcs.ea.com/application_id/EADP_SDK_ERRORSDATA_CLIENT` | start-up |
| POST `gcs.ea.com/application_id/HUTLOCAL-client-id` | after the title screen: the SDK asks for its service addresses |
| `freeform-river.data.ea.com/genericEvents` | repeatedly (analytics) |
| `update.layer.ea.com/bundle`, `assets.layer.ea.com/fallback.json`, `assets.layer2.ea.com/fallback.json` | after the title screen (in-game web layer) |

Also: gRPC to `collector.errors.ea.com` (error reports), as in earlier runs.

So the client id of the `preAuth` reply is also the application id in the `gcs` request
(R-017 had this as inferred).

### The crash of run 1, and its fix
- Same place as R-014: binary address `0x3BA988F`, the featured list empty
  (dump `crash_1796007405.dmp`), although the four `MAIN_HUB_FEATURED_TILE_` names were
  sent. R-017 had the wrong names.
- The main menu's own code (`0x3BA4030`) builds the key list: four names from tables at
  `0xA606E60`, `0xA606E80`, `0xA606EA0` and `0xA606EC0`, the column chosen by a
  game setting (`CurrentChoiceId`, 0 to 3):
  `MAIN_HUB_RECOMMENDED_NEW_`, `_NOT_RECENT_`, `_EXPERIENCED_` or `_EXPERT_`, each with
  1 to 4. It only does so while connected; offline it uses a list of its own
  (`0x3BA8D14`).
- With all 16 names sent as `0`, the menu was built in runs 2 and 3. The three "Play Now"
  entries are what `0` shows.

### Network and game folder
`snapshot-game.ps1 -Compare`: unchanged after every run. Nothing left this PC: every
lookup other than the redirector's failed, and the only connections were to 127.0.0.1
(plus the refused router search). In run 1 the strict report warned about one unlisted
name, `accounts.grpc.ea.com`; as design 3.2 says, it was added to `config\hut.jsonc`
with an empty address. The strict report then passes on all three logs (run 1 judged
against the later list). The emulator settings file was restored, identical to its copy;
that copy predates the new name, which the next networked launch writes.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Does the game accept `preAuth` and the configuration? | Yes: the SDK uses our client id and redirect URL, and the main menu is built | confirmed |
| What does it ask next of our server? | Nothing: keep-alives only | confirmed (three runs) |
| What does the SDK ask? | `GetAuthForPs4Client` at `accounts.grpc.ea.com`, plus the web requests above | confirmed |
| Where does it stop? | At that gRPC request: it fails, the game shows "NETWORK CONNECTION ISSUE" and sends no login | that it fails and no login follows: confirmed; that the login waits for it: likely |
| Is T-057 needed? | Yes: the account step needs an answer from a server | likely |
| Default reply setting left | `1`, as before. With it the game does not crash (run 3) and Play Now opens | confirmed |

**What T-058 must answer** cannot be recorded yet: no login was sent. Expected from the
binary, not seen: Authentication `login` (1.10), whose `LoginRequest` has an `AUTH`
(authorization code) field (R-007), then Util `postAuth` (9.8).

## Consequences

### For T-057
The stand-in has to answer a gRPC request, over a connection the game encrypts itself.
Unknown, and to be settled before anything is built:
1. The fields of `GetAuthForPs4ClientResponse` (to be read from the binary).
2. How to point the SDK at this PC: listing `accounts.grpc.ea.com` as 127.0.0.1 (design
   3.2), or another address the SDK takes from the `gcs` configuration or a `preAuth`
   name such as `nucleusConnect`.
3. Whether the game accepts our certificate on that connection. If its own check
   applies, an emulator change or a patch would be needed, which needs the owner's
   approval.

### Documents
- `docs\protocol.md` updated; R-017 has a correction.
- For `docs\design.md` 3.3 (owner approval): the account step is confirmed to follow the
  first Blaze exchange, and its first request is `GetAuthForPs4Client` (the design names
  `GetAuthForPs4BlazeServer`, which was not seen).

### Proposed follow-up (not added)
- The other online-configuration names that screens ask for while connected (R-017
  section 5). Each missing one is an error to its screen, and one has already crashed
  the game. A static task could list them all before more screens are reached.

## Not done
- No certificate or reply was tried on the account connection (T-057).
- Whether other screens crash for missing configuration names: only the main menu, Play
  Now's team selection and the Hockey Ultimate Team entry were opened.
- Which numbers the `MAIN_HUB_RECOMMENDED_` names take besides 0.

## Follow-up: the certificate on the account connection (T-057, 2026-11-29)

One run to settle the third unknown above, with temporary settings only:
`accounts.grpc.ea.com` redirected to 127.0.0.1, a TLS listener on port 443, and the
local certificate remade so that it names that host. Settings, certificates and emulator
settings were restored afterwards (compared). Protocol log session
`20261130-031453Z-df3a71`, emulator log `20261130-031455-698Z.log`.

| Observation | Confidence |
|---|---|
| The SDK resolves the name to this PC and connects to port 443 | confirmed |
| The TLS handshake does not complete: the game's own code does not accept our authority | confirmed |
| It then asks `https://gosca18.ea.com:44325/redirector/findCACertificates` for the authority, naming the host, the port and our authority's name, through `sceHttp` (where the emulator enforces no certificate check, R-005). The name did not resolve | confirmed |
| The SDK then fails the request: `DirtySdkSslError(-25)`, "CA fetch request failed" | confirmed |

No emulator change or patch is shown to be needed. Two routes could give the game our
authority, neither tried:
1. The redirector reply's `certificateList`: the game adds its entries to the trusted
   authorities of its encryption code (confirmed in code, R-011 section 3). That this
   list also serves the account connection is inferred. The XML form of the list is
   unknown.
2. A stand-in for the certificate lookup at `gosca18.ea.com`. Its reply format, and
   whether the game accepts a self-signed authority from it, are unknown.

The run left the game's menus working and `snapshot-game.ps1 -Compare` unchanged. The
strict network report warned about the new name, refused by the emulator; it is now
listed as unreachable and the report passes on that log.

### Why T-057 is not done
It needs, at least: one of the routes above; a server on this PC that speaks gRPC
(HTTP/2 over TLS) on port 443; and the fields of `GetAuthForPs4ClientResponse`, not yet
read. That is far beyond the usual task size, includes unknowns that are spike work, and
needs a decision on how to speak HTTP/2 (the web server of ASP.NET Core, whose runtime
is installed on this PC, would be a new dependency; writing our own is the other way).

### Proposed split (approved 2026-11-29: steps a to d are T-063 to T-066; ADR-0010)
| Step | Type | Content |
|---|---|---|
| a | spike | Static: the XML form of `certificateList`; the fields of `GetAuthForPs4ClientResponse`; what the SDK's connection requires (protocol version negotiation) |
| b | build (manual) | The redirector sends our authority; the account name points at this PC; a run shows the handshake completing |
| c | build | A minimal gRPC listener on loopback port 443, after the HTTP/2 decision (an ADR) |
| d | build (manual) | The account reply with a placeholder code; a run shows the game sending its login |

Approved by the owner 2026-11-30: the `docs\design.md` 3.3 change (made) and the
settings list (added as T-067).
