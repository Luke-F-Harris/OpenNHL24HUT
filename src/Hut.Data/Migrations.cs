

using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// One numbered step of the club database's schema: SQL, then, where rows must be rewritten by
/// rules the database does not hold, a step in code and more SQL. All in one transaction.
/// </summary>
public sealed record Migration(int Version, string Sql)
{
    /// <summary>Run after <see cref="Sql"/>; given the path of catalog.db.</summary>
    internal Action<SqliteConnection, SqliteTransaction, string>? Rewrite { get; init; }

    /// <summary>Run after <see cref="Rewrite"/>.</summary>
    internal string? Finish { get; init; }
}

/// <summary>
/// The schema of club.db (design 3.10), forward only (ADR-0002): a step is never edited
/// once released; a change is a new step with the next number. Hand-written SQL, no ORM.
/// </summary>
public static class Migrations
{
    public static IReadOnlyList<Migration> All { get; } =
    [
        new(1, """
            CREATE TABLE club (
                id            INTEGER PRIMARY KEY CHECK (id = 1),
                name          TEXT    NOT NULL,
                abbreviation  TEXT    NOT NULL,
                created_at    TEXT    NOT NULL,
                coins         INTEGER NOT NULL CHECK (coins >= 0),
                settings_json TEXT    NOT NULL DEFAULT '{}'
            );

            CREATE TABLE card (
                id          INTEGER PRIMARY KEY,
                catalog_id  INTEGER NOT NULL,
                acquired_at TEXT    NOT NULL,
                source      TEXT    NOT NULL,
                state_json  TEXT    NOT NULL DEFAULT '{}'
            );

            CREATE TABLE lineup (
                id         INTEGER PRIMARY KEY,
                name       TEXT    NOT NULL,
                is_active  INTEGER NOT NULL CHECK (is_active IN (0, 1)),
                updated_at TEXT    NOT NULL
            );

            CREATE TABLE lineup_slot (
                lineup_id INTEGER NOT NULL REFERENCES lineup (id),
                slot      INTEGER NOT NULL,
                card_id   INTEGER NOT NULL REFERENCES card (id),
                PRIMARY KEY (lineup_id, slot),
                UNIQUE (lineup_id, card_id)
            );

            CREATE TABLE ledger (
                id           INTEGER PRIMARY KEY,
                at           TEXT    NOT NULL,
                kind         TEXT    NOT NULL,
                coins_delta  INTEGER NOT NULL,
                ref_type     TEXT,
                ref_id       INTEGER,
                note         TEXT
            );
            """),
        // T-120, design 3.10: 75 positions per lineup, a card may repeat, a position may be empty
        // (card_id null); five values per lineup kept as received; one lineup active.
        new(2, """
            ALTER TABLE lineup ADD COLUMN stgy BLOB;
            ALTER TABLE lineup ADD COLUMN abty BLOB;
            ALTER TABLE lineup ADD COLUMN auct BLOB;
            ALTER TABLE lineup ADD COLUMN augh BLOB;
            ALTER TABLE lineup ADD COLUMN autm BLOB;
            ALTER TABLE lineup_slot RENAME TO lineup_slot_v1;
            CREATE TABLE lineup_slot (
                lineup_id INTEGER NOT NULL REFERENCES lineup (id),
                slot      INTEGER NOT NULL CHECK (slot BETWEEN 1 AND 75),
                card_id   INTEGER REFERENCES card (id),
                PRIMARY KEY (lineup_id, slot)
            );
            """)
        {
            Rewrite = LineupPositionsMigration.Run,
            Finish = """
                DROP TABLE lineup_slot_v1;
                CREATE UNIQUE INDEX lineup_one_active ON lineup (is_active) WHERE is_active = 1;
                """,
        },
    ];
}
