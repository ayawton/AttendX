using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.ServiceModels;
using ASI.Basecode.Services.ServiceModels.Organizer;
using System.Collections.Generic;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.Services.Interfaces
{
    public interface IUserService
    {
        LoginResult AuthenticateUser(string userid, string password, ref User user);
        string GetLoginBlockReason(string userId, string password);
        string ResolveAccountRole(User user, out string organizationName);
        string IdentifyAccountById(string loginId, out string accountLabel);
        void AddUser(UserViewModel model);
        string AddOrganizationAccount(OrganizationRegisterViewModel model);
        string GenerateOrganizationId(string course = null);
        List<string> GetTakenCourses();
        List<RegisteredCourseOrgItem> GetRegisteredCourseOrganizations();
        bool CourseHasOrganization(string course);
        OrganizationProfileViewModel GetOrganizationProfile(string loginId, string orgNameFromSession);
        OrganizationProfileViewModel UpdateOrganizationProfile(OrganizationProfileViewModel model, string newLogoUrl, string loginId, string orgNameFromSession);
    }
}
