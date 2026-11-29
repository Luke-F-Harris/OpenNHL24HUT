# R-011: The redirector reply and how the Blaze connection is secured

Task: T-042. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U2, U6.

## Question
What reply to `getServerInstance` does the game accept, what does `secure` in it
control, and how is the following Blaze connection encrypted and its certificate
checked?

## Method
Static reading only of `GAME\game-UPDATE\eboot.bin`; the game was not run and nothing
was written under the game folder. Started from the request sender of R-002 section 3
and followed the code to the reply handling, the XML reader, the connection to the
Blaze server and the certificate checks of the game's own encryption code (ProtoSSL).

Tools of R-002, R-007 and R-010 under `.local\research\` (`t020\scripts\disasm.py`,
`xref.py`, `ps4elf.py`; `t034\find.py`, `extract.py`; `t035\func.py`, `calls.py`,
`up.py`), plus `t042\anyref.py` (finds any instruction that reads a given address).
Run with `python -I`. One look at the layout (not the values) of the game's own request
in a protocol log of R-006.

Addresses are the binary's own (load base 0). "Confirmed" here means read in the code;
nothing in this finding has been seen with the game running.

## Evidence

### 1. How the web answer is judged (function at `0x77618d0`)
- The status code is rounded down to its hundred. Only the 200 group counts as success.
- Otherwise the header `X-BLAZE-ERRORCODE` (read at `0x77628d8`) gives the error number;
  without it a general error is used. A header value of 0 is treated as success.
- On success the `Content-Type` is compared with `application/xml` and `text/xml`
  (alone or followed by `;`). In an XML body the code searches for an `<errorCode>`
  element, and a non-zero value there makes the reply an error.
- Header names are matched without regard to letter case.

### 2. How the XML is read (`XmlDecoder`, entry `0x7c69800`)
- A message is read element by element until the outer element closes; the outer
  element's name is taken from the document itself (`0x7c6a720`).
- Child elements are matched to field names without regard to letter case. An element
  that matches no field is skipped.
- A choice (exactly one of several fields, `0x7c69dc0`): with the attribute
  `member="<n>"` the field is chosen by its position in the type's table, counting from
  0, and the one child element holds its value. Without the attribute, the child
  element's name must be the field's name. The game's own request uses the first form,
  with the child named `valu`.
- True or false values: `1` or `true`, `0` or `false` (`0x7c6b40c`).
- Line breaks and spaces between elements are skipped (`0x7c69c30`). The game's own
  request has an XML declaration line, then two-space indentation and `\n` line ends.

### 3. What the game does with a decoded reply
The reply object is `Blaze::Redirector::ServerInstanceInfo` (R-007): the offsets used
by the code match that type's field table (`secure` 0x78, `certificateList` 0x148, the
chosen entry of `address` at 0x2c).

| Order | Step | Where |
|---|---|---|
| 1 | Only if there is no error and an `address` choice was set: every entry of `certificateList` is added to the trusted authorities of the game's encryption code | `0x775ba8a` to `0x775baba` |
| 2 | A non-empty `trialServiceName` is copied | `0x7759dac` |
| 3 | The address is used only if the choice is entry 0, `ipAddress` | `0x7759dd2` |
| 4 | Host: `hostname` if it is not empty; otherwise `ip` written as four dotted numbers, the highest byte first | `0x7759de4` to `0x7759e41` |
| 5 | Port is `port`; the secure flag is the reply's `secure` | `0x7759e46` to `0x7759e5c` |
| 6 | The Blaze connection (`Fire2Connection`) connects with that host, port and flag | `0x775f98c` to `0x775f9d4`, `0x1323e80` |

`addressRemaps`, `nameRemaps`, `messages` and `defaultDnsAddress` are not used on this
path. Their use elsewhere was not examined.

No code on this path compares the reply's `secure` with the `standardSecure_v4` profile
the game asked for.

### 4. What `secure` changes
The flag reaches the connection set-up (`0x1323a80`, `0x1323b40`). A non-zero value
creates the encryption state for the socket; zero creates none, and the connection
carries plain bytes. With a non-zero value the code first requires the encryption
module to be ready (`0x1323ed9` to `0x1323f1d`).

### 5. Certificate checks when `secure` is on
- Adding an authority (`0x1335a00`): the certificate may be in text (PEM) or binary
  (DER) form, at most 4,096 bytes. It is checked by the routine below
  (`0x1330810`). One whose issuer and subject are the same is accepted when its own
  signature is valid. It then joins the trusted list at `0xaa40560` without the name
  restrictions that some built-in authorities carry (`0x1335ed0`).
- On the server's certificate (in the handshake code from `0x132c950`): its validity
  dates are checked against the console clock; its common name, or else an entry of its
  alternative names, must match the host the game connected to, ignoring letter case,
  with `*` standing for one name part (`0x13327f0`); then its signature is checked
  against the trusted list.
- A switch that skips checks exists in the connection state (offset `0x1402`). Whether
  anything sets it for this connection was not examined.

Our certificates (`scripts\make-certs.ps1`) are a self-signed RSA 2048 authority and a
server certificate it signs, with the redirected host names as alternative names.

## Conclusion

| Part | Answer | Confidence |
|---|---|---|
| Status | 200 | confirmed (code) |
| Headers | `Content-Type: application/xml`; no `X-BLAZE-ERRORCODE`. Send `Content-Length` and close the connection, as the request asks | first two confirmed (code); the rest likely |
| Body | XML of `ServerInstanceInfo`; element names are the field names in lower case | confirmed (code: reader); acceptance likely |
| Choice | `<address member="0"><valu>...</valu></address>` | confirmed (code) |
| Fields needed | `address` with `ipAddress` (`ip` or `hostname`, and `port`). `secure` should always be stated | confirmed (code) for this path |
| `secure` | Off: the Blaze connection is plain. On: TLS by the game's own code | confirmed (code) |
| Certificate check when on | Dates, host name, and signature by a trusted authority | likely (routines read in part) |
| Our own authority | Can be handed to the game in `certificateList` | likely; the XML form of that list was not examined |
| Patch needed | No | likely |

**Recommended reply** (T-044). The port is a setting; 42127 is only an example.

```
<?xml version="1.0" encoding="UTF-8"?>
<serverinstanceinfo>
  <address member="0">
    <valu>
      <ip>2130706433</ip>
      <port>42127</port>
    </valu>
  </address>
  <secure>0</secure>
</serverinstanceinfo>
```

`2130706433` is 127.0.0.1. With no `hostname`, the game connects to that address
without looking up any name.

**Recommended: `secure` off.** The connection never leaves this PC, the server and the
protocol log then see the bytes directly, and it removes the certificate and TLS-version
questions. If the running game refuses a plain connection, the next step is `secure` on
with our authority in `certificateList` and a TLS listener (`tls: true`, which exists
since T-031). A memory patch is a last resort and no place for one was needed.

## Consequences
- T-044 can build the reply as above; it rests on code reading, so T-045 is where it is
  proved. The setting for `secure` stays in `config\hut.jsonc`.
- T-046 is expected to be skipped (nothing to change) if T-045 sees plain Blaze bytes.
- U6 for the Blaze connection: no emulator change or patch expected.
- The connection uses the console socket functions, so the emulator's loopback guard and
  connection log cover it (likely).
- Proposed for `docs/design.md`, for the owner's approval: in section 3.2, replace "how
  the Blaze connection is carried and encrypted" (unknown) with: chosen by the redirector
  reply's `secure` flag (confirmed, static); in section 3.4, mark the reply layout as read
  from the code.
- `docs/protocol.md` updated.

## Not done
- Nothing was run. Whether the game connects is T-045's question.
- The XML form of `certificateList`, the TLS versions and cipher suites of the game's
  own code, and which certificate name types it compares were not examined: only needed
  if `secure` has to be on.
- Whether a later step rejects a plain connection (for example a production setting in
  the login code) was not searched for.
