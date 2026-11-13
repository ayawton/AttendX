using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels.Admin;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace ASI.Basecode.Services.Services
{
    /// <summary>
    /// System Administration rules: manage users and organizations, keep an audit trail in dbo.activity_logs.
    /// Nothing is ever deleted: deactivating or rejecting an account only updates its status.
    /// </summary>
    public class AdminService : IAdminService
    {
        private const string RoleStudent = "Student";
        private const string RoleStaff = "Staff";
        private const string RoleAdmin = "Admin";

        private static readonly string[] AssignableRoles = { RoleStudent, RoleStaff, RoleAdmin };
        private static readonly Regex LoginIdPattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._-]{2,49}$", RegexOptions.Compiled);

        private static readonly string[] KnownLogModules =
        {
            "Users", "Organizations", "Events", "Registrations", "Attendance", "Staff", "Members", "Security"
        };

        private readonly IAdminRepository _repo;
        private readonly IActivityLogRepository _activityLogs;
        private readonly IAuditService _audit;
        private readonly IPasswordResetService _passwordReset;

        public AdminService(IAdminRepository repo, IActivityLogRepository activityLogs, IAuditService audit,
            IPasswordResetService passwordReset = null)
        {
            _repo = repo;
            _activityLogs = activityLogs;
            _audit = audit;
            _passwordReset = passwordReset;
        }

        // ================================================================ Dashboard

        public AdminDashboardViewModel GetDashboard()
        {
            var now = DateTime.Now;
            var roles = _repo.GetUsers().Select(u => u.UserId).ToList();

            var registrations = _repo.GetEventRegistrations()
                .Count(r => r.Status == "Registered" || r.Status == "Confirmed");
            var attendances = _repo.GetAttendances().Count();

            var orgStatuses = _repo.GetOrganizations().Select(o => o.Status).ToList();

            var model = new AdminDashboardViewModel
            {
                Students = roles.Count(r => r == RoleStudent),
                StaffAndAdmins = roles.Count(r => r != RoleStudent),
                ActiveOrganizations = orgStatuses.Count(s => string.Equals(s, "Active", StringComparison.OrdinalIgnoreCase)),
                PendingOrganizations = orgStatuses.Count(s => string.Equals(s, "Pending", StringComparison.OrdinalIgnoreCase)),
                InactiveOrganizations = orgStatuses.Count(s => !string.Equals(s, "Active", StringComparison.OrdinalIgnoreCase) && !string.Equals(s, "Pending", StringComparison.OrdinalIgnoreCase)),
                Events = _repo.GetEvents().Count(),
                UpcomingOrOngoingEvents = _repo.GetEvents().Count(e =>
                    e.EndTime >= now && e.Status != "Cancelled" && e.Status != "Draft" && e.Status != "Completed"),
                Attendances = attendances,
                CheckInRate = registrations > 0 ? Math.Min(100.0, Math.Round(attendances * 100.0 / registrations, 1)) : 0
            };

            model.RecentActivity = GetLogsPage(null, null, null, null).Items.Take(6).ToList();
            return model;
        }

        // ================================================================ Events
        private static readonly string[] UsualCategories = { "Tech", "Academic", "Leadership", "Cultural", "Sports" };

        public AdminEventsPageViewModel GetEventsPage(string query, string status, string category, string sort)
        {
            var now = DateTime.Now;
            var all = _repo.GetEvents().ToList();

            var cards = all.Select(e =>
            {
                var registered = e.EventRegistrations == null
                    ? 0
                    : e.EventRegistrations.Count(r => RegistrationStatuses.IsConfirmed(r.Status));
                var window = new ASI.Basecode.Services.ServiceModels.Student.EventCardViewModel { Start = e.StartTime, End = e.EndTime };
                return new AdminEventCardViewModel
                {
                    Id = e.Id,
                    Title = e.Title,
                    Organization = e.Organization != null && !string.IsNullOrWhiteSpace(e.Organization.Name) ? e.Organization.Name : "Student Organization",
                    Category = string.IsNullOrWhiteSpace(e.Category) ? "General" : e.Category,
                    Status = EventRules.EffectiveStatus(e.Status, e.StartTime, e.EndTime, now),
                    Start = e.StartTime,
                    End = e.EndTime,
                    Venue = e.Venue,
                    Schedule = window.Schedule,
                    Registered = registered,
                    Capacity = e.Capacity,
                    AvailabilityText = EventRules.AvailabilityText(e.Capacity, registered),
                    CoverTone = EventRules.CoverTone(e.Id),
                    CoverTitleLines = EventRules.CoverLines(e.Title)
                };
            }).ToList();

            var model = new AdminEventsPageViewModel
            {
                Query = (query ?? "").Trim(),
                Status = (status ?? "").Trim(),
                Category = (category ?? "").Trim(),
                Sort = string.IsNullOrWhiteSpace(sort) ? "soonest" : sort.Trim().ToLowerInvariant()
            };

            // Numbers at the top are for all events, whatever the filters are.
            model.TotalEvents = cards.Count;
            model.OrganizationCount = all.Select(e => e.OrganizationId).Distinct().Count();
            model.OngoingNow = cards.Count(c => c.Status == EventStatuses.Ongoing);
            var sized = cards.Where(c => c.Capacity > 0).ToList();
            model.AvgCapacityBooked = sized.Count > 0
                ? Math.Round(sized.Average(c => Math.Min(100.0, c.Registered * 100.0 / c.Capacity)), 1)
                : 0;
            var confirmed = _repo.GetEventRegistrations().Count(r => r.Status == "Registered" || r.Status == "Confirmed");
            var checkedIn = _repo.GetAttendances().Count();
            model.CheckInRate = confirmed > 0 ? Math.Min(100.0, Math.Round(checkedIn * 100.0 / confirmed, 1)) : 0;

            model.Categories = UsualCategories
                .Concat(cards.Select(c => c.Category))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select((c, i) => new { c, i })
                .OrderBy(x => x.i < UsualCategories.Length ? 0 : 1)
                .ThenBy(x => x.i < UsualCategories.Length ? x.i : 0)
                .ThenBy(x => x.c, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.c)
                .ToList();

            IEnumerable<AdminEventCardViewModel> result = cards;
            if (model.Query.Length > 0)
            {
                result = result.Where(c => Contains(c.Title, model.Query) || Contains(c.Venue, model.Query)
                    || Contains(c.Organization, model.Query) || Contains(c.Category, model.Query));
            }
            if (model.Status.Length > 0)
            {
                result = result.Where(c => string.Equals(c.Status, model.Status, StringComparison.OrdinalIgnoreCase));
            }
            if (model.Category.Length > 0)
            {
                result = result.Where(c => string.Equals(c.Category, model.Category, StringComparison.OrdinalIgnoreCase));
            }

            switch (model.Sort)
            {
                case "capacity":
                    result = result.OrderByDescending(c => c.Capacity).ThenBy(c => c.Start);
                    break;
                case "registrations":
                    result = result.OrderByDescending(c => c.Registered).ThenBy(c => c.Start);
                    break;
                default:
                    model.Sort = "soonest";
                    result = result.OrderBy(c => c.Start);
                    break;
            }

            model.Events = result.ToList();
            return model;
        }

        // ================================================================ Users

        public AdminUsersPageViewModel GetUsersPage(string query, string role, string status, int currentAdminId)
        {
            var memberships = _repo.GetOrganizationMembers()
                .Where(m => m.Status == "Active")
                .ToList();
            var allUsers = _repo.GetUsers().ToList();

            IEnumerable<User> filtered = allUsers;

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim();
                filtered = filtered.Where(u =>
                    Contains($"{u.FirstName} {u.LastName}", q) ||
                    Contains(u.StudentNumber, q) ||
                    Contains(u.Email, q));
            }

            if (!string.IsNullOrWhiteSpace(role))
            {
                switch (role.Trim().ToLowerInvariant())
                {
                    case "student":
                        filtered = filtered.Where(u => u.UserId == RoleStudent);
                        break;
                    case "staff":
                        filtered = filtered.Where(u => u.UserId == RoleStaff || u.UserId == "Officer" || u.UserId == "Organizer");
                        break;
                    case "admin":
                        filtered = filtered.Where(u => u.UserId == RoleAdmin);
                        break;
                }
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var wantActive = string.Equals(status.Trim(), "active", StringComparison.OrdinalIgnoreCase);
                filtered = filtered.Where(u => IsActive(u.Status) == wantActive);
            }

            var rows = filtered
                .OrderBy(u => RoleOrder(u.UserId))
                .ThenBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .Select(u =>
                {
                    var membership = memberships.FirstOrDefault(m => m.UserId == u.Id);
                    return new AdminUserRowViewModel
                    {
                        Id = u.Id,
                        FirstName = u.FirstName,
                        LastName = u.LastName,
                        FullName = $"{u.FirstName} {u.LastName}".Trim(),
                        Initials = Initials(u.FirstName, u.LastName),
                        LoginId = u.StudentNumber,
                        Email = u.Email,
                        Program = u.Program,
                        Role = u.UserId,
                        RoleLabel = RoleLabel(u.UserId),
                        Status = NormalizeAccountStatus(u.Status),
                        IsActive = IsActive(u.Status),
                        JoinedDate = u.CreatedTime,
                        OrganizationId = membership?.OrganizationId,
                        OrganizationName = membership?.Organization?.Name,
                        IsSelf = u.Id == currentAdminId
                    };
                })
                .ToList();

            return new AdminUsersPageViewModel
            {
                Users = rows,
                Organizations = ActiveOrganizationOptions(),
                Query = query,
                RoleFilter = role,
                StatusFilter = status,
                TotalUsers = allUsers.Count,
                ActiveUsers = allUsers.Count(u => IsActive(u.Status))
            };
        }

        public AdminResult CreateUser(AdminUserFormModel model, int adminId)
        {
            if (model == null) return AdminResult.Fail("No user details were submitted.");

            var error = ValidateUserFields(model, requirePassword: true, existingUserId: 0);
            if (error != null) return AdminResult.Fail(error);

            var now = DateTime.Now;
            var user = new User
            {
                UserId = model.Role,
                StudentNumber = model.LoginId.Trim(),
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                Email = model.Email.Trim(),
                PasswordHash = PasswordManager.EncryptPassword(model.Password),
                Status = "Active",
                Program = string.IsNullOrWhiteSpace(model.Program) ? null : model.Program.Trim(),
                CreatedBy = adminId > 0 ? adminId : (int?)null,
                CreatedTime = now,
                UpdatedBy = adminId > 0 ? adminId : (int?)null,
                UpdatedTime = now
            };

            _repo.AddUser(user);

            if (model.Role == RoleStaff && model.OrganizationId.HasValue)
            {
                EnsureStaffMembership(user.Id, model.OrganizationId.Value, adminId);
            }

            Log("Users", "Created", user.Id,
                $"User {user.FirstName} {user.LastName} ({user.StudentNumber}) created with role {RoleLabel(user.UserId)}.", adminId);

            return AdminResult.Ok($"{user.FirstName} {user.LastName} was added as {RoleLabel(user.UserId)}.");
        }

        public AdminResult UpdateUser(AdminUserFormModel model, int adminId)
        {
            if (model == null) return AdminResult.Fail("No user details were submitted.");

            var user = _repo.GetUsers().FirstOrDefault(u => u.Id == model.Id);
            if (user == null) return AdminResult.Fail("That user no longer exists.");

            // Keep an existing Officer/Organizer role as it is; only Student, Staff and Admin can be assigned.
            if (string.IsNullOrWhiteSpace(model.Role)) model.Role = user.UserId;

            var error = ValidateUserFields(model, requirePassword: false, existingUserId: user.Id);
            if (error != null) return AdminResult.Fail(error);

            var roleChanged = !string.Equals(user.UserId, model.Role, StringComparison.OrdinalIgnoreCase);
            if (roleChanged && user.UserId == RoleAdmin && IsActive(user.Status))
            {
                if (user.Id == adminId) return AdminResult.Fail("You cannot remove your own administrator role.");
                if (ActiveAdminCount() <= 1) return AdminResult.Fail("At least one active administrator must remain.");
            }

            var changes = new List<string>();
            var newFirst = model.FirstName.Trim();
            var newLast = model.LastName.Trim();
            var newEmail = model.Email.Trim();
            var newLogin = model.LoginId.Trim();
            var newProgram = string.IsNullOrWhiteSpace(model.Program) ? null : model.Program.Trim();

            if (user.FirstName != newFirst || user.LastName != newLast) changes.Add($"name to {newFirst} {newLast}");
            if (!string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase)) changes.Add($"email to {newEmail}");
            if (!string.Equals(user.StudentNumber, newLogin, StringComparison.OrdinalIgnoreCase)) changes.Add($"login ID to {newLogin}");
            if ((user.Program ?? "") != (newProgram ?? "")) changes.Add($"program to {newProgram ?? "none"}");
            if (roleChanged) changes.Add($"role from {RoleLabel(user.UserId)} to {RoleLabel(model.Role)}");

            user.FirstName = newFirst;
            user.LastName = newLast;
            user.Email = newEmail;
            user.StudentNumber = newLogin;
            user.Program = newProgram;
            user.UserId = model.Role;
            user.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            user.UpdatedTime = DateTime.Now;

            var passwordReset = !string.IsNullOrWhiteSpace(model.Password);
            if (passwordReset)
            {
                user.PasswordHash = PasswordManager.EncryptPassword(model.Password);
                changes.Add("password reset");
                _passwordReset?.SupersedePendingFor("User", user.Id);
            }

            _repo.UpdateUser(user);

            if (model.Role == RoleStaff && model.OrganizationId.HasValue)
            {
                EnsureStaffMembership(user.Id, model.OrganizationId.Value, adminId);
            }
            else if (model.Role == RoleStudent)
            {
                // A student must not keep organizer access through an old staff membership.
                DeactivateStaffMemberships(user.Id, adminId);
            }

            if (changes.Count == 0)
            {
                return AdminResult.Ok("No changes were made.");
            }

            Log("Users", passwordReset && changes.Count == 1 ? "Password reset" : "Updated", user.Id,
                $"User {user.FirstName} {user.LastName} ({user.StudentNumber}): {string.Join("; ", changes)}.", adminId);

            return AdminResult.Ok($"{user.FirstName} {user.LastName} was updated.");
        }

        public AdminResult SetUserStatus(int userId, bool active, int adminId)
        {
            var user = _repo.GetUsers().FirstOrDefault(u => u.Id == userId);
            if (user == null) return AdminResult.Fail("That user no longer exists.");

            var name = $"{user.FirstName} {user.LastName}".Trim();

            if (IsActive(user.Status) == active)
            {
                return AdminResult.Ok($"{name} is already {(active ? "active" : "inactive")}.");
            }

            if (!active)
            {
                if (user.Id == adminId) return AdminResult.Fail("You cannot deactivate your own account.");
                if (user.UserId == RoleAdmin && ActiveAdminCount() <= 1)
                {
                    return AdminResult.Fail("At least one active administrator must remain.");
                }
            }

            user.Status = active ? "Active" : "Inactive";
            user.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            user.UpdatedTime = DateTime.Now;
            _repo.UpdateUser(user);

            Log("Users", active ? "Activated" : "Deactivated", user.Id,
                $"Account of {name} ({user.StudentNumber}) set to {user.Status}. Registrations and attendance records are kept.", adminId);

            return AdminResult.Ok(active
                ? $"{name} can sign in again."
                : $"{name} was deactivated and can no longer sign in. Their records are kept.");
        }

        // ============================================================ Organizations

        public AdminOrganizationsPageViewModel GetOrganizationsPage(string query, string status, string program)
        {
            var all = _repo.GetOrganizations().ToList();
            var memberCounts = _repo.GetOrganizationMembers()
                .Where(m => m.Status == "Active")
                .Select(m => m.OrganizationId)
                .ToList()
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());
            var eventCounts = _repo.GetEvents()
                .Select(e => e.OrganizationId)
                .ToList()
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());

            IEnumerable<Organization> filtered = all;

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim();
                filtered = filtered.Where(o =>
                    Contains(o.Name, q) || Contains(o.OrganizationId, q) ||
                    Contains(o.ContactEmail, q) || Contains($"{o.AdminFirstName} {o.AdminLastName}", q));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var s = status.Trim().ToLowerInvariant();
                if (s == "pending")
                {
                    filtered = filtered.Where(o => string.Equals(o.Status, "Pending", StringComparison.OrdinalIgnoreCase));
                }
                else if (s == "active")
                {
                    filtered = filtered.Where(o => IsActive(o.Status));
                }
                else if (s == "rejected")
                {
                    filtered = filtered.Where(o => string.Equals(o.Status, "Rejected", StringComparison.OrdinalIgnoreCase));
                }
                else if (s == "inactive")
                {
                    filtered = filtered.Where(o => string.Equals(o.Status, "Inactive", StringComparison.OrdinalIgnoreCase));
                }
            }

            if (!string.IsNullOrWhiteSpace(program))
            {
                filtered = filtered.Where(o => string.Equals(o.Course, program.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            var rows = filtered
                .OrderBy(o => OrgStatusOrder(o.Status))
                .ThenBy(o => o.Name)
                .Select(o => new AdminOrganizationRowViewModel
                {
                    Id = o.Id,
                    Name = o.Name,
                    Description = o.Description,
                    Initials = OrgInitials(o.Name),
                    Code = o.OrganizationId,
                    Program = o.Course,
                    ContactEmail = o.ContactEmail,
                    AdminFirstName = o.AdminFirstName,
                    AdminLastName = o.AdminLastName,
                    AdminName = $"{o.AdminFirstName} {o.AdminLastName}".Trim(),
                    Status = NormalizeAccountStatus(o.Status),
                    IsActive = IsActive(o.Status),
                    RegisteredOn = o.CreatedTime,
                    MemberCount = memberCounts.ContainsKey(o.Id) ? memberCounts[o.Id] : 0,
                    EventCount = eventCounts.ContainsKey(o.Id) ? eventCounts[o.Id] : 0
                })
                .ToList();

            return new AdminOrganizationsPageViewModel
            {
                Organizations = rows,
                Query = query,
                StatusFilter = status,
                ProgramFilter = program,
                Programs = all.Where(o => !string.IsNullOrWhiteSpace(o.Course))
                              .Select(o => o.Course.Trim())
                              .Distinct(StringComparer.OrdinalIgnoreCase)
                              .OrderBy(c => c)
                              .ToList(),
                PendingCount = all.Count(o => string.Equals(o.Status, "Pending", StringComparison.OrdinalIgnoreCase)),
                ActiveCount = all.Count(o => IsActive(o.Status)),
                InactiveCount = all.Count(o => string.Equals(o.Status, "Inactive", StringComparison.OrdinalIgnoreCase)),
                RejectedCount = all.Count(o => string.Equals(o.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
            };
        }

        public AdminResult UpdateOrganization(AdminOrganizationFormModel model, int adminId)
        {
            if (model == null) return AdminResult.Fail("No organization details were submitted.");

            var org = _repo.GetOrganizations().FirstOrDefault(o => o.Id == model.Id);
            if (org == null) return AdminResult.Fail("That organization no longer exists.");

            var name = (model.Name ?? "").Trim();
            if (name.Length == 0) return AdminResult.Fail("Organization name is required.");
            if (name.Length > 150) return AdminResult.Fail("Organization name must be 150 characters or fewer.");

            var contact = (model.ContactEmail ?? "").Trim();
            if (contact.Length > 0 && !IsValidEmail(contact)) return AdminResult.Fail("Enter a valid contact email address.");
            if (contact.Length > 150) return AdminResult.Fail("Contact email must be 150 characters or fewer.");

            var program = (model.Program ?? "").Trim();
            if (program.Length > 150) return AdminResult.Fail("Program must be 150 characters or fewer.");

            var first = (model.AdminFirstName ?? "").Trim();
            var last = (model.AdminLastName ?? "").Trim();
            if (first.Length > 100 || last.Length > 100) return AdminResult.Fail("Admin names must be 100 characters or fewer.");

            var description = (model.Description ?? "").Trim();
            if (description.Length > 2000)
            {
                return AdminResult.Fail("Description must be 2,000 characters or fewer.");
            }

            var resetPassword = !string.IsNullOrWhiteSpace(model.NewPassword);
            if (resetPassword)
            {
                var pwError = ValidatePassword(model.NewPassword);
                if (pwError != null) return AdminResult.Fail(pwError);
            }

            var changes = new List<string>();
            if (org.Name != name) changes.Add($"name to {name}");
            if ((org.Description ?? "") != description) changes.Add("description");
            if ((org.Course ?? "") != program) changes.Add($"program to {(program.Length == 0 ? "none" : program)}");
            if (!string.Equals(org.ContactEmail ?? "", contact, StringComparison.OrdinalIgnoreCase)) changes.Add($"contact email to {(contact.Length == 0 ? "none" : contact)}");
            if ((org.AdminFirstName ?? "") != first || (org.AdminLastName ?? "") != last) changes.Add($"admin contact to {first} {last}".TrimEnd());

            org.Name = name;
            org.Description = description.Length == 0 ? null : description;
            org.Course = program.Length == 0 ? null : program;
            org.ContactEmail = contact.Length == 0 ? null : contact;
            org.AdminFirstName = first.Length == 0 ? null : first;
            org.AdminLastName = last.Length == 0 ? null : last;
            org.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            org.UpdatedTime = DateTime.Now;

            if (resetPassword)
            {
                org.PasswordHash = PasswordManager.EncryptPassword(model.NewPassword);
                changes.Add("login password reset");
                _passwordReset?.SupersedePendingFor("Organization", org.Id);
            }

            _repo.UpdateOrganization(org);

            if (changes.Count == 0) return AdminResult.Ok("No changes were made.");

            Log("Organizations", "Updated", org.Id,
                $"Organization {org.Name} ({org.OrganizationId}): {string.Join("; ", changes)}.", adminId);

            return AdminResult.Ok($"{org.Name} was updated.");
        }

        public AdminResult SetOrganizationStatus(int organizationId, bool active, int adminId)
        {
            var org = _repo.GetOrganizations().FirstOrDefault(o => o.Id == organizationId);
            if (org == null) return AdminResult.Fail("That organization no longer exists.");

            if (IsActive(org.Status) == active)
            {
                return AdminResult.Ok($"{org.Name} is already {(active ? "active" : "inactive")}.");
            }

            org.Status = active ? "Active" : "Inactive";
            org.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            org.UpdatedTime = DateTime.Now;
            _repo.UpdateOrganization(org);

            if (active)
            {
                LinkCourseStudentsToApprovedOrg(org);
            }

            Log("Organizations", active ? "Activated" : "Deactivated", org.Id,
                $"Organization {org.Name} ({org.OrganizationId}) set to {org.Status}. Its events and records are kept.", adminId);

            return AdminResult.Ok(active
                ? $"{org.Name} is active again and can sign in."
                : $"{org.Name} was deactivated and can no longer sign in. Its events and records are kept.");
        }

        public AdminResult ApproveOrganization(int organizationId, int adminId)
        {
            var org = _repo.GetOrganizations().FirstOrDefault(o => o.Id == organizationId);
            if (org == null) return AdminResult.Fail("That organization no longer exists.");

            if (IsActive(org.Status))
            {
                return AdminResult.Ok($"{org.Name} is already approved and active.");
            }

            org.Status = "Active";
            org.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            org.UpdatedTime = DateTime.Now;
            _repo.UpdateOrganization(org);

            LinkCourseStudentsToApprovedOrg(org);

            Log("Organizations", "Approved", org.Id,
                $"Organization registration for {org.Name} ({org.OrganizationId}) was approved.", adminId);

            return AdminResult.Ok($"Approved organization registration for {org.Name} ({org.OrganizationId}). The organization can now sign in.");
        }

        public AdminResult RejectOrganization(int organizationId, int adminId)
        {
            var org = _repo.GetOrganizations().FirstOrDefault(o => o.Id == organizationId);
            if (org == null) return AdminResult.Fail("That organization no longer exists.");

            if (string.Equals(org.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
            {
                return AdminResult.Ok($"{org.Name} is already rejected.");
            }

            org.Status = "Rejected";
            org.UpdatedBy = adminId > 0 ? adminId : (int?)null;
            org.UpdatedTime = DateTime.Now;
            _repo.UpdateOrganization(org);

            Log("Organizations", "Rejected", org.Id,
                $"Organization registration for {org.Name} ({org.OrganizationId}) was rejected.", adminId);

            return AdminResult.Ok($"Rejected organization registration for {org.Name} ({org.OrganizationId}).");
        }

        private void LinkCourseStudentsToApprovedOrg(Organization org)
        {
            if (org == null || string.IsNullOrWhiteSpace(org.Course))
            {
                return;
            }

            var course = org.Course.Trim();
            var existingUserIds = _repo.GetOrganizationMembers()
                .Where(m => m.OrganizationId == org.Id)
                .Select(m => m.UserId)
                .ToHashSet();

            var courseStudents = _repo.GetUsers()
                .Where(u => (u.Status == "Active" || u.Status == "Pending") &&
                            u.UserId != RoleAdmin &&
                            u.UserId != "Organizer" &&
                            u.Program != null &&
                            u.Program.ToLower() == course.ToLower())
                .ToList();

            var now = DateTime.Now;
            foreach (var student in courseStudents)
            {
                if (existingUserIds.Contains(student.Id))
                {
                    continue;
                }

                _repo.AddOrganizationMember(new OrganizationMember
                {
                    OrganizationId = org.Id,
                    UserId = student.Id,
                    MemberRole = "Member",
                    Status = string.Equals(student.Status, "Pending", StringComparison.OrdinalIgnoreCase) ? "Pending" : "Active",
                    CreatedBy = student.Id,
                    CreatedTime = now,
                    UpdatedTime = now
                });

                existingUserIds.Add(student.Id);
            }
        }

        // ============================================================ Activity log

        public AdminLogsPageViewModel GetLogsPage(string query, string module, DateTime? from, DateTime? to, int page = 1, int pageSize = 50)
        {
            var logs = _activityLogs.GetActivityLogs();

            if (!string.IsNullOrWhiteSpace(module))
            {
                var m = module.Trim();
                logs = logs.Where(l => l.Module == m);
            }

            if (from.HasValue)
            {
                var start = from.Value.Date;
                logs = logs.Where(l => l.CreatedTime >= start);
            }

            if (to.HasValue)
            {
                var end = to.Value.Date.AddDays(1);
                logs = logs.Where(l => l.CreatedTime < end);
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim();
                logs = logs.Where(l =>
                    (l.Details != null && l.Details.Contains(q)) ||
                    l.Action.Contains(q) ||
                    l.Module.Contains(q) ||
                    (l.CreatedByNavigation != null &&
                     (l.CreatedByNavigation.FirstName.Contains(q) || l.CreatedByNavigation.LastName.Contains(q))));
            }

            var total = logs.Count();
            pageSize = Math.Min(5000, Math.Max(1, pageSize));
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            var currentPage = Math.Min(Math.Max(1, page), totalPages);

            var items = logs
                .OrderByDescending(l => l.CreatedTime)
                .ThenByDescending(l => l.Id)
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .ToList()
                .Select(l => new AdminLogItemViewModel
                {
                    Id = l.Id,
                    When = l.CreatedTime,
                    Module = l.Module,
                    Action = l.Action,
                    Details = l.Details,
                    ActorName = l.CreatedByNavigation != null
                        ? $"{l.CreatedByNavigation.FirstName} {l.CreatedByNavigation.LastName}".Trim()
                        : "System",
                    NodeKind = NodeKind(l.Action),
                    BadgeKind = BadgeKind(l.Action)
                })
                .ToList();

            var modules = KnownLogModules
                .Concat(_activityLogs.GetActivityLogs().Select(l => l.Module).Distinct().ToList())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new AdminLogsPageViewModel
            {
                Items = items,
                Query = query,
                ModuleFilter = module,
                From = from,
                To = to,
                Total = total,
                Page = currentPage,
                PageSize = pageSize,
                TotalPages = totalPages,
                Modules = modules
            };
        }

        // ================================================================= Helpers

        private string ValidateUserFields(AdminUserFormModel m, bool requirePassword, int existingUserId)
        {
            var first = (m.FirstName ?? "").Trim();
            var last = (m.LastName ?? "").Trim();
            var email = (m.Email ?? "").Trim();
            var login = (m.LoginId ?? "").Trim();
            var program = (m.Program ?? "").Trim();

            if (first.Length == 0) return "First name is required.";
            if (last.Length == 0) return "Last name is required.";
            if (first.Length > 100 || last.Length > 100) return "Names must be 100 characters or fewer.";

            if (email.Length == 0) return "Email is required.";
            if (email.Length > 150 || !IsValidEmail(email)) return "Enter a valid email address.";

            if (login.Length == 0) return "Login ID (student number) is required.";
            if (!LoginIdPattern.IsMatch(login))
            {
                return "Login ID must be 3 to 50 characters: letters, numbers, dot, dash or underscore, and no spaces.";
            }
            if (login.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
            {
                return "Login IDs starting with ORG- are reserved for organizations.";
            }

            if (program.Length > 150) return "Program must be 150 characters or fewer.";

            if (string.IsNullOrWhiteSpace(m.Role) || !AssignableRoles.Contains(m.Role, StringComparer.OrdinalIgnoreCase))
            {
                // Editing a user who already has another role (for example Officer) may keep it.
                var existing = existingUserId > 0 ? _repo.GetUsers().FirstOrDefault(u => u.Id == existingUserId) : null;
                if (existing == null || !string.Equals(existing.UserId, m.Role, StringComparison.OrdinalIgnoreCase))
                {
                    return "Choose a role: Student, Staff or Administrator.";
                }
            }
            else
            {
                m.Role = AssignableRoles.First(r => string.Equals(r, m.Role, StringComparison.OrdinalIgnoreCase));
            }

            if (_repo.GetUsers().Any(u => u.Id != existingUserId && u.StudentNumber == login))
            {
                return "That login ID is already used by another account.";
            }
            if (_repo.GetUsers().Any(u => u.Id != existingUserId && u.Email == email))
            {
                return "That email address is already used by another account.";
            }

            if (requirePassword || !string.IsNullOrWhiteSpace(m.Password))
            {
                var pwError = ValidatePassword(m.Password);
                if (pwError != null) return pwError;
            }

            if (m.Role == RoleStaff && m.OrganizationId.HasValue)
            {
                var orgId = m.OrganizationId.Value;
                if (!_repo.GetOrganizations().Any(o => o.Id == orgId && o.Status == "Active"))
                {
                    return "Choose an active organization for the staff member.";
                }
            }

            return null;
        }

        private static string ValidatePassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password)) return "A password is required.";
            if (password.Length < 8) return "Password must be at least 8 characters.";
            if (password.Length > 100) return "Password must be 100 characters or fewer.";
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            {
                return "Password must contain at least one letter and one number.";
            }
            return null;
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                var address = new MailAddress(email);
                return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
                       && address.Host.Contains('.');
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private void EnsureStaffMembership(int userId, int organizationId, int adminId)
        {
            var now = DateTime.Now;
            var existing = _repo.GetOrganizationMembers()
                .FirstOrDefault(m => m.UserId == userId && m.OrganizationId == organizationId);

            if (existing == null)
            {
                _repo.AddOrganizationMember(new OrganizationMember
                {
                    OrganizationId = organizationId,
                    UserId = userId,
                    MemberRole = RoleStaff,
                    Status = "Active",
                    CreatedBy = adminId > 0 ? adminId : (int?)null,
                    CreatedTime = now,
                    UpdatedBy = adminId > 0 ? adminId : (int?)null,
                    UpdatedTime = now
                });
            }
            else if (existing.Status != "Active" || existing.MemberRole != RoleStaff)
            {
                existing.Status = "Active";
                existing.MemberRole = RoleStaff;
                existing.UpdatedBy = adminId > 0 ? adminId : (int?)null;
                existing.UpdatedTime = now;
                _repo.UpdateOrganizationMember(existing);
            }
        }

        private void DeactivateStaffMemberships(int userId, int adminId)
        {
            var staffRoles = new[] { "Staff", "Officer", "Admin" };
            var memberships = _repo.GetOrganizationMembers()
                .Where(m => m.UserId == userId && m.Status == "Active")
                .ToList()
                .Where(m => staffRoles.Contains(m.MemberRole))
                .ToList();

            foreach (var membership in memberships)
            {
                membership.Status = "Inactive";
                membership.UpdatedBy = adminId > 0 ? adminId : (int?)null;
                membership.UpdatedTime = DateTime.Now;
                _repo.UpdateOrganizationMember(membership);
            }
        }

        private int ActiveAdminCount()
        {
            return _repo.GetUsers().Count(u => u.UserId == RoleAdmin && u.Status == "Active");
        }

        private IList<AdminOrganizationOption> ActiveOrganizationOptions()
        {
            return _repo.GetOrganizations()
                .Where(o => o.Status == "Active")
                .OrderBy(o => o.Name)
                .Select(o => new AdminOrganizationOption { Id = o.Id, Name = o.Name })
                .ToList();
        }

        private void Log(string module, string action, int recordId, string details, int adminId)
        {
            _audit.Record(module, action, recordId, details, adminId > 0 ? adminId : (int?)null);
        }

        private static bool IsActive(string status)
        {
            return string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeAccountStatus(string status)
        {
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) return "Active";
            if (string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase)) return "Pending";
            if (string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase)) return "Rejected";
            return "Inactive";
        }

        private static int OrgStatusOrder(string status)
        {
            if (string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) return 2;
            return 3;
        }

        private static bool Contains(string source, string term)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int RoleOrder(string role)
        {
            switch (role)
            {
                case RoleAdmin: return 0;
                case "Organizer": return 1;
                case RoleStaff: return 2;
                case "Officer": return 2;
                default: return 3;
            }
        }

        private static string RoleLabel(string role)
        {
            switch (role)
            {
                case RoleStudent: return "Participant / Student";
                case RoleStaff: return "Staff";
                case RoleAdmin: return "Administrator";
                default: return string.IsNullOrWhiteSpace(role) ? "Student" : role;
            }
        }

        private static string Initials(string first, string last)
        {
            var a = string.IsNullOrWhiteSpace(first) ? "" : first.Trim().Substring(0, 1);
            var b = string.IsNullOrWhiteSpace(last) ? "" : last.Trim().Substring(0, 1);
            var result = (a + b).ToUpperInvariant();
            return result.Length == 0 ? "?" : result;
        }

        private static string OrgInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetterOrDigit(w[0]))
                .ToList();
            if (words.Count == 0) return "?";
            if (words.Count == 1) return words[0].Substring(0, Math.Min(2, words[0].Length)).ToUpperInvariant();
            return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpperInvariant();
        }

        private static string NodeKind(string action)
        {
            var a = action ?? "";
            if (a.IndexOf("Deactivat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Reject", StringComparison.OrdinalIgnoreCase) >= 0) return "delete";
            if (a.IndexOf("Override", StringComparison.OrdinalIgnoreCase) >= 0) return "override";
            if (a.IndexOf("Creat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Activat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Approv", StringComparison.OrdinalIgnoreCase) >= 0) return "create";
            return "modify";
        }

        private static string BadgeKind(string action)
        {
            var a = action ?? "";
            if (a.IndexOf("Deactivat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Reject", StringComparison.OrdinalIgnoreCase) >= 0) return "inactive";
            if (a.IndexOf("Override", StringComparison.OrdinalIgnoreCase) >= 0) return "override";
            if (a.IndexOf("Creat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Activat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.IndexOf("Approv", StringComparison.OrdinalIgnoreCase) >= 0) return "approved";
            return "updated";
        }
    }
}
