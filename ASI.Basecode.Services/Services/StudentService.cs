using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels.Student;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    public class StudentService : IStudentService
    {
        private readonly IUnitOfWork _uow;
        private readonly IUserRepository _users;
        private readonly IEventRepository _events;
        private readonly IEventRegistrationRepository _registrations;
        private readonly IAttendanceRepository _attendances;
        private readonly INotificationRepository _notifications;
        private readonly IAuditService _audit;

        public StudentService(
            IUnitOfWork uow,
            IUserRepository users,
            IEventRepository events,
            IEventRegistrationRepository registrations,
            IAttendanceRepository attendances,
            INotificationRepository notifications,
            IAuditService audit = null)
        {
            _uow = uow;
            _users = users;
            _events = events;
            _registrations = registrations;
            _attendances = attendances;
            _notifications = notifications;
            _audit = audit;
        }

        /// <summary>Clock used by every rule. Server local time (PHT on the project machines); tests replace it.</summary>
        public Func<DateTime> Clock { get; set; } = () => AppClock.Now;

        // ------------------------------------------------------------------ identity

        public int? ResolveUserId(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
            {
                return null;
            }
            var key = identifier.Trim();
            return _users.GetUsers()
                .Where(u => u.StudentNumber == key || u.Email == key)
                .Select(u => (int?)u.Id)
                .FirstOrDefault();
        }

        public ShellViewModel GetShell(int studentId)
        {
            var user = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (user == null)
            {
                return null;
            }
            return new ShellViewModel
            {
                FullName = FullName(user),
                Initials = EventRules.Initials(user.FirstName, user.LastName),
                Role = user.UserId ?? "Student",
                AvatarUrl = user.AvatarUrl,
                UnreadNotifications = _notifications.GetNotifications().Count(n => n.UserId == studentId && !n.IsRead)
            };
        }

        // ------------------------------------------------------------------ home

        public StudentDashboardViewModel GetDashboard(int studentId)
        {
            var now = Clock();
            var user = RequireUser(studentId);
            SyncNotifications(studentId, now);

            var mine = _registrations.GetRegistrations()
                .Where(r => r.StudentId == studentId
                            && r.Status != RegistrationStatuses.Cancelled
                            && r.Event.Status != EventStatuses.Cancelled
                            && r.Event.EndTime > now)
                .ToList();

            var confirmed = mine
                .Where(r => RegistrationStatuses.IsConfirmed(r.Status))
                .OrderBy(r => r.Event.StartTime)
                .ToList();
            var waitlisted = mine.Count(r => r.Status == RegistrationStatuses.Waitlisted);

            var registeredEventIds = mine.Select(r => r.EventId).ToList();
            var discover = _events.GetEvents()
                .Where(e => EventStatuses.Browsable.Contains(e.Status) && e.EndTime > now && !registeredEventIds.Contains(e.Id))
                .OrderBy(e => e.StartTime)
                .Take(3)
                .ToList();

            var counts = TakenCounts(confirmed.Select(r => r.EventId).Concat(discover.Select(e => e.Id)).ToList());

            var next = confirmed.FirstOrDefault();
            var checkIn = confirmed.FirstOrDefault(r =>
                r.Attendance == null
                && EventRules.EffectiveStatus(r.Event.Status, r.Event.StartTime, r.Event.EndTime, now) == EventStatuses.Ongoing);

            return new StudentDashboardViewModel
            {
                Student = ToSummary(user),
                NextEvent = next == null ? null : ToCard(next.Event, counts, now),
                CheckInEvent = checkIn == null ? null : ToCard(checkIn.Event, counts, now),
                ConfirmedUpcoming = confirmed.Count,
                Waitlisted = waitlisted,
                Upcoming = discover.Select(e => ToCard(e, counts, now)).ToList()
            };
        }

        // ------------------------------------------------------------------ browse + details

        public EventListViewModel SearchEvents(int studentId, string search, string status, string category, string sort)
        {
            var now = Clock();
            var query = _events.GetEvents()
                .Where(e => EventStatuses.Browsable.Contains(e.Status) && e.EndTime > now);

            var term = (search ?? string.Empty).Trim();
            if (term.Length > 0)
            {
                query = query.Where(e => e.Title.Contains(term)
                                         || e.Venue.Contains(term)
                                         || e.Organization.Name.Contains(term)
                                         || (e.Description != null && e.Description.Contains(term)));
            }

            var cat = (category ?? string.Empty).Trim();
            if (cat.Length > 0 && !string.Equals(cat, "All", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(e => e.Category == cat);
            }

            var events = query.ToList();

            var wanted = (status ?? string.Empty).Trim();
            if (wanted.Length > 0 && !string.Equals(wanted, "All", StringComparison.OrdinalIgnoreCase))
            {
                events = events
                    .Where(e => string.Equals(EventRules.EffectiveStatus(e.Status, e.StartTime, e.EndTime, now), wanted, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var latestFirst = string.Equals(sort, "latest", StringComparison.OrdinalIgnoreCase);
            events = (latestFirst ? events.OrderByDescending(e => e.StartTime) : events.OrderBy(e => e.StartTime)).ToList();

            var counts = TakenCounts(events.Select(e => e.Id).ToList());
            return new EventListViewModel
            {
                Items = events.Select(e => ToCard(e, counts, now)).ToList(),
                Search = term,
                Status = wanted.Length == 0 ? "All" : wanted,
                Category = cat.Length == 0 ? "All" : cat,
                Sort = latestFirst ? "latest" : "soonest"
            };
        }

        public EventDetailViewModel GetEventDetail(int studentId, int eventId)
        {
            var now = Clock();
            var ev = _events.GetEvents().FirstOrDefault(e => e.Id == eventId);
            if (ev == null)
            {
                return null;
            }

            var reg = _registrations.GetRegistrationsLight()
                .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);

            // Drafts are never shown; anything else is visible so past registrations can still be opened.
            if (ev.Status == EventStatuses.Draft && reg == null)
            {
                return null;
            }

            var counts = TakenCounts(new List<int> { eventId });
            var card = ToCard(ev, counts, now);
            var taken = counts.ContainsKey(eventId) ? counts[eventId] : 0;
            var availability = EventRules.GetAvailability(ev.Status, ev.StartTime, ev.EndTime, ev.RegistrationDeadline, now);

            var state = "None";
            if (reg != null && RegistrationStatuses.IsConfirmed(reg.Status)) state = "Confirmed";
            else if (reg != null && reg.Status == RegistrationStatuses.Waitlisted) state = "Waitlisted";

            var detail = new EventDetailViewModel
            {
                Id = card.Id,
                Title = card.Title,
                Organization = card.Organization,
                Category = card.Category,
                Status = card.Status,
                Start = card.Start,
                End = card.End,
                Venue = card.Venue,
                AvailabilityText = card.AvailabilityText,
                CoverTone = card.CoverTone,
                CoverTitleLines = card.CoverTitleLines,
                Description = string.IsNullOrWhiteSpace(ev.Description) ? "No description has been added for this event yet." : ev.Description,
                Registered = taken,
                Capacity = ev.Capacity,
                PlacesAvailable = Math.Max(0, ev.Capacity - taken),
                RegistrationDeadline = ev.RegistrationDeadline.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture) + " PHT",
                RegistrationState = state,
                Agenda = EventRules.ParseAgenda(ev.Agenda),
                CanRegister = state == "None" && availability.CanRegister,
                RegisterLabel = taken >= ev.Capacity ? "Join the waitlist" : "Register for this event",
                RegistrationNotice = state == "None" && !availability.CanRegister ? availability.Reason : null,
                CanCancel = state != "None" && now < ev.StartTime && ev.Status != EventStatuses.Cancelled
            };
            return detail;
        }

        // ------------------------------------------------------------------ register / cancel

        public ServiceResult Register(int studentId, int eventId)
        {
            var now = Clock();
            var student = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (student == null || student.Status != "Active")
            {
                return ServiceResult.Fail("Your account is not active, so you cannot register for events.");
            }

            using (var tx = _uow.BeginTransaction())
            {
                var ev = _events.GetEvents().FirstOrDefault(e => e.Id == eventId);
                if (ev == null)
                {
                    return ServiceResult.Fail("We could not find that event.");
                }

                var availability = EventRules.GetAvailability(ev.Status, ev.StartTime, ev.EndTime, ev.RegistrationDeadline, now);
                if (!availability.CanRegister)
                {
                    return ServiceResult.Fail(availability.Reason, "Closed");
                }

                var existing = _registrations.GetRegistrationsLight()
                    .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);
                if (existing != null && RegistrationStatuses.IsConfirmed(existing.Status))
                {
                    return ServiceResult.Fail("You are already registered for this event.", "AlreadyRegistered");
                }
                if (existing != null && existing.Status == RegistrationStatuses.Waitlisted)
                {
                    return ServiceResult.Fail("You are already on the waitlist for this event.", "AlreadyWaitlisted");
                }

                var taken = _registrations.GetRegistrationsLight().Count(r =>
                    r.EventId == eventId && (r.Status == RegistrationStatuses.Registered || r.Status == RegistrationStatuses.Confirmed));
                var hasPlace = taken < ev.Capacity;
                if (!hasPlace && !ev.AllowWaitlist)
                {
                    return ServiceResult.Fail(
                        $"This event has reached its maximum capacity ({ev.Capacity}) and waitlist is disabled.",
                        "CapacityFull");
                }

                var status = hasPlace ? RegistrationStatuses.Registered : RegistrationStatuses.Waitlisted;
                int registrationId;

                if (existing != null)
                {
                    // One row per student and event (UQ_event_student): bring the cancelled one back.
                    existing.Status = status;
                    existing.CancelledAt = null;
                    existing.CancellationReason = null;
                    existing.UpdatedBy = studentId;
                    existing.UpdatedTime = now;
                    _registrations.Save();
                    registrationId = existing.Id;
                }
                else
                {
                    var registration = new EventRegistration
                    {
                        EventId = eventId,
                        StudentId = studentId,
                        Status = status,
                        // The column is unique and a unique constraint allows only one NULL, so every row gets a code.
                        IndividualQrCode = NewPassCode(eventId, studentId),
                        CreatedBy = studentId,
                        CreatedTime = now,
                        UpdatedBy = studentId,
                        UpdatedTime = now
                    };
                    _registrations.Add(registration);
                    registrationId = registration.Id;
                }

                if (hasPlace)
                {
                    Notify(studentId, eventId, "Registration", "Registration confirmed",
                        "You're registered for " + ev.Title + ". Your individual pass is ready under My registrations.", now);
                }
                else
                {
                    Notify(studentId, eventId, "Waitlist", "You're on the waitlist",
                        ev.Title + " is full. We'll let you know if a place opens up.", now);
                }

                tx.Commit();

                _audit?.Record("Registrations", "Student registered", registrationId,
                    $"{student.FirstName} {student.LastName} ({student.StudentNumber}) registered for '{ev.Title}' as {status}.",
                    studentId);

                return hasPlace
                    ? ServiceResult.Ok("You're registered for " + ev.Title + ".", "Registered")
                    : ServiceResult.Ok("This event is full, so you've been added to the waitlist.", "Waitlisted");
            }
        }

        public ServiceResult CancelRegistration(int studentId, int eventId)
        {
            var now = Clock();
            using (var tx = _uow.BeginTransaction())
            {
                var reg = _registrations.GetRegistrations()
                    .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);
                if (reg == null
                    || (!RegistrationStatuses.IsConfirmed(reg.Status) && reg.Status != RegistrationStatuses.Waitlisted))
                {
                    return ServiceResult.Fail("There is no active registration to cancel for this event.");
                }
                if (reg.Attendance != null)
                {
                    return ServiceResult.Fail("You have already checked in, so this registration can no longer be cancelled.");
                }
                if (now >= reg.Event.StartTime)
                {
                    return ServiceResult.Fail("This event has already started, so the registration can no longer be cancelled.");
                }

                var wasConfirmed = RegistrationStatuses.IsConfirmed(reg.Status);
                var title = reg.Event.Title;

                reg.Status = RegistrationStatuses.Cancelled;
                reg.CancelledAt = now;
                reg.CancellationReason = "Cancelled by student";
                reg.UpdatedBy = studentId;
                reg.UpdatedTime = now;
                _registrations.Save();

                Notify(studentId, eventId, "Cancellation", "Registration cancelled",
                    "Your registration for " + title + " was cancelled.", now);

                if (wasConfirmed)
                {
                    // A place just opened: move the person who has waited longest up.
                    var next = _registrations.GetRegistrationsLight()
                        .Where(r => r.EventId == eventId && r.Status == RegistrationStatuses.Waitlisted)
                        .OrderBy(r => r.UpdatedTime).ThenBy(r => r.Id)
                        .FirstOrDefault();
                    if (next != null)
                    {
                        next.Status = RegistrationStatuses.Registered;
                        next.UpdatedTime = now;
                        _registrations.Save();
                        Notify(next.StudentId, eventId, "Promotion", "A place opened up",
                            "Good news! You've moved off the waitlist for " + title + ". Your registration is now confirmed.", now);

                        _audit?.Record("Registrations", "Waitlist promoted", next.Id,
                            $"Registration #{next.Id} was promoted from the waitlist for '{title}' after a student cancellation.",
                            null);
                    }
                }

                tx.Commit();

                _audit?.Record("Registrations", "Cancelled by student", reg.Id,
                    $"Student #{studentId} cancelled their registration for '{title}'. The record was kept.",
                    studentId);

                return ServiceResult.Ok("Your registration for " + title + " was cancelled.");
            }
        }

        // ------------------------------------------------------------------ my registrations + pass

        public RegistrationListViewModel GetRegistrations(int studentId, string tab)
        {
            var now = Clock();
            var normalized = (tab ?? "upcoming").Trim().ToLowerInvariant();
            if (normalized != "past" && normalized != "all")
            {
                normalized = "upcoming";
            }

            var all = _registrations.GetRegistrations()
                .Where(r => r.StudentId == studentId)
                .ToList();

            var rows = all.Select(r => new
            {
                Reg = r,
                Finished = r.Status == RegistrationStatuses.Cancelled
                           || r.Event.Status == EventStatuses.Cancelled
                           || r.Event.EndTime <= now
            }).ToList();

            IEnumerable<EventRegistration> picked;
            if (normalized == "upcoming")
            {
                picked = rows.Where(x => !x.Finished).OrderBy(x => x.Reg.Event.StartTime).Select(x => x.Reg);
            }
            else if (normalized == "past")
            {
                picked = rows.Where(x => x.Finished).OrderByDescending(x => x.Reg.Event.StartTime).Select(x => x.Reg);
            }
            else
            {
                picked = rows.OrderByDescending(x => !x.Finished).ThenBy(x => x.Finished ? 0 : x.Reg.Event.StartTime.Ticks)
                    .ThenByDescending(x => x.Reg.Event.StartTime).Select(x => x.Reg);
            }

            var list = picked.ToList();
            var counts = TakenCounts(list.Select(r => r.EventId).ToList());
            return new RegistrationListViewModel
            {
                Tab = normalized,
                Items = list.Select(r => ToRegistrationItem(r, counts, now)).ToList()
            };
        }

        public PassViewModel GetPass(int studentId, int eventId)
        {
            var now = Clock();
            var user = RequireUser(studentId);
            var reg = _registrations.GetRegistrations()
                .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);
            if (reg == null || !RegistrationStatuses.IsConfirmed(reg.Status))
            {
                return null;
            }

            // Registrations created before the pass column existed have no code yet: issue one now.
            if (string.IsNullOrWhiteSpace(reg.IndividualQrCode))
            {
                reg.IndividualQrCode = QrCodes.NewPassCode(eventId, studentId);
                reg.UpdatedBy = studentId;
                reg.UpdatedTime = now;
                _registrations.Save();
            }

            var counts = TakenCounts(new List<int> { eventId });
            return new PassViewModel
            {
                Event = ToCard(reg.Event, counts, now),
                Student = ToSummary(user),
                RegistrationStatus = RegistrationStatuses.Display(reg.Status),
                AttendanceStatus = AttendanceText(reg, now),
                QrValue = reg.IndividualQrCode
            };
        }

        // ------------------------------------------------------------------ check-in

        public ScanViewModel GetScan(int studentId, int eventId)
        {
            var now = Clock();
            var user = RequireUser(studentId);
            var ev = _events.GetEvents().FirstOrDefault(e => e.Id == eventId);
            if (ev == null)
            {
                return null;
            }

            var reg = _registrations.GetRegistrations()
                .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);
            var counts = TakenCounts(new List<int> { eventId });
            var effective = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, now);

            string state;
            string message;
            if (reg == null || !RegistrationStatuses.IsConfirmed(reg.Status))
            {
                state = "NotRegistered";
                message = "You need a confirmed registration for this event before you can check in.";
            }
            else if (reg.Attendance != null)
            {
                state = "CheckedIn";
                message = "You're already checked in (" + reg.Attendance.Status + ").";
            }
            else if (effective == EventStatuses.Completed || effective == EventStatuses.Cancelled)
            {
                state = "Ended";
                message = effective == EventStatuses.Cancelled ? "This event has been cancelled." : "This event has ended, so check-in is closed.";
            }
            else if (effective != EventStatuses.Ongoing)
            {
                state = "NotStarted";
                message = "Check-in opens when the event starts at " + ev.StartTime.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".";
            }
            else
            {
                state = "Ready";
                message = "Ready for a confirmed registration. Scan outcomes will remain here.";
            }

            return new ScanViewModel
            {
                Event = ToCard(ev, counts, now),
                Student = ToSummary(user),
                State = state,
                StateMessage = message
            };
        }

        public CheckInResult CheckIn(int studentId, int eventId, string scannedCode)
        {
            var now = Clock();
            var reg = _registrations.GetRegistrations()
                .FirstOrDefault(r => r.EventId == eventId && r.StudentId == studentId);
            if (reg == null || !RegistrationStatuses.IsConfirmed(reg.Status))
            {
                return CheckInFail("You need a confirmed registration for this event before you can check in.", "NotRegistered");
            }

            var ev = reg.Event;
            if (reg.Attendance != null)
            {
                return CheckInFail("You're already checked in for this event.", "AlreadyCheckedIn");
            }

            var effective = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, now);
            if (effective == EventStatuses.Cancelled)
            {
                return CheckInFail("This event has been cancelled.", "Ended");
            }
            if (effective == EventStatuses.Completed)
            {
                return CheckInFail("This event has ended, so check-in is closed.", "Ended");
            }
            if (effective != EventStatuses.Ongoing)
            {
                return CheckInFail("Check-in opens when the event starts at " + ev.StartTime.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".", "NotStarted");
            }

            if (string.IsNullOrWhiteSpace(ev.EventQrCode))
            {
                return CheckInFail("This event doesn't have a check-in code yet. Please ask the event staff.", "NoCode");
            }
            if (!EventRules.CodesMatch(scannedCode, ev.EventQrCode))
            {
                return CheckInFail("That code doesn't match this event. Scan the event QR shown at the venue.", "InvalidCode");
            }

            var status = EventRules.AttendanceStatusFor(ev.StartTime, now);
            var attendance = new Attendance
            {
                RegistrationId = reg.Id,
                EventId = eventId,
                StudentId = studentId,
                CheckInTime = now,
                AttendanceMethod = "Event_QR",
                Status = status,
                CreatedBy = studentId,
                CreatedTime = now,
                UpdatedBy = studentId,
                UpdatedTime = now
            };

            try
            {
                _attendances.Add(attendance);
            }
            catch (Exception) when (_attendances.GetAttendances().Any(a => a.RegistrationId == reg.Id))
            {
                // UQ_attendances_registration: a second scan raced the first one.
                return CheckInFail("You're already checked in for this event.", "AlreadyCheckedIn");
            }

            Notify(studentId, eventId, "Attendance", "Attendance recorded",
                "You're checked in for " + ev.Title + " (" + status + ").", now);

            _audit?.Record("Attendance", "Self checked in", attendance.Id,
                $"Student #{studentId} checked in to '{ev.Title}' as {status} using the event QR.", studentId);

            return new CheckInResult
            {
                Success = true,
                Code = status,
                AttendanceStatus = status,
                CheckedInAt = now.ToString("h:mm tt", CultureInfo.InvariantCulture),
                Message = status == "Late"
                    ? "You're checked in, recorded as Late."
                    : "You're checked in. Enjoy the event!"
            };
        }

        // ------------------------------------------------------------------ notifications

        public IList<NotificationItemViewModel> GetNotifications(int studentId)
        {
            var now = Clock();
            SyncNotifications(studentId, now);
            return _notifications.GetNotifications()
                .Where(n => n.UserId == studentId)
                .OrderByDescending(n => n.CreatedTime).ThenByDescending(n => n.Id)
                .Take(100)
                .ToList()
                .Select(n => new NotificationItemViewModel
                {
                    Id = n.Id,
                    EventId = n.EventId,
                    Title = n.Title,
                    Message = n.Message,
                    IsRead = n.IsRead,
                    Timestamp = EventRules.RelativeTime(n.CreatedTime, now)
                })
                .ToList();
        }

        public void MarkNotificationRead(int studentId, int notificationId)
        {
            var item = _notifications.GetNotifications()
                .FirstOrDefault(n => n.Id == notificationId && n.UserId == studentId);
            if (item != null && !item.IsRead)
            {
                item.IsRead = true;
                item.UpdatedBy = studentId;
                item.UpdatedTime = Clock();
                _notifications.Save();
            }
        }

        public void MarkAllNotificationsRead(int studentId)
        {
            var now = Clock();
            var unread = _notifications.GetNotifications()
                .Where(n => n.UserId == studentId && !n.IsRead)
                .ToList();
            foreach (var item in unread)
            {
                item.IsRead = true;
                item.UpdatedBy = studentId;
                item.UpdatedTime = now;
            }
            if (unread.Count > 0)
            {
                _notifications.Save();
            }
        }

        // ------------------------------------------------------------------ profile

        public ProfilePageViewModel GetProfile(int studentId)
        {
            var user = RequireUser(studentId);
            return new ProfilePageViewModel
            {
                Student = ToSummary(user),
                Form = new ProfileFormModel
                {
                    FullName = FullName(user),
                    Email = user.Email,
                    Phone = user.PhoneNumber,
                    Program = user.AcademicProgram
                }
            };
        }

        public ServiceResult UpdateProfile(int studentId, ProfileFormModel form)
        {
            var result = new ServiceResult();
            var user = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (user == null)
            {
                return ServiceResult.Fail("We could not find your account.");
            }

            var fullName = (form.FullName ?? string.Empty).Trim();
            var email = (form.Email ?? string.Empty).Trim();
            var phone = (form.Phone ?? string.Empty).Trim();
            var program = (form.Program ?? string.Empty).Trim();

            if (fullName.Length > 200)
            {
                result.Errors["FullName"] = "Your name must be 200 characters or fewer.";
            }
            if (email.Length > 150 || (email.Length > 0 && !LooksLikeEmail(email)))
            {
                result.Errors["Email"] = "Enter a valid email address of 150 characters or fewer.";
            }
            if (phone.Length > 30)
            {
                result.Errors["Phone"] = "Phone number must be 30 characters or fewer.";
            }
            if (program.Length > 150)
            {
                result.Errors["Program"] = "Program must be 150 characters or fewer.";
            }

            string first = user.FirstName;
            string last = user.LastName;
            if (!string.Equals(fullName, FullName(user), StringComparison.Ordinal))
            {
                if (!EventRules.TrySplitName(fullName, out first, out last))
                {
                    result.Errors["FullName"] = "Please enter your first and last name.";
                }
            }

            if (email.Length == 0)
            {
                result.Errors["Email"] = "Please enter your email address.";
            }
            else if (_users.GetUsers().Any(u => u.Id != studentId && u.Email == email))
            {
                result.Errors["Email"] = "That email address is already used by another account.";
            }

            if (program.Length == 0)
            {
                result.Errors["Program"] = "Please enter your academic program.";
            }

            if (result.Errors.Count > 0)
            {
                result.Success = false;
                result.Message = "Please fix the highlighted fields.";
                return result;
            }

            user.FirstName = first;
            user.LastName = last;
            user.Email = email;
            user.PhoneNumber = phone.Length == 0 ? null : phone;
            user.AcademicProgram = program;
            user.UpdatedBy = studentId;
            user.UpdatedTime = Clock();
            _users.UpdateUser(user);

            _audit?.Record("Security", "Profile updated", studentId,
                $"Student #{studentId} updated their profile details.", studentId);

            return ServiceResult.Ok("Your profile was updated.");
        }

        public ServiceResult ChangePassword(int studentId, ChangePasswordModel model)
        {
            var result = new ServiceResult();
            var user = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (user == null)
            {
                return ServiceResult.Fail("We could not find your account.");
            }

            if (PasswordManager.EncryptPassword(model.CurrentPassword ?? string.Empty) != user.PasswordHash)
            {
                result.Errors["CurrentPassword"] = "Your current password is incorrect.";
            }
            var newPassword = model.NewPassword ?? string.Empty;
            if (newPassword.Length < 8)
            {
                result.Errors["NewPassword"] = "Use at least 8 characters.";
            }
            else if (newPassword.Length > 100)
            {
                result.Errors["NewPassword"] = "Password must be 100 characters or fewer.";
            }
            else if (!newPassword.Any(char.IsLetter) || !newPassword.Any(char.IsDigit))
            {
                result.Errors["NewPassword"] = "Password must contain at least one letter and one number.";
            }
            else if (model.NewPassword == model.CurrentPassword)
            {
                result.Errors["NewPassword"] = "Choose a password that is different from your current one.";
            }
            if (model.NewPassword != model.ConfirmPassword)
            {
                result.Errors["ConfirmPassword"] = "The passwords do not match.";
            }

            if (result.Errors.Count > 0)
            {
                result.Success = false;
                result.Message = "Your password was not changed.";
                return result;
            }

            user.PasswordHash = PasswordManager.EncryptPassword(model.NewPassword);
            user.UpdatedBy = studentId;
            user.UpdatedTime = Clock();
            _users.UpdateUser(user);

            _audit?.Record("Security", "Password changed", studentId,
                $"Student #{studentId} changed their password.", studentId);

            return ServiceResult.Ok("Your password was changed.");
        }

        private static bool LooksLikeEmail(string value)
        {
            var at = value.IndexOf('@');
            return at > 0
                   && at < value.Length - 3
                   && value.IndexOf('.', at) > at + 1
                   && !value.Contains(' ');
        }

        public ServiceResult SetAvatar(int studentId, string avatarUrl)
        {
            var user = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (user == null)
            {
                return ServiceResult.Fail("We could not find your account.");
            }
            user.AvatarUrl = avatarUrl;
            user.UpdatedBy = studentId;
            user.UpdatedTime = Clock();
            _users.UpdateUser(user);
            return ServiceResult.Ok("Your profile picture was updated.");
        }

        // ------------------------------------------------------------------ helpers

        private User RequireUser(int studentId)
        {
            var user = _users.GetUsers().FirstOrDefault(u => u.Id == studentId);
            if (user == null)
            {
                throw new InvalidOperationException("Student account not found.");
            }
            return user;
        }

        private static string FullName(User user)
        {
            return ((user.FirstName ?? string.Empty) + " " + (user.LastName ?? string.Empty)).Trim();
        }

        private static StudentSummaryViewModel ToSummary(User user)
        {
            var first = (user.FirstName ?? string.Empty).Trim();
            return new StudentSummaryViewModel
            {
                FullName = FullName(user),
                FirstName = first.Length == 0 ? FullName(user) : first.Split(' ')[0],
                Initials = EventRules.Initials(user.FirstName, user.LastName),
                StudentNumber = user.StudentNumber,
                Email = user.Email,
                Phone = user.PhoneNumber,
                Program = user.AcademicProgram,
                Role = user.UserId ?? "Student",
                AccountStatus = user.Status,
                AvatarUrl = user.AvatarUrl
            };
        }

        private static string NewPassCode(int eventId, int studentId)
        {
            return QrCodes.NewPassCode(eventId, studentId);
        }

        /// <summary>Number of confirmed registrations per event, for availability text.</summary>
        private Dictionary<int, int> TakenCounts(List<int> eventIds)
        {
            var ids = eventIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<int, int>();
            }
            return _registrations.GetRegistrationsLight()
                .Where(r => ids.Contains(r.EventId)
                            && (r.Status == RegistrationStatuses.Registered || r.Status == RegistrationStatuses.Confirmed))
                .GroupBy(r => r.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToList()
                .ToDictionary(x => x.EventId, x => x.Count);
        }

        private static EventCardViewModel ToCard(Event e, Dictionary<int, int> counts, DateTime now)
        {
            var taken = counts.ContainsKey(e.Id) ? counts[e.Id] : 0;
            return new EventCardViewModel
            {
                Id = e.Id,
                Title = e.Title,
                Organization = e.Organization != null ? e.Organization.Name : string.Empty,
                Category = string.IsNullOrWhiteSpace(e.Category) ? "General" : e.Category,
                Status = EventRules.EffectiveStatus(e.Status, e.StartTime, e.EndTime, now),
                Start = e.StartTime,
                End = e.EndTime,
                Venue = e.Venue,
                AvailabilityText = EventRules.AvailabilityText(e.Capacity, taken),
                CoverTone = EventRules.CoverTone(e.Id),
                CoverTitleLines = EventRules.CoverLines(e.Title)
            };
        }

        private static string AttendanceText(EventRegistration reg, DateTime now)
        {
            if (reg.Attendance != null)
            {
                return reg.Attendance.Status;
            }
            if (reg.Status == RegistrationStatuses.Cancelled)
            {
                return "Registration cancelled";
            }
            return reg.Event.EndTime <= now ? "No attendance recorded" : "Not checked in";
        }

        private RegistrationItemViewModel ToRegistrationItem(EventRegistration reg, Dictionary<int, int> counts, DateTime now)
        {
            var card = ToCard(reg.Event, counts, now);
            var active = RegistrationStatuses.IsConfirmed(reg.Status) || reg.Status == RegistrationStatuses.Waitlisted;
            var canCancel = active && reg.Attendance == null && now < reg.Event.StartTime && reg.Event.Status != EventStatuses.Cancelled;
            return new RegistrationItemViewModel
            {
                EventId = reg.EventId,
                Event = card,
                RegistrationStatus = RegistrationStatuses.Display(reg.Status),
                AttendanceStatus = AttendanceText(reg, now),
                CanCancel = canCancel,
                CancelLabel = reg.Status == RegistrationStatuses.Waitlisted ? "Leave waitlist" : "Cancel registration"
            };
        }

        private static CheckInResult CheckInFail(string message, string code)
        {
            return new CheckInResult { Success = false, Message = message, Code = code };
        }

        private void Notify(int userId, int? eventId, string type, string title, string message, DateTime now)
        {
            _notifications.Add(new Notification
            {
                UserId = userId,
                EventId = eventId,
                Type = type,
                Title = title,
                Message = message,
                IsRead = false,
                CreatedTime = now,
                UpdatedTime = now
            });
        }

        /// <summary>
        /// Creates the notifications that are driven by time rather than by a student action:
        /// a reminder for events starting within a day, and a notice for events that were cancelled.
        /// Each one is created once.
        /// </summary>
        private void SyncNotifications(int studentId, DateTime now)
        {
            var until = now.AddHours(EventRules.ReminderHours);
            var regs = _registrations.GetRegistrations()
                .Where(r => r.StudentId == studentId
                            && r.Status != RegistrationStatuses.Cancelled
                            && (r.Event.Status == EventStatuses.Cancelled
                                || (r.Event.StartTime > now && r.Event.StartTime <= until)))
                .ToList();
            if (regs.Count == 0)
            {
                return;
            }

            var eventIds = regs.Select(r => r.EventId).ToList();
            var existing = _notifications.GetNotifications()
                .Where(n => n.UserId == studentId && n.EventId != null && eventIds.Contains(n.EventId.Value)
                            && (n.Type == "Reminder" || n.Type == "EventCancelled"))
                .Select(n => new { EventId = n.EventId.Value, n.Type })
                .ToList();

            foreach (var reg in regs)
            {
                var ev = reg.Event;
                if (ev.Status == EventStatuses.Cancelled)
                {
                    if (!existing.Any(x => x.EventId == ev.Id && x.Type == "EventCancelled"))
                    {
                        var reason = string.IsNullOrWhiteSpace(ev.CancellationReason) ? string.Empty : " Reason: " + ev.CancellationReason.Trim();
                        Notify(studentId, ev.Id, "EventCancelled", "Event cancelled", ev.Title + " has been cancelled." + reason, now);
                    }
                }
                else if (RegistrationStatuses.IsConfirmed(reg.Status)
                         && !existing.Any(x => x.EventId == ev.Id && x.Type == "Reminder"))
                {
                    Notify(studentId, ev.Id, "Reminder", "Event reminder",
                        ev.Title + " starts on " + ev.StartTime.ToString("MMM d 'at' h:mm tt", CultureInfo.InvariantCulture)
                        + " at " + ev.Venue + ".", now);
                }
            }
        }
    }
}
