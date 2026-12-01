# TrackDeck 3.1 local storage

Open the solution in Visual Studio and restore the Microsoft.Data.Sqlite dependency. Selecting Login initializes the embedded schema in `%LOCALAPPDATA%\TrackDeck\Beta3\trackdeck.db`. SQLite runs inside the app.

On first initialization, TrackDeck imports compatible `assets.json` and `account.json` from `%LOCALAPPDATA%\TrackDeck\Beta2`. The import copies tags, extra fields, current locations, current assignees, open repairs, and the existing local password hash. It does not invent earlier activity. Schema creation and import happen in one transaction, so a failed import leaves the original JSON available and the import can be retried.

`schema.sql` is the embedded bootstrap script. `schema-draft.sql` and the draft README describe the earlier Beta 2.5 design. The local account is for the Windows profile's copy of TrackDeck.

Beta 3.1 upgrades existing Beta 3 databases and databases manually initialized from the Beta 2.5 draft in place. It creates the missing time log when needed and preserves records already in SQLite. The database stays at the same location.

## Clock and activity

TrackDeck uses the Windows system clock. It stores event timestamps in UTC and displays dashboard times in the Windows local time zone. The dashboard shows equipment activity in save order. Account events are retained in the local database.

Choose **Log in**, then **Demo sign-in**. The demo workspace uses a separate SQLite file at `%LOCALAPPDATA%\TrackDeck\Beta3\Demo\trackdeck.db` and seeds sample equipment and three accounts on first open. Use `demo.inventory`, `demo.assignments`, or `demo.maintenance` with password `1234567890`. All three accounts have the same demo access.
