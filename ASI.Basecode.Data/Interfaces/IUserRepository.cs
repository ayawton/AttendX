using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IUserRepository
    {
        IQueryable<User> GetUsers();
        IQueryable<Role> GetRoles();
        IQueryable<Organization> GetOrganizations();
        IQueryable<OrganizationMember> GetOrganizationMembers();
        bool UserExists(string userId);
        void AddUser(User user);
        void UpdateUser(User user);
        void EnsureRoleExists(string roleId, string roleName, string description);
        void AddOrganization(Organization organization);
        void UpdateOrganization(Organization organization);
        void AddOrganizationMember(OrganizationMember member);
        void UpdateOrganizationMember(OrganizationMember member);
        void DeleteOrganizationMember(OrganizationMember member);
    }
}
