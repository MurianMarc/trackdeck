# TrackDeck Beta 2.5

Beta 2.5 prepares the database design while TrackDeck continues to use JSON. See [the database draft](Database/README.md) for the schema and future cutover stages.

## Planned dashboard work

Replace the dashboard's sample numbers with counts from the saved asset register. Use Available, Assigned, and Under maintenance as the status groups.

Populate Recent Activity with successful asset saves, moves, assignments, returns, and repair updates. Store each event together with its asset change so a failed save leaves both unchanged. Record event times in UTC and display them in local time.

Verify one projector from registration through assignment and repair. Reopen TrackDeck and check that the counts and activity agree with the asset register. Also check that a rejected duplicate or blocked assignment creates no activity entry.
