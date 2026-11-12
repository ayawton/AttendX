# Live individual-pass attendance E2E

`attendx_qr_live_e2e.py` drives a **visible Chrome window** through the real AttendX pass check-in UI
and verifies the result in both the pages and the local database. It is the acceptance pass for the
individual-pass attendance feature.

## What it covers

| Requirement | Browser check |
|---|---|
| Individual Registration QR | Student pass page renders the `AXP-…` QR |
| Organizer Pass Check-In | Organizer types the pass code into the scanner and records attendance |
| Manual Attendance | Organizer changes a participant from Present to Excused |
| Check-In Timestamp | Scanner result shows the time, the database stores it, and a correction preserves it |
| Duplicate Check-In Prevention | Second pass scan is rejected without a second attendance row |
| Attendance Status | Present and Excused are verified in the UI and database |
| Unknown Pass Validation | A pass code that does not exist is rejected |

## Prerequisites

- Python 3 with Playwright installed: `pip install playwright`
- Google Chrome installed. The script uses `channel="chrome"`, so **no browser download is required**.
- `sqlcmd` on `PATH`.
- LocalDB database `attendx_db` with the seeded organization `ORG-BSCS-1004` and student
  `18972141`.
- The app can start with `dotnet run`, or is already running at `BASE_URL`.

If Playwright is not installed, install it with the command above. If you specifically want
Playwright's bundled Chromium instead of system Chrome, run `playwright install chromium`, but it is
not needed on this machine.

## Run

From the repository root:

```powershell
python tools/e2e/attendx_qr_live_e2e.py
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
python tools/e2e/attendx_qr_live_e2e.py
```

## Database fixtures

The script creates a temporary event titled `E2E QR Live Event …` and a registration with an
`AXP-…` pass for student `18972141`. It deletes those rows and their attendance rows in a `finally`
block.

## Artifacts

Screenshots and the app log are written to:

```
%TEMP%\attendx-qr-e2e\
```

The screenshots are numbered in test order:

```
01_individual_pass_scan.png
02_duplicate_pass_scan.png
03_unknown_pass.png
04_manual_attendance_modal.png
05_manual_attendance_saved.png
06_individual_pass_qr.png
```
