using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class ActivityLogRepository : BaseRepository, IActivityLogRepository
    {
        public ActivityLogRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<ActivityLog> GetActivityLogs()
        {
            return this.GetDbSet<ActivityLog>().Include(l => l.CreatedByNavigation);
        }

        public void AddActivityLog(ActivityLog log)
        {
            this.GetDbSet<ActivityLog>().Add(log);
            UnitOfWork.SaveChanges();
        }
    }
}
