# R-019: The certificate list, the account messages and the connection

Task: T-063. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2, U6.

## Question
In what XML form does `certificateList` reach the game and does it serve the account
connection; what are the fields of `GetAuthForPs4Client` and its reply; what does the
game require of the connection?

## Method
Static reading only of `GAME\game-UPDATE\eboot.bin`; the game was not run or changed.
One earlier emulator log (R-018 "Follow-up", `20261130-031455-698Z.log`) was reread.

Tools of R-002, R-007, R-010 and R-011 under `.local\research\` (`t020\scripts`,
`t034\find.py` and `extract.py`, `t035\func.py`, `t042\anyref.py`, `t053\fn.sh`), plus
small scripts in `t063\`: `vt.py` and `vt2.py` (function pointer tables), `ser.py` (tag
bytes a serializer writes), `pr.py` (field names a printing function uses), `cases.py`
and `flow.py` (which branch does what), `cc.py` (four-letter setting codes). Run with
`python -I`.

Terms used below. *Protobuf* is the compact binary message format gRPC carries: each
field is sent as its number and a value. A *wrapper* is a one-field message around a
single value. *ProtoSSL* is the game's own encryption (TLS) code; *ALPN* is the part of
a TLS handshake where the two sides agree which protocol follows.

Addresses are the binary's own (load base 0). "Confirmed" means read in the code;
nothing new here has been seen on a connection.

## Evidence

### 1. The account request and reply
Each message class has a table of functions: size, serialize, parse and print. The
serializer gives each field's number and position in the object, the printing function
gives the name at each position, and the parser gives the type created for it.

| Message | Table | Serialize | Parse | Print |
|---|---|---|---|---|
| `GetAuthForPs4ClientRequest` | `0xa7d5408` | `0x7960390` | `0x7960a20` | `0x7964340` |
| `GetAuthResponse` | `0xa7d5450` | `0x78f3110` | `0x78f33e0` | `0x78f4830` |
| `AccessToken` | `0xa7d5090` | `0x78df7f0` | `0x78df940` | `0x78e0310` |

All three are in the package `eadp.nexus.connect.grpc.v1`. Every field is a nested
message (protobuf wire type 2), left out when it is not set.

**`GetAuthForPs4ClientRequest`** (17 fields). "Seen" is the value the SDK logged
(R-018).

| Number | Name | Type | Seen |
|---|---|---|---|
| 1 | `clientId` | StringValue | our `preAuth` client id |
| 2 | `scope` | StringValue | |
| 3 | `responseType` | StringValue | `code` |
| 4 | `redirectUri` | StringValue | our redirect URL |
| 5 | `display` | StringValue | |
| 9 | `ps4Ticket` | StringValue | the emulator's placeholder code |
| 10 | `ps4Environment` | StringValue | `prod` |
| 1041 | `codeChallenge` | StringValue | |
| 1042 | `codeChallengeMethod` | StringValue | |
| 1061 | `authenticationSource` | StringValue | |
| 1081 | `prompt` | StringValue | |
| 2011 | `registrationSource` | StringValue | |
| 2092 | `swapXo` | BoolValue | empty |
| 2392 | `locale` | StringValue | `en_US` |
| 2393 | `theme` | StringValue | |
| 2531 | `nativeUi` | BoolValue | 1 |
| 3043 | `releaseType` | StringValue | `unknown` |

**`GetAuthResponse`** (7 fields; there is no `GetAuthForPs4ClientResponse` type name in
the binary, and the request's job reads this one).

| Number | Name | Type |
|---|---|---|
| 1 | `code` | StringValue |
| 2 | `accessToken` | `AccessToken` |
| 3 | `idToken` | StringValue |
| 4 | `longLiveToken` | StringValue |
| 5 | `state` | StringValue |
| 6 | `callback` | StringValue |
| 7 | `redirectUri` | StringValue |

**`AccessToken`**: 1 `tokenValue` (StringValue), 2 `tokenType` (StringValue), 3
`expireIn` (Int64Value, type name at `0x9197a0a`).

**The wrappers** (`eadp.foundation.protobuf`):
- StringValue (table `0xa4ecc08`, serialize `0x1524e30`): field 1, the text. An empty
  text writes nothing inside the wrapper.
- BoolValue (table `0xa4ecae8`, serialize `0x1523a00`): field 1, written as the bytes
  `08 01` when true; false writes nothing.
- Int64Value: not read; field 1 as a number is assumed by analogy.

So a reply holding only a code `abc` is the bytes `0A 05 0A 03 61 62 63`.

### 2. What the game does with the reply (`0x79f28e0`)
The request's job (`WebGetAuthCodeJob`; it passes this function on at `0x79f12ac` and
`0x79f2434`) judges the answer in this order. The run of R-018 logs the same job and
its first message when the request fails.

| Order | Test | Result |
|---|---|---|
| 1 | The call itself failed | error 110, "error encountered" |
| 2 | `code` is present and not empty | success: the code is handed on |
| 3 | `redirectUri` is present and not empty | read as a web address holding the answer |
| 4 | Neither | error 110, "no error status, no auth code, no redirect uri" |

No other reply field is read in this function.

### 3. The XML form of `certificateList`
- Its type is a list of blobs (raw bytes), field `certificateList` of
  `ServerInstanceInfo` (R-007 tool, `extract.py ... type`).
- The XML reader's value routine is `0x7c6aa10` (branch table `0x90bc9f4`).
- A list (`0x7c6abd3`): every child element is one entry, read as a value, until the end
  tag that carries the list element's own name. The child's name is not checked.
- A blob (`0x7c6b0a2`): the element's text is decoded by `0x7c65650` as Base64 with the
  standard alphabet (table `0x960f530`). A text whose length is not a multiple of 4
  gives an empty result, and decoding stops at the first character outside the
  alphabet, line breaks and spaces included.
- With a second entry the list routine takes a branch that records "Unable to find
  EndElement" and then carries on (`0x7c6b9a6`). Whether that spoils the whole reply
  was not established. One entry takes no such branch.
- Each decoded entry then goes to the routine that adds a trusted authority: text (PEM)
  or binary (DER) form, at most 4,096 bytes; a self-signed one is accepted (R-011).

For one authority:

```
<certificatelist>
  <entry>BASE64-OF-THE-CERTIFICATE-ON-ONE-LINE</entry>
</certificatelist>
```

`entry` is our choice of name.

### 4. The account connection
| Fact | Where |
|---|---|
| The gRPC network handler creates the game's own HTTP/2 client, labelled `ProtoHttp2` | `0x1566219` calls `0x7876ca0` |
| That client creates a ProtoSSL connection and offers one ALPN protocol, `h2` | `0x7876d8b`, `0x7876d9c` to `0x7876daf` |
| It sends the standard HTTP/2 opening text | text `0x9676820`, used at `0x7878f02` |
| It sends `te: trailers` and `content-type: application/grpc` | text `0x953013e`, used at `0x1566299` |
| A new ProtoSSL connection allows TLS 1.2 (`0x0303`) to TLS 1.3 (`0x0304`) | defaults `0x13239ec` to `0x1323a55`, constants `0x8f82550` |
| The minimum can only be set to TLS 1.2 or 1.3 | `vmin`, `0x13355c5` |
| The default suite mask has 17 bits set; the binary names 17 suites | mask at `0x8f82560`; names `0x95fffb0` to `0x96004f0` |
| A certificate and key of the client's own are loaded only when configured | `0x156632a` to `0x1566415` |
| Global settings, when present, replace the version defaults | `0x1323a07` to `0x1323a25` |

The 17 suites are the three TLS 1.3 ones (AES-128-GCM, AES-256-GCM,
ChaCha20-Poly1305), and for TLS 1.2 ECDHE-ECDSA and ECDHE-RSA with those three,
ECDHE-ECDSA and ECDHE-RSA with AES-CBC (128 and 256), and plain RSA with AES-GCM and
AES-CBC (128 and 256).

The trusted authorities live in one list for the whole program (`0xaa40560`, R-011), and
the certificate checks are those of R-011 section 5 (dates, host name, signature). The
account connection uses the same ProtoSSL code, and in the R-018 run it failed with that
code's "CA fetch request failed" after asking for our authority by name.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| XML form of `certificateList` | An element `certificatelist` with one child element per authority holding it in Base64, no spaces or line breaks inside | confirmed (code) for one entry; acceptance by the running game likely; more than one entry unknown |
| Do its authorities serve the account connection? | Yes: one list for the program, used by the same TLS code | likely (not tried; whether anything empties the list in between was not searched) |
| Request fields | 17, table above | confirmed (code); the seven seen values agree |
| Reply fields | `GetAuthResponse`, 7 fields, table above | numbers, names confirmed; text types confirmed; `AccessToken` confirmed; `Int64Value` inside likely |
| What the reply must hold | A successful call with a non-empty `code` (field 1) | confirmed (code) for this function; that nothing later needs more is unknown |
| Protocol | TLS, ALPN `h2`, then HTTP/2 carrying gRPC | confirmed (code) |
| TLS versions | 1.2 and 1.3 | likely (defaults; overrides not traced) |
| Cipher suites | the 17 above | likely (that the mask's bits are those 17 is inferred) |
| Certificate | names `accounts.grpc.ea.com`, in date, signed by a trusted authority | confirmed (code, R-011) |
| Client certificate | Not needed unless configured; our server should not ask for one | likely |
| Emulator change or patch | None shown to be needed | likely |

Unknown:
- How the game frames and reads gRPC messages (assumed standard), which reply headers or
  trailers it insists on, and whether it accepts compressed replies (it appears to
  offer gzip; ours need not compress).
- Whether it checks which ALPN protocol the server chose.
- Which key types and signature algorithms its certificate check accepts beyond what
  R-011 read. Our RSA 2048 certificates have not been tried on its TLS code.
- What the SDK sends after a good reply, and whether it first needs the web requests of
  R-018 to answer.

## Consequences
- T-064: put the authority in the redirector reply as above (one entry, DER or PEM in
  Base64), point `accounts.grpc.ea.com` at 127.0.0.1 and name it in the certificate. No
  change to the plan.
- T-065: offer HTTP/2 over TLS 1.2 or 1.3 and do not ask for a client certificate.
- T-066: answer with `code` (field 1) only, as a StringValue, with gRPC status OK.
- `docs/protocol.md` updated.
- `docs/design.md` 3.3 (owner approval, still open from R-018): the account step's
  request is `GetAuthForPs4Client` and its reply type is `GetAuthResponse`.

## Not done
- Nothing was run (T-064 to T-066 prove it).
- Other `AuthService` messages and the other `eadp` services were not read.

## Follow-up: the running game (T-064, 2026-11-30)

Runs by the agent with the `game-test` skill, and one by the owner: title screen, X, wait.

| Authority in `certificatelist` | Result on the account connection | Protocol log session |
|---|---|---|
| Binary (DER) form in Base64, 759 or 760 bytes | refused: "CA fetch request failed", as without it | `20261130-142913Z-20e901` |
| Text (PEM) form in Base64 (the file `ca.cer` replaced for one run, then restored) | handshake complete, TLS 1.3, `h2`; the request arrives | `20261130-143323Z-3c7595` |
| PEM form, sent by the server's own code | the same | `20261130-143906Z-7a4b45` |
| The same, run by the owner (T-064 manual step) | the same | `20261130-144836Z-aa5608` |

**Correction.** Section 3 and the first conclusion say DER or PEM. Only PEM worked.
The likely reason, read in the code: the XML blob decoder sets one size field of the
blob to the length of the Base64 text (`0x7c65701`) and another to the number of bytes
decoded (`0x7c658f1`), and the redirector reply's handler passes the first to the
routine that adds the authority (`0x775bab7`). The certificate is then followed by bytes
of no meaning. In text form the routine finds the certificate between its marker lines
and ignores the rest. That the extra bytes are why DER fails is inferred: the binary
parser was not read to its end.

Confirmed by these runs: the list's XML form for one entry; that its authorities serve
the account connection; ALPN `h2`; TLS 1.3; our RSA 2048 certificates. With no reply the
game gives up after 30 s (`FoundationError(1004)`), shows "NETWORK CONNECTION ISSUE",
and OK gives the main menu. Each run's strict network report passed and the game folder
was unchanged.

## Follow-up: the account reply (T-066, 2026-11-30)

One run by the agent with the reply of "Consequences" (status OK, `GetAuthResponse` with
`code` only). Protocol log session `20261130-151126Z-9dd670`, emulator log
`20261130-151129-532Z.log`.

| Observation | Confidence |
|---|---|
| The game accepts the reply: its log says "onAuthCodeResponse: hasCode" | confirmed |
| It then calls `TokenService/GrantTokenByAuthorizationCode` on the same connection, with our code, client id and secret, and `tokenFormat` `JWS` | confirmed |
| Answered "not implemented", its login job fails at "Get access token" and no Blaze login follows | confirmed |
| That a Blaze login would follow once this call is answered | unknown: further calls may come first |

The strict network report passed and the game folder was unchanged.

### Proposed follow-up (not added)
| Step | Type | Content |
|---|---|---|
| a | spike | Static, by the method of this finding: the fields of `GrantTokenByAuthorizationCodeRequest` and `GrantTokenResponse`; what the login job reads from the reply, including what it expects inside a `JWS` token; which calls the job makes after it (its further states), and their layouts |
| b | build (manual) | Answer the calls that step a shows are needed, with local placeholder values, until a run shows the Blaze login |

Approved by the owner 2026-11-30: steps a and b are T-068 and T-069.
