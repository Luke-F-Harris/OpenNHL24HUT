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

The first configure downloads GoogleTest from GitHub. Our tests are in
`shadps4_net_test` (`HutNetLogTest`).

At the pinned commit, `shadps4_net_lib_test`, `shadps4_net_kernel_test` and
`shadps4_http_test` do not link as upstream wrote them: `tests\CMakeLists.txt` leaves
out the code behind `Diag::NoteLog`. They were run once for T-021 with a temporary,
uncommitted empty version of that function.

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
