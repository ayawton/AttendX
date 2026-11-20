using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class UserRepository : BaseRepository, IUserRepository
    {
        public UserRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<User> GetUsers()
        {
            return this.GetDbSet<User>();
        }

        public IQueryable<Role> GetRoles()
        {
            return this.GetDbSet<Role>();
        }

        public IQueryable<Organization> GetOrganizations()
        {
            return this.GetDbSet<Organization>();
        }

        public IQueryable<OrganizationMember> GetOrganizationMembers()
        {
            return this.GetDbSet<OrganizationMember>();
        }

        public bool UserExists(string userId)
        {
            return this.GetDbSet<User>().Any(x => x.StudentNumber == userId);
        }

        public void AddUser(User user)
        {
            this.GetDbSet<User>().Add(user);
            UnitOfWork.SaveChanges();
        }

        public void UpdateUser(User user)
        {
            this.SetEntityState(user, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void EnsureRoleExists(string roleId, string roleName, string description)
        {
            if (!this.GetDbSet<Role>().Any(r => r.Id == roleId))
            {
                this.GetDbSet<Role>().Add(new Role
                {
                    Id = roleId,
                    Name = roleName,
                    Description = description,
                    CreatedTime = DateTime.Now,
                    UpdatedTime = DateTime.Now
                });
                UnitOfWork.SaveChanges();
            }
        }

        public void AddOrganization(Organization organization)
        {
            this.GetDbSet<Organization>().Add(organization);
            UnitOfWork.SaveChanges();
        }

        public void UpdateOrganization(Organization organization)
        {
            this.SetEntityState(organization, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddOrganizationMember(OrganizationMember member)
        {
            this.GetDbSet<OrganizationMember>().Add(member);
            UnitOfWork.SaveChanges();
        }

        public void DeleteOrganizationMember(OrganizationMember member)
        {
            this.GetDbSet<OrganizationMember>().Remove(member);
            UnitOfWork.SaveChanges();
        }

        public void UpdateOrganizationMember(OrganizationMember member)
        {
            this.SetEntityState(member, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }
    }
}
