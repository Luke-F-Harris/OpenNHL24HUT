# R-024: The EA Sports sign-in request and reply

Task: T-072. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
Which request does the game make for the EA Sports sign-in after the Blaze login, and
which reply does it accept?

## Method
Static reading of the 1.60 binary, the emulator's HTTP source at the pinned commit, and
earlier findings (R-002, R-005, R-023). The game was not changed or run and no setting
was changed.
1. Start from `SportsLoginService::Login` (`0x8b58c40`, R-023 section 3) and disassemble
   its library (`0x8b49000` to `0x8b5c000`) with the T-020 tool.
2. Name the virtual calls from the pointer tables and the messages each function logs.
3. Follow the request down to the console HTTP functions, and the reply up to the login
   operation.

New tools under `.local\research\t072\`: `d.sh` (compact disassembly of a range),
`rng.py` (strings in a range), `vt.py` (pointer table slots), `ref.py` (who uses a
string, and in which table), `reach.py` (imports reached by direct calls), `imm32.py`
(code holding a number).

## Evidence
**Confirmed**: read in program code. **Likely**: follows from names or structure; a
deciding step was not read. **Unknown**: not determined. "Confirmed" never means seen
working in the game. Nothing here has been seen on a connection.

The library calls itself `odt_sports_login` (the service) and `odt_http_client` (its web
requests).

### 1. The two settings
| What | Where | Confidence |
|---|---|---|
| `CTS_AUTH_SERVER` is the base address. It is read as plain text, with no default | `0x518cbe0`; set on the service at `0x6b746b1` (service slot `+0x18`, `0x8b58b40`) | confirmed (code); that the value is the one from `fetchClientConfig`: likely (R-017) |
| An empty address is refused. A trailing `\` is removed, a `/` is added if missing, and **the whole address is turned to lower case** | `0x8b5a400` to `0x8b5aa40` | confirmed |
| No other check of the address was seen (no required scheme, host or port) | same | confirmed for that function |
| `CTS_SKU` is passed on unchanged as the product code. It only has to be non-empty | `0x518cd90`; check `0x565cc60` | confirmed |

### 2. The request
| Part | Value | Where | Confidence |
|---|---|---|---|
| Method | `GET`, no body | method 1 set at `0x8b56e50`; sent as `DoGet` `0x8b4e050`, ProtoHttp request type 1 | confirmed |
| Address | the base address followed by `nv2/auth` | `0x8b58cb5` | confirmed |
| Query | `accesstoken`, `skuid`, `locale` | `0x8b57b60` (`SetUrlParameter`, request slot `+0x88`) | confirmed; their order and percent-encoding (`0x8b55640`): likely |
| `accesstoken` value | the account access token the login operation holds | `0x6b74540` to `0x6b74790` | likely: it comes from the earlier account steps; its source was not followed to the token reply |
| `skuid` value | `CTS_SKU` | `0x6b7479a` | confirmed |
| `locale` value | a text of the platform settings object (slot `+0x08`, `0x518cbc0`); must be non-empty | `0x6b747a4` | confirmed (code); the value is unknown |
| Header | `Content-Type: text/html;charset=UTF-8` | `0x8b57b20` | confirmed |
| Other headers | what the web layers add themselves | | unknown |

`Login` needs the token, the product code and the locale non-empty; otherwise it returns
-1 without calling back (`0x8b58f87`). It returns a job number, which the login
operation keeps (`0x6b74e3a`).

### 3. Transport and certificate
| What | Where | Confidence |
|---|---|---|
| The request goes through DirtySDK's ProtoHttp on the console `sceHttp` functions, the same code as the redirector request (R-002) | `0x8b4e093` calls `0x787d1d0`; from `0x787c730` and `0x787b840` the calls reach `0x1300ec0` (`sceHttpCreateRequest2`) and `0x1303a50` (`sceHttpSendRequest`) | confirmed (code) |
| So it is HTTP/1.1, plain or TLS as the address says, carried out by the emulator's HTTP client | emulator `src\core\libraries\network\http.cpp`, `RunRealHttpRequest` | likely until seen |
| No certificate check takes effect in our build: ProtoHttp loads certificate authorities, and the emulator then turns checking off | `0x1300ec0` (`sceHttpsLoadCert`); R-005; same emulator source | likely: shown on the redirector connection, not on this one |
| The library has its own "set authority" call (`0x8b4e580`); whether the sign-in uses it does not matter here, for the reason above | | unknown |
| The emulator's loopback guard applies to this client: an address on this PC is allowed, any other is refused | same source, `PinDestination`; T-061 | confirmed (source) |

### 4. The reply the game accepts
`LoginHandler::OnResponseReceived` is `0x8b57130`. All of this section is confirmed
(code).

1. The transfer must have no error (response slot `+0x18`, tested at `0x8b57292`).
2. The status must be from 200 to 399 (`0x565cc20`).
3. All eight headers must be present and non-empty (`0x8b5731b` to `0x8b574a1`). Their
   names are matched without regard to case (`0x8b50830`, `0x8b513dc`).

| Header | Read as |
|---|---|
| `EASW-Token` | text; a second copy is percent-decoded (`0x8b56a00`) |
| `EASW-Token-Version` | text |
| `EASW-Token-Expiry-Time` | whole number, **microseconds from receipt** (below) |
| `EASW-Nucleus-Persona` | whole number; must not be -1 (`0x8b59ab8`) |
| `EASW-Nucleus-Display-Name` | text |
| `EASW-Nucleus-User` | whole number |
| `EASW-Userid` | whole number |
| `EASW-Session` | text |

The reply body is not read by this function (confirmed).

**Expiry.** The service's update (`0x8b58a00`) measures the time since the token was
stored in microseconds (timer unit set at `0x8b59c7f`) and renews the token once that
time plus a margin exceeds the number. The margin is the `300000000` the login operation
sets (`0x6b746b9`, service slot `+0x20`): 300 s. This corrects R-023 section 3, which
read it as a likely time limit. A number of 300,000,000 or less makes the game renew at
once. That the real server's number was in microseconds is not known; the code compares
it so (confirmed).

### 5. Success and failure
| What | Where | Confidence |
|---|---|---|
| The service stores the token and announces it with the job number (message `0x6c4a8b33`); without a valid reply it announces no token | `0x8b59720`, `0x8b59aa0` | confirmed |
| The game's handler checks the job number and that the local user is valid; with a token it stores it for the user and calls the success callback, otherwise the failure callback | `0x6b71420` | confirmed; which callback is which table slot: as R-023 |
| Success: the login operation goes on to state 13, then `TitleLogin` | `0x6b75400` | confirmed |
| Failure: state 16 with code `0x1000a` | `0x6b75440` | confirmed |

### 6. The renewal request (not needed with a long expiry)
`GET <base>extension?version=v2` with headers `Content-Type` (as above), `EASW-Token`
and `EASW-Version: 2.0` (`0x8b59390`, `0x8b587a0`, `0x8b58830`). Its reply handler
(`0x8b57db0`) asks for `EASW-Version` in place of `EASW-Token-Version`, and the other
seven names of section 4 (`0x8b57f9f` to `0x8b58046`); its conditions were not read.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Request | `GET <CTS_AUTH_SERVER>/nv2/auth?accesstoken=&skuid=&locale=` | confirmed (code) |
| Transport | HTTP/1.1 through the console web functions; plain or TLS | likely |
| Certificate check | none in effect in our build | likely |
| Accepted reply | status 200 with the eight `EASW-` headers; body ignored | confirmed (code) |
| `CTS_AUTH_SERVER` | a web address on this PC, for example `https://127.0.0.1:42230` | confirmed that any non-empty address is taken; that this one works: likely |
| `CTS_SKU` | any non-empty text, our placeholder | confirmed (code) |
| On success / failure | login goes on to `TitleLogin` / fails with `0x1000a` | confirmed (code) |

Not established: the locale value; headers added below this library; whether the access
token is exactly our placeholder; what the game later does with the stored token and its
fields; the renewal reply; that the game reaches this step at all (R-023 section 3).

## Consequences
Proposed for T-073 (needs owner approval where marked):
1. Serve the request on the **existing `redirector` listener** (TLS, port 42230): it
   already speaks HTTP/1.1 to this same client code with a certificate the game accepts.
   Answer `GET /nv2/auth` (any query) with status 200, `Content-Length: 0` and the eight
   headers; log anything else as today.
2. Settings: `CTS_AUTH_SERVER` = `https://127.0.0.1:42230`; `CTS_SKU` =
   `HUTLOCAL-sku`. The server should refuse to start if the address is not on this PC or
   its port is not the redirector listener's.
3. Reply values, all local placeholders from `config\hut.jsonc`: persona, user and
   account numbers and the display name from `blaze.login` (that `EASW-Nucleus-User` is
   the account number and `EASW-Userid` the Blaze number is our assumption); made-up
   token, version and session texts without `%`; expiry `2592000000000` (30 days), so no
   renewal is asked for.
4. Do not log the `accesstoken` value anywhere beyond what the protocol log already
   holds (it is our own placeholder).
5. **Design change (approved by the owner, 2026-11-30, and made)**: `docs\design.md`
   3.3 now says that the redirector listener also answers the EA Sports sign-in. No ADR
   change.

The alternative, a separate plain-HTTP listener, avoids TLS but adds a port and a
listener; not recommended.

## Not done
- No run was made. `CTS_AUTH_SERVER` and `CTS_SKU` are still sent empty.
- The `CTS_XMSHD_` settings were not examined.
- The renewal reply's conditions were not read.

## Follow-up (T-073, 2026-11-30): seen on the running game
Two agent runs with the settings of "Consequences", sessions
`20261130-202553Z-f326f9` and `20261130-202854Z-a26b94`, connection 8.

| Claim above | Seen |
|---|---|
| Method `GET` (section 2, marked confirmed) | **wrong**: the request is `POST /nv2/auth`, `Content-Length: 0`. The method number 1 or its name was misread; the code was not read again |
| Query values (their order: likely) | `accesstoken`, `locale`, `skuid` |
| `accesstoken` (likely) | the access token of our token reply |
| `locale` (unknown) | `en_US` |
| Headers (unknown beyond one) | see `docs/protocol.md`, "EA Sports sign-in" |
| Transport and certificate (likely) | TLS on the redirector listener; accepted |
| The game reaches this step (unknown) | yes |
| Reply (confirmed, code) | accepted: `getContentReportNotifications` follows, so the login went on to `TitleLogin` |
| Failure leads to `0x1000a` | with no reply: "NETWORK CONNECTION ISSUE"; the number was not seen |

The first run answered only `GET`, as proposed, and so refused the request. The server
now answers `POST` instead. The renewal request's method (section 6) was read the same
way and is doubtful. "Not done" above describes T-072.

