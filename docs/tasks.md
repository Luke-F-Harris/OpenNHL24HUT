# OpenNHL24HUT: Plan

Status: Approved by the owner 2026-11-27. M1 and M2 task entries are now immutable.
M3 tasks added 2026-11-29 at the owner's request.
M5 tasks T-110 to T-127 added 2026-12-03, owner approved.
M5 tasks T-128 to T-131 added 2026-12-04, owner approved; they replace T-117.
M8 (Local Champions) tasks T-172 to T-179 added 2026-12-12 at the owner's request.
Reads with: `docs/requirements.md`, `docs/design.md`, `docs/decisions/`,
`feature_list.json`.

## 1. Rules of this plan

- Work is grouped into milestones (M1...). Each ends in something that can be shown.
- Each milestone ends at a **gate** whose outcomes (continue, change approach, stop)
  are written down before the work starts.
- M1 to M3 are broken into tasks. Each later milestone is detailed after the gate
  before it, with owner approval.
- Each task has one of two types:
  - **build**: verified by a test command or by observable behavior.
  - **spike**: a time-boxed investigation, verified by a written finding in
    `docs/research/` that states question, method, evidence and conclusion. A negative
    result is a valid result.
- A verification marked **manual** needs a run of the game. The agent does it with the
  game test and asks the owner only when they are needed (`AGENTS.md`, "Agent game
  tests"; owner's rule of 2026-11-30, which also covers "manual steps for the owner"
  below). It never assumes the result.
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
| M7+ | More | Local Rush, Squad Battles, objectives, authentic rules (milestones, T-164 to T-171, are done). Order decided with the owner. |
| M8 | Local Champions | A Champions run against CPU opponents, started in the game, with wins, losses and a tier reward. |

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
  owner has said local Rivals may then be dropped). Amended 2026-12-03 (ADR-0011): the
  first match is proven in Squad Battles; the owner decides again after the game group
  investigation (T-116).
- **M6**: continue to M7 choices with the owner.

## 3 and 4. M1 and M2 (done; details archived)

The task tables, dependencies and details of M1 (T-001 to T-013) and M2 (T-020 to
T-039, T-041 and T-070) are in [docs/archive/tasks.md](archive/tasks.md). Its rules
for spikes that read the game binary or data (section 4) still apply to every such
spike.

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
| T-068 | spike | The token request, its reply and the account calls after it | 002, 003, 150; U1, U2 | T-065 |
| T-069 | build (manual) | Answer the account calls the login needs | 002, 003, 111, 143, 150 | T-068 |
| T-066 | build (manual) | Answer `GetAuthForPs4Client` | 002, 003, 111, 143 | T-064, T-065, T-069 |
| T-057 | build (manual, conditional) | Local stand-in for the EA account step | 002, 003, 111, 143 | T-056, T-063 to T-066 |
| T-058 | build (manual) | Answer login, `postAuth` and the notifications | 003, 111, 143, 150 | T-056, T-057 |
| T-071 | spike | What does the game wait for after the login? | 003, 150; U2 | T-058 |
| T-072 | spike | What does the EA Sports sign-in send and accept? | 003, 150; U2 | T-071 |
| T-073 | build (manual) | Answer the EA Sports sign-in | 002, 003, 111, 143 | T-072 |
| T-074 | spike (manual) | Which request causes "Failed to retrieve data"? | 003, 150; U2 | T-073 |
| T-075 | build (manual) | Answer `ThirdPartyOptIn.getStatus` | 003, 111, 143 | T-074 |
| T-076 | spike | What does the content file download need? | 003, 111, 150; U2 | T-075 |
| T-077 | build (manual) | Answer `NHL_ROSTER` as current | 003, 111, 143 | T-076 |
| T-079 | spike | What does Hockey Ultimate Team need to open? | 003, 111, 150; U2 | T-077 |
| T-080 | build (manual) | Answer the HUT entry as a new player | 003, 111, 143 | T-079 |
| T-081 | spike | What does team creation need? | 003, 111, 150; U2 | T-080 |
| T-078 | build (manual, optional) | A command that reads the roster checksum from the running game | 003, 111, 143 | T-077 |
| T-060 | build (manual) | **Gate**: the online menu opens and HUT can be selected | 003, 111 | T-052 to T-058, T-071 to T-077, T-079, T-080 and any answer task added later |
| T-067 | spike | Which online settings do screens ask for while connected? | 003, 150; U2 | T-056 |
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
- Owner's decision, 2026-11-30 (R-015): passing also requires Hockey Ultimate Team to
  open. The first run did not pass.
- Owner's decision, 2026-11-30 (R-015 "Second run"): passed. Team creation opening
  counts.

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

### T-068 Spike: The token request, its reply and the account calls after it
T-068 and T-069 added 2026-11-30, owner approved (R-019 "Follow-up: the account
reply"). They are done before T-066 is closed.
- Output: `docs/research/R-021-account-token.md`. Time box: 3 sessions.
- Question: what do `GrantTokenByAuthorizationCodeRequest` and `GrantTokenResponse`
  hold; what does the login job read from the reply, including from a `JWS` token; which
  calls does it make afterwards, and what must their replies hold for the Blaze login?
- Method: static reading of the 1.60 binary, as in R-019. The game is not changed. If
  the token must carry a signature the game checks, say so before anything is built.
- Verified by: see `feature_list.json`.

### T-069 Build: Answer the account calls the login needs
- Files: `src/Hut.Server` handlers, config, tests, `docs/protocol.md`.
- Do: only the calls and fields R-021 shows are needed, with local placeholder values.
  An emulator change, a patch or a further dependency is proposed first. Split with
  owner approval if it grows well past the task size.
- Verify: see `feature_list.json`.

### T-066 Build: Answer `GetAuthForPs4Client`
- Files: `src/Hut.Server` handler, config, tests, `docs/protocol.md`.
- Do: only the fields R-019 supports, with local placeholder values.
- 2026-11-30: built; its manual step waits for T-069, whose run can show it.
- Verify: see `feature_list.json`.

### T-067 Spike: Which online settings do screens ask for while connected?
Added 2026-11-30, owner approved (R-018 "Proposed follow-up").
- Output: `docs/research/R-020-online-settings.md`. Time box: 2 sessions.
- Question: which names does the game ask the online-configuration lookup for (R-017
  sections 2 and 5), which screen asks for each, and what happens when one is missing?
- Method: static reading of the 1.60 binary. The game is not changed and no setting is
  added; changes are proposed.
- Added 2026-11-30, owner approved (R-023 section 6): include the setting
  `APPEAR_OFFLINE_POLL_INTERVAL`, whose absence likely makes the game ask for the
  profile without pause.
- Verified by: see `feature_list.json`.

### T-071 Spike: What does the game wait for after the login?
Added 2026-11-30, owner approved (R-022 "Proposed follow-up").
- Output: `docs/research/R-023-after-login.md`. Time box: 3 sessions.
- Question: what does the game wait for on its "CONNECTING" screen after the login, and
  what are the layouts of the requests it sends after `postAuth`?
- Method: static reading of the 1.60 binary and the protocol log. The game is not
  changed; build tasks for the answers are proposed.
- Verified by: see `feature_list.json`.

### T-072 Spike: What does the EA Sports sign-in send and accept?
Added 2026-11-30, owner approved (R-023 "Consequences").
- Output: `docs/research/R-024-sports-sign-in.md`. Time box: 3 sessions.
- Question: which request does the game make for the EA Sports sign-in after the Blaze
  login, and which reply does it accept?
- Method: static reading of the 1.60 binary and the logs. The game is not changed and no
  setting is added; changes are proposed.
- Verify: see `feature_list.json`.

### T-073 Build: Answer the EA Sports sign-in
Added 2026-11-30, owner approved (R-023 "Consequences").
- Files: `src/Hut.Server`, `config/client-config.jsonc`, tests, `docs/protocol.md`.
- Do: only what R-024 shows is needed. `CTS_AUTH_SERVER` points at this PC and `CTS_SKU`
  is a placeholder. A design or ADR change that R-024 proposes needs approval first.
- The run is the test of R-023 section 3: if no request arrives, stop and report.
- Verify: see `feature_list.json`.

### T-074 Spike: Which request causes "Failed to retrieve data"?
Added 2026-11-30, owner approved (proposed after the T-073 run).
- Output: `docs/research/R-025-retrieve-data-error.md`. Time box: 3 sessions.
- Question: which request after the EA Sports sign-in causes the message "Failed to
  retrieve data", and which reply does the game accept for it?
- Method: static reading of the 1.60 binary and the protocol log; game runs that change
  only the existing reply settings of `config\hut.jsonc` for the run, restored after it.
  No code is changed; the build task is proposed.
- Verify: see `feature_list.json`.

### T-075 Build: Answer `ThirdPartyOptIn.getStatus`
Added 2026-11-30, owner approved (R-025 "Consequences").
- Files: `src/Hut.Server`, tests, `docs/protocol.md`.
- Do: a success reply with `STTS` 2 (opted out). `setStatus` and `getLegalText` get no
  handler unless the run asks them, and then stop and report.
- Verify: see `feature_list.json`.

### T-076 Spike: What does the content file download need?
Added 2026-11-30, owner approved (R-015 "Consequences").
- Output: `docs/research/R-026-content-download.md`. Time box: 3 sessions.
- Question: what does the game need for the content file download when Hockey Ultimate
  Team is selected, and can this PC alone supply or skip it?
- Method: static reading of the 1.60 binary, the screen files of T-070 and the logs; game
  runs may change existing settings or the values in `config\client-config.jsonc`, and
  restore them. Read how OpenFUT20-Local (https://github.com/Xinput224/OpenFUT20-Local)
  treats the like step: ideas only, no code or tables copied, nothing of it run, no game
  files fetched (ADR-0008, REQ-112). No code is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-077 Build: Answer `NHL_ROSTER` as current
T-077 to T-079 added 2026-11-30, owner approved (R-026 "Consequences").
- Files: `config/client-config.jsonc`, tests, `docs/protocol.md`.
- Do: add the section `NHL_ROSTER` with `roster_h2h_crc` and `tuner_h2h_crc` (`"0"`),
  each with a comment citing R-026. The owner approved committing the roster checksum.
  Tests first. No server code change is expected; if one is needed, say why. The
  `CTS_XMSHD_` values stay empty.
- Verify: see `feature_list.json`.

### T-079 Spike: What does Hockey Ultimate Team need to open?
- Output: `docs/research/R-027-hut-entry.md`. Time box: 3 sessions.
- Question: which of the unanswered requests are required for
  `nhl:ut:hub:enter-status:get`, and what replies does the game accept?
- Method: static reading of the 1.60 binary, the screen files and the logs; game runs may
  change settings if restored. No code is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-078 Build (optional): Read the roster checksum from the running game
- Files: `src`, tests, `AGENTS.md` (command table).
- Do: open only our emulator process, with query and read rights, and write nothing to it
  (the owner approved reading its memory). Print the value; change no config. Follow the
  stack in `AGENTS.md` (the research script is not shipped).
- 2026-11-30, owner approved: asking Windows for the program path of processes named
  `nhl24.exe`, with a right that cannot read memory, to find ours.
- Verify: see `feature_list.json`.

### T-080 Build: Answer the HUT entry as a new player
T-080 and T-081 added 2026-11-30, owner approved (R-027 "Consequences"). They are done
before T-078.
- Files: `src/Hut.Server`, `src/Hut.Core` config, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: `CardHouse` `login` gets the error 67684 (`CARDHOUSE_ERR_NO_PLAYER_INFO`), kept in
  the config with a comment citing R-027; `getStockInfo` and `GetCardEnhancementInfo`
  get empty success replies. No other `CardHouse` handler. Tests first.
- Verify: see `feature_list.json`.

### T-081 Spike: What does team creation need?
- Output: `docs/research/R-028-team-creation.md`. Time box: 3 sessions.
- Question: which screens and requests does team creation use, which replies does the
  game accept, and are the empty stock lists enough?
- Method: static reading of the 1.60 binary, the screen files and the logs; game runs may
  change settings if restored. No code is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-040 Spike: Do HUT screens run stably in the emulator?
- Output: `docs/research/R-016-hut-screens.md`. Time box: 2 sessions.
- Question: do the HUT screens that can be reached run stably in our build (U5)?
- Method: after the gate, the owner opens HUT and visits the screens the agent lists; the
  agent reads the emulator and protocol logs.
- Verified by: each screen visited, any crash, hang or rendering fault, and the log
  evidence. Screens that need data the server cannot give yet are listed as not reached.

## 6. Later milestones (outlines, and the tasks added so far)

Tasks are written after the preceding gate, with owner approval. T-082 to T-089 were
added 2026-11-30, owner approved, from the follow-ups of R-016, R-020 and R-028; they
are not the whole of M4 or M5.

### M4: HUT loads with a persistent starter club
- SQLite schema and migrations (ADR-0002); club, collection and wallet services;
  starter club; opaque storage for unknown settings; `hut-extract` first version
  according to T-036; backup, restore and reset commands.

| ID | Type | Title | REQ / Unknown | Depends on |
|---|---|---|---|---|
| T-082 | build (manual) | Answer the team creation login | 003, 111, 143 | T-081 |
| T-083 | spike | What must the starter pack hold? | 003, 010, 111, 150; U2, U4 | T-082 |
| T-084 | build (manual) | Stop the repeated profile requests | 003, 111, 143, 150 | T-067 |
| T-085 | spike (manual) | Do the starter pack, preview and hub run stably? | 003, 111; U5 | T-083 and the build tasks it proposes |
| T-086 | spike (manual, owner's controller) | Circle on the on-screen keyboard | 003, 111 | T-040 |
| T-087 | build (manual, optional) | The game test pictures the on-screen keyboard | 111, 143 | T-081 |
| T-090 | build (manual) | Quick card test: the starter pack cards | 003, 010, 021, 111, 143 | T-083 |
| T-091 | build (manual) | Quick card test: the squad and team replies | 003, 010, 111, 143 | T-090 |
| T-092 | spike (manual) | After the tutorial popup: 817 and the hub requests | 003, 010, 011, 111, 150; U2 | T-091 |
| T-093 | build (manual) | Club storage: `club.db`, migrations, `hut-admin club` | 010, 011, 012, 143 | T-091 |
| T-094 | build (manual) | `hut-extract` 1: the archive index | 014, 100, 143 | T-036 |
| T-095 | build (manual) | `hut-extract` 2: chunk table and loose files | 014, 100, 143 | T-094 |
| T-096 | build (manual) | `hut-extract` 3: unpacking with the owner's Oodle library | 014, 100, 112, 143 | T-095 |
| T-097 | build (manual) | `hut-extract` 4: the player tables | 014, 100, 143 | T-096 |
| T-098 | build (manual) | `hut-extract` 5: `catalog.db` and the command | 014, 100, 112, 143 | T-097 |
| T-099 | build | Starter squad rules in `Hut.Core` | 010, 143 | T-098 |
| T-100 | build (manual) | Starter club from the catalog | 010, 011, 012, 014, 111, 143 | T-093, T-098, T-099 |
| T-101 | build (manual) | The hub replies | 003, 111, 143, 150 | T-092, T-100 |
| T-103 | spike (manual) | The rest of the hub loading | 003, 111, 150; U2 | T-101 |
| T-104 | build (manual) | The hub appears | 003, 111, 143, 150 | T-103 |
| T-102 | build (manual) | A saved club opens the hub | 003, 010, 011, 111, 143 | T-101, T-104 |

Order (owner, 2026-12-01): T-090 and T-091 first; then, added the same day on the owner's
"go", T-092, T-085, T-093, T-094 to T-098, T-099 and T-100, each by its own agent, one
after the other. The tasks that open the hub from a saved club come from T-092's
finding and are added with the owner's approval.

**M4 gate (owner, 2026-12-03): continue.** A starter club is created, shown in the game
and opens the hub after a restart (T-102 run). Two items of the M4 outline are carried into
M5: the backup, restore and reset commands (T-105), and opaque storage for unknown
settings, to be defined once T-108 shows what the game asks to keep.

### T-082 Build: Answer the team creation login
- Files: `src/Hut.Server`, config, tests, `docs/protocol.md`.
- Do: only `login` with createPlayer 1 gets an empty success (R-028 section 3).
  `createPack`, `deckInfo` and `gamerGetInfo` stay refused; nothing is saved, so the
  next entry again says "no team". Tests first.
- Verify: see `feature_list.json`.

### T-090 Build: Quick card test, the starter pack cards
T-090 and T-091 added 2026-12-01, owner approved (R-029 "Consequences", tasks 4 and 5).
- Files: `src/Hut.Server`, `src/Hut.Core`, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: R-029 sections 1 to 4. The list names at least 20 real players (12 forwards,
  6 defense, 2 goalies), taken from the local roster data of the owner's own game files,
  and marks the 10 of the pack. It stays under `.local\`. Tests first, with made-up
  players. Invent no field: only what R-029 or a run supports.
- Verify: see `feature_list.json`.

### T-091 Build: Quick card test, the squad and team replies
- Files: as T-090.
- Do: R-029 section 5. The team name and abbreviation of the creation login are kept in
  the server's memory only. Entry still answers "no team".
- Verify: see `feature_list.json`.

### T-092 Spike: After the tutorial popup, 817 and the hub requests
- Output: `docs/research/R-034-hub-chain.md`. Time box: 3 sessions.
- Question: after the tutorial popup the game asks 817 `getDailyRewardsInfo`; which
  requests and replies lead from there to the objectives screen and the hub (R-027: 106,
  918, 1021, 705, 702), and what must the entry login answer so that a saved club opens
  the hub instead of team creation, without the crash of R-027?
- Method: static reading of the 1.60 binary, the screen files and the logs; game runs
  (T-091 gets as far as the tutorial) may change existing settings if restored. No code
  is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-093 Build: Club storage
- Files: `src/Hut.Core` (or a new storage project, ADR-0001 and design 3.10),
  `src/Hut.Server`, `src/Hut.Admin`, tests, `AGENTS.md`, `docs/protocol.md`.
- Do: `.local\data\club.db` with forward-only migrations; the tables club, card, lineup,
  lineup_slot, ledger and schema_version of design 3.10 as far as needed (the starting
  coins are a ledger row). The creation login saves the club, its cards (from the
  temporary player list) and lineup in one transaction; 707, 301 and 104 read it.
  The entry login still answers "no team" until the hub tasks exist, so a new creation
  replaces the saved club, after copying `club.db` to a dated backup. `hut-admin club`
  prints the club. Tests first.
- Verify: see `feature_list.json`.

### T-094 to T-098 Build: `hut-extract`
Design 3.9 and R-009 "Recommended extraction method": a new project `src/Hut.Extract`
with tests, ported from the readers under `.local\research\t036\` (our own code, not
theirs verbatim). Read-only on the game folder; no game data or extracted asset in the
repository; the Oodle library is the owner's, loaded in place, never copied.
- T-094: the archive index files into bundles and entries.
- T-095: the chunk table and the loose-file list; the chunks of a named file.
- T-096: unpacking; the library path is a setting of `config\hut.jsonc` with a comment;
  a stand-in unpacker for tests; a clear message when the library is missing.
- T-097: the t3db tables of `nhl_game.db`: players with names, position, team, overall,
  attributes, game number and picture number.
- T-098: `.local\data\catalog.db` and the command `hut-extract`.
- Verify: see `feature_list.json`.

### T-099 Build: Starter squad rules
- Files: `src/Hut.Core` (pure rules, no input or output), `config/hut.jsonc`, tests.
- Do: from a list of catalog players, a legal squad of 20 and the pack's 10; the five
  card ratings from the attributes (goalies need their own attributes; what their
  rating labels are is unknown, R-029, so a placeholder). Band, seed and formula in
  `config\` as placeholders with comments. Property tests.
- Verify: see `feature_list.json`.

### T-100 Build: Starter club from the catalog
- Files: `src/Hut.Server`, `src/Hut.Core`, tests, `docs/protocol.md`.
- Do: team creation reads `catalog.db`, uses the rules of T-099 and saves the club
  through T-093. The temporary player list (design 3.9) and its code go.
- Verify: see `feature_list.json`.

### T-101 Build: The hub replies
T-101 and T-102 added 2026-12-02, owner approved (R-034 "Consequences", tasks 1 and 4).
- Files: `src/Hut.Server`, `src/Hut.Core` config, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: R-034 section 4 and "Consequences" 1. Every chosen value is a placeholder in
  `config\hut.jsonc` with a comment. 707, 301 and 104 keep reading the saved club.
  Invent no field. Tests first.
- Verify: see `feature_list.json`.

### T-102 Build: A saved club opens the hub
- Files: as T-101.
- Do: R-034 section 5. Done only after T-101's run shows the hub chain is survived: a
  saved club that opens a crashing hub would lock the player out of Hockey Ultimate Team.
- Verify: see `feature_list.json`.

### T-103 Spike: The rest of the hub loading
T-103 and T-104 added 2026-12-02, owner approved (after T-101). T-102 waits for T-104.
- Output: `docs/research/R-035-hub-loading.md`. Time box: 3 sessions.
- Question: which requests from 777 (`ahGetUserStateInfo`) to the hub's first screen does
  the game need (4000, 4001, 4103, `CompetitiveSeasons` 2, 4, 13 and what follows), which
  replies does it accept, and how large is building them?
- Method: static reading of the 1.60 binary, the screen files and the logs; game runs may
  change existing settings if restored. No code is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-104 Build: The hub appears
- Files: `src/Hut.Server`, `src/Hut.Core` config, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: only what R-035 supports; chosen values are placeholders in `config\hut.jsonc` with
  comments. Tests first.
- Verify: see `feature_list.json`.

### T-083 Spike: What must the starter pack hold?
- Output: `docs/research/R-029-starter-pack.md`. Time box: 3 sessions.
- Question: which replies to `createPack`, `SquadLoad`, `deckInfo` and `gamerGetInfo`
  does the game accept after team creation, and which stock entries and card numbers do
  they need (R-009, R-028 section 4)?
- Method: static reading of the 1.60 binary, the screen and data files and the logs;
  game runs may change existing settings if restored. No code is changed; build tasks
  are proposed.
- Verify: see `feature_list.json`.

### T-084 Build: Stop the repeated profile requests
- Files: `config/hut.jsonc`, tests, `docs/protocol.md`.
- Do: add `APPEAR_OFFLINE_POLL_INTERVAL` `-1` to the `preAuth` configuration with a
  comment citing R-020. No server code change is expected; if one is needed, say why.
- Verify: see `feature_list.json`.

### T-085 Spike: Do the starter pack, preview and hub run stably?
- Output: `docs/research/R-030-hut-data-screens.md`. Time box: 2 sessions.
- Question: as T-040, for the screens that need card data (U5).
- Verify: see `feature_list.json`.

### T-086 Spike: Circle on the on-screen keyboard

- Closed 2026-12-12 by owner decision: cause not determined, the real-controller step was not done (R-031).
- Output: `docs/research/R-031-keyboard-back.md`. Time box: 2 sessions.
- Question: why can circle on the keyboard also leave the screen behind it (R-016
  section 4), and does it happen with a real controller?
- Method: the owner tries a real controller; the agent reads the emulator source and
  logs. A change is proposed, not made.
- Verify: see `feature_list.json`.

### T-087 Build (optional): The game test pictures the on-screen keyboard
- Files: `.claude/skills/game-test/`, script tests.
- Do: an option of the screenshot action that sends the emulator's own hotkey for a
  picture with overlays (R-028 "Method").
- Verify: see `feature_list.json`.

### M5: Lineups, packs, first CPU match
- Lineup save and validation; pack definitions, purchase and opening; quick sell;
  admin grants; Auction House stub.
- Dynamic confirmation of T-035 and T-070: start a CPU match with a server-supplied
  opponent, first in Squad Battles (ADR-0011); record the result exactly once; match
  reward; abandoned-match rule.

| ID | Type | Title | REQ / Unknown | Depends on |
|---|---|---|---|---|
| T-088 | spike | The onboarding setting around a HUT CPU match | 030, 111, 150 | T-067, T-107 |
| T-089 | spike | The three store settings | 021, 111, 114, 150 | T-067 |
| T-105 | build | Club backup, restore and reset | 102, 143 | T-093 |
| T-106 | build (manual) | Team rating in the hub, and logout | 003, 111, 143, 150 | T-102 |
| T-107 | spike | A CPU match from the hub | 030, 031, 041, 050, 111, 150; U7, U9 | T-102 |
| T-108 | spike | Collection and lineup screens | 012, 013, 111, 150; U2 | T-102 |
| T-109 | spike | Store, packs and quick sell | 021, 022, 025, 111, 114, 150 | T-102 |
| T-110 | build | Archive index: refuse a false bundle count | 014, 103, 143 | T-094 |
| T-111 | build | Match: the TDF decoder reads the generic value | 003, 121, 143, 150 | T-048, T-107 |
| T-112 | build (manual) | Match: content for both mode screens | 003, 030, 050, 111, 143, 150 | T-107 |
| T-113 | build (manual) | Match: opponent squads | 030, 041, 042, 111, 143, 150 | T-100, T-112 |
| T-114 | build (manual) | Match: the replies needed before match setup | 030, 054, 111, 143, 150 | T-113 |
| T-115 | build (manual) | Match: send the onboarding setting, value 0 | 003, 030, 111, 143, 150 | T-088 |
| T-116 | spike | The game group, to a started offline match | 030, 041, 050, 054, 111, 150; U3, U9 | T-111, T-114, T-115 |
| T-117 | build (manual) | Match: the game group and the offline start (**replaced** by T-128 to T-131, owner 2026-12-04) | 030, 041, 054, 111, 143, 150 | T-116, and the owner's decision on its finding |
| T-118 | spike (manual) | A played match: reporting, states, quitting | 020, 030, 031, 111, 150; U7 | T-131 |
| T-119 | build (manual) | Match: record the result once, reward, abandoned matches (**M5 gate**) | 011, 020, 031, 111, 143, 150 | T-118 |
| T-120 | build (manual) | Lineups: storage and migration | 011, 013, 102, 143 | T-093, T-105, T-108 |
| T-121 | build (manual) | Lineups: edit and save | 011, 013, 111, 143, 150 | T-106, T-120 |
| T-122 | build (manual) | Lineups: My Collection and card search | 012, 111, 143, 150 | T-121 |
| T-123 | build (manual) | Lineups: manage lineups and Ability limits | 011, 013, 111, 143, 150 | T-121 |
| T-124 | spike (manual) | Strategies and the My Team tile | 012, 013, 111, 150; U2 | T-121 |
| T-125 | build | Packs: definitions, drawing, storage and services | 011, 021, 022, 114, 143 | T-109, T-120 |
| T-126 | build (manual) | Packs: store, buying, opening, unopened packs | 011, 021, 111, 114, 143, 150 | T-125 |
| T-127 | build (manual) | Packs: item inbox, collection, quick sell, auction refusals | 012, 022, 025, 111, 114, 143, 150 | T-122, T-126 |
| T-128 | build (manual) | Match: the game group | 030, 054, 111, 143, 150 | T-116 (and the owner's decision on it) |
| T-129 | build (manual) | Match: the setup replies and the opponent's squad | 030, 041, 054, 111, 143, 150 | T-113, T-128 |
| T-130 | spike | The setup screen and the offline start | 030, 041, 054, 111, 150; U3, U7 | T-129 |
| T-131 | build (manual) | Match: the start of the match | 030, 041, 054, 111, 143, 150 | T-130, and the owner's decision where its finding asks for one |
| T-132 | spike | Jerseys and skater numbers | 030, 041, 111, 150 | T-119 |
| T-133 | build (manual) | Screens: My Team tile and detailed cards | 012, 013, 111, 143, 150 | T-124, T-127 |
| T-134 | build (manual) | Screens: default strategies | 011, 013, 111, 143, 150 | T-133 |
| T-135 | spike | A match with an incomplete lineup | 013, 030, 111, 150 | T-123, T-133 |
| T-136 | build | Jerseys: extract numbers and stock jerseys | 014, 103, 143 | T-098, T-132 |
| T-137 | build (manual) | Jerseys: the server sends them | 030, 041, 111, 143, 150 | T-136 |
| T-138 | build (manual) | Match: the penalty kill faceoff | 013, 030, 111, 143, 150 | T-137 |
| T-139 | spike (manual) | A higher frame rate, aiming at 144 | 100, 111, 131, 142 | T-137 |
| T-140 | spike (manual) | The Rivals screen: can it start a CPU match | 041, 050, 054, 100, 111 | T-131 |
| T-141 | spike (manual) | Rivals: the failing check in configure game | 041, 050, 054, 100, 111 | T-140 |
| T-142 | spike (manual) | Rivals: the player as the away side | 041, 050, 054, 100, 111 | T-141 |
| T-143 | spike (manual) | Rivals: the job of the setup that never ends (only if T-142 fails) | 041, 050, 054, 100, 111 | T-142 |
| T-144 | spike (manual) | Rivals: the create-game route to a started match | 041, 050, 054, 100, 111 | T-143 |
| T-145 | spike (manual) | Rivals: past the first intermission to a finished match | 041, 050, 054, 100, 111 | T-143 |
| T-146 | spike | How the nhl24pc online-play repositories do it | 041, 050, 054, 100, 111 | T-145 |
| T-147 | spike (manual) | Rivals: does Resume wait for an unfinished request | 041, 050, 054, 100, 111 | T-146 |
| T-148 | spike (manual) | Rivals: try the Resume patch and play a match to the end | 041, 050, 054, 100, 111 | T-147 |
| T-149 | build (manual) | Emulator: the Rivals resume patch, permanent | 050, 100 | T-148 |
| T-150 | build (manual) | Server: start a Rivals match | 030, 041, 050, 054, 111 | T-148 |
| T-151 | build (manual) | Server: end a Rivals match and record it | 031, 050, 054, 111 | T-149, T-150, T-152 |
| T-152 | build | The local Rivals ladder and its storage | 031, 041, 050 | T-148 |
| T-153 | build (manual) | Server: what the Rivals screens show | 043, 050, 111 | T-151 |
| T-154 | build (manual) | Fix: penalties, offsides and slashing in Rivals | 030, 050 | T-153 |
| T-155 | research | Rivals rewards by division in NHL 24 | 020, 021, 050 | T-153 |
| T-156 | research | All HUT pack types of NHL 24 and what they gave | 021, 024 | T-153 |
| T-157 | research | HUT milestones and the post-match milestone screen | 020, 024 | T-153 |
| T-158 | research | Card types and event packs | 014, 021, 024 | T-156 |
| T-159 | build | Card types, type rules in the draw, special packs | 014, 021, 024 | T-158 |
| T-160 | build (manual) | Game check: card type names show | 014, 021, 100, 111 | T-159 |
| T-161 | build | Rivals reward table per R-057 | 020, 021, 050 | T-155 |
| T-162 | build (manual) | Pick-one reward packs | 021, 024 | T-159, T-161 |
| T-163 | planned | Milestones (REQ-026), not built now | 024, 026 | T-157 |
| T-164 | build | REQ-026 text and the milestone list in config, with a loader | 026 | T-163 |
| T-165 | build | Milestone tables and migration | 026 | T-164 |
| T-166 | build | Milestone counting per recorded match | 026 | T-165 |
| T-167 | build | Reply of 2168/4 with milestones | 026 | T-166 |
| T-168 | build | Collect 2168/6 pays once | 026 | T-167 |
| T-169 | build (manual) | Game check: post-match milestone screen (accepted: banner only, R-062) | 026 | T-168 |
| T-170 | build | Admin milestone status and reset | 026 | T-169 |
| T-171 | build | Milestone docs and owner guide | 026 | T-170 |

T-105 to T-109 added 2026-12-03, owner approved ("go ahead" after the M4 gate). Order:
T-087, T-105, T-106, T-107, T-088, T-108, T-109, T-089, each by its own agent. The build
tasks the spikes propose are added with the owner's approval.

### T-088 Spike: The onboarding setting around a HUT CPU match
- Output: `docs/research/R-032-onboarding-setting.md`. Time box: 2 sessions.
- Question: does the game ask for `ONBOARDING_SETTINGS_ENABLED_HUT` for a HUT CPU
  match, and what happens when it is missing (R-020 "Consequences")?
- Verify: see `feature_list.json`.

### T-089 Spike: The three store settings
- Output: `docs/research/R-033-store-settings.md`. Time box: 2 sessions.
- Question: when are `GROUP_NAME`, `PROJECT_ID_HUT` and `CARD_PACKS` read, what must
  they hold, and do packs need them without real money (REQ-114)?
- Verify: see `feature_list.json`.

### T-105 Build: Club backup, restore and reset
- Files: `src/Hut.Admin`, `src/Hut.Data`, tests, `AGENTS.md` (command table).
- Do: `backup`, `restore <file>` and `reset` of design 3.11, opening the database directly.
  The loopback admin endpoint of 3.11 is not part of this task: they refuse while the
  server runs. `reset` asks for confirmation.
- Verify: see `feature_list.json`.

### T-106 Build: Team rating in the hub, and logout
- Files: `src/Hut.Server`, tests, `docs/protocol.md`.
- Do: find which reply field the hub's "OVR" reads (R-029 section 5 and the binary), fill
  it from the saved squad; answer `CardHouse` 102 with success. Invent no field.
- Verify: see `feature_list.json`.

### T-107 Spike: A CPU match from the hub
- Output: `docs/research/R-036-cpu-match.md`. Time box: 4 sessions.
- Question: what does it take to start one CPU match from the hub with the saved lineup
  against a server-supplied opponent, and how is the result reported (REQ-030, 031;
  ADR-0009, R-010)?
- Method: static reading of the 1.60 binary, the screen files and the logs; game runs may
  change existing settings if restored. No code is changed; build tasks are proposed.
- Verify: see `feature_list.json`.

### T-108 Spike: Collection and lineup screens
- Output: `docs/research/R-037-lineups.md`. Time box: 3 sessions.
- Question: what do the My Team screens ask, how is a lineup saved, and what else does the
  game ask the server to keep (REQ-012, 013)?
- Method: as T-107.
- Verify: see `feature_list.json`.

### T-109 Spike: Store, packs and quick sell
- Output: `docs/research/R-038-store-packs.md`. Time box: 3 sessions.
- Question: what do the store, buying and opening a pack, and quick sell need, with earned
  coins only (REQ-021, 022, 025, 114)?
- Method: as T-107.
- Verify: see `feature_list.json`.

### T-110 to T-127: added after the spike batch

Added 2026-12-03, owner approved ("Continue with your recommendations, add your recommended
tasks and continue"), from R-032 and R-036 to R-038 and the T-088 note on the archive index.

The owner's decisions of that day:

1. Rivals is unproven (ADR-0009, M5 gate). Work goes on through the game group
   investigation (T-116); the owner then decides again.
2. The first CPU match is proven in Squad Battles before Rivals; Rivals stays the mode for
   local Rivals and no Rivals work is dropped (ADR-0011).
3. A lineup has 75 positions in which cards repeat; the saved club is migrated without loss
   (design 3.10).
4. Empty positions are accepted; only cards the club does not own are rejected.
5. Pack cards are drawn and stored at purchase, in one transaction with the coins; opening
   only reveals them (design 3.10).
6. Pack prices, odds and quick-sell values are our own placeholders in `config\`.
7. `ONBOARDING_SETTINGS_ENABLED_HUT` is sent as `0` (R-032).
8. "Purchase NHL Points" may stay visible. It is not tested and never selected.

REQ-054 stands: if the game group turns out to need a second user, work stops. Admin grants
(M5 outline) have no task yet.

Order: T-110 to T-127 in ID order, the owner's recommended order (changed 2026-12-04, see
"T-128 to T-131" below). The lineup tasks (T-120
to T-124) and the pack tasks (T-125 to T-127) depend on no match task, so they can go on if
the match tasks stall. T-125 follows T-120 because quick sell must know every card any
lineup uses and both change the saved club's schema.

For every manual task and game run below: back up a saved club first and put it back
afterwards unless the task is meant to change it, restore changed settings, and end with
`net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0. Tests need no game and
use made-up data; real player names and captured payloads are not committed.

### T-110 Build: Archive index, refuse a false bundle count
- Files: `src/Hut.Extract/Archive/TocFile.cs`, `tests/Hut.Extract.Tests`.
- Do: check the claimed bundle count against the file's size before reserving memory (the
  test `Huge_bundle_count_is_refused` can fail with out-of-memory). Size: small.
- Verify: see `feature_list.json`.

### T-111 Build: Match, the TDF decoder reads the generic value
- Files: `src/Hut.Blaze`, tests, `docs/protocol.md`.
- Do: wire type 12, so that GameManager 4/10 `createGameTemplate` can be read (R-036
  section 4, R-012). Read its layout from the binary and the logged request first. Size:
  150 to 250 lines.
- Verify: see `feature_list.json`.

### T-112 Build: Match, content for both mode screens
- Files: `src/Hut.Server`, `src/Hut.Core`, `config/hut.jsonc`, tests, `docs/protocol.md`.
- Do: 4000, 4001, 4103, 4005 (never empty: crash), 2006, and 4100 and 4102 answered or
  refused (R-036 sections 1 to 3 and 8). The opponents of 4001 may be placeholders until
  T-113. Size: 400 to 600 lines.
- Verify: see `feature_list.json`.

### T-113 Build: Match, opponent squads
- Files: as T-112.
- Do: generated opponents in 4001, 707 `TYPE` 1 for them, `STAT` on every card (R-036
  sections 2, 6 and 8). The strength matching of M6 (REQ-040, 041 band) is not included.
  Size: 300 to 500 lines.
- Verify: see `feature_list.json`.

### T-114 Build: Match, the replies needed before match setup
- Files: as T-112.
- Do: 1022, 908 and 2072/10 (R-036 sections 2 and 3; R-037 on 1022). If T-121 has already
  built 1022, use it. Size: 200 to 300 lines.
- Verify: see `feature_list.json`.

### T-115 Build: Match, send the onboarding setting
- Files: `src/Hut.Core` (config default), `config/hut.jsonc`, tests, `docs/protocol.md`.
- Do: `ONBOARDING_SETTINGS_ENABLED_HUT` `0` in `blaze.pre_auth.config`, comment citing
  R-032 and the owner's decision. Its effect can first be watched with a started match
  (T-117, T-118). Size: 15 to 40 lines.
- Verify: see `feature_list.json`.

### T-116 Spike: The game group
- Output: `docs/research/R-039-game-group.md`. Time box: 4 sessions.
- Question: what takes the game from `createGameTemplate` (reply and notifications) through
  the setup screen, `setTeamInfo` and `getMatchmakingGameType` with `PLAY_LOCAL_GAME` to a
  started offline match, and does the CPU side take our opponent (R-036 sections 4 and 5,
  R-010)? What it means for Rivals is part of the answer.
- Method: as T-107. Ends with the owner's decision on going on (ADR-0011).
- Verify: see `feature_list.json`.

### T-117 Build: Match, the game group and the offline start

- Closed 2026-12-12 by owner decision as superseded by T-128 to T-131. Its own steps were not verified; passes true means closed.
- **Replaced** by T-128 to T-131 (owner, 2026-12-04, on R-039). Not to be worked on. Its
  entry in `feature_list.json` is unchanged and stays `passes: false`; no task depends on it.
- Files: `src/Hut.Blaze`, `src/Hut.Server`, `src/Hut.Core`, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: what R-039 finds, after the owner's decision. Size: 800 to 1,500 lines; it may need
  splitting, which is proposed to the owner and not done without approval. Also check the
  pause menu with the onboarding setting (R-032).
- Verify: see `feature_list.json`.

### T-118 Spike: A played match
- Output: `docs/research/R-040-played-match.md`. Time box: 2 sessions.
- Question: with the shortest periods, how is a CPU match reported: which messages, which
  state values, what is resent, what happens on quitting (R-036 section 7)? Do the
  post-game screens work with the onboarding setting (R-032)?
- Depends on T-131 (2026-12-04; before the split, T-117).
- Method: static reading and game runs; the owner may be needed to play. Whether a Squad
  Battles match counts as ranked for REQ-031 (ADR-0011) is answered: unranked (see "T-128 to
  T-131" below).
- Verify: see `feature_list.json`.

### T-119 Build: Match, record the result
- Files: `src/Hut.Core`, `src/Hut.Data` (migration), `src/Hut.Server`, `src/Hut.Admin`,
  `config/hut.jsonc`, tests, `docs/protocol.md`.
- Do: design 3.6: record exactly once, match reward from a table in config, abandoned-match
  rule (REQ-020, 031), from R-040 and the owner's answer on ranked or unranked: a Squad
  Battles match is **unranked** (owner, 2026-12-04, see "T-128 to T-131" below). Size: 500
  to 800 lines. **M5 gate: a CPU match result is saved.**
- Verify: see `feature_list.json`.

### T-120 Build: Lineups, storage and migration
- Files: `src/Hut.Data`, `src/Hut.Core`, `src/Hut.Server`, `src/Hut.Admin`, tests.
- Do: design 3.10: 75 positions per lineup, cards may repeat, positions may be empty,
  `STGY`, `ABTY`, `AUCT`, `AUGH`, `AUTM` kept per lineup, several lineups, a migration that
  keeps the saved club; 707, 104, the team rating and `hut-admin club` read the new storage
  (R-037 sections 3 and 6). Size: 500 to 700 lines.
- Verify: see `feature_list.json`.

### T-121 Build: Lineups, edit and save
- Files: `src/Hut.Server`, `src/Hut.Core`, `src/Hut.Data`, tests, `docs/protocol.md`.
- Do: 1022 (use T-114's if built), 708 validated and stored in one transaction and answered
  with a squad reply, substitute search (802 over the club's cards) (R-037 sections 2 to 5).
  Answer 2006 here if a screen asks it and T-112 has not. A refused save cannot be made from
  the game's screens, so tests cover it. Size: 400 to 600 lines.
- Verify: see `feature_list.json`.

### T-122 Build: Lineups, My Collection and card search
- Files: as T-121.
- Do: 799 as an empty success, 802 with filters and paging (other categories empty), 700 an
  empty success (accepted in the runs of T-109, R-038) (REQ-012). Size: 250 to 450 lines.
- Verify: see `feature_list.json`.

### T-123 Build: Lineups, manage lineups and Ability limits
- Files: as T-121.
- Do: 709, 708 new and make active, 710, 712, `Util` 9/20, 5004 as an empty success (R-037
  section 2). Size: 350 to 550 lines.
- Verify: see `feature_list.json`.

### T-124 Spike: Strategies and the My Team tile
- Output: `docs/research/R-041-strategies-my-team.md`. Time box: 2 sessions.
- Question: what card data does the strategies screen need (`STYL` and the ratings behind
  `0x4516b2a`), what does `STGY` hold, and what do 2089/2 and what follows it need (R-037
  sections 1 and 7)?
- Method: as T-108.
- Verify: see `feature_list.json`.

### T-125 Build: Packs, definitions, drawing, storage and services
- Files: `src/Hut.Core`, `src/Hut.Data` (migration), `config/hut.jsonc`, tests.
- Do: design 3.10 packs rules; pack definitions (price, card count, contents, odds,
  quick-sell values) as placeholders in config, cards drawn from the catalog, ledger kinds
  `pack_purchase` and `quick_sell`, wallet and pack services (R-038). Size: 500 to 750 lines.
- Verify: see `feature_list.json`.

### T-126 Build: Packs, store, buying, opening, unopened packs
- Files: `src/Hut.Server`, `config/hut.jsonc`, tests, `docs/protocol.md`.
- Do: 808, component 2067 command 17, 412 with the guards of R-038 section 5 and error
  329828, 401 for a ticket, 413, `NUPK` and `NMUA` in 301; the store settings of R-033 are
  not sent. Never select "Purchase NHL Points". Size: 400 to 600 lines.
- Verify: see `feature_list.json`.

### T-127 Build: Packs, item inbox, quick sell and auction refusals
- Files: as T-126.
- Do: 414, 700 empty success, 307 to the collection only, 403 in one transaction with error
  198756 for a lineup card, `PRIC` on every card sent (707, 802, 401, 414); the collection
  search lists the collection only (R-038 sections 2, 3, 6 and 7). Size: 350 to 550 lines.
- Verify: see `feature_list.json`.

### T-128 to T-131: the split of T-117

Added 2026-12-04, owner approved, from R-039. Asked whether to continue the match path and to
split T-117 as R-039 proposes (T-117 staying unfinished, marked as replaced), the owner
answered "yes". REQ-054 stands: if anything needs a second user, work stops.

**Order** (owner approved; it takes the place of "lowest task ID first"): T-128, T-129,
T-130, T-131, then T-118, T-119, then T-121 to T-127. The lineup and pack tasks still depend
on no match task, so they can go on if the match tasks stall.

**Squad Battles is unranked** for REQ-031: a match with no reported result records nothing.
The owner was asked whether such a match is ranked, answered "go" to a message recommending
unranked, and had been told that this would be read as accepting it unless they said
otherwise (recorded 2026-12-04). T-119 puts this in a setting that cites it. REQ-031 itself
assigns no mode to either kind and is unchanged.

### T-128 Build: Match, the game group
- Files: `src/Hut.Blaze`, `src/Hut.Server`, `src/Hut.Core`, `config/hut.jsonc`, tests,
  `docs/protocol.md`.
- Do: R-039 sections 1 to 3: `GAMESETUP_MODE_KEY` (`NHL_GAMETYPE`) in the `preAuth`
  configuration; `blaze.match_setup.operation_timeout` is milliseconds (30000, comment
  corrected); GameManager 4/10, 65, 15, 177, 22, 2 and 66 with notifications 20, 30, 40, 71
  and 100 for one group of one user, a new group number each time. Size: 400 to 550 lines.
- Verify: see `feature_list.json`.

### T-129 Build: Match, the setup replies and the opponent's squad
- Files: as T-128.
- Do: R-039 sections 3 to 5: the attribute text form, the group's attribute store, 2072/60,
  70, 80, 90, 100, 110, 370, 380 and 400 with version replies and notifications 4/80 and
  4/90, 30722/13, and 707 answered by user number for an opponent with any type. The screen
  is expected to open as in R-039 section 6: without teams and without taking input. Size:
  350 to 500 lines.
- Verify: see `feature_list.json`.

### T-130 Spike: The setup screen and the offline start
- Output: `docs/research/R-042-setup-screen-and-start.md`. Time box: 3 sessions.
- Question: why does the setup screen show no teams and no leading controller, and what takes
  the game from a usable screen through ready (2072/230) and `getMatchmakingGameType` (50)
  with `PLAY_LOCAL_GAME` to a started offline match (R-039 sections 6 and 7)? This is the
  main remaining risk of the match path.
- Method: as T-107. Start at `controllersinfo` (readers `0x5077720` and `0x50bcd40`, the
  controller info job `0x352c9ef`). "Not determined" with the finding written is a result;
  T-131 then waits for the owner.
- Verify: see `feature_list.json`.

### T-131 Build: Match, the start of the match
- Files: as T-128, plus what R-042 names. A change to the emulator or the game needs the
  owner's approval first.
- Do: what R-042 finds. Also check the pause menu with the onboarding setting (R-032). Size:
  roughly 200 to 500 lines, a guess until T-130.
- Verify: see `feature_list.json`.

### T-132 Spike: Jerseys and skater numbers
- Added 2026-12-05, owner approved after the M5 gate. Worked on after T-127.
- Output: `docs/research/R-043-jerseys-numbers.md`. Time box: 2 sessions.
- Question: in a Squad Battles match both teams wear the same black jersey and every skater
  number shows 0 (R-042). Where does the game take them from, and can server replies alone
  set them? Battle points and the Squad Battles rank are not part of it.
- Verify: see `feature_list.json`.

### T-133 Build: Screens, the My Team tile and detailed cards
- Added 2026-12-05, owner approved on R-041, with one fixed player type for now.
- Do: R-041 "Consequences", task 1. Skaters then show "DFD" and goalies "HYB"; real player
  types need more extraction work and are not part of it. Size: 200 to 350 lines.
- Verify: see `feature_list.json`.

### T-134 Build: Screens, default strategies
- Added 2026-12-05, owner approved on R-041.
- Do: R-041 "Consequences", task 2. Size: 100 to 250 lines.
- Verify: see `feature_list.json`.

### T-135 Spike: A match with an incomplete lineup
- Added 2026-12-05, owner approved (open risk of T-123). Done last.
- Output: `docs/research/R-044-incomplete-lineup.md`. Time box: 1 session.
- Verify: see `feature_list.json`.

Order after T-127: T-133, T-134, T-132, T-135 (owner, 2026-12-05).

### T-136 Build: Jerseys, extraction
- Added 2026-12-07, owner approved on R-043 ("Yes to all decisions").
- Do: R-043 "Consequences", task 1. Size: 200 to 350 lines.
- Verify: see `feature_list.json`.

### T-137 Build: Jerseys, the server sends them
- Added 2026-12-07, owner approved on R-043, with the club's jersey team as a placeholder in
  `config\`. Choosing it in the game is not part of it.
- Do: R-043 "Consequences", task 2. Size: 200 to 350 lines.
- Verify: see `feature_list.json`.

Order from here: T-136, T-137, T-135 (owner, 2026-12-07).

### T-138 Build: Match, the penalty kill faceoff
- Added 2026-12-07, owner approved, from the owner's play test. Only on the penalty kill and
  only in HUT, so our data is the suspect. Leads, none checked: the order of the cards in the
  penalty kill lines is our own choice (design 3.10); most default strategy values are
  placeholder zeros (T-134).
- Output: `docs/research/R-045-penalty-kill-faceoff.md` and the fix.
- Verify: see `feature_list.json`.

### T-139 Spike: A higher frame rate
- Added 2026-12-07 at the owner's request ("Yes its 60 in game. Try to do 144.").
- Output: `docs/research/R-046-frame-rate.md`.
- Method: measure first (`NHLPORT_DIAG=1`), then the emulated screen rate
  (`vblank_frequency`), and only then a patch or emulator change. Keep nothing that makes the
  game run at the wrong speed.
- Verify: see `feature_list.json`.

### T-140 Spike: The Rivals screen
- Added 2026-12-08, the first task of M6 ("Please continue development using sequential sub
  agents", after Milestone 6 starting with a Rivals investigation was recommended).
- Output: `docs/research/R-047-rivals-screen.md`.
- Method: R-008 and R-010 first, then runs with a throwaway server under `.local\research\`.
  If the screen cannot start a CPU match, stop: the owner decides (ADR-0009).
- Verify: see `feature_list.json`.

### T-141 Spike: The Rivals configure-game failure
- Added 2026-12-09, owner approved option (a) of R-047 ("Do a").
- Output: `docs/research/R-048-rivals-configure-game.md`.
- Method: a log line in our emulator build where the game raises setup errors, or a faster
  memory scan right after popup 9999. If only a patch can fix it, stop and ask the owner.
- Verify: see `feature_list.json`.

### T-142 Spike: Rivals with the player as the away side
- Added 2026-12-09, owner approved ("Yes, do your recommendations, use sub-agents").
- Output: `docs/research/R-049-rivals-away-side.md`.
- Method: server-written team and controller attributes so the player is the away side, as in
  Squad Battles; compare with R-048. Read-only Frida hooks as in R-048. A patch: stop and ask.
- Verify: see `feature_list.json`.

### T-143 Spike: The Rivals setup job that never ends
- Added 2026-12-09, same approval. Run only if T-142 does not start the match.
- Output: `docs/research/R-050-rivals-stalled-job.md`.
- Method: read-only Frida hooks log the start and end of every job in Rivals and Squad Battles;
  name the job that never ends, then try the reply or setting that feeds it.
- Verify: see `feature_list.json`.

### T-144 Spike: The Rivals create-game route

- Closed 2026-12-12 by owner decision. The goal (a started Rivals match) was met by later tasks; one of its runs failed the strict network report and was not repeated.
- Added 2026-12-09, owner approved option 1 after R-050 ("Do 1."): the server answers the
  game's own create-game chain with a group of one user; the opponent stays a CPU side.
- Output: `docs/research/R-051-rivals-create-game.md`.
- Method: find what ends the first matchmaking operation, then run on to the match start and
  the 2188/8 and 28/2 reports. A patch or emulator change: stop and ask.
- Verify: see `feature_list.json`.

### T-145 Spike: Rivals past the first intermission
- Added 2026-12-10, owner approved ("One more spike"). Limited to one session. T-144 stays
  open (owner's choice): one of its runs failed the strict network report.
- Output: `docs/research/R-052-rivals-intermission.md`.
- Method: from R-051, find why Resume hangs; server replies only; play to the end and record
  the result reports. Never send a peer-to-peer network setting. A patch: stop and ask.
- Verify: see `feature_list.json`.

### T-146 Spike: How the nhl24pc online-play repositories do it
- Added 2026-12-10. Owner: "No, figure it out. Find out how this repo does it, use sub-agents",
  naming github.com/TannerHollis/nhl24pc (private, the owner's account has access; clone
  allowed). The same account's nhl24-online is read too.
- Output: `docs/research/R-053-how-nhl24pc-online-does-it.md`.
- Method: read the source only, cloned under `.local\research\t146\`. Do not build or run it.
- Verify: see `feature_list.json`.

### T-147 Spike: Does Resume wait for an unfinished request
- Added 2026-12-10, under the owner's "No, figure it out ... use sub-agents": the experiment
  R-053 proposes.
- Output: `docs/research/R-054-rivals-resume-wait.md`.
- Method: R-053's experiment (read-only hooks, Rivals and Squad Battles), then try to end the
  open request within REQ-054 and ADR-0009. A patch or a rule change: stop and ask.
- Verify: see `feature_list.json`.

### T-148 Spike: Try the Resume patch
- Added 2026-12-10, owner approved ("try the patch").
- Output: `docs/research/R-055-rivals-resume-patch.md`.
- Method: apply R-054's 6-byte patch in memory for the test runs only, after checking the
  original bytes; play a Rivals match to the end and record the reports. Making it permanent
  needs the owner.
- Verify: see `feature_list.json`.

### T-149 to T-153: Rivals, permanent
- Added 2026-12-11, owner approved ("yes make it permanant add your taks and start working on
  them. if subsets of the tasks can be worked on in parrallel, do that. use subagents."),
  with the ADR-0009 amendment of the same date.
- Order: T-149, T-150 and T-152 in parallel; then T-151; then T-153. One game run at a time.

### T-149 Emulator: the resume patch
- From R-055, "Proposed build tasks" 1. Verify: see `feature_list.json`.

### T-150 Server: Rivals match start
- From R-050 and R-051. Verify: see `feature_list.json`.

### T-151 Server: Rivals match end
- From R-055 (result from 406; the removal message and its timing). Verify: see
  `feature_list.json`.

### T-152 The Rivals ladder
- ADR-0006 and design 3.7. Pure rules in `Hut.Core`, storage in `Hut.Data`. The ladder offers
  one call that applies a finished match, for T-151. Verify: see `feature_list.json`.

### T-153 Server: Rivals screen content
- From R-047 and R-051. Verify: see `feature_list.json`.

### T-154 to T-157: after the owner's first Rivals games
- Added 2026-12-11. Owner, after playing Rivals ("it works"), reported: (1) penalties and
  offsides are not called; (2) the period rewards by division all look like a basic pack,
  research what they should be; (3) the post-match "progress towards milestones" and a
  wider variety of packs (the store has three) are to be researched, with support added in
  a future milestone. "Use subagents."
- T-154 fixes (1). T-155 researches (2), T-156 the packs, T-157 the milestones; the support
  itself is planned from their findings (see M7+).
- Research notes use public pages only, in our own words (ADR-0008); no bulk copying.

### T-158 Research: Card types and event packs
- Added 2026-12-11. Owner, after looking at nhlhutbuilder.com/NHL24 (the pack guide page is
  empty; the player pages show a Card Type per card): the card types look like the events
  cards were released in, perhaps each with its own pack; research how NHL 27 does it and go
  from there. Builds on T-156 (R-058).
- Output: `docs/research/R-060-card-types-and-event-packs.md`. Read-only; no code change.

### T-159 to T-163: card types, packs, Rivals rewards, milestones
- Added 2026-12-11. Owner approved the recommendations of R-057, R-058, R-059 and R-060:
  (1) T-155 closed as "researched, numbers unknown"; T-154 stays open until the owner confirms
  penalties; (2) card types are our OWN labels, about 10 types, stored as the card type number
  PCTY; (3) start with reward packs and pick-one packs, not one store pack per type;
  (4) keep the small price scale; (5) include a short game check that the game shows the type
  names we send; (6) milestones are approved as SHOULD (REQ-026), planned only.
- Order: T-159, T-160 (game check), T-161 (Rivals table), T-162 (pick-one packs), T-163 later.
- T-163 steps (own milestone list; approved for building 2026-12-11; each step has its own task id, M1 = T-164 to M8 = T-171, built in order, T-163 closes with T-171):
  M1 requirement REQ-026 text in requirements.md and the milestone list in config (about 8);
  M2 two tables (progress per milestone, collected state) and a migration;
  M3 counting rules per recorded match (pure code, property tests);
  M4 reply of 2168/4 with the milestone groups and progress;
  M5 collect 2168/6 pays coins or packs once;
  M6 post-match milestone screen check run (game-test; closed 2026-12-12 with an accepted
  limitation: the post-match Objectives tab shows only its banner, milestones are seen and collected
  on the HUT Objectives screen, no patch or emulator change, R-062);
  M7 admin status page and a reset command;
  M8 docs: protocol.md entries and the owner guide.
- No real player or game data is committed; config values are ours.

### M6: Local Rivals
- Strength formula and opponent generator with property tests (design 3.7).
- Ladder per ADR-0006. Adds `rivals.period_matches` to `config\hut.jsonc` with the
  comment required by requirements section 2.1 and ADR-0006; a test checks that the
  comment is present.
- Difficulty by division if T-035 and a dynamic check show it is possible (U8).
- Standings mapped into the Rivals screens; status page; void-match command.
- Session summary; response-time and generation-time checks (REQ-130).

**Rivals is paused (owner, 2026-12-12). We will return to it later.** What is built stays and
works; no Rivals work is picked up until the owner says so. Open for the return:
- Never seen in the real game: a Rivals win, a shootout, and the end of a 10-match period (with
  its reward, promotion or relegation). Ended periods were seen only as made-up data.
- No local status page (REQ-050); `hut-admin club` lists the ladder instead. No void-match command
  (REQ-023). No session summary or response-time checks (REQ-122, REQ-130).
- Authentic NHL 24 rules (REQ-055) not started; the real reward values per division are unknown
  (R-057), ours are a design choice. No per-win rewards or Champions points; the screens do not
  announce a promotion or relegation and count down a time that does not end the period.
- Match end: quitting from the pause menu shows a "Lost connection" popup (T-151); the 120 s
  fallback for ending a finished match was never seen; skipping the closing scenes is untried.
- CPU difficulty set by the server: seen in a match only for division 6 (T-153).
- The post-match Objectives tab lists no milestones (accepted, R-062).

### M8: Local Champions
Added 2026-12-12 at the owner's request. The request approves these tasks. It does not approve a
change to the requirements, design or an ADR, an install, a patch or an emulator change.

Known so far (R-034, R-035, T-153): the Online tab has a "HUT Champions" tile fed by
CompetitiveSeasons 2 and 4 (today refused on purpose, so it shows "coming soon"; an empty success to
4 crashes the game); the Rivals data holds Champions points and qualification fields. Unknown:
whether any of this leads to a match, and which requests that match sends.

**Gate after T-175**, the owner decides:
- continue (T-177 to T-179) if a Champions screen starts a match that our server can turn into a CPU
  match, with no new patch, and the result arrives;
- change the doorway (amend ADR-0012) if the screens open but no match can start from them;
- drop REQ-051 (allowed with owner approval) if neither works.

Result (2026-12-12, T-175, R-065): the criteria for "continue" are met. A Champions match against
the CPU was started, played to a shootout and recorded, with no new patch. The owner's decision is
pending.

Waves (tasks in one wave do not edit the same code; only one game run at a time, lock
`.local\game.lock`):

| Wave | Tasks | Game |
|---|---|---|
| 1 | T-172, T-173 | no |
| 2 | T-174; T-176 (needs ADR-0012 accepted) | T-174 |
| 3 | T-175, then the gate | yes |
| 4 | T-177, T-178 (each adds at most a registration line in `Program.cs`) | checks, one after the other |
| 5 | T-179 | yes |

### T-172 Spike: How Champions works in the game (static)
- Spike, static reading only: which Champions screens NHL 24 has (Online tab tile, Rivals champions details, qualifier), which requests each sends (CompetitiveSeasons 2, 4, 5, 6; CardHouse 1017, 1021, 4103 champion fields, 4104), what its Play action starts, and how a result would come back.
- Depends on: none. Game: no. Files: `docs/research/R-063-*.md`; working files in `.local\research`.
- Verify: see `feature_list.json`.

### T-173 Decision: ADR-0012: Local Champions rules and doorway
- Write ADR-0012 as a proposal and get the owner's decision: how a run is qualified for, its length, what counts, reward tiers, quit matches, and whether the Rivals way of turning an online match into a CPU match (ADR-0009 amendments) may be used for Champions.
- Depends on: none. Game: no. Files: `docs/decisions/ADR-0012-*.md`; `docs/design.md` (Champions bullet).
- Verify: see `feature_list.json`.

### T-174 Spike: Does the game show a Champions screen (game run)
- Spike with a throwaway server under .local/research: answer the season and Champions requests with content and see which screens open, what they ask and whether a Play button exists. No emulator change or patch; an empty success to CompetitiveSeasons 4 crashes the game.
- Depends on: T-172. Game: yes. Files: `docs/research/R-064-*.md`, `docs/protocol.md`; throwaway code in `.local\research`.
- Verify: see `feature_list.json`.

### T-175 Spike: A Champions match start and end, and the M8 gate
- Spike with the throwaway server: press Play in Champions, record the match start and end requests, try the CPU diversion ADR-0012 allows, and see that a result arrives. Ends with the M8 gate report to the owner.
- Depends on: T-173, T-174. Game: yes. Files: `docs/research/R-065-*.md`, `docs/protocol.md`; throwaway code in `.local\research`.
- Verify: see `feature_list.json`.

### T-176 Build: Champions rules, storage and rewards
- The run of ADR-0012 as pure rules in Hut.Core, a champions section in config/hut.jsonc, tables and a migration in Hut.Data, one call that counts a finished match once and pays the tier reward once when the run ends.
- Depends on: T-173. Game: no. Files: `src/Hut.Core/Champions/`, `src/Hut.Core/Config/`, `config/hut.jsonc`, `src/Hut.Data/` (new store file, `Migrations.cs`).
- Verify: see `feature_list.json`.

### T-177 Build: Champions screen replies
- The server answers the Champions screens from the stored run, with the requests and fields that T-174 found the game needs.
- Depends on: T-175, T-176. Game: yes (check). Files: `src/Hut.Server/CompetitiveSeasonsHandlers.cs`, new `ChampionsReplies.cs`.
- Verify: see `feature_list.json`.

### T-178 Build: Champions match start and end
- Play in Champions starts a CPU match against a matched opponent and the finished (or quit) match is counted on the run, by the way T-175 found. Rivals and Squad Battles stay as they are.
- Depends on: T-175, T-176. Game: yes (check). Files: `src/Hut.Server/GameSetupHandlers.cs`, `GameManagerHandlers.cs`, `MatchHandlers.cs`.
- Verify: see `feature_list.json`.

### T-179 Build: Admin listing, owner guide and full run check
- hut-admin club lists the Champions run; owner guide docs/champions.md and protocol entries; one game run from qualification to a paid reward (short run length set for the check and put back).
- Depends on: T-177, T-178. Game: yes. Files: `src/Hut.Admin/ClubCommand.cs`, `docs/champions.md`, `docs/protocol.md`, `README.md`, `AGENTS.md` (command table).
- Verify: see `feature_list.json`.

### M7+: to be ordered with the owner at the M6 gate
- Local Champions (REQ-051): moved to M8 below. Local Rush (REQ-052); objectives and sets
  (REQ-024); authentic Rivals rules (REQ-055).
- Owner request 2026-12-11: milestones (the post-match "progress towards milestones") and a
  wider variety of store packs; Rivals rewards by division as NHL 24 gave them. Planned from
  the findings of T-155, T-156 and T-157.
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
requirement is also, or first, addressed in that milestone. M4 and M5 have only the
tasks of section 6 so far.

| REQ | Priority | Design | Tasks | Later |
|---|---|---|---|---|
| 001 Signed-in state | MUST | D2, D4 | T-027, T-028, T-029, T-033 | |
| 002 Local redirection | MUST | D2, D3 | T-020, T-022, T-026, T-029, T-030, T-031, T-032, T-033, T-042, T-044, T-045, T-046, T-057, T-061 to T-064, T-066, T-068, T-069, T-073 | |
| 003 Login and session | MUST | D4, D5, D15 | T-029, T-033, T-034, T-040, T-042 to T-050, T-052 to T-058, T-060 to T-063, T-065 to T-069, T-071, T-072, T-073, T-074, T-075, T-076, T-077, T-078, T-079, T-080, T-081, T-082 to T-086, T-090, T-091, T-092, T-101, T-102, T-103, T-104, T-106, T-111, T-112, T-115 | |
| 010 Starter club | MUST | D6, D11 | T-083, T-090, T-091, T-092, T-093, T-099, T-100, T-102 | M4 |
| 011 Persistence | MUST | D6, D11 | T-092, T-093, T-100, T-102, T-119 to T-121, T-123, T-125, T-126, T-134 | M4 |
| 012 Collection | MUST | D6, D11 | T-093, T-100, T-108, T-122, T-124, T-127, T-133 | M4 |
| 013 Lineups | MUST | D6, D11 | T-108, T-120, T-121, T-123, T-124, T-133 to T-135, T-138 | M5 |
| 014 Card data from files | SHOULD | D10 | T-036, T-094 to T-098, T-100, T-110, T-136 | M4 |
| 020 Match rewards | MUST | D6, D11 | T-118, T-119 | M5 |
| 021 Packs | SHOULD | D6, D11 | T-089, T-090, T-109, T-125, T-126 | M5 |
| 022 Quick sell | SHOULD | D6, D11 | T-109, T-125, T-127 | M5 |
| 023 Admin grants and void | SHOULD | D7, D12 | | M5, M6 |
| 024 Objectives and sets | COULD | D6 | | M7+ |
| 025 Auction House absent | MUST | D6 | T-109, T-127 | M5 |
| 030 CPU match with HUT lineup | MUST | D7 | T-035, T-088, T-107, T-112 to T-118, T-128 to T-131, T-132, T-135, T-137, T-138, T-150 | M5 |
| 031 Record results | MUST | D7, D11 | T-107, T-118, T-119, T-151, T-152, T-178 | M5 |
| 040 Team strength | MUST | D8 | | M6 |
| 041 Matched random opponent | MUST | D8 | T-035, T-107, T-113, T-116, T-117, T-129 to T-131, T-132, T-137, T-140, T-141, T-142, T-143, T-144, T-145, T-146, T-147, T-148, T-150, T-152 | M5, M6 |
| 042 Chemistry, name, logo | SHOULD | D8 | T-113 | M6 |
| 043 Difficulty scaling | SHOULD | D8 |, T-153 | M6 |
| 050 Local Rivals | MUST | D9 | T-035, T-070, T-107, T-112, T-116, T-140, T-141, T-142, T-143, T-144, T-145, T-146, T-147, T-148, T-149, T-150, T-151, T-152, T-153 | M5, M6 |
| 051 Local Champions | SHOULD | D9 | T-172, T-173, T-174, T-175, T-176, T-177, T-178, T-179 | M8 |
| 052 Local Rush | COULD | D9 | | M7+ |
| 053 (merged into 050) | | | | |
| 054 No human-opponent emulation | MUST | D7 | T-114, T-116, T-117, T-128 to T-131, T-140, T-141, T-142, T-143, T-144, T-145, T-146, T-147, T-148, T-150, T-151, T-173, T-175, T-178 | M3, M5 |
| 055 Authentic Rivals rules | COULD | D9 | | M7+ |
| 100 Game folder read-only | MUST | D2, D17 | T-009, T-012, T-013, T-033, T-094 to T-098, T-139, T-140, T-141, T-142, T-143, T-144, T-145, T-146, T-147, T-148, T-149 | every manual run |
| 101 Backups before risk | MUST | D17 | T-013, T-024 | |
| 102 Database backup and reset | MUST | D11, D12 | T-105, T-120 | M4 |
| 103 Robust server | MUST | D5, D15 | T-007, T-044, T-047, T-048, T-050, T-110, T-136 | |
| 110 Loopback only | MUST | D3 | T-005, T-007, T-065 | |
| 111 No external game traffic | MUST | D2, D3 | T-021, T-023, T-024, T-025, T-026, T-033, T-039, T-041, T-045, T-046, T-052, T-056, T-057, T-058, T-060, T-040, T-061, T-062, T-064, T-066, T-069, T-073, T-075, T-076, T-077, T-078, T-079, T-080, T-081, T-082 to T-089, T-090, T-091, T-092, T-100, T-101, T-102, T-103, T-104, T-106 to T-109, T-112 to T-119, T-121 to T-124, T-126, T-127, T-128 to T-131, T-132, T-133 to T-135, T-137, T-138, T-139, T-140, T-141, T-142, T-143, T-144, T-145, T-146, T-147, T-148, T-150, T-151, T-153, T-174, T-175 | every manual run |
| 112 Clean repository | MUST | D17 | T-001, T-003, T-011, T-031, T-046, T-096, T-098 | |
| 113 Untrusted data | MUST | Design section 1 note | | AGENTS.md (Phase 4) |
| 114 No real money | MUST | D3, D6 | T-089, T-109, T-125 to T-127 | M5 |
| 120 Protocol log | MUST | D13 | T-006, T-007, T-021, T-050, T-051 | |
| 121 Readable logs | SHOULD | D13 | T-006, T-048, T-051, T-111 | |
| 122 Session summary | SHOULD | D12, D13 | T-025 | M6 |
| 130 Fast responses | SHOULD | D5, D8, D16 | | M6 |
| 131 No gameplay cost | SHOULD | D16 | T-139 | M6 |
| 140 One-command setup | MUST | D17 | T-002, T-003, T-004 | init.ps1 (Phase 4) |
| 141 Start and stop | MUST | D17 | T-008, T-024, T-037 | |
| 142 Separate emulator build | MUST | D2, D17 | T-010, T-011, T-012, T-013, T-061, T-062, T-139 | |
| 143 Tests without the game | SHOULD | D16 | T-002, T-003, T-047, T-048, T-049, T-054, T-055, T-057, T-058, T-064 to T-066, T-069, T-073, T-075, T-077, T-078, T-080, T-082, T-084, T-087, T-090, T-091, T-093 to T-100, T-101, T-102, T-104, T-105, T-106, T-110 to T-115, T-117, T-119 to T-123, T-125 to T-127, T-128, T-129, T-131, T-133, T-134, T-136, T-137, T-138, T-176 | |
| 150 Evidence-based protocol record | MUST | D14 | T-020, T-034, T-042, T-043, T-045, T-052 to T-056, T-058, T-061 to T-063, T-067 to T-069, T-071, T-072, T-074, T-076, T-079, T-081, T-083, T-084, T-088, T-089, T-092, T-101, T-103, T-104, T-106 to T-109, T-111 to T-119, T-121 to T-124, T-126, T-127, T-128 to T-131, T-132, T-133 to T-135, T-137, T-138, T-172, T-174, T-175, T-179 | protocol.md (Phase 4) |
| 151 Session-independent memory | MUST | Phase 4 harness | T-001, T-004 | AGENTS.md, progress.md |
