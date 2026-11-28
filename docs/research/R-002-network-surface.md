# R-002: Network surface of the 1.60 game binary

Task: T-020. Date: 2026-11-28. Time spent: 1 of 2 sessions.
Unknowns addressed: U1, U6.

## Question

Which console libraries and functions does the 1.60 binary import for networking,
sign-in and commerce; which host names and ports does it contain; which of them belong
to the login path? Where possible: which port does the redirector use, and is it
encrypted?

Terms used below:

| Term | Meaning |
|---|---|
| Import | A console system function the game calls by reference. In the emulator, each call lands in the emulator's own code. |
| NP | Sony's PlayStation Network libraries. |
| DirtySDK | EA's networking library, compiled into the game. |
| ProtoHttp, ProtoSSL | DirtySDK's web request module and its own encryption (TLS) module. |
| `sceHttp`, `sceHttps` | The console's web request functions, with and without encryption. |
| TLS | The encryption used by HTTPS. |
| gRPC, HTTP/2 | A newer request style used by EA's shared services. |

## Method

Static reading only. The game was not run for this task, and nothing was written under
the game folder. Runtime lines quoted below come from the T-013 run's emulator log.

1. Input: `GAME\game-UPDATE\eboot.bin` (188,338,041 bytes) and the `.prx` modules in
   `game-UPDATE\` and `game-UPDATE\sce_module\`. They are PS4 "SELF" files with
   unencrypted, uncompressed segments.
2. Small Python 3.13 scripts (standard library only) in
   `.local\research\t020\scripts\`, not tracked, present only on this PC. The file
   layout was taken from the emulator's loader (`src\core\loader\elf.*`,
   `src\core\module.cpp`). Function names come from the emulator's table
   `src\core\aerolib\aerolib.inl`, which maps the 11-character import codes to names.
3. Disassembly: `llvm-objcopy` and `llvm-objdump` from the Visual Studio Build Tools
   (already installed), on short address ranges.
4. Emulator source at the pinned commit `035d65c9`, read only.

Commands, from `REPO\.local\research\t020` (`$g` = `GAME\game-UPDATE`, `$llvm` = the
Build Tools folder `VC\Tools\Llvm\x64\bin`, `$aero` = the `aerolib.inl` path):

| Purpose | Command |
|---|---|
| Imports | `python -I scripts\imports.py $aero imports.tsv "$g\eboot.bin" <each .prx>` |
| Host and URL strings | `python -I scripts\hosts.py hosts.tsv "$g\eboot.bin" <each .prx>` |
| What refers to an address | `python -I scripts\xref.py "$g\eboot.bin" <hex address>...` |
| Tables of pointers | `python -I scripts\dump.py "$g\eboot.bin" <start> <end>` |
| Disassemble a range | `python -I scripts\disasm.py "$g\eboot.bin" $llvm <start> <end>` |
| Who calls an import | `python -I scripts\callers.py "$g\eboot.bin" <function name>...` |

What the scripts do, should they need rewriting: read the SELF segment table and ELF
program headers; parse the "dynamic library data" segment for symbols (named
`code#library#module`) and relocations; search the code segment for instructions whose
relative target is a given address.

Addresses below are the binary's own (load base 0).

## Evidence

### 1. Imports present

`eboot.bin` imports 848 functions. All were named. The network, sign-in and commerce
ones:

| Library | Count | Functions |
|---|---|---|
| libSceNet | 37 | Sockets (`sceNetSocket`, `Bind`, `Listen`, `Accept`, `Connect`, `Send`, `Sendto`, `Recv`, `Recvfrom`, `Shutdown`, `SocketClose`, `SocketAbort`), options and names (`Setsockopt`, `Getsockopt`, `Getsockname`, `Getpeername`, `GetSockInfo`), name lookup (`ResolverCreate`, `StartNtoa`, `Abort`, `GetError`, `Destroy`), waiting (`EpollCreate`, `Control`, `Wait`, `Destroy`), helpers (`Htonl`, `Htons`, `Ntohl`, `InetNtop`, `InetPton`, `GetMacAddress`, `ErrnoLoc`, `PoolCreate`, `PoolDestroy`, `Init`, `Term`) |
| libScePosix | 11 of 45 | `socket`, `bind`, `connect`, `accept`, `select`, `send`, `sendto`, `recv`, `recvfrom`, `setsockopt`, `getpeername` |
| libSceNetCtl | 8 | `Init`, `Term`, `GetState`, `GetInfo`, `GetResult`, `CheckCallback`, `RegisterCallback`, `UnregisterCallback` |
| libSceHttp | 37 | `sceHttpInit`, `Term`; template, connection and request create and delete (`CreateRequest2`); `AddRequestHeader`, `SendRequest`, `ReadData`, `WaitRequest`, `GetStatusCode`, `GetAllResponseHeaders`, `GetResponseContentLength`, `GetLastErrno`; epoll create, set, unset, destroy; timeouts (resolve, connect, send, receive), `SetResolveRetry`, `SetNonblock`, `SetChunkedTransferEnabled`, `SetInflateGZIPEnabled`, `SetRedirectCallback`, `SetCookieRecvCallback`; `sceHttpsLoadCert`, `UnloadCert`, `SetSslCallback`, `SetSslVersion`, `GetSslError`, `EnableOption`, `DisableOption` |
| libSceSsl | 3 | `sceSslInit`, `sceSslTerm`, `sceSslGetPem` |
| libSceNpManager | 20 | `sceNpGetState`, `RegisterStateCallbackA`, `UnregisterStateCallbackA`, `CheckCallback`, `CheckNpAvailabilityA`, `CheckPlus`, `NotifyPlusFeature`, `GetAccountIdA`, `GetAccountCountryA`, `GetAccountLanguageA`, `GetOnlineId`, `GetNpId`, `GetUserIdByAccountId`, `GetParentalControlInfoA`, `SetContentRestriction`, `CreateRequest`, `CreateAsyncRequest`, `PollAsync`, `AbortRequest`, `DeleteRequest` |
| libSceNpAuth | 5 | `sceNpAuthCreateAsyncRequest`, `GetAuthorizationCodeA`, `PollAsync`, `AbortRequest`, `DeleteRequest` |
| libSceNpWebApi | 16 | `Initialize`, `Terminate`, context, handle and request create and delete, `SendRequest2`, `ReadData`, `AddHttpRequestHeader`, `AbortRequest`, push event filter and callback |
| libSceNpCommerce | 8 | Commerce dialog (initialize, open, status, result, close, terminate), PS Store icon show and hide |
| libSceNpToolkit2 | 13 | Only user profile lookup (`UserProfile::getNpProfiles`) and its callback plumbing |
| Other NP and web | 37 | NpParty (6), NpTrophy (6), NpProfileDialog (4), InvitationDialog (6), WebBrowserDialog (6; the same library entry also carries 9 file read and write functions) |

Not imported by `eboot.bin`, although their library names are listed in it: HTTP/2
(`libSceHttp2`), matchmaking (`libSceNpMatching2`), sign-in dialog. No function that
sends or receives data through `libSceSsl` is imported.

`sce_module\libSceNpToolkit2.prx` (Sony's helper module, shipped with the game) has its
own imports, among them `sceNpAuthGetIdTokenA` and `sceNpAuthGetAuthorizationCodeA`,
20 NpWebApi functions, commerce dialogs, NpMatching2, NpScore and NpTus. In the T-013
log, the emulator answers the game's 13 Toolkit functions with placeholders ("Stub
resolved"). No other shipped `.prx` imports network functions.

Limit: this lists what is imported at load time. Functions looked up while the game
runs would not appear.

### 2. Which code uses the console web functions

- The binary has one call site each for `sceHttpCreateTemplate`, `CreateConnection`,
  `CreateRequest2` and `SendRequest`, all between `0x13010f1` and `0x1303a70`. This code
  labels itself `protohttpps4` and builds the user agent
  `ProtoHttp %d.%d/DS %d.%d.%d (PlayStation4)`. So in this build **DirtySDK's ProtoHttp
  runs on top of the console's `sceHttp`/`sceHttps`**.
- The same code calls `sceHttpsLoadCert` (4 sites), `SetSslCallback`, `SetSslVersion`,
  `EnableOption` and `DisableOption`, and picks `https` or `http` from a flag
  (`0x13018f5` to `0x1301933`).
- `sceSslInit` has two callers: DirtySDK's network start-up (`0x131ec3a`) and EA's
  friends service, which uses it to set up the NP WebApi (`0x7aa0f15`). The same two
  places call `sceHttpInit`. This answers the lead from R-001: those calls are normal
  start-up of the web libraries.
- DNS: the only `sceNetResolverStartNtoa` call is DirtySDK's (`0x1322a72`).
- T-013 log: `sceHttpsLoadCert` and `sceHttpsSetSslCallback` ran offline; no web
  request was dispatched (no "dispatched to async worker" line). The game did send NP
  WebApi requests for entitlements and store containers
  (`/v1/users/me/entitlements?...`, `/v1/users/me/container/...`).

### 3. Redirector: host, port, encryption

The function at `0x775c250` fills in the redirector address:

| Value | Rule found | Where |
|---|---|---|
| Port | **42230** by default; a non-zero override port is used only together with an override host | `0x775c28d`, `0x775c2a2` |
| Secure flag | **on** by default; with an override host it follows a second setting | `0x775c2a6`, `0x775c292` |
| Host | An override host if set; otherwise one of four names from a table at `0xa7c1440` | `0x775c2f8` to `0x775c303` |

Table order: 0 `.sdev`, 1 `.stest`, 2 `.scert`, 3 production. The index is 0 when the
configured environment value (object offset `0x5cc`) is zero. Otherwise it is derived
from a value held by a DirtySDK module, through an eight-entry map at `0x9676218`
(1, 2, 3, 3, 3, 3, 3, 0), defaulting to production. Which value arises in our emulator
is unknown.

How the address is used:

- The caller at `0x775ae57` copies the result into a connection object, at offset
  `0x10` (copy at `0x775afe9`). The redirector component has number 5 in the game's own
  factory (`0x76d5860`).
- The HTTP connection's send function (`0x7763360`; the class labels itself
  `HttpConnection`) reads the secure flag at object offset `0x144`, writes `https://` or
  `http://` (stored scrambled in the binary and unscrambled at this point), appends the
  host from offset `0x42` and the port from offset `0x142`. Those offsets equal `0x10`
  plus the address layout above.
- The same function hands the URL to ProtoHttp (`0x1300a70`, then `0x1300ec0`), the
  `sceHttp`-based code of section 2.
- A request table names the path `redirector/getServerInstance` with method `POST`
  (`0xa7b7640` onwards).
- Nearby code uses the content type `application/xml` and an `X-BLAZE-METHOD` header
  (`0x7731685`, `0x7731709`, `0x7762b6d`).
- Near the same caller, the game picks the text `standardSecure_v4` or
  `standardInsecure_v4` (`0x775aca7`).

### 4. What the emulator would do with that request

From `src\core\libraries\network\http.cpp` at the pinned commit:

- Web requests are performed by a bundled HTTP library (cpp-httplib), only when the
  emulator's network switch is on. Our build has its HTTPS support compiled in.
- If the game has loaded its own certificate authorities with `sceHttpsLoadCert`, the
  emulator **turns server certificate checking off** for that context. The T-013 log
  shows this marking happening.
- `sceHttpsSetSslCallback` is a placeholder: the game's certificate callback is stored
  nowhere and never called.
- The HTTP library looks up host names itself. It does not pass through the emulator's
  console resolver (`net_resolver.cpp`).

### 5. Other TLS code in the binary

DirtySDK's own TLS (ProtoSSL) strings, TLS cipher suite names, a built-in EA
certificate authority (about `0xaa405e0`) and the host `gosca.ea.com` (referenced at
`0x1330bc3`, next to `*.ea.com` and `*.easports.com`) are present. EA's shared
services appear to be called with gRPC through a DirtySDK HTTP/2 module (`ProtoHttp2`,
known from message texts). No console HTTP/2 function is imported, so that traffic is
unlikely to go through `sceHttp`.

### 6. Hosts and ports

91 distinct host-like strings were found, all in `eboot.bin`. "Expected at login" means: do we
expect a connection between starting the game online and reaching the online menu? A
name in the binary does not show it is contacted.

| Service | Production host and port | Expected at login | Reason |
|---|---|---|---|
| Redirector | `spring18.gosredirector.ea.com:42230` | yes | Section 3; first step toward the Blaze server |
| Redirector, test | `spring18.gosredirector.{sdev,stest,scert}.ea.com:42230` | unknown | Chosen only for a non-production environment value |
| Blaze server | not in the binary; named by the redirector's answer | yes | Inferred from the redirector's purpose |
| EA account and gateway | `accounts.ea.com`, `gateway.ea.com` (path `/proxy`), `signin.ea.com` (443) | unknown | Built-in defaults of EA's shared-service library |
| EA gRPC gateways | `gateway.grpc.ea.com`, `accounts.grpc.ea.com` (443) | unknown | Includes the PS4 auth requests (`/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4...`); whether login uses them is not shown |
| Certificate service | `gosca.ea.com` | unknown | Used by DirtySDK's TLS code |
| Telemetry | `pin-river-grpc.data.ea.com`, `pin-em-grpc.data.ea.com` (443), `freeform-river.data.ea.com` | unknown | Expected not to be required |
| Error reports | `collector.errors.ea.com`, `a-collector.errors.ea.com` (443) | unknown | Expected not to be required |
| Experiments | `experimentation-grpc.data.ea.com`, `experimentation-tracking-grpc.data.ea.com` | unknown | |
| Push and real-time messages | `pn.tnt-ea.com`, `rtm.tnt-ea.com` (9000) | unknown | |
| Social | `api.k.social.ea.com`, `groups.social.ea.com` | unknown | |
| Stats and leaderboards | `stats.gameservices.ea.com`, `leaderboards.gameservices.ea.com` (11000), `leaderboards-api-ext.leaderboards.ea.com` (443) | unknown | |
| Messaging and content (mcr) | `api.mcr.ea.com:4430`, `q.mcr.ea.com` | unknown | |
| Save and cloud (`gcs`) | `gcs.ea.com` | unknown | Purpose guessed from the name only |
| Layered content | `update.layer.ea.com`, `assets.layer.ea.com`, `assets.layer2.ea.com` | unknown | |
| Peer address check | `http://<host>:<port>/getPeerAddress` (host and port filled in at run time) | unknown | |
| Speech service (Microsoft) | `<region>.api.cognitive.microsoft.com` | unknown | Expected not to be required |
| Test and staging copies | the `.int`, `.lt`, `-load`, `-e2e`, `-stage`, `-test` forms of the above, `update-cert`, `update-integration`, `assets-dev`, one `*.elb.us-east-1.amazonaws.com` address | no | Belong to non-production configuration blocks |
| Local only | `127.0.0.1`, `http://127.0.0.1/login_successful.html` | no | Never leaves the PC |
| Not hosts the game contacts | `www.w3.org`, `adobe.com`, `flash.net`, `llvm.*`, `TwinkleJsBindings.KvStore.info`, `xboxlive.com`, `ea.com` in a message, `www.digicert.com` inside certificate data | no | Namespaces, identifiers or certificate text |

Many of these defaults can probably be replaced at run time by configuration from EA's
servers, so more hosts may appear that are not in the binary.

## Conclusion

| Claim | Confidence |
|---|---|
| The imports in section 1 are what the binary declares | confirmed |
| DirtySDK ProtoHttp is built on the console `sceHttp`/`sceHttps` in this build | confirmed (code) |
| Redirector default port 42230, secure on by default | confirmed (code); not yet observed on the wire |
| The redirector request is `https://<redirector host>:42230/redirector/getServerInstance`, an HTTP POST sent through `sceHttp` | likely: each link is in the code, but the chain was not observed running |
| Its body is XML | likely |
| Production host is the one used in our emulator | likely |
| In our emulator, that request's TLS is done by the emulator with certificate checking off, so no game patch is needed for this connection | likely; T-030 must confirm by a handshake |
| gRPC hosts use the game's own TLS (ProtoSSL) | likely |
| How the Blaze server connection is carried and encrypted | unknown |
| Which hosts besides the redirector are needed at login | unknown (T-026, T-029) |

U6 (can this be done in the emulator alone?): **likely yes for the redirector**, still
unknown for the Blaze server connection and the gRPC services.

## Consequences

Proposed; the owner approves changes to the design, an ADR or the plan.

1. **Design E6, E8 and sections 3.1 and 3.2.** They assume game traffic is encrypted
   by ProtoSSL and that the emulator's certificate skip is of little use. Part of the
   traffic, likely including the redirector, goes through the console HTTP library,
   where that skip applies.
2. **T-022 and T-023.** The redirect table and loopback guard must cover the HTTP
   client in `http.cpp`, which does its own name lookups. A table only in the console
   resolver would miss the redirector, and with networking on the request would go to
   the real host (the firewall rule would still block it). T-023's description already
   names this path for the guard; T-022's does not name it for redirects.
3. **T-029.** Listen on 42230 and redirect all four redirector names. The first bytes
   will come from the emulator's TLS library, not from the game's.
4. **T-030.** First test the console HTTP path (probably conclusion (a), no change
   needed), then look at ProtoSSL for other connections. Note that the emulator's skip
   depends on a certificate having been loaded.
5. **T-027 and T-028** (NP functions on the login path, for `progress.md` under T-028):
   the game imports `sceNpGetState`, `RegisterStateCallbackA`, `CheckCallback`,
   `CheckNpAvailabilityA`, `CheckPlus`, `GetAccountIdA`, `GetOnlineId`, `GetNpId`,
   `GetUserIdByAccountId`, `GetAccountCountryA`, `GetAccountLanguageA`,
   `GetParentalControlInfoA` and `sceNpAuthGetAuthorizationCodeA`. At the pinned commit,
   `CheckNpAvailabilityA`, `CheckPlus`, the account ID, online ID, NP ID, country and
   language queries return "signed out" without shadNet. `eboot.bin` asks only for an
   authorization code; the ID token request is in the Toolkit module, whose functions
   the emulator currently stubs.
6. **NP WebApi.** The game calls it even offline (entitlements, store containers). How
   the emulator answers once signed in belongs to T-029.

## Not done

- No traffic was captured and the game was not run with networking.
- The Blaze server connection's transport, the contents of any request, and what the
  game's certificate callback checks were not examined.
- Callers of the socket functions were not all identified.
- Game data files were not searched for further host names or configuration.
