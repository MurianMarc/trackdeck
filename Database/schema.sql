-- TrackDeck Beta 3.0. AssetStore applies this schema once inside the import transaction.
-- Foreign keys are enabled on each connection.

CREATE TABLE asset_types (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL COLLATE NOCASE UNIQUE
        CHECK (name = trim(name) AND length(name) BETWEEN 1 AND 60)
) STRICT;

CREATE TABLE locations (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL COLLATE NOCASE UNIQUE
        CHECK (name = trim(name) AND length(name) BETWEEN 1 AND 80)
) STRICT;

CREATE TABLE assets (
    id INTEGER PRIMARY KEY,
    tag TEXT NOT NULL COLLATE NOCASE UNIQUE
        CHECK (tag = trim(tag) AND tag = upper(tag) AND length(tag) BETWEEN 1 AND 40),
    name TEXT NOT NULL CHECK (name = trim(name) AND length(name) BETWEEN 1 AND 100),
    type_id INTEGER NOT NULL REFERENCES asset_types(id) ON DELETE RESTRICT,
    location_id INTEGER NOT NULL REFERENCES locations(id) ON DELETE RESTRICT,
    recorded_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        CHECK (strftime('%Y-%m-%dT%H:%M:%fZ', recorded_at, '+0 seconds') IS recorded_at)
) STRICT;
CREATE INDEX assets_by_type ON assets(type_id, name);
CREATE INDEX assets_by_location ON assets(location_id, name);

CREATE TABLE field_definitions (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL COLLATE NOCASE UNIQUE
        CHECK (name = trim(name) AND length(name) BETWEEN 1 AND 40)
        CHECK (lower(name) NOT IN ('tag','asset tag','name','asset name','category','type','asset type',
            'location','status','assignee','assigned to','repair note'))
) STRICT;

CREATE TABLE asset_field_values (
    asset_id INTEGER NOT NULL REFERENCES assets(id) ON DELETE CASCADE,
    field_id INTEGER NOT NULL REFERENCES field_definitions(id) ON DELETE RESTRICT,
    value TEXT NOT NULL CHECK (value = trim(value) AND length(value) BETWEEN 1 AND 120),
    PRIMARY KEY (asset_id, field_id)
) STRICT;
CREATE INDEX asset_fields_by_definition ON asset_field_values(field_id, value);

-- Account identity and equipment assignee are different concepts.
CREATE TABLE local_accounts (
    id INTEGER PRIMARY KEY,
    username TEXT NOT NULL COLLATE NOCASE UNIQUE
        CHECK (username = trim(username) AND length(username) BETWEEN 1 AND 80),
    password_algorithm TEXT NOT NULL DEFAULT 'pbkdf2-sha256'
        CHECK (password_algorithm = 'pbkdf2-sha256'),
    iterations INTEGER NOT NULL CHECK (iterations >= 600000),
    salt BLOB NOT NULL CHECK (length(salt) >= 16),
    password_hash BLOB NOT NULL CHECK (length(password_hash) = 32),
    recorded_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        CHECK (strftime('%Y-%m-%dT%H:%M:%fZ', recorded_at, '+0 seconds') IS recorded_at)
) STRICT;

CREATE TABLE assignments (
    id INTEGER PRIMARY KEY,
    asset_id INTEGER NOT NULL REFERENCES assets(id) ON DELETE RESTRICT,
    assignee TEXT NOT NULL CHECK (assignee = trim(assignee) AND length(assignee) BETWEEN 1 AND 100),
    recorded_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        CHECK (strftime('%Y-%m-%dT%H:%M:%fZ', recorded_at, '+0 seconds') IS recorded_at),
    returned_at TEXT CHECK (returned_at IS NULL OR (strftime('%Y-%m-%dT%H:%M:%fZ', returned_at, '+0 seconds') IS returned_at AND returned_at >= recorded_at))
) STRICT;
CREATE UNIQUE INDEX one_active_assignment ON assignments(asset_id) WHERE returned_at IS NULL;
CREATE INDEX assignment_history ON assignments(asset_id, recorded_at);

CREATE TABLE repairs (
    id INTEGER PRIMARY KEY,
    asset_id INTEGER NOT NULL REFERENCES assets(id) ON DELETE RESTRICT,
    note TEXT NOT NULL CHECK (note = trim(note) AND length(note) BETWEEN 1 AND 300),
    recorded_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        CHECK (strftime('%Y-%m-%dT%H:%M:%fZ', recorded_at, '+0 seconds') IS recorded_at),
    closed_at TEXT CHECK (closed_at IS NULL OR (strftime('%Y-%m-%dT%H:%M:%fZ', closed_at, '+0 seconds') IS closed_at AND closed_at >= recorded_at)),
    closing_note TEXT CHECK (closing_note IS NULL OR (
        closed_at IS NOT NULL AND closing_note = trim(closing_note) AND length(closing_note) BETWEEN 1 AND 300))
) STRICT;
CREATE UNIQUE INDEX one_open_repair ON repairs(asset_id) WHERE closed_at IS NULL;
CREATE INDEX repair_history ON repairs(asset_id, recorded_at);

CREATE TRIGGER block_assignment_during_repair
BEFORE INSERT ON assignments
WHEN NEW.returned_at IS NULL AND EXISTS (
    SELECT 1 FROM repairs WHERE asset_id = NEW.asset_id AND closed_at IS NULL
)
BEGIN
    SELECT RAISE(ABORT, 'Close the repair before assigning this asset.');
END;

-- Existing assignments survive a repair. A return is allowed during a repair.
-- Reassignment closes the old row and inserts a new one in one transaction.
CREATE TRIGGER assignments_only_close
BEFORE UPDATE ON assignments
WHEN NEW.id <> OLD.id OR NEW.asset_id <> OLD.asset_id OR NEW.assignee <> OLD.assignee
    OR NEW.recorded_at <> OLD.recorded_at OR OLD.returned_at IS NOT NULL OR NEW.returned_at IS NULL
BEGIN
    SELECT RAISE(ABORT, 'Return the open assignment or insert a new assignment.');
END;

CREATE TRIGGER repairs_only_close
BEFORE UPDATE ON repairs
WHEN NEW.id <> OLD.id OR NEW.asset_id <> OLD.asset_id OR NEW.note <> OLD.note
    OR NEW.recorded_at <> OLD.recorded_at OR OLD.closed_at IS NOT NULL OR NEW.closed_at IS NULL
BEGIN
    SELECT RAISE(ABORT, 'Close the open repair or insert a new repair.');
END;

-- Insert an activity row in the same transaction as the corresponding change.
CREATE TABLE asset_activity (
    id INTEGER PRIMARY KEY,
    asset_id INTEGER NOT NULL REFERENCES assets(id) ON DELETE RESTRICT,
    actor_id INTEGER REFERENCES local_accounts(id) ON DELETE SET NULL,
    event_type TEXT NOT NULL CHECK (event_type IN (
        'imported', 'registered', 'moved', 'assigned', 'returned', 'repair_opened', 'repair_closed', 'fields_updated'
    )),
    summary TEXT NOT NULL CHECK (summary = trim(summary) AND length(summary) BETWEEN 1 AND 300),
    occurred_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        CHECK (strftime('%Y-%m-%dT%H:%M:%fZ', occurred_at, '+0 seconds') IS occurred_at)
) STRICT;
CREATE INDEX activity_latest ON asset_activity(occurred_at DESC, id DESC);
CREATE INDEX activity_by_asset ON asset_activity(asset_id, occurred_at DESC, id DESC);

CREATE VIEW current_assets AS
SELECT a.id, a.tag, a.name, t.name AS asset_type, l.name AS location,
       assignment.assignee, repair.note AS repair_note,
       CASE WHEN repair.id IS NOT NULL THEN 'Under maintenance'
            WHEN assignment.id IS NOT NULL THEN 'Assigned'
            ELSE 'Available' END AS status
FROM assets a
JOIN asset_types t ON t.id = a.type_id
JOIN locations l ON l.id = a.location_id
LEFT JOIN assignments assignment ON assignment.asset_id = a.id AND assignment.returned_at IS NULL
LEFT JOIN repairs repair ON repair.asset_id = a.id AND repair.closed_at IS NULL;

CREATE VIEW dashboard_counts AS
SELECT count(*) AS total,
       count(*) FILTER (WHERE status = 'Available') AS available,
       count(*) FILTER (WHERE status = 'Assigned') AS assigned,
       count(*) FILTER (WHERE status = 'Under maintenance') AS under_maintenance
FROM current_assets;

CREATE TABLE time_log (
  id INTEGER PRIMARY KEY,
  event TEXT NOT NULL CHECK(event IN ('account_created', 'signed_in', 'clock_synchronized')),
  occurred_at TEXT NOT NULL CHECK(strftime('%Y-%m-%dT%H:%M:%fZ', occurred_at, '+0 seconds') IS occurred_at),
  source TEXT NOT NULL CHECK(source IN ('Windows', 'Internet UTC'))
) STRICT;
PRAGMA user_version = 1;
