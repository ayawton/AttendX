# Live E2E suites

This folder contains the repeatable acceptance checks for the individual-pass attendance, event
dashboard, and audit/security features.

| Script | Covers |
|---|---|
| `attendx_qr_live_e2e.py` | Student individual pass, organizer pass scanning, duplicate/unknown passes, manual attendance |
| `attendx_dashboard_live_e2e.py` | Organizer event dashboard summaries, recent check-ins, and event-management shortcuts |
| `attendx_audit_security_smoke.ps1` | Activity logs, attendance modification, permissions, validation, and historical preservation |

## Individual-pass attendance E2E

`attendx_qr_live_e2e.py` is the acceptance pass for the individual-pass attendance feature.

| Requirement | Browser check |
|---|---|
| Individual Registration QR | Student pass page renders the `AXP-…` QR |
| Organizer Pass Check-In | Organizer types the pass code into the scanner and records attendance |
| Manual Attendance | Organizer changes a participant from Present to Excused |
| Check-In Timestamp | Scanner result shows the time, the database stores it, and a correction preserves it |
| Duplicate Check-In Prevention | Second pass scan is rejected without a second attendance row |
| Attendance Status | Present and Excused are verified in the UI and database |
| Unknown Pass Validation | A pass code that does not exist is rejected |

## Event dashboard E2E

`attendx_dashboard_live_e2e.py` verifies the four dashboard requirements in both the UI and the
database.

| Requirement | Browser check |
|---|---|
| Registration Summary | Confirmed/waitlisted/cancelled counts, seats remaining, capacity utilization, deadline, registration state, waitlist |
| Attendance Summary | Check-in rate, expected count, Present/Late/Excused/Absent, Not checked in, finalized behavior |
| Recent Check-Ins | Arrivals newest first, limit, and exclusion of Excused/Absent/unrecorded participants |
| Event Management Shortcuts | All shortcuts enabled for an ongoing event; scan/walk-in/QR/edit disabled for a completed event with reasons |

The script also verifies that an event stored as `Ongoing` but past its end time is presented as
`Completed` and that its check-in/edit shortcuts are disabled. Explicit `Absent` attendees remain
visible while the event is ongoing.

## Audit & Security HTTP smoke

`attendx_audit_security_smoke.ps1` starts the app if needed, creates a temporary admin/event fixture,
and checks:

- anonymous redirects and role-restricted page access
- organizer, admin, and student page loads
- attendance correction, required reason, and modification history
- activity-log filtering and CSV export
- cross-organization event isolation
- registration validation and duplicate prevention

## Prerequisites

- Python 3 with Playwright installed: `pip install playwright`
- Google Chrome installed. The Playwright scripts use `channel="chrome"`, so **no browser download is required**.
- `sqlcmd` on `PATH`.
- LocalDB database `attendx_db` with the seeded organization `ORG-BSCS-1004` and the student
  accounts used by each fixture.
- The app can start with `dotnet run`, or is already running at `BASE_URL`.

If Playwright is not installed, install it with the command above. If you specifically want
Playwright's bundled Chromium instead of system Chrome, run `playwright install chromium`, but it is
not needed on this machine.

## Run

From the repository root:

```powershell
python tools/e2e/attendx_qr_live_e2e.py
python tools/e2e/attendx_dashboard_live_e2e.py
powershell -NoProfile -ExecutionPolicy Bypass -File tools/e2e/attendx_audit_security_smoke.ps1
```

The Playwright scripts start the app on `http://127.0.0.1:5199` if it is not already running, open a
visible Chrome window, and close it when done.

Useful options:

```powershell
$env:SLOW_MO = "900"        # slower, easier to watch
$env:HEADLESS = "1"         # run without a visible window
$env:START_APP = "0"        # use an app that is already running
$env:BASE_URL = "http://127.0.0.1:52220"
$env:SQL_SERVER = "(localdb)\AttendXLocalDB"
$env:SQL_DB = "attendx_db"
$env:KEEP_FIXTURES = "1"    # leave temporary fixtures for inspection
```

## Database fixtures

The pass suite creates a temporary event titled `E2E QR Live Event …` and a registration with an
`AXP-…` pass for student `18972141`. It deletes those rows, their attendance rows, and the related
audit rows in a `finally` block. `KEEP_FIXTURES=1` skips the cleanup.

The dashboard suite creates a temporary event titled `E2E Dashboard Event …`, registrations covering
confirmed, waitlisted, and cancelled states, plus attendance rows for Present, Late, Excused, and
Absent. It deletes the temporary event, registrations, attendance rows, and its temporary user in a
`finally` block.

The audit smoke script creates a temporary admin/event fixture and removes its users, events, and
audit rows in a `finally` block.

## Artifacts

Playwright screenshots and app logs are written to:

```
%TEMP%\attendx-qr-e2e\
%TEMP%\attendx-dashboard-e2e\
```

Pass-check-in screenshots:

```
01_individual_pass_scan.png
02_duplicate_pass_scan.png
03_unknown_pass.png
04_manual_attendance_modal.png
05_manual_attendance_saved.png
06_individual_pass_qr.png
```

Dashboard screenshots:

```
01_dashboard_ongoing.png
02_dashboard_completed.png
```

The audit smoke script writes its full app log to `%TEMP%\attendx-smoke.out`.
