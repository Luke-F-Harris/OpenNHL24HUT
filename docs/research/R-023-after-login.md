# R-023: What the game waits for after the login

Task: T-071. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
What does the game wait for on its "CONNECTING" screen after the login, and what are the
layouts of the requests it sends after `postAuth`?

## Method
Static reading of the 1.60 binary, the unpacked screen files of T-070
(`.local\research\t070\out\`), and the protocol and emulator logs of earlier runs. The
game is not changed and was not run for this finding.
1. Decode the requests from the protocol log:
   `dotnet run --project src\Hut.Admin -- unhandled --log <log> --show <c>.<n>`.
2. Read layouts with the tool of R-007 (`.local\research\t034\extract.py ... type`).
3. Find the screen's script, then follow its one request through the program code.
4. For each command, find the code that sends it and, where reached, its reply callback.

New tools under `.local\research\t071\`: `sends.py` (code writing a command number),
`users.py` (code building a message type), `who.py` (callers of a send), `strs.py`
(strings and references), `jt.py` (jump tables); disassembly with the T-020 tool.

## Evidence
**Confirmed**: read in a script, message description or program code, or seen in a log.
**Likely**: follows from names or structure; a deciding step was not read.
**Unknown**: not determined. "Confirmed" never means seen working in the game.

### 1. The screen
| What | Where | Confidence |
|---|---|---|
| "CONNECTING" (`TXT_CONNECTING`) is the state `LoginLoading` of `nhl/ui/features/connection/loginflow.nav`. It is left only by a success or failure event | `loginflow.nav` | confirmed |
| The events come from the answer to one program service, `nhl:online:login:attempt:update:01.00.00`. An answer marked "in progress" asks again after 1 s | `vvms/loginflow/loginflow.lua` | confirmed |
| That service calls `...attempt:update:00.01.00`, which hands a callback to the login service; success is `0x25d8790`, failure `0x25d8a60` | `0x45f19e0`, `0x25d6de0`, callback table `0xa5b42d8` | confirmed |
| The login service is the game's `LoginManager`, which runs a `LoginOperation` (`0x6b718f0`, `0x6b72ce0`) | `0x50f76a0`, `NHL::Online::ILoginService` | likely (the interface link was not read) |

### 2. The login operation
A state number at `+0xb0`, stepped by `0x6b73a00` (jump table `0x90b6a7c`) and by
callbacks.

| State | Waits for | Success | Failure | Confidence |
|---|---|---|---|---|
| 2 to 7 | account code and access token (the account calls we answer) | 8 | 16 | likely (our runs pass these: the Blaze login follows) |
| 8, 9 | the Blaze login (`BlazeLogin`) | 10 (`0x6b75340`) | 16 | confirmed; which Blaze SDK event reports success was not read |
| 10 | nothing: chooses the next step | 12, or 13 if the user object answers yes to a test or a program setting (byte `+0x29` of the object at `0xbd16648`) is off | 16 | confirmed (code); the values in our run are unknown |
| 12 | **EA Sports sign-in** (`EASOLogin::Login`, class `SportsLoginService`) | 13 (`0x6b75400`) | 16, code `0x1000a` (`0x6b75440`) | confirmed |
| 13, 14 | the object at `+0x70`, `TitleLogin` (likely; its first slot `0x513bbf0` takes the callback) | 15 (`0x6b755e0`) | 16 (`0x6b75640`) | states confirmed; the object likely |
| 15 | finished: success is reported | | | likely |
| 16 | finished: failure is reported | | | likely |

### 3. The EA Sports sign-in and empty settings
| What | Where | Confidence |
|---|---|---|
| The step takes its server address and product code (SKU) from `OnlinePlatformConfigProvider`: slot `+0x10` reads `CTS_AUTH_SERVER` (`0x518cbe0`), slot `+0x18` reads `CTS_SKU` (`0x518cd90`) | `0x6b745dc` to `0x6b74e37`, table `0xa64bfb0` | likely: the slots and the parameter names match; the object's creation was not read |
| Both come from the settings section `NHL_CTS_CONNECTION` | R-017 section 4 | likely (as there) |
| We send both as empty text | `config\client-config.jsonc`, T-055 | confirmed |
| `SportsLoginService::Login` (`0x8b58c40`) first sets the address; an empty one is refused (check `0x565cc60`) and `Login` returns -1 without calling the callback. Other empty parameters end the same way ("Invalid parameters") | `0x8b58c9c`, `0x8b5a400`, `0x8b58f87` | confirmed (code) |
| The login operation stores that return value (`0x6b74e3a`) and does not test it; it is already in state 12, whose turn of the step function does nothing | jump table entry 12 | confirmed (code) |
| With a usable address the request path starts `nv2/auth`; a time value `300000000` is set on the service first | `0x8b58cb5`, `0x6b746b9` | confirmed (written); meaning of the time likely a 300 s limit |

So if state 12 is reached, our empty settings leave the operation there for good, with no
request and no error: the screen seen.

**Is state 12 reached in our runs?** `TitleLogin` (state 14) first asks Blaze component
2089, command 3 (`getContentReportNotifications`, `0x513c3b0`). No run log holds that
request, so the operation stops before state 14: at state 12, or at state 9 if the Blaze
login is never reported. The requests that follow `postAuth` show the user is logged in
at the Blaze level, so **state 12 is likely**. The sports library's own messages are not
in the emulator log, so no log settles it. A run with the two settings filled would.

### 4. TitleLogin (what comes next)
A state number at `+0x58` (`0x513c3b0`, jump table `0x90a7f34`).

| Step | What it does | Confidence |
|---|---|---|
| 1 | `getContentReportNotifications` (2089.3). Reply `ContentReportNotificationResponse`: `NLST`, a list of messages with one text `CRNT`. No request type is described. An error reply ends `TitleLogin` (`0x513d31f` to `0x513c9f0`) | confirmed |
| 2, 3 | checks local copies of `ps4_dimecfg_na` or `_eu` and `ps4_storecfg` (`0x513cb40`); may download them | likely; transport unknown |
| 4 | a user incentives request (callback `0x513d060`) | likely; command unknown |
| end | `0x513c9f0` calls the callback's first slot, which is the **success** one of section 2, also after an error (its text says "EndFailure", with an empty message list) | confirmed (code) |

An unanswered or refused 2089.3 therefore does not fail the login. Whether steps 2 to 4
can wait without an end is unknown.

### 5. The requests after `postAuth`
From session `20261130-174053Z-687a6f`, connection 6. Request fields are as received;
reply fields are from the message description whose name matches (the pairing is
**likely**, R-007). Today every one gets error code 1, except 9.1. In the three minutes
and more of the T-058 run none was seen again except `updateHardwareFlags`.

| Request | Request fields (value seen) | Reply fields | Sent by | With a reply / with an error |
|---|---|---|---|---|
| 9.5 `getTelemetryServer` | `KEY2` use key 2 (0), `SNAM` service name (empty) | `GetTelemetryServerResponse`: `ADRS` address, `ANON`, `BKEY` key blob, `CTRY`, `DISA`, `ECCT`, `EDCT`, `FILT`, `LOC`, `MINR`, `NOOK`, `PENV`, `PORT`, `PURL`, `SDLY`, `SESS`, `SKEY`, `SPCT`, `STIM`, `SVNM` | `0x77516c0` (table `0xa7c0c88` slot `+0x20`), confirmed | unknown / unknown |
| 7.15 `getKeyScopesMap` | none | `KeyScopes`: `KSIT` map of text to `{AGKY, ENAG, KSVL map of number to number}` | `0x6bb4cc0` (statistics group list), confirmed | callback `0x6bb60d0`: goes on to build a statistics group list / skips that (`0x6bb60e8`), likely; what the caller then does is unknown |
| 9.25 `getUserOptions` | `UID` blaze id (ours) | `UserOptions`: `TMOP` telemetry opt (0 out, 1 in), `UID` | `0x51539d0`, from the crash reporter (`0x5150690`, `0x5150ad0`), confirmed | unknown / unknown |
| 9.1 `fetchClientConfig` (twice) | `CFID` (`NHL_DYNAMIC_MSG`, `NHL_DYNAMIC_ADS`) | `FetchConfigResponse`: `CONF` map of text to text | likely the dynamic message and advert managers; the sending code was not located (address unknown) | we answer an empty list; the use was not read / no error is sent |
| 9.28 `setClientState` | `MDMD` (0), `MODE` (1 menu; 0 unknown, 2 single, 3 multi), `STAT` (0 normal, 1 suspended) | no reply type found | `0x6b7bdf0` from `0x6b7b560`, confirmed | no callback is passed: both likely ignored |
| 30722.20 `updateNetworkInfo` | `INFO` network info: `ADDR` choice 2 (internal and external address, each `IP`, `PORT`, `MACI`), `NQOS` (`BWHR`, `CNFG`, `DBPS`, `NAHR`, `NATT` 5 none, `UBPS`), `NLMP` ping times (absent); `OPTS` (1; bit set, not described) | no reply type found | Blaze library, one of `0x76e9de0`, `0x76ea550`, `0x76eabc0` (likely) | unknown / unknown |
| 25.6 `getLists` | `ALST` list of `ListInfo` (`BOID`, `FLGS`, `LID {LNM, TYPE}`, `LMS`, `PNAM`, `PRID`, `PRMS`; one, `nhlRecentPlayerList`), `MXRC` (all ones), `OFRC` (0) | `Lists`: `LMAP` list of `ListMembers` (`INFO`, `MEML` members, `OFRC`, `TOCT`) | `0x513a6e0`, confirmed | unknown / unknown |
| 25.5 `getListForUser` | `BID` (our blaze id), `LID`, `MXRC`, `OFRC` | `ListMembers` as above; a member: `LMID {ATTR, CMD1, CMD2, PLAT, USER}`, `LUPT`, `TIME` | likely `0x5117be0` | unknown / unknown |
| 30722.8 `updateHardwareFlags` (twice) | `HWFG` (0, later 1; bit set, not described) | no reply type found | likely the Blaze library (`0x774a100` builds the type) | unknown / unknown |
| 2268.3 `getCustomUserCrossPlatformOptIn` | none | `GetCustomUserCrossPlatformOptInResponse`: `CPAR` reason (0 available, 1 not supported, 2 not enabled, 3 opted out), `CPST` status (0 not supported, 1 in, 2 out, 3 and 4 disabled) | likely `0x504df40` | unknown / unknown |
| 30722.13 `lookupUsers` | `LTYP` (0 by blaze id), `ULST` list of `UserIdentification` (`ID` ours, `ISPP` 1, the rest empty) | likely `UserDataResponse`: `ULST` list of `{EDAT, FLGS, USER}` | `0x6bbaf10` through `0x774ebf0`, confirmed | callback `0x6bbb910`: success reads the users; error `0x1e7802` takes its own path (`0x6bbbde0`); another error takes a third path (`0x6bbbc54`); confirmed (code), what the two error paths do was not read |

Message descriptions (address in the binary), request then reply: 9.5 `0xbe55d80`,
`0xbe55cf0`; 7.15 reply `0xbe527d0`; 9.25 `0xbe56778`, `0xbe56130`; 9.1 `0xbe55b40`,
`0xbe55b88`; 9.28 `0xbe2aba0`; 30722.20 `0xbe2af00`; 25.6 `0xbe4bf20`, `0xbe4bd28`; 25.5
`0xbe4bed8`, `0xbe4bce0`; 30722.8 `0xbe2aff0`; 2268.3 reply `0xbad45e8`; 30722.13
`0xbe29d00`, `0xbe2b350`; 2089.3 reply `0xbaca4c0`.

The login operation reads the result of none of these requests (sections 2 and 4), so
**the screen likely waits for none of them**, and for no notification beyond the ones
sent since T-058.

### 6. Beside the login: a profile request in a tight loop
- Both runs since T-058 show the game asking the console's web service for the user's
  profile (`/v1/users/<id>/profile?fields=@default,personalDetail,presence`) without
  pause: 1753 times in `20261130-174056-194Z.log`, 6011 in `20261130-172208-327Z.log`;
  none in earlier runs. Our emulator answers "not signed in". Confirmed.
- The sender is `0x510d750`; the same class reads the online setting
  `APPEAR_OFFLINE_POLL_INTERVAL` (`0x510d410`). That the missing setting makes the
  interval zero is likely.
- It is not part of the login operation as read: likely not what the screen waits for.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What ends the screen | the game's login operation reporting success or failure | confirmed; the `LoginManager` link likely |
| Which answer of ours it still lacks | the EA Sports sign-in: first a non-empty `CTS_AUTH_SERVER` and `CTS_SKU`, then a successful answer to the request it makes | likely |
| Why there is no error | an empty address makes the call return without a callback, and the return value is not tested | confirmed (code) |
| Do the requests after `postAuth` hold it | no | likely |
| What follows | `TitleLogin`, which reports success even when its first request is refused | confirmed (code) for that request |
| Request and reply layouts | section 5 | requests confirmed (seen); reply pairing likely |

Not established: the sports sign-in's request and reply; the reply handling of eight of
the requests (section 5); which Blaze event completes state 9; the user test and program
setting of state 10; whether `TitleLogin`'s later steps can wait for ever.

## Consequences
Proposed tasks (approved 2026-11-30: 1 and 2 added as T-072 and T-073, 4 noted under T-067):
1. **Spike**: the EA Sports sign-in request and reply: transport, path under `nv2/auth`,
   headers, body, the reply that fills `SportsToken`, certificate checks.
2. **Build (manual)**: answer it on loopback; set `CTS_AUTH_SERVER` to our own loopback
   address and `CTS_SKU` to a placeholder. Its run is the test of section 3: a request
   arriving shows state 12 was the stop.
3. After that run, answer tasks for whatever it shows next (`TitleLogin`, section 4).
   Answering the section 5 requests is not needed for this screen, as far as read.
4. For T-067 (online settings): add `APPEAR_OFFLINE_POLL_INTERVAL` to its list.

`docs/design.md`: no change proposed before task 1.

## Not done
- No run was made; no setting was changed.
- Reply callbacks of `getTelemetryServer`, `getUserOptions`, `updateNetworkInfo`,
  `getLists`, `getListForUser`, `updateHardwareFlags` and
  `getCustomUserCrossPlatformOptIn` were not read, and that of the two dynamic settings.
- The bit sets `OPTS` and `HWFG` and the list member attributes were not read.
