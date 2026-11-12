# Live QR attendance E2E

`attendx_qr_live_e2e.py` drives a **visible Chrome window** through the real AttendX QR attendance UI
and verifies the result in both the pages and the local database. It is the acceptance pass for the
QR check-in feature set.

## What it covers

| Requirement | Browser check |
|---|---|
| QR Code Attendance | Event QR rendered as an SVG with the visible `EVT-…` code |
| Individual Registration QR | Student pass page renders the `AXP-…` QR |
| Event QR Attendance | Student enters the event code on the scan page and checks in |
| Manual Attendance | Organizer changes a participant from Present to Excused |
| Check-In Timestamp | Scanner result shows the time, the database stores it, and a correction preserves it |
| Duplicate Check-In Prevention | Second pass scan and second scan-page visit are rejected/locked |
| Attendance Status | Present and Excused are verified in the UI and database |
| Registration Validation | Student without a confirmed registration is blocked with disabled controls |

## Prerequisites

- Python 3 with Playwright installed: `pip install playwright`
- Google Chrome installed. The script uses `channel="chrome"`, so **no browser download is required**.
- `sqlcmd` on `PATH`.
- LocalDB database `attendx_db` with the seeded organization `ORG-BSCS-1004` and students
  `18972141` and `2024-00123`.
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

The script creates a temporary event titled `E2E QR Live Event …`, registrations for students
`18972141` and `2024-00123`, and a temporary `E2E-QR-NOREG` student used for registration validation.
It deletes those rows, their attendance rows, and the related audit rows in a `finally` block.

## Artifacts

Screenshots and the app log are written to:

```
%TEMP%\attendx-qr-e2e\
```

The screenshots are numbered in test order:

```
01_event_qr.png
02_individual_pass_scan.png
03_duplicate_pass_scan.png
04_manual_attendance_modal.png
05_manual_attendance_saved.png
06_individual_pass_qr.png
07_event_qr_checkin.png
08_duplicate_event_qr.png
09_registration_validation.png
```
