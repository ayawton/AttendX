using System;
using Microsoft.EntityFrameworkCore;

namespace ASI.Basecode.Data.Interfaces
{
    /// <summary>
    /// A database transaction started through the unit of work.
    /// Dispose without calling <see cref="Commit"/> to roll back.
    /// </summary>
    public interface IUnitOfWorkTransaction : IDisposable
    {
        void Commit();
    }

    /// <summary>
    /// Unit of Work Interface
    /// </summary>
    public interface IUnitOfWork
    {
        /// <summary>
        /// Gets the database context
        /// </summary>
        /// <value>
        /// The database.
        /// </value>
        DbContext Database { get; }

        /// <summary>
        /// Saves the changes to database
        /// </summary>
        void SaveChanges();

        /// <summary>
        /// Starts a serializable transaction (used where a capacity check and an insert must not interleave).
        /// </summary>
        IUnitOfWorkTransaction BeginTransaction();
    }
}
