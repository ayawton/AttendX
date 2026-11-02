using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using Basecode.Data.Repositories;
using System.Linq;

namespace ASI.Basecode.Data.Repositories
{
    public class AttendanceRepository : BaseRepository, IAttendanceRepository
    {
        public AttendanceRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public IQueryable<Attendance> GetAttendances()
        {
            return this.GetDbSet<Attendance>();
        }

        public void Add(Attendance attendance)
        {
            this.GetDbSet<Attendance>().Add(attendance);
            UnitOfWork.SaveChanges();
        }
    }
}
