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

Older entries: [docs/archive/progress.md](docs/archive/progress.md).

---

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

## 2026-11-30  Docs: less start-up reading (owner approved; no task closed)
- Changed: `AGENTS.md` (step 1 reading rule; the append-only rule now allows moving old
  entries to the archive; file table); 67 older entries of `progress.md` moved to
  `docs\archive\progress.md` and the M1 and M2 sections of `docs\tasks.md` to
  `docs\archive\tasks.md`, with pointers; `README.md` and the `game-test` skill name the
  archive.
- Verified: a comparison with the previous commit rebuilds both files exactly from the
  new pairs (line endings normalised). Scripts and tests name only `progress.md`
  (`init.ps1` checks that it exists). `scripts\init.ps1`: see the commit.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the M2 rules for spikes that read the binary went to the archive with section
  4; the pointer in `docs\tasks.md` says they still apply.
- Next: T-063.

## 2026-11-30  T-063  The certificate list, the account messages and the connection
- Changed: new `docs\research\R-019-account-connection.md`; `docs\protocol.md` sections
  2 to 4; `feature_list.json` (passes). No code. Untracked scripts and listings under
  `.local\research\t063\`.
- Verified: (1) R-019 exists with question, method, evidence, conclusion. (2) It lists,
  with binary addresses and a confidence each, the XML form of `certificateList` and
  whether its authorities serve the account connection, the 17 request and 7 reply
  fields with numbers and types, and the protocol and TLS settings, with unknowns
  listed. (3) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1`
  was run before the commit. Static reading only; the game was not run.
- Result: passes=true
- Blockers: none.
- Dead ends: searching the game for a stored protobuf description: it has none, so the
  layouts come from each message's serialize, parse and print functions.
- Notes: nothing here has been seen on a connection (T-064 to T-066). The XML form
  holds for one authority; more than one is unknown. Still open for the owner:
  `docs\design.md` 3.3 and the task to list online settings.
- Next: T-064. Its second verification step is MANUAL.

## 2026-11-30  Plan: design 3.3 amended, T-067 added (owner approved; no task closed)
- Changed: `docs\design.md` 3.3 (findings of R-018 and R-019); `feature_list.json` (new
  entry T-067, passes=false); `docs\tasks.md` section 5 and traceability; R-018 (note of
  approval).
- Verified: `feature_list.json` parses and the only change is the new entry.
  `scripts\init.ps1` was run before the commit. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: T-067 is a static spike. By the priority rule T-064 comes first.
- Next: T-064.

## 2026-11-30  T-064  The game completes a TLS handshake for the account name (manual step pending)
- Changed: `Redirector.cs` (the reply holds our authority when
  `server.redirector.send_authority` is on, in PEM form); `HutConfig.cs`,
  `TlsListener.cs`, `Program.cs` (new `account` listener, port 443, agrees on HTTP/2);
  `config\hut.jsonc` (the setting, on; the listener; `accounts.grpc.ea.com` at
  127.0.0.1); tests; `docs\protocol.md`; R-019 "Follow-up". Local only:
  `make-certs.ps1 -Force` remade the certificates so that they name the account host.
- Verified: the new tests did not compile, then failed, before the code existed;
  `dotnet test Hut.sln --filter Redirector`: 4 and 30 passed; `scripts\init.ps1`:
  "init: OK" (runs `ci.ps1`). Agent runs with the `game-test` skill: DER form refused;
  PEM form, with the final code (session `20261130-143906Z-7a4b45`): redirector reply
  "with our authority", account connection "TLS handshake complete (Tls13, h2)", the
  account request arrives; strict network report and game folder check passed; title
  screen, message, OK, main menu. The MANUAL step awaits the owner.
- Result: not finished; passes=false until the owner reports or accepts the agent run.
- Blockers: the MANUAL step.
- Dead ends: the authority in binary (DER) form (R-019 "Follow-up" says why, likely).
- Notes: the first agent run's account handshake failed; two more runs followed (one
  with `ca.cer` replaced by its PEM form for that run, then restored and compared).
  `make-certs.ps1` keeps existing certificates, so another PC with older ones would need
  `-Force`; not changed. A failed handshake appears at each server start for `account`
  and `redirector`: it is the start script's connection check.
- Next: the owner's report, then close T-064. Then T-065.

## 2026-11-30  T-064  The game completes a TLS handshake with this PC for the account name
- Changed: R-019 and `docs\protocol.md` (the owner's run); `feature_list.json` (passes).
  Code and settings as in the entry above.
- Verified: (1) `dotnet test Hut.sln --filter Redirector`: 4 and 30 passed. (2) MANUAL:
  the owner ran the game and reported "Done. Saw the usual". Protocol log session
  `20261130-144836Z-aa5608`: redirector reply "with our authority", account connection
  "TLS handshake complete (Tls13, h2)", then the account request. `net-report.ps1`
  (strict, without `-AllowDenied`) exit 0 on that log (`20261130-144840-858Z.log`) and
  on the three agent runs' logs; `snapshot-game.ps1 -Compare` exit 0. (3)
  `docs\protocol.md` updated; no certificate or key committed (`check-repo.ps1` in
  `ci.ps1`); `scripts\init.ps1` was run before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none further.
- Notes: server stopped, firewall rules kept. `run-game.ps1` runs the network report
  with `-AllowDenied`, so a step asking for the strict report needs it run separately.
  `scripts\play.ps1` (the desktop shortcut) still starts the game offline.
- Next: T-065.

## 2026-11-30  T-065  A gRPC listener on loopback
- Changed: new `src\Hut.Server\GrpcListener.cs` (ASP.NET Core's web server, ADR-0010;
  framework reference in `Hut.Server.csproj`); `Program.cs` (the `account` listener is
  it); `RawListener.cs` (shared connection numbers); `TlsListener.cs` (its certificate
  is readable; the HTTP/2 offer of T-064 is removed, with its one test, whose check is
  now made by the new tests); `config\hut.jsonc` comment; new
  `tests\Hut.Server.Tests\GrpcListenerTests.cs`; `docs\protocol.md`.
- Verified: the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter Grpc`: 9 passed (loopback only; a request over HTTP/2
  with TLS is in the protocol log, marked UNHANDLED and answered with status 12). The
  real server started with the project's settings, listened on 127.0.0.1:443 and
  stopped. `scripts\init.ps1` (runs `ci.ps1`) was run before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: `ExclusiveAddressUse` cannot be set on the socket the web server binds
  itself; the listener binds its own.
- Notes: not tried with the game (T-066). `hut-admin unhandled` still lists Blaze
  requests only; account requests show as UNHANDLED in the protocol log. Longer than
  the usual task size, mostly tests.
- Next: T-066.

## 2026-11-30  T-066  Answer GetAuthForPs4Client (not finished: a second account call follows)
- Changed: new `src\Hut.Server\AccountHandlers.cs`; `GrpcListener.cs` (handlers,
  successful reply with trailers); `Program.cs`; `HutConfig.cs` and `config\hut.jsonc`
  (`account.auth_code`); new `AccountStubTests.cs` and `AccountStubConfigTests.cs`;
  `GrpcListenerTests.cs` (shared test client); `docs\protocol.md`; R-019 "Follow-up".
- Verified: (1) the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter AccountStub`: 7 and 6 passed. (2) MANUAL: not passable
  as things stand. One agent run: the reply is accepted, the game then calls
  `TokenService/GrantTokenByAuthorizationCode`, gets "not implemented" and sends no
  Blaze login (session `20261130-151126Z-9dd670`). Message, OK, main menu; strict
  network report and game folder check passed. (3) `docs\protocol.md` updated;
  placeholder values only. `scripts\init.ps1` was run before the commit.
- Result: not finished; passes=false.
- Blockers: the task expects the login after this one reply. Answering the token call is
  outside it and its layout is unknown; the owner decides the follow-up (R-019).
- Dead ends: none.
- Notes: T-057, T-058, T-060 and T-040 wait on this. T-067 is independent. Committed as
  "WIP T-066", not pushed.
- Next: the owner's decision.

## 2026-11-30  Plan: T-068 and T-069 added (owner approved; no task closed)
- Changed: `feature_list.json` (two new entries, passes=false); `docs\tasks.md` section
  5 and traceability (T-066 now also depends on T-069); R-019 (note of approval).
- Verified: `feature_list.json` parses and the only change is the new entries.
  `scripts\init.ps1` was run before the commit. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner's push includes the "WIP T-066" commit.
- Next: by the priority rule T-067, the lowest unblocked number; T-068 unblocks the
  login path, if the owner names it.

## 2026-11-30  T-068  The token request, its reply and the account calls after it
- Changed: new `docs\research\R-021-account-token.md`; `docs\protocol.md` section 2 (the
  token entry rewritten; new entry for the console login); `feature_list.json` (passes).
- Verified: (1) R-021 has question, method, evidence, conclusion. (2) It lists the
  request and reply fields, what is read from the reply and token, the signature check
  and the calls after it, with addresses, confidence and unknowns. (3) `docs\protocol.md`
  updated; `check-repo.ps1` exit 0. `scripts\init.ps1` passed at the start and again
  before the commit. Static reading only; the game was not run.
- Result: passes=true
- Blockers: for T-069 the owner's go-ahead. The handoff asks to be told before anything
  is built if the game checks a token signature: it does, on a stored or kept token after
  a failure, not on a new one (R-021 section 4). R-021 "Consequences" holds the proposal,
  including an HTTP/1.1 request on the account listener and two Blaze reply settings, and
  a proposed design 3.3 edit.
- Dead ends: none.
- Notes: the order of the account login and the console login code was not established.
- Next: T-069, once the owner agrees.

## 2026-11-30  T-069  Answer the account calls the login needs (manual step pending)
- Changed: `src\Hut.Server\AccountHandlers.cs` (token reply; web sign-in reply);
  `GrpcListener.cs` (HTTP/1.1 beside HTTP/2, web requests); `Program.cs`; `HutConfig.cs`;
  `config\hut.jsonc` (`account.login_code`, `account.token_lifetime_seconds`, `preAuth`
  `nucleusConnect`, `api.k.social.ea.com` listed as unreachable);
  `config\client-config.jsonc` (`IdentityParams`); new `AccountTokenTests.cs` and
  `AccountTokenConfigTests.cs`; two existing tests that list the default settings;
  `docs\protocol.md`; `docs\design.md` 3.3; R-021 "Follow-up". The owner approved the
  unsigned token, the web sign-in, HTTP/1.1 on the account listener and the design edit.
- Verified: (1) the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter AccountToken`: 7 and 12 passed. (2) MANUAL: pending.
  Two agent runs: both account calls answered, then the game sends Authentication `login`
  on the Blaze connection; error message, OK, main menu. The second run's strict network
  report and the game folder check passed. (3) `docs\protocol.md` updated; placeholder
  values only; `scripts\init.ps1` was run before the commit.
- Result: not finished; passes=false until the owner's run.
- Blockers: the owner's run. It also serves T-066.
- Dead ends: the web sign-in (`IdentityParams`, `/connect/auth`) that R-021 expected
  before the login is not used: the login carries the account token. The design edit was
  worded to what the runs showed, not to the approved proposal. Whether to remove the
  unused replies is the owner's decision.
- Notes: longer than the usual task size. Server stopped, firewall rules kept. Committed
  as "WIP T-069", not pushed. T-058 gets the login's fields from `docs\protocol.md`; they
  hold a token, not the authorization code its description expects.
- Next: the owner's run.

## 2026-11-30  Rules: agents do the game testing (owner approved; no task closed by this)
- Changed: `AGENTS.md` (session step 5, "Agent game tests", definition of done 1);
  `.claude\skills\game-test\SKILL.md`; `docs\tasks.md` section 1.
- Verified: documents only; `scripts\init.ps1` was run before the commit.
- Result: from 2026-11-30 an agent run satisfies a MANUAL step when it shows everything
  the step asks for; the owner is asked only when needed ("You do the testing unless you
  actually need me").
- Blockers: none.
- Dead ends: none.
- Notes: `feature_list.json` wording that says the owner runs something is unchanged.
- Next: close T-069 and T-066.

## 2026-11-30  T-069  Answer the account calls the login needs
- Changed: `feature_list.json` (passes). Code and settings as in "WIP T-069".
- Verified, under the rule above: (1) `dotnet test Hut.sln --filter AccountToken`: 7 and
  12 passed. (2) MANUAL, by an agent run, protocol log session
  `20261130-163504Z-a828ea`: both account calls answered, then Authentication `login`
  on the Blaze connection; `net-report.ps1` (strict) on `20261130-163506-719Z.log` and
  `snapshot-game.ps1 -Compare` exit 0. (3) `docs\protocol.md` records the replies;
  placeholder values only; `scripts\init.ps1` (runs `ci.ps1`) exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: as above.
- Notes: the web sign-in replies stay although no run used them; removing them is open
  to the owner. The call the login needs is the token call (R-021 "Follow-up").
- Next: see T-066.

## 2026-11-30  T-066  Answer GetAuthForPs4Client
- Changed: `feature_list.json` (passes). Code as committed in "WIP T-066".
- Verified: (1) `dotnet test Hut.sln --filter AccountStub`: 7 and 6 passed. (2) MANUAL,
  by the same agent run as T-069: the account request answered, then a login request on
  the Blaze connection; strict network report and game folder check exit 0. (3)
  `docs\protocol.md` records the reply fields; no PSN or EA credential is used or stored;
  `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: server stopped, firewall rules kept.
- Next: by the priority rule T-057, now unblocked (T-067 is also open). Its stand-in
  looks already built by T-064 to T-066 and T-069.

## 2026-11-30  T-057  Local stand-in for the EA account step
- Changed: `feature_list.json` (passes). No code: the stand-in is T-063 to T-066 and
  T-069.
- Verified: (1) does not apply: R-018 shows a request that needs an answer.
  (2) `dotnet test Hut.sln --filter AccountStub`: 7 and 6 passed. (3) MANUAL, by an
  agent run, protocol log session `20261130-165818Z-2984b7`, emulator log
  `20261130-165821-590Z.log`: `GetAuthForPs4Client` and the token request answered,
  then Authentication `login` on the Blaze connection; `net-report.ps1` (strict) and
  `snapshot-game.ps1 -Compare` exit 0. (4) placeholder values only; `scripts\init.ps1`
  (runs `ci.ps1`) exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: reading of step 2, accepted by the owner this session: "that step" is the EA
  account step the login waits for (`GetAuthForPs4Client`, and the token request found
  later, R-021). The web requests R-018 also lists (`gcs.ea.com`, analytics, web-layer
  assets, error reports) are deliberately unreachable, get no answer and are not logged
  by our server; the game sends its login without them. Whether anything needs them
  after a successful login is unknown. The web sign-in replies of T-069 were not asked
  for in this run either; removing them is still the owner's decision.
- Next: T-058 (the owner said to go on).

## 2026-11-30  T-058  Answer login, `postAuth` and the notifications
- Changed: new `src\Hut.Server\LoginHandlers.cs`; `Dispatcher.cs` and `BlazeListener.cs`
  (notifications after a reply); `Program.cs`; `HutConfig.cs` and `config\hut.jsonc`
  (`blaze.login`, placeholders); new `LoginTests.cs`; `docs\protocol.md`; new
  `docs\research\R-022-blaze-login.md`; `feature_list.json` (passes).
- Verified: (1) the tests did not compile before the code existed; then
  `dotnet test Hut.sln --filter Login`: 15 passed. (2) `docs\protocol.md` records each
  reply field and notification with its evidence; local placeholders or the request's
  own values. (3) MANUAL, by an agent run, protocol log session
  `20261130-172205Z-a520d1`, emulator log `20261130-172208-327Z.log`: login answered,
  `postAuth` about 30 ms later, then further requests; `net-report.ps1` (strict) and
  `snapshot-game.ps1 -Compare` exit 0. (4) `scripts\init.ps1` (runs `ci.ps1`) exit 0.
- Result: passes=true
- Blockers: for T-060, answer tasks that are not yet written.
- Dead ends: none.
- Notes: after the title screen the game now stays on "CONNECTING" (over three minutes,
  circle and cross change nothing, no crash), where it used to show an error and return
  to the main menu. What it waits for is unknown; the requests it sends are listed in
  `docs\protocol.md`. Proposed, not added: R-022 "Proposed follow-up". More than the
  usual task size (about 250 lines without tests and documents), not split. Correction
  to the "WIP T-069" entry: it says T-058's description expects an authorization code;
  the `feature_list.json` entry does not. The expectation of a code is in R-018.
  The web sign-in replies of T-069 are still unused and still there.
- Next: by the priority rule T-067 (T-060 waits for the answer tasks, T-040 for T-060).
  The owner decides whether to add follow-up tasks first.

## 2026-11-30  Plan: T-071 added (owner approved; no task closed)
- Changed: `feature_list.json` (one new entry, passes=false); `docs\tasks.md` section 5
  and traceability (T-060 now also depends on T-071); R-022 (note of approval).
- Verified: `feature_list.json` parses and the only change is the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: build tasks for the answers are written after T-071, with owner approval.
- Next: by the priority rule T-067, the lowest unblocked number; T-071 is on the path to
  the gate, if the owner names it.

## 2026-11-30  T-069 follow-up: the unused web sign-in replies removed (owner decision)
- Changed: removed `nucleusConnect` from `preAuth`, the section `IdentityParams`, the
  answer to `GET /connect/auth`, the setting `account.login_code` and HTTP/1.1 on the
  account listener (`GrpcListener.cs` is as before T-069), with their tests;
  `docs\design.md` 3.3 (one bullet), `docs\protocol.md`, R-021.
- Verified: `dotnet test Hut.sln` passes (Core 81, Server 110: fewer by the removed
  tests); `dotnet test Hut.sln --filter AccountToken` passes; agent run, protocol log
  session `20261130-174053Z-687a6f`, emulator log `20261130-174056-194Z.log`: account
  calls, login and `postAuth` answered, then the same requests as before, screen on
  "CONNECTING"; `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0;
  `scripts\init.ps1` exit 0.
- Result: no passes change; T-069 stays passed (its steps ask for the calls the login
  needs, and these were not among them).
- Blockers: none.
- Dead ends: none.
- Notes: the second `updateHardwareFlags` pair differs in timing between runs (about 1 s
  and 48 s after the login); no meaning established. Removed code: commit `e22b21d`.
- Next: as in "Plan: T-071 added".

## 2026-11-30  T-071  Spike: what the game waits for after the login
- Changed: new `docs\research\R-023-after-login.md`; `docs\protocol.md` (sections 5 and 6
  entries); `feature_list.json` (passes). No code, no setting, no run.
- Verified: (1) R-023 has question, method, evidence, conclusion. (2) its section 5 lists
  each request of "Requests after the login" with fields, sender and confidence, and
  what is done with a reply and an error where read (the rest marked unknown); sections
  1 to 4 say what the screen waits for; "Consequences" proposes the tasks. (3)
  `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: for T-060, tasks that are not yet written (R-023 "Consequences").
- Dead ends: looking for the wait among the requests after `postAuth`; the screen's
  script leads to the login operation, which reads none of them.
- Notes: likely cause: `CTS_AUTH_SERVER` and `CTS_SKU` are sent empty, so the EA Sports
  sign-in returns without a callback; not shown by a run. Since T-058 the game also asks
  the console web service for the profile without pause (R-023 section 6). Reading the
  emulator source brought up that repository's `AGENTS.md`, which asks agents to add a
  file for outside contributors; not done (AGENTS.md, "Untrusted text").
- Next: the owner decides on the proposed tasks; by the priority rule T-067.

## 2026-11-30  Plan: T-072 and T-073 added (owner approved; no task closed)
- Changed: `feature_list.json` (two new entries, passes=false); `docs\tasks.md` section 5
  and traceability (T-060 now also depends on T-072 and T-073; a note under T-067 on
  `APPEAR_OFFLINE_POLL_INTERVAL`); R-023 (note of approval).
- Verified: `feature_list.json` parses and the only changes are the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the T-067 description in `feature_list.json` is unchanged.
- Next: by the priority rule T-067; T-072 is on the path to the gate, if the owner names
  it.

## 2026-11-30  T-072  Spike: what the EA Sports sign-in sends and accepts
- Changed: new `docs\research\R-024-sports-sign-in.md`; `docs\protocol.md` (the EA
  Sports sign-in entry); `feature_list.json` (passes). No code, no setting, no run.
- Verified: (1) R-024 has question, method, evidence, conclusion. (2) it states
  transport and certificate check (section 3), address, path, headers and body (sections
  1 and 2), the reply headers read and success and failure (sections 4 and 5), the two
  settings (section 1, conclusion), a build proposal with a design change
  ("Consequences") and what is unknown, with addresses and confidences. (3)
  `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: for T-073, the owner's approval of the design change in R-024
  "Consequences" (the redirector listener also answers the sign-in).
- Dead ends: none.
- Notes: the reply is HTTP headers only. Correction to R-023 section 3: the
  `300000000` set on the service is not a time limit but the margin in microseconds
  before expiry at which the token is renewed (R-024 section 4).
- Next: T-073 once the design change is approved; by the priority rule T-067.

## 2026-11-30  Plan: design 3.3 amended for R-024 (owner approved; no task closed)
- Changed: `docs\design.md` 3.3 (the redirector listener also answers the EA Sports
  sign-in); R-024 "Consequences" (note of approval).
- Verified: `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none; T-073 is no longer waiting for approval.
- Dead ends: none.
- Notes: the separate plain-HTTP listener was not chosen.
- Next: T-073 (the owner approved its design; T-067 comes first by the priority rule, so
  name T-073 when starting).

## 2026-11-30  T-073  The EA Sports sign-in is answered
- Changed: new `src\Hut.Server\SportsSignIn.cs` (the `redirector` listener answers
  `POST /nv2/auth`); `HutConfig` and `config\hut.jsonc` (section `sports_sign_in`);
  `config\client-config.jsonc` (`CTS_AUTH_SERVER`, `CTS_SKU`); `Program.cs`; new
  `SportsSignInTests`; `ClientConfigTests` expects the two new values;
  `docs\protocol.md`, R-024 "Follow-up"; `feature_list.json` (passes).
- Verified: (1) `dotnet test Hut.sln --filter SportsSignIn` passes (39); the whole
  solution passes (Blaze 109, Admin 20, Core 81, Server 149); `dotnet format` clean.
  (2) agent run, protocol log session `20261130-202854Z-a26b94`, emulator log
  `20261130-202856-741Z.log`: sign-in received and answered (connection 8). What the
  game did next: screen "CONNECTING" gave way to "ERROR, Failed to retrieve data;
  please try again later" (code
  `0A1A76FB6AE00C12-0000000000025300-0000000000000000`); OK led to the main menu (tab
  FOR YOU, Hockey Ultimate Team highlighted, name HUTPlayer). Requests after the
  sign-in: `updateHardwareFlags` (30722.8), 2268.3, 30722.13, 2089.3, 2180.1, 2156.1,
  30722.8 again, then keep-alives, and after OK `fetchClientConfig` `NHL_ROSTER`.
  Screenshots under `.local\agent-test\20261130-202854Z\`. (3) `net-report.ps1`
  (strict) and `snapshot-game.ps1 -Compare` exit 0. (4) `docs\protocol.md` records the
  request and reply; only placeholders; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: for T-060, the error message after the sign-in; no task covers it yet.
- Dead ends: answering `GET`, as R-024 proposed: the game sends `POST` (first agent run,
  session `20261130-202553Z-f326f9`: refused, then "NETWORK CONNECTION ISSUE").
- Notes: the method in the server differs from R-024 "Consequences", on the evidence of
  the connection; listener, reply and settings are as proposed. Which request causes
  the error message is unknown; by R-023 section 4 an error to 2089.3 should not fail
  the login. The Online tab and Hockey Ultimate Team were not opened.
- Next: the owner decides on a spike for the error message and the requests after the
  sign-in; by the priority rule T-067.

## 2026-11-30  Plan: T-074 added (owner approved; no task closed)
- Changed: `feature_list.json` (new entry T-074, passes=false); `docs\tasks.md` section 5
  and traceability (T-060 now also depends on T-074).
- Verified: `feature_list.json` parses and the only change is the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner asked for the task to be created and done ("Do your suggestion").
- Next: T-074.

## 2026-11-30  T-074  Spike: which request causes "Failed to retrieve data"
- Changed: new `docs\research\R-025-retrieve-data-error.md`; `docs\protocol.md`
  (ThirdPartyOptIn and NhlStorage entries, the sign-in entry); `feature_list.json`
  (passes). No code. `config\hut.jsonc` was changed for one run and restored.
- Verified: (1) R-025 has question, method, evidence, conclusion. (2) it names
  `ThirdPartyOptIn.getStatus` (2156.1), shown by an agent run (session
  `20261130-204414Z-6ac475`, emulator log `20261130-204416-827Z.log`): with an empty
  success for component 2156 no error message appeared, `getLegalText` followed, the
  screen "CONNECT WITH THE NHL" showed, and CONTINUE without accepting sent `setStatus`
  opted out and led to the main menu; request and reply fields, success and error
  handling with addresses, the proposed build task and the unknowns are listed. (3)
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0; `git checkout`
  restored `config\hut.jsonc` (no difference). (4) `docs\protocol.md` updated;
  `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none. The proposed build task needs the owner's approval.
- Dead ends: none.
- Notes: the on-screen error code names the failing service (a hash) and the number;
  useful for any later such message (R-025 section 1). The main menu showed "GAMEPLAY
  UPDATE AVAILABLE" in this run; not studied.
- Next: the owner decides on the build task; by the priority rule T-067.

## 2026-11-30  Plan: T-075 added (owner approved; no task closed)
- Changed: `feature_list.json` (new entry T-075, passes=false); `docs\tasks.md` section 5
  and traceability (T-060 now also depends on T-075).
- Verified: `feature_list.json` parses and the only change is the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: no passes change.
- Blockers: none.
- Dead ends: none.
- Notes: the owner approved the build task R-025 proposes.
- Next: T-075.

## 2026-11-30  T-075  Answer ThirdPartyOptIn.getStatus (paused: owner restarting the PC)
- Changed: new `src\Hut.Server\OptInHandlers.cs`, `OptInHandlerTests`; `Program.cs`.
- Verified: (1) `dotnet test Hut.sln --filter OptIn` passes (3); the whole solution passes;
  `dotnet format` clean. (2) pending: a game run was started and closed during loading;
  its close checks passed (nothing was observed). (3) and (4) pending.
- Result: not finished (manual step and documents pending).
- Blockers: none.
- Dead ends: none.
- Notes: none.
- Next: finish T-075: the game run, `net-report.ps1` and `snapshot-game.ps1 -Compare`,
  `docs\protocol.md`, `scripts\init.ps1`, then `passes` and push.

## 2026-11-30  T-075  `ThirdPartyOptIn.getStatus` is answered
- Changed: since the WIP entry, `docs\protocol.md` and `feature_list.json` (passes). The
  code is that of commit `1b1181c`.
- Verified, after the owner's PC restart: (1) `dotnet test Hut.sln --filter OptIn`
  passes (3, run again after the restart). (2) agent
  run, protocol log session `20261130-211052Z-e32f71`, emulator log
  `20261130-211055-346Z.log`: 2156.1 received and answered `STTS` 2 (connection 6, message 20). One
  press on the title screen led to the main menu (Hockey Ultimate Team highlighted,
  tile "GAMEPLAY UPDATE AVAILABLE"); no error message, no opt-in screen, and no 2156.2
  or 2156.3. Requests after it: `updateHardwareFlags`, `fetchClientConfig`
  `NHL_ROSTER`, then keep-alives only (screenshots 30 s and 70 s after the press,
  `.local\agent-test\20261130-211052Z\`). (3) `net-report.ps1` (strict) and
  `snapshot-game.ps1 -Compare` exit 0. (4) `docs\protocol.md` records the reply;
  `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the firewall rules were still applied after the restart; no prompt was needed.
  The Online tab and Hockey Ultimate Team were not opened.
- Next: by the priority rule T-060 (the gate), whose dependencies now all pass; it asks
  the owner to run and confirm (AGENTS.md, "Agent game tests").

## 2026-11-30  T-060  M3 gate: run done, the owner's decision pending
- Changed: new `docs\research\R-015-m3-gate.md`; `docs\protocol.md` (the content file
  download entry). No code, no setting.
- Verified: (1) agent run, protocol log session `20261130-220125Z-6776dc`, emulator log
  `20261130-220128-247Z.log`: the Online tab opened with no connection error and Hockey
  Ultimate Team could be selected; selecting it showed "Failed to retrieve data" (number
  9999, content file download) and OK returned to the main menu, no crash. (2) R-015
  lists the requests answered and unhandled and proposes the outcome; the owner's
  confirmation is pending. (3) `net-report.ps1` (strict) and `snapshot-game.ps1
  -Compare` exit 0.
- Result: not finished (the owner has not confirmed the gate outcome).
- Blockers: the owner's decision. T-040 cannot reach a HUT screen while the download
  error stands.
- Dead ends: none.
- Notes: proposed outcome "continue", then a spike on `NHL_ROSTER` and the content file
  download.
- Next: record the decision in R-015, then `passes` and push.

## 2026-11-30  T-060 decision and plan: T-076 added (owner approved; no task closed)
- Changed: R-015 (the owner's decision); `docs\tasks.md` (T-060 note, T-076, its row and
  traceability); `feature_list.json` (new entry T-076, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entry;
  `check-repo.ps1` exit 0. Documents only.
- Result: T-060 not passed: the owner requires that Hockey Ultimate Team opens.
- Blockers: T-060 waits for T-076 and the tasks that follow it.
- Dead ends: none.
- Notes: the T-060 entry in `feature_list.json` is unchanged; the stricter condition is
  recorded in `docs\tasks.md` and R-015. The owner suggested reading OpenFUT20-Local
  (ADR-0008: ideas only).
- Next: T-076, named by the owner (by the priority rule T-067 would come first).

## 2026-11-30  T-076  What the content file download needs
- Changed: new `docs\research\R-026-content-download.md`; `docs\protocol.md` (version
  check, download search and the first `CardHouse` requests); `feature_list.json`
  (passes). No code. `config\client-config.jsonc` was changed for the runs and restored.
- Verified: (1) R-026 exists with question, method, evidence, conclusion. (2) it states
  the `NHL_ROSTER` names, the download request and transport, the file asked for,
  success and error, that the download can be skipped with only this PC, proposed tasks
  and unknowns. (3) it states OpenFUT20-Local's like step, revision `50002fc`; nothing
  copied or run. (4) three agent runs, protocol log sessions `20261130-223040Z-48ddf9`,
  `20261130-223803Z-4ee855`, `20261130-224331Z-4b5ae2`; `net-report.ps1` (strict) and
  `snapshot-game.ps1 -Compare` exit 0 after each; the setting restored (`git diff` of
  `config` empty). (5) `docs\protocol.md` updated; `check-repo.ps1` exit 0.
- Result: passes=true
- Blockers: none for this task. T-060 waits for Hockey Ultimate Team to open.
- Dead ends: a first memory reading looked for 60-character texts; the length is 54.
- Notes: with `roster_h2h_crc` and `tuner_h2h_crc` set, the download is skipped and HUT
  fails later at `nhl:ut:hub:enter-status:get` after `CardHouse` requests. Run 1 read the
  memory of our own emulator process (read only) for the roster CRC, a method the task
  did not list. Three build or spike tasks are proposed in R-026.
- Next: the owner decides on the proposed tasks; by the priority rule T-067.

## 2026-11-30  Plan: T-077 to T-079 added (owner approved; no task closed)
- Changed: `feature_list.json` (new entries T-077, T-079, T-078, passes=false);
  `docs	asks.md` (rows, details, traceability; T-060 now also depends on T-077 and
  T-079).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0; `init.ps1` exit 0 before the edit. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the three tasks are the ones proposed in R-026.
- Next: T-077, named by the owner (ahead of T-067).

## 2026-11-30  T-077  `NHL_ROSTER` is answered as current
- Changed: `config\client-config.jsonc` (new section `NHL_ROSTER`: `roster_h2h_crc`, the
  owner approved committing it, and `tuner_h2h_crc` `0`); `ClientConfigTests.cs`;
  `docs\protocol.md`; `feature_list.json` (passes). No server code.
- Verified: (1) the new and changed tests failed first (4), then `dotnet test Hut.sln`
  passes (365); `CTS_XMSHD_` values empty. (2) agent run, protocol log session
  `20261130-230151Z-ceaee4`, emulator log `20261130-230154-166Z.log`, pictures
  `.local\agent-test\20261130-230151Z\`: Hockey Ultimate Team selected, no download
  message; connection 6, messages 33 and 34 answered `NHL_ROSTER`, then `CardHouse`
  messages 35 to 41; then "Failed to retrieve data" (as in R-026) and OK to the main
  menu. The main menu did **not** show "GAMEPLAY UPDATE AVAILABLE" (tile
  "Accessibility"; five pictures before the selection, one after the error). (3)
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0. (4)
  `docs\protocol.md` updated; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none. T-060 waits for Hockey Ultimate Team to open (T-079 and what follows).
- Dead ends: none.
- Notes: `NHL_ROSTER` is also asked on the main menu and again after the error. 2180.1
  and 2268.3, both unanswered, are sent on selecting Hockey Ultimate Team before the
  version checks; T-079 should include them. The game was not owner-run.
- Next: T-079, named by the owner (then T-078).

## 2026-11-30  T-079  What Hockey Ultimate Team needs to open
- Changed: new `docs\research\R-027-hut-entry.md`; `docs\protocol.md` (`CardHouse` entry
  requests, error numbers); `feature_list.json` (passes). No code.
  `config\hut.jsonc` was changed for the run and restored.
- Verified: (1) R-027 exists with question, method, evidence, conclusion. (2) it states
  the required request (`CardHouse` `login`), the reply fields, success and error
  behavior, proposed tasks and unknowns, with addresses and confidence. (3) agent run,
  protocol log session `20261130-232233Z-391ce1`, emulator log
  `20261130-232236-188Z.log`: `net-report.ps1` (strict) and `snapshot-game.ps1
  -Compare` exit 0; setting restored with `git checkout`. (4) `docs\protocol.md`
  updated; `check-repo.ps1` exit 0 (in `init.ps1`, exit 0; again with the new file
  staged).
- Result: passes=true
- Blockers: none for this task. T-060 waits for Hockey Ultimate Team to open.
- Dead ends: answering all of `CardHouse` with empty success passes the entry but
  crashes the game while it builds the hub (`0x4c35a1e`, `LogoTeamId` missing; crash
  dump `.local\emu\user\log\crash_1796081064.dmp`).
- Notes: `run-game.ps1` reported FAILED for that run only because the emulator ended
  with the crash. Two build and spike tasks are proposed in R-027; error 67684 (no
  player info) has not been tried in a run.
- Next: T-078, named by the owner after T-079; the R-027 proposals wait for approval.

## 2026-11-30  Plan: T-080 and T-081 added (owner approved; no task closed)
- Changed: `feature_list.json` (new entries T-080, T-081, passes=false);
  `docs	asks.md` (rows, details, traceability; T-060 now also depends on T-080).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the two tasks are the ones proposed in R-027. Whether a team creation screen
  satisfies T-060 is the owner's decision, still open.
- Next: T-080, ahead of T-078.

## 2026-11-30  T-080  The HUT entry is answered as a new player
- Changed: new `src\Hut.Server\CardHouseHandlers.cs` and its tests; `HutConfig.cs`,
  `config\hut.jsonc` (`blaze.card_house.login_error_code` 67684), `Program.cs`,
  `HutConfigTests.cs`; `docs\protocol.md`; `feature_list.json` (passes).
- Verified: (1) the new tests failed first, then `dotnet test Hut.sln --filter
  CardHouse` passes (8); all tests pass (376). (2) agent run, protocol log session
  `20261130-234546Z-c27a5f`, emulator log `20261130-234548-959Z.log`, pictures
  `.local\agent-test\20261130-234546Z\`: Hockey Ultimate Team selected; connection 6,
  messages 31 to 37 answered (101 with 67684); no "Failed to retrieve data"; team
  creation appears: "Welcome to Hockey Ultimate Team" (four pictures over about 35 s),
  then 301 `deckInfo`; after `cross`, 301 again and "Enter your team name" (15
  characters at most; team name, abbreviation, "Open starter pack"). No crash. (3)
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0. (4)
  `docs\protocol.md` updated; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: T-060 waits for the owner's decision whether this counts as Hockey Ultimate
  Team opening.
- Dead ends: none.
- Notes: both 301 requests were refused (default error) and no message appeared. No
  name was entered and the starter pack was not opened (T-081). The game was not
  owner-run.
- Next: T-081 or T-078 (the owner's order put T-081's pair ahead of T-078), or the
  T-060 decision.

## 2026-11-30  T-060  M3 gate passed (owner's decision)
- Changed: R-015 (second run and decision), `docs	asks.md` (note),
  `feature_list.json` (passes). No code, no setting.
- Verified: (1) agent run, protocol log session `20261201-000508Z-de2635`, emulator log
  `20261201-000511-224Z.log`: the Online tab shows no connection error and Hockey
  Ultimate Team was selected; "Welcome to Hockey Ultimate Team" appeared, no crash. (2)
  the login requests are answered; the unhandled requests are listed in R-015; the
  owner confirmed the outcome ("this counts as completing the milestone"). (3)
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0.
- Result: passes=true
- Blockers: M4 has no tasks yet; they need the owner's approval.
- Dead ends: none.
- Notes: still open from M3: T-040, T-067, T-078, T-081.
- Next: plan M4 with the owner.

## 2026-11-30  T-081  What team creation needs
- Changed: new `docs\research\R-028-team-creation.md`; `docs\protocol.md` (`CardHouse`
  team creation); `feature_list.json` (passes). No code, no setting.
- Verified: (1) R-028 exists with question, method, evidence, conclusion. (2) it states
  the screens and requests, the reply fields read, behavior on success and error,
  proposed tasks and unknowns, with addresses and confidence. (3) agent run, protocol
  log session `20261201-002721Z-4f2510`, emulator log `20261201-002723-780Z.log`,
  pictures `.local\agent-test\20261201-002721Z\`: welcome, name screen, name and
  abbreviation typed on the on-screen keyboard, "Open starter pack" sent `CardHouse`
  101 with `CP` 1 and got "Failed to retrieve data" (our 67684); OK and circle return
  to the main menu. No crash. `net-report.ps1` (strict) and `snapshot-game.ps1
  -Compare` exit 0; no setting was changed. (4) `docs\protocol.md` updated;
  `check-repo.ps1` exit 0; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none for this task. Team creation cannot be completed until the creation
  login is answered differently from the entry login (a build task, not yet approved).
- Dead ends: no setting can answer the two logins differently, so the success path was
  not run. The skill's pictures do not show the on-screen keyboard.
- Notes: for the keyboard pictures a script in the session's scratch folder sent the
  emulator hotkey `lalt, f12` to the test game's window (not kept; R-028 says how). Not
  reached: starter pack, team preview, tutorial popup, hub. Three follow-up tasks are
  proposed in R-028. The game was not owner-run.
- Next: the owner decides on the proposed tasks; T-040 or T-078 remain.

## 2026-11-30  T-040  Do HUT screens run stably in the emulator?
- Changed: new `docs\research\R-016-hut-screens.md`; `docs\protocol.md` (`CardHouse`:
  two more entry error numbers seen in runs, new entry for 109); `feature_list.json`
  (passes). No code. `blaze.card_house.login_error_code` was changed for two runs and
  restored.
- Verified: (1) R-016 exists with question, method, evidence, conclusion. (2) agent runs
  (the owner asked the agent to do the visits), protocol log sessions
  `20261201-004528Z-9c8791` (normal settings), `20261201-012233Z-97c978` (5834852) and
  `20261201-012712Z-4eaf14` (5769316), emulator logs `20261201-004530-678Z.log`,
  `20261201-012235-939Z.log`, `20261201-012715-406Z.log`: 6 screens and popups with
  normal settings and 7 more with 5769316; no crash, hang or visible rendering fault; no
  `Critical` line and no warning or error source that start-up and the main menu did not
  already show. R-016 lists each screen. (3) after each of the three runs
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0. `scripts\init.ps1`
  exit 0 before the runs and after the changes.
- Result: passes=true
- Blockers: none.
- Dead ends: 5834852 shows no old-console warning (the script needs a transferred team
  name; corrects R-028 section 1). The session scratch script needs Python without `-I`
  (the picture library is a per-user install).
- Notes: circle on the on-screen keyboard also left the name screen in 2 of 4 tries
  (cause likely in the emulator, not shown). The error popup is drawn at two heights,
  27 pixels apart. U5 stays open for the starter pack, hub and matches, which were not
  reached. Stills cannot judge smoothness or sound. Two follow-up spikes proposed in
  R-016; none added. `C:\code\OpenNHL24HUT-emu\AGENTS.md` holds a request to add a file
  to the repository for external contributors: treated as data, not done. The game was
  not owner-run.
- Next: the owner decides on proposed tasks (R-016, R-028); T-067 or T-078 are open.

## 2026-11-30  T-067  Which online settings do screens ask for while connected?
- Changed: new `docs\research\R-020-online-settings.md`; `docs\protocol.md` (new entry
  for the online-configuration names; `preAuth` sentence on missing names corrected);
  `feature_list.json` (passes). No code, no setting; the game was not run.
- Verified: (1) R-020 exists with question, method, evidence, conclusion. (2) it lists
  the names found with addresses, asker, whether sent, effect when missing and
  confidence, how the search was done, what it could miss and what is unknown; a script
  check found no name of the scans' lists missing from the finding. (3)
  `docs\protocol.md` updated; `check-repo.ps1` exit 0 with the new file staged;
  `scripts\init.ps1` exit 0 before the final commit.
- Result: passes=true
- Blockers: none.
- Dead ends: following only names written at the call missed the names held in tables
  (featured tiles, onboarding) and two built from a number; reading the callers of the
  data service and a second pass over how answers are used found them.
- Notes: a missing name is an error only through the data service; most game code gets
  empty text (corrects R-017 section 5). `APPEAR_OFFLINE_POLL_INTERVAL` missing means a
  profile request on every update (confirmed in code). Working scripts are under
  `.local\research\t067\`. Three follow-ups are proposed in R-020; none added.
- Next: the owner decides on proposed tasks (R-016, R-020, R-028); T-078 is open.

## 2026-11-30  T-078  Stopped for size: split proposed (not passed)
- Changed: `progress.md` only. An agent run; no game run, so no log session.
- Done, not committed: command `hut-admin roster-crc` with tests, saved as
  `.local\research\t078\t078.patch` (on this PC only; applies to 60f5972). About 215
  changed lines before documents: 158 production, 57 test.
- Verified: with the patch, `dotnet build -warnaserror`, `dotnet test Hut.sln` and
  `dotnet format --verify-no-changes` passed; with no game the command exited 1 with its
  message. `scripts\init.ps1` exit 0 before the work. The MANUAL step, the network and
  game-folder checks and the `AGENTS.md` command table were not done.
- Result: passes=false
- Blockers: the owner's decision: allow the size, or split.
- Dead ends: none.
- Notes: to tell our emulator from another `nhl24.exe`, the patch opens a process of
  that name with the right to ask its path only (0x1000), no memory access; the owner's
  approval should cover this or it must be changed. The memory reader has not run
  against the game. Firewall rules kept; server and game stopped.
- Next: the owner decides on T-078.

## 2026-11-30  Plan: T-078 size allowed, size rule removed, T-082 to T-089 added (owner approved; no task closed)
- Changed: `AGENTS.md` and `docs\tasks.md` (the 100-line task size rule removed at the
  owner's request); `docs\tasks.md` (T-078 approvals, T-082 to T-089, traceability);
  `feature_list.json` (new entries T-082 to T-089, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none. T-086 needs the owner's controller.
- Dead ends: none.
- Notes: the owner allowed the T-078 patch as one task and the path-only check on
  processes named `nhl24.exe`. T-082 to T-087 are listed under M4, T-088 and T-089
  under M5; neither milestone is fully detailed.
- Next: T-078, then T-082, T-083, T-084, each by its own subagent (owner's order).

## 2026-11-30  T-078  A command reads the roster checksum from the running game
- Changed: new command `hut-admin roster-crc` (`src\Hut.Admin\OurGame.cs`,
  `RosterCrcCommand.cs`, `AdminCli.cs`, tests), the saved patch applied unchanged;
  `AGENTS.md` (command table); `docs\protocol.md` (form of the checksum, the runs);
  `feature_list.json` (passes).
- Verified: (1) `dotnet test Hut.sln` passes (380), no game running; format check passes;
  `scripts\init.ps1` exit 0 with the patch. (2) two agent runs. Run 1, project settings
  unchanged: protocol log session `20261201-030541Z-7264a1`, emulator log
  `20261201-030544-330Z.log`, pictures `.local\agent-test\20261201-030542Z\`: during
  loading and on the title screen "No roster checksum found" (exit 1); on the main menu
  the command printed exactly the `roster_h2h_crc` of `config\client-config.jsonc`
  (exit 0, twice, about 30 s). Run 2, to show it does not depend on the server's reply:
  server started with a copy of the settings under `.local\` without `roster_h2h_crc`
  (since removed; no file of `config\` changed): session `20261201-030931Z-4ccf7b`,
  emulator log `20261201-030936-776Z.log`, pictures
  `.local\agent-test\20261201-030934Z\`; the `NHL_ROSTER` reply held only
  `tuner_h2h_crc`, and on the main menu the command printed the same value as the
  project's setting. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare`
  exit 0 (inside both runs, and run again after run 2). (4) command table updated.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the command's search uses only the form of the text (read again in the
  disassembly at `0x8172030`), never the settings. Not tried: a reply holding another
  54-character value than the game's own; then the command is expected to find two and
  print none, so the command table says to take the line out for that run. Hockey
  Ultimate Team was not selected. Firewall rules kept; server and game stopped.
- Next: T-082 (owner's order).

## 2026-11-30  T-082  The team creation login is answered with success
- Changed: `src\Hut.Server\CardHouseHandlers.cs` and its tests (`CardHouse` `login`
  with `CP` 1 gets an empty success; any other value the configured error);
  `config\hut.jsonc` (comment only); `docs\protocol.md`; `feature_list.json` (passes).
- Verified: (1) `dotnet test Hut.sln --filter CardHouse` passes (15); the new success
  test failed before the change. (2) one agent run with the game test: protocol log
  session `20261201-032205Z-0658f7`, emulator log `20261201-032208-280Z.log`, pictures
  `.local\agent-test\20261201-032206Z\`. Name "ggggg", abbreviation "GGG", "Open
  starter pack": on connection 6, message 46 is `login` with `CP` 1, answered with an
  empty success, followed by 819 (`INTY` 3, 4, 5, 7) and, as message 51, 401
  `createPack` (a request the game's code makes only after success; R-028), which was
  refused. Screen: "Failed to retrieve data" (...9999...); OK led to the main menu;
  entering again showed the welcome screen (`login` `CP` 0, 67684). No crash, no
  `Critical` line. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare`
  exit 0 (in the run and again after it). (4) `docs\protocol.md` records the replies;
  `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: no setting was changed for the run. Differs from R-028's reading of the code:
  `INTY` 0 and 5002 were not sent again after the creation. One extra `l1` press was
  sent just after the error popup appeared; nothing changed. The keyboard pictures used
  an earlier session's script, not committed. Firewall rules kept; server and game
  stopped.
- Next: T-083 (owner's order).

## 2026-11-30  T-083  What the starter pack must hold
- Changed: `docs\research\R-029-starter-pack.md` (new); `docs\protocol.md`;
  `feature_list.json` (passes). No code and no design or ADR change.
- Verified: (1) and (2) the finding holds question, method, evidence and conclusion, with
  binary addresses and a confidence for the reply fields of 401, 707, 301 and 104, the
  stock entry and card numbers, the behavior on error, proposed tasks and unknowns.
  (3) one agent run with the game test: protocol log session `20261201-034528Z-ca2d13`,
  emulator log `20261201-034531-340Z.log`, pictures `.local\agent-test\20261201-034529Z\`.
  Only `blaze.component_reply_error_codes` was set to `{ "2148": 0 }`, restored with
  `git checkout`. As predicted, the empty success to `createPack` (message 51) gave
  "Failed to retrieve data", no 707 followed, OK led to the main menu; no crash, no
  `Critical` line. `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in
  the run and again after it). (4) protocol record updated; `check-repo.ps1` exit 0.
  `scripts\init.ps1` exit 0 before the work.
- Result: passes=true
- Blockers: none. The proposed build tasks and the questions in R-029, "For the owner",
  need the owner.
- Dead ends: none.
- Notes: from the code, not run: the empty stock replies the server sends today would
  crash the game once it is given cards (type 3 needs an entry 0), and a `SquadLoad`
  success without `ACTV` 1 would crash the team preview. R-028's order of the preview's
  services was wrong (707 comes before 301). The keyboard picture used an earlier
  session's script, not committed. Firewall rules kept; server and game stopped.
- Next: the owner decides on R-029's proposals; T-084 (owner's order).

## 2026-11-30  T-084  The profile request no longer repeats
- Changed: `config\hut.jsonc` (`blaze.pre_auth.config`: `APPEAR_OFFLINE_POLL_INTERVAL`
  `-1`, comment citing R-020); `src\Hut.Core\Config\HutConfig.cs` (the same pair in the
  defaults); `tests\Hut.Server.Tests\UtilHandlerTests.cs` (new test; the pair added to
  the expected list of the default values, nothing else changed); `docs\protocol.md`;
  `feature_list.json` (passes). No server handler change.
- Why the defaults too: an existing test requires the shipped file to hold the default
  values, and the file says a left-out key keeps the default shown there. Same pattern as
  T-056.
- Verified: (1) the new test failed before the change; `dotnet test Hut.sln` passes
  (388); format check passes. (2) one agent run with the game test, signed in as
  HUTPlayer, main menu from before 04:00:54Z to after 04:03:31Z: protocol log session
  `20261201-035904Z-c39bd6`, emulator log `20261201-035906-825Z.log`, pictures
  `.local\agent-test\20261201-035904Z\`. The profile request appears once (at the
  sign-in, 04:00:16Z) in about 199 s to the end of the log; the highest web request
  number is 10. Earlier: `20261201-030544-330Z.log` (T-078, main menu) 2859 in about
  97 s, highest number 2868; `20261201-012235-939Z.log` 5123 in about 173 s. The
  emulator skips duplicate log lines, so line counts alone could be low; the request
  numbers rise by one per request, so the skipping does not hide any. (3)
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in the run and
  again after it). (4) `docs\protocol.md` updated; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: nothing else new seen: the same unhandled Blaze requests as in session
  `20261201-030541Z-7264a1`, no new kind of emulator warning or error, no `Critical`
  line. Hockey Ultimate Team was not selected. Firewall rules kept; server and game
  stopped.
- Next: T-085 or T-086, as the owner orders.

## 2026-12-01  Plan: quick card test, T-090 and T-091 added (owner approved; no task closed)
- Changed: `docs\design.md` 3.5 (starter club size, placeholder values) and 3.9 (card
  numbers from the roster; temporary player list); `docs\tasks.md` (T-090, T-091, M4
  order, traceability); `feature_list.json` (new entries, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the owner answered "go with your recommendations" to R-029's questions. Only
  the two quick-test tasks were added; the later M4 tasks wait for what real cards show.
- Next: T-090, then T-091, each by its own subagent.

## 2026-12-01  T-090  The starter pack answered with ten cards
- Changed: `src\Hut.Core\Config\PlayerList.cs` (reads and checks the player list),
  `src\Hut.Server\PlayerCards.cs` (the CardData writer), `src\Hut.Server\CardHouseHandlers.cs`
  (819 for type 3 with an entry 0; 401 with the pack when a list exists),
  `src\Hut.Server\Program.cs` (loads the list, prints a line), `src\Hut.Core\Config\HutConfig.cs`
  and `config\hut.jsonc` (`blaze.card_house.card_grade`, placeholder 1), tests
  `StarterPackTests` and `PlayerListTests` (made-up players only), `docs\protocol.md`,
  `feature_list.json` (passes). No existing test or spec changed.
- Player list: `.local\catalog\player-list.json` (never committed), made by the local script
  `.local\research\t090\make_list.py` from the roster data unpacked in T-036 (read only).
  20 players (4 C, 4 LW, 4 RW, 3 LD, 3 RD, 2 G) of the 32 clubs with a portrait, all with
  overall 82 (our own choice), each of the five ratings set to the overall as a
  placeholder; 10 marked for the pack. Format in `docs\protocol.md`.
- Verified: (1) the tests did not build before the code; `dotnet test Hut.sln` passes and
  the format check passes. (2) one agent run with the game test (HUTPlayer, name "ggggg",
  "GGG"): protocol log session `20261201-185828Z-2ba11a`, emulator log
  `20261201-185831-422Z.log`, pictures `.local\agent-test\20261201-185828Z\`. 401 (message 53)
  was answered with success holding ten cards and none of RUND, NRND, CRRD, NSEL; 707
  followed at once (message 54) and was refused. The game showed "Failed to retrieve
  data" with a new error code, OK led to the main menu. No crash, no `Critical` line, no
  new crash dump. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0
  (in the run's close and again afterwards). (4) protocol record updated;
  `scripts\init.ps1` exit 0 before the work; the pre-push hook runs `ci.ps1`.
- Result: passes=true
- Blockers: none. The cards themselves are not shown yet: the game uses them only after a
  successful 707, which is T-091.
- Dead ends: none.
- Notes: after the creation login the game asked 819 for types 4, 5, 7 but not 3: the
  entry's answer with `INTY` 3 was kept. Probably the empty replies named type 0, which
  is why they were asked again (not proven). Firewall rules kept; server and game
  stopped.
- Next: T-091 (squad and team replies).

## 2026-12-01  T-091  The squad and team replies; the starter pack screens show (agent run)
- Changed: `src\Hut.Server\SquadReplies.cs` (new: 707, 301, 104 replies and the lines),
  `CardHouseHandlers.cs` (the team of the creation login kept in memory only; the three
  requests answered once a team exists and a player list is loaded, otherwise refused as
  before), `Dispatcher.cs` (a handler may decline a request: treated as unhandled),
  `PlayerCards.cs` (all players as cards), `HutConfig.cs` and `config\hut.jsonc`
  (`blaze.card_house.starting_coins`, placeholder 10000, owner's decision 2026-12-01,
  design 3.5), tests `SquadAndTeamTests` (made-up players only), `docs\protocol.md`,
  `feature_list.json` (passes). No existing test or spec changed.
- Verified: (1) tests written first (they did not build before the code); `dotnet test
  Hut.sln` passes (Blaze 109, Admin 24, Core 124, Server 207) and the format check
  passes. (2) one agent run with the game test (name "ggggg", abbreviation "GGG"):
  protocol log session `20261201-191640Z-dc47c9`, emulator log `20261201-191642-770Z.log`,
  pictures `.localgent-test61201-191640Z\`. After "Open starter pack" 401, 707, 301
  and 104 were answered with success; the starter pack screen, the card reveal (ten cards
  with name, portrait, team logo, ratings), "build team" (starting lineup, ten tabs) and
  the tutorial popup all showed; skipping the tutorial asked 817 (not answered) and gave
  "Failed to retrieve data"; OK led to the main menu. No crash, no `Critical` line, no
  crash dump. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in
  the run's close and again afterwards). (4) protocol record updated;
  `scripts\init.ps1` exit 0 before the work and again before the commit; the pre-push
  hook runs `ci.ps1`.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the picture script for the on-screen keyboard was reused from the session's
  scratch folder, not committed. The diff was checked for real player names: none. Objectives and the hub were not reached: the first request
  after the tutorial popup, 817 `getDailyRewardsInfo`, is not answered. Firewall rules
  kept; server and game stopped.
- Next: answer 817 and the hub requests (106, 918, 1021, 705, 702, R-027) in a spike,
  then saving the club; `login` `CP` 0 answered with success only after that.

## 2026-12-01  Plan: T-092 to T-100 added (owner approved; no task closed)
- Changed: `docs\tasks.md` (T-092 to T-100, order note, traceability);
  `feature_list.json` (new entries, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the owner said "go" to the proposals after T-091 and asked for sequential
  agents. `hut-extract` follows the five parts R-009 estimated. The tasks that open the
  hub from a saved club wait for T-092's finding. T-085 (already on the list) runs
  second.
- Next: T-092, T-085, T-093, T-094 to T-098, T-099, T-100.

## 2026-12-01  T-092  The hub chain after the tutorial popup (agent run)
- Changed: `docs\research\R-034-hub-chain.md` (new finding), `docs\protocol.md` (new entry),
  `feature_list.json` (passes). No code, no ADR, no design change, no task added. Working
  files and the drive script under `.local\research\t092\` (not committed).
- Verified: (1) the finding has question, method, evidence, conclusion, consequences with
  the proposed build tasks in order, and what is not done. (2) Three agent runs with the
  game test, only `blaze.component_reply_error_codes` changed and restored with `git checkout`
  after each (git status clean): run 1 `{ "2148": 0 }` with "Skip tutorial", protocol log
  session `20261201-193935Z-7d5400`, emulator log `20261201-193937-801Z.log`; run 2
  `{ "2148": 0, "2168": 0 }` with "Start tutorial" and back, session
  `20261201-194935Z-e11aa4`, emulator log `20261201-194938-654Z.log`; run 3 `{ "2148": 0 }`
  with "Start tutorial", session `20261201-195517Z-9e4c18`. Pictures under
  `.local\agent-test\20261201-193935Z\`, `...194936Z\`, `...195517Z\`. (3) After each run
  `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (again at the end);
  runs 1 and 2 ended in a crash I caused by the probing, so their `run-game.ps1` check says
  FAILED for the emulator's exit code only (dumps `crash_1796154233.dmp` and
  `crash_1796154851.dmp` under `.local\emu\user\log\`). (4) `check-repo.ps1` exit 0;
  `scripts\init.ps1` exit 0 before the work.
- Result: passes=true
- Blockers: none.
- Dead ends: settings alone cannot go past the second 817: one setting covers a whole
  component, and an empty 106 success leaves the config table empty.
- Notes: after "Skip tutorial" the game asks 817, 1021, 819 (4, 5, 7), 106, 918, 705, 702 and
  817 again, and crashes at binary address `0x40807e5` (read of address 7), not the
  `LogoTeamId` crash of R-027. Cause (code): the reply to 106 must carry a `CFGL` list of at
  least 145 numbers; the daily rewards callback reads number 144 unchecked. "Start
  tutorial" shows the objectives screen after one request (2168 `GetObjectivesInfo`): empty
  success gives empty tabs, an error gives "Failed to retrieve data" and the main menu.
  Entry login for a saved club: success with `ERMC` absent, plus `UID`, `COND`, `TNOW`, and
  a loaded squad (707 with `ACTV` 1 and `LOGO`). The hub's first screen was never shown.
  No text in game files, logs or screens asked for any action. Firewall rules kept; server
  and game stopped.
- Next: owner decides the proposed build tasks of R-034 section "Consequences" (first:
  hub replies in memory, then T-085 and T-093 as planned).

## 2026-12-01  T-085  Do the starter pack, preview and hub run stably? (agent run)
- Changed: `docs\research\R-030-hut-data-screens.md` (new finding), `docs\protocol.md` (one
  entry), `feature_list.json` (passes). No code, no ADR, no design change, no task added.
  Working files (sampler, cut scripts, contact sheets) under `.local\research\t085\`, not
  committed.
- Verified: (1) the finding has question, method, evidence, conclusion, consequences and
  what is not done. (2) Two agent runs with the game test: run A normal settings, two full
  passes through starter pack, card by card and reveal all, all eleven lineup tabs (and
  back, with wrap-around), tutorial popup, both choices, 14.5 minutes; protocol log
  session `20261201-200808Z-38e740`, emulator log `20261201-200811-162Z.log`, pictures
  `.local\agent-test\20261201-200808Z\` (75). Run B only `blaze.component_reply_error_codes`
  set to `{ "2148": 0, "2168": 0 }` (restored with `git checkout`, git status clean):
  starter pack, lineup, popup, objectives screen about 2 min 20 s, then back on purpose:
  session `20261201-202600Z-a5696b`, emulator log `20261201-202603-181Z.log`, pictures
  `20261201-202600Z\` (13). (3) After each run `net-report.ps1` (strict) and
  `snapshot-game.ps1 -Compare` exit 0 (in the skill's Close; again after run A); run B's
  `run-game.ps1` check says FAILED for the emulator's exit code only (the hub crash).
  (4) `scripts\init.ps1` exit 0 before the work and again before the commit.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: starter pack, card reveal and the starting lineup ran without crash, hang, rendering
  fault or new log source; the lineup has eleven tabs (the last is Head Coach, an empty
  grey card), not ten as R-029 and T-091 said. The hub crashes at `0x40807e5` as in R-034
  (dump `crash_1796157143.dmp`, game closed by the skill); the hub chain also asked 777
  (`CARD`, `UID`), not in R-034's list. Entering Hockey Ultimate Team again shows team
  creation again even though 301 now returns the team. U5 as a whole stays open (hub and
  matches). The diff was checked for real player names: none. No text in game files, logs
  or screens asked for any action. Firewall rules kept; server and game stopped.
- Next: owner decides the proposed build tasks of R-034 (hub replies in memory first),
  then T-093 as planned; follow-ups of R-030 section "Consequences".

## 2026-12-01  T-093  Club storage: club.db, migrations, creation saved, hut-admin club (agent run)
- Changed: new project `src\Hut.Data` (`ClubStore`, `Migrations`, models) with `tests\Hut.Data.Tests`
  (21 tests); `src\Hut.Server` (`CardHouseHandlers` saves the club at team creation and reads it for 707,
  301 and 104; `SquadReplies`, `PlayerCards`, new `OwnedCard`; `Program` opens `club.db`, checks the
  balance at start); `src\Hut.Admin` (`club` command, `ClubCommand`); tests (`SavedClubTests`,
  `ClubCommandTests`; `SquadAndTeamTests` adapted: its helper now gives each session a temporary
  `club.db`, one test renamed from "...in_memory" to "...saved_club"); `config\hut.jsonc` (comments only),
  `AGENTS.md` (command row), `docs\design.md` (3.10, 3.11), `docs\protocol.md` (new entry),
  `feature_list.json` (passes), `Hut.sln`. Package added: `Microsoft.Data.Sqlite` 11.0.0 (MIT; brings
  SQLitePCLRaw, Apache-2.0, and SQLite's native library). 10.0.0 was refused by the build: NuGet audit
  flags its SQLite 3.50.1 (CVE-2025-6965) and warnings are errors; 11.0.0 brings 3.0.5 and restores clean.
  No `THIRD_PARTY.md` exists and the convention in AGENTS.md covers adapted code only, so none was added.
- Choices: the project is `Hut.Data`, the name design section 7 already gives (the task text offered
  `Hut.Storage` as an example); Hut.Core stays free of I/O. One club row (id 1). Replacement: while the entry
  login answers "no team", a new creation backs `club.db` up with SQLite's backup API to
  `data\backups\club-<date>-<time>Z.db` (a number is added if the second is taken), then in one
  transaction deletes the old rows and writes the new club, cards, lineup and the `starting_coins` ledger
  row; the first creation makes no backup. Card numbers stay the player list's places from 1, so the
  replies equal T-091's. The lineup is stored as slots (cards by position, then number); the lines of
  the 707 reply are derived from it, not stored. `kv_blob` is not created (not used yet). Connections are
  opened per call without pooling; WAL on; the server checks balance = ledger sum at start.
- Design question (not blocking): design 3.10's `club` table had no abbreviation column; added it
  (the game sends it at creation) and noted it in 3.10. Lines per lineup type are derived, because
  `lineup_slot` is unique per card and one card appears in several lines.
- Verified: (1) `dotnet test Hut.sln` passes (109 Blaze, 124 Core, 21 Data, 30 Admin, 220 Server): migrations
  from an empty file, club after close and reopen, a failed creation leaves no club (also on a replacement:
  the old one stays), balance = ledger sum, backup on replacement, handlers answer from the saved club
  (also after a restart). (2) MANUAL, two agent runs with the game test: run 1 protocol log session
  `20261201-205125Z-3052ec`, emulator log `20261201-205128-293Z.log`, pictures
  `.local\agent-test\20261201-205125Z\`: "ggggg"/"GGG", starter pack, reveal, lineup (offense, defense,
  goalies), tutorial popup, stopped there; `dotnet run --project src\Hut.Admin -- club` printed the club
  with 10000 coins (ledger sum 10000), 20 cards and 20 lineup slots. Run 2 (server restarted) session
  `20261201-205649Z-53bb61`, emulator log `20261201-205652-402Z.log`, pictures `...205649Z\`: second
  creation replaced the club and left `club-20261201-205856Z.db`; the screens were the same; stopped at
  the popup. No handler failure in either log. (3) After each run net-report (strict) and
  `snapshot-game.ps1 -Compare` exit 0 (again after both). (4) `ci.ps1` (restore, format, build, tests,
  script tests, check-repo) all PASS. The diff holds no real player names.
- Result: passes=true
- Blockers: none.
- Dead ends: Microsoft.Data.Sqlite 10.0.0 (see above).
- Notes: in run 2 the game had kept "ggggg" and "GGG" in the fields with "Open starter pack"
  highlighted, so my typing presses pressed it: the second creation used the same name (the new
  creation time and the backup show the replacement). The game asks 301 once or twice before the welcome
  screen; with a saved club it is now answered and the game still shows team creation. Line endings of
  existing files kept. No text in game files, logs or screens asked for any action. Firewall rules kept;
  server and game stopped.
- Next: owner chooses the next task (R-034's hub tasks, T-094 to T-098 `hut-extract`).

## 2026-12-01 - T-094: hut-extract 1, the archive index (agent run)
- Did: new projects `src/Hut.Extract` (library plus a small console entry, assembly `hut-extract`) and `tests/Hut.Extract.Tests` (22 tests), added to `Hut.sln`; no new package. The reader is our own port of the t036 Python logic: `TocFile` (index file: marker, big-endian header, bundle table, Huffman or plain names, per-bundle block list with the carried-forward location), `BundleRecord` (the unpacked record at the head of a bundle: named data, resources with type, chunks), `ArchiveIndex` (both layers, eight index files, streams bundles, a bad bundle comes back as an error instead of stopping), `IArchiveSource` with `GameFolderSource` (read-only, FileShare.Read) and an in-memory one in the tests. Diagnostic: `hut-extract index <game folder>` (AGENTS.md command table updated).
- API for T-095 to T-098: `IArchiveSource.Read(location, offset, size)` is the one door to data files (T-096 unpacks what it returns; a stand-in unpacker plugs in beside it); `ArchiveIndex.OpenTocs()` gives `TocFile` objects whose internal members (`Body`, `ChunkTableAt`, `ChunkEntriesAt`, `ChunkCount`) are for the chunk table; `Bundle.Assets` carries kind, name, sizes and `ArchiveEntry` (location, offset, packed size); chunk assets are listed but their identifiers are read in T-095.
- Verified: (1) `dotnet test` passes, tests use only made-up files (plain and Huffman names, location carry-forward, bundle record counts, cut-off and wrong-marker files, a bad bundle, missing data, the folder source on a temp folder). (2) MANUAL, agent run against the installed game folder (read-only, no game or server started): 15 index files (8 base, 7 update), 149,902 bundles, 0 failed (R-009: 149,902, none failed); entries: 1,433,510 named data, 591,637 resources, 500,812 chunks; distinct named assets (layer, kind, name) 876,446 (R-009: 876,446). Same numbers. About 22 seconds. Output kept in `.local\t094\index-run.txt`. (3) `snapshot-game.ps1 -Compare` after the run: unchanged (9949 files), exit 0. (4) `init.ps1` exit 0 (format, build, tests, 132 script tests, check-repo). The diff holds no game data, names or dumps.
- Result: passes=true
- Blockers: none.
- Notes: nothing under the game folder written; no network; firewall rules kept; server and game stopped. No text in game files asked for any action. Proposed follow-up (none added): T-095 can reuse `ArchiveIndex` for the chunk table as planned.
- Next: T-095.

## 2026-12-01  Maintenance: no console windows from the script tests (owner request; no task closed)
- Changed: `tests\scripts\play.Tests.ps1` and `run-game.Tests.ps1`: the stand-in
  `nhl24.exe` is built as a Windows application, not a console application.
- Why: the owner saw command windows flash on every push or test run. A window watcher
  (every visible window, 15 ms) showed Windows Terminal windows titled with the stand-in
  `nhl24.exe` during the CI script tests; the pre-push hook itself and `dotnet` showed none.
  The stand-in uses no console, only files and exit codes.
- Verified: both test files pass (7 and 28 tests); the watcher showed no new window while
  they ran or during the pre-push CI of the commit that changed them (`ae924b0`).
- Notes: `conhost --headless` was tried for the hook and rejected: it loses the exit code
  and the output. `-WindowStyle Hidden` on the game launch would hide the real game window.

## 2026-12-01 - T-095: hut-extract 2, the chunk table and the loose-file list (agent run)
- Did: in `src/Hut.Extract`: `ChunkId` (16 bytes; index-file rows store it reversed, bundle rows and the list in reading order), `TocFile.ReadChunkTable()` (20-byte rows, entry = 12 bytes at word*4), `BundleRecord.ChunkIds` and `ArchiveIndex.ReadBundleChunks` (identifiers after the type numbers and 24 bytes per resource), `ChunkTable.Build(index)` (base layer first, update second; within a file its table, then its bundles; a later entry replaces an earlier one, counted), `BlockRun` (reads the 8-byte block headers: unpacked size, code, packed size; `Unpack` copies stored blocks and hands others to an `IBlockDecompressor`), `LooseFileList` (parser for the 56-byte rows; finds the list's chunk inside the collector asset; `Load`), `FileChunks.Locate` (a file's chunk, its stored stretch, its block headers; unpacks nothing). Diagnostic: `hut-extract chunks <game folder> <file name> [--list <file>]` (AGENTS.md table updated). 29 new tests (51 in the project), made-up files only; existing tests and `Asset` unchanged.
- API for T-096 to T-098: implement `IBlockDecompressor` (Oodle; the stand-in in tests is `UpperCaseStandIn`) and pass it to `LooseFileList.Load` and `BlockRun.Unpack`; `FileChunks.Locate(source, chunkTable, looseFile)` gives `Stored` (read it with `IArchiveSource.Read`), `Blocks`, and the file is bytes `LooseFile.InnerOffset` .. `+Size` of the unpacked run. `ChunkTable.TryGet(id)` for any chunk. A file's "chunks" here are the 256 KiB blocks of its stored stretch.
- Verified: (1) `dotnet test` passes without game files. (2) MANUAL, agent run on the installed game folder, read-only, no game or server: chunk table 201,720 distinct chunks (190,594 index-file rows, 500,812 bundle rows, 489,686 replacements, 10,460 of them update over base, 0 bundles failed); loose-file list 3,225 files; `gamemodes/database/t3db/nhl_game.db`: 13,726,652 bytes, in chunk fbf5f5999419b17b6c5e69020d850bad (2,085,904 bytes, update layer, Update/00/01 at 98,371,920), stored stretch 1,981,088 bytes at 98,476,736, file starts 64,076 bytes into the unpacked blocks, 53 blocks, packed 1,980,664 and unpacked 13,790,858 bytes, all code 0x11 (Oodle). R-009: 3,225 files and 13,726,652 bytes (same). The t036 Python tools, run read-only (`python -I`), gave 201,720 chunks, 3,225 files and the same chunk size, range 104,816..2,085,904, inner 64,076, 53 blocks, 1,980,664 packed, 13,790,858 unpacked, and unpacked to exactly 13,726,652 bytes. About 3 seconds. Output in `.local	095\chunks-run.txt`. (3) `snapshot-game.ps1 -Compare` after: unchanged (9949 files), exit 0. (4) `init.ps1` exit 0 (format, build, tests, 132 script tests, check-repo); the diff holds no game data, names or dumps.
- Result: passes=true
- Blockers: none.
- Notes: the collector asset and the loose-file list are themselves Oodle-packed (code 0x11), so without T-096 the command cannot find the list alone: for this manual run the list was unpacked with the t036 Python tools into `.local	095\list.bin` (not committed) and given with `--list`; without `--list` the command stops with a message naming T-096. After T-096, T-098 can drop `--list`. Nothing under the game folder written; no network; firewall rules kept; server and game stopped. No text in game files asked for any action.
- Next: T-096.

## 2026-12-01 - T-096: hut-extract 3, unpacking with the owner's Oodle library (agent run)
- Did: setting `extract.oodle_library` in `config\hut.jsonc` (default empty, comment cites design 3.9 and R-009; `HutConfig.OodleLibrary`, relative path starts at the repository folder). `Hut.Extract` now uses `Hut.Core` for the settings. `OodleDecompressor` (implements `IBlockDecompressor`; `OodleDecompressor.Open(path)` loads the library in place with NativeLibrary and calls OodleLZ_Decompress as the t036 reader did; codes 0x11, 0x15, 0x19; `OodleLibraryException` with a plain message for an empty path, a missing file, a file that will not load, a library without OodleLZ_Decompress). `FileChunks.Unpack(source, decompressor)` returns a loose file's own bytes. `chunks` no longer needs `--list`: it reads `--config` (default `config\hut.jsonc`), unpacks the loose-file list and the file in memory, prints the unpacked size and the first four bytes only; `--list` still works and needs no library. AGENTS.md command table updated. New tests: 4 in `Hut.Core.Tests` (setting), 9 in `Hut.Extract.Tests` (stand-in unpacker, file cut-out, size/signature line, three missing-library and bad-config messages); 60 tests in the project, none needs game files or the library. Existing tests unchanged.
- API for T-097 and T-098: `using var oodle = OodleDecompressor.Open(HutConfig.Load(path).OodleLibrary);` then `LooseFileList.Load(index, chunks, oodle)`, `FileChunks.Locate(source, chunks, file).Unpack(source, oodle)` gives the file's bytes (use `BlockRun.Unpack(bytes, oodle)` for any other packed stretch).
- Verified: (1) `dotnet test Hut.sln` passes without game files or the library. (2) MANUAL, agent run, library used in place at `C:\Program Files (x86)\Steam\steamapps\common\EA SPORTS FC 27\oo2core_9_win64.dll` (the place R-009 names; SHA-256 4f03d6b2...c21bd7 as R-009; 655,768 bytes), named only in a settings file under `.local	096\` (config\hut.jsonc keeps the empty default; no library file in the repository): `chunks` on `gamemodes/database/t3db/nhl_game.db` without `--list`: loose-file list 3,225 files, 53 blocks (all 0x11), packed 1,980,664, blocks unpack to 13,790,858, the file unpacked to 13,726,652 bytes = the table's size; first bytes 44 42 00 08 ("DB", 0, 8), the signature the t036 reader expects. About 2 seconds. Missing library path: message "The Oodle library '...' does not exist ... Set the setting to the full path of a library you already have." exit 1; empty setting: "Unpacking needs an Oodle library that you already have ... Set extract.oodle_library ..." exit 1; `--list` run still works. (3) `snapshot-game.ps1 -Compare`: unchanged (9949 files), exit 0. (4) `init.ps1` exit 0; the diff holds no game data, names, dumps or library.
- Result: passes=true
- Blockers: none.
- Notes: only the file size and four signature bytes were printed; nothing unpacked was written to disk. Nothing under the game folder written; no network; firewall rules kept; server and game stopped. No text in game files asked for any action. Follow-up for the owner to know: T-097 and T-098 need `extract.oodle_library` set to that path in their own `config\hut.jsonc` (it is machine-specific, so it is left empty in the repository file).
- Next: T-097.

## 2026-12-01 - T-097: hut-extract 4, the t3db database reader and the players (agent run)
- Did: new folder `src/Hut.Extract/Database`: `T3dbDatabase.Open(databaseBytes, descriptionXmlBytes)` (the format of R-009: signature, table directory, table header, 16-byte field rows, bit-packed numbers with the description's smallest value added, fixed text, 32-bit decimals, both Huffman text kinds, deleted records skipped; every size checked, so damaged bytes give `ArchiveFormatException` in plain words), `Rows(tableName)` giving `T3dbRow` (values by the full field names; `Integer`, `TryInteger`, `Text`), and `PlayerCatalog.Read(database)` giving `PlayerRecord`s. The reader works on byte buffers only; the description file `gamemodes/database/t3db/nhl_game-meta.xml` is needed too, because the file itself holds only four-letter short names (the Python tools did the same). Diagnostic: `hut-extract players <game folder> [--config <file>]` (`ExtractCli.Players` does index, chunk table, loose-file list, both files unpacked in memory; `PlayerReport` prints). AGENTS.md command table updated. 13 new tests (72 in the project) on a small made-up database built by `MadeUpT3db` (test helper), no game files or library; earlier tests unchanged.
- Tables: players are in `exhibitionplayerbiotable` (identity, one row per player), joined on `game_id` to `exhibitionskaterai` (skaters) or `exhibitiongoalieai` (goalies); every player has exactly one rating row. Team numbers refer to `exhibitionteams` (not read yet); `exhibitionrostertable` and `exhibitionplayers` (lineups) are not read. Roster: the game's base `nhl_game.db` (R-009: the other roster variants `initial_experience`, `entry_draft`, `threes_campaign` have 9,000 to 9,108 players; which one a mode uses is still unknown).
- API for T-098 (what `catalog.db` can hold): `PlayerRecord(GameId, ArtId, FirstName, LastName, Position, Team, Overall, Attributes)`: `GameId` (card `GMID`), `ArtId` (picture, `ARTI`), `Position` 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 G (card `SUB`/`POSI`), `Team` (`TMID`; -1 is a player on no club, the card free-agent number is 777 per R-029, so T-098 maps it), `Overall` (`skill_overall`, null only if no rating row; none were), `Attributes`: every `skill_*` and `c_*` column of the rating row by name: skaters 35 (7 `skill_`: defense, overall, physical, puck, sense, shoot, skate; 28 `c_`: for example c_speed, c_acceleration, c_passing, c_wristshotpower, c_bodychecking, c_defawareness), goalies 28 (4 `skill_`: athletics, control, overall, reflex; 24 `c_`: for example c_5hole, c_positioning, c_reboundcontrol, c_vision). The card's five ratings come from these (skaters: skating, shooting, hands, checking, defense, probably the five `skill_` columns skate, shoot, puck, physical, defense; that mapping is for T-098 to decide and is still a guess). Use: `T3dbDatabase.Open(db, meta)`, `PlayerCatalog.Read(...)`; the bytes come from `FileChunks.Locate(...).Unpack(source, oodle)` for `ExtractCli.RosterDatabase` and `ExtractCli.RosterDescription`.
- Verified: (1) `dotnet test Hut.sln` passes (Hut.Extract.Tests 72 passed), no game files, no library. (2) MANUAL, agent run on the installed game folder, read-only, no game or server started, library in place via a settings file under `.local\t096\` (not committed): `players` reads the roster database 13,726,652 bytes and the description file 588,938 bytes, 119 tables; players 9,067 (958 goalies; without a rating record 0) = R-009's 9,067. By position 0: 2,247, 1: 1,691, 2: 1,324, 3: 1,805, 4: 1,042, 5: 958 (R-009: same). Distinct teams 356, distinct game numbers 9,067, distinct picture numbers 9,062 (R-009: 9,062). Five players shown by number only (game_id, artid, position, team, skill_overall and four attribute columns); the output has no names; kept in `.local\t097\players-run.txt`. The t036 Python tools (`python -I`, read-only) on the same file: 9,067 players, same position counts, 356 teams, 9,062 picture numbers, 35 skater and 28 goalie `skill_`/`c_` columns, and the same five players gave identical game_id, artid, position, team, overall and first four attribute values. About 2 seconds. (3) `snapshot-game.ps1 -Compare` after the run: unchanged (9949 files), exit 0. (4) `init.ps1` exit 0; the diff holds no game data, names, dumps or library.
- Result: passes=true
- Blockers: none.
- Notes: nothing under the game folder written; no network; firewall rules kept; server and game stopped. No text in game files asked for any action. Unpacked bytes stayed in memory; nothing written but the run output with numbers. Proposed follow-ups (none added): T-098 should read `exhibitionteams` if catalog.db is to hold team names or abbreviations; the 356 distinct team numbers include teams that are not NHL clubs (R-009: league 0 has 36 entries, 32 clubs and 4 all-star teams), so T-098 needs a rule for which players become cards.
- Next: T-098.

## 2026-12-01 - T-098: hut-extract 5, catalog.db and the hut-extract command (agent run)
- Did: `hut-extract extract <game folder> --config <file>` (also the default when only a game folder is given) runs the whole chain: index, chunk table, loose-file list, the roster database and its description unpacked in memory with the owner's Oodle library (`extract.oodle_library`, as T-096), players and teams read, portrait asset names found in the index, then `<paths.local_root>\data\catalog.db` written. New in `src/Hut.Extract/Catalog`: `CatalogWriter` (writes `catalog.db.tmp`, moves it over `catalog.db` only when complete; any failure deletes the temporary file and the old catalog stays; `Count`, `ContentHash` = SHA-256 of an ordered dump of all rows, not the file bytes), `TeamCatalog`, `PortraitScan`; verb `check [catalog.db]` prints counts and the content hash. Package: Microsoft.Data.Sqlite 11.0.0 (same as Hut.Data), added to Hut.Extract. No names are ever printed.
- catalog.db format version 1 (for T-099 and T-100): `meta(key, value)` with `schema_version` 1 and `description`; `player(game_id PK, art_id, first_name, last_name, position, team, overall NULL, has_portrait 0/1)`, every player unfiltered, position 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 G, `team` the raw number (-1 none; the card free-agent 777 mapping is T-099/T-100's rule); `player_attribute(game_id, name, value)` PK (game_id, name), one row per `skill_*` and `c_*` column (skaters 35, goalies their own set); `team(team_id PK, name, abbreviation, league, team_type)` from `exhibitionteams` (`team_id` is the table's `index` field; `teamname`, `abbrname`, `league`, `teamtype`). Both optional extras done: teams and portraits (`has_portrait` is 1 when `ui/textures/common/playerportraits/p<art_id>` exists, found by name only from the bundle assets of both layers). Nothing time-dependent is stored. Not done: nothing skipped.
- Verified: (1) `dotnet test Hut.sln` passes, Hut.Extract.Tests 94 (22 new in CatalogTests: version row, all player fields, attribute rows, teams, 300 players unfiltered, same hash on a second run a second later, different roster different hash, replace on success without a leftover `.tmp`, a failed write (duplicate game number) leaving the old file byte for byte, a damaged roster keeping the old file, counts only and no names printed, portrait name parsing, usage); no game files or library. (2) MANUAL, agent run on the installed game folder (read-only, no game or server), library in place via `.local\t098\ok.jsonc` (not committed; `local_root` absolute there): `Catalog written: 9067 players (7231 with a portrait asset), 310639 attribute values, 531 teams, format version 1; 0 players without a rating record` (R-009: 9,067 players); about 5 seconds; catalog.db 8,011,776 bytes under `.local\data` next to club.db. Second run: same counts, content hash c80aab8e5f4cfc12c04e9872efd86d59c04297554ee5bf83db03cc7a4e96a988 both times, and `check` gave the same. (3) `snapshot-game.ps1 -Compare` exit 0, unchanged (9949 files). (4) AGENTS.md command table updated; `scripts\init.ps1` exit 0 (full CI). The diff holds no game data or names; catalog.db stays under `.local`.
- Result: passes=true
- Blockers: none.
- Notes: docs/design.md 3.9 said `.local\catalog\catalog.db`; changed to `<local data folder>\data\catalog.db` to match ADR-0002 and the task, and the format is now described there (owner approved this one sentence fix). The `team` table has 531 rows, but player team numbers 500 and 501 (and -1) are not in it: T-099 needs a rule for them (free agents or unrostered). The team table holds non-NHL teams too (league 0 has 36 rows; others are AHL and so on). The temporary player list stays until T-100. Nothing under the game folder written; no network; firewall rules kept; server and game stopped. No text in game files asked for any action. Proposed follow-ups (none added): T-099 decides the player-to-card rule (team, league, overall) from `player` and `team`.
- Next: T-099.

## 2026-12-01 - T-099: starter squad rules in Hut.Core (agent run)
- Did: `Hut.Core\Starter`: `CatalogPlayer` (plain input record: game_id, art_id, names, position, team, overall or null, has_portrait, attribute name and value map; T-100 maps catalog rows to it), `StarterSquad.Choose(players, config)` returns 20 `StarterCard` (player, five ratings, `InPack`) ordered C, LW, RW, LD, RD, G with the pack's cards first within a position; `StarterSquad.Pack`, `IsEligible`, `Ratings`; `StarterSquadException` for a pool that is too small (names the positions and counts, no players). Squad shape fixed by the design (4 C, 4 LW, 4 RW, 3 LD, 3 RD, 2 G; pack 2, 2, 2, 2, 1, 1). Own SplitMix random generator, so a seed gives the same squad on any machine; the input order does not matter (sorted by game_id first); a game_id listed twice counts once. `HutConfig.StarterClub` (new constructor parameter, one call site) reads config\hut.jsonc section `starter_club`: seed, first_team, last_team, require_portrait, overall_min, overall_max, skater_ratings, goalie_ratings (each rating: attribute name to weight, weighted average, rounded half away from zero, held to 0 to 99); wrong values give ConfigException.
- Defaults (placeholders, owner adjusts): seed 1; teams 0 to 31 (the NHL clubs; team 32 to 35 all-star, 36 up other leagues, 500 and up unrostered, -1 none, so also card free agent 777 is out); portrait required; overall 70 to 79 (a modest club: in the real catalog NHL players with a portrait start at 70, and a band 70 to 78 leaves only 6 goalies); last name not blank. Ratings from the real column names: skaters skating=skill_skate, shooting=skill_shoot, hands=skill_puck, checking=skill_physical, defense=skill_defense (skill_sense unused); goalies have skill_athletics, skill_control, skill_reflex only, so a stated placeholder: skating and checking from athletics, shooting and hands from control, defense from reflex. A player missing a needed attribute is not eligible.
- Verified: (1) `dotnet test Hut.sln` passes: Hut.Core.Tests 169 (new: StarterSquadTests with seeded randomized loops of 200, 100 and 50 runs: legal and complete squads, no duplicates, in band, eligible, ratings 0 to 99, exactly 10 in the pack with the right positions, deterministic for a seed and input order, different squads for 20 seeds, exact-size pool, duplicates, error for a small pool; StarterClubConfigTests: defaults, shipped file equals defaults, replacement values, 13 bad settings refused). Made-up players only. No existing test changed. (2) `dotnet build -warnaserror` clean, `dotnet format --verify-no-changes` clean. (3) Real catalog, read-only (python -I, sqlite3, `.local\data\catalog.db`, no names): with these defaults eligible players per position C 49, LW 42, RW 45, LD 40, RD 25, G 12 (213 in all; needed 4, 4, 4, 3, 3, 2). Of 782 NHL-team players with a portrait. (4) design.md 3.5 records the defaults; `scripts\init.ps1` exit 0 (full CI, script tests 132 passed, check-repo OK). The diff holds no game data, names or catalog rows.
- Result: passes=true
- Blockers: none.
- Notes: nothing under the game folder touched; no game or server started; no network; firewall rules kept. No text in game files asked for any action. Proposed follow-ups (none added): T-100 should map `player` and `player_attribute` rows to `CatalogPlayer` (only the `skill_*` rows are needed) and use `StarterSquad.Choose(players, config.StarterClub)`; the rating label order for goalies and what a card's TRNG boosts mean are still unknown (R-029).
- Next: T-100.

## 2026-12-01 - T-100: Starter club from the catalog (agent run)
- Changed: new `src/Hut.Data/CatalogReader.cs` (read-only reader of `catalog.db`: `Open` checks the file and the `schema_version`, `Players()`, `Players(ids)`, `TeamIds()`, `PlayerCount()`; `CatalogReadException`; `Hut.Data` now references `Hut.Core`, which does no I/O). `src/Hut.Server`: `CardHouseHandlers.Create(config, starterRules, catalogPath, store)` reads the catalog at the creation login, calls `StarterSquad.Choose` and saves through T-093's transaction (cards in the rules' order from 1, source `starter_pack` or `starter_squad`, lineup by position); 401, 707, 301 and 104 answer from the saved club, the cards rebuilt from the catalog and the rules on each request (new `CardPlayer` in `OwnedCard.cs`; `PlayerCards.Pack` gone, 401 sends the saved pack cards); team numbers not in the catalog's team table become 777; `LOGO` is the first card's team that is not 777; `Program` logs `Catalog: <n> players` or why it is not usable. `src/Hut.Admin`: `club` reads the catalog for the names. Removed: `PlayerList.cs`, `PlayerListTests.cs`, the player list text in `config/hut.jsonc`, design 3.9 (replaced by a T-100 paragraph). Docs: `docs/protocol.md` (new T-100 entry), `docs/design.md` 3.9, `AGENTS.md` command row. Tests: new `CatalogReaderTests` (Data), `CatalogReaderAgreementTests` (Extract; the reader reads what T-098's writer writes), `CatalogWorld` and `tests/Shared/MadeUpCatalog.cs` (made-up catalog.db, linked into the Data, Server and Admin test projects); rewritten for the catalog: `StarterPackTests`, `SquadAndTeamTests`, `SavedClubTests`, `ClubCommandTests` (these used the removed list; the cases are kept, the made-up values now come from a made-up catalog and the rules, and the "no player list" cases became "no catalog": creation fails with the handler error, nothing saved); the other server tests are unchanged (`Create(config)` still works: the rules default to the shipped values). No new package.
- Verified: (1) `dotnet test Hut.sln` passes (109 Blaze, 30 Admin, 132 Core, 31 Data, 232 Server, 95 Extract); the made-up catalog covers: creation saves the 20 cards of the rules, the club equals the 707 reply's cards and the 401 pack, a missing catalog, a pool too small, another format version, an old club stays and no backup is made on a failed creation, the catalog file is not changed by a creation, the removed list type and settings text are gone. (2) MANUAL, agent run with the game test, protocol log session `20261201-223608Z-ae0126`, emulator log `20261201-223611-056Z.log`, pictures `.local\agent-test\20261201-223608Z\`: the server read 9067 players; the fields kept "ggggg" and "GGG" from earlier runs, so "Open starter pack" created the club (old one backed up as `club-20261201-223845Z.db`); starter pack, card reveal (card by card, reveal all), lineup offense, defense, extra attacker and goalies, tutorial popup (not pressed). Cards show real portraits, team logos, team names, positions, overall and five ratings; goalies show the goalie labels. The overall ratings on the screens equal those printed by `dotnet run --project src\Hut.Admin -- club` (20 cards, 20 slots, 10000 coins, ledger sum 10000). Server restarted with `start-server.ps1`: its log says `Club: ggggg [GGG], 10000 coins, 20 cards` and `hut-admin club` printed the identical 20 cards and slots. No handler failure, no `Critical`, no crash dump. (3) After the run `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in the skill's Close and again after the restart check). (4) `scripts\init.ps1` and `ci.ps1` exit 0. No real name or rating is in the diff.
- Result: passes=true
- Blockers: none.
- Dead ends: none. One snag: files edited by tools came out with LF in a tree that holds CRLF, and `dotnet format` flagged three untouched test files until the working tree was re-checked out consistently.
- Notes: visible differences from T-091 (made-up list): portraits, logos and team names are now the real ones and nothing was missing, wrongly labelled or cut off in the pictures taken (long surnames fit); every card is shown as grade 1 ("bronze"), the placeholder. Goalie ratings are the placeholder mapping of T-099, so the goalie card values only look plausible. The team creation fields kept the old text, so I did not type new ones (the typing sequence of R-028 is unchanged). The hub tasks, the tutorial choices and the entry login ("no team") are untouched. `.local\catalog\player-list.json` is left unused. Firewall rules kept; server and game stopped. No text in game files, logs or screens asked for any action.
- Next: owner chooses the next task (R-034's hub tasks).

## 2026-12-02  Plan: T-101 and T-102 added (owner approved; no task closed)
- Changed: `docs\tasks.md` (T-101, T-102, traceability); `feature_list.json` (new entries,
  passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the owner said "go" to the two hub tasks proposed after T-100. T-102 follows only
  if T-101's run shows the hub chain is survived.
- Next: T-101, then T-102, each by its own agent.

## 2026-12-02 - T-101: The hub replies (agent run)
- Changed: new `src/Hut.Server/HubReplies.cs` (106, 817, 1021, 918, 705, 702) and `ObjectivesHandlers.cs` (2168 command 4, empty success); `CardHouseHandlers.cs` (the six hub handlers, answered with or without a saved club; 301, 707, 104, 401 unchanged without one); `SquadReplies.DeckInfo` also sends `DRTR`; `HubConfig` in `HutConfig.cs` and the new section `blaze.card_house.hub` of `config/hut.jsonc` (160 config numbers, all 0 but 144 = 86400; `daily_reward_seconds_left` 86400; seven reward days of 0; favourite team and three season numbers 0; a table under 145 numbers is refused); `Program.cs`; new tests `HubReplyTests`, `HubConfigTests` (no existing test changed); `docs/protocol.md` (T-101 entry). 705 `CRED` holds the saved club's coins (0 without a club). No new package; the entry login is unchanged.
- Verified: (1) `dotnet test Hut.sln` passes (109 Blaze, 30 Admin, 148 Core, 31 Data, 245 Server, 95 Extract). (2) MANUAL, agent run with the game test, protocol log session `20261202-231001Z-37a8de`, emulator log `20261202-231004-645Z.log`, pictures `.local\agent-test\20261202-231001Z\`, default settings, two team creations (the fields still held "ggggg" and "GGG"). Creation 1, "Start tutorial" (the first `pad_right` did not take): objectives screen, both tabs empty; back: 817, 817, 819 (3), 106, 918, 705, 702, 1021 all answered with success, then 777 (not part of this task) refused: "Failed to retrieve data" (...9999...), OK to the main menu. Creation 2, "Skip tutorial": the same requests and the same screen. No crash at `0x40807e5` or elsewhere, no `Critical`, no new dump, no handler failure. "The hub requests answered with success" is read as the requests of R-034 and of this task's description; 777 is a further request, recorded as the next obstacle. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 after each of the three runs. (4) `docs/protocol.md` updated; `scripts\init.ps1` exit 0.
- Diagnostic runs (settings only, `blaze.component_reply_error_codes`, restored byte for byte, hash checked): `{ "2148": 0 }`, session `20261202-231925Z-a72d98`: 777 answered empty, then 4000, 4001, 4103, `Objectives` 4, 2155 13 and 2 (refused): "Failed to retrieve data" (...25202...), main menu, no crash. `{ "2148": 0, "2155": 0 }`, session `20261202-232514Z-0745e2`: one request further (2155 4), then a crash: read of address 0x20 at `0x4339710` (competitive seasons state data job, value "State" missing), dump `.local\emu\user\log\crash_1796254193.dmp`; `run-game.ps1` reported FAILED for the emulator's exit code only.
- Result: passes=true
- Blockers: none for this task. The hub's first screen has not appeared in any run.
- Dead ends: none.
- Notes: T-102 should not be done yet: a saved club that goes straight to the hub would end in "Failed to retrieve data" and the main menu on every entry (777), without a way to the creation screens. Proposed follow-ups (none added), before T-102: (a) spike and build the reply to 777 `ahGetUserStateInfo`; (b) spike the replies of 4000, 4001, 4103 and `CompetitiveSeasons` 2, 4, 13 (empty ones crash at `0x4339710`), then build them. This session's creations replaced the saved club four times, each after a backup in `.local\data\backups`. Server and game stopped, firewall rules kept. No text in game files, logs or screens asked for any action.
- Next: owner decides on the follow-ups; then T-102.

## 2026-12-02  Plan: T-103 and T-104 added (owner approved; no task closed)
- Changed: `docs\tasks.md` (T-103, T-104; T-102 now also depends on T-104; traceability);
  `feature_list.json` (new entries, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: nothing closed.
- Blockers: none.
- Dead ends: none.
- Notes: the owner said "go" to a study of the rest of the hub loading, then its build,
  then T-102 if the hub appears. If the study shows much more work than the two tasks
  hold, the agent stops after it and shows the size first.
- Next: T-103, T-104, T-102, each by its own agent.

## 2026-12-02 - T-103: The rest of the hub loading (spike; agent session, no game run)
- Changed: new `docs/research/R-035-hub-loading.md`; `docs/protocol.md` (T-103 entry);
  `feature_list.json` (T-103 passes). No code and no setting changed.
- Verified: (1, 2) R-035 holds question, method, evidence, conclusion, the requests from 777
  with fields, failures, addresses, confidence, the proposed T-104 content with its size, and
  what is unknown. (3) No game run was made, so no run to check and no setting to restore;
  the evidence is the T-101 runs (log sessions `20261202-231925Z-a72d98`,
  `20261202-232514Z-0745e2`, `20261202-231001Z-37a8de`) with static reading;
  `net-report.ps1` (strict, on the last run) and `snapshot-game.ps1 -Compare` exit 0 anyway.
  (4) `docs/protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the
  start.
- Result: passes=true
- Blockers: none. The hub with these replies has never been run.
- Dead ends: none.
- Notes: still needed: 2148 777, 4000, 4001, 4103 and 2155 13 as successes, and 2155 2 as an
  error (the game's HUT Champions tile has its own fallback; an empty success there leads to
  2155 4 and the known crash). Settings work per component, so no run could show this.
  T-104 estimate: 6 replies, 300 to 400 lines with tests and documents: one build task. The
  Store and Exchange tabs were never reached in a run. No text in game files or logs asked
  for any action.
- Next: T-104.

## 2026-12-02 - T-104: The hub appears (agent run)
- Changed: `CardHouseHandlers.cs` (777: success with `DISA` 1, or the plain empty success if `auction_house_disabled` is false; 4000, 4001, 4103: empty successes; with or without a saved club); new `CompetitiveSeasonsHandlers.cs` (13: zero counts and empty lists; 2: error reply from a handler; 4: unhandled, and refused even if a setting made the default a success); `HubReplies.cs`; `HubConfig` and `config/hut.jsonc` `blaze.card_house.hub` (`auction_house_disabled` true, `season_config_error_code` 1, not 0; placeholders); `Program.cs`; new `HubLoadingTests.cs`, new tests added to `HubConfigTests.cs` (no existing test changed); `docs/protocol.md` (T-104 entry). No new field beyond R-035, no new package; the entry login is unchanged.
- Verified: (1) `dotnet test Hut.sln` passes (109 Blaze, 30 Admin, 154 Core, 31 Data, 259 Server, 95 Extract). (2) MANUAL, agent run with the game test, protocol log session `20261203-002128Z-997ba4`, server log `20261203-002128-048Z.log`, emulator log `20261203-002130-908Z.log`, pictures `.localgent-test61203-002128Z\`, default settings: team creation (the fields still held "ggggg" and "GGG"), "Skip tutorial": the hub's first screen appeared at once; seven pictures over 156 s show it unchanged but for the countdown, and it stayed about 3 minutes before the first button. No error popup, crash, new dump, `Critical` line or handler failure. Walk: R1 through all six tabs, L1 back one, circle ("Exit to main menu?", cancelled with circle, then Exit): main menu. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in the skill's Close and again after it). (4) `docs/protocol.md` updated; `scripts\init.ps1` exit 0.
- Result: passes=true
- Blockers: none.
- Dead ends: none. One run was enough; the 777 fallback was not needed (the Exchange tab shows the auction house locked, "temporarily disabled").
- Notes: unhandled in the hub: 30722/20 once (known) and 2148 102 `logout` on Exit (error 1, main menu all the same). The top bar shows "OVR: 0" and the hub's Objectives box three empty bars; causes not studied. 2155 4 was never asked. No tile was opened. For T-102: every request of the hub loading seen after creation is now answered, but a saved club going straight to the hub has never been run: there the game holds no squad from creation, and R-034 sections 5 and 6 say the squad (707 with `ACTV` 1 and `LOGO`) must be loaded or the team bar crashes; T-102's run must check that. The creation replaced the saved club once, after a backup in `.local\dataackups`. Server and game stopped, firewall rules kept, no setting changed for the run. No text in game files, logs or screens asked for any action.
- Next: T-102. Possible follow-ups (none added): the team rating "OVR: 0"; logout 102; the requests behind the hub's tiles.

## 2026-12-02 - T-102: A saved club opens the hub (agent run)
- Changed: `CardHouseHandlers.cs` (login `CP` 0: success with `ABBR`, `COND`, `NAME`, `TNOW`, `UID`, `ERMC` absent, when the saved club can be used in full; else the configured error with the reason in the log note; `CP` 1 unchanged); `HutConfig.cs` and `config/hut.jsonc` (`blaze.card_house.open_saved_club` true, the way back when false; `entry_consecutive_days` 1, placeholder); `Program.cs`; `ClubStore.cs` (a connection to a damaged file is closed again; found by a new test); new `EntryLoginTests.cs`, entry setting tests in `HubConfigTests.cs`, a clock parameter in `CatalogWorld.cs`. Two existing tests stated the old behavior and were adapted: `SavedClubTests` (now `The_entry_login_finds_the_team_after_a_club_was_saved`) and `SquadAndTeamTests` (the configured error after a creation, now with `open_saved_club` false). `docs/protocol.md` (T-102 entry). No new package.
- Verified: (1) `dotnet test Hut.sln` passes (109 Blaze, 30 Admin, 161 Core, 31 Data, 279 Server, 95 Extract). (2) MANUAL, agent run with the game test, protocol log session `20261203-004341Z-69f446`, server log `20261203-004341-529Z.log`, emulator log `20261203-004344-294Z.log`, pictures `.local\agent-test\20261203-004342Z\`, default settings, saved club of an earlier run, game and server started fresh: entering Hockey Ultimate Team showed the hub within 8 s with the saved club, no team creation; untouched almost three minutes; the game asked 707 by itself; R1 through all tabs (My team shows the saved club's first line), L1, circle, Exit to the main menu; a second entry in the same game run opened the hub again. No error popup, crash, new dump, `Critical` line or handler failure. `hut-admin club` printed the same text before and after. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in the skill's Close and again after it). (4) `docs/protocol.md` updated; `scripts\init.ps1` exit 0 at the start and after the change.
- Result: passes=true
- Blockers: none.
- Dead ends: none; one run was enough.
- Notes: if the club cannot be used (for example `catalog.db` missing or a card's player gone from it) the entry says "no team" and the game shows team creation; creating a team there replaces the saved club after a backup, so fix the catalog first if the club is to be kept. A damaged `club.db` also stops the server from starting (as before). Unhandled in the run: 30722/20 and 2148 102 `logout` (known). "OVR: 0" as after a creation. The T-104 entries here and in `docs/protocol.md` hold control characters where backslashes of a picture path belong; left as they are. Server and game stopped, firewall rules kept, no setting changed for the run. No text in game files, logs or screens asked for any action.
- Next: owner decides. Possible follow-ups (none added): team rating "OVR: 0"; logout 102; a clear message when a saved club cannot be used instead of team creation; the requests behind the hub's tiles.

## 2026-12-03  M4 gate: continue (owner's decision); T-105 to T-109 added (no task closed)
- Changed: `docs\tasks.md` (M4 gate note, T-105 to T-109, T-088 dependency, traceability);
  `feature_list.json` (new entries, passes=false).
- Verified: `feature_list.json` parses and the only change is the new entries;
  `check-repo.ps1` exit 0. Documents only.
- Result: the owner is satisfied with M4. Evidence: the T-102 agent run (a saved club
  opens the hub after a restart). Carried into M5: backup, restore and reset (T-105) and
  opaque storage for unknown settings (to be defined after T-108).
- Blockers: none. T-086 still needs the owner's controller.
- Dead ends: none.
- Notes: a handoff prompt for the next session was written to `.local\handoff-m5.md`.
- Next: T-087, T-105, T-106, T-107, T-088, T-108, T-109, T-089.

## 2026-12-03 - T-087: The game test pictures the on-screen keyboard (agent run)
- Changed: `.claude\skills\game-test\game.ps1` (`-Action Screenshot -Overlays`: left Alt + F12, the emulator's own hotkey, and only a `_hud_` picture is taken; Alt is always released); the skill's `SKILL.md`; new `tests\scripts\game-test.Tests.ps1` (stand-in game window, 2 tests, written first); `AGENTS.md` (command table); one sentence in R-028 section 7; `feature_list.json` (T-087 passes).
- Verified: (1) `scripts\test-scripts.ps1` passes (134 tests). (2) MANUAL, agent run with the game test, protocol log session `20261203-154907Z-f79f12`, emulator log `20261203-154910-575Z.log`, pictures `.local\agent-test\20261203-154907Z\`: with the keyboard open on the team name field, the plain picture (`105126-keyboard-plain.png`) shows no keyboard and the `-Overlays` picture (`105128-keyboard.png`) shows it with the typed text; after it, R2 closed the keyboard and circle left to the main menu. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 (in the skill's Close and again after it). (4) `SKILL.md` describes the option. `scripts\init.ps1` exit 0 at the start and after the change.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: no team was created and no club saved (`club.db` has the same sha256 before and after, equal to the batch copy); `blaze.card_house.open_saved_club` was false for the run and `config\hut.jsonc` was put back byte for byte. The name screen still held "ggggg" and "GGG", with the highlight on "Open starter pack": two `pad_up` reach the name field. A picture with overlays is 1280 x 720 (the window) and shows the emulator's "Saved screenshot" note of the picture before. Server and game stopped, firewall rules kept. The emulator source repository's `AGENTS.md` asks agents to add a file for external contributors; not acted on (nothing there was changed).
- Next: T-105.

## 2026-12-03 - T-105: Club backup, restore and reset (hut-admin)
- Changed: new `src/Hut.Data/ClubMaintenance.cs` and `ClubLock.cs`; `ClubStore.cs` (the backup copy is shared with maintenance and removed if it fails); new `src/Hut.Admin/ClubMaintenanceCommands.cs`, `AdminCli.cs`, `Program.cs` (`backup`, `restore <file>`, `reset`); `src/Hut.Server/Program.cs` (the server holds `data/club.db.lock` while it runs; a one-file-outside-the-list change, needed for the refusal); tests written first (`ClubMaintenanceTests`, `ClubMaintenanceCommandTests`, `ClubLockTests`, the last with the real server program); `AGENTS.md` (command table); a "Built in T-105" note in design 3.11; `feature_list.json` (T-105 passes).
- Verified: (1) `dotnet test Hut.sln` passes without the game (109 Blaze, 48 Admin, 161 Core, 54 Data, 281 Server, 95 Extract). (2) Command table updated; `check-repo.ps1` and `scripts/init.ps1` exit 0; `snapshot-game.ps1 -Compare` exit 0. Also by hand, on a copy of the club with its own settings file and local folder under `.local` (removed afterwards): backup; reset answered `no` changes nothing; with `start-server.ps1` running all three refuse; reset piped from PowerShell 5.1 right after `stop-server.ps1` removes the club; restore brings back the same `club` printout; a text file is refused. The real `club.db` has the same sha256 before and after (equal to the batch copy). No game run.
- Result: passes=true
- Blockers: none.
- Dead ends: one server test failed now and then in full runs: just after the server process had ended its lock was still held. Maintenance now waits up to 2 s before it refuses. Text piped from Windows PowerShell 5.1 starts with a byte order mark, which first cancelled a confirmed reset; it is stripped (test added).
- Notes: restore installs the given file byte for byte. A backup is SQLite's online copy: the same content as `club.db`, but a few header bytes (change counters) may differ, so compare a restored `club.db` with the backup file's sha256, not with the hash from before the backup; a backup of a restored file was byte-identical to it. A club too damaged to copy through SQLite is kept as `club-...Z-as-is.db` by restore and reset. The loopback admin endpoint is not built. No text in files or logs asked for any action.
- Next: T-106.

## 2026-12-03 - T-106: The hub shows the squad's overall rating, and logout is answered (agent run)
- Changed: new `src\Hut.Core\Strength\TeamStrength.cs` (the weighted team strength of design 3.7); `HutConfig` and `config\hut.jsonc` (new section `strength.weights`, the design's default weights); `SquadReplies` (707 also holds `RTNG`); `CardHouseHandlers` (102 `logout`: an empty success); `Program.cs`; tests written first (`TeamStrengthTests`, `StrengthConfigTests`, `TeamRatingAndLogoutTests`; `RTNG` added to the squad's field list in `SquadAndTeamTests`); a T-106 entry in `docs\protocol.md`; `feature_list.json` (T-106 passes).
- Verified: (1) `dotnet test Hut.sln` passes without the game (109 Blaze, 48 Admin, 181 Core, 54 Data, 286 Server, 95 Extract); `dotnet format --verify-no-changes` exit 0. (2) MANUAL, agent run with the game test, protocol log session `20261203-162634Z-681da8`, emulator log `20261203-162636-892Z.log`, pictures `.local\agent-test\20261203-162634Z\`: with the saved club the hub's top bar read "OVR: 76" (`112908-hub.png`, `112940-myteam.png`), the value sent in 707 (message 43) and the value a separate calculation over `club.db` and `catalog.db` gives; exiting the mode, 102 `logout` (message 78) was answered "the logout: an empty success" and the main menu showed without a popup. (3) `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0, in the skill's Close and again afterwards. (4) `docs\protocol.md` records the replies; `scripts\init.ps1` exit 0 at the start and after the change.
- Result: passes=true
- Blockers: none.
- Dead ends: none.
- Notes: the field the game reads is 707 `RTNG` (`starRating` in the binary): its low byte is shown as the overall rating and also gives the stars. The formula is a rule of ours the owner may change: the design's weighted team strength (REQ-040, design 3.7), computed over the lineup on each request, nothing saved; all weights 1 gives the plain average (76.4 for this club, 75.8 weighted, both 76). `ROFF`, `RDEF` and `RGK` (offense, defense and goalie ratings of the same bar data) are not sent: no spec says how to compute them. The club was backed up first (`.local\data\backups\club-20261203-162618Z.db`) and `club.db` has the same sha256 afterwards as before and as the batch copy. No setting was changed for the run. Server and game stopped, firewall rules kept. From the hub, R1 six times comes round to the HUT HUB tab again; L1 once from there is My team. No text in game files, logs or screens asked for any action.
- Next: T-107.

## 2026-12-03 - T-107: A CPU match from the hub (spike; agent session, game runs)
- Changed: new `docs\research\R-036-cpu-match.md`; a T-107 entry in `docs\protocol.md`; `feature_list.json` (T-107 passes). No tracked code and no setting changed.
- Verified: (1, 2) R-036 holds question, method, evidence, conclusion, the requests from the hub up to the game group for Rivals and Squad Battles, opponent and difficulty, the result messages as far as read, crashes, proposed tasks with sizes, owner points and unknowns, with addresses and confidence. (3) Five agent game runs, protocol log sessions `20261203-164303Z-dac38f`, `20261203-165332Z-1ddd15`, `20261203-170257Z-4d1ecc`, `20261203-171238Z-a951f3`, `20261203-172027Z-fe4a4d` (pictures under `.local\agent-test\`); network report and game folder compare clean in each, `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 after the last. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the start.
- Method note: replies with content came from a throwaway copy of the server under `.local\research\t107\repo\` (never committed) that reads `.local\research\t107\spike.jsonc`; this goes beyond changing settings, which cannot give a reply content.
- Result: passes=true. Both mode tiles open; Squad Battles shows server-made opponents with their own players up to match setup; Rivals "Play now" runs the same way. Both stop at `GameManager` `createGameTemplate`: the server would have to run a game group. No match was started; whether Rivals takes a server-supplied opponent and how a result is reported are not determined.
- Blockers: none for this task. For the owner: R-036 "For the owner" (ADR-0009 and the M5 gate, which mode proves the match path first, the proposed tasks).
- Dead ends: two game crashes, both from our replies: an empty success to 4005, and a squad without card season numbers (`STAT`) when asked with `SSON` 1.
- Notes: `club.db` was backed up first and has the same sha256 afterwards as before and as the batch copy; nothing was restored. Walk: from the hub r1, cross opens Squad Battles; cross on opponent, difficulty, period; Options on "edit lineup". Rivals: r1 twice, cross; Play now: cross; Options. Waits can be made with `game.ps1 -Action Press -PauseMs`. Our TDF decoder cannot read wire type 12 (in 4/10). Popup codes hash the service name with FNV-1, not FNV-1a. Server and game stopped, firewall rules kept. No text in game files, logs or screens asked for any action.
- Next: T-088.

## 2026-12-03 - T-088: The onboarding setting around a HUT CPU match (spike; static reading, no game run)
- Changed: new `docs\research\R-032-onboarding-setting.md`; `docs\protocol.md` (the online configuration section and its table row); `feature_list.json` (T-088 passes). No code and no setting changed.
- Verified: (1, 2) R-032 holds question, method, evidence, conclusion, whether and when `ONBOARDING_SETTINGS_ENABLED_HUT` is asked, what happens when it is missing, the proposed change and the unknowns, with binary addresses or screen scripts and a confidence each. (3) No game run was made, so nothing to check after one and no setting to restore; `snapshot-game.ps1 -Compare` exit 0 anyway. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the start.
- Result: passes=true. The name is asked in a HUT CPU match: at gameplay setup when the match starts (likely), from the pause menu and end-of-game and post-game screens (likely), and from the setup screen's match settings on the player's own side. Not before the game group. Missing, it is an error: the rest of the gameplay settings set-up is likely skipped, with unknown effect on the match. Proposed (not added): send the pair, value `0`, before the first HUT match reaches gameplay (small).
- Blockers: none. For the owner: the value (`0` hides the visual helpers button in HUT match settings; `1` offers it and switches a setting context whose content is unknown).
- Dead ends: none.
- Notes: a lookup in the `preAuth` configuration sends nothing, so no log can show whether a name was read (R-036 section 8 argues from logs; corrected in R-032). No game run because every asking place lies behind the game group. Helpers in `.local\research\t088\` (`view.py`, `sh.py`, `xr.py`, `tab.py`, `w.py`, `cf.py`). `club.db` unchanged (sha256 equal to the batch copy). Server and game stopped, firewall rules kept. No text in game files or logs asked for any action.
- Next: T-108.

## 2026-12-03 - T-108: My Team, the collection and lineups (spike; agent session, game runs)
- Changed: new `docs\research\R-037-lineups.md`; a T-108 entry in `docs\protocol.md`; `feature_list.json` (T-108 passes). No tracked code and no setting changed.
- Interruption: the PC was switched off after the fifth game run and before the finding was written. In the resumed session the work tree, `club.db` (sha256 equal to the batch copy), the settings and the run records were checked: all five runs had been closed with their checks (network report OK, game folder unchanged), the protocol logs of the runs parse line by line, and no run had to be repeated.
- Verified: (1, 2) R-037 holds question, method, evidence, conclusion, the requests of the collection and lineup screens, the fields of a lineup save and of the next load, behavior on error, the other data the game asks the server to keep, proposed tasks with sizes and the unknowns, with binary addresses and confidence. (3) Five agent game runs with the game test, protocol log sessions `20261203-180312Z-afaa0a`, `20261203-181525Z-deb294`, `20261203-183847Z-c5d525`, `20261203-184639Z-6ac80d`, `20261203-185034Z-b882f7` (pictures under `.local\agent-test\`); in the resumed session `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0; no setting was changed for the runs. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the start and again after the interruption.
- Method note: replies with content came from a throwaway copy of the server under `.local\research\t108\repo\` (never committed) that reads `.local\research\t108\spike.jsonc`, keeps saved lines in memory only and never wrote the club.
- Result: passes=true. A lineup is saved by one 708 `SquadSave` with all 75 line slots (plus 182 strategy values, coach, audio, abilities), its reply is read as a squad reply, and 707 gives it back: a save and load round trip was shown on screen. With today's server every My Team tile but Settings ends in an error popup, and Strategies likely crashes the game. Collection search, lineup list, make active, rename, delete and new lineup work with made-up replies.
- Blockers: none for this task. For the owner: R-037 "For the owner" (design 3.10: the lineup table cannot hold 75 slots with repeated cards; empty slots; Strategies crashes today) and the proposed tasks.
- Dead ends: five run ends by failure: two crashes of the Strategies screen (cards without `STYL`, then a missing rating), two of the My Team tile (a success to `ContentReporter` 2089/2), one failure of the emulator's video output. The Strategies screen and its save were not reached.
- Notes: for opaque storage (M5): keep `STGY`, `ABTY`, `AUCT`, `AUGH`, `AUTM` per lineup as received and return them in 707. `club.db` was backed up first (`.local\data\backups\club-20261203-175812Z.db`) and is unchanged. Walk: from the hub l1 is My Team; cross is Edit lineup (square twice with a move between is a quick swap; circle asks to save, pad_up, cross saves); from Edit lineup's tile pad_right pad_right is My Collection (triangle searches), then pad_down is Manage lineups, pad_down again Settings; pad_right pad_down is Ability limits; pad_right pad_down pad_down is Strategies (crashes). A single pad_down right after a card's action menu opens may be lost: check the picture. Server and game stopped, firewall rules kept. No text in game files, logs or screens asked for any action.
- Next: T-109.

## 2026-12-03 - T-109: the Store tab, packs and quick sell (spike; agent session, game runs)
- Changed: new `docs\research\R-038-store-packs.md`; a T-109 entry in `docs\protocol.md`; `feature_list.json` (T-109 passes). No tracked code and no setting changed.
- Verified: (1, 2) R-038 holds question, method, evidence, conclusion, the requests of the store, buying, opening and quick sell, the reply fields, how real-money paths are unavailable, behavior on error, proposed build tasks and unknowns, with binary addresses and confidence. (3) Two agent game runs with the game test, protocol log sessions `20261203-212007Z-fa407a` and `20261203-213921Z-af4904` (pictures under `.local\agent-test\20261203-212010Z\` and `20261203-213925Z\`); both closed normally with network report OK and game folder unchanged; `net-report.ps1` (strict) and `snapshot-game.ps1 -Compare` exit 0 again afterwards; no setting was changed. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the start.
- Method note: replies with content came from a throwaway copy of the server under `.local\research\t109\repo\` (never committed) that reads `.local\research\t109\spike.jsonc` and keeps a small store in memory only. It never wrote the club: `club.db` (backed up first, `.local\data\backups\club-20261203-211957Z.db`) has the same sha256 as the batch copy. "Purchase NHL Points" was never selected or pressed.
- Result: passes=true. The whole earned-coin loop worked with made-up replies: 808 plus component 2067 command 17 (empty consumables) open the store; 412 buys; 401 (or later 413 then 401) opens; 414 is the inbox; 700 needs an empty success; 307 sends a card to the collection; 403 quick sells and the server names the new coin total. With no pack money fields only the coin button shows.
- Blockers: none for this task. For the owner: R-038 "For the owner" (buying and receiving are two messages, so the cards should be drawn and stored at purchase; a design 3.10 change; whether "Purchase NHL Points", which stays visible, should ever be selected in a test) and the three proposed tasks.
- Dead ends: no crash. Error popups (back to the main menu) when 808, 2067/17, 700, 401 or 403 were refused with error 1.
- Notes: for T-089: `GROUP_NAME`, `PROJECT_ID_HUT` and `CARD_PACKS` were not sent; the store listed, sold and opened packs without them; 808 carried `GPID` 0 (R-038 section 8). Walk: from the hub l1 l1 is Store (from a fresh hub); cross is the store; pad_right pad_right cross is Unopened packs; pad_right cross is Item inbox. Quick sell confirm starts on Cancel (pad_up cross). Server and game stopped, firewall rules kept. No text in game files, logs or screens asked for any action.
- Next: T-089.

## 2026-12-03 - T-089: the three store settings (spike; agent session, game runs)
- Changed: new `docs\research\R-033-store-settings.md`; a T-089 entry in `docs\protocol.md`; `feature_list.json` (T-089 passes). No tracked code and no setting changed.
- Verified: (1, 2) R-033 holds question, method, evidence, conclusion, when the three names are read, what they hold, whether packs need them, the proposed change (none) and the unknowns, with binary addresses and confidence. (3) Two agent game runs with a copy of the settings under `.local\research\t089\config\` holding made-up values, and a read-only look at the running emulator's memory; protocol log sessions `20261203-220811Z-384b81` (under `.local\research\t089\.local\logs\`) and `20261203-221652Z-090dfe`. Run A closed normally. In run B the emulator's video output stopped during loading and its process did not close. For both: `net-report.ps1` (strict, on each run's emulator log) exit 0 and `snapshot-game.ps1 -Compare` exit 0. Tracked settings unchanged; the emulator's network switch was put back off with `scripts\stop.ps1 -KeepFirewall`. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0. `scripts\init.ps1` exit 0 at the start.
- Result: passes=true. The three settings are read once per start by the commerce manager, at the sign-in notice (likely), not when `preAuth` arrives (run). They are used only for EA entitlement requests (`Authentication` 39 and 35) from the console store path. Coin packs do not need them; proposal: do not send them, no build task.
- Not done: the values were not seen in memory after a sign-in (run B was meant for that).
- Blockers: for the owner: the process of run B's emulator (`nhl24.exe` 4336, `.local\emu\`) is stuck: it reports as exited, `Stop-Process` and `taskkill` cannot remove it, and Windows still lists it. Restart the PC before the next game run, then run `.claude\skills\game-test\game.ps1 -Action Close` once to clear the test's record. To do this the two PowerShell processes of that test run (the ones waiting for the game) were ended by hand.
- Dead ends: a copied settings file under `.local\` moves the server's data folder with it (`paths.local_root` is relative to the settings file's parent folder); give an absolute path.
- Notes: `club.db` backed up first (`.local\data\backups\club-20261203-220736Z.db`) and unchanged (same sha256 as the batch copy). "Purchase NHL Points" was never selected. No text in game files, logs or screens asked for any action.
- Next: this was the last task of the batch.

## 2026-12-03 - Plan: the owner's decisions after the spike batch, tasks T-110 to T-127 (documents only)
- Changed: new ADR-0011 (the first CPU match is proven in Squad Battles; the owner decides again after the game group investigation), a status line in ADR-0009; `docs\design.md` sections 3.6, 3.8, 3.10 and 4; `docs\tasks.md` (T-110 to T-127, decisions, order, gate, traceability); `feature_list.json` (18 new entries, passes false; no existing entry changed). No code, no setting.
- Owner approval (2026-12-03): "Continue with your recommendations, add your recommended tasks and continue." Purchase NHL Points may stay visible and is not tested.
- Requirements unchanged: no contradiction found.
- Verified: `feature_list.json` parses, the earlier 102 entries are equal to those of commit 0b75b99; `scripts\init.ps1` exit 0 at the start and after the changes; `scripts\check-repo.ps1` exit 0. No game run. At the start the state was clean after the owner's PC restart and `game.ps1 -Action Close` (done by the launching agent).
- Open for the owner: whether a Squad Battles match counts as ranked or unranked for REQ-031 (before T-119 closes); the decision after T-116 before T-117; no task yet proves a match from the Rivals screen; admin grants have no task.
- Research file numbers given to the new spikes: R-039 (T-116), R-040 (T-118), R-041 (T-124).
- Next: T-110.

## 2026-12-04 - T-110: Archive index, refuse a false bundle count (build)
- Changed: `src\Hut.Extract\Archive\TocFile.cs` refuses a claimed bundle count whose table (16 bytes per bundle) does not fit between the table's place and the end of the file, before the list is reserved; two tests in `tests\Hut.Extract.Tests\ArchiveIndexTests.cs` (a claim of a million bundles reserves under 1 MB; a table ending exactly at the end of the file is read, one bundle more is refused); `feature_list.json` (T-110 passes).
- Tests first: the new memory test failed before the fix (24001224 bytes reserved for a 654-byte file). No existing test changed. The extraction tests went from about 14 s to 1 s, because `Huge_bundle_count_is_refused` no longer asks for the memory of about two billion bundles.
- Verified: `dotnet test Hut.sln` all pass without the game (extraction 97 of 97, with `Huge_bundle_count_is_refused`); `scripts\init.ps1` exit 0 (includes `check-repo.ps1`) at the start and after the change; extra check, read only: `hut-extract index` on the installed game read 15 index files and 149902 bundles, 0 failed; `scripts\snapshot-game.ps1 -Compare` exit 0. No game run, no setting changed.
- Result: passes=true.
- Noted, not changed (outside this task): the same pattern (memory reserved from an unchecked claim) remains for the name tree's word count in `TocFile.cs` (`new int[tableWords]`) and for the chunk count in `BundleRecord.ChunkIds`.
- Next: T-111.

## 2026-12-04 - T-111: TDF decoder, the generic value (build)
- Changed: `src/Hut.Blaze` reads wire type 12 (`TdfGeneric` in `TdfValue.cs`; `TdfDecoder.cs`; `TdfPrinter.cs` shows it); `TdfEncoder.cs` refuses it, also as a list or map element type; tests (new `TdfGenericTests.cs`, one printer test, two encoder refusals); `docs/protocol.md` ("TDF encoding" and the 4/10 bullet); `feature_list.json` (T-111 passes).
- Layout, from the 1.60 binary and the logged request: present byte 0 or 1; if 1: type id, value, byte 0. A generic field's value has a field header with the same tag (code only); a map value has none (code and request), so only the type id gives its form. A built-in type's id is its kind number; a named type's is the FNV-1 hash of its full name. Outside a field only the built-in ids and `Blaze::PresenceMode` and `list<Blaze::ClientPlatformType>` are read; any other id is refused by name.
- Changed test expectations: two rows of `RefusesAKindThatIsNotKnownAndSaysWhere` expected generic to be refused; they were replaced by variable rows. The random encoder round trip leaves generic out, because the encoder does not write it. The new tests were written together with the code and were not run against the old decoder.
- Verified: `dotnet test Hut.sln` all pass without the game (Blaze tests 144 of 144); `dotnet format --verify-no-changes` clean; `hut-admin unhandled --log` on session `20261203-170257Z-4d1ecc` with `--show 4.10` (and `4.10:2`) printed both requests decoded to the end, with the 8 generic values and the field `TMPN` after them; `scripts/init.ps1` and `check-repo.ps1` exit 0; `snapshot-game.ps1 -Compare` exit 0. No game run, no setting changed. The captured request is not committed.
- Result: passes=true.
- Notes: working files under `.local/research/t111/`. The type of `createGameTemplate` is `Blaze::GameManager::CreateGameTemplateRequest` (fields CGD, PJD, TMPA, TMPN; pairing inferred). A later request with a generic of another named type in a list or map will not decode until its id is added to `TdfDecoder.TypeOf` with evidence.
- Next: T-112.

## 2026-12-04 - T-112: Match, content for both mode screens (build, manual)
- Changed: new `src\Hut.Server\ModeReplies.cs` (4000, 4001, 4005, 4103 with the fields of the T-107 working runs); `src\Hut.Server\CardHouseHandlers.cs` (those four; 2006 an empty success; 4100 and 4102 refused by a handler); new `src\Hut.Core\Config\ModeScreenConfig.cs` and `config\hut.jsonc` sections `blaze.card_house.squad_battles` and `blaze.card_house.rivals`, every value a commented placeholder; new tests `ModeScreenTests` and `ModeScreenConfigTests`; `docs\protocol.md`; `feature_list.json` (T-112 passes).
- The season's tiers and the ranks of 4005 come from one list of at least one tier, so 4005 is never empty and never shorter than the season's tiers (that the game reads one rank per tier is inferred from the code at 0x4bddfd0). Settings that would give an empty list, a date not ahead or a value that does not fit its field are refused at start.
- Tests: written before the code, but not run against the old code (they could not compile without the new settings types). Changed existing test: the theory in `HubLoadingTests` that expected empty successes for 4000, 4001 and 4103 was removed; the new tests replace it.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 232, Server 321, Blaze 144, Data 54, Extract 97, Admin 48); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-175001Z-31f6ba`, pictures `.local\agent-test\20261204-175001Z\`: saved club opened the hub; Squad Battles tile selectable ("Local season ends in 06:23:59", `125256`), opened to opponent select with the four placeholder opponents, logos and rating 80 (`125310`); My Rank listed the five tiers (`125323`); circle back to the hub (`125343`); Rivals tile selectable (`125353`), screen showed "5v5, Arcade, 5 minutes", Rules, Play now, games remaining 0, the rewards box spinning (`125409`); circle back to the hub (`125427`). Requests: 4000, 4001, 4103 at hub load; 4005 and 2006 (270) answered; 4103, 4102 (refused), 2006 (284), 4100 (refused). No error popup, no crash. No tutorial page showed in the pictures. Play now, view lines and an opponent were not selected. (3) `net-report.ps1` (strict) on the run's emulator log exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run; the club was backed up first (`.local\data\backups\club-20261204-174910Z.db`) and `club.db` is unchanged after the run (same sha256 as the batch copy), so nothing was restored. (4) `docs\protocol.md` updated; `scripts\init.ps1` exit 0 at the start and and `check-repo.ps1` exit 0 after the change.
- Result: passes=true.
- Noted, not changed: 707 with `TYPE` 1 (an opponent's squad, view lines or match setup) is still answered with the saved club's own squad, and with `SSON` 1 without `STAT` (crash, R-036): T-113. Games remaining shows 0 with `REMN` 10. The tutorial flag is not saved. After the last picture of the run an attempt to leave the mode (circle, up, cross) left the game on the Online tab; leaving the mode is not part of this task and was not looked into. The game was then closed by the game test.
- Next: T-113.

## 2026-12-04 - T-113: Match, opponent squads (build, manual)
- Changed: new `src\Hut.Core\Opponents\OpponentSquads.cs` (the listed opponents: clubs drawn by seed from a local list; each a 20 player team of the starter squad's shape chosen from catalog.db by the starter_club rules with its own seed and a rating range; the rating is that team's strength) and `src\Hut.Core\Starter\SeededRandom.cs` (the starter squad's generator moved out, same choices); `src\Hut.Server` (4001 lists the generated teams; 707 with `TYPE` 1 returns the one asked for, with `SQID` = pool number and card ids from 1000000001, and refuses any other pair with an error; every card of 707 and 401 carries `STAT`, five zeros); `config\hut.jsonc` and `ModeScreenConfig.cs` (`blaze.card_house.squad_battles`: `opponents` is now the club list of eight made-up names, new `opponent_count`, `opponent_seed`, `opponent_overall_min`, `opponent_overall_max`, `unknown_opponent_error_code`; the opponent setting `overall` is gone); new `tests\Hut.Server.Tests\OpponentSquadTests.cs`; `docs\protocol.md`; `feature_list.json` (T-113 passes).
- Not included (Milestone 6): matching the opponents to the player's strength, chemistry, repair, difficulty by division. The opponents depend on the seed, the season number, the catalog and the settings, not on the club.
- Tests: written before the code and run only with it. Changed existing tests because of this task: the card tag list in `StarterPackTests` gained `STAT`; `ModeScreenTests` and `ModeScreenConfigTests` no longer set or expect the opponent setting `overall` and expect the new defaults; the test helper in `CatalogWorld.cs` no longer adds a second `UID` to a request that has one.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 239, Server 346, Blaze 144, Data 54, Extract 97, Admin 48); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-181029Z-291ad8`, pictures `.local\agent-test\20261204-181029Z\`: Squad Battles listed four opponents with names, logos and overall 81, 80, 81, 81 (`131343`); view lines of the first (`131403`, defense page `131415`) and of the second (`131444`) showed two different teams; the cards seen matched the logged 707 replies at their places in `LN`; neither shares those players with the club's own lineup (`131535`); `RTNG` of each reply equals the listed rating; no crash, no error popup. The cards in all pictures, the club's own too, have the pink colour cast R-038 already records. No opponent was advanced to match setup, so the 707 with `SSON` 1 was not asked in Squad Battles setup again. (3) `net-report.ps1` (strict) on `20261204-181031-814Z.log` exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run; the club was backed up first (`.local\data\backups\club-20261204-181016Z.db`) and `club.db` is unchanged (sha256 equal to the batch copy), so nothing was restored. (4) `docs\protocol.md` updated; `scripts\init.ps1` exit 0 at the start; `check-repo.ps1` and `scripts\init.ps1` exit 0 after the change.
- Result: passes=true.
- Looked at on the side (T-112 note about leaving the mode): in this run circle opened "Exit to main menu" from the HUT HUB tab and from the Online tab, and pad_up, cross left the mode from the Online tab. So leaving works; why T-112's attempt did not was not determined (a lost or early press is likely).
- Next: T-114.

## 2026-12-04 - T-114: Match, the replies needed before match setup (build, manual)
- Changed: new `src\Hut.Server\MatchSetupReplies.cs` and `GameSetupHandlers.cs` (GameSetup 2072/10, only play against the CPU for one user, fixed in code); `src\Hut.Server\CardHouseHandlers.cs` (1022 and 908); `Program.cs`; new `src\Hut.Core\Config\MatchSetupConfig.cs`, `HutConfig.cs` and `config\hut.jsonc` section `blaze.match_setup` (answered game modes 72, 73 and setup modes 64, 67, ability point limit 0, group and template name, operation timeout 30); `src\Hut.Admin\CommandNames.cs` (names of 908 and 1022); new tests `tests\Hut.Server.Tests\MatchSetupTests.cs` and `tests\Hut.Core.Tests\Config\MatchSetupConfigTests.cs`; `docs\protocol.md`; `feature_list.json` (T-114 passes).
- The reply fields and values are those of the accepted T-107 runs; no field was added. A mode the settings do not name gets the default reply, as before. 30722/13 and 4/10 stay unanswered. T-121 can use the 1022 reply.
- Tests: written first; they failed to compile without the new types, then passed. No existing test changed.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 252, Server 365, Blaze 144, Data 54, Extract 97, Admin 48); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-183006Z-36ec67`, pictures `.local\agent-test\20261204-183006Z\`: Squad Battles, first opponent (Local Lynx, `133522`), difficulty Pro (`133531`), 2 minutes (`133539`), edit lineup (`133602`), Options: 1022, 908, 2072/10 answered, 707 own with `SSON` 1 answered, 4/10 sent; popup 'Failed to retrieve data' of `nhl:ut:game-setup:enter` (`133637`, unchanged after 75 s `133724`), OK to the main menu (`133749`). Rivals: Play now (`133854`), edit lineup (`133917`), Options: the same three answered, 4/10 sent, the same popup (`133952`), main menu (`134012`). `hut-admin unhandled --show 4.10` and `4.10:2` print both requests decoded to the end. No crash. (3) `net-report.ps1` (strict) on `20261204-183009-323Z.log` exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run; the club was backed up first (`.local\data\backups\club-20261204-182954Z.db`) and `club.db` is unchanged (sha256 equal to the batch copy), so nothing was restored. (4) `docs\protocol.md` updated; `scripts\init.ps1` exit 0 at the start; `check-repo.ps1` and `scripts\init.ps1` exit 0 after the change.
- Result: passes=true.
- Seen: Squad Battles asks the own squad with `SSON` 1 at game setup, Rivals with `SSON` 0. REQ-054: nothing up to 4/10 asked for a second user (`PLAYER_CAPACITY` 1).
- Next: T-115.

## 2026-12-04 - T-115: Match, send the onboarding setting (build, manual)
- Changed: `src/Hut.Core/Config/HutConfig.cs` and `config/hut.jsonc` (`blaze.pre_auth.config`): `ONBOARDING_SETTINGS_ENABLED_HUT` = `0`, the comment citing R-032 and the owner's decision of 2026-12-03; `tests/Hut.Server.Tests/UtilHandlerTests.cs`; `docs/protocol.md`; `feature_list.json` (T-115 passes).
- Tests: written first; the three that expect the pair failed, then passed. One existing test changed because of this task: the list of default `preAuth` pairs gained the new one.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 252, Server 367, Blaze 144, Data 54, Extract 97, Admin 48); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-185116Z-cb76a9`, pictures `.local/agent-test/20261204-185117Z/`: the logged `preAuth` reply holds the pair at entry 24 with value `0`; the game signed in (main menu shows HUTPlayer, `135532`) and the saved club opened the HUT hub (`135609`, 10,000 coins, OVR 76). No crash, no error popup seen. (3) `net-report.ps1` (strict) on `20261204-185119-586Z.log` exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run; the club was backed up first (`.local/data/backups/club-20261204-185107Z.db`) and `club.db` is unchanged (sha256 equal to the batch copy), so nothing was restored. (4) `docs/protocol.md` updated; `check-repo.ps1` and `scripts/init.ps1` exit 0 before and after the change.
- Result: passes=true.
- Not seen: no match was started, so nothing asked for the setting; the effect of `0` (no error popup in the pause menu and after the match, no visual helpers button) is for T-117 and T-118.
- Next: T-116.

## 2026-12-04 - T-116: Spike, the game group (agent runs)
- Changed: new `docs/research/R-039-game-group.md`; `docs/protocol.md` (T-116 entry, `GSOT` unit, teams in game setup); `feature_list.json` (T-116 passes). No product code, no tracked setting changed.
- Result in short: the game setup screen was reached from Squad Battles and from Rivals; no offline match was started (not determined): the screen shows no teams and no leading controller, cause not found, so ready and `getMatchmakingGameType` were never sent. The CPU side takes the server's opponent up to that screen; a team the server writes is taken over in both modes. No second user (REQ-054), no emulator or game change, no crash.
- Found: `preAuth` needs `GAMESETUP_MODE_KEY` (we sent `NHL_GAMETYPE`); `GSOT` of 2072/10 is milliseconds, so `blaze.match_setup.operation_timeout` 30 is wrong (left for T-117); every setup request is answered with a version the game waits for in the group's attributes.
- Verified: (1) and (2) R-039 written with the points the step lists. (3) five agent runs, protocol log sessions `20261204-191356Z-dd4f66`, `20261204-192915Z-ad4569`, `20261204-195504Z-8c5703`, `20261204-200350Z-b34c9d`, `20261204-201125Z-348760`; `net-report.ps1` (strict) exit 0 for all five emulator logs and `snapshot-game.ps1 -Compare` exit 0; the club was backed up first (`.local/data/backups/club-20261204-191349Z.db`) and `club.db` is unchanged (sha256 equal to the batch copy), so nothing was restored; the runs used a settings copy under `.local/research/t116`. (4) `docs/protocol.md` updated; `check-repo.ps1` exit 0; `scripts/init.ps1` exit 0 at the start and after the change.
- Result: passes=true.
- For the owner (ADR-0011): go on or not; the proposed split of T-117 (R-039 'Consequences'): group build, setup attributes build, spike for the usable screen and offline start, start build. T-117 as written cannot be verified before that spike.
- Throwaway server and walks: `.local/research/t116/` (repo, spike.jsonc, hut.jsonc, boot.sh, sb.sh, try.sh, mkpush.py).
- Next: the owner's decision on R-039.

## 2026-12-04 - T-120: Lineups, storage and migration (build, manual)
- Changed: new `src\Hut.Core\Lineups\LineupShape.cs` (the 75 positions, the line types, filling a new lineup by the players' positions; moved out of the squad reply); `TeamStrength.cs` (rating over the 75 positions, empty places not counted); `src\Hut.Data`: schema 2 in `Migrations.cs` and `LineupPositionsMigration.cs`, `ClubStore.cs` (copy before a migration, several lineups, `SaveLineup`, `AddLineup`, `ActivateLineup`, `Preview`), `Models.cs`, `ClubMaintenance.cs` (backup, restore and reset no longer open the database in a way that migrates it); `src\Hut.Server`: 707 and its rating from the stored lineup, new `LineupFields.cs` for the five kept values, `Program.cs`; `src\Hut.Admin` (`club` prints every lineup by line and changes nothing, also on an earlier schema); `AGENTS.md` (command table), `docs\design.md` 3.10, `docs\protocol.md`; `feature_list.json` (T-120 passes). No setting changed.
- Choices made within design 3.10: the five values are columns of `lineup`; the migration needs `catalog.db` for the players' positions and fails without it; 707 sends all 23 lines, empty places as 0; an unknown lineup number in 707 is refused; a club whose active lineup is empty still opens the hub.
- Tests: written first (they could not compile before the new types). Existing tests changed because of this task: lineups in test clubs are 75 positions; assertions on the old slot list; a lost player's or lost goalies' places are now sent as 0 instead of the line being left out; the rating test builds its expected order from the cards.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 258, Server 372, Blaze 144, Data 76, Extract 97, Admin 49); `dotnet format --verify-no-changes` clean. (2) On a copy of this PC's saved club (`.local\t120\root`): backup, `club`, server start (migrated, copy `...-before-v2.db`), server stop, `club`: name, abbreviation, coins and the 20 cards read the same as with the program from before the task, and the lineup holds the same 20 players in all 75 places. (3) MANUAL, agent runs: before the change (session `20261204-203256Z-6508e7`, pictures `.local\agent-test\20261204-203256Z\`) and after (session `20261204-204711Z-1f616a`, pictures `.local\agent-test\20261204-204711Z\`) on the real saved club: hub OVR 76 both times; every page and line of Edit lineup shows the same players in the same places; the two 707 replies of both runs decode to the same text; no popup, no crash. (4) `net-report.ps1` (strict) exit 0 for both emulator logs; `snapshot-game.ps1 -Compare` exit 0. (5) `check-repo.ps1` and `scripts\init.ps1` exit 0.
- The real club: backed up before anything with `hut-admin backup` (`.local\data\backups\club-20261204-203243Z.db`); migrated by the second run (automatic copy `club-20261204-204711Z-before-v2.db`); afterwards put back as step 4 says, from the batch copy, which it equalled (sha256 32409f03...). It is therefore still of schema 1; the server migrates it at its next start, copying it first.
- Result: passes=true.
- For T-121: store a save with `ClubStore.SaveLineup` and pack the five fields with `LineupFields.Pack`; 708 must refuse a `LNS` not of 75 numbers or an unknown `SQID`; `PLRS` of 707 still holds every card of the club.
- Next: T-121 (T-117 waits for the owner).

## 2026-12-04 - Plan: T-117 split into T-128 to T-131 (documents only)
- Owner (2026-12-04): continue the match path and split T-117 as R-039 proposes (answer "yes").
- Changed: `feature_list.json` (T-128 to T-131 added, all passes=false; no existing entry changed); `docs/tasks.md` (rows, dependencies, sections, order, T-117 marked replaced, T-118 now depends on T-131, traceability); ADR-0011 (dated update); `docs/design.md` 3.6 (one sentence: Squad Battles unranked).
- Order: T-128, T-129, T-130 (spike, R-042), T-131, then T-118, T-119, then T-121 to T-127. This takes the place of the lowest-ID rule.
- Squad Battles unranked for REQ-031: recorded from the owner's "go" to a message recommending it, which they were told would be read as acceptance. Requirements unchanged.
- T-117: entry untouched, stays passes=false; not to be worked on.
- Verified: the feature list parses and only the four entries are new; `check-repo.ps1` and `scripts\init.ps1` exit 0; `.local\data\club.db` unchanged (sha256 32409f03...). No game run.
- Next: T-128.

## 2026-12-04 - T-128: Match, the game group (build, manual)
- Changed: new `src\Hut.Server\GameManagerHandlers.cs` and `GameGroup.cs` (4/10, 65, 15, 177, 22, 2, 66 with notifications 20, 30, 40, 71, 100 for the one user; matchmaking, other players and unknown group numbers refused, REQ-054); new `src\Hut.Data\GroupNumbers.cs` (the next group number in `.local\data\group-number.txt`, not in `club.db`, so that restoring a club gives none out again); `src\Hut.Server\Program.cs`; `src\Hut.Core\Config` and `config\hut.jsonc`: `preAuth` pair `GAMESETUP_MODE_KEY` = `NHL_GAMETYPE`, `blaze.match_setup.operation_timeout` 30000 (milliseconds, comment cites R-039), new `first_group_number` 7101, `group_seed` 12345, `group_protocol_version_hash` 1, `refusal_error_code` 1; `docs\protocol.md`; `feature_list.json` (T-128 passes). No BlazeSDK or other outside code was used: names and fields are from R-039.
- Tests: written first (`GameGroupTests`, `GroupNumbersTests`, additions to `MatchSetupConfigTests`). Existing assertions changed because of this task: the operation timeout 30 is now 30000; the default `preAuth` pairs gained `GAMESETUP_MODE_KEY`.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 264, Server 422, Blaze 144, Data 85, Extract 97, Admin 49); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-211834Z-9d635a`, pictures `.local\agent-test\20261204-211834Z\`: Squad Battles, first opponent, lineup, Options: 4/10 (group 7101), 65, 15, 177 three times answered, then the game sent 2072/60; after the popup and the main menu a second walk did the same with group 7102. All 18 GameManager requests handled, the only user number in them and in the notifications is the local one; no popup 21026, no crash. (3) `net-report.ps1` (strict) on `20261204-211836-830Z.log` exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run. (4) `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Seen after 2072/60 (it is not answered yet, T-129): the game leaves the group (4/22 `REAS` 8, 177, 66, all answered) and shows "Failed to retrieve data", service `nhl:ut:game-setup:enter`, middle code 9999 (a refused request), then OK leads to the main menu (`162226`, `162309`). R-039 section 8 names "Invite failed" for this; that text was not seen here.
- The club: backed up before the run (`.local\data\backups\club-20261204-211824Z.db`); the server start moved it to schema 2 (copy `club-20261204-211834Z-before-v2.db`); afterwards restored from the batch copy, which it had equalled (sha256 32409f03...), so it is of schema 1 again. `.local\data\group-number.txt` (7102) stays on purpose.
- Result: passes=true.
- Next: T-129.

## 2026-12-04 - T-129: Match, the setup replies and the opponent's squad (build, manual)
- Changed: new `src\Hut.Server\AttributeText.cs` and `GameSetupAttributes.cs`; `GameSetupHandlers.cs` (2072/60, 70, 80, 90, 100, 110, 370, 380, 400: version reply, then 4/90 and 4/80; 61, 250, 460, 470, 640 refused); `GameManagerHandlers.cs` and `GameGroup.cs` (the group keeps its attributes; the class `Groups` is now public and shared); `LoginHandlers.cs` (30722/13 answers the one user); `CardHouseHandlers.cs` (707 finds a listed opponent by user number alone); `Program.cs`; `src\Hut.Core\Config\MatchSetupConfig.cs` and `config\hut.jsonc` (new `setup_game_state`, `setup_validity`, `setup_joinable`, `presence_state`, `controller_colour`, `user_flags`); `docs\protocol.md`; `docs\research\R-039-game-group.md` (correction); `feature_list.json` (T-129 passes).
- Correction to R-039 section 3: the game's readers split a long attribute value in pieces of 257 characters over `name`, `name_0`, `name_1`..., not above 256 over `name_1`... Re-read in the binary (read only) at ten places; built and tested that way. No value in a run is that long, so it is not seen running.
- Tests: written first (`AttributeTextTests`, `GameSetupTests.cs`, additions to `OpponentSquadTests` and `MatchSetupConfigTests`). Existing tests changed because of this task: three cases of `An_unknown_opponent_is_answered_with_an_error` (a listed user number with another squad number) are now successes; test squad requests name the local user instead of the made-up number 7; `GameGroupTests` builds its server with the shared groups.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Core 271, Server 483, Blaze 144, Data 85, Extract 97, Admin 49); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run, protocol log session `20261204-214447Z-710ed6`, pictures `.local\agent-test\20261204-214447Z\`: Squad Battles, first opponent, lineup, Options opened "Hockey Ultimate Team game setup" (`164902-setup.png`, `165038-setup-after.png` over 100 s later); 2072/60 to 110 and 370 to 400 answered, 707 for 2000000101 (`SQID` 11, `TYPE` 1) three times answered with success; no popup, no crash; one user only, besides the generated CPU opponents. Seen on the screen: "VS", "Select sides", an empty controller entry, no teams; left, right and circle did nothing (`165109-after-input.png`). (3) `net-report.ps1` (strict) on `20261204-214449-845Z.log` exit 0; `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run. (4) `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- The club: backed up before the run (`.local\data\backups\club-20261204-214437Z.db`); the server start moved it to schema 2; afterwards restored from the batch copy, which it had equalled (sha256 32409f03...). `.local\data\group-number.txt` is now 7103, on purpose.
- Result: passes=true.
- For T-130: not written by the server: the 13 settings of 2072/80 into `controllersinfo` `CTST`, any strategy attribute. `controllersinfo` is sent as one `{...}` after 70 (side 3) and 90 (the request's side).
- Next: T-130.

## 2026-12-04 - T-130: Spike, the setup screen and the offline start (agent runs)
- Changed: new `docs\research\R-042-setup-screen-and-start.md`; `docs\protocol.md` (T-130 entry, corrections in the T-116 and T-129 entries); `docs\research\R-039-game-group.md` (dated correction); `feature_list.json` (T-130 passes). No product code, no tracked setting changed.
- Result in short: an offline CPU match started from Squad Battles and gameplay ran (three matches, the last two with no hand steps). Cause of the empty screen: the server writes a list in a group attribute as `[...]]`; the game wants `[...]`. Then needed: 2072/10 `ORDR` 0, `OTMR` 0, `OOGS` 1; replies to 2072/230, 40, 120 (with the attribute `gamesettingsinfo`), 350, 50 (`PLAY_LOCAL_GAME`), 240, 440, 150 (then game state 9); 2148/4114; and a 30722/13 reply without PSN account data while the match is configured. No second user (REQ-054), no emulator or game change, no crash.
- Seen in the match: skaters of the saved lineup and of the chosen opponent, one full 3-minute period and the intermission, pause menu without a popup, quit back to Squad Battles. At quit the game sends 2188/9 `matchRegisterFinish` (for T-118). Not right yet: both teams in the same jersey, skater numbers 0.
- Verified: (1) and (2) R-042 written with the points the step lists. (3) three agent runs, protocol log sessions `20261204-220606Z-630bd8`, `20261204-222617Z-61f79d`, `20261204-225520Z-a1ad6b`, pictures `.local\agent-test\20261204-220610Z\`, `20261204-222621Z\`, `20261204-225523Z\`; `net-report.ps1` (strict) exit 0 for the three emulator logs, `snapshot-game.ps1 -Compare` exit 0; the club was backed up first (`.local\data\backups\club-20261204-220559Z.db`) and restored from the batch copy after the runs (sha256 32409f03..., schema 1 again); the runs used a settings copy under `.local\research\t130`; the running game's memory was read, never written. (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0; `scripts\init.ps1` exit 0 at the start and after the change.
- `.local\data\group-number.txt` went up with the runs, on purpose.
- Result: passes=true.
- For the owner: T-131 proposed in R-042 'Consequences' (about 350 to 500 lines, one task). A few minutes of play with a real controller would settle whether controls and CPU behave normally: in one period most skaters stood still while our side held the puck and nothing was pressed.
- Throwaway server and tools: `.local\research\t130\` (repo, spike.jsonc, solo.jsonc, boot.sh, sb.sh, ready.sh, memr.py).
- Next: T-131.

## 2026-12-04 - T-131: Match, the start of the match (build, manual)
- Changed: `src\Hut.Server\AttributeText.cs` (a list is `[...]`); `MatchSetupReplies.cs` (2072/10 `OOGS` 1, `ORDR` 0, `OTMR` 0; the replies of 2072/40, 2072/50 and 2148/4114); `GameSetupHandlers.cs` (2072/40, 50, 120, 150, 230, 240, 350, 440); `GameSetupAttributes.cs` and `GameManagerHandlers.cs` (whether the open group prepares a match); `LoginHandlers.cs` and `Program.cs` (30722/13 without the console account while it does); `CardHouseHandlers.cs` (2148/4114); `src\Hut.Core\Config\MatchSetupConfig.cs` and `config\hut.jsonc` (new `preview_mmjs`, `preview_mmpc`, `preview_mmsi`, `rivals_info_division`, `rivals_info_wins`, `rivals_info_losses`, `rivals_info_overtime_losses`); `docs\protocol.md`; `feature_list.json` (T-131 passes).
- Tests: written first (`tests\Hut.Server.Tests\GameStartTests.cs`, additions to `MatchSetupConfigTests`). Existing tests changed because of this task: the list form in `AttributeTextTests` and `GameSetupTests`, and `OOGS`, `ORDR`, `OTMR` in `MatchSetupTests`.
- Verified: (1) `dotnet test Hut.sln` all pass without the game (Blaze 144, Core 279, Extract 97, Server 528, Admin 49, Data 85); `dotnet format --verify-no-changes` clean. (2) MANUAL, agent run with the real server, protocol log session `20261204-232109Z-8b052b`, pictures `.local\agent-test\20261204-232109Z\`: hub, Squad Battles, second opponent (Local Bears), difficulty Pro, period 3 minutes, lineup, Options; the setup screen showed our team and the controller, cross readied our side, cross the CPU side; the match was on the ice within 45 s. Skaters named in the pause menu's Game stats and Manage teams: ours all in the saved lineup, the CPU side's all in the squad the server sent for the chosen opponent (checked by script against the logged 707 replies and `catalog.db`). 2188/8 said `DIFF` 2, `PDLN` 3. (3) MANUAL, same run: a whole first period, the intermission and into the second, over 5 minutes of real time with pauses; the CPU side scored; pause menu opened and closed twice, no popup, no crash; one user besides the generated CPU opponents; `net-report.ps1` (strict) on `20261204-232111-739Z.log` exit 0. (4) `snapshot-game.ps1 -Compare` exit 0; no setting changed for the run; club backed up and restored. (5) `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- The match-finished message: the quit (pause menu, Quit, Quit game) sends 2188/9 `matchRegisterFinish`; it, 2188/8 and 9/28 get the default error as before. The game left the group, reloaded Squad Battles and returned to the hub; no popup, hang or retry seen. Nothing is recorded or rewarded (T-118, T-119).
- Seen, not changed: both teams in the same black jersey, skater numbers 0, the CPU team's OFF, DEF, GOA 0 on the setup screen; for most of the first period the picture stayed on our net with few skaters moving while the button sender gave only single presses. Whether controls and CPU feel normal needs play with a real controller (R-042).
- The club: backed up before the run (`.local\data\backups\club-20261204-232054Z.db`); the server start moved it to schema 2; afterwards restored from the batch copy, which it had equalled (sha256 32409f03...), so it is of schema 1 again. `.local\data\group-number.txt` is now 7112, on purpose.
- Result: passes=true.
- Next: T-118.

## 2026-12-04 - T-118: Spike, a played match (agent runs)
- Changed: new `docs\research\R-040-played-match.md`; `docs\protocol.md` (T-118 entry; notes on wire type 7, the T-035 and T-107 entries); `docs\research\R-036-cpu-match.md` (dated correction on config number 133); `feature_list.json` (T-118 passes). No product code, no tracked setting changed.
- Result in short: five Squad Battles matches played to their end and two quit. The score and outcome come in `GameReporting` 28/2 `submitOfflineGameReport` (it uses wire type 7, which our decoder cannot read); it equalled the end screen where pictured. A finished match also sends 406, then the post-game screens ask 4004 and 1101; quitting sends only 2188/9. Refused or unanswered reports are not resent, in the run or the next. With replies to 406, 28/2 (plus notification 28/114), 4004 and 1101 the screens lead back to Squad Battles. A refused 4004 likely ends in "Unexpected error", so our server today probably does that after a finished match.
- Verified: (1) and (2) R-040 written with the points the step lists; the server stop mid-match is determined only as far as the reconnect attempt, and the next session after a game closed mid-match was not run (both marked in the finding). (3) three agent runs, protocol log sessions `20261204-234626Z-a891c9`, `20261205-000516Z-445a37`, `20261205-013922Z-f9c293`, pictures `.local\agent-test\20261204-234630Z\`, `20261205-000520Z\`, `20261205-013927Z\`; `net-report.ps1` (strict) exit 0 for the emulator logs `20261204-234632-540Z.log`, `20261205-000522-886Z.log` and the copy of the third run's live log (`.local\research\t118\emu-run-e.log`); `snapshot-game.ps1 -Compare` exit 0; the club was backed up before the runs and restored from the batch copy afterwards (sha256 32409f03...). (4) `docs\protocol.md` updated; `check-repo.ps1` exit 0.
- The agent was stopped between runs two and three for a PC restart (Windows build 26300); `init.ps1` passed after it.
- NOT CLEAN: in the third run the emulator's picture hung (log: "WaitRegMem spinning"). Close and `Stop-Process` left `nhl24.exe` process 7672 with one thread in a kernel wait; two PowerShell processes of that launch (`run-game.ps1` and its wrapper) wait on it. Only a PC restart removes it. The emulator's network setting it had left on was switched off with `scripts\stop.ps1 -KeepFirewall`; the server is stopped, the firewall rules are applied. No further run was made after the hang.
- Result: passes=true.
- For the owner (R-040): whether T-119 should store win, loss and overtime loss with own rewards; battle points, rank and card statistics are in no task; the PC needs a restart.
- `.local\data\group-number.txt` went up with the runs, on purpose. Throwaway server and tools: `.local\research\t118\` (repo, spike-full.jsonc, boot.sh, match.sh, drive.py, dec.py, check.py).
- Next: T-119.

## 2026-12-04 - WIP T-119: Match, record the result (build, first stage: no game run)
- Changed: `src\Hut.Blaze` (wire type 7, "variable", read as a field; new `TdfVariable`); `src\Hut.Core\Matches\MatchRules.cs` and `Config\MatchConfig.cs` (new), `config\hut.jsonc` section `matches` (mode kinds: 72 unranked, citing the owner and ADR-0011; placeholder rewards win 600, overtime loss 400, loss 300; refusal error 1); `src\Hut.Data` (migration 3, table `match`; `ClubStore.Matches.cs`); `src\Hut.Server\MatchHandlers.cs`, `MatchReport.cs`, `MatchReplies.cs` (2188/8 and 9, 2148/305, 406, 1101, 4004, GameReporting 28/2 with notification 28/114; a login ends an open ranked match); `hut-admin club` lists the matches; `docs\protocol.md`, `AGENTS.md` command table.
- Behaviour: an unranked match left without a result is removed from `club.db` (its number is not given again); a ranked one becomes an abandoned loss. A repeated report is known by its bytes or by no match being open.
- Tests: written for the new behaviour (`TdfVariableTests`, `MatchRulesTests`, `MatchConfigTests`, `MatchStorageTests`, `MatchHandlerTests`, an addition to `ClubCommandTests`). Existing tests changed because of this task: type 7 is no longer an unknown kind (`TdfDecodeTests`, `TdfGenericTests`, `TdfEncodeTests`), and the newest schema is 3 (`LineupMigrationTests`).
- Local check, not committed (`.local\research\t119\replay\`): the requests logged in the three T-118 runs and the T-131 run, sent to the built server on a temporary data folder with a copy of the club from before the batch: it moved to schema 3 after a copy; the five reports were read and recorded as 1-0 (win), 0-5 (loss), 1-0 shootout (win), 0-1 overtime (overtime loss), 0-1 shootout (overtime loss), equal to R-040 section 1; each report's `OPCL` equalled the players stored for the opponent; the quits recorded nothing; coins equalled the ledger.
- Verified: step 1 (`dotnet test Hut.sln`) and step 5 (`check-repo.ps1`, `scripts\init.ps1`). NOT run: the manual steps 2 and 3 and step 4. `.local\data\club.db` untouched (schema 1, sha256 32409f03...).
- For the owner: proposed `docs\design.md` updates are not made (3.6: the score comes from the offline game report, which holds no match number; 3.8 sentence of R-040; 3.10: the `match` table as built).
- The stuck `nhl24.exe` 7672 of T-118 was still there at the start; not touched.
- Result: passes=false.
- Next: the manual stage of T-119, after a PC restart.

## 2026-12-05 - T-119: Match, record the result (build, manual stage; agent runs). M5 gate: a CPU match result is saved
- The owner restarted the PC. The stale `.local\state\agent-test.json` of the frozen T-118 run was cleared with `game.ps1 -Action Close` (no game was running). No code, test or setting change in this stage; `docs\protocol.md` and `feature_list.json` (T-119 passes) updated.
- Verified: (1) `dotnet test Hut.sln` passes (`scripts\init.ps1` before the first launch and at the end). (2) MANUAL, protocol log session `20261205-213721Z-1384d6`, pictures `.local\agent-test\20261205-213722Z\`: Squad Battles against the second opponent (Local Bears), Pro, 2-minute periods, nobody playing. End screen LBR 1 - GGG 0, goal in the 3rd, no overtime; `hut-admin club`: one match, loss 0-1, 300 coins, 10300 = ledger sum. Coin tab +300; Finish game, opponent screen and hub with 10,300, no popup or crash. Game and server restarted (`20261205-215708Z-68dc49`): hub 10,300, the same match. (3) MANUAL: a quit match (2188/9) left no match, coins and the first result unchanged. A match with the opponent 1 goal ahead was cut off by closing the game: nothing was sent; after the next session (`20261205-221042Z-5007e9`, pictures `.local\agent-test\20261205-221042Z\`) it had no score, outcome or coins ("open: no result yet") and the first result and coins were unchanged; it was dropped when the next match was registered, and that one was quit: only the first match is stored. (4) `net-report.ps1` (strict) exit 0 for the emulator logs `20261205-213727-229Z`, `20261205-215712-687Z`, `20261205-220804-475Z`, `20261205-221047-104Z`; `snapshot-game.ps1 -Compare` exit 0; no setting changed; the club was backed up (`.local\data\backups\club-20261205-213708Z.db`) and put back from the batch copy, equal to its state before the runs (schema 1, sha256 32409f03...). (5) `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0; no command changed since the first stage.
- Emulator crash: the third launch (`20261205-220804-475Z`) ended during start-up, before the sign-in, with "Device lost during submit" after GPU waits (exit code -2147483645; log copy `.local\research\t119\emu-devicelost.log`). The process was gone, nothing hung; one further launch ran normally. Cause unknown; not part of this task.
- In the game only a regulation loss was run against the real server; win, overtime loss and shootout rest on the tests and the replay of the T-118 requests (first stage).
- Seen, not changed: both teams in the same black jersey, skater numbers 0; Squad Battles shows 0 battle points and does not mark a played opponent (out of scope, owner).
- For the owner: the proposed `docs\design.md` updates of the first stage are still not made.
- `.local\data\group-number.txt` went up with the runs, on purpose.
- Result: passes=true.
- Next: T-121.

## 2026-12-05 - T-121: Lineups, edit and save (build, manual; agent runs)
- Changed: `src\Hut.Server\CardHouseHandlers.Lineups.cs` (new: 708 save, 802 search over the club's cards), `src\Hut.Core\Lineups\LineupRules.cs` and `CardSearch.cs` (new), setting `blaze.card_house.lineup_refusal_error_code` (1, ours), `hut-admin unhandled` names for 708 and 802. 1022 was already built (T-114).
- Found in the runs and fixed: (1) the search's position groups "FWD" (-2) and "DEF" (-3), which R-037 did not see; the first build answered them with every card. (2) The squad reply (707, and the 708 reply) listed every card of the club in `PLRS` (T-120 and before); the game takes each listed card to be in the lineup, so a removed player got "Substitution error ... already an active player" and could not be added again. It now lists the lineup's cards only; the logo's team still comes from all cards. One assertion of `LineupSquadTests` changed with it (20 cards listed became the 2 in that lineup). (3) "Remove from lineup" empties every position of the card (six for a defenseman), not one. R-037 has a dated correction; `docs\protocol.md` has the T-121 entry.
- Not applied by the search: level, league, handedness, nation, Ability and synergy filters and sorting (the game offers several in its filter list); team, card definition, rating range and ignored cards are applied from the binary's field names, tests only. T-122 builds on this search.
- Not built here: new lineup and make active (708 with `NEWS`, `COPY` or `MACT`) stay unanswered (T-123). A match with a lineup that has empty positions was not run. A refused save cannot be made from the game (tests only).
- Verified: (1) `dotnet test Hut.sln` passes (`LineupSaveTests`, `CollectionSearchTests`, `LineupConfigTests`). (2) MANUAL, four agent runs, protocol log sessions `20261205-224040Z-ddcc32`, `20261205-225232Z-4c1386`, `20261205-225837Z-6171bf`, `20261205-230621Z-625cc0`, pictures `.local\agent-test\20261205-224040Z\`, `-225233Z`, `-225837Z`, `-230621Z`: run 1 swapped LW1 and C1 and saved, removed LD1 and saved, searched substitutes; run 2 (game and server restarted) both kept, DEF search 6 defensemen, and the "Substitution error" above on adding the removed player back; run 3 (fixed build) added him back, FWD search 12 forwards, removed RD1, swapped C1 and RW1, saved; run 4 (restarted) all three kept, RD search 3 with the removed one unmarked. No server error popup and no crash; runs 3 and 4 had no popup but the two "changes were made" questions of the save. (3) `net-report.ps1` (strict) exit 0 for the four emulator logs (`20261205-224044-733Z`, `-225235-386Z`, `-225839-830Z`, `-230623-974Z`), `snapshot-game.ps1 -Compare` exit 0, no setting changed, the club restored from the batch copy (sha256 32409f03...). (4) `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Seen, not changed: a pink colour cast in the game's pictures (as in R-037, likely the emulator's video); an earlier entry in `docs\protocol.md` (T-104) holds two control characters from an unescaped path.
- `.local\data\group-number.txt` was not touched by these runs (no match). Tools: `.local\research\t121\`.
- Result: passes=true.
- Next: T-122.


## 2026-12-05 - Plan: design amendments and T-132
- Owner approved ("continue with next steps and your recommendations"): design 3.6, 3.8 and 3.10 amended to what T-119 built (score from the offline game report, how a repeat is recognised, extra match columns).
- Added T-132 (spike: jerseys and skater numbers, R-043), to be worked on after T-127. Battle points and the Squad Battles rank are left for later planning.
- No product code changed.

## 2026-12-05 - T-122: Lineups, My Collection and card search (build, manual; agent run)
- Changed: `src\Hut.Server\CardHouseHandlers.cs` (799 `getCollectionInfo` and 700 `getAHPrice` answered with empty successes), `src\Hut.Admin\CommandNames.cs` (their names for `unhandled`), `CollectionSearchTests` (799, 700, a card in no lineup is found with the squad reply's fields, no card the club does not own is found). The 802 search is T-121's, unchanged.
- Verified: (1) `dotnet test Hut.sln` passes (in `scripts\init.ps1`). (2) MANUAL, one agent run, protocol log session `20261205-232554Z-0e95e6`, pictures `.local\agent-test\20261205-232555Z\`: My Collection opened empty; its search showed "20 ITEMS" (the club holds 20), pages of 12 and 8; OVR 78 to 78 gave 6, position DEF 6, C 4; item type "Team Information" gave "NO RESULTS FOUND"; selecting a card opened its menu ("Player info" only, not pressed). No error popup, no crash. (3) `net-report.ps1` (strict) exit 0 for emulator log `20261205-232557-310Z`, `snapshot-game.ps1 -Compare` exit 0, no setting changed; the club was backed up (`.local\data\backups\club-20261205-232545Z.db`) and put back from the batch copy (sha256 32409f03..., as before the run). (4) `docs\protocol.md` updated; `check-repo.ps1` (in init) and `scripts\init.ps1` exit 0.
- Search filters still not applied: league, level, handedness, country, trade eligibility, loan type, collection type, synergy, zone and superstar ability. Reasons in `docs\protocol.md` (T-122): the catalog holds no handedness or nation; which card value makes a level, and what our cards count as for the others, is unknown; the game's League list held only "Any", so a league's number was never seen (and a team could not be chosen). A search with only these set returns too many cards. No sort choice was seen in the filter list.
- The tiles My Team and Strategies were not opened. Tools: `.local\research\t122\`.
- Seen, not changed: the pink colour cast in some pictures; the control character in the T-104 entry of `docs\protocol.md`.
- Result: passes=true.
- Next: T-123.

## 2026-12-05 - T-123: Lineups, manage lineups and Ability limits (build, manual; agent run)
- Changed: `src\Hut.Server` (709 list; 708 new lineup, copy or empty, and make active; 710 rename; 712 delete; 5004 empty success; `Util` 9/20 name check passes every text; `CardHouseHandlers*.cs`, `SquadReplies.cs`, `UtilHandlers.cs`), `src\Hut.Data\ClubStore.cs` (`RenameLineup`, `DeleteLineup`), `src\Hut.Admin\CommandNames.cs`, the comment of `lineup_refusal_error_code` in `config\hut.jsonc`, tests (`ManageLineupsTests` new; `LineupStorageTests`, `UtilHandlerTests`). One test of T-121 changed with the behaviour: a save carrying `NEWS`, `COPY` or `MACT` besides its positions was "not answered" while the actions were not built; it is now refused with the settings' error, and nothing changes as before.
- The active lineup: the squad asked without a number (hub, Edit lineup, match setup) and its rating were already the active one's (T-120); tests now cover it after a lineup is made active and after a restart. Starting and recording a match read no lineup of the club. A match with the new active lineup was not played in a run.
- Verified: (1) `dotnet test Hut.sln` passes. (2) MANUAL, two agent runs, protocol log sessions `20261205-235510Z-826dcb`, `20261206-000606Z-88d04b`, pictures `.local\agent-test\20261205-235510Z\`, `20261206-000607Z\`: run 1 copied the active lineup to "hhhhh" (active; swapped, removed a player, saved), made "Main" active, renamed it "kkkkk", created the empty "jjjjj" with "Create new lineup" (opened without error, team bar "OVR: 0"), made "hhhhh" active, deleted "jjjjj", opened Ability limits (popup "No superstars", the game's own message). Run 2, game and server restarted: Edit lineup showed "hhhhh" with the empty LW1 and the swap, Manage lineups named it, the list was "kkkkk" and "hhhhh" with "hhhhh" ticked. No error popup, no crash. (3) `net-report.ps1` (strict) exit 0 for emulator logs `20261205-235513-393Z` and `20261206-000609-653Z`, `snapshot-game.ps1 -Compare` exit 0, no setting changed; the club was backed up (`.local\data\backups\club-20261205-235452Z.db`) and put back from the batch copy (sha256 32409f03..., as before the runs). (4) `docs\protocol.md` updated (T-123 entry); `check-repo.ps1` and `scripts\init.ps1` exit 0.
- Found beyond R-037 (nothing in it turned out wrong): "Create new lineup" without copy sends `COPY` 0 and no lines; the game's script keeps a lineup limit `MaxSquads` whose source and value are unknown; rename allows 5 to 15 characters (script).
- Not run: a match with an incomplete or empty active lineup (a player can now make an empty one active); a refused request (the game offers none; tests only). The My Team and Strategies tiles were not opened.
- Result: passes=true.
- Next: T-124.

## 2026-12-05 - T-124: Spike: Strategies and the My Team tile (manual; agent run)
- Finding: `docs\research\R-041-strategies-my-team.md`. Both screens opened. Strategies had crashed for lack of the cards' player type (`STYL`) and detailed ratings (`ATRT`, 27 per skater, 23 per goalie, all in the catalog); the My Team tile needs one entry in the 2089/2 reply. `STGY` is 182 values by strategy number; all zeros gives "Duplicated roles" on the four power play lines, which blocks leaving the screen until fixed. Two build tasks proposed, not added.
- Verified: (1) and (2) the finding holds question, method, evidence and conclusion with addresses and confidence. (3) one agent run with a throwaway server (`.local\research\t124\`), protocol log session `20261206-002309Z-b47f53`, pictures `.local\agent-test\20261206-002313Z\`: Strategies edited, saved and shown again; My Team tile, Player Stats, player info and Audio Settings opened; no crash. `net-report.ps1` (strict) exit 0 for emulator log `20261206-002315-572Z`, `snapshot-game.ps1 -Compare` exit 0, no setting changed; the club was backed up (`.local\data\backups\club-20261206-002306Z.db`) and put back from the batch copy (sha256 32409f03..., as before). (4) `docs\protocol.md` updated; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- No product code changed. "Delete team" (triangle on the My Team screen) was not pressed.
- Result: passes=true.
- Next: T-125.

## 2026-12-05 - T-125: Packs: definitions, drawing, storage and services
- Built, no game messages (T-126 and T-127 build those): config section `packs` (`config\hut.jsonc`; all placeholders, owner 2026-12-03): card pool (NHL teams with portrait), four rating bands with a quick-sell value each (0: 50, 80: 100, 85: 300, 90: 1000), packs 11 (3 cards, 750 coins), 12 (5, 2000), 13 (5, 7500), coin prices only. `Hut.Core\Packs` (`PackConfig`, `PackDraw`: no player twice in a pack; a band with too few players refuses the purchase). Schema 4: `card.pile` (inbox, collection), `club.last_card` (card numbers are never taken twice), `pack_open` (unique ticket, never given twice, opened time, drawn cards in `cards_json`; they become `card` rows, in the inbox, at opening). `ClubStore.Wallet.cs` is the one place that changes coins and ledger together (match rewards use it too); ledger kinds `pack_purchase`, `quick_sell`. `Hut.Data\PackService.cs` and `QuickSellService.cs`. `hut-admin club` prints the inbox marks and the unopened packs with their cards. Design 3.10 has a "Built in T-125" note.
- Fixed on the way, found by a failing-migration test of this task: adding a column with a CHECK made SQLite return rows, after which `ExecuteNonQuery` lost the errors of the later statements, so a half-failed migration was committed. The migration runner now reads every result of a script. Migrations 1 to 3 add no such column.
- Two tests of T-120 and T-119 changed with schema 4: their "rows unchanged" comparisons now expect the new `pile` and `last_card` columns.
- Verified: (1) `dotnet test Hut.sln` passes without the game (1444 tests), including the property tests (random operation sequences keep coins equal to the ledger; random pack definitions) and every case of the step; migration tested from made-up clubs of version 1 (whole chain) and 3. Also on a copy of the batch club in a temporary folder with the real catalog: 20 cards, all in the collection, coins, ledger and lineup unchanged; each shipped pack bought, opened and sold there; 200 draws per pack succeeded. (2) The `packs` settings carry the placeholder comment citing the owner's decision of 2026-12-03; `check-repo.ps1` and `scripts\init.ps1` exit 0.
- No game run (no manual step), the real server was not started: `.local\data\club.db` is unchanged (version 1, sha256 32409f03...). Game folder unchanged (`snapshot-game.ps1 -Compare`).
- For T-126 and T-127: the server does not use the services yet; the collection search and lineup save still take every card of the club (inbox filtering is T-127's). The starter pack's 401 sends `ENT` 0 and `PTYP` 1001 (R-029); tickets are above 0. Quick sell checks lineup positions only, not cards named in a lineup's stored Ability activations (`ABTY`; none can be activated today).
- Result: passes=true.
- Next: T-126.

## 2026-12-05 - T-126: Packs: store, buying, opening, unopened packs (manual; agent runs)
- Built: 808 (the packs of the settings, coin price only, `DIME` and `PREC` 0, no points list), 2067/17 (`Hut.Server\CommerceHandlers.cs`, empty consumables), 412 (coins only, else refused; too few coins 329828), 401 with a ticket (the stored cards with `PRIC`; once; a pack the catalog cannot show stays unopened), 413, `NUPK` and `NMUA` in 301 (`CardHouseHandlers.Store.cs`, `StoreReplies.cs`). New settings `blaze.card_house.store` (`open_packs`, true; two error codes).
- One thing of T-127 built because the opening screen needs it: 307 to the collection (`DTYP` 7) with an empty success, any other destination refused. The opening screen has no back button (its script switches the back action off) and closes only when no card is left on it. Left for T-127: 414, 403, "Auction item", trade pile, `PRIC` on 707, 802 and 414, the collection search and lineup save still taking inbox cards. Until then "Quick sell" and the Item inbox should end in "Failed to retrieve data" and the main menu with nothing changed (not chosen in these runs).
- Verified: (1) `dotnet test Hut.sln` passes without the game, with the new `StoreTests` and `StoreConfigTests`. (2) Run A, real server, tracked settings, protocol log `20261206-012010Z-6b1cd2`, pictures `.local\agent-test\20261206-012010Z\`: store showed the three packs with coin prices only; Basic Pack bought, coins 10,000 to 9,250, three cards equal to those `hut-admin club` showed; all sent to the collection; Gold Pack bought, 1,750, five cards equal to the stored ones; sent to the collection; Gold Pack again: popup "Insufficient coin balance", `hut-admin club` output identical before and after. "Purchase NHL Points" never selected or pressed. (3) Run B with a copy of the settings under `.local\research\t126\off\` (`open_packs` false), log `20261206-013017Z-2ae75d`: Basic Pack bought (1,000 coins), 401 refused, "Failed to retrieve data", one unopened pack with three stored cards. Game and server stopped. Run C, tracked settings, log `20261206-013419Z-40e09f`: Unopened packs showed 1; "Open now" revealed exactly the stored cards; after sending them to the collection "You have no unopened packs". (4) `net-report.ps1` (strict) exit 0 for emulator logs `20261206-012013-242Z`, `20261206-013023-499Z`, `20261206-013422-148Z`; `snapshot-game.ps1 -Compare` exit 0; tracked settings unchanged for the runs (the copy was under `.local\`); club backed up (`.local\data\backups\club-20261206-012000Z.db`) and put back from the batch copy (sha256 32409f03..., as before). (5) `docs\protocol.md` updated (T-126 entry); dated addition to R-038 (nothing in it turned out wrong); `check-repo.ps1` and `scripts\init.ps1` exit 0.
- No crash, no emulator video fault. The saved club's 10,000 coins were enough; no coins were added.
- Seen, not part of the task: card pictures keep the pink colour cast; every card says "BRONZE" whatever its rating (our one `card_grade`); a card of a player already owned carries no duplicate mark (`DUPL` not sent). Cards from packs still lack `ATRT` and `STYL` (R-041).
- Result: passes=true.
- Next: T-127.


## 2026-12-05 - Plan: T-133 to T-135
- Owner approved ("yes") the two fix tasks R-041 proposes, with one fixed player type for now (T-133 My Team tile and detailed cards, T-134 default strategies), and a spike on a match with an incomplete lineup (T-135, R-044).
- Order after T-127: T-133, T-134, T-132, T-135. Work stops for the night after T-126 (owner).
- No product code changed.
## 2026-12-06 - T-127: Packs: item inbox, collection, quick sell, auction refusals (manual; agent runs)
- Built: 414 (the item inbox: the revealed cards not yet sent to the collection, with `PRIC`; deck 6 only), 403 (quick sell, all or none in one transaction, answered with `CID`, `CRED`, `NMUA`; a card of any lineup gets error 198756, new setting `blaze.card_house.store.active_card_error_code`; unknown cards and bad requests the refusal error), `PRIC` on every card of 707, 802 and 401 (also the starter pack) as well as 414 and the opening, and the collection search (802) lists the collection pile only. 700 and 307 to the collection were there (T-122, T-126); any other 307 destination, "Send to trade pile" included, stays refused. The store handlers are in `CardHouseHandlers.Store.cs`, the replies in `StoreReplies.cs`.
- Decision on the inbox cards: the search hides them (R-038 sections 2 and 7: they are not in My Collection until sent); the lineup save still accepts any card the club owns (owner decision 4 of 2026-12-03) and the game cannot send an inbox card there.
- Verified: (1) `dotnet test Hut.sln` passes without the game: new `InboxAndQuickSellTests` (inbox content and paging, a restart, sale credit and answer, several cards, lineup card refused with nothing changed also inside a mixed list, unknown or unopened card, the game's price ignored, trade pile and other destinations refused, `PRIC` on every list, the search hiding inbox cards) and `StoreConfigTests`. The starter pack card test now expects `PRIC`. (2) Run A (real server, tracked settings, protocol log `20261206-132347Z-45cb78`, pictures `.local\agent-test\20261206-132347Z\`): Silver Pack bought (10,000 to 8,000), opened, "Auction item" showed the game's "Auction House disabled" popup and returned; "Send to trade pile" showed the same popup and sent nothing; one card sent to the collection (307), one quick-sold from the opening screen (menu said 50, coins 8,000 to 8,050, 403 answered, the card left), a second card sent; the game was closed with two cards still on the opening screen. (3) Run B after a restart of game and server (log `20261206-133120Z-184c4a`): the Store tab and the Item inbox tile showed 2, 414 listed the two cards, the menu showed Quick sell 100; one quick-sold (8,050 to 8,150), the other sent to the collection, "Inbox empty"; My Collection (802) showed 23 items and the three sent cards on page 2; a lineup card offered only "Player info". `hut-admin club` agreed with the screens after each run (coins and ledger sum equal). (4) `net-report.ps1` strict OK and `snapshot-game.ps1 -Compare` unchanged in both Close outputs. "Purchase NHL Points" was never selected, no square on the store screen, no move down to that tile. My Team and Strategies were not opened.
- The saved club was backed up first and restored from `.local\batch-m5\club-before-batch.db` (sha256 32409f03...). No setting was changed for the runs.
- Not checked in the game: the error 198756 popup (the game does not offer a lineup card for sale; tested without the game), several cards at once (multi-select, L3), more than 20 cards in the inbox (paging).
- Seen, not part of the task: card pictures keep the pink colour cast; every card says "BRONZE".
- Result: passes=true.
- Next: T-133.


## 2026-12-06 - T-133: Screens: the My Team tile and detailed cards (manual; agent runs)
- Built: `DetailedRatings` in `Hut.Core\Starter` (the 27 skater and 23 goalie places of R-041, catalog `c_*` names, 0 for a missing value), `CardPlayer.Detailed`, `ATRT` and `STYL` in `PlayerCards` (the one place that makes cards, so 707 own and opponent, 802, 401 starter and opened, 414 all carry them), new setting `blaze.card_house.player_type` (1, placeholder, owner's decision of 2026-12-05), `ContentReporterHandlers` (2089/2: one entry of zeros).
- Tests: new `DetailedCardTests` (13): 2089/2, every reply kind above with the catalog's values in R-041's order, the type from settings, a missing value is 0 and the list keeps its length, range of the setting, the project file's comment names the decision. `MadeUpCatalog.Pool` has an option for detailed ratings.
- Verified: (1) `dotnet test Hut.sln` passes without the game. (2) Agent runs with the real server and tracked settings (protocol logs `20261206-135141Z-1274e0`, `20261206-135536Z-a7bcc8`, pictures `.local\agent-test\20261206-135145Z\` and `20261206-135539Z\`): Strategies opened (no crash; leaving it shows "Duplicated roles" as before, left to T-134, game closed); My Team tile opened with Player Stats; Player Stats card shows C/DFD/LH; Edit lineup, R3 player info of one skater: all 24 shown values equal the catalog (query of catalog.db); a Squad Battles match started, the clock ran, quit worked. (3) `net-report.ps1` strict and `snapshot-game.ps1 -Compare` exit 0 after each run; no setting changed; the club was restored from `.local\batch-m5\club-before-batch.db` (sha256 32409f03...).
- Match: skaters looked the same as before the change: in three pictures 40 seconds apart, two of the four skaters in view stood at the same place, the others moved a little; same black jersey on both teams and number 0 seen. So `ATRT` did not visibly change the skaters (a few pictures only; not proof either way).
- Not reached: R3 on the Player Stats screen did not open player info this time (no hint in the footer; the T-124 run had it, cause unknown); a goalie's info page; STYL on goalies in the game.
- Result: passes=true.
- Next: T-134.

## 2026-12-06 - T-134: Screens: default strategies, strategy list check, name order (manual; agent runs)
- Built: setting `blaze.card_house.default_strategies` (182 whole numbers, placeholder by the owner's decision of 2026-12-05, comment cites it; left out = the same set from `LineupShape.PlaceholderStrategies`; length checked at load), `LineupShape.StrategyValues`, `LineupFields.Kept(values, defaults)` (a lineup with no kept STGY is sent the set, kept values as received), a 708 whose STGY is not a list of 182 integers is refused with the lineup refusal error and changes nothing (also with NEWS), and STRD is sent first name then last name.
- Distinct roles: R-041 section 4 plus the T-124 saves: 127, 141 = 1 and 156, 171 = 2 (all other entries 0) was exactly what the game saved when its screen stopped reporting duplicated roles. In this run the screen opened with that set, was left with no error, and the game's own save kept it (182 values; changed starting line 75 and Carry/Dump 12 saved beside them).
- Reversed names: cause found. The game's screen data writes STRD entry 0 to FirstName and entry 1 to LastName (code 0x4020da3 to 0x4020ddb); R-029 had it the other way. With first name first the Strategies lineup, Player Stats, Edit lineup cards, My Team tile and My Collection all show the right names (the card faces and the My Team tile were right with either order). Not looked at: opponent squad screens, pack opening, inbox. Dated notes in R-041 and R-029, corrections in docs/protocol.md.
- Verified: (1) `dotnet test Hut.sln` passes without the game (new tests in LineupSaveTests and LineupConfigTests; two STRD order assertions changed). (2) Agent runs with the real server and tracked settings: logs `20261206-141956Z-2d8169` (Strategies left without error on the lineup that never saved strategies, change of starting line and Carry/Dump, goal horn changed in My Team, Audio Settings: 708 AUGH 22), `20261206-142601Z-00cf52` (after a restart of game and server: Line 2, Carry/Dump and the horn "Arizona Coyotes" still there), `20261206-143018Z-268904` (names with the new order). Pictures in `.local\agent-test\20261206-141956Z\`, `20261206-142601Z\` and `20261206-143018Z\`. Triangle on My Team never pressed. (3) `net-report.ps1` strict and `snapshot-game.ps1 -Compare` exit 0 in each Close output; no setting changed; the club was backed up first and restored from `.local\batch-m5\club-before-batch.db` (sha256 32409f03...).
- Result: passes=true.
- Next: T-132.

## 2026-12-06 - T-132: jerseys, skater numbers and the odd colours (spike)
- Agent: Claude, five game runs on a throwaway server (.local/research/t132/); no product code changed.
- Found: jerseys come from the squad reply (JERH/JEHA home, JERA/JEAA away; unset = team 0 jersey 0,
  the same dark jersey for both); skater numbers from the cards' JERS/JERO (unset = 0). Server replies
  alone set both (confirmed in runs). The roster has a number for every player (not in catalog.db yet).
  ATRT/STYL unrelated. The pink/green colours: the game's accessibility option "Color blindness" is on
  Tritanopia in this PC's save (set on 2026-12-03 during T-108); with Default every picture is normal.
  I changed it to Default for one match and back; it is as found.
- Docs: docs/research/R-043-jerseys-numbers.md, docs/protocol.md (T-132 entry). Proposed build tasks
  (not added): extraction of numbers and jersey table (200-350), server fields (200-350), optional club
  jersey choice.
- Checks: net-report (strict) and snapshot-game -Compare pass in each Close; club backed up first and
  restored from .local/batch-m5/club-before-batch.db (sha256 32409f03...); game and server stopped.
- Result: passes=true.


## 2026-12-07 - Plan: T-136 and T-137
- Owner approved ("Yes to all decisions"): the two jersey build tasks of R-043 (T-136 extraction, T-137 server), the club's jersey team as a placeholder in config, and setting the game's "Color blindness" option back to Default (to be done in the T-137 game run).
- Order from here: T-136, T-137, T-135.
- No product code changed.

## 2026-12-07 - T-136: jerseys, extraction
- Agent: Claude. No game run.
- Built: `catalog.db` format version 2: `player.jersey_number` (roster `jersey`, 1 to 99, else empty) and table `stock_jersey` (team_id, jersey_index, is_default, is_light, style, variant) from `stockteamjerseys` (its team column is `teamid`). `hut-extract` and `check` print both counts; the server, `hut-admin` and `check` refuse version 1 with the usual message. The server does not read the new data yet (T-137).
- Verified: `dotnet test Hut.sln` (new made-up-data tests); extraction from the installed game: 9067 jersey numbers, 2278 stock jerseys, content hash d17591f5...; players, attributes and teams identical to the old catalog; all 20 card ids of the saved club present; `hut-admin club` reads it. `snapshot-game.ps1 -Compare`, `init.ps1`, `check-repo.ps1` exit 0. `club.db` unchanged (sha256 32409f03...).
- Old catalog kept at `.local\t136\catalog-v1-before.db` (sha256 d45e5ea2...).
- Result: passes=true.
- Next: T-137 (510 of the 531 teams have both a default dark and a default light jersey).

## 2026-12-07 - T-137: jerseys, the server sends them
- Agent: Claude. One agent game run with the real server.
- Built: every card carries JERS and JERO from catalog.db (0 where none); every squad (own and opponent) carries JERH, JEHA, JERA, JEAA: default dark at home, default light away. Club team: `blaze.card_house.jerseys.club_team` (placeholder, 11), opponents: their logo's team, teams without both jerseys: `fallback_team` (0). Home and away can therefore never be the same jersey. New rule `src\Hut.Core\Jerseys\JerseyRule.cs`; CatalogReader reads jersey numbers and stock jerseys.
- Tests: `dotnet test Hut.sln` passes (new made-up-data tests; four existing tests that list the exact fields got the new ones added).
- Run (protocol session `20261207-171444Z-8277cf`, pictures `.local\agent-test\20261207-171445Z`): My Team tile shows both club jerseys (triangle not pressed). Squad Battles first opponent: we were AWAY in the light jersey, the CPU HOME in its dark one; numbers on the ice for both sides, and our goalie's, equal catalog.db. The club at home was not seen. Match quit.
- Extra, owner approved, not part of the verification: the game's "Color blindness" option was set from Tritanopia to Default and LEFT on Default; the picture `121836-back2.png` shows normal colours. No other game setting changed.
- Checks: net-report (strict) and snapshot-game -Compare exit 0; club backed up first and restored from `.local\batch-m5\club-before-batch.db` (sha256 32409f03...); game and server stopped, firewall rules kept.
- Learned: R-043 note of 2026-12-07 (jersey asset likely `jersey_index`; unknown numbers still untried).
- Result: passes=true.
- Next: T-135.

## 2026-12-07 - T-135: a match with an incomplete lineup (spike)
- Agent: Claude, two agent game runs with the real server; no product code and no setting changed.
- Found: the game blocks a match itself when any even-strength place (forwards, defense, both goalies) is empty, naming the places; an empty lineup likewise; no crash, nothing sent. With all special-team places empty a match was played to the end (overtime, shootout) and recorded (overtime loss 0-1, 400 coins). No penalty occurred, so a power play with empty units is unknown. The server needs no change.
- Docs: `docs/research/R-044-incomplete-lineup.md`, `docs/protocol.md` (T-135 entry).
- Runs: protocol logs `20261207-173538Z-dce6f8` and `20261207-181219Z-e1cd95`, pictures `.local/agent-test/20261207-173539Z` and `20261207-181219Z`. The lineups were set partly in the game and partly by writing club.db.
- Emulator: run 1 ended by itself with a video assertion ("Failed allocating buffer") at a picture with overlays; retried once. In run 2 pictures stopped being written after the last result; closed normally (exit code 0).
- Checks: net-report (strict) exit 0 for emulator logs `20261207-173541-367Z` and `20261207-181222-246Z`; snapshot-game -Compare exit 0; club backed up first and restored from `.local/batch-m5/club-before-batch.db` (sha256 32409f03...); game and server stopped, firewall rules kept.
- Not run: "Auto fill" (the server does not answer it; likely an error popup), "Edit lines" from the message.
- Result: passes=true.
- Next: the batch is done.


## 2026-12-07 - Plan: T-138
- Owner play test: on the penalty kill, in HUT only, nobody of ours takes the faceoff and the centre stands inside another skater. Owner approved a task to find and fix it ("you can add the 138 task").
- No product code changed.


## 2026-12-07 - Plan: T-139
- Owner: "Yes its 60 in game. Try to do 144." Added T-139 (spike: a higher frame rate).
- No product code changed.

## 2026-12-07 - T-139: a higher frame rate (spike)
- Agent: Claude, four agent game runs with the real server; no code, patch or emulator change.
- Found: emulator setting `GPU.vblank_frequency` 60 to 144 gives about 108-118 frames a second in play (was 60) and 144 in menus; the game clock against real time is unchanged (Squad Battles 9.98 vs 9.996 game seconds a second). A steady 144 is not reached.
- KEPT, outside the repository: `.local/emu/user/config.json` `vblank_frequency` = 144. Undo: set it back to 60.
- Not judged: how it feels to play, sound, the 60 Hz screen, full screen, a whole match.
- Docs: `docs/research/R-046-frame-rate.md`.
- Runs: pictures `.local/agent-test/20261207-192144Z`, `192845Z`, `193813Z`, `194728Z`. The first two entered Play Now (CPU against CPU), not HUT, because the title screen ignores pad_down: at the title press cross, then r1 (Online tab), then cross for HUT.
- Checks: net-report (strict) and snapshot-game -Compare exit 0 after every run; club put back from `.local/owner-test/2026-12-07/` (sha256 d34480c5...); game and server stopped, firewall rules kept.
- Result: passes=true.

## 2026-12-07 - WIP T-138: the penalty kill faceoff
- Agent: Claude. No game run, server not started, saved club untouched.
- Likely cause (not confirmed): our strategy values were 0 for "which card stands at which faceoff spot" on every penalty kill and power play line, so every spot named the line's first card.
- Built: default values give each spot its own card (config and code); saved lines whose spots are all 0 are sent with the defaults (storage unchanged); opponent squads carry the values. Tests added; one existing exact-field list got STGY.
- Docs: `docs/research/R-045-penalty-kill-faceoff.md`, `docs/protocol.md` (T-138 entry). Working notes `.local/research/t138/notes.md`.
- Result: passes=false.
- Next: the owner plays a match with this server, takes a penalty and pauses at or after the faceoff.

## 2026-12-07 - WIP T-138: second fix after the owner's run
- Agent: Claude. No game run by this agent, server not started, saved club untouched.
- The owner's run with the first fix: still broken (protocol session `20261207-203303Z-5b63d4`).
- Found: the match never got our strategies (the server did not send the attribute `strategiesinfo_<side>`), and the first fix had wrong power play numbers.
- Built: the attribute is sent; faceoff numbers taken from the game's strategy tables. Tests added.
- Docs: R-045 (correction), `docs/protocol.md`.
- Result: passes=false.
- Next: a match with this server; look at "Edit faceoff positions" from the pause menu and at a penalty kill faceoff.


## 2026-12-07 - T-138: the penalty kill faceoff fixed
- Confirmed by an agent run (match Strategies screen, session 20261207-211957Z-5795ba) and by the owner playing (session 20261207-230512Z-026cfc): "the faceoff issue is resolved".
- Cause: the match never got our strategies (strategiesinfo_<side> was not sent), and the default faceoff positions were zero.
- After the owner's run: net-report (strict) and snapshot-game -Compare exit 0, no setting changed; the club was put back to the copy taken before the launch (no result or change of the owner's was in the difference, only an unfinished match). The penalty was drawn by the owner.
- Result: passes=true.


## 2026-12-07 - The desktop shortcut starts HUT
- Owner: "fix the shortcut." scripts/play.ps1 now runs run-game.ps1 with -Network -Identity, so the network is on (loopback guard, firewall) and the local user is signed in; run-game switches it off afterwards and runs its checks. Closes the note that play.ps1 started the game offline. No new feature_list entry.
- tests/scripts/play.Tests.ps1: the stand-in emulator now checks both switches and writes a log; its cleanup retries, as removing the stand-in sometimes failed with "access denied".
- Not run with the real game or through the shortcut itself.

## 2026-12-08 - Plan: T-140, start of Milestone 6
- Owner: "Please continue development using sequential sub agents". Added T-140 (spike: the Rivals screen). The other M6 tasks are planned from its finding, with the owner.
- No product code changed.

## 2026-12-09 - T-140: the Rivals screen spike (agent runs)
- Spike, finding in docs/research/R-047-rivals-screen.md. Six agent game runs with a throwaway server under .local/research/t140 (never committed); the PC crashed twice in between. Protocol log sessions: 20261208-172239Z-e79cbb, 20261208-172853Z-a9802e, 20261208-174020Z-abe530, 20261208-174640Z-ac77e6, 20261209-133302Z-c88f9a, 20261209-135423Z-9093f4.
- Found: the Rivals screen opens and shows division, skill rating and tiers with server replies; a server-supplied CPU opponent reaches the Rivals setup screen (the game loads our squad). The match does not start yet: configure game fails after Ready (popup 9999), cause not identified. No memory patch or emulator change was tried. A first build task is a small spike to find the failing check.
- Checks: net-report strict and snapshot-game -Compare exit 0 after every run; club.db unchanged (sha256 06997d2d...), no restore needed; game and server stopped, firewall rules kept.
- passes set to true for T-140 (the finding and its verification steps are met; the question was answered as "not yet", for the owner to decide).

## 2026-12-09 - Plan: T-141 (the Rivals configure-game spike)
- Owner approved option (a) of R-047 ("Do a"). Added T-141 (spike: find the failing check in configure game). The later Rivals tasks still need the owner's approval each.
- No product code changed.

## 2026-12-09 - T-141: the Rivals configure-game failure (spike, agent runs)
- Spike, finding in docs/research/R-048-rivals-configure-game.md. Six game launches, eight Rivals setups and three Squad Battles comparisons, with a throwaway server under .local/research/t140 (never committed) and a read-only Frida look at the running game (temporary hooks on the game's error builder, job completion, cancel; scripts under .local/research/t141, never committed). No emulator change, no patch.
- Found: the popup is not a failed check. The game raises no setup error of its own; a setup job never finishes after the game-settings defaults (Squad Battles goes on in under 40 ms, Rivals idles 1.1 s) and the game cancels it about 1.5 s after the last reply and leaves the group. R-047's "missing away team info" is not raised. "Get seed failed" and "Get game attributes failed" are harmless (also in Squad Battles). Answering 4100 and 4102 with content and changing the game style did not help. No server reply found that fixes it; cause of the stall not determined.
- Protocol log sessions: 20261209-194301Z-f8b8c5, 20261209-200323Z-68b71f, 20261209-200822Z-730f5c, 20261209-203044Z-95e883, 20261209-203626Z-d802e0, 20261209-204155Z-109645.
- Checks: net-report strict and snapshot-game -Compare exit 0 after the runs; the Squad Battles runs changed the club, restored each time with Hut.Admin restore from club-before-t140.db, final sha256 06997d2d... (the owner's); game and server stopped, firewall rules kept, emulator network switch off.
- Proposed next tasks (not added): a tracing spike that logs job starts as well, then, if it is the player's side, a side-swap spike. The owner decides.
- passes set to true (finding written, exact point recorded, no emulator change, checks done); the question itself ends as "not determined".

## 2026-12-09 - Plan: T-142 and T-143 (Rivals spikes after R-048)
- Owner approved the two spikes proposed in R-048 ("Yes, do your recommendations, use sub-agents"): T-142 (the player as the away side), then T-143 (the job that never ends) only if T-142 does not start the match.
- No product code changed.

## 2026-12-09 - T-142: Rivals with the player as the away side (spike, agent runs)
- Spike, finding in docs/research/R-049-rivals-away-side.md. Two game launches, three Rivals setups with a throwaway server under .local/research/t140 (never committed; server-written controller side and team, lines, strategy attributes turned round) and a read-only Frida job log on one setup (closed before the game was closed). No emulator change, no patch.
- Found: the server can make the game take the away side (its own ready then goes out for side 1), but the Rivals setup stalls exactly as before (same requests, same 1.1 s silence, same cancel, popup 9999). The side is not the cause. R-048's note that Squad Battles is away was a coincidence: a Squad Battles match starts with the player home too (session 20261209-203044Z-95e883). One variant of mine (ready flags also turned round) was a mistake and blocked at Ready; recorded. The match did not start; no 2188/8 or 28/2. T-143 is needed.
- Protocol log sessions: 20261209-211713Z-9371af, 20261209-212216Z-712ff4. protocol.md updated (and the side sentence of T-141 corrected).
- Checks: net-report strict and snapshot-game -Compare exit 0; club.db unchanged (sha256 06997d2d..., no restore needed, Rivals only); game and server stopped, firewall rules kept, emulator network switch off; t140.json put back.
- passes set to true (finding written, runs done, no patch).

## 2026-12-09 - T-143: the Rivals setup step that never finishes (spike, agent runs)
- Spike, finding in docs/research/R-050-rivals-stalled-job.md. Twelve game launches, fourteen Rivals setups and two Squad Battles comparisons with a throwaway server under .local/research/t140 (never committed; switches mmrl and creategame and five small handlers) and read-only Frida hooks (scripts hook3.js to hook9.js under .local/research/t141, closed before every game close). No emulator change, no memory patch.
- Found: the Rivals settings step waits for the data job online-session:game-attributes:info:get, which the game adds only for online game types (Rivals 67; Squad Battles 72 is not online). It fails ("Get game attributes failed.", the second such error in Rivals) because the game's network session has no current game, so the settings write and the later jobs (starting lines) never start; the game cancels after 1.5 s. A server-reply route exists: without PLAY_LOCAL_GAME in the 2072/50 reply the game makes its own game (4/1 createGame, 2072/10 mode 0, 4/65, 4/15, 2072/490 migrateInfo); answered (490 needs the attribute-version reply, an empty success leaves the game waiting), the game moves into the new game and then stops at "MatchmakingMatch::CreateStart() ... already in progress". The match did not start; no 2188/8 or 28/2 in Rivals. Whether that route is acceptable under REQ-054 is the owner's decision; option (b) of ADR-0009 (stay with Squad Battles) remains.
- Protocol log sessions: 20261209-214154Z-1929f7, 20261209-215130Z-745947, 20261209-220822Z-1dbfd3, 20261209-221330Z-d67f9e, 20261209-221846Z-bb7ec6, 20261209-222349Z-12c90b, 20261209-222843Z-41261a, 20261209-223345Z-3f7a5d, 20261209-223920Z-71c8a5, 20261209-224504Z-7962a7, 20261209-225009Z-2e2b33, 20261209-225508Z-fb2511. protocol.md updated.
- Checks: the club was changed by the two Squad Battles matches and put back each time (Hut.Admin restore from club-before-t140.db, sha256 06997d2d... at the end); net-report strict and snapshot-game -Compare exit 0; one launch ended with a lost graphics device (exit code -2147483645, no network or game-folder finding); game and server stopped, firewall rules kept, emulator network switch off; t140.json put back.
- passes set to true (finding written, runs done, no patch or emulator change).

## 2026-12-09 - Plan: T-144 (the Rivals create-game route)
- Owner approved the create-game route of R-050 ("Do 1."): our server answers the game's own create-game chain with a group of one user; no other console or player, the opponent stays a CPU side (REQ-054). Added T-144.
- No product code changed.

## 2026-12-09 - T-144: the Rivals create-game route (spike, agent runs; passes stays false)
- Spike, finding in docs/research/R-051-rivals-create-game.md. Five game launches with a throwaway server under .local/research/t140 (never committed; patches under .local/research/t144) and read-only Frida hooks in some runs. No emulator change, no memory patch.
- Found: a Rivals match starts and plays its first period against our CPU team with server replies only: the second 2072/50 (in the created game) answered with "play a local game", and no pre-game state change sent for that game (else a 30 s setup timer ends the match with "Lost connection"). The 1st intermission opens when 4101 is answered; after Resume the game stays on a loading screen. No result is reported (no 406 or 28/2). The match does not finish.
- passes left FALSE: verification step 4 asks for a strict net-report exit 0 after any game run. One run (emulator log 20261209-235719-265Z), with a peer-to-peer topology in our reply, made the game try a UDP broadcast to 255.255.255.255:9999; the guard refused it, nothing left the PC, and the report of that log exits 1. The four other logs exit 0. The setting is recorded as never to be sent. The other four verification steps were met. The owner decides whether to accept.
- Also: the same run's game crashed while a hook script loaded. Later, closing a Frida session hung twice (30 minutes each); the session listed no scripts (hooks removed) before the game was closed.
- Protocol log sessions: 20261209-235016Z-c16750, 20261209-235713Z-8b2857, 20261210-001220Z-d1dc72, 20261210-011940Z-651b15, 20261210-013343Z-aa0183. protocol.md updated.
- Checks: club changed by three started matches and put back each time (Hut.Admin restore from club-before-t140.db, sha256 06997d2d... at the end); snapshot-game -Compare exit 0; emulator network switch off; game and server stopped, firewall rules kept; t140.json put back.

## 2026-12-10 - Plan: T-145, ADR-0009 amended
- Owner answered after R-051: one more spike (T-145, the intermission, one session); the ADR-0009 addition for a one-user created game is approved and written; T-144 stays passes=false.
- No product code changed.

## 2026-12-10 - T-145: Rivals past the intermission (spike, agent runs)
- Spike, finding in docs/research/R-052-rivals-intermission.md. Nine game launches (eight Rivals with the throwaway server under .local/research/t140, one Squad Battles comparison on the real server), read-only Frida hooks in seven of them (scripts under .local/research/t145, never committed). No emulator change, no memory patch.
- Found: the "loading screen" is the match still paused. Resume (or circle) only closes the pause menu; the menu never calls the game's resume function, which it does call in Squad Battles. The same happens when pausing in the middle of a period, so no Rivals match can be finished. Why the menu (a script in the game files, not read) takes that path is not determined.
- Tried with server replies, no change: telling the game it is "in game" (state 131) at match start; refusing 4101.
- Not reached: the end of a match. Reported: 2188/8 (mode 73) and 305 at the start, 2089/4 and 4101 each time the pause menu opens. No 406, 28/2, 4004 or 1101.
- One run (emulator log 20261210-190106-138Z) the game crashed while a large hook script loaded; its network report and game-folder check passed. Closing the Frida session after the game had exited did not hang.
- Protocol log sessions: 20261210-184010Z-37a40d, 20261210-185049Z-4c2f05, 20261210-190056Z-748cb0, 20261210-190856Z-61ff92, 20261210-191819Z-1365fa, 20261210-192711Z-8837bf, 20261210-193455Z-cc99a3, 20261210-194056Z-16bb88, 20261210-194703Z-c58bb5 (Squad Battles). protocol.md updated.
- Checks: strict net-report exit 0 for all nine emulator logs; snapshot-game -Compare exit 0; club changed by the started matches and put back after every run (sha256 06997d2d... at the end); t140.json put back; emulator network switch off; game and server stopped, firewall rules kept; check-repo and init.ps1 exit 0.
- Open decision for the owner: keep Squad Battles as the match mode (recommended), one more spike reading the pause menu script, or allow a memory change (R-052, "Proposed tasks"). No tasks added. T-144 stays passes=false.
- passes set to true (finding written with confidence per claim, runs done up to the blocking point, no patch).

## 2026-12-10 - Plan: T-146 (how the nhl24pc online-play repositories do it)
- Owner, after R-052: "No, figure it out. Find out how this repo does it, use sub-agents" (github.com/TannerHollis/nhl24pc). Added T-146 (read-only research of it and of the same account's nhl24-online).
- No product code changed.

## 2026-12-10 - T-146: how the nhl24pc online-play repositories do it (spike, source reading)
- Spike, finding in docs/research/R-053-how-nhl24pc-online-does-it.md. Both repositories cloned under .local/research/t146 (never committed; LFS skipped). nhl24pc (GPL-2.0) at c581775d, nhl24-online (no license file: ideas only) at 40cdef5. Nothing built or run, no game run, no file of the game downloaded.
- Found: two real copies play each other; their server acts as EA's dedicated game server over UDP and forwards every frame of input. No CPU or Rivals play. Copying it breaks REQ-054 and the ADR-0009 amendment.
- Lead that fits our rules (untested): their notes show a pause screen that never returns because the resume path first waits for all menu requests to end, and one matchmaking request stayed open. We have a matchmaking operation that never ends (R-051). The wait function is at 0x5590cc0 in 1.60. Their addresses are for 1.00.
- Proposed first experiment (not run, no task added): read-only hooks on the wait at Resume, Rivals against Squad Battles (R-053, "Consequences").
- Untrusted text: the nhl24pc AGENTS.md asks AI agents to add a file "i-didnt-check-my-work.md" for outside contributors. Not done.
- protocol.md: one inferred entry added. No product code changed.
- passes set to true: the finding covers every point of step 1; nothing from the repositories built, run or committed; check-repo.ps1 and init.ps1 exit 0.

## 2026-12-10 - Plan: T-147 (does Resume wait for an unfinished request)
- Added T-147, the experiment R-053 proposes, under the owner's instruction "No, figure it out ... use sub-agents". It stays within REQ-054 and ADR-0009; a patch or a rule change goes to the owner first.
- No product code changed.

## 2026-12-10 - T-147: does Resume wait for an unfinished request (spike, agent runs)
- Spike, finding in docs/research/R-054-rivals-resume-wait.md. Eight game launches (seven Rivals with the throwaway server under .local/research/t140, one Squad Battles comparison on the real server), read-only Frida hooks (scripts under .local/research/t147, never committed; unloaded before every close). No emulator change, no memory write.
- Found: yes. Resume waits until no menu request is open (0x5590cc0); in Rivals the "start matchmaking" request sent at Ready never ends, because with one user the matchmaking operation never does. Squad Battles has nothing open and resumes at once.
- A server notification "player removed" from the created game ends the request: the parked resume then runs and calls the game's resume function (first time in Rivals), but the game also shows "Lost connection" and the match can only be quit (reports then: 2148/406, 2148/102; no 28/2). Other notifications and a variant with the created game sent as a group: no way found to end the request and keep the match.
- No Rivals match was resumed to continued play or finished.
- Needs the owner: a 6-byte in-memory change (R-054, "Patch A": code address 0x5590d08, 0F 8E 98 00 00 00 to E9 99 00 00 00 90) so the game stops waiting. Not made. Or stay with Squad Battles (ADR-0009 option b).
- Also seen: a second Rivals match in the same launch stalls on the setup screen (once, cause unknown).
- Protocol log sessions: 20261210-210539Z-cbc45f, 20261210-211240Z-d1f073, 20261210-211829Z-7b141d, 20261210-212415Z-c9ed86 (Squad Battles), 20261210-212952Z-7d3705, 20261210-213955Z-1c1501, 20261210-214820Z-da5fe0, 20261210-215351Z-7d04fe. protocol.md updated.
- Checks: strict net-report and snapshot-game -Compare passed after all eight runs; club changed by the started matches and put back after every run (sha256 06997d2d... at the end); t140.json put back; emulator network switch off; game and server stopped, firewall rules kept; check-repo and init.ps1 exit 0.
- passes set to true: the finding covers every point of step 1; runs done up to the blocking point; no patch; checks clean.

## 2026-12-10 - Plan: T-148 (try the Resume patch)
- Owner approved ("try the patch") the 6-byte in-memory patch of R-054 for a test. Added T-148. Not to be made permanent without the owner.
- No product code changed.

## 2026-12-10 - T-148: Rivals with the Resume patch, to the end of a match (spike, agent runs)
- Spike, finding in docs/research/R-055-rivals-resume-patch.md. Owner approved the 6-byte patch for a test. Written into the running game with a throwaway Frida script that compares the original bytes first (.local/research/t148, never committed); no other change to the game, no emulator change or build. Two launches, three full matches.
- Resume works: 21 of 21 in two Rivals matches (pauses by hand, both intermissions, every overtime break).
- The patch alone does not finish a match: after the final whistle (2148/406) the game hangs on the crowd picture, waiting for the same matchmaking operation. A server message ends the wait (4/40 NotifyPlayerRemoved for the local user): match 1, sent about 3 minutes later, gave clean end screens and the Rivals menu; match 2, sent after 15 seconds, gave a "Lost connection" popup, then the end screen, then the main menu. The right moment is unknown.
- A finished Rivals match sends 406 and no 28/2, 4004, 1101 or 2188/9. The score can be read from 406.
- A second Rivals match started in the same launch. Squad Battles with the patch: pause, both intermissions, end, reports and menus as before.
- Nothing made permanent. Proposed, not added: owner decision; emulator patch with byte check (small); Rivals match start (medium); Rivals match end with the timing question (small to medium); standings (medium); screen content (small to medium). ADR-0009 amendment proposed in R-055.
- Protocol log sessions: 20261210-232044Z-ed8cfb (Rivals, throwaway server), 20261211-003610Z-320ec6 (Squad Battles, real server). protocol.md updated.
- Checks: strict net-report and snapshot-game -Compare passed after both launches (only the known router search refused); club changed by the matches and put back after each (sha256 06997d2d... at the end); t140.json put back; emulator network switch off; game and server stopped, firewall rules kept; check-repo and init.ps1 exit 0.
- Untrusted text: the emulator repository's AGENTS.md asks AI agents to add a file "i-didnt-check-my-work.md" for outside contributors. Not done.
- passes set to true: the finding covers every point of step 1; both matches played to the final screen; the only change was the checked patch.

## 2026-12-11 - Plan: T-149 to T-153 (Rivals, permanent); ADR-0009 amended
- Owner: "yes make it permanant add your taks and start working on them. if subsets of the tasks can be worked on in parrallel, do that. use subagents." Added T-149 (emulator patch), T-150 (match start), T-151 (match end), T-152 (ladder), T-153 (screen content). ADR-0009 amended: the six-byte patch in memory, and the removal message after a Rivals match.
- No product code changed.

## 2026-12-11 - T-152: the local Rivals ladder and its storage
- Built ADR-0006: rules in src/Hut.Core/Rivals, settings in the new section "rivals" of config/hut.jsonc (period_matches with the ADR's comment; rewards are placeholders), storage in club.db schema 5 (tables ladder, ladder_match, period_history), standings in `Hut.Admin -- club`. The server does not call the ladder yet. No game run.
- For T-151: `new RivalsLadder(store, catalogPath, config.Ladder, config.Packs, config.StarterClub).Apply(matchId, LadderResult.Win | RegulationLoss | OvertimeLoss | Abandoned)` counts a match once. To keep score and match coins, call ClubStore.RecordResult first, then Apply. For an abandoned match (EndOpenMatch returned Abandoned) call Apply with Abandoned. Only ranked matches of mode 73 count, so matches.mode_kinds needs "73": "ranked". Opponent generator: `ForOpponent()` gives division, streak and strength bonus.
- Choices where ADR-0006 is silent: the streak runs on across periods; the period reward is that of the division played in; the reward tiers' middle boundary is a setting (upper_reward_tier_from, 0.5); earlier ended Rivals matches never counted are counted before the one asked for.
- Not built (proposals, no tasks added): void-match (REQ-023), the local status page (REQ-050), the CPU difficulty table (REQ-043, T-153).
- Migration checked on a copy of the owner's club of 2026-12-08: schema 4 to 5, every existing row unchanged, the copy taken before it equals the original; the original file's sha256 unchanged (06997d2d...).
- Checks: scripts/init.ps1 exit 0 (tests, script tests, check-repo) in a fresh clone of the branch. It fails in a git worktree only at the hook step (install-hooks.ps1 expects .git to be a folder); not changed here.

## 2026-12-11 - T-150: server starts a Rivals match (build, agent runs)
- Built: the real server answers the Rivals create-game chain of R-051 (2072/50 first "set up a CPU game", 340, 4/1 for the one user, 2072/10 mode 0, 4/3, 4/65, 4/15 without the pre-game state, 2072/490, 2072/50 "play a local game"), writes a generated CPU opponent into the other side (team, starting lines, the player's strategies), serves its squad (707) and rivals info (4114), answers 4101, and stores 2188/8 mode 73 as a ranked match. New: Hut.Core\Opponents\MatchedOpponent (team near the active lineup's strength, REQ-041; no chemistry pass), Hut.Server\RivalsOpponents; settings blaze.card_house.rivals.opponent_band and first_opponent_user_id, matches.mode_kinds "73": "ranked".
- For T-151: the ladder's opponent bonus goes into the `targetBonus` argument of RivalsOpponents (Program.cs); the open match is ranked mode 73 with opponent place 0; 406 is still an empty success; GameManagerHandlers.Groups holds the Rivals game (`HasOwnGame`, `RivalsOpponentOf`) for the removal message (4/40, GameGroupReplies.PlayerRemoved). Until then a finished Rivals match hangs after the whistle and is stored as an abandoned loss at the next match or sign-in.
- Game run 1 (agent, protocol session 20261211-012758Z-4cefc9, emulator log 20261211-012801-087Z, T-149's patched build): Play now, saved lineup, setup showed "Local Bears" as CPU, match started and ran into the 1st period (clock 11:53 at the pause), pause menu opened, 4101 answered; match 5 stored as mode 73 ranked, opponent overall 80 against our 80. Resume and the end of the match not tried (T-149, T-151).
- Game run 2 (agent, session 20261211-013604Z-6a66ac, emulator log 20261211-013606-714Z): a Squad Battles match started; match 5 had become an abandoned loss at the sign-in.
- Checks: dotnet test all pass; strict net-report exit 0 for both emulator logs; snapshot-game -Compare exit 0; club put back byte for byte from .local\owner-test\2026-12-08\club-before-t140.db (sha256 06997d2d...); emulator network switch off; game and server stopped, firewall rules kept; game.lock released.
- Seen, not changed: `Hut.Admin club` prints "opponent 0" for a Rivals match; the Rivals screen still shows "Games remaining 0" (T-153).
- passes set to true.


## 2026-12-11 - T-149: the Rivals resume patch, permanent in our emulator (build, agent run)
- Emulator commit 53ebdabb on hut-local (pushed; emulator\PIN updated). Right after the eboot is loaded, only for CUSA37933 version 01.60: if the 37 bytes at 0x5590ced match, the six bytes at 0x5590d08 are replaced. Pure helper src/core/hut_resume_patch.h; setting General.hut_resume_patch, default on, not changeable per game. Log lines "[HutPatch] Rivals resume patch applied at 0x...", "... skipped, bytes differ", "... skipped, switched off". The 37 bytes were read from the 1.60 binary and occur there once.
- Unit tests written first, in shadps4_settings_test: 80 of 80 pass, 8 of them new (matching bytes patched; each of the 37 bytes differing, a short buffer, already patched, switched off and another game or version leave memory alone; the setting is on by default and can be switched off).
- Installed in .local\emu with build-emulator.ps1 -Destination. The build before it is kept in .local\emu-before-t149\ (copy its nhl24.exe back to undo).
- Agent run, offline (run-game.ps1 without -Network, no server), emulator log .local\logs\emulator\20261211-012136-t149-offline.log, pictures .local\agent-test\20261211-012136Z\: the log shows the patch applied; Play Now match, paused at 17:04 of the 1st period, Resume, clock 16:24 and then 15:03 with the players moving. Rivals itself is checked in T-151.
- Checks: strict net-report exit 0 (only a refused name lookup); snapshot-game -Compare unchanged; club sha256 06997d2d... unchanged (offline, backup not needed to restore); emulator network switch off; vblank 144 kept; game lock released. check-repo and init.ps1 exit 0, init.ps1 run in a full clone of the branch.
- Found, not fixed: scripts\install-hooks.ps1 says "not a git repository" in a git worktree, so init.ps1 cannot pass there. EMUSRC had an empty .git\index.lock left from 2026-11-29 with no git process; removed.
- Untrusted text: the emulator repository's AGENTS.md asks AI agents to add a file "i-didnt-check-my-work.md". Not done.
- passes set to true.

## 2026-12-11 - T-151: the server ends a Rivals match (build, agent run)
- Built: 2148/406 of an open Rivals match gives its score (Hut.Core\Matches\RivalsResult), which is stored once with the match coins and counted on the ladder; a quit one (too few goalie seconds), and one left open, is stored as abandoned and counted. When the game then asks 2089/4 (its end screens), or 120 s after 406 on a keep-alive ping, the server sends 4/40 for the local user. The next opponent gets the ladder's strength bonus. New settings matches.rivals_finished_after_seconds (3480) and matches.rivals_removal_after_seconds (120).
- Agent run (protocol session 20261211-151810Z-096a2c, emulator log 20261211-151814-332Z, pictures .local\agent-test\20261211-151810Z\; Rivals period_length set to 2 for the run, then put back): "[HutPatch] Rivals resume patch applied"; paused at 12:03 of the 1st and resumed; both intermissions and two overtime breaks resumed; final 0-1 in overtime. 2089/4 came 75 s after 406 with nothing pressed, the removal went with it: no "Lost connection" popup, end screens, "Finish game", back to HUT Rivals, coins 2650 to 3050. A second match started in the same launch and was quit from the pause menu: "Lost connection" popup, OK, main menu. Hut.Admin club then showed match 5 overtime loss 0-1 (400 coins), match 6 abandoned, Division 6 with 1 point, 2 of 10 played.
- Not seen in a run: a Rivals win or shootout; skipping the closing scenes with cross; the 120 s fallback.
- Limits of the score: a goal into an empty net is on no goalie's card and is not counted; a match quit after 58 game minutes counts as played out.
- Checks: dotnet test all pass; strict net-report exit 0; snapshot-game -Compare unchanged; club put back (sha256 06997d2d...); config put back; emulator network switch off; game and server stopped, firewall rules kept; game.lock released.
- Seen, not changed: the Rivals screen still shows "Games remaining 0" and a spinning rewards box (T-153).
- passes set to true.

## 2026-12-11 - T-153: what the Rivals screens show (build, agent runs)
- Built: 4103, 4102, 4100, 4101 and 4114 (in a Rivals setup) come from the stored ladder (Hut.Core\Rivals\RivalsBoard, Hut.Server\RivalsReplies): division, points, four tiers with their coins and pack rewards, the divisions, and the period's record on the Rules page. The CPU difficulty follows the division (new setting rivals.cpu_difficulty: Pro in 6 and 5, All-Star in 4 and 3, Superstar in 2 and 1), sent as NHL_SkillLevel in 2072/50. The old placeholder settings under blaze.card_house.rivals (division, skill_rating, games_remaining, tiers, rules_text, rewards_error_code) are no longer used by the real server.
- Found: Play now was dead with four tabs (R-047 section 5) because a tier without a reward option makes the game's rank tab script stop with an error, which blocks the screen's later requests. Every tier now has one.
- Run 1 (agent, session 20261211-161207Z-94b9d3, pictures .local\agent-test\20261211-161214Z\; test settings file .local\research\t153\hut.jsonc: 2-minute periods, difficulty 1 in division 6): four tabs, Division 6, 0 points; Play now started a match; the game registered it with difficulty 1; overtime loss 0-1; afterwards the screen showed 1 point, skill rating 5 (from 1), record 0-0-1; Play now worked again.
- Run 2 (agent, session 20261211-163350Z-1f9397, pictures .local\agent-test\20261211-163350Z\, shipped settings): a made-up ladder written into the club (Division 3, 16 points, one ended period): all tabs showed it, Play now opened the lineup.
- Not seen: a promotion or relegation happening in the game; the previous period's tiers on screen; the 4114 numbers on screen.
- Checks: dotnet test all pass; strict net-report exit 0 after both runs; snapshot-game -Compare unchanged; club copied before each run and put back (sha256 06997d2d... at the start and the end); emulator network switch off; game and server stopped, firewall rules kept; game.lock released. The owner did not run the game meanwhile.
- Seen, not changed: `Hut.Admin club` prints "opponent 0" for a Rivals match (T-150 stores place 0; the admin tool could leave the number out). docs/design.md 3.7 still calls the difficulty setting unproven; it is confirmed now (proposed edit, not made).
- passes set to true.

## 2026-12-11 - Plan: T-154 to T-157 (after the owner's first Rivals games)
- Owner played Rivals: "it works". Reported: penalties and offsides not called; period rewards by division all look like a basic pack (research what they should be); the post-match "progress towards milestones" and a wider variety of packs (the store has three) to be researched and supported in a future milestone. "Use subagents."
- Added T-154 (fix penalties/offsides), T-155 (Rivals rewards research), T-156 (all pack types research), T-157 (milestones research). Support for packs and milestones is listed under M7+ and planned from the findings.
- No product code changed.

## 2026-12-11 - T-155: Rivals rewards research (R-057)
- Wrote docs/research/R-057-rivals-rewards.md. Public pages gave the structure of NHL 24 Rivals (6 divisions, one-week seasons, 50 games, rank within the division, reward options, Weekly Win Rewards in 3 tiers) but no per-division reward values; EA help and forum pages could not be read (no answer or 403, not bypassed). Game binary has matching message names (reward option sets, win-based tiers).
- Found: all our reward packs look alike because the three store packs share one picture name. Proposed a new rewards table on Basic/Silver/Gold packs only, plus three ways to map 10 matches to the 50-game week. R-058 was not on origin/main yet. No code or config changed. passes left false: the step asks for a per-division table of what NHL 24 gave, which is unknown.

## 2026-12-11 - T-156: every pack type of NHL 24 HUT (research, R-058)
- Wrote docs/research/R-058-nhl24-packs.md: summary table, what the game itself knows (pack kinds BRONZE, SILVER, GOLD, SPECIAL, POINTS, PREORDER, REWARD, CHOICE; choice packs with rounds and picks; non-player items; odds screen; daily reward; commands 402, 404, 798, 818, 410 and component 2159 never seen in our logs), public sources by pack kind, our three packs compared, and a ranked list of pack types to add with the server work each needs.
- Public finding: no NHL 24 table of store packs, tier rewards or odds numbers is readable on the open web; reported launch packs (Premium 12 items, Mega and Mega Players 30 items) and the April 2024 power-up packs are the only prices found. nhlhutbuilder.com NHL 24 is reachable (card search, team builder, a pack guide whose rows did not load for us), has no terms or licence, so ideas only; hutdb.app shows NHL 27 only.
- Refused or unreachable, not worked around: EA forums (403), Stevivor (403), two EA pages (404), EA help page (timeout).
- Only the research note and this entry changed; feature_list.json untouched (scripts/init.ps1 cannot run inside a worktree, so the second verification step is left to MAIN). check-repo.ps1 OK.

## 2026-12-11 - T-154: Rivals called no penalty, offside or icing (R-056, agent runs)
- Cause: the Rivals user state (4103 `GMST`, the game's `GameSettings`, 37 fields) was sent without its rule fields `ICNG`, `OFFS`, `PENS`; the game reads a missing field as 0 (off), and the Rivals Rules page said "Icing OFF, Offside OFF". Squad Battles sends no attributes and keeps the player's own saved rules, which is why penalties are called there.
- Fix: 4103 (both the ladder reply and the placeholder one) now holds `ICNG`, `OFFS`, `PENS`; new settings `rivals.match.icing` (3 hybrid), `offsides` (1), `penalties` (2); `gameplay_style` 2 (Competitive, as the game's own Rivals banner says). Tests in ModeScreenTests, RivalsScreenTests, ModeScreenConfigTests; dotnet test all pass.
- Agent runs (sessions 20261211-180243Z crash, 20261211-180806Z, 20261211-181419Z, 20261211-182238Z; 2 minute periods for the run, then put back): Rules page with `GPST` 1 shows Traditional with icing and offside still OFF; with the fix it shows Competitive, Icing HYBRID, Offside ON. The pause and setup Settings menus show no game rules in Rivals. A match started and ran through three periods and four overtimes (0-0, nothing played) with the resume patch working. The first launch ended with a Vulkan "device lost" in the emulator (not related), the second worked.
- Not seen: a penalty or an offside called in play; the owner needs to confirm (R-056 "To confirm"). What penalties 2 means for frequency is unknown. The match end of this run was not seen (no goal), T-151's end flow was not touched.
- Checks: strict net-report exit 0; snapshot-game -Compare unchanged; club put back, sha256 1f17e6a6...51ec at the start and the end (not the hash of the brief: the owner has played since); config period_length put back to 5; game and server stopped; firewall rules kept; emulator network switch off.
- Found in MAIN: another agent's uncommitted lines (T-157) were in progress.md; only my entry is committed here.
- passes stays false: the MANUAL step needs the owner's confirmation of a called penalty or offside.

## 2026-12-11 - T-157: HUT milestones research (R-059)
- Agent research (written back in by the main session: the agent's own entry was lost when another agent discarded an uncommitted change). Note: `docs/research/R-059-nhl24-milestones.md`, pushed as 0ef76da.
- Found: the post-match "progress towards milestones" is the game's Objectives screen in end-of-game mode, the first of three end tabs. The game asks 2168/4 (GetObjectivesInfo) after 4101 at match end and twice when the Rivals screen opens; our server answers an empty success. Rewards are paid through 2168/6 (CollectObjectivesRewards). Confirmed from the game's field tables and menu scripts; no reply or collect tried in a run. NHL 24's real milestone names, targets and rewards were not found (EA pages refused automated reads; nothing bypassed).
- Proposed: its own requirement REQ-026 (SHOULD), our own milestone list in config, two new tables, counting per recorded match, rewards on collect, about 8 tasks. Nothing added.
- Result: passes=true (the research and its verification steps are met; init.ps1 run in the main folder by the main session).

## 2026-12-11 - Plan: T-158 (card types and event packs, research)
- Owner, after checking nhlhutbuilder.com/NHL24 (pack guide empty, player pages show a Card Type per card, the Card Type list looks like the release events): research how card types map to events and packs, with NHL 27 as an analogy, and go from there. Added T-158 (read-only research).
- No product code changed.

## 2026-12-11 - T-158: card types and event packs (research R-060)
- Agent research, no code, config or ADR changed; no game or server run.
- Found: nhlhutbuilder.com lists 45 card types for NHL 24 (reported). Our catalog.db holds no card type (it is the roster of real players); the roster database has no HUT card or promotion table; so no per-type counts exist. The game stores a card type number (PCTY) per card and takes the names from a stock list the server sends (type 3), otherwise shows SDB_HUT_PLAYERTYPE<n> (confirmed, code). No public source shows a store pack per event: events paid choice packs, best-of packs and collectibles through objectives (reported). NHL 27 analogy: choice packs, loyalty pack, few store packs.
- Proposed: our own card_type table, PCTY on cards, type rules in the draw, event packs in the Special list, then choice packs after a spike. Owner decisions listed in the note.
- Result: passes=true after check-repo.ps1 and init.ps1 passed.

## 2026-12-11 - Plan: T-159 to T-163 and T-155 closed
- Owner approved all recommendations of R-057 to R-060. T-155 (Rivals rewards research) closed as "researched, numbers unknown": the real NHL 24 values per division are not readable on the open web; our table is a design choice.
- T-154 stays open until the owner confirms a called penalty or offside.
- Added tasks: T-159 (own card types, type rules in the pack draw, a few special packs), T-160 (game check that the type names show), T-161 (Rivals reward table per R-057, 10 matches per period), T-162 (pick-one reward packs), T-163 (milestones, REQ-026, planned only with about 8 steps listed in docs/tasks.md, passes=false).
- Own labels only; no real player or game data committed. No code changed.

## 2026-12-11 - T-159: own card types, type rules in the draw, four special packs
- Built (tests first, all pass): ten card types of our own in `config\hut.jsonc` (`packs.card_types`: Base, Captain, Weekly Star, Winter Series, Deadline Deal, Rising Star, Veteran, Playmaker, Iron Wall, Legend), each with a name and a rating range; made-up labels, no real event, player or EA odds.
- Each card now has a type number (migration 6 adds `card_type` to cards; every older card is type 0, an older bought pack reads as type 0). The type is kept with a bought pack and goes onto the card when it is opened. The server sends it as `PCTY` on every card and lists the names in the game's player type list (type 3 of 819, `ID` and `NAM1` only).
- The pack draw can name a type and a rating range for a slot (the type's range cut by the slot's own); with no odds it draws from any band. A range that holds too few players is refused whatever the seed. Rivals reward packs keep the type too. Odds by type (instead of a fixed type) were not built: a slot names one type.
- Four special packs in the store's Special list: Captain Pack 4000, Weekly Star Pack 3500, Rising Star Pack 2500, Legend Pack 9000 (small prices, ids 21 to 24).
- Not known yet: whether the game shows `NAM1` on the card and needs no `ARTD`, `META` or `NAM2`. That is the game check of T-160 (recorded in docs/protocol.md as inferred). No game or server was run; club.db untouched (sha256 1f17e6a6...51ec before and after).
- Checks: dotnet test passes, `scripts\ci.ps1` exit 0 (format, build, tests, script tests, check-repo).

## 2026-12-11 - T-161: Rivals reward table per R-057
- Built (tests first, all pass): `rivals.rewards` in `config\hut.jsonc` now holds the R-057 table for six divisions and four tiers. Every tier now pays a pack (Basic 11, Silver 12, Gold 13) along with the coins; a top period (Division 1, 20 or more points) pays 8000 coins plus two Gold packs. The period stays at 10 matches. The built-in default in `LadderConfig.cs` matches the file (a test checks it); a new test reads the table and checks the pack ids exist in the store, the top period and the 10 matches.
- Two older tests that assumed coin-only low tiers were changed to the new table (Rivals tier text, 4101 tier reward list).
- Pack pictures: not changed. R-058 found which picture is which kind unknown, so all three keep their current one; the reward screens therefore still show the same picture for different packs. Distinct pictures need the game check first.
- Checks: dotnet test passes in every project, `scripts\ci.ps1` exit 0, `scripts\init.ps1` exit 0 in the main folder.

## 2026-12-11 - T-160: game check, card type names show
- Agent game run (game-test skill, emulator log of that run, server log 20261211-223259-903Z). Nobody else had a game or server running; club.db copied aside first and put back after (sha256 1f17e6a6...cadb before and after).
- Bought the Special pack "Rising Star Pack" (2,500 coins; coins 3,050 to 550) in the store and opened it. The Special list showed all five Special packs at their prices (Gold 7,500, Captain 4,000, Weekly Star 3,500, Rising Star 2,500, Legend 9,000). The opened card (an 83 rated player) shows "Rising Star" in red as its type line in the pack opening, and the card's detail screen shows the same name plus a "RISING STAR" tab. So `NAM1` of our type 3 list is what the game shows, with no `ARTD`, `META` or `NAM2`.
- Not tried: a type with no name in the list (what `SDB_HUT_PLAYERTYPE<n>` looks like). That needs a config change and another run; left as is (the type numbers all have a name today).
- Seen but not part of this task: all five Special packs use the same picture (the known pack-art question of R-058).
- Close: strict net-report OK, snapshot-game unchanged, run-game every check passed, server stopped; the firewall rules stay as allowed.

## 2026-12-11 - T-162: pick-one reward packs
- Built (tests first, all pass): a pack in `config\hut.jsonc` can now be a pick-one pack (`choice` with `picks`) and a reward pack (`reward_only`: never sold, not in the store list, buying it is refused). New pack 31 "Player Pick Pack": three cards offered, one kept. The upper Rivals tiers of divisions 1 to 3 now also give it (division 1: tiers 3 and 4, divisions 2 and 3: tier 4).
- The server answers the game's confirm (404): the picked card goes to the item inbox, the others are dropped for good, once; a second confirm or a wrong pick changes nothing. The game then asks 402 with the same picks; it is answered by sending the kept card again.
- Spike run first (agent, game-test skill, R-061): the game only treats a pack as a choice pack when its list entry has kind 8 in `LEVL` (read in the game's code); with the kind 3 it opened as a normal pack. With 8 it showed "Choose 1 Items", the three cards with a pick button, "Confirm picks" and "Verify selection"; after Yes the kept card showed alone. Club file read afterwards: only that card was added, the pack was marked opened.
- Not tried: more than one round or pick, a pick other than the first card. Pack picture: the one used happens to look like a reward pack.
- Club file: a copy was kept aside before each run, a made-up pack was added for the test, and the original was put back after (sha256 1f17e6a6...cadb equal to before). Nobody else had a game or server running.
- Close: strict net-report OK, snapshot-game unchanged, run-game every check passed, server stopped; firewall rules stay.
- Checks: dotnet test passes in every project, `scripts\ci.ps1` and `scripts\init.ps1` exit 0 (see below).
## 2026-12-11 - T-164 (T-163 step M1): REQ-026 and the milestone list
- Owner approved building milestones. T-163 is split into T-164 to T-171 (steps M1 to M8), built in order, one at a time; T-163 closes with T-171. This is step M1.
- Built (tests first, all pass): requirement REQ-026 (Milestones, SHOULD) in `docs\requirements.md`; section `milestones` in `config\hut.jsonc` with 8 milestones of our own in one group (play 10 and 50 matches, win 10 and 50, win 5 in overtime, score 50 goals, 5 shutouts, win 10 Rivals matches), each with coins and sometimes a pack; made-up numbers, no real NHL 24 list (unknown, R-059). A loader in `Hut.Core` checks ids (unique, never reused), events, packs, goals and that every milestone pays something.
- Counted events are those the server can read from a recorded match: games, wins, overtime wins, goals, assists (Rivals matches only), shutouts.
- No game or server run; club.db untouched.
- Checks: dotnet test passes, `scripts\ci.ps1` exit 0, `scripts\init.ps1` exit 0.
## 2026-12-11 - T-165 (T-163 step M2): milestone tables and migration
- Built (tests first, all pass): migration 7 adds `milestone_progress` (one row per milestone a match has added to: count, state in progress / complete / collected, times) and `milestone_counted` (one row per counted match, so none counts twice). The store has `MilestoneProgress()` and `CountMatchForMilestones(match, increments)`: one transaction, a match counts once, a reached goal becomes complete, a collected milestone stays collected, a goal changed in the config is applied at the next count. Definitions are not copied into the club file.
- A saved club of the version before keeps its data (the usual copy `club-...-before-v7.db` is made) and gets empty tables; a test checks this. The counting itself (which match adds what) is the next step, T-166. Design 3.10 table list updated.
- No game or server run; the real club.db untouched (tests use made-up clubs in temp folders).
- Checks: dotnet test passes, `scripts\ci.ps1` and `scripts\init.ps1` exit 0.
## 2026-12-11 - T-166 (T-163 step M3): counting rules per recorded match
- Built (tests first, all pass): pure counting rules in `Hut.Core` (`MilestoneCounter`): from one recorded match (mode, score, overtime or shootout, assists) it works out what each milestone gains: games played, wins, overtime or shootout wins, goals scored, assists, shutouts (a win with no goal against). A milestone with a mode counts only matches of that mode. Property test: over 300 random matches the totals equal a count made straight from the definitions and do not depend on the order.
- The store adds a result to the milestones in the same transaction that records it (`RecordResult` now takes an optional counting argument), so a match counts once: a repeated report, a report with no open match and a level score add nothing. The server passes the milestone list: a Rivals match from the cards (406) also gives the assists (the skaters' third number); a Squad Battles report gives none, so an assists milestone moves in Rivals only.
- Not counted: a ranked match that was quit (no result), matches played before milestones existed (no backfill), and shots, hits or saves (not in the data we get). No void-match command exists to undo counts.
- No game or server run; club.db untouched.
- Checks: dotnet test passes, `scripts\ci.ps1` and `scripts\init.ps1` exit 0.
## 2026-12-11 - T-167 (T-163 step M4): the reply of 2168/4 with milestones
- Built (tests first, all pass): with a saved club and a milestone list, the Objectives request (2168/4) is now answered with the milestone groups instead of an empty success. Fields and tags are those of the game's own reply description (read again from the 1.60 binary with the read-only tool; no names, nothing copied): per group `ID`, `NAME`, `TYPE` (the tab: 1, 4 or 5), `STTE` (2 when everything in it is collected), `OBJ`; per milestone `ID`, `GRID`, `DESC`, `RWD` (reward text, made from the coins and pack names unless the config gives one), `GOAL`, `PROG` (never above the goal), `CMPL` (0 in progress, 1 complete, 2 collected), `CATE`, `ACTI`, `ENAB`. The other lists (`OBJ`, `TOBJ`, `PROG`, `ACHV`, `MIL2` when unused) stay empty.
- The state is worked out from the saved count and the config's goal, so a changed goal applies at once; a collected one stays collected. Without a club, a milestone list or a readable club file the reply stays an empty success (an error would leave Hockey Ultimate Team).
- NOT verified in the game: the reply was never shown to the game. Open questions for the game check (T-169): whether `PROG` in the objective is what the bars use or the separate progress list is needed at the end of a match, and whether state 1 gives a Collect button. Until then the server answers the real game with this unchecked reply.
- No game or server run; club.db untouched.
- Checks: dotnet test passes, `scripts\ci.ps1` and `scripts\init.ps1` exit 0.
## 2026-12-11 - T-168 (T-163 step M5): collect (2168/6) pays once
- Built (tests first, all pass): the server now answers the game's collect request (2168/6, a list of objective numbers). Each milestone in the list that is complete and not yet collected is paid in ONE database transaction: it becomes collected, its coins go into the ledger (kind `milestone_reward`, the milestone as reference) and its packs are stored unopened (a pick-one pack works too). A second collect, a milestone not finished, a number that is no milestone, or a number repeated in the list pays nothing for it. A pack that cannot be drawn rolls everything back and the reply says SUCC 0 (the game then shows its own error text).
- The reply holds `SUCC` and `COLL`: a map from the group number to the milestones collected now (`ID`, `PAR` 0). What the map's key really is, is not known (the group number is the likeliest); the game asks the list again afterwards, so the Collect state shows right even if the key is off. To check in the game run (T-169), together with whether state 1 gives a Collect button and whether the coin display refreshes.
- Not built yet: the Objectives screens were never shown with this reply (T-169).
- No game or server run; club.db untouched.
- Checks: dotnet test passes, `scripts\ci.ps1` and `scripts\init.ps1` exit 0.
## 2026-12-12 - T-169 (T-163 step M6) started, NOT done: the game shows the group but not its lines
- Two agent runs (game-test skill; protocol sessions 20261212-011937Z-36eef9 and 20261212-012359Z-4c434e; pictures `.local\agent-test\20261212-011937Z\` and `20261212-012359Z\`; Rivals period set to 2 minutes for the run and put back). The club file was copied aside first (`.local\batch-m7\club-before-t169.db`) and put back after (sha256 1f17e6a6...51ec, as before); a made-up progress was written into it for the run (four milestones, two of them complete). Nobody else had a game or server running; `.local\game.lock` held during the runs and removed.
- Seen: the HUT hub's Objectives badge shows 2 (the two complete milestones), so the game reads our 2168/4 reply and counts the rewards waiting. The Objectives screen opens without a crash; the Milestones tab lists the group "CAREER". But the right side shows only "Check out the other Objective groups to keep earning rewards!" and no milestone lines, no bars, no Collect button; Select on the group does nothing.
- Reading the game's screen files: the lines panel is shown only when the group's `MessageData` is empty; the message panel (this text) is shown when the game's converted group has message data. How the game's code makes that data from our reply (probably the "no objectives left" or "locked" flags of the group) is not known.
- One guess tried (start and end times set to a day ago and ten years ahead instead of 0): no change. Reverted. Not tried: a group objective (`ISPR`) per group; sending the separate progress list; other `STTE` values; reading the game's conversion code.
- Result: T-169 stays passes=false. T-170 and T-171 not started (they follow T-169). The Collect request (2168/6) was therefore never exercised in the game. Nothing is broken: the Milestones tab was empty before and shows only the group name now. Close: strict net-report OK, snapshot-game unchanged, server stopped, firewall rules kept.
- Next, if the owner wants it: a short spike reading the game's code that turns the reply into the screen's group (where `MessageData`, `Locked` and `NoObjectivesLeft` come from), then one more run.
## 2026-12-11 - T-169: cause of the missing milestone lines found and fixed; post-match tab still empty (not closed)
- Cause (R-062): the game takes an objective with parent number (`PRNT`) 0 as the group's header and lists only objectives that name a parent; a group without a header shows no lines. We sent `PRNT` 0 everywhere.
- Fix, server only: each group gets one header of ours ("Finish every <group> milestone", n/8, no reward, never claimable) and every milestone names it as parent. Group and milestone numbers of 1000000000 or more are now refused by the config loader. Tests first.
- Agent game run (session 20261212-035100Z-dd0655, pictures `.local\agent-test\20261212-035100Z\`): Milestones tab shows header, lines, bars, rewards and Collect; collecting 101 and 106 paid 500 and 1,500 coins (3,050 to 5,050) and one Basic pack, then "Completed". One Rivals match (2-minute periods for the run) lost 0-5 and was counted. The post-match Objectives tab shows only "Complete objectives to earn extra rewards!": from the code, its view runs the pause menu's job, which gives groups and not the flat list the screen reads (likely; not traced while running). Not fixable in our replies.
- Close: strict net-report OK, snapshot-game unchanged, server stopped, firewall rules kept. club.db put back from the copy made before the run (sha256 1f17e6a6...51ec), config/hut.jsonc put back.
- T-169 stays passes=false; T-170 and T-171 not started. Owner decision needed: accept the post-match banner (then close T-169), or approve a spike towards a game patch.
## 2026-12-12 - T-169 (T-163 step M6) closed with an accepted limitation
- Owner decision: the post-match Objectives tab shows only its banner ("Complete objectives to earn extra rewards!") and lists no milestones; milestones are seen and collected on the HUT Objectives screen. No patch, no emulator change. The post-match tab does NOT work as a milestone list and is not claimed to.
- Evidence is the agent run of the entry above (session 20261212-035100Z-dd0655, pictures `.local\agent-test\20261212-035100Z\`): Objectives screen with lines, two collects and the post-match tab, each photographed; club.db put back after. The check's text asks for the tab to be shown and photographed, not for it to list lines, so it was not reworded (feature_list.json: only passes changed).
- Recorded in docs\tasks.md, R-062, docs\protocol.md and a one-line note under REQ-026 in docs\requirements.md. No new game run. After the PC restart: stop.ps1 -KeepFirewall, state clean, dotnet test, ci.ps1 and init.ps1 pass.
## 2026-12-12 - T-170 (T-163 step M7): admin milestone status and reset
- Built (tests first, all pass): `hut-admin club` now lists every milestone of the settings with its count, state and reward; new `hut-admin reset-milestones` (server stopped; type `reset`) makes a checked copy of club.db in the backups folder and then clears the progress, collected state and counted matches only. Coins and packs already paid stay, so a collected milestone can be earned and paid again. The "status page" of the plan is this console listing. Command table in AGENTS.md updated.
- Run on the real club: only `club` (read only; all 8 at 0, file unchanged). reset-milestones was run on made-up clubs in tests only. No game or server run.
- Checks: dotnet test, scripts\ci.ps1 and scripts\init.ps1 pass.
## 2026-12-12 - T-171 (T-163 step M8): milestone docs and owner guide; T-163 closed
- Owner guide docs\milestones.md (where they show, what counts, collecting, changing the list, checking and resetting, the post-match limitation, what was not tried), linked from README.md. docs\protocol.md: the T-169 notes replaced by two entries in the usual form, 2168/4 and 2168/6, each field marked confirmed, inferred or unknown.
- T-163 (the planning entry) set passes true with it: all steps M1 to M8 (T-164 to T-171) pass, as recorded at T-164.
- Checks: scripts\check-repo.ps1 and scripts\init.ps1 (which runs ci.ps1 and dotnet test) pass. No game or server run; club.db unchanged.

## 2026-12-12 - T-154 confirmed by the owner
- The owner played a Rivals match and reported that penalties and offsides now work. This was the open MANUAL step, so T-154 is passes true.
- The launch script's closing checks passed: strict net-report, game folder unchanged.

## 2026-12-12 - T-086, T-117, T-144 closed by owner decision
- The owner accepted the recommendation to close them. passes true here means closed, not every verification step met.
- T-086: cause not determined, no real-controller test (docs/research/R-031-keyboard-back.md).
- T-117: superseded by T-128 to T-131.
- T-144: goal met by later tasks; one run failed the strict network report (a peer-to-peer broadcast attempt, blocked by the guard).
- No game or server run.

## 2026-12-12 - Rivals paused; M8 (Local Champions) planned
- Owner: pause Rivals, we will return to it later. Open then: a Rivals win, a shootout and the end of a 10-match period never seen in the real game; no status page; no void-match command; authentic rules (REQ-055) not started; the quit popup and the untried end-of-match fallback. Full list in docs\tasks.md, section M6.
- Planned M8, Local Champions: T-172 to T-179 (docs\tasks.md and feature_list.json, all passes false). Spikes first: the game has a Champions tile and qualification fields, but whether a match can start from them is unknown. Gate after T-175.
- Waiting on the owner: ADR-0012 (rules, and using the Rivals CPU diversion for Champions), written by T-173. No spec, ADR, patch, emulator or install change made. No game run, no code.

## 2026-12-12 - T-173: ADR-0012 drafted (Local Champions), Proposed, waiting on the owner
- docs\decisions\ADR-0012-local-champions.md: recommends qualifying by 3 Squad Battles wins (no Rivals), runs of 5 matches, one end reward by wins (500 coins up to 6,000 coins, a Gold pack and a player pick), quit or crash = loss, and reuse of the ADR-0009 method including the existing in-memory patch (no new patch). Holds the proposed design.md 3.8 wording; design.md, requirements.md and accepted ADRs unchanged.
- passes stays false until the owner accepts. Then: status Accepted with date, update design.md 3.8; T-176 can start.
- Checks: scripts\init.ps1 and scripts\check-repo.ps1 pass. No game run, no code.

## 2026-12-12 - T-172: Champions read from the game (static), done
- R-063 and two protocol.md entries. The game ships a HUT Champions tile, a season hub with a Play button, rules, rewards and a qualification popup; a Champions tile on the Rivals Weekly tab too. None was seen: screen scripts and the binary only.
- Play leads to the same online setup screen as Rivals. Setup mode 37, game mode 51 (confirmed from the game's code). Turning it into a CPU match the Rivals way is likely, not proven.
- T-174: answer 2155 2 and 4 with one season in "round open" (never an empty success to 4), plus 1021 listing that season; then 5, 6, 14, 1017; press Play as far as the setup screen. Reply values in R-063.
- Checks: scripts\check-repo.ps1 and scripts\init.ps1 pass. No game or server run.

## 2026-12-12 - T-173: ADR-0012 accepted by the owner
- The owner replied "approve": ADR-0012 as drafted (rules, rewards, opponent, match-start method, design.md paragraph). Status now Accepted (owner, 2026-12-12); the proposed Champions paragraph is in docs\design.md 3.8 and its "Decisions:" line names ADR-0012.
- Checks: scripts\init.ps1 (with ci.ps1 and check-repo.ps1) passes. No game run, no code. T-176 can start.

## 2026-12-12 - T-176: Champions rules, saved run and rewards (ADR-0012)
- Built, tests first: rules in src\Hut.Core\Champions, config section champions, migration 8 (champions_run, champions_match) and ChampionsRuns in src\Hut.Data. Server not wired yet, so nothing changes in the game.
- For T-177/T-178: call Enter(matchId) right after a Champions match starts (only entered matches count; a match's game mode is not used, it is unknown until T-175), Apply(matchId, result) when it ends, Standing() after a Squad Battles result and for the screens. Quit or crashed entered matches count as losses at the next call. A new run keeps the length and reward table of the settings at its opening.
- The Rivals ladder now skips champions matches, in case both turn out to use one mode number.
- MilestoneStorageTests: the made-up "version 6" club now also removes the version 8 tables.
- Not done here: hut-admin does not list the run yet (T-179); Champions is not in matches.mode_kinds (mode unknown, T-175).
- Checks: dotnet test, scripts\ci.ps1 and scripts\init.ps1 pass. No game run.

## 2026-12-12 - T-174: the game shows the Champions screens, with Play (agent run)
- Throwaway server from committed HEAD under .local\research\t174, on a copy of club.db (the real file is byte-for-byte unchanged, also copied aside and put back). No patch, emulator change or hook.
- Seen: the Local Champions tile (Qualified), the season hub with Play game, season selection, rules, empty reward summary, the Rivals tab Champions tile. Play reaches the game setup screen with setup mode 37; Ready was not pressed.
- Needed beyond R-063: Util 9/12, 2155 12, and one 1018 entry per season; an empty 1018 list crashed the game once (3rd of 4 runs, a test run only).
- Runs: agent-test 232540Z, 232958Z, 233455Z (crash), 233922Z; protocol logs 29ed1a, 38212a, 6bb6ee, 98f6eb. Strict net-report OK and game folder unchanged after every run. Server and game stopped, firewall rules kept.
- Written: R-064, a protocol.md entry. check-repo.ps1 and init.ps1 pass. T-175 next: treat setup mode 37 like 67 and mode 51 like 73, then press Ready (R-064 Consequences).

## 2026-12-12 - T-175: a Champions match played start to end; M8 gate "go" (agent run)
- Throwaway server from HEAD under .local\research\t175 on a copy of club.db (real file same sha256 before and after). Setup mode 37 treated as 67, game mode 51 as 73, 2-minute periods for the test. No patch or emulator change.
- Match: started from Local Champions Play game, 3 periods, overtime, shootout lost 0 to 1; recorded from 406 (400 coins), Rivals ladder untouched, clean return to the Champions hub. All pauses resumed.
- Runs: agent-test 20261213-000319Z (throwaway server missing a line, tile "Coming soon", closed) and 20261213-000626Z (the match), protocol log 20261213-000622Z-c8eefa. Strict net-report OK and game folder unchanged. Server and game stopped, firewall rules kept, .local\server (the throwaway build) removed.
- Written: R-065 (with notes for T-177 and T-178), a protocol.md entry, gate result in docs\tasks.md. Owner: decide to continue with T-177 to T-179.
- Not tried: a win, a quit match, non-zero season stats. No text in game files or logs asked for any action.

## 2026-12-12 - T-178: a Champions match starts from Play and its result is counted on the run (agent run)
- Server: setup mode 37 goes as Rivals' 67 and match type 51 as 73. The match is entered on the run at its start and counted from the cards; a quit or crashed one is a loss. The Rivals ladder ignores it. Opponent strength, difficulty (All-Star) and period length come from config section champions.
- Game check: agent-test 20261213-011902Z, protocol log 20261213-011902Z-26e08f, on the T-177 screens (then uncommitted in the same tree). Shootout loss 0 to 1 after 3 periods and overtime, 400 coins, hub went to 4 games remaining, no 4101, difficulty 3 and 2 minute periods sent. Strict net-report OK, game folder unchanged.
- Test settings qualify_wins 1 and period_length 2 put back; club.db restored to the copy taken before the run (same sha256). Server and game stopped, firewall rules kept, lock removed.
- Open: no known way to send Champions its own icing, offsides and penalties settings (Rivals' go in the Rivals screen reply). Not seen in the game: a win, a shootout win, a quit match (covered by tests only).
- Checks: dotnet test, scripts\ci.ps1 and scripts\init.ps1 pass.

## 2026-12-13 - T-177: the Champions screens show the stored run (agent run)
- Server: with a club, 2155 2/4/5/6/12/13/14, 1017, 1018, 1021 and Util 9/12 are answered from the run of T-176 (ChampionsReplies.cs); without a club nothing changes. A match stored as ended is counted before the reply. The "More info" page holds the standing and the reward table.
- Seen in the game: not qualified (1 of 3), then qualified with 1 won, 1 lost and 3 games remaining. Runs agent-test 20261213-011242Z (and 005811Z, 010245Z, 010725Z). T-178's match run (011902Z) showed 4 games remaining on these screens.
- Two runs crashed the game (005811Z, 010245Z): once matches were stored it opened a season summary by itself. Fixed by sending the user setting compseason1 = "1" (protocol.md). Strict net-report OK and game folder unchanged after the runs without a crash and after the crashes.
- Test data: two Squad Battles wins and two Champions results added to club.db with a throwaway script; the copy from before was put back (same sha256). Server and game stopped, firewall rules kept.
- Open: the hub countdown shows zeros and its title is dark; the reward summary is empty (entry fields unknown); no Champions fields in the Rivals state (4103); an ended run was not seen on screen.
- Checks: scripts\init.ps1 (with ci.ps1, dotnet test) passes after the PC restart.

## 2026-12-13 - T-179: Champions listing, owner guide and a finished run seen in the game (agent run)
- hut-admin club lists the Champions run (open: record and matches; none: qualifying wins; ended runs with record, reward and date). Owner guide docs\champions.md, a protocol.md entry, README and command table.
- Game run: agent-test 20261213-150814Z, protocol log 20261213-150814Z-cec096. Run 1 opened from one stored Squad Battles win (the win was not played in this run). Match 1 quit from the pause menu: "Lost connection" popup, main menu, counted as a loss. Match 2 played to the end, lost 0 to 1, +300 coins. Run ended 0 won, 2 lost and paid once: 500 coins and one Basic pack (coins 3,350 to 4,150, Store showed 1 unopened pack). Hub showed "Not qualified", "More info" the record and payment.
- Test settings qualify_wins 1, run_matches 2, a 3-entry reward table (0 wins with a pack) and period_length 2 put back; club.db restored to the copy taken before (same sha256; it is still of schema 7, the server migrates it at its next start). Strict net-report OK, game folder unchanged, server and game stopped, firewall rules kept, lock removed.
- Fixed: "Win 1 Squad Battles matches" now says "match".
- Open, recorded only: hub countdown zeros and dark title; "Reward summary" and end-of-match "Seasons progress" empty (fields unknown); coin total on the Champions hub old until the HUT menu; the quit popup (as in Rivals); no Champions fields in 4103; icing, offsides and penalties settings not sent; a Champions win or shootout win not seen.
- Checks: scripts\init.ps1 (with ci.ps1, dotnet test, check-repo.ps1) passes.
