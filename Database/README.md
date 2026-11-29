# TrackDeck database draft

This is a standby schema for an embedded SQLite database. Beta 2.5 uses the same local JSON storage as Beta 2.4. The schema requires no database host, credentials, or new app packages.

## Schema

| Objects | Purpose |
| --- | --- |
| `assets`, `asset_types`, `locations` | Track one asset per unique tag. Types and locations are reusable. |
| `field_definitions`, `asset_field_values` | Reuse extra field names across assets and store one value per field on each asset. |
| `assignments`, `repairs` | Keep history with at most one active assignment and one open repair per asset. |
| `local_accounts` | Store account names and password verification material. Assignees remain person or department names. |
| `asset_activity` | Record what changed, when, and the account that made the change when known. |
| `current_assets`, `dashboard_counts` | Derive display status and counts from the same rules. An open repair takes precedence over an active assignment. |

New assignments are blocked while a repair is open. An existing assignment can remain in place during a repair and can be returned. Close the repair before reassigning. Use one transaction for each change and its activity record. Store timestamps in UTC as `YYYY-MM-DDTHH:mm:ss.fffZ` so dates sort and compare consistently. Display time in the user's local zone. Use a SQLite build that supports strict tables, and enable foreign keys on every connection.

## Stages for a future cutover

1. **Back up and inspect.** Copy the current asset and account JSON files. Check required values and lengths. Resolve duplicate tags, types, locations, and extra field names using the same case-insensitive rules as TrackDeck. SQLite's built-in `NOCASE` handles ASCII, so do the matching in the importer for other characters.
2. **Map to a fresh database.** Map `Tag` and `Name` into assets, `Category` into types, `Location` into locations, and `Labels` into field definitions and values. Map nonblank `AssignedTo` into an active assignment and nonblank `RepairNote` into an open repair. If both exist, import the assignment first to preserve the current state. Use the import time as the record time for legacy rows. Keep credentials in JSON unless account migration is explicitly included. If included, decode the stored salt and hash into blobs and retain the matching PBKDF2 settings.
3. **Validate before switching.** Import in one transaction. Compare each asset's tag, name, type, location, assignee, open repair, and extra fields with the JSON source. Reconcile status counts and run `PRAGMA foreign_key_check`. Verify a duplicate tag and a new assignment during a repair are blocked.
4. **Switch only after approval.** Keep the JSON backup through acceptance testing. Decide how to reconcile changes made after cutover before returning to JSON.

The draft captures current behavior and a future activity log. Earlier JSON versions keep only current state, so the importer can record an import event without fabricating past moves, assignments, or repairs.
