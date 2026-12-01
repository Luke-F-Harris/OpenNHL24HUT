# R-015: M3 gate, the online menu opens and Hockey Ultimate Team can be selected

Task: T-060. Date: 2026-11-30. Time spent: 1 session (one run).
Unknowns addressed: U2.

## Question
With the login requests answered, does the game report an online state, reach its online
main menu and let Hockey Ultimate Team be selected, with no traffic off this PC and the
game folder unchanged?

## Method
One agent run with the `game-test` skill (AGENTS.md, "Agent game tests"), at commit
`e99846c`; no code or setting was changed. Buttons: `cross` on the title screen, `r1`
(Online tab), `cross` (Hockey Ultimate Team, highlighted), `cross` (OK). Then Close,
`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare`.

The error code on screen was read as in R-025 section 1; both of its fingerprints were
searched for among the `nhl` names of the screen files and the 1.60 binary
(64-bit FNV-1).

## Evidence
- Protocol log: session `20261130-220125Z-6776dc`.
- Emulator log: `.local\logs\emulator\20261130-220128-247Z.log`.
- Screenshots: `.local\agent-test\20261130-220125Z\`.

### On screen
| Step | Seen |
|---|---|
| Title screen, `cross` | main menu, tab FOR YOU, name `HUTPlayer`; no error, no opt-in screen; tile "GAMEPLAY UPDATE AVAILABLE" |
| `r1` | tab ONLINE: Hockey Ultimate Team (highlighted), World of Chel, Online Versus, HUT Rush, NHL Threes Online; no connection error |
| `cross` on Hockey Ultimate Team | "ERROR. Failed to retrieve data; please try again later." code `EE5982D0AECC71C6-0000000000009999-116B4CC1E2E5F859`, still shown 60 s later |
| `cross` (OK) | back on the main menu, tab FOR YOU. No crash |

No Hockey Ultimate Team screen appeared.

### Requests answered (connection numbers of the protocol log)
Redirector `getServerInstance` (5); Blaze `ping`, `preAuth`, `fetchClientConfig` (6); the
account calls `GetAuthForPs4Client` and `GrantTokenByAuthorizationCode` (7); Blaze
`login` with its two notifications, and `postAuth` (6); the EA Sports sign-in (8);
`ThirdPartyOptIn.getStatus` (6).

### Requests unhandled (answered with the default error)
From `hut-admin unhandled` on this session. Names: R-023 section 5 and R-025.

| Request | Name | Count | After selecting HUT |
|---|---|---|---|
| 9.5 | Util `getTelemetryServer` | 1 | |
| 7.15 | Stats `getKeyScopesMap` | 1 | |
| 9.25 | Util `getUserOptions` | 1 | |
| 9.28 | Util `setClientState` | 1 | |
| 30722.20 | UserSessions `updateNetworkInfo` | 1 | |
| 25.6 | AssociationLists `getLists` | 1 | |
| 25.5 | AssociationLists `getListForUser` | 1 | |
| 30722.8 | UserSessions `updateHardwareFlags` | 2 | |
| 2268.3 | NHLUtil `getCustomUserCrossPlatformOptIn` | 2 | yes |
| 30722.13 | UserSessions `lookupUsers` | 1 | |
| 2089.3 | ContentReporter `getContentReportNotifications` | 2 | yes |
| 2180.1 | NhlStorage `GetResortPlayers` | 2 | yes |

Selecting Hockey Ultimate Team sent `ping`, 2089.3, 2180.1, 2268.3 and
`fetchClientConfig` `NHL_ROSTER` (messages 26 to 30), the last answered with an empty
list; then only keep-alives. After OK, `NHL_ROSTER` was asked once more (message 35).
No request of a Hockey Ultimate Team component (such as `CardHouse`, 2148) was seen.

### The error
| What | Where | Confidence |
|---|---|---|
| The failing service is `nhl:online:content-manager:file:download:get:01.00.00` (download of a content file) | fingerprint match | confirmed (match) |
| Its screen script is the roster update one, `updaterosterservices.lua`; several mode screens use it | screen files | confirmed |
| The program reads the settings section `NHL_ROSTER` in `ContentManager::VerifyCurrentFile` (`0x513f8c0`) | binary | confirmed (code) |
| Our empty `NHL_ROSTER` is why the download fails | order of the requests | likely; not shown |
| Error number 9999; the third part `116B4CC1E2E5F859` | | meaning unknown; no name matched the third part |

### Safety checks
- `net-report.ps1` (strict): exit 0. Allowed: this PC only (ports 42230, 42127, 443).
  Refused: the router search, shown as KNOWN. The other EA names failed to resolve.
- `snapshot-game.ps1 -Compare`: unchanged (9949 files), also checked by the run.
- No `Critical` line in the emulator log.

## Conclusion
- The game reports an online state (the signed-in name, the Online tab without a
  connection error): confirmed.
- The online main menu is reached: confirmed.
- Hockey Ultimate Team can be selected: confirmed. It does **not open**: selecting it
  ends in the content download error and returns to the main menu.
- No traffic off this PC, game folder unchanged: confirmed for this run.
- **Proposed gate outcome: continue**, with the note that M3 gets the game to the door of
  Hockey Ultimate Team and not through it. The gate asks for selection, not for the mode
  to open.
- **Owner's decision (2026-11-30): not passed.** Passing requires Hockey Ultimate Team
  to open, which is stricter than the proposal and than the task's wording. T-060 stays
  open until it does.

## Consequences
- T-040 (do the HUT screens run stably) cannot reach any HUT screen while this error
  stands.
- Next task, a spike (approved by the owner, 2026-11-30, added as T-076): what the game wants from
  `NHL_ROSTER` and the content file download, and whether it can be satisfied or skipped
  on this PC. Nothing may be fetched from EA; whether the needed file is already among
  the owner's game files is part of the question.

## Not done
- Selected once; the other Online entries and Offline were not opened.
- The download service's program code and its error 9999 were not read.
- The "GAMEPLAY UPDATE AVAILABLE" tile was not selected.

## Second run: the gate passes

Date: 2026-11-30. After T-076, T-077, T-079 and T-080, at commit `daeb3b8`; no code or
setting was changed. The sections above describe the first run.

Agent run, protocol log session `20261201-000508Z-de2635` (times in UTC), emulator log
`20261201-000511-224Z.log`, screenshots `.localgent-test61201-000508Z\`.

| Step | Seen |
|---|---|
| Title screen, `cross`; `r1` | tab ONLINE, Hockey Ultimate Team highlighted; no connection error |
| `cross` on Hockey Ultimate Team | "Welcome to Hockey Ultimate Team", still shown about 45 s later; no error, no crash |

The login requests of "Requests answered" above were answered as before, and also
`fetchClientConfig` `NHL_ROSTER` and `CardHouse` 101, 819 and 5002 (`login` with 67684,
R-027).

Unhandled (answered with the default error), from `hut-admin unhandled`: 9.5, 7.15,
9.25, 9.28, 30722.20, 25.6, 25.5, 30722.13 (once each); 30722.8, 2268.3, 2089.3 and
2180.1 (twice each), named in the table above; and `CardHouse` 301 `deckInfo` (once,
after the entry).

`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0.

**Owner's decision (2026-11-30): passed.** Reaching team creation counts as Hockey
Ultimate Team opening and completes the milestone. No team exists or is saved yet.
