# ADR-0010: The account listener uses ASP.NET Core's web server

Status: Accepted by the owner 2026-11-29. Traces to: REQ-002, 003, 110, 143.
Unknowns: U1, U6.

## Context

After the first Blaze exchange, EA's account SDK in the game sends a gRPC request,
`GetAuthForPs4Client`, to `accounts.grpc.ea.com` (R-018). gRPC runs on HTTP/2, here over
TLS. For the game to get past it, a server on this PC has to answer it. The server so far
speaks Blaze packets and one fixed web reply over its own TCP and TLS listeners
(ADR-0001); it has no HTTP/2.

## Options considered

1. **ASP.NET Core's web server (Kestrel).** Part of .NET 10, maintained by Microsoft,
   speaks HTTP/2 over TLS. A new framework reference for `Hut.Server`; its runtime is
   already installed on this PC with the SDK.
2. **Our own HTTP/2.** No new dependency, but framing, header compression and flow
   control are much code for one request, and mistakes would be hard to tell apart from
   the game's behavior.
3. **A separate proxy program.** Another program to install, start and stop, against the
   owner's wish for little setup.

## Decision

The account listener uses ASP.NET Core's web server. Only that listener: the other
listeners stay as they are.

## Consequences

- `Hut.Server` references the `Microsoft.AspNetCore.App` framework. Running the server
  needs that runtime, which the .NET 10 SDK includes.
- The listener binds to loopback only (REQ-110) and uses the local certificate; nothing
  is added to Windows' certificate stores.
- Its requests and replies go to the protocol log like all others (REQ-120).
- Whether the protocol-buffer messages need a library of their own is not decided here.
  It follows from the finding on the messages (T-063); a further dependency needs the
  owner's approval.
- Whether the game accepts our certificate on this connection is not yet known (T-064).
