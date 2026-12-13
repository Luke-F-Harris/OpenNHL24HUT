# Protocol record

Running record of everything learned about how NHL 24 (CUSA37933, app version 01.60)
talks to its servers, and how our local server answers. Required by REQ-150.

## Rules

- Every entry has a **status**:
  - **confirmed**: observed directly, and the evidence is cited (a research note, a
    protocol-log session and record, a test, or an address in the 1.60 binary).
  - **inferred**: reasoned from names, structure or older EA games; not yet observed.
  - **unknown**: needed, but nothing is established.
- Status only moves toward confirmed when new evidence is cited. If evidence
  contradicts an entry, correct it and say what changed and why.
- Describe formats in our own words and tables. No decompiled listings, no captured
  payload dumps beyond the few bytes needed to illustrate a field.
- A name seen in the binary confirms that the name exists, nothing more.
- Code must not rely on an entry that is not confirmed, except behind a clearly
  labeled experiment in a spike.

## Entry template

```
### <Layer>: <Message or behavior name>
- Status: confirmed | inferred | unknown
- Direction: game to server | server to game | both
- Transport: NP call | HTTPS | redirector | Blaze (component, command) | other
- Identifiers: <component and command numbers, path, port, as known>
- Layout: <table of fields: tag or name, type, meaning, status per field>
- Behavior: <when the game sends it, what it expects, what happens on error>
- Our answer: <what the local server replies, and since which task>
- Evidence: <R-00x section, protocol log session and record, test name, binary address>
- Last updated: YYYY-MM-DD (T-xxx)
```

## 1. Sign-in (console NP layer)

### NP: sign-in state
- Status: confirmed (emulator side, and the game's reaction in the log)
- Direction: game to emulator
- Transport: NP call
- Behavior: unchanged upstream, the emulator reports signed out unless shadNet is enabled
  and authenticated. Signed out with the network on, selecting Hockey Ultimate Team
  shows "SIGN IN REQUIRED" (confirmed, R-003). Signed in, the game registers for the
  state, receives SignedIn, reads the online ID, asks for an authorization code and goes
  on to the redirector; the main menu shows the online ID (confirmed, R-004).
- Our answer: with `hut_local_identity`, one local user is reported signed in with the
  configured online ID and account ID, and one state change is queued for the game's
  callback (since T-027).
- Evidence: `docs/design.md` E2, E3; R-003; R-004; `emulator/README.md`.
- Last updated: 2026-11-28 (T-029)

### NP: authorization code and ID token
- Status: partly confirmed: the game asks for a code, asynchronously, with scope
  `psn:s2s`, and goes on to the redirector with our placeholder (R-004). Unknown: whether
  a later step checks the value.
- Behavior: the game executable imports only the authorization-code request
  (`sceNpAuthGetAuthorizationCodeA`). The ID token request is imported by the shipped
  Toolkit module, whose functions the emulator currently stubs. Imports confirmed.
- Our answer: with `hut_local_identity`, a random placeholder starting `HUTLOCAL-` for
  the signed-in user (since T-028). Our own stand-in, not the real format.
- Evidence: unchanged upstream, signed-out errors without shadNet, `docs/design.md` E2;
  R-002 section 1; R-004; `emulator/README.md`.
- Last updated: 2026-11-28 (T-029)

### PSN WebApi: commerce and entitlement calls
- Status: unknown (required responses). Confirmed: the game sends them even offline.
- Transport: NP call (console NP WebApi)
- Identifiers: GET `/v1/users/me/entitlements` (types `service` and `unified`) and GET
  `/v1/users/me/container/<product labels>`
- Behavior: signed in, the game sends them around its first redirector connection, and
  connects although they are refused (confirmed, R-004).
- Our answer: none; the emulator refuses them as "not signed in" without shadNet (from
  its source).
- Evidence: T-013 emulator log, R-002 section 2, R-004.
- Last updated: 2026-11-28 (T-029)

## 2. EA account step

### Hosts contacted before sign-in
- Status: confirmed (names, from an observed run)
- Direction: game to server
- Transport: HTTPS for the error collectors (port 443, from the game's own messages);
  inferred for the other two
- Identifiers: `collector.errors.ea.com` (looked up repeatedly), `gcs.ea.com` (once),
  `freeform-river.data.ea.com` (repeatedly). `a-collector.errors.ea.com` is set up but
  was not looked up.
- Behavior: attempted during startup while signed out. With every lookup failing, the
  game still reaches its menus.
  Signed in, the same three are looked up (R-004).
- Our answer: none; the names fail to resolve.
- Evidence: R-003, R-004.
- Last updated: 2026-11-28 (T-029)

### AuthService::GetAuthForPs4BlazeServer and gRPC gateway hosts
- Status: unknown (names exist in the binary; whether, when and how they are used is not established)
- Identifiers: gRPC path
  `/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4BlazeServer`; built-in default
  hosts include `gateway.grpc.ea.com` and `accounts.grpc.ea.com`, port 443. A template
  `%s/connect/auth?response_type=code` sits beside the key name `nucleusConnect`.
- Evidence: `docs/design.md` E7; R-002 sections 5 and 6.
- Last updated: 2026-11-28 (T-020)

### EA account and online SDK (EADP) in the game
- Status: confirmed (the game's own log lines); the source of its settings is inferred.
- Behavior: with a Blaze connection open and `preAuth` answered empty, leaving the title
  screen starts the SDK. It reports a missing client id (needed for its hub), no client
  secret, an empty redirect URL and an empty application id, and its request to
  `gcs.ea.com` fails. It also requests `update.layer.ea.com`, `assets.layer.ea.com` and
  `assets.layer2.ea.com` (not resolved). It prints default gRPC addresses
  (`accounts.grpc.ea.com`, `gateway.grpc.ea.com`); no lookup for them was seen.
- Seen in runs (R-018): with our `preAuth` reply the three complaints above are gone,
  the client id is used as the application id in the `gcs.ea.com` request, and the SDK
  goes on to `GetAuthForPs4Client` (below).
- Settings (confirmed in code, R-017): the game's configuration provider reads
  `consoleClientId`, `consoleClientSecret`, `identityRedirectUri`, `nucleusConnect`,
  `nucleusProxy`, `consoleProductId`, `projectId`, `environment`, `nucleusEnvironment`,
  `NUCLEUS_SCOPE` and others from the `preAuth` reply's configuration. That the SDK takes
  its client id, secret and redirect URL from the first three is likely. The application
  id probably follows from the client id (inferred, not traced).
- Evidence: R-014; R-017 section 3; R-018.
- Last updated: 2026-11-29 (T-056)

### AuthService::GetAuthForPs4Client (gRPC)
- Status: confirmed (the request, as the SDK logs it; both layouts, read in the code).
  The request has reached our listener (confirmed, T-064) and the game accepts our
  reply (confirmed, T-066).
- Direction: game to server, and the reply
- Transport: gRPC over the game's own HTTP/2 client (`ProtoHttp2`) on its own TLS code
  (ProtoSSL), not `sceHttp`. It offers ALPN `h2` only (confirmed, code). TLS 1.2 or 1.3
  and 17 cipher suites by default (likely). No client certificate unless configured
  (likely). Seen on the connection (confirmed, T-064): TLS 1.3 with `h2` agreed, then
  the HTTP/2 opening text and settings (51 bytes) and 325 bytes holding the request.
- Identifiers: `https://accounts.grpc.ea.com`, path
  `/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client`; messages
  `GetAuthForPs4ClientRequest` and `GetAuthResponse` of that package
- Layout (protobuf; every field is a nested message, absent when not set). Text values
  are a wrapper `StringValue` (field 1, the text); true or false values `BoolValue`
  (field 1, `1` when true). Numbers and types confirmed (code).

| Request field | Name | Type |
|---|---|---|
| 1 | `clientId` | StringValue |
| 2 | `scope` | StringValue |
| 3 | `responseType` (`code`) | StringValue |
| 4 | `redirectUri` | StringValue |
| 5 | `display` | StringValue |
| 9 | `ps4Ticket` (the authorization code) | StringValue |
| 10 | `ps4Environment` | StringValue |
| 1041 | `codeChallenge` | StringValue |
| 1042 | `codeChallengeMethod` | StringValue |
| 1061 | `authenticationSource` | StringValue |
| 1081 | `prompt` | StringValue |
| 2011 | `registrationSource` | StringValue |
| 2092 | `swapXo` | BoolValue |
| 2392 | `locale` | StringValue |
| 2393 | `theme` | StringValue |
| 2531 | `nativeUi` | BoolValue |
| 3043 | `releaseType` | StringValue |

| Reply field | Name | Type |
|---|---|---|
| 1 | `code` | StringValue |
| 2 | `accessToken` | `AccessToken`: 1 `tokenValue`, 2 `tokenType` (StringValue), 3 `expireIn` (Int64Value, its inside likely field 1) |
| 3 | `idToken` | StringValue |
| 4 | `longLiveToken` | StringValue |
| 5 | `state` | StringValue |
| 6 | `callback` | StringValue |
| 7 | `redirectUri` | StringValue |

- Behavior: sent after the title screen and again on selecting Hockey Ultimate Team. It
  fails at the name lookup; the game shows "NETWORK CONNECTION ISSUE" and sends no login.
  With the name pointed at this PC (one experiment), the game connects to port 443 and
  fails on our certificate ("CA fetch request failed", -25). A successful call with a
  non-empty `code` is taken as success (confirmed, code); otherwise a non-empty
  `redirectUri` is read as a web address holding the answer. With our authority trusted
  and no reply, the game gives up after 30 s (`FoundationError(1004)`, "did not receive
  a HTTP2 success response") and shows the same message (confirmed, T-064).
- Our answer: since T-064 the name points at this PC; the `account` listener is a gRPC
  server (T-065). Since T-066: status 0 and a `GetAuthResponse` holding only `code`
  (setting `account.auth_code`, a local placeholder). The SDK logs it as having a code
  and goes on to `GrantTokenByAuthorizationCode` (below). Any other request there gets
  status 12 (not implemented).
- Evidence: R-018; R-019 and its "Follow-up"; binary `0x7960390`, `0x78f3110`,
  `0x79f28e0`, `0x7876ca0`; protocol log sessions `20261130-143906Z-7a4b45` and
  `20261130-144836Z-aa5608`; for the reply `AccountStubTests` and session
  `20261130-151126Z-9dd670`.
- Last updated: 2026-11-30 (T-066)

### TokenService::GrantTokenByAuthorizationCode (gRPC)
- Status: confirmed (the request, as received and as read in the code; the reply's
  layout, read in the code; the game accepts our reply, T-069).
- Direction: game to server, and the reply
- Transport: the same connection as `GetAuthForPs4Client`, the next stream.
- Identifiers: path
  `/eadp.nexus.connect.grpc.v1.TokenService/GrantTokenByAuthorizationCode`; messages
  `GrantTokenByAuthorizationCodeRequest` and `GrantTokenResponse` of that package
- Layout (protobuf; every field is a wrapper, `StringValue` or `Int64Value`, both with
  field 1). Numbers, names and types confirmed (code).

| Request field | Name | Type | Seen |
|---|---|---|---|
| 1 | `clientId` | StringValue | our `preAuth` value |
| 2 | `clientSecret` | StringValue | our `preAuth` value |
| 3 | `code` | StringValue | our reply's |
| 4 | `tokenFormat` | StringValue | `JWS` |
| 13 | `releaseType` | StringValue | `unknown` |
| 101 | `codeVerifier` | StringValue | |
| 102 | `expireIn` | Int64Value | |
| 103 | `redirectUri` | StringValue | our redirect URL |
| 104 | `salt` | StringValue | |

| Reply field | Name | Type |
|---|---|---|
| 1 | `accessToken` | StringValue (must be non-empty) |
| 2 | `tokenType` | StringValue |
| 3 | `expireIn` | Int64Value |
| 4 | `refreshToken` | StringValue |
| 5 | `refreshTokenExpireIn` | Int64Value |
| 6 | `idToken` | StringValue |

- The token (confirmed, code): read as a JWT, needing two dots, a header with non-empty
  `alg` and `kid`, a complete JSON payload and a non-empty third part, each Base64 in the
  web-address alphabet. Payload names read: `iss`, `iat`, `exp`, `nexus`. A readable
  token needs no further account request; otherwise the job sends `GetTokenInfo`.
- Signature (confirmed, code): not checked on a new token. Checked (`RS256`, keys from
  EA's key service) on a stored or kept token after a failed sign-in, token or renewal
  request.
- Behavior: sent about 55 ms after our account reply. With our reply the SDK stores the
  token (`ID20LoginJob`, state 11), sends no further account request and, about 170 ms
  later, the game sends its Blaze login (below). With status 12 instead the job fails at
  state 4, the game shows "NETWORK CONNECTION ISSUE" and sends no login.
- Our answer: since T-069, status 0 and a `GrantTokenResponse` with fields 1 to 5:
  tokens made on this PC (header `alg`, `kid`, `typ`; payload `iss`, `iat`, `exp`; a
  filler in place of a signature), `tokenType` `Bearer`, and as both lifetimes
  `account.token_lifetime_seconds` (30 days). Local placeholders only.
- Evidence: R-019 "Follow-up"; R-021 and its "Follow-up"; binary `0x797fa70`,
  `0x7988170`, `0x79c6a60`, `0x157bbb0`, `0x79e1bc0`; `AccountTokenTests`; sessions
  `20261130-151126Z-9dd670` (status 12) and `20261130-163026Z-755bd2` (our reply),
  emulator log `20261130-163029-446Z.log`.
- Last updated: 2026-11-30 (T-069)

### Console login: `IdentityParams` and `connect/auth`
- Status: inferred (read in the code; neither request has been seen, also not on a run
  where the account sign-in succeeded and the game logged in, T-069)
- Direction: game to server, and the replies
- Transport: Blaze `fetchClientConfig`, then a web request of the Blaze library's own
  client (likely).
- Identifiers: configuration section `IdentityParams`; address `<nucleusConnect>` (a
  `preAuth` configuration value, likely) followed by `/connect/auth?response_type=code`
- Layout:

| Part | Content | Status |
|---|---|---|
| Query | the parameter list's pairs (likely the `IdentityParams` pairs), then `client_id`, `release_type`, `ps4_env` | names confirmed (code) |
| Request headers | `ps4_accountId`, `ps4_ticket` | confirmed (code) |
| Reply | status 302 or 300, header `Location`: the parameter `redirect_uri`, then `?code=...` | likely |

- Behavior: with a code the game goes on to its login (likely Authentication `login`).
  When this path is taken is unknown: after a successful account sign-in the game logged
  in with the account token and sent neither request.
- Our answer: none. T-069 built one (`nucleusConnect` in `preAuth`, the section
  `IdentityParams`, a redirect on the account listener); no run used it, and it was
  removed on 2026-11-30 (owner's decision; the code is in commit `e22b21d`).
- Evidence: R-021 section 6 and "Follow-up"; binary `0x77c5ac0`, `0x77c5eb0`.
- Last updated: 2026-11-30 (web sign-in replies removed)

## 3. Redirector

### Redirector host
- Status: confirmed: the game looks up and connects to the production name (R-004)
- Identifiers: `spring18.gosredirector.ea.com`; test variants with `.stest`, `.sdev`,
  `.scert` also appear in the binary.
- Evidence: string scan of the 1.60 binary, `docs/design.md` E7. Table of the four
  names, chosen by environment, at `0xa7c1440` (R-002 section 3); R-004.
- Last updated: 2026-11-28 (T-029)

### Redirector port and encryption
- Status: confirmed (code and observed)
- Direction: game to server
- Transport: redirector
- Identifiers: port 42230; secure (HTTPS) on by default. An override host can change
  both. Observed: a TLS client hello offering TLS 1.3 and 1.2, server name set to the
  redirector, sent by the emulator's TLS library.
  A server completes the handshake on TLS 1.3 and on TLS 1.2 (confirmed, R-005).
- Evidence: R-002 section 3; binary `0x775c250`; R-004; R-005.
- Last updated: 2026-11-28 (T-030)

### Redirector: getServerInstance request
- Status: confirmed (headers, body and element names, as received). Meanings marked
  inferred come from the names.
- Direction: game to server
- Transport: HTTPS, through DirtySDK ProtoHttp on the console `sceHttp` functions
- Identifiers: POST `/redirector/getServerInstance`; component number 5
- Headers: Host (name and port); User-Agent naming ProtoHttp 1.3, DirtySDK 16.1.1,
  PlayStation4; Content-Type `application/xml` (sent twice); Content-Length (779 here);
  Accept; Accept-Encoding gzip and deflate; Connection close.
- Layout: XML, root element `serverinstancerequest`; children in the order sent. The
  names, types and tags of all 16 are described in the binary as
  `Blaze::Redirector::ServerInstanceRequest` and match what was sent (confirmed, R-007;
  field table there). Element names are the field names in lower case. A choice field is
  written with `member="<index>"` and a child `valu`.

| Element | Seen | Meaning | Meaning status |
|---|---|---|---|
| `blazesdkversion` | `16.1.0` | Blaze library version | inferred |
| `blazesdkbuilddate` | date and time as text | its build date | inferred |
| `clientname` | `NHL2024` | title | inferred |
| `clienttype` | `CLIENT_TYPE_GAMEPLAY_USER` | kind of client | inferred |
| `clientplatform` | `ps4` | platform | inferred |
| `clientskuid` | a number | product variant | inferred |
| `clientversion` | `1.60_` and a number | game version and build | inferred |
| `dirtysdkversion` | `16.1.1` | network library version | inferred |
| `environment` | `prod` | server environment | inferred |
| `firstpartyid` | attribute `member="2"`, child `valu` | choice entry 2, `persona`: the signed-in online ID (equals `hut_online_id`) | confirmed (R-007) |
| `clientlocale` | a number | locale as four characters; the bytes spell `enUS` | inferred |
| `name` | `nhl-2024-ps4-gen4` | service name to look up | inferred |
| `platform` | `PS4` | platform | inferred |
| `connectionprofile` | `standardSecure_v4` | kind of connection wanted | inferred |
| `istrial` | `0` | trial copy or not | inferred |
| `timezoneoffset` | a negative number | offset from UTC, probably in seconds | inferred |

- Behavior: sent at startup and again later, three times in each T-030 run; all six
  requests were identical. No authorization code is in it (confirmed). In our emulator
  build before T-061 the game gave the request up at once and showed "NETWORK CONNECTION
  ISSUE", before any answer existed (confirmed, R-013). Since T-061 it waits and reads
  the reply (confirmed, R-013 "After the fix"). Corrected 2026-11-29: the 35 seconds a
  connection stayed open (R-004) was the emulator's own timeout, and the message did not
  follow from the HTTP 503 of R-005, which the game never read.
- Our answer: since T-031 the listener completes the TLS handshake (TLS 1.2 or 1.3,
  certificate from `scripts\make-certs.ps1`) and records the decrypted request. Since
  T-044 it replies (see "Redirector response"); any other request is recorded and gets
  no reply. Before T-044, with the game: three requests recorded, each connection open
  35 seconds unless the game quit first (R-006).
- Evidence: R-002 sections 2 and 3; binary `0x7763360`, `0x775ae57`, `0xa7b7640`; R-004;
  R-005; R-006; `TlsListenerTests`.
- Last updated: 2026-11-29 (T-044)

### Redirector response
- Status: confirmed (what the code reads; the running game reads our reply and connects to
  the address and port in it).
- Direction: server to game
- Transport: HTTPS reply on the redirector connection
- Identifiers: status 200 group; `Content-Type` `application/xml` or `text/xml`. Any
  other status is an error, numbered by the header `X-BLAZE-ERRORCODE`; an XML body with
  a non-zero `<errorCode>` is an error too.
- Layout: XML of `Blaze::Redirector::ServerInstanceInfo`; element names are field names,
  matched without letter case; unknown elements are skipped.

| Element | Meaning | Status |
|---|---|---|
| `address member="0"` | choice entry 0, `ipAddress`, in one child element | confirmed |
| `hostname` | host to connect to, if not empty | confirmed |
| `ip` | number, used when `hostname` is empty; 127.0.0.1 is 2130706433 | confirmed |
| `port` | port to connect to | confirmed |
| `secure` | `1` or `true`: TLS; `0` or `false`: plain | confirmed |
| `certificatelist` | authorities the game adds to its trusted list: one child element (any name) per authority, its text the certificate in its PEM (text) form, encoded again in Base64 with no spaces or line breaks. The binary (DER) form was refused by the running game; more than one child unknown | confirmed (code; PEM seen to work, T-064) |
| `trialservicename` | copied if not empty | confirmed |
| other fields | not used on this path | unknown elsewhere |

- Behavior: the game then opens the Blaze connection to that host and port.
- Our answer: since T-044, status 200, `Content-Type: application/xml`,
  `Content-Length`, `Connection: close`, and an XML body with `address member="0"`
  (`ip` 2130706433, `port` of the `blaze` listener, 42127 by default) and `secure` 0
  (setting `server.redirector.secure`); no `hostname`. Since T-064, with setting
  `server.redirector.send_authority` on, also `certificatelist` holding our authority.
  Since T-061
  the game reads it (status 200, all 213 body bytes) and starts a connection to
  127.0.0.1:42127 (confirmed). In the T-045 runs it never read the reply, because the
  emulator answered its early status request with the wrong code (R-013).
- Evidence: R-011; R-013; R-019; `RedirectorTests`; binary `0x77618d0`, `0x7c69800`,
  `0x775b9d0`, `0x7759d50`, `0x7c6aa10`.
- Last updated: 2026-11-30 (T-064)

## 4. Transport security (ProtoSSL)

### Certificate verification
- Status: confirmed for the redirector: no check takes effect in our emulator build.
  Confirmed for the account (gRPC) connection: the game's own TLS code checks the
  certificate. Without our authority it asks for it at `gosca18.ea.com:44325`, path
  `/redirector/findCACertificates` (a `sceHttp` request; reply format unknown). With our
  authority sent in `certificateList` (PEM form) it accepts our server certificate
  (RSA 2048, signed with SHA-256) and asks nothing of `gosca18` (T-064).
- Behavior: not all traffic uses it. DirtySDK's ProtoHttp runs on the console
  `sceHttp`/`sceHttps` functions (confirmed in code), and there the emulator turns
  certificate checking off once the game has loaded its own authorities (confirmed in
  emulator source). This covers the redirector request: a certificate with an unknown
  authority, and an expired one with a wrong name, were accepted (confirmed, R-005).
- Evidence: `docs/design.md` E8; R-002 sections 2, 4 and 5; R-005; R-018 "Follow-up";
  R-019 and its "Follow-up".
- Last updated: 2026-11-30 (T-064)

### Blaze connection security
- Status: confirmed (code) that the redirector reply's `secure` flag decides; the checks
  below are likely (routines read in part). Seen on a connection with `secure` off: the
  game sends plain Blaze packets (confirmed, R-013, T-062).
- Direction: both
- Transport: Blaze, over console sockets
- Behavior: plain when `secure` is off. When on, the game's own TLS code checks the
  certificate's dates, matches its name with the host connected to (`*` stands for one
  name part) and requires a signature by a trusted authority; a self-signed authority
  sent in `certificateList` is added to that list.
- Connecting (confirmed, R-013): the game makes a non-blocking TCP socket, binds it to
  the PC's network address with port 0, and connects to the reply's address. In our
  emulator build before T-062 the connect to 127.0.0.1 failed with error 49 ("address not
  available") because of that bind. Since T-062 it connects.
- Our answer: `secure` off (R-011; sent since T-044). The `blaze` listener only
  records what arrives.
- Evidence: R-011 sections 3 to 5; R-013; binary `0x1323b40`, `0x1330810`, `0x13327f0`,
  `0x1335a00`.
- Last updated: 2026-11-29 (T-062)

## 5. Blaze framing and encoding

### Frame header
- Status: confirmed (code), except where marked; request headers also seen on a
  connection (R-013, T-062).
- Direction: both
- Transport: Blaze (`Fire2Connection`)
- Layout: 16-byte header, then `M` bytes of metadata, then `N` bytes of body. Header
  numbers are big-endian.

| Offset | Size | Field | Status |
|---|---|---|---|
| 0 | 4 | `N`, body length | confirmed |
| 4 | 2 | `M`, metadata length | confirmed |
| 6 | 2 | component | confirmed |
| 8 | 2 | command (notification number in a notification: inferred) | confirmed |
| 10 | 3 | message number | confirmed |
| 13 | 1 | top 3 bits kind: 0 request (confirmed, R-013), 1 reply, 2 notification, 3 error reply, 4 ping, 5 ping reply; low 5 bits user index | confirmed |
| 14 | 2 | zero when the game writes it; assumed ignored | confirmed (written) |

- Behavior: replies are matched by message number. Metadata is a `Blaze::Fire2Metadata`
  message (`ERRC` error code, `SKEY` session key and others); a non-zero `ERRC` makes a
  reply an error. Ping: component 0, command 0, empty, answered with kind 5 (confirmed);
  built-in times 15 s quiet, 20 s wait (inferred).
- Unknown: most error numbers (some of `CardHouse`: see its entry; a component's own
  error is `code * 65536 + component`: seen taken for 67684, else likely), largest
  packet size, when the session key is sent.
- Our answer (since T-050; seen by the game in T-052): a request nothing handles gets
  the configured default: an empty reply (kind 1, no metadata, no body) or an error
  reply (kind 3, metadata `ERRC`), with the request's component, command, message number
  and user index. A ping (kind 4) gets kind 5. Other kinds are recorded and not
  answered. A packet over `blaze.max_packet_bytes` (our own value) closes the
  connection.
- Evidence: `FrameTests`; `DispatcherTests`; R-012 section 1; R-013; binary `0x775cab0`,
  `0x775cf50`, `0x775f210`, `0x775ebf0`.
- Last updated: 2026-11-29 (T-050)

### TDF encoding
- Status: confirmed (code), except where the variable value and the parts of the generic
  value are marked otherwise below. Numbers, text and nested messages confirmed on a
  connection (R-014), generic values as map values in one logged request (T-111).
- Direction: both
- Transport: Blaze body and metadata (the game's `Heat2Encoder` and `Heat2Decoder`)
- Layout: fields in rising tag order, each 3 bytes tag, 1 byte wire type, value; no end
  byte at the top level.

| Wire type | Kind | Value |
|---|---|---|
| 0 | integers, bool, enumeration, bit set, time value | number: first byte bit 7 more, bit 6 sign, 6 bits; then 7 bits per byte, low bits first |
| 1 | text | number (length with final zero), UTF-8, `00` |
| 2 | blob | number (length), bytes |
| 3 | message | fields, `00` |
| 4 | list | element type, number (count), elements |
| 5 | map | key type, value type, number (count), pairs |
| 6 | choice | index byte, tagged field; `7F` alone if unset |
| 7 | variable | present byte; if 1: type id, a field with the same tag, `00` (below) |
| 12 | generic | present byte; if 1: type id, value, `00` (below) |
| 8 | object type | two numbers |
| 9 | object id | three numbers |
| 10 | float | 4 bytes, big-endian |
| 11 | time value, only as a list or map element type | number |

- Behavior: unknown or ill-typed fields are skipped; missing fields are passed over.
- Generic value (wire type 12, T-111): one present byte, `00` or `01`; after `00` nothing
  more. After `01`: the type id (a number, 32 bits, never 0), the value, and one byte
  `00`.

| Part | Form | Confidence |
|---|---|---|
| present byte, type id, closing `00` | as above | confirmed (code: writer `0x7732d75` to `0x7732ef8` and `0x77344d2`, reader `0x77251c1`; logged request) |
| value of a generic that is a map value | no field header: the bytes of an element of that type | confirmed (code `0x7732bf7`, `0x7724361`: a header only if the generic has one; logged request, 8 values) |
| value of a generic that is a list element | the same | inferred (same code; not seen) |
| value of a generic that is a field | a field header with the generic's own tag and the value's wire type, then the value | confirmed in code (writer as above; skipping routine `0x772713c`); not seen |
| type id of a built-in type | its kind number (R-007): 1 generic, 6 text, 9 blob, 12 object type, 13 object id, 14 time, 15 bool, 16 to 23 whole numbers | confirmed (code: the descriptions at `0xbe67c98` to `0xbe67db8` and `0xbe98b90` to `0xbe98d10`); 6, 9 and 21 also in the logged request. No description of a float was found there |
| type id of a named type | 32-bit FNV-1 hash (multiply, then exclusive or) of its full name | `Blaze::PresenceMode` = `0xB219C5C1`: confirmed (code `0x6badc3f` passes name and id; the hash agrees; logged request). `list<Blaze::ClientPlatformType>` = `0x51FDDF0D`: inferred (the hash of that name equals the logged id, and the value is a list of one number, 20, which is `ps4` in `ClientPlatformType`; the code that numbers list types was not read) |

  The game finds the type of an id in a table of registered types (`0x77262d7`). The
  skipping routine reads what follows the id as tagged fields up to `00`, which fits only
  the field form, so a generic inside a list or map is probably something the game cannot
  skip (inferred). What the reader does with an id it does not know was not read.
- Our side: `Hut.Blaze` reads these forms since T-048 and writes them since T-049; it
  reads an element of type 3 as a message. Since T-111 it reads generic values: any type
  id where a field header gives the form; in a list or map only the built-in ids above
  (not 1 or a float) and the two named types, and it refuses any other id by name. It
  does not write generic values. Since T-119 it reads variable values where they are a field,
  with any type id, and refuses one as a list element or map value; it does not write them.
  The server decodes request bodies for the log since T-050; the game's `preAuth`, `fetchClientConfig` and
  `createGameTemplate` bodies decode completely.
- Variable value (wire type 7): seen in the offline game report (28/2) in the same form as a
  generic field (T-118, R-040 section 3): one present byte; after `01` the type id, one field
  with the variable's own tag, and `00`; after `00` nothing. Confirmed (five logged requests:
  fields, one of them absent). As a list element or map value: unknown, not seen.
- Evidence: `TdfDecodeTests`; `TdfGenericTests`; `TdfVariableTests`; `TdfEncodeTests`; R-012
  sections 2 to 4; R-040 section 3; binary `0x7724290`, `0x7727030`, `0x7732b60`; log session
  `20261203-170257Z-4d1ecc`.
- Last updated: 2026-12-04 (T-119)

### Message type descriptions
- Status: confirmed (R-007). The binary gives each message's fields (four-character tag,
  name, type, order, text size limits) and each enumeration's values. Layouts are read
  with the local tool of R-007.
- Not given: which type a command takes and returns (inferred from the names).
- Last updated: 2026-11-29 (T-034)
### Component and command numbers
- Status: confirmed (names and numbers in the binary; seen on a connection: the
  redirector path and Util command 2, R-013). Redirector 5, Authentication 1, Util 9, GameManager 4,
  CardHouse 2148, HutGameModes 2188; 35 components and 573 commands in all.
- Examples: Redirector 1 `getServerInstance`, 17 `getServerInstanceHttp` (the HTTP path
  `redirector/getServerInstance` is recorded under 17); Authentication 10 `login`;
  Util 7 `preAuth`, 8 `postAuth`; CardHouse 4000 to 4005, the Squad Battles commands.
- Evidence: R-007.
- Last updated: 2026-11-29 (T-034)

## 6. Blaze login and session

- Status: the first three requests, `login` and `postAuth` are answered, and the game
  goes on to further requests (T-058). The screen stays on "CONNECTING"; the likely cause
  is under "EA Sports sign-in" below (R-023).

### Util: ping (first request on the Blaze connection)
- Status: confirmed (the request, as received); an empty reply is accepted far enough
  that the game goes on (confirmed, R-014); the full reply is unknown.
- Direction: game to server
- Transport: Blaze (component 9, command 2)
- Identifiers: command name `ping` from the binary (R-007)
- Layout: header only: no metadata, no body, kind 0, user index 0. The message number was
  0, 1 and 2 on three successive connections.
- Behavior: sent right after connecting. With no answer, the connection ends 10.0 s later
  and the game shows "NETWORK CONNECTION ISSUE". Different from the keep-alive ping
  (section 5: kind 4, component 0).
- Reply type: `PingResponse`, one field `STIM` serverTime (uint32); paired by name.
- Our answer: since T-054, a reply with `STIM` set to the server's clock in seconds
  since 1970 (the field from the binary, R-014; the unit inferred from its name). The
  game goes on to `preAuth` (R-018). Before: the default reply. Empty success: `preAuth` follows; an
  error reply with code 1: the game closes the connection 25 ms later and tries again at
  the next occasion (confirmed, R-014).
- Evidence: R-013 "The Blaze connection"; R-014; `UtilHandlerTests`; protocol log
  sessions `20261130-003133Z-a8bacf`, `20261130-014819Z-3b4a71`,
  `20261130-015512Z-ad34e5`.
- Last updated: 2026-11-29 (T-054)

### Util: preAuth
- Status: confirmed (the request, as received); the reply is unknown.
- Direction: game to server
- Transport: Blaze (component 9, command 7), second request, 33 ms after connecting
- Layout (as received): `CDAT` message (`CTRY`, `IITO`, `LANG` numbers, `SVCN` text,
  `TYPE`), `CINF` message (13 fields: SDK and game versions, client name, platform, SKU,
  country, locale, environment, title ID), `FCCR` message (`CFID` = `BlazeSDK`), `LADD`
  number (this PC's network address, bytes reversed). Values in R-014.
- Reply type: `PreAuthResponse`, 15 fields (R-014); paired by name. The reply handler
  (`0x76ee9b0`) copies `CONF`, `CIDS`, `SVER`, `PLAT`, `INST`, `CLID`, `RELT`, `NASP`,
  `MAID` and `QOSS` (confirmed, code). Which are needed is unknown.
- Configuration (`CONF`, the `BlazeSDK` section; confirmed, code): name and value texts,
  searched without letter case, so in that order. The Blaze library reads `pingPeriod`,
  `defaultRequestTimeout`, `connIdleTimeout`, `autoReconnectEnabled`,
  `maxReconnectAttempts` and others and keeps its defaults without them. The game reads
  the SDK settings of section 2 and, through its online configuration, numbers such as
  the `MAIN_HUB_RECOMMENDED_` names below. What a missing name does depends on how it
  is read (see "Online configuration: names the game asks for"); for the main menu's
  names it is a crash (the one below, R-018). Valid values are unknown.
- Our answer: since T-054, the two fields below (settings `blaze.pre_auth` in
  `config\hut.jsonc`), every value our own placeholder, none of them known to be what
  EA sends. The game accepts the reply (R-018). No other field is sent. Before: the
  default reply; with empty success the game goes on to `fetchClientConfig` (confirmed,
  R-014).

| Field or configuration name | Value sent | Why (R-017) |
|---|---|---|
| `CLID` | `HUTLOCAL-client-id` | the handler copies it (section 1, confirmed) |
| `consoleClientId` | `HUTLOCAL-client-id` | read for the SDK (section 3; use likely) |
| `consoleClientSecret` | `HUTLOCAL-client-secret` | the SDK refuses an empty one (R-014 log) |
| `identityRedirectUri` | `http://127.0.0.1/hutlocal-redirect` | the SDK reports an empty one (R-014 log); loopback |
| `APPEAR_OFFLINE_POLL_INTERVAL` | `-1` | since T-084: stops the repeated profile request (R-020; see "Online configuration") |
| `MAIN_HUB_FEATURED_TILE_1` to `_4` | `0` | read by another featured list (section 5), not the main menu |
| `MAIN_HUB_RECOMMENDED_NEW_1` to `_4`, and the same for `NOT_RECENT`, `EXPERIENCED`, `EXPERT` | `0` | the main menu reads four of them and crashes without (R-018, confirmed); `0` shows as "Play Now" |
| `GAMESETUP_MODE_KEY` | `NHL_GAMETYPE` | since T-128: the game group's attribute of this name must hold `OnlineGameSetup_<mode>`, or the game leaves the group (R-039 section 2) |
| `ONBOARDING_SETTINGS_ENABLED_HUT` | `0` | since T-115 (owner's decision, 2026-12-03): the job that asks in a HUT match fails without it (R-032, likely) |

  The pairs are in `CONF.CONF`, in name order with letter case ignored (section 2).
- Evidence: R-014, sessions `20261130-014819Z-3b4a71` and `20261130-015233Z-afd978`;
  R-017; R-018; `UtilHandlerTests`; for `APPEAR_OFFLINE_POLL_INTERVAL`, R-020 and T-084;
  for `ONBOARDING_SETTINGS_ENABLED_HUT`, R-032 and T-115; for `GAMESETUP_MODE_KEY`, R-039
  and T-128 (session `20261204-211834Z-9d635a`).
- Last updated: 2026-12-04 (T-128)

### Online configuration: names the game asks for
- Status: confirmed or likely per name (code; R-020 lists each name with its address,
  asker and confidence). The values EA sends are unknown.
- Direction: read by the game from the `CONF` pairs of the `preAuth` reply; no request
  of its own.
- Behavior when a name is missing, while connected:

| Read by | A missing name gives | Status |
|---|---|---|
| the Blaze library (lookup `0x76e9aa0` and its number and time forms) | the library's own value | confirmed for six names, likely for the rest |
| game code through the helper `ICommUtil` (`0x5193aa0`); most names | empty text: 0, off or empty to the caller | the empty text confirmed; per name as in R-020 |
| two direct callers (`0x504e390`, `0x5139fb0`) | "not found": cross-play counts as no; a list name is not copied | confirmed (code) |
| the data service `nhl-data:online-config:info:get` (`0x3596990`) | an error to the asking job; for the main menu's tile names a crash; for `ONBOARDING_SETTINGS_ENABLED_HUT` see below | error confirmed (code), crash confirmed (R-018); onboarding job likely (R-032); other jobs unknown |

- Names found: the main menu's and home page's tile names, the account SDK's three and,
  since T-084, `APPEAR_OFFLINE_POLL_INTERVAL` (sent) and, since T-115,
  `ONBOARDING_SETTINGS_ENABLED_HUT` (sent); not sent:
  `HOME_TUNER_UPDATE_INTERVAL`,
  `PING_REFRESH_FREQUENCY_MINUTES`, the other 21 `ONBOARDING_SETTINGS_ENABLED_` names and
  `ONBOARDING_SETTINGS_MAX_DIV_EASHL`, `EAACCESS_` (2), `CROSSPLAY_` (4), `GRIEFING_`
  and `HUT_MODE_<n>_GRIEFING_`, `NETWORK_` (5), `MLAI_` (6), `PIN_` (5), `MCR` and
  `MCRCDN` addresses, `eaSocial` (11), store and licence names, other SDK and library
  names. The list may be incomplete (R-020, "What the search could miss").
- `APPEAR_OFFLINE_POLL_INTERVAL`: seconds between the game's profile requests to
  the console web service after sign-in; negative: no repeats; missing is 0: one on
  every update (confirmed, code; fits the logs). We send `-1`. Seen (confirmed, one run,
  T-084): one profile request at the sign-in and no further one in the about 200 seconds
  until the game was closed, over 150 of them on the main menu; the emulator's web
  request numbers ended at 10. Earlier runs without the name: 2859 requests in about
  97 seconds from the first one to the end of the log, 5123 in about 173 seconds. A
  positive value was not tried.
- `ONBOARDING_SETTINGS_ENABLED_HUT` (sent as `0` since T-115; R-032, static reading): read by
  the job `nhl-job:online-user:settings:onboarding:state:get` for `GameType` `HUT`
  (`0x3c8f720`, `0x3c8f89d`); only the text `1` means enabled (confirmed, code). Asked in a
  HUT match, also against the CPU: at gameplay setup on GameEnter when the game mode is
  `ULTIMATE_TEAM` or `HUT_RUSH` (`0x251c097`, `0x259dbd0`; likely), by the pause menu,
  end-of-game and post-game screens (scripts; likely), and by the setup screen's match
  settings on the player's own side only (confirmed, scripts). Nothing before the game
  group asks. Missing: the job fails (likely); the gameplay setup's follow-up (general
  default settings, `0x25a0160`) is then likely skipped, the pause and post-game screens
  likely show an error, the setup screen's settings ignore it. With `1` the follow-up uses
  setting context 96 instead of 58 and the visual helpers button is offered; with another
  text the button is removed. What those contexts change, and EA's value, are unknown.
  Seen with `0` (confirmed, one run, T-115): the pair is in the logged `preAuth` reply,
  the sign-in goes through and a saved club opens the hub. No match was started, so no
  asker ran: the effect of `0` has not been watched.
- Evidence: R-020; R-017; R-018; R-032; T-084, protocol log session
  `20261201-035904Z-c39bd6`, emulator log `20261201-035906-825Z.log`; compared with
  `20261201-030544-330Z.log` and `20261201-012235-939Z.log`; T-115, protocol log
  session `20261204-185116Z-cb76a9`.
- Last updated: 2026-12-04 (T-115)

### Util: fetchClientConfig
- Status: confirmed (the request, as received); the reply is unknown.
- Direction: game to server
- Transport: Blaze (component 9, command 1), third request
- Layout (as received): `CFID` text `NHL_CTS_CONNECTION` (the configuration section).
- Reply type: `FetchConfigResponse`, `CONF` map of text to text; paired by name.
- Keys of this section the game reads (R-017 section 4): `CTS_AUTH_SERVER`, `CTS_SKU`,
  `CTS_XMSHD_ENVIRONMENT`, `CTS_XMSHD_APIKEY`, `CTS_XMSHD_BASE_URL` (reading them:
  confirmed; that they come from this section: likely). Empty text without them. Values
  unknown.
- Our answer: since T-055, the asked section of `config\client-config.jsonc` in
  `CONF`, name and value texts in name order with letter case ignored; a section the
  file lacks gets an empty list. The file holds `NHL_CTS_CONNECTION` with the five
  `CTS_` names above and, since T-077, `NHL_ROSTER` (see "Content version check").
  Since T-073 `CTS_AUTH_SERVER` and `CTS_SKU` hold our values (see
  "EA Sports sign-in"); the other three are empty text, the same as absent to the code
  that reads them (R-017). The game takes the reply and does not crash (R-018).
- Before T-055: the default reply. With empty success no further request follows; leaving
  the title screen shows "NETWORK CONNECTION ISSUE" and OK crashes the game at binary
  address `0x3BA988F`, in the code that builds the main menu (confirmed, two runs). The
  code reads a missing list of featured tiles (confirmed from the crash dumps), which the
  game builds from keys of the `preAuth` configuration, not from this reply (R-017;
  the names: R-018).
- Evidence: R-014; R-017 sections 4 and 5; R-018; `ClientConfigHandlerTests`.
- Last updated: 2026-11-29 (T-056)

### Authentication: login
- Status: confirmed (the request, as received; the reply's use, read in the code; the
  game accepts our reply, T-058).
- Direction: game to server, and the reply
- Transport: Blaze (component 1, command 10), on the connection of `preAuth`
- Layout (request as received, our decoder):

| Field | Content seen |
|---|---|
| `ACHT` | message: `SHID`, `SKID`, both empty blobs |
| `AIDS` | message: `EAID` (`NAME` empty, `NID` 0, `PCID` 0), `EXID` (`PSID` 1000000001, `STID` 0, `SWID` empty, `XBID` 0), `PLAT` 20 |
| `AUTH` | empty text |
| `COPT` | 0 |
| `CTYP` | 5 |
| `EXTI` | 0 |
| `PRDT` | empty text |
| `TOKN` | the `accessToken` of our token reply, unchanged |

- Reply type: `LoginResponse` (R-022). On success the game copies the four values below
  and starts no further step by itself; an error code is the failure seen before T-058
  (confirmed, code).

| Reply field | Name | Value sent | Evidence |
|---|---|---|---|
| `ANON` | isAnonymous | 0 | copied by `0x77c3000` |
| `SESS.PAAI` | userLoginInfo, previousAnonymousAccountId | 0 | the same |
| `SPAM` | isOfLegalContactAge | 1 | the same |
| `UNDR` | isUnderage | 0 | the same |

- Behavior: sent once the account sign-in succeeds. With the default error reply the game
  shows "NETWORK CONNECTION ISSUE"; OK gives the main menu, without a crash. With our
  reply and the two notifications below it sends `postAuth` about 30 ms later.
- Our answer: since T-058, the reply above, then `UserAuthenticated`, then `UserAdded`.
- Evidence: R-021 "Follow-up"; R-022; `LoginTests`; protocol log sessions
  `20261130-163026Z-755bd2` (request) and `20261130-172205Z-a520d1` (our answer).
- Last updated: 2026-11-30 (T-058)

### UserSessions: UserAuthenticated (notification)
- Status: confirmed (number, type and effect, read in the code; the game sends
  `postAuth` after ours, T-058). That EA sends it at this point is likely.
- Direction: server to game
- Transport: Blaze, component 30722, number 8, kind 2, message number 0, the request's
  user index (the last two: inferred; the game takes them)
- Layout: `UserSessionLoginInfo` (19 fields in the binary). Sent:

| Field | Name | Value sent |
|---|---|---|
| `AIDS` | platformInfo | as in the login request |
| `BUID` | blazeId | `blaze.login.blaze_id` |
| `DSNM` | displayName | `blaze.login.display_name` |
| `KEY` | sessionKey | `blaze.login.session_key` |
| `PID` | personaId | `blaze.login.persona_id` |
| `PLAT` | clientPlatform | the request's `AIDS.PLAT` (20, `ps4`) |
| `UID` | accountId | `blaze.login.account_id` |
| `XREF` | extId | the request's `AIDS.EXID.PSID` |

- Behavior: the game makes its user and local user from it and sends `postAuth`.
- Evidence: R-022 sections 2 and 3; binary `0x76d3bd0`, `0x76d3c30`, `0x774a100`;
  `LoginTests`; session `20261130-172205Z-a520d1`.
- Last updated: 2026-11-30 (T-058)

### UserSessions: UserAdded (notification)
- Status: confirmed (number, type and effect, read in the code). Sent to the game without
  a visible fault; that it was processed is likely.
- Direction: server to game
- Transport: Blaze, component 30722, number 2, framed as above
- Layout: `NotifyUserAdded`:

| Field | Name | Value sent |
|---|---|---|
| `DATA` | extendedData (`UserSessionExtendedData`) | present, empty |
| `USER.AID` | accountId | `blaze.login.account_id` |
| `USER.AIDS` | platformInfo | as in the login request |
| `USER.EXID` | externalId | the request's `AIDS.EXID.PSID` |
| `USER.ID` | blazeId | `blaze.login.blaze_id` |
| `USER.ISPP` | isPrimaryPersona | 1 |
| `USER.NAME` | name | `blaze.login.display_name` |

- Behavior: stores the extended data for the user. The login is reported complete only
  with it and a successful `postAuth` reply, in either order (confirmed, code).
- Evidence: R-022 sections 2 and 4; binary `0x7749d90`, `0x7748dd0`, `0x7744340`;
  `LoginTests`; session `20261130-172205Z-a520d1`.
- Last updated: 2026-11-30 (T-058)

### Util: postAuth
- Status: confirmed (the request, as received; the reply's use, read in the code; the
  game goes on after ours, T-058).
- Direction: game to server, and the reply
- Transport: Blaze (component 9, command 8)
- Layout (request as received): `DSUI` 0, `KEY2` 0, `UDID` empty text.
- Reply type: `PostAuthResponse` (`TELE` telemetry server, `TICK` ticker server, `UROP`
  user options). An error reply stops the login (confirmed, code). Sent: `UROP.TMOP` 0
  (telemetry opt-out) and `UROP.UID` (`blaze.login.blaze_id`). `TELE` and `TICK` are not
  sent: no server is named.
- Evidence: R-022 sections 3 and 4; binary `0x7749270`; `LoginTests`; session
  `20261130-172205Z-a520d1`.
- Last updated: 2026-11-30 (T-058)

### Requests after the login
- Status: confirmed (numbers received in one run; names from the binary). Their layouts
  and the replies they need are unknown.
- Behavior: sent within 1.1 s of the `postAuth` reply, in this order. All but the two
  settings requests got the default error (code 1). Then only keep-alives, for over three
  minutes, with the screen on "CONNECTING"; circle and cross changed nothing. No crash.
  The game's login operation reads the result of none of them, so the screen likely waits
  for none (R-023 sections 2 and 5).
- Layouts (R-023 section 5): request fields as received; reply types paired by name
  (likely). Reply handling is read for `getKeyScopesMap` (an error skips building a
  statistics group list, likely) and `lookupUsers` (separate paths for success, error
  `0x1e7802` and other errors); `setClientState` passes no callback (reply likely
  ignored); the others are unknown.

| Component.command | Request fields | Reply type and fields |
|---|---|---|
| 9.5 | `KEY2`, `SNAM` | `GetTelemetryServerResponse`: `ADRS`, `ANON`, `BKEY`, `CTRY`, `DISA`, `ECCT`, `EDCT`, `FILT`, `LOC`, `MINR`, `NOOK`, `PENV`, `PORT`, `PURL`, `SDLY`, `SESS`, `SKEY`, `SPCT`, `STIM`, `SVNM` |
| 7.15 | none | `KeyScopes`: `KSIT` |
| 9.25 | `UID` | `UserOptions`: `TMOP`, `UID` |
| 9.1 | `CFID` | `FetchConfigResponse`: `CONF` |
| 9.28 | `MDMD`, `MODE`, `STAT` | none found |
| 30722.20 | `INFO` (`ADDR`, `NLMP`, `NQOS`), `OPTS` | none found |
| 25.6 | `ALST`, `MXRC`, `OFRC` | `Lists`: `LMAP` |
| 25.5 | `BID`, `LID`, `MXRC`, `OFRC` | `ListMembers`: `INFO`, `MEML`, `OFRC`, `TOCT` |
| 30722.8 | `HWFG` | none found |
| 2268.3 | none | `GetCustomUserCrossPlatformOptInResponse`: `CPAR`, `CPST` |
| 30722.13 | `LTYP`, `ULST` | likely `UserDataResponse`: `ULST` |


| Component.command | Name | Note |
|---|---|---|
| 9.5 | Util `getTelemetryServer` | |
| 7.15 | Stats `getKeyScopesMap` | |
| 9.25 | Util `getUserOptions` | |
| 9.1 | Util `fetchClientConfig` | sections `NHL_DYNAMIC_MSG` and `NHL_DYNAMIC_ADS`: empty lists |
| 9.28 | Util `setClientState` | |
| 30722.20 | UserSessions `updateNetworkInfo` | |
| 25.6 | AssociationLists `getLists` | |
| 25.5 | AssociationLists `getListForUser` | |
| 30722.8 | UserSessions `updateHardwareFlags` | twice |
| 2268.3 | NHLUtil `getCustomUserCrossPlatformOptIn` | |
| 30722.13 | UserSessions `lookupUsers` | |

- Evidence: session `20261130-172205Z-a520d1`, connection 6, messages 10 to 22, and
  session `20261130-174053Z-687a6f` (`dotnet run --project src\Hut.Admin -- unhandled`);
  R-023.
- Last updated: 2026-11-30 (T-071)

### EA Sports sign-in (after the Blaze login)
- Status: confirmed (the request, as received; the game accepts our reply).
- Direction: game to server (`SportsLoginService`), and the reply
- Transport: HTTP/1.1 over TLS to the address in `CTS_AUTH_SERVER`, through DirtySDK
  ProtoHttp on the console `sceHttp` functions. No certificate check took effect in our
  build (the handshake succeeded). Plain HTTP: not tried.
- Settings (section `NHL_CTS_CONNECTION`): `CTS_AUTH_SERVER` is the base address, any
  non-empty text; a `/` is added if missing and the whole text is turned to lower case
  (code). `CTS_SKU` is any non-empty text. We send `https://127.0.0.1:42230` and
  `HUTLOCAL-sku`.
- Request (as received): `POST /nv2/auth` with the query values, in this order,
  `accesstoken` (the access token of our `GrantTokenByAuthorizationCode` reply),
  `locale` (`en_US`) and `skuid` (`CTS_SKU`). Empty body, `Content-Length: 0`. Headers:
  `User-Agent` (ProtoHttp), `content-type` and `Content-Type`, both
  `text/html;charset=UTF-8`, `Accept-Encoding: gzip, deflate`, `Connection: close`,
  `Accept: */*`, `Host`. T-072 read the method as `GET` from the code: wrong.
- Reply (code; accepted as we send it): status 200 to 399 and eight headers, all
  non-empty, names matched without regard to case; the body is not read.
  `EASW-Token`, `EASW-Token-Version`, `EASW-Nucleus-Display-Name`, `EASW-Session`
  (text); `EASW-Nucleus-Persona` (number, not -1), `EASW-Nucleus-User`, `EASW-Userid`
  (numbers); `EASW-Token-Expiry-Time` (number of microseconds from receipt).
- Our answer: since T-073 the `redirector` listener sends status 200,
  `Content-Length: 0`, `Connection: close` and the eight headers with the placeholders of
  `sports_sign_in` and `blaze.login` in `config\hut.jsonc` (persona: `persona_id`; user:
  `account_id`; user id: `blaze_id`, the last two our assumption). What EA sends is
  unknown.
- Renewal (code; not seen): once the expiry is within 300 s the game asks
  `<base>extension?version=v2` with `EASW-Token` and `EASW-Version: 2.0`. Its method was
  read as `GET`, which is now doubtful; its reply's conditions are unknown.
- Behavior (as seen): with our reply the game sends `getContentReportNotifications`
  (2089.3), then 2180.1 and 2156.1, each answered with the default error; it shows
  "ERROR, Failed to retrieve data" with an error code, and OK leads to the main menu,
  which shows the display name `HUTPlayer`. There it asks `fetchClientConfig` for
  `NHL_ROSTER`. The error message came from the refused 2156.1 (R-025); since T-075 it is answered and
  the main menu follows with no message. With no reply to the
  sign-in it shows "NETWORK CONNECTION ISSUE". With an empty address (code) it waits for
  ever.
- Evidence: sessions `20261130-202553Z-f326f9` (no reply, connection 8) and
  `20261130-202854Z-a26b94` (answered, connection 8; connection 6, messages 18 to 27);
  R-024; R-023 sections 2 and 3; binary `0x8b58c40`, `0x8b57b60`, `0x8b57130`,
  `0x8b58a00`, `0x6b71420`.
- Last updated: 2026-11-30 (T-073)

### ContentReporter: getContentReportNotifications
- Status: the request is confirmed (as received, no fields); the reply is read in the
  code.
- Direction: game to server, and the reply
- Transport: Blaze (component 2089, command 3), the first request of `TitleLogin`, the
  login step after the EA Sports sign-in
- Reply type: `ContentReportNotificationResponse`: `NLST`, a list of
  `ContentReportNotification` (`CRNT` text). No request type is described.
- Behavior: an error reply ends `TitleLogin`, which still reports success (confirmed,
  code).
- Evidence: session `20261130-202854Z-a26b94`, connection 6, message 18; R-023 section 4; binary `0x513c3b0`, `0x513d2f0`, `0x513c9f0`.
- Last updated: 2026-11-30 (T-073)

### ThirdPartyOptIn: getStatus, setStatus, getLegalText
- Status: confirmed (the requests, as received; the reply handling of `getStatus` in the
  code and in a run).
- Direction: game to server, and the replies
- Transport: Blaze (component 2156; commands 1, 2, 3), after the login, from the screen
  `OptIn`
- Layout: 1 `getStatus`: no request fields; reply
  `ThirdPartyOptInGetSetStatusResponse`, `STTS` (0 not specified, 1 opted in, 2 opted
  out, 3 double opt-in required). 2 `setStatus`: request `ARBV` (a number, 29 seen,
  meaning unknown), `STTS`. 3 `getLegalText`: no request fields; reply
  `ThirdPartyOptInGetLegalTextResponse`, `KLSM` map of text to text (keys not read).
- Behavior: `STTS` 0 makes the game ask for the legal text and show "CONNECT WITH THE
  NHL" (seen, with an empty reply); 1 to 3 skip the screen, 4 or more fails (code). An
  error reply to `getStatus` shows "Failed to retrieve data" with the number 25300
  (seen); error `0xe086c` counts as "disabled" and skips the screen (code).
- Our answer: since T-075, `getStatus` gets a success reply with `STTS` 2 (opted
  out). With it (seen) no error message and no opt-in screen appear, the main menu
  shows, and neither `setStatus` nor `getLegalText` is asked. Those two get the default
  error reply.
- Evidence: R-025; sessions `20261130-202854Z-a26b94` (connection 6, message 20) and
  `20261130-204414Z-6ac475` (connection 6, messages 20, 21, 29, with an empty success set
  for the run), `20261130-211052Z-e32f71` (connection 6, message 20, our reply); binary `0x6bcf850`, `0x357e590`.
- Last updated: 2026-11-30 (T-075)

### NhlStorage: GetResortPlayers
- Status: the request is confirmed (as received); the reply is unknown.
- Direction: game to server
- Transport: Blaze (component 2180, command 1), after `getContentReportNotifications`
- Layout (as received): `PREQ`, a list of numbers holding our `blaze_id`.
- Our answer: the default error reply; no message was seen from it (R-025).
- Evidence: session `20261130-202854Z-a26b94`, connection 6, message 19; command
  function `0x50374f0`; R-025.
- Last updated: 2026-11-30 (T-074)


### Content version check: fetchClientConfig `NHL_ROSTER`
- Status: confirmed (code and runs).
- Direction: game to server, and the reply
- Transport: Blaze `fetchClientConfig` (9.1), asked by the content manager before a
  mode that needs an up-to-date roster or tuning set. Hockey Ultimate Team checks
  `roster_h2h`, then `tuner_h2h`.
- Reply names: `<type>_<file version>_crc` (when the local version is not empty), else
  `<type>_crc`. Types: `roster_h2h`, `roster_hut`, `tuner_h2h`, `playerclass`,
  `csv_3v3`, `proam`, `free_for_all_couch`, `creation_zone`.
- Behavior: the file is current only if the value equals the local CRC exactly;
  otherwise the game downloads the file with that CRC. A missing name counts as an
  empty value. Local CRCs: roster, 54 characters computed from the loaded database;
  tuner, a decimal number from the user profile (`0` on ours).
- Form of the roster CRC (confirmed in code): nine 32-bit numbers, each written as six
  base-62 digits (`0` to `9`, `A` to `Z`, `a` to `z`), then a zero byte: one computed
  over a list of values of the database's tables, then one for each of eight tables.
- Reading it from the running game (seen): `hut-admin roster-crc` (T-078) found no text
  of this form on the title screen and exactly one on the main menu, equal to our
  setting, both when the reply held the roster CRC and when it did not (the name taken
  out of a copy of the settings). Unknown: how long the game keeps the text, and what
  the memory holds when the reply's value differs from the game's own.
- Our answer: since T-077, `roster_h2h_crc` (the checksum of the roster data of our
  game) and `tuner_h2h_crc` `0`. With them (seen) no download message appears, the
  `CardHouse` requests follow, and the main menu shows no "GAMEPLAY UPDATE AVAILABLE"
  tile (five pictures over about a minute, and one after the error). Before T-077 the
  list was empty and the game tried to download and failed.
- When asked (seen): once on the main menu, twice after Hockey Ultimate Team is
  selected (after 2180.1 and 2268.3), and once more some time after OK on the error
  that follows.
- Evidence: R-026, sessions `20261130-223803Z-4ee855` and `20261130-224331Z-4b5ae2`;
  session `20261130-230151Z-ceaee4`, connection 6, messages 22, 33, 34, 45; binary
  `0x513f8c0`, `0x5146450`, `0x3c79010`, `0x8172030`, `0x398ee60`.
- Last updated: 2026-11-30 (T-077)

### Content file download: search
- Status: the request is confirmed (as received); the reply and the file transfer are
  unknown.
- Direction: game to server
- Transport: HTTPS to `CTS_XMSHD_BASE_URL` (in lower case); with it empty no request is
  seen and the screen shows "Failed to retrieve data", number 9999.
- Layout: `POST <base>/search?apikey=&auth=&page=1&pagesize=10&sku=&style=long`; JSON
  body `metadata`, a list of `name`, `type` (`String`), `match` (`exact`), `value`:
  `CRC` (the value from `NHL_ROSTER`) and `File_Type`.
- Our answer: none (`CTS_XMSHD_BASE_URL` is empty). In the test runs the request got no
  reply and the game showed "Download has failed".
- Evidence: R-026, sessions `20261130-223040Z-48ddf9` and `20261130-223803Z-4ee855`,
  connection 9.
- Last updated: 2026-11-30 (T-076)

### CardHouse: first requests of Hockey Ultimate Team
- Status: confirmed (the requests as received; the use of the replies read in the code,
  success also seen).
- Direction: game to server, and the replies
- Transport: Blaze (component 2148), after the content version checks. Two jobs run
  side by side: one sends 819 `getStockInfo` (`INTY` 0, 3, 4, 5, 7, one at a time) and
  then 5002 `GetCardEnhancementInfo`; the other sends 101 `login`.
- Layout (requests): 819: `INTY`. 101: `AGT`, `CLNT`, `CP`, `FTID`, `JPN`, `LANG`,
  `NAME`, `PERS`, `PLFM`, `PUR`, `TMAB`, `TMCT`, `UID`. 5002: `ABIL`, `SYNR`.
- Layout (replies): `LoginResponse`: `ABBR`, `BNUS`, `COND`, `CONS`, `DLRW`, `DRRC`,
  `DRRL`, `DRRO`, `DRRW`, `ERMC`, `GETR`, `NAME`, `RWRD`, `TIER`, `TNOW`, `TRBS`,
  `UID`, `WLST`, `WMSG`. `GetStockInfoResponse`: `INTY`, `STIF`.
  `GetCardEnhancementInfoResponse`: `ABLT`, `SYNR`.
- Behavior: the `login` result alone decides the entry status. Success: the hub
  (`ERMC` 30214244 or 30279780: banned). Error 67684
  (`CARDHOUSE_ERR_NO_PLAYER_INFO`): team creation. 460900 and 5834852: a warning
  status; 5769316: transfer available. Any other error, such as 1: "Failed to
  retrieve data" from `nhl:ut:hub:enter-status:get:01.00.00`. Of these numbers 67684,
  5834852 and 5769316 have been sent in a run (the last two: T-040). With 5834852 the
  welcome and name screens appear as with 67684 and no warning shows (the name screen's
  script shows it only when an old team name was handed over). With 5769316 the welcome
  screen offers "Upgrade from Gen4" and "Create new HUT team". Errors to 819 and 5002
  likely do not block.
- Behavior (seen, since T-080): with 67684 to `login` and empty successes to 819 and
  5002 the game shows "Welcome to Hockey Ultimate Team" and then asks 301 `deckInfo`.
  `cross` there asks 301 again and shows "Enter your team name" (15 characters at
  most; team name, abbreviation, "Open starter pack"). Both 301 requests were refused
  with error 1; no message appeared.
- Behavior (seen, test run): empty success replies are accepted and the entry passes.
  The game then asks 301 `deckInfo`, 817 `getDailyRewardsInfo`, 819 again, 106
  `getConfig`, 918 `trnmntReqList`, 707 `SquadLoad`, 1021
  `getCompSeasonQualifierStatus`, 705 `isGetOffers`, 702 `isSearch`, 104
  `gamerGetInfo`, and crashes while building the hub's team bar (`0x4c35a1e`:
  `LogoTeamId` missing).
- Our answer: since T-080, `login` gets an error reply with
  `blaze.card_house.login_error_code` of `config\hut.jsonc` (67684); since T-082 only
  the login with `CP` 1 (team creation, below) gets an empty success instead. 819 and
  5002 get empty success replies (since T-090 the 819 for `INTY` 3 holds an entry 0, next
  entry); every other `CardHouse` request the default error reply.
- Evidence: R-027; R-026; sessions `20261130-224331Z-4b5ae2`,
  `20261130-230151Z-ceaee4` and `20261130-232233Z-391ce1` (connection 6, messages 31
  to 53) and `20261130-234546Z-c27a5f` (connection 6, messages 31 to 38 and 42);
  `CardHouseHandlerTests`; binary `0x4ba18b0`, `0x4ba84e0`, `0x407eb50`, `0x411b800`
  to `0x411f6d0`, `0x41a1bc0`; R-016 with sessions `20261201-012233Z-97c978` and
  `20261201-012712Z-4eaf14`.
- Last updated: 2026-11-30 (T-082)

### CardHouse: team creation
- Status: confirmed for the creation request, one error reply, the empty success and
  the requests up to 401 (run); the other replies and the requests after 401 are from
  the code only.
- Direction: game to server, and the replies
- Transport: Blaze (component 2148). The name screen asks nothing but 301 `deckInfo`;
  typing sends nothing.
- Layout (request): "Open starter pack" sends 101 `login` with `CP` 1, `NAME` the team
  name, `TMAB` the abbreviation, `TMCT` 0, and `FTID` and `UID` as at the entry (which
  has `CP` 0 and empty texts).
- Behavior (code `0x407f290`): success: status `OK`, on to the starter pack. Errors
  2033764 (31, profane), 3737700 and 3803236 (57, 58: profane name or abbreviation),
  2295908 (35, name exists), 30214244 and 30279780 (banned), 30345316 (463, device
  limit). Any other error: "Failed to retrieve data" (9999), and OK leaves HUT (seen
  with 67684, our answer before T-082).
- Behavior (seen, empty success to the creation `login`, T-082): the game asks 819
  `getStockInfo` again with `INTY` 3, 4, 5, 7, each after the reply to the one before
  (`INTY` 0 and 5002 were not sent again), then 401 `createPack` with `CLNT` 0, `DCID`
  0, `ENT` 0, `FVTM` 29, `PTYP` 1001, `UID` our user number. All within 0.2 s of the
  creation `login`. With 819 answered empty and 401 refused with error 1 the screen
  shows "Failed to retrieve data; please try again later" (error code
  `749E54D64BFF1B54-0000000000009999-61E955112677DFD2`) instead of the name screen; no
  starter pack screen showed in the pictures (the first was about 2 s after the press).
  `cross` (OK) returns to the main menu. No 301, 104, 707 or 102 followed. No crash
  and no `Critical` line in the emulator log. The next entry sends `login` with `CP` 0
  again and, answered 67684, shows the welcome screen.
- Behavior (code and screen scripts, not run): after a success to 401 with cards the
  game asks 707 `SquadLoad`, then 301 `deckInfo` and perhaps 104 `gamerGetInfo` (the
  entry below). A success to 301 and 104 with no squad loaded crashes the team bar
  (R-027).
- Behavior (seen, empty success to every other `CardHouse` request, T-083): 301 on the
  welcome screen is answered once and not asked again on the name screen; after the
  creation `login`, 819 (3, 4, 5, 7) and 401 follow, and the empty 401 success gives
  the same "Failed to retrieve data" and main menu; no 707, 104 or further 301. No
  crash.
- Layout (replies, from the binary): `CreatePackResponse` (19 fields, with `CDAT`,
  `NUM`, `NRND`, `CRRD`, `NSEL`, `RUND`, `ENT`), `DeckInfoResponse` (18 fields, with
  `HNME`, `HABR`, `RATE`, `NUPK`, `UCDL`); `StockInfo` (`ARTD`, `ID`, `META`, `NAM1`,
  `NAM2`) in the map `STIF`, by `StockInfoRequestType` (0 league, 3 player types, 4
  collectibles, 5 synergy, 7 player types for the auction house).
- Our answer: since T-082, `login` with `CP` 1 gets an empty success reply and nothing
  is saved; 301 and 104 get the default error reply, and 401 too unless a player list
  exists (T-090, next entry).
- Also seen: 102 `logout` when HUT is left with "back" from the name screen (not after
  the error popup).
- Evidence: R-028; R-029; session `20261201-002721Z-4f2510` (connection 6, messages
  38, 41, 50 and 72); session `20261201-032205Z-0658f7` (connection 6, messages 46 to
  51 and 62); session `20261201-034528Z-ca2d13` (connection 6, messages 39 and 46 to
  51); `CardHouseHandlerTests`; binary `0x4119cd0`, `0x407f290`, `0x40e14f0`,
  `0x4065e10`, `0x406b6c0`, `0x406b940`.
- Last updated: 2026-11-30 (T-083)

### CardHouse: pick-one (choice) packs, 401, 402, 404
- Status: confirmed by an agent run (T-162, R-061), one round with one pick.
- Direction: both. Component 2148.
- Pack list entry (413, 808): `LEVL` is the pack kind, 8 = choice; with it the game reads `NRND` (rounds) and `NSEL` (picks) and shows "Choose n Items". `LEVL` 3 with the same `NRND` and `NSEL` opens as an ordinary pack.
- 401 reply of a choice pack: `CDAT` all the offered cards, `RUND` true, `NRND` 1, `CRRD` 0, `NSEL`, `NCRD` (cards per round), `NUM`, `ENT`, `CRED`, `NUPK`, `PKQT`, `SRVT`. Nothing is stored yet.
- 404 (confirm picks) request: `CRDS` list of picked card numbers, `ENT`, `UID`. Our reply: the 401 reply shape with only the kept cards (no choice fields). The picks are stored here, once: picked cards to the inbox, the others dropped.
- 402 (choicePack) request: the same three fields, sent after 404. Our reply: the same as for 404, sent again with nothing changed. An error here gives "Failed to retrieve data".
- Evidence: R-061; sessions `20261211-233105Z-92c083` and the run after it.
- Last updated: 2026-12-11 (T-162)

### CardHouse: starter pack and team preview replies
- Status: the 819 reply with entry 0 and the 401 reply with ten cards were accepted by
  the game in a run (T-090); 707, 301 and 104 are answered from T-091 on (next entry). Meaning of the card numbers: inferred from sample data.
- Direction: server to game
- Transport: Blaze (component 2148): 819 `getStockInfo`, 401 `createPack`, 707
  `SquadLoad`, 301 `deckInfo`, 104 `gamerGetInfo`.
- Layout (819): the reply with `INTY` 3 must have an entry 0 in `STIF` before any
  player card is built; its list may be empty (`StockInfo.ID` matches a card's `PCTY`,
  `NAM1` names the type). An empty reply or an error makes the game read a bad address
  (`0x401f43a` to `0x401f4a5`). Other card kinds need entry 0 of type 4.
- Own card types (T-159, confirmed by the T-160 run: `NAM1` shows on the card): from T-159 the 819 reply with `INTY` 3
  lists in entry 0 one `StockInfo` per card type of our own (`packs.card_types` in
  `config\hut.jsonc`), with only `ID` (a number 0 to 255) and `NAM1` (the name). Every card
  (`CardData`) now carries `PCTY`, the card's type number; 0 is the ordinary card. That the
  game shows `NAM1` on the card in the pack opening and on the card's detail screen (a tab
  "Rising Star" and the card's type line), with no `ARTD`, `META` or `NAM2`, was seen in the T-160 run (agent,
  Rising Star pack bought and opened). What the game shows for a type missing from the list (`SDB_HUT_PLAYERTYPE<n>`) was not run.
- Layout (401): `CreatePackResponse` `CDAT`, at least one card; `RUND`, `NRND`,
  `CRRD`, `NSEL` left out. Others may be absent.
- Layout (`CardData`, player): `CID` not 0; `SUB` 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5
  goalie; `DBID` above 0; `STRD` first name then last name (corrected 2026-12-06, T-134; it was written last then first); `ATTR` and `TRNG` (boosts)
  five entries or more each; `RTNG`, `POSI`, `TMID` (777 free agent), `ARTI`. Sent on
  to the screen: `CAID`, `GMID`, `PCTY`, `STYL`, `HAND`, `GRAD`, `RARE` and others
  (R-029 section 3). Inferred: `ARTI` is the roster picture number `artid`, `GMID` the
  roster `game_id`, `CAID` 100000 + `game_id`, `TMID` the roster team number.
- Layout (707): `SquadLoadResponse` with `ACTV` 1, `SQID`, `UID`, `PLRS` (cards), `LN`
  (`SquadLine`: `LT` 0 to 9, `LI` from 1, `CDS` card ids; counts in R-029 section 5),
  `NAME`, `TMAB`, `LOGO`. A success without `ACTV` 1 makes the preview read an empty
  pointer (`0x406f9e9`).
- Layout (301, 104): `UID`, `HNME`, `HABR`; `UID`, `CRED`, `INFO` (`NAME`, `TMAB`).
  Safe as successes only once a 707 reply as above is held.
- Behavior: order on the preview: 819, 401, 707, 301, 104. A refused 401 ends it.
- Our answer, since T-090: 819 with `INTY` 3 gets `INTY` 3 and `STIF` a map with one key,
  0, whose list is empty; every other 819 and 5002 an empty success (as before). 401
  gets, when a player list exists (below), `CDAT` with the ten cards of the pack and no
  other field; without the list the default error reply. 707, 301 and 104 stay the
  default error reply.
- Our cards (T-090): `CID` the player's place in the list from 1, `DBID` the roster
  number `game_id`, `SUB` and `POSI` the position number, `STRD` first name then last (corrected 2026-12-06, T-134; it was last then first)
  name, `ATTR` five ratings and `TRNG` five zeros, `RTNG`, `TMID`, `ARTI`, `GMID`,
  `CAID` 100000 + `game_id`, `GRAD` the placeholder `blaze.card_house.card_grade`
  (1). Nothing else. That `POSI` takes the position numbers of `SUB` is inferred.
- Player list (T-090): the file `<local data folder>\catalog\player-list.json`, never
  committed, read when the server starts; a damaged file stops the server with a
  message. Each player: `first_name`, `last_name`, `position` (C, LW, RW, LD, RD, G),
  `game_id`, `art_id`, `team_id`, `overall`, `ratings` (five), `pack` (exactly ten are
  true). The list of this run held 20 players (12 forwards, 6 defense, 2 goalies) of
  the 32 clubs from the owner's own roster data, each of the five ratings set to the
  overall rating as a placeholder.
- Behavior (seen, T-090, one run, protocol log session `20261201-185828Z-2ba11a`,
  connection 6): at the entry the game asked 819 `INTY` 0, 3, 4, 5, 7 and 5002, then
  301 (refused). After "Open starter pack": the creation `login` (`CP` 1) answered,
  then 819 for `INTY` 4, 5 and 7 only (not 3: the entry's answer for type 3 was kept;
  the empty answers did not make the game keep 4, 5 and 7, which is likely because an
  empty reply names type 0), then 401 answered with ten cards, then 707 `SquadLoad`
  (`SQID` 0, `TYPE` 0, `UID` ours), refused with error 1. The game showed "Failed to
  retrieve data; please try again later" with the error code
  `1A46162F2A473B5A-0000000000009999-61E955112677DFD2` (T-082 showed another first
  part, `749E54D64BFF1B54`, with the refused 401); OK led to the main menu, signed in as
  before. No starter pack screen showed in the pictures (3 s and 19 s after the press).
  No crash, no `Critical` line, no new crash dump; no 301, 104 or further request
  followed.
- Unknown: whether the game accepts the cards themselves (their use comes only after
  707, so the run did not show it); a card count other than 10; coach cards; which
  numbers a match needs; what the first part of the error code means.
- Evidence: R-029; R-027; session `20261201-185828Z-2ba11a` (connection 6, messages 36,
  53 and 54); `StarterPackTests`, `PlayerListTests`.
- Last updated: 2026-12-01 (T-090)

### CardHouse: squad and team replies, the starter pack screens (T-091)
- Status: confirmed (run). The game accepted the replies; every screen after "Open
  starter pack" up to the tutorial popup showed and nothing crashed.
- Direction: server to game
- Transport: Blaze (component 2148): 707 `SquadLoad`, 301 `deckInfo`, 104 `gamerGetInfo`.
- Our answer, since T-091: after the creation `login` (`CP` 1) the team's `NAME` and
  `TMAB` are kept in the server's memory only (nothing is saved; a restart forgets it).
  From then on, with a player list: 707 gets `ACTV` 1, `LN`, `LOGO` (the team number of the
  list's first player), `NAME`, `PLRS` (all players of the list as cards, the same card
  as in the pack, ids by place from 1), `SQID` 1, `TMAB`, `UID` (the request's). 301 gets
  `GEN` with `CRED` (coins), `HABR`, `HNME`, `UID`. 104 gets `CRED`, `INFO` with `NAME`
  and `TMAB`, `UID`. Coins: `blaze.card_house.starting_coins` (placeholder 10000, owner's
  decision 2026-12-01, design 3.5). Before a team was created, or without a player list,
  the three stay refused (UNHANDLED, default error reply) as before; the entry `login`
  (`CP` 0) keeps its configured error, also after a creation. `GEN.CRED` is the one field
  not named by R-029: `GeneralInfo` holds `CRED` in the binary, and coins are read from the
  301 reply (inferred; no screen with coins was reached, so it is not shown that the game
  uses it).
- Lines (`LN`, `LT` 0 to 9 with the counts of R-029 section 5, `LI` from 1): built from the
  list's positions: forward line i = left wing i, centre i, right wing i (the preview shows
  them in the order LW, C, RW); defense = left defense i, right defense i; power play,
  penalty kill and overtime lines mix the same players; goalies = the first two goalies
  (the preview labels them "S" and "BU"); extra attackers = a centre and a left wing. A
  position with too few players repeats its players from the start; one with none leaves
  out the lines that need it; a line never holds a player twice.
- Behavior (seen, one run, protocol log session `20261201-191640Z-dc47c9`, connection 6,
  emulator log `20261201-191642-770Z.log`, pictures `.local\agent-test\20261201-191640Z\`):
  "Open starter pack" sent the creation `login` (message 48), 819 for types 4, 5, 7,
  401 (52, ten cards), 707 (53), 301 (54), 104 (55), all answered within 0.1 s.
  1. Starter pack screen: a pack and "OPEN PACK" (about 10 s after the press).
  2. `cross`: card reveal, ten dots at the top, the first card shown face up with
     portrait, first and last name (last name in large type), team logo and name, the
     five ratings (all 82, our placeholders), the position (such as C/C/LH) and "BRONZE"
     (grade 1). `cross` again did nothing; `pad_right` showed the next card; `square`
     ("REVEAL ALL") showed all ten cards in a row, with "BUILD TEAM". Names, portraits
     and logos matched the list's players: `ARTI` and `TMID` do pick the portrait and
     logo (confirmed on screen). Goalie rating labels show too.
  3. `cross` ("BUILD TEAM"): "STARTING LINEUP" (team preview) with ten tabs (`L1`, `R1`):
     offense (LW1, C1, RW1 with four lines), defense (LD1, RD1, three lines), further
     tabs including "EXTRA ATTACKER" (EA1, EA2) and goalies; "Power-Up Players: 0";
     "GET STARTED". No rendering fault seen.
  4. `cross` ("GET STARTED"): "WELCOME TO HOCKEY ULTIMATE TEAM!" popup with "START
     TUTORIAL" and "SKIP TUTORIAL". Nothing was asked of the server on the way (no 301,
     104 or 707 again).
  5. `pad_right`, `cross` (skip tutorial): the game asked 817 `getDailyRewardsInfo`
     (`UID` 0, unhandled, default error reply 1) and showed "ERROR / Failed to retrieve
     data; please try again later" (error code
     `4126399FC2545E8F-0000000000001150-16DACA6A084CB423`). Stopped there: no further
     request of the hub chain (106, 918, 1021, 705, 702, listed in R-027) was asked.
  6. `cross` (OK): the main menu, signed in. It asked 9/1 `fetchClientConfig`
     `NHL_ROSTER` (answered as before). No crash, no `Critical` line, no new crash dump.
  Seen also, unchanged: UserSessions 30722/20 refused once at 19:22:16.
- Not answered, so the next step: 817 `getDailyRewardsInfo` (the first request after the
  tutorial popup); after it the hub requests of R-027 are expected. Nothing is saved, so
  a new run starts the creation again.
- Unknown: where the coins show; the objectives screen and the hub (not reached); the
  card profile ("PLAYER INFO"); the slot labels of power-play, penalty-kill and overtime
  lines; counts other than ten cards.
- Evidence: R-029; session `20261201-191640Z-dc47c9` (messages 48 to 55, 63, 67, 69);
  `SquadAndTeamTests`.
- Last updated: 2026-12-01 (T-091)

### CardHouse: the saved club (T-093)
- Status: confirmed (two runs); the saved club is our own storage, the game sees the same
  replies as in T-091.
- Direction: server side; the replies go to the game
- Transport: Blaze (component 2148): 101 `login` (`CP` 1), 707, 301, 104.
- Our answer, since T-093: the creation `login` (`CP` 1) writes the club to `club.db`
  (`.local\data`, SQLite, ADR-0002) in one transaction: the `NAME` and `TMAB` the game sent,
  the 20 players of the player list as cards (card number = place in the list from 1, the
  numbers of the pack; `catalog_id` = the list's game number; source `starter_pack` or
  `starter_squad`), the lineup (the cards by position, then number) and the starting coins
  as a `starting_coins` ledger row (the balance equals the ledger sum). A failed save
  answers with the handler error and keeps the old club. 707, 301 and 104 are read from
  the saved club, also after a server restart; the coins are the saved balance. The entry
  `login` (`CP` 0) still answers 67684. A club that is saved already is replaced by a new
  creation, after SQLite's backup API copied `club.db` to
  `.local\data\backups\club-<date>-<time>Z.db`. Lines (`LN`) are derived from the lineup
  and the players' positions as in the T-091 entry; they are not stored.
- Behavior (seen, two runs, protocol log sessions `20261201-205125Z-3052ec` and
  `20261201-205649Z-53bb61`, emulator logs `20261201-205128-293Z.log` and
  `20261201-205652-402Z.log`, pictures under `.local\agent-test\20261201-205125Z\` and
  `...205649Z\`): run 1 typed "ggggg" and "GGG", "Open starter pack": the starter pack, card
  reveal, lineup (all tabs checked, goalies "S" and "BU") and the tutorial popup showed as
  in T-091; `hut-admin club` then printed the club with 10000 coins (ledger sum 10000), 20
  cards and 20 lineup slots. Run 2 (server restarted, club loaded from the file): the
  second creation (the game keeps the fields' text, so the same name and abbreviation)
  replaced the club (new creation time) and left one backup of the first. Stopped at the
  tutorial popup both times. No handler failure in either log.
- New to see: the game asks 301 once or twice right after the entry login, before the
  welcome screen. With a saved club it is answered from it (run 2); the game still showed
  the creation screens, so the entry login's error alone decides (as R-027 found). Without
  a saved club it is refused (run 1), as before.
- Unknown: how the game behaves when the entry login answers "has a team" (the hub tasks).
- Evidence: the two sessions above; `ClubStoreTests`, `SavedClubTests`,
  `ClubCommandTests`.
- Last updated: 2026-12-01 (T-093)

### CardHouse: the starter club from the catalog (T-100)
- Status: confirmed (run). The cards of the starter pack, the squad and the lineup are real
  players; every screen up to the tutorial popup showed and nothing crashed. This replaces
  the temporary player list of T-090 (the file `catalog\player-list.json`, its loader and its
  tests are gone) in the entries above.
- Direction: server side; the replies go to the game
- Transport: Blaze (component 2148): 101 `login` (`CP` 1), 401 `createPack`, 707, 301, 104.
- Our answer, since T-100: the creation `login` (`CP` 1) reads `catalog.db` (read only) in
  `.local\data`, chooses the starter squad with the T-099 rules (20 cards, 10 in the pack) and
  saves the club as in T-093; the card numbers are the squad's order from 1 (by position, the
  pack's cards first within a position), `catalog_id` the player's game number. 401 answers
  with the saved club's `starter_pack` cards (10), 707 with its 20 cards, both rebuilt from
  the catalog and the rules on every request (only card number, game number and source are
  saved). A card holds the fields of the T-090 entry: `DBID` and `GMID` the catalog's game
  number, `ARTI` its picture number (`art_id`), `STRD` first then last name (corrected 2026-12-06, T-134), `SUB` and `POSI`
  the position, `RTNG` the catalog's overall, `ATTR` the five ratings of the rules (a
  weighted average of catalog attributes, `starter_club` in `config\hut.jsonc`; placeholder),
  `TRNG` five zeros, `TMID` the player's team number when it is a team of the catalog's
  `team` table and 777 (free agent, R-029) when it is not (none, -1, unrostered numbers),
  `CAID` 100000 + game number, `GRAD` the placeholder from `card_grade`. `LOGO` of 707 is
  the first card's team that is not 777. If `catalog.db` is missing, of another format
  version or holds too few players, the creation `login` fails with the handler error and a
  note that names the problem (counts and the path, no names), nothing is saved and an old
  club stays; 401 and 707 also fail with the handler error when a club is saved but the
  catalog cannot be read. The entry `login` (`CP` 0) still answers 67684.
- Behavior (seen, one run, protocol log session `20261201-223608Z-ae0126`, emulator log
  `20261201-223611-056Z.log`, pictures `.local\agent-test\20261201-223608Z\`): the catalog
  held 9067 players; the fields still held the name and abbreviation of the earlier runs, so
  "Open starter pack" created the club (the old one was copied to a backup). The starter pack
  screen, the card reveal (ten cards, card by card and "reveal all"), the lineup tabs offense,
  defense, extra attacker and goalies, and the tutorial popup showed; no handler failure, no
  `Critical` line, no crash dump. Every card showed its player's own portrait, the right team
  logo and team name, the position, the overall rating and five ratings; goalie cards showed
  the goalie labels (`HGH`, `LOW`, `QCK`, `POS`, `RBD`) with the placeholder values. The
  overall ratings on the screens equal those `hut-admin club` printed for the same cards, and
  after a restart of the server (`Club: ... 20 cards` in its start-up log) `hut-admin club`
  printed the same 20 cards and 20 lineup slots.
- Unknown: whether the card grade 1 ("bronze" on the cards) is the grade EA gives these
  players; which goalie attribute feeds which of the five goalie ratings (placeholder).
- Evidence: the session above; `SavedClubTests`, `StarterPackTests`, `SquadAndTeamTests`,
  `CatalogReaderTests`, `CatalogReaderAgreementTests`, `ClubCommandTests`.
- Last updated: 2026-12-01 (T-100)

### CardHouse: after the tutorial popup, the hub chain (T-092)
- Status: the requests and the crash are confirmed (three runs); the replies the hub needs
  are from the code only. The hub's first screen was never shown.
- Direction: game to server, and the replies
- Transport: Blaze (component 2148, and 2168 `Objectives`)
- Behavior (seen, empty successes to every unhandled request, `blaze.component_reply_error_codes`
  `{ "2148": 0 }`, protocol log session `20261201-193935Z-7d5400`, connection 6, messages 57
  to 66): "Skip tutorial" sent no request for the choice; then 817 `getDailyRewardsInfo`
  (`UID` 0), 1021 `getCompSeasonQualifierStatus`, 819 (`INTY` 4, 5, 7), 106 `getConfig`
  (`CLNT` 0, `FAVT` 0, `RUSH` 0, `RVAL` 0, `SQBT` 0), 918 `trnmntReqList`, 705
  `isGetOffers` (`NUMR` 12), 702 `isSearch`, and 817 again. No 707, 301 or 104 (held). The
  game then crashed (access violation, read of address 7, binary address `0x40807e5`,
  dump `crash_1796154233.dmp`); the hub's script files had begun to load.
- Behavior (seen, session `20261201-194935Z-e11aa4`, `{ "2148": 0, "2168": 0 }`): "Start
  tutorial" shows the objectives screen after one request, 2168 `GetObjectivesInfo` (`PAGE`
  0, `USER` 0); with an empty success it shows empty OBJECTIVES and MILESTONES tabs; back
  from it starts the hub chain above (without 705 and 702 before the same crash, dump
  `crash_1796154851.dmp`). With 2168 refused (session `20261201-195517Z-9e4c18`) the screen
  shows "Failed to retrieve data" and OK leads to the main menu.
- Cause of the crash (code `0x4080590`, `0x4112fd0`): the reply to 106 fills a table of
  config numbers, one entry per element of its `CFGL` list, the key being the position in
  the list; the daily rewards callback reads number 144 (seconds between daily rewards) with
  no check that it exists. An empty 106 success leaves the table empty and the second 817
  crashes the game. A reply to 106 needs a `CFGL` of at least 145 numbers. Other numbers
  read the same way: 52 to 59, 63, 67, 70, 133, 134, 136, 143. The loaded config expires
  after one hour (106 is asked again).
- Layout (replies, from the binary): `GetDailyRewardsInfoResponse` `DRAN`, `DRAS`, `DREI`,
  `DRPI`, `DRTR`, `HADR`, `PCHC`, `RWDS` (list of 16-bit numbers); `GetConfigResponse`
  `CFGL` (list of 64-bit numbers), `FAVT`, `RUSH`, `RVAL`, `SQBT`;
  `CompSeasonQualifierStatusResponse` `CSQS` (`SID`, `QV`); `TrnmntReqListResponse` `TPRS`;
  `ISGetOffersResponse` `CRED`, `LIST`, `NOAC`, `OTRD`, `TOAC`, `TOTC`; `ISSearchResponse`
  `AHST`, `EDES`, `SDES`, `SRES`, `TOAC`, `TOEC`, `TOSC`, `TOTC`;
  `GetObjectivesInfoResponse` `ACHV`, `MIL1`, `MIL2`, `MILE`, `OBJ`, `PGLV`, `PROG`, `TOBJ`.
- Entry login for a saved club (code): success with `ERMC` absent gives the hub; the
  callback passes on `TNOW` and the `WLST` numbers; the reply is kept, its `COND` becomes
  `CurrentDay` of the daily rewards, and 817 is only sent after a login success; `UID` is
  likely what the 817 request carries (0 with an empty reply). The squad must be loaded
  (707 with `ACTV` 1 and `LOGO`) or the team bar crashes (`0x4c35a1e`, R-027).
- Our answer: unchanged (default replies; 106, 817, 1021, 918, 705, 702 and 2168 are not
  handled).
- Unknown: how the hub reacts to empty 1021, 918, 705, 702 replies; the values of the
  config numbers; the daily reward popup (a 0 or less time remaining probably opens it); the
  objectives content; where the tutorial choice is kept.
- Evidence: R-034; R-027; R-029; sessions above (connection 6, messages 55 to 66); binary
  `0x4080590`, `0x4112fd0`, `0x411b2e0`, `0x407eb50`, `0x4120390`, `0x41196b0`, `0x4c35730`.
- Last updated: 2026-12-01 (T-092)

### CardHouse: the starter pack screens and one more hub request (T-085)
- Status: confirmed (runs); the meaning of 777 is inferred from its field names only.
- Behavior: with the replies of T-091 (default settings) the starter pack, the card
  reveal and the starting lineup (eleven tabs) show and run without further requests: after
  707, 301 and 104 the only request seen while those screens were used was the periodic
  `UserSessions` 30722 command 20 (unhandled, about every 5 minutes, there before). The lineup's Continue
  leads to the tutorial popup; both choices behave as in R-034 (no request for the choice;
  "Skip tutorial" asks 817 and shows "Failed to retrieve data", "Start tutorial" asks 2168
  and shows the same). Entering Hockey Ultimate Team again afterwards shows the welcome
  screen and the team creation again, although 301 was then answered with the team kept in
  memory (the entry login still gives the creation path; not investigated).
- New request: in the hub chain with `{ "2148": 0, "2168": 0 }` (session
  `20261201-202600Z-a5696b`, connection 6, messages 66 to 77) the game asked, after 1021,
  777 with `CARD` 0 and `UID` (our user), before the second 817 and the same crash
  (`0x40807e5`). R-034's list for the same step does not hold 777. Not decoded further.
- Evidence: R-030; session above; `20261201-200808Z-38e740` (default settings).
- Last updated: 2026-12-01 (T-085)

### CardHouse and Objectives: the hub replies (T-101)
- Status: confirmed (runs) that the game takes these replies and no longer crashes at
  `0x40807e5`; the hub's first screen has not appeared. What the values mean is unknown.
- Direction: server to game
- Transport: Blaze (component 2148, and 2168 `Objectives`)
- Our answer, since T-101 (all values are placeholders, `blaze.card_house.hub` in
  `config\hut.jsonc`): 106 `getConfig`: `CFGL` of 160 numbers, all 0 but number 144 =
  86400, `FAVT`, `RUSH`, `RVAL`, `SQBT` 0. 817 `getDailyRewardsInfo`: `DRAN`, `DRAS` empty,
  `DREI`, `DRPI` 0, `DRTR` 86400, `HADR`, `PCHC` false, `RWDS` seven 0. 301 `deckInfo` also
  holds `DRTR` 86400. 1021: `CSQS` empty list. 918: `TPRS` empty list. 705 `isGetOffers`:
  `LIST` empty, `NOAC`, `OTRD`, `TOAC`, `TOTC` 0, `CRED` the saved club's coins (0 without a
  club; whether the game reads it is not known). 702 `isSearch`: `AHST`, `EDES`, `SDES`,
  `SRES` empty lists, `TOAC`, `TOEC`, `TOSC`, `TOTC` 0. `Objectives` 4: an empty success. (Since T-167 it holds the
  milestones when a club is saved: see "Objectives: GetObjectivesInfo (2168/4) with milestones".)
  The hub replies do not need a saved club; 301, 707, 104 and 401 are still refused without
  one, and the entry `login` still answers 67684.
- The other config numbers (code, not seen to matter in the runs): 63, 67 and 70 go into the
  settings of an auction house price field (`Step`, `Minimum` and `Default`, `Maximum`,
  `0x4030120`) and 52 to 59 and 134 into those of three price fields (`0x40bcce0`); the game
  passes 0 for these also while no config is loaded. 136 is used only when above or unequal
  to 0 at two places (`0x40ef2f0`, `0x40f23b0`). 133 and 143: readers not followed further.
- Behavior (seen, default settings, protocol log session `20261202-231001Z-37a8de`,
  connection 6, emulator log `20261202-231004-645Z.log`, pictures
  `.local\agent-test\20261202-231001Z\`), two team creations:
  1. "Start tutorial": the objectives screen after one request, 2168 command 4 (`PAGE` 0,
     `USER` 0): tabs OBJECTIVES and MILESTONES, both empty (`181423-after-skip.png`, despite
     its name, and `181450-milestones.png`; R1 switches).
  2. `circle` (back) there, messages 120 to 141: 817, 817, 819 (three), 106, 918, 705, 702,
     1021, all answered with success, then 777 (`ahGetUserStateInfo`; `CARD` 0, `UID` 0),
     not handled, default error reply 1. Screen: "ERROR / Failed to retrieve data; please
     try again later" (code `B4184AE1468418E4-0000000000009999-04DD472C79B59228`,
     `181517-hub1.png`). OK: the main menu (`181609-after-ok.png`).
  3. Second creation, "Skip tutorial" (messages 212 to 233): the same requests in the same
     order, the same error screen (`181823-skip-a.png`, `181845-skip-b.png`), OK to the main
     menu. No crash, no `Critical` line, no new dump, no handler failure. No request for the
     tutorial choice, no 707, 301 or 104 after the popup.
- Diagnostic run with a setting only, restored byte for byte afterwards
  (`blaze.component_reply_error_codes` `{ "2148": 0 }`: empty success to every unhandled
  `CardHouse` request; session `20261202-231925Z-a72d98`, pictures
  `.local\agent-test\20261202-231925Z\`), "Skip tutorial": after 777 answered empty the
  game asked 4000 `getSquadBattlesSeasonsState` (`UID`), 4001 (`REFR` 1, `UID`), 4103
  `getRivalsUserState` (`CWBR` 0, `USER`), 2168 command 4 twice, 4000, 4001,
  `CompetitiveSeasons` (2155) 13 `getSeasonSummaryList` (`SSET` 1) and 2
  `getSeasonConfig` (`SCID` -1, `SEMT` 1, `SSET` 1), 4103. 2155 refused (error 1): "Failed
  to retrieve data" (code `8EF1B63C256C554A-0000000000025202-7DC5948945602436`,
  `182431-d-hub-b.png`), OK to the main menu, no crash. So an empty success to 777 is
  accepted far enough to go on.
- Second diagnostic run (`{ "2148": 0, "2155": 0 }`, restored; session
  `20261202-232514Z-0745e2`, messages 122 to 165): the same chain, then 2155 13 and 2
  answered empty, 4103, 2155 4 `getSeasonState`; the game crashed (access violation, read of
  address 0x20, binary address `0x4339710`, dump `crash_1796254193.dmp`). The function
  (`0x4339470`) builds `nhl-data:competitive-seasons:season:state:info:get` and reads its
  value "State", which is null: so the competitive season replies need content. 777 and the
  4000 range answered empty did not stop the chain before that.
- Unknown: the hub's first screen; the replies 777, 4000, 4001, 4103 and `CompetitiveSeasons`
  2, 4 and 13 need; what the hub does after them; the objectives content.
- Evidence: R-034; R-030; the sessions above; `HubReplyTests`, `HubConfigTests`; binary
  `0x4030120`, `0x40bcce0`, `0x40ef2f0`, `0x40f23b0`, `0x4339470`.
- Last updated: 2026-12-02 (T-101)

### CardHouse and CompetitiveSeasons: the rest of the hub loading (T-103)
- Status: requests and their order confirmed (the T-101 runs and the screen scripts); field
  lists confirmed from the binary's descriptions; what replies with content do is not run.
- Error popups: the first group of the code is the FNV-1a 64-bit hash of the failed screen
  service's name (confirmed): `B4184AE1468418E4` is the auction house user state (777),
  `8EF1B63C256C554A` the competitive seasons mode info (2155 13).
- Needed after the tabs start (R-035 sections 3 and 4): 2148 777 `ahGetUserStateInfo`,
  4000, 4001, 4103; 2155 13 `getSeasonSummaryList`, which must succeed; 2155 2
  `getSeasonConfig`, which only feeds the optional HUT Champions tile: refused, the script
  shows a "coming soon" tile (likely) and 2155 4 is not asked (confirmed, log). Empty
  successes to 777, 4000, 4001, 4103 were accepted (runs).
- 777 reply `AhGetUserStateInfoResponse`: `TIER`, `GETR`, `BPOK`, `BTOK`, `DISA`, `CTXT`,
  `BMSG`, `TMSG`, `XMSG`, `KMSG`, `DMSG`. `DISA` true makes the game pass "tier blocked,
  kill switch on" to the screen (confirmed, `0x4036eb0`; not run).
- 2155 13 reply: `LIVS`, `UPCS`, `RFIS` counts, `LVSL`, `UPSL`, `RFSL` lists (fields
  confirmed). 2155 4 reply `SSSS` with `SSST` -1 to 5: an empty success crashes the game
  (read of `0x20` at `0x4339710`), because "State" is set only for 0 to 5 (`0x33aabe0`).
- The Store and Exchange tabs (never reached in a run) use no further request that was
  found: highlights are 702 and 705, the pack and inbox counts are held values (likely).
- Unknown: the hub's first screen with these replies; the meaning of the fields of 4000,
  4001, 4103 and the season messages; whether season timers at 0 cause repeated requests.
- Evidence: R-035; sessions `20261202-231925Z-a72d98`, `20261202-232514Z-0745e2`.
- Last updated: 2026-12-02 (T-103)

### CardHouse and CompetitiveSeasons: the hub appears (T-104)
- Status: confirmed (one run) that these replies bring the hub's first screen up after team
  creation and "Skip tutorial", and that it stays. What EA sends is unknown.
- Direction: server to game
- Transport: Blaze (component 2148, and 2155 `CompetitiveSeasons`)
- Our answer, since T-104 (placeholders, `blaze.card_house.hub` in `config\hut.jsonc`): 777
  `ahGetUserStateInfo`: success with `DISA` 1 and nothing else (`auction_house_disabled`
  false sends the plain empty success). 4000, 4001, 4103: empty successes (content since T-112, below). 2155 13: `LIVS`,
  `UPCS`, `RFIS` 0 and `LVSL`, `UPSL`, `RFSL` empty lists. 2155 2: error reply from a handler,
  number `season_config_error_code` (1). 2155 4: unhandled (default refusal); if a setting
  made that refusal a success, the server refuses it with the same number. None of these needs
  a saved club. The entry `login` is unchanged (67684).
- Run (default settings, protocol log session `20261203-002128Z-997ba4`, connection 6,
  emulator log `20261203-002130-908Z.log`, pictures `.localgent-test61203-002128Z\`,
  agent run): team creation (messages 41 to 48: 101 `CP` 1, 819 three times, 401, 707, 301,
  104, all answered), then "Skip tutorial" (messages 56 to 80, within 3 s): 817, 817, 819
  (`INTY` 4, 5, 7), 106, 918, 1021, 705, 702, 777, 4000, 4001, 4103, `Objectives` 4 twice,
  4000, 4001, 2155 13 (`SSET` 1), 2155 2 (`SCID` -1, `SEMT` 1, `SSET` 1; refused), 4103, 702,
  705, 702, 777. 2155 4, 5 and 6 were not asked. No error popup.
- The hub (confirmed, pictures): tabs HUT HUB, SINGLE PLAYER, ONLINE, EXCHANGE, STORE,
  MY TEAM; the top bar shows a countdown from 23:59:48 beside a star (follows `DRTR` 86400:
  inferred), the abbreviation, "OVR: 0", 10,000 coins, 0 points. HUT HUB (`192600-hub-012s.png`
  to `192836-hub-162s.png`): "View team" tile with the team name, "HUT Rush", an Objectives
  box with three empty bars, an "NHL 24 News & Alerts" picture. Dwell: seven pictures over
  156 s, each the same screen but for the countdown (and a music title popup); the hub stayed about 3 minutes before the
  first button. No request but pings in the dwell except one 30722 command 20 (unhandled, known
  from earlier runs) at 76 s after the last hub request; no repeated 4000, 4001 or 4103.
- The walk (one press at a time):
  - R1, SINGLE PLAYER (`192902-tab-single.png`): the Squad Battles box says there are no more
    upcoming Squad Battle seasons (follows the empty 4000 and 4001: inferred); tiles "HUT
    Moments" and "Exhibition Game". No request.
  - R1, ONLINE (`192914-tab-online.png`): HUT Rivals picture, a "Coming soon!" tile with the
    Champions emblem (the fallback of the refused 2155 2: inferred, as R-035 expected), "HUT
    Champions" with 0 live and 0 upcoming seasons (the zero counts of 13: inferred), "Play
    with friends". No request.
  - R1, EXCHANGE (`192924-tab-exchange.png`): "Auction House" with a lock, "has been
    temporarily disabled" (`DISA` 1), and "Sets". Messages 95 to 97: 702, 705, 702.
  - R1, STORE (`192935-tab-store.png`): Store, Item inbox 0, Unopened packs 0, Purchase NHL
    points. Messages 98 to 100: 702, 705, 702.
  - R1, MY TEAM (`192947-tab-myteam.png`): edit lineup with the saved club's first forward line
    (pictures, names and ratings), the team's abbreviation and name, My collection, Ability
    limits, Manage lineups, Strategies, Settings. No request.
  - L1: back to STORE; 702, 705, 702 again. Circle: "Exit to main menu?" (Exit, Cancel);
    circle again closes it. Exit: 2148 102 `logout` (`UID` 0, `DU` 0; unhandled, error 1),
    then the main menu, no error.
- No crash, no new dump, no `Critical` line, no handler failure. Not pressed: any tile.
- Unknown: why the top bar's team rating reads 0 (answered by the T-106 entry below); the
  empty bars of the Objectives box; what the requests behind the tiles are; whether logout
  needs a success; a hub reached by the entry login of a saved club (never run).
- Evidence: the session above; R-035; `HubLoadingTests`, `HubConfigTests`.
- Last updated: 2026-12-02 (T-104)

### CardHouse: the entry login of a saved club (T-102)
- Status: confirmed (one run, two entries) that this success opens the hub with the saved
  club, without team creation. The unit of `TNOW` is inferred; what EA sends is unknown.
- Direction: server to game
- Transport: Blaze (component 2148, 101 `login` with `CP` 0)
- Layout (request, as seen): `CP` 0, `UID` our user number, `FTID` 29, `NAME`, `TMAB`, `PERS`
  empty, `AGT`, `CLNT`, `JPN`, `LANG`, `PLFM`, `PUR`, `TMCT` 0.
- Our answer, since T-102: if `club.db` holds a club that can be used and
  `blaze.card_house.open_saved_club` is true (the default), a success with five fields: `ABBR`
  and `NAME` the saved club's, `COND` `entry_consecutive_days` (placeholder 1), `TNOW` the PC's
  time in seconds since 1970 (`serverTime`, a 32 bit number; the unit is inferred, no effect of it
  was seen), `UID` the configured user (`blaze.login.blaze_id`). `ERMC` and every other field of
  `LoginResponse` (field types read from the binary, `0xba90ed0`) are absent. "Can be used":
  `club.db` can be read, `catalog.db` gives a card for every saved card, and every lineup slot
  holds one of them (at least one slot). Otherwise, with no club, with the setting false, or for
  any other `CP`, the answer is the error `login_error_code` (67684) as before, and the protocol
  log's note says why (counts and file messages, no names). The team creation login (`CP` 1) is
  unchanged. This replaces "the entry `login` still answers 67684" in the entries above.
- Run (default settings, a club saved by an earlier run, game and server started fresh, agent
  run, protocol log session `20261203-004341Z-69f446`, connection 6, server log
  `20261203-004341-529Z.log`, emulator log `20261203-004344-294Z.log`, pictures
  `.local\agent-test\20261203-004342Z\`):
  - Entry 1 (messages 31 to 65, 00:45:28 to 00:45:31 UTC): 819 (0), 101 (`CP` 0, answered as
    above), 819 (3, 4, 5, 7), 5002, 301, 817, 817, 705, 702, 819 (4, 5, 7), 106, 918, **707**,
    104, 1021, 777, 4000, 4001, 4103, `Objectives` 4 twice, 4000, 4001, 2155 13, 2155 2
    (refused on purpose), 4103, 702, 705, 702, 777.
  - The game asks for the squad itself on this path: 707 `SquadLoad` (`SQID` 0, `TYPE` 0, `UID`
    ours; once), after 918 and before 104, answered from the saved club (`ACTV` 1, 23 lines,
    `LOGO`, 20 cards). The team bar did not crash (R-034 section 6). Confirmed.
  - Screens: the hub's first screen within 8 s of the press (`194537-entry1-8s.png`), no team
    creation, no popup: the saved team's name on "View team", the abbreviation and 10,000 coins
    in the top bar, "OVR: 0" as after a creation. Untouched for almost three minutes
    (`194558-entry1-30s.png` to `194803-entry1-150.png`), no request but pings.
  - Walk with R1 through Single player, Online, Exchange, Store (each as in the T-104 entry;
    702 and 705 on the last three) to My team (`194902-tab-myteam.png`): edit lineup shows the
    saved club's first forward line (the three players agree with `hut-admin club`), the
    abbreviation and name. During the walk one 30722 command 20 (unhandled, known). L1 back,
    circle, "Exit": 2148 102 `logout` (`UID` 0, `DU` 0; unhandled, error 1), then the main menu
    (`195005-menu-again.png`).
  - Entry 2, same game run (messages 99 to 133, 00:50:11 to 00:50:13): the same requests in
    the same order, 101 answered with success again and 707 asked again; the hub showed
    (`195021-entry2-10s.png`, `195123-entry2-70s.png`).
  - No crash, no new dump, no `Critical` line, no handler failure. `hut-admin club` printed the
    same text before and after the run, and no club backup was made.
- Unknown: whether any screen uses `TNOW` or `COND` (no daily reward is due); the other fields
  of `LoginResponse`; what the game does with a squad of fewer than 20 cards (not offered: such a
  club counts as unusable); a third entry or an entry after a match.
- Evidence: R-034 sections 5 and 6; R-027; the session above; `EntryLoginTests`,
  `HubConfigTests`.
- Last updated: 2026-12-02 (T-102)

### CardHouse: the squad's rating (707 `RTNG`) and logout (102) (T-106)
- Status: the field is confirmed from the code; the run below says what was seen.
- Direction: server to game (707 reply, 102 reply); game to server (102 request)
- Transport: Blaze (component 2148, 707 `SquadLoad`, 102 `logout`)
- Which field the hub's "OVR" reads (confirmed, code): the top bar prints the screen value
  `TeamOverallRating` (script `avatar.lua`; nothing there gives "0"). The team bar service
  (`nhl:ut:user-team:bar:info:get`, `0x4c35d30`) copies it from the value `OverallRating` of the
  job `nhl-job:ut:user-team:info:get`, whose builder (`0x406b940`) reads one byte of the held squad
  (store `+0x774`). The squad copy of the 707 reply (`0x410a9c0`, at `0x410aa36`) fills that byte
  from the low byte of `RTNG` (`starRating`, a 32 bit number in the binary's description of
  `SquadLoadResponse`). The same builder makes the stars from the byte (`Rating`): below 63 none,
  63 to 89 half a star times ((value - 60) / 3, rounded down), 90 and above five (confirmed, code).
  The next three bytes come from `ROFF`, `RDEF` and `RGK` and are shown as offense, defense and
  goalie ratings (confirmed, code; we do not send them). The 301 and 104 replies play no part.
- Our answer, since T-106: 707 also holds `RTNG`: the team's strength of design 3.7, the weighted
  mean of the lineup cards' overall ratings (`strength.weights` in `config\hut.jsonc`, the design's
  defaults), rounded to a whole number. It is computed from the catalog on each request, so a club
  saved earlier gets it too. That EA rated a team this way is unknown.
- 102 `logout`: request `UID`, `DU` (`discardUnassigned`); no `LogoutResponse` description was
  found in the binary. Our answer, since T-106: an empty success, with or without a club; nothing
  is saved or discarded.
- Run (agent run with the game test, default settings, the club saved by an earlier run, protocol
  log session `20261203-162634Z-681da8`, connection 6, emulator log `20261203-162636-892Z.log`,
  pictures `.local\agent-test\20261203-162634Z\`): entry login, then 707 (message 43) answered with
  `RTNG` 76; the hub's top bar read "OVR: 76" on its first picture (`112908-hub.png`) and on the
  My team tab (`112940-myteam.png`), where it read "OVR: 0" in the T-102 run. 76 is also what a
  separate calculation over `club.db` and `catalog.db` gives (75.8 weighted). Exit from the mode:
  102 `logout` (message 78, `DU` 0, `UID` 0) answered with the empty success, then the main menu
  (`113009-menu-again.png`), no popup. The club file was not changed.
- Unknown: how EA computed the rating; what `ROFF`, `RDEF` and `RGK` should hold; what `DU` 1 asks
  to be discarded; whether another screen reads another rating.
- Evidence: R-029 section 5; R-034 section 6; binary `0x406b940`, `0x410a9c0`, `0x410d6a0`,
  `0x4c35d30`; `TeamStrengthTests`, `TeamRatingAndLogoutTests`.
- Last updated: 2026-12-03 (T-106)

### CardHouse, GameSetup and GameManager: from the hub to the game setup (T-107)
- Status: confirmed (five runs with a throwaway server, never committed) for the requests and
  their order, and for what our made-up replies led to. What EA sends is unknown. No match was
  started.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2072 `GameSetup`, 4 `GameManager`, 30722 `UserSessions`)
- Tiles: Squad Battles and Rivals cannot be selected while 4000, 4001 and 4103 are empty. With a
  season in 4000, opponents (`MYBT`) in 4001 and `SCID` above 0 in 4103 both open (4103 rule
  confirmed in code, `0x4bb4430`). `SEND` and `NSST` are seconds since 1970 (run).
- Squad Battles, in order: 4005 (`SEAS`, `UID`; reply `SEAS` and `LIST` of `TIER`, `TNAM`, `BPS`,
  `ASST`); 2006 `setTutorialViewed` (`NUM` 270); view lines: 707 (`UID` = opponent `OPPO`,
  `SQID` = `POOL`, `TYPE` 1); the player picks difficulty and period length; 707 opponent, 707
  own, 1022 `specialAbilityCalculation` (`HDCH`, `LNS` 75 card numbers, `SQID`, `UID`), 301;
  "edit lineup", Options: 908 `trnmntEligibility` (`GMOD` 72, `RID` -1, `SID` -1, `TID` 0, `UID`);
  9/1 `NHL_ROSTER`; 707 own with `SSON` 1; 2072/10 (`GSGT` 64); 30722/13 `lookupUsers`; 4/10
  `createGameTemplate`.
- Rivals, in order: 4103 (`CWBR` 1 and 0), 4102 (`CSCH` 1, `SCID` 0), 4100 (`SCID` 0), 2006
  (`NUM` 284); Play now: 4103, 707 own, 1022, 301; Options: 908 (`GMOD` 73), 9/1, 707 own,
  2072/10 (`GSGT` 67), 30722/13, 4/10. No opponent is asked for.
- Replies that were accepted (fields in R-036 sections 1 to 3): 2006 an empty success.
  1022: `UID`, `SQID`, `AACD` 1, `APLM` 0, `CUAP` 0, `HATA` 0. 908: `ELBL` 1, `CAPT` 0, `MESG`, `TID`.
  2072/10: an `OnlineGameSetupConfig` offering only play against the CPU.
- 4/10: the request reads to its end since T-111. Its fields are those of
  `Blaze::GameManager::CreateGameTemplateRequest` in the binary (description `0xbe3e890`; the
  pairing with the command is inferred from name and matching tags): `CGD` `CommonGameRequestData`,
  `PJD` `PlayerJoinData`, `TMPA` templateAttributes (map of text to generic), `TMPN`
  templateName. Seen: `TMPN` our template name; `TMPA` with 8 entries: text
  `GAMEGROUP_DESCRIPTION`, `NHL_GAMETYPE` (`OnlineGameSetup_<mode>`), `PERSISTED_GAME_ID` (our
  group name prefix, user number, time), `mode_type`; uint32 `PLAYER_CAPACITY` 1; enum
  `PRESENCE_MODE` 0; list `SA_OVERRIDE_CROSSPLAY_PLATFORMS` [20]; blob of 104 bytes
  `EXTERNAL_SESSION_CUSTOM_DATA` (contents unknown). A success with `GID` and `JGS` 0 was accepted: no error,
  no further request in about 100 s (likely waiting for `GameManager` notifications such as
  `NotifyGameSetup`). Refused: popup, main menu.
- Crashes: an empty success to 4005 (`0x4bde924`); 707 asked with `SSON` 1 and answered with
  cards without `STAT` (five season numbers, `0x404ffc4`).
- Refused without crash: 2006, 1022, 908, 2072/10, 4/10: "Failed to retrieve data", main menu.
  4100, 4102: no popup, a spinner stays.
- Correction: the first group of a popup code is the FNV-1 hash (multiply, then exclusive or) of
  the screen service's name, not FNV-1a as the T-103 entry says.
- Result messages (code only, not seen): `playGame` at the start has `STAT` 1 (`0x404d3b0`). The
  one place that builds `matchRegisterFinish` writes `STAT` 3 `NOTFINISHED_IGNORE` (`0x404ead4`);
  the finish handler decides by game mode (mask at `0x40d6f44`) and config number 133 of the 106
  table whether that call is made (reading likely). How a normal CPU result is reported, and
  whether it is resent, is unknown.
- Unknown: everything after 4/10; which reply fields are required; the response type of 4/10.
- Correction (T-118): the reading of config number 133 above was the wrong way round for the
  modes in the mask; a finished match reports by 406 and 28/2 (see the T-118 entry).
- Evidence: R-036; R-008; R-010; sessions `20261203-164303Z-dac38f`, `20261203-165332Z-1ddd15`,
  `20261203-170257Z-4d1ecc`, `20261203-171238Z-a951f3`, `20261203-172027Z-fe4a4d`.
- Last updated: 2026-12-03 (T-107)

### CardHouse: the content of the two mode screens (T-112)
- Status: confirmed (run, our server with the settings' placeholders) that both tiles open with
  these replies; the fields are those of the T-107 working runs, named in the binary's reply
  descriptions. What EA sends, and which fields the game needs, is unknown.
- Direction: both
- Transport: Blaze (2148 `CardHouse`)
- 4000 reply: `SID`, `SNAM`, `SEND`, `NSST` (seconds since 1970), `TERS` (`ID`, `NAME`, `DESC`,
  `ASST`), `SCRB`, `PSID`, `RPCS`, `LBFP`. The tile and the screen showed "season ends in
  06:23:59" days, hours and minutes for now + 604800 s (run).
- 4001 reply: `SID`, `SNAM`, `TIER`, `TDSC`, `TPTH`, `PNTS`, `RANK`, `RTYP`, `FRST`, `REFR`, `DIFF`,
  `LPRI`, `HITR`, `HIPT`, `WINS`, `LOSS`, `OTLS`, `MYBT` (each `OPID`, `SID`, `RIDX`, `OPPO`,
  `POOL`, `NAME`, `TNME`, `ABBR`, `LOGO`, `OVRL`, `MTDF`, `TMDF`, `RSLT`, `BTPT`, `REPL`, `ACTV`,
  `MPTS` of 25 numbers, `STGY` empty, `SYNS` empty). The screen showed each opponent's name, the
  logo of team `LOGO` and `OVRL`, `PNTS` as battle points, `REFR` as refreshes (run).
- 4005 request `SEAS`, `UID`; reply `SEAS` and `LIST` (`TIER`, `TNAM`, `BPS`, `ASST`). The "My
  rank" tab listed each tier's name with `BPS` as points required and marked `TIER` of 4001 as
  current and all-time high (run). The list must not be empty (crash, T-107). Inferred from the
  code around the crash (`0x4bddfd0`): the builder walks the season's tiers (4000 `TERS`) and
  reads the rank at the same place, so there should be no fewer ranks than tiers; our server
  makes both from one list.
- 4103 reply: `SCID`, `VLSC`, `SEND`, `STAT`, `RVDV`, `CUDV`, `DVAS`, `CDAS`, `SKRT`, `REMN`,
  `NMGP`, `PLGM` empty, `CUTR` and `NXTR` (`TIER`, `ASST`, `TNAM`, `MNPT`, `MXPT`), `GMST` (`SKLV`,
  `PRLN`, `PRCT`, `LNSZ`, `GMTP`, `GPST`), `THME`, `TMAI`, `GRDC`, `GRBT`. The Rivals screen showed
  "5v5, Arcade, 5 minutes", a "Rules" button, and games remaining 0 although `REMN` was 10
  (unknown why) (run).
- 2006 (`NUM` 270 on opening Squad Battles, 284 on opening Rivals): an empty success. In this run
  no tutorial page showed in the pictures, taken about 10 s after opening.
- 4102 and 4100: refused with a configured error number (1): no popup, the "weekly win rewards"
  box keeps spinning (run).
- Backing out of both screens led to the hub, which loaded itself again (817, 819, 106, 707, 705,
  702, 1021, 777, 4000, 4001, 4103) (run).
- Not handled in this run, refused with the default: 2089 3 and 4 and framework components
  outside `CardHouse`; none caused a popup.
- Unknown: the meaning of most values; `DIFF`, `LPRI`, `MPTS`, `ACTV`; what a success to 4100 or
  4102 must hold; how a viewed tutorial is read back.
- Evidence: session `20261204-175001Z-31f6ba`; R-036; `ModeScreenTests`, `ModeScreenConfigTests`.
- Last updated: 2026-12-04 (T-112)

### CardHouse: opponent squads, 707 `TYPE` 1 and the season numbers (T-113)
- Status: confirmed (run, our server) that the game lists our generated opponents and shows the
  squad we return for each as its lines. What EA sends is unknown. No match was set up or started.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 4001 `getSquadBattlesUserState`, 707 `SquadLoad`)
- 707 request for an opponent (view lines, run): `SQID` = the opponent's `POOL`, `UID` = its
  `OPPO`, `TYPE` 1, `SSON` 0, `STAT` 0, `SQST` 0, `EMPT` 0, `LOAN` 0, `SQAU` 0, `URWC` 0.
- Since T-129 the opponent is found by `UID` alone (entry "the setup replies").
- 707 reply for an opponent, since T-113: the fields of the own squad's reply (`ACTV` 1, `PLRS`,
  `LN`, `LOGO`, `NAME`, `RTNG`, `SQID`, `TMAB`, `UID`), with `UID` = `OPPO`, `SQID` = `POOL` (our
  choice, accepted; the T-107 throwaway server sent 1), the listed club's name, abbreviation and
  logo, `RTNG` the same number as 4001 `OVRL`. Card ids `CID` from 1000000001, a hundred numbers
  an opponent (our choice, so none equals a card of the club; accepted). A request of type 1 that
  names no listed pair of `UID` and `SQID` is refused with a configured error (not run in the game).
- `STAT` in `CardData` (R-029, R-036 section 8): since T-113 every card of 707 and 401 carries it
  as a list of five integers, all 0 (nothing is recorded yet). Without it a 707 asked with `SSON` 1
  crashes the game (T-107); that request with our cards was not run again in T-113.
- Behavior (run): opponent select showed the four names, the logo of team `LOGO` and `OVRL`
  (81, 80, 81, 81). View lines of the first two showed two different teams; the first forward line
  of both, and the first defense pair of the first, matched the players of the logged replies at
  the places `LN` gives them (the second defense page of the second team was not opened).
- Unknown: the five `STAT` numbers' meaning; whether the game needs the opponent's `SQID` to be
  `POOL`; which card values a match accepts.
- Evidence: session `20261204-181029Z-291ad8` (messages 74 and 79); R-036; `OpponentSquadTests`.
- Last updated: 2026-12-04 (T-113)

### CardHouse and GameSetup: the replies before match setup, 1022, 908 and 2072/10 (T-114)
- Status: confirmed (run, our server) that with these replies the game goes from the pre-match
  lineup screen to `GameManager` 4/10, from Squad Battles and from Rivals. Which fields are required
  is not narrowed down; what EA sends is unknown. No match was set up or started.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2072 `GameSetup`)
- 1022 `specialAbilityCalculation`: request `HDCH`, `LNS` (75 card numbers), `SQID`, `UID`. Reply:
  `AACD` 1 (nothing changed), `APLM` (setting, 0), `CUAP` 0, `HATA` 0, `SQID` and `UID` as asked.
  The server calculates no ability and saves nothing.
- 908 `trnmntEligibility`: request `GMOD` (72 Squad Battles, 73 Rivals), `RID` -1, `SID` -1, `TID`
  0, `UID`. Reply: `CAPT` 0, `ELBL` 1, `MESG` empty, `TID` as asked. Only the game modes of the
  settings are answered; another gets the default reply.
- 2072/10 `getOnlineGameSetupConfig`: request `GSGT` (64 Squad Battles, 67 Rivals). Reply
  (`OnlineGameSetupConfig`, 21 of its 59 fields): `OGCM` with the one entry `PLAY_CPU` 1 (`GISS` 1,
  `GMCL` 1, `GMCO` 1, `GPME` 0, `PGTK` empty, `SGCL` 1, `SGCO` 1); `OMCO`, `OMCS`, `OMLC`, `OMRG`,
  `OTMR` 1; `SGMM` 0, `OOGS` 0, `OUSS` 0, `OUTD` 1, `ORDR` 1; `OPSE` and `OPSV` positions 0 to 5;
  `OUTC` and `OCTC` (`TEIN` 0, `TELI` 1, `TESL` 0, `TEST` 1); `OCFG` (`OENA` 0); `OSTM` empty;
  `OTMD` empty; `OGNP`, `OTMP` and `GSOT` from the settings ("HUTLOCAL", "HUTLOCAL", 30). Only the
  setup modes of the settings are answered. REQ-054: nothing but play against the CPU is offered.
  Correction (T-130, T-131): with `ORDR` 1 and `OOGS` 0 no match can start; the server now sends
  `OOGS` 1, `ORDR` 0, `OTMR` 0 (T-131 entry).
  Correction (T-116): `GSOT` is read as milliseconds, so the setting's 30 was far too short;
  since T-128 the setting is 30000.
- Order seen (run): Squad Battles after the period length: 707 opponent (`TYPE` 1), 707 own, 1022,
  301; Options on "edit lineup": 908, 9/1 twice, 707 own with `SSON` 1, 2072/10, 30722/13 (not
  answered, default refusal), 4/10. Rivals after Play now: 4103, 707 own, 1022, 301; Options: 908,
  9/1 twice, 707 own with `SSON` 0, 2072/10, 30722/13, 4/10.
- The own squad's 707 with `SSON` 1 and our cards with `STAT` did not crash the game (run).
- 4/10 is still unanswered (default refusal): the protocol log shows both requests decoded to the
  end (`NHL_GAMETYPE` `OnlineGameSetup_64` and `_67`, `TMPN` our template name). The game showed
  "Failed to retrieve data" (service `nhl:ut:game-setup:enter`), then the main menu; no crash.
- Unknown: the meaning of most values; what `ABTY` of a 1022 with abilities needs in the reply.
- Evidence: session `20261204-183006Z-36ec67` (4/10: messages 96 and 168); R-036; R-037;
  `MatchSetupTests`, `MatchSetupConfigTests`.
- Last updated: 2026-12-04 (T-114)

### GameManager and GameSetup: the game group and the setup screen (T-116)
- Status: confirmed (five runs with a throwaway server, never committed) for the requests, their
  order and what our made-up replies and notifications led to; message types matched by name
  and tags. What EA sends is unknown. The setup screen was reached; no match was started.
- Direction: both
- Transport: Blaze (4 `GameManager`, 2072 `GameSetup`, 9 `Util` `preAuth`, 2148 `CardHouse`)
- Needed configuration: `preAuth` pair `GAMESETUP_MODE_KEY` = the name of a game attribute whose
  value must be `OnlineGameSetup_<mode>` (we sent `NHL_GAMETYPE`; code `0x50b9bd0`, `0x509dba9`;
  run). Without it the group is left: popup, middle code 21026.
- Group: 4/10 reply `GID`, `JGS` 0, then notification 4/20 `NotifyGameSetup` (`GAME`
  `ReplicatedGameData`, `PROS` one `ReplicatedGamePlayer`, `REAS` member 0 `DLSC`; the fields
  sent are listed in R-039 section 1; which are required is unknown). Then 4/65 (empty success,
  4/30 `NotifyPlayerJoinCompleted`), 4/15 (empty success, 4/71, 4/100 `GSTA` 130, 4/30), 4/177
  three times (empty success). Leaving: 4/22 `REAS` 8 (4/40 `NotifyPlayerRemoved`), 4/66. A
  group number used before is destroyed by the game (4/2).
- Setup requests, in order: 2072/60 `onJoinGameSetupGroup`, 70 `addController`, 30722/13, 80
  `setControllerSettings`, 90 `joinSide` (side 0, own custom team), 100 `setTeamInfo` (side 1:
  Squad Battles `CTID` the chosen opponent; Rivals `CTID` 0), 380 (Squad Battles only), 370 and
  400 per side (Rivals side 0 only), 110 `setValidityFlag`, then (Squad Battles) 707 for the
  opponent (`TYPE` 1) three times.
- Reply to each setup request: `GameAttributeVersionResponse` `GIVL` [{`GRUP`, `VINF` {`VNUM`}}];
  the game waits until the game attribute `version` is at least `VNUM` (4/80
  `NotifyGameAttribChange`; code `0x507e880`, `0x5080750`, `0x507fd90`). The wait lasts `GSOT` of
  2072/10 **milliseconds** (run: 30 and 30000). Timed out or refused: "Invite failed".
- Attribute text form (code `0x5077d90`, `0x50783c0`): a message's values in tag order,
  comma-separated, no names; text quoted; inner messages `{...}`; inner lists `[...]]`; a long
  value in pieces (corrected by T-129: pieces of 257 characters, `name`, then `name_0`,
  `name_1`...; this entry first said `name_1`... above 256; corrected by T-130: a list is `[...]`,
  not `[...]]`). Confirmed (run) for `version` and
  `teaminfo_<side>`
  (`TeamInfo`); the rest of the form from code only.
- Attributes read: game `version`, `teaminfo_0`, `teaminfo_1`, `gamestateinfo` and others; player
  `controllersinfo` (list of `ControllerInfo`), `presencestate` (names `0x943f877` to
  `0x943f992`). `gamestateinfo` and the player attributes as we sent them showed no effect.
- Other side's team: a change of `teaminfo_1` by the server makes the game ask 707 for that
  user (Squad Battles: `TYPE` 1 with the squad number of the game's own match information;
  Rivals: `TYPE` 0, `SQID` 0). Run.
- Setup screen: opens in both modes with "Select sides", no team panels and one nameless
  controller; Squad Battles takes no input; Rivals L2 shows "Game leader preparing settings".
  The cause is unknown.
- Error popup codes: the middle group is a decimal number (9999 a refused request, 21026 the
  mode check).
- Unknown: everything from the ready step on (230, 50, `PLAY_LOCAL_GAME`); required fields.
- Evidence: R-039; sessions `20261204-191356Z-dd4f66`, `20261204-192915Z-ad4569`,
  `20261204-195504Z-8c5703`, `20261204-200350Z-b34c9d`, `20261204-201125Z-348760`.
- Last updated: 2026-12-04 (T-116)

### GameManager: the game group as our server answers it (T-128)
- Status: confirmed (one run, two attempts, our server) that with these replies the game goes
  from `createGameTemplate` to GameSetup 2072/60 `onJoinGameSetupGroup`. Which fields and which
  of the notifications after 4/15 are needed is unknown; what EA sends is unknown. Every value is
  ours or copied from the request.
- Direction: both
- Transport: Blaze (4 `GameManager`; 9 `Util` `preAuth`)
- `preAuth` pair `GAMESETUP_MODE_KEY` = `NHL_GAMETYPE` (setting).
- 4/10: answered only for the configured template, a mode attribute `OnlineGameSetup_<mode>` of a
  configured setup mode, `PLAYER_CAPACITY` 1 and exactly the one local user in `PJD.PLDL`; reply
  `GID`, `JGS` 0, then 4/20 as R-039 section 1. Copied from the request: `ATTR` (text and number
  entries of `TMPA`, name order, letter case ignored), `GNAM` and `PGID` (`PERSISTED_GAME_ID`),
  `VSTR` (`CGD.GVER`), the player's `PNET` (`CGD.PNET`), `AIDS`, `NAME` and `EXID`
  (`USID.AIDS.EXID.PSID`; that R-039's `EXID` is this value is inferred from the equal numbers).
  `GID` and `GSID`: a new number each time, kept in `data\group-number.txt`. `CTIM` and `TIME`:
  now, in microseconds since 1970 (unit inferred from the type and the size of the value R-039
  sent). `SEED`, `GPVH`: settings. `UUID`: made from the group number.
- 4/65: empty success, 4/30. 4/15: empty success, 4/71, 4/100 (`GSTA` 130), 4/30. 4/177: empty
  success. 4/22: empty success, 4/40 with the request's `REAS` and `CNTX`. 4/66: empty success.
  4/2: reply `GID` (tests only: the game did not send it in this task's run).
- Refused with `blaze.match_setup.refusal_error_code` (ours): matchmaking and other players'
  games (4/1, 9, 16, 30, 45, 50, 51, 90, 99, 100, 101, 111, 112, 152), a group that is not the
  one user's own, a request naming another player, and a group number this server run did not
  give (REQ-054).
- Seen (run): 4/10, 4/65, 4/15, 4/177 three times, 2072/60; 2072/60 got the default refusal (not
  built), then 4/22 (`REAS` 8), 4/177, 4/66, all answered, and the popup "Failed to retrieve
  data" (service `nhl:ut:game-setup:enter`, middle code 9999, not 21026), OK to the main menu.
  R-039 section 8 names "Invite failed" for a refused 2072/60; that text was not in the pictures
  here. The second attempt got group 7102 after 7101 and went the same way. 30722/13 before 4/10
  was refused as before. No crash, one user only.
- Evidence: session `20261204-211834Z-9d635a` (4/10: log lines 198 and 350); R-039;
  `GameGroupTests`, `GroupNumbersTests`.
- Last updated: 2026-12-04 (T-128)

### GameSetup and UserSessions: the setup replies as our server answers them (T-129)
- Status: confirmed (one run, our server) that with these replies the game goes from
  `createGameTemplate` through 2072/60 to 2072/110, loads the chosen opponent's squad and keeps
  the setup screen open. Which attributes and values the game needs was not narrowed down; no
  effect of `gamestateinfo` or of the player attributes has been seen (R-039). What EA sends is
  unknown. No match was started.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 4 `GameManager`, 30722 `UserSessions`, 2148 `CardHouse`)
- Reply to 2072/60, 70, 80, 90, 100, 110, 370, 380, 400: `GIVL` [{`GRUP`, `VINF` {`VNUM`}}],
  `VNUM` 1 for a group's first change and one more for each next; then 4/90 (`ATTR`, `GID`,
  `PID`) if a player attribute was written, then 4/80 (`ATTR`, `GID`) with `version`. Both maps
  are sent whole.
- Written, per request: 60 `gamestateinfo`, `teaminfo_0` (`INIT.HTI`), `teaminfo_1`
  (`INIT.ATI`), player `userinfo` and `presencestate`; 70 player `controllersinfo`; 80 and 400
  the version only (the 13 controller settings of 80 are not stored); 90 `teaminfo_<SIDE>`,
  `controllersinfo` (`SIDE`), `userinfo` (`FVTI`); 100 `teaminfo_<SIDE>`; 110 `gamestateinfo`
  (`GVDS` = `VLDS`); 370 `startinglinesinfo_<SIDE>`; 380 `challengeinfo`. The last two names and
  forms are guesses (R-039). Our values: `blaze.match_setup` in `config\hut.jsonc`.
- Correction (T-130): the list form built here, `[...]]`, is wrong (one bracket); the game could
  not read `controllersinfo`. Since T-131 the server writes `[...]`.
- Text form: as in the T-116 entry. A text with a quote, `<` or a character outside printable
  ASCII is refused: its form is unknown. Pieces of 257 characters: confirmed (code, R-039
  section 3 correction), tests only.
- 30722/13 `lookupUsers`: answered only if every entry's `ID` is the local user; reply `ULST`
  [{`EDAT` empty, `FLGS` (setting, 1), `USER` {`AID`, `AIDS` and `EXID` as the login sent them,
  `ID`, `ISPP` 1, `NAME`}}]. Asked at the login too, and answered there since T-129; `FLGS` is
  of unknown meaning.
- 2148/707: a request of `TYPE` 1, or for a `UID` other than the local user's (and not 0), gets
  the listed opponent of that `UID` whatever `SQID` and `TYPE` say; the reply's `SQID` is the
  opponent's pool number. An unlisted `UID` gets the configured error.
- Refused with `blaze.match_setup.refusal_error_code`: another or no open group, another `USRI`,
  a second controller, a side other than 0 or 1, a message lacking a needed value, 2072/61, 250,
  460, 470, 640, and a lookup of anyone else (REQ-054).
- Seen (run, group 7103): 30722/13 at login; Squad Battles, first opponent, lineup, Options:
  2072/10, 30722/13, 4/10, 65, 15, 177 three times, 2072/60, 70, 30722/13, 80, 90, 100, 380,
  370 and 400 for both sides, 110 (`VLDS` 2), then 707 for 2000000101 (`SQID` 11, `TYPE` 1)
  three times, all answered with success; `version` ended at 11. The screen "Hockey Ultimate
  Team game setup" stayed over 100 s with "VS", "Select sides", one nameless controller, no
  team panels, buttons Back, Mute, R3; left, right and circle sent nothing and changed nothing.
  No popup, no crash; the only user in any message besides the generated CPU opponents is the
  local one.
- Evidence: session `20261204-214447Z-710ed6`; R-039; `GameGroupTests` (`GameSetupTests.cs`),
  `AttributeTextTests`, `OpponentSquadTests`.
- Last updated: 2026-12-04 (T-129)

### GameSetup, GameManager, CardHouse: from Ready to a started offline CPU match (T-130)
- Status: confirmed (three runs with a throwaway server, never committed): Squad Battles matches
  started and gameplay ran. What EA sends is unknown; every value is our own. Which fields are
  required was not narrowed down.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 4 `GameManager`, 30722 `UserSessions`, 2148 `CardHouse`,
  2188 `HutGameModes`, 9 `Util`)
- Attribute text form, correction: a list is `[...]`, one closing bracket (code `0x5077d90`,
  `0x50789b0`; run). With `[...]]` the game cannot read `controllersinfo`.
- 2072/10 values (setup object `+0x60` holds the reply): `ORDR` `isReadyRequired` 0 (1: only
  ready controllers count for a kind of game, `0x50a6ab0`); `OTMR` `minRequiredUsers` 0 (else a
  side leader must be a required user, `0x5094af0`; `ORDR` and `OTMR` changed together in the
  run); `OOGS` `isOfflineGameSetup` 1 (else the offline start does nothing, `0x50b32b0`).
- After Ready, each answered with the version reply unless said: 230 `setReadyFlag` (`GSTI`,
  `IRDY`, `TMSD`; `gamestateinfo` `HRFL`/`ARFL`), for both sides; 40
  `getMatchmakingPreviewSettings` -> `MMJS` 0, `MMPC` 0, `MMSI` 1, `MMSL` empty; 120
  `setGameSettingsInfo` (game attribute `gamesettingsinfo` = `"<GSTK>",[],<STAF>`; the game
  waits for the attribute); 350 `updateGameType`; 50 `getMatchmakingGameType` -> `MMRL` [17],
  `MPGT` 1, `ATRL`, `MPTH`, `MPTL`, `SCNR`, `TEAM`, `XPLY`; 240 `setSoloGameSettings` (`HSTM`);
  440 `setGameState` `GSTA` 8 (`GMST` 8); 150 `setPresenceState` `PRST` 4 (player
  `presencestate` 4, `GMST` 9, which starts the match).
- 2072/50 `ATRL`: empty keeps the difficulty and period the player chose; `NHL_SkillLevel` and
  `NHL_PeriodLength` override them (run: 2188/8 `DIFF`, `PDLN`).
- 2148/4114 `getRivalsInfoForUser` (`USER`), also asked in Squad Battles while configuring:
  reply `DVID`, `LOSS`, `OTLS`, `USER`, `WINS`. Refused: popup, middle code 1150.
- 30722/13 while configuring: a reply whose user carries `AIDS`/`EXID` (PSN account) fails the
  load (popup 9999; likely the PSN profile web request that follows, which our emulator answers
  "not signed in"). An empty `ULST`, or `USER` {`ID`, `ISPP`, `NAME`}, passes.
- In the match: 9/28 `setClientState` and 2188/8 `matchRegisterStart` (`CLNT`, `DIFF`, `EVID`,
  `GMID`, `GMOD` 72, `LTYP`, `PDLN`, `PTS`, `SID`, `TID`, `UID`, `USHM`) got the default error;
  play went on. At quit: 2188/9 `matchRegisterFinish` (`GMTM`, `ID` 0, `PLRS` 20 card entries,
  `STAT` 3, `UID`), 9/28, 4/22 `REAS` 8, 4/177, 4/66, then the mode reloads; no popup.
  `playGame` (305) was not sent.
- Unknown: a match's normal end and result; Rivals; the meaning of most values.
- Evidence: R-042; sessions `20261204-220606Z-630bd8`, `20261204-222617Z-61f79d`,
  `20261204-225520Z-a1ad6b`.
- Last updated: 2026-12-04 (T-130)

### GameSetup, UserSessions, CardHouse: the start of the match as our server answers it (T-131)
- Status: confirmed (one run, our server): a Squad Battles match against the chosen server
  opponent started from the setup screen, a whole period and the start of the second were run,
  the pause menu opened and closed, and the match was quit. What EA sends is unknown. Which
  fields are required is not narrowed down. No match was played to its end.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 30722 `UserSessions`, 2148 `CardHouse`, 4 `GameManager`)
- Attribute text form: a list is `[...]` (R-042 section 1; seen working: the setup screen shows
  the controller with the user's name).
- 2072/10 now holds `OOGS` 1, `ORDR` 0, `OTMR` 0 (replaces the values of the T-114 entry; fixed,
  not settings).
- 2072/230: `gamestateinfo` `HRFL` (`TMSD` 0) or `ARFL` (`TMSD` 1) = `IRDY`; version reply. 120:
  game attribute `gamesettingsinfo` = `"<GSTK>",[],<STAF>`; version reply. 350, 240: version
  reply, nothing else written. 440: `gamestateinfo` `GMST` = `GSTA`, `PVGS` the one before;
  version reply. 150: player `presencestate` = `PRST`; `PRST` 4 while `GMST` is 8 also sets
  `GMST` 9; version reply.
- 2072/40 (`MPGT` 1 only): `MMJS`, `MMPC`, `MMSI` (settings `preview_mmjs` 0, `preview_mmpc` 0,
  `preview_mmsi` 1), `MMSL` empty. 2072/50 (open group in `GSTI`, `MBLZ` the local user,
  matchmaking value `play_type` "cpu" only): `MMRL` [17], `MPGT` 1, `ATRL` empty, `MPTH`, `MPTL`,
  `TEAM`, `XPLY` 0, `SCNR` empty.
- 30722/13: while a side is readied or `GMST` is 8 or 9 in the open group, the user is `FLGS`,
  `EDAT` empty, `USER` {`ID`, `ISPP` 1, `NAME`}; otherwise as in the T-129 entry. The login's
  notifications are unchanged.
- 2148/4114: `DVID`, `LOSS`, `OTLS`, `USER`, `WINS` (settings `rivals_info_*`: 10, 0, 0, 0) for
  the local user or a listed Squad Battles opponent's user number.
- Refused with `blaze.match_setup.refusal_error_code`: another or no open group, another user in
  50 or 150, a side or ready flag other than 0 or 1, a lacking value, 40 with another game type,
  50 with another play type, 4114 for anyone else (REQ-054).
- Not answered (default error, as in the runs of R-042): 9/28, 2188/8 `matchRegisterStart`,
  2188/9 `matchRegisterFinish`. At the quit the game sent 9/28, 2188/9, 9/28 twice, 4/22, 4/177,
  4/66 and reloaded the mode; no popup, no hang, no retry of 2188/9 in the 50 seconds before the
  close. Nothing is recorded or rewarded.
- Seen (run): 2188/8 `DIFF` 2 and `PDLN` 3 after choosing "Pro" and "3 minutes"; the CPU side
  was the chosen second opponent (4114 `USER` 2000000102). Skaters of the saved lineup on the
  user's side and of that opponent's squad on the CPU side; the CPU side scored a goal. One user.
  Both teams in the same black jersey and skater numbers 0, as in R-042; cause unknown.
- Evidence: session `20261204-232109Z-8b052b`; R-042; `GameGroupTests` (`GameStartTests.cs`),
  `AttributeTextTests`, `MatchSetupTests`.
- Last updated: 2026-12-04 (T-131)

### GameSetup, HutGameModes, CardHouse, GameReporting: the end of a CPU match (T-118)
- Status: confirmed (three runs with a throwaway server, never committed: five Squad Battles
  matches played to their end, two quit) for the requests and what our made-up replies led to.
  What EA sends is unknown. Which reply fields are required is not narrowed down.
- Direction: both
- Transport: Blaze (2188 `HutGameModes`, 2148 `CardHouse`, 28 `GameReporting`, 9 `Util`)
- Start: 9/28 (`MODE` 0), 2188/8 (reply `ID`, our match number), 2148/305 `playGame` (`STAT` 1,
  `ACID` 20 cards; empty success), 9/28 (`MODE` 2). `EVID`, `TID` are the opponent's `OPID` of
  4001 (likely meaning).
- End: 2148/406 `changePlayers` (`CARD` 20 cards, `STAT`: skater games, goals, assists,
  plus/minus, penalty minutes; goalie games, wins, seconds, goals against, shots against; the
  places partly likely; shootout goals are in none), 28/2 1 to 3 s later, 25/5; when the
  post-game screens open 2089/4, 2168/4, 4004 (`BID` = opponent's `OPID`, `UID`) and 1101
  (`GMID` = our match number, `UID`). No 305 and, when 406 and 28/2 are accepted, no 2188/9.
- 28/2 `submitOfflineGameReport`, request `SubmitGameReportRequest` (`FNSH`, `PRVT`, `RPRT`):
  **holds variable values, wire type 7**, whose form is that of the generic value (present byte,
  type id, a field with the same tag, `00`); read in the spike by a throwaway decoder, by
  `Hut.Blaze` since T-119.
  `RPRT.GAME.GAME.GAMR`: `GTIM`, `ISGO`, `OVRT`, `SHOO`, `PLEN`, `TYPE` 102, `CGRT` (`CHAL`
  opponent's `OPID` (likely), `GMDF`, `PLEN`). `...GAME.PLYR[user]`: `SCOR` own score, `OSCO`
  opponent's (equal to the end screen; a shootout counts one goal), `TSID` 0 home, 1 away,
  `CPRT` team numbers, `PCL`, `OPCL` the two squads' player database numbers. `WINS`, `LOSS`,
  `OTL` were 0 in every report. `GRID` 0: no match number.
- Replies that gave the normal post-game screens and the way back to Squad Battles: 406 empty
  success; 28/2 empty success with notification 28/114 `ResultNotification` (number: binary
  `0x76d2840`; `EROR` 0, `FNL` 1, `GHID`, `GRID` 0; without the notification not run); 4004
  `ID`, `SEAS`, `MCMP`, `MRST`, `GOAL`, `SKIL`, `MODI`, `DIFF`, `PNTS`, `PRBP`, `FNBP`, `RNKS`;
  1101 `GMID`, `COML`, `SKIL`, `FANA`, `CONS`, `TTLC`, `WONG`, `BONU`, `GMDF`, `HHIS`, `HHMO`,
  `PKID` (the coin tab adds up `COML`, `SKIL`, `FANA`).
- Refused or not answered: 406 and 28/2, the screens run, nothing is resent (also not in the
  next run), and leaving sends 2188/9 (`STAT` 3, our number, cards, `GMTM` 76800, meaning
  unknown). Not answered 28/2 holds the game 10 to 17 s. 4004 refused: popup "Unexpected
  error", main menu (seen once with 28/2 also refused; likely 4004's).
- Quit: 2188/9 only (`STAT` 3, `ID`, `GMTM` game seconds played, `PLRS`, `UID`); success or no
  answer, no popup, no resend.
- Server stopped mid-match: the game tried the redirector again (the emulator's picture had
  hung before; screens, further play and later reports unknown).
- Config number 133 (code `0x40d6fd9` to `0x40d75d7`): the "not finished" call is left out only
  for a mode outside the mask `0x40d6f44` with a game time above it; Squad Battles is inside.
- Evidence: R-040; sessions `20261204-234626Z-a891c9`, `20261205-000516Z-445a37`,
  `20261205-013922Z-f9c293`.
- Last updated: 2026-12-04 (T-118)

### CardHouse, HutGameModes, GameReporting: the server's handling of a played match (T-119)
- Status: our own behaviour, confirmed in runs with the real server (see "Runs") for a match
  lost in regulation, a quit and a game closed mid-match. A win, an overtime loss and a shootout
  have not been run against this server: the logged requests of the T-118 runs were sent again to
  the built server on a temporary data folder, where all five reports were read and recorded with
  the scores of R-040 section 1, and the players of each report's `OPCL` were those stored for
  the opponent (local check). A ranked mode has been tested only without the game.
- Direction: both
- Transport: Blaze (2188 `HutGameModes`, 2148 `CardHouse`, 28 `GameReporting`, 1
  `Authentication`)
- 2188/8: ends a match still open (below), stores a new open one for the Squad Battles opponent
  at the place `EVID`, with `GMOD`, `DIFF`, `PDLN`, `USHM`; reply `ID` our match number (from 1,
  never given twice). A mode the settings do not name (`matches.mode_kinds`) or a place without
  an opponent: refused.
- 305, 406: empty success; nothing is read.
- 28/2: reads `CHAL`, `OVRT`, `SHOO` of `RPRT.GAME.GAME.GAMR` and the one user's `SCOR`, `OSCO`
  of `PLYR`. Recorded into the open match when `CHAL` is its opponent's place and the scores
  differ: outcome win, loss, or overtime loss (`OVRT` or `SHOO` not 0), with the reward of
  `matches.rewards`. Reply: empty success and notification 28/114 (`EROR` 0, `FNL` 1, `GHID` our
  match number, `GRID` the report's). The same report bytes again, or any report while no match
  is open: the same success, nothing changes (`GHID` 0 without a known match). Another
  opponent, a level score or a missing field: refused (`matches.refusal_error_code`).
- 2188/9: empty success; if `ID` is the open match it ends without a result.
- Without a result (that way, at the next 2188/8, and for ranked ones at the next 1/10 login):
  unranked, nothing is kept; ranked, an abandoned loss with no coins.
- 4004: always a success: `ID` the request's `BID`, `SEAS` the season of the settings, `MODI`,
  `DIFF` 1.0, every other number 0, `RNKS` the tiers of the settings. Run with the zeros: the
  tab shows 0 everywhere, "Modifier" 1.00 and the bar from tier 1 to tier 2.
- 1101: always a success: `GMID` the request's; for a recorded match `COML` and `CONS` its
  reward and `TTLC` the coins now, else 0; `SKIL`, `FANA`, `WONG`, `HHIS`, `PKID` 0, `GMDF`,
  `HHMO` 1.0, `BONU` empty.
- Still the default refusal: 9/28, 25/5, 2089/4.
- Runs (agent runs, 2026-12-05): a Squad Battles match, difficulty Pro, periods of 2 minutes,
  nobody playing, ended 0 to 1 in regulation (end screen and box score: the goal in the 3rd, no
  overtime). 406, then 28/2, recorded once as a loss of 0-1 with 300 coins; 28/114 with `GHID` 1
  (small match numbers were accepted); 4004 and 1101 at the post-game screens. The coin tab
  showed "Completion" +300 and "Total coin reward" +300; "Finish game" led to the opponent screen
  and the hub with 10,300 coins, no popup; no 2188/9 followed. Result and coins were unchanged
  after a restart of game and server. A quit sent 2188/9: nothing kept. A game closed mid-match
  sent nothing about the match, then or in the next session (this confirms what R-040 section 8
  held likely, for a close of the game window); the unranked match stayed open and was dropped at
  the next 2188/8.
- Evidence: `MatchHandlerTests`; `MatchStorageTests`; R-040; sessions `20261205-213721Z-1384d6`,
  `20261205-215708Z-68dc49`, `20261205-221042Z-5007e9`.
- Last updated: 2026-12-05 (T-119)

### CardHouse: My Team, the collection and lineups (T-108)
- Status: confirmed (five runs with a throwaway server, never committed) for the requests, what
  our made-up replies led to, and a save and load round trip of the lines. What EA sends is
  unknown.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 9 `Util`, 2089 `ContentReporter`)
- Tiles of the My Team tab, today refused at their first request ("Failed to retrieve data", main
  menu): Edit lineup (707, 1022, 301), My Collection (799), Manage lineups (707, 709), Ability
  limits (5004), My Team (707, 2089/2). Strategies (707) crashes the game. Settings is the game's
  own menu and stores nothing on the server (one setting tried).
- 708 `SquadSave`, saving an edited lineup: `UID`, `SQID`, `TYPE` 0, `LNS` (75 card numbers: the
  line types 0 to 9 of 707 in order, 0 for an empty slot), `STGY` (182 integers), `MNGR`, `AUCT`,
  `AUGH`, `AUTM`, `ABTY` (not sent while empty), `NAME` empty, `NEWS`, `COPY`, `MACT` 0. Make
  active: no `LNS` or `STGY`, `SQID` of the lineup, `MACT` 1. New lineup as a copy: `SQID` 0,
  `NAME`, `NEWS`, `COPY`, `MACT` 1, no `LNS`.
- 708 reply: read as a `SquadLoadResponse`; copied into the held squad when `ACTV` is 1 (code
  `0x410c240`; run: `RTNG` 55 in it changed the hub's rating). An empty success also counts as
  saved. Any error: "Failed to retrieve data", main menu (`0x40fa6f0`).
- Next load: 707, asked each time Edit lineup opens. The copy (`0x410a9c0`) takes `LN`, `STGY`,
  `AUCT`, `AUGH`, `AUTM` among others.
- Swap, substitute and remove are local; each is followed by 1022 with the new 75 numbers. 1022
  reply accepted: `UID`, `SQID`, `AACD` 1, `APLM` 0, `CUAP` 0, `HATA` 0.
- 802 `collectionSearch` (`CAT` 1 players, 20 jersey numbers; `POS`, `STRT`, `NUMR` 12): reply
  `SRES` cards and `TOTC`; paging works. The game itself refuses a substitute who is already in
  the lineup.
- 709 reply: `ACTV`, `SQDS` of `ATV`, `RTNG`, `SQID`, `SQNM`. 710 (`SQID`, `NAME`, `UID`) and 712
  (`SQID`, `UID`): empty successes accepted, then 709. `Util` 9/20 `filterForProfanity` (`CTDT`,
  `TLST` of `DIRT` 2, `ISCR`, `UTXT`) comes before a rename and a new lineup; accepted reply:
  `CTDT` 0, `TLST` with `DIRT` 0.
- 799 (collection info): an empty success opens an empty My Collection. 5004 (`UID`): an empty
  success shows "No superstars". 700 `getAHPrice` (`CARD` list, `UID`) on selecting a card:
  refused only. 4106 `changeTeamName` (`NAME`, `ABBR`, `USER`): code only.
- Crashes: a success to 2089/2 `getUGCRestrictions` (`MODE` 1), empty or with an empty `RSTR`
  (`0x4687bdd`); the Strategies screen after 707, without `STYL` on the cards (`0x45151fc`) and
  with it (`0x4516b2a`, a missing rating).
- To keep as given because the meaning is unknown: `STGY`, `ABTY` and the audio numbers of each
  lineup.
- Unknown: the replies of 799, 700 and 2089/2 with content; discard changes, auto fill, coach and
  card items in a run; what `STGY` holds; how 2006 tutorial numbers are read back.
- Evidence: R-037; sessions `20261203-180312Z-afaa0a`, `20261203-181525Z-deb294`,
  `20261203-183847Z-c5d525`, `20261203-184639Z-6ac80d`, `20261203-185034Z-b882f7`.
- Last updated: 2026-12-03 (T-108)

### CardHouse: the squad from the stored lineups (707) (T-120)
- Status: our own behaviour. The reply for the migrated starter club is confirmed in a run to be
  the same as the earlier server's; lines with empty positions and the kept values have not been
  sent by this server to the game (R-037 saw empty positions with a throwaway server).
- Direction: server to game
- Transport: Blaze (component 2148, 707 `SquadLoad`)
- `LN`: always every line of the line types 0 to 9 (23 lines), each from its places among the 75
  positions of a saved lineup (the order of a 708 `LNS`), an empty position as 0.
- `SQID`, `ACTV`: the lineup's number and whether it is active. A request of `TYPE` 0 with `SQID`
  0 gets the active lineup, with another number that lineup; an unknown number is refused. Other
  types than 0 and 1 get the active lineup (unchanged).
- `STGY`, `ABTY`, `AUCT`, `AUGH`, `AUTM`: sent only when kept with the lineup, as they were kept.
  Nothing keeps them until a save is handled (T-121). Meaning unknown.
- `RTNG`: as T-106, now over the places of the forward lines, defense pairs and goalies; empty
  places do not count (our own rule).
- `PLRS`: every card of the club, as before.
  Correction (T-121, 2026-12-05): now only the cards the lineup's positions name, since the game
  takes every card listed there to be in the lineup (T-121 entry below).
- Run (agent run, protocol log session `20261204-204711Z-1f616a`): the saved club, migrated at
  the server's start; the two 707 replies (hub, Edit lineup) decode to the same text as those of
  the earlier server in session `20261204-203256Z-6508e7`.
- Evidence: R-037 sections 3, 4 and 6; `LineupSquadTests`.
- Last updated: 2026-12-04 (T-120)

### CardHouse: editing and saving a lineup (708, 802, 707 `PLRS`) (T-121)
- Status: confirmed (three agent runs, our server) for what the game sends and what our replies led
  to; a swap, a removal and an added player were saved and shown again after a restart of game and
  server. What EA sends is unknown. A refused save was not made from the game (tests only).
- Direction: both
- Transport: Blaze (component 2148)
- 708 `SquadSave` of an edited lineup (fields as the T-108 entry): checked, then stored in one
  transaction: `SQID` a lineup of the club, `TYPE` 0, `UID` the one user, `MNGR` 0 (the club has no
  coach cards), `LNS` 75 numbers each 0 or a card of the club, and every key of `ABTY`, if sent, a
  card of the club (`ABTY` never seen in a run). `STGY`, `ABTY`, `AUCT`, `AUGH`, `AUTM` replace the
  kept values; one not sent is dropped. Reply: the 707 reply of that lineup. Refused: error
  `blaze.card_house.lineup_refusal_error_code` (ours), nothing changed. With `NEWS`, `COPY` or
  `MACT` set (new lineup, make active): not built, the default reply.
- 707 `PLRS` (inferred from two runs): the cards the game counts as being in the lineup. With every
  card of the club listed, a removed player was refused when added again ("Substitution error", "already
  an active player in the current lineup") although no position named him, and the search results
  marked him like the others; listing only the cards the positions name, he had no mark and could
  be added. Our reply now lists those only. The logo's team number is still taken from all cards.
- "Remove from lineup" sets every position that held the card to 0 (run: six positions of one
  defenseman), not only the selected one.
- 802 `collectionSearch`, 31 fields as logged; the binary's description also names `IGCD`
  (`ignoreCardIds`, list), never seen sent. `CAT` is `AuctionType` (1 players, -1 any). `POS` (run):
  0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie, -1 any (collection search, R-037), **-2 "FWD"** (the
  forwards), **-3 "DEF"** (the defensemen). `STRT` and `NUMR` 12 page (run: 20 results as 12 and 8).
  Our reply: `SRES` the club's cards as in 707, `TOTC` all results. Applied: `CAT`, `POS`; from the
  field names only (inferred, tests only): `TEAM`, `DBID`, `RGMN`, `RGMX`, `IGCD`. Not applied:
  every other field, among them level (`LEV`), league, handedness, nation, the Ability and synergy
  filters and the sort fields; the game's filter list offers several of them, and a search with one
  set returns cards it should leave out. A `POS` of another value finds nothing.
- Filter list of a substitute search (run): the position choices depend on the place edited (a
  forward's: FWD, C, LW, RW; a left defenseman's include LD and DEF).
- 1022 is answered as T-114 built it, also with empty positions (run).
- Evidence: sessions `20261205-224040Z-ddcc32` (swap, removal, searches),
  `20261205-225232Z-4c1386` (restart; "Substitution error"; FWD and DEF), `20261205-225837Z-6171bf`
  (adding a removed player, saving) and `20261205-230621Z-625cc0` (restart after it); pictures
  `.local\agent-test\20261205-224040Z\` and the three folders after it; `LineupSaveTests`,
  `CollectionSearchTests`, `LineupSquadTests`.
- Last updated: 2026-12-05 (T-121)

### CardHouse: My Collection and its card search (799, 802, 700) (T-122)
- Status: confirmed (one agent run, our server) for what the game sends and what our replies led
  to. What EA sends is unknown; the reply fields of 799 and 700 are not described in the binary.
- Direction: both
- Transport: Blaze (component 2148)
- 799 `getCollectionInfo` (`UID`, `CAID`, `FID`, `FLTR`, `PAGE`, `STOK` 0), opening My Collection:
  empty success; the screen opens with nothing listed and offers Search and Manage inbox.
- 802 `collectionSearch`, the collection's search (same request and reply as the T-121 entry):
  the 20 cards of the club shown as "20 ITEMS", pages of 12 and 8 (`STRT` 0 and 12, `NUMR` 12).
  `TOTC` 0 with an empty `SRES` shows "NO RESULTS FOUND", "0 ITEMS" (run: item type "Team
  Information", `CAT` 3).
- 700 `getAHPrice` (`CARD` list of one card definition number, `UID`), selecting a card in the
  results: empty success; the card's menu opens, holding only "Player info" for our cards (not
  pressed). 777 follows, answered as before.
- Filter list for item type Players, top to bottom (run): Item Type, Collection Type, Synergy
  Style, Zone Ability, Superstar Ability, Position, League, Team (greyed while League is "Any"),
  Handedness, Country, Level, OVR Rating, Trade Eligibility, Loan Type. No sort choice was seen in
  it; `SOOP` -1 and `SOOR` 1 in every search seen.
- The League filter's list held only "Any" (cause unknown), so neither a league nor a team could
  be chosen in the game.
- Filter choice and what the game sent (run): OVR Rating 78 to 78: `RGMN` 78, `RGMX` 78. Position
  "DEF": `POS` -3; "C": `POS` 0. Handedness "Right": `HAND` 1. Level "Bronze": `LEV` 1. Country
  "Austria": `NAT` 78. Trade Eligibility "Non-Tradeable": `FCFP` 1.
- Applied and seen in a run: `CAT`, `POS`, `RGMN`, `RGMX` (6 cards rated 78, 6 defensemen,
  4 centers), paging. Applied from the field names only (tests only): `TEAM`, `DBID`, `IGCD`.
- Not applied: `LEAG` (the catalog has a league number per team, but that the game's number is that
  one is not established), `LEV` (which card value makes a level is unknown), `HAND` and `NAT` (the
  catalog holds neither), `FCFP`, `LOAN`, `SYID`, `ZBTY`, `ABTY` (what our cards count as is
  unknown), the Collection Type choice (field not identified), `SOOP`, `SOOR` and every other
  field. A search with only these set returns cards it should leave out (run: handedness, country,
  level and trade eligibility set together still found all 20).
- Evidence: session `20261205-232554Z-0e95e6`, pictures `.local\agent-test\20261205-232555Z\`;
  R-037, R-038; `CollectionSearchTests`.
- Last updated: 2026-12-05 (T-122)

### CardHouse and Util: managing lineups (709, 708, 710, 712, 9/20, 5004) (T-123)
- Status: confirmed (two agent runs, our server) for what the game sends and what our replies led
  to. What EA sends is unknown.
- Direction: both
- Transport: Blaze (component 2148; 9 `Util`)
- 709 `SquadList` (`UID`), opening Manage lineups and after a rename, delete or make active: reply
  `ACTV` (the active squad's number) and `SQDS`, one item per lineup in number order with `ATV`,
  `RTNG` (as in 707), `SQID`, `SQNM`. The screen shows the names and ratings and ticks the active
  one; the Manage lineups tile names the active lineup.
- 708, new lineup (`SQID` 0, `NEWS` 1, `MACT` 1, `NAME`; no `LNS`, `STGY` or `ABTY`): "Copy from
  active lineup" sends `COPY` 1; "Create new lineup" on the same screen sends `COPY` 0 (run; R-037
  had not run it). Our reply is the new lineup's squad (`ACTV` 1); the game then sends 1022 with its
  75 numbers and 301 and opens Edit lineup. A lineup with every position empty (reply with an empty
  `PLRS`, `RTNG` 0) opened without an error; the team bar showed "OVR: 0".
- 708, make active (`SQID`, `MACT` 1, `NEWS`, `COPY` 0, `NAME` empty, no `LNS`): reply the squad of
  that lineup; 707 with its `SQID` and 709 follow. The team bar's rating is the new one's.
- `Util` 9/20 `filterForProfanity` (`CTDT` 0, `TLST` of `DIRT` 2, `ISCR` 0, `UTXT`), before a rename
  and before a new lineup: our reply is the request's `CTDT` and `TLST` with `DIRT` 0 in each item;
  the game goes on with its own text.
- 710 `SquadRename` (`NAME`, `SQID`, `UID`) and 712 `SquadDelete` (`SQID`, `UID`): empty successes;
  709 follows. The active lineup offers only "Rename lineup" (run); the others also "Make active
  lineup" and "Delete lineup", delete behind an "are you sure" popup.
- 5004 `GetSuperstars` (`UID`), Ability limits: empty success; the popup "No superstars" (edit lines
  / go back), also with our cards, which hold no Abilities.
- The name field: the game's screen script sets 5 to 15 characters for a rename (script, not run
  beyond 5). The migrated club's lineup is named "Main".
- Manage lineups opens a popup instead of the new lineup screen when the list is not shorter than a
  `MaxSquads` the game holds (script); the 709 handler of the game fills it from a value of its own,
  not from a field of 709 as far as read (`0x40729ba`). Where that value comes from and what it is:
  unknown (a third lineup was created in the run).
- Our rules: one transaction per change. A new lineup is a copy of the active one with its kept
  values, or empty; made active if `MACT`. Refused with the error of
  `blaze.card_house.lineup_refusal_error_code`: another user, an unknown lineup, deleting the active
  one, an empty or blank name, a new lineup naming a squad number, `COPY` without `NEWS`, `MACT`
  together with `LNS`, a coach card, or lines that REQ-013 refuses. A refusal cannot be provoked
  from the game's screens (tests only).
- The own squad asked without a number (707, `TYPE` 0, `SQID` 0: the hub, Edit lineup after a start,
  and a match's setup in R-039 and the T-131 runs) is the active lineup's.
- Unknown: a match with the active lineup incomplete or empty (not run); `NEWS` with `LNS`.
- Evidence: sessions `20261205-235510Z-826dcb`, `20261206-000606Z-88d04b`, pictures
  `.local\agent-test\20261205-235510Z\`, `20261206-000607Z\`; R-037; `ManageLineupsTests`.
- Last updated: 2026-12-05 (T-123)

### CardHouse: Strategies, detailed card ratings and the My Team tile (T-124)
- Status: confirmed (code; one run with a throwaway server, never committed) as marked below. What
  EA sends is unknown.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2089 `ContentReporter`)
- `CardData` `ATRT` (`attributeRatings`, list of bytes): the detailed ratings, named by place:
  27 for a skater, 23 for a goalie (card type 5), order in R-041 section 2 (code `0x401c1a0`,
  `0x401e5b0`; run: player info showed the values sent). The Strategies screen crashes without it
  (`0x4516b2a`) and without `STYL` (`0x45151fc`, likely).
- With both, Strategies opens after 707 alone (run). Whether a match uses `ATRT`: unknown.
- `STGY`: 182 integers, the place is the strategy number (code `0x40749c0`, `0x40f4680`). Seen: 75
  starting line (from 0); 12 offense line 1 Carry/Dump; 8 and 14 its Offensive Strategy and
  Cycle/Shoot (which is which unknown); 127, 141, 156, 171 the Finisher of the four power play
  lines (likely). All zeros makes the screen refuse to be left ("Duplicated roles"). Other
  numbers: unknown.
- A change of strategies is saved by the full 708 on leaving the screen; the next 707's `STGY` is
  shown again (run, real save code).
- 2089/2 `getUGCRestrictions` (`MODE` 1): reply `RSTR`, a list of `UGCRestriction` (`LOCK`, `RCNT`,
  `REST`, `TYPE`). HUT reads entry 0 without checking (`0x4687bdd`): one entry of zeros opens the
  My Team screen (run). `LOCK`, `REST`: "team name locked" and "reset" (code); effect unknown.
- My Team screen: Player Stats (no new request), Audio Settings (goal horn: 708 with `AUCT` -1,
  `AUGH` 22, `AUTM` 0; run), Delete team (CardHouse 108 `resetUser`, `0x411b0d9`; code, not
  pressed). 2089/2 is asked again on return from a page.
- Unknown: `STYL` numbering; most strategy values; 108's fields; 2089/2 with a lock or reset.
- Evidence: R-041; session `20261206-002309Z-b47f53`.
- Last updated: 2026-12-05 (T-124)

### CardHouse and ContentReporter: the detailed ratings, the player type and the My Team tile in our server (T-133)
- Status: confirmed (agent run with the real server, 2026-12-06, protocol log `20261206-135536Z-a7bcc8`).
  The format is R-041's; nothing new about the wire was learned.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2089 `ContentReporter`)
- Every `CardData` the server sends carries `ATRT` and `STYL`: the squad (707, ours and an opponent's),
  the collection and substitute search (802 `SRES`), the starter pack and an opened pack (401 `CDAT`)
  and the item inbox (414 `CDAT`). All of them are made by one function, so no reply lacks them.
- `ATRT`: 27 bytes for a skater and 23 for a goalie (position 5), the catalog attributes in the order
  of R-041 section 2, each 0 to 99. A place the catalog has no value for is sent as 0 so that the list
  keeps its length; R-041 does not say what the game does with a 0. In the real catalog every player
  has every place (checked: 8109 skaters, 958 goalies). The places the game does not show (Fighting,
  Potential, Consistency, PaddleDown, PuckPlayFrequency) are sent too.
- `STYL`: one integer, the same on every card, from `blaze.card_house.player_type` (1). A placeholder by
  the owner's decision of 2026-12-05: the real type of each player is not in the catalog and its
  numbering is not read. R-041 shows only that 1 reads "DFD" on a skater and "HYB" on a goalie; the run
  showed "DFD" on skaters (goalie not looked at in this run).
- 2089/2 `getUGCRestrictions`: reply `RSTR`, one message with `LOCK`, `RCNT`, `REST`, `TYPE` all 0
  (R-041 section 5). Other ContentReporter requests (2089/3, 2089/4) still get the default refusal.
- Run: Strategies and the My Team tile open without a crash; Player Stats shows `C/DFD/LH` on the card;
  the player info page of one skater (reached from Edit lineup with R3) showed 24 values, each equal
  to the catalog's `c_*` value of that player. A Squad Battles match started and the clock ran.
- Not reached in this run: R3 "Player info" on the Player Stats screen (the footer did not offer it,
  unlike in the T-124 run; cause unknown), a goalie's info page, the opponent squad with `ATRT` in the
  game (tests only).
- Evidence: `tests\Hut.Server.Tests\DetailedCardTests.cs`; progress.md T-133.
- Last updated: 2026-12-06 (T-133)

### CardHouse: default strategy values, the strategy list check and the name order (T-134)
- Status: confirmed (agent runs with the real server, 2026-12-06, protocol logs `20261206-141956Z-2d8169`,
  `20261206-142601Z-00cf52` (after a restart of game and server), `20261206-143018Z-268904`). Details: R-041,
  notes of 2026-12-06.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 707 and 708)
- 707 reply `STGY`: the lineup's kept list as received; for a lineup that never saved one, 182 integers from
  `blaze.card_house.default_strategies` (placeholder of our own: entries 127 and 141 are 1, 156 and 171 are 2,
  all others 0). With it the Strategies screen is left without "Duplicated roles".
- 708 save: `STGY` must be a list of 182 integers, else the lineup refusal error and nothing is stored (also for
  a save asking for a new lineup). The game's own saves hold 182 (strategies or horn changes), `LNS` 75, and the
  three audio numbers as integers; `ABTY` was not sent.
- Restart: a changed starting line, a Carry/Dump value and the goal horn were still there after a restart of
  game and server (run).
- `CardData` `STRD`: entry 0 first name, entry 1 last name (corrects T-103 and R-029; the Strategies and Player
  Stats lists showed reversed names with the other order).
- Unknown: the meaning of the other strategy entries; whether the game has defaults of its own (it sent no
  default itself: all 0 when the server sent none).
- Evidence: `tests\Hut.Server.Tests\LineupSaveTests.cs`, `tests\Hut.Core.Tests\Config\LineupConfigTests.cs`.
- Last updated: 2026-12-06 (T-134)

### CardHouse and FirstPartyCommerce: the store, packs and quick sell (T-109)
- Status: confirmed (two runs with a throwaway server, never committed) for the requests and
  what our made-up replies led to. What EA sends is unknown. No real-money path was followed.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2067 `FirstPartyCommerce`)
- Today: the Store tile ends in "Failed to retrieve data" at 808.
- Open the store: 301, 808 `storeGetPackTypes` (`GPID` 0, `LANG` 0, `ST` 0, `UID`), then
  **2067/17 `GetConsumables`** (no fields). Replies accepted: 808 `CRED`, `PREC` 0, `PTPS`,
  `SVTM`, `TOTL`; 2067/17 `CONS` empty list and `GATE` 0.
- `PTPS` entries (`StorePackTypeData`): `FOLD` chooses the list (1 essentials, 2 special,
  3 unopened, 4 NHL points; `0x90a1f40`), `ID`, `NAME`, `DSCR`, `ARTS`, `CCST` coin price,
  `NMTL` item count, `STRT`/`END` 0 and `GQTY`/`USQU`/`USQR` -1 for no limit. With `DIME` 0 and
  `PREC` 0 only the coin button shows.
- Buy: 412 `purchasePack` (`PID`, `CURC` 1 coin, `AMOU` 0, `DID` 0, `SSSC` empty, `TRID` 0,
  `UID`). Reply `CRED`, `ENT`, `NUPK`, `PID`, `PKQT` -1, `PREC` 0, `SRVT`. The game does not
  check the price against the coins.
- Open: 401 `createPack` at once, with `ENT`, `PTYP` = pack id, `CLNT` 0, `DCID` 0, `FVTM` -1.
  Reply `CDAT`, `CRED`, `ENT`, `NUM`, `NUPK`, `PKQT`, `SRVT`; three cards shown. `DUPL`
  (`CACT`, `CID`, `DBID`, `DCID`) marks a duplicate.
- Unopened packs: 413 (`PAGE`, `LANG`, `UID`); reply `CPGE`, `PAGE`, `TOTL`, `UNOP` (pack entries
  with `ENT`, `FOLD` 3). `NUPK` in the 301 reply is the count after entering again; `NMUA` there
  is the inbox count (likely).
- Item inbox: 414 `getCards` (`DECK` 6, `EXFR` 0, `PAGE`, `UID`); reply `CDAT`, `CPGE`, `PAGE`,
  `TOTL`.
- Selecting a card: 700 `getAHPrice`; an empty success opens the card's menu. Send to
  collection: 307 `moveCards` (`LIST` of `CID`, `CSTT` 1, `DPOS` 1, `DTYP` 7, `FID` 0, `MKA` 0,
  `SRTP` 0; `FFTP`, `FID`, `UID`), empty success accepted.
- Quick sell: 403 `discardCard` (`CID` list, `CRED` 0, `UID`). Reply `CID` removed, `CRED` new
  coin total, `NMUA` (`0x41008d0`). The value shown is the card's `PRIC` (`discardPrice`).
- Errors: 412 with 329828 (`CardHouse` 5) "Insufficient coin balance"; 412 with 1 "Transaction
  incomplete"; both stay in the store. 403 with 198756 (`CardHouse` 3) "Cannot quick sell an
  active team item". 403, 401, 808, 2067/17 or 700 with 1: "Failed to retrieve data", main menu;
  a bought pack whose 401 failed stays openable through 413.
- Real money: the money button needs a console store product for the pack's `DIME`
  (`0x40672d5`); the points button needs `PREC`; the checkout path needs `CardPackDimeId`
  (`0x40e1dcc`); the points list takes `FOLD` 4 only. 1102, 2067/6 and 2067/16 were not asked.
  "Purchase NHL Points" was not selected (what it does with an empty list: script only).
- Our answer: since T-126 the store (entry "the store in our server"); 414 and 403 are T-127's.
- Unknown: the content of 700 and what EA sends anywhere; the points screen in a run; choice
  packs (402, 404) in a run; trade pile; `GATE`; the sender of 2067/17.
- Evidence: R-038; sessions `20261203-212007Z-fa407a`, `20261203-213921Z-af4904`.
- Last updated: 2026-12-03 (T-109)

### Online settings GROUP_NAME, PROJECT_ID_HUT and CARD_PACKS (T-089)
- Status: confirmed (code) for the reader and the requests; likely for the moment (sign-in);
  unknown for EA's values. Coin packs do not need them (confirmed, runs of T-109).
- Direction: server to game (`preAuth` configuration, section `BlazeSDK`)
- Reader: `NucleusInterface::ParseNucleusEntitlementInfo` `0x8b15c10`, once per start of the
  game, called by the commerce manager as an observer of `PlatformConnectionMonitor`
  (likely the Blaze sign-in). Not run on receipt of `preAuth` (confirmed, run).
- Form: `GROUP_NAME` text, `PROJECT_ID_HUT` text, `CARD_PACKS` `tag|productId` pairs
  separated by `,`. Missing: empty texts, empty list.
- Use: only `Authentication` (1) 39 `grantEntitlement2` (`0x8b14330`; `PRID`, `PJID`, `GNAM`,
  `TAG`, `PERS`, `ISSE` 1, `STAT` 1, `TYPE` 6) and 35 `decrementUseCount` (`0x8b14a40`; `PRID`,
  `PJID`, `GNAM`, `ETAG`, `DEUC`). The grant comes from the console store library for a console
  store product (likely). Neither request was seen in any run.
- Not related: 808 `GPID` is the constant 0 (`0x41056d4`).
- Our answer: the names are not sent; 35 and 39 stay unanswered (REQ-114).
- Unknown: the object after a sign-in in a run; the caller of 35; replies to 35 and 39.
- Evidence: R-033; sessions `20261203-220811Z-384b81`, `20261203-221652Z-090dfe`.
- Last updated: 2026-12-03 (T-089)

### CardHouse: userGenTransfer (109)
- Status: confirmed for the request and what follows a refusal (run); the success reply
  is unknown.
- Direction: game to server
- Transport: Blaze (component 2148). Seen only after the entry was answered with
  5769316.
- Layout (request): `TRAC` integer, `UID` integer (our user number). `TRAC` 1 was sent
  on "confirm" and "retry" of the transfer, 0 on both ways of skipping it (meaning
  inferred from that). "Transfer later" sends no 109.
- Behavior (seen, refused with error 1): after "skip" from the welcome screen's "Create
  new HUT team" popup the game goes on to the name screen; after "transfer" or "skip"
  from the transfer pages it shows "transfer has failed" (retry, cancel), and cancel
  returns to the main menu.
- Evidence: R-016; session `20261201-012712Z-4eaf14` (connection 6, messages 53, 84,
  88 and 130).
- Last updated: 2026-11-30 (T-040)

### Keep-alive
- Status: confirmed (seen on a connection).
- Behavior: after 15 s without traffic the game sends kind 4, component 0, command 0, no
  body; answered with kind 5 and the same message number, the connection stays open.
- Evidence: R-012 section 1; R-014.
- Last updated: 2026-11-29 (T-052)

## 7. HUT

### Transport for HUT data
- Status: confirmed in the binary, not yet seen on a connection: HUT actions are Blaze
  commands of CardHouse (80 read), HutGameModes (15) and Objectives (2). The `ut/hut/...`
  strings are labels for EA's usage analytics, not web paths. Unknown: whether pictures
  or other content named by path are downloaded over the web.
- Evidence: R-008 section 1.
- Last updated: 2026-11-29 (T-035)

### Squad Battles requests
- Status: confirmed (commands and message layouts from the binary; which type a command
  uses is inferred from the name).
- Identifiers: CardHouse 4000 `getSquadBattlesSeasonsState`, 4001
  `getSquadBattlesUserState`, 4002 `refreshSquadBattlesOpponents`, 4003
  `replaySquadBattlesOpponent`, 4004 `getSquadBattlesMatchInfo`, 4005
  `getSquadBattlesRanks`.
- Layout: R-008 section 2. The user-state reply lists opponents; an opponent
  (`SquadBattlesOpponent`) holds ids, name, logo, strength, difficulty and result, and
  no players.
- Evidence: R-007; R-008.
- Last updated: 2026-11-29 (T-035)

### Opponent lineup
- Status: confirmed (code): choosing a Squad Battles opponent sends CardHouse 707
  `SquadLoad` with the opponent's user ID, squad ID and squad type `SQUAD_BATTLES` (1).
  Inferred: the reply is `SquadLoadResponse` (players, lines, team name, logo, jerseys).
  The Squad Battles screen script sends the opponent's `PoolId` as the squad ID
  (confirmed in script, R-010). Unknown: which card values a match accepts.
- Direction: game to server
- Transport: Blaze (CardHouse 2148, 707)
- Layout: request `userId`, `squadId`, `type` positions confirmed in code; all fields
  from the binary's description.
- Evidence: R-008 section 3; R-010; binary `0x410de10`, `0x4093db0`.
- Last updated: 2026-11-29 (T-070)

### Match registration and result
- Our answer since T-119: see "the server's handling of a played match".
- Seen in runs since T-118 (see that entry): the score comes in 28/2 `submitOfflineGameReport`;
  2188/9 is not sent for a finished match whose end reports were accepted.
- Status: confirmed (commands and when the client code sends them); request types
  inferred from names.
- Direction: game to server
- Transport: Blaze
- Behavior: start: HutGameModes 8 `matchRegisterStart`, then CardHouse 305 `playGame`
  (state STARTING; not for short-session, friend or private modes). End: HutGameModes 9
  `matchRegisterFinish`, CardHouse 406 `changePlayers`; then CardHouse 1101
  `getGameRewards` and, for Squad Battles, 4004.
- Layout: R-008 section 4. The start request has no opponent field; the finish request
  has state, time and players, and no score field. Unknown: whether a GameReporting
  offline report is also sent, and which message gives the score.
- Evidence: R-008 section 4.
- Last updated: 2026-11-29 (T-035)

### HutGameModes
- Status: confirmed (command numbers and layouts from the binary): 8, 9 match
  registration; 100 to 114 short sessions ("SS": season, draft, lineup, post-match).
  Enumerations `GameMode` and `GameDifficulty` in R-008.
- Meaning: inferred from names. Whether the server can set CPU difficulty is unknown.
- Evidence: R-008 sections 5 and 7.
- Last updated: 2026-11-29 (T-035)

### Game setup configuration
- Status: confirmed (layout from the binary; the program reads these fields). Command
  number matched by name.
- Direction: reply, server to game
- Transport: Blaze, GameSetup 2072, command 10 `getOnlineGameSetupConfig` (request
  `gameSetupMode`; inferred values: Squad Battles 64, Rivals 67, Rivals 3-on-3 81)
- Layout: `OnlineGameSetupConfig` (59 fields); `onlineGameTypeConfigMap` maps
  `GameType` (MATCHMAKING 0, PLAY_CPU 1, PLAY_FRIENDS 2) to per-type limits. The setup
  screen offers the types listed there.
- Unknown: which fields are required; valid values.
- Evidence: R-010 steps 5 and 7.
- Last updated: 2026-11-29 (T-070)

### Matchmaking game type and offline start
- Status: confirmed (code and layout); command number matched by name. Not seen on a
  connection.
- Direction: reply, server to game
- Transport: Blaze, GameSetup 2072, command 50 `getMatchmakingGameType`
- Layout: `GetMatchmakingGameTypeResponse`: `gameSetupGameType`, `clientRequests`,
  `attributes`, `teamId` and four more. `clientRequests` value PLAY_LOCAL_GAME 17 makes
  the program use the attributes (`NHL_SkillLevel`, `NHL_PeriodLength`, ...) as solo
  settings and start an offline game, with no matchmaking after it. SET_CPU_GAMETYPE 16
  switches the setup to play against the CPU.
- Evidence: R-010 steps 9 and 10; binary `0x45b2280`.
- Last updated: 2026-11-29 (T-070)

### Teams in game setup
- Status: confirmed (layout; the program loads the squad of a custom team ID).
  Inferred: a team changed by the server is accepted.
- Direction: both (inferred: command 100 `setTeamInfo` from the game; setup data from
  the server)
- Transport: Blaze, GameSetup 2072
- Layout: `TeamInfo` includes `teamId`, `customTeamId` (user ID), `customTeamContext`
  (NONE 0, OWNER 1, COOP 2, OPPONENT 3).
- Since T-116 (run): the server's copy is the game attribute `teaminfo_<side>`, and a change of it
  is taken over (entry "the game group and the setup screen").
- Evidence: R-010 sections 1 and 2.
- Last updated: 2026-11-29 (T-070)

### Rivals match settings
- Status: confirmed (code reads it); effect in play inferred.
- Behavior: for Rivals, the match settings come from `gameSettings`
  (`HutGameModes::GameSettings`, with `skillLevel` and `periodLength`) in the reply to
  CardHouse 4103 `getRivalsUserState`. The Rivals play action names no opponent.
- Evidence: R-010 steps 1 to 3; binary `0x40d3090`.
- Last updated: 2026-11-29 (T-070)

### CardHouse and FirstPartyCommerce: the store in our server (T-126)
- Status: confirmed (three runs with the real server) for what follows. What EA sends is unknown.
  No real-money path was followed; "Purchase NHL Points" was never selected or pressed.
- Direction: both
- Transport: Blaze (2148 `CardHouse` 808, 412, 401, 413, 307, 301; 2067 `FirstPartyCommerce` 17)
- 808: `CRED`, `PREC` 0, `PTPS`, `SVTM`, `TOTL`. An entry holds `ANIM`, `ARTS`, `AVL` 1, `BOND`,
  `CCST`, `DCEX`, `DIME` 0, `DSCR`, `END` 0, `ENT`, `FOLD` 1 or 2, `GQTY` -1, `ID`, `LEVL` 3,
  `NAME`, `NCRD` 0, `NHLP` 0, `NMRR` 0, `NMTL`, `NRND` 0, `NSEL` 0, `ODDS` empty, `ODTM` 0,
  `PREC` 0, `RWD` 0, `STRT` 0, `STTE` 0, `UOPD` 0, `USQR` -1, `USQU` -1. Shown: the two lists
  "Special packs" and "Essentials", each pack with one coin price, "n Items", "No time limit",
  "No quantity limit"; `NAME` and, on the unopened pack, `DSCR`. `NMRR` 0 was accepted.
- 2067/17: `CONS` empty, `GATE` 0.
- 412 (`PID`, `CURC` 1, `AMOU` 0, `DID` 0, `SSSC` empty, `TRID` 0, `UID`): `CRED`, `ENT`, `NUPK`,
  `PID`, `PKQT` -1, `PREC` 0, `SRVT`. Refused: too few coins 329828 ("Insufficient coin balance",
  back to the store); a `CURC` other than 1, a `DID` other than 0, an unknown pack or another
  user: our `refusal_error_code` (not run; R-038 section 6 shows what 1 does).
- 401 with a ticket (`ENT` above 0; `PTYP` pack, `CLNT` 0, `DCID` 0, `FVTM` -1, `UID`): `CDAT`
  (cards as in 707 with `STAT`, plus `PRIC`), `CRED`, `ENT`, `NUM`, `NUPK`, `PKQT` -1, `SRVT`.
  Three and five cards were revealed ("reveal all" on square). `DUPL` is not sent: a card of a
  player the club already has carries no mark. 401 with `ENT` 0 stays the starter pack (R-029).
  Refused (opening switched off, run): "Failed to retrieve data", main menu; the pack stays.
- 413 (`PAGE` 0, `LANG`, `UID`): `CPGE`, `PAGE` 20, `TOTL`, `UNOP` (entries with `ENT`, `FOLD` 3).
  All packs are sent for page 0 and none for another; paging was not seen.
- 307 with `DTYP` 7: empty success, the card leaves the opening screen. The opening screen has no
  way back (its script, `storeopennow.lua`, switches the back action off and leaves the screen
  when its list is empty; the runs showed no back button): every card has to be dealt with, so
  307 to the collection is answered already. After the last card the game asked 301, 808 and
  2067/17 and showed the store (after a purchase), or asked 413 and said "You have no unopened
  packs" (opened from there). Any other `DTYP` is refused.
- 301: `NMUA` (inbox cards) and `NUPK` (unopened packs) added. After a restart `NUPK` 1 showed
  as 1 on the Store tab and the Unopened packs tile. `NMUA` above 0 was not seen on screen.
- The card menu on the opening screen shows "Quick sell" with the card's `PRIC` (50, 100, 300 and
  1,000 seen, our configured values).
- Not answered yet (T-127): 414, 403. "Auction item", "Quick sell" and "Send to trade pile" were
  not chosen in these runs.
- Evidence: sessions `20261206-012010Z-6b1cd2`, `20261206-013017Z-2ae75d`,
  `20261206-013419Z-40e09f`.
- Last updated: 2026-12-05 (T-126)

### CardHouse: the item inbox, quick sell and the refusals of the auction (T-127)
- Status: confirmed (two runs with the real server). What EA sends is unknown. "Purchase NHL Points"
  was never selected or pressed.
- Direction: both
- Transport: Blaze (2148 `CardHouse` 414, 403, 307, 700, 707, 802, 401)
- 414 (`DECK` 6, `EXFR` 0, `PAGE` 0, `UID`): `CDAT` (the cards of the item inbox: revealed, not yet sent
  to the collection, with `PRIC`), `CPGE` (the page), `PAGE` 20, `TOTL`. All cards come on page 0 and
  none on another page (paging was not seen). Another `DECK`, a request without one or another user:
  refused with our `refusal_error_code`. The game asks 414 again after every card action in the inbox.
  Empty: the game shows "Inbox empty" and an OK. After a restart the inbox listed the cards left in it.
- 403 (`CID` list of card numbers, `CRED` 0, `UID`): `CID` (the cards removed), `CRED` (the new coin
  total), `NMUA` (cards left in the inbox). The game's coins went from 8,000 to 8,050 for a card whose
  menu said 50, and 8,050 to 8,150 for one that said 100. The game sends no price; the server credits the
  configured value of the card's rating band (the same one it sent as `PRIC`). All or none, in one
  transaction with the coins. A card of any lineup: error 198756 (setting `active_card_error_code`, game's
  own number "Cannot quick sell an active team item", R-038 section 6; the game does not offer it, so
  this was tested without the game only). An unknown card, a card in an unopened pack, an empty list or
  another user: `refusal_error_code`.
- `PRIC` (the quick-sell value) is now on every card of 707 (own squad), 802, 401 (the starter pack
  too), 414 and the opening. The inbox card menu showed the value from 414 (100 for an 82).
- 700: an empty success (unchanged, T-122). A card of the active lineup in My Collection offers only
  "Player info" (seen again).
- 802 lists the collection only. A card in the item inbox is not in My Collection until sent (the
  collection showed 23 items: the 20 starter cards and the three sent cards). The lineup save still
  accepts any card the club owns, an inbox card included (owner decision 4, 2026-12-03); the game offers
  only cards the search lists, so it does not send one.
- 307: only `DTYP` 7 (collection) is served, also from the inbox (the inbox's "Send to collection" sent the
  same message, then 414). Auction: "Auction item" shows the game's popup "Auction House disabled" (text
  "temporarily disabled") with an OK that returns to the card row, on the opening screen; the same popup
  came for "Send to trade pile", and the game sent no request for either (the message is the game's own
  from 777 `DISA`, T-101). Nothing changed in the club.
- Evidence: sessions `20261206-132347Z-45cb78` (buy, auction, trade pile, send, quick sell, game closed
  with two cards on the opening screen) and `20261206-133120Z-184c4a` (restart: the inbox tile showed 2,
  quick sell and send from the inbox, My Collection).
- Last updated: 2026-12-06 (T-127)

### CardHouse: jerseys and skater numbers (T-132)
- Source: R-043. Squad reply (707, `SquadLoadResponse`): `JERH` home jersey team, `JEHA` home jersey
  number within that team, `JERA` away team, `JEAA` away jersey number. Card (`CardData`): `JERS` jersey
  number, `JERO` original jersey number. All numbers.
- Behavior (seen): not sent, all read 0 and both sides wear team 0's first jersey, skater numbers 0.
  Sent: the home side wears `JERH`/`JEHA` of its own squad and the away side `JERA`/`JEAA`; the two
  pairs may name different teams. Squad `TMID` not needed. The group's team-info attribute (`TMID`,
  `HJID`, `AJID`) changed to other values had no effect. `JERS` alone and `JERO` alone each showed
  numbers on the ice and in the pause menu.
- Inferred: the jersey number within a team is the row (`jerseyindex`) of the roster's stock jersey
  table (fits five pictures; `variant` not excluded). The roster's player table has a number
  (`jersey`, 1 to 99) for every player; in `catalog.db` since T-136 (format version 2, with the
  stock jerseys), not sent to the game yet (T-137).
- Unknown: `JERS` against `JERO` when both are sent; equal numbers in a team; team numbers above 530.
- Colours: the picture's wrong colours of 2026-12-03 on were the game's accessibility option "Color
  blindness" (Tritanopia), saved in the game profile; not a server field (R-043 section 5).
- Evidence: sessions `20261206-145611Z-e243e1`, `20261206-151005Z-2047f3`, `20261206-152214Z-12c7da`.
- Last updated: 2026-12-06 (T-132)

### CardHouse: jerseys and numbers as our server sends them (T-137)
- Sent: every squad (707, own and opponent) carries `JERH`, `JEHA`, `JERA`, `JEAA`; every card carries
  `JERS` and `JERO` with the same value, the catalog's jersey number (0 where there is none).
- Our rule (our own choice, not EA's): home is the team's default dark stock jersey, away its default
  light one, `JEHA`/`JEAA` being the catalog's `jersey_index` (the lowest where there are several). The
  club's team is `blaze.card_house.jerseys.club_team`, an opponent's is its logo's team. A team without
  both (21 of 531) takes `fallback_team`'s pair. So no side's home jersey is any side's away jersey.
- Behavior (seen, one run): the My Team tile showed the club's dark home and light away jersey. In a
  Squad Battles match we were away in the light jersey and the opponent home in the dark jersey of its
  logo's team, on the setup screen and on the ice; the skater numbers seen (ours and the opponent's,
  and our goalie's) were the catalog's.
- Likely: `JEHA`/`JEAA` are `jersey_index`: the club's team has no jersey with the `variant` values 15
  or 16 that were sent, and the current default design showed.
- Unknown: what a number the team has no jersey for does (none was sent); the club at home was not seen.
- Evidence: session `20261207-171444Z-8277cf`; R-043 (note of 2026-12-07).
- Last updated: 2026-12-07 (T-137)

### CardHouse: a match with an incomplete lineup (T-135)

- Behavior (seen): the game checks the lineup itself when "advance" is pressed on a match's lineup
  screen. An empty even-strength place (12 forwards, 6 defensemen, 2 goalies) stops it with "Your
  lineup requires attention", naming the places; no request is sent. An empty lineup (707 with an
  empty `PLRS`, 1022 with 75 zeros) names all 20, without a crash.
- Behavior (seen, one match): with every special-team place empty (power play, penalty kill,
  shootout, extra attackers, overtime) the match starts, runs through overtime and a shootout and
  reports as usual (406, 28/2 with 20 numbers in `PCL`, 4004, 1101).
- Unknown: a penalty with empty power play or penalty kill units (none was called); the "Auto fill"
  request (`HutGameModes` 112) was not sent in any run.
- Our server: no change; it records such a match as any other.
- Evidence: sessions `20261207-173538Z-dce6f8`, `20261207-181219Z-e1cd95`; R-044.
- Last updated: 2026-12-07 (T-135)

### CardHouse: faceoff positions in the strategy values (T-138)

- Likely (code; no run): `STGY` entry n is the nth strategy of the list the binary writes at
  `0x377e680`. Penalty kill and power play lines have one entry per position for the faceoff:
  3 man penalty kill 77-79, 83-85, 89-91 (C, LD, RD); penalty kill 95-98, 102-105, 109-112
  (C, LD, LW, RD); 4 man power play 122-125, 136-139 (LW, C, LD, RD); power play 150-154, 165-169
  (LW, C, RW, LD, RD). The value is a card's place within the line, from 0 (the game's own roster
  teams never give two positions one number).
- Correction of the T-124 entry: 127 and 141 are the Finisher of the 4 man power play lines, 156
  and 171 of the power play lines.
- Seen (log): the match's strategy list (`GameSetup` 2072/400) holds the nonzero values of a side's
  `STGY`.
- Our server (replaces the T-134 values where they differ): the default set gives each position its
  own card; a kept set goes back as kept except that a line whose position entries are all 0 is
  sent with the defaults (not rewritten in storage); opponent squads now carry `STGY`.
- Unknown: whether this is what stacked two skaters at the penalty kill faceoff (not run); what the
  faceoff formation entries mean (sent 0).
- Evidence: R-045; session `20261207-184228Z-99d116`.
- Last updated: 2026-12-07 (T-138)

### GameSetup: the strategies of a side, and a correction of the faceoff numbers (T-138, 2026-12-07)

- Correction of the entry above: the faceoff position numbers of the power play lines were wrong.
  From the game's strategy tables (`gamemodes/strategies_csv/`), C, LD, winger or LW, RD, RW:
  4 man power play 119-122 and 133-136; power play 147-151 and 162-166. Penalty kill numbers
  unchanged. Distributor, finisher, carrier: 126, 127, 125; 140, 141, 139; 155, 156, 154;
  170, 171, 169.
- Confirmed (code): the game reads each side's strategies from the group attribute
  `strategiesinfo_<side>` (`0x50abb00`), decoding a list like `controllersinfo`.
- Likely (code, not run): its value is `{strategy,value},...` from the 2072/400 `STRA` list
  (`STRA`, `VALU`), split at 257 characters.
- Inferred (run `20261207-203303Z-5b63d4`): without the attribute the match holds all strategies
  as 0, whatever `STGY` and 2072/400 held.
- Our server: 2072/400 publishes the attribute; without a `STRA` list only the version changes.
- Evidence: R-045, correction of 2026-12-07.
- Last updated: 2026-12-07 (T-138)

## 8. Our own interfaces

Defined by us; recorded here when they are built (admin endpoint in M4, status page in M6).

### 2026-12-07, T-138 confirmation
- Confirmed (run, agent and owner; `20261207-211957Z-5795ba`, `20261207-230512Z-026cfc`): with
  `strategiesinfo_<side>` published and non-zero faceoff positions, the match's Strategies screen
  shows each penalty kill faceoff spot with its own player and the faceoff works (R-045).

### CardHouse and GameSetup: the Rivals screen and a Rivals setup with a server opponent (T-140, 2026-12-09)
- Status: confirmed (six runs with a throwaway server, never committed) for what is listed as
  confirmed; what EA sends is unknown. A Rivals match did not start.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2072 `GameSetup`)
- 4103 `PLGM` (list of numbers): empty gives only the "Weekly Rivals" tab; a list of five non-zero
  numbers gives the tabs Rank rewards, Win rewards and Division, the division badge and `SKRT`
  as skill rating (code `0x40576b0`: `QFRW` set is "PLAYING", else the list: empty or first 0 is
  not played, last 0 is placement in progress, else placement complete). Confirmed (code, run).
- 4102 `getRivalsTiers` success: `DIVS`, `RVPT`, `SCID`, `USTR`, `TRLS` (`ASST`, `MNPT`, `MXPT`,
  `RWST` empty, `TDSC`, `TIER`, `TNAM`). The Rank rewards tab lists the tiers with their points and
  marks `USTR`. Confirmed (run). 4100 `getRivalsDivisions` (`DIVS` of `ASST`, `DDSC`, `DIVN`, `DNAM`,
  `MULT`, `SKRL`, `SKRT`, `TIER`; `SCID`) was not asked when the tabs were shown; the Division tab
  stayed empty. Unknown.
- Rivals setup (2072/10 `GSGT` 67): the game sends 2072/100 for the other side with custom team 0.
  If the server writes `teaminfo_<side>` with `CTID` of one of our opponents, the game asks 707
  (`TYPE` 0, `SQID` 0, `UID` that user), shows the squad's team on the setup screen as "CPU" after
  Ready, and asks 4114 for it. Confirmed (run).
- Rivals sends no 2072/370 or 2072/400 for that side. Without `startinglinesinfo_<side>` the
  game crashes in configure game (binary `0x4b938d4`). With it (value `4,0`) no crash. Confirmed.
- After Ready the game sends the sequence of the T-130 entry up to 440 (`GSTA` 8), then 4114 for
  both sides (Rivals-only code reads the rivals info of both, `0x4b928ec`, `0x4b931cc`), and
  fails 2 s later with a popup, middle number 9999, service
  `nhl:ut:game-setup:configure-game`. No match starts. Unknown which check fails.
- With the four tabs shown, Play now sent nothing in two runs. Unknown why.
- Unknown: the cause above; 2188/8 and 28/2 for mode 73; the Rivals post-game requests.
- Evidence: R-047; sessions `20261208-172239Z-e79cbb`, `20261208-172853Z-a9802e`,
  `20261208-174020Z-abe530`, `20261208-174640Z-ac77e6`, `20261209-133302Z-c88f9a`,
  `20261209-135423Z-9093f4`.
- Last updated: 2026-12-09 (T-140)

### GameSetup: what the Rivals setup does after Ready, and what it does not (T-141, 2026-12-09)
- Status: confirmed (eight Rivals setups and three Squad Battles comparisons, a read-only look at the
  running game; throwaway server, never committed); the reason for the stall is unknown.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 2148 `CardHouse`, 4 `GameManager`) and the game's own
  job pipeline
- The popup (9999, `nhl:ut:game-setup:configure-game`) after Ready is not a failed check. The game
  raises no setup error of its own (the text "missing away team info" of R-047 is not raised). It
  cancels a setup job that never finished about 1.5 s after the last reply: error "MatchmakingMatch::
  Cancel() Matchmaking request cancelled" (match state -1, never started, binary `0x3bb2871`), then
  4/22 `REAS` 8 from the game. Confirmed (job and error logs).
- The errors "Get seed failed." and "Get game attributes failed." (binary `0x35a039d`, `0x35a0008`)
  appear on every setup screen, also in Squad Battles, and are harmless. Confirmed.
- The step that does not finish is after the game-settings defaults (`GameSettingGeneral::
  DefaultValuesSet`, `0x34b9670`) and before the starting lines job (`0x3bed259`). Squad Battles
  continues in 3 to 40 ms and the game then sends 2072/150 (`PRST` 4); Rivals is idle for 1.1 s.
  Unknown what it waits for.
- Request order after 2072/440: Squad Battles 707 (opponent, `TYPE` 1, `SQID` 11), 4114 opponent,
  4114 own, 150; Rivals 4114 own, 707 (opponent, `TYPE` 0, `SQID` 0), 4114 opponent, nothing.
  In Rivals the player was the home side (`teaminfo_0`) in every setup so far; the game picks the side
  per attempt (a Squad Battles match also starts with the player home; correction by T-142).
- 4102 and 4100 answered with content (R-047 field lists) change the Rivals screen (division badges,
  filled rewards box, no UTRivals errors) and do not change the setup. `GPST` 1 shows "Traditional"
  instead of "Arcade" and does not change it either. Confirmed (runs).
- Evidence: R-048; sessions `20261209-194301Z-f8b8c5`, `20261209-200323Z-68b71f`,
  `20261209-200822Z-730f5c`, `20261209-203044Z-95e883`, `20261209-203626Z-d802e0`,
  `20261209-204155Z-109645`.
- Last updated: 2026-12-09 (T-141)

### GameSetup: the player as the away side in Rivals (T-142, 2026-12-09)
- Status: confirmed (two Rivals setups, one with a read-only look at the running game; throwaway
  server, never committed).
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 4 `GameManager` notifications)
- The game takes its side from the group attributes: when the server writes the controller's `SIDE`
  (`controllersinfo`) as 1, `teaminfo_1` as the player's team and `teaminfo_0` as the opponent, the
  game sends its own ready (2072/230) for side 1 first, as in a Squad Battles away run. The ready flags
  of 230 are in the game's current side numbers: do not turn them round. The requests made at the start
  (90, 100, 370, 400) are in the game's original numbers. Confirmed (run).
- The side is **not** the cause of the Rivals stall of T-141: with the player away the same requests
  follow (707 opponent `TYPE` 0, 4114 for both, nothing more), the same 1.1 s silence after the
  game-settings defaults, the same cancel, 4/22 `REAS` 8 and popup 9999. Confirmed (job log).
- A Squad Battles match starts with the player home too (session `20261209-203044Z-95e883`,
  2188/8 `USHM` 1). Confirmed.
- Evidence: R-049; sessions `20261209-211713Z-9371af`, `20261209-212216Z-712ff4`.
- Last updated: 2026-12-09 (T-142)

### GameSetup and GameManager: the create-game path of an online game type (T-143, 2026-12-09)
- Status: confirmed that the game takes this path and accepts the replies below (12 game launches, throwaway
  server, read-only look at the running game, never committed); the end of the path is not reached.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 4 `GameManager`)
- The Rivals stall of T-141/T-142: the settings step of an online game type (Rivals, type 67) adds the data
  job `nhl-data:online-session:game-attributes:info:get`; it reads the current game of the game's network
  session, which does not exist for a setup group made from the lobby template (4/10), so it fails with
  "Get game attributes failed." (9999) and the settings write and the later jobs never start; the game cancels
  after about 1.5 s. Squad Battles (type 72, not online) does not add that job. Confirmed (logs, empty pointer);
  that the failed job is the reason the later ones do not start is likely.
- 2072/50 `getMatchmakingGameType` without `PLAY_LOCAL_GAME` (17) in `MMRL` (tried with [16]): the game sends
  100 (`setTeamInfo` again), 340 `setGameType` (`GMTY` 1, `GRUP`; empty success was accepted), then 4/1
  `createGame` (`CMGD`: `DELG`, `GGTY`, `GVER`, `PNET`, `ETRN`, `GMCD` with `ATTR` `NHL_PeriodLength`,
  `SA_DESIRED_ROSTERCRC`, `SA_DESIRED_TUNERSETCRC`, `SA_MODE_TYPE`, capacity 1, `PLJD` with the one local user).
  Confirmed (run).
- 4/1 answered like 4/10 with `GID` (a new number) and `JGS` 0, plus `NotifyGameSetup` for the new number: the
  game then sends 2072/10 `GSGT` 0 (answered like a setup mode), 4/65 and 4/15 for the new game (answered as
  for the template group), three times 4/177, and 2072/490 `migrateInfo` (`DGID` new game, `SGID` setup group,
  `MGI`, `PRST`, `SSID`, `UID`). Confirmed (run).
- 2072/490 `migrateInfo`: an empty success leaves the game's job waiting for ever (no completion callback ran,
  setup screen with both sides Ready, no request for 25 s). Answered with the attribute-version reply (`GIVL`:
  `GRUP` the new game, `VINF` `VNUM`), plus `NotifyPlayerAttribChange` (`controllersinfo`, `presencestate`) and
  `NotifyGameAttribChange` for the new game, the game takes the new game as its group, leaves the setup group
  (4/22 `REAS` 8) and repeats 2072/50, 100, 340 for the new game. Confirmed (run).
- Where it stops: in the new game the game raises "MatchmakingMatch::CreateStart() Attempting to start
  matchmaking while matchmaking operation already in progress", then cancels. Unknown: what ends the first
  matchmaking operation (a notification is the likely missing piece). The configure-game step, the match start,
  2188/8 and 28/2 were not reached in Rivals.
- Not for the build as it stands: answering 4/1 is an answer to the game's matchmaking chain for a game of one
  user; whether that is a "divert to a CPU match" under REQ-054 is the owner's decision (R-050).
- Evidence: R-050; sessions `20261209-214154Z-1929f7`, `20261209-215130Z-745947`, `20261209-220822Z-1dbfd3`,
  `20261209-221330Z-d67f9e`, `20261209-221846Z-bb7ec6`, `20261209-222349Z-12c90b`, `20261209-222843Z-41261a`,
  `20261209-223345Z-3f7a5d`, `20261209-223920Z-71c8a5`, `20261209-224504Z-7962a7`, `20261209-225009Z-2e2b33`,
  `20261209-225508Z-fb2511`.
- Last updated: 2026-12-09 (T-143)

### GameManager and GameSetup: a Rivals match from a one-user created game (T-144, 2026-12-09)
- Status: confirmed (runs with a throwaway server, never committed) up to the first intermission; the
  end of a Rivals match is unknown.
- Direction: both
- Transport: Blaze (4 `GameManager`, 2072 `GameSetup`, 2148 `CardHouse`, 2188 match registration)
- After the create-game path of the T-143 entry, the second 2072/50 (for the new game, `MGGS` 0) answered
  with `MMRL` [17 `PLAY_LOCAL_GAME`] leads to 240, 440, 707, 4114, 150, then 2188/8 (`GMOD` 73, `GMID` the
  new game, `DIFF` -1, `EVID` 0), 305 and a running match. With [16] again the game raises "already in
  progress": its first matchmaking operation ends only on a "connections up" event that looks only at
  non-local players (code `0x50584e0`), so it never ends with one user. Confirmed.
- 4/20 `NotifyGameSetup` for the created game, as run: `GGTY` 0, `NTOP` 255, the setup group's attributes plus
  the 4/1 `GMCD.ATTR` entries plus `NHL_RosterCRC` and `NHL_TunerCRC`. Which of `GGTY` 0 and the CRC
  attributes are required is unknown. `NTOP` 130 made the game try a UDP broadcast to 255.255.255.255:9999
  (refused by the guard): do not send it. Confirmed (one run).
- 4/3 `advanceGameState` (`GID`, `GSTA` 130), sent by the game for the created game: empty success accepted.
  If the server sends 4/100 with state 130 for the created game, the game starts a setup timer and about 30 s
  later leaves with "Lost connection" (4/22 `REAS` 8, no 2188/9). Without it (also not after 4/15) the match
  runs on. Confirmed (runs); that the notification starts the timer is likely.
- 2148/4101 `getRivalsPostMatchInfo` (`USER`) is asked at the first intermission, with 2089/4. Response
  fields (binary): `CDVA`, `CUDV`, `CUHC`, `CURD`, `CURV`, `CUSK`, `ERGL`, `ERRS`, `MHCP`, `PDVA`, `PLGM`,
  `PLMT`, `PRDV`, `PRHC`, `PROC`, `PRRV`, `PRSK`, `RCDN`, `RELG`, `REMN`, `RPDN`, `RVLT`. A success with
  made-up values showed the intermission screen. Confirmed (run); which fields matter is unknown.
- After "Resume" at that intermission the game stays on what looks like a loading screen and sends
  nothing. It is the match still paused (T-145 entry below). 406, 28/2, 4004 and 1101 were not seen in Rivals.
- Evidence: R-051; sessions `20261209-235016Z-c16750`, `20261209-235713Z-8b2857`,
  `20261210-001220Z-d1dc72`, `20261210-011940Z-651b15`, `20261210-013343Z-aa0183`.
- Last updated: 2026-12-09 (T-144)

### Rivals match: the pause menu does not resume it (T-145, 2026-12-10)
- Status: confirmed for the symptom (runs with a throwaway server, never committed); the cause is unknown.
- Direction: both
- Transport: Blaze (4 `GameManager`, 2089, 2148 `CardHouse`)
- In the Rivals match of the T-144 entry, pausing works, but "Resume" (or circle) only closes the menu: the
  game stays paused. At an intermission only the menu background is left. The menu does not call the game's
  own resume function (`UIFullPauseResumeHandler`, `0x5597750`), which it does call in Squad Battles.
  Confirmed (read-only hooks and pictures, both modes). No Rivals match can be finished.
- 2089/4 and 2148/4101 are sent every time the pause menu opens in Rivals (also mid-period), not only at the
  intermission. Squad Battles sends neither when pausing. Confirmed (runs).
- Resume sends nothing to the server. 4101 refused instead of answered: pause menu still opens, Resume still
  does nothing. Confirmed (one run).
- 4/100 `NotifyGameStateChange` with `GSTA` 131 for the created game, sent with the 2188/8 reply: accepted
  without a visible effect; the match plays, Resume still does nothing. Confirmed (one run).
- At the end of a match: nothing is known; no end was reached.
- Evidence: R-052; sessions `20261210-184010Z-37a40d`, `20261210-185049Z-4c2f05`,
  `20261210-190056Z-748cb0`, `20261210-190856Z-61ff92`, `20261210-191819Z-1365fa`,
  `20261210-192711Z-8837bf`, `20261210-193455Z-cc99a3`, `20261210-194056Z-16bb88`,
  `20261210-194703Z-c58bb5` (Squad Battles).
- Last updated: 2026-12-10 (T-145)

### Online match with a dedicated server, as a third-party stand-in does it (T-146, 2026-12-10)
- Status: inferred. Read from other people's source (`TannerHollis/nhl24-online`, made against game version
  1.00); nothing here was run or captured by us. We do not send any of it (REQ-054, ADR-0009).
- Direction: both
- Transport: Blaze (4 `GameManager`) and UDP
- Match game in 4/20: `NTOP` 1, `THST` and `DHST` naming the server as host, `HNET` and `DNET` with its UDP
  address, players on connection slots 1 and 2. The game sends 4/65 for itself and again for the server link;
  the server then sends 4/116 (state 4) and 4/30. 4/15 is followed by 4/100 state 130; state 131 follows the
  "loaded" reports on UDP. The game itself sends 4/3 with state 4 at the end. Notification 4/10
  `NotifyMatchmakingFailed` carries `USID`, `MSID`, `MSCD`, `RSLT`, `MGID`, `MAXF`, `DURA`; leaving `RSLT`
  out reads as success and crashed the game in their run.
- Match traffic (pause, sync points, controller input) goes over UDP between the games through that server.
- Evidence: R-053 (files and sections named there).
- Last updated: 2026-12-10 (T-146)

### Rivals match: Resume waits for the matchmaking request (T-147, 2026-12-10)
- Status: confirmed (eight launches, read-only look at the running game; throwaway server). What is
  said about 4/116, 4/16 and the reason values of 4/40 is inferred.
- Direction: game's own behavior; server -> game for the notifications
- Transport: Blaze (4 `GameManager`)
- Behavior: before it handles Resume, the pause menu waits until no menu request is open
  (`WaitForServiceRequestToCleanup`, `0x5590cc0`). In Rivals one stays open: the one sent at Ready
  to start matchmaking. It ends only when the matchmaking operation ends: on "ready for game setup"
  (needs connections to other players) or on a failure. Squad Battles has nothing open at Resume.
- 4/40 `NotifyPlayerRemoved` (`CNTX` 0, `GID` the created game, `PID` the user, `REAS` 0 or 6): the
  matchmaking operation fails, the request ends and a parked resume runs; the game then shows "Lost
  connection" and the match can only be quit. Quitting sent 2148/406 and 2148/102, no 28/2.
- No effect: 4/116 (state 4). With the created game sent as `GGTY` 1 (the match still starts, 2188/8
  `GMID` 0): 4/40, 4/16, 4/10 `NotifyMatchmakingFailed` (`RSLT` 3) and 4/100 (state 4).
- 2072/50 `MMRL` values are `Blaze::GameSetup::MatchmakingClientRequestType` (confirmed, binary):
  16 `SET_CPU_GAMETYPE`, 17 `PLAY_LOCAL_GAME`.
- Unknown: a message that ends the request and keeps the match; what a finished Rivals match reports.
- Evidence: R-054; sessions `20261210-210539Z-cbc45f`, `20261210-211240Z-d1f073`,
  `20261210-211829Z-7b141d`, `20261210-212415Z-c9ed86` (Squad Battles), `20261210-212952Z-7d3705`,
  `20261210-213955Z-1c1501`, `20261210-214820Z-da5fe0`, `20261210-215351Z-7d04fe`.
- Last updated: 2026-12-10 (T-147)

### Rivals match played to the end with the Resume patch (T-148, 2026-12-10)
- Status: confirmed (one launch, two matches, throwaway server; the game's program changed in memory
  for the test: R-054's patch A, six bytes at `0x5590d08`). Without that change the pause menu
  does not resume (T-147). How the server should time its message is unknown.
- Direction: both
- Transport: Blaze (4 `GameManager`, 2148 `CardHouse`)
- With the patch, Resume and every period break work. A tie went on in sudden-death overtime
  periods, no shootout (with this server's settings).
- Final whistle: the game sends 2148/406 (the 20 cards) and, in the match that was left alone,
  2089/4 six seconds later, then nothing but pings: it waits for the matchmaking operation to end.
  4/100 `NotifyGameStateChange` (`GSTA` 4; 131 then 4) does nothing visible there.
- 4/40 `NotifyPlayerRemoved` (`CNTX` 0, `GID` the created game, `PID` the user, `REAS` 0) ends the
  wait: the end-of-game screens open. The game then sends 4/177, 4/66, 25/5, 30722/20, 2148/4101,
  2168/4, 2148/4103; at "Finish game" 9/28, 2148/707, 301, 104, 4101, 4103, 2089/4, 4102, 4100,
  2006, and the Rivals screen opens.
- Sent 3 minutes after 406 (after the two 4/100 messages): no popup. Sent 15 seconds after 406
  (before 2089/4, no 4/100): "Lost connection" popup, then a shorter end screen, then at "Finish
  game" 9/28, 2148/102, 9/1 and the main menu. Which difference matters is unknown.
- A finished Rivals match sends **no** 28/2 (nor any message of component 28), 4004, 1101 or 2188/9.
- 406 holds the score (inferred that this is enough in general): goalie numbers (games, wins,
  seconds, goals against, shots against) matched the end screen in both matches (0 to 1; 13 and
  33 shots).
- A second Rivals match in the same launch starts after a match that ended this way.
- Squad Battles with the same change: one match paused, resumed through both intermissions (one menu request still
  open at each), finished 0 to 6 and reported 406, 28/2, 4004 and 1101 as before.
- Since T-149 our emulator makes the six-byte change itself, after checking the original bytes
  (`emulator\README.md`, "Rivals resume patch").
- Evidence: R-055; sessions `20261210-232044Z-ed8cfb`, `20261211-003610Z-320ec6` (Squad Battles).
- Last updated: 2026-12-11 (T-149)

### Rivals match start as our server answers it (T-150)
- Status: confirmed (agent game runs, our server): a Rivals match started from Play now against the generated opponent with the saved lineup, ran about three minutes of real time into the first period, and the pause menu opened. The end of a match was not reached. What EA sends is unknown.
- Direction: both
- Transport: Blaze (2072 `GameSetup`, 4 `GameManager`, 2148 `CardHouse`, 2188 match registration)
- The order of requests and replies is that of the T-144 entry (R-051). What our server sends:
- Rivals setup (`gamestateinfo` mode 67): 2072/100 for a side with custom team 0 gets the setup's
  generated opponent: `teaminfo_<side>` `-1,0,<opponent>,-1,0,-1,0,-1`, `startinglinesinfo_<side>`
  `4,0`, `challengeinfo` `1`. A 2072/400 is also written to the other side's `strategiesinfo`.
- Opponent: one per setup group, user number `blaze.card_house.rivals.first_opponent_user_id` plus the
  group number (modulo 100000), strength within `opponent_band` of the active lineup's (no division or
  streak bonus yet). 707 for that user gives its squad; 4114 gives `DVID` = the Rivals screen's
  division, zero wins and losses (also for the local user while a Rivals setup is open).
- 2072/50 in the setup group: `MMRL` [16]; in the game's own game: `MMRL` [17]. Both with `ATRL`
  [`NAME` `NHL_PeriodLength`, `VALU` the settings' Rivals `period_length`].
- 2072/340 (`GMTY` 1 only): the version reply.
- 4/1: only from an open Rivals setup group with an opponent, `PLJD.PLDL` exactly the local user.
  Reply `GID`, `JGS` 0; 4/20 with `GGTY` 0, `NTOP` 255, the group's attributes plus `GMCD.ATTR` plus
  `NHL_RosterCRC` and `NHL_TunerCRC` copied from `SA_DESIRED_ROSTERCRC` and `SA_DESIRED_TUNERSETCRC`.
- 2072/10 `GSGT` 0: the setup configuration, only while such a game exists.
- 4/3 for that game: empty success, no notification. 4/15 for it: 4/71 and 4/30, no 4/100.
- 2072/490 (`DGID` that game, `SGID` the setup group, `UID` the user): version reply naming the new
  game, 4/90 and 4/80 for it; the new game is the open group from then on.
- 2188/8 with `GMOD` 73: the opponent is that of the open game `GMID` (`EVID` is 0). Stored as a
  ranked match. Any other `GMID` is refused.
- 2148/4101 (the local user only): the fields of the T-144 entry with the settings' division, skill
  rating, games remaining and two tiers; nothing played. 2089/4 is not answered.
- Refused (REQ-054): 4/1 for anyone but the one user or outside such a setup, 4/3 or 490 for another
  game or user, 340 with another game type, 4101 and 4114 for anyone else.
- The end of the match: the T-151 entry below.
- Evidence: sessions `20261211-012758Z-4cefc9` (Rivals), `20261211-013604Z-6a66ac` (a Squad Battles match still starts); `RivalsStartTests`, `MatchedOpponentTests`.
- Last updated: 2026-12-11 (T-150)

### Rivals match end as our server answers it (T-151)
- Status: confirmed (one agent game run, our server, our patched emulator: one match to the end, a second one started and quit), except where marked.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2089 `ContentReporter`, 4 `GameManager`)
- Final whistle: the game sends 2148/406 (`CARD` 20 cards, each with `POSI` and the five `STAT` numbers; `UID`). Our reply: empty success. No 28/2 follows.
- With nothing pressed, 2089/4 came 75 s after 406, after the closing scenes. We answer it with the default error as always and then send 4/40 `NotifyPlayerRemoved` (`CNTX` 0, `GID` the Rivals game, `PID` the user, `REAS` 0). The end screens opened (Objectives, Game stats, End of game), **with no "Lost connection" popup**; "Finish game", "Yes" led back to the HUT Rivals screen. A second match then started in the same launch.
- Fallback, not seen in a run: if no 2089/4 comes, 4/40 follows a keep-alive ping once 406 is `matches.rivals_removal_after_seconds` (120) old.
- 2089/4 is also sent on opening the Rivals screen and at every pause; the removal is only sent after a 406.
- Score from 406 (`POSI` 5 is a goalie): our goals are the skaters' `STAT`[1] summed, theirs the goalies' `STAT`[3]; overtime when the goalies' `STAT`[2] (seconds) sum to more than 3600; a level score is a shootout, won if a goalie's `STAT`[1] is above 0. In the run: seconds 5650, 1 against, 12 shots; the end screen showed 0 to 1 and 12 shots. Inferred for wins and shootouts in Rivals (they match the 406 and 28/2 pairs of the Squad Battles logs of T-118 and later).
- Quit from the pause menu: 4/22 (`REAS` 8) first, then 406 (here 324 goalie seconds), no 2089/4 and no 2188/9. The game showed "Lost connection ... other player(s)" and, after OK, the main menu. We store such a match (fewer than `matches.rivals_finished_after_seconds` goalie seconds) as abandoned. Whether the popup can be avoided is unknown.
- Evidence: session `20261211-151810Z-096a2c`, emulator log `20261211-151814-332Z`; `RivalsEndTests`, `RivalsResultTests`.
- Last updated: 2026-12-11 (T-151)

### CardHouse: the Rivals screens from the stored ladder, and the CPU difficulty (T-153)
- Status: confirmed (two agent game runs, our server) for what is listed as shown. What EA sends is
  unknown. Meanings marked "code" are from the binary or the game's menu scripts.
- Direction: both
- Transport: Blaze (2148 `CardHouse`, 2072 `GameSetup`)
- **Why Play now was dead with four tabs** (R-047 section 5): the rank tab's script stops with an
  error when a tier of the 4102 reply has no reward option (`RWST` empty). The screen's data
  requests run one after the other, so 4100 and then Play now's own request never run, and the
  screen's input stays blocked. With one option in every tier (its reward list may be empty) 4100
  is sent and Play now works. Confirmed (code: `rivalsranktab.lua`; runs).
- 4103: `QFRW` 1 gives the state "playing" and the tabs Weekly Rivals, Rank rewards, Win rewards,
  Division. We send `CUDV`, `RVDV`, `CDAS`, `DVAS` = the division (the picture number equals the
  division number: badges "DIV 6" to "DIV 1"), `RVPT` (shown as "1 RP"), `CUTR` and `NXTR` (the
  bar from the current tier to the next, with their names), `SKRT` ("Skill rating", top right),
  `GRDC` (the page behind the Rules button), `GMST`, `SEND` ("Time remaining"), `REMN`, `NMGP`,
  `RVPP`, `LSDV`, `PPRV`, `PSCI`. No `RWDS`: a reward set makes the state "rewards available"
  and opens the screen to pick one (code, `0x4bbe3e4`; not tried). The Online tab's tile showed
  the points to the next tier and the time remaining.
- 4102 request `CSCH` 1 (this period) and 0 (the one before), `SCID` 0. Reply `DIVS`, `RVPT`, `SCID`,
  `TRLS`, `USTR` (marked "current rank"). Tiers are listed highest first (code: the game takes the
  first whose `MNPT` is reached, `0x405e3e0`); `MXPT` is the next tier's `MNPT`. The tab showed
  `TNAM`, `MNPT` and, for the selected tier, `TDSC`. Before any period has ended we send an empty
  `TRLS` for `CSCH` 0: accepted. With a period ended we send its tiers; no button to show them was
  seen on the screen.
- Rewards: `RWST` is a list of `RivalsRewardOption` (`OPID`, `RWLS` of `RivalsRewardData`: `RWDS`,
  `CARD` map, `PACK` map of `StorePackTypeData` by pack number). `RivalsReward` (`TYPE`, `VALU`,
  `QUAN`, `DESC`): `TYPE` 0 is shown as a card and 2 as a card pack, other numbers are left out
  (code, `0x4058e73`), so there is no coin reward to show; we put the coins in `TDSC`. A `TYPE` 2
  reward with `VALU` the pack number and the pack in `PACK` showed the pack's picture and name.
- 4100 request `SCID` 0. Reply `SCID`, `DIVS` (`ASST`, `DDSC`, `DIVN`, `DNAM`, `MULT`, `SKRL`, `SKRT`,
  `TIER`), lowest division first. The Division tab showed the badges with `SKRT` under each, the
  user's own `SKRT` of 4103 on the line between them, and `MULT` as "1.00 x HUT Champions Points".
- The "skill rating" is our own number, as the ladder has none: 100 for each division above 6,
  plus 1 to 99 for the way to the promotion points.
- 4101 from the ladder: before and after the match counted last (`PRRV`, `CURV`, `ERRS`, `PRDV`,
  `CUDV`, ...); while a match is open both are the present standing. `PLMT` 0 keeps the game's
  division check at "no change"; below 0 it reads `RELG` (code, `0x4bcd732`; never sent). The
  pause menus and the end screens worked with it (run). No rank or points page was seen among the
  end screens (Objectives, Game stats, End of game).
- 4114 in a Rivals setup: `DVID` the ladder's division, `WINS`, `LOSS`, `OTLS` the user's counted
  matches; the CPU opponent the same division and zeros. Not seen on screen.
- **CPU difficulty** (REQ-043): the server sets it, with `ATRL` `NHL_SkillLevel` in the 2072/50
  reply (0 Rookie, 1 Semi-Pro, 2 Pro, 3 All-Star, 4 Superstar). With 1 for division 6 the game sent
  2072/240 `HSTM` {0: 1, 3: 2} and registered the match with `DIFF` 1 (run). We send the same
  number as 4103 `GMST.SKLV`; whether that field alone does anything is unknown.
- What the screens cannot show, or do not: the wins and losses outside the Rules page's text;
  coin rewards except as text; the matches left in the period outside that text; "Win rewards" and
  "Weekly win rewards" say there are none (our ladder has no per-win rewards; `WNTR` not sent); the
  "HUT Champions" box and the "week" wording are the game's own; "Time remaining" counts down from
  `season_ends_in_seconds` although a period ends after its matches; a promotion or relegation is
  not announced.
- Evidence: sessions `20261211-161207Z-94b9d3` (emulator log `20261211-161218-483Z`: new ladder, one
  match to the end, 1 point shown afterwards, Play now twice) and `20261211-163350Z-1f9397` (emulator
  log `20261211-163355-324Z`: a made-up ladder in Division 3 with one ended period);
  `RivalsScreenTests`, `RivalsBoardTests`.
- Last updated: 2026-12-11 (T-153)

### GameSettings in the Rivals user state: the rules of the match (T-154, 2026-12-11)
- Status: field names and types confirmed (type table of the binary); the numbers for style, icing
  and offsides confirmed by the game's Rules page (run); effect in play of the penalty number not
  seen.
- Direction: server to game
- Transport: Blaze (2148/4103 `GMST`, type `HutGameModes::GameSettings`)
- The type has 37 fields; the server sent six until T-153. The rule fields: `GPST` style (0 Arcade,
  1 Traditional, 2 Competitive, 3 Full sim by name order), `ICNG` icing (0 off, 1 on, 2 no-touch,
  3 hybrid), `OFFS` offsides (0 off, 1 on, 2 delayed), `PENS` penalties (signed; names
  `PENALTY_SHOT`, `PENALTY_0` to `PENALTY_4`), `FGHT` fighting (0 to 2), `INJR` injuries (0, 1),
  `PWRL` post-whistle rule (0 anything goes, 1 relaxed, 2 authentic), `PNSC` and `CNSC` penalty time
  scaling, `TBRK` tie break, `TRZD` trapezoid rule, `MNPK` money puck, `WBTW` win by two, `EGCR`,
  `EGLM` end of game criteria, `HMSC`, `AWSC` start scores, `CLCK` real-time clock, `LNCH` line
  changes, `LNST` line setting, `PSLC` position lock, `PRST` starting period, `PRTR` period time
  remaining, `SKLV` skill, `PRLN`, `PRCT`, `LNSZ`, `GMTP`, and the ice: `ARNA`, `LOGO`, `CENT`,
  `ADID`, `HOTA` to `HOTD`, `TNFL` tuner file.
- A field left out is 0. The Rivals Rules page showed Icing OFF and Offside OFF with the old reply
  and the cause of "no penalty, offside or icing called in Rivals" (owner report) is that these
  were never sent. Since T-154 `ICNG`, `OFFS`, `PENS` are sent from `rivals.match` (icing 3,
  offsides 1, penalties 2) and `GPST` is 2: the page shows Competitive, Icing HYBRID, Offside ON.
  Squad Battles sends no attributes and keeps the player's own saved rules.
- Not run: the other rule fields; what each `PENS` value does in play.
- Evidence: R-056; session `20261211-182238Z`; `RivalsScreenTests`, `ModeScreenTests`.
- Last updated: 2026-12-11 (T-154)

### Objectives: GetObjectivesInfo (2168/4) with milestones
- Status: confirmed (the request, and the reply fields marked confirmed below)
- Direction: both
- Transport: Blaze (component 2168 `Objectives`, command 4)
- Layout: request `PAGE`, `USER` (both seen as 0). Reply tags and types are those of the binary's field
  tables (R-059 section 2).

| Reply tag | Meaning | Status |
|---|---|---|
| `MILE` | groups of the "Milestones" tab | confirmed (shown in the game) |
| `MIL1`, `MIL2` | groups of two further milestone tabs, shown only when not empty | inferred (screen script; never sent with data to the game) |
| `OBJ`, `TOBJ` | groups of the "Objectives" and "Training camp" tabs; we send them empty | inferred (screen script) |
| `PROG` | separate progress list; sent empty, the lines do not need it | confirmed (not needed); other use unknown |
| `ACHV`, `PGLV` | a list of numbers and a progression level; sent empty and 0 | unknown |
| group `ID`, `NAME`, `OBJ` | number, shown name, objectives | confirmed |
| group `TYPE` | category: 1 is the "Milestones" tab (4 and 5: the further tabs) | 1 confirmed; 4, 5 inferred |
| group `STTE` | 0 active, 2 nothing left | 0 confirmed; 2 inferred (code) |
| group `NEXT`, `PRGS` | next start time, unnamed value; sent 0 | unknown |
| objective `ID`, `DESC`, `RWD` | number, line text, "Rewards: ..." text | confirmed |
| objective `GOAL`, `PROG` | bar and "n/goal" label | confirmed |
| objective `CMPL` | 0 in progress, 1 shows "Collect", 2 "Completed" | confirmed |
| objective `PRNT` | 0: the group's header. Not 0: a line under it | confirmed |
| objective `GRID`, `ISPR`, `CATE`, `ACTI`, `ENAB`, `MODE` | group number, 1 on the header, category, two flags sent as 1, screen link sent as 0 | sent; effect unknown |
| objective `STTM`, `ENTM` | start and end time; a timer is shown when not 0; sent 0 | inferred (screen script) |

- Behavior: the game asks when the hub opens, when the Objectives screen and the Rivals screen open and
  after a match. A group without a header (an objective with `PRNT` 0) shows no lines. An empty success
  shows empty tabs; an error leaves Hockey Ultimate Team (R-034).
- Post-match "Objectives" tab: it lists nothing, only its banner (the empty tab: confirmed). It reads a
  flat `Objectives` list, but its view runs the pause menu's job, which only returns groups, and command
  5 `GetObjectivesPostgame` is never sent (inferred from the code; never seen in a log). The owner
  accepted this on 2026-12-12: no patch; milestones are seen and collected on the HUT Objectives screen.
- Our answer: with a saved club and a milestone list, the groups of `config\hut.jsonc` section
  `milestones`, each with one header of ours (`ID` 1000000000 + group number) (T-167, T-169); otherwise
  an empty success.
- Evidence: R-059, R-062; agent run session `20261212-035100Z-dd0655`; `MilestoneReplyTests`.
- Last updated: 2026-12-12 (T-171)

### Objectives: CollectObjectivesRewards (2168/6)
- Status: confirmed (single line Collect)
- Direction: both
- Transport: Blaze (component 2168 `Objectives`, command 6)

| Tag | Meaning | Status |
|---|---|---|
| request `OIDL` | list of objective numbers; Collect on one line sends that one | confirmed (one number); "Collect all" inferred (screen script) |
| reply `SUCC` | 1 worked, 0 failed (the game shows an error) | 1 confirmed; 0 inferred |
| reply `COLL` | map from a number to a list of `ID`, `PAR` | shape confirmed (binary); what the key means is unknown (we send the group number, no error shown) |

- Behavior: after a success the game asks 2168/4 again, and the coin display and the Store badge update.
- Our answer: each finished, uncollected milestone named is paid once, in one transaction (coins, unopened
  packs) (T-168).
- Evidence: R-059, R-062; agent run session `20261212-035100Z-dd0655`; `MilestoneCollectTests`.
- Last updated: 2026-12-12 (T-171)

### CompetitiveSeasons and CardHouse: the HUT Champions screens (T-172, static)
- Status: command numbers and field names confirmed (binary tables and screen scripts). Which screen
  sends what is inferred unless marked. Nothing here was run except 2155 2, 13 and 1021.
- Direction: both
- Transport: Blaze (2155 `CompetitiveSeasons`, 2148 `CardHouse`)
- Commands of 2155 (confirmed, binary): 1 `getSeasonsConfig`, 2 `getSeasonConfig`, 3 `getSeasonsState`,
  4 `getSeasonState`, 5 `getSeasonStats`, 6 `getRoundStats`, 12 `getSeasonStatsList`, 13
  `getSeasonSummaryList`, 14 `getSeasonSelectInfo`.
- The Online tab's Champions tile (inferred, job `0x4336370`): 2 (`SCID` -1, `SEMT` 1, `SSET` 1; this
  request confirmed, run), 4 (`SSID`), 5 (`SEID`, `SSID`), 6 (`SEID`, `SRID`, `SSID`), the user
  settings list (command unknown). The season hub asks the same with the season's number, plus 1021.
- 14 request `PGNM`, `SSET`, `SSID`, `STYP` (0 any, 1 live, 2 upcoming, 3 complete): season selection
  data, loaded also when the screen is skipped (inferred). 1017 `getCompSeasonRewards` (`SID`, `RID`):
  season rewards (inferred). 4104 `redeemRivalsChampionsPoints` (`CHSI`, `USER`; reply `CHQS`).
- Reply 4 `SSSS`: `SSST` 2 is "round open", the only state with an enabled Play (confirmed, code
  `0x433a070`); it also needs `SCRI` naming a round (`ROID`) of reply 2's `SROL` and games left
  (`MXGM` above the wins, losses and overtime losses of reply 6). An empty success crashes the game
  (confirmed, run, T-101).
- 1021 `CSQS` [{`SID`, `QV`}]: the season must be listed for "Qualified"; `QV` false opens a popup
  (confirmed, scripts).
- The Rivals Champions tile is built from 4103's champion fields (`CHS1/2`, `CHN1/2`, `CHQ1/2`,
  `UQC1/2`, `CST1/2`, `CET1/2`, `CHPT`, `CHMX`, `CHRT`) (inferred; the values needed are unknown).
- Evidence: R-063; R-035; binary tables; screen scripts `competitiveseasons*`, `rivalsweeklystab.lua`.
- Last updated: 2026-12-12 (T-172)

### GameSetup and CardHouse: playing a HUT Champions match (T-172, static)
- Status: the two mode numbers confirmed (binary); the requests inferred; never run.
- Direction: game to server
- Transport: Blaze (2148 `CardHouse`, 2072 `GameSetup`)
- Play on the season hub leads to the shared HUT online game setup, the one Rivals uses (confirmed,
  scripts).
- 2072/10 `GSGT` **37** (confirmed, code `0x3bf5b80`: context to setup mode number; the same table
  gives 64 Squad Battles and 67 Rivals).
- Game mode **51** `GAME_MODE_HUT_COMPETITIVE_SEASONS` for 908 `GMOD` and the match registration
  (confirmed, binary enum; that these requests carry it: inferred). Before the setup: 908 and probably
  1018 `trnmntsListEligibility` (`GMOD`, `TPRS`, `UID`; reply `ELBL`).
- Unknown: whether the Rivals way of making a CPU match works here; how the result arrives.
- Evidence: R-063; `gamesetupenums.lua`, `validateactivelineups.nav`, `hutpostgameservice.lua`.
- Last updated: 2026-12-12 (T-172)

### HUT Champions screens: what a run needed (T-174)
- Status: confirmed (run) unless marked. Replies of a throwaway server, not yet in `Hut.Server`.
- Direction: both
- Transport: Blaze (Util 9, `CardHouse` 2148, `CompetitiveSeasons` 2155, `GameSetup` 2072)
- With 2155 2, 4 (`SSST` 2, `SCRI` 1), 5, 6, 12, 13, 14 and 2148 1021 answered for one season the
  game shows the Champions tile, the season hub with Play, the season selection, rules and rewards.
- Util 9/12 `userSettingsLoadAll` (no fields): reply `SMAP` map text to text, empty accepted; refused,
  the tile keeps "Coming soon" (inferred).
- 2155 12 `getSeasonStatsList` (`SEID`, `SIDL`): reply `SSLI` [{`SSID`, `SSES`, `SSRA`, `SSPO`, `SSWI`,
  `SSLO`, `SSOL`}]; refused, popup "Failed to retrieve data".
- 2148 1018 (`GMOD` 51, `TPRS` [{`SID`, `RID`, `TID`}], `UID`): reply `ELBL` with one entry per asked
  season (`SID`, `RID`, `TID`, empty `CARD`, `PACK`, `TPRS`). **An empty list crashes the game** when
  the season screen opens.
- Play: 908 and 1018 with `GMOD` 51, 1022, 301; after the lineup screen 2072/10 `GSGT` 37, then the
  same game group and 2072 setup requests as Rivals.
- 4103 `CHS1`, `CHN1`, `CHPT`, `CHMX`, `CST1`, `CET1`, `UQC1` 1: the Rivals Weekly tab shows "Registered
  for current HUT Champions!" (which of them are needed: unknown).
- Unknown: the match itself and its result.
- Evidence: R-064; agent run, protocol log `20261212-233918Z-98f6eb`.
- Last updated: 2026-12-12 (T-174)

### HUT Champions match against the CPU: start and end (T-175)
- Status: confirmed (one match, throwaway server) unless marked. Not yet in `Hut.Server`.
- Direction: both
- Transport: Blaze (`GameSetup` 2072, `GameManager` 4, `HutGameModes` 2188, `CardHouse` 2148,
  `CompetitiveSeasons` 2155)
- Setup: as Rivals (R-051) with setup mode **37** (`NGMT`, 2072/10 `GSGT`) instead of 67: CPU side,
  the game's own one-user game, 2072/50 "set up a game against the CPU".
- Start: 2188/8 `GMOD` **51**, `GMID` the created game, `SID` -1, `EVID` 0; then 305.
- Pauses: 2089/4; 2148/4101 is not asked (Rivals asks it).
- End: 2148/406 with the cards (no mode in it), 2089/4, then 4/40 from the server opens the end
  screens; 1101 `GMID`; 2155 2, 4, 6. After "Finish game": 2155 2, 4, 5, 6, 9/12, 1021, 301, 707,
  and the game is back on the Champions season hub. No 28/2, 4004 or 2188/9.
- A shootout loss read right from the cards of 406. A shootout win: unknown.
- Unknown: a quit match, a win, what fills the end screen's "Seasons progress" tab.
- Evidence: R-065; agent run, protocol log `20261213-000622Z-c8eefa`.
- Last updated: 2026-12-12 (T-175)

### HUT Champions screens from the stored run (T-177)
- Status: confirmed in `Hut.Server` unless marked.
- Direction: both
- Transport: Blaze (`CompetitiveSeasons` 2155, `CardHouse` 2148, `Util` 9)
- With a club: 2155 2, 4, 5, 6, 12, 13, 14, `CardHouse` 1017, 1018, 1021 and Util 9/12, as in T-174.
- 1021 `CSQS` without the season: tile and hub show "NOT QUALIFIED" (confirmed, run).
- 2155 6 `SSWI`, `SSLO` against the round's `MXGM`: "Games Remaining" on the hub (confirmed, run).
- 2155 2 `SROL` `SNPG`: the round's provisional games (binary name `RoundNumProvisionalGames`). The hub
  shows `SNPG` less the games played as "games to play to be ranked"; with 0 after two games it
  showed 4294967294. We send the run's length (confirmed, run).
- 9/12 `SMAP`: the user setting `compseason<season number>` is the last round whose summary was shown
  (binary `0x432f6b0`). Not set, the hub opened the season summary by itself once games were stored
  (round 0, 1017 `RID` -1, 2155 6 `SRID` 0) and **the game crashed** (two runs, `0x13d2c95`). With
  `compseason1` = "1" it does not (confirmed, run). Saving the setting (9/11) was not seen.
- 2155 2 `MIEB`: the "More info" page shows the text as sent (confirmed, run).
- 1017 with an empty `INFO`: an empty "Reward summary". The fields of a reward entry: unknown.
- Evidence: agent runs, protocol logs `20261213-005810Z-eefac9` (crash), `20261213-010245Z-ffa089`
  (crash), `20261213-010725Z-4a360f`, `20261213-011242Z-faebbe` (both without a crash).
- Last updated: 2026-12-12 (T-177)

### HUT Champions match in `Hut.Server` (T-178)
- Status: confirmed (one match, a shootout loss) unless marked.
- As the T-175 entry, now answered by `Hut.Server`: setup mode 37 gets a generated opponent, 2072/50
  carries `NHL_PeriodLength` and `NHL_SkillLevel` from config section `champions`, 2188/8 `GMOD` 51
  puts the match on the run, 406 stores and counts it. The hub then showed 4 games remaining.
- 2148/4101 was not asked.
- Unknown: how to send a Champions match its other match settings (icing, offsides, penalties); a
  quit match, a win and a shootout win were not run.
- Evidence: agent run, protocol log `20261213-011902Z-26e08f`.
- Last updated: 2026-12-12 (T-178)

### HUT Champions: a quit match and a finished run (T-179)
- Status: confirmed (run; one quit, one regulation loss).
- Quit from the pause menu: 4/22, 25/5, 9/28, **2148/406** (sent at once, with the cards), 4/177,
  4/66, 30722/20. The server stores the match as abandoned (a loss). The game then shows "Lost
  connection" and returns to the main menu, not to the Champions hub.
- After the last match of a run: 1021 without the season shows "NOT QUALIFIED" on the hub and the
  tile; "Games to play to be ranked" is 0; "More info" shows the record and what was paid.
- The reward's coins show in the top bar once the HUT menu is open again, not on the Champions hub.
  The reward's pack is counted on the Store tab and listed under Unopened Packs.
- A second Champions match in one launch starts as the first.
- Evidence: agent run, protocol log `20261213-150814Z-cec096`.
- Last updated: 2026-12-13 (T-179)
