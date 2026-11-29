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
Pending: MANUAL run.

## Conclusion

## Consequences

## Not done
