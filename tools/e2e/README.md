# Live end-to-end checks

This folder contains the repeatable acceptance checks for the QR attendance and audit/security
features.

- `attendx_qr_live_e2e.py` — headed Playwright QR attendance suite.
- `attendx_audit_security_smoke.ps1` — HTTP smoke pass for activity logs, attendance modification,
  permissions, validation, and historical preservation.

## What it covers

| Requirement | Browser check |
|---|---|
| QR Code Attendance | Event QR is rendered as an SVG and the code is visible |
| Individual Registration QR | Student pass page renders the individual pass as a QR |
| Event QR Attendance | Student types the event code on the scan page and checks in |
| Manual Attendance | Organizer changes a participant from Present to Excused with a reason |
| Check-In Timestamp | Scanner result shows the time; the database stores it; corrections keep it |
| Duplicate Check-In Prevention | Second pass scan and second scan-page visit are rejected/locked |
| Attendance Status | Present and Excused are verified in the UI and database |
| Registration Validation | A student without a confirmed registration sees the blocking message and disabled controls |

It also verifies the attendance modification log (Present → Excused, reason, actor) and that only one
attendance row exists per registration.

## Prerequisites

- Python 3 with Playwright installed: `pip install playwright`
- Google Chrome installed. Playwright uses `channel="chrome"`, so **no browser download is required**.
- `sqlcmd` on `PATH`.
- LocalDB database `attendx_db` with the seeded organization `ORG-BSCS-1004` and students
  `18972141` and `2024-00123`.
- The app can be started with `dotnet run`, or already running at `BASE_URL`.

If Playwright is not installed, install it with the command above. If you specifically want
Playwright's bundled Chromium instead of system Chrome, run `playwright install chromium`, but it is
not needed on this machine.

## Run

From the repository root:

```powershell
python tools/e2e/attendx_qr_live_e2e.py
```

The script starts the app on `http://127.0.0.1:5199` if it is not already running, opens a visible
Chrome window, and closes it when done. Slow-motion delays make each step observable.

Useful options:

```powershell
$env:SLOW_MO = "900"        # slower, easier to watch
$env:HEADLESS = "1"         # run without a visible window
$env:START_APP = "0"        # use an app that is already running
$env:BASE_URL = "http://127.0.0.1:52220"
$env:KEEP_FIXTURES = "1"    # leave the temporary event and rows for inspection
python tools/e2e/attendx_qr_live_e2e.py
```

## Database fixtures

The script creates a temporary event titled `E2E QR Live Event …`, registrations for students
`18972141` and `2024-00123`, and a temporary `E2E-NOREG` student used for registration validation.
It deletes those rows, their attendance/modification rows, and the audit rows from the run in a
`finally` block. `KEEP_FIXTURES=1` skips the cleanup.

## Artifacts

Screenshots and the app log are written to:

```
%TEMP%\attendx-e2e\
```

Each screenshot is numbered in test order (`01_event_qr.png` … `10_registration_validation.png`).
On failure, `failure.png` is captured before cleanup.

## Audit & Security HTTP smoke

`attendx_audit_security_smoke.ps1` starts the app if needed, creates a temporary admin/event fixture,
and checks:

- anonymous redirects and role-restricted page access
- organizer, admin, and student page loads
- attendance correction, required reason, and modification history
- activity-log filtering and CSV export
- cross-organization event isolation
- registration validation and duplicate prevention

Run it from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/e2e/attendx_audit_security_smoke.ps1
```

Optional environment variables: `BASE_URL`, `SQL_SERVER`, `SQL_DB`.

It uses `sqlcmd`, LocalDB `attendx_db`, and the seeded test accounts. Temporary users, events, and
audit rows are removed in a `finally` block. The full app log is written to
`%TEMP%\attendx-smoke.out`.
