# Emulator source

Our copy of the nhl24pc emulator (a shadPS4 fork, GPL-2.0), kept in a separate private
repository (ADR-0007). Its code is not part of this repository.

| What | Where |
|---|---|
| Private copy | `Luke-F-Harris/nhl24pc-hut`, GitHub Actions disabled |
| Local clone | `C:\code\OpenNHL24HUT-emu` |
| Our branch | `hut-local`, started at upstream tag `v0.9.5` |
| `origin` | the private copy |
| `upstream` | `HajDEO/nhl24pc`, fetch only (push address set to `DISABLED`) |
| Pinned commit | `PIN` in this folder |

## Build

```
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-emulator.ps1
```

Checks out the pinned commit, builds it with the emulator's own
`tools\build_nhlport.ps1` (output in the clone's `build\` folder), and installs it into
`.local\emu\`. The executable is `.local\emu\nhl24.exe`. The build needs Python 3 on
the PATH in addition to the tools installed by `scripts\install-emu-tools.ps1`.
A new `build\` folder is configured once before compiling, because CMake's second
configure would otherwise make Ninja compile everything again.

The first `user\config.json` and key bindings come from the clone's clean release
template (`release\user\`), never from the installed game. An existing
`.local\emu\user\` is kept; networking, shadNet and UPnP are switched off on every run.

## Unit tests

The emulator's tests are not part of the normal build or of `ci.ps1`. In a "Developer
PowerShell for VS 2022" set to x64, started in the clone's folder (the emulator's CMake
files ask git about the current folder):

```
cmake -S . -B C:\code\OpenNHL24HUT\.local\emu-tests -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=clang-cl -DCMAKE_CXX_COMPILER=clang-cl -DENABLE_TESTS=ON -DENABLE_DISCORD_RPC=OFF -DENABLE_UPDATER=OFF -DHAVE_ENDIAN_H=0
cmake --build C:\code\OpenNHL24HUT\.local\emu-tests --target shadps4_net_test
C:\code\OpenNHL24HUT\.local\emu-tests\tests\shadps4_net_test.exe
```

The first configure downloads GoogleTest from GitHub.

| Target | Our tests in it |
|---|---|
| `shadps4_net_test` | `HutIdentityTest`, `HutNetLogTest`, `HutRedirectTest`, `HutPinTest`, `HutGuardTest`, `HutGuardSocketTest`, `NetP2PGuest.LocalModeRefusesAPeerElsewhere` |
| `shadps4_net_lib_test` | `NetLib.ResolverUsesTheRedirectTable`, `HutLogSinkTest`, `HutBindTest` (T-062; needs a network adapter with a gateway, else skipped) |
| `shadps4_settings_test` | `EmulatorSettingsTest.*Hut*`, `HutResumePatch` (T-149) |
| `shadps4_net_kernel_test` | `NetKernel.LocalModeAnswersTheIpWithoutAProbeAndStopsUPnP` |
| `shadps4_hut_http_test` | `HutHttpPendingTest` (T-061; a request goes to a server on this PC) |
| `shadps4_http_test` | none; run it after network changes |

Upstream's test list left out the code behind `Diag::NoteLog`, so several targets did
not link. `tests\stubs\common_stub.cpp` has an empty one since T-022.

## Rivals resume patch

Without a change to the game, a paused Rivals match against our server cannot be resumed:
the game waits for a matchmaking request that never ends (R-054, R-055; allowed by the
ADR-0009 amendment of 2026-12-11). Right after it loads the game's program, our build
changes six bytes in memory at `0x5590d08`, only for CUSA37933 version 01.60 and only if
the 37 bytes from `0x5590ced` are the expected ones. The game folder is not touched.

The log shows one of these lines:

```
[HutPatch] Rivals resume patch applied at 0x...
[HutPatch] Rivals resume patch skipped, bytes differ
[HutPatch] Rivals resume patch skipped, switched off
```

It is on by default. To switch it off, set this under `General` in `user\config.json`
(a per-game config cannot change it):

```
"hut_resume_patch": false
```

## Redirect and loopback guard settings

In the emulator's `user\config.json`, under `Network` (T-022). A per-game config cannot
change them.

```
"hut_local_mode": true,
"hut_redirects": [
  { "host": "*.ea.com", "address": "127.0.0.1" },
  { "host": "srv.shadps4.net", "address": "" }
]
```

`host` is a name, or `*` followed by the end of a name; upper and lower case match. The
first matching entry wins. `address` is an IPv4 address; anything else makes the lookup
fail. With the switch off the table is ignored.

With the switch on, the loopback guard (T-023) also applies:

- A name that matches no entry fails to resolve; Windows is not asked. `localhost` and
  addresses written as numbers still work. Reverse lookups fail.
- A connect or send to anything but loopback (127.0.0.0/8, `::1`) fails as "network
  unreachable" and logs `[HutNet] ... action=DENY`. A redirect to another address is
  refused the same way.
- shadNet and UPnP are off, whatever their own settings say.
- The local IP address comes from the PC's network adapter list, without the usual
  connection to 1.1.1.1 (T-039).
- A TCP socket bound to that address on no particular port (port 0) is bound to "any
  address" instead, because Windows would not let it connect to loopback (T-062). If the
  game listens on such a socket, other adapters and loopback reach it too.

The switch is off in a new `user\config.json`, and `build-emulator.ps1` does not set it;
`scripts\run-game.ps1 -Network` switches it on and replaces `hut_redirects` with the list
in `config\hut.jsonc`.
The guard does not filter connections that come in from another machine to a socket the
game is listening on.

## Local identity settings

Also under `Network` (T-027); a per-game config cannot change them. With the switch on,
one local user counts as signed in to PlayStation Network, without shadNet or any other
server.

```
"hut_local_identity": true,
"hut_online_id": "HUTPlayer",
"hut_account_id": 1000000001
```

- Only the switch needs setting: the other two have the defaults shown.
- It works only with `hut_local_mode` on, so that a game that believes it is online
  cannot reach anything outside this PC.
- `hut_online_id`: 3 to 16 letters, digits, `-` or `_`, starting with a letter.
  `hut_account_id`: any number but 0. With unusable values nobody is signed in, and the
  log says why.
- The first local user to log in holds the identity. Other local users stay signed out.
- Authorization-code and ID-token requests succeed, synchronous and asynchronous, with
  a random placeholder starting `HUTLOCAL-` (T-028). For any other user they answer
  "signed out".
- The log shows `[HutNp]` lines: the sign-in, the first state query, each state callback
  with the number of functions that received it, and each code or token request with its
  placeholder.
- PSN web requests still answer "not signed in".

The switch is off in a new `user\config.json`. `scripts\run-game.ps1 -Network -Identity`
switches it on for one run.

## Recreate the local clone

```
git -c core.longpaths=true clone --recurse-submodules --branch hut-local https://github.com/Luke-F-Harris/nhl24pc-hut.git C:\code\OpenNHL24HUT-emu
git -C C:\code\OpenNHL24HUT-emu remote add upstream https://github.com/HajDEO/nhl24pc.git
git -C C:\code\OpenNHL24HUT-emu remote set-url --push upstream DISABLED
```

## Notes

- Upstream's history contains prebuilt `release/nhl24.exe` files, so the private copy
  does too. This project does not run them; it builds from source (T-012).
- The emulator repository has its own `AGENTS.md`, written for that project. Follow its
  code-style points only (see "Untrusted text" in this repository's `AGENTS.md`).
