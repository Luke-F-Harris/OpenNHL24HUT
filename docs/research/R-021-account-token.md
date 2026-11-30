# R-021: The token request, its reply and the account calls after it

Task: T-068. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U1, U2.

## Question
What do `GrantTokenByAuthorizationCodeRequest` and `GrantTokenResponse` hold; what does
the login job read from the reply, including from a `JWS` token; which calls does it make
afterwards, and what must their replies hold for the Blaze login?

## Method
Static reading of `GAME\game-UPDATE\eboot.bin`, as in R-019; the game was not run or
changed. One earlier run was reread (protocol log session `20261130-151126Z-9dd670`,
emulator log `20261130-151129-532Z.log`).

Tools under `.local\research\`: those named in R-019, and `t068\msgs.py` (message tables
and the field names their printing functions use). Run with `python -I`.

Terms used below. A *JWT* (the `JWS` token format) is a token of three parts joined by
dots: a header and a payload (both JSON) and a signature, each in Base64. A *claim* is one
named value in the payload. A *wrapper* is a one-field protobuf message around a single
value.

Addresses are the binary's own (load base 0). Confidence is "confirmed" when read in the
code, "likely" when one step is inferred.

## Evidence

### 1. The token request and reply
| Message | Table | Serialize | Parse | Print |
|---|---|---|---|---|
| `GrantTokenByAuthorizationCodeRequest` | `0xa7d55b8` | `0x797fa70` | `0x797fe00` | `0x7981ba0` |
| `GrantTokenResponse` | `0xa7d5690` | `0x7988170` | `0x79883e0` | `0x7988ea0` |

**Request.** Package `eadp.nexus.connect.grpc.v1`. Numbers, names and types confirmed.
"Seen" fields were also read from the bytes the game sent (that session, the `account`
record of the request).

| Number | Name | Type | Seen |
|---|---|---|---|
| 1 | `clientId` | StringValue | our `preAuth` client id |
| 2 | `clientSecret` | StringValue | our `preAuth` secret |
| 3 | `code` | StringValue | the code of our account reply |
| 4 | `tokenFormat` | StringValue | `JWS` |
| 13 | `releaseType` | StringValue | `unknown` |
| 101 | `codeVerifier` | StringValue | |
| 102 | `expireIn` | Int64Value | |
| 103 | `redirectUri` | StringValue | our redirect URL |
| 104 | `salt` | StringValue | |

**Reply.** `GrantTokenResponse`. Numbers, names and types confirmed.

| Number | Name | Type |
|---|---|---|
| 1 | `accessToken` | StringValue |
| 2 | `tokenType` | StringValue |
| 3 | `expireIn` | Int64Value |
| 4 | `refreshToken` | StringValue |
| 5 | `refreshTokenExpireIn` | Int64Value |
| 6 | `idToken` | StringValue |

`Int64Value` is field 1, a number (serialize `0x1524970`; confirmed).

### 2. What the game does with the reply
| Step | Where | Fact | Confidence |
|---|---|---|---|
| The job rejects a reply without a non-empty `accessToken` ("did not contain an access token") | `0x79c6a60`, test at `0x79c6ab9` to `0x79c6b33` | | confirmed |
| The token object takes `accessToken`, `tokenType`, `expireIn`, `refreshToken` and `refreshTokenExpireIn`; no use of `idToken` was seen there | `0x79c7320` | | confirmed for that function |
| `accessToken` and `refreshToken` are each read as a JWT | `0x1579560`, called at `0x79c7490` and `0x79c79b3` | | confirmed |
| A token that expires within 300 s only logs a warning | `0x79c6cd2` to `0x79c6d42` | | confirmed |
| On success the login job continues in `requestTokenInfo` | `0x79f9110` calls `0x79e1bc0` | | confirmed |

### 3. What is read from the token
Parser `0x157bbb0`. A token is accepted when all of these hold (confirmed):

1. it has exactly two dots;
2. the first part decodes to JSON with non-empty `alg` and `kid`;
3. the second part decodes and is complete JSON (parser `0x157de00`);
4. the third part decodes to something non-empty.

The parts are decoded as Base64 in the web-address alphabet (`-` and `_`; table
`0x95f0040`, routine `0x1304d10`), and missing `=` padding is supplied. The signature is
stored, not checked, by this parser. No value of `alg` or `kid` is compared here.

Payload names the parser recognizes: `iss`, `iat`, `exp`, and `nexus` holding `cli`,
`sco`, `pid`, `pty`, `uid`, `psid`, `prd`, `ats`, `tid`, `udg`, `ipgeo`, `uif`, `dvid`,
`ausrc`, `psif`. A claim that is missing does not make the parser fail. `iat` and `exp`
are read when they are numbers.

| Use | Where | Confidence |
|---|---|---|
| `exp` is compared with the clock (the 300 s warning; renewal while logged in) | `0x79c6c2b`, `0x79dc25d` | confirmed |
| While logged in the job renews the token when it has expired, or is past half the time between two payload times (taken to be `iat` and `exp`), not more often than every 60 s | `0x79dc25d` to `0x79dc3d6` | likely |
| Whether any later part of the game reads the `nexus` claims (a persona or user id, say) | not searched | unknown |

### 4. The signature check
The game does hold one: `ValidateJwtTokenJob` (table `0xa7d5df0`) accepts `RS256` only,
asks EA's key service for the public keys (`JwkService`) and verifies the signature.

| Path | Signature checked | Where |
|---|---|---|
| A new token from the token reply | **no** | `0x79e1bc0` goes to "persist" (`0x79ebd00`) or straight to success (`0x79e8e00`) |
| A token stored by an earlier login, loaded because the sign-in code or token request failed | yes | `0x79f50e0` (callers `0x79ebfd5`, `0x79f9558`), then `0x79f98b0` calls `0x79e37a0` |
| A renewal of the token fails and the held token is to be kept | yes | `0x79de260` calls `0x79e37a0` |

The job is created only at `0x79e37a0` (the one other reference to its table, `0x79e46a0`,
is next in the table's own functions), and that function's callers are the four above.
Confirmed.

The two checked paths are guarded by the settings `eadp.authentication.useJwtToken` and
`eadp.authentication.useIdentityResilience` (`0x79e0290`, `0x79ea030`); both count as on
unless the value is `false`.

### 5. The login job after the token
`ID20LoginJob` (switch at `0x79dbfa4`; state number at object `+0x158`):

| State | Step |
|---|---|
| 2 | check environment |
| 3 | get sign-in code (`GetAuthForPs4Client`) |
| 4 | get access token (this request) |
| 5 | get token info, **only when the access token is not a readable JWT** |
| 6 | renew token |
| 7 | logged in; watches the expiry |
| 9, 10, 11, 12 | check, load, store, remove the stored token |

With a readable JWT: the token is stored on the console (state 11; a failure is logged
and does not block), the job reports success (`0x79e8e00`, which sends nothing over the
network in the calls read) and goes to state 7. So **no further account request is needed
by this job** (confirmed).

With a token that is not a readable JWT the job sends `GetTokenInfo` instead; its fields
were not read.

### 6. The Blaze side of the login
The game's console login code (`LoginStateBaseConsole`, `LoginStateMachineConsole`)
does the following before it can log in to Blaze.

**a. Settings** (`0x77c5ac0`). If it holds no parameters yet, it sends Util
`fetchClientConfig` for the section `IdentityParams` (name at `0x9529c53`). An error
reply fails the step (`0x77c8ba0`). Otherwise it goes on to ask for a PlayStation ticket
(`0x77c8d30`, four-letter request `tick`).

**b. A web request** (`0x77c5eb0`):

| Part | Content | Confidence |
|---|---|---|
| Address | the `preAuth` configuration value `nucleusConnect`, then `/connect/auth?response_type=code` (`0x77c69b5` to `0x77c69ec`) | text confirmed; that the value comes from `preAuth` likely (the same lookup slot, `+0x48`, as R-017 section 2) |
| Parameters | every pair of the parameter list as `&name=value`, percent-encoded; for `display` a value held by the connection wins when it has one | confirmed; that the list is filled from the `IdentityParams` reply is likely |
| More parameters | `client_id`, `release_type`, `ps4_env` (`prod` or `prod_qa`) | names confirmed; where the first two values come from unknown |
| Headers | `ps4_accountId: <number>` and `ps4_ticket: <text>` (format `0x9529c69`) | confirmed |
| Transport | the Blaze library's own web client (ProtoHttp) with redirects not followed | likely |

**c. The reply** the code accepts:

| Requirement | Where | Confidence |
|---|---|---|
| Status 302 or 300 | `0x77c6598` to `0x77c65b4` | confirmed (code); that the number tested is the status is likely |
| A `Location` header | `0x77c7376` to `0x77c73c4` | confirmed |
| The part before `?` equals the parameter `redirect_uri`, letter case ignored | `0x77c7adc` to `0x77c7c80` | likely |
| A query value `code` | `0x77c7cc7` | confirmed |

With a code, it is kept and the next method (`+0xc8`) is called: taken to send
Authentication `login` with it (likely; the login message belongs to T-058). Otherwise
`error` values such as `invalid_user` and `user_underage` are read.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Request fields | 9, section 1 | confirmed |
| Reply fields | 6, section 1 | confirmed |
| What the reply must hold | a non-empty `accessToken`; to avoid a further account call, in readable JWT form | confirmed |
| Signature checked on a new token | No | confirmed (code) |
| Signature checked at all | Yes, on a stored or kept token after a failure | confirmed (code) |
| Further account calls of the login job | None with a readable JWT | confirmed |
| Before the Blaze login | `fetchClientConfig` `IdentityParams`, then `GET .../connect/auth` answered by a redirect carrying a code | likely |
| Emulator change or patch | None shown to be needed | likely |

Unknown:
- Whether the console login code starts only after the account login succeeds. No run so
  far shows an `IdentityParams` request, which fits that.
- Whether the SDK's other services send requests of their own after the login.
- The request method of the web request (GET assumed), its protocol version, and whether
  its connection accepts our certificate.
- Whether the emulator supplies the ticket and account number this code asks for.
- What the EA SDK does once `nucleusConnect` has a value: its settings provider reads the
  same name (R-017 section 3, `0x518c720`).
- Whether the `nexus` claims are needed later.
- The other names `IdentityParams` should hold.

## Consequences
Proposed for T-069, **awaiting the owner's decision** (nothing is built):

1. Token reply: `accessToken` and `refreshToken` as locally made JWTs with placeholder
   values (header `alg`, `kid`; payload `iat`, `exp` far ahead; a non-empty filler as
   signature), `tokenType` `Bearer`, and long `expireIn` values. No key is needed, as
   long as no checked path is taken.
2. `preAuth` configuration: add `nucleusConnect`, pointing at this PC.
3. `config\client-config.jsonc`: add the section `IdentityParams` with `redirect_uri`
   (our loopback redirect URL) and `display`.
4. Answer `/connect/auth` with status 302 and that redirect URL with a local code.
   Recommended: on the existing account listener (ADR-0010, same certificate and port),
   which then accepts HTTP/1.1 as well as HTTP/2.

A consequence of the signature check: once a token is stored, a failing account server
would send the game down a checked path, which our unsigned token cannot pass. The
expected result is the same connection error as today (likely; not tried).

Design 3.3, proposed (owner approval): record that the token request follows the account
reply, that the game checks no signature on a new token, and that the Blaze login needs a
second web request (`nucleusConnect`).

`docs/protocol.md` updated.

## Not done
- Nothing was run.
- `GetTokenInfo`, the key service and Authentication `login` were not read.

## Follow-up: the running game (T-069, 2026-11-30)

The owner approved the proposal of "Consequences", all four parts. One run by the agent
with it: protocol log session `20261130-163026Z-755bd2`, emulator log
`20261130-163029-446Z.log`.

| Observation | Confidence |
|---|---|
| The game accepts the token reply; its log goes from state 4 to 11 (store the token) and no further account request arrives | confirmed |
| It then sends Authentication `login` (1.10) with the access token in `TOKN` and an empty `AUTH` (fields in `docs/protocol.md`) | confirmed |
| No `IdentityParams` request and no web request were sent | confirmed |
| The login gets our default error; the game shows "NETWORK CONNECTION ISSUE", OK gives the main menu, no crash | confirmed |
| After the sign-in the SDK also calls its friends, block, mute and presence services at `api.k.social.ea.com`; the name did not resolve and the login did not wait for them | confirmed |
| The SDK's log still lists its default `eadp.identity` address with `nucleusConnect` set | confirmed; that the setting changed nothing else is unknown |

A second run (session `20261130-163504Z-a828ea`, emulator log
`20261130-163506-719Z.log`), with the first run's token stored on the console, showed the
same requests. With `api.k.social.ea.com` then listed as unreachable, its strict network
report passed and the game folder was unchanged.

**Correction.** The conclusion's "Before the Blaze login ... likely" is wrong for this
path: the Blaze login needs neither `IdentityParams` nor `connect/auth`. Section 6
describes code that exists; when the game takes it is unknown. The replies built for it
(Consequences 2 to 4) have not been used.

The login's fields also differ from what R-018 expected: a token, not an authorization
code.

## Follow-up: the web sign-in replies removed (2026-11-30)

The owner decided to remove what "Consequences" 2 to 4 built (`nucleusConnect`,
`IdentityParams`, the answer to `connect/auth`, HTTP/1.1 on the account listener): no
run used it. Section 6 still describes the game's code. The removed code is in commit
`e22b21d`, should that path ever be taken.
