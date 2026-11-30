# R-026: What the content file download needs

Task: T-076. Date: 2026-11-30. Time spent: 1 of 3 sessions.
Unknowns addressed: U2.

## Question
What does the game need for the content file download when Hockey Ultimate Team is
selected, and can this PC alone supply or skip it?

## Method
1. Static reading of the 1.60 binary and of the screen files unpacked in T-070
   (`updaterosterservices.lua`, `updateroster.lua`, `3on3/downloadupdates.nav` and
   `.lua`, `ultimateteam.nav`). Tools of R-017, working files in `.local\research\t076\`.
2. Three agent runs with the `game-test` skill, with only
   `config\client-config.jsonc` changed (table in section 5), restored afterwards with
   `git checkout`. No code was changed. Each run: title screen `cross`, main menu
   `cross` (Hockey Ultimate Team).
3. In run 1, to learn the local roster version, the memory of our own emulator process
   was read (`t076\memscan.py`: opened with query and read rights only, nothing
   written). The task's method list does not name this.
4. OpenFUT20-Local: text files read through the GitHub API; nothing run (section 6).

## Evidence
**Confirmed**: seen in a game run, or read in a script or program code. **Likely**:
follows from names or structure; a deciding step was not read. **Unknown**: not
determined. A **CRC** here is the short text by which the game tells one version of a
file from another.

### 1. The flow
| What | Where | Confidence |
|---|---|---|
| Selecting Hockey Ultimate Team runs two updates, `roster` then `tuner` (the game's gameplay tuning set), then `enterHUT` | `ultimateteam.nav`, state `DownloadUpdates` | confirmed |
| Each update asks `...file:have-latest:get`. `IsCurrent` true: next update. False: `...file:download:get` with the latest CRC | `downloadupdates.lua` | confirmed |
| Download success marks the roster and profile for saving; after the last update they are saved and HUT starts | `downloadupdates.lua` | confirmed (script) |
| Download error 11013 shows "Download has failed" (rosters); other errors go to the general error popup. Both leave the mode | `downloadupdates.lua`, `downloadupdates.nav`; runs 1 and 2 | confirmed |
| The screen's file types become `ROSTER` to `roster_h2h`, `TUNER` to `tuner_h2h`; there is also `ROSTER_HUT` to `roster_hut` | `0x45815a0`; runs 1 and 2 | confirmed for the first two; who asks `ROSTER_HUT` is unknown |
| Types known to the check: `roster_h2h`, `roster_hut`, `tuner_h2h`, `playerclass`, `csv_3v3`, `proam`, `free_for_all_couch`, `creation_zone` | `0x3c79010` | confirmed (code) |

### 2. The check: `NHL_ROSTER`
| What | Where | Confidence |
|---|---|---|
| `ContentManager::VerifyCurrentFile` takes a file type, the local CRC and a local file version, and asks `fetchClientConfig` for `NHL_ROSTER` | `0x513f8c0` (request sender `0x6bd9080`) | confirmed |
| From the reply it looks up `<type>_<file version>_crc` when the version is not empty, and if that name is missing, `<type>_crc`. Names ignore letter case | `0x5146450`, from `0x51472d1` | confirmed (code); `<type>_crc` also in runs 2 and 3; the versioned name not tried |
| That value is the latest CRC. The file is current only if it equals the local CRC exactly. A missing name gives an empty latest CRC | `0x514b498` | confirmed (code and runs) |
| An error reply to the request marks the check as failed | `0x5147109` | confirmed (code); not tried |
| Each type can be switched off by a built-in debug setting (`gFEGameModesDisableContentManagerJob...Downloads`), which answers "current" | `0x3c79010`, `0x25fcb92` on | confirmed (code); whether anything outside the program can set it is unknown |

So our empty `NHL_ROSTER` made every file look out of date.

### 3. The local CRCs
| Type | Local CRC | Where | Confidence |
|---|---|---|---|
| `roster_h2h` | 54 characters (digits and letters): a checksum over eight tables of the roster database the game has loaded | `0x3c7b0c0` calls `0x8172030` | confirmed (code; run 2 accepted the value) |
| `roster_hut` | probably the same function | `0x3c79010` | likely |
| `tuner_h2h` | a number kept in the user profile, written in decimal; `0` on our profile | `0x398ee60`; run 3 | confirmed |

- The game sends the server nothing that holds the local roster CRC before the check.
  The program also uses the function for matchmaking, which we do not reach.
- Run 1's memory reading found 71 texts of 54 characters; all but one were program
  symbol names. That one, set as `roster_h2h_crc`, was accepted in runs 2 and 3, so it
  stayed the same across separate starts of the game.
- The value is in `.local\research\t076\mem2.txt` (not committed).

### 4. The download (only when a file is not current)
| What | Where | Confidence |
|---|---|---|
| Transport: HTTPS to the address in `CTS_XMSHD_BASE_URL` (section `NHL_CTS_CONNECTION`); the game used our address in lower case and accepted our certificate | run 1, connection 9 | confirmed |
| First request: `POST <base>/search` with query `apikey` (`CTS_XMSHD_APIKEY`), `auth` (our EA Sports token), `page` 1, `pagesize` 10, `sku`, `style` `long`; JSON body `metadata`: a list of `name`, `type`, `match`, `value`, for `CRC` (the latest CRC) and `File_Type`, both `exact` | runs 1 and 2 | confirmed |
| So the file asked for is the one with the server's CRC and the type, `roster_h2h` or `tuner_h2h` | same | confirmed |
| The reply, and the request that then fetches the file | `ContentManager`, `0x5141090`, `0x5141720` | unknown |
| With an empty base address no request is made and the error is number 9999 (the T-060 run) | R-015; runs 1 and 2 | confirmed that no request was seen; the empty address as the reason is likely |

Our listener recorded the search request and sent no reply; the game then showed
"Download has failed".

### 5. The runs
`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` passed after each run.

| Run, protocol log session, emulator log | Settings added | Seen |
|---|---|---|
| 1: `20261130-223040Z-48ddf9`, `20261130-223042-791Z.log` | made-up `roster_h2h_crc` and `roster_hut_crc`; `CTS_XMSHD_` base address on our `redirector` listener, made-up key and environment | "Downloading roster"; search for the made-up `roster_h2h` value; "Download has failed" |
| 2: `20261130-223803Z-4ee855`, `20261130-223806-154Z.log` | the real `roster_h2h_crc`; as above | main menu tile "Gameplay update available"; the roster passes; search for `tuner_h2h` with an empty CRC; "Download has failed" |
| 3: `20261130-224331Z-4b5ae2`, `20261130-224334-073Z.log` | plus `tuner_h2h_crc` `0` | no update tile seen; no search request; no download message; Hockey Ultimate Team requests follow |

In run 3 the game then sent `CardHouse` (component 2148) requests for the first time
(connection 6, messages 39 to 45): `getStockInfo` (819, five times, `INTY` 0, 3, 4, 5,
7), `login` (101) and `GetCardEnhancementInfo` (5002). All got our default error, and
"Failed to retrieve data" appeared, code
`24DA13847FB7E401-0000000000009999-E32787611C218FE9`. The first part is the service
`nhl:ut:hub:enter-status:get:01.00.00` (fingerprint match). OK returned to the main
menu. No crash.

### 6. OpenFUT20-Local (a different game, FIFA 20)
Revision read: `50002fc5b4d85a7ef3d36ad5e2252d1d42b4a784` (2026-09-14). Read: `README`,
`NOTICE`, `LICENSE`, the launcher script, and the text listings of its recovered server
(strings and disassembly). Nothing was run, no game file or data was fetched, and no
code or table is copied here (ADR-0008). The listings are the only readable form of
that server.

- It has a matching step. Its server tells the game a web address for roster updates,
  and answers that request with a fixed XML list of squad database versions whose
  update checksums are zero and whose download locations are empty. It serves no file.
- That the game then treats its own data as current is our reading of that reply, not
  something seen.
- Its own stage list places the step between the login and the Ultimate Team sign-in.
  Whether FIFA 20 repeats it on entering the mode was not determined.
- Transport and format differ from ours (a web XML reply there; a Blaze setting here).
  The shared idea, "say there is nothing newer", was checked here independently.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| What the game needs | For `roster_h2h` and `tuner_h2h`, `NHL_ROSTER` entries equal to the local CRCs | confirmed (run 3) |
| Names it reads | `<type>_crc`, preferred `<type>_<file version>_crc`, types of section 1 | confirmed (code) |
| Can this PC skip the download | Yes, with those two settings. No file is downloaded or served | confirmed (run 3) |
| Can this PC supply a file | Not needed. The web protocol is only partly known | unknown beyond the search request |
| Is the file among the game files | No file is wanted: the roster check is against the data the game has already loaded | confirmed for the skip |
| Does Hockey Ultimate Team now open | No. It gets past the updates and fails at its own sign-in step | confirmed (run 3) |

## Consequences
Proposed tasks (each needs owner approval):

1. **Build: answer `NHL_ROSTER` as current.** Add the section to
   `config\client-config.jsonc` with `roster_h2h_crc` and `tuner_h2h_crc`, with comments,
   and a test. Manual run: no update tile, no download message, `CardHouse` requests
   in the log. `CTS_XMSHD_` values stay empty. No server code change is expected.
   Owner decision: commit the roster CRC (a 54-character checksum of the game's roster
   data, no game content) or keep it in a local file the server also reads (needs a
   small server change). Recommended: commit it.
2. **Build, optional: a script that reads the roster CRC** from the running game (the
   method of run 1), for when the roster data or game version differs. Without it, a
   changed roster brings the download message back.
3. **Spike: what does Hockey Ultimate Team need to open?** `CardHouse` `login`,
   `getStockInfo` and `GetCardEnhancementInfo`, and the service
   `nhl:ut:hub:enter-status:get`: which requests are required and what replies the game
   accepts. T-060 waits for this and the answer tasks that follow.

`docs/protocol.md` is updated. No design or ADR change.

## Not done
- The search reply and the file transfer were not read.
- The versioned setting name and `roster_hut` were not tried in a run.
- Whether the roster CRC is the same on another PC with the same game version
  (likely) was not checked; nor was how an edited or custom roster changes it.
- Which `CardHouse` reply causes the new error was not determined.
