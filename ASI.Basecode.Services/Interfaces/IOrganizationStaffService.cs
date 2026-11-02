using ASI.Basecode.Services.ServiceModels.Organizer;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>
    /// Organization Staff management: add, edit, deactivate/reactivate, and remove staff/officers.
    /// Every method resolves the organization from the signed-in login ID (Organization ID or Student ID),
    /// so an account can only manage staff of its own organization.
    /// </summary>
    public interface IOrganizationStaffService
    {
        bool CanManageStaff(string loginId);
        OrganizerStaffListViewModel GetStaffList(string loginId, string search, string role, string status, int page);
        OrganizerAddStaffViewModel GetAddStaffModel(string loginId);
        StaffStudentLookupResult LookupStudent(string loginId, string studentNumber);
        string AddStaff(OrganizerAddStaffViewModel model, string loginId);
        OrganizerEditStaffViewModel GetStaffForEdit(int membershipId, string loginId);
        void UpdateStaff(OrganizerEditStaffViewModel model, string loginId);
        string SetStaffStatus(int membershipId, bool activate, string loginId);
        string RemoveStaff(int membershipId, string loginId);
    }
}

