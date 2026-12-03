# R-033: The three store settings

Task: T-089. Date: 2026-12-03. Time spent: 1 of 2 sessions.
Unknowns addressed: U2.

## Question
When are `GROUP_NAME`, `PROJECT_ID_HUT` and `CARD_PACKS` read, what must they hold, and do
packs need them without real money (REQ-021, REQ-114)?

An **online setting** is one name and value pair of the `preAuth` reply's configuration
(R-020). An **entitlement** is EA's record that an account owns something; a **tag** is its
short name and a **product id** the store item it belongs to.

## Method
1. Static reading of the 1.60 binary (read only). Tools: `llvm-objdump` through
   `t020\scripts\disasm.py`, `t020\scripts\ps4elf.py`, the field and command tables of
   R-007 (`t034\extract.py`, `t034\commands.txt`). Working files under
   `.local\research\t089\` and `.local\research\t109\`.
2. The protocol logs of all earlier runs (message component 1, `Authentication`), the
   emulator logs and protocol logs of T-109's two runs, and the screen files unpacked in
   T-036 and T-070.
3. Two agent game runs with a throwaway copy of the settings
   (`.local\research\t089\config\`) holding made-up values: `GROUP_NAME` `HUTGROUPQ7`,
   `PROJECT_ID_HUT` `HUTPROJECTQ7-LONG-VALUE`, `CARD_PACKS`
   `HUTTAGA|HUTPRODA,HUTTAGB|HUTPRODB,HUTTAGC`. A script (`probe.py`) read the memory of our
   own running emulator, changing nothing, to look at the object that keeps the values. The
   tracked settings and code were not changed. "Purchase NHL Points" was never selected.

| Run | Protocol log session | What happened | Checks |
|---|---|---|---|
| A | `20261203-220811Z-384b81` (under `.local\research\t089\.local\logs\`: the copied settings first pointed the server's data folder there) | reached the title screen; memory read there; closed | emulator exit 0; network report OK (strict); game folder unchanged |
| B | `20261203-221652Z-090dfe` | the emulator's video output stopped during loading, before the game connected; memory read once; the process would not close | network report OK (strict, on a copy of the run's emulator log); game folder unchanged; see "Not done" |

Addresses are the binary's own (load base 0). **Confirmed (run)**: seen with the game
running. **Confirmed (code)**: read in program code or a message description. **Likely**:
follows from these; a deciding step was not run or read. **Unknown**.

## Evidence

### 1. The reader
`NucleusInterface::ParseNucleusEntitlementInfo`, `0x8b15c10`. `NucleusInterface` is an
object of `0xe8` bytes (method table `0xa85b158`) that the commerce manager
(`OnlineManager::CommerceManager`) creates at set-up (`0x50f6ce3` to `0x50f6e02`) and keeps
at its offset `0x300`.

| Step | Code | Confidence |
|---|---|---|
| Sets a "signed in" mark (offset `0x24`); returns if the values were read before (offset `0x25`) | `0x8b15c32` to `0x8b15c3a` | confirmed (code) |
| `GROUP_NAME` is copied to `mGroupName` (offset `0x98`) | lookup at `0x8b15c51` | confirmed (code) |
| `PROJECT_ID_HUT` is copied to `mProjectId` (offset `0xc0`) | `0x8b15d5c` | confirmed (code) |
| `CARD_PACKS` is split at `,` (text at `0x95df4b3`); each part is split at its first `\|` (`0x8b16055`, helper `0x407c080`). The part before is the **tag**, the rest the **product id**; a part without `\|` is a tag with an empty product id. The pairs go into a table (offset `0x58`) | `0x8b15e6c` to `0x8b1619f` | confirmed (code) |
| Sets the "read" mark, so the values are read **once per start of the game** | `0x8b161ab` | confirmed (code) |

The lookup is R-020's way B: a missing name gives empty text. No other code refers to the
three names. No screen file unpacked so far reads these settings (two save-list screens use
an unrelated field also called `GROUP_NAME`).

### 2. When it runs
| Link | Code | Confidence |
|---|---|---|
| The reader is called only from one method of the commerce manager (`0x8b0ff00`, and the same method reached through its listener interface, `0x8b10380`). The method after it clears the "signed in" mark (`0x8b0ffb0`, `0x8b10430`) | method tables `0xa85ab10` and `0xa85ae98` | confirmed (code) |
| That listener (commerce manager + `0x28`) is put on the observer list of `PlatformConnectionMonitor` (`0x50e2238`, removed at `0x50e90cf`), next to the listener of the "appear offline" service (`0x50e26a8`), which reads its setting in the same method slot (`0x510d630`, R-020) | observer list at offset `0x38` of the monitor | confirmed (code) |
| The monitor calls that slot on every observer from `0x6b7ded0`; the monitor is itself registered as a listener of the Blaze library (`0x50f726b`) | method table `0xa75ebe0` | confirmed (code) |
| This notice is the user's **Blaze sign-in** (after the login), and the next slot the sign-out | R-020's reading of the same slot; in T-109's two runs the service sent its one profile request after the sign-in | likely |
| At the title screen, 1.5 minutes after the game had received a `preAuth` reply holding all three names, the object held nothing: both marks 0, both texts empty, table size 0. So receiving the settings does not read them | run A | confirmed (run) |
| The values in the object after a sign-in | not observed (run B failed before it) | unknown |

### 3. What the values are used for
The only user of the stored values found is `GetProductIdByTag` (two methods of
`NucleusInterface`, offsets `0x20` and `0x28` of its table). Both do nothing without the
"signed in" mark, look the given tag up in the table (not found: empty product id) and send
an `Authentication` (component 1) request:

| Method | Request | Fields filled | Confidence |
|---|---|---|---|
| `0x8b14330` | 39 `grantEntitlement2` (`GrantEntitlement2Request`) | `PRID` product id from `CARD_PACKS`, `PJID` `PROJECT_ID_HUT`, `GNAM` `GROUP_NAME`, `TAG` the tag, `PERS` from the caller, `ISSE` 1, `STAT` 1 (active), `TYPE` 6 (default) | confirmed (code) |
| `0x8b14a40` | 35 `decrementUseCount` (`DecrementUseCountRequest`) | `PRID`, `PJID`, `GNAM` as above, `ETAG` the tag, `DEUC` a count from the caller | confirmed (code) |

Who calls them:

- The commerce manager refers to `NucleusInterface` only to create and destroy it, to run
  the reader and clear the mark, and to hand it to the console store library it sets up,
  `EA::Store::Manager` (`0x8b09c6f`, kept at that object's offset `0x48`, `0x8b09cf1`).
  Confirmed (code).
- In that library, `MetaNucleusAssociation::Update` (`0x8ea7560`) calls the grant method
  (`0x8ea7996`) for an entitlement tied to a **console store product** in the store's own
  catalogue (element `nucleusassociations`), after the console reports the product.
  Reading of the conditions: likely.
- A caller of the decrement method was not found (the search covered `0x8e80000` to
  `0x8ee0000` for the obvious call shape). Unknown.
- In the protocol logs of every earlier run, the only `Authentication` request is 10
  (`login`). Neither 35 nor 39 was ever sent. Confirmed (logs).

### 4. What each must hold
| Name | Form the game expects | What EA sent | What our server must send |
|---|---|---|---|
| `GROUP_NAME` | text, up to 64 characters in the request's `GNAM` field: EA's entitlement group | unknown | nothing |
| `PROJECT_ID_HUT` | text, up to 64 characters (`PJID`) | unknown | nothing |
| `CARD_PACKS` | `tag|productId,tag|productId,...`, each up to 64 characters (`TAG`/`ETAG`, `PRID`) | unknown (which tags and product ids) | nothing |

The forms are confirmed (code); the length limits are those of the request fields, and a
longer value was not tried.

### 5. Do packs need them
| Observation | Source | Confidence |
|---|---|---|
| None of the three was in the settings of T-109's runs: their `preAuth` replies hold `consoleClientId` and `APPEAR_OFFLINE_POLL_INTERVAL` but none of the three | T-109 protocol logs | confirmed (logs) |
| Without them the pack list was shown, packs were bought with coins, opened, listed as unopened and quick sold | R-038, runs A and B | confirmed (run) |
| `GPID` of 808 `storeGetPackTypes` is not taken from a setting: the request's group, language and discount fields are set to the constant 0 | `0x41056d4` (request filled in `0x41055a0`) | confirmed (code) |
| The pack requests (808, 412, 401, 413) carry no text from these settings; component 2067 command 17 has no fields | R-038 section 2; field tables | confirmed (run; code) |
| An entitlement request needs a console store product. Our server offers none (`DIME` 0), and the emulator refuses the console store's web requests (R-004) | R-038 section 5; section 3 above | likely |

The `ENT` numbers of the pack replies ("pack entitlement id") are ours, made by the server;
they are not these entitlements (confirmed, run: R-038).

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| When are the three names read | once per start of the game, by the commerce manager, when the online connection tells its observers about the sign-in; not when the settings arrive and not when the store is opened | reader and chain: confirmed (code); that the notice is the sign-in: likely; not at `preAuth`: confirmed (run) |
| What must they hold | a group name, a project id and a list of `tag\|productId` pairs, used only to ask EA to grant or use up an entitlement. EA's values are unknown | forms: confirmed (code); values: unknown |
| What happens without them | empty texts and an empty list; nothing else changes | confirmed (code; run for the store) |
| Do coin packs need them | **No** | confirmed (run: R-038; code) |
| Is any real money needed | No. These names belong to the console-store entitlement path, which coin packs do not use | coin path: confirmed (run); the entitlement path never running with our replies: likely |

**Proposed change: none.** Do not send the three names: made-up values could only make an
entitlement request name something, and REQ-114 wants that path unused. Our server already
leaves `Authentication` 35 and 39 unanswered (refused).

## Consequences
- `docs\protocol.md` updated (T-089 entry). R-020's row for the three names ("when it runs
  is unknown", "a list split at commas") is completed by sections 1 and 2.
- Answers R-038 section 8: `GPID` 0 does not come from any of the three.
- No design or ADR change.
- **Build tasks proposed: none** (size 0). The three tasks proposed in R-038 stand as they
  are.

## Not done
- The values were not seen in memory after a sign-in, and the store was not opened with the
  three names given. Run B was meant for both; the emulator's video output stopped during
  loading (its log: the render loop waited 180 s). Its process, `nhl24.exe` 4336, then
  could not be ended (it reports as exited but Windows still lists it), which also blocks
  further game runs until the PC is restarted. The network switch was put back off with
  `scripts\stop.ps1 -KeepFirewall`; the club was not changed.
- Not established: the caller of `decrementUseCount`; the exact conditions in the console
  store library before it grants; what is in the game's own store catalogue; the replies to
  35 and 39; EA's values.
- No text in game files, logs or screens asked for any action.
