# ADR-0004: Redirection and isolation: emulator redirect table plus firewall rule

Status: Proposed, provisional until the M2 gate (2026-11-27).
Traces to: REQ-002, 110, 111, 114, 141. Unknown: U6.

## Context

Every connection the game makes must end at 127.0.0.1 or be refused, with two
independent layers and a log that proves it. The emulator resolves names through
Windows and opens real sockets (design evidence E4). The game's own TLS code
(ProtoSSL) probably checks server certificates itself. The owner allows emulator
changes, hosts-file edits, a firewall rule and a local root certificate, and prefers
emulator-only changes where they work.

## Options considered

For redirection:

1. **Redirect table inside the emulator's resolver**, plus a guard that refuses any
   non-loopback connect. Per-process, no admin rights, removed by simply not using our
   build, and it produces the connection log we need.
2. **Hosts file.** Works without emulator changes, but is system-wide, needs admin
   rights, cannot cover hard-coded IP addresses, and does not log.
3. **Local DNS server.** More moving parts than either, same gaps as the hosts file.

For the second layer:

1. **Windows firewall outbound rule for our emulator executable**: block everything
   except loopback.
2. **Disable the network adapter while playing.** Effective but disruptive.

For certificate checks (only if confirmed necessary):

1. **Memory patch through the emulator's existing patch file** to relax or redirect
   ProtoSSL's verification.
2. **Edit the game binary on disk.** Rejected: the game folder is read-only (REQ-100).
3. **Find a certificate the unmodified game accepts.** Not possible without EA's
   private keys; rejected.

## Decision

- Primary layer: redirect table and loopback guard in our emulator build. With the
  guard on, a host name not in the table fails to resolve and a non-loopback address
  is refused; both are logged.
- Second layer: a firewall rule added by `start.ps1` and removed by `stop.ps1`.
- Hosts file: fallback only, and only with a new note in this ADR saying why.
- Certificates: a local authority and server certificate are generated at setup under
  `.local\certs\`. If ProtoSSL rejects them, a memory patch in our own `nhl24.xml`
  entry for 1.60 is the route; its exact form is decided by the M2 spike and recorded
  here.
- The server binds to 127.0.0.1 only and refuses any other bind address.
- shadNet stays disabled, and its host is mapped to failure in the redirect table.

## Amendment 2026-11-28 (owner approved)

R-002 found that the emulator's HTTP client looks up host names itself, and that
DirtySDK's ProtoHttp, likely including the redirector request, goes through it. So:

- The redirect table and the guard apply to the HTTP client as well as the resolver.
- ProtoSSL is not the only certificate check in play. A memory patch is considered only
  for a connection that is shown to need it.

## Amendment 2026-11-28, second (owner approved)

The loopback guard (T-023) filters what the emulator sends, not who connects to a port
the game listens on. So:

- The second layer blocks inbound as well as outbound traffic between the emulator
  executable and any non-loopback address.
- The game is not launched with networking on unless `hut_local_mode` is on.

## Amendment 2026-11-28, third (owner approved)

So that playing from a desktop shortcut needs no permission prompt each time, the
launcher stops with `stop.ps1 -KeepFirewall`: the two firewall rules stay between
sessions. They affect only our emulator executable. `status.ps1` lists them, and
`stop.ps1` without the switch removes them.

## Consequences

- The firewall rule needs an elevated PowerShell for start and stop. The scripts ask
  for elevation only for that step and record what they changed so it can always be
  undone.
- A firewall rule keyed to the executable path must be recreated if the emulator
  build folder moves.
- A refused non-loopback attempt counts as a test failure even though nothing left the
  PC: it means the table is missing a host.
- Memory patches are tied to one game version. This is acceptable because only 1.60 is
  targeted.
