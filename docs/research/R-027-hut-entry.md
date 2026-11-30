# R-027: What Hockey Ultimate Team needs to open

Task: T-079. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
Which of the unanswered requests are required for `nhl:ut:hub:enter-status:get`, and
what replies does the game accept?

## Method
1. Screen files unpacked in T-070: `ultimateteamservices.lua`, `ultimateteam.lua`,
   `ultimateteam.nav`.
2. Static reading of the 1.60 binary with the tools of R-008 and R-017, from the code
   that registers the service. Message fields: `t034\extract.py ... type
   Blaze::CardHouse::<name>`. Error names: the game's own number-to-name function,
   walked with `t079\errnames.py`. Working files in `.local\research\t079\`.
3. One agent run with the `game-test` skill. Only
   `blaze.component_reply_error_codes` of `config\hut.jsonc` was changed, to
   `{ "2148": 0 }` (an empty success for every `CardHouse` request), and restored with
   `git checkout`. Prediction: no "Failed to retrieve data" at the entry; the game
   treats the team as found. Steps: title `cross`, main menu `cross`.
4. The crash dump of that run: `t053\dumpregs.py`.

No code was changed. Addresses are the binary's own (load base 0).

## Evidence
**Confirmed**: seen in a game run, or read in a script or program code. **Likely**:
follows from names or structure; a deciding step was not read. **Unknown**: not
determined.

### 1. From the screen to the requests
| What | Where | Confidence |
|---|---|---|
| The state `StartupHUT` asks `nhl:ut:hub:enter-status:get` together with `nhl:online:engagement-advertising:info:get`, and acts on the first one's `Status` | `ultimateteamservices.lua`, `ultimateteam.lua` | confirmed |
| `Status`: 0 OK (hub), 1 team not found (team creation), 2 user banned, 3 device banned, 5 old-console progress warning, 6 transfer available, 7 invalid team; any other value is error 9999 | `ultimateteam.lua`, `ultimateteam.nav` | confirmed (scripts) |
| The service starts two jobs side by side, `nhl-job:ut:stockinfo:all:get` and `nhl-job:ut:user:enter`, and its result handler reads only the second one's output | `0x4ba18b0`, handler `0x4ba84e0` | confirmed (code) |
| `user:enter` first reads the favourite team (no request was seen for it), then sends `CardHouse` 101 `login` | `0x4119000`, `0x4120390` (command object at `0x412076b`) | confirmed (code; the request seen) |
| `stockinfo:all` sends `getStockInfo` (819) with `INTY` 0, 3, 4, 5, 7, each after the reply to the one before, then `GetCardEnhancementInfo` (5002) | `0x411b800`, `0x411e8b0`, `0x411ea80`, `0x411ec50`, `0x411ee20`, `0x411eff0` | confirmed (code; order seen) |

### 2. The login result decides the status
The login result reaches the status handler as an error number and, on success, fields
of the reply (`0x407eb50`, then `0x4ba84e0` from `0x4ba86fd`). A Blaze **error number**
is the number in the `ERRC` field of an error reply; for a component's own errors it is
`code * 65536 + component`. Names are from the game's table (`0x41a1bc0` on).

| Reply to `login` | Number sent | Name | `Status` | Confidence |
|---|---|---|---|---|
| success, `ERMC` none of the two below | | | 0 | confirmed (code; run) |
| success, `ERMC` `0x1cd0864` | 30214244 | `CARDHOUSE_ERR_CONTACT_CE_USER_DENIED` | 2 | confirmed (code) |
| success, `ERMC` `0x1ce0864` | 30279780 | `CARDHOUSE_ERR_CONTACT_CE_DEVICE_DENIED` | 3 | confirmed (code) |
| error `0x10864` | 67684 | `CARDHOUSE_ERR_NO_PLAYER_INFO` | 1 | confirmed (code); not tried |
| error `0x70864` | 460900 | `CARDHOUSE_ERR_RESERVED_007` | 5 (the code sets 7, then overwrites it with 5) | confirmed (code) |
| error `0x580864` | 5769316 | `CARDHOUSE_ERR_GEN5_TRANSFER_AVAILABLE` | 6 | confirmed (code) |
| error `0x590864` | 5834852 | `CARDHOUSE_ERR_GEN4_DETECTED_GEN5_PROGRESS` | 5 | confirmed (code) |
| any other error | | | error 9999, "Failed to retrieve data" | confirmed (code; seen with our code 1) |

That the Blaze library hands `ERRC` to this code unchanged is likely (the same was
found for component 2156, R-025); no run has sent one of these numbers.

### 3. Reply fields
| Reply | Fields (`extract.py`) | What the entry reads | Confidence |
|---|---|---|---|
| `LoginResponse` | `ABBR`, `BNUS`, `COND`, `CONS`, `DLRW`, `DRRC`, `DRRL`, `DRRO`, `DRRW`, `ERMC`, `GETR`, `NAME`, `RWRD`, `TIER`, `TNOW`, `TRBS`, `UID`, `WLST`, `WMSG` (description `0xba90ed0`) | `ERMC` (table above); `TNOW`, passed on; `WLST`, a list of numbers passed to the screen as messages. All may be absent | confirmed (code; an empty reply accepted) |
| `GetStockInfoResponse` | `INTY`, `STIF` (map of number to list of `StockInfo`) (description `0xba954b8`) | nothing needed: an empty reply was accepted | confirmed (run) |
| `GetCardEnhancementInfoResponse` | `ABLT`, `SYNR` (lists) (description `0xba97030`) | nothing needed: an empty reply was accepted | confirmed (run) |

`LoginResponse.UID`: with the empty reply, the later `getDailyRewardsInfo` (817)
carried `UID` 0 while other requests carried our user number. So some later requests
likely take the number from this field.

### 4. Which requests are required
| Request | Needed for the status? | Confidence |
|---|---|---|
| `login` (101) | **Yes.** Success, or one of the numbers of section 2 | confirmed (code and run) |
| `getStockInfo` (819), `GetCardEnhancementInfo` (5002) | No, as far as the code shows: the four steps between the stock requests do not look at the result, and the last step is handed an object even when 5002 fails (`0x408f7a0`, `0x411f6d0`). With every request refused, all six were still sent one after another (R-026, T-077) | likely; entry with them refused and `login` accepted was not run |
| 2180.1, 2268.3 (asked before the version checks) | No: refused in the run below, which got past the entry | confirmed (run) |
| `engagement-advertising` | Sends no request that was seen; did not block | confirmed (run) |

So the message seen so far comes from `login` answered with error 1, which is not in
the table.

### 5. The run
Agent run, protocol log session `20261130-232233Z-391ce1`, emulator log
`20261130-232236-188Z.log`. `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare`
exit 0.

| Step | Seen (connection 6) |
|---|---|
| Hockey Ultimate Team selected | messages 31 to 37: 819 (0), 101, 819 (3, 4, 5, 7), 5002, each answered with an empty success |
| The entry passes | messages 38 to 53, new: 301 `deckInfo`, 817 `getDailyRewardsInfo` (twice), 819 (3, 4, 5, 7) again, 106 `getConfig`, 918 `trnmntReqList`, 707 `SquadLoad` (three times), 1021 `getCompSeasonQualifierStatus`, 705 `isGetOffers`, 702 `isSearch`, 104 `gamerGetInfo` |
| About a second later | **the game crashed** (access violation) |

The crash is at binary address `0x4c35a1e` (`0x9fe5a1e` with the module at
`0x53b0000`), a read of address `0xf`. The function (`0x4c35730`) builds the hub's team
bar (`UTUserTeam::BarInfoGetResponseReady`): it takes `LogoTeamId` from the output of
`nhl-job:ut:user-team:info:get` without checking that the name is there. That our empty
replies left it out is likely the cause; which reply fills it was not determined. No
screen picture after the selection exists.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Required request for the entry status | `CardHouse` `login` only | confirmed |
| Accepted replies | success (the player has a team), or an error number of section 2 | success: confirmed; errors: confirmed in code, none tried |
| Stock and enhancement replies | empty success is accepted; refusal likely tolerated | confirmed / likely |
| Success path with empty data | not usable: the hub crashes the game | confirmed (one run) |
| Way to a screen without club data | error `0x10864` (no player info), which the scripts send to team creation | likely; not run |

## Consequences
Proposed tasks (each needs owner approval):

1. **Build: answer the HUT entry as a new player.** `CardHouse` `login` gets error
   67684 (`CARDHOUSE_ERR_NO_PLAYER_INFO`); `getStockInfo` and `GetCardEnhancementInfo`
   get empty success replies. The number lives in the config with a comment. Tests
   first. Manual run: no "Failed to retrieve data"; what team creation shows and asks
   is recorded. No design or ADR change.
2. **Spike: what does team creation need?** Depends on 1: its screens, requests and the
   replies they accept, including whether the empty stock lists are enough. Then its
   build tasks.

Answering `login` with success waits for M4: the hub then needs the club's data, and
missing data crashes the game. Whether a team-creation screen counts as "Hockey
Ultimate Team opens" for T-060 is the owner's decision.

`docs/protocol.md` is updated.

## Not done
- No run with any error number of section 2 (the settings can only set one number for
  the whole component, which would also refuse the stock requests).
- Team creation (`StartupHUT` to `HutActive` with `createFlow`) was not read.
- The replies to the sixteen later requests and the source of `LogoTeamId`.
- What the stock lists must hold for later screens.
