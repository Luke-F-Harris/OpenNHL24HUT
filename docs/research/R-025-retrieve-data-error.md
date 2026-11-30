# R-025: The "Failed to retrieve data" message after the sign-in

Task: T-074. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
Which request after the EA Sports sign-in causes the message "Failed to retrieve data",
and which reply does the game accept for it?

## Method
1. Read the error code of the message (screenshot of the T-073 run) against the error
   script among the screen files unpacked in T-070
   (`nhl/ui/features/main/vvms/errorhandler.lua`).
2. Find the internal service by its fingerprint: hash every `nhl:` service name in the
   screen files and the 1.60 binary with common 64-bit hashes.
3. Follow that service in the binary to its Blaze request and the reply handling. Command
   names and message fields: the tool of R-007 (`.local\research\t034\extract.py`).
4. Test in the game: one agent run with only `blaze.component_reply_error_codes` of
   `config\hut.jsonc` set to `{ "2156": 0 }` (an empty success reply for that component),
   restored afterwards. Prediction made before the run: no error message, and a request
   for the legal text.

Working files under `.local\research\t074\`. No code was changed.

## Evidence
**Confirmed**: seen in a game run, or read in a script, message description or program
code. **Likely**: follows from names or structure; a deciding step was not read.
**Unknown**: not determined.

### 1. The error code
| What | Where | Confidence |
|---|---|---|
| The code is three parts: a fingerprint of the service name (16 characters), the error number in decimal (16 digits), a screen state number | `ErrorHandler:GenerateErrorCode` in `errorhandler.lua` | confirmed |
| Seen: `0A1A76FB6AE00C12-0000000000025300-0000000000000000` | session `20261130-202854Z-a26b94`, screenshot | confirmed |
| `0A1A76FB6AE00C12` is the 64-bit FNV-1 hash of `nhl:online:thirdpartyoptin:status:get:01.00.00`; no other of 1,323 names matched | search of method 2 | confirmed (match) |

### 2. The service and its screen
| What | Where | Confidence |
|---|---|---|
| The screen `OptIn` asks the service when it opens ("CONNECTING" spinner) | `features/optin/optin.nav`, `services/optinserviceadapter.lua` | confirmed |
| Status `THIRDPARTY_NOTSPECIFIED`: it asks for the legal text, then shows the opt-in screen. Any other status: it skips the screen | `optinserviceadapter.lua` | confirmed |
| A failure opens the error popup; OK leaves the screen (`out_done`) | `optin.nav` | confirmed |
| The service's program code is `0x357e030`, its result handler `0x357e590`; the service names are registered at `0x4605bb0` | binary | confirmed (code) |

### 3. The request and the reply handling
| What | Where | Confidence |
|---|---|---|
| Component 2156 is `ThirdPartyOptInComponent`: 1 `getStatus`, 2 `setStatus`, 3 `getLegalText` | name function `0x6bce6b0`, command function `0x6bce6c0` | confirmed |
| `getStatus` has no request fields (seen). Reply `ThirdPartyOptInGetSetStatusResponse`: `STTS`, a number (0 not specified, 1 opted in, 2 opted out, 3 double opt-in required) | description `0xbd18158`; the pairing: the handler reads the field at that offset (`0x6bcf9d0`) | confirmed |
| Reply without error: `STTS` 0, 1 or 2 is passed on as the same status, 3 as opted out; 4 or more is a failure | `0x6bcf9d0`, table `0x905c050` | confirmed (code) |
| Error `0xe086c` is treated as success with the status "disabled", which also skips the screen | `0x6bcf969`, strings at `0xa5f8498` | confirmed (code); how our server's error numbers map to this value is unknown |
| Errors `0x8086c` and `0x9086c` become the numbers 25301 and 25302; any other error, as ours, becomes **25300** ("general error") | `0x6bcf850`, jump table `0x909bd64`, `0x357e980` | confirmed (code) |
| `setStatus` request `ThirdPartyOptInSetStatusRequest`: `ARBV` a number, `STTS` | description `0xbd18110`; seen | fields confirmed; meaning of `ARBV` unknown (29 seen) |
| `getLegalText` reply `ThirdPartyOptInGetLegalTextResponse`: `KLSM`, a map of text to text; the screen reads two keys from it | description `0xbd181a0`, `0x357eca0` | fields confirmed; the keys the game needs were not read |

### 4. The test run
Agent run, protocol log session `20261130-204414Z-6ac475`, emulator log
`20261130-204416-827Z.log`, connection 6.

| Step | Seen |
|---|---|
| 2156.1 answered with an empty success (message 20) | 2156.3 `getLegalText` follows at once (message 21), also answered empty |
| Screen | no error message; "CONNECT WITH THE NHL" with ACCEPT and CONTINUE, the text box empty |
| CONTINUE chosen without accepting | `ping`, 2089.3 and 2180.1 again (the screen's login check), then 2156.2 with `ARBV` 29, `STTS` 2 (opted out), answered empty |
| Screen | the main menu, no error; then `fetchClientConfig` `NHL_ROSTER` |

2089.3 and 2180.1 were still refused with an error in this run, and no message appeared.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Which request causes the message | Blaze `ThirdPartyOptIn.getStatus` (2156.1), refused by our default error reply | confirmed (error code, program code and run) |
| Which reply it accepts | a success reply; an empty one reads as `STTS` 0 and leads to the opt-in screen | confirmed (run) |
| Which reply avoids any screen | success with `STTS` 2 (opted out) | confirmed (code); not seen in a run |
| Do 2089.3 or 2180.1 cause it | no | confirmed (run) |

Names learned: 2180 is `NhlStorageComponent`, command 1 `GetResortPlayers` (command
function `0x50374f0`); its reply was not studied.

## Consequences
Proposed build task (needs owner approval): **answer `ThirdPartyOptIn.getStatus`** with
`STTS` 2 (opted out: nothing is agreed to on the player's behalf). A handler in
`src\Hut.Server` with tests; a manual run showing no error message and no opt-in screen,
straight to the main menu. `setStatus` and `getLegalText` are then not asked on this path
(likely) and need no handler. No design or ADR change.

`docs/protocol.md` is updated.

## Not done
- No run with `STTS` 2: it needs a handler, which a spike does not write.
- The legal text's keys and the reply to `setStatus` were not read.
- The main menu showed a tile "GAMEPLAY UPDATE AVAILABLE" in the test run; what drives it
  was not studied (the program reads `NHL_ROSTER` at `0x513f8c0`; a link is unknown).
- Whether the Online menu and Hockey Ultimate Team open was not tried (T-060, T-040).
