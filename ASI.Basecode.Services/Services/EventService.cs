using ASI.Basecode.Data.Interfaces;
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

        public EventService(IEventRepository eventRepository)
        {
            _eventRepository = eventRepository;
        }

        public IList<OrganizerEventViewModel> GetOrganizerEvents(string loginId, string orgNameFromSession, string search = null, string statusFilter = null)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            var query = _eventRepository.GetEvents().AsQueryable();

            if (org != null)
            {
                query = query.Where(e => e.OrganizationId == org.Id);
            }

            var events = query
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
            if (eventId.HasValue && eventId.Value > 0)
            {
                var specific = _eventRepository.GetEventById(eventId.Value);
                if (specific != null)
                {
                    return MapToOrganizerEventViewModel(specific);
                }
            }

            var orgEvents = GetOrganizerEvents(loginId, orgNameFromSession);
            if (orgEvents.Count > 0)
            {
                return orgEvents.First();
            }

            var org = ResolveOrganization(loginId, orgNameFromSession);
            return new OrganizerEventViewModel
            {
                Id = 0,
                Title = "No events created yet",
                Organization = org?.Name ?? orgNameFromSession ?? "Organization workspace",
                Category = "General",
                Status = "Draft",
                Start = DateTime.Now.Date.AddDays(7).AddHours(9),
                End = DateTime.Now.Date.AddDays(7).AddHours(17),
                Venue = "No venue set",
                Description = "Click '+ Create event' to create and publish your organization's first campus event.",
                RegistrationDeadline = "N/A",
                RegistrationDeadlineDate = DateTime.Now.Date.AddDays(6),
                WaitlistState = "Disabled",
                Capacity = 0,
                AvailableCapacity = 0,
                TotalRegistrations = 0,
                CheckedIn = 0,
                NotCheckedIn = 0,
                ReportState = "No event records yet"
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
                    Method = a.AttendanceMethod == "Individual_QR" || a.AttendanceMethod == "Event_QR" ? "QR" : "Manual",
                    Status = a.Status ?? "Present",
                    CheckInTime = a.CheckInTime.ToString("h:mm tt", CultureInfo.InvariantCulture)
                };
            }).ToList();
        }

        public int CreateEvent(OrganizerCreateEventViewModel model, string posterUrl, string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganization(loginId, orgNameFromSession);
            if (org == null)
            {
                throw new InvalidDataException("No active organization found. Please register or sign in with an organization account first.");
            }

            ValidateEventInput(model, null);

            var isDraft = string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase);
            var status = isDraft ? "Draft" : "Registration Open";

            int? createdByUserId = ResolveStaffUserId(loginId);

            var qrCode = $"EVT-{org.Id}-{Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant()}";

            var ev = new Event
            {
                OrganizationId = org.Id,
                Title = model.Title.Trim(),
                Description = model.Description.Trim(),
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
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            };

            _eventRepository.AddEvent(ev);
            return ev.Id;
        }

        public OrganizerCreateEventViewModel GetEventForEdit(int eventId)
        {
            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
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

        public void UpdateEvent(OrganizerCreateEventViewModel model, string newPosterUrl, string loginId)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidDataException("Event ID is required to edit an event.");
            }

            var ev = _eventRepository.GetEventById(model.Id.Value);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
            }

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

            ev.Title = model.Title.Trim();
            ev.Description = model.Description.Trim();
            ev.Category = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim();
            ev.Venue = model.Venue.Trim();
            ev.StartTime = model.StartTime;
            ev.EndTime = model.EndTime;
            ev.RegistrationDeadline = model.RegistrationDeadline;
            ev.Capacity = model.Capacity;
            ev.AllowWaitlist = model.AllowWaitlist;

            if (!string.IsNullOrWhiteSpace(newPosterUrl))
            {
                ev.PosterUrl = newPosterUrl;
            }

            if (string.Equals(model.SubmitAction, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                ev.Status = "Draft";
            }
            else if (string.Equals(model.SubmitAction, "Publish", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(ev.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                ev.Status = "Registration Open";
            }

            ev.UpdatedBy = ResolveStaffUserId(loginId);
            ev.UpdatedTime = DateTime.Now;

            _eventRepository.UpdateEvent(ev);
        }

        public void UpdateEventStatus(int eventId, string newStatus, string cancellationReason = null)
        {
            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
            }

            if (string.IsNullOrWhiteSpace(newStatus) || !ValidStatuses.Contains(newStatus.Trim()))
            {
                throw new InvalidDataException("Invalid event status selected.");
            }

            var cleanStatus = ValidStatuses.First(s => string.Equals(s, newStatus.Trim(), StringComparison.OrdinalIgnoreCase));

            if (cleanStatus == "Cancelled")
            {
                if (string.IsNullOrWhiteSpace(cancellationReason))
                {
                    throw new InvalidDataException("A cancellation reason is required when cancelling an event.");
                }
                ev.CancellationReason = cancellationReason.Trim();
            }

            ev.Status = cleanStatus;
            ev.UpdatedTime = DateTime.Now;
            _eventRepository.UpdateEvent(ev);
        }

        public void CancelEvent(int eventId, string cancellationReason)
        {
            if (string.IsNullOrWhiteSpace(cancellationReason))
            {
                throw new InvalidDataException("Please provide a reason for cancelling this event.");
            }

            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Event not found.");
            }

            if (string.Equals(ev.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Completed events cannot be cancelled.");
            }

            ev.Status = "Cancelled";
            ev.CancellationReason = cancellationReason.Trim();
            ev.UpdatedTime = DateTime.Now;
            _eventRepository.UpdateEvent(ev);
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
                Program = string.IsNullOrWhiteSpace(u.Program) ? "Student" : u.Program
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

        public void RegisterWalkInStudent(int eventId, string studentNumber)
        {
            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                throw new InvalidDataException("Student ID is required.");
            }

            var student = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == studentNumber.Trim() && u.Status == "Active");
            if (student == null)
            {
                throw new InvalidDataException($"Student '{studentNumber}' was not found.");
            }

            var ev = _eventRepository.GetEventById(eventId);
            if (ev == null)
            {
                throw new InvalidDataException("Please select a valid event first.");
            }

            if (ev.Status == "Cancelled" || ev.Status == "Completed" || ev.Status == "Draft")
            {
                throw new InvalidDataException($"Walk-in registration is not available when event status is '{ev.Status}'.");
            }

            var confirmedCount = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            if (confirmedCount >= ev.Capacity)
            {
                throw new InvalidDataException($"Cannot register walk-in: event capacity ({ev.Capacity}) has been reached.");
            }

            var existing = ev.EventRegistrations?.FirstOrDefault(r => r.StudentId == student.Id);
            if (existing != null && existing.Status == "Registered")
            {
                throw new InvalidDataException($"Student {student.FirstName} {student.LastName} is already registered for this event.");
            }

            if (existing != null)
            {
                existing.Status = "Registered";
                existing.UpdatedTime = DateTime.Now;
                _eventRepository.UpdateEventRegistration(existing);
                return;
            }

            var passQr = $"PASS-{ev.Id}-{student.Id}-{Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant()}";
            _eventRepository.AddEventRegistration(new EventRegistration
            {
                EventId = ev.Id,
                StudentId = student.Id,
                IndividualQrCode = passQr,
                Status = "Registered",
                CreatedBy = student.Id,
                UpdatedBy = student.Id,
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            });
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
                    Start = DateTime.Now.Date.AddDays(7).AddHours(9),
                    End = DateTime.Now.Date.AddDays(7).AddHours(17),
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
            var isBeforeDeadline = DateTime.Now <= ev.RegistrationDeadline;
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

            if (DateTime.Now > ev.RegistrationDeadline)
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
                existing.UpdatedTime = DateTime.Now;
                _eventRepository.UpdateEventRegistration(existing);
                return registrationStatus;
            }

            var passQr = $"PASS-{ev.Id}-{student.Id}-{Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant()}";

            _eventRepository.AddEventRegistration(new EventRegistration
            {
                EventId = ev.Id,
                StudentId = student.Id,
                IndividualQrCode = passQr,
                Status = registrationStatus,
                CreatedBy = student.Id,
                UpdatedBy = student.Id,
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            });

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
            reg.UpdatedTime = DateTime.Now;
            _eventRepository.UpdateEventRegistration(reg);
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

            if (string.IsNullOrWhiteSpace(model.Title))
            {
                throw new InvalidDataException("Event title is required.");
            }

            if (string.IsNullOrWhiteSpace(model.Description))
            {
                throw new InvalidDataException("Event description is required.");
            }

            if (string.IsNullOrWhiteSpace(model.Venue))
            {
                throw new InvalidDataException("Event venue is required.");
            }

            if (model.Capacity <= 0)
            {
                throw new InvalidDataException("Event capacity must be greater than 0.");
            }

            if (model.EndTime <= model.StartTime)
            {
                throw new InvalidDataException("End date and time must be after the start date and time.");
            }

            if (model.RegistrationDeadline > model.StartTime)
            {
                throw new InvalidDataException("Registration deadline must be on or before the event start date and time.");
            }

            var venueClean = model.Venue.Trim().ToLowerInvariant();
            var overlapping = _eventRepository.GetEvents()
                .Where(e => e.Status != "Cancelled" &&
                            (excludeEventId == null || e.Id != excludeEventId.Value) &&
                            e.Venue.ToLower() == venueClean &&
                            e.StartTime < model.EndTime &&
                            e.EndTime > model.StartTime)
                .FirstOrDefault();

            if (overlapping != null)
            {
                throw new InvalidDataException($"Venue '{model.Venue}' is already booked for '{overlapping.Title}' during that time slot.");
            }
        }

        private Organization ResolveOrganization(string loginId, string orgNameFromSession)
        {
            var orgs = _eventRepository.GetOrganizations().Where(o => o.Status == "Active").ToList();
            if (orgs.Count == 0)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var cleanId = loginId.Trim();
                var byOrgId = orgs.FirstOrDefault(o =>
                    o.OrganizationId != null &&
                    string.Equals(o.OrganizationId, cleanId, StringComparison.OrdinalIgnoreCase));
                if (byOrgId != null)
                {
                    return byOrgId;
                }

                var staffUser = _eventRepository.GetUsers().FirstOrDefault(u => u.StudentNumber == cleanId);
                if (staffUser != null)
                {
                    var membership = _eventRepository.GetOrganizationMembers()
                        .FirstOrDefault(m => m.UserId == staffUser.Id && m.Status == "Active");
                    if (membership != null)
                    {
                        var memberOrg = orgs.FirstOrDefault(o => o.Id == membership.OrganizationId);
                        if (memberOrg != null)
                        {
                            return memberOrg;
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(staffUser.Program))
                    {
                        var courseOrg = orgs.FirstOrDefault(o => string.Equals(o.Course, staffUser.Program, StringComparison.OrdinalIgnoreCase));
                        if (courseOrg != null)
                        {
                            return courseOrg;
                        }
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(orgNameFromSession))
            {
                var byName = orgs.FirstOrDefault(o => string.Equals(o.Name, orgNameFromSession.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byName != null)
                {
                    return byName;
                }
            }

            return orgs.FirstOrDefault(o => !string.IsNullOrWhiteSpace(o.OrganizationId)) ?? orgs.First();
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

        private static OrganizerEventViewModel MapToOrganizerEventViewModel(Event ev)
        {
            var confirmed = ev.EventRegistrations?.Count(r => r.Status == "Registered") ?? 0;
            var waitlisted = ev.EventRegistrations?.Count(r => r.Status == "Waitlisted") ?? 0;
            var present = ev.Attendances?.Count(a => a.Status == "Present") ?? 0;
            var late = ev.Attendances?.Count(a => a.Status == "Late") ?? 0;
            var excused = ev.Attendances?.Count(a => a.Status == "Excused") ?? 0;
            var checkedIn = present + late;
            var available = Math.Max(0, ev.Capacity - confirmed);
            var notCheckedIn = Math.Max(0, confirmed - checkedIn);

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
