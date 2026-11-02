using System;
using System.Data;
using ASI.Basecode.Data.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ASI.Basecode.Data
{

    /// <summary>
    /// Unit of Work Implementation
    /// </summary>
    public class UnitOfWork : IUnitOfWork, IDisposable
    {
        /// <summary>
        /// Gets the database context
        /// </summary>
        public DbContext Database { get; private set; }

        /// <summary>
        /// Initializes a new instance of the UnitOfWork class.
        /// </summary>
        /// <param name="serviceContext">The service context.</param>
        public UnitOfWork(AttendxDbContext serviceContext)
        {
            Database = serviceContext;
        }

        /// <summary>
        /// Saves the changes to database
        /// </summary>
        public void SaveChanges()
        {
            Database.SaveChanges();
        }

        /// <summary>
        /// Starts a serializable transaction.
        /// </summary>
        public IUnitOfWorkTransaction BeginTransaction()
        {
            return new EfTransaction(Database.Database.BeginTransaction(IsolationLevel.Serializable));
        }

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            Database.Dispose();
        }

        private sealed class EfTransaction : IUnitOfWorkTransaction
        {
            private readonly IDbContextTransaction _transaction;

            public EfTransaction(IDbContextTransaction transaction)
            {
                _transaction = transaction;
            }

            public void Commit() => _transaction.Commit();

            public void Dispose() => _transaction.Dispose();
        }
    }
}
