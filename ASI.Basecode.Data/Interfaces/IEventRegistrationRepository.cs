using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IEventRegistrationRepository
    {
        /// <summary>All registrations with the event, its organization and the attendance record loaded.</summary>
        IQueryable<EventRegistration> GetRegistrations();

        /// <summary>Registrations without any related data loaded (cheap counting queries).</summary>
        IQueryable<EventRegistration> GetRegistrationsLight();

        void Add(EventRegistration registration);

        /// <summary>Persists changes made to tracked registrations.</summary>
        void Save();
    }
}
