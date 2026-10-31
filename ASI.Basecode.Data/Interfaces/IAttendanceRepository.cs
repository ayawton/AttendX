using ASI.Basecode.Data.Models;
using System.Linq;

namespace ASI.Basecode.Data.Interfaces
{
    public interface IAttendanceRepository
    {
        IQueryable<Attendance> GetAttendances();

        void Add(Attendance attendance);
    }
}
