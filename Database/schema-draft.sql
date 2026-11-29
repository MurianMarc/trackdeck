-- TrackDeck storage draft. The WPF beta does not run this script.
-- Use uppercase tags in the application before writing them to the database.
-- Keep the maintenance assignment rule in the same transaction as the update.
CREATE TABLE assets (
    tag VARCHAR(40) PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    category VARCHAR(60) NOT NULL,
    location VARCHAR(80) NOT NULL,
    assigned_to VARCHAR(100)
);

CREATE TABLE maintenance_records (
    maintenance_id INTEGER PRIMARY KEY,
    asset_tag VARCHAR(40) NOT NULL REFERENCES assets(tag),
    note VARCHAR(300) NOT NULL,
    opened_at TIMESTAMP NOT NULL,
    closed_at TIMESTAMP,
    CHECK (closed_at IS NULL OR closed_at >= opened_at)
);

-- Before migration, choose an engine and enforce one open repair per asset.
-- Derive status from open repairs and the current assignee.
