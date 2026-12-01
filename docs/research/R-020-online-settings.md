# R-020: Which online settings the game asks for while connected

Task: T-067. Date: 2026-11-30. Time spent: 1 of 2 sessions.
Unknowns addressed: U2.

## Question
Which names does the game ask the online-configuration lookup for (R-017 sections 2 and
5), which screen asks for each, and what happens when one is missing? Includes
`APPEAR_OFFLINE_POLL_INTERVAL` (R-023 section 6).

## Method
Static reading of the 1.60 binary, the screen files unpacked in T-036 and T-070, and
emulator logs of earlier runs. The game was not run and nothing was changed.

An **online setting** here is one name and value pair of the `preAuth` reply's
configuration (the section `BlazeSDK`). The **lookup** is the connection manager's method
at `0x76e9aa0` (method table `0xa7ba2d0`: `+0x48` text, `+0x50` number, `+0x58`
fraction, `+0x60` time, `+0x40` the whole list). The sections the game asks for with
`fetchClientConfig` are a different thing and are not covered.

Tools: LLVM `llvm-objcopy` and `llvm-objdump` (Visual Studio 2022 Build Tools), Python
3.13 and the readers of earlier tasks (`t020\scripts`, `t035`, `t081`). New scripts, all
under `.local\research\t067\`, run with `python -I`:

1. `scan.py <binary> <llvm bin folder>`: one disassembly pass over the code (37 million
   instructions). It lists calls on the connection manager (an object loaded from
   offset `0x7f8` of its owner), every call that gets a `NAME_LIKE_THIS` text in an
   argument register, and virtual calls up to offset `0x60` that get a text.
2. `scan2.py x <llvm bin folder>`: calls at method offset `+0x18` whose result goes
   straight into a number, text comparison or text length function. This finds readers
   however they build the name.
3. `ptrs.py <from> <to>`: names held in tables; `fmt.py`: names built from a pattern.
4. Search of the unpacked screen and service files for the lookup's service names.

The ways to the lookup that were found, and followed to their callers:

| Way | Code | A missing name gives |
|---|---|---|
| A. The Blaze library calls the lookup itself | R-017 section 1 and section E below | "not found"; the caller keeps its own value |
| B. The helper `ICommUtil` (class `NHL::Online::CommUtil`), method `+0x18` | `0x5193aa0`, calls the lookup at `0x5193ae7` | **empty text**, never an error and never "no value" |
| C. Two direct calls from game code | `0x504e390`, `0x5139fb0` | "not found" |
| D. The data service `nhl-data:online-config:info:get` | `0x3596990` | an **error** "Lookup failed" to the caller (while not connected: success, empty text) |

Confidence below: **confirmed** (read in the code), **likely** (one step inferred),
**unknown**. "Name" is the confidence that the game asks the lookup for it at that place.
For way B it is confirmed where the object was followed back to the helper (the account
SDK's methods, R-017; the store's entitlement reader, the presence service and the first
ping-site object, traced here through the set-up code `0x50e1564`, `0x50f3b70`), and
likely elsewhere: the call has the same shape (name in, text out), but how that object
got the helper was not traced.

"Sent" is what `blaze.pre_auth.config` of `config\hut.jsonc` holds today. Every name not
marked sent is not sent. All addresses are in the 1.60 binary.

## Evidence

### Settings that matter now
**`APPEAR_OFFLINE_POLL_INTERVAL`** (not sent). Two objects (method tables `0xa64d3c0`
and `0xa64d440`, one service built at `0x50ff690`) read it when the local user signs in
(`0x510d43a`, `0x510d65f`) and keep it as a number of seconds (until then it is -1). Missing gives empty text, so 0. Their update methods
(`0x510d390`, `0x510d570`) then send the profile request (`0x510d750`) whenever "server
time is at least last time plus interval", which with 0 is every update. A negative value
turns the repeat off (the sign-in still sends one request); a positive value N repeats
every N seconds. The server time is in seconds (`0x76e9a20`). All confirmed (code).
This explains R-023 section 6. In the logs of earlier runs the lines holding that
request's path number 1753 (`20261130-174056-194Z.log`), 3100, 8680, 62951, 5123 and
19738 (the five `20261201-` emulator logs; the 62951 are in a file of 216840 lines).

### B and C. Names read by game code
"Empty" means the helper's empty text.

| Name: read at | Asked by | When missing | Name / effect |
|---|---|---|---|
| `APPEAR_OFFLINE_POLL_INTERVAL`: `0x510d43a`, `0x510d65f` | the "appear offline" service, from sign-in on | 0: profile request on every update (above) | confirmed / confirmed |
| `HOME_TUNER_UPDATE_INTERVAL`: `0x3aad44c` | the job that builds the dynamic message list (`0x3aac860`), likely for the home screen | 0, so the tuning-file check is asked again whenever any time has passed. The code's own value 1000 is used only for "no value", which the helper never gives. Unit likely milliseconds | likely / likely (number); what is seen is unknown |
| `PING_REFRESH_FREQUENCY_MINUTES`: `0x50569c9`, `0x5056df9` | ping-site objects | the built-in 60 (set at `0x50ff5ef` for the first) is replaced by 0, and the timed refresh is off (`0x5056bf0` needs more than 0) | confirmed (first), likely (second) / likely |
| `MCR_HOST` `0x5033cf1`, `MCR_PORT` `0x5033d05`, `MCR_SECURE` `0x5033e1f`, `MCRCDN_HOST` `0x5034018`, `MCRCDN_PORT` `0x503402c`, `MCRCDN_SECURE` `0x503413f` | set-up of the Blaze components (`0x5031d90`) | host empty, port likely 0, secure off | likely / likely |
| `BLOCK_ACESS_ON_FAILED_LISENCE` (spelled so): `0x513854e` | a licence check (`0x51384c0`); screen unknown | off (only `1` turns it on) | likely / confirmed |
| `PIN_EDW_MASTER_TITLE_ID` `0x51512b6`, `PROJECT_ID_MAIN_TITLE` `0x51513a0`, `CLIENT_PIN_RELEASE_TYPE` or `CLIENT_PIN_TRIAL_RELEASE_TYPE` `0x5151509`, `PIN_SERVER_ADDRESS` `0x5151d66`, `PIN_SERVER_PORT` `0x5151e81`, `PIN_SERVER_ENV` `0x5151f7f`, `PIN_SERVER_PATH` `0x5152090` | set-up of EA's usage reporting (`0x5151280`) | empty text, port likely 0; what the reporting then does is unknown | likely / unknown |
| `GROUP_NAME` `0x8b15c51`, `PROJECT_ID_HUT` `0x8b15d5c`, `CARD_PACKS` `0x8b15e6c` (a list split at commas) | the store's reader of purchase entitlements (`NucleusInterface::ParseNucleusEntitlementInfo`, `0x8b15c10`); when it runs is unknown | empty names and an empty pack list | confirmed / unknown |
| `GAMEREPORTING_GAMETYPE_MAPPING`: `0x51b1415` | set-up of match reporting (`0x51b1390`) | likely no entries | likely / likely |
| `GAMESETUP_MODE_KEY`: `0x509dba9` | online game set-up (`0x509d2d0`) | empty text | likely / unknown |
| `HUT_MODE_<number>_GRIEFING_DISCONNECTION_DISABLED`: name built at `0x505bfd5`, read at `0x505c04c` | network match manager (`0x505bf90`) | the disconnect-abuse check is not set up (the same as `1`) | likely / confirmed |
| `GRIEFING_FREQUENCY_CHECK_SECONDS` `0x505c141`, `GRIEFING_DISCONNECTION_THRESHOLD` `0x505c1af`, `HUT_GRIEFING_FREQUENCY_CHECK_SECONDS` `0x505c227`, `HUT_MODE_<number>_GRIEFING_DISCONNECTION_THRESHOLD` `0x505c2db` | the same, read only when the name above holds a value other than 1 | 0 or not applied | likely / likely |
| `GRIEFING_DISCONNECTION_DISABLED` `0x5190bdf`, `GRIEFING_FREQUENCY_CHECK_SECONDS` `0x5190cb4`, `GRIEFING_DISCONNECTION_THRESHOLD` `0x5190d21` | network game set-up (`0x518dfb0`) | 0; effect unknown | likely / unknown |
| `ENABLE_CLUB_GOALIE_DNF`: `0x505e1de` | a player leaving a match (`0x505d370`) | off | likely / confirmed |
| `ENABLE_PROAM_SOLO_GAMEREPORT_TELEMETRY`: `0x505b84a` | match reporting (`0x505b830`) | off | likely / confirmed |
| `NETWORK_LATENCY_RECENT_STATS_SPAN_SECONDS` `0x5063b1b`, `NETWORK_STATISTIC_COLLECTION_MS_FREQUENCY` `0x5063b83`, `NETWORK_STATISTIC_MAX_POSSIBLE_PING` `0x5063be1`, `NETWORK_STATISTIC_GREEN_PING_TIMES` `0x5063c44`, `NETWORK_STATISTIC_YELLOW_PING_TIMES` `0x5063caa` | network statistics of a match (`0x5061e60`) | 0; effect unknown | likely / unknown |
| `MLAI_COLLECT_FRAME_COUNT` `0x25dabb8`, `MLAI_ENABLED` `0x25dacd2`, `0x3b1ccce` | during and after a game (`0x25daba0`, `0x25dacc0`, `0x3b1cc50`) | off (EA's collection of play data) | likely / likely |
| `MLAI_REPORT_CHANCE` `0x3b1cd8e`, `MLAI_ONLINE_GAME_TYPES` `0x3b1d802`, `MLAI_SUPRESS_USER_ID` `0x3b1e2e7`, `MLAI_COMPRESS_DATA` `0x3b1e34b` | the upload of that data after a game | 0 or an empty list | likely / likely |
| `WOC_PROMOTION_ID`: `0x3649a7e` | World of Chel arena audio (`0x36495f0`) | the answer appears unused | likely / likely |
| `eaSocialEnableGameplayNotifications` `0x527766f`, `eaSocialEnableClubMembers` `0x52776c1`, `eaSocialEnableClubPlayerActions` `0x5277713`, `eaSocialEnableMainMenu` `0x5277767` | EA social overlay (`0x5277630`) | off | likely / confirmed |
| `eaSocialHoldTimeForNotificationsSeconds` `0x527ba46`, `eaSocialBlurMode` `0x527ba7d`, `eaSocialLoggingEnabled` `0x527bad2`, `eaSocialPartyMode` `0x527bb37`, `eaSocialFirstPartyAppearOfflineSupported` `0x527bb9d`, `eaSocialEnvironmentId` `0x527bbf8` | EA social set-up (`0x527ba10`) | 0, off or empty | likely / likely |
| `RECENT_PLAYERS_ASSOCIATION_LIST_NAME`: `0x513a022` (way C) | recent players (`0x5139fb0`) | the name is not copied; what is used then is unknown | confirmed / unknown |
| `CROSSPLAY_ENABLED_HUT` `0x504e4ba`, `CROSSPLAY_SUPPORTED_HUT` `0x504e4c1`, `CROSSPLAY_ENABLED_WOC` `0x504e4aa`, `CROSSPLAY_SUPPORTED_WOC` `0x504e4b1`, looked up at `0x504e514`, `0x504e54e` (way C) | the handling of the cross-play opt-in reply after the login (`0x504df40`, R-023) | both count as no | confirmed / confirmed |

None of the names in this table is sent.

### B. Names the account SDK asks for (R-017 section 3)
Each method passes one name to the helper. A missing name gives empty text (confirmed,
code). What the SDK does then is known only for the client id, secret and redirect URL
(R-014 log: it reports them missing) and for the two addresses (the SDK has built-in
ones, R-017).

| Name: method | Sent | Name / effect |
|---|---|---|
| `consoleClientId` `0x518c780` | yes | confirmed / likely |
| `consoleClientSecret` `0x518c7a0` | yes | confirmed / likely |
| `identityRedirectUri` `0x518c760` | yes | confirmed / likely |
| `nucleusConnect` `0x518c720` (also way A, `0x77c69cd`, the unused web sign-in) | no | confirmed / likely (built-in address) |
| `nucleusProxy` `0x518c740` | no | confirmed / likely (built-in address) |
| `consoleProductId` `0x518c7c0`, `CLIENT_PIN_RELEASE_TYPE`, `CLIENT_PIN_TRIAL_RELEASE_TYPE`, `CLIENT_PIN_BETA_RELEASE_TYPE` `0x518c800`, `projectId` `0x518c860` | no | confirmed / unknown |
| `MCR_HOST` `0x518c880`, `MCR_PORT` `0x518c8a0`, `mcrExternalDataSourceId` `0x518c8c0`, `NUCLEUS_SCOPE` `0x518c8e0` | no | confirmed / unknown |
| `environment` `0x518c900`, `nucleusEnvironment` `0x518c920`, `eaSocialEadpPresenceLocalizationProduct` `0x518c940` | no | confirmed / unknown |

### D. Names asked through the data service
A missing name is an error to the asking job (confirmed, `0x3596c8c`).

| Name: where held | Asked by | Sent | When missing | Name / effect |
|---|---|---|---|---|
| 16 names `MAIN_HUB_RECOMMENDED_` + `NEW`, `NOT_RECENT`, `EXPERIENCED`, `EXPERT` + `_1` to `_4`: tables `0xa606e60`, `0xa606e80`, `0xa606ea0`, `0xa606ec0` | main menu (`0x3ba4030`; `mainmenuservices.lua`) | yes | the game crashes (R-018) | confirmed / confirmed |
| `MAIN_HUB_FEATURED_TILE_1` to `_4`: `0x438d2c9` to `0x438d2f6`, again `0x438dce7` to `0x438dd14` | view `nhl:customization:feature:featured:list:get` (`0x438ce30`), asked by the home page screen (`homepageservice.lua`) | yes | likely the same kind of failure (a missing list, R-017) | confirmed / likely |
| `EAACCESS_SUBSCRIPTION` (pointer `0xa626948`) when the user is no subscriber; `EAACCESS_GAME_OWNERSHIP` (`0xa626950`) for a subscriber outside a timed trial; chosen at `0x43ae1ff` | job `nhl-job:ea-access:user:info:get` (`0x43adfc0`), from the EA Play offer views (likely) | no | unknown | confirmed / unknown |
| the 22 `ONBOARDING_SETTINGS_ENABLED_` names below; chosen by game type at `0x3c8f720` | job `nhl-job:online-user:settings:onboarding:state:get`: the match settings screen and the in-game menu of **online** games (`gamesettingsservice.lua`, `hubmenuservice.lua`) and game set-up code (`0x259dbd0`, `0x25a0160`) | no | the job turns the visual helpers on only for the value `1` (`0x3c905f5`); whether it gets that far after an error is unknown | confirmed / unknown |
| `ONBOARDING_SETTINGS_MAX_DIV_EASHL`: `0x3c9002e` | the same job, club game types only, after the matching name above | no | unknown | confirmed / unknown |
| any name a screen passes in: views `nhl:play-online:hub:online-config:info:get` (`0x46e98d0`) and `...:shootout-config:info:get` (`0x46ea1c0`) | two screen services define a call to the first (`versusservices.lua`, `hubservices.lua`); no caller of it, and no screen file naming the second, was found. A third (`onlineshootoutservices.lua`) names a view the program does not have | no | unknown | names unknown |

The 22 names follow `ONBOARDING_SETTINGS_ENABLED_`; each has its pointer's address:
`VERSUS_COMPETITIVE` `0xa608368`, `VERSUS_CASUAL` `0xa608370`, `VERSUS_UNRANKED`
`0xa608378`, `SHOOTOUT_COMPETITIVE` `0xa608380`, `SHOOTOUT_UNRANKED` `0xa608388`, `HUT`
`0xa608390` (chosen for game type `HUT`, `0x3c8f89d`), `EASHL_SEASON` `0xa608398`,
`EASHL_SEASON_3S` `0xa6083a0`, `EASHL_PLAYOFF` `0xa6083a8`, `EASHL_PLAYOFF_3S`
`0xa6083b0`, `EASHL_DROP_IN` `0xa6083b8`, `EASHL_DROP_IN_3S` `0xa6083c0`,
`EASHL_DROP_IN_GM3ON3` `0xa6083c8`, `EASHL_CASUAL_3V3` `0xa6083d0`,
`GM3ON3_TIMEDPERIODS` `0xa6083d8`, `GM3ON3_RACEGOALS` `0xa6083e0`, `GM3ON3_UNRANKED`
`0xa6083e8`, `GM3ON3_CAMPAIGNCOOP` `0xa6083f0`, `RESORT_GAUNTLET` `0xa6083f8`,
`RESORT_PROAM` `0xa608400`, `RESORT_PROAM_SOLO` `0xa608408`, `RESORT_ONLINE_PRACTICE`
`0xa608410`.

### E. Names the Blaze library asks for
None is sent. The library keeps its own value without them (R-017;
confirmed for the six read by `0x76ee9b0`, likely for the rest). No screen asks: they are
read as the connection or a library part is set up.

| Name: call | Name |
|---|---|
| `pingPeriod` `0x76eedca`, `defaultRequestTimeout` `0x76eee32`, `connIdleTimeout` `0x76eee7f`, `nonResumableTimeoutScale` `0x76eeec1`, `autoReconnectEnabled` `0x76ef142`, `maxReconnectAttempts` `0x76ef16e` | confirmed |
| `associationListSkipInitialSet` `0x76d95bd`, `voipHeadsetUpdateRate` `0x76e8bd7`, `voipSTTProfile` `0x76dcaf3`, `voipSTTUrl` `0x76dcb15`, `voipSTTKey` `0x76dcb38`, `voipTTSProvider` `0x76dcb75`, `voipTTSUrl` `0x76dcb99`, `voipTTSKey` `0x76dcbbd` | confirmed |
| `gameManagerPreventMultipleGameMembership` `0x76f2c3f`, `userManagerMaxCachedUsers` `0x77457df`, `cachedUserRefreshInterval` `0x7745883`, `clientUserMetricsUpdateRate` `0x7753888`, `0x7753e05` | confirmed |
| every name starting `Override_ProtoSSL_` `0x76eefcf`, `Override_ConnApiAdapter_` `0x76dcce7`, `Override_DirtySessionManager_` `0x76dd684`, `Override_ConnApi_` `0x76e07bc`, `Override_ProtoTunnel_` `0x76e1072`, `Override_ProtoHttp_` `0x77568be`, `Override_QosClient_` `0x76eb755` (the whole list is walked) | confirmed |

### What the search could miss
- The pass reads instructions in address order and ignores branches. A name or the
  object moved by an unusual path is not followed.
- Way B was searched by name text (names written in capitals with underscores, and the
  `eaSocial` and SDK names) and by what happens to the answer. A reader that builds or
  looks up a name **and** keeps the answer as text, without measuring or comparing it
  next, is found only if the name is written at the call. A name in mixed or small
  letters at such a call outside the groups above could also be missed.
- Calls of way B that load the method into a register first were looked for only in the
  form of a name loaded just before a jump.
- The other places where an answer of a `+0x18` call is parsed without a written name
  were looked at by sample (event objects, a file reader, a text table) and judged not
  to be the lookup; not each one was traced.
- The connection manager was found by the offset `0x7f8`. Code that receives it another
  way and calls the lookup would be missed unless the name is written at the call.
- Screen files: only those unpacked in T-036 and T-070 were searched. Other screens may
  pass names to the views of way D.
- Names that EA's settings might hold but this program never asks for are, by nature,
  not here.

## Conclusion

| Question | Answer | Confidence |
|---|---|---|
| Which names? | the tables above, two of them built with a number (`HUT_MODE_<number>_`), and seven name prefixes | each as marked; the list may be incomplete |
| Which screen asks? | established for the main menu, the home page, the match settings and in-game menu of online games; for most others only the program part | as marked |
| What happens when missing? | by way: the library keeps its own value; the helper gives empty text (0, off or empty); the data service gives an error, which crashes the main menu for the tile names | the three rules confirmed; per name as marked |
| `APPEAR_OFFLINE_POLL_INTERVAL` | missing means interval 0 and a profile request on every update | confirmed (code), fits the logs |

Correction to R-017 section 5 and to `docs\protocol.md`: a missing name is an error only
through the data service. Most game code reads through the helper and gets empty text.
The "other caller" of the featured-tile job is the featured-list view of the home page.

## Consequences
`docs\protocol.md` updated. No design or ADR change.

Proposed follow-ups (not added; the owner decides):
1. **Build (small, config only, manual run): `APPEAR_OFFLINE_POLL_INTERVAL`.** Add it to
   `blaze.pre_auth.config` in `config\hut.jsonc`, with a comment citing this finding.
   Proposed value `-1` (no repeats); a large number of seconds such as `3600` also
   works by the code. The run shows the profile requests stop. No server code change is
   expected. Worth doing now: it removes needless work in the game and most of the
   noise in the emulator log.
2. **Before the first CPU match (M5): the match names.** In that milestone's run, check
   whether the onboarding job is asked for a HUT match; if so, send
   `ONBOARDING_SETTINGS_ENABLED_HUT` `0`. Leave the `HUT_MODE_` and `GRIEFING_` names
   unsent (the check stays off).
3. **When the store is built (M5): read when `0x8b15c10` runs** and what `GROUP_NAME`,
   `PROJECT_ID_HUT` and `CARD_PACKS` must hold, if packs go through entitlements at all
   (REQ-114: no real money).

Nothing found shows that M4 (HUT loads with a starter club) needs a further setting;
that is not proof that it needs none.

## Not done
- No run: every effect marked from code has not been watched in the game.
- Not established: the names screens pass to the play-online views; what the onboarding,
  EA Play and featured-list jobs do after the lookup error; the callers' behavior with 0
  or empty text where marked unknown; how the objects of the "likely" rows got the
  helper; which screen is behind most program parts; the values EA sends.
