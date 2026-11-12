using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Organizer;
using ASI.Basecode.Services.ServiceModels.Student;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    public class EventService : IEventService
    {
        private const string StatusActive = "Active";

        private static readonly HashSet<string> ValidStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Draft",
            "Published",
            "Registration Open",
            "Registration Closed",
            "Ongoing",
            "Completed",
            "Cancelled"
        };

        private readonly IEventRepository _eventRepository;
        private readonly IAuditService _audit;

        public EventService(IEventRepository eventRepository, IAuditService audit = null)
        {
            _eventRepository = eventRepository;
            _audit = audit;
        }

        /// <summary>Clock used by check-in rules. Server local time (PHT on the project machines); tests replace it.</summary>
        public Func<DateTime> Clock { get; set; } = () => AppClock.Now;

        public IList<OrganizerEventViewModel> GetOrganizerEvents(string loginId, string orgNameFromSession, string search = null, string statusFilter = null)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                // No organization context means no organizer data. Never fall back to "the first organization".
                return new List<OrganizerEventViewModel>();
            }

            var events = _eventRepository.GetEvents()
                .Where(e => e.OrganizationId == org.Id)
                .OrderByDescending(e => e.StartTime)
                .ToList()
                .Select(MapToOrganizerEventViewModel)
                .ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                events = events.Where(e =>
                    (e.Title != null && e.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (e.Venue != null && e.Venue.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (e.Category != null && e.Category.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                events = events.Where(e => string.Equals(e.Status, statusFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return events;
        }

        public OrganizerEventViewModel GetOrganizerEvent(int? eventId, string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                return null;
            }

            if (eventId.HasValue && eventId.Value > 0)
            {
                var specific = _eventRepository.GetEventById(eventId.Value);
                if (specific == null || specific.OrganizationId != org.Id)
                {
                    return null;
                }

                return MapToOrganizerEventViewModel(specific);
            }

            var orgEvents = GetOrganizerEvents(loginId, orgNameFromSession);
            if (orgEvents.Count > 0)
            {
                return orgEvents.First();
            }

            return new OrganizerEventViewModel
            {
                Id = 0,
                Title = "No events created yet",
                Organization = org.Name ?? orgNameFromSession ?? "Organization workspace",
                Category = "General",
                Status = "Draft",
                Start = Clock().Date.AddDays(7).AddHours(9),
                End = Clock().Date.AddDays(7).AddHours(17),
                Venue = "No venue set",
                Description = "Click '+ Create event' to create and publish your organization's first campus event.",
                RegistrationDeadline = "N/A",
                RegistrationDeadlineDate = Clock().Date.AddDays(6),
                WaitlistState = "Disabled",
                Capacity = 0,
                AvailableCapacity = 0,
                TotalRegistrations = 0,
                CheckedIn = 0,
                NotCheckedIn = 0,
                ReportState = "No event records yet"
            };
        }

        public OrganizerEventDashboardViewModel GetEventDashboard(int? eventId, string loginId, string orgNameFromSession)
        {
            var events = GetOrganizerEvents(loginId, orgNameFromSession);

            OrganizerEventViewModel current;
            if (eventId.HasValue && eventId.Value > 0)
            {
                current = events.FirstOrDefault(e => e.Id == eventId.Value);
                if (current == null)
                {
                    return null;
                }
            }
            else
            {
                current = events.FirstOrDefault();
            }

            if (current == null)
            {
                return new OrganizerEventDashboardViewModel
                {
                    CurrentEvent = GetOrganizerEvent(null, loginId, orgNameFromSession),
                    Events = events
                };
            }

            var ev = _eventRepository.GetEventById(current.Id);
            if (ev == null)
            {
                return null;
            }

            // The dashboard must reflect the status the event is in right now, not just the stored
            // value. A stored Ongoing/Registration Open event whose window has passed is Completed.
            current.Status = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, Clock());

            return new OrganizerEventDashboardViewModel
            {
                CurrentEvent = current,
                Events = events,
                Registration = BuildRegistrationSummary(ev),
                Attendance = BuildAttendanceSummary(ev),
                RecentCheckIns = GetRecentCheckIns(ev.Id),
                Shortcuts = BuildEventShortcuts(ev)
            };
        }

        public IList<CheckInItemViewModel> GetLatestCheckIns(int eventId)
        {
            if (eventId <= 0)
            {
                return new List<CheckInItemViewModel>();
            }

            var attendances = _eventRepository.GetAttendances()
                .Where(a => a.EventId == eventId)
                .OrderByDescending(a => a.CheckInTime)
                .Take(8)
                .ToList();

            return MapCheckIns(attendances);
        }

        public IList<CheckInItemViewModel> GetRecentCheckIns(int eventId, int take = 6)
        {
            if (eventId <= 0)
            {
                return new List<CheckInItemViewModel>();
            }

            if (take <= 0)
            {
                take = 6;
            }

            var attendances = _eventRepository.GetAttendances()
                .Where(a => a.EventId == eventId &&
                            (a.Status == "Present" || a.Status == "Late"))
                .OrderByDescending(a => a.CheckInTime)
                .Take(take)
                .ToList();

            return MapCheckIns(attendances);
        }

        private IList<CheckInItemViewModel> MapCheckIns(IEnumerable<Attendance> attendances)
        {
            var now = Clock();
            return attendances.Select(a =>
            {
                var fullName = a.Student != null
                    ? $"{a.Student.FirstName} {a.Student.LastName}".Trim()
                    : "Student";
                var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var initials = parts.Length >= 2
                    ? $"{parts[0][0]}{parts[parts.Length - 1][0]}".ToUpperInvariant()
                    : (fullName.Length >= 2 ? fullName.Substring(0, 2).ToUpperInvariant() : "ST");

                return new CheckInItemViewModel
                {
                    Initials = initials,
                    FullName = fullName,
                    StudentNumber = a.Student?.StudentNumber ?? "N/A",
                    Program = StudentProgram(a.Student) ?? "—",
                    Method = a.AttendanceMethod == "Individual_QR" || a.AttendanceMethod == "Event_QR" ? "QR" : "Manual",
                    Status = a.Status ?? "Present",
                    CheckInTime = a.CheckInTime.ToString("h:mm tt", CultureInfo.InvariantCulture),
                    CheckInDateText = a.CheckInTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture),
                    RelativeTime = EventRules.RelativeTime(a.CheckInTime, now)
                };
            }).ToList();
        }

        public int CreateEvent(OrganizerCreateEventViewModel model, string posterUrl, string loginId, string orgNameFromSession)
        {
            var org = RequireOrganization(loginId, orgNameFromSession);

            ValidateEventInput(model, null);

            var isDraft = string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase);
            var status = isDraft ? "Draft" : "Registration Open";

            int? createdByUserId = ResolveStaffUserId(loginId);

            var qrCode = QrCodes.NewEventCode(org.Id);

            var ev = new Event
            {
                OrganizationId = org.Id,
                Title = model.Title.Trim(),
                Description = (model.Description ?? string.Empty).Trim(),
                Category = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim(),
                Venue = model.Venue.Trim(),
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                RegistrationDeadline = model.RegistrationDeadline,
                Capacity = model.Capacity,
                AllowWaitlist = model.AllowWaitlist,
                PosterUrl = posterUrl,
                EventQrCode = qrCode,
                Status = status,
                CreatedBy = createdByUserId,
                UpdatedBy = createdByUserId,
                CreatedTime = Clock(),
                UpdatedTime = Clock()
            };

            _eventRepository.AddEvent(ev);

            Audit("Events", "Created", ev.Id,
                $"Event '{ev.Title}' was created for {org.Name} with status {ev.Status}.", loginId, org.OrganizationId ?? org.Name);

            return ev.Id;
        }

        public OrganizerCreateEventViewModel GetEventForEdit(int eventId, string loginId, string orgNameFromSession)
        {
            var ev = RequireOwnedEvent(eventId, loginId, orgNameFromSession);

            if (string.Equals(ev.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ev.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Cannot edit an event whose status is '{ev.Status}'.");
            }

            return new OrganizerCreateEventViewModel
            {
                Id = ev.Id,
                Title = ev.Title,
                Description = ev.Description,
                Category = ev.Category ?? "Tech",
                Venue = ev.Venue,
                StartTime = ev.StartTime,
                EndTime = ev.EndTime,
                RegistrationDeadline = ev.RegistrationDeadline,
                Capacity = ev.Capacity,
                AllowWaitlist = ev.AllowWaitlist,
                ExistingPosterUrl = ev.PosterUrl,
                Status = ev.Status,
                Categories = OrganizerSampleData.EventCategories
            };
        }

        public void UpdateEvent(OrganizerCreateEventViewModel model, string newPosterUrl, string loginId, string orgNameFromSession)
        {
            if (model == null || !model.Id.HasValue)
            {
                throw new InvalidDataException("Event ID is required to edit an event.");
            }

            var ev = RequireOwnedEvent(model.Id.Value, loginId, orgNameFromSession);

            if (string.Equals(ev.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ev.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Cannot edit an event whose status is '{ev.Status}'.");
            }

            ValidateEventInput(model, ev.Id);

            var confirmedRegistrations = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            if (model.Capacity < confirmedRegistrations)
            {
                throw new InvalidDataException($"Capacity ({model.Capacity}) cannot be less than the number of already confirmed registrations ({confirmedRegistrations}).");
            }

            var changes = new List<string>();
            var newTitle = model.Title.Trim();
            var newDescription = (model.Description ?? string.Empty).Trim();
            var newCategory = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim();
            var newVenue = model.Venue.Trim();

            if (!string.Equals(ev.Title, newTitle, StringComparison.Ordinal)) changes.Add($"title to {newTitle}");
            if (!string.Equals(ev.Description ?? "", newDescription, StringComparison.Ordinal)) changes.Add("description");
            if (!string.Equals(ev.Category ?? "", newCategory, StringComparison.OrdinalIgnoreCase)) changes.Add($"category to {newCategory}");
            if (!string.Equals(ev.Venue ?? "", newVenue, StringComparison.OrdinalIgnoreCase)) changes.Add($"venue to {newVenue}");
            if (ev.StartTime != model.StartTime) changes.Add($"start to {model.StartTime:MMM d, yyyy h:mm tt}");
            if (ev.EndTime != model.EndTime) changes.Add($"end to {model.EndTime:MMM d, yyyy h:mm tt}");
            if (ev.RegistrationDeadline != model.RegistrationDeadline) changes.Add($"registration deadline to {model.RegistrationDeadline:MMM d, yyyy h:mm tt}");
            if (ev.Capacity != model.Capacity) changes.Add($"capacity to {model.Capacity}");
            if (ev.AllowWaitlist != model.AllowWaitlist) changes.Add(model.AllowWaitlist ? "waitlist enabled" : "waitlist disabled");

            ev.Title = newTitle;
            ev.Description = newDescription;
            ev.Category = newCategory;
            ev.Venue = newVenue;
            ev.StartTime = model.StartTime;
            ev.EndTime = model.EndTime;
            ev.RegistrationDeadline = model.RegistrationDeadline;
            ev.Capacity = model.Capacity;
            ev.AllowWaitlist = model.AllowWaitlist;

            if (!string.IsNullOrWhiteSpace(newPosterUrl))
            {
                ev.PosterUrl = newPosterUrl;
                changes.Add("poster updated");
            }

            if (string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(ev.Status, "Draft", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("A published event cannot be moved back to Draft. Update its status from Manage Event instead.");
                }
                ev.Status = "Draft";
            }
            else if (string.Equals(model.SubmitAction, "Publish", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(ev.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                ev.Status = "Registration Open";
                changes.Add("status to Registration Open from Draft");
            }

            ev.UpdatedBy = ResolveStaffUserId(loginId);
            ev.UpdatedTime = Clock();

            _eventRepository.UpdateEvent(ev);

            if (changes.Count > 0)
            {
                Audit("Events", "Updated", ev.Id,
                    $"Event '{ev.Title}': {string.Join("; ", changes)}.", loginId);
            }
        }

        public void UpdateEventStatus(int eventId, string newStatus, string loginId, string orgNameFromSession, string cancellationReason = null)
        {
            var ev = RequireOwnedEvent(eventId, loginId, orgNameFromSession);

            if (string.IsNullOrWhiteSpace(newStatus) || !ValidStatuses.Contains(newStatus.Trim()))
            {
                throw new InvalidDataException("Invalid event status selected.");
            }

            var cleanStatus = ValidStatuses.First(s => string.Equals(s, newStatus.Trim(), StringComparison.OrdinalIgnoreCase));
            if (string.Equals(ev.Status, cleanStatus, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!IsStatusTransitionAllowed(ev.Status, cleanStatus))
            {
                throw new InvalidDataException($"An event that is {ev.Status} cannot be changed to {cleanStatus}.");
            }

            if (cleanStatus == "Cancelled")
            {
                var reason = RequireReason(cancellationReason, "A cancellation reason is required when cancelling an event.");
                ev.CancellationReason = reason;
            }

            var previousStatus = ev.Status;
            ev.Status = cleanStatus;
            ev.UpdatedBy = ResolveStaffUserId(loginId);
            ev.UpdatedTime = Clock();
            _eventRepository.UpdateEvent(ev);

            Audit("Events", "Status changed", ev.Id,
                $"Event '{ev.Title}' changed from {previousStatus} to {cleanStatus}."
                + (cleanStatus == "Cancelled" ? $" Reason: {ev.CancellationReason}" : string.Empty),
                loginId);
        }

        public void CancelEvent(int eventId, string cancellationReason, string loginId, string orgNameFromSession)
        {
            var reason = RequireReason(cancellationReason, "Please provide a reason for cancelling this event.");
            var ev = RequireOwnedEvent(eventId, loginId, orgNameFromSession);

            if (string.Equals(ev.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Completed events cannot be cancelled.");
            }

            if (string.Equals(ev.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ev.Status = "Cancelled";
            ev.CancellationReason = reason;
            ev.UpdatedBy = ResolveStaffUserId(loginId);
            ev.UpdatedTime = Clock();
            _eventRepository.UpdateEvent(ev);

            Audit("Events", "Cancelled", ev.Id,
                $"Event '{ev.Title}' was cancelled. Reason: {reason}. Attendance and registration records were kept.",
                loginId);
        }

        public IList<WalkInStudentViewModel> GetWalkInCandidateStudents(string search = null)
        {
            var users = _eventRepository.GetUsers()
                .Where(u => u.Status == "Active" && !string.IsNullOrWhiteSpace(u.StudentNumber))
                .OrderBy(u => u.LastName)
                .ThenBy(u => u.FirstName)
                .ToList();

            var list = users.Select(u => new WalkInStudentViewModel
            {
                StudentNumber = u.StudentNumber,
                FullName = $"{u.FirstName} {u.LastName}".Trim(),
                Program = !string.IsNullOrWhiteSpace(u.Program)
                    ? u.Program
                    : (!string.IsNullOrWhiteSpace(u.AcademicProgram) ? u.AcademicProgram : "Student")
            }).ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                list = list.Where(s =>
                    (s.StudentNumber != null && s.StudentNumber.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (s.FullName != null && s.FullName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (s.Program != null && s.Program.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }

            return list;
        }

        public void RegisterWalkInStudent(int eventId, string studentNumber, string loginId, string orgNameFromSession)
        {
            var cleanNumber = (studentNumber ?? string.Empty).Trim();
            if (cleanNumber.Length == 0)
            {
                throw new InvalidDataException("Student ID is required.");
            }
            if (cleanNumber.Length > 50)
            {
                throw new InvalidDataException("Student ID must be 50 characters or fewer.");
            }

            var ev = RequireOwnedEvent(eventId, loginId, orgNameFromSession);
            var student = _eventRepository.GetUsers()
                .FirstOrDefault(u => u.StudentNumber == cleanNumber && u.Status == StatusActive);
            if (student == null)
            {
                throw new InvalidDataException($"Student '{cleanNumber}' was not found.");
            }

            if (ev.Status == "Cancelled" || ev.Status == "Completed" || ev.Status == "Draft")
            {
                throw new InvalidDataException($"Manual registration is not available when event status is '{ev.Status}'.");
            }

            var confirmedCount = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            if (confirmedCount >= ev.Capacity && !ev.AllowWaitlist)
            {
                throw new InvalidDataException($"Cannot register participant: event capacity ({ev.Capacity}) has been reached.");
            }

            var targetStatus = confirmedCount >= ev.Capacity && ev.AllowWaitlist ? "Waitlisted" : "Registered";
            var actorId = ResolveStaffUserId(loginId);

            var existing = ev.EventRegistrations?.FirstOrDefault(r => r.StudentId == student.Id);
            if (existing != null && (existing.Status == "Registered" || existing.Status == "Waitlisted"))
            {
                throw new InvalidDataException($"Student {student.FirstName} {student.LastName} is already {existing.Status.ToLowerInvariant()} for this event.");
            }

            if (existing != null)
            {
                existing.Status = targetStatus;
                existing.CancelledAt = null;
                existing.CancellationReason = null;
                if (string.IsNullOrWhiteSpace(existing.IndividualQrCode))
                {
                    existing.IndividualQrCode = QrCodes.NewPassCode(ev.Id, student.Id);
                }
                existing.UpdatedBy = actorId;
                existing.UpdatedTime = Clock();
                _eventRepository.UpdateEventRegistration(existing);

                Audit("Registrations", "Walk-in registered", existing.Id,
                    $"{student.FirstName} {student.LastName} ({student.StudentNumber}) was registered for '{ev.Title}' as {targetStatus}.",
                    loginId);
                return;
            }

            var passQr = QrCodes.NewPassCode(ev.Id, student.Id);
            var registration = new EventRegistration
            {
                EventId = ev.Id,
                StudentId = student.Id,
                IndividualQrCode = passQr,
                Status = targetStatus,
                CreatedBy = actorId,
                UpdatedBy = actorId,
                CreatedTime = Clock(),
                UpdatedTime = Clock()
            };
            _eventRepository.AddEventRegistration(registration);

            Audit("Registrations", "Walk-in registered", registration.Id,
                $"{student.FirstName} {student.LastName} ({student.StudentNumber}) was registered for '{ev.Title}' as {targetStatus}.",
                loginId);
        }

        // =====================================================================
        // PARTICIPANT MANAGEMENT (ORGANIZATION DOMAIN)
        // =====================================================================

        public IList<ParticipantItemViewModel> GetEventParticipants(int eventId, string loginId, string orgNameFromSession, string search = null, string statusFilter = null, string attendanceFilter = null)
        {
            if (eventId <= 0)
            {
                return new List<ParticipantItemViewModel>();
            }

            var ownedEvent = RequireOwnedEvent(eventId, loginId, orgNameFromSession);

            var allRegistrations = _eventRepository.GetEventRegistrations()
                .OrderByDescending(r => r.CreatedTime)
                .ToList();

            var eventRegistrations = allRegistrations
                .Where(r => r.EventId == eventId)
                .ToList();

            var items = eventRegistrations.Select(r =>
            {
                var student = r.Student;
                var fullName = student != null ? $"{student.FirstName} {student.LastName}".Trim() : "Student";
                var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var initials = parts.Length >= 2
                    ? $"{parts[0][0]}{parts[parts.Length - 1][0]}".ToUpperInvariant()
                    : (fullName.Length >= 2 ? fullName.Substring(0, 2).ToUpperInvariant() : "ST");

                var program = student != null
                    ? (!string.IsNullOrWhiteSpace(student.Program)
                        ? student.Program
                        : (!string.IsNullOrWhiteSpace(student.AcademicProgram) ? student.AcademicProgram : "BS Computer Science"))
                    : "BS Computer Science";

                var attStatus = r.Attendance != null
                    ? (r.Attendance.Status ?? "Present")
                    : (r.Status == "Cancelled"
                        ? "—"
                        : (r.Event?.Status == "Completed" && r.Status == "Registered" ? "Absent" : "Not checked in"));

                var studentHistory = allRegistrations
                    .Where(h => h.StudentId == r.StudentId
                                && h.Event != null
                                && h.Event.OrganizationId == ownedEvent.OrganizationId)
                    .OrderByDescending(h => h.Event.StartTime)
                    .Select(h => new AttendanceHistoryEntryViewModel
                    {
                        RegistrationId = h.Id,
                        EventId = h.EventId,
                        EventTitle = h.Event?.Title ?? $"Event #{h.EventId}",
                        EventDateText = h.Event != null ? h.Event.StartTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) : "—",
                        Venue = h.Event?.Venue ?? "—",
                        StudentNumber = student?.StudentNumber ?? "N/A",
                        StudentName = fullName,
                        Program = program,
                        RegistrationStatus = h.Status ?? "Registered",
                        AttendanceStatus = h.Attendance != null
                            ? h.Attendance.Status
                            : (h.Status == "Cancelled" ? "Cancelled" : (h.Event?.Status == "Completed" ? "Absent" : "Not checked in")),
                        CheckInMethod = h.Attendance?.AttendanceMethod ?? "—",
                        CheckInTimeText = h.Attendance != null
                            ? h.Attendance.CheckInTime.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture)
                            : "—",
                        Notes = !string.IsNullOrWhiteSpace(h.Attendance?.Notes)
                            ? h.Attendance.Notes
                            : (!string.IsNullOrWhiteSpace(h.CancellationReason) ? $"Cancelled: {h.CancellationReason}" : ""),
                        ModificationLogs = MapModificationLogs(h.Attendance)
                    }).ToList();

                return new ParticipantItemViewModel
                {
                    RegistrationId = r.Id,
                    EventId = r.EventId,
                    EventTitle = r.Event?.Title ?? "Event",
                    StudentId = r.StudentId,
                    StudentNumber = student?.StudentNumber ?? "N/A",
                    FullName = fullName,
                    Initials = initials,
                    Email = student?.Email ?? "—",
                    Program = program,
                    IndividualQrCode = r.IndividualQrCode ?? "—",
                    RegistrationStatus = r.Status ?? "Registered",
                    RegistrationDateText = r.CreatedTime.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture),
                    CancellationReason = r.CancellationReason,
                    CancelledAtText = r.CancelledAt.HasValue
                        ? r.CancelledAt.Value.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture)
                        : null,
                    AttendanceStatus = attStatus,
                    HasAttendance = r.Attendance != null,
                    AttendanceMethod = r.Attendance?.AttendanceMethod ?? "—",
                    CheckInTimeText = r.Attendance != null
                        ? r.Attendance.CheckInTime.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture)
                        : "—",
                    AttendanceNotes = r.Attendance?.Notes,
                    StudentAttendanceHistory = studentHistory
                };
            }).ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                items = items.Where(p =>
                    (p.StudentNumber != null && p.StudentNumber.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (p.FullName != null && p.FullName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (p.Email != null && p.Email.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (p.Program != null && p.Program.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (p.IndividualQrCode != null && p.IndividualQrCode.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                items = items.Where(p => string.Equals(p.RegistrationStatus, statusFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(attendanceFilter) && !string.Equals(attendanceFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                items = items.Where(p => string.Equals(p.AttendanceStatus, attendanceFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return items;
        }

        private static IList<AttendanceModificationLogItemViewModel> MapModificationLogs(Attendance attendance)
        {
            if (attendance?.AttendanceModificationLogs == null)
            {
                return new List<AttendanceModificationLogItemViewModel>();
            }

            return attendance.AttendanceModificationLogs
                .OrderByDescending(l => l.CreatedTime)
                .ThenByDescending(l => l.Id)
                .Select(l => new AttendanceModificationLogItemViewModel
                {
                    When = l.CreatedTime,
                    WhenText = l.CreatedTime.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture),
                    PreviousStatus = l.PreviousStatus,
                    NewStatus = l.NewStatus,
                    Reason = l.Reason,
                    ActorName = l.CreatedByNavigation != null
                        ? $"{l.CreatedByNavigation.FirstName} {l.CreatedByNavigation.LastName}".Trim()
                        : "Organization account"
                })
                .ToList();
        }

        public IList<AttendanceHistoryEntryViewModel> GetOrganizationAttendanceHistory(int? eventId, string loginId, string orgNameFromSession, string search = null)
        {
            var org = RequireOrganization(loginId, orgNameFromSession);
            if (eventId.HasValue && eventId.Value > 0)
            {
                RequireOwnedEvent(eventId.Value, loginId, orgNameFromSession);
            }

            var query = _eventRepository.GetEventRegistrations()
                .Where(r => r.Event != null && r.Event.OrganizationId == org.Id);

            if (eventId.HasValue && eventId.Value > 0)
            {
                query = query.Where(r => r.EventId == eventId.Value);
            }

            var records = query
                .OrderByDescending(r => r.Attendance != null ? r.Attendance.CheckInTime : r.UpdatedTime)
                .ToList()
                .Select(r =>
                {
                    var student = r.Student;
                    var fullName = student != null ? $"{student.FirstName} {student.LastName}".Trim() : "Student";
                    var program = student != null
                        ? (!string.IsNullOrWhiteSpace(student.Program)
                            ? student.Program
                            : (!string.IsNullOrWhiteSpace(student.AcademicProgram) ? student.AcademicProgram : "BS Computer Science"))
                        : "BS Computer Science";

                    return new AttendanceHistoryEntryViewModel
                    {
                        RegistrationId = r.Id,
                        EventId = r.EventId,
                        EventTitle = r.Event?.Title ?? $"Event #{r.EventId}",
                        EventDateText = r.Event != null ? r.Event.StartTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) : "—",
                        Venue = r.Event?.Venue ?? "—",
                        StudentNumber = student?.StudentNumber ?? "N/A",
                        StudentName = fullName,
                        Program = program,
                        RegistrationStatus = r.Status ?? "Registered",
                        AttendanceStatus = r.Attendance != null
                            ? r.Attendance.Status
                            : (r.Status == "Cancelled" ? "Cancelled" : (r.Event?.Status == "Completed" ? "Absent" : "Not checked in")),
                        CheckInMethod = r.Attendance?.AttendanceMethod ?? "—",
                        CheckInTimeText = r.Attendance != null
                            ? r.Attendance.CheckInTime.ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture)
                            : "—",
                        Notes = !string.IsNullOrWhiteSpace(r.Attendance?.Notes)
                            ? r.Attendance.Notes
                            : (!string.IsNullOrWhiteSpace(r.CancellationReason) ? $"Cancelled: {r.CancellationReason}" : ""),
                        ModificationLogs = MapModificationLogs(r.Attendance)
                    };
                }).ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                records = records.Where(h =>
                    (h.StudentNumber != null && h.StudentNumber.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (h.StudentName != null && h.StudentName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (h.EventTitle != null && h.EventTitle.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (h.CheckInMethod != null && h.CheckInMethod.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }

            return records;
        }

        public void CancelParticipantRegistrationByOrganizer(int registrationId, string cancellationReason, string loginId, string orgNameFromSession)
        {
            var reason = RequireReason(cancellationReason, "Please provide a reason for cancelling the participant's registration.");
            var reg = RequireOwnedRegistration(registrationId, loginId, orgNameFromSession, out var ev);

            if (string.Equals(reg.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("This participant registration is already cancelled.");
            }

            var actorId = ResolveStaffUserId(loginId);
            var wasConfirmed = string.Equals(reg.Status, "Registered", StringComparison.OrdinalIgnoreCase);

            reg.Status = "Cancelled";
            reg.CancelledAt = Clock();
            reg.CancellationReason = reason;
            reg.UpdatedBy = actorId;
            reg.UpdatedTime = Clock();
            _eventRepository.UpdateEventRegistration(reg);

            var eventTitle = ev.Title ?? "the event";
            _eventRepository.AddNotification(new Notification
            {
                UserId = reg.StudentId,
                EventId = reg.EventId,
                Title = "Registration cancelled",
                Message = $"Your registration for {eventTitle} was cancelled by the organizer. Reason: {reason}",
                Type = "Cancellation",
                IsRead = false,
                CreatedBy = actorId,
                CreatedTime = Clock(),
                UpdatedTime = Clock()
            });

            Audit("Registrations", "Cancelled by organizer", reg.Id,
                $"Registration of {reg.Student?.StudentNumber ?? reg.StudentId.ToString()} for '{eventTitle}' was cancelled. Reason: {reason}.",
                loginId);

            // Auto-promote earliest waitlisted participant if a confirmed slot opened up
            if (wasConfirmed && ev.AllowWaitlist)
            {
                var nextWaitlisted = _eventRepository.GetEventRegistrations()
                    .Where(r => r.EventId == reg.EventId && r.Status == "Waitlisted")
                    .OrderBy(r => r.CreatedTime)
                    .FirstOrDefault();

                if (nextWaitlisted != null)
                {
                    nextWaitlisted.Status = "Registered";
                    nextWaitlisted.UpdatedBy = actorId;
                    nextWaitlisted.UpdatedTime = Clock();
                    _eventRepository.UpdateEventRegistration(nextWaitlisted);

                    _eventRepository.AddNotification(new Notification
                    {
                        UserId = nextWaitlisted.StudentId,
                        EventId = nextWaitlisted.EventId,
                        Title = "Waitlist promoted to Registered",
                        Message = $"A slot opened up for {eventTitle}! Your waitlist entry has been promoted to a confirmed registration.",
                        Type = "Registration",
                        IsRead = false,
                        CreatedBy = actorId,
                        CreatedTime = Clock(),
                        UpdatedTime = Clock()
                    });

                    Audit("Registrations", "Waitlist promoted", nextWaitlisted.Id,
                        $"{nextWaitlisted.Student?.StudentNumber ?? nextWaitlisted.StudentId.ToString()} was promoted from the waitlist for '{eventTitle}' after a slot opened.",
                        loginId);
                }
            }
        }

        public void RecordManualAttendance(int registrationId, string attendanceStatus, string notes, string reason, string loginId, string orgNameFromSession)
        {
            var cleanStatus = NormalizeAttendanceStatus(attendanceStatus);
            if (cleanStatus == null)
            {
                throw new InvalidDataException("Please select a valid attendance status (Present, Late, Absent, or Excused).");
            }

            var noteText = NormalizeOptional(notes, 2000, "Notes");
            var reasonText = NormalizeOptional(reason, 1000, "Reason");

            var reg = RequireOwnedRegistration(registrationId, loginId, orgNameFromSession, out var ev);
            if (string.Equals(reg.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                || string.Equals(reg.Status, "Waitlisted", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Cannot record attendance for a cancelled or waitlisted registration.");
            }

            var actorId = ResolveStaffUserId(loginId);
            var actorLabel = ev.Organization?.OrganizationId ?? ev.Organization?.Name;
            var now = Clock();
            var studentLabel = reg.Student != null
                ? $"{reg.Student.FirstName} {reg.Student.LastName} ({reg.Student.StudentNumber})".Trim()
                : $"student #{reg.StudentId}";

            if (reg.Attendance == null)
            {
                var attendance = new Attendance
                {
                    RegistrationId = reg.Id,
                    EventId = reg.EventId,
                    StudentId = reg.StudentId,
                    CheckInTime = now,
                    AttendanceMethod = "Manual",
                    Status = cleanStatus,
                    Notes = noteText,
                    CreatedBy = actorId,
                    UpdatedBy = actorId,
                    CreatedTime = now,
                    UpdatedTime = now
                };

                var creationLog = new AttendanceModificationLog
                {
                    PreviousStatus = "None",
                    NewStatus = cleanStatus,
                    Reason = string.IsNullOrWhiteSpace(reasonText) ? "Manual attendance recorded" : reasonText,
                    CreatedBy = actorId,
                    CreatedTime = now,
                    UpdatedBy = actorId,
                    UpdatedTime = now
                };

                _eventRepository.AddAttendanceWithModificationLog(attendance, creationLog);

                Audit("Attendance", "Manual recorded", attendance.Id,
                    $"{studentLabel} was recorded as {cleanStatus} for '{ev.Title}'."
                    + (string.IsNullOrWhiteSpace(noteText) ? string.Empty : $" Notes: {noteText}"),
                    loginId, actorLabel);
                return;
            }

            var existing = reg.Attendance;
            var previousStatus = NormalizeAttendanceStatusOrNone(existing.Status);
            var previousNotes = existing.Notes;
            var effectiveNotes = string.IsNullOrWhiteSpace(noteText) ? previousNotes : noteText;
            var statusChanged = !string.Equals(previousStatus, cleanStatus, StringComparison.OrdinalIgnoreCase);
            var notesChanged = !string.Equals(previousNotes ?? string.Empty, effectiveNotes ?? string.Empty, StringComparison.Ordinal);

            if (!statusChanged && !notesChanged)
            {
                return;
            }

            if (statusChanged && string.IsNullOrWhiteSpace(reasonText))
            {
                throw new InvalidDataException("A reason is required when changing a recorded attendance status.");
            }

            existing.Status = cleanStatus;
            existing.Notes = effectiveNotes;
            existing.UpdatedBy = actorId;
            existing.UpdatedTime = now;

            var log = new AttendanceModificationLog
            {
                AttendanceId = existing.Id,
                PreviousStatus = previousStatus,
                NewStatus = cleanStatus,
                Reason = string.IsNullOrWhiteSpace(reasonText)
                    ? "Attendance notes updated"
                    : reasonText,
                CreatedBy = actorId,
                CreatedTime = now,
                UpdatedBy = actorId,
                UpdatedTime = now
            };

            // One save keeps the correction and its audit row together.
            _eventRepository.SaveAttendanceChange(existing, log);

            Audit("Attendance", statusChanged ? "Status changed" : "Notes updated", existing.Id,
                $"{studentLabel} for '{ev.Title}': {previousStatus} to {cleanStatus}."
                + (string.IsNullOrWhiteSpace(reasonText) ? string.Empty : $" Reason: {reasonText}")
                + (notesChanged ? $" Notes: {effectiveNotes ?? "cleared"}." : string.Empty),
                loginId, actorLabel);
        }

        // =====================================================================
        // QR CHECK-IN (ORGANIZER DOMAIN)
        // =====================================================================

        public OrganizerEventViewModel GetEventQr(int? eventId, string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                return null;
            }

            Event ev;
            if (eventId.HasValue && eventId.Value > 0)
            {
                ev = _eventRepository.GetEventById(eventId.Value);
                if (ev == null || ev.OrganizationId != org.Id)
                {
                    return null;
                }
            }
            else
            {
                var first = GetOrganizerEvents(loginId, orgNameFromSession).FirstOrDefault();
                if (first == null || first.Id <= 0)
                {
                    return null;
                }

                ev = _eventRepository.GetEventById(first.Id);
                if (ev == null || ev.OrganizationId != org.Id)
                {
                    return null;
                }
            }

            EnsureEventQrCode(ev);
            return MapToOrganizerEventViewModel(ev);
        }

        public OrganizerScanPassViewModel GetScanPassPage(int? eventId, string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                return null;
            }

            var events = GetOrganizerEvents(loginId, orgNameFromSession);
            OrganizerEventViewModel current;
            if (eventId.HasValue && eventId.Value > 0)
            {
                current = GetEventQr(eventId, loginId, orgNameFromSession);
                if (current == null)
                {
                    return null;
                }
            }
            else
            {
                current = GetEventQr(null, loginId, orgNameFromSession);
                if (current == null)
                {
                    return null;
                }
            }

            var effective = EventRules.EffectiveStatus(current.Status, current.Start, current.End, Clock());
            var canScan = effective == EventStatuses.Ongoing;

            string reason = null;
            if (!canScan)
            {
                if (effective == EventStatuses.Cancelled)
                {
                    reason = "This event has been cancelled.";
                }
                else if (effective == EventStatuses.Completed)
                {
                    reason = "This event has ended, so check-in is closed.";
                }
                else if (effective == EventStatuses.Draft)
                {
                    reason = "This event is still a draft. Publish it before opening check-in.";
                }
                else
                {
                    reason = "Check-in opens when the event starts at "
                             + current.Start.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".";
                }
            }

            return new OrganizerScanPassViewModel
            {
                CurrentEvent = current,
                Events = events,
                CanScan = canScan,
                ScanDisabledReason = reason
            };
        }

        public OrganizerCheckInResultViewModel CheckInPass(int eventId, string scannedCode, string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            var ev = _eventRepository.GetEventById(eventId);
            if (org == null || ev == null || ev.OrganizationId != org.Id)
            {
                return CheckInFail("We could not find that event for your organization.", "EventNotFound");
            }

            var now = Clock();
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
                return CheckInFail("Check-in opens when the event starts at "
                    + ev.StartTime.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".", "NotStarted");
            }

            var code = EventRules.NormalizeScannedCode(scannedCode);
            if (string.IsNullOrWhiteSpace(code))
            {
                return CheckInFail("Scan a student pass or type the pass code.", "InvalidCode");
            }

            var lookup = code.ToUpperInvariant();
            var reg = _eventRepository.GetEventRegistrations()
                .FirstOrDefault(r => r.IndividualQrCode != null && r.IndividualQrCode.ToUpper() == lookup);

            if (reg == null)
            {
                return CheckInFail("This pass is not recognised. It may belong to another organization.", "InvalidPass");
            }
            if (reg.EventId != ev.Id)
            {
                var otherTitle = reg.Event != null ? reg.Event.Title : "another event";
                return CheckInFail("This pass is for " + otherTitle + ", not " + ev.Title + ".", "WrongEvent");
            }
            if (!RegistrationStatuses.IsConfirmed(reg.Status))
            {
                return CheckInFail("This registration is " + reg.Status + ", so the student cannot check in.", "NotConfirmed");
            }
            if (reg.Attendance != null)
            {
                return AlreadyCheckedInResult(reg);
            }

            var status = EventRules.AttendanceStatusFor(ev.StartTime, now);
            var actorId = ResolveStaffUserId(loginId);

            var attendance = new Attendance
            {
                RegistrationId = reg.Id,
                EventId = ev.Id,
                StudentId = reg.StudentId,
                CheckInTime = now,
                AttendanceMethod = "Individual_QR",
                Status = status,
                Notes = "Pass scanned by organizer",
                CreatedBy = actorId,
                CreatedTime = now,
                UpdatedBy = actorId,
                UpdatedTime = now
            };

            try
            {
                _eventRepository.AddAttendance(attendance);
            }
            catch (Exception) when (_eventRepository.GetAttendances().Any(a => a.RegistrationId == reg.Id))
            {
                // UQ_attendances_registration: a second scanner raced the first one.
                return AlreadyCheckedInResult(reg);
            }

            _eventRepository.AddNotification(new Notification
            {
                UserId = reg.StudentId,
                EventId = ev.Id,
                Type = "Attendance",
                Title = "Attendance recorded",
                Message = "Your pass was scanned for " + ev.Title + " (" + status + ").",
                IsRead = false,
                CreatedBy = actorId,
                CreatedTime = now,
                UpdatedTime = now
            });

            Audit("Attendance", "QR checked in", attendance.Id,
                $"{StudentFullName(reg.Student)} ({reg.Student?.StudentNumber}) checked in to '{ev.Title}' as {status} via pass scan.",
                loginId, org.OrganizationId ?? org.Name);

            return new OrganizerCheckInResultViewModel
            {
                Success = true,
                Code = status,
                AttendanceStatus = status,
                CheckInTime = now.ToString("h:mm tt", CultureInfo.InvariantCulture),
                StudentName = StudentFullName(reg.Student),
                StudentNumber = reg.Student?.StudentNumber,
                Program = StudentProgram(reg.Student),
                RegistrationStatus = RegistrationStatuses.Display(reg.Status),
                Message = status == "Late"
                    ? "Attendance recorded as Late. The student checked in after the grace period."
                    : "Attendance recorded as Present. The student is checked in."
            };
        }

        private void EnsureEventQrCode(Event ev)
        {
            if (!string.IsNullOrWhiteSpace(ev.EventQrCode))
            {
                return;
            }

            ev.EventQrCode = QrCodes.NewEventCode(ev.OrganizationId);
            ev.UpdatedTime = Clock();
            _eventRepository.UpdateEvent(ev);
        }

        public string RegenerateEventQr(int eventId, string loginId, string orgNameFromSession)
        {
            var ev = RequireOwnedEvent(eventId, loginId, orgNameFromSession);

            if (string.Equals(ev.Status, EventStatuses.Completed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ev.Status, EventStatuses.Cancelled, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Cannot regenerate the QR code for an event that is " + ev.Status + ".");
            }

            ev.EventQrCode = QrCodes.NewEventCode(ev.OrganizationId);
            ev.UpdatedBy = ResolveStaffUserId(loginId);
            ev.UpdatedTime = Clock();
            _eventRepository.UpdateEvent(ev);

            Audit("Events", "QR regenerated", ev.Id,
                $"The event QR for '{ev.Title}' was regenerated. The previous code no longer works.",
                loginId);

            return ev.EventQrCode;
        }

        private static OrganizerCheckInResultViewModel CheckInFail(string message, string code)
        {
            return new OrganizerCheckInResultViewModel { Success = false, Message = message, Code = code };
        }

        private static OrganizerCheckInResultViewModel AlreadyCheckedInResult(EventRegistration reg)
        {
            var attendance = reg.Attendance;
            var timeText = attendance != null
                ? attendance.CheckInTime.ToString("h:mm tt", CultureInfo.InvariantCulture)
                : string.Empty;
            return new OrganizerCheckInResultViewModel
            {
                Success = false,
                Code = "AlreadyCheckedIn",
                Message = "This student was already checked in"
                          + (timeText.Length > 0 ? " at " + timeText : string.Empty)
                          + (attendance != null && !string.IsNullOrWhiteSpace(attendance.Status) ? " (" + attendance.Status + ")." : "."),
                StudentName = StudentFullName(reg.Student),
                StudentNumber = reg.Student?.StudentNumber,
                Program = StudentProgram(reg.Student),
                RegistrationStatus = RegistrationStatuses.Display(reg.Status),
                AttendanceStatus = attendance?.Status,
                CheckInTime = timeText
            };
        }

        private static string StudentFullName(User user)
        {
            if (user == null)
            {
                return "Student";
            }
            return ((user.FirstName ?? string.Empty) + " " + (user.LastName ?? string.Empty)).Trim();
        }

        private static string StudentProgram(User user)
        {
            if (user == null)
            {
                return null;
            }
            return !string.IsNullOrWhiteSpace(user.AcademicProgram) ? user.AcademicProgram : user.Program;
        }

        public OrganizationProfileViewModel GetOrganizationProfile(string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                return OrganizerSampleData.OrganizationProfile;
            }

            return new OrganizationProfileViewModel
            {
                Id = org.Id,
                OrganizationId = org.OrganizationId ?? string.Empty,
                Course = org.Course ?? string.Empty,
                Name = org.Name ?? string.Empty,
                Status = org.Status ?? "Active",
                Description = org.Description ?? string.Empty,
                ContactEmail = org.ContactEmail ?? string.Empty,
                SocialLink = org.LogoUrl ?? string.Empty
            };
        }

        public void UpdateOrganizationProfile(OrganizationProfileViewModel model, string loginId, string orgNameFromSession)
        {
            if (model == null)
            {
                throw new InvalidDataException("Organization details are required.");
            }

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                throw new InvalidDataException("Organization name is required.");
            }

            if (string.IsNullOrWhiteSpace(model.Description))
            {
                throw new InvalidDataException("Mission and description are required.");
            }

            if (string.IsNullOrWhiteSpace(model.ContactEmail))
            {
                throw new InvalidDataException("Contact email is required.");
            }

            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                throw new InvalidDataException("Organization record not found.");
            }

            var cleanName = model.Name.Trim();
            var duplicate = _eventRepository.GetOrganizations()
                .Any(o => o.Id != org.Id && o.Status != "Inactive" && o.Name.ToLower() == cleanName.ToLower());

            if (duplicate)
            {
                throw new InvalidDataException($"Another organization is already using the name '{cleanName}'.");
            }

            org.Name = cleanName;
            org.Description = model.Description.Trim();
            org.ContactEmail = model.ContactEmail.Trim();
            if (!string.IsNullOrWhiteSpace(model.SocialLink))
            {
                org.LogoUrl = model.SocialLink.Trim();
            }
            org.UpdatedTime = Clock();

            _eventRepository.UpdateOrganization(org);
        }

        public OrganizerSummaryViewModel GetOrganizerSummary(string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            var orgName = org?.Name ?? orgNameFromSession ?? OrganizerSampleData.Organizer.OrganizationName;

            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var cleanId = loginId.Trim();
                var user = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == cleanId);
                if (user != null)
                {
                    var fullName = $"{user.FirstName} {user.LastName}".Trim();
                    var fInitial = !string.IsNullOrWhiteSpace(user.FirstName) ? user.FirstName[0].ToString() : "O";
                    var lInitial = !string.IsNullOrWhiteSpace(user.LastName) ? user.LastName[0].ToString() : "S";
                    return new OrganizerSummaryViewModel
                    {
                        FullName = string.IsNullOrWhiteSpace(fullName) ? user.StudentNumber : fullName,
                        Initials = (fInitial + lInitial).ToUpperInvariant(),
                        Role = user.UserId == "Admin" ? "System Administrator" : "Organization staff",
                        OrganizationName = orgName,
                        Email = user.Email ?? string.Empty,
                        Phone = string.Empty,
                        AccountStatus = user.Status ?? "Active"
                    };
                }
            }

            if (org != null)
            {
                var adminFull = $"{org.AdminFirstName} {org.AdminLastName}".Trim();
                if (string.IsNullOrWhiteSpace(adminFull))
                {
                    adminFull = org.Name;
                }
                var fInit = !string.IsNullOrWhiteSpace(org.AdminFirstName) ? org.AdminFirstName[0].ToString() : (org.Name?.Length > 0 ? org.Name[0].ToString() : "O");
                var lInit = !string.IsNullOrWhiteSpace(org.AdminLastName) ? org.AdminLastName[0].ToString() : "A";

                return new OrganizerSummaryViewModel
                {
                    FullName = adminFull,
                    Initials = (fInit + lInit).ToUpperInvariant(),
                    Role = "Organization admin",
                    OrganizationName = org.Name,
                    Email = org.ContactEmail ?? string.Empty,
                    Phone = string.Empty,
                    AccountStatus = org.Status ?? "Active"
                };
            }

            return OrganizerSampleData.Organizer;
        }

        public IList<OrganizationMemberItemViewModel> GetOrganizationMembersList(string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                return new List<OrganizationMemberItemViewModel>();
            }

            var members = _eventRepository.GetOrganizationMembers()
                .Where(m => m.OrganizationId == org.Id && m.Status == "Active")
                .ToList()
                .Where(m => m.User != null)
                .Select(m => new OrganizationMemberItemViewModel
                {
                    StudentNumber = m.User.StudentNumber,
                    FullName = $"{m.User.FirstName} {m.User.LastName}".Trim(),
                    Program = m.User.Program ?? org.Course ?? "—"
                })
                .ToList();

            if (!string.IsNullOrWhiteSpace(org.Course))
            {
                var existingIds = new HashSet<string>(members.Select(m => m.StudentNumber ?? string.Empty), StringComparer.OrdinalIgnoreCase);
                var courseUsers = _eventRepository.GetUsers()
                    .Where(u => u.Status == "Active" && u.Program == org.Course)
                    .ToList();

                foreach (var u in courseUsers)
                {
                    if (!string.IsNullOrWhiteSpace(u.StudentNumber) && !existingIds.Contains(u.StudentNumber))
                    {
                        members.Add(new OrganizationMemberItemViewModel
                        {
                            StudentNumber = u.StudentNumber,
                            FullName = $"{u.FirstName} {u.LastName}".Trim(),
                            Program = u.Program ?? org.Course
                        });
                    }
                }
            }

            return members.OrderBy(m => m.FullName).ToList();
        }

        public StudentSummaryViewModel GetStudentProfile(string studentNumber)
        {
            if (!string.IsNullOrWhiteSpace(studentNumber))
            {
                var user = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim());
                if (user != null)
                {
                    var fullName = $"{user.FirstName} {user.LastName}".Trim();
                    var initials = $"{(user.FirstName?.Length > 0 ? user.FirstName[0].ToString() : "S")}{(user.LastName?.Length > 0 ? user.LastName[0].ToString() : "T")}".ToUpperInvariant();
                    return new StudentSummaryViewModel
                    {
                        FirstName = user.FirstName,
                        FullName = fullName,
                        Initials = initials,
                        StudentNumber = user.StudentNumber,
                        Email = user.Email,
                        Program = string.IsNullOrWhiteSpace(user.Program) ? "BS Computer Science" : user.Program,
                        Role = user.UserId ?? "Student",
                        AccountStatus = user.Status ?? "Active",
                        Phone = ""
                    };
                }
            }

            return StudentSampleData.Student;
        }

        public IList<EventCardViewModel> GetStudentEvents(string search = null, string statusFilter = null, string category = null, string sort = null)
        {
            var events = _eventRepository.GetEvents()
                .Where(e => e.Status != "Draft")
                .ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                events = events.Where(e =>
                    (e.Title != null && e.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (e.Venue != null && e.Venue.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (e.Organization != null && e.Organization.Name != null && e.Organization.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                events = events.Where(e => string.Equals(e.Status, statusFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All events", StringComparison.OrdinalIgnoreCase))
            {
                events = events.Where(e => string.Equals(e.Category ?? "General", category.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (string.Equals(sort, "latest", StringComparison.OrdinalIgnoreCase))
            {
                events = events.OrderByDescending(e => e.StartTime).ToList();
            }
            else
            {
                events = events.OrderBy(e => e.StartTime).ToList();
            }

            return events.Select(MapToStudentCardViewModel).ToList();
        }

        public EventDetailViewModel GetStudentEventDetail(int eventId, string studentNumber)
        {
            Event ev = null;
            if (eventId > 0)
            {
                ev = _eventRepository.GetEventById(eventId);
            }
            if (ev == null)
            {
                ev = _eventRepository.GetEvents().Where(e => e.Status != "Draft").OrderBy(e => e.StartTime).FirstOrDefault();
            }

            if (ev == null)
            {
                return new EventDetailViewModel
                {
                    Id = 0,
                    Title = "No published events yet",
                    Organization = "Campus Organization",
                    Category = "General",
                    Status = "Closed",
                    Start = Clock().Date.AddDays(7).AddHours(9),
                    End = Clock().Date.AddDays(7).AddHours(17),
                    Venue = "TBA",
                    Description = "No events have been published yet. Please check back soon.",
                    Capacity = 0,
                    Registered = 0,
                    PlacesAvailable = 0,
                    RegistrationDeadline = "N/A",
                    RegistrationState = "None",
                    IsRegistrationOpen = false
                };
            }

            var confirmed = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            var placesLeft = Math.Max(0, ev.Capacity - confirmed);

            var regState = "None";
            if (!string.IsNullOrWhiteSpace(studentNumber))
            {
                var student = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim());
                if (student != null)
                {
                    var existingReg = ev.EventRegistrations?.FirstOrDefault(r => r.StudentId == student.Id && r.Status != "Cancelled");
                    if (existingReg != null)
                    {
                        regState = existingReg.Status == "Waitlisted" ? "Waitlisted" : "Confirmed";
                    }
                }
            }

            var isOpenStatus = ev.Status == "Published" || ev.Status == "Registration Open" || ev.Status == "Ongoing";
            var isBeforeDeadline = Clock() <= ev.RegistrationDeadline;
            var hasCapacityOrWaitlist = placesLeft > 0 || ev.AllowWaitlist;

            return new EventDetailViewModel
            {
                Id = ev.Id,
                Title = ev.Title,
                Organization = ev.Organization?.Name ?? "Student Organization",
                Category = ev.Category ?? "General",
                Status = ev.Status,
                Start = ev.StartTime,
                End = ev.EndTime,
                Venue = ev.Venue,
                PosterUrl = ev.PosterUrl,
                Description = ev.Description,
                Registered = confirmed,
                Capacity = ev.Capacity,
                PlacesAvailable = placesLeft,
                RegistrationDeadline = ev.RegistrationDeadline.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture) + " PHT",
                AllowWaitlist = ev.AllowWaitlist,
                IsRegistrationOpen = isOpenStatus && isBeforeDeadline && hasCapacityOrWaitlist,
                CancellationReason = ev.CancellationReason,
                RegistrationState = regState,
                CoverTone = placesLeft > 0 ? "mint" : "grey",
                AvailabilityText = GetAvailabilityText(ev, confirmed),
                Agenda = new List<string>
                {
                    "Bring your student ID and digital event pass for verification at check-in.",
                    $"Registration deadline: {ev.RegistrationDeadline.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture)} PHT.",
                    $"Venue: {ev.Venue}."
                }
            };
        }

        public string RegisterStudentForEvent(int eventId, string studentNumber)
        {
            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                throw new InvalidDataException("Please sign in with a Student ID to register for an event.");
            }

            var student = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim() && u.Status == "Active");
            if (student == null)
            {
                throw new InvalidDataException("Only registered student accounts can register for events.");
            }

            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
            }

            if (ev.Status == "Cancelled" || ev.Status == "Completed" || ev.Status == "Registration Closed" || ev.Status == "Draft")
            {
                throw new InvalidDataException($"Registration is not available because this event is '{ev.Status}'.");
            }

            if (Clock() > ev.RegistrationDeadline)
            {
                throw new InvalidDataException("The registration deadline for this event has already passed.");
            }

            var existing = ev.EventRegistrations?.FirstOrDefault(r => r.StudentId == student.Id);
            if (existing != null && existing.Status != "Cancelled")
            {
                throw new InvalidDataException("You are already registered for this event.");
            }

            var confirmedCount = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            string registrationStatus;

            if (confirmedCount >= ev.Capacity)
            {
                if (!ev.AllowWaitlist)
                {
                    throw new InvalidDataException($"This event has reached its maximum capacity ({ev.Capacity}) and waitlist is disabled.");
                }
                registrationStatus = "Waitlisted";
            }
            else
            {
                registrationStatus = "Registered";
            }

            if (existing != null)
            {
                existing.Status = registrationStatus;
                existing.CancelledAt = null;
                existing.CancellationReason = null;
                if (string.IsNullOrWhiteSpace(existing.IndividualQrCode))
                {
                    existing.IndividualQrCode = QrCodes.NewPassCode(ev.Id, student.Id);
                }
                existing.UpdatedBy = student.Id;
                existing.UpdatedTime = Clock();
                _eventRepository.UpdateEventRegistration(existing);

                Audit("Registrations", "Student registered", existing.Id,
                    $"{student.FirstName} {student.LastName} ({student.StudentNumber}) registered for '{ev.Title}' as {registrationStatus}.",
                    studentNumber);
                return registrationStatus;
            }

            var passQr = QrCodes.NewPassCode(ev.Id, student.Id);
            var registration = new EventRegistration
            {
                EventId = ev.Id,
                StudentId = student.Id,
                IndividualQrCode = passQr,
                Status = registrationStatus,
                CreatedBy = student.Id,
                UpdatedBy = student.Id,
                CreatedTime = Clock(),
                UpdatedTime = Clock()
            };
            _eventRepository.AddEventRegistration(registration);

            Audit("Registrations", "Student registered", registration.Id,
                $"{student.FirstName} {student.LastName} ({student.StudentNumber}) registered for '{ev.Title}' as {registrationStatus}.",
                studentNumber);

            return registrationStatus;
        }

        public void CancelStudentRegistration(int eventId, string studentNumber)
        {
            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                throw new InvalidDataException("Please sign in with a Student ID.");
            }

            var student = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim());
            if (student == null)
            {
                throw new InvalidDataException("Student account not found.");
            }

            var reg = _eventRepository.GetEventRegistrations()
                .FirstOrDefault(r => r.EventId == eventId && r.StudentId == student.Id && r.Status != "Cancelled");
            if (reg == null)
            {
                throw new InvalidDataException("Active registration not found.");
            }

            reg.Status = "Cancelled";
            reg.CancelledAt = Clock();
            reg.CancellationReason = "Cancelled by student";
            reg.UpdatedBy = student.Id;
            reg.UpdatedTime = Clock();
            _eventRepository.UpdateEventRegistration(reg);

            Audit("Registrations", "Cancelled by student", reg.Id,
                $"{student.FirstName} {student.LastName} ({student.StudentNumber}) cancelled their registration for '{reg.Event?.Title ?? "event #" + reg.EventId}'. The record was kept.",
                studentNumber);
        }

        public IList<RegistrationItemViewModel> GetStudentRegistrations(string studentNumber)
        {
            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                return new List<RegistrationItemViewModel>();
            }

            var student = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim());
            if (student == null)
            {
                return new List<RegistrationItemViewModel>();
            }

            var regs = _eventRepository.GetEventRegistrations()
                .Where(r => r.StudentId == student.Id && r.Status != "Cancelled")
                .OrderByDescending(r => r.CreatedTime)
                .ToList();

            return regs.Select(r => new RegistrationItemViewModel
            {
                EventId = r.EventId,
                Event = MapToStudentCardViewModel(r.Event),
                RegistrationStatus = r.Status == "Registered" ? "Confirmed" : r.Status,
                AttendanceStatus = r.Attendance != null ? r.Attendance.Status : "Not checked in",
                IndividualQrCode = r.IndividualQrCode
            }).ToList();
        }

        private void ValidateEventInput(OrganizerCreateEventViewModel model, int? excludeEventId)
        {
            if (model == null)
            {
                throw new InvalidDataException("Event details are required.");
            }

            var title = (model.Title ?? string.Empty).Trim();
            var description = (model.Description ?? string.Empty).Trim();
            var venue = (model.Venue ?? string.Empty).Trim();
            var category = (model.Category ?? string.Empty).Trim();

            if (title.Length == 0)
            {
                throw new InvalidDataException("Event title is required.");
            }
            if (title.Length > 200)
            {
                throw new InvalidDataException("Event title must be 200 characters or fewer.");
            }

            if (description.Length == 0)
            {
                throw new InvalidDataException("Event description is required.");
            }
            if (description.Length > 10000)
            {
                throw new InvalidDataException("Event description must be 10,000 characters or fewer.");
            }

            if (venue.Length == 0)
            {
                throw new InvalidDataException("Event venue is required.");
            }
            if (venue.Length > 200)
            {
                throw new InvalidDataException("Event venue must be 200 characters or fewer.");
            }

            if (category.Length > 50)
            {
                throw new InvalidDataException("Event category must be 50 characters or fewer.");
            }

            if (model.Capacity < 1 || model.Capacity > 100000)
            {
                throw new InvalidDataException("Event capacity must be between 1 and 100,000.");
            }

            if (model.EndTime <= model.StartTime)
            {
                throw new InvalidDataException("End date and time must be after the start date and time.");
            }

            if (model.RegistrationDeadline > model.StartTime)
            {
                throw new InvalidDataException("Registration deadline must be on or before the event start date and time.");
            }

            if (!string.IsNullOrWhiteSpace(model.SubmitAction) &&
                !string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(model.SubmitAction, "Publish", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(model.SubmitAction, "Update", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Choose Save changes, Save as draft or Publish.");
            }

            var venueClean = venue.ToLowerInvariant();
            var overlapping = _eventRepository.GetEvents()
                .Where(e => e.Status != "Cancelled" &&
                            !string.IsNullOrWhiteSpace(e.Venue) &&
                            (excludeEventId == null || e.Id != excludeEventId.Value) &&
                            e.Venue.ToLower() == venueClean &&
                            e.StartTime < model.EndTime &&
                            e.EndTime > model.StartTime)
                .FirstOrDefault();

            if (overlapping != null)
            {
                throw new InvalidDataException($"Venue '{venue}' is already booked for '{overlapping.Title}' during that time slot.");
            }
        }

        private static string RequireReason(string reason, string message)
        {
            var text = (reason ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                throw new InvalidDataException(message);
            }
            if (text.Length > 1000)
            {
                throw new InvalidDataException("Reason must be 1,000 characters or fewer.");
            }
            return text;
        }

        private static string NormalizeOptional(string value, int maxLength, string fieldName)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return null;
            }
            if (text.Length > maxLength)
            {
                throw new InvalidDataException($"{fieldName} must be {maxLength:N0} characters or fewer.");
            }
            return text;
        }

        private static string NormalizeAttendanceStatus(string status)
        {
            var clean = (status ?? string.Empty).Trim();
            if (string.Equals(clean, "Present", StringComparison.OrdinalIgnoreCase)) return "Present";
            if (string.Equals(clean, "Late", StringComparison.OrdinalIgnoreCase)) return "Late";
            if (string.Equals(clean, "Absent", StringComparison.OrdinalIgnoreCase)) return "Absent";
            if (string.Equals(clean, "Excused", StringComparison.OrdinalIgnoreCase)) return "Excused";
            return null;
        }

        private static string NormalizeAttendanceStatusOrNone(string status)
        {
            return NormalizeAttendanceStatus(status) ?? "None";
        }

        private static bool IsStatusTransitionAllowed(string from, string to)
        {
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var current = (from ?? string.Empty).Trim();
            var next = (to ?? string.Empty).Trim();

            if (string.Equals(current, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(next, "Published", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Registration Open", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Cancelled", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(current, "Published", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(next, "Registration Open", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Registration Closed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Ongoing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Cancelled", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(current, "Registration Open", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(next, "Registration Closed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Ongoing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Cancelled", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(current, "Registration Closed", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(next, "Ongoing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Cancelled", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(current, "Ongoing", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(next, "Completed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next, "Cancelled", StringComparison.OrdinalIgnoreCase);
            }

            // Completed and Cancelled are terminal states.
            return false;
        }

        /// <summary>
        /// Resolves the signed-in organizer's organization. There is deliberately no fallback:
        /// an account that cannot be matched to an active organization gets no organizer access.
        /// </summary>
        private Organization ResolveOrganization(string loginId, string orgNameFromSession)
        {
            if (string.IsNullOrWhiteSpace(loginId))
            {
                return null;
            }

            var orgs = _eventRepository.GetOrganizations()
                .Where(o => o.Status == StatusActive)
                .ToList();
            if (orgs.Count == 0)
            {
                return null;
            }

            var cleanId = loginId.Trim();

            // 1. Organization account (for example ORG-BSCS-1004).
            var byOrgId = orgs.FirstOrDefault(o =>
                o.OrganizationId != null &&
                string.Equals(o.OrganizationId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase));
            if (byOrgId != null)
            {
                return byOrgId;
            }

            // 2. Student staff account: only an active staff membership grants organizer access.
            var staffUser = _eventRepository.GetUsers()
                .FirstOrDefault(u => u.StudentNumber == cleanId && u.Status == StatusActive);
            if (staffUser == null)
            {
                return null;
            }

            var staffMembership = _eventRepository.GetOrganizationMembers()
                .Where(m => m.UserId == staffUser.Id && m.Status == StatusActive)
                .ToList()
                .FirstOrDefault(m => StaffRoleCatalog.IsStaffRole(m.MemberRole));

            return staffMembership == null
                ? null
                : orgs.FirstOrDefault(o => o.Id == staffMembership.OrganizationId);
        }

        private Organization RequireOrganization(string loginId, string orgNameFromSession)
        {
            return ResolveOrganization(loginId, orgNameFromSession)
                ?? throw new UnauthorizedAccessException("No active organization is linked to your account.");
        }

        private Event RequireOwnedEvent(int eventId, string loginId, string orgNameFromSession)
        {
            if (eventId <= 0)
            {
                throw new InvalidDataException("Please select a valid event.");
            }

            var org = RequireOrganization(loginId, orgNameFromSession);
            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
            }
            if (ev.OrganizationId != org.Id)
            {
                throw new UnauthorizedAccessException("You do not have access to that event.");
            }

            return ev;
        }

        private EventRegistration RequireOwnedRegistration(int registrationId, string loginId, string orgNameFromSession, out Event ev)
        {
            if (registrationId <= 0)
            {
                throw new InvalidDataException("Invalid registration record selected.");
            }

            var org = RequireOrganization(loginId, orgNameFromSession);
            var reg = _eventRepository.GetEventRegistrations().FirstOrDefault(r => r.Id == registrationId);
            if (reg == null)
            {
                throw new InvalidDataException("Participant registration record not found.");
            }

            ev = reg.Event ?? _eventRepository.GetEventById(reg.EventId);
            if (ev == null)
            {
                throw new InvalidDataException("The event for this registration no longer exists.");
            }
            if (ev.OrganizationId != org.Id)
            {
                throw new UnauthorizedAccessException("You do not have access to that participant record.");
            }

            return reg;
        }

        private void Audit(string module, string action, int recordId, string details, string loginId, string actorLabel = null)
        {
            _audit?.RecordForLogin(module, action, recordId, details, loginId, actorLabel);
        }

        private int? ResolveStaffUserId(string loginId)
        {
            if (string.IsNullOrWhiteSpace(loginId))
            {
                return null;
            }
            var user = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == loginId.Trim());
            return user?.Id;
        }

        private EventRegistrationSummaryViewModel BuildRegistrationSummary(Event ev)
        {
            var registrations = ev.EventRegistrations ?? new List<EventRegistration>();
            var confirmed = registrations.Count(r => RegistrationStatuses.IsConfirmed(r.Status));
            var waitlisted = registrations.Count(r => string.Equals(r.Status, RegistrationStatuses.Waitlisted, StringComparison.OrdinalIgnoreCase));
            var cancelled = registrations.Count(r => string.Equals(r.Status, RegistrationStatuses.Cancelled, StringComparison.OrdinalIgnoreCase));
            var availability = EventRules.GetAvailability(ev.Status, ev.StartTime, ev.EndTime, ev.RegistrationDeadline, Clock());

            return new EventRegistrationSummaryViewModel
            {
                ConfirmedCount = confirmed,
                WaitlistedCount = waitlisted,
                CancelledCount = cancelled,
                Capacity = ev.Capacity,
                RemainingSeats = Math.Max(0, ev.Capacity - confirmed),
                CapacityUtilizationPercent = ev.Capacity > 0
                    ? Math.Min(100, (int)Math.Round((double)confirmed / ev.Capacity * 100))
                    : 0,
                RegistrationDeadlineText = ev.RegistrationDeadline.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture) + " PHT",
                IsRegistrationOpen = availability.CanRegister,
                WaitlistEnabled = ev.AllowWaitlist
            };
        }

        private EventAttendanceSummaryViewModel BuildAttendanceSummary(Event ev)
        {
            var confirmedRegistrations = (ev.EventRegistrations ?? new List<EventRegistration>())
                .Where(r => RegistrationStatuses.IsConfirmed(r.Status))
                .ToList();
            var confirmedIds = new HashSet<int>(confirmedRegistrations.Select(r => r.Id));
            var attendances = (ev.Attendances ?? new List<Attendance>())
                .Where(a => confirmedIds.Contains(a.RegistrationId))
                .ToList();

            var present = attendances.Count(a => string.Equals(a.Status, "Present", StringComparison.OrdinalIgnoreCase));
            var late = attendances.Count(a => string.Equals(a.Status, "Late", StringComparison.OrdinalIgnoreCase));
            var excused = attendances.Count(a => string.Equals(a.Status, "Excused", StringComparison.OrdinalIgnoreCase));
            var absentRecorded = attendances.Count(a => string.Equals(a.Status, "Absent", StringComparison.OrdinalIgnoreCase));

            var effective = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, Clock());
            var finalized = effective == EventStatuses.Completed;
            var accountedFor = present + late + excused + absentRecorded;
            var unaccounted = Math.Max(0, confirmedRegistrations.Count - accountedFor);

            return new EventAttendanceSummaryViewModel
            {
                ExpectedCount = confirmedRegistrations.Count,
                PresentCount = present,
                LateCount = late,
                ExcusedCount = excused,
                AbsentCount = absentRecorded + (finalized ? unaccounted : 0),
                NotCheckedInCount = finalized ? 0 : unaccounted,
                CheckInRatePercent = confirmedRegistrations.Count > 0
                    ? (int)Math.Round((double)(present + late) / confirmedRegistrations.Count * 100)
                    : 0,
                IsFinalized = finalized
            };
        }

        private IList<EventManagementShortcutViewModel> BuildEventShortcuts(Event ev)
        {
            var effective = EventRules.EffectiveStatus(ev.Status, ev.StartTime, ev.EndTime, Clock());
            var canScan = effective == EventStatuses.Ongoing;

            string scanReason = null;
            if (!canScan)
            {
                if (effective == EventStatuses.Cancelled)
                {
                    scanReason = "This event has been cancelled.";
                }
                else if (effective == EventStatuses.Completed)
                {
                    scanReason = "This event has ended, so check-in is closed.";
                }
                else if (effective == EventStatuses.Draft)
                {
                    scanReason = "This event is still a draft. Publish it before opening check-in.";
                }
                else
                {
                    scanReason = "Check-in opens when the event starts at "
                                 + ev.StartTime.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".";
                }
            }

            var canWalkIn = effective != EventStatuses.Draft
                            && effective != EventStatuses.Completed
                            && effective != EventStatuses.Cancelled;
            var canDisplayQr = effective != EventStatuses.Completed && effective != EventStatuses.Cancelled;
            var canEdit = effective != EventStatuses.Completed && effective != EventStatuses.Cancelled;

            return new List<EventManagementShortcutViewModel>
            {
                new EventManagementShortcutViewModel
                {
                    Label = "Scan student pass",
                    Description = "Check in attendees by scanning their individual pass.",
                    Icon = "qr",
                    Action = "ScanPass",
                    EventId = ev.Id,
                    IsEnabled = canScan,
                    IsPrimary = true,
                    DisabledReason = scanReason
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Participant management",
                    Description = "Search, filter, and update attendee records.",
                    Icon = "attendance",
                    Action = "Participants",
                    EventId = ev.Id
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Register walk-in",
                    Description = "Add a student to the event on the spot.",
                    Icon = "user-plus",
                    Action = "RegisterWalkIn",
                    EventId = ev.Id,
                    IsEnabled = canWalkIn,
                    DisabledReason = canWalkIn ? null : "Walk-in registration is unavailable for this event status."
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Display event QR",
                    Description = "Project the QR students scan to check themselves in.",
                    Icon = "qr-frame",
                    Action = "EventQr",
                    EventId = ev.Id,
                    IsEnabled = canDisplayQr,
                    DisabledReason = canDisplayQr ? null : "This event has ended or was cancelled."
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Event reports",
                    Description = "Review and export registration and attendance records.",
                    Icon = "document",
                    Action = "Reports",
                    EventId = ev.Id
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Manage event",
                    Description = "Update event details, status, and cancellation.",
                    Icon = "gear",
                    Action = "ManageEvent",
                    EventId = ev.Id
                },
                new EventManagementShortcutViewModel
                {
                    Label = "Edit event details",
                    Description = "Change the schedule, venue, capacity, or poster.",
                    Icon = "edit",
                    Action = "EditEvent",
                    EventId = ev.Id,
                    IsEnabled = canEdit,
                    DisabledReason = canEdit ? null : "Completed or cancelled events cannot be edited."
                }
            };
        }

        private static OrganizerEventViewModel MapToOrganizerEventViewModel(Event ev)
        {
            var activeRegs = ev.EventRegistrations?.Where(r => r.Status == "Registered").ToList() ?? new List<EventRegistration>();
            var activeRegIds = new HashSet<int>(activeRegs.Select(r => r.Id));
            var activeAttendances = ev.Attendances?.Where(a => activeRegIds.Contains(a.RegistrationId)).ToList() ?? new List<Attendance>();

            var confirmed = activeRegs.Count;
            var waitlisted = ev.EventRegistrations?.Count(r => r.Status == "Waitlisted") ?? 0;
            var present = activeAttendances.Count(a => a.Status == "Present");
            var late = activeAttendances.Count(a => a.Status == "Late");
            var excused = activeAttendances.Count(a => a.Status == "Excused");
            var checkedIn = present + late;
            var available = Math.Max(0, ev.Capacity - confirmed);
            var notCheckedIn = Math.Max(0, confirmed - checkedIn - excused);

            return new OrganizerEventViewModel
            {
                Id = ev.Id,
                Title = ev.Title,
                Organization = ev.Organization?.Name ?? "Student Organization",
                Category = ev.Category ?? "General",
                Status = ev.Status,
                Start = ev.StartTime,
                End = ev.EndTime,
                Venue = ev.Venue,
                Description = ev.Description,
                PosterUrl = ev.PosterUrl,
                EventQrCode = ev.EventQrCode,
                CancellationReason = ev.CancellationReason,
                RegistrationDeadline = ev.RegistrationDeadline.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture) + " PHT",
                RegistrationDeadlineDate = ev.RegistrationDeadline,
                AllowWaitlist = ev.AllowWaitlist,
                WaitlistState = ev.AllowWaitlist ? "Enabled" : "Disabled",
                TotalRegistrations = confirmed,
                CheckedIn = checkedIn,
                AvailableCapacity = available,
                Capacity = ev.Capacity,
                NotCheckedIn = notCheckedIn,
                PresentCount = present,
                LateCount = late,
                ExcusedCount = excused,
                WaitlistedCount = waitlisted,
                ReportState = ev.Status == "Completed"
                    ? "Completed; final attendance recorded"
                    : (ev.Status == "Cancelled"
                        ? $"Cancelled: {ev.CancellationReason}"
                        : "In progress; absentees are determined after completion")
            };
        }

        private static EventCardViewModel MapToStudentCardViewModel(Event ev)
        {
            if (ev == null)
            {
                return new EventCardViewModel();
            }

            var confirmed = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            var placesLeft = Math.Max(0, ev.Capacity - confirmed);

            return new EventCardViewModel
            {
                Id = ev.Id,
                Title = ev.Title,
                Organization = ev.Organization?.Name ?? "Student Organization",
                Category = ev.Category ?? "General",
                Status = ev.Status,
                Start = ev.StartTime,
                End = ev.EndTime,
                Venue = ev.Venue,
                PosterUrl = ev.PosterUrl,
                AvailabilityText = GetAvailabilityText(ev, confirmed),
                CoverTone = placesLeft > 0 && ev.Status != "Cancelled" && ev.Status != "Completed" ? "mint" : "grey",
                CoverTitleLines = new[] { ev.Title }
            };
        }

        private static string GetAvailabilityText(Event ev, int confirmed)
        {
            if (ev.Status == "Cancelled")
            {
                return "Event cancelled";
            }
            if (ev.Status == "Completed")
            {
                return "Event completed";
            }
            if (ev.Status == "Registration Closed")
            {
                return "Registration closed";
            }
            var placesLeft = Math.Max(0, ev.Capacity - confirmed);
            if (placesLeft == 0)
            {
                return ev.AllowWaitlist ? "Full · Waitlist open" : "Full · Capacity reached";
            }
            return $"{placesLeft} of {ev.Capacity} places left";
        }
    }
}
