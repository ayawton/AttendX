using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class EventRegistrationRepository : BaseRepository, IEventRegistrationRepository
    {
        public EventRegistrationRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<EventRegistration> GetRegistrations()
        {
            return this.GetDbSet<EventRegistration>()
                .Include(r => r.Event).ThenInclude(e => e.Organization)
                .Include(r => r.Attendance);
        }

        public IQueryable<EventRegistration> GetRegistrationsLight()
        {
            return this.GetDbSet<EventRegistration>();
        }

        public void Add(EventRegistration registration)
        {
            this.GetDbSet<EventRegistration>().Add(registration);
            UnitOfWork.SaveChanges();
        }

        public void Save()
        {
            UnitOfWork.SaveChanges();
        }
    }
}
