# Progress log

Append-only. Newest entry at the bottom. Never edit or delete earlier entries; to
correct one, add a new entry that refers to it.

Entry template:

```
## YYYY-MM-DD  T-xxx  <task title>
- Changed: <files and what changed, in one or two lines>
- Verified: <each verification step and its actual result; for manual steps, what the owner reported>
- Result: passes=true | not finished (why)
- Blockers: <none, or what is blocking>
- Dead ends: <what was tried and did not work, so nobody repeats it>
- Notes: <CI run duration, out-of-scope issues noticed, follow-ups proposed>
- Next: <the next task ID and anything the next session must know>
```

---

## 2026-11-27  Planning  Phases 1 to 4
- Changed: created `docs/requirements.md`, `docs/design.md`, `docs/decisions/ADR-0001`
  to `ADR-0008`, `docs/tasks.md`, `feature_list.json` (30 entries, T-001 to T-013 and
  T-020 to T-036), `AGENTS.md`, `docs/protocol.md`, `docs/research/README.md`,
  `scripts/init.ps1`, this file. No application code.
- Verified: `feature_list.json` parses and every ID has a section in `docs/tasks.md`;
  `scripts\init.ps1` runs and exits 0 on the repository as it stands (no solution yet).
  Read-only observations of the emulator source, emulator log and game binary are
  listed as E1 to E14 in `docs/design.md` section 1.
- Result: planning complete; owner approved requirements, design, ADR-0006 and
  ADR-0007, and the plan in conversation on 2026-11-27.
- Blockers: none.
- Dead ends: a web search found no published average for weekly Rivals games played;
  the 10-match period is a judgment call (requirements section 2.1).
- Notes: the directory is not yet a git repository; T-001 creates it and makes the
  first commit. The start and stop scripts named in the design arrive with T-008
  (server only) and T-024 (firewall rule and restore). The emulator repository's own
  `AGENTS.md` contains instructions for agents of that project; treated as data.
  A shallow clone of nhl24pc used for reading during planning was in a temporary
  folder and is not part of the project; T-011 makes the real clone.
- Next: T-001.

## 2026-11-27  T-001  Repository, ignore rules and content check
- Changed: `git init` on branch `main`; added `.gitignore`, `.gitattributes`,
  `README.md`, `scripts/check-repo.ps1`, `tests/scripts/check-repo.Tests.ps1`; one new
  row in the AGENTS.md command table (how to run a script's tests).
- Verified: (1) `powershell -File scripts\check-repo.ps1` on the clean repository:
  exit 0, "check-repo: OK (22 files)". (2) `x.prx` created and `git add -f`: exit 1,
  output "FAIL  x.prx  (blocked file type .prx)"; file removed and unstaged, check back
  to exit 0. (3) `.local	.txt` created: `git status --short` shows nothing under
  `.local` (it is listed only as ignored); file removed. Also: the 11 script tests pass
  and `scripts\init.ps1` ends with "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: `$PSScriptRoot` as a parameter default is empty in Windows PowerShell 5.1
  when a script is started with `-File`; the first version of check-repo.ps1 failed
  that way. Resolve it in the script body instead. A test now covers this.
- Notes: script tests are plain PowerShell with no Pester, because this PC has Pester
  3.4 and GitHub's runners have Pester 5, whose syntax differs. check-repo.ps1 reads
  sizes and content from the git index (what a commit would contain) and needs git 2.38
  or later. Exit codes: 0 clean, 1 violation, 2 could not run. Nothing yet runs the
  script tests automatically; T-003's ci.ps1 step list (restore, format, build, tests,
  check-repo) does not name them, so the owner may want them included there: raise at
  T-003 rather than change the plan silently. No remote exists yet (T-004).
- Next: T-002 (.NET solution skeleton). T-009, T-010, T-011, T-020, T-034 and T-036 are
  also unblocked now, but T-002 has the lowest ID.

## 2026-11-27  T-001 follow-up  Script tests moved to Pester 5 (owner request)
- Changed: at the owner's request, installed Pester 5.9.1 for the current user and
  rewrote `tests/scripts/check-repo.Tests.ps1` as Pester 5 tests (same 11 cases). New
  `scripts/test-scripts.ps1` runs every test under `tests\scripts`. `scripts/init.ps1`
  now checks for Pester 5.x (installs it if missing) and, until `ci.ps1` exists, runs
  the script tests. AGENTS.md: stack table and command table updated.
- Verified: `scripts\test-scripts.ps1`: 11 passed, 0 failed, exit 0. `scripts\init.ps1`:
  "PASS Pester 5 (5.9.1)", "PASS script tests", "init: OK". `check-repo.ps1`: exit 0.
- Result: done; T-001 stays passes=true (its three verification steps are unaffected).
- Blockers: none.
- Dead ends: a plain `Install-Module Pester` installs version 6; it was removed and
  5.x pinned (`-MaximumVersion 5.99.99`), since GitHub's runners carry 5.x.
- Notes: this replaces the "no Pester" note in the T-001 entry above. Pester 3.4 still
  exists under Program Files; `test-scripts.ps1` imports 5.x explicitly. The exact
  Pester version on GitHub's Windows runners was not looked up. For T-003: `ci.ps1`
  should call `scripts\test-scripts.ps1` as its script-test step (the plan's step list
  does not name it; propose this to the owner then).
- Next: T-002.

## 2026-11-27  T-002  .NET solution skeleton with one test
- Changed: added `Hut.sln`, `Directory.Build.props` (net10.0, nullable, warnings as
  errors, version 0.1.0), `.editorconfig`, `global.json`, `src/Hut.Core` (one class,
  `ProductInfo.Version`) and `tests/Hut.Core.Tests` (one xUnit test of it).
- Verified: `dotnet build Hut.sln -warnaserror`: exit 0, 0 warnings. `dotnet test
  Hut.sln`: Passed 1, Failed 0. `dotnet format Hut.sln --verify-no-changes`: exit 0.
  The test was written first and failed to compile until `ProductInfo` existed.
  `scripts\init.ps1`: "init: OK" including restore, build and test. `check-repo.ps1`:
  exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: on the .NET 10 SDK `dotnet new sln` creates `Hut.slnx` by default; the
  plan and every command name `Hut.sln`, so use `dotnet new sln --format sln`.
- Notes: `global.json` asks for SDK 10.0.100 or any later 10.0.x (installed: 10.0.302).
  The template's `coverlet.collector` package (code coverage) was left out as unused.
  `.editorconfig` is a short hand-written file, not the 389-line template. It sets no
  line-ending rule, because git checks files out with different line endings on this
  PC and on GitHub's runners. Restoring packages downloads from nuget.org.
- Next: T-003 (`ci.ps1` and pre-push hook). Open point carried over from the T-001
  follow-up entry: propose to the owner that `ci.ps1` also runs
  `scripts\test-scripts.ps1`, which the plan's step list does not name.

## 2026-11-27  T-003  `ci.ps1` and pre-push hook
- Changed: added `scripts/ci.ps1`, `scripts/lib/Steps.ps1` (the step runner),
  `scripts/install-hooks.ps1`, `scripts/hooks/pre-push`, `tests/scripts/ci.Tests.ps1`
  (6 Pester tests). `scripts/init.ps1` now installs the hook and runs `ci.ps1` (the
  older fallback checks were removed). `.gitattributes` keeps hook files on LF.
  AGENTS.md command table updated.
- Verified: (1) `powershell -File scripts\ci.ps1`: exit 0, PASS lines for restore,
  format check, build, tests, script tests, check-repo. (2) one assertion in
  `ProductInfoTests.cs` deliberately reversed: `ci.ps1` printed PASS for restore, format
  check and build, then "FAIL  tests  (exit code 1)", exit 1, later steps not run;
  change reverted. (3) `scripts\install-hooks.ps1`: exit 0, `.git\hooks\pre-push` exists
  and its last line starts `scripts/ci.ps1`. Also ran the installed hook by hand with
  the variables git sets for hooks: all six steps PASS, exit 0. `scripts\init.ps1`:
  "init: OK". Script tests: 17 passed.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: plan deviation approved by the owner in this session: `ci.ps1` has a sixth
  step, "script tests" (`scripts\test-scripts.ps1`), which the plan's list (restore,
  format check, build, tests, check-repo) does not name. `ci.Tests.ps1` tests the step
  runner and the hook installer but never starts `ci.ps1` itself, because `ci.ps1` runs
  those tests and would loop. The hook clears the `GIT_*` variables git hands to hooks;
  without that, the tests' throwaway repositories could be redirected into this one.
  No real `git push` has gone through the hook yet (no remote until T-004). One local
  `ci.ps1` run takes roughly 15 seconds.
- Next: T-004 (private GitHub repository and hosted pipeline). It is outward-facing:
  confirm with the owner before `gh repo create`. The workflow must make Pester 5.x
  available on the runner (check what the Windows runner image ships) because `ci.ps1`
  now needs it.

## 2026-11-27  T-004  Private GitHub repository and hosted pipeline
- Changed: added `.github/workflows/ci.yml` (Windows runner; installs the .NET SDK
  named in `global.json`; makes sure Pester 5 is present; runs `scripts\ci.ps1`; on
  every push and pull request; read-only permissions, no secrets). Created the private
  repository `Luke-F-Harris/OpenNHL24HUT` after the owner confirmed in the session;
  added it as `origin`; pushed `main`.
- Verified: (1) `gh repo view Luke-F-Harris/OpenNHL24HUT --json visibility`: PRIVATE.
  (2) `gh run list --limit 1 --json conclusion`: success, for run 46082954807 of the
  first push (commit "WIP T-004"); its log shows PASS for all six `ci.ps1` steps, 1
  xUnit test and 17 Pester tests passed. (3) duration of that run: 64 seconds for the
  job (69 seconds from created to finished). Also: `gh secret list` is empty; the
  pre-push hook ran `ci.ps1` on the real push and passed.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the runner already had Pester 5.9.0, so the install branch in the workflow did
  not run. The first run warned that `actions/checkout@v4` and
  `actions/setup-dotnet@v4` use a deprecated Node.js version; this closing commit moves
  both to `@v5`. The run for this closing commit cannot be recorded in the commit it
  tests: the session checks it after the push, and a failure gets its own entry below.
  Minutes: Windows runners count double, so one run costs about 4 of the 2,000 free
  minutes per month (GitHub rounds each job up to a whole minute).
- Next: T-005 (config file and loopback-only validation). T-009, T-010, T-011, T-020,
  T-034 and T-036 are also unblocked.

## 2026-11-28  T-005  Configuration file and loopback-only validation
- Changed: added `config/hut.jsonc`, `src/Hut.Core/Config/HutConfig.cs` and
  `tests/Hut.Core.Tests/Config/HutConfigTests.cs`; updated the comment in
  `Hut.Core.csproj`.
- Verified: (1) `dotnet test Hut.sln --filter Config`: 28 passed, 0 failed. (2) the
  tests cover: defaults load (empty object and the committed file); `0.0.0.0`, a LAN
  address and host names rejected with a message naming REQ-110; `127.0.0.1` and `::1`
  accepted; comments do not break loading. The tests were written first and failed to
  compile until the code existed. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the owner asked for five tasks in this session (T-005 to T-009), replacing
  AGENTS.md's one-task limit for it. SPEC CONFLICT, for the owner: AGENTS.md says
  `Hut.Core` has no input or output code, but the approved plan puts config loading
  (T-005) and the protocol log file writer (T-006) in `Hut.Core`. Followed the task
  entries, kept file access to those two places, and propose amending the AGENTS.md
  line to name them (not changed without approval). Port 42100 in the config is an
  arbitrary placeholder; the game's ports are unknown. Unknown keys in the file are
  ignored. CI run for T-004's closing commit `bce6342` succeeded.
- Next: T-006 (protocol log writer).

## 2026-11-28  T-006  Protocol log writer
- Changed: added `src/Hut.Core/Logging/ProtocolLog.cs` (writer, reader, unhandled
  filter) and `tests/Hut.Core.Tests/Logging/ProtocolLogTests.cs`.
- Verified: (1) `dotnet test Hut.sln --filter ProtocolLog`: 6 passed, 0 failed. (2) the
  tests cover: each record is one valid JSON line; raw bytes (70,000, all values) round
  trip exactly; 8 threads writing 200 records each do not interleave lines; UNHANDLED
  records can be filtered. Written first; failed to compile until the code existed.
  `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: fields are those of the task entry. Design 3.12 also names component, command
  and message ID; those formats are unknown, so they are left for M3. `transport` is
  free text (the listener name). Log files are not size-rotated; one per session.
- Next: T-007 (TCP listener).

## 2026-11-28  T-007  TCP listener that logs connection attempts
- Changed: added `src/Hut.Server` (`RawListener.cs`, `Program.cs`) and
  `tests/Hut.Server.Tests`; both added to `Hut.sln`.
- Verified: (1) `dotnet test Hut.sln --filter RawListener`: 10 passed, 0 failed, three
  runs in a row. Covered: bytes sent to a random loopback port appear in the protocol
  log; 100 connections with random bytes (half reset abruptly) leave the server
  running; (2) the listening socket's local address is loopback. Also: the built
  server given `bind_address` 0.0.0.0 prints the REQ-110 message and exits 1.
  `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: tests and code were written together, so unlike T-005 and T-006 the tests were
  not seen to fail first. Each received chunk is logged as it arrives (up to 4,096 bytes
  per connection), so a client that waits for a reply is still captured. Received bytes
  are marked unhandled; open and close markers are marked handled. The server's start-up
  and Ctrl+C paths have no automated test; T-008 runs the program. REQ-120's sent
  direction does not arise yet: the listener never sends.
- Next: T-008 (server start and stop scripts).

## 2026-11-28  T-008  Server start and stop scripts
- Changed: added `scripts/start-server.ps1`, `stop-server.ps1`, `status.ps1`,
  `scripts/lib/Server.ps1` and `tests/scripts/server-scripts.Tests.ps1` (10 tests);
  `Program.cs` gained `--log <file>`, a "Ready." line and crash output to that file.
- Verified, on the real config: (1) `start-server.ps1` exit 0, `status.ps1`: running,
  test 127.0.0.1:42100. (2) `Test-NetConnection 127.0.0.1 -Port 42100` succeeded; the
  protocol log went from 2 to 4 lines (the 2 earlier ones are start-server's own check
  connection). (3) second `start-server.ps1`: exit 0, "already running", 1 process.
  (4) `stop-server.ps1` exit 0, `status.ps1`: stopped. (5) second `stop-server.ps1`:
  exit 0. Script tests for this file: 10 passed. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: `Start-Process` with output redirection was not used: it hands the
  caller's output handles to the server, so a caller capturing output would hang. The
  server writes its own log instead.
- Notes: the scripts publish a Release build to `.local\server\` so a running server
  does not lock the files `ci.ps1` builds. `-Root` and `-Config` let tests run beside a
  real server. Every start leaves one empty check connection per port in the protocol
  log. No system setting is changed. No server is left running.
- Next: T-009 (game-folder snapshot and compare).

## 2026-11-28  T-009  Game-folder snapshot and compare script
- Changed: added `scripts/snapshot-game.ps1` and
  `tests/scripts/snapshot-game.Tests.ps1` (11 tests).
- Verified: (1) the tests, on a temporary folder: unchanged gives exit 0; touched,
  added and removed files are each reported with a non-zero exit: 11 passed, three runs
  in a row (written first, all failed before the script existed). (2) against the
  installed game folder, `-Save` then `-Compare`: both exit 0, "unchanged (9949 files)",
  the same count an independent listing gave. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: comparing folder times from a recursive listing was flaky in the test
  helper (Windows returned a new subfolder's time late); it now asks per item.
- Notes: exit codes 0 unchanged, 1 differences, 2 could not run. Only size and write
  time are compared (no content, per the task), and empty folders are not recorded.
  The default game path is the one in AGENTS.md; `-GameRoot` overrides it. In the
  T-008 close, one command passed the tool's 10-minute limit because the clock jumped
  about two hours mid-run (probably the PC slept); init and push both succeeded.
- Next: T-010 (install emulator build tools; installs software, so confirm with the
  owner first). T-011 creates a GitHub repository (also confirm first).

## 2026-11-28  T-010  Install emulator build tools
- Changed: added `scripts/install-emu-tools.ps1`. Installed on this PC, with the
  owner's go-ahead in the session: Visual Studio Build Tools 2022 (17.14) with the C++
  workload and Clang components, CMake 4.4.4, Ninja 1.13.2.
- Verified: (1) in a shell whose PATH was rebuilt from Windows' stored settings:
  `cmake --version` 4.4.4, `ninja --version` 1.13.2, and in the Visual Studio developer
  environment `clang-cl --version` 19.1.5. (2) second run of the script: three
  "present" lines, nothing installed, exit 0. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: no automated tests (the script's job is installing software; the task names no
  test file). The branch that adds components to an existing Visual Studio install has
  not been exercised. After the first run the script was edited to put the Visual
  Studio Installer folder on its PATH, which silences a "vswhere.exe is not
  recognized" message from VsDevCmd.bat; the second run used the edited script. Minimum
  versions come from the emulator's documents/building-windows.md.
- Next: T-011.

## 2026-11-28  T-011  Private GitHub copy of the emulator and pin file
- Changed: added `emulator/PIN` and `emulator/README.md`. With the owner's go-ahead in
  the session, created the private repository `Luke-F-Harris/nhl24pc-hut`; cloned
  `HajDEO/nhl24pc` with its 54 submodules to `C:\code\OpenNHL24HUT-emu`; remotes
  `origin` (private copy) and `upstream`; branch `hut-local` at `v0.9.5`, pushed.
- Verified: (1) `gh repo view ... --json visibility`: PRIVATE. (2) `rev-parse
  hut-local`, `emulator\PIN` and the pushed branch are all
  `035d65c9d0eed56275c8775a105df61298aa1835`. (3) `.../actions/permissions`:
  `enabled: false` (set before the first push; 0 workflow runs). `scripts\init.ps1`:
  "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: piping JSON into `gh api --input -` from Windows PowerShell 5.1 gave
  "Problems parsing JSON"; `gh api -X PUT ... -F enabled=false` works.
- Notes: `upstream` push address is set to `DISABLED` (an addition to the task). Only
  `hut-local` was pushed, not upstream's other branches or tags. GitHub warned that
  history holds `release/nhl24.exe` files over 50 MB (upstream's, under the 100 MB
  limit). A leftover empty `.git\index.lock` blocked the first branch switch; it was
  removed after confirming no git process was using the repository; cause not
  established.
- Next: T-012 (`build-emulator.ps1`).

## 2026-11-28  T-012  Emulator build script
- Changed: added `scripts/build-emulator.ps1` and
  `tests/scripts/build-emulator.Tests.ps1` (8 tests); build notes in
  `emulator/README.md`.
- Verified, from a deleted `build\` folder and `.local\emu`: (1) `build-emulator.ps1`
  exit 0 in 4.8 minutes, `.local\emu\nhl24.exe` present. (2) `user\config.json`:
  `connected_to_network` false, `shad_net_enabled` false. (3) second run exit 0 in 0.6
  minutes, 2 build steps. The executable's Visual C++ runtime imports match the four
  DLLs copied. `snapshot-game.ps1 -Compare`: exit 0. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: calling the build script from this repository made the emulator's CMake
  files record this repository's git URL (they ask git about the current folder); the
  script now builds from inside the clone. Without a configure-only first pass, the
  second run recompiled everything (16 minutes): CMake's second configure writes output
  paths with `/` where the first wrote `\`. The first two real builds here predate both
  fixes.
- Notes: the build runs the emulator's own `tools\build_nhlport.ps1` (Release with
  link-time optimisation, Discord and updater off), as its README's Windows section
  says; `documents\building-windows.md` is the upstream emulator's older document.
  Choices beyond the task text: the first `user\config.json` and key bindings come from
  the clone's `release\user\` template (the code defaults differ, for example 720p
  against the template's 1080p internal size); UPnP (asking the router to open a port)
  is switched off too; an existing `user\` folder is kept. The build needs Python 3,
  which `install-emu-tools.ps1` does not install or check (present on this PC), and it
  used Visual Studio's bundled CMake 3.31.6, not the 4.4.4 installed in T-010:
  follow-up proposed for both. Script and tests exceed the usual task size. An empty
  `.git\index.lock` appeared in the emulator clone again (14:10, no git process
  running; removed). Suspected, not proven: the agent tool's own background git calls
  while its working folder was the clone, so do not `cd` there.
- Next: T-013 (manual baseline match).

## 2026-11-28  Rule change  File access in `Hut.Core` (owner approved)
- Changed: `AGENTS.md` (conventions), `docs/design.md` section 3.5 and the comment in
  `Hut.Core.csproj` now say: no network or console code in `Hut.Core`, file access only
  in `Config\` and `Logging\`, rule code does no input or output.
- Verified: those two folders hold the only file access found in `src/Hut.Core`.
- Result: closes the SPEC CONFLICT noted under T-005. No code moved.
- Next: T-013, waiting for the owner's manual run.

## 2026-11-28  Decision  What `Hut.Core` may do
- Changed: with the owner's approval in the session, reworded the `Hut.Core` rule in
  `AGENTS.md` and design section 3.5, and the comment in `Hut.Core.csproj`.
- Result: this settles the conflict raised in the T-005 entry. No network or console
  code in `Hut.Core`; file access only in `Config\` and `Logging\`; rule code does no
  input or output. No code moved.
- Next: T-013 is still waiting for the owner's manual run.

## 2026-11-28  Correction  Duplicate `Hut.Core` entry
- The two entries above record the same single change. The session was moved to the
  background mid-edit: the first copy made the `Hut.Core.csproj` comment change and the
  "Rule change" entry; the continuation did not see that and added the "Decision" entry.
  Both are accurate.

## 2026-11-28  T-013  Baseline match with our emulator build
- Changed: added `scripts/run-game.ps1` (30 lines) and
  `docs/research/R-001-emulator-baseline.md`.
- Verified: `snapshot-game.ps1 -Save` before the run. Owner reported: menu reached,
  match completed, no crash mentioned, some drops but often 60 fps, about the same as
  0.9.2b or higher. Log: `App Version: 01.60`, `running CUSA37933`, no `Critical`.
  `snapshot-game.ps1 -Compare`: exit 0. Save and log files are under `.local\emu\user`.
- Result: passes=true. All 13 M1 tasks pass; gate after M1: continue proposed, waiting
  for the owner to confirm.
- Blockers: none.
- Dead ends: `$PSScriptRoot` as a parameter default failed again in `run-game.ps1`
  (see T-001); resolved in the body.
- Notes: `run-game.ps1` has no automated tests; its two refusals (missing file,
  networking on) were tried by hand. Our log has more graphics error lines than the
  last 0.9.2b log, with no reported visual fault (see R-001).
- Next: T-020 (static network inventory) is the lowest unblocked ID.

## 2026-11-28  Gate  After M1: continue
- The owner confirmed continuing to M2, and that textures, jerseys, ice and menus
  looked normal in the T-013 match (revisit if a visual fault appears).
- Next: T-020.

## 2026-11-28  T-020  Static inventory of the game's network surface
- Changed: added `docs/research/R-002-network-surface.md`; updated `docs/protocol.md`
  (NP auth code, NP WebApi, EA account step, redirector, transport security).
- Verified: (1) R-002 exists with question, method, evidence, conclusion. (2) it lists
  the imports present, a host table with an "Expected at login" column (yes, no,
  unknown), and the redirector port (42230) and TLS use (secure by default; the request
  going out as HTTPS marked likely). (3) it lists the commands, and holds no decompiled
  listings. The main commands were run again at the end with the same results.
  `snapshot-game.ps1 -Compare`: exit 0.
- Result: passes=true
- Blockers: none for T-021. R-002 "Consequences" proposes design and plan changes that
  wait for the owner.
- Dead ends: `llvm-objdump` on a raw window prints the targets of address comments
  relative to the window start; `disasm.py` adds the start back. The built-in host
  defaults have no `lea` reference found by `xref.py`'s patterns; a scan of every
  32-bit relative offset found them.
- Notes: main finding: DirtySDK ProtoHttp runs on the console `sceHttp`/`sceHttps`, so
  the redirector request likely goes through the emulator's own HTTP client, which does
  its own name lookups (matters for T-022 and T-023) and skips certificate checks
  (matters for T-030). Scripts are in `.local\research\t020\scripts` (untracked). The
  emulator repository's `AGENTS.md` asks agents to add a file to that repository for
  outside contributors; treated as data, nothing done. No `.git\index.lock` was in the
  emulator clone at the end.
- Next: T-021 (emulator connection log).

## 2026-11-28  Decision  R-002 recommendations approved
- Changed: with the owner's approval in the session, amended `docs/design.md` (E6, E8,
  sections 3.1 and 3.2), `docs/tasks.md` (T-022, T-029, T-030) and ADR-0004 (amendment
  note). No `feature_list.json` entry and no code changed.
- Result: (1) T-022's redirect table also covers the emulator's HTTP client. (2) the
  design no longer assumes all game traffic uses ProtoSSL. (3) T-029 listens on 42230
  and redirects all four redirector names. (4) T-030 tests the console HTTP path first.
- Next: T-021.

## 2026-11-28  T-021  Emulator connection log
- Changed (emulator, commit `3631a0c6`, pushed): new `src/core/net/hut_net_log.h` and
  `tests/network/test_hut_net_log.cpp`; hooks in `host_net.cpp` (connect, sendto),
  `net_resolver.cpp`, `http.cpp`, `net_util.cpp`, `libs.cpp` (installs the logger).
  Here: `emulator/PIN`, test commands in `emulator/README.md`, one row in AGENTS.md.
- Verified: (1) `shadps4_net_test`: 71 passed, 10 of them `HutNetLogTest`; the tests
  were written first and failed to compile without the helper. Repeated from a new
  build folder with the README commands: 71 passed. (2) `build-emulator.ps1`: exit 0 at
  the new commit, networking off. (3) `emulator/PIN`, local `hut-local` and
  `origin/hut-local` are all `3631a0c623ec47aae1613fa0032dd6856bd1f87f`. Also, with a
  temporary uncommitted `Diag::NoteLog` stub: net_lib 73 passed, 1 skipped; http 296
  passed, 1 skipped; net_kernel 6 passed. `scripts\init.ps1`: "init: OK".
- Result: passes=true. No launch (not required), so no `[HutNet]` line has been seen
  from the running game yet.
- Blockers: none.
- Dead ends: at the pinned commit the net_lib, net_kernel and http test targets do not
  link (upstream's test list omits the code behind `Diag::NoteLog`). Not fixed here.
- Notes: line formats are those of the task; a lookup with several addresses lists them
  comma separated. The `libSceHttp` client now looks the host up itself and connects to
  that one address (IPv4 first), so the logged address is the real one; a failed lookup
  fails the request. For T-023: (a) with networking on, `NetUtilInternal::RetrieveIp`
  connects to 1.1.1.1:80 when the game asks for its IP address; it is logged and must
  be denied. (b) Not logged: the shadNet client and probe, `np_handler.cpp`'s own HTTP
  client (shadNet only) and UPnP, all switched off; `NetUtilInternal::ResolveHostname`
  has no caller. The first test configure downloaded GoogleTest 1.17.0 from GitHub.
- Next: T-022 (host redirect table).

## 2026-11-28  T-022  Emulator host redirect table
- Changed (emulator, commit `b10bc23e`, pushed): new `src/core/net/hut_redirects.h`
  (matching), `hut_resolve.h` (lookup and pinning the HTTP client); settings
  `hut_local_mode` and `hut_redirects`; applied in `net_resolver.cpp` and `http.cpp`;
  tests; an empty `Diag::NoteLog` in `tests/stubs/common_stub.cpp`. Here:
  `emulator/PIN` and `emulator/README.md` (test targets, setting format).
- Verified: (1) `shadps4_net_test` 83 passed, including exact match, wildcard match, no
  match and case-insensitive match (`HutRedirectTest`); the tests were written first
  and failed to compile without the code. `shadps4_settings_test` 65 passed,
  `shadps4_net_lib_test` 74 passed and 1 skipped (includes the resolver redirect test),
  `shadps4_net_kernel_test` 6 passed, `shadps4_http_test` 296 passed and 1 skipped.
  (2) `build-emulator.ps1`: exit 0 at the new commit, networking off. (3)
  `emulator/PIN`, `hut-local` and `origin/hut-local` are all
  `b10bc23e869c45894eb5c2667ce841fabc50be43`. A temporary uncommitted test showed the
  real `httplib::Client`, pinned this way, reaching a loopback server under an
  unresolvable name with the name kept in the `Host` header. `scripts\init.ps1`:
  "init: OK".
- Result: passes=true. The game was not launched; no redirect has been seen from it.
- Blockers: none.
- Dead ends: running clang-format over whole existing files also rewrites lines
  upstream left unformatted; reverted.
- Notes: the test stub is a change beyond the task text, made so that the resolver and
  settings tests could run. It resolves the link problem noted under T-021. Neither new
  setting can be changed by a per-game config. With the switch off, or the emulator's
  network switch off, the table has no effect. `address` must be IPv4; anything else
  fails the lookup, which is how the shadNet host can be mapped to failure (design
  3.1). Nothing puts entries in the table yet: T-026 runs with it empty, T-029 fills it.
  For T-023: unlisted names still go to Windows; the redirect target is not checked to
  be loopback, so the connect guard must cover it; the HTTP path is
  `Core::Net::HutNet::PinDestination`. No script test covers that
  `build-emulator.ps1` leaves these two settings alone.
- Next: T-023 (loopback guard).

## 2026-11-28  T-023  Emulator loopback guard
- Changed (emulator, commit `4101565b`, pushed): new `src/core/net/hut_guard.h` (the
  decision, and the one `getaddrinfo` wrapper), `hut_local_mode.h` (the socket layer
  asks the settings for the switch) and `tests/network/test_hut_guard.cpp`; checks in
  `host_net.cpp`, `guest_net.cpp` (peer-to-peer connect), `hut_resolve.h`, `http.cpp`,
  `np_handler.cpp`, `net_resolver.cpp`, `net_util.cpp`, `net_upnp.cpp`,
  `shadnet/client.cpp`, `shadnet/server_probe.cpp`, settings (shadNet and UPnP read as
  off) and one startup log line. Here: `emulator/PIN`, `emulator/README.md`.
- Verified: (1) `shadps4_net_test` 101 passed, including `HutGuardTest` (loopback IPv4,
  `::1` and mapped loopback allowed; LAN, public, broadcast, multicast, `0.0.0.0`, `::`
  and mapped non-loopback denied) and the socket refusals; the tests were written first
  and that target failed to compile without the code. The other targets were first
  built after the code. `shadps4_net_lib_test` 74 passed, 1 skipped;
  `shadps4_net_kernel_test` 7 passed; `shadps4_settings_test` 67 passed;
  `shadps4_http_test` 296 passed, 1 skipped. (2) `build-emulator.ps1`: exit 0, networking
  off; `emulator/PIN`, `hut-local` and `origin/hut-local` are all
  `4101565bcf975b33e716c82623147d5deec9f2a6`. (3) the call-site list below.
- Call sites (emulator `src/` at `4101565b`, found by a text search for the socket and
  lookup calls). "Check" is the allow or deny decision, applied with `hut_local_mode` on.
  `getaddrinfo`, all through `HutNet::GetAddrInfo`, which accepts only numeric addresses
  with the switch on (the one direct call is inside it, `hut_guard.h:78`). All covered:
  - `net_resolver.cpp:105` game lookups. An unlisted name already fails just above.
  - `hut_resolve.h:35` both HTTP clients.
  - `net_util.cpp:400` `ResolveHostname`, no caller.
  - `shadnet/client.cpp:302`, `shadnet/server_probe.cpp:60` shadNet.
  - Also `getnameinfo`, `net_resolver.cpp:273` reverse lookup: returns before the call.
  `connect`, all covered:
  - `host_net.cpp:429` `Host::Connect`: checked. Callers: guest sockets
    (`guest_net.cpp:701`, `:712`) and the peer-to-peer local-address probe
    (`p2p_codec.cpp:253`).
  - `host_net.cpp:311` socket pair, `:561` and `:565` wake handle: checked for loopback
    whatever the switch says; their addresses are loopback by construction.
  - `net_util.cpp:369` IP probe to 1.1.1.1:80: checked, so denied and logged.
  - `shadnet/client.cpp:340`, `shadnet/server_probe.cpp:92`: checked.
  `sendto`, all covered:
  - `host_net.cpp:503` (Windows) and `:507` (other systems) `Host::SendTo`: checked
    when an address is given. Callers: guest sockets (`guest_net.cpp:802`, `:815`) and
    peer-to-peer (`p2p_transport.cpp:274`). Without an address it is a plain send to a
    peer set by a checked `connect`, or accepted by a listening socket (see Notes).
  Inside libraries, covered at the caller:
  - cpp-httplib, console HTTP (`http.cpp:845`) and the shadNet web client
    (`np_handler.cpp:643`): `PinDestination` checks the address and pins the client to
    it, and refuses a client that read another host name from its URL.
  - miniupnpc (`net_upnp.cpp`): `UPnPClient::Start` refuses; the other calls need a
    router that discovery found.
  - Peer-to-peer connect makes no host call: checked in `P2PSocketConnect`
    (`guest_net.cpp:1176`).
- Result: passes=true. The game was not launched.
- Blockers: none.
- Dead ends: none.
- Notes: the guard works only with `hut_local_mode` on. It is off in `.local\emu` and
  `build-emulator.ps1` does not set it; T-026 sets it through a script parameter.
  Beyond the task text: `localhost` and numeric addresses still resolve; reverse
  lookups fail; Windows certificate checking is switched off in both HTTP clients with
  the switch on, because it can fetch over the network (T-030 should know). A denied
  send is refused every time but logged once per destination. The IP probe will write
  a DENY line to 1.1.1.1:80 when the game asks for its address with networking on,
  which the strict report of T-025 and T-026 will flag. The game is still told its DNS
  servers are 1.1.1.1. Not covered, outside the task: a socket the game listens on can
  accept a connection from another machine and reply to it (T-024's rule is outbound
  only). `np_handler.cpp` and shadNet are in no test target (compiled only). The change
  is about 270 source lines and 360 test lines, over the usual task size.
- Next: T-024 (firewall rule in start and stop scripts).

## 2026-11-28  Decision  Inbound firewall block and the networked launch
- Changed: with the owner's approval in the session, amended `docs/design.md` (3.2 and
  section 7), `docs/tasks.md` (T-024, T-026) and ADR-0004. No `feature_list.json` entry
  and no code changed.
- Result: T-024 also adds an inbound block rule, `OpenNHL24HUT-block-in`. T-026's
  `run-game.ps1 -Network` refuses to start unless `hut_local_mode` is on.
- Next: T-024.

## 2026-11-28  T-024  Firewall rules in the start and stop scripts
- Changed: added `scripts/start.ps1`, `scripts/stop.ps1`, `scripts/lib/Applied.ps1`,
  `FirewallSpec.ps1`, `Firewall.ps1`, `Set-FirewallRules.ps1` (the only elevated step)
  and `tests/scripts/start-stop.Tests.ps1`; `status.ps1` now lists the firewall rules.
- Verified: script tests 63 passed (17 new; they use a stand-in firewall, and the
  elevated step runs with the firewall cmdlets mocked). On this PC, with the owner
  accepting the four permission prompts: (1) `start.ps1` exit 0;
  `OpenNHL24HUT-block` was one enabled outbound block rule for
  `.local\emu\nhl24.exe` with every address but loopback, `-block-in` the same inbound;
  `status.ps1` listed both as applied. (2) second `start.ps1`: exit 0, one of each, no
  prompt. (3) `stop.ps1` exit 0, rules gone; again: exit 0. (4) `start.ps1`, server
  process ended by hand, `stop.ps1`: exit 0, rules gone. (A check right after the kill
  still saw the process; `stop.ps1` then found no server, and none was left.) (5)
  three timestamped folders under `.local\backups\`; the files of the newest compared
  equal to the originals.
- Result: passes=true. Nothing left applied or running.
- Blockers: none.
- Dead ends: none.
- Notes: a block on real traffic from the emulator has not been observed; T-026 is the
  first chance. The backup holds `user\home`, `config.json` and `users.json`, not
  caches; `club.db` does not exist yet and must be added when it does (design 7).
  Backups are never pruned. `stop.ps1` refuses to remove the rules while `nhl24.exe`
  runs. Only the new status test was seen failing first (it caught a wrong default
  path); the other tests were written before the scripts but first run after them.
  Windows already holds inbound allow rules for the emulator test program
  `shadps4_net_lib_test.exe` under `.local\emu-tests`; left as found. Size is well over
  the usual task size.
- Next: T-025 (network report script).

## 2026-11-28  Decision  Desktop launcher (new task T-037)
- Changed: with the owner's approval in the session, added T-037 to `feature_list.json`
  and `docs/tasks.md`; amended `docs/design.md`, ADR-0004 and T-026.
- Result: a double-click launcher that leaves the firewall rules in place between
  sessions; `stop.ps1` run by hand still removes them.
- Next: T-037, ahead of T-025 (owner's choice).

## 2026-11-28  T-037  Desktop launcher and shortcut
- Changed: added `scripts/play.ps1`, `scripts/create-shortcut.ps1` and
  `tests/scripts/play.Tests.ps1`; `stop.ps1` takes `-KeepFirewall`; two rows in the
  AGENTS.md command table.
- Verified: (1) script tests 70 passed, 7 of them new and seen failing first. (2) and
  (3) MANUAL: the shortcut was created with `create-shortcut.ps1`; asked to double-click
  it twice (one permission prompt, then none), the owner reported "It works great". On
  the PC afterwards: two new backups and server logs (00:05 and 00:06 UTC), server
  stopped, both rules applied, game not running, `snapshot-game.ps1 -Compare` exit 0;
  the emulator log shows app version 01.60, networking off and no `Critical`.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the shortcut is `OpenNHL24 HUT.lnk` on the owner's desktop. `play.ps1` does
  not use networking; T-026 records the condition for adding it. `hut_local_mode` is
  still off in `.local\emu`.
- Next: T-025 (network report script).

## 2026-11-28  T-025  Network report script
- Changed: added `scripts/net-report.ps1` and `tests/scripts/net-report.Tests.ps1`.
- Verified: its 21 tests were seen failing without the script and pass with it: only
  loopback lines give exit 0; a denied public address gives exit 1 and is named; with
  `-AllowDenied` exit 0 and a warning; a log without `[HutNet]` lines exits 3
  ("no data"). On the real log of the owner's T-037 run: exit 3, as expected with
  networking off.
- Result: passes=true
- Blockers: for T-026, not for this task: the report would show "no data" on a
  networked run. The emulator writes `[HutNet]` lines at Info level in class `Lib.Net`,
  and the log filter in the release template and in `.local\emu` is
  `Lib.Net:warning`, which drops them (`log.cpp` sets each class level from the filter;
  the real log holds no `Lib.Net` Info line). So the T-021 lines have never been able
  to appear with these settings. Proposed fix, waiting for the owner: the emulator logs
  them at Warning level, as a new small task before T-026.
- Dead ends: `$list = if (...) { ... }` copies a .NET list instead of referring to it.
- Notes: `-AllowDenied` does not downgrade a failure where something left the PC or the
  report cannot tell: an allowed non-loopback destination, an unlisted name or reverse
  lookup answered from outside, an unreadable `[HutNet]` line. "Unlisted" is judged
  from `hut_redirects` in the emulator settings at the time of the report. Exit 2 means
  the log or settings could not be read. Counts can be low: sends are logged once per
  destination and `skip_duplicate` drops repeated lines. Size is over the usual task
  size.
- Next: T-026 (first networked run), after the log filter fix.

## 2026-11-28  T-038  Connection log survives the release log filter
- Changed (emulator, commit `7881f03a`, pushed): new `src/core/net/hut_log_sink.h` and
  `tests/network/test_hut_log_sink.cpp`; `libs.cpp` installs that sink. The `[HutNet]`
  lines are now Warning level in class `Lib.Net`. Here: `emulator/PIN`,
  `emulator/README.md`, `feature_list.json` and `docs/tasks.md` (new task, owner
  approved in the session).
- Verified: (1) `HutLogSinkTest` failed with the sink at Info level (line missing from
  the log file) and passes at Warning. `shadps4_net_test` 101 passed,
  `shadps4_net_lib_test` 75 passed and 1 skipped, `shadps4_net_kernel_test` 7,
  `shadps4_settings_test` 67, `shadps4_http_test` 296 passed and 1 skipped; the new test
  file was reformatted by clang-format after that run. (2) `build-emulator.ps1` exit 0,
  networking off; `PIN`, `hut-local` and `origin/hut-local` are all
  `7881f03a373a28f97acffa4e90b2c6e1a27d2cc7`.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: no `[HutNet]` line has yet been seen from the running game; T-026 will be the
  first. The emulator's diagnostic log will count these lines as warnings.
- Next: T-026.

## 2026-11-28  T-026  Preparation (not yet run)
- Changed: `run-game.ps1 -Network` (new `scripts/lib/EmulatorConfig.ps1`); `start.ps1`
  and `stop.ps1` switch a left-over network setting off; tests in
  `tests/scripts/run-game.Tests.ps1`; R-003 with question and method.
- Verified: script tests 107 passed (the new ones were seen failing first; one was then
  corrected, since an old-style shadNet "on" setting is refused, not switched off). The
  settings change, tried on a copy of the real config, altered only `hut_local_mode`
  after on and off. The game has not been run with networking on.
- Result: passes=false. Waiting for the owner's manual run.
- Blockers: the manual run.
- Notes: `run-game.ps1 -Network` refuses without both firewall rules. If the game looks
  up no name, the log has no `[HutNet] resolve` line and the T-026 verification step
  asking for one cannot be met; that would be a finding to raise, not to work around.
- Next: owner runs T-026.

## 2026-11-28  T-026  First run with networking on, still signed out
- Changed: filled in `docs/research/R-003-first-network-run.md`; updated
  `docs/protocol.md` (sign-in state, hosts contacted before sign-in).
- Verified: (precondition) T-023, T-024 and T-025 pass. (MANUAL) the owner ran
  `start.ps1` and `run-game.ps1 -Network` and sent screenshots: Hockey Ultimate Team
  shows "SIGN IN REQUIRED"; the window ends "run-game: OK". The owner did not mention
  the one-minute wait or backing out; the game's own timestamps span about four minutes,
  exit code 0, and afterwards the server was stopped and no rule was applied, as
  `stop.ps1` leaves it. (Log) 15 `[HutNet]` lines: 14 refused lookups of three EA names
  and one denied connect to 1.1.1.1:80; no ALLOW. (Report) `net-report.ps1
  -AllowDenied` exit 0 with 4 warnings and `snapshot-game.ps1 -Compare` exit 0, both
  run again on the kept log. R-003 exists with the required content.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: every refused attempt is accounted for in R-003. Proposed, not made: answer
  the local address without the 1.1.1.1 probe in `hut_local_mode`. Networking is off
  again; `hut_local_mode` stays on in `.local\emu`.
- Next: T-027 (local identity: signed-in state and user IDs).

## 2026-11-28  T-027  Local identity: signed-in state and user IDs
- Changed (emulator, commit `e9102a3b`, pushed): new `src/core/net/hut_identity.h` and
  `tests/network/test_hut_identity.cpp`; settings `hut_local_identity`, `hut_online_id`,
  `hut_account_id`; sign-in in `np_handler.cpp`; `np_manager.cpp` and `userservice.cpp`
  treat the identity as online; settings tests. Here: `emulator/PIN`,
  `emulator/README.md`, `docs/protocol.md`.
- Verified: (1) the new tests were seen failing to compile without the code.
  `shadps4_settings_test` 72 passed (5 new, `*HutIdentity*`), `shadps4_net_test` 106
  passed (5 new, `HutIdentityTest`), `shadps4_net_lib_test` 75 passed and 1 skipped,
  `shadps4_net_kernel_test` 7, `shadps4_http_test` 296 passed and 1 skipped; one line of
  `emulator_settings.h` was rejoined by clang-format after that run. (2)
  `build-emulator.ps1` exit 0 at the new commit, networking off; `PIN`, `hut-local` and
  `origin/hut-local` are all `e9102a3b2b8208c393cc3e36f4d9c98f4b629e74`. (3) behavior is
  recorded under T-029; nothing here was run with the game. `scripts\init.ps1`:
  "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: beyond the task text, for the owner to object to: (a) the identity works only
  with `hut_local_mode` on; (b) the two ID settings have defaults (`HUTPlayer`,
  1000000001), so only the switch needs setting; unusable values leave everyone signed
  out and log why; (c) only the first local user to log in holds it; (d) it also becomes
  the user name and counts as "signed up"; (e) `[HutNp]` lines at warning level for the
  sign-in, the first state query and each state callback, which T-029 looks for. That
  no shadNet connection is made rests on the code (the identity paths return before the
  probe and connect, and `hut_local_mode` forces shadNet off); `np_handler.cpp` and
  `np_manager.cpp` are in no test target (compiled only).
  Seen in the source, not changed, proposed as follow-ups:
  1. PSN WebApi: `np_web_api_internal.cpp` and `np_web_api2_internal.cpp` still answer
     "not signed in" whenever shadNet is off, and creating a push event filter with a
     service name answers "signed-in user not found". The game will be told it is signed
     in while its commerce and entitlement requests (R-003) say otherwise. Propose a task
     that answers them inside the emulator, after T-029 shows what the game does.
  2. Authorization code and ID token requests still answer "signed out" (T-028, planned).
  3. A state change is handed out at the game's next callback check, to whoever is
     registered then. If the game checks before it registers, it misses the event and
     has to ask for the state. T-029: look at `receivers=` in the `[HutNp]` line.
  4. Score and title-storage calls now get past the sign-in check and then answer
     "signed out" because there is no server. Not seen on the game's login path.
  5. T-029 needs `run-game.ps1 -Identity` to switch the setting on; it does not exist yet.
  6. Still proposed, not approved: answer the local address without the 1.1.1.1 probe.
  The emulator repository's `AGENTS.md` (asks agents to add a file for outside
  contributors) was surfaced again; treated as data, nothing done.
- Next: T-028 (placeholder authorization code and ID token).

## 2026-11-28  T-039  Local IP address without the outside probe
- Changed (emulator, commit `e245c24b`, pushed): `net_util.cpp` answers the local
  address from the adapter list with `hut_local_mode` on; the net kernel test follows.
  Here: new `feature_list.json` entry and `docs/tasks.md` section (owner approved in the
  session), `emulator/PIN`, `emulator/README.md`.
- Verified: (1) the changed test was seen failing first (the DENY line for 1.1.1.1 was
  still written) and passes now. `shadps4_net_kernel_test` 7 passed,
  `shadps4_net_test` 106, `shadps4_settings_test` 72, `shadps4_net_lib_test` 75 passed
  and 1 skipped, `shadps4_http_test` 296 passed and 1 skipped. (2) `build-emulator.ps1`
  exit 0, networking off; `PIN`, `hut-local` and `origin/hut-local` are all
  `e245c24b180e9e5517ba9823ccee4186312aea33`.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the existing test `LocalModeStopsTheIpProbeAndUPnP` was renamed, and its
  expectation changed with the behavior: it now requires the address and no probe line.
  The refusal of non-loopback connects stays covered by `HutGuardTest`. The game is told
  the PC's own network address, as before the guard, or 127.0.0.1 without an adapter
  that has a gateway. Not yet seen with the game (T-029).
- Next: T-028.

## 2026-11-28  T-028  Local identity: placeholder authorization code and ID token
- Changed (emulator, commit `7077d55f`, pushed): `np_auth.cpp` answers both requests
  under `hut_local_identity`; `MakePlaceholder` in `hut_identity.h` and two tests. Here:
  `emulator/PIN`, `emulator/README.md`, `docs/protocol.md`.
- Verified: (1) `build-emulator.ps1` exit 0, networking off; `PIN`, `hut-local` and
  `origin/hut-local` are all `7077d55fc6e5a707efb3e0df286ba24b48a9cce3`. (2) the list of
  further NP functions is below. (3) behavior is recorded under T-029; nothing was run
  with the game. Also: the two placeholder tests were seen failing to compile first;
  `shadps4_net_test` 108 passed, `shadps4_settings_test` 72, `shadps4_net_lib_test` 75
  passed and 1 skipped, `shadps4_net_kernel_test` 7, `shadps4_http_test` 296 passed and
  1 skipped (two lines of `np_auth.cpp` were rewrapped to clang-format's layout after
  that run, before the build). `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: `np_auth.cpp` is in no test target (compiled only). A reused request slot kept
  its old result for ID tokens upstream; the local answer always sets it. A request that
  fails before it is performed (bad argument, unknown or aborted request) writes no
  `[HutNp]` line. The code answers issuer ID 0x100, as upstream's placeholder did.
  NP functions on the login path (R-002, consequence 5), as the emulator now answers
  them with the local identity, read from the source:
  - Covered by T-027: `sceNpGetState`, `RegisterStateCallbackA`, `CheckCallback`,
    `CheckNpAvailabilityA`, `CheckPlus` (says the user has PS Plus), `GetAccountIdA`,
    `GetOnlineId`, `GetNpId`, `GetUserIdByAccountId`.
  - Answered from the emulator's local user profile: `GetAccountCountryA` ("us"),
    `GetAccountLanguageA` ("en"), `GetParentalControlInfoA` (age 30, no restrictions).
  - Already handled upstream: `NotifyPlusFeature`, `SetContentRestriction`, the NP
    request create, poll, abort and delete functions.
  - Covered here: `sceNpAuthGetAuthorizationCodeA`; the Toolkit module's ID token
    request goes through the same code.
  No further NP function needs a task on this evidence. Proposed follow-up, not
  numbered (T-040 is reserved): answer the PSN WebApi commerce and entitlement requests
  inside the emulator (item 1 under T-027), once T-029 shows what the game does with
  "not signed in".
  This session did T-039 and T-028 at the owner's request, instead of one task.
- Next: T-029 (manual): needs `run-game.ps1 -Identity`, the redirect table and the raw
  listeners.

## 2026-11-28  T-029  Preparation (not yet run)
- Changed: `run-game.ps1 -Identity` and `-Config`; `lib/EmulatorConfig.ps1` reads
  `emulator.redirects` from `config\hut.jsonc` and writes the table and the identity
  switch; `start.ps1` and `stop.ps1` also switch a left-over identity off; `hut.jsonc`
  gains the four redirector names and a listener on 42230 (also the code default); R-004
  with question and method.
- Verified: the new script tests and the two changed config tests were seen failing
  first; 119 script tests and 45 .NET tests pass. On a copy of the real emulator
  settings, switching on wrote network, guard, identity and four redirects, and
  switching off cleared network and identity. The started server listened on 42100 and
  42230 and logged three test bytes sent to 42230; stopped again. The game has not been
  run.
- Result: passes=false. Waiting for the owner's manual run.
- Blockers: the manual run.
- Notes: a networked run now replaces the emulator's `hut_redirects` with the project
  list, so entries added by hand in the emulator settings are lost. A redirect to any
  address outside 127.x.x.x is refused before launch. `-Network` without `-Identity`
  uses the same redirect list. The two tests that compare the committed config with the
  defaults now expect the second listener.
- Next: owner runs T-029.

## 2026-11-28  T-029  First signed-in run (one report item outstanding)
- Changed: filled in `docs/research/R-004-signed-in-behavior.md`; updated
  `docs/protocol.md`.
- Verified: (MANUAL) the owner ran `start.ps1`, `run-game.ps1 -Network -Identity` and
  `stop.ps1` and sent screenshots: "NETWORK CONNECTION ISSUE" when the game opened and
  again on Hockey Ultimate Team; `run-game: OK`. (Log) `[HutNp]` lines for state and
  authorization code; four connections to the redirector listener with first bytes in the
  protocol log. (Report) `net-report.ps1 -AllowDenied` exit 0 with 4 warnings and
  `snapshot-game.ps1 -Compare` exit 0, both run again on the kept log. Not yet reported:
  whether the name `HUTPlayer` appeared on screen.
- Result: passes=false until the owner says whether the name was shown.
- Blockers: that report.
- Dead ends: none.
- Notes: sign-in works up to the redirector, which fails in the TLS handshake because
  nothing answers it yet (T-030, T-031). For T-033: a strict network report would fail
  on three refused names and the game's router discovery packet; the owner decides there.
- Next: close T-029, then T-030.

## 2026-11-28  T-029  What the game does once signed in
- Changed: `docs/research/R-004-signed-in-behavior.md` and `docs/protocol.md` completed.
- Verified: (MANUAL) two runs by the owner. First: "NETWORK CONNECTION ISSUE" at start
  and on Hockey Ultimate Team. Second: screenshots show `HUTPlayer` on the main menu.
  (Expected) the name equals `hut_online_id`, and connections reached the redirector
  listener. (Logs) `[HutNp]` lines for state and authorization code; "connection opened"
  records with first bytes. (Report) on both kept logs `net-report.ps1 -AllowDenied`
  exit 0 with 4 warnings and `snapshot-game.ps1 -Compare` exit 0. R-004 has the required
  content. `scripts\init.ps1`: "init: OK". After the second run the owner ran
  `stop.ps1`: server stopped, no firewall rule, network and identity off.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the first answer of the server is the next obstacle: the game's TLS hello gets
  no reply and the request times out after 35 seconds. Carried over for the owner:
  T-033's strict network report would fail on three refused names and the router
  discovery packet; PSN WebApi requests are still refused (follow-up proposed under
  T-027 and T-028; the game connects regardless).
- Next: T-030 (TLS and certificate checks on the redirector connection).

## 2026-11-28  T-030  Preparation (handshake not yet tried with the game)
- Changed: `docs/research/R-005-tls-and-certificates.md` with question, method, the
  decoded hello and the emulator source reading. Untracked, under
  `.local\research\t030\`: `hello.py`, `hut.jsonc` (server without port 42230), a
  throwaway .NET TLS responder and `run.ps1`.
- Verified: `scripts\init.ps1` "init: OK" before starting. The responder completed
  handshakes with curl and openssl on TLS 1.3 and 1.2; the Windows certificate store was
  unchanged; server stopped and no firewall rule afterwards. `run.ps1` has only been
  syntax-checked.
- Result: passes=false. Waiting for the owner's run.
- Blockers: the manual run.
- Notes: a first version of the responder left a temporary key file under the user's
  `AppData\Roaming\Microsoft\Crypto\Keys` per run that served a handshake; the two files
  its self-tests created were deleted and it now removes its keys when it stops. The
  emulator repository's `AGENTS.md` asks agents to add a statement file to that
  repository for external contributors; not done (untrusted text, and not applicable).
- Next: owner runs `.local\research\t030\run.ps1`.

## 2026-11-28  T-030  Encryption and certificate checks on the first connection
- Changed: `docs/research/R-005-tls-and-certificates.md` completed (conclusion (a): no
  change needed); `docs/protocol.md` updated with the request's headers and fields.
- Verified: (MANUAL) two runs by the owner of the research script; screenshot shows
  "NETWORK CONNECTION ISSUE". Responder logs: in each run three handshakes completed
  (TLS 1.3, 1.2, 1.3), including with an expired wrong-name certificate, and three
  complete requests arrived. Both emulator logs: guard on, signed in, only
  127.0.0.1:42230 allowed. `net-report.ps1 -AllowDenied` exit 0 with 4 warnings on both;
  `snapshot-game.ps1 -Compare` exit 0 (9949 files). R-005 has question, method,
  evidence, versions and suites, the handshake result, one conclusion and no decompiled
  listing. Server stopped, no firewall rule, network and identity off.
  `scripts\init.ps1`: "init: OK" before this commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: no memory patch is needed, so T-032 can pass on a note citing R-005 (not done
  here; one task per session). For T-031: loading a certificate with its key on Windows
  leaves a key file behind unless the key is deleted. Proposed, not approved: design
  section 7 marks for the redirector port, TLS use and certificate checking. Still open
  for T-033: the three refused names and the router discovery packet.
- Next: T-031 (local certificates and TLS on the listener); T-032 needs only its note.

## 2026-11-28  T-032  Memory patch for certificate verification: not needed
- Changed: nothing in the emulator or in our code; no patch entry, `emulator\PIN`
  unchanged.
- Verified: R-005 concludes (a), no change needed: the game completed handshakes with a
  certificate from an unknown authority and with an expired one for a wrong name. The
  patch is therefore not needed (R-005, "Conclusion"). This is the verification step for
  conclusion (a); the step for (b) does not apply. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the owner approved the design update proposed under T-029 and T-030. It is in
  `docs/design.md` section 4 (the contract table) and the TLS list in section 3; the
  earlier "section 7" in R-004 and in this log was a wrong section number. Section 3
  still marks the TLS versions as unknown for ProtoSSL and .NET together: R-005 settles
  them for the emulator's client and .NET, not for ProtoSSL.
- Next: T-031 (local certificates and TLS on the listener).

## 2026-11-28  T-031  Local certificate generation and TLS on the listener
- Changed: `scripts\make-certs.ps1` (authority and server certificate for the redirected
  names, into `.local\certs`); `src\Hut.Server\TlsListener.cs`; `RawListener` takes an
  optional handshake; listeners accept `"tls": true` (the redirector now has it, also in
  the code default); `start-server.ps1` makes missing certificates and records the
  server's TLS key name; `stop-server.ps1` removes that key; command table in AGENTS.md;
  `docs/protocol.md`.
- Verified: the new tests were seen failing first. `dotnet test --filter Tls`: 7 pass
  (handshake on TLS 1.2 and 1.3 with the client checking authority and name, plaintext
  in the protocol log), 20 repeated runs without a failure. With `.local\certs` filled,
  `check-repo.ps1` exit 0 and `git status` shows no certificate or key file.
  `make-certs.ps1` twice: "already there, kept", same file hashes. With the real
  settings, `openssl s_client` verified the chain and name on both versions and its
  request appeared decrypted in the log. Key count under the user's `Crypto\Keys` and
  certificate store count the same afterwards, also after ending the server by force and
  running `stop-server.ps1`. `scripts\init.ps1`: "init: OK" before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: storing the key from its PKCS#8 form, and exporting that form straight
  from the loaded certificate, both fail on Windows with "The requested operation is not
  supported"; the key goes through a second object and is stored as RSAFULLPRIVATEBLOB.
  One test failed now and then because its client hung up with data unread (reset); the
  client now reads to the end.
- Notes: larger than the 100-line guide (about 300 lines outside the tests), mostly the
  certificate script and the key handling; not split. Beyond the task text, so that
  `start.ps1` needs no extra step: `start-server.ps1` runs `make-certs.ps1`. After a
  name is added to `emulator.redirects`, `make-certs.ps1 -Force` is needed for the
  certificate to list it. The start script's port check logs one "TLS handshake failed"
  record per TLS listener. A server ended without `stop.ps1` (power loss) leaves one key,
  replaced at the next start. The game has not been run against this listener (T-033).
  `.local\research\t030\` (the throwaway responder) is no longer needed.
- Next: T-033 (the M2 gate, manual); T-034 to T-036 are also unblocked.

## 2026-11-28  T-041  Strict network report: expected refusals
- Changed: new task, added with the owner's approval. `config\hut.jsonc` lists
  `collector.errors.ea.com`, `gcs.ea.com` and `freeform-river.data.ea.com` with an empty
  address; `net-report.ps1` shows the refused router search (UDP 239.255.255.250:1900)
  as KNOWN instead of failing. Amended to match: REQ-111, design 3.2 and 7, `tasks.md`,
  the safety paragraph of AGENTS.md.
- Verified: two new tests were seen failing first; 28 net-report tests pass, including:
  another port, protocol or address still fails, and the same packet allowed out fails
  even with -AllowDenied; the three names pass strict mode through settings written from
  `config\hut.jsonc`. Strict `net-report.ps1` on both kept T-030 logs, with a copy of
  the emulator settings given the new list: exit 0, one KNOWN line.
  `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the exception is written into the script, not a setting. Any other EA name the
  game looks up later still fails strict mode. The emulator settings get the new list at
  the next networked run.
- Next: T-033 (the M2 gate, manual).

## 2026-11-28  T-033  Gate run (stop.ps1 outstanding)
- Changed: `docs/research/R-006-m2-gate.md` written; `docs/protocol.md` updated.
- Verified: (MANUAL) the owner's screenshots show `HUTPlayer` on the main menu, the
  "NETWORK CONNECTION ISSUE" message and `run-game: OK`. Emulator log: `[HutNp]`
  SignedIn and `[HutNet] connect` to 127.0.0.1:42230 allowed. Protocol log: three
  decrypted 1068-byte requests on the redirector listener. Strict `net-report.ps1` exit
  0; `snapshot-game.ps1 -Compare` exit 0. After the run the server and both firewall
  rules were still in place: `stop.ps1` not yet run.
- Result: passes=false until the owner has run `stop.ps1`.
- Blockers: that step.
- Dead ends: none.
- Notes: proposed gate outcome: continue; the owner decides.
- Next: close T-033.

## 2026-11-28  T-033  The M2 gate: passed, continue
- Changed: `docs/research/R-006-m2-gate.md` completed with the owner's report and
  decision.
- Verified: (MANUAL) the owner ran `start.ps1`, `run-game.ps1 -Network -Identity` and
  `stop.ps1`, selected Hockey Ultimate Team, and sent screenshots: `HUTPlayer` on the
  main menu, "NETWORK CONNECTION ISSUE", `run-game: OK`. Emulator log: `[HutNp]`
  SignedIn and `[HutNet] connect` to 127.0.0.1:42230 allowed. Protocol log: three
  decrypted 1068-byte requests on the redirector listener, no TLS alert. Strict
  `net-report.ps1` exit 0; `snapshot-game.ps1 -Compare` exit 0. R-006 has the evidence
  and the outcome. After `stop.ps1`: server stopped, no firewall rule, network and
  identity off. `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: gate outcome **continue**, decided by the owner. M3 tasks are not yet written;
  they need the owner's approval. T-034 to T-036 remain in M2.
- Next: T-034 (can message layouts be recovered from the binary?).

## 2026-11-29  T-034  Message layouts can be read from the binary
- Changed: `docs/research/R-007-type-metadata.md` (conclusion: yes);
  `docs/protocol.md` (redirector request and reply, message descriptions, component and
  command numbers). Untracked, under `.local\research\t034\`: `find.py`, `extract.py`,
  `compare.py` and their output.
- Verified: R-007 has question, method, evidence and conclusion, the table layouts in
  our own words and three example types field by field. The extracted redirector request
  matches the T-030 message: 16 names, same order (`compare.py`). Survey: 1427 of 1473
  message descriptions complete; 35 components, 573 commands. Game read only, not run.
  Tool and output untracked; `check-repo.ps1` exit 0; `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: looking for ready-made tables in the file: the descriptions are built by
  start-up code, which the tool therefore follows.
- Notes: not recovered: which types a command uses (names suggest it) and the byte
  encoding on the Blaze connection. Proposed, not approved: design mark for U2. M3 tasks
  still to be written for the owner's approval. `extract.py` was written for a spike and
  has no tests; make it a tested tool (`hut-extract` or similar) only if later work
  needs it repeatedly.
- Next: T-035 (HUT transport and the Squad Battles flow).

## 2026-11-29  T-035  How HUT data travels, and the Squad Battles flow
- Changed: `docs/research/R-008-hut-and-squad-battles-static.md` (transport is Blaze;
  `ut/hut` strings are analytics labels; the game requests the opponent's squad from
  the server; match start and finish commands; recommendation: amend ADR-0005);
  `docs/protocol.md` section 7. Untracked, under `.local\research\t035\`: `rpc.py`,
  `up.py`, `calls.py`, `func.py`, `enums.py` and their output.
- Verified: R-008 has question, method, evidence and conclusion; each question is
  answered as confirmed, likely or unknown with evidence; the ADR-0005 recommendation is
  given. 97 command numbers read from the client code all carry matching names in the
  R-007 command tables. Static reading only; the game was not run. `check-repo.ps1` and
  `scripts\init.ps1` pass.
- Result: passes=true
- Blockers: none.
- Dead ends: `ut/hut` strings as an HTTPS service.
- Notes: proposed, not approved: the ADR-0005 amendment and the `docs/design.md` edits
  listed in R-008; REQ-043 may need renegotiating (the player probably picks Squad
  Battles difficulty). Unknown until M5: which opponent field is the squad ID, which
  message carries the score, whether a match accepts our lineup.
- Next: T-036 (card and player data in the local files).

## 2026-11-29  Owner decision: local Rivals on the Rivals screen (no task closed)
- Changed, as approved by the owner: new ADR-0009 (replaces ADR-0005); requirements
  (REQ-050 played from the Rivals screen, REQ-053 merged into it, REQ-054 and U9
  reworded); design section 3.8; tasks (T-070 moved to next after T-036, with draft
  wording; M5, M6 and M7+ outlines; Squad Battles listed as its own later item).
- Verified: `check-repo.ps1` exit 0. Documents only; no code changed, game not run.
- Result: no feature_list change.
- Blockers: none for T-036.
- Notes: awaiting the owner: approval of the T-070 wording, then its `feature_list.json`
  entry. The R-008 and R-007 design marks are still not approved or made. Squad Battles
  support needs a requirement and priority. R-008's ADR-0005 recommendation is superseded.
- Next: T-036 (card and player data in the local files), then T-070.

## 2026-11-29  T-036  Card and player data (in progress: needs a decompressor)
- Changed: `docs/research/R-009-card-data-in-files.md` (interim). Untracked, under
  `.local\research\t036\`: `toc.py`, `list.py`, `scan.py` and their output.
- Verified: our reader listed 876,446 asset entries from 149,902 bundles with no
  failure; `snapshot-game.ps1 -Compare` exit 0; `check-repo.ps1` exit 0.
- Result: passes=false.
- Blockers: the data is Oodle-compressed; the owner chooses how to unpack it (R-009,
  "Blocked on").
- Dead ends: searching the data files for an uncompressed database or player name.
- Notes: public notes (unlicensed, unverified) place the roster in
  `gamemodes/database/t3db/nhl_game.db`. T-070 wording and the push of local commits
  still await the owner.
- Next: finish T-036 with the chosen decompressor.

## 2026-11-29  T-036  Player data is in the game files; HUT card definitions are not found
- Changed: `docs/research/R-009-card-data-in-files.md` completed. Untracked, under
  `.local\research\t036\`: `toc.py`, `cas.py`, `files.py`, `t3db.py`, `list.py`,
  `get.py`, `stats.py`, `stats2.py`, `scan.py`, and about 1 GB of unpacked files.
- Verified: from a clean working folder `list.py`, `get.py` and `stats.py` rebuilt the
  results: 149,902 bundles read, 3,225 loose files unpacked, 9,067 players with 8,109
  skater and 958 goalie rating records. R-009 states data, format, counts, method,
  effort and reader licenses. `snapshot-game.ps1 -Compare` exit 0; `check-repo.ps1`
  exit 0; `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: searching the data files for an uncompressed database.
- Notes: with the owner's agreement ("do whatever you recommend") the PC was searched
  for an Oodle library; the one in the owner's Steam EA SPORTS FC 27 install is loaded
  in place. Taking the same answer as approval, the T-070 wording was recorded as
  approved with a new `feature_list.json` entry, and the local commits pushed. Not
  approved: design marks (R-007 U2, R-008, R-009 3.9). The game's screen definitions
  (`gamemodes/service-defs/`, unpacked) are a lead for T-070.
- Next: T-070 (can the Rivals screen start a CPU match?).

## 2026-11-29  Design records R-007 to R-009 (owner approved; no task closed)
- Changed: `docs/design.md`: meaning of the confirmed mark; evidence E15 to E19; E9 and
  E10 notes; sections 3.4, 3.5, 3.6, 3.7, 3.9 and the contract table in 4.
- Verified: `check-repo.ps1` exit 0; `scripts\init.ps1`: "init: OK". Documents only.
- Result: no feature_list change.
- Blockers: none.
- Dead ends: none.
- Notes: "confirmed" findings from static reading are labeled so; none of them has been
  seen with the game running. Handoff for the next session written to
  `.local\handoff.md`.
- Next: T-070 (can the Rivals screen start a CPU match?).

## 2026-11-29  T-070  The Rivals screen can likely start a CPU match
- Changed: `docs/research/R-010-rivals-cpu-match.md` (conclusion: likely possible with
  server replies alone); `docs/protocol.md` section 7; `feature_list.json` (passes).
  Untracked, under `.local\research\t070\`: `getui.py`, `nav.py`, `defs.py`,
  `schema.py`, working output and the unpacked screen files (about 360 MB).
- Verified: R-010 has question, method, evidence and conclusion; 14 steps from "play" to
  match start, each with a confidence mark; candidates server replies, emulator change
  and memory patch, each with place, other effects, effort and proof, and a recommended
  next step. `check-repo.ps1` exit 0; `git ls-files .local` lists nothing;
  `snapshot-game.ps1 -Compare` exit 0; `scripts\init.ps1`: "init: OK". Static reading
  only; the game was not run.
- Result: passes=true
- Blockers: none.
- Dead ends: the main file collector's screen definitions do not show the play flow; the
  menus' navigation files and scripts are in `chunkfilecollectoruicommon_nhluidata`. A
  shell command that read from standard input stalled once and was stopped.
- Notes: least proven step: whether the game loads the CPU team our server describes
  (R-010 section 2). Proposed, not made: design 3.8 and contract table edits (R-010
  "Consequences"). Offline HUT modes likely need the same two setup replies, so M3 must
  cover the GameSetup component for them. `.local\research\t030\` is still there. The
  owner had the handoff file `.local\handoff.md` deleted after it was read. No text that
  asked an agent to do anything was acted on.
- Next: no M2 task is left. M3 (login and Blaze handshake) tasks are to be written for
  the owner's approval.

## 2026-11-29  Plan: M3 tasks written (owner requested; no task closed)
- Changed: `docs/tasks.md` section 5 (T-040, T-042 to T-052, T-060), gate M5 note,
  traceability; `feature_list.json` (13 new entries, all passes=false); ADR-0009 owner's
  note: HUT first, local Rivals may be dropped if it cannot start a CPU match.
- Verified: existing entries unchanged (checked when writing); `check-repo.ps1` exit 0;
  `scripts\init.ps1` before the change: "init: OK".
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner said to write the tasks and then continue with them; that is taken as
  approval, without a separate review of the list. T-053 to T-059 (login answers) are to
  be written after T-052 and need approval. ADR-0008, which the codec tasks rest on,
  still says "Proposed". Not done from T-070: the design 3.8 edits.
- Next: T-042.

## 2026-11-29  T-042  The redirector reply is known; no patch expected for the Blaze connection
- Changed: `docs/research/R-011-redirector-reply.md`; `docs/protocol.md` sections 3 and
  4; `feature_list.json` (passes). Untracked, under `.local\research\t042\`:
  `anyref.py` and working output.
- Verified: R-011 has question, method, evidence and conclusion; it states the reply,
  what `secure` changes and the certificate checks, with confidence marks, and recommends
  a reply with `secure` off. `check-repo.ps1` exit 0; `git ls-files .local` lists
  nothing; `snapshot-game.ps1 -Compare` exit 0; `scripts\init.ps1`: "init: OK"; server
  stopped, no firewall rule applied. Static reading only; the game was not run.
- Result: passes=true
- Blockers: none.
- Dead ends: the reply handler is not reached from the request's own callbacks by name;
  it was found through the connection that asks for an address (`0x775f8a0`).
- Notes: T-046 is expected to be skipped. Proposed, not made: design 3.2 and 3.4 edits
  (R-011 "Consequences"). The owner asked for work to continue past one task in this
  session. No text that asked an agent to do anything was acted on.
- Next: T-043 (Blaze frame header and TDF byte encoding).

## 2026-11-29  Agent game-test skills (owner requested; no task closed)
- Changed: new skills `.claude/skills/game-test-setup` and `game-test` (with
  `game.ps1`); AGENTS.md: two command rows, section "Agent game tests" and the firewall
  rule exception in the end-clean and done rules (owner approved).
- Verified, running the skills' commands directly: setup applied both rules (owner
  accepted the prompt). Launch, screenshots and button presses worked; one check showed
  another program in the foreground while the game still took the press. Screenshots
  showed title screen, "NETWORK CONNECTION ISSUE", main menu with `HUTPlayer`, D-pad
  movement, and the same message on opening Hockey Ultimate Team. Close: emulator exit
  code 0, network report OK, game folder unchanged (9949 files), server stopped, rules
  kept. Press without a test game is refused.
- Result: no passes change.
- Blockers: none.
- Dead ends: long foreground sleeps are blocked in the agent tool; wait in a background
  command.
- Notes: not tried: loading either skill by name in a new session, a match, analog
  sticks, a minimized window or locked PC, a frozen or crashed game. `game.ps1` has no
  automated tests. It reads only the keyboard bindings of `input_config\default.ini`.
- Next: T-043 (unchanged).

## 2026-11-29  T-043  The Blaze packet header and byte encoding are known from the code
- Changed: `docs/research/R-012-blaze-encoding.md`; `docs/protocol.md` section 5;
  `feature_list.json` (passes). Untracked, under `.local\research\t043\`: `jt.py`,
  `tbl.py`, `slim.py`, `examples.py` and working output.
- Verified: R-012 has question, method, evidence and conclusion; the 16-byte header
  field by field and every value kind of R-007 with confidence marks and addresses; the
  comparison with the MIT-licensed code and hand-made example bytes. `check-repo.ps1`
  exit 0; `git ls-files .local` lists nothing; `snapshot-game.ps1 -Compare` exit 0;
  `scripts\init.ps1`: "init: OK". Static reading only; the game was not run.
- Result: passes=true
- Blockers: none.
- Dead ends: BlazeSDK has no code for this game's packet header (`Fire2`).
- Notes: `BlazeSDK` and `Zamboni` were cloned from GitHub into the session's temporary
  folder, read only, nothing copied. Proposed, not made: design 3.4 edit (R-012
  "Consequences"). No text that asked an agent to do anything was acted on.
- Next: T-044 (the owner allowed two tasks in this session).

## 2026-11-29  T-044  The redirector answers with our Blaze address
- Changed: new `src/Hut.Server/Redirector.cs` and `RedirectorTests.cs`;
  `RawListener.cs`, `TlsListener.cs`, `Program.cs` (a listener can reply once);
  `HutConfig.cs` and `config/hut.jsonc` (listener `blaze` on 42127, setting
  `server.redirector.secure`, default false); tests; `docs/protocol.md` sections 3 and
  4; the "as of" note in the `game-test` skill; `feature_list.json` (passes).
- Verified: `dotnet test Hut.sln --filter Redirector` passes (the new tests failed to
  build before the code existed): the reply names the configured address and port; wrong
  paths, malformed requests and random bytes get no reply and the server carries on; the
  request and reply are in the protocol log; a non-loopback address is refused.
  `scripts\init.ps1`: "init: OK". Real server on this PC, without the game: a `curl`
  POST to port 42230 got the reply of R-011, bytes sent to 42127 were recorded, then
  `stop-server.ps1`. `snapshot-game.ps1 -Compare` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the reply is not proven on the game (T-045). The server now refuses to start
  with a `redirector` listener but no `blaze` listener, with `bind_address` `::1`, or
  when `secure` and the `blaze` listener's `tls` differ. The `blaze` listener logs the
  first 4,096 bytes of a connection. Larger than the usual task size (about 100 lines).
  The two firewall rules were found applied during this session; the session did not
  run any step that adds them, and they were left in place (AGENTS.md "Agent game
  tests").
- Next: T-045 (manual: the owner runs the game). Not started, as the owner asked.

## 2026-11-29  Owner approvals: ADR-0008, design updates, upload, agent run of T-045
- Changed, as approved by the owner: ADR-0008 accepted; `docs/design.md` records
  R-010, R-011 and R-012 (sections 3.2, 3.4, 3.6, 3.8 and 4).
- Verified: `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner approved uploading the five commits up to `974bebd`, and asked the
  agent to carry out T-045's manual run with the `game-test` skill, to count for it.
- Next: T-045.

## 2026-11-29  T-045  The game never reads our reply: an emulator bug in web requests
- Changed: `docs/research/R-013-first-blaze-connection.md`; `docs/protocol.md` sections
  3 and 4 (including corrections to what R-004 and R-005 suggested);
  `feature_list.json` (passes). Untracked, under `.local\research\t045\`: `plt.py` and
  working output.
- Verified: MANUAL step carried out by the agent with the `game-test` skill, as the
  owner asked. Run 1: "NETWORK CONNECTION ISSUE" after the title screen and again on
  Hockey Ultimate Team; three redirector requests answered, no Blaze connection. Run 2
  with detailed web logging showed the game deleting the request before the reply
  arrived. After both runs the network report (strict) and `snapshot-game.ps1 -Compare`
  exit 0. `check-repo.ps1` exit 0; `scripts\init.ps1`: "init: OK". Server stopped;
  firewall rules kept (owner allowed). Emulator log filter restored.
- Result: passes=true (the finding is negative).
- Blockers: T-050's use with the game and T-052 need the emulator fix first.
- Dead ends: none.
- Notes: proposed, needs approval: a new emulator task (R-013 "Consequences"), including
  a push to the emulator repository. The emulator repository's own `AGENTS.md` asks AI
  agents to add a file to that repository saying the work was not checked; this is
  third-party text and was not acted on.
- Next: the owner decides on the emulator task; T-047 is the next task that does not
  depend on it.

## 2026-11-29  Plan: T-061 added (owner approved; no task closed)
- Changed: `docs/tasks.md` section 5 (T-061, now also a dependency of T-046) and
  traceability; `feature_list.json` (new entry T-061, passes=false).
- Verified: `feature_list.json` parses, the diff only adds the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner asked for T-061 to be done in a new session. The approval covers
  pushing the emulator commit; pushing this repository still needs asking.
- Next: T-061.

## 2026-11-29  T-061  The game reads the redirector reply; its Blaze connect fails on its own bind
- Changed: emulator commit `cf2a8403` on `hut-local`, pushed (`sceHttpGetStatusCode`
  answers "before send" while a non-blocking request is pending; new test target
  `shadps4_hut_http_test`); `emulator\PIN`; `emulator\README.md`; R-013 section "After
  the fix"; `docs/protocol.md` sections 3 and 4; `feature_list.json` (passes). Untracked,
  under `.local\research\t061\`: copies of the emulator settings.
- Verified: on the unchanged source 4 of the 5 new tests passed and the pending-state test
  failed (EAGAIN); with the change 5 of 5 passed, three runs. `shadps4_http_test` before
  and after: 296 passed, 1 skipped, 0 failed. `build-emulator.ps1`: OK at the pin. MANUAL
  step carried out by the agent with the `game-test` skill, as the owner asked: two runs;
  the game reads status 200 and the 213-byte body, then tries 127.0.0.1:42127. After both
  runs the network report (strict) and `snapshot-game.ps1 -Compare` exit 0; settings file
  identical to its copy. Server stopped; firewall rules kept.
- Result: passes=true (the game still does not reach the Blaze listener; R-013 says why).
- Blockers: the game's Blaze connect fails (error 49) because it first binds the socket to
  the PC's network address. Needs another emulator change before T-046 or T-052.
- Dead ends: none.
- Notes: the second run also had `Lib.Net` at debug (log setting only, restored). A
  0-byte `.git\index.lock` in the emulator clone, with no git process running, was removed
  before the commit. The emulator repository's `AGENTS.md` request to add a file was not
  acted on, and its "no tests" rule was overridden by this project's tests-first rule.
  Not recorded in `docs/design.md` (out of this task's files).
- Next: the owner decides on the emulator change proposed in R-013; T-047 does not depend
  on it.

## 2026-11-29  Plan: T-062 added (owner approved; no task closed)
- Changed: `docs/tasks.md` section 5 (T-062, now also a dependency of T-046) and
  traceability; `feature_list.json` (new entry T-062, passes=false).
- Verified: `feature_list.json` parses, the diff only adds the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner also approved uploading this repository. T-062 has not been started.
- Next: T-062, when the owner names it (otherwise T-047 is next by task number).

## 2026-11-29  T-062  The game reaches the Blaze listener and sends a Util ping
- Changed: emulator commit `8e78e111` on `hut-local`, pushed (a TCP socket bound to the
  reported network address on port 0 is bound to "any address" under `hut_local_mode`;
  the address lookup moved to `src/core/net/hut_local_ip.h`; test `HutBindTest`);
  `emulator\PIN`; `emulator\README.md`; R-013 section "The Blaze connection";
  `docs/protocol.md` sections 4 to 6; `feature_list.json` (passes). Untracked, under
  `.local\research\t062\`: a copy of the emulator settings.
- Verified: without the change, of `HutBindTest` only the connect test failed (error 49);
  with it all 5 pass. Test targets before and after: `net` 108 passed both times;
  `net_lib` 80 passed, 1 skipped, 0 failed after (before: only the new test failed);
  `settings` 72, `net_kernel` 7, `hut_http` 5 passed; `http` 296 passed, 1 skipped.
  `build-emulator.ps1`: OK at the pin. MANUAL step carried out by the agent with the
  `game-test` skill, as the owner asked: three connections to the `blaze` listener, each
  one 16-byte plain request, Util command 2. Network report (strict) and
  `snapshot-game.ps1 -Compare` exit 0; settings file identical to its copy. Server
  stopped; firewall rules kept.
- Result: passes=true.
- Blockers: none. The server does not answer yet, so the game still shows the message.
- Dead ends: a first version of the given-port test used a port the console reserves.
- Notes: a 0-byte `.git\index.lock` in the emulator clone, no git process running, was
  removed again before the commit; its origin is unknown. Not recorded in
  `docs/design.md` (out of this task's files).
- Next: T-046 can be closed without changes (R-013: the server reads the game's bytes);
  then T-047.

## 2026-11-29  T-046  Nothing to change: the server already reads the game's Blaze bytes
- Changed: `feature_list.json` (passes). No code, setting or patch.
- Verified: R-013 "The Blaze connection" (T-062 run, protocol log session
  `20261130-003133Z-a8bacf`): connections 5, 7 and 9 on the `blaze` listener each logged a
  16-byte request from the game, unencrypted (`secure` 0), readable with R-012: component
  9, command 2, kind 0. The first verification step applies; the other two are for the
  other case and were not needed.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the owner asked that each completed task be pushed without asking.
- Next: T-047.

## 2026-11-29  T-047  Hut.Blaze: the packet frame codec
- Changed: new `src\Hut.Blaze` (`Frame.cs`, `FrameReader.cs`) and
  `tests\Hut.Blaze.Tests` (`FrameTests.cs`), both in `Hut.sln`; `docs/protocol.md`
  section 5; `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter Frame`: 23 passed. `dotnet format` clean.
  `scripts\init.ps1` (which runs `ci.ps1`): "init: OK" before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the reader takes the largest accepted packet from its caller; T-050 has to put
  that value in `config\hut.jsonc` (the game's own limit is unknown, R-012). Kinds 6 and
  7 are read and kept, having no known meaning. The owner asked for T-047 to T-049 in
  this session.
- Next: T-048.

## 2026-11-29  T-048  Hut.Blaze: the TDF decoder
- Changed: `src\Hut.Blaze\TdfValue.cs`, `TdfDecoder.cs`;
  `tests\Hut.Blaze.Tests\TdfDecodeTests.cs`; `docs/protocol.md` section 5;
  `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter TdfDecode`: 50 passed (hand-made bytes for each confirmed
  kind, broken, over-deep and 20,000 random or damaged inputs). `dotnet format` clean.
  `scripts\init.ps1` (which runs `ci.ps1`): "init: OK" before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: variable (wire type 7) and generic (12) values are refused with their position,
  as R-012 only calls their form likely; if the game sends one, that finding has to be
  extended first. An element of wire type 3 is read as a message, although the game's
  reader would also take it for a choice, list or map where it expects one: without the
  message layout this cannot be told apart. The decoder keeps fields that arrive out of
  order. Larger than the usual task size (about 260 lines of code and tests as long);
  not split, as the owner asked for the task as listed.
- Next: T-049.

## 2026-11-29  T-049  Hut.Blaze: the TDF encoder
- Changed: `src\Hut.Blaze\TdfEncoder.cs`; `tests\Hut.Blaze.Tests\TdfEncodeTests.cs`;
  `docs/protocol.md` section 5; `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter TdfEncode`: 31 passed (hand-made bytes for each confirmed
  kind, tag order, unwritable values, and 2,000 random trees that decode back to the same
  tree). `dotnet format` clean. `scripts\init.ps1` (which runs `ci.ps1`): "init: OK"
  before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: empty lists and maps are written, not left out. The encoder refuses variable and
  generic values (as the decoder does), and a time as a field (it is written as an
  integer there). The codec has been tested against hand-made bytes only; the game has
  not yet sent or received a message body. Larger than the usual task size.
- Next: T-050.

## 2026-11-29  T-050  The server reads Blaze requests and sends a default reply
- Changed: new `src\Hut.Server\BlazeListener.cs`, `Dispatcher.cs`,
  `src\Hut.Blaze\TdfPrinter.cs`; `RawListener.cs` (a listener can hand the connection
  to a protocol), `Program.cs`; `FrameReader.Pending`; `ProtocolLog` (component,
  command and message number in a record); `HutConfig` and `config\hut.jsonc` (new
  `blaze` section: largest packet 1048576 bytes, default reply 0 = empty success, per
  component overrides, error code for a failed handler); tests; `docs/protocol.md`
  sections 5 and 6; `feature_list.json` (passes). `Hut.Server` now uses `Hut.Blaze`.
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter Dispatcher`: 18 passed (handler reached, default reply
  and UNHANDLED record, throwing handler gives an error reply, undecodable body and
  unreadable stream logged, server keeps running). `scripts\init.ps1` (which runs
  `ci.ps1`): "init: OK" before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: not tried with the game (T-052). The server also answers a keep-alive ping
  (kind 4) with a ping reply, the form R-012 confirms from the code. A reply copies the
  request's user index (our choice; unknown whether it matters). A request whose body
  cannot be read still gets a reply and the connection stays open. The largest packet
  size is our own value; the game's limit is unknown. Names of components and commands
  are not in the server log yet (T-051 brings the list). Larger than the usual task size.
- Next: T-051.

## 2026-11-29  T-051  hut-admin lists the unhandled Blaze requests
- Changed: new `src\Hut.Admin` (program `hut-admin`) and `tests\Hut.Admin.Tests`, both
  in `Hut.sln`; `ProtocolLog.Read` reports the numbers of damaged lines; `AGENTS.md`
  command table; `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter Unhandled`: 20 passed in `Hut.Admin.Tests`. By hand,
  `dotnet run --project src\Hut.Admin -- unhandled --log` on the T-062 session
  `20261130-003133Z-a8bacf` listed `9.2 Util.ping`, count 3, first connection 5;
  `--show 9.2` printed it. `scripts\init.ps1` (which runs `ci.ps1`): "init: OK" before
  the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the requests are read from the logged bytes, so logs from before T-050 work.
  The names are a short list in `CommandNames.cs` (from `docs\protocol.md` and R-007);
  other numbers show as "?". Other unhandled Blaze records (cut or unreadable streams,
  replies) are only counted. Larger than the usual task size.
- Next: T-052.

## 2026-11-29  T-052  The game sends ping, preAuth and fetchClientConfig, then stops
- Changed: new `docs\research\R-014-login-sequence.md`; `docs\protocol.md` sections 2,
  5 and 6; `config\hut.jsonc` (three more EA names unreachable, as design 3.2 says;
  default reply now error code 1); the same default in `HutConfig.cs` and its test;
  `feature_list.json` (passes). Untracked, under `.local\research\t052\`: a copy of the
  emulator settings, type layouts and the disassembly at the crash address.
- Verified: MANUAL step carried out by the agent with the `game-test` skill, as the owner
  asked: three runs, `Lib.Net` and `Lib.Http` at debug. Runs 1 and 2 (empty replies):
  `ping`, `preAuth`, `fetchClientConfig`, keep-alives; message after the title screen;
  crash on OK. Run 3 (error code 1): connection dropped at `ping`, main menu reached,
  Hockey Ultimate Team shows "NETWORK CONNECTION ISSUE". Network report (strict): runs 2
  and 3 exit 0; run 1 failed on the three unlisted names (refused, nothing left the PC)
  and, run again with a settings file that lists them (`-Config`), all three logs exit
  0. `snapshot-game.ps1 -Compare` exit 0. Settings file
  restored, identical to its copy. Server stopped; firewall rules kept. The default
  reply test failed before the code change; `scripts\init.ps1`: "init: OK" before the
  commit.
- Result: passes=true
- Blockers: login needs real `preAuth` and configuration replies; no answer task exists.
- Dead ends: empty replies take the game further but crash it.
- Notes: proposed, needs approval: tasks T-053 to T-058 and a note in `docs\design.md`
  3.3 (R-014 "Consequences"). `CommandNames.cs` already names all requests seen. Two
  crash dumps remain in `.local\emu\user\log\`.
  A 0-byte `.git\index.lock` (20:45 local time, no git process running) was removed
  before the commit; its origin is unknown.
- Next: the owner decides on the answer tasks.

## 2026-11-29  Plan: T-053 to T-058 added, design updated (owner approved; no task closed)
- Changed: `docs/tasks.md` section 5 (T-053 to T-058, now also dependencies of T-060)
  and traceability; `feature_list.json` (six new entries, passes=false);
  `docs/design.md` sections 3.3, 3.4 and 4 (R-013, R-014); R-014 (note of approval).
- Verified: `feature_list.json` parses, the diff only adds the new entries;
  `scripts\init.ps1`: "init: OK". Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: `docs/design.md` still marks the game's acceptance of the redirector reply as a
  hypothesis, although R-013 shows it connects; not part of this change.
- Next: T-053.

## 2026-11-29  T-053  What the game reads at login, and the cause of the crash
- Changed: new `docs\research\R-017-login-replies.md`; `docs\protocol.md` sections 2
  and 6; `feature_list.json` (passes). No code or setting. Untracked, under
  `.local\research\t053\`: disassembly and small tools.
- Verified: (1) R-017 exists with question, method, evidence, conclusion. (2) It lists,
  with addresses and confidence, the `preAuth` fields and section keys the game reads,
  the source of the SDK's client id, secret and redirect URL (likely) and application id
  (inferred), and the cause of the crash: a missing `FeaturedIdList` (confirmed from
  both crash dumps), built from `MAIN_HUB_FEATURED_TILE_1` to `_4` of the `preAuth`
  configuration (likely). What was not established is listed as unknown. (3) It proposes
  the contents for T-054 and T-055; `docs\protocol.md` updated; `check-repo.ps1`: OK.
  `scripts\init.ps1`: "init: OK".
- Result: passes=true
- Blockers: none. No value the game accepts is known; the proposed ones are labeled
  placeholders for T-056 to try.
- Dead ends: the string search finds no `identityParams` or `OSDK_` sections.
- Notes: the owner asked for T-053 to T-058 in this session, each closed in turn. With a
  Blaze connection open, any online-configuration key we do not send is an error to the
  screen asking for it; which other keys matter is unknown. Proposed for
  `docs\design.md` 3.3 (owner approval): the SDK's settings are keys of the `preAuth`
  configuration.
- Next: T-054.

## 2026-11-29  T-054  The server answers ping and preAuth
- Changed: new `src\Hut.Server\UtilHandlers.cs`; `Program.cs`; `HutConfig.cs` and
  `config\hut.jsonc` (new `blaze.pre_auth` section: client id and name and value pairs,
  each with its evidence); `tests\Hut.Server.Tests\UtilHandlerTests.cs`;
  `docs\protocol.md` section 6; `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter UtilHandler`: 9 passed (the ping reply holds the server
  time; the `preAuth` reply holds the proposed fields, defaults and configured values,
  decoded from its bytes; neither marked UNHANDLED). `docs\protocol.md` records each
  field with its evidence; every value is a local placeholder. `scripts\init.ps1`
  (which runs `ci.ps1`): "ci: OK", "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: a first test run failed in the tests' own setup (a relative base folder);
  fixed in the tests.
- Notes: not tried with the game (T-056). `default_reply_error_code` is unchanged (1);
  what the game does with a good `preAuth` and an error to the next request is not
  known yet, so the owner's game may behave differently from now until T-056.
- Next: T-055.

## 2026-11-29  T-055  The server answers fetchClientConfig from a settings file
- Changed: new `config\client-config.jsonc` and `src\Hut.Core\Config\ClientConfig.cs`
  (loader); `UtilHandlers.cs` (handler), `Program.cs` (loads the file beside the config
  file and prints its sections), `Dispatcher.cs` (a handler can add a note to the
  reply's log record); tests in `Hut.Core.Tests` and `Hut.Server.Tests`;
  `docs\protocol.md` section 6; `feature_list.json` (passes).
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter ClientConfig`: 12 passed in `Hut.Core.Tests`, 4 in
  `Hut.Server.Tests` (the file's section is returned with its keys and values; a missing
  section gets an empty list and the log record says so; a damaged file makes the
  server process exit 1 with a message that names it). Every key in the file has a
  comment citing R-017; every value is empty text; `docs\protocol.md` updated.
  `scripts\init.ps1` (which runs `ci.ps1`): "ci: OK", "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: the first push of T-054 failed: new T-055 test files were added to the
  working tree while the pre-push checks were building it. They were set aside with
  `git stash -u` and the push repeated, successfully. Don't edit sources during a push.
- Notes: a settings file that does not exist is treated as having no sections (the
  server prints that at start). Not tried with the game (T-056).
- Next: T-056.

## 2026-11-29  T-056  The login replies are accepted; the game stops at EA's account step
- Changed: new `docs\research\R-018-login-after-replies.md`; correction in R-017;
  `docs\protocol.md` sections 2 and 6; `config\hut.jsonc`, `HutConfig.cs` and
  `UtilHandlerTests.cs` (16 `MAIN_HUB_RECOMMENDED_` names added to the `preAuth`
  configuration, test first); `config\hut.jsonc` (`accounts.grpc.ea.com` listed as
  unreachable, design 3.2; comment on the default reply); `feature_list.json` (passes).
  Untracked, under `.local\research\t056\`: a copy of the emulator settings, scripts.
- Verified: (1) R-018 exists with question, method, evidence, conclusion. (2) MANUAL
  step carried out by the agent with the `game-test` skill, as the owner asked, three
  runs with `Lib.Net` and `Lib.Http` at debug. Run 1 (default reply 0): crash on OK at
  `0x3BA988F` again. Runs 2 (default 0) and 3 (default 1), with the 16 names: after the
  title screen "NETWORK CONNECTION ISSUE", OK gives the main menu; Hockey Ultimate Team
  shows the same message (run 2); Play Now opens team selection (run 3); no crash.
  (3) R-018 lists the requests, the SDK's web and gRPC requests, where the game stops,
  that T-057 is needed, that T-058's requests were not seen, a proposed follow-up, and
  the setting left: `default_reply_error_code` 1. (4) `docs\protocol.md` updated;
  `net-report.ps1` (strict) exit 0 on all three logs (run 1 after listing the new name);
  `snapshot-game.ps1 -Compare` exit 0. Emulator settings restored, identical to the
  copy. Server stopped; firewall rules kept. The extended test failed before the code
  change; `scripts\init.ps1`: "init: OK" before the commit.
- Result: passes=true
- Blockers: for T-057, see R-018 "For T-057": the reply, how to point the SDK at this PC,
  and whether the game accepts our certificate are unknown.
- Dead ends: the four `MAIN_HUB_FEATURED_TILE_` names do not stop the crash; R-017 took
  the key list from the wrong caller.
- Notes: this spike changed server settings (the 16 names), because without them no run
  could pass the step "the game does not crash". Proposed, not added: a static task to
  list every online-configuration name screens ask for; a `docs\design.md` 3.3 note
  (R-018 "Documents").
- Next: T-057.

## 2026-11-29  T-057  Local stand-in for the EA account step: not finished
- Changed: R-018 (follow-up section), `docs\protocol.md` sections 2 and 4,
  `config\hut.jsonc` (`gosca18.ea.com` listed as unreachable, design 3.2). No code.
- Verified: R-018 shows an account request that needs an answer, so the first
  verification step does not apply and the task is not skipped. One experiment run with
  temporary settings (agent, `game-test` skill, `Lib.Net` and `Lib.Http` at debug): the
  SDK connects to this PC on port 443, rejects our certificate and fails after asking
  `gosca18.ea.com` for the authority. `snapshot-game.ps1 -Compare` exit 0; strict
  `net-report.ps1` exit 0 on that log once the new name is listed (before: one warning,
  lookup refused). `config\hut.jsonc` (from git), `.local\certs` and the emulator
  settings restored, the last two identical to their copies. Server stopped; firewall
  rules kept. `dotnet test --filter AccountStub` and the manual step: not run, nothing
  was built.
- Result: not finished; passes=false. The task grows well past the usual size and holds
  unknowns (R-018 "Why T-057 is not done"); the owner asked to be consulted before
  splitting.
- Blockers: the owner's decision on the proposed split (R-018) and on how the server
  speaks HTTP/2.
- Dead ends: a TLS listener with our certificate alone is not enough.
- Notes: T-058 was not started. This record is a "WIP T-057" commit, not pushed.
- Next: the owner decides; then T-057.

## 2026-11-29  Plan: T-057 split into T-063 to T-066, ADR-0010 (owner approved; no task closed)
- Changed: `feature_list.json` (four new entries, passes=false); `docs\tasks.md`
  section 5 and traceability; new `docs\decisions\ADR-0010-account-listener-aspnet-core.md`
  (the account listener uses ASP.NET Core's web server); R-018 (note of approval).
- Verified: `feature_list.json` parses and the diff only adds the new entries;
  `scripts\init.ps1`: "init: OK". Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner also asked for the push, including the "WIP T-057" commit. T-057
  keeps its entry and now depends on the four tasks. Not approved or added: the task to
  list every online-configuration name screens ask for, and the note for
  `docs\design.md` 3.3 (R-018).
- Next: T-063.
