using ASI.Basecode.Services.ServiceModels.Organizer;

namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>
    /// Organization Staff &amp; Member roster management.
    /// Every method resolves the organization from the signed-in login ID (Organization ID or Student ID),
    /// so an account can only manage staff and members of its own organization.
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

        // 3.03 Organization Members & 3.05 Student Registration Approval
        OrganizerMembersListViewModel GetMembersList(string loginId, string orgNameFromSession, string search, string role, string status, int page);
        StaffStudentLookupResult LookupStudentForMember(string loginId, string orgNameFromSession, string studentNumber);
        string AddMember(string studentNumber, string loginId, string orgNameFromSession);
        string RemoveMember(int membershipId, string loginId, string orgNameFromSession);
        string ReactivateMember(int membershipId, string loginId, string orgNameFromSession);
        string DeleteMember(int membershipId, string loginId, string orgNameFromSession);
        string ApproveStudentRegistration(int membershipId, string loginId, string orgNameFromSession);
        string RejectStudentRegistration(int membershipId, string loginId, string orgNameFromSession);
    }
}
