using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface INotificationRepository
    {
        IQueryable<Notification> GetNotifications();

        void Add(Notification notification);

        /// <summary>Persists changes made to tracked notifications.</summary>
        void Save();
    }
}
