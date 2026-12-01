namespace Hut.Data;

/// <summary>One numbered step of the club database's schema.</summary>
public sealed record Migration(int Version, string Sql);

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
    ];
}
