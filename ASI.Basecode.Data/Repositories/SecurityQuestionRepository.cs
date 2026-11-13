using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class SecurityQuestionRepository : BaseRepository, ISecurityQuestionRepository
    {
        public SecurityQuestionRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<SecurityQuestion> GetQuestions()
        {
            return this.GetDbSet<SecurityQuestion>();
        }

        public IQueryable<AccountSecurityAnswer> GetAnswers()
        {
            return this.GetDbSet<AccountSecurityAnswer>().Include(a => a.Question);
        }

        public IQueryable<PasswordResetRequest> GetResetRequests()
        {
            return this.GetDbSet<PasswordResetRequest>()
                .Include(r => r.User)
                .Include(r => r.Organization)
                .Include(r => r.ReviewedByNavigation);
        }

        public IQueryable<PasswordResetAttempt> GetAttempts()
        {
            return this.GetDbSet<PasswordResetAttempt>();
        }

        public void AddAnswer(AccountSecurityAnswer answer)
        {
            this.GetDbSet<AccountSecurityAnswer>().Add(answer);
            UnitOfWork.SaveChanges();
        }

        public void AddAnswers(IEnumerable<AccountSecurityAnswer> answers)
        {
            var list = answers?.ToList() ?? new List<AccountSecurityAnswer>();
            if (list.Count == 0)
            {
                return;
            }

            this.GetDbSet<AccountSecurityAnswer>().AddRange(list);
            UnitOfWork.SaveChanges();
        }

        public void UpdateAnswer(AccountSecurityAnswer answer)
        {
            this.SetEntityState(answer, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void RemoveAnswers(IEnumerable<AccountSecurityAnswer> answers)
        {
            var list = answers?.ToList() ?? new List<AccountSecurityAnswer>();
            if (list.Count == 0)
            {
                return;
            }

            this.GetDbSet<AccountSecurityAnswer>().RemoveRange(list);
            UnitOfWork.SaveChanges();
        }

        public void AddResetRequest(PasswordResetRequest request)
        {
            this.GetDbSet<PasswordResetRequest>().Add(request);
            UnitOfWork.SaveChanges();
        }

        public void UpdateResetRequest(PasswordResetRequest request)
        {
            this.SetEntityState(request, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void AddAttempt(PasswordResetAttempt attempt)
        {
            this.GetDbSet<PasswordResetAttempt>().Add(attempt);
            UnitOfWork.SaveChanges();
        }

        public void UpdateAttempt(PasswordResetAttempt attempt)
        {
            this.SetEntityState(attempt, EntityState.Modified);
            UnitOfWork.SaveChanges();
        }

        public void Save()
        {
            UnitOfWork.SaveChanges();
        }
    }
}
