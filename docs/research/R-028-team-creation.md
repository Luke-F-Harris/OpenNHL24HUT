# R-028: What Hockey Ultimate Team team creation needs

Task: T-081. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
Which screens and requests does team creation use, which replies does the game accept,
and are the empty stock lists enough?

## Method
1. Static reading of the screen files unpacked in T-070
   (`ultimateteam__ultimateteam.nav`, `creationflow.nav`, `nameyourteam.nav`,
   `nameyourteam.lua`, `hutnameyourteamservices.lua`, `starterpackteampreview*`,
   `starterpack*`, `welcome.lua`, `hutuserinfo.lua`) and of the service definitions
   unpacked in T-036 (`service-defs ... ut__user_team.json`).
2. Static reading of the 1.60 binary with the tools of R-008, R-017 and R-027: from the
   job names to their handlers, the command objects and the reply handlers. Message
   fields: `t034\extract.py ... type Blaze::CardHouse::<name>`; error names:
   `t079\errnames.py`. New small tools and output in `.local\research\t081\`
   (`sref.py`: who refers to a text; `reg.py`: job name to handler).
3. One agent run with the `game-test` skill. **No setting and no code was changed.**
   The skill's picture does not show the emulator's on-screen keyboard, so a script of
   the session sent the emulator's own hotkey `lalt, f12`
   (`hotkey_screenshot_with_overlays`, `user\input_config\global.ini`) to the test
   game's window.

Addresses are the binary's own (load base 0). Confidence: **confirmed** (seen in a game
run, or read in a script or program code; each row says which), **likely** (follows from
names or structure; a deciding step was not read), **unknown**.

## Evidence

### 1. The screens, in order
Scripts: `creationflow.nav` unless named.

| Screen | Leads to | Run | Confidence |
|---|---|---|---|
| Welcome to Hockey Ultimate Team (`onboarding/welcome`) | cross: name screen. The state has no "back" | seen; circle did nothing | confirmed (script, run) |
| Name your team (`nameyourteam.nav`): team name, abbreviation, "Open starter pack" | circle: leaves HUT; success: starter pack | seen; both | confirmed (script, run) |
| On-screen keyboard (the console's, drawn by the emulator) | back to the name screen | seen, used | confirmed (run) |
| Popups of the name screen: error; "account limit reached"; ban; text under a field | error popup: out of HUT | error popup seen | confirmed (script); others not reached |
| Starter pack (`starterpackteampreview.nav`, then `starterpack.nav`: open, reveal cards, "build team", a 1 s spinner) | team preview | not reached | confirmed (script) |
| Team preview (`teampreview.nav`), with card profile | tutorial popup | not reached | confirmed (script) |
| Popup "welcome to HUT": tutorial or skip | objectives screen, or the hub | not reached | confirmed (script) |
| Hub, after the main-menu messages | | not reached | confirmed (script) |
| Only for other entry statuses: invalid-team popup, old-console warning, data-transfer screens | name screen | not reached | confirmed (script) |

`ultimateteam.nav` enters this flow for `evt_user_team_not_found` (what we cause with
67684, R-027), `evt_invalid_team`, `..._transfer_available` and `evt_gen4_warning`.

### 2. Name screen: what it needs and checks
| What | Where | Confidence |
|---|---|---|
| Its data (`nhl:ut:user-team:create:info:get`: logo, jerseys, default name and abbreviation, length limits) comes from the favourite-team data service, not from a request | view handler `0x4c2a300`; no request seen | confirmed (code, run) |
| Name: letters, digits and spaces; at least 5, at most 15 characters. Abbreviation: exactly 3, no other signs, shown in capitals | `nameyourteam.lua`; the numbers seen on screen | confirmed (script, run) |
| A name with too many digits in its first seven characters is refused in the program, before any request (`NUMBERS_IN_FIRST_SEVEN`) | `0x4c297a0` | confirmed (code); exact rule not read |
| "Open starter pack" is selectable only when both fields pass | | confirmed (script, run) |
| Telemetry events of the screen send no request to us | job `0x411a290`; none seen | likely |

### 3. Creating the team: `CardHouse` 101 `login` again
The job `nhl-job:ut:user-team:create:info:add` (`0x4119cd0`) sends the same command as
the entry, with other values.

| Field | At the entry (run) | At "Open starter pack" (run; code `0x4119cd0`) |
|---|---|---|
| `CP` (createPlayer) | 0 | **1** |
| `NAME` (teamName) | empty | the typed name |
| `TMAB` (teamAbbr) | empty | the abbreviation |
| `TMCT` (creationContext) | 0 | 0 (`TC_CONTEXT_HUT`); 1 for short sessions |
| `FTID`, `UID` | favourite team, our user number | the same |

The reply handler is `0x407f290` (its tree of comparisons from `0x407f337`):

| Reply | Number sent | Name | What the game does | Confidence |
|---|---|---|---|---|
| success | | | status `OK`: on to the starter pack. Of the reply it reads the number list at the place of `WLST` (shown as messages); an empty reply should do | confirmed (code); not run |
| error 31 | 2033764 | `CARDHOUSE_ERR_PROFANITY_FILTER` | both fields marked as profane | confirmed (code) |
| error 57 / 58 | 3737700 / 3803236 | `..._PROFANITY_FILTER_TEAM_NAME` / `_TEAM_ABRV` | status `PROFANITY`, naming the one field | confirmed (code); which field is marked: likely |
| error 35 | 2295908 | `CARDHOUSE_ERR_NAME_EXISTS` | "team already exists" under the name | confirmed (code) |
| error 461 / 462 | 30214244 / 30279780 | `..._CONTACT_CE_USER_DENIED` / `_DEVICE_DENIED` | ban popup | confirmed (code) |
| error 463 | 30345316 | `CARDHOUSE_ERR_HUT_DEVICE_LIMIT_REACHED` | "account limit reached" popup, out of HUT | confirmed (code) |
| any other error | | | job error 9999, "Failed to retrieve data", OK leaves HUT (`0x411fa00`: "Error creating new HUT team") | confirmed (code; **run** with 67684) |

So with the server as it is, team creation ends here: our handler answers every `login`
with 67684, the "other error" row.

### 4. After a successful creation: the starter pack and team preview
None of this was run. The screen state loads three services, in "sequential" mode
(`starterpackteampreviewservices.lua`).

| Service | Chain in the program | Requests | Confidence |
|---|---|---|---|
| 1. `nhl:ut:card-pack:starter:info:get` (view `0x4b3f670`, then `0x4b3faf0`) | stock lists (`stockinfo:all:get`), synergy info (`0x40e6d80`), favourite team, then `store:starter-pack:info:get` (`0x40e14f0`) | 819 (0, 3, 4, 5, 7), 5002 (R-027), then **401 `createPack`** (command object `0x4104eed`; request fields `CLNT`, `DCID`, `ENT`, `FVTM`, `PTYP`, `UID`) | confirmed (code); whether 819 is sent again or reused: likely sent; synergy info sends a request of its own: unknown |
| 2. `nhl:ut:user-team:bar:info:get` | job `user-team:info:get` (`0x40eb600`, reply `0x406b6c0`) | **301 `deckInfo`**, then possibly **104 `gamerGetInfo`** (`0x410cc10`) | confirmed (code) |
| 3. `nhl:ut:team:myteam:lines:get` | `0x40ebae0`, squad loader `0x410d4d0` | **707 `SquadLoad`** | confirmed (code) |

**`createPack` reply** (`0x4065e10`, `OnOpenCardPackCb`):

| Reply | What the game does | Confidence |
|---|---|---|
| success | reads `NRND`, `CRRD`, `NSEL`, `RUND` and the list at the place of `ACHV`, takes cards from its card-pack store (likely filled from `CDAT`), then builds each card's details (`0x41016e0`, `0x40665c0`) for the screen | confirmed (code) / likely |
| error 46 `CARDHOUSE_ERR_OFFER_EXPIRED` (3016804) | job result 6 | confirmed (code) |
| other errors (also 36 `..._PACK_LIMIT_REACHED`, 300 `..._DATABASE_ERROR`) | job result 1 | confirmed (code); what the screen shows: likely an error popup |

The response has 19 fields (`0xba90168`): `ACHV`, `AHST`, `CDAT` (list of `CardData`),
`CRED`, `CRRD`, `DRNA`, `DUPL`, `ENT`, `NCRD`, `NRND`, `NSEL`, `NUM`, `NUPK`, `PCNT`,
`PKQT`, `PREC`, `RUND`, `SRVT`, `VER`. Which are required, and what the screen does
with no cards, is unknown. The script shows the pack as 10 cards, a fixed number in
`starterpack.lua`.

**`deckInfo`** is used twice, with the same request (all flags 0):

| Use | Reply handler | Behavior | Confidence |
|---|---|---|---|
| User info, on the welcome and name screens (`user:info:get`, `0x4119a60`) | `0x4080d20`: pucks, premium currency, team name and abbreviation | **refusal is harmless** | confirmed (code, run) |
| Team bar on the preview (`user-team:info:get`) | `0x406b6c0`, output built in `0x406b940` | error: job error. Success: if a flag of the team model (`+0x748`) is not set, 104 is sent and the output built on its reply; if it is set, the result is good only when a second flag (`+0x74a`) is set too. The logo (`LogoTeamId`) is written only with the second flag | confirmed (code) |

The second row explains the crash of R-027: success to 301 and 104 with no squad in the
model gives a "good" result without `LogoTeamId`, and the team bar builder
(`0x4c35730`) reads it unchecked. That the flag means "a squad has been loaded" (707)
is likely.

`DeckInfoResponse` fields (`0xba909c0`): `AHST`, `DRTR`, `DUPE`, `DUPU`, `ECDL`,
`ECNT`, `EXPL`, `GEN`, `HABR`, `HNME`, `LMOD`, `NMUA`, `NUPK`, `RATE`, `STRW`,
`UCDL`, `UID`, `VER`. The `SquadLoad` reply was not read here (R-008 section 3 names
its content).

### 5. Stock lists
| What | Confidence |
|---|---|
| Welcome, name screen, keyboard and sending the team work with empty replies to 819 and 5002 | confirmed (run) |
| The starter pack asks for the stock lists as its first step | confirmed (code) |
| Types asked: 0 league, 3 player types, 4 collectibles, 5 synergy, 7 player types for the auction house. A reply holds `STIF`, a map of number to a list of `StockInfo` (`ARTD`, `ID`, `META`, `NAM1`, `NAM2`; `0xba8f550`) | confirmed (binary) |
| Whether empty lists are enough for the starter pack, the cards and the preview | **unknown** |

### 6. The run
Agent run, protocol log session `20261201-002721Z-4f2510`, emulator log
`20261201-002723-780Z.log`, pictures `.local\agent-test\20261201-002721Z\`.
Connection 6; times in UTC.

| Time | Done | Seen |
|---|---|---|
| 00:28:50 | cross on the title, then cross on Hockey Ultimate Team | 819, 101 (`CP` 0), 819, 5002, 301 (number 38, refused); welcome screen |
| 00:29:24 | cross | 301 (number 41, refused); name screen |
| 00:29 to 00:31 | name `gghh` | "Team name too short, min. 5 characters required." |
| | name `gghhgg`, abbreviation `ggg` | "gghhgg", "GGG"; "Open starter pack" selectable; no request while typing |
| 00:31:24 | "Open starter pack" | 101 number 50 with `CP` 1, `NAME`, `TMAB`, answered 67684; "Failed to retrieve data" (...9999...) |
| | cross (OK) | main menu; no 102 `logout` |
| 00:32:07 | Hockey Ultimate Team again | the same requests as the first entry; welcome screen |
| | circle, then cross, then circle | welcome unchanged; name screen with empty fields; main menu, 102 `logout` (refused, number 72) |

No crash; no `Critical` line in the emulator log. `net-report.ps1` (strict) and
`snapshot-game.ps1 -Compare` exit 0.

### 7. Driving these screens with the game test
From the title screen, one step and one picture at a time:

| Step | Buttons | Wait, then expect |
|---|---|---|
| Main menu | `cross` | about 20 s; "Hockey Ultimate Team" highlighted ("Last played") |
| Welcome | `cross` | about 30 s |
| Name screen | `cross` | about 10 s |
| Keyboard for the name | `cross` | about 4 s; invisible in the skill's picture; highlight on `g` |
| Type 5 characters, done | `cross cross cross cross cross r2` | the name shows on the field |
| Abbreviation field and keyboard | `pad_down cross` | about 4 s |
| Type 3, done | `cross cross cross r2` | the fields show "ggggg" and "GGG" |
| Open starter pack | `pad_down cross` | about 10 s; error popup |
| Leave | `cross` | main menu |
| Leave from the name screen instead | `circle` | main menu |

The keyboard keeps a field's earlier text when opened again; `square` is its delete key
(label on screen, not tried). The game test needs no change to type: only its pictures
miss the keyboard. (Since T-087, `game.ps1 -Action Screenshot -Overlays` takes the
picture with the keyboard.)

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Screens | welcome, name your team (with the keyboard), starter pack, team preview, tutorial popup, hub | confirmed (scripts); first two and the keyboard also run |
| Request that creates the team | `CardHouse` 101 `login` with `CP` 1, `NAME`, `TMAB` | confirmed (code, run) |
| Replies it accepts | success, or the numbers of section 3; any other error ends HUT with "Failed to retrieve data" | errors: confirmed in code, one run; success: confirmed in code, not run |
| Requests after it | 819/5002, 401; 301 (and 104); 707 | confirmed (code), not run |
| Replies those accept | only partly known (section 4); success to 301 and 104 without a squad crashes the game | confirmed (code; crash seen in R-027) |
| Are the empty stock lists enough? | yes up to sending the team; unknown from the starter pack on | confirmed / unknown |
| Can team creation be completed today? | no: needs a server change for `login` `CP` 1, then real card data | confirmed |

## Consequences
Proposed tasks (each needs owner approval; none added):

1. **Build: answer the team creation login.** `login` with `CP` 1 gets an empty
   success; with `CP` 0 it stays 67684. `createPack`, `deckInfo` and `gamerGetInfo`
   stay refused. Tests first. Manual run: no error at "Open starter pack"; record the
   requests and the screen that follows. Nothing is saved: the next entry again says
   "no team", which must stay so until the hub's data can be served.
2. **Spike: what must the starter pack hold?** Depends on 1. The replies to 401, 707
   and 301 with 104 for the preview, which stock entries the cards need, and what a
   card's numbers must refer to (with R-009). Likely the first M4 task: it is the
   starter club.
3. **Small build (optional): the game test pictures the keyboard.** An option of
   `game.ps1 -Action Screenshot` that sends `lalt, f12`.

For the screen stability spike (T-040): reachable today are the welcome screen, the name
screen, the keyboard and the error popup (section 7).

`docs/protocol.md` is updated. No design or ADR change.

## Not done
- No run of any reply but 67684 to the creation `login`: one setting holds the number
  for both the entry and the creation, so settings alone cannot tell them apart. The
  success path and the other errors are from the code only.
- Nothing after the creation was run (starter pack to hub).
- Replies of 707, 104 and the synergy step were not read; `PTYP` and `ENT` of the
  starter `createPack` request were not read.
- Whether the team bar builder survives a job **error** was not read.
- The requests of the tutorial popup, the objectives screen and the hub.
- The data-transfer screens (`userGenTransfer`, 109) and the invalid-team popup.
