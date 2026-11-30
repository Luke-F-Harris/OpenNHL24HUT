# OpenNHL24HUT: Plan

Status: Approved by the owner 2026-11-27. M1 and M2 task entries are now immutable.
M3 tasks added 2026-11-29 at the owner's request.
Reads with: `docs/requirements.md`, `docs/design.md`, `docs/decisions/`,
`feature_list.json`.

## 1. Rules of this plan

- Work is grouped into milestones (M1...). Each ends in something that can be shown.
- Each milestone ends at a **gate** whose outcomes (continue, change approach, stop)
  are written down before the work starts.
- M1 to M3 are broken into tasks. Each later milestone is detailed after the gate
  before it, with owner approval.
- Each task is about 100 changed lines or less and has one of two types:
  - **build**: verified by a test command or by observable behavior.
  - **spike**: a time-boxed investigation, verified by a written finding in
    `docs/research/` that states question, method, evidence and conclusion. A negative
    result is a valid result.
- A verification marked **manual** needs the owner to launch the game. The agent gives
  the steps and waits for the owner's report; it never assumes the result.
- `feature_list.json` has one entry per task with the same ID. In the traceability
  table the "feature" column is therefore the same ID as the task.
- If a spike shows that a later task is wrong or unnecessary, the agent stops and
  proposes a plan change; it does not improvise.

### Safety order (do not reorder)

The emulator's network setting stays **off** (`connected_to_network: false`) until all
three of these pass: the loopback guard (T-023), the firewall rule (T-024) and the
network report (T-025). T-026 is the first run with networking on. No task before
T-026 may enable it.

### Paths used in verification steps

| Name | Path |
|---|---|
| REPO | `C:\code\OpenNHL24HUT` |
| EMUSRC | `C:\code\OpenNHL24HUT-emu` |
| EMU | `C:\code\OpenNHL24HUT\.local\emu` (our emulator build and its own `user\`) |
| GAME | `C:\Users\lukeh\Saved Games\NHL24-PC-v0.9.2b` (read-only) |
| EMULOG | `EMU\user\log\shad_log.txt` |

## 2. Milestones and gates

| M | Name | Demo at the end |
|---|---|---|
| M1 | Walking skeleton | `init.ps1` passes from a clean checkout; the hosted pipeline is green; our emulator build plays an offline match with the game folder unchanged; the local server logs a test connection. |
| M2 | Go/no-go: signed in and reaching us | The game shows a signed-in user and its first online request arrives, readable, in our protocol log; the network report shows loopback only. |
| M3 | Login and Blaze handshake | The game reaches its online main menu and HUT can be selected. |
| M4 | HUT loads | A starter club is created, shown in the game, and still there after a restart. |
| M5 | First match | Lineup edits persist; a pack can be opened; one CPU match is played and its result and reward are saved. |
| M6 | Local Rivals | Generated, matched opponents; ladder, periods and rewards; standings in the game's menus where possible and on the status page. |
| M7+ | More | Local Champions, local Rush, Squad Battles, objectives, authentic rules. Order decided at the M6 gate. |

### Gate after M1

- **Continue**: all M1 tasks pass.
- **Change approach**: v0.9.5 does not play a full offline match as 0.9.2b does. Restart
  the `hut-local` branch from the commit matching 0.9.2b, amend ADR-0007, repeat T-013.
- **Stop**: the emulator cannot be built from source on this PC in any version after
  two different toolchain attempts. Without our own build there is no project.

### Gate after M2 (the go/no-go gate)

- **Continue**: T-033 passes, meaning the game reports a signed-in user and at least
  one request from the game is captured in decoded or plaintext form by our server,
  with no non-loopback attempt.
- **Change approach**, any of:
  - The game rejects placeholder identity values: try the fallback in ADR-0003 (a
    local shadNet-style server), one attempt.
  - The connection reaches us but encryption cannot be completed and no memory patch
    is found within the T-030 time box: one further spike on a different method
    (replacing the certificate authority in memory rather than disabling the check).
  - The game never attempts the redirector because an earlier EA account step blocks
    it: add tasks to stub that step, re-run the gate.
- **Stop**: after the change-approach attempts, the game still cannot be brought to
  send one readable request to a local server. The findings are written up and the
  project ends or is parked.

### Later gates (outline; fixed in detail when each milestone is planned)

- **M3**: continue when the online menu opens. Change approach if the number of
  required unknown requests is too large to recover statically: prioritize by logging
  which unanswered request the game stalls on. Stop if a mandatory request cannot be
  decoded at all.
- **M4**: continue when a club persists. Change approach if HUT screens crash the
  emulator (U5): report to and wait on upstream, or patch around the crash if small.
  Stop if HUT screens are unusable in the emulator.
- **M5**: continue when a CPU match result is saved. If the match cannot take a server
  opponent, or the Rivals screen cannot start it, the owner decides (ADR-0009; the
  owner has said local Rivals may then be dropped).
- **M6**: continue to M7 choices with the owner.

## 3. M1: Walking skeleton (detailed)

| ID | Type | Title | REQ | Depends on |
|---|---|---|---|---|
| T-001 | build | Repository, ignore rules and content check | 112, 151 | none |
| T-002 | build | .NET solution skeleton with one test | 140, 143 | T-001 |
| T-003 | build | `ci.ps1` and pre-push hook | 140, 143, 112 | T-002 |
| T-004 | build | Private GitHub repository and hosted pipeline | 140, 151 | T-003 |
| T-005 | build | Configuration file and loopback-only validation | 110 | T-002 |
| T-006 | build | Protocol log writer | 120, 121 | T-002 |
| T-007 | build | TCP listener that logs connection attempts | 103, 110, 120 | T-005, T-006 |
| T-008 | build | Server start and stop scripts (no system changes yet) | 141 | T-007 |
| T-009 | build | Game-folder snapshot and compare script | 100 | T-001 |
| T-010 | build | Install emulator build tools | 142 | T-001 |
| T-011 | build | Private GitHub copy of the emulator and pin file | 142, 112 | T-001 |
| T-012 | build | `build-emulator.ps1` builds v0.9.5 into `.local\emu` | 142, 100 | T-010, T-011 |
| T-013 | spike (manual) | Baseline: our v0.9.5 build plays an offline match; game folder unchanged | 100, 101, 142; U10 | T-009, T-012 |

### T-001 Repository, ignore rules and content check
- Files: `.gitignore`, `.gitattributes`, `README.md`, `scripts/check-repo.ps1`,
  `tests/scripts/check-repo.Tests.ps1`.
- Do: `git init` on branch `main`. Ignore `.local/`, build output, and game file types
  (`*.bin`, `*.prx`, `*.pkg`, `*.sfo`, `*.cas`, `*.cat`, `*.sb`, `*.toc`, `*.pfx`,
  `*.key`, `*.pem`). `check-repo.ps1` fails if any tracked or staged file has one of
  those extensions, exceeds 1 MB, or contains a private-key header.
- Verify:
  1. `powershell -File scripts\check-repo.ps1` exits 0 on the clean repository.
  2. Create `x.prx` (any content), `git add -f x.prx`, run the script: exits non-zero
     and names the file. Remove the file and unstage it.
  3. `git status --short` shows nothing under `.local\` after creating `.local\t.txt`.

### T-002 .NET solution skeleton with one test
- Files: `Hut.sln`, `Directory.Build.props`, `.editorconfig`, `global.json`,
  `src/Hut.Core/Hut.Core.csproj`, `tests/Hut.Core.Tests/*`.
- Do: solution targeting .NET 10, nullable on, warnings as errors, xUnit test project
  with one real test of a trivial `Hut.Core` function (a version string).
- Verify: `dotnet build Hut.sln -warnaserror` exits 0; `dotnet test Hut.sln` reports 1
  passed, 0 failed; `dotnet format Hut.sln --verify-no-changes` exits 0.

### T-003 `ci.ps1` and pre-push hook
- Files: `scripts/ci.ps1`, `scripts/install-hooks.ps1`, `scripts/hooks/pre-push`,
  `scripts/init.ps1` (extend the Phase 4 version to call `ci.ps1`).
- Do: `ci.ps1` runs, in order, restore, format check, build, tests, `check-repo.ps1`,
  and stops at the first failure with a non-zero exit code. The hook runs `ci.ps1`.
- Verify:
  1. `powershell -File scripts\ci.ps1` exits 0 and prints one PASS line per step.
  2. Break a test on purpose, run again: exits non-zero at the test step. Revert.
  3. After `scripts\install-hooks.ps1`, `.git\hooks\pre-push` exists and runs `ci.ps1`.

### T-004 Private GitHub repository and hosted pipeline
- Files: `.github/workflows/ci.yml`.
- Do: create private repository `Luke-F-Harris/OpenNHL24HUT` with `gh repo create
  --private`, push `main`. Workflow: on push and pull request, Windows runner, install
  .NET 10, run `scripts\ci.ps1`. No secrets, no game files.
- Verify:
  1. `gh repo view Luke-F-Harris/OpenNHL24HUT --json visibility` shows `PRIVATE`.
  2. `gh run list --limit 1 --json conclusion` shows `success` for the latest push.
  3. The run's duration is noted in `progress.md` (to track free minutes).
- Note: creating a repository is an outward-facing action; the agent confirms with the
  owner in the session before running `gh repo create`.

### T-005 Configuration file and loopback-only validation
- Files: `config/hut.jsonc`, `src/Hut.Core/Config/*.cs`, tests.
- Do: load `config\hut.jsonc` (comments allowed). First keys: `server.bind_address`
  (default `127.0.0.1`), `server.listeners` (name and port pairs), `paths.local_root`.
  Validation rejects any bind address that is not a loopback address.
- Verify: `dotnet test --filter Config` passes tests for: defaults load; `0.0.0.0`,
  a LAN address and a host name are each rejected with a message naming REQ-110;
  `127.0.0.1` and `::1` are accepted; comments in the file do not break loading.

### T-006 Protocol log writer
- Files: `src/Hut.Core/Logging/ProtocolLog.cs`, tests.
- Do: append-only JSON-lines writer with the fields in design section 3.12 (time,
  session, connection ID, direction, transport, handled flag, raw bytes as base64,
  optional decoded text). One file per session under `.local\logs\protocol\`.
- Verify: `dotnet test --filter ProtocolLog` passes tests for: each record is one
  valid JSON line; raw bytes round-trip exactly; two writers from different threads do
  not interleave lines; a record marked UNHANDLED can be found by a filter function.

### T-007 TCP listener that logs connection attempts
- Files: `src/Hut.Server/Hut.Server.csproj`, `Program.cs`, `RawListener.cs`,
  `tests/Hut.Server.Tests/*`.
- Do: for each configured listener, accept connections on the loopback address, log
  "connection opened", the first bytes received (up to 4 KB) and "connection closed"
  to the protocol log. No protocol logic. Malformed or empty input never stops the
  server.
- Verify:
  1. `dotnet test --filter RawListener` passes tests that start the server on a random
     loopback port, send bytes with a test client, and find them in the protocol log;
     and that 100 connections sending random bytes leave the server running.
  2. A test asserts the listening socket's local address is loopback.

### T-008 Server start and stop scripts (no system changes yet)
- Files: `scripts/start-server.ps1`, `scripts/stop-server.ps1`, `scripts/status.ps1`,
  `tests/scripts/server-scripts.Tests.ps1`.
- Do: start the server in the background, write its process ID and start time to
  `.local\state\server.json`, wait until the ports answer; stop it; report status.
  These scripts change no system setting. (Firewall handling arrives in T-024.)
- Verify, in order: `start-server.ps1` exits 0 and `status.ps1` reports running with
  the configured ports; `Test-NetConnection 127.0.0.1 -Port <port>` succeeds and a new
  line appears in the protocol log; a second `start-server.ps1` exits 0 without a
  second process; `stop-server.ps1` exits 0 and `status.ps1` reports stopped; a second
  `stop-server.ps1` exits 0.

### T-009 Game-folder snapshot and compare script
- Files: `scripts/snapshot-game.ps1`, `tests/scripts/snapshot-game.Tests.ps1`.
- Do: `-Save` writes a list of every file under GAME (relative path, size, last write
  time; no content, no hashes of game data) to `.local\state\game-snapshot.json`.
  `-Compare` lists added, removed and changed files and exits non-zero if any. The
  script opens nothing for writing under GAME.
- Verify: the test suite runs the script against a temporary folder: unchanged gives
  exit 0; a touched file, an added file and a removed file are each reported and give
  a non-zero exit. Then `snapshot-game.ps1 -Save` followed by `-Compare` against GAME
  exits 0.

### T-010 Install emulator build tools
- Files: `scripts/install-emu-tools.ps1`.
- Do: with winget, install Visual Studio 2022 Build Tools with the C++ workload and
  the Clang components, CMake and Ninja; skip what is present; print versions. Asks
  for elevation where winget needs it.
- Verify: in a new shell, `cmake --version`, `ninja --version` and `clang-cl --version`
  (through the Visual Studio developer environment the script locates) each print a
  version; running the script a second time installs nothing and exits 0.
- Note: several GB of downloads; the owner approved this on 2026-11-27.

### T-011 Private GitHub copy of the emulator and pin file
- Files: `emulator/PIN`, `emulator/README.md`; new repository outside this one.
- Do: create private `Luke-F-Harris/nhl24pc-hut`; clone upstream with submodules to
  EMUSRC; set remotes (`origin` private copy, `upstream` HajDEO/nhl24pc); create branch
  `hut-local` at tag `v0.9.5`; push; disable GitHub Actions on that repository. Write
  `emulator\PIN` with the repository URL and the commit hash.
- Verify: `gh repo view Luke-F-Harris/nhl24pc-hut --json visibility` shows `PRIVATE`;
  `git -C EMUSRC rev-parse hut-local` equals the hash in `emulator\PIN` and equals
  `035d65c9d0eed56275c8775a105df61298aa1835`; `gh api
  repos/Luke-F-Harris/nhl24pc-hut/actions/permissions` shows `enabled: false`.
- Note: confirm with the owner in the session before creating the repository. The
  owner confirmed on 2026-11-27 that it is private (ADR-0007).

### T-012 `build-emulator.ps1` builds v0.9.5 into `.local\emu`
- Files: `scripts/build-emulator.ps1`.
- Do: check out the pinned commit in EMUSRC, configure and build Release following the
  emulator's own Windows build document, copy the executable and required runtime files
  to EMU, create `EMU\user\` with a fresh config in which `connected_to_network` and
  `shad_net_enabled` are false, and copy the emulator's `game_patches\nhl24.xml` to
  `EMU\user\patches\`. Never copy anything from `GAME\user\`.
- Verify: the script exits 0; `EMU\nhl24.exe` (or the name the build produces, recorded
  in `emulator\README.md`) exists; `EMU\user\config.json` contains
  `"connected_to_network": false` and `"shad_net_enabled": false`; a second run exits 0
  and is faster (incremental).

### T-013 Spike (manual): baseline with our build
- Output: `docs/research/R-001-emulator-baseline.md`.
- Question: does our v0.9.5 build run the game as well as the installed 0.9.2b (U10),
  using its own `user\` folder, without writing to GAME?
- Time box: 2 sessions.
- Method: `snapshot-game.ps1 -Save`; launch `EMU\nhl24.exe -g GAME\game\eboot.bin -p
  nhl24.xml` (through a new `scripts\run-game.ps1`, at most 30 lines); owner plays;
  `snapshot-game.ps1 -Compare`.
- **Manual steps for the owner**:
  1. Run `powershell -File scripts\run-game.ps1`.
  2. Wait for the main menu. Start Play Now, any teams, shortest period length.
  3. Play to the final horn (or simulate to the end if the game offers it), return to
     the main menu, quit the game from its menu.
  4. Report: reached menu (yes or no), match completed (yes or no), any crash, hang,
     black screen or major visual fault, and rough frame rate compared with 0.9.2b.
- Expected: main menu reached; match completes; no crash.
- Log lines to check in EMULOG: a line containing `App Version: 01.60`; a line
  containing `running CUSA37933`; no line containing `Critical`.
- Also check: `snapshot-game.ps1 -Compare` exits 0 (REQ-100); `GAME\user\` last-write
  times are unchanged; `EMU\user\` contains the new save and log files.
- Finding must state: pass or fail per check, the exact emulator commit, and, on
  failure, which gate outcome applies.

## 4. M2: Go/no-go gate (detailed)

Two tracks. Track A leads to the gate. Track B is static investigation that needs only
the game files, so it starts as early as M1 allows and feeds M3 to M5.

| ID | Type | Title | REQ / Unknown | Depends on |
|---|---|---|---|---|
| T-020 | spike | Static inventory of the game's network surface | 002, 150; U1, U6 | T-001 |
| T-021 | build (emulator) | Connection log for resolves and connects | 111, 120 | T-013 |
| T-022 | build (emulator) | Host redirect table | 002 | T-021 |
| T-023 | build (emulator) | Loopback guard | 111 | T-022 |
| T-024 | build | Firewall rule in start and stop scripts, with undo record | 111, 141 | T-008, T-012 |
| T-025 | build | Network report script | 111, 122 | T-021 |
| T-026 | spike (manual) | First run with networking on, still signed out | 002, 111; U1 | T-023, T-024, T-025, T-038 |
| T-027 | build (emulator) | Local identity: signed-in state and user IDs | 001; U1 | T-026 |
| T-028 | build (emulator) | Local identity: placeholder auth code and ticket | 001; U1 | T-027 |
| T-029 | spike (manual) | What the game does once signed in | 001, 002, 003; U1 | T-028, T-020 |
| T-030 | spike | Encryption and certificate checks on the first connection | 002; U6 | T-029 |
| T-031 | build | Local certificate generation and TLS on the listener | 002, 112 | T-030 |
| T-032 | build (emulator) | Memory patch for certificate verification (only if T-030 says so) | 002; U6 | T-030 |
| T-033 | build (manual) | **Gate**: signed in, and a readable request reaches our server | 001, 002, 003, 111 | T-031, T-032 |
| T-034 | spike | Can message layouts be recovered from the binary? | 003, 150; U2 | T-001 |
| T-035 | spike | HUT transport and the Squad Battles flow, from static analysis | 030, 041, 050; U3, U7 | T-034 |
| T-036 | spike | Is card and player data in the local game files? | 014; U4 | T-001 |
| T-070 | spike | Can the Rivals screen start a CPU match? (moved here 2026-11-29, owner approved) | 050, 054; U9 | T-035, T-036 |
| T-037 | build (manual) | Desktop launcher and shortcut (added 2026-11-28, owner approved) | 141 | T-013, T-024 |
| T-038 | build (emulator) | Connection log survives the release log filter (added 2026-11-28, owner approved; before T-026) | 111, 120 | T-021 |
| T-039 | build (emulator) | Local IP address without the outside probe (added 2026-11-28, owner approved; before T-029) | 111 | T-023 |
| T-041 | build | Strict network report: expected refusals (added 2026-11-28, owner approved; before T-033) | 111 | T-025 |

Rules for all spikes that read the game binary or data: read-only access; notes in
`docs/research/` describe what was found in our own words (names, offsets, field
lists, short byte patterns needed to locate a patch); no decompiled listings and no
extracted assets in the repository; working files stay under `.local\research\`.

### T-020 Spike: static inventory of the game's network surface
- Output: `docs/research/R-002-network-surface.md`. Time box: 2 sessions.
- Question: which console libraries and functions does the 1.60 binary import for
  networking, sign-in and commerce; which host names and ports does it contain; which
  of them belong to the login path?
- Method: list imported library and function names of `GAME\game-UPDATE\eboot.bin`;
  group host strings by apparent service; find references to the redirector host and
  note any port constants near them.
- Verified by: the finding lists (a) NP, network, HTTP and TLS imports actually
  present; (b) the host table with an "expected at login: yes, no, unknown" column;
  (c) the redirector port and TLS use if determinable, otherwise "not determined" with
  what was tried; (d) the commands used, so a later session can repeat them.

### T-021 Build (emulator): connection log
- Files (EMUSRC): `src/core/libraries/net/net_resolver.cpp`, `net.cpp` or the socket
  file where connect is implemented, plus a small helper.
- Do: one log line per name resolution and per connect or first send to a new
  destination: `[HutNet] resolve host=<name> result=<address or FAIL>` and
  `[HutNet] connect addr=<address> port=<port> proto=<tcp or udp> action=<ALLOW or DENY>`.
  (Action is always ALLOW until T-023.) Formatting lives in a pure helper function.
- Verify: an emulator unit test for the helper passes in the emulator's test target;
  `build-emulator.ps1` exits 0; `emulator\PIN` is updated to the new commit and pushed;
  a manual launch is not required for this task.

### T-022 Build (emulator): host redirect table
- Files (EMUSRC): resolver file, `src/core/libraries/network/http.cpp`, emulator
  settings, small helper and its test.
- Do: new config list `hut_redirects` (pattern to address, wildcard prefix allowed)
  and switch `hut_local_mode`. With the switch on, a matching name resolves to the
  mapped address without asking Windows. Matching is a pure function. This applies to
  the console resolver and to the HTTP client, which looks up names itself (R-002
  section 4; amended 2026-11-28, owner approved). The redirector request is expected to
  take the HTTP client path.
- Verify: emulator unit tests pass for exact match, wildcard match, no match and
  case-insensitivity; build exits 0; PIN updated.

### T-023 Build (emulator): loopback guard
- Files (EMUSRC): socket connect and sendto paths, resolver, helper and test.
- Do: with `hut_local_mode` on, a name not in the table fails to resolve; a connect or
  sendto to a non-loopback address fails with a network-unreachable error and is
  logged with `action=DENY`. The emulator's own HTTP client path (used for PSN WebApi)
  goes through the same check. shadNet is forced off in this mode.
- Verify: emulator unit tests pass for the allow and deny decision (loopback v4 and
  v6 allowed; LAN, public and broadcast addresses denied); build exits 0; PIN updated;
  code review note in `progress.md` lists every call site of connect, sendto and
  getaddrinfo in the emulator's network code and states that each is covered.

### T-024 Build: firewall rule in start and stop scripts
- Files: `scripts/start.ps1`, `scripts/stop.ps1`, `scripts/status.ps1`,
  `scripts/lib/Applied.ps1`, tests.
- Do: `start.ps1` writes the intended change to `.local\state\applied.json`, then adds
  an outbound block rule named `OpenNHL24HUT-block` for the emulator executable in EMU
  covering all remote addresses except loopback, and an inbound block rule named
  `OpenNHL24HUT-block-in` for the same executable and addresses (amended 2026-11-28,
  owner approved), backs up `EMU\user\` saves, then calls `start-server.ps1`. `stop.ps1` reverses everything listed in `applied.json` and
  verifies. Elevation is requested only for the firewall step.
- Verify, in order: `start.ps1` exits 0 and `Get-NetFirewallRule -DisplayName
  OpenNHL24HUT-block` returns one enabled outbound block rule bound to the EMU
  executable; `status.ps1` lists it as applied; a second `start.ps1` leaves exactly
  one rule; `stop.ps1` exits 0 and the rule is gone; `stop.ps1` again exits 0; after
  `start.ps1` then killing the server process by hand, `stop.ps1` still removes the
  rule; a timestamped backup folder exists under `.local\backups\`.

### T-025 Build: network report script
- Files: `scripts/net-report.ps1`, `tests/scripts/net-report.Tests.ps1`, hand-written
  sample log lines as fixtures.
- Do: parse `[HutNet]` lines from EMULOG; print a table of hosts, addresses, ports,
  counts and actions; exit non-zero if any attempted destination is not loopback
  (whether allowed or denied) or if a name failed to resolve because it was unlisted;
  `-AllowDenied` downgrades those to warnings for exploration runs.
- Verify: tests pass for: only loopback lines gives exit 0; one denied public address
  gives non-zero and names it; `-AllowDenied` gives exit 0 with a warning; a log with
  no `[HutNet]` lines gives a distinct "no data" exit code.

### T-026 Spike (manual): first run with networking on, still signed out
- Output: `docs/research/R-003-first-network-run.md`. Time box: 1 session.
- Question: with the emulator's network switch on, the guard and firewall active, and
  the user still signed out, what does the game try to reach, and does anything get
  past the guard?
- Method: `start.ps1`; set `connected_to_network: true` and `hut_local_mode: true` in
  `EMU\user\config.json` (through a script parameter, not by hand); empty redirect
  table; `run-game.ps1 -Network` refuses to start unless `hut_local_mode` is true
  (amended 2026-11-28, owner approved); `play.ps1` (T-037) launches offline only until
  this task has passed, and any later change that lets it launch with networking on
  must also run `net-report.ps1` and `snapshot-game.ps1 -Compare` after the game closes
  and show a failure; owner runs the steps; `net-report.ps1 -AllowDenied`; `stop.ps1`.
- **Manual steps for the owner**:
  1. Run `powershell -File scripts\start.ps1`, then `scripts\run-game.ps1 -Network`.
  2. At the main menu, wait one minute. Then select Hockey Ultimate Team.
  3. Note exactly what appears (message text, error code if any). Back out. Quit.
  4. Run `powershell -File scripts\stop.ps1`. Report what you saw.
- Expected: a sign-in or connection error message; no crash.
- Log lines to check in EMULOG: at least one `[HutNet] resolve` line; zero lines with
  `action=ALLOW` and a non-loopback address.
- Verified by: the finding lists every host and port attempted, in order, the on-screen
  message, and confirms from the Windows firewall log or `net-report` that nothing
  non-loopback was allowed. If anything was, this is a safety failure: stop, fix the
  guard, repeat.

### T-027 Build (emulator): local identity, signed-in state and user IDs
- Files (EMUSRC): `src/core/libraries/np/np_manager.cpp`, emulator settings, helper.
- Do: config switch `hut_local_identity` with `hut_online_id` and `hut_account_id`.
  With it on, the NP state query reports signed in, the online ID and account ID
  queries return the configured values, and the NP state callback fires once at start.
  No shadNet connection is made.
- Verify: emulator builds; unit test for the settings parsing passes; PIN updated.
  Behavior is verified in T-029.

### T-028 Build (emulator): local identity, placeholder auth code and ticket
- Files (EMUSRC): `src/core/libraries/np/np_auth.cpp`, related NP files as needed.
- Do: with `hut_local_identity` on, authorization-code and ID-token requests complete
  successfully with locally generated placeholder values (random, clearly marked, for
  example prefixed `HUTLOCAL-`), for both the synchronous and asynchronous forms. Each
  request is logged with `[HutNp]`.
- Verify: emulator builds; PIN updated; behavior verified in T-029. If T-020 shows
  further NP functions on the login path, list them in `progress.md` and propose
  follow-up tasks instead of widening this one.

### T-029 Spike (manual): what the game does once signed in
- Output: `docs/research/R-004-signed-in-behavior.md`. Time box: 2 sessions.
- Question: with local identity on, does the game show a signed-in user, and what does
  it contact next, in what order, on which ports?
- Method: redirect table maps every host from T-020 marked "expected at login" to
  127.0.0.1; `server.listeners` in `config\hut.jsonc` gets a raw listener on each port
  the game dials (found by iterating: run, read `[HutNet]` lines, add the port, run
  again); the raw listener records the first bytes of each connection.
  From R-002 (amended 2026-11-28, owner approved): listen on port 42230 from the first
  round and redirect all four redirector names (production, `.sdev`, `.stest`,
  `.scert`). If the redirector request goes through the console HTTP functions, its
  first bytes come from the emulator's TLS library, not the game's.
- **Manual steps for the owner** (repeat as the agent asks, usually 2 or 3 rounds):
  1. `scripts\start.ps1`, then `scripts\run-game.ps1 -Network -Identity`.
  2. At the main menu, look for the signed-in user name on screen. Wait one minute.
  3. Select Hockey Ultimate Team. Note the exact message. Back out. Quit.
  4. `scripts\stop.ps1`. Report what you saw, with a screenshot if a message appeared.
- Expected: the on-screen name equals `hut_online_id`; the game attempts at least one
  connection that reaches our listener.
- Log lines to check: EMULOG has `[HutNp]` lines for state and auth requests; the
  protocol log has at least one "connection opened" record with first bytes.
- Verified by: the finding contains the ordered list of NP calls, hosts, ports and the
  first bytes of each connection as hex (a few dozen bytes each), states whether the
  first bytes look like a TLS hello, plaintext HTTP, or something else, and lists any
  PSN WebApi calls the game made and how the emulator answered them.

### T-030 Spike: encryption and certificate checks on the first connection
- Output: `docs/research/R-005-tls-and-certificates.md`. Time box: 3 sessions.
- Question: does the redirector connection use TLS; which versions and cipher suites
  does the game offer; does it verify the server certificate, and against what; what
  is the smallest change that lets our server complete the handshake (U6)?
- Method: decode the captured hello from T-029; attempt a handshake with a locally
  generated certificate using .NET and record the game's reaction (alert code); in the
  binary, locate the certificate verification routine by its strings and by the
  embedded authority certificates; design a memory patch only if needed.
  Order (R-002, amended 2026-11-28, owner approved): test the console HTTP path first.
  The emulator skips verification there only once the game has loaded a certificate
  authority, so check that in the log. Examine ProtoSSL only for connections that do
  not use that path.
- Verified by: the finding states TLS version and suites; the result of the handshake
  attempt with evidence; one of three conclusions, (a) no change needed, (b) a patch
  with its address for 1.60, the bytes before and after, and the reasoning, or (c) not
  solved within the time box, with what was tried. Conclusion (c) triggers the gate's
  change-approach branch.

### T-031 Build: local certificate generation and TLS on the listener
- Files: `scripts/make-certs.ps1`, `src/Hut.Server/TlsListener.cs`, tests.
- Do: generate a local authority and a server certificate for the host names in the
  redirect table into `.local\certs\`; listeners marked `tls: true` in config wrap the
  connection in TLS with the versions and suites T-030 found, then log decrypted bytes
  to the protocol log as before.
- Verify: `dotnet test --filter Tls` passes a test in which a test client completes a
  handshake against the listener and the plaintext it sends appears in the protocol
  log; `check-repo.ps1` passes with `.local\certs\` populated (nothing tracked);
  `make-certs.ps1` run twice does not replace existing files without `-Force`.

### T-032 Build (emulator): memory patch for certificate verification (conditional)
- Do only if T-030 concluded (b). Skip with a note in `progress.md` if (a).
- Files (EMUSRC): `game_patches/nhl24.xml` (new entry, `AppVer="01.60"`, default
  disabled, with a comment explaining the instruction changed and why, in the style of
  the existing entry); `build-emulator.ps1` enables it in `EMU\user\patches\`.
- Verify: the emulator log at start shows the patch applied for 01.60; behavior is
  verified in T-033. The patch entry contains only an address, the replacement bytes
  and our own explanation.

### T-033 Build (manual): the gate
- Do: wire T-027 to T-032 together through `start.ps1` and `run-game.ps1`; no new code
  beyond configuration unless a previous task left a gap.
- **Manual steps for the owner**:
  1. `scripts\start.ps1`, then `scripts\run-game.ps1 -Network -Identity`.
  2. Confirm the signed-in name on the main menu.
  3. Select Hockey Ultimate Team. Wait until a message appears or one minute passes.
     Note the message. Quit. `scripts\stop.ps1`.
- Expected result: signed-in name shown; the game reaches our redirector listener and
  sends a request that our server records in readable form. An error message in the
  game after that point is expected, because nothing answers the request yet.
- Log lines to check: EMULOG has `[HutNp]` state SignedIn and a `[HutNet] connect`
  line to 127.0.0.1 on the redirector port with `action=ALLOW`; the protocol log has a
  record on the redirector listener whose payload, after TLS if any, is at least 12
  bytes and is not a TLS alert.
- Also: `net-report.ps1` (strict mode) exits 0; `snapshot-game.ps1 -Compare` exits 0.
- Result: recorded in `docs/research/R-006-m2-gate.md` with the gate outcome
  (continue, change approach, stop) for the owner to confirm.

### T-034 Spike: can message layouts be recovered from the binary?
- Output: `docs/research/R-007-type-metadata.md`. Time box: 3 sessions.
- Question: the binary names hundreds of request and response types. Does it also
  contain, for each type, a table of its fields (tag, type, name), and for each
  component a table of command numbers and names? If so, most message layouts can be
  read out instead of guessed (U2).
- Method: pick three types of different sizes (for example one redirector request,
  one Authentication request, `GetSquadBattlesMatchInfoRequest`); follow references
  from the name string to nearby data; look for regular tables; if found, write a
  small extraction tool under `.local\research\` and run it on those three.
- Verified by: the finding states yes, partly or no, with the table layout described
  in our own words and the three example types listed field by field if recovered; or
  the evidence for "no" and the next-best method (learning layouts from live requests).
- Why early: this result sets the cost of everything from M3 on.

### T-035 Spike: HUT transport and the Squad Battles flow, from static analysis
- Output: `docs/research/R-008-hut-and-squad-battles-static.md`. Time box: 3 sessions.
- Question: does HUT data travel over Blaze components (CardHouse, HutGameModes), over
  HTTPS paths such as `ut/hut/...`, or both? In Squad Battles, does the opponent's
  lineup come in a server response (U3)? Which requests start a match and report its
  result (U7)? Is there a field for difficulty (U8) and for opponent name and logo
  (U11)? Which CPU-capable HUT modes exist (Squad Battles, solo Rush, Moments,
  Challenges)?
- Method: using T-034's result, list the fields of the Squad Battles and
  `HutGameModes` request and response types; find where `ut/hut/` strings are used.
- Verified by: the finding answers each question as confirmed-from-binary, likely or
  unknown, with the evidence, and gives a recommendation on ADR-0005 (keep, amend,
  replace). Dynamic confirmation happens in M5.

### T-036 Spike: is card and player data in the local game files?
- Output: `docs/research/R-009-card-data-in-files.md`. Time box: 3 sessions.
- Question: do the game files under `GAME\game\Data` and `GAME\game-UPDATE` contain a
  readable table of players with positions and ratings, and HUT card definitions
  (U4)? In what container and format?
- Method: identify the archive layout (file extensions, table-of-contents files);
  search for known player names and for database signatures; check whether an existing
  open-source reader for this archive format exists and under what license; extract
  to `.local\research\` only.
- Verified by: the finding states what data is present, where, in what format, how
  many player records, whether HUT-specific card data (rarity, card type) is present
  or only base rosters, and a recommended extraction method with effort estimate; or a
  documented negative result and the fallback from design section 3.9.

### T-070 Spike: can the Rivals screen start a CPU match?
Moved forward from M7+ on 2026-11-29 (owner approved, ADR-0009). Wording and its
`feature_list.json` entry approved by the owner 2026-11-29.
- Output: `docs/research/R-010-rivals-cpu-match.md`. Time box: 4 sessions.
- Question: what does the game do between "play" on the Rivals screen and the start of a
  match, and can that path be taken to a CPU match against a server-supplied opponent?
- Method: static reading of the 1.60 binary and, read only, of the game files. Follow
  the Rivals screen's play action to its matchmaking requests; compare with how an
  offline HUT match is set up (R-008); list the places a change could be made, trying in
  this order: server replies alone, an emulator change, a memory patch. No imitation of a
  human opponent or of match traffic (REQ-054).
- Verified by: the finding lists the steps and requests from "play" to match start, each
  confirmed, likely or unknown; concludes possible, likely possible, likely not possible
  or unknown; for each candidate change gives the place, what else it would affect (Squad
  Battles and offline play), effort and how to prove it with the game running; and
  recommends the next step. Dynamic proof is a later task.

### T-037 Build (manual): desktop launcher and shortcut
Added 2026-11-28, owner approved.
- Files: `scripts/play.ps1`, `scripts/create-shortcut.ps1`, `scripts/stop.ps1`, tests.
- Do: `play.ps1` runs `start.ps1`, then `run-game.ps1`, and after the game closes (or
  fails) `stop.ps1 -KeepFirewall`, which stops the server and leaves the firewall rules,
  so Windows asks for permission only when they are missing. It refuses to run beside a
  running game and keeps its window open after a failure. `stop.ps1` without the switch
  removes the rules as before. `create-shortcut.ps1` puts "OpenNHL24 HUT" on the
  desktop. Offline only: `run-game.ps1` refuses networking.
- Follow-up: when the networked launch exists (T-026 onwards), propose how the launcher
  uses it, under the condition recorded in T-026.
- Verify: see `feature_list.json`.

### T-038 Build (emulator): connection log survives the release log filter
Added 2026-11-28, owner approved.
- Files (EMUSRC): `src/core/net/hut_log_sink.h`, `libs.cpp`, test.
- Do: the `[HutNet]` sink logs at Warning level; the release template filters `Lib.Net`
  below that.
- Verify: see `feature_list.json`.

### T-039 Build (emulator): local IP address without the outside probe
Added 2026-11-28, owner approved.
- Files (EMUSRC): `src/core/libraries/net/net_util.cpp`, test.
- Do: with `hut_local_mode` on, answer the local IP address from the network adapter
  list (the adapter with a gateway and the lowest metric, else 127.0.0.1) instead of
  connecting to 1.1.1.1:80, which the guard refuses and the strict report flags.
- Verify: see `feature_list.json`.

### T-041 Build: strict network report, expected refusals
Added 2026-11-28, owner approved.
- Files: `config/hut.jsonc`, `scripts/net-report.ps1`, tests.
- Do: list `collector.errors.ea.com`, `gcs.ea.com` and `freeform-river.data.ea.com` in
  `emulator.redirects` with an empty address, so they stay unreachable and their failed
  lookups are expected. In strict mode, `net-report.ps1` accepts exactly one refused
  destination, the game's router search (UDP, 239.255.255.250, port 1900), and shows it.
  REQ-111 and design 3.2 are amended to match.
- Verify: see `feature_list.json`.

## 5. M3: Login and Blaze handshake (detailed)

Written 2026-11-29. The owner asked for the tasks and for work to continue on them
without a separate review of the list. Done in ID order as dependencies allow; T-040
comes last although its number is lower (it was reserved earlier).

Goal: the game reaches its online main menu and HUT can be selected. The requests
that must be answered are not known yet, so T-052 finds them and the tasks that
answer them (T-053 to T-059) are written then, with owner approval. No reply format
is invented: each comes from the binary or from what the running game accepts.

| ID | Type | Title | REQ / Unknown | Depends on |
|---|---|---|---|---|
| T-042 | spike | The redirector reply and how the Blaze connection is secured | 002, 003, 150; U2, U6 | T-034 |
| T-043 | spike | Blaze frame header and TDF byte encoding | 003, 150; U2 | T-034 |
| T-044 | build | The redirector answers with our Blaze address | 002, 003, 103 | T-042 |
| T-045 | spike (manual) | The first Blaze connection | 002, 003, 111, 150; U2, U6 | T-043, T-044 |
| T-061 | build (manual) | Emulator: the game can read the answer to a web request | 002, 003, 111, 142, 150 | T-045 |
| T-062 | build (manual) | Emulator: the game can connect to this PC after binding its network address | 002, 003, 111, 142, 150 | T-061 |
| T-046 | build (manual, conditional) | Make the encrypted Blaze connection complete | 002, 003, 112 | T-045, T-061, T-062 |
| T-047 | build | `Hut.Blaze` project and the packet frame codec | 003, 103, 143 | T-043 |
| T-048 | build | TDF decoder | 003, 103, 121, 143 | T-043, T-047 |
| T-049 | build | TDF encoder | 003, 143 | T-048 |
| T-050 | build | Blaze listener and dispatcher | 003, 103, 120 | T-046, T-047, T-049 |
| T-051 | build | `hut-admin unhandled` | 120, 121 | T-050 |
| T-052 | spike (manual) | Which requests stand between connecting and the online menu? | 003, 111, 150; U2 | T-050, T-051 |
| T-053 | spike | Which reply contents does the game read at login, and why does it crash? | 003, 150; U2 | T-052 |
| T-054 | build | Answer `ping` and `preAuth` | 003, 143, 150 | T-053 |
| T-055 | build | Answer `fetchClientConfig` from a settings file | 003, 143, 150 | T-053, T-054 |
| T-056 | spike (manual) | What does the game ask once these are answered? | 003, 111, 150; U2 | T-054, T-055 |
| T-063 | spike | The certificate list, the account messages and what the connection needs | 002, 003, 150; U1, U6 | T-056 |
| T-064 | build (manual) | The game completes a TLS handshake with this PC for the account name | 002, 111, 143 | T-063 |
| T-065 | build | A gRPC listener on loopback | 003, 110, 143 | T-063, T-064 |
| T-066 | build (manual) | Answer `GetAuthForPs4Client` | 002, 003, 111, 143 | T-064, T-065 |
| T-057 | build (manual, conditional) | Local stand-in for the EA account step | 002, 003, 111, 143 | T-056, T-063 to T-066 |
| T-058 | build (manual) | Answer login, `postAuth` and the notifications | 003, 111, 143, 150 | T-056, T-057 |
| T-060 | build (manual) | **Gate**: the online menu opens and HUT can be selected | 003, 111 | T-052 to T-058 and any answer task added later |
| T-040 | spike (manual) | Do HUT screens run stably in the emulator? | 003; U5 | T-060 |

### T-042 Spike: The redirector reply and how the Blaze connection is secured
- Output: `docs/research/R-011-redirector-reply.md`. Time box: 3 sessions.
- Question: what reply to `getServerInstance` does the game accept, what does `secure`
  in it control, and how is the following Blaze connection encrypted and its
  certificate checked (U6)?
- Method: static reading of the 1.60 binary: from the request's sender to the reply
  parser, then to the code that opens the Blaze connection and its TLS settings.
- Verified by: see `feature_list.json`.

### T-043 Spike: Blaze frame header and TDF byte encoding
- Output: `docs/research/R-012-blaze-encoding.md`. Time box: 3 sessions.
- Question: how is a Blaze packet framed (header fields, sizes, byte order, message
  kinds, errors, keep-alive), and how is each TDF value kind written as bytes?
- Method: static reading of the encoder and decoder in the 1.60 binary; compare with
  MIT-licensed public code as a lead only (ADR-0008).
- Why early: the server cannot read a single Blaze request without it.
- Verified by: see `feature_list.json`.

### T-044 Build: The redirector answers with our Blaze address
- Files: `src/Hut.Server/Redirector.cs`, `config/hut.jsonc`, `HutConfig.cs`, tests.
- Do: answer `POST /redirector/getServerInstance` on the redirector listener with the
  reply of R-011, naming 127.0.0.1 and the port of a new listener `blaze`, which at
  first only records bytes. If R-011 could not establish the reply, stop and ask: the
  code may only send it as a labeled experiment.
- Verify: see `feature_list.json`.

### T-045 Spike: The first Blaze connection
- Output: `docs/research/R-013-first-blaze-connection.md`. Time box: 2 sessions.
- Question: does the game accept the redirector reply and connect, and what does it send?
- **Manual steps for the owner**:
  1. `scripts\start.ps1`, then `scripts\run-game.ps1 -Network -Identity`.
  2. At the main menu, wait one minute. Select Hockey Ultimate Team. Note the message.
  3. Quit. Run `scripts\stop.ps1`. Report what you saw.
- Expected: a new connection on the Blaze port in the protocol log.
- Verified by: see `feature_list.json`.

### T-061 Build: Emulator: the game can read the answer to a web request
Added 2026-11-29, owner approved, after R-013. Done before T-046.
- Files: EMUSRC `src/core/libraries/network/http.cpp`, an emulator unit test,
  `emulator\PIN`, `emulator\README.md` (test list), R-013, `docs/protocol.md`.
- Do: while a non-blocking request is still waiting for its answer,
  `sceHttpGetStatusCode` returns `ORBIS_HTTP_ERROR_BEFORE_SEND`, as
  `sceHttpGetResponseContentLength` already does. Nothing else changes in behavior.
  Commit on `hut-local`, push, update the pin, rebuild, then run the game as in T-045
  and record in R-013 whether it connects to the Blaze listener and what it sends first.
  If the game still does not read the reply, record why and stop; do not add further
  emulator changes without the owner's approval.
- Verify: see `feature_list.json`.

### T-062 Build: Emulator: the game can connect to this PC after binding its network address
Added 2026-11-29, owner approved, after T-061 (R-013 "After the fix"). Done before T-046.
- Files: EMUSRC network library (where a guest socket is bound), an emulator unit test,
  `emulator\PIN`, `emulator\README.md` (test list), R-013, `docs/protocol.md`.
- Do: only with `hut_local_mode` on, when the game binds a TCP socket to this PC's own
  network address with port 0, bind it to "any address" instead, so that Windows picks a
  source address that can reach 127.0.0.1. Other binds (switch off, other socket kinds,
  a given port, other addresses) stay as they are. Commit on `hut-local`, push, update
  the pin, rebuild, then run the game with `Lib.Net` logged at debug and record in
  R-013 whether it connects to the Blaze listener, what it sends first, and any later
  use of the address the socket now reports as its own. If the connection still fails,
  record why and stop; do not add further emulator changes without the owner's approval.
- The loopback guard, the firewall rules and the server's loopback binding do not change.
- Verify: see `feature_list.json`.

### T-046 Build: Make the encrypted Blaze connection complete
- Do only what R-011 and R-013 call for. A patch that weakens certificate checking is
  limited to the connection that needs it, and the owner is told what it does before it
  is made. Skip with a note in `progress.md` if nothing is needed.
- Verify: see `feature_list.json`.

### T-047 Build: `Hut.Blaze` project and the packet frame codec
- Files: `src/Hut.Blaze/Frame*.cs`, `tests/Hut.Blaze.Tests/*`.
- Do: header and body boundaries only; no message meaning.
- Verify: see `feature_list.json`.

### T-048 Build: TDF decoder
- Files: `src/Hut.Blaze/Tdf*.cs`, tests. May be split with owner approval if it grows
  well past the task size.
- Verify: see `feature_list.json`.

### T-049 Build: TDF encoder
- Files: `src/Hut.Blaze/Tdf*.cs`, tests.
- Verify: see `feature_list.json`.

### T-050 Build: Blaze listener and dispatcher
- Files: `src/Hut.Server/BlazeListener.cs`, `Dispatcher.cs`, `ProtocolLog.cs`, config,
  tests.
- Do: design 3.4 and 5. The default reply per component is a setting in
  `config\hut.jsonc`. No handlers with game meaning yet.
- Verify: see `feature_list.json`.

### T-051 Build: `hut-admin unhandled`
- Files: `src/Hut.Admin/*`, `tests/Hut.Admin.Tests/*`, `AGENTS.md` command table.
- Do: names come from our own written list of the commands in use, not from game files.
- Verify: see `feature_list.json`.

### T-052 Spike: Which requests stand between connecting and the online menu?
- Output: `docs/research/R-014-login-sequence.md`. Time box: 3 sessions.
- Question: what does the game ask, in what order, and what stops it first?
- Method: manual runs as in T-045; static reading of what each request's reply must
  hold. The answer tasks (T-053 to T-059) are written from this finding and need the
  owner's approval.
- Verified by: see `feature_list.json`.

### T-053 Spike: Which reply contents does the game read at login, and why does it crash?
T-053 to T-058 added 2026-11-29, owner approved, after T-052 (R-014 "Consequences").
T-059 stays free.
- Output: `docs/research/R-017-login-replies.md`. Time box: 3 sessions.
- Question: which `preAuth` reply fields and which keys of the `BlazeSDK` and
  `NHL_CTS_CONNECTION` sections does the game read, where do the EA SDK's client id,
  client secret, redirect URL and application id come from, and which missing item leads
  to the crash at `0x3BA988F`?
- Method: static reading of the 1.60 binary, from the reply handlers and from the SDK's
  messages of R-014. The game is not changed.
- Verified by: see `feature_list.json`.

### T-054 Build: Answer `ping` and `preAuth`
- Files: `src/Hut.Server` handlers, `Program.cs`, config, tests, `docs/protocol.md`.
- Do: only what R-017 supports. Values are local placeholders and settings, with their
  evidence cited. The default reply for other requests is not changed.
- Verify: see `feature_list.json`.

### T-055 Build: Answer `fetchClientConfig` from a settings file
- Files: a commented file under `config\`, its loader, a `src/Hut.Server` handler,
  tests, `docs/protocol.md`.
- Do: sections and keys as R-017 supports them.
- Verify: see `feature_list.json`.

### T-056 Spike: What does the game ask once these are answered?
- Output: `docs/research/R-018-login-after-replies.md`. Time box: 3 sessions.
- Question: with `ping`, `preAuth` and the configuration answered, what does the game
  ask next, of our Blaze server or of the EA SDK's servers, and where does it stop?
- Method: manual runs as in T-052, with an empty success for the other requests.
- Verified by: see `feature_list.json`.

### T-057 Build: Local stand-in for the EA account step
- Do: design 3.3, only what R-018 calls for; skip with a note in `progress.md` if
  nothing is needed. Loopback only. A needed emulator change, or anything outside the
  design, is proposed first.
- Split 2026-11-29 (owner approved, R-018) into T-063 to T-066, done first. T-057 then
  only closes the step: run its verification steps and record the result.
- Verify: see `feature_list.json`.

### T-058 Build: Answer login, `postAuth` and the notifications
- Files: `src/Hut.Server` handlers, config, tests, `docs/protocol.md`.
- Do: only requests and fields shown by R-018 or by static reading recorded in
  `docs/research/`. Requests beyond login are proposed as further tasks. Split with
  owner approval if it grows well past the task size.
- Verify: see `feature_list.json`.

### T-060 Build: **Gate**: the online menu opens and HUT can be selected
- Do: no new code unless an earlier task left a gap. Not to be picked before the answer
  tasks that follow T-052 are written and pass.
- Result: `docs/research/R-015-m3-gate.md` with the proposed gate outcome.
- Verify: see `feature_list.json`.

### T-063 Spike: The certificate list, the account messages and the connection
T-063 to T-066 added 2026-11-29, owner approved, splitting T-057.
- Output: `docs/research/R-019-account-connection.md`. Time box: 3 sessions.
- Question: in what XML form does `certificateList` reach the game and does it serve the
  account connection; what are the fields of `GetAuthForPs4Client` and its reply; what
  does the game require of the connection?
- Method: static reading of the 1.60 binary. The game is not changed.
- Verified by: see `feature_list.json`.

### T-064 Build: The game completes a TLS handshake with this PC for the account name
- Files: `src/Hut.Server/Redirector.cs`, config, `scripts/make-certs.ps1` if needed,
  tests, `docs/protocol.md`.
- Do: as R-019 shows. `accounts.grpc.ea.com` points at 127.0.0.1 and the certificate is
  remade to name it. If this route does not work, record why and stop; an emulator
  change or a patch is proposed first.
- Verify: see `feature_list.json`.

### T-065 Build: A gRPC listener on loopback
- Files: `src/Hut.Server`, config, tests.
- Do: ADR-0010. It takes over the account port from the listener of T-064.
- Verify: see `feature_list.json`.

### T-066 Build: Answer `GetAuthForPs4Client`
- Files: `src/Hut.Server` handler, config, tests, `docs/protocol.md`.
- Do: only the fields R-019 supports, with local placeholder values.
- Verify: see `feature_list.json`.

### T-040 Spike: Do HUT screens run stably in the emulator?
- Output: `docs/research/R-016-hut-screens.md`. Time box: 2 sessions.
- Question: do the HUT screens that can be reached run stably in our build (U5)?
- Method: after the gate, the owner opens HUT and visits the screens the agent lists; the
  agent reads the emulator and protocol logs.
- Verified by: each screen visited, any crash, hang or rendering fault, and the log
  evidence. Screens that need data the server cannot give yet are listed as not reached.

## 6. Later milestones (outlines only)

Tasks are written after the preceding gate, with owner approval.

### M4: HUT loads with a persistent starter club
- SQLite schema and migrations (ADR-0002); club, collection and wallet services;
  starter club; opaque storage for unknown settings; `hut-extract` first version
  according to T-036; backup, restore and reset commands.

### M5: Lineups, packs, first CPU match
- Lineup save and validation; pack definitions, purchase and opening; quick sell;
  admin grants; Auction House stub.
- Dynamic confirmation of T-035 and T-070: start a CPU match with a server-supplied
  opponent the way T-070 found; record the result exactly once; match reward;
  abandoned-match rule.

### M6: Local Rivals
- Strength formula and opponent generator with property tests (design 3.7).
- Ladder per ADR-0006. Adds `rivals.period_matches` to `config\hut.jsonc` with the
  comment required by requirements section 2.1 and ADR-0006; a test checks that the
  comment is present.
- Difficulty by division if T-035 and a dynamic check show it is possible (U8).
- Standings mapped into the Rivals screens; status page; void-match command.
- Session summary; response-time and generation-time checks (REQ-130).

### M7+: to be ordered with the owner at the M6 gate
- Local Champions (REQ-051); local Rush (REQ-052); objectives and sets (REQ-024);
  authentic Rivals rules (REQ-055).
- Squad Battles as its own mode (server support; needs a requirement and priority from
  the owner first).

## 7. Risks and unknowns

Each high-uncertainty item has a spike, scheduled as early as its dependencies allow.

| Unknown | Risk if it goes badly | Spike | Earliest start | Scheduled |
|---|---|---|---|---|
| U1 Signed in and reaching a local server | Project cannot proceed | T-026, T-029, gate T-033 | After guard and firewall (T-023 to T-025) | M2 track A |
| U2 Accepted responses unknown, no traffic recordings | Every feature becomes slow guesswork | T-034 | After T-001 (needs only the binary) | M2 track B, may run during M1 |
| U3 Opponent lineups from server or files | Randomized opponents impossible | T-035 (static), confirmed dynamically in M5 | After T-034 | M2 track B |
| U4 Source of card, pack, price and reward data | Club has no real cards | T-036 | After T-001 (needs only the files) | M2 track B, may run during M1 |
| U5 HUT screens stable in the emulator | HUT unusable regardless of server | T-040 | When HUT first opens | End of M3 |
| U6 Redirect in emulator alone, or patch the game | More invasive setup, version-locked patches | T-020 (static), T-030 | T-020 after T-001; T-030 after first captured bytes | M2 |
| U7 Which CPU modes exist and how they report | Wrong match flow built | T-035 | After T-034 | M2 track B |
| U8 Server-set difficulty | No difficulty scaling | T-035 (static), dynamic in M6 | After T-034 | M2 track B |
| U9 Rivals screen can start a CPU match | Local Rivals as planned is not possible; owner decides | T-070 (static), dynamic in M5 | After T-035 | M2 track B |
| U10 v0.9.5 builds and runs | Fall back to 0.9.2b source | T-013 | After T-012 | M1 |
| U11 Opponent name and logo | Cosmetic only | T-035 | After T-034 | M2 track B |

Other risks:

| Risk | Mitigation |
|---|---|
| A config mistake lets the game reach EA or shadNet | Safety order in section 1; two layers; strict network report at every manual run |
| The emulator writes into the game folder | Snapshot compare at every manual run (T-009) |
| Upstream emulator updates break our changes | Pin file; small, isolated commits; rebase only at milestone boundaries |
| Free hosted-pipeline minutes run out | Pre-push hook runs the same script; run duration tracked in `progress.md` |
| Research notes drift toward copying game code | Rule in section 4; reviewed at each milestone review |
| Manual test fatigue | Manual steps are batched and each is under five minutes of play except T-013 |
| Memory patches are tied to 1.60 | Accepted; only 1.60 is targeted |

## 8. Traceability

REQ to design section to tasks to features. Feature IDs equal task IDs. "Mx" means the
requirement is also, or first, addressed in that milestone; M4 and later have no
tasks yet.

| REQ | Priority | Design | Tasks (M1 to M3) | Later |
|---|---|---|---|---|
| 001 Signed-in state | MUST | D2, D4 | T-027, T-028, T-029, T-033 | |
| 002 Local redirection | MUST | D2, D3 | T-020, T-022, T-026, T-029, T-030, T-031, T-032, T-033, T-042, T-044, T-045, T-046, T-057, T-061 to T-064, T-066 | |
| 003 Login and session | MUST | D4, D5, D15 | T-029, T-033, T-034, T-040, T-042 to T-050, T-052 to T-058, T-060 to T-063, T-065, T-066 | |
| 010 Starter club | MUST | D6, D11 | | M4 |
| 011 Persistence | MUST | D6, D11 | | M4 |
| 012 Collection | MUST | D6, D11 | | M4 |
| 013 Lineups | MUST | D6, D11 | | M5 |
| 014 Card data from files | SHOULD | D10 | T-036 | M4 |
| 020 Match rewards | MUST | D6, D11 | | M5 |
| 021 Packs | SHOULD | D6, D11 | | M5 |
| 022 Quick sell | SHOULD | D6, D11 | | M5 |
| 023 Admin grants and void | SHOULD | D7, D12 | | M5, M6 |
| 024 Objectives and sets | COULD | D6 | | M7+ |
| 025 Auction House absent | MUST | D6 | | M5 |
| 030 CPU match with HUT lineup | MUST | D7 | T-035 | M5 |
| 031 Record results | MUST | D7, D11 | | M5 |
| 040 Team strength | MUST | D8 | | M6 |
| 041 Matched random opponent | MUST | D8 | T-035 | M5, M6 |
| 042 Chemistry, name, logo | SHOULD | D8 | | M6 |
| 043 Difficulty scaling | SHOULD | D8 | | M6 |
| 050 Local Rivals | MUST | D9 | T-035, T-070 | M5, M6 |
| 051 Local Champions | SHOULD | D9 | | M7+ |
| 052 Local Rush | COULD | D9 | | M7+ |
| 053 (merged into 050) | | | | |
| 054 No human-opponent emulation | MUST | D7 | | M3, M5 |
| 055 Authentic Rivals rules | COULD | D9 | | M7+ |
| 100 Game folder read-only | MUST | D2, D17 | T-009, T-012, T-013, T-033 | every manual run |
| 101 Backups before risk | MUST | D17 | T-013, T-024 | |
| 102 Database backup and reset | MUST | D11, D12 | | M4 |
| 103 Robust server | MUST | D5, D15 | T-007, T-044, T-047, T-048, T-050 | |
| 110 Loopback only | MUST | D3 | T-005, T-007, T-065 | |
| 111 No external game traffic | MUST | D2, D3 | T-021, T-023, T-024, T-025, T-026, T-033, T-039, T-041, T-045, T-046, T-052, T-056, T-057, T-058, T-060, T-040, T-061, T-062, T-064, T-066 | every manual run |
| 112 Clean repository | MUST | D17 | T-001, T-003, T-011, T-031, T-046 | |
| 113 Untrusted data | MUST | Design section 1 note | | AGENTS.md (Phase 4) |
| 114 No real money | MUST | D3, D6 | | M5 |
| 120 Protocol log | MUST | D13 | T-006, T-007, T-021, T-050, T-051 | |
| 121 Readable logs | SHOULD | D13 | T-006, T-048, T-051 | |
| 122 Session summary | SHOULD | D12, D13 | T-025 | M6 |
| 130 Fast responses | SHOULD | D5, D8, D16 | | M6 |
| 131 No gameplay cost | SHOULD | D16 | | M6 |
| 140 One-command setup | MUST | D17 | T-002, T-003, T-004 | init.ps1 (Phase 4) |
| 141 Start and stop | MUST | D17 | T-008, T-024, T-037 | |
| 142 Separate emulator build | MUST | D2, D17 | T-010, T-011, T-012, T-013, T-061, T-062 | |
| 143 Tests without the game | SHOULD | D16 | T-002, T-003, T-047, T-048, T-049, T-054, T-055, T-057, T-058, T-064 to T-066 | |
| 150 Evidence-based protocol record | MUST | D14 | T-020, T-034, T-042, T-043, T-045, T-052 to T-056, T-058, T-061 to T-063 | protocol.md (Phase 4) |
| 151 Session-independent memory | MUST | Phase 4 harness | T-001, T-004 | AGENTS.md, progress.md |
