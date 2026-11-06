# QR Check-In — Manual Test Checklist

**Branch:** `feature/student/qr-checkin`  
**Scope:** Event QR display, student self check-in, organizer pass scanning, manual attendance, duplicate prevention, notifications, timestamps, and organizer isolation.  
**Environment:** Local development with LocalDB and the HTTPS launch profile.

Use `[ ]` for not run, `[x]` for pass, `[!]` for fail, and `[~]` for blocked. Attach a screenshot or the browser console output to every failure.

---

## Quick smoke test (10 minutes)

- [ ] Refresh the test event window with the SQL in [Test data setup](#test-data-setup).
- [ ] Organizer → **Dashboard → Event operations → Display event QR** shows a QR and the expected `EVT-…` code.
- [ ] Student → **Registrations → View pass → Scan event QR** accepts the event code and records `Present`.
- [ ] Reset the student's attendance with SQL.
- [ ] Organizer → **Scanner** accepts the student's `AXP-…` pass and shows a successful result.
- [ ] Student → **Notifications** shows the unread “Attendance recorded” notification.
- [ ] Organizer → **Participants** shows `Present`, `Individual_QR`, and a PHT check-in time.

---

## Test accounts

| Role | Sign-in ID | Password | Notes |
|---|---|---|---|
| Organizer | `ORG-BSCS-1004` | `Al-4223680!` | Organization: Philippine Society of Information Technology Students (org 4) |
| Student | `18972141` | `Al-4223680!` | Antonio Lentejas, user id 5 — has the registered pass for the test event |
| Student 2 | `2024-00123` | `Password123!` | Anton Cruz — used for “not registered” / second-scanner tests |

## Test data

| Item | Value |
|---|---|
| Event | **QR Manual Test** — event id `1001` |
| Event status | `Registration Open` (effective status becomes `Ongoing` inside the event window) |
| Event QR | `EVT-4-841E2248` |
| Student pass | `AXP-1001-5-F512791B607A` |
| Registration | id `1001`, student `18972141`, status `Registered` |
| Other-event pass | `PASS-1-5-3625C3` — event 1, *Pacucoa Orientation*, registration is `Cancelled` |

> If the event QR was rotated or the pass was regenerated, use the values currently shown in the UI/SQL instead of the examples above.

## Test data setup

Run this only against the local `attendx_db` database.

```sql
-- Refresh the test event so its effective status is Ongoing.
DECLARE @eventId int = 1001;
DECLARE @studentId int = 5;

UPDATE events
SET status      = 'Ongoing',
    start_time  = DATEADD(MINUTE, -10, SYSDATETIME()),
    end_time    = DATEADD(HOUR, 2, SYSDATETIME())
WHERE id = @eventId;

-- Make sure the student has a confirmed registration and a pass code.
UPDATE event_registrations
SET status              = 'Registered',
    individual_qr_code  = 'AXP-1001-5-F512791B607A',
    cancelled_at        = NULL,
    cancellation_reason = NULL
WHERE event_id = @eventId
  AND student_id = @studentId;

IF NOT EXISTS (SELECT 1 FROM event_registrations
               WHERE event_id = @eventId AND student_id = @studentId)
BEGIN
    INSERT INTO event_registrations (event_id, student_id, individual_qr_code, status)
    VALUES (@eventId, @studentId, 'AXP-1001-5-F512791B607A', 'Registered');
END

-- Clear previous check-ins and notifications.
DELETE FROM attendances
WHERE event_id = @eventId AND student_id = @studentId;

DELETE FROM notifications
WHERE event_id = @eventId AND user_id = @studentId;
```

Verify the data:

```sql
SELECT e.id,
       e.title,
       e.status,
       e.event_qr_code,
       CONVERT(varchar(19), e.start_time, 120) AS start_time,
       CONVERT(varchar(19), e.end_time, 120)   AS end_time,
       r.id                                    AS registration_id,
       r.status                                AS registration_status,
       r.individual_qr_code                    AS pass_code
FROM events e
LEFT JOIN event_registrations r
       ON r.event_id = e.id AND r.student_id = 5
WHERE e.id = 1001;
```

Reset attendance between independent QR tests:

```sql
DELETE FROM attendances
WHERE event_id = 1001 AND student_id = 5;

DELETE FROM notifications
WHERE event_id = 1001 AND user_id = 5;
```

---

## 1. Pre-flight

- [ ] `git switch feature/student/qr-checkin`
- [ ] `git pull`
- [ ] Stop any running debug session before rebuilding.
- [ ] `dotnet build ASI.Basecode.sln` succeeds.
- [ ] `dotnet test ASI.Basecode.Tests/ASI.Basecode.Tests.csproj` passes (28 tests at the time of writing).
- [ ] Start the app with the HTTPS profile and note the port.
- [ ] LocalDB `(localdb)\AttendXLocalDB`, database `attendx_db`, is reachable.
- [ ] The machine clock and application clock are in PHT (`ATTENDX_TIMEZONE` not set, or set to the intended zone).
- [ ] Camera testing uses `https://localhost` or another secure context.
- [ ] Organizer and student are signed in in separate browsers or one normal + one private window.
- [ ] The test data setup SQL has been run and the verification query returns `Registered` + a pass code.

---

## 2. Event QR display

### QR-01 — Open the page from the Dashboard

1. Sign in as the organizer.
2. Open **Dashboard → Event operations → Display event QR** for **QR Manual Test**.

- [ ] The page loads at `/Organizer/EventQr?id=1001` without an error.
- [ ] The title, schedule, venue, and status are correct.
- [ ] A QR is rendered (not an empty square).
- [ ] The `EVT-…` code under the QR matches the database value.

### QR-02 — QR content is correct

- [ ] Scan the displayed QR with a phone camera or a separate QR scanner app.
- [ ] The decoded text is exactly the `EVT-…` code (no URL prefix, no extra characters).

### QR-03 — Print layout

- [ ] Click **Print event QR**.
- [ ] The print preview contains the event title, QR, and code.
- [ ] Navigation, sidebars, and buttons are not printed.
- [ ] The QR is large enough to scan from a printed page.

### QR-04 — Regenerate the event QR

- [ ] Note the current code.
- [ ] Click **Regenerate QR code** and confirm.
- [ ] The page reloads and shows a different `EVT-…` code.
- [ ] The database value for `events.event_qr_code` matches the new code.
- [ ] The old code no longer works for student self check-in; the new code does. Reset attendance before each check.

### QR-05 — Invalid event id

- [ ] Open `/Organizer/EventQr?id=999999`.
- [ ] The app redirects or shows a friendly “could not find that event” message.
- [ ] No stack trace, SQL error, or event data from another organization is shown.

### QR-06 — Event with no code (optional)

1. Set `events.event_qr_code = NULL` for event 1001.
2. Open the Event QR page.

- [ ] A code is generated and persisted.
- [ ] The rendered QR matches the newly generated code.

---

## 3. Student self check-in with the event QR

Preparation: reset attendance and sign in as student `18972141`.

### STU-01 — Reach the scanner from the student flow

- [ ] Open **Registrations → Upcoming → View pass** for **QR Manual Test**.
- [ ] Click **Scan event QR**.
- [ ] The page shows the event title, the student's name, and a “Ready…” state.
- [ ] Camera and manual-code controls are enabled while the event is ongoing.

### STU-02 — Valid event code

1. Type `EVT-4-841E2248` into the manual code field.
2. Submit.

- [ ] The result is successful.
- [ ] The attendance status is `Present` when the check-in is within 15 minutes of the event start; otherwise `Late`.
- [ ] The method is `Event_QR`.
- [ ] The check-in time is recorded and displayed in PHT.
- [ ] The organizer's **Participants** page shows the same status and time.
- [ ] Only one row exists in `attendances` for the registration.
- [ ] No student notification is required for self check-in; notifications are only created when an organizer scans a pass.

### STU-03 — Duplicate check-in

- [ ] Submit the same event code again, or reload the scan page after checking in.
- [ ] The page reports that the student is already checked in.
- [ ] No second attendance row is created.
- [ ] The original check-in time is unchanged.

### STU-04 — Invalid event code

Reset attendance first.

- [ ] Submit `EVT-4-WRONGCODE`.
- [ ] The app rejects it with “That code doesn't match this event.”
- [ ] No attendance row is created.

### STU-05 — Code for a different event

Reset attendance first.

- [ ] Submit `EVT-4-0AF43263` (the *Pacucoa Orientation* code) while checking in to **QR Manual Test**.
- [ ] The app rejects it as not matching this event.
- [ ] No attendance row is created.

### STU-06 — Case and whitespace tolerance

Reset attendance first.

- [ ] Submit `  evt-4-841e2248  `.
- [ ] The check-in succeeds (codes are case-insensitive and trimmed).
- [ ] The stored code/attendance is correct.

### STU-07 — Cancelled registration

1. Set the registration status to `Cancelled`:
   ```sql
   UPDATE event_registrations
   SET status = 'Cancelled'
   WHERE event_id = 1001 AND student_id = 5;
   ```
2. Reload the student scan page.

- [ ] The page reports that a confirmed registration is required.
- [ ] Submitting the event code is rejected.
- [ ] No attendance row is created.
- [ ] Restore `status = 'Registered'` afterwards.

### STU-08 — Waitlisted registration

1. Set the registration status to `Waitlisted`.
2. Reload the student scan page.

- [ ] The page reports that a confirmed registration is required.
- [ ] Submitting the event code is rejected.
- [ ] No attendance row is created.
- [ ] Restore `status = 'Registered'` afterwards.

### STU-09 — Before the event starts

1. Set the event to a non-`Ongoing` status and move its start and end to the future:
   ```sql
   UPDATE events
   SET status     = 'Registration Open',
       start_time = DATEADD(HOUR, 1, SYSDATETIME()),
       end_time   = DATEADD(HOUR, 3, SYSDATETIME())
   WHERE id = 1001;
   ```
   Keep the status out of `Ongoing`; the effective-status rule treats a stored `Ongoing` event as live even before its start time.
2. Reload the student scan page.

- [ ] The page is not in the ready state; it says check-in opens at the start time.
- [ ] Submitting the code is rejected with `NotStarted`.
- [ ] No attendance row is created.
- [ ] Restore the event status and window afterwards.

### STU-10 — After the event ends

1. Set the event end time in the past.
2. Reload the student scan page.

- [ ] The page says check-in is closed because the event has ended.
- [ ] Submitting the code is rejected with `Ended`.
- [ ] No attendance row is created.
- [ ] Restore the event window afterwards.

### STU-11 — Cancelled event

1. Set `events.status = 'Cancelled'` for event 1001.
2. Open the scan page.

- [ ] The page says the event has been cancelled.
- [ ] Submitting the code is rejected.
- [ ] No attendance row is created.
- [ ] Restore the event status and window afterwards.

### STU-12 — Student is not registered

1. Sign in as student `2024-00123` (`Password123!`).
2. Open `/Attendance/Scan/1001` directly.

- [ ] The page says the student needs a confirmed registration.
- [ ] The student cannot record attendance.
- [ ] No attendance row is created for that student.

---

## 4. Organizer pass scanning

Preparation: reset attendance, sign in as the organizer, and open **Scanner → QR Manual Test**.

### ORG-01 — Scanner page state

- [ ] The scanner page loads at `/Organizer/ScanPass?id=1001`.
- [ ] The event selector shows **QR Manual Test** and keeps the selected event.
- [ ] The status notice says the scanner is ready.
- [ ] **Start camera** and manual-code controls are enabled.

### ORG-02 — Camera permissions and controls

- [ ] Click **Start camera** and allow permission: the video preview appears.
- [ ] Click **Stop camera**: the preview stops and the idle state returns.
- [ ] Deny camera permission: a friendly message appears and manual entry still works.
- [ ] On a device/browser with no camera, the page does not crash and manual entry still works.

### ORG-03 — Scan a valid pass with the camera

1. On the student's phone/browser, open **Registrations → View pass** and display the pass QR.
2. Scan it with the organizer's camera.

- [ ] The result card shows success.
- [ ] The student name is **Antonio Lentejas**.
- [ ] The student number is **18972141**.
- [ ] The program is displayed.
- [ ] The registration status shows **Confirmed**.
- [ ] The attendance status is `Present` or `Late` according to the grace period.
- [ ] The check-in time is shown.
- [ ] The success sound plays when **Play a sound** is checked.
- [ ] **Participants** shows method `Individual_QR`.

### ORG-04 — Enter the pass code manually

Reset attendance first.

- [ ] Expand/scroll to **Enter the pass code instead**.
- [ ] Enter `AXP-1001-5-F512791B607A` and submit.
- [ ] The result matches the camera result.
- [ ] Lowercase input and surrounding whitespace are accepted.

### ORG-05 — Duplicate pass

- [ ] Scan or submit the same pass again.
- [ ] The result says the student was already checked in, including the original time and status.
- [ ] No second attendance row is created.
- [ ] No second notification is created.

### ORG-06 — Unknown pass

- [ ] Submit `AXP-9999-999-000000000000`.
- [ ] The result says the pass is not recognised.
- [ ] No attendance row is created.

### ORG-07 — Pass for another event

Reset attendance first.

- [ ] Submit `PASS-1-5-3625C3` (the *Pacucoa Orientation* pass).
- [ ] The result says the pass belongs to *Pacucoa Orientation*, not *QR Manual Test*.
- [ ] No attendance row is created.

### ORG-08 — Cancelled registration

1. Set the event 1001 registration to `Cancelled`.
2. Submit the pass.

- [ ] The result says the registration is Cancelled and the student cannot check in.
- [ ] No attendance row is created.
- [ ] Restore `status = 'Registered'` afterwards.

### ORG-09 — Waitlisted registration

1. Set the registration to `Waitlisted`.
2. Submit the pass.

- [ ] The result says the registration is Waitlisted and the student cannot check in.
- [ ] No attendance row is created.
- [ ] Restore `status = 'Registered'` afterwards.

### ORG-10 — Event is not ongoing

1. Set the event to `Registration Open` and move its window to the future:
   ```sql
   UPDATE events
   SET status     = 'Registration Open',
       start_time = DATEADD(HOUR, 1, SYSDATETIME()),
       end_time   = DATEADD(HOUR, 3, SYSDATETIME())
   WHERE id = 1001;
   ```
2. Reload the scanner.

- [ ] The notice says check-in opens at the event start time.
- [ ] Camera and manual submit controls are disabled.
- [ ] A direct/forced POST returns `NotStarted`, not a 500 error.
- [ ] Restore the event status and window afterwards.

### ORG-11 — Event has ended

1. Set the event end time in the past.
2. Reload the scanner.

- [ ] The notice says check-in is closed because the event has ended.
- [ ] Controls are disabled.
- [ ] A direct/forced POST returns `Ended`.
- [ ] Restore the event window afterwards.

### ORG-12 — Student notification

After a successful organizer scan:

- [ ] Sign in as student `18972141`.
- [ ] Open **Notifications**.
- [ ] There is an unread notification titled **Attendance recorded**.
- [ ] The message includes the event title and the attendance status.
- [ ] The database row has `type = 'Attendance'`, the correct `event_id`, and `is_read = 0`.

### ORG-13 — Scan next and continuous use

- [ ] After a success, click **Scan next**.
- [ ] The result card clears and the scanner is ready again.
- [ ] A second successful scan produces a new result without reloading the page.
- [ ] For a second student, insert a test registration first (optional):
  ```sql
  IF NOT EXISTS (SELECT 1 FROM event_registrations
                 WHERE event_id = 1001 AND student_id = 2)
  BEGIN
      INSERT INTO event_registrations (event_id, student_id, individual_qr_code, status)
      VALUES (1001, 2, 'AXP-1001-2-A1B2C3D4E5F6', 'Registered');
  END
  ```
  Then verify the second pass can be checked in.

### ORG-14 — Invalid event id

- [ ] Open `/Organizer/ScanPass?id=999999`.
- [ ] The app redirects or shows a friendly message; it does not crash.
- [ ] Open `/Organizer/CheckInPass` with `eventId=999999` through the UI/devtools.
- [ ] The response is a friendly `EventNotFound` failure, not a 500 error.

---

## 5. Manual attendance

Preparation: use **Participants → QR Manual Test** and reset attendance first.

### MAN-01 — Record Present manually

- [ ] Click **Attendance** on Antonio Lentejas's row.
- [ ] Select `Present` and save.
- [ ] A success notice appears.
- [ ] The row shows `Present`, method `Manual`, and the current PHT time.
- [ ] The attendance history tab shows the new record.

### MAN-02 — Record Late, Absent, and Excused

- [ ] Change the status to `Late`, save, and verify the row.
- [ ] Change it to `Absent`, add a note, save, and verify both status and note.
- [ ] Change it to `Excused`, save, and verify the row.
- [ ] Only one attendance row exists for the registration after each update.

### MAN-03 — Update an existing QR check-in

1. Reset attendance and check the student in with the organizer scanner.
2. Open **Attendance** and change the status to `Excused`.
3. Save.

- [ ] The status changes to `Excused`.
- [ ] The method remains `Individual_QR`.
- [ ] The original check-in time is preserved.
- [ ] No duplicate attendance row is created.

### MAN-04 — Cancelled and waitlisted registrations

1. Set the registration to `Cancelled`.
2. Reload Participants.

- [ ] The Attendance button is hidden for the cancelled registration.
- [ ] A direct POST for that registration is rejected with a friendly message.
- [ ] Repeat with `Waitlisted`.
- [ ] Restore `Registered` afterwards.

### MAN-05 — Filters and history

- [ ] Filter by attendance status `Present`, `Late`, `Absent`, `Excused`, and `Not checked in`.
- [ ] Filter by registration status.
- [ ] Search by student ID/name and by pass code.
- [ ] The **Attendance history** tab reflects the same records.

---

## 6. Notifications, reports, and regression

- [ ] Student notification count increases after a successful organizer scan.
- [ ] Failed and duplicate scans do not create notifications.
- [ ] Organizer Dashboard check-in counts update after a successful check-in.
- [ ] Report/attendance views show the new attendance record.
- [ ] Student browse → register → view pass flow still works.
- [ ] Event details and cancellation flow still work.
- [ ] Organizer History → Manage event still loads.
- [ ] The Event QR link works from Scanner, Participants, Walk-in, Dashboard, and Manage event.
- [ ] The selected event id is preserved when moving between Scanner → Participants → Walk-in → Event QR.
- [ ] Mobile layout: scanner and result card remain usable at phone width.
- [ ] Print layout: event QR fits on one page.

---

## 7. Data integrity and concurrency

- [ ] Submit the same pass from two tabs/windows at nearly the same time.
- [ ] Exactly one attendance row is created.
- [ ] One request succeeds and the other reports `AlreadyCheckedIn`.
- [ ] The unique index `UQ_attendances_registration` is present.
- [ ] Regenerating the event QR invalidates the old event code immediately.
- [ ] The event QR code and pass code are stored without leading/trailing whitespace.
- [ ] Attendance timestamps use PHT and do not shift when the app is restarted.

---

## 8. Known gaps and limitations

These are current limitations, not regressions. Do not deploy publicly without addressing the first item.

- [ ] **Authorization gap:** `OrganizerController` is still `[AllowAnonymous]`; there is no login guard on the organizer QR pages. Organization ownership is checked inside the QR actions, but unauthenticated access is not blocked.
- [ ] **Camera secure context:** `getUserMedia` requires HTTPS or `localhost`; a plain `http://192.168.x.x` URL will not scan with the camera.
- [ ] **Offline queue:** there is no offline check-in queue; the browser needs connectivity to the server.
- [ ] **QR is a bearer token:** anyone who copies a pass code can submit it. Rotate the event QR if it leaks.
- [ ] **Pre-existing dependency warning:** `AutoMapper 14.0.0` reports `NU1903`; this is unrelated to the QR feature.

---

## 9. Test summary

| Area | Total cases | Pass | Fail | Blocked |
|---|---:|---:|---:|---:|
| Pre-flight | 11 | | | |
| Event QR display | 6 | | | |
| Student self check-in | 12 | | | |
| Organizer pass scanning | 14 | | | |
| Manual attendance | 5 | | | |
| Notifications / regression | 11 | | | |
| Data integrity / concurrency | 7 | | | |

### Defect template

```text
Case ID:
Environment (branch, browser, URL):
Account:
Event / registration id:
Steps to reproduce:
Expected result:
Actual result:
Evidence (screenshot / console / SQL):
```
