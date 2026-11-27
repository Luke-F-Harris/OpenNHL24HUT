# ADR-0001: Server language and runtime: C# on .NET 10

Status: Proposed (2026-11-27). Traces to: REQ-003, 103, 130, 140, 143.

## Context

The local server must speak a binary protocol over TCP and TLS, keep a small database,
and be easy for AI agents to build and test in short sessions. The owner is a
professional developer. .NET SDK 10.0.302 is already installed. The closest prior work
(ZamboniDevelopment, BlazeSDK) is MIT-licensed C#.

## Options considered

1. **C# on .NET 10.** Prior Blaze work is in C#, so codec ideas and component structure
   can be studied and, where the license allows, reused with attribution. Strong
   standard library for sockets, TLS and SQLite; fast test runner; one toolchain.
2. **Rust.** PocketRelay (a Blaze 3 server) and a TDF library exist in Rust. Excellent
   for binary parsing, but slower iteration and nothing installed.
3. **Python.** Fastest for exploration, weaker for a long-lived typed codebase with
   many message types; TLS control for unusual clients is limited.
4. **C++ inside the emulator.** No separate process, but ties our code to the GPL
   emulator and its build times, and makes testing without the game hard.

## Decision

C# on .NET 10 for the server, admin tool and extraction tool. Tests with xUnit.
Lint with `dotnet format --verify-no-changes` and compiler warnings as errors.

Throwaway exploration scripts in spikes may use any language already on the PC, but
nothing outside C# becomes part of the product without a new ADR.

## Consequences

- One `dotnet` command builds and tests everything that needs no game files.
- If ProtoSSL requires TLS versions or ciphers that .NET on Windows 11 refuses, a
  managed TLS library or a small proxy will be needed; that would be a new ADR.
- Emulator changes remain C++ in the emulator's own repository (ADR-0007).
