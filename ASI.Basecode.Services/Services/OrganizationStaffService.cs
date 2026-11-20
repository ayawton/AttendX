using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Organizer;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    public class OrganizationStaffService : IOrganizationStaffService
    {
        private const string StatusActive = "Active";
        private const string StatusInactive = "Inactive";
        private const string StatusPending = "Pending";
        private const string StatusRejected = "Rejected";
        private const string MemberRoleMember = "Member";
        private const int PageSize = 10;

        private readonly IUserRepository _repository;
        private readonly IAuditService _audit;

        public OrganizationStaffService(IUserRepository repository, IAuditService audit = null)
        {
            _repository = repository;
            _audit = audit;
        }

        /// <summary>
        /// The organization the signed-in account belongs to, and what it may do with that organization's staff and members.
        /// </summary>
        private sealed class StaffContext
        {
            public Organization Organization { get; set; }

            /// <summary>True when the caller is the Organization account or an active Organization Admin.</summary>
            public bool CanManage { get; set; }

            /// <summary>dbo.users.id of the signed-in staff member; null for Organization accounts.</summary>
            public int? ActingUserId { get; set; }
        }

        public bool CanManageStaff(string loginId)
        {
            return ResolveContext(loginId)?.CanManage == true;
        }

        public OrganizerStaffListViewModel GetStaffList(string loginId, string search, string role, string status, int page)
        {
            var model = new OrganizerStaffListViewModel
            {
                SearchQuery = search?.Trim(),
                RoleFilter = StaffRoleCatalog.Normalize(role) ?? "All",
                StatusFilter = NormalizeStatus(status) ?? "All",
                PageSize = PageSize
            };

            var ctx = ResolveContext(loginId);
            if (ctx == null)
            {
                return model;
            }

            model.HasOrganization = true;
            model.OrganizationName = ctx.Organization.Name;
            model.CanManage = ctx.CanManage;

            var items = LoadStaff(ctx);
            model.ActiveCount = items.Count(i => i.IsActive);
            model.InactiveCount = items.Count - model.ActiveCount;

            IEnumerable<StaffItemViewModel> filtered = items;

            if (!string.IsNullOrWhiteSpace(model.SearchQuery))
            {
                var q = model.SearchQuery;
                filtered = filtered.Where(i =>
                    Contains(i.FullName, q) || Contains(i.StudentNumber, q) || Contains(i.Email, q));
            }

            if (model.RoleFilter != "All")
            {
                filtered = filtered.Where(i => string.Equals(i.Role, model.RoleFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (model.StatusFilter != "All")
            {
                filtered = filtered.Where(i => string.Equals(i.Status, model.StatusFilter, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = filtered
                .OrderBy(i => i.IsActive ? 0 : 1)
                .ThenBy(i => RoleRank(i.Role))
                .ThenBy(i => i.FullName)
                .ToList();

            model.TotalRecords = ordered.Count;
            model.TotalPages = Math.Max(1, (int)Math.Ceiling(ordered.Count / (double)PageSize));
            model.CurrentPage = Math.Min(Math.Max(1, page), model.TotalPages);
            model.Staff = ordered.Skip((model.CurrentPage - 1) * PageSize).Take(PageSize).ToList();

            return model;
        }

        public OrganizerAddStaffViewModel GetAddStaffModel(string loginId)
        {
            var ctx = RequireManager(loginId);
            return new OrganizerAddStaffViewModel
            {
                OrganizationName = ctx.Organization.Name,
                OrganizationCourse = ctx.Organization.Course
            };
        }

        public StaffStudentLookupResult LookupStudent(string loginId, string studentNumber)
        {
            var ctx = ResolveContext(loginId);
            if (ctx == null || !ctx.CanManage)
            {
                return new StaffStudentLookupResult { Message = "Only Organization Admins can add staff." };
            }

            var error = EvaluateEligibility(ctx, studentNumber, out var user, out var existing);
            if (user == null)
            {
                return new StaffStudentLookupResult { Message = error };
            }

            var result = new StaffStudentLookupResult
            {
                Found = true,
                Eligible = error == null,
                FullName = DisplayName(user),
                Email = user.Email,
                Program = user.Program,
                Message = error
            };

            if (result.Eligible)
            {
                result.Message = existing != null && StaffRoleCatalog.IsStaffRole(existing.MemberRole)
                    ? $"{result.FullName} was previously deactivated. Adding them will reactivate their staff access."
                    : $"{result.FullName} can be added as staff.";
            }

            return result;
        }

        public string AddStaff(OrganizerAddStaffViewModel model, string loginId)
        {
            if (model == null)
            {
                throw new InvalidDataException("Staff details are required.");
            }

            var ctx = RequireManager(loginId);
            var role = StaffRoleCatalog.Normalize(model.Role)
                ?? throw new InvalidDataException("Please select a valid role.");

            var error = EvaluateEligibility(ctx, model.StudentNumber, out var user, out var existing);
            if (error != null)
            {
                throw new InvalidDataException(error);
            }

            var now = DateTime.Now;
            var reactivated = false;
            var membershipRecord = existing;

            if (existing != null)
            {
                reactivated = StaffRoleCatalog.IsStaffRole(existing.MemberRole);
                existing.MemberRole = role;
                existing.Status = StatusActive;
                existing.UpdatedBy = ctx.ActingUserId;
                existing.UpdatedTime = now;
                _repository.UpdateOrganizationMember(existing);
            }
            else
            {
                membershipRecord = new OrganizationMember
                {
                    OrganizationId = ctx.Organization.Id,
                    UserId = user.Id,
                    MemberRole = role,
                    Status = StatusActive,
                    CreatedBy = ctx.ActingUserId,
                    CreatedTime = now,
                    UpdatedBy = ctx.ActingUserId,
                    UpdatedTime = now
                };
                _repository.AddOrganizationMember(membershipRecord);
            }

            SyncUserAccountRole(user);

            var name = DisplayName(user);
            Audit(ctx, "Staff", reactivated ? "Reactivated" : "Added", membershipRecord.Id,
                $"{name} ({user.StudentNumber}) was {(reactivated ? "reactivated" : "added")} as {StaffRoleCatalog.Label(role)}.");

            return reactivated
                ? $"{name} ({user.StudentNumber}) was reactivated as {StaffRoleCatalog.Label(role)}."
                : $"{name} ({user.StudentNumber}) was added as {StaffRoleCatalog.Label(role)}.";
        }

        public OrganizerEditStaffViewModel GetStaffForEdit(int membershipId, string loginId)
        {
            var ctx = RequireManager(loginId);
            var membership = GetStaffMembership(ctx, membershipId);
            var user = GetUser(membership.UserId);

            return new OrganizerEditStaffViewModel
            {
                Id = membership.Id,
                Role = StaffRoleCatalog.Normalize(membership.MemberRole),
                Status = NormalizeStatus(membership.Status) ?? StatusActive,
                StudentNumber = user.StudentNumber,
                FullName = DisplayName(user),
                Email = user.Email,
                Program = user.Program,
                AddedOn = membership.CreatedTime,
                UpdatedOn = membership.UpdatedTime,
                IsSelf = ctx.ActingUserId == user.Id
            };
        }

        public void UpdateStaff(OrganizerEditStaffViewModel model, string loginId)
        {
            if (model == null)
            {
                throw new InvalidDataException("Staff details are required.");
            }

            var ctx = RequireManager(loginId);
            var membership = GetStaffMembership(ctx, model.Id);
            var user = GetUser(membership.UserId);

            var role = StaffRoleCatalog.Normalize(model.Role)
                ?? throw new InvalidDataException("Please select a valid role.");
            var status = NormalizeStatus(model.Status)
                ?? throw new InvalidDataException("Please select a valid status.");

            var roleChanged = !string.Equals(membership.MemberRole, role, StringComparison.OrdinalIgnoreCase);
            var statusChanged = !string.Equals(membership.Status, status, StringComparison.OrdinalIgnoreCase);

            if (!roleChanged && !statusChanged)
            {
                return;
            }

            GuardAgainstSelfChange(ctx, user);

            if (status == StatusActive && statusChanged)
            {
                GuardAgainstOtherOrganizationStaff(ctx, user);
            }

            var previousRole = membership.MemberRole;
            var previousStatus = membership.Status;

            membership.MemberRole = role;
            membership.Status = status;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganizationMember(membership);

            SyncUserAccountRole(user);

            Audit(ctx, "Staff", "Updated", membership.Id,
                $"{DisplayName(user)} ({user.StudentNumber}) changed from {StaffRoleCatalog.Label(previousRole)}/{previousStatus} to {StaffRoleCatalog.Label(role)}/{status}.");
        }

        public string SetStaffStatus(int membershipId, bool activate, string loginId)
        {
            var ctx = RequireManager(loginId);
            var membership = GetStaffMembership(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);
            var targetStatus = activate ? StatusActive : StatusInactive;

            if (string.Equals(membership.Status, targetStatus, StringComparison.OrdinalIgnoreCase))
            {
                return activate ? $"{name} is already active." : $"{name} is already deactivated.";
            }

            GuardAgainstSelfChange(ctx, user);

            if (activate)
            {
                GuardAgainstOtherOrganizationStaff(ctx, user);
            }

            membership.Status = targetStatus;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganizationMember(membership);

            SyncUserAccountRole(user);

            Audit(ctx, "Staff", activate ? "Activated" : "Deactivated", membership.Id,
                $"{name} ({user.StudentNumber}) was {(activate ? "reactivated" : "deactivated")} as {StaffRoleCatalog.Label(membership.MemberRole)}. The staff record was kept.");

            return activate
                ? $"{name} was reactivated as {StaffRoleCatalog.Label(membership.MemberRole)}."
                : $"{name} was deactivated. Their staff record is kept and can be reactivated at any time.";
        }

        public string RemoveStaff(int membershipId, string loginId)
        {
            var ctx = RequireManager(loginId);
            var membership = GetStaffMembership(ctx, membershipId);
            var user = GetUser(membership.UserId);

            GuardAgainstSelfChange(ctx, user);

            // Demote to a regular member instead of deleting, so the student stays in the organization.
            membership.MemberRole = MemberRoleMember;
            membership.Status = StatusActive;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganizationMember(membership);

            SyncUserAccountRole(user);

            var removedName = DisplayName(user);
            Audit(ctx, "Staff", "Removed", membership.Id,
                $"{removedName} ({user.StudentNumber}) was removed from staff and kept as a regular member.");

            return $"{removedName} was removed from staff and remains a regular member of the organization.";
        }

        // ------------------------------------------------------------------
        // Organization Members (3.03) & Student Registration Approval (3.05)
        // ------------------------------------------------------------------

        public OrganizerMembersListViewModel GetMembersList(string loginId, string orgNameFromSession, string search, string role, string status, int page)
        {
            var model = new OrganizerMembersListViewModel
            {
                SearchQuery = search?.Trim(),
                RoleFilter = NormalizeMemberRoleFilter(role),
                StatusFilter = NormalizeMemberStatusFilter(status),
                PageSize = PageSize
            };

            var ctx = ResolveMemberContext(loginId, orgNameFromSession);
            if (ctx == null)
            {
                return model;
            }

            model.OrganizationName = ctx.Organization.Name;
            model.OrganizationCourse = ctx.Organization.Course;
            model.CanManage = true;

            SyncCourseStudentsToMembers(ctx.Organization);

            var allMembers = LoadMembers(ctx);
            model.ActiveCount = allMembers.Count(m => m.IsActive);
            model.PendingCount = allMembers.Count(m => m.IsPending);
            model.InactiveCount = allMembers.Count(m => string.Equals(m.Status, StatusInactive, StringComparison.OrdinalIgnoreCase));
            model.RejectedCount = allMembers.Count(m => m.IsRejected);
            model.StaffCount = allMembers.Count(m => m.IsActive && StaffRoleCatalog.IsStaffRole(m.MemberRole));

            model.PendingRegistrations = allMembers
                .Where(m => m.IsPending)
                .OrderByDescending(m => m.JoinedOn)
                .ThenBy(m => m.FullName)
                .ToList();

            IEnumerable<OrganizationMemberItemViewModel> filtered = allMembers;

            if (!string.IsNullOrWhiteSpace(model.SearchQuery))
            {
                var q = model.SearchQuery;
                filtered = filtered.Where(m =>
                    Contains(m.FullName, q) ||
                    Contains(m.StudentNumber, q) ||
                    Contains(m.Email, q) ||
                    Contains(m.Program, q));
            }

            if (model.RoleFilter == MemberRoleMember)
            {
                filtered = filtered.Where(m => string.Equals(m.MemberRole, MemberRoleMember, StringComparison.OrdinalIgnoreCase));
            }
            else if (model.RoleFilter == "StaffAll")
            {
                filtered = filtered.Where(m => StaffRoleCatalog.IsStaffRole(m.MemberRole));
            }
            else if (model.RoleFilter != "All")
            {
                filtered = filtered.Where(m => string.Equals(m.MemberRole, model.RoleFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (model.StatusFilter != "All")
            {
                filtered = filtered.Where(m => string.Equals(m.Status, model.StatusFilter, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = filtered
                .OrderBy(m => MemberStatusRank(m.Status))
                .ThenBy(m => RoleRank(m.MemberRole))
                .ThenBy(m => m.FullName)
                .ToList();

            model.TotalRecords = ordered.Count;
            model.TotalPages = Math.Max(1, (int)Math.Ceiling(ordered.Count / (double)PageSize));
            model.CurrentPage = Math.Min(Math.Max(1, page), model.TotalPages);
            model.Members = ordered.Skip((model.CurrentPage - 1) * PageSize).Take(PageSize).ToList();

            return model;
        }

        public StaffStudentLookupResult LookupStudentForMember(string loginId, string orgNameFromSession, string studentNumber)
        {
            var ctx = ResolveMemberContext(loginId, orgNameFromSession);
            if (ctx == null)
            {
                return new StaffStudentLookupResult { Message = "No active organization is linked to your account." };
            }

            var error = EvaluateMemberEligibility(ctx, studentNumber, out var user, out var existing);
            if (user == null)
            {
                return new StaffStudentLookupResult { Message = error };
            }

            var result = new StaffStudentLookupResult
            {
                Found = true,
                Eligible = error == null,
                FullName = DisplayName(user),
                Email = user.Email,
                Program = user.Program,
                Message = error
            };

            if (result.Eligible)
            {
                if (existing != null && string.Equals(existing.Status, StatusPending, StringComparison.OrdinalIgnoreCase))
                {
                    result.Message = $"{result.FullName} has a pending registration for {ctx.Organization.Name}. Adding them will approve their registration.";
                }
                else if (existing != null)
                {
                    result.Message = $"{result.FullName} was previously removed or rejected from {ctx.Organization.Name}. Adding them will activate their membership.";
                }
                else
                {
                    result.Message = $"{result.FullName} can be added as an active member of {ctx.Organization.Name}.";
                }
            }

            return result;
        }

        public string AddMember(string studentNumber, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var error = EvaluateMemberEligibility(ctx, studentNumber, out var user, out var existing);
            if (error != null)
            {
                throw new InvalidDataException(error);
            }

            var now = DateTime.Now;
            var reactivated = existing != null;
            var membershipRecord = existing;

            if (existing != null)
            {
                if (string.IsNullOrWhiteSpace(existing.MemberRole))
                {
                    existing.MemberRole = MemberRoleMember;
                }
                existing.Status = StatusActive;
                existing.UpdatedBy = ctx.ActingUserId;
                existing.UpdatedTime = now;
                _repository.UpdateOrganizationMember(existing);
            }
            else
            {
                membershipRecord = new OrganizationMember
                {
                    OrganizationId = ctx.Organization.Id,
                    UserId = user.Id,
                    MemberRole = MemberRoleMember,
                    Status = StatusActive,
                    CreatedBy = ctx.ActingUserId,
                    CreatedTime = now,
                    UpdatedBy = ctx.ActingUserId,
                    UpdatedTime = now
                };
                _repository.AddOrganizationMember(membershipRecord);
            }

            if (!string.Equals(user.Status, StatusActive, StringComparison.OrdinalIgnoreCase))

            {
                user.Status = StatusActive;
                user.UpdatedBy = ctx.ActingUserId;
                user.UpdatedTime = now;
                _repository.UpdateUser(user);
            }

            SyncUserAccountRole(user);

            var name = DisplayName(user);
            Audit(ctx, "Members", reactivated ? "Reactivated" : "Added", membershipRecord.Id,
                $"{name} ({user.StudentNumber}) was {(reactivated ? "reactivated" : "added")} as a member of {ctx.Organization.Name}.");

            return reactivated
                ? $"{name} ({user.StudentNumber}) was activated as a member of {ctx.Organization.Name}."
                : $"{name} ({user.StudentNumber}) was added as a member of {ctx.Organization.Name}.";
        }

        public string RemoveMember(int membershipId, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var membership = GetMemberRecord(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);

            if (ctx.ActingUserId.HasValue && ctx.ActingUserId.Value == user.Id)
            {
                throw new InvalidDataException("You cannot remove your own membership from the organization.");
            }

            if (StaffRoleCatalog.IsStaffRole(membership.MemberRole) && !ctx.CanManage)
            {
                throw new InvalidDataException("Only Organization Admins can remove a member who holds a staff or officer role.");
            }

            if (string.Equals(membership.Status, StatusInactive, StringComparison.OrdinalIgnoreCase))
            {
                return $"{name} is already removed from active members.";
            }

            membership.MemberRole = MemberRoleMember;
            membership.Status = StatusInactive;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganizationMember(membership);

            SyncUserAccountRole(user);

            Audit(ctx, "Members", "Removed", membership.Id,
                $"{name} ({user.StudentNumber}) was removed from active members. Historical records were preserved.");

            return $"{name} ({user.StudentNumber}) was removed from active members. Their historical records are preserved.";
        }

        public string DeleteMember(int membershipId, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var membership = GetMemberRecord(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);
            var now = DateTime.Now;

            if (ctx.ActingUserId.HasValue && ctx.ActingUserId.Value == user.Id)
            {
                throw new InvalidDataException("You cannot delete your own membership from the organization.");
            }

            if (StaffRoleCatalog.IsStaffRole(membership.MemberRole) && !ctx.CanManage)
            {
                throw new InvalidDataException("Only Organization Admins can delete a member who holds a staff or officer role.");
            }

            var removedRecordId = membership.Id;
            _repository.DeleteOrganizationMember(membership);

            var hasOtherActiveMembership = _repository.GetOrganizationMembers()
                .Any(m => m.UserId == user.Id && m.OrganizationId != ctx.Organization.Id && m.Status == StatusActive);

            if (!hasOtherActiveMembership && !string.Equals(user.UserId, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                user.Status = StatusInactive;
                user.UpdatedBy = ctx.ActingUserId;
                user.UpdatedTime = now;
                _repository.UpdateUser(user);
            }

            SyncUserAccountRole(user);

            Audit(ctx, "Members", "Deleted", removedRecordId,
                $"{name} ({user.StudentNumber}) was permanently deleted from {ctx.Organization.Name} and their account sign-in was disabled.");

            return $"{name} ({user.StudentNumber}) was deleted from {ctx.Organization.Name} and can no longer sign in.";
        }

        public string ReactivateMember(int membershipId, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var membership = GetMemberRecord(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);

            if (string.Equals(membership.Status, StatusActive, StringComparison.OrdinalIgnoreCase))
            {
                return $"{name} is already an active member.";
            }

            if (string.IsNullOrWhiteSpace(membership.MemberRole))
            {
                membership.MemberRole = MemberRoleMember;
            }

            membership.Status = StatusActive;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganizationMember(membership);

            if (!string.Equals(user.Status, StatusActive, StringComparison.OrdinalIgnoreCase))

            {
                user.Status = StatusActive;
                user.UpdatedBy = ctx.ActingUserId;
                user.UpdatedTime = DateTime.Now;
                _repository.UpdateUser(user);
            }

            SyncUserAccountRole(user);

            Audit(ctx, "Members", "Reactivated", membership.Id,
                $"{name} ({user.StudentNumber}) was restored as an active member of {ctx.Organization.Name}.");

            return $"{name} ({user.StudentNumber}) was restored as an active member of {ctx.Organization.Name}.";
        }

        public string ApproveStudentRegistration(int membershipId, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var membership = GetMemberRecord(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);
            var now = DateTime.Now;

            if (string.IsNullOrWhiteSpace(membership.MemberRole))
            {
                membership.MemberRole = MemberRoleMember;
            }

            membership.Status = StatusActive;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = now;
            _repository.UpdateOrganizationMember(membership);

            if (!string.Equals(user.Status, StatusActive, StringComparison.OrdinalIgnoreCase))
            {
                user.Status = StatusActive;
                user.UpdatedBy = ctx.ActingUserId;
                user.UpdatedTime = now;
                _repository.UpdateUser(user);
            }

            SyncUserAccountRole(user);

            Audit(ctx, "Members", "Approved", membership.Id,
                $"Registration of {name} ({user.StudentNumber}) was approved for {ctx.Organization.Name}.");

            return $"Approved student registration for {name} ({user.StudentNumber}). They are now an active member of {ctx.Organization.Name} and can sign in.";
        }

        public string RejectStudentRegistration(int membershipId, string loginId, string orgNameFromSession)
        {
            var ctx = RequireMemberContext(loginId, orgNameFromSession);
            var membership = GetMemberRecord(ctx, membershipId);
            var user = GetUser(membership.UserId);
            var name = DisplayName(user);
            var now = DateTime.Now;

            if (ctx.ActingUserId.HasValue && ctx.ActingUserId.Value == user.Id)
            {
                throw new InvalidDataException("You cannot reject your own account.");
            }

            membership.MemberRole = MemberRoleMember;
            membership.Status = StatusRejected;
            membership.UpdatedBy = ctx.ActingUserId;
            membership.UpdatedTime = now;
            _repository.UpdateOrganizationMember(membership);

            var hasOtherActiveMembership = _repository.GetOrganizationMembers()
                .Any(m => m.UserId == user.Id && m.OrganizationId != ctx.Organization.Id && m.Status == StatusActive);

            if (!hasOtherActiveMembership && !string.Equals(user.UserId, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                user.Status = StatusRejected;
                user.UpdatedBy = ctx.ActingUserId;
                user.UpdatedTime = now;
                _repository.UpdateUser(user);
            }

            SyncUserAccountRole(user);

            Audit(ctx, "Members", "Rejected", membership.Id,
                $"Registration of {name} ({user.StudentNumber}) was rejected for {ctx.Organization.Name}. The account record was kept.");

            return $"Rejected student registration for {name} ({user.StudentNumber}).";
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private StaffContext ResolveContext(string loginId)
        {
            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var cleanId = loginId.Trim();
                var upperId = cleanId.ToUpperInvariant();

                // 1. Organization account (e.g. ORG-BSCS-1001) -> full staff management.
                var org = _repository.GetOrganizations().FirstOrDefault(o =>
                    o.OrganizationId != null &&
                    o.OrganizationId.ToUpper() == upperId &&
                    o.Status == StatusActive);

                if (org != null)
                {
                    return new StaffContext { Organization = org, CanManage = true };
                }

                // 2. Student staff account -> manage if their membership role is Admin.
                var user = _repository.GetUsers().FirstOrDefault(u => u.StudentNumber == cleanId);
                if (user != null)
                {
                    var membership = _repository.GetOrganizationMembers()
                        .Where(m => m.UserId == user.Id && m.Status == StatusActive)
                        .ToList()
                        .Where(m => StaffRoleCatalog.IsStaffRole(m.MemberRole))
                        .OrderBy(m => RoleRank(m.MemberRole))
                        .FirstOrDefault();

                    if (membership != null)
                    {
                        var memberOrg = _repository.GetOrganizations()
                            .FirstOrDefault(o => o.Id == membership.OrganizationId && o.Status == StatusActive);

                        if (memberOrg != null)
                        {
                            return new StaffContext
                            {
                                Organization = memberOrg,
                                CanManage = string.Equals(membership.MemberRole, StaffRoleCatalog.Admin, StringComparison.OrdinalIgnoreCase),
                                ActingUserId = user.Id
                            };
                        }
                    }
                }
            }

            // No fallback organization: an unmatched account must never inherit another organization's data.
            return null;
        }

        private StaffContext ResolveMemberContext(string loginId, string orgNameFromSession)
        {
            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var ctx = ResolveContext(loginId);
                if (ctx != null)
                {
                    return ctx;
                }
            }

            // The session organization name is not trusted as an authorization source.
            return null;
        }

        private StaffContext RequireMemberContext(string loginId, string orgNameFromSession)
        {
            return ResolveMemberContext(loginId, orgNameFromSession)
                ?? throw new InvalidDataException("No active organization is linked to your account.");
        }

        private StaffContext RequireManager(string loginId)
        {
            var ctx = ResolveContext(loginId);
            if (ctx == null)
            {
                throw new InvalidDataException("No active organization is linked to your account.");
            }
            if (!ctx.CanManage)
            {
                throw new InvalidDataException("Only Organization Admins can add, edit, or deactivate staff.");
            }
            return ctx;
        }

        private void SyncCourseStudentsToMembers(Organization org)
        {
            if (org == null || string.IsNullOrWhiteSpace(org.Course))
            {
                return;
            }

            var course = org.Course.Trim();
            var existingUserIds = _repository.GetOrganizationMembers()
                .Where(m => m.OrganizationId == org.Id)
                .Select(m => m.UserId)
                .ToHashSet();

            var courseStudents = _repository.GetUsers()
                .Where(u => (u.Status == StatusActive || u.Status == StatusPending) &&
                            u.UserId != "Admin" &&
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

                if (!string.IsNullOrWhiteSpace(student.StudentNumber) &&
                    student.StudentNumber.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var initialMemberStatus = string.Equals(student.Status, StatusPending, StringComparison.OrdinalIgnoreCase)
                    ? StatusPending
                    : StatusActive;

                _repository.AddOrganizationMember(new OrganizationMember
                {
                    OrganizationId = org.Id,
                    UserId = student.Id,
                    MemberRole = MemberRoleMember,
                    Status = initialMemberStatus,
                    CreatedTime = student.CreatedTime != default ? student.CreatedTime : now,
                    UpdatedTime = now
                });

                existingUserIds.Add(student.Id);
            }
        }

        private List<OrganizationMemberItemViewModel> LoadMembers(StaffContext ctx)
        {
            var memberships = _repository.GetOrganizationMembers()
                .Where(m => m.OrganizationId == ctx.Organization.Id)
                .ToList();

            var userIds = memberships.Select(m => m.UserId).Distinct().ToList();
            var users = _repository.GetUsers()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionary(u => u.Id);

            return memberships
                .Where(m => users.ContainsKey(m.UserId))
                .Select(m =>
                {
                    var u = users[m.UserId];
                    var name = DisplayName(u);
                    var normalizedRole = StaffRoleCatalog.Normalize(m.MemberRole) ?? MemberRoleMember;
                    return new OrganizationMemberItemViewModel
                    {
                        Id = m.Id,
                        UserId = u.Id,
                        StudentNumber = u.StudentNumber,
                        FullName = name,
                        Initials = Initials(name),
                        Email = u.Email,
                        Program = u.Program,
                        MemberRole = normalizedRole,
                        Status = NormalizeMemberStatus(m.Status),
                        JoinedOn = m.CreatedTime,
                        IsSelf = ctx.ActingUserId == u.Id
                    };
                })
                .ToList();
        }

        private string EvaluateMemberEligibility(StaffContext ctx, string studentNumber, out User user, out OrganizationMember existing)
        {
            user = null;
            existing = null;

            var clean = studentNumber?.Trim();
            if (string.IsNullOrWhiteSpace(clean))
            {
                return "Enter a Student ID Number.";
            }
            if (clean.Length > 50)
            {
                return "Student ID Number must be 50 characters or fewer.";
            }

            if (clean.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
            {
                return "Organization IDs cannot be added as members. Enter a student's ID Number.";
            }

            var found = _repository.GetUsers().FirstOrDefault(u => u.StudentNumber == clean);
            if (found == null)
            {
                return $"No student account found with Student ID '{clean}'. The student must register an account first.";
            }

            var name = DisplayName(found);
            user = found;

            if (string.Equals(found.UserId, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(found.UserId, "Organizer", StringComparison.OrdinalIgnoreCase))
            {
                return "System administrator accounts cannot be added as organization members.";
            }

            if (string.Equals(found.Status, StatusInactive, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(found.Status, "Deactivated", StringComparison.OrdinalIgnoreCase))
            {
                return $"{name}'s account is deactivated by a system administrator.";
            }

            existing = _repository.GetOrganizationMembers()
                .FirstOrDefault(m => m.OrganizationId == ctx.Organization.Id && m.UserId == found.Id);

            if (existing != null && string.Equals(existing.Status, StatusActive, StringComparison.OrdinalIgnoreCase))
            {
                var roleLabel = StaffRoleCatalog.IsStaffRole(existing.MemberRole)
                    ? StaffRoleCatalog.Label(existing.MemberRole)
                    : "Member";
                return $"{name} is already an active {roleLabel.ToLowerInvariant()} of {ctx.Organization.Name}.";
            }

            return null;
        }

        private OrganizationMember GetMemberRecord(StaffContext ctx, int membershipId)
        {
            return _repository.GetOrganizationMembers()
                .FirstOrDefault(m => m.Id == membershipId && m.OrganizationId == ctx.Organization.Id)
                ?? throw new InvalidDataException("Member record not found in your organization.");
        }

        private List<StaffItemViewModel> LoadStaff(StaffContext ctx)
        {
            var memberships = _repository.GetOrganizationMembers()
                .Where(m => m.OrganizationId == ctx.Organization.Id)
                .ToList()
                .Where(m => StaffRoleCatalog.IsStaffRole(m.MemberRole))
                .ToList();

            var userIds = memberships.Select(m => m.UserId).Distinct().ToList();
            var users = _repository.GetUsers()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionary(u => u.Id);

            return memberships
                .Where(m => users.ContainsKey(m.UserId))
                .Select(m =>
                {
                    var u = users[m.UserId];
                    var name = DisplayName(u);
                    return new StaffItemViewModel
                    {
                        Id = m.Id,
                        UserId = u.Id,
                        StudentNumber = u.StudentNumber,
                        FullName = name,
                        Initials = Initials(name),
                        Email = u.Email,
                        Program = u.Program,
                        Role = StaffRoleCatalog.Normalize(m.MemberRole),
                        Status = NormalizeStatus(m.Status) ?? StatusInactive,
                        AddedOn = m.CreatedTime,
                        UpdatedOn = m.UpdatedTime,
                        IsSelf = ctx.ActingUserId == u.Id
                    };
                })
                .ToList();
        }

        /// <summary>
        /// Checks whether a student can be added as staff of the context organization.
        /// Returns null when eligible, otherwise a user-facing reason.
        /// </summary>
        private string EvaluateEligibility(StaffContext ctx, string studentNumber, out User user, out OrganizationMember existing)
        {
            user = null;
            existing = null;

            var clean = studentNumber?.Trim();
            if (string.IsNullOrWhiteSpace(clean))
            {
                return "Enter a Student ID Number.";
            }
            if (clean.Length > 50)
            {
                return "Student ID Number must be 50 characters or fewer.";
            }

            if (clean.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
            {
                return "Organization IDs cannot be added as staff. Enter a student's ID Number.";
            }

            var found = _repository.GetUsers().FirstOrDefault(u => u.StudentNumber == clean);
            if (found == null)
            {
                return $"No student account found with Student ID '{clean}'. The student must register a student account first.";
            }

            var name = DisplayName(found);

            if (string.Equals(found.UserId, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(found.UserId, "Organizer", StringComparison.OrdinalIgnoreCase))
            {
                user = found;
                return "System administrator accounts cannot be added as organization staff.";
            }

            user = found;

            if (!string.Equals(found.Status, StatusActive, StringComparison.OrdinalIgnoreCase))
            {
                return $"{name}'s account is {found.Status?.ToLowerInvariant() ?? "not active"}. Only active student accounts can be added as staff.";
            }

            var memberships = _repository.GetOrganizationMembers()
                .Where(m => m.UserId == found.Id)
                .ToList();

            existing = memberships.FirstOrDefault(m => m.OrganizationId == ctx.Organization.Id);

            if (existing != null &&
                StaffRoleCatalog.IsStaffRole(existing.MemberRole) &&
                string.Equals(existing.Status, StatusActive, StringComparison.OrdinalIgnoreCase))
            {
                return $"{name} is already {StaffRoleCatalog.Label(existing.MemberRole)} of this organization.";
            }

            if (IsActiveStaffElsewhere(memberships, ctx.Organization.Id))
            {
                return $"{name} is already active staff of another organization.";
            }

            return null;
        }

        private OrganizationMember GetStaffMembership(StaffContext ctx, int membershipId)
        {
            var membership = _repository.GetOrganizationMembers()
                .FirstOrDefault(m => m.Id == membershipId && m.OrganizationId == ctx.Organization.Id);

            if (membership == null || !StaffRoleCatalog.IsStaffRole(membership.MemberRole))
            {
                throw new InvalidDataException("Staff record not found in your organization.");
            }

            return membership;
        }

        private User GetUser(int userId)
        {
            return _repository.GetUsers().FirstOrDefault(u => u.Id == userId)
                ?? throw new InvalidDataException("The student account linked to this staff record no longer exists.");
        }

        private static void GuardAgainstSelfChange(StaffContext ctx, User user)
        {
            if (ctx.ActingUserId.HasValue && ctx.ActingUserId.Value == user.Id)
            {
                throw new InvalidDataException("You cannot change your own staff role or status. Ask another Organization Admin or use the organization account.");
            }
        }

        private void GuardAgainstOtherOrganizationStaff(StaffContext ctx, User user)
        {
            var memberships = _repository.GetOrganizationMembers().Where(m => m.UserId == user.Id).ToList();
            if (IsActiveStaffElsewhere(memberships, ctx.Organization.Id))
            {
                throw new InvalidDataException($"{DisplayName(user)} is already active staff of another organization.");
            }
        }

        private static bool IsActiveStaffElsewhere(IEnumerable<OrganizationMember> memberships, int organizationId)
        {
            return memberships.Any(m =>
                m.OrganizationId != organizationId &&
                string.Equals(m.Status, StatusActive, StringComparison.OrdinalIgnoreCase) &&
                StaffRoleCatalog.IsStaffRole(m.MemberRole));
        }

        /// <summary>
        /// Keeps dbo.users.user_id in sync with the student's memberships:
        /// "Staff" while they hold any active staff membership, otherwise "Student".
        /// </summary>
        private void SyncUserAccountRole(User user)
        {
            if (string.Equals(user.UserId, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(user.UserId, "Organizer", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var hasActiveStaffRole = _repository.GetOrganizationMembers()
                .Where(m => m.UserId == user.Id && m.Status == StatusActive)
                .ToList()
                .Any(m => StaffRoleCatalog.IsStaffRole(m.MemberRole));

            var targetRole = hasActiveStaffRole ? "Staff" : "Student";
            if (string.Equals(user.UserId, targetRole, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (hasActiveStaffRole)
            {
                _repository.EnsureRoleExists("Staff", "Staff", "Student granted organization staff permissions");
            }
            else
            {
                _repository.EnsureRoleExists("Student", "Student", "Student member account");
            }

            user.UserId = targetRole;
            user.UpdatedTime = DateTime.Now;
            _repository.UpdateUser(user);
        }

        private void Audit(StaffContext ctx, string module, string action, int recordId, string details)
        {
            _audit?.Record(module, action, recordId, details, ctx?.ActingUserId,
                ctx?.Organization?.OrganizationId ?? ctx?.Organization?.Name);
        }

        private static string NormalizeMemberRoleFilter(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return "All";
            var clean = role.Trim();
            if (string.Equals(clean, MemberRoleMember, StringComparison.OrdinalIgnoreCase)) return MemberRoleMember;
            if (string.Equals(clean, "StaffAll", StringComparison.OrdinalIgnoreCase)) return "StaffAll";
            var staffRole = StaffRoleCatalog.Normalize(clean);
            return staffRole ?? "All";
        }

        private static string NormalizeMemberStatus(string status)
        {
            var s = status?.Trim();
            if (string.Equals(s, StatusActive, StringComparison.OrdinalIgnoreCase)) return StatusActive;
            if (string.Equals(s, StatusPending, StringComparison.OrdinalIgnoreCase)) return StatusPending;
            if (string.Equals(s, StatusRejected, StringComparison.OrdinalIgnoreCase)) return StatusRejected;
            return StatusInactive;
        }

        private static string NormalizeMemberStatusFilter(string status)
        {
            var s = status?.Trim();
            if (string.Equals(s, StatusActive, StringComparison.OrdinalIgnoreCase)) return StatusActive;
            if (string.Equals(s, StatusPending, StringComparison.OrdinalIgnoreCase)) return StatusPending;
            if (string.Equals(s, StatusInactive, StringComparison.OrdinalIgnoreCase)) return StatusInactive;
            if (string.Equals(s, StatusRejected, StringComparison.OrdinalIgnoreCase)) return StatusRejected;
            return "All";
        }

        private static int MemberStatusRank(string status)
        {
            if (string.Equals(status, StatusPending, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(status, StatusActive, StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(status, StatusInactive, StringComparison.OrdinalIgnoreCase)) return 2;
            return 3;
        }

        private static string NormalizeStatus(string status)
        {
            if (string.Equals(status?.Trim(), StatusActive, StringComparison.OrdinalIgnoreCase)) return StatusActive;
            if (string.Equals(status?.Trim(), StatusInactive, StringComparison.OrdinalIgnoreCase)) return StatusInactive;
            return null;
        }

        private static int RoleRank(string role)
        {
            if (string.Equals(role, StaffRoleCatalog.Admin, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(role, StaffRoleCatalog.Officer, StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(role, StaffRoleCatalog.Staff, StringComparison.OrdinalIgnoreCase)) return 2;
            return 3;
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string DisplayName(User user)
        {
            var name = $"{user.FirstName} {user.LastName}".Trim();
            return string.IsNullOrWhiteSpace(name) ? user.StudentNumber : name;
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2
                ? $"{parts[0][0]}{parts[parts.Length - 1][0]}".ToUpperInvariant()
                : name.Substring(0, Math.Min(2, name.Length)).ToUpperInvariant();
        }
    }
}
