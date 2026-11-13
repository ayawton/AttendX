# Audit & Security

This document describes the audit trail, attendance modification history, permission rules, data
validation, and historical-record retention introduced for AttendX.

## 1. Activity Logs

Every audit entry is stored in `dbo.activity_logs`. The table is append-only: the application has no
update or delete operation for audit rows.

| Module | What is recorded |
|---|---|
| `Users` | Student/organization registration, admin user create/update, status changes, password resets |
| `Organizations` | Registration, profile updates, approve/reject, activate/deactivate |
| `Events` | Create, update, status changes, cancellation, QR regeneration |
| `Registrations` | Walk-in registration, student registration/cancellation, organizer cancellation, waitlist promotion |
| `Attendance` | Manual recording, status changes/overrides, organizer QR check-in, student self check-in |
| `Staff` | Add, update, activate/deactivate, remove |
| `Members` | Add, remove, reactivate, approve, reject |
| `Security` | Sign-in success, sign-out, failed sign-in |

- An entry records module, action, record id, human-readable details (including old → new values), the
  actor, and a timestamp.
- Passwords, password hashes, and full form payloads are never written to the log.
- Organization accounts have no `dbo.users` row, so `created_by` is nullable; the organization ID is
  included in the details as the actor label.
- Audit writes are best-effort. If the audit insert fails, the business change remains saved.

### Admin screen

- **Admin → Activity Log** shows the full trail with module pills, search, date filters, and pagination.
- **Export CSV** exports every row matching the current filters.
- The Admin dashboard "Recent activity" panel uses the same data.

## 2. Attendance Modification Log

Every manual attendance change writes one row to `dbo.attendance_modification_logs` in the same save as
the attendance update.

| Column | Meaning |
|---|---|
| `previous_status` | Status before the change (`None` for the first manual record) |
| `new_status` | Status after the change |
| `reason` | Why the change was made |
| `created_by` | Staff user id, or null for an organization-account action |
| `created_time` | When the change was made |

Rules:

- A reason is required whenever an already-recorded status changes.
- The first manual record is logged with `previous_status = None`; a reason is optional there.
- Saving the same status and notes does not create a row.
- The original `check_in_time` and `attendance_method` are never overwritten by a correction.
- The log is append-only and is visible from **Organizer → Participants → History** under each event
  record ("Attendance modification log").

## 3. Permission Validation

### Roles

| Workspace | Allowed roles |
|---|---|
| Admin | `Admin` |
| Organizer | `Organizer`, `Staff` |
| Student | `Student`, `Staff` |

Policies are defined in `Startup.Auth.cs` (`AdminOnly`, `OrganizerWorkspace`, `StudentWorkspace`).
All controllers require authentication through the global MVC authorization filter; only the login,
registration, and password-recovery actions are anonymous.

### Organization isolation

- The organizer workspace resolves the organization only from the signed-in organization ID or an
  **active staff membership**. There is no fallback to "the first organization".
- A regular `Member` role does not grant organizer access.
- Every event-scoped operation (read, edit, participants, attendance, cancellation, QR) verifies that
  the event belongs to the caller's organization.
- Every registration/attendance operation resolves the registration's event and verifies the same
  ownership before reading or writing.
- An unmatched or deactivated staff account is signed out instead of being shown another
  organization's data.

### Request hardening

- State-changing Admin and Organizer actions validate the anti-forgery token.
- Client-provided event, registration, and attendance IDs are always re-checked server-side.
- Logs are never editable or deletable from the UI.

## 4. Data Validation

Server-side validation is authoritative; HTML attributes are only a convenience.

| Area | Rules |
|---|---|
| Events | Title required ≤ 200; description required ≤ 10,000; venue required ≤ 200; category ≤ 50; capacity 1–100,000; end after start; deadline on/before start; valid status transitions; cancellation reason required ≤ 1,000 |
| Attendance | Status is `Present`, `Late`, `Absent`, or `Excused`; notes ≤ 2,000; reason ≤ 1,000; status change requires a reason; cancelled/waitlisted registrations are rejected |
| Registrations | Student ID required ≤ 50; event must accept registration; cancellation reason required ≤ 1,000 |
| Staff/Members | Role/status whitelists; student ID required ≤ 50; self-change and cross-organization guards |
| Accounts | Names ≤ 100; email valid ≤ 150; student ID ≤ 50; course ≤ 150; password 8–100 with a letter and a number |
| Organizations | Name required ≤ 150; course ≤ 150; contact email valid ≤ 150; description ≤ 2,000; admin names ≤ 100 |

Database guards are applied idempotently by `SchemaUpdater` on startup and by `attendx_setup.sql` for a
fresh database: attendance status/method checks, event time/capacity checks, and modification-log
status checks.

## 5. Historical Record Preservation

The system never hard-deletes business records.

| Record | Lifecycle |
|---|---|
| Users | `Pending`, `Active`, `Inactive`, `Rejected` |
| Organizations | `Pending`, `Active`, `Inactive`, `Rejected` |
| Events | `Draft`, `Published`, `Registration Open`, `Registration Closed`, `Ongoing`, `Completed`, `Cancelled` |
| Registrations | `Registered`, `Confirmed`, `Waitlisted`, `Cancelled` (kept, with reason and timestamp) |
| Attendances | Kept forever; corrections append to the modification log |
| Staff/members | Deactivated, demoted, or rejected; the membership row is kept |
| Audit and modification logs | Append-only, kept forever |

The event → registration → attendance → modification-log foreign keys no longer cascade deletes. A
future delete of an event, registration, or attendance row is blocked by the database instead of
silently destroying history. Completed and cancelled events are read-only.

## 6. Tests

The test project covers:

- activity log writes, actor resolution, failure tolerance, module filtering, and paging;
- attendance modification rows, required reasons, no-op detection, first manual records, and history
  mapping;
- organization isolation and role restrictions for organizer actions;
- event/attendance validation rules and status transitions;
- retention behavior for corrections, cancelled events, cancelled registrations, and completed events.

```bash
dotnet test ASI.Basecode.Tests/ASI.Basecode.Tests.csproj
```

## 7. Manual QA checklist

- [ ] Sign in as an organization account and change an attendance status: a reason is required and the
  change appears in **Participants → History → Attendance modification log**.
- [ ] Change the same status/notes again: no new history row is created.
- [ ] Sign in as a regular member: organizer pages redirect to sign-out (no organization data).
- [ ] Try an event ID from another organization by URL: access is denied, not shown.
- [ ] Create/edit an event with an empty title, bad dates, or an invalid capacity: a clear validation
  message appears.
- [ ] Cancel an event: registrations and attendance remain visible in history.
- [ ] Admin → Activity Log shows Events, Registrations, Attendance, Staff, Members, and Security entries.
- [ ] Export CSV includes all rows matching the filters, not only the visible page.

## 8. Account Recovery & Password Resets

- New student and organization registrations choose **3–5 curated security questions**. Answers are
  normalized (trimmed, lower-cased, whitespace collapsed) and stored as **BCrypt hashes**; the answers
  themselves are never stored or logged.
- **Students** who answer their real questions correctly reset their password immediately.
- **Organization accounts** always go through **Admin → Password reset requests**, because the account is
  shared and high-privilege. The queue shows the requester, account ID, time, and whether the questions
  passed; it never shows the proposed password.
- **Fallback**: an account with no questions, a locked-out account, or a user who fails the answers can
  submit an administrator-assisted request. The admin verifies identity before approving.
- Requests expire after **48 hours**; five wrong answer attempts lock resets for **30 minutes** (then the
  fallback remains available). A new request supersedes an older pending one.
- Users track an organization/fallback request at **Account → Check reset request status** with the
  reference code and their student/organization ID.
- Admins can also reset a password manually from Users/Organizations; any pending request for that account
  is marked **Superseded**.

### Existing accounts (temporary "TEST" answers)

Accounts created before security questions existed are backfilled with the first three curated questions and
the temporary answer **TEST** (BCrypt-hashed). The backfill is idempotent, marks those rows
`is_temporary = 1`, and is gated by:

```json
"Security": { "BackfillLegacyRecoveryAnswers": true }
```

It is **enabled only in `appsettings.Development.json`** and disabled by default in production. Temporary
answers trigger the administrator queue even for students, and the profile/organization page shows a warning
asking them to replace the temporary answers. Never enable this backfill in a real deployment: TEST is a
known answer.
