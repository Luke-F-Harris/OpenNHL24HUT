# R-012: Blaze packet header and TDF byte encoding

Task: T-043. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
How is a Blaze packet framed (header fields, sizes, byte order, message kinds, errors,
keep-alive), and how is each TDF value kind written as bytes?

## Method
Static reading only of `GAME\game-UPDATE\eboot.bin`; the game was not run and nothing
was written under the game folder.
1. Found the encoder and decoder objects from their allocation names `Heat2Encoder` and
   `Heat2Decoder`, then their function tables, then the one routine each that writes or
   reads a value of any kind.
2. Read the packet sender, receive loop and dispatcher of `Fire2Connection`, and the
   routine that builds a connection (to check it uses those two objects).
3. Extracted the layout of the metadata message with the R-007 tool.
4. Compared with the public MIT-licensed `Aim4kill/BlazeSDK` (commit `4bab6e2`) and
   `ZamboniDevelopment/Zamboni` (commit `6680843`), cloned outside the repository and
   read only. No code was copied (ADR-0008).

Tools of R-002, R-007 and R-008 under `.local\research\` (`t020\scripts\disasm.py`,
`dump.py`, `xref.py`; `t034\extract.py`; `t035\func.py`, `calls.py`, `up.py`), plus in
`.local\research\t043\`: `jt.py` (targets of a jump table), `tbl.py` (kind tables),
`slim.py` (shorter view of a disassembly), `examples.py` (the example bytes below).
Run with `python -I`.

Addresses are the binary's own (load base 0). **Confirmed** here means read in the code;
nothing in this finding has been seen on a running connection.

## Evidence

| What | Address |
|---|---|
| `Heat2Decoder` created (function table `0xa7bead0`) | `0x772fe14` |
| `Heat2Encoder` created (function table `0xa7c14a0`) | `0x7734f7b`, `0x7735113` |
| Decode a message; read one value of any kind; skip one value | `0x77241f0`; `0x7724290`; `0x7727030` |
| Encode a message; write one value of any kind | `0x7732af0`; `0x7732b60` |
| Jump tables: reader by field kind; skip by wire type; writer by field kind | `0x90b9b24`; `0x90b9b84`; `0x90b9c4c` |
| Writer's tables: field kind to wire type byte for list and map contents | `0x90b9cac`, `0x90b9d08`, `0x90b9d64` |
| Reader's two accepted-type tables | `0x9675d9c`, `0x9675d40` |
| `Fire2Connection`: build a packet; receive loop; dispatch | `0x775cab0`; `0x775cf50`; `0x775f210` |
| `Fire2Connection` connect; ping sender | `0x775f8a0`; `0x775ebf0` |
| A connection is built with these two objects and its time limits | in `0x6b76190` (`0x6b7708d`, `0x6b770d6`, `0x6b7713f`) |
| `Blaze::Fire2Metadata` description | `0xbe29510` |

## Conclusion

All numbers of more than one byte in the header are big-endian (highest byte first).

### 1. Packet
`header (16 bytes)`, then `metadata (M bytes)`, then `body (N bytes)`. Several packets
follow each other on the stream with nothing between them.

| Offset | Size | Field | Notes | Confidence |
|---|---|---|---|---|
| 0 | 4 | `N`, body length | | confirmed |
| 4 | 2 | `M`, metadata length | below 65,536; 0 means none | confirmed |
| 6 | 2 | component | | confirmed |
| 8 | 2 | command | for a notification, its notification number | confirmed (position); the notification meaning is likely |
| 10 | 3 | message number | pairs a reply with its request | confirmed |
| 13 | 1 | top 3 bits: message kind; low 5 bits: user index | | confirmed |
| 14 | 2 | written as zero | no reading of them was seen | confirmed (written); likely (ignored) |

The receive loop treats `16 + M + N` as the packet length. The largest packet the game
accepts is a setting of the connection whose value was not read.

| Kind | Meaning | Confidence |
|---|---|---|
| 0 | request | likely (the one value the game's receiver does not act on; matches older code) |
| 1 | reply | confirmed |
| 2 | notification, routed by component | confirmed |
| 3 | error reply | confirmed |
| 4 | ping | confirmed |
| 5 | ping reply | confirmed |

**Replies.** The game finds the waiting request by message number (kinds 1 and 3), not by
component or command. Whether the body is read as the normal reply or as the error reply
is decided by `errorCode` in the metadata: non-zero means error (confirmed). Which error
numbers mean what is unknown.

**Metadata** is one `Blaze::Fire2Metadata` message in the body encoding (confirmed):

| Tag | Name | Type |
|---|---|---|
| CNTX | context | uint64 |
| ERRC | errorCode | int32 |
| FLAG | flags | bit set |
| LCTX | logContext | `Blaze::LogContext` |
| MADR | movedToAddr | `Blaze::IpAddress` |
| MIID | movedTo | uint16 |
| NAME | movedToHostName | text |
| SIDN | sliverIdentity | uint32 |
| SKEY | sessionKey | text |

The game can put a session key into the metadata of its requests (confirmed in the
sender; when it does so was not established). The `moved...` fields make the game switch
to another server (likely).

**Keep-alive.** The game sends kind 4 with component 0, command 0 and no body, and
expects kind 5 (confirmed). It answers a ping from the server with kind 5 and the same
message number (confirmed). A ping reply with a non-zero `errorCode`, or none in time,
ends the connection (likely). The built-in times are 15 s of quiet before a ping and
20 s to wait for the answer; the server's settings may change them (likely).

### 2. Message body (TDF)
The body is the message's fields one after another, in the order of R-007's tables
(rising tag). No preamble and no end byte at the top level (confirmed). An empty body is
a message with no fields set.

**Field header, 4 bytes** (confirmed): 3 bytes tag, 1 byte wire type. The tag packs four
characters, 6 bits each (character code minus 32, short tags padded with value 0),
highest byte first: `SECU` is `CE 58 F5`.

**Reader rules** (confirmed): fields must come in rising tag order. A field with a tag
below the next expected one is skipped; a missing field is passed over. A field whose
wire type does not fit is skipped. A first byte of 0 ends a structure. Skipping goes at
most 50 levels deep.

**Number** (used for integers, lengths and counts; confirmed): first byte: bit 7 "more
follows", bit 6 sign, bits 0 to 5 the lowest six bits of the magnitude; each further
byte: bit 7 "more follows", bits 0 to 6 the next seven bits. Negative numbers store the
magnitude with the sign bit. The reader also reads `40` ("minus zero") as the smallest
64-bit number.

| Kind (R-007 number) | Wire type | Bytes after the header | Confidence |
|---|---|---|---|
| int8, int16, int32, int64 (16, 18, 20, 22) | 0 | number | confirmed |
| uint8, uint16, uint32 (17, 19, 21) | 0 | number, never negative | confirmed |
| uint64 (23) | 0 | number; values from 2^63 up are written as negative numbers | confirmed |
| bool (15) | 0 | one byte, 0 or 1 | confirmed |
| enumeration (5) | 0 | number, signed | confirmed |
| bit set (8) | 0 | number, unsigned 32-bit | confirmed |
| time value (14) | 0 (as a field) | number, signed 64-bit | confirmed; unit unknown |
| float (4) | 10 | 4 bytes, IEEE, big-endian | confirmed |
| text (6) | 1 | number = byte count including a final zero byte, then the UTF-8 bytes and the zero | confirmed; the count must be at least 1 |
| blob (9) | 2 | number = byte count, then the bytes | confirmed |
| message (11) | 3 | its fields, then one byte `00` | confirmed |
| list (3) | 4 | 1 byte element wire type, number = count, then the elements without headers | confirmed |
| map (2) | 5 | 1 byte key type, 1 byte value type, number = count, then key, value, key, value | confirmed |
| choice (10) | 6 | 1 byte index of the chosen field (from 0), then that field with its own header; `7F` and nothing more if none is chosen | confirmed |
| variable (7) | 7 | 1 byte present; if 1: number = type id, the value as a tagged field, then `00` | likely (framing confirmed, contents not read in detail) |
| object type (12) | 8 | two numbers: component, type (each at most 65,535) | confirmed |
| object id (13) | 9 | three numbers: component, type, then a signed 64-bit id | confirmed |
| generic (1) | 12 | as variable | likely |

In lists and maps (confirmed): a message element is its fields and `00`; a choice element
is the index byte and the tagged field, with no `00`. The game writes the element type
bytes 6, 4 and 5 for choices, lists and maps; its reader also accepts 3 there. A time
value is element type 11 inside a list or map. The skipping routine cannot pass over a
value of wire type 11, so the server should not send one in a field the game may not
know.

The game's writer may leave out an empty list or map field (confirmed); a reader must
treat a missing field as unset.

### 3. Example bytes (made by hand from these rules, not captured)

| Value | Bytes |
|---|---|
| number 0; 63; 64; -1; -64; 300 | `00`; `3F`; `80 01`; `41`; `C0 01`; `AC 04` |
| number 2130706433 | `81 80 80 F0 0F` |
| field `BID` = 7 | `8A 99 00 00 07` |
| field `NAME` = "abc" | `BA 1B 65 01 04 61 62 63 00` |
| empty text (value only) | `01 00` |
| field `MSGS`, list of "a", "b" | `B7 39 F3 04 01 02 02 61 00 02 62 00` |
| field `ATTR`, map "a" to 1 | `87 4D 32 05 01 00 01 02 61 00 01` |
| field `DATA`, blob DE AD BF | `92 1D 21 02 03 DE AD BF` |
| field `FLT` = 1.5 | `9A CD 00 0A 3F C0 00 00` |
| field `ADDR`, choice 0, message `IP` 2130706433, `PORT` 42127 | `86 49 32 06 00 DA 1B 35 03 A7 00 00 00 81 80 80 F0 0F C2 FC B4 00 8F 92 05 00` |
| ping, message number 5 | `00 00 00 00 00 00 00 00 00 00 00 00 05 80 00 00` |
| its ping reply | `00 00 00 00 00 00 00 00 00 00 00 00 05 A0 00 00` |
| request, component 9, command 7, number 1, empty | `00 00 00 00 00 00 00 09 00 07 00 00 01 00 00 00` |
| error reply to it with `errorCode` 1 | `00 00 00 00 00 05 00 09 00 07 00 00 01 60 00 00 97 2C A3 00 01` |

### 4. Compared with the MIT-licensed older code
Zamboni has no encoding of its own: its project refers to BlazeSDK's. So the comparison
is with BlazeSDK.

| Point | BlazeSDK | This game |
|---|---|---|
| Header | older `Fire` header, 12 bytes plus optional extras, 2-byte size, error code in the header. `Fire2` is named but not implemented | 16 bytes, 4-byte size, separate metadata block that carries the error code |
| Message kinds 0 to 5 | same names and numbers | same |
| Tag packing and 4-byte field header | `Heat2` | same |
| Number, text, blob, float, choice, message end byte, object type and id | `Heat2` | same |
| Wire types 0 to 11 | `Heat2Type` | same numbers; the game also has 12 (generic) |
| Element type of choices, lists and maps inside a list | writes 3 by default ("older compatibility") | writes 6, 4, 5; reads either |
| Time value | written as an integer field | same as a field; element type 11 in lists and maps |
| Variable | writer not implemented; reader expects present byte, id, value, `00` | same framing |
| Text without final zero | accepted | a count of 0 is refused; the final byte was not seen to be checked |

## Consequences
- U2 for the connection's bytes: the frame and value encoding are known from code
  (confirmed, static). T-045 gives the first captured bytes to check them against.
- T-047 to T-049 can be built from sections 1 and 2; the examples in section 3 can be
  their first tests.
- ADR-0008 stands: the header needs our own code; the body rules agree with the older
  generation closely enough to use it as a cross-check.
- Proposed for `docs/design.md`, for the owner's approval: in section 3.4, replace the
  unknown header layout and field types with a reference to this finding (confirmed,
  static), and update the "TDF encoding variant" row of the unknowns table.
- `docs/protocol.md` updated.

## Not done
- Nothing was run.
- Not established: error number values, the largest packet size, when the session key is
  sent, the meaning of the metadata flags, the contents of variable and generic values,
  and whether the game rejects any field combination beyond the rules above.
