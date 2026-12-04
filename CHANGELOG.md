# TrackDeck beta changelog

## 1.x · Working wireframes

| Release | Fixes and changes |
| --- | --- |
| **Beta 1** | Saved the original WPF prototype as the first GitHub commit. Added a runnable Visual Studio solution, embedded export assets, and connected landing, sign-in, and dashboard wireframes. |
| **Beta 1.1** | Restored Inter, the Rubik Glitch wordmark, and the missing landing icons. Corrected clipped text and border geometry. Added the Assets and Assignment wireframes. Recreated the dimmed, animated navigation overlay and linked its screens. Added editable sign-in fields and made Assignment Cancel return to Assets. Kept the project free of NuGet dependencies. |

Beta 1.1 closed the wireframe phase.

## 2.x · Interactive beta

| Release | Fixes and changes |
| --- | --- |
| **Beta 2.0** | Made Assets searchable and added asset registration, case-insensitive duplicate-tag validation, and local JSON persistence. Added interactive moves, assignments, returns, and a Maintenance tab. Blocked assignment during an open repair. Added sample assets across four categories and the initial two-table SQL draft. |
| **Beta 2.1** | Brought the interactive screens closer to the Figma wireframes with dark tables, blue outlines, the gold search control, category filters, status badges, matching controls, and the maintenance warning on Assignment. Fixed table column and search-field clipping found during rendering checks. |
| **Beta 2.2** | Made Asset type an editable dropdown with type-ahead suggestions. Saved new types for reuse. Added optional custom field names and values, reusable label suggestions, and search by label name or value. |
| **Beta 2.3** | Replaced the separate custom-label staging list with editable name/value pairs, a remove control for each field, and one visible Save asset action. Matched dropdown fields, option lists, and the Extra fields toggle to the blue-and-gold palette. Combined those palette changes into the Beta 2.3 commit. |
| **Beta 2.4** | Added a live dashboard system clock and local login verification. Added first-run account setup and password confirmation. Kept passwords masked and stored salted hashes. Verified invalid credentials cannot open the dashboard and checked midnight rollover. |
| **Beta 2.5** | Expanded the standby SQLite draft with a complete asset schema, assignment and repair history, login identities, activity, constraints, indexes, and dashboard views. Added the migration checklist and this changelog. TrackDeck continues to use JSON. |

## 3.x · Local database

- **Beta 3.0** moves assets and the local account to SQLite and imports compatible Beta 2 JSON on first run. The dashboard shows live counts and logged activity. It introduced clock display and synchronization. Screen transitions crossfade, the sidebar animates open and closed, and controls use animated highlights. Search filters an in-memory snapshot between edits. The Users tab shows the local account and current assignees. The sidebar's Log out button returns to the landing screen and requires sign-in again.
- **Beta 3.1** protects active assignments and repairs from outdated windows and saves optional repair closing notes. Assignment actions preserve unfinished edits and report when no change was needed. Sign Up opens account setup on a fresh profile, and the setup form updates when an account becomes available. Dashboard totals and activity refresh in the background. Activity stays in save order when the clock moves backward, uses labeled UTC timestamps, and the clock handles failed synchronization. The asset grid sorts by status and loads assets and custom fields together. Accented name matching is consistent for new lookups and assignee totals. Existing Beta 3 databases and databases built from the earlier draft upgrade in place.

## Beta 4.0 · PAU-inspired redesign

### Layout and navigation

- Applies a PAU-inspired navy and neutral palette across all seven screens. The desktop layout now stretches with the window, and shared control and focus styles keep the screens consistent.
- Reduces the landing page to the TrackDeck title and two actions, **Log in** and **Sign up**.
- Gives the navigation drawer a compact close icon, a visible current-page state and a clearly labeled **Log out** action.

### Login and demo workspace

- Uses a white login page with stacked fields, a navy **Log in** button and the TrackDeck logo. The mark also appears on the landing page, in the navigation drawer and as the Windows application icon. Password and confirmation fields start masked and use accessible eye controls to switch visibility.
- Adds **Demo sign-in** on the login page. The separate SQLite demo workspace seeds sample equipment and the accounts `demo.inventory`, `demo.assignments` and `demo.maintenance`. All three share the demo password `1234567890` and have equal access within that workspace. The Users screen identifies the signed-in account alongside equipment assignees.

### Dashboard and time

- Retains live totals and uses blue for Total assets, green for Available, gold for Assigned and orange for Under maintenance.
- Replaces the mixed activity list with an equipment activity table showing action, asset tag and local time. Existing imported equipment appears as **Added to inventory**. Account and historical clock records stay in the database.
- Uses the Windows system clock and shows its local time on the dashboard. Event timestamps are stored in UTC and activity stays in save order when the clock moves backward.

### Assets, assignments and maintenance

- Opens **Add asset** on demand. It uses a side panel on wide windows and the full workspace on smaller windows. Closing the form keeps the draft.
- Makes the asset-type field selection-only. Location and assignee fields offer reusable suggestions and accept new values. Removes extra tags from registration and search while preserving existing stored values.
- Keeps asset search, type filtering, status sorting and empty-result feedback in the register.
- Shows the selected asset's details alongside move, assignment, return and repair actions. Retains the Beta 3.1 protections against stale writes, preserves pending assignment edits, and saves optional repair closing notes.
