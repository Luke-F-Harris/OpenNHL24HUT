# ADR-0002: Storage: SQLite, two files, ledger for coins

Status: Proposed (2026-11-27). Traces to: REQ-011, 020, 021, 022, 023, 031, 102.

## Context

One player, one PC, small data. Requirements: survive restarts and crashes without
half-applied changes, back up and reset easily, inspectable by the owner.

## Options considered

1. **SQLite.** Single file, transactions, online backup, no service to run.
2. **JSON files.** Simplest to read, but no atomic multi-file changes; crash safety
   would have to be hand-built.
3. **LiteDB or another embedded document store.** Convenient for unknown message
   shapes, but less tooling and weaker guarantees than SQLite.
4. **PostgreSQL or similar.** A service to install and run; no benefit here.

## Decision

SQLite through `Microsoft.Data.Sqlite`, with hand-written SQL and forward-only numbered
migrations (no ORM). Two files under `.local\data\`:

- `catalog.db`: reference data produced by the extraction tool; replaceable.
- `club.db`: the player's club and history.

Write-ahead logging on. Every coin change is a row in a `ledger` table, and the club's
balance must equal the ledger sum. Game data whose meaning is not yet known is kept as
opaque values in `kv_blob` so nothing the game saves is lost while formats are learned.

## Consequences

- Backup is a consistent file copy via SQLite's backup API; reset is "back up, then
  delete `club.db`".
- Resetting the club never destroys the catalog.
- Hand-written SQL means migrations need tests; the integration suite runs all
  migrations from empty on every run.
