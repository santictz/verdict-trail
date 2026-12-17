CREATE TABLE IF NOT EXISTS reservations (
    id           TEXT NOT NULL PRIMARY KEY,
    equipment_id TEXT NOT NULL,
    start_utc    TEXT NOT NULL,
    end_utc      TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_reservations_equipment ON reservations (equipment_id);
