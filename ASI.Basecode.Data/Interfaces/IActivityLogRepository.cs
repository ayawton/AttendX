using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    /// <summary>
    /// Append-only access to the audit trail in dbo.activity_logs.
    /// There is intentionally no update or delete operation: audit records are kept forever.
    /// </summary>
    public interface IActivityLogRepository
    {
        IQueryable<ActivityLog> GetActivityLogs();
        void AddActivityLog(ActivityLog log);
    }
}
