# Individual Pass Check-In

AttendX uses one QR flow for attendance: every registered student gets a personal pass, and event
staff scan that pass at the door. The browser only reads the QR; the server is always the authority
that validates the pass and writes the attendance row.

Event QR codes are not issued and students cannot check themselves in. A shared event code could be
photographed and forwarded to classmates who are not at the venue, which would mark them present
remotely. Scanning each student's personal pass removes that loophole.

## Flows

| Flow | Who scans | QR content | Attendance method |
|---|---|---|---|
| Organizer pass check-in | Event staff scans the student's individual pass | `AXP-{eventId}-{studentId}-{12 hex}` | `Individual_QR` |
| Manual attendance | Staff sets the status in Participants | — | `Manual` |

The pass is generated automatically when the student registers. It is tied to one registration, one
event, and one student, and it is available from **My registrations → View pass** before the event.

## Where to click (organizer)

| What you need | Where to find it |
|---|---|
| Student pass code (`AXP-…`) | **Participants → Pass code** column. The same code is under the QR on the student's **My pass** page. |
| Start scanning passes | **Scanner** in the organizer sidebar (the **Events** link opens the scanner), or **Dashboard → Scan student pass**, or **Participants → Scan student pass**. |

The scanner only enables check-in while the selected event's effective status is `Ongoing` — either
its stored status is `Ongoing`, or the current time is between its start and end time. If check-in is
disabled, set the status from **History → Manage event → Update event status** and confirm the event
window includes the current time.

## Where things live

| Concern | File |
|---|---|
| Pass code format | `ASI.Basecode.Services/Services/QrCodes.cs` |
| Validation and attendance rules | `ASI.Basecode.Services/Services/EventService.cs` (`GetScanPassPage`, `CheckInPass`) |
| Organizer scan flow | `Controllers/OrganizerController.cs` (`ScanPass`, `CheckInPass`) |
| Organizer scanner page | `Views/Organizer/ScanPass.cshtml` + `wwwroot/js/organizer-scan.js` |
| Student pass QR | `Views/Registrations/Pass.cshtml` + `wwwroot/js/qr-render.js` |
| Check-in clock | `ASI.Basecode.Services/Manager/AppClock.cs` |

## Rules

- Check-in is allowed only while the event is effectively `Ongoing`.
- A pass check-in is `Present` up to 15 minutes after the event starts, `Late` afterwards.
- The student must have a `Registered` or `Confirmed` registration. `Waitlisted` and `Cancelled`
  registrations are rejected.
- A pass belongs to exactly one event. A pass scanned for the wrong event is rejected.
- Each registration can have only one attendance row (`UQ_attendances_registration`). A second scan
  returns `AlreadyCheckedIn` without writing anything.
- Organizers can only view or scan events belonging to their own organization.
- Manual attendance accepts `Present`, `Late`, `Absent` or `Excused`, and rejects cancelled or
  waitlisted registrations.
- Student registration is rejected when the event is full and waitlist is disabled. When waitlist is
  enabled, the registration is created as `Waitlisted`; each student/event pair can have only one
  registration row. Only confirmed registrations can show a pass.
- A successful pass scan creates an unread “Attendance recorded” notification for the student.

## Phone demo setup

The camera API (`getUserMedia`) only works in a secure context: `https://` or `localhost`.

1. Start the app from Visual Studio (or `dotnet run --project ASI.Basecode.WebApp`).
2. Open a tunnel to the HTTPS port, for example:
   `cloudflared tunnel --url https://localhost:62219`
3. Open the generated `https://...` URL on both phones.
4. Sign in as a student on one phone (show the pass) and as an organizer on the other
   (open **Scanner**).
5. Start the event and make sure its status is `Ongoing` within its start and end time.

A plain `http://192.168.x.x` URL will load the page but the browser will block the camera.

For a two-device mobile hotspot setup, LAN binding, firewall rules, manual code fallback, and
troubleshooting, see [qr-checkin-hotspot-setup.md](qr-checkin-hotspot-setup.md).

## Tests

`ASI.Basecode.Tests` covers pass code formats, URL/code normalization, the Present/Late grace period,
the organizer check-in rules (valid, late, duplicate, unknown pass, wrong event, unconfirmed
registration, event window, and organization isolation), registration validation, and audit /
attendance modification history.

```bash
dotnet test ASI.Basecode.Tests/ASI.Basecode.Tests.csproj
```

For a live acceptance pass in a visible browser, run the headed Playwright suite. It walks through
individual pass scanning, duplicate prevention, manual attendance, timestamps, attendance status, and
registration validation, then verifies the database and cleans up its temporary fixtures.

```powershell
python tools/e2e/attendx_qr_live_e2e.py
```

See [tools/e2e/README.md](../tools/e2e/README.md) for prerequisites and options.

For the full manual QA pass, including test data setup, expected results, and known gaps, see
[qr-checkin-testing-checklist.md](qr-checkin-testing-checklist.md).

## Timezone

`AppClock` returns Philippine time by default so check-in timestamps and `Present`/`Late` decisions do
not change when the app is hosted on a UTC server. Override the zone with the `ATTENDX_TIMEZONE`
environment variable if another region ever needs to run the same code.
