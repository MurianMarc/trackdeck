CREATE TABLE IF NOT EXISTS time_log (
    id INTEGER PRIMARY KEY,
    event TEXT NOT NULL CHECK(event IN ('account_created', 'signed_in', 'clock_synchronized')),
    occurred_at TEXT NOT NULL CHECK(strftime('%Y-%m-%dT%H:%M:%fZ', occurred_at, '+0 seconds') IS occurred_at),
    source TEXT NOT NULL CHECK(source IN ('Windows', 'Internet UTC'))
) STRICT;

CREATE TABLE activity_order (
    id INTEGER PRIMARY KEY,
    asset_event_id INTEGER REFERENCES asset_activity(id) ON DELETE CASCADE,
    time_event_id INTEGER REFERENCES time_log(id) ON DELETE CASCADE,
    CHECK ((asset_event_id IS NULL) <> (time_event_id IS NULL))
) STRICT;

-- Preserve the best available ordering of existing events.
INSERT INTO activity_order(asset_event_id, time_event_id)
SELECT asset_event_id, time_event_id
FROM (
    SELECT id AS asset_event_id, NULL AS time_event_id, occurred_at FROM asset_activity
    UNION ALL
    SELECT NULL, id, occurred_at FROM time_log
)
ORDER BY occurred_at, asset_event_id, time_event_id;

CREATE TRIGGER order_asset_activity AFTER INSERT ON asset_activity
BEGIN
    INSERT INTO activity_order(asset_event_id) VALUES (NEW.id);
END;

CREATE TRIGGER order_time_log AFTER INSERT ON time_log
BEGIN
    INSERT INTO activity_order(time_event_id) VALUES (NEW.id);
END;

PRAGMA user_version = 2;
