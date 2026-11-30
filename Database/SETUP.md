# TrackDeck 3.1 local storage

Open the solution in Visual Studio and restore the Microsoft.Data.Sqlite dependency. Selecting Login initializes the embedded schema in `%LOCALAPPDATA%\TrackDeck\Beta3\trackdeck.db`. SQLite runs inside the app.

On first initialization, TrackDeck imports compatible `assets.json` and `account.json` from `%LOCALAPPDATA%\TrackDeck\Beta2`. The import copies tags, extra fields, current locations, current assignees, open repairs, and the existing local password hash. It does not invent earlier activity. Schema creation and import happen in one transaction, so a failed import leaves the original JSON available and the import can be retried.

`schema.sql` is the embedded bootstrap script. `schema-draft.sql` and the draft README describe the earlier Beta 2.5 design. The local account is for the Windows profile's copy of TrackDeck.

Beta 3.1 upgrades existing Beta 3 databases and databases manually initialized from the Beta 2.5 draft in place. It creates the missing time log when needed and preserves records already in SQLite. The database stays at the same location.

## Clock and activity

TrackDeck starts with the Windows clock and tries Cloudflare's public NTP service in the background. A valid response supplies UTC for the dashboard and event timestamps. If synchronization fails or its sample expires, TrackDeck falls back to Windows time. It does not change the Windows clock. Recent Activity displays UTC and lists newly recorded events in the order TrackDeck saved them. It records successful sign-ins, asset changes, and synchronization events made while signed in. The header labels Windows time as local and synchronized time as Internet UTC. Only the time request is sent to the time server.
