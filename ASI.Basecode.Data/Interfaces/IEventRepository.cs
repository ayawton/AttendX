using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IEventRepository
    {
        /// <summary>All events with their organization loaded.</summary>
        IQueryable<Event> GetEvents();
    }
}
