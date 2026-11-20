using ASI.Basecode.Services.ServiceModels.Admin;
using System;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>System Administration: users, organizations, activity log and dashboard.</summary>
    public interface IAdminService
    {
        AdminDashboardViewModel GetDashboard();

        AdminUsersPageViewModel GetUsersPage(string query, string role, string status, int currentAdminId, int page = 1);
        AdminResult CreateUser(AdminUserFormModel model, int adminId);
        AdminResult UpdateUser(AdminUserFormModel model, int adminId);
        AdminResult SetUserStatus(int userId, bool active, int adminId);
        AdminResult DeleteUser(int userId, int adminId);

        AdminOrganizationsPageViewModel GetOrganizationsPage(string query, string status, string program);
        AdminResult UpdateOrganization(AdminOrganizationFormModel model, int adminId);
        AdminResult SetOrganizationStatus(int organizationId, bool active, int adminId);
        AdminResult ApproveOrganization(int organizationId, int adminId);
        AdminResult RejectOrganization(int organizationId, int adminId);

        AdminEventsPageViewModel GetEventsPage(string query, string status, string category, string sort, int page = 1);

        AdminLogsPageViewModel GetLogsPage(string query, string module, DateTime? from, DateTime? to, int page = 1, int pageSize = 50);
    }
}
