# R-005: Encryption and certificate checks on the redirector connection

Task: T-030. Date: 2026-11-28. Time spent: 1 of 3 sessions.
Unknowns addressed: U6.

## Question
Does the redirector connection use TLS; which versions and cipher suites does the game
offer; does it verify the server certificate, and against what; what is the smallest
change that lets our server complete the handshake?

## Method
1. Decode the client hello captured in T-029 (protocol log, R-004).
2. Read, in the pinned emulator source, how the console HTTP functions set up TLS and
   certificate checking, and check the T-029 logs for the call that changes it.
3. Run a throwaway TLS responder (.NET, `.local\research\t030\`, not committed) on port
   42230 in place of the server's raw listener. It makes its own certificates in memory,
   adds nothing to the Windows certificate store, records the handshake result and the
   decrypted request locally, and answers every request with an empty HTTP error. It
   alternates between connections:
   - A: a certificate with the redirector's name, signed by our own new authority.
   - B: TLS 1.2 only, and an expired self-signed certificate for a wrong name.
4. MANUAL: the owner runs the game signed in with that responder in place.
5. Per R-002 (as amended), examine the game's own TLS code (ProtoSSL) only if the
   redirector connection does not use the console HTTP path.

## Evidence

### The client hello (decoded)
`python -I .local\research\t030\hello.py <protocol log>...` on the two T-029 protocol
logs (`20261129-021346Z-516bba.jsonl` connections 3 to 6,
`20261129-022554Z-a3bb66.jsonl` connections 3 and 4). All six hellos are 1543 bytes and
differ in their random values and the order of their extensions, not in what they offer.

| Field | Offered |
|---|---|
| Versions (supported_versions) | TLS 1.3, TLS 1.2 |
| Server name | `spring18.gosredirector.ea.com` |
| Extensions | 0 server_name, 10 supported_groups, 11 ec_point_formats, 13 signature_algorithms, 35 session_ticket, 43 supported_versions, 51 key_share |
| Groups | `11ec` X25519MLKEM768, `001d` x25519, `0017` secp256r1, `0018` secp384r1, `0019` secp521r1 |
| Key shares sent | `11ec`, `001d` |
| Signature algorithms | `0806 080b 0601 0603 0805 080a 0501 0503 0804 0809 0401 0403 0201 0203` |
| Application protocol (ALPN) | none |

46 cipher suite values, in the order sent: 45 suites and the renegotiation signal
`00ff`. Names are those of .NET's `TlsCipherSuite`.

| Family | Suites |
|---|---|
| TLS 1.3 | `1303` CHACHA20_POLY1305, `1302` AES_256_GCM, `1301` AES_128_GCM |
| ChaCha20 | `cca9` ECDHE_ECDSA, `cca8` ECDHE_RSA, `ccaa` DHE_RSA |
| AES-256 | `c030 c02c c028 c024 c014 c00a` (ECDHE), `009f 006b 0039` (DHE_RSA), `009d 003d 0035` (RSA) |
| AES-128 | `c02f c02b c027 c023 c013 c009` (ECDHE), `009e 0067 0033` (DHE_RSA), `009c 003c 002f` (RSA) |
| Camellia | `00c4 0088` (DHE_RSA 256), `00c0 0084` (RSA 256), `00be 0045` (DHE_RSA 128), `00ba 0041` (RSA 128) |
| RC4 | `c011 c007` (ECDHE), `0005` (RSA) |
| 3DES | `c012 c008` (ECDHE), `0016` (DHE_RSA), `000a` (RSA) |

### How the emulator makes the connection (source at `7077d55f`)
- The console HTTP functions are carried out by cpp-httplib on LibreSSL 4.3.1
  (`externals\CMakeLists.txt`, `externals\libressl\VERSION`). The hello is that
  library's, not the game's.
- `src\core\libraries\network\http.cpp`, `RunRealHttpRequest`: certificate checking is
  on unless the game turns the console's server-verify flag off, or the request's context
  has had `sceHttpsLoadCert` called; in either case it is switched off.
- cpp-httplib with checking off checks neither the chain nor the name
  (`httplib.h`, the block guarded by `server_certificate_verification_`).
- `sceHttpsLoadCert` only marks the context: the authorities the game passes are not
  read. `sceHttpsSetSslCallback` and `sceHttpsGetSslError` are placeholders, so a check
  the game would make in that callback never runs.
- T-029 log `20261129-021404-484Z.log`: before each redirector request (for example
  lines 1285 and 1286, 1321 and 1322, 1550 and 1551) the game registers an SSL callback
  and loads certificate authorities, and the emulator logs that the context will bypass
  certificate checks.

### Responder self-test (no game)
With the normal server started without the redirector port, curl (Windows TLS) and
`openssl s_client` completed handshakes with the responder on TLS 1.3 and TLS 1.2 and
sent requests that it recorded; curl with checking on refused certificate A as signed by
an untrusted authority. The count of the user's certificates in the Windows store was
the same before and after (106). Windows keeps a temporary key file for a certificate in
use; the responder deletes both when it stops (key folder count unchanged).

### Handshake with the game
MANUAL, two runs by the owner of `.local\research\t030\run.ps1` (it starts the server
without port 42230, runs the responder, then `run-game.ps1 -Network -Identity` and
`stop.ps1`). On screen (owner's screenshot): "NETWORK CONNECTION ISSUE", as in T-029.

| | First run | Second run |
|---|---|---|
| Responder log, in `.local\research\t030\runs\` | `20261129-025400Z` | `20261129-025819Z` |
| Emulator log, in `.local\logs\emulator\` | `20261129-025416-037Z.log` | `20261129-025833-817Z.log` |

Each run made three connections, with the same results in both:

| Connection | Certificate presented | Handshake | Negotiated | Request received |
|---|---|---|---|---|
| 1 | A: right name, our own authority | completed | TLS 1.3, `1302` | 1068 bytes, complete |
| 2 | B: self-signed, wrong name, expired | completed | TLS 1.2, `c030` | the same |
| 3 | A | completed | TLS 1.3, `1302` | the same |

- The server name received was `spring18.gosredirector.ea.com` each time.
- No alert (TLS's refusal message, with a reason code) interrupted a handshake. The only
  closing records followed our answer, and the responder read them as an ordinary close.
- After each request the responder answered HTTP 503 with an empty body.
- Both emulator logs: guard on, signed in, three `[HutNet] connect` lines to
  127.0.0.1:42230 allowed, no "SSL connection failed", no `Critical` line.
- Checked again on both kept logs: `net-report.ps1 -AllowDenied` exit 0 with the same
  4 warnings as T-029. `snapshot-game.ps1 -Compare`: unchanged (9949 files). Afterwards
  the server was stopped, no firewall rule was applied, network and identity were off,
  and no temporary key file was left.

### The request
All six were byte-for-byte the same: `POST /redirector/getServerInstance` over HTTP/1.1,
sent by DirtySDK's ProtoHttp (its User-Agent says so), asking for the connection to be
closed afterwards, with a 779-byte XML body. The root element is
`serverinstancerequest`. Its fields identify the client (title, platform, versions,
SKU), its locale and time zone offset, the signed-in online ID, the environment
(`prod`), a service name and a connection profile (`standardSecure_v4`). The
authorization code is not in it. Headers and fields are listed in `docs/protocol.md`,
section 3.

## Conclusion
- The redirector connection uses TLS: confirmed.
- Offered: TLS 1.3 and 1.2 with the 45 suites above: confirmed. A .NET server completes
  both versions: confirmed.
- Certificate verification: none takes effect on this connection in our emulator build.
  A certificate from an unknown authority and an expired one with a wrong name were both
  accepted: confirmed. The reason is that the game loads its own authorities and the
  emulator then switches checking off: confirmed from source and log.
- What the game means to check against: the authorities it passes to
  `sceHttpsLoadCert`. Their contents were not examined: unknown.
- **(a) No change needed.** No memory patch and no emulator change: the local server only
  has to speak TLS with a certificate.

## Consequences
- U6: for the redirector, redirection in the emulator alone is enough. Confirmed for
  this connection only.
- T-032: not needed (its entry passes on a note in `progress.md` citing this finding).
- T-031: TLS 1.2 and 1.3 both work, so .NET's defaults will do. The game does not check
  the certificate; the local authority T-031 specifies is still what a stricter client
  would need. On Windows, a certificate loaded with its key leaves a key file under the
  user's `AppData\Roaming\Microsoft\Crypto\Keys` unless the program deletes the key.
- This rests on emulator behavior: if a later emulator version really loads the game's
  authorities, our certificate will be refused and this question reopens.
  `emulator\PIN` fixes the version.
- The game would accept any server that receives this traffic. The redirect to
  127.0.0.1, the loopback guard and the firewall keep it on this PC.
- `docs/protocol.md` updated.
- `docs/design.md` marks the redirector's port and TLS use confirmed and its
  certificate check as not enforced (approved by the owner, 2026-11-28; the table is in
  section 4, not section 7 as R-004 says).

## Not done
- The game's own TLS code (ProtoSSL) and its built-in authorities were not located in
  the binary: the method examines them only for connections off the console HTTP path,
  and none was seen. How later connections (Blaze, gRPC services) are secured: unknown.
- What the game does with a valid redirector response: no response format is known.
