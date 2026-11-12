using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using System;
using System.Linq;

namespace ASI.Basecode.Services.Services
{
    public class AuditService : IAuditService
    {
        private const int MaxCodeLength = 50;

        private readonly IActivityLogRepository _logs;
        private readonly IUserRepository _users;

        public AuditService(IActivityLogRepository logs, IUserRepository users)
        {
            _logs = logs;
            _users = users;
        }

        public void Record(string module, string action, int recordId, string details, int? actorId, string actorLabel = null)
        {
            try
            {
                var now = DateTime.Now;
                var text = (details ?? string.Empty).Trim();
                if (actorId == null && !string.IsNullOrWhiteSpace(actorLabel))
                {
                    text = text.TrimEnd() + (text.Length == 0 ? "" : " ") + $"(actor: {actorLabel.Trim()})";
                }

                _logs.AddActivityLog(new ActivityLog
                {
                    Module = Shorten(module, "System"),
                    Action = Shorten(action, "Updated"),
                    RecordId = recordId,
                    Details = text,
                    CreatedBy = actorId,
                    CreatedTime = now,
                    UpdatedBy = actorId,
                    UpdatedTime = now
                });
            }
            catch (Exception)
            {
                // The change itself is already saved; a failed audit entry must not undo it.
            }
        }

        public void RecordForLogin(string module, string action, int recordId, string details, string loginId, string actorLabel = null)
        {
            Record(module, action, recordId, details, ResolveActorId(loginId), actorLabel);
        }

        public int? ResolveActorId(string loginId)
        {
            if (string.IsNullOrWhiteSpace(loginId))
            {
                return null;
            }

            var key = loginId.Trim();
            return _users.GetUsers()
                .Where(u => u.StudentNumber == key || u.Email == key)
                .Select(u => (int?)u.Id)
                .FirstOrDefault();
        }

        private static string Shorten(string value, string fallback)
        {
            var text = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
            return text.Length <= MaxCodeLength ? text : text.Substring(0, MaxCodeLength);
        }
    }
}
