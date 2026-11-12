# Live event dashboard E2E

`attendx_dashboard_live_e2e.py` drives a **visible Chrome window** through the real AttendX event
dashboard and verifies the four dashboard requirements in both the UI and the database.

## What it covers

| Requirement | Browser check |
|---|---|
| Registration Summary | Confirmed/waitlisted/cancelled counts, seats remaining, capacity utilization, deadline, registration state, waitlist |
| Attendance Summary | Check-in rate, expected count, Present/Late/Excused/Absent, Not checked in, finalized behavior |
| Recent Check-Ins | Arrivals newest first, limit, and exclusion of Excused/Absent/unrecorded participants |
| Event Management Shortcuts | All shortcuts enabled for an ongoing event; scan/walk-in/QR/edit disabled for a completed event with reasons |

The script also verifies that an event stored as `Ongoing` but past its end time is presented as
`Completed` and that its check-in/edit shortcuts are disabled. Explicit `Absent` attendees remain
visible while the event is ongoing.

## Prerequisites

- Python 3 with Playwright installed: `pip install playwright`
- Google Chrome installed. The script uses `channel="chrome"`, so **no browser download is required**.
- `sqlcmd` on `PATH`.
- LocalDB database `attendx_db` with the seeded organization `ORG-BSCS-1004` and the student accounts
  used by the fixture.
- The app can start with `dotnet run`, or is already running at `BASE_URL`.

## Run

From the repository root:

```powershell
python tools/e2e/attendx_dashboard_live_e2e.py
```

The script starts the app on `http://127.0.0.1:5199` if it is not already running, opens a visible
Chrome window, and closes it when done.

Useful options:

```powershell
$env:SLOW_MO = "900"        # slower, easier to watch
$env:HEADLESS = "1"         # run without a visible window
$env:BASE_URL = "http://127.0.0.1:52220"
$env:SQL_SERVER = "(localdb)\AttendXLocalDB"
$env:SQL_DB = "attendx_db"
python tools/e2e/attendx_dashboard_live_e2e.py
```

## Database fixtures

The script creates a temporary event titled `E2E Dashboard Event …`, registrations covering
confirmed, waitlisted, and cancelled states, plus attendance rows for Present, Late, Excused, and
Absent. It deletes the temporary event, registrations, attendance rows, and its temporary user in a
`finally` block.

## Artifacts

Screenshots and the app log are written to:

```
%TEMP%\attendx-dashboard-e2e\
```

Expected screenshots:

```
01_dashboard_ongoing.png
02_dashboard_completed.png
```
