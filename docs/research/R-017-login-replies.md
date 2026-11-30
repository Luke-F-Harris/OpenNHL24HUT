# R-017: What the game reads from the login replies, and why it crashed

Task: T-053. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

**Correction (T-056, R-018):** the main menu does not ask for the
`MAIN_HUB_FEATURED_TILE_` names. It asks for four `MAIN_HUB_RECOMMENDED_` names, chosen
by a game setting; with those sent, the crash is gone. The list at `0x438D130` (section
5) belongs to another caller of the same job. What section 5 says about the dumps, the
job and the lookup holds.

## Question
Which `preAuth` reply fields and which keys of the `BlazeSDK` and `NHL_CTS_CONNECTION`
sections does the game read, where do the EA SDK's client id, client secret, redirect URL
and application id come from, and which missing item leads to the crash at binary address
`0x3BA988F`?

## Method
Static reading of the 1.60 binary; the game was not run or changed. Starting points were
the key names in the binary and the SDK messages of R-014. Also read: the two crash
dumps and one emulator log of R-014.

Tools, from `REPO`, with `$g` = `GAME\game-UPDATE\eboot.bin` (all under
`.local\research\`, not tracked): `t034\find.py $g <regex>...` (strings and what refers
to them), `t020\scripts\xref.py` and `disasm.py`, `t035\func.py` (function bounds),
`t053\fn.sh <address>...` (disassemble the function holding an address),
`t053\dumpregs.py <dump>...` (exception address and registers of a crash dump).
Addresses are the binary's own (load base 0).

Terms: the **preAuth configuration** is the list of name and value pairs in the `CONF`
field of the `preAuth` reply (the section the game asks for as `BlazeSDK`). A **placeholder**
is a made-up local value.

## Evidence

### 1. The preAuth reply handler (`0x76ee9b0`)
It belongs to the object that holds the Blaze connection (method table `0xa7ba2d0`). On a
reply without an error it copies these fields of `PreAuthResponse` (R-014 table):

| Field | Kept at (object offset) |
|---|---|
| `CONF` config | `+0x1960` |
| `CIDS` componentIds | `+0x19e0` |
| `SVER` serverVersion (also split into three numbers; no branch on them seen) | `+0x1a20` |
| `PLAT` platform | `+0x1c20` |
| `INST` serviceName | `+0x1e20` |
| `CLID` clientId | `+0x2020` |
| `RELT` releaseType | `+0x2220` |
| `NASP` personaNamespace | `+0x2420` |
| `MAID` machineId | a global |
| `QOSS` qosSettings | handed to the connection-quality part |

`ASRC`, `RSRC`, `PILD`, `ESRC` and `MINR` are not read in this function. It then reads
these keys from the preAuth configuration, keeping its own default when a key is absent:
`pingPeriod`, `defaultRequestTimeout`, `connIdleTimeout`, `nonResumableTimeoutScale`,
every key starting `Override_ProtoSSL_`, `autoReconnectEnabled`, `maxReconnectAttempts`.
Last, it sets the byte at `+0x195c`, which later readers check before asking.

Other keys looked up the same way elsewhere in the Blaze library (found by byte pattern,
so the list may be incomplete): `associationListSkipInitialSet`, `voipHeadsetUpdateRate`,
`voipSTTProfile`, `voipSTTUrl`, `voipSTTKey`, `voipTTSProvider`, `voipTTSUrl`,
`voipTTSKey`, `gameManagerPreventMultipleGameMembership`, `userManagerMaxCachedUsers`,
`cachedUserRefreshInterval`, `clientUserMetricsUpdateRate`, and keys starting
`Override_ConnApi_`, `Override_ProtoTunnel_`, `Override_QosClient_`,
`Override_ProtoHttp_`.

### 2. The lookup itself (`0x76e9aa0`, method `+0x48` of the same object)
It searches the configuration map (`+0x19b8`) by halving it, comparing names without
letter case (a lower-casing table at `0x96b0a40`). It returns whether the name was found
and, if so, the value's text. So the pairs have to be in that order (case ignored).
Whether the game's decoder sorts them itself was not read. Methods `+0x50` and `+0x60` of
the object read a number and a time value through it.

### 3. The EA SDK's settings
The class `OnlinePlatformConfigProvider` (method table `0xa64bf10`, built at `0x5105230`)
answers the SDK's questions. These methods pass a fixed key to a helper object, and the
helper (`NHL::Online::CommUtil`, method table `0xa64cc88`, method at `0x5193aa0`) asks
the lookup of section 2, returning empty text when not connected or not found. That the
provider is handed this helper was followed through the set-up code (`0x50e0b66`,
`0x50e1564`, `0x50e19aa`, `0x50f3da5`); a second place builds a provider without one
(`0x5199836`).

| Key | Method |
|---|---|
| `nucleusConnect` | `0x518c720` |
| `nucleusProxy` | `0x518c740` |
| `identityRedirectUri` | `0x518c760` |
| `consoleClientId` | `0x518c780` |
| `consoleClientSecret` | `0x518c7a0` |
| `consoleProductId` | `0x518c7c0` |
| `CLIENT_PIN_RELEASE_TYPE` (or `..._TRIAL_...`, `..._BETA_...`) | `0x518c800` |
| `projectId` | `0x518c860` |
| `MCR_HOST`, `MCR_PORT`, `mcrExternalDataSourceId` | `0x518c880`, `0x518c8a0`, `0x518c8c0` |
| `NUCLEUS_SCOPE` | `0x518c8e0` |
| `environment`, `nucleusEnvironment` | `0x518c900`, `0x518c920` |
| `eaSocialEadpPresenceLocalizationProduct` | `0x518c940` |

The game's log (R-014) complains of a missing client id, client secret and redirect URL.
That the SDK gets them from the methods above is inferred from the names; `CLID` of the
reply is kept too (accessor `0x76eab70`) and may be a second source.

**Application id.** The log says "Cannot find configuration value for key
`applicationIdentifier`" and then that no valid application id **nor** client id exists,
just before the `gcs.ea.com/application_id/` request with an empty id (code at
`0x1535187`). So the id probably follows from the client id. Not traced in code.

**Default addresses.** With no configuration downloaded, the SDK's log lists its built-in
service addresses, all outside this PC (for example `eadp.identity` =
`https://accounts.ea.com`, `eadp.identity.proxy` = `https://gateway.ea.com/proxy`).

### 4. The section NHL_CTS_CONNECTION
`0x5105060` asks for it (name at `0x5105129`) when the byte of section 1 is set. The same
class reads five keys from its map `mServerConfigMap` (`+0x160`), giving empty text when
absent: `CTS_AUTH_SERVER` (`0x518cbe0`), `CTS_SKU` (`0x518cd90`),
`CTS_XMSHD_ENVIRONMENT`, `CTS_XMSHD_APIKEY`, `CTS_XMSHD_BASE_URL` (`0x518cf40` onward).
That this map is filled from the reply is inferred from the names; the code that fills it
was not read.

### 5. The crash
- Both dumps: read of address `0x18` at binary address `0x3BA988F`, with the register
  holding the list equal to zero, in the first of three turns of the loop.
- `0x3BA988F` reads the first entry of **`FeaturedIdList`**, looked up at `0x3BA96F7` in
  the output of the job `nhl-job:online-config:featured-tiles:list:get` while the main
  menu is built. The list was missing.
- That job (`0x3C77E80`) takes the four keys `MAIN_HUB_FEATURED_TILE_1` to `_4` (listed at
  `0x438D130`), asks the data service `nhl-data:online-config:info:get` for each, turns the
  text into a number and appends it to the list.
- That service (`OnlineConfigInfo::Get`, `0x3596990`) asks the lookup of section 2. When
  **not connected**, it does not ask and answers success with empty text (which becomes 0).
  When **connected and the name is not found**, it answers an error, "Lookup failed" /
  "error retrieving server config" (`0x3596C8C`).
- This matches R-014: with an empty `preAuth` reply the game counts as connected with no
  settings, and crashed; with an error reply to `ping` it never connects, and the main
  menu works. That the error is what leaves the list missing is likely (the job's handling
  of it was not read).

The same service serves other screens with other keys (for example
`ONBOARDING_SETTINGS_MAX_DIV_EASHL`, asked at `0x3C8FF88`). With a connection open, each
key we do not send answers with that error. Which other keys matter, and whether any other
screen fails badly without them, is unknown.

## Conclusion

| Question | Answer | Confidence |
|---|---|---|
| Which `preAuth` fields are read? | `CONF`, `CIDS`, `SVER`, `PLAT`, `INST`, `CLID`, `RELT`, `NASP`, `MAID`, `QOSS` are copied by the handler | confirmed (code); which are needed: unknown |
| Which `BlazeSDK` keys are read? | the library's own keys (section 1), the provider's keys (section 3), the four featured-tile keys (section 5) and other online-configuration keys | confirmed (code) for those listed; the list is not complete |
| Which `NHL_CTS_CONNECTION` keys? | the five `CTS_` keys | confirmed that they are read; that they come from this section: likely |
| Source of the client id | key `consoleClientId` of the preAuth configuration, possibly also `CLID` | likely |
| Source of the client secret | key `consoleClientSecret` | likely |
| Source of the redirect URL | key `identityRedirectUri` | likely |
| Source of the application id | probably follows from the client id | inferred, not traced |
| What leads to the crash? | no `FeaturedIdList`, because `MAIN_HUB_FEATURED_TILE_1` to `_4` are missing from the preAuth configuration while the game is connected | the missing list: confirmed (dumps and code); the missing keys: likely |
| Which values would the game accept? | not established for any key. The code needs a number for the tile keys and the SDK a non-empty secret | unknown |

## Consequences

### Proposed reply contents (for T-054 and T-055)
All values are our own placeholders. None is known to be what EA sends; each is only
expected to get past the check that reads it, and T-056 has to show it.

`ping` reply (T-054):

| Field | Value | Evidence |
|---|---|---|
| `STIM` serverTime | the server's clock in seconds since 1970 | field of the reply type (R-014); unit inferred from the name |

`preAuth` reply (T-054):

| Field or key | Value | Evidence and what it should change |
|---|---|---|
| `CLID` | `HUTLOCAL-client-id` | section 1: copied |
| `CONF` `consoleClientId` | `HUTLOCAL-client-id` | section 3: stops "clientId is required" (likely) |
| `CONF` `consoleClientSecret` | `HUTLOCAL-client-secret` | section 3: the SDK refuses an empty one (log) |
| `CONF` `identityRedirectUri` | `http://127.0.0.1/hutlocal-redirect` | section 3: the SDK reports an empty one (log). Loopback, so a request to it stays on this PC |
| `CONF` `MAIN_HUB_FEATURED_TILE_1` to `_4` | `0` | section 5: a number; 0 is what the working offline path produces (likely) |

Pairs are sent in name order, case ignored (section 2).

Left out on purpose: `nucleusConnect` and `nucleusProxy` (addresses of EA's account
service; T-056 shows whether the SDK asks for them, T-057 would point them at this PC),
all other provider and library keys (the game keeps its defaults), and the other reply
fields (`CIDS`, `SVER`, `PLAT`, `INST`, `RELT`, `NASP`, `MAID`, `QOSS`: no evidence of a
value; the game went on without them in R-014).

`fetchClientConfig` reply (T-055): section `NHL_CTS_CONNECTION` with the five `CTS_` keys
of section 4, each with empty text: the same as absent for the code that reads them, and
no address to contact.

### Documents
- `docs\protocol.md` updated.
- For `docs\design.md` 3.3 (owner approval): the hypothesis that the SDK's settings come
  from the `preAuth` reply or the configuration is now supported by code: they are keys of
  the preAuth configuration.

## Not done
- No reply was tried with the game (T-056).
- The code that fills the `NHL_CTS_CONNECTION` map, the SDK's use of the provider's
  methods and the source of the application id were not traced.
- The format of time values (`pingPeriod` and others) was not read.
- The keys other screens ask of the online configuration were not collected.
