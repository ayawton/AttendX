using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;

namespace ASI.Basecode.Tests
{
    /// <summary>Small in-memory stand-in for IUserRepository, used by audit and permission tests.</summary>
    public class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = new List<User>();
        public List<Role> Roles { get; } = new List<Role>();
        public List<Organization> Organizations { get; } = new List<Organization>();
        public List<OrganizationMember> OrganizationMembers { get; } = new List<OrganizationMember>();

        public IQueryable<User> GetUsers() => Users.AsQueryable();
        public IQueryable<Role> GetRoles() => Roles.AsQueryable();
        public IQueryable<Organization> GetOrganizations() => Organizations.AsQueryable();
        public IQueryable<OrganizationMember> GetOrganizationMembers() => OrganizationMembers.AsQueryable();

        public bool UserExists(string userId) => Users.Any(u => u.StudentNumber == userId);
        public void AddUser(User user) => Users.Add(user);

        public void UpdateUser(User user)
        {
            if (!Users.Contains(user))
            {
                Users.Add(user);
            }
        }

        public void EnsureRoleExists(string roleId, string roleName, string description)
        {
            if (!Roles.Any(r => r.Id == roleId))
            {
                Roles.Add(new Role { Id = roleId, Name = roleName, Description = description });
            }
        }

        public void AddOrganization(Organization organization) => Organizations.Add(organization);

        public void UpdateOrganization(Organization organization)
        {
            if (!Organizations.Contains(organization))
            {
                Organizations.Add(organization);
            }
        }

        public void AddOrganizationMember(OrganizationMember member) => OrganizationMembers.Add(member);

        public void DeleteOrganizationMember(OrganizationMember member) => OrganizationMembers.Remove(member);

        public void UpdateOrganizationMember(OrganizationMember member)
        {
            if (!OrganizationMembers.Contains(member))
            {
                OrganizationMembers.Add(member);
            }
        }
    }
}
