# R-007: Message layouts in the 1.60 binary

Task: T-034. Date: 2026-11-28. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
The binary names hundreds of request and response types. Does it also contain, for each
type, a table of its fields (tag, type, name), and for each component a table of command
numbers and names? If so, most message layouts can be read out instead of guessed.

## Method
Static reading only, of `GAME\game-UPDATE\eboot.bin`; the game is not run and nothing is
written under the game folder.
1. Pick three types of different sizes: the redirector request (its fields are known from
   T-030, which gives a check), one Authentication request, and
   `GetSquadBattlesMatchInfoRequest`.
2. Find each type's name, follow the references to nearby data, and look for regular
   tables.
3. If found, write a small extraction tool under `.local\research\t034\` and run it on
   the three types.

## Evidence

### Commands
From `REPO`, with Python 3.13 (standard library) and `llvm-objcopy` and `llvm-objdump`
of the Visual Studio Build Tools; `$g` = `GAME\game-UPDATE\eboot.bin`, `$llvm` = the
Build Tools folder `VC\Tools\Llvm\x64\bin`. The tools use `ps4elf.py` of T-020. Tools and
output are under `.local\research\t034\`, not tracked, present only on this PC.

| Purpose | Command | Output |
|---|---|---|
| Strings and what refers to them | `python -I .local\research\t034\find.py $g <pattern>...` | |
| Field tables of named types | `python -I .local\research\t034\extract.py $g $llvm type <full name>...` | `types.txt` |
| Command numbers and names | `... extract.py $g $llvm commands all` | `commands.txt` |
| Coverage of all types | `... extract.py $g $llvm survey all` | `survey-all.txt` |
| Check against the real request | `python -I .local\research\t034\compare.py types.txt <T-030 request>` | |

### How the descriptions are stored
They are not ready-made tables in the file. Code that runs once, the first time a type is
needed, writes each description into memory. The extraction tool follows that code and
records what it stores. Addresses are the binary's own (load base 0).

**A message type** (examples: `0xbe59010`, built at `0x77b63e0`):

| Offset | Content |
|---|---|
| `+0x00` | 4 bytes: kind. 4 bytes: a type number |
| `+0x08` | full name, such as `Blaze::Redirector::ServerInstanceRequest` |
| `+0x10`, `+0x28` | short name |
| `+0x20` | function that creates an object of the type |
| `+0x30` | address of the field table |
| `+0x38` | 2 bytes: number of fields |

Kinds seen: 11 message (class), 10 choice (union: exactly one of the fields is present),
3 list (element description at `+0x28`), 2 map (key at `+0x28`, value at `+0x30`),
6 text, 9 raw bytes (blob).

**A field**, 48 bytes per entry:

| Offset | Content |
|---|---|
| `+0x00` | address of the field's type description |
| `+0x08` | name, such as `blazeSDKVersion` |
| `+0x20` | 8 bytes: lowest byte 0 in those inspected; next 3 bytes the tag; upper 4 bytes the size limit of a text field, counting its end byte (inferred) |
| `+0x28` | 2 bytes: position of the value inside the object |
| `+0x10`, `+0x18` | zero or unexamined |

The **tag** is four characters packed into 24 bits, 6 bits each, each value being the
character code minus 32. `0x8B392B` is `BSDK`.

**Value names** (enumerations) are built by a call at `0x7c77770` that receives a table of
name and number pairs (32 bytes per entry, name at `+0x10`, number at `+0x18`), the
count, a type number and the full name.

**Commands.** Each component object has a table of functions: one returns
`<Name>Component`, the next turns a command number into its name; the code that creates
the object stores the component number. The tool calls the name function for every
number from 1 to 16383. For the redirector there is also a record at `0xa7b7638` giving
component 5, command 17, the path `redirector/getServerInstance` and method `POST`.

### Results
- Types: 1879 full `Blaze::` names occur; 1482 have a description (1473 messages, 9
  choices). The others were not examined (they include value names and non-messages).
- Of the 1473 messages, 1427 were read completely, 8 have no field table and 38 have at
  least one unnamed field type: 41 fields of 6430, the examples looked at being bit-flag
  sets. Every table read is in strictly rising tag order.
- Commands: 35 components with 573 named commands. Some components:

| Component | Number | Commands |
|---|---|---|
| Redirector | 5 | 4 |
| Authentication | 1 | 25 |
| Util | 9 | 23 |
| GameManager | 4 | 79 |
| CardHouse (Ultimate Team) | 2148 | 91 |
| HutGameModes | 2188 | 18 |

- A command number is not linked to its request and reply types by anything recovered
  here. By name, 367 of the 573 commands have a type `<command>Request` and 219 a type
  `<command>Response`. There are exceptions: command `getServerInstance` takes
  `ServerInstanceRequest`.

### Check against the game's own message
The 16 fields extracted for `ServerInstanceRequest`, lower-cased, are the 16 XML element
names the game sent in T-030, in the same order. The values sent for `clienttype` and
`clientplatform` are names in the extracted enumerations. `firstpartyid` is a choice,
sent as `member="2"` with a child `valu`: entry 2 (counting from 0) of the extracted
`FirstPartyId` is `persona`, tag `VALU`.

### Example 1: `Blaze::Redirector::ServerInstanceRequest` (16 fields)

| Tag | Name | Type | Limit |
|---|---|---|---|
| BSDK | blazeSDKVersion | text | 65 |
| BTIM | blazeSDKBuildDate | text | 65 |
| CLNT | clientName | text | 65 |
| CLTP | clientType | enum `Blaze::ClientType` | |
| CPLT | clientPlatform | enum `Blaze::ClientPlatformType` | |
| CSKU | clientSkuId | text | 65 |
| CVER | clientVersion | text | 65 |
| DSDK | dirtySDKVersion | text | 65 |
| ENV | environment | text | 17 |
| FPID | firstPartyId | choice `Blaze::Redirector::FirstPartyId` | |
| LOC | clientLocale | uint32 | |
| NAME | name | text | 50 |
| PLAT | platform | text | 17 |
| PROF | connectionProfile | text | 33 |
| TRIA | isTrial | bool | |
| TZOF | timeZoneOffset | int32 | |

`FirstPartyId` (all tagged VALU): 0 `pS3Ticket` blob, 1 `xboxId`
`Blaze::Redirector::XboxId`, 2 `persona` text (257).

### Example 2: `Blaze::Authentication::LoginRequest` (8 fields)

| Tag | Name | Type | Limit |
|---|---|---|---|
| ACHT | antiCheat | `Blaze::AntiCheatData` | |
| AIDS | platformInfo | `Blaze::PlatformInfo` | |
| AUTH | authCode | text | 16385 |
| COPT | crossPlatformOpt | enum `Blaze::Authentication::CrossPlatformOptSetting` | |
| CTYP | clientType | enum `Blaze::ClientType` | |
| EXTI | externalId | uint64 | |
| PRDT | productName | text | 257 |
| TOKN | accessToken | text | 16385 |

### Example 3: `Blaze::CardHouse::GetSquadBattlesMatchInfoRequest` (2 fields)

| Tag | Name | Type |
|---|---|---|
| BID | battleId | uint32 |
| UID | userId | int64 |

### Also read: the likely redirector reply
`Blaze::Redirector::ServerInstanceInfo` (8 fields). That it answers `getServerInstance`
is inferred from the name.

| Tag | Name | Type |
|---|---|---|
| ADDR | address | choice `Blaze::RedirectorFramework::ServerAddress` |
| AMAP | addressRemaps | list of `AddressRemapEntry` |
| CERT | certificateList | list of blob |
| MSGS | messages | list of text |
| NMAP | nameRemaps | list of `NameRemapEntry` |
| SECU | secure | bool |
| TSVN | trialServiceName | text (257) |
| XDNS | defaultDnsAddress | uint32 |

`ServerAddress` is a choice (tag VALU): 0 `ipAddress`
(`Blaze::RedirectorFramework::IpAddress`), 1 `xboxServerAddress`. `IpAddress`: `HOST`
hostname text (257), `IP` ip uint32, `PORT` port uint16.

## Conclusion
- **Yes.** The binary describes each message type field by field (tag, name, type, order,
  text size limits), the possible values of enumerations, and each component's command
  numbers and names: confirmed, with the redirector request checked against real traffic.
- Message layouts for Blaze can be read out instead of guessed (U2): confirmed for the
  types read.
- Not given by these tables: which type each command takes and returns (names suggest it;
  inferred), which fields the game requires, what values mean, and how a message is
  written as bytes on the Blaze connection.

## Consequences
- M3 can start from extracted layouts. The next step toward the Blaze server is a
  redirector reply built from `ServerInstanceInfo`; the XML form (element names as in the
  request) is inferred until the game accepts it.
- T-035 can list the Squad Battles and HutGameModes types with this tool. A first sight,
  left to T-035: `GetSquadBattlesMatchInfoResponse` holds points and a ranking list, and
  no lineup.
- The byte encoding of Blaze messages still has to be established (ADR-0008, M3).
- `docs/protocol.md` updated.
- Propose for `docs/design.md`: mark that layouts and command numbers are recoverable
  from the binary (U2), with the byte encoding still unknown.
- If the server code is to use these layouts, it needs its own written copy of the ones
  it implements (names, tags, types, in our own words). The full extract stays local.

## Not done
- Notification (server-initiated message) numbers and types were not read.
- The 38 messages with an unnamed field type and the 8 without a table were not pursued.
- Names outside the `Blaze::` namespace and the gRPC services were not examined.
- Command numbers above 16383, if any, were not asked for.
