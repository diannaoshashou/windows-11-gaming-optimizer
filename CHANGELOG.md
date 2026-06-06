# CHANGELOG

## v0.2.0 - Security, rollback, and UI refactor

- Replaced forced step-by-step execution with a checklist dashboard.
- Added always-on preflight warning before system changes.
- Added conservative default selections only.
- Added risk labels, expected benefits, rollback labels, logs, backup folder access, and restore entry.
- Added registry backup sessions with `.reg` export and JSON state files.
- Added restore of most recent backup session.
- Added command-line path validation for user SID, user profile, and temp directory.
- Added exact temp cleanup path preview and count before deletion.
- Fixed Edge policy cleanup to avoid touching Edge Cookies, login state, Preferences, or User Data.
- Replaced broad Edge Game Assist matching with exact `Microsoft.Edge.GameAssist` preview/removal.
- Refactored Windows Update pause to default non-policy mode and add explicit advanced policy mode.
- Added clear action for Windows Update pause/policy values.
- Added Autoruns controlled download location and Authenticode publisher verification.
- Kept MSI Afterburner install interactive through winget or official page only.
- Documented unsigned EXE status, SHA256 verification, risk table, and manual release checklist.

## v0.1.0

- Initial student project prototype.
- Step-by-step optimizer flow.
- Basic logging and manual confirmation for selected high-risk items.
