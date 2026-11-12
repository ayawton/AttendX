using System;
using System.Collections.Generic;
using System.Linq;
using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;

namespace ASI.Basecode.Tests
{
    /// <summary>In-memory stand-in for dbo.activity_logs.</summary>
    public class FakeActivityLogRepository : IActivityLogRepository
    {
        public List<ActivityLog> Logs { get; } = new List<ActivityLog>();

        /// <summary>Set to true to simulate a database failure while writing an audit row.</summary>
        public bool ThrowOnAdd { get; set; }

        public IQueryable<ActivityLog> GetActivityLogs() => Logs.AsQueryable();

        public void AddActivityLog(ActivityLog log)
        {
            if (ThrowOnAdd)
            {
                throw new InvalidOperationException("Audit database is unavailable.");
            }

            if (log.Id == 0)
            {
                log.Id = Logs.Count + 1;
            }

            Logs.Add(log);
        }
    }
}
