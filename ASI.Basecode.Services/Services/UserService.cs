using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels;
using ASI.Basecode.Services.ServiceModels.Organizer;
using AutoMapper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.Services.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _repository;
        private readonly IMapper _mapper;

        public UserService(IUserRepository repository, IMapper mapper)
        {
            _mapper = mapper;
            _repository = repository;
        }

        /// <summary>
        /// Authenticates a user strictly by Student ID Number (in dbo.users) or
        /// generated Organization ID (in dbo.organizations). Email login is disabled.
        /// </summary>
        public LoginResult AuthenticateUser(string userId, string password, ref User user)
        {
            user = null;
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
            {
                return LoginResult.Failed;
            }

            var cleanUserId = userId.Trim();

            if (cleanUserId.Contains("@"))
            {
                return LoginResult.Failed;
            }

            var passwordKey = PasswordManager.EncryptPassword(password);
            var normalizedId = cleanUserId.ToUpperInvariant();

            // 1. Check Organization accounts in dbo.organizations
            var org = _repository.GetOrganizations().FirstOrDefault(o =>
                o.OrganizationId != null &&
                o.OrganizationId.ToUpper() == normalizedId &&
                o.PasswordHash == passwordKey &&
                o.Status == "Active");

            if (org != null)
            {
                user = new User
                {
                    Id = org.Id,
                    UserId = "Organizer",
                    StudentNumber = org.OrganizationId,
                    FirstName = !string.IsNullOrWhiteSpace(org.AdminFirstName) ? org.AdminFirstName : org.Name,
                    LastName = org.AdminLastName ?? string.Empty,
                    Email = org.ContactEmail ?? string.Empty,
                    Program = org.Course,
                    Status = org.Status
                };
                return LoginResult.Success;
            }

            // 2. Check Student / Staff accounts in dbo.users
            user = _repository.GetUsers().FirstOrDefault(x =>
                x.StudentNumber != null &&
                x.StudentNumber.ToUpper() == normalizedId &&
                x.PasswordHash == passwordKey &&
                x.Status == "Active");

            return user != null ? LoginResult.Success : LoginResult.Failed;
        }

        /// <summary>
        /// Identifies whether the authenticated account is an "Organizer", "Staff", or "Student" account.
        /// </summary>
        public string ResolveAccountRole(User user, out string organizationName)
        {
            organizationName = null;
            if (user == null)
            {
                return "Student";
            }

            // System administrators are users whose role (users.user_id) is "Admin".
            if (string.Equals(user.UserId, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return "Admin";
            }

            var loginId = user.StudentNumber?.Trim();

            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var normalized = loginId.ToUpperInvariant();
                var orgById = _repository.GetOrganizations()
                    .FirstOrDefault(o => o.OrganizationId != null && o.OrganizationId.ToUpper() == normalized && o.Status == "Active");

                if (orgById != null)
                {
                    organizationName = orgById.Name;
                    return "Organizer";
                }
            }

            if (string.Equals(user.UserId, "Organizer", StringComparison.OrdinalIgnoreCase))
            {
                organizationName = $"{user.FirstName} {user.LastName}".Trim();
                return "Organizer";
            }

            var activeMemberships = _repository.GetOrganizationMembers()
                .Where(m => m.UserId == user.Id && m.Status == "Active")
                .ToList();

            var staffMembership = activeMemberships.FirstOrDefault(m =>
                string.Equals(m.MemberRole, "Staff", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(m.MemberRole, "Officer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(m.MemberRole, "Admin", StringComparison.OrdinalIgnoreCase));

            var isStaffRole = string.Equals(user.UserId, "Staff", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(user.UserId, "Officer", StringComparison.OrdinalIgnoreCase);

            if (isStaffRole || staffMembership != null)
            {
                if (staffMembership != null)
                {
                    var org = _repository.GetOrganizations().FirstOrDefault(o => o.Id == staffMembership.OrganizationId);
                    organizationName = org?.Name;
                }
                return "Staff";
            }

            return "Student";
        }

        /// <summary>
        /// Looks up a login ID (Student ID in dbo.users or Organization ID in dbo.organizations)
        /// and identifies whether it belongs to a Student, Staff, or Organizer account.
        /// </summary>
        public string IdentifyAccountById(string loginId, out string accountLabel)
        {
            accountLabel = null;
            if (string.IsNullOrWhiteSpace(loginId))
            {
                return null;
            }

            var cleanId = loginId.Trim();
            if (cleanId.Contains("@"))
            {
                accountLabel = "Email login is disabled. Use Student ID or Organization ID.";
                return "InvalidEmail";
            }

            var normalized = cleanId.ToUpperInvariant();

            var org = _repository.GetOrganizations().FirstOrDefault(o =>
                o.OrganizationId != null &&
                o.OrganizationId.ToUpper() == normalized &&
                o.Status == "Active");

            if (org != null)
            {
                accountLabel = $"Organizer Account · {org.Name}";
                return "Organizer";
            }

            var user = _repository.GetUsers().FirstOrDefault(x =>
                x.StudentNumber != null &&
                x.StudentNumber.ToUpper() == normalized &&
                x.Status == "Active");

            if (user != null)
            {
                var role = ResolveAccountRole(user, out var orgName);
                if (role == "Staff")
                {
                    accountLabel = !string.IsNullOrWhiteSpace(orgName)
                        ? $"Staff Account · {orgName}"
                        : "Staff Account (Student with Organizer Access)";
                    return "Staff";
                }

                accountLabel = "Student Account (Student ID)";
                return "Student";
            }

            if (cleanId.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
            {
                accountLabel = "Organizer Account (Organization ID)";
                return "Organizer";
            }

            accountLabel = "Student / Staff ID";
            return "Student";
        }

        public void AddUser(UserViewModel model)
        {
            var studentNumber = !string.IsNullOrWhiteSpace(model.StudentIdNumber)
                ? model.StudentIdNumber.Trim()
                : model.UserId?.Trim();

            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                throw new InvalidDataException("Student ID Number is required.");
            }

            if (studentNumber.StartsWith("ORG-", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Student ID Number cannot start with 'ORG-'.");
            }

            if (!CourseHasOrganization(model.Program))
            {
                throw new InvalidDataException("Please select a course that has a registered organization.");
            }

            var email = !string.IsNullOrWhiteSpace(model.Email)
                ? model.Email.Trim()
                : $"{studentNumber.ToLowerInvariant()}@student.attendx.edu";

            if (_repository.GetUsers().Any(x => x.StudentNumber == studentNumber || x.Email == email))
            {
                throw new InvalidDataException(Resources.Messages.Errors.UserExists);
            }

            _repository.EnsureRoleExists("Student", "Student", "Student member account");

            var user = new User
            {
                UserId = "Student",
                StudentNumber = studentNumber,
                FirstName = model.FirstName?.Trim() ?? string.Empty,
                LastName = model.LastName?.Trim() ?? string.Empty,
                Email = email,
                Program = model.Program?.Trim(),
                PasswordHash = PasswordManager.EncryptPassword(model.Password),
                Status = "Active",
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            };

            _repository.AddUser(user);

            if (!string.IsNullOrWhiteSpace(model.Program))
            {
                var cleanProgram = model.Program.Trim();
                var courseOrg = _repository.GetOrganizations()
                    .FirstOrDefault(o => o.Course == cleanProgram && o.Status == "Active");

                if (courseOrg != null)
                {
                    _repository.AddOrganizationMember(new OrganizationMember
                    {
                        OrganizationId = courseOrg.Id,
                        UserId = user.Id,
                        MemberRole = "Member",
                        Status = "Active",
                        CreatedBy = user.Id,
                        CreatedTime = DateTime.Now,
                        UpdatedTime = DateTime.Now
                    });
                }
            }
        }

        public List<string> GetTakenCourses()
        {
            return _repository.GetOrganizations()
                .Where(o => o.Status == "Active" && o.Course != null)
                .Select(o => o.Course)
                .Distinct()
                .ToList();
        }

        public List<RegisteredCourseOrgItem> GetRegisteredCourseOrganizations()
        {
            return _repository.GetOrganizations()
                .Where(o => o.Status == "Active" && o.Course != null && o.Course != "")
                .OrderBy(o => o.Course)
                .Select(o => new RegisteredCourseOrgItem
                {
                    OrganizationId = o.Id,
                    OrganizationName = o.Name,
                    Course = o.Course
                })
                .ToList();
        }

        public bool CourseHasOrganization(string course)
        {
            if (string.IsNullOrWhiteSpace(course))
            {
                return false;
            }

            var cleanCourse = course.Trim();
            return _repository.GetOrganizations()
                .Any(o => o.Status == "Active" && o.Course == cleanCourse);
        }

        public string GenerateOrganizationId(string course = null)
        {
            var courseCode = GetCourseAcronym(course);
            var existingIds = _repository.GetOrganizations()
                .Where(o => o.OrganizationId != null)
                .Select(o => o.OrganizationId.ToUpper())
                .ToHashSet();

            var orgCount = _repository.GetOrganizations().Count() + 1;
            var suffix = 1000 + orgCount;
            var candidate = $"ORG-{courseCode}-{suffix}";

            while (existingIds.Contains(candidate.ToUpperInvariant()))
            {
                suffix++;
                candidate = $"ORG-{courseCode}-{suffix}";
            }

            return candidate;
        }

        /// <summary>
        /// Registers a new Course Organization directly in dbo.organizations with its generated Organization ID.
        /// </summary>
        public string AddOrganizationAccount(OrganizationRegisterViewModel model)
        {
            var course = model.Course?.Trim();
            var orgName = model.OrganizationName?.Trim();
            var contactEmail = model.ContactEmail?.Trim();

            if (string.IsNullOrWhiteSpace(course))
            {
                throw new InvalidDataException("Please select a course/program for this organization.");
            }

            if (CourseHasOrganization(course))
            {
                throw new InvalidDataException($"An organization is already registered for '{course}'. Each course can only have 1 organization.");
            }

            if (_repository.GetOrganizations().Any(o => o.Name == orgName && o.Status != "Inactive"))
            {
                throw new InvalidDataException("An organization with this name already exists.");
            }

            var generatedOrgId = GenerateOrganizationId(course);

            var organization = new Organization
            {
                OrganizationId = generatedOrgId,
                Name = orgName,
                Course = course,
                Description = model.Description?.Trim(),
                ContactEmail = contactEmail,
                PasswordHash = PasswordManager.EncryptPassword(model.Password),
                AdminFirstName = model.FirstName?.Trim(),
                AdminLastName = model.LastName?.Trim(),
                Status = "Active",
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            };

            _repository.AddOrganization(organization);

            var courseStudents = _repository.GetUsers()
                .Where(u => u.Program == course && u.Status == "Active")
                .ToList();

            foreach (var student in courseStudents)
            {
                if (!_repository.GetOrganizationMembers().Any(m => m.OrganizationId == organization.Id && m.UserId == student.Id))
                {
                    _repository.AddOrganizationMember(new OrganizationMember
                    {
                        OrganizationId = organization.Id,
                        UserId = student.Id,
                        MemberRole = "Member",
                        Status = "Active",
                        CreatedBy = student.Id,
                        CreatedTime = DateTime.Now,
                        UpdatedTime = DateTime.Now
                    });
                }
            }

            return generatedOrgId;
        }

        /// <summary>
        /// Grants or updates Staff permission for an existing student account using their Student ID Number.
        /// </summary>
        public void AssignStudentAsStaff(string studentNumber, string role, string accountStatus)
        {
            if (string.IsNullOrWhiteSpace(studentNumber))
            {
                throw new InvalidDataException("Student ID Number is required to assign staff permissions.");
            }

            var cleanStudentNo = studentNumber.Trim();
            var student = _repository.GetUsers().FirstOrDefault(u => u.StudentNumber == cleanStudentNo);
            if (student == null)
            {
                throw new InvalidDataException($"No student account found with Student ID '{cleanStudentNo}'. The student must register a student account first.");
            }

            var normalizedStatus = string.Equals(accountStatus?.Trim(), "Inactive", StringComparison.OrdinalIgnoreCase)
                ? "Inactive"
                : "Active";

            var dbMemberRole = "Staff";
            if (!string.IsNullOrWhiteSpace(role))
            {
                if (role.IndexOf("admin", StringComparison.OrdinalIgnoreCase) >= 0) dbMemberRole = "Admin";
                else if (role.IndexOf("officer", StringComparison.OrdinalIgnoreCase) >= 0) dbMemberRole = "Officer";
                else dbMemberRole = "Staff";
            }

            _repository.EnsureRoleExists("Staff", "Staff", "Student granted organization staff permissions");
            _repository.EnsureRoleExists("Student", "Student", "Student member account");

            student.UserId = normalizedStatus == "Inactive" ? "Student" : "Staff";
            student.UpdatedTime = DateTime.Now;
            _repository.UpdateUser(student);

            var org = _repository.GetOrganizations()
                .FirstOrDefault(o => o.Status == "Active" && (student.Program == null || o.Course == student.Program))
                ?? _repository.GetOrganizations().FirstOrDefault(o => o.Status == "Active");

            if (org != null)
            {
                var existingMember = _repository.GetOrganizationMembers()
                    .FirstOrDefault(m => m.OrganizationId == org.Id && m.UserId == student.Id);

                if (existingMember != null)
                {
                    existingMember.MemberRole = normalizedStatus == "Inactive" ? "Member" : dbMemberRole;
                    existingMember.Status = "Active";
                    existingMember.UpdatedTime = DateTime.Now;
                    _repository.UpdateOrganizationMember(existingMember);
                }
                else
                {
                    _repository.AddOrganizationMember(new OrganizationMember
                    {
                        OrganizationId = org.Id,
                        UserId = student.Id,
                        MemberRole = normalizedStatus == "Inactive" ? "Member" : dbMemberRole,
                        Status = "Active",
                        CreatedBy = student.Id,
                        CreatedTime = DateTime.Now,
                        UpdatedTime = DateTime.Now
                    });
                }
            }
        }

        public OrganizationProfileViewModel GetOrganizationProfile(string loginId, string orgNameFromSession)
        {
            var org = ResolveOrganizationForUser(loginId, orgNameFromSession, out var canEdit);
            if (org == null)
            {
                var fallback = OrganizerSampleData.OrganizationProfile;
                return new OrganizationProfileViewModel
                {
                    Id = 0,
                    OrganizationId = "ORG-NONE",
                    Name = fallback.Name,
                    Status = fallback.Status ?? "Active",
                    Description = fallback.Description,
                    ContactEmail = fallback.ContactEmail,
                    SocialLink = fallback.SocialLink,
                    CanEdit = false
                };
            }

            return MapToOrganizationProfileViewModel(org, canEdit);
        }

        public OrganizationProfileViewModel UpdateOrganizationProfile(OrganizationProfileViewModel model, string newLogoUrl, string loginId, string orgNameFromSession)
        {
            if (model == null)
            {
                throw new InvalidDataException("Organization profile details are required.");
            }

            var resolvedOrg = ResolveOrganizationForUser(loginId, orgNameFromSession, out var canEdit);
            if (!canEdit)
            {
                throw new InvalidDataException("Only Organization Admins are authorized to update the organization profile.");
            }

            Organization org = null;
            if (model.Id > 0)
            {
                org = _repository.GetOrganizations().FirstOrDefault(o => o.Id == model.Id);
            }
            if (org == null)
            {
                org = resolvedOrg;
            }
            if (org == null)
            {
                throw new InvalidDataException("No active organization record was found to update.");
            }

            var name = model.Name?.Trim();
            var description = model.Description?.Trim();
            var contactEmail = model.ContactEmail?.Trim();
            var adminFirst = model.AdminFirstName?.Trim();
            var adminLast = model.AdminLastName?.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidDataException("Organization name is required.");
            }
            if (name.Length > 150)
            {
                throw new InvalidDataException("Organization name cannot exceed 150 characters.");
            }

            var duplicateName = _repository.GetOrganizations()
                .Any(o => o.Id != org.Id && o.Status != "Inactive" && o.Name.ToLower() == name.ToLower());
            if (duplicateName)
            {
                throw new InvalidDataException($"Another active organization is already using the name '{name}'.");
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                throw new InvalidDataException("Mission and description is required.");
            }

            if (string.IsNullOrWhiteSpace(contactEmail) || !contactEmail.Contains("@"))
            {
                throw new InvalidDataException("A valid contact email address is required.");
            }
            if (contactEmail.Length > 150)
            {
                throw new InvalidDataException("Contact email cannot exceed 150 characters.");
            }

            org.Name = name;
            org.Description = description;
            org.ContactEmail = contactEmail;

            if (adminFirst != null)
            {
                org.AdminFirstName = adminFirst.Length == 0 ? null : adminFirst;
            }
            if (adminLast != null)
            {
                org.AdminLastName = adminLast.Length == 0 ? null : adminLast;
            }

            if (!string.IsNullOrWhiteSpace(newLogoUrl))
            {
                org.LogoUrl = newLogoUrl;
            }

            org.UpdatedTime = DateTime.Now;
            _repository.UpdateOrganization(org);

            var updatedVm = MapToOrganizationProfileViewModel(org, canEdit: true);
            updatedVm.SocialLink = model.SocialLink?.Trim();
            return updatedVm;
        }

        private Organization ResolveOrganizationForUser(string loginId, string orgNameFromSession, out bool canEdit)
        {
            canEdit = true;
            var allOrgs = _repository.GetOrganizations().ToList();
            if (allOrgs.Count == 0)
            {
                return null;
            }

            var activeOrgs = allOrgs.Where(o => string.Equals(o.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToList();
            var pool = activeOrgs.Count > 0 ? activeOrgs : allOrgs;

            if (!string.IsNullOrWhiteSpace(loginId))
            {
                var cleanId = loginId.Trim();

                // 1. Direct Organization account login (e.g. ORG-BSCS-1001)
                var byOrgId = pool.FirstOrDefault(o =>
                    o.OrganizationId != null &&
                    string.Equals(o.OrganizationId, cleanId, StringComparison.OrdinalIgnoreCase));
                if (byOrgId != null)
                {
                    canEdit = true;
                    return byOrgId;
                }

                // 2. Staff / Officer / Admin user login via StudentNumber
                var user = _repository.GetUsers().FirstOrDefault(u => u.StudentNumber == cleanId);
                if (user != null)
                {
                    var memberships = _repository.GetOrganizationMembers()
                        .Where(m => m.UserId == user.Id && m.Status == "Active")
                        .ToList();

                    var primaryMembership = memberships
                        .OrderBy(m => m.MemberRole == "Admin" ? 0 : (m.MemberRole == "Officer" ? 1 : (m.MemberRole == "Staff" ? 2 : 3)))
                        .FirstOrDefault();

                    if (primaryMembership != null)
                    {
                        var memberOrg = pool.FirstOrDefault(o => o.Id == primaryMembership.OrganizationId);
                        if (memberOrg != null)
                        {
                            canEdit = string.Equals(primaryMembership.MemberRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(primaryMembership.MemberRole, "Officer", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(user.UserId, "Admin", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(user.UserId, "Organizer", StringComparison.OrdinalIgnoreCase);
                            return memberOrg;
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(user.Program))
                    {
                        var courseOrg = pool.FirstOrDefault(o => string.Equals(o.Course, user.Program, StringComparison.OrdinalIgnoreCase));
                        if (courseOrg != null)
                        {
                            return courseOrg;
                        }
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(orgNameFromSession))
            {
                var byName = pool.FirstOrDefault(o => string.Equals(o.Name, orgNameFromSession.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byName != null)
                {
                    return byName;
                }
            }

            return pool.FirstOrDefault(o => !string.IsNullOrWhiteSpace(o.OrganizationId)) ?? pool.First();
        }

        private static OrganizationProfileViewModel MapToOrganizationProfileViewModel(Organization org, bool canEdit)
        {
            return new OrganizationProfileViewModel
            {
                Id = org.Id,
                OrganizationId = org.OrganizationId,
                Course = org.Course,
                Name = org.Name,
                Status = string.IsNullOrWhiteSpace(org.Status) ? "Active" : org.Status,
                Description = org.Description,
                ContactEmail = org.ContactEmail,
                AdminFirstName = org.AdminFirstName,
                AdminLastName = org.AdminLastName,
                LogoUrl = org.LogoUrl,
                CanEdit = canEdit
            };
        }

        private static string GetCourseAcronym(string course)
        {
            if (string.IsNullOrWhiteSpace(course))
            {
                return "CAMPUS";
            }

            var c = course.Trim();
            if (c.IndexOf("Computer Science", StringComparison.OrdinalIgnoreCase) >= 0) return "BSCS";
            if (c.IndexOf("Information Technology", StringComparison.OrdinalIgnoreCase) >= 0) return "BSIT";
            if (c.IndexOf("Information Systems", StringComparison.OrdinalIgnoreCase) >= 0) return "BSIS";
            if (c.IndexOf("Software Engineering", StringComparison.OrdinalIgnoreCase) >= 0) return "BSSE";
            if (c.IndexOf("Computer Engineering", StringComparison.OrdinalIgnoreCase) >= 0) return "BSCPE";
            if (c.IndexOf("Business Administration", StringComparison.OrdinalIgnoreCase) >= 0) return "BSBA";

            return "ORG";
        }
    }
}
