CREATE TABLE IF NOT EXISTS reservations (
    id           TEXT NOT NULL PRIMARY KEY,
    equipment_id TEXT NOT NULL,
    start_utc    TEXT NOT NULL,
    end_utc      TEXT NOT NULL
);

-- The end comes first: a search by equipment and time skips every reservation that ended before.
CREATE INDEX IF NOT EXISTS ix_reservations_equipment_time ON reservations (equipment_id, end_utc, start_utc);

-- Databases created before the index above have this one, which it replaces.
DROP INDEX IF EXISTS ix_reservations_equipment;
