# QR Check-In

AttendX uses QR codes for two complementary attendance flows. The browser only reads the QR; the
server is always the authority that validates the code and writes the attendance row.

## Flows

| Flow | Who scans | QR content | Attendance method |
|---|---|---|---|
| Student self check-in | Student's phone scans the shared event QR at the venue | `EVT-{organizationId}-{12 hex}` | `Event_QR` |
| Organizer pass check-in | Event staff scans the student's individual pass | `AXP-{eventId}-{studentId}-{12 hex}` | `Individual_QR` |
| Manual attendance | Staff sets the status in Participants | — | `Manual` |

## Where to click (organizer)

| What you need | Where to find it |
|---|---|
| Event QR and its `EVT-…` code | **Dashboard → Event operations → Display event QR**, or **History → Manage event → Display event QR**. The **Event QR** shortcut is also in the Scanner, Participants and walk-in sub-navigation. |
| Student pass code (`AXP-…`) | **Participants → Pass code** column. The same code is under the QR on the student's **My pass** page. |
| Start scanning passes | **Scanner** in the organizer sidebar (the **Events** link opens the scanner), or **Dashboard → Scan student pass**. |

The scanner only enables check-in while the selected event's effective status is `Ongoing` — either
its stored status is `Ongoing`, or the current time is between its start and end time. If check-in is
disabled, set the status from **History → Manage event → Update event status** and confirm the event
window includes the current time.

## Where things live

| Concern | File |
|---|---|
| Code formats | `ASI.Basecode.Services/Services/QrCodes.cs` |
| Validation and attendance rules | `ASI.Basecode.Services/Services/EventService.cs` (`GetEventQr`, `GetScanPassPage`, `CheckInPass`, `RegenerateEventQr`) |
| Student scan flow | `Controllers/AttendanceController.cs` → `StudentService.CheckIn` |
| Organizer scan flow | `Controllers/OrganizerController.cs` (`CheckInPass`) |
| Event QR page | `Views/Organizer/EventQr.cshtml` |
| Organizer scanner page | `Views/Organizer/ScanPass.cshtml` + `wwwroot/js/organizer-scan.js` |
| Student pass QR | `Views/Registrations/Pass.cshtml` + `wwwroot/js/qr-render.js` |
| Student scanner | `Views/Attendance/Scan.cshtml` + `wwwroot/js/student-scan.js` |
| Check-in clock | `ASI.Basecode.Services/Manager/AppClock.cs` |

## Rules

- Check-in is allowed only while the event is effectively `Ongoing`.
- A QR check-in is `Present` up to 15 minutes after the event starts, `Late` afterwards.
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
  registration row.
- Both student self check-in and organizer pass scanning create an unread “Attendance recorded”
  notification for the student.
- Event QR codes can be rotated from the Event QR page. The previous code stops working immediately.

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

`ASI.Basecode.Tests` covers code formats, URL/code normalization, the Present/Late grace period, and
the organizer check-in rules (valid, late, duplicate, unknown pass, wrong event, unconfirmed
registration, event window, organization isolation, QR rotation). It also covers student self
check-in, registration validation, and attendance modification history.

```bash
dotnet test ASI.Basecode.Tests/ASI.Basecode.Tests.csproj
```

For a live acceptance pass in a visible browser, run the headed Playwright suite. It walks through
event QR display, individual pass scanning, duplicate prevention, manual attendance, timestamps,
attendance status, and registration validation, then verifies the database and cleans up its
temporary fixtures.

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
