using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;

namespace ASI.Basecode.Data
{
    /// <summary>
    /// Brings an existing attendx_db up to the shape the student features need, every time the app starts.
    /// Every statement checks first and does nothing when the change is already there, so it is safe to run
    /// repeatedly and on every teammate's machine. It never drops data.
    ///   - dbo.users:  phone_number, academic_program, avatar_url
    ///   - dbo.events: category, agenda
    ///   - dbo.event_registrations: the status check accepts Registered, Confirmed, Waitlisted and Cancelled
    /// </summary>
    public static class SchemaUpdater
    {
        private static readonly string[] Statements =
        {
            @"IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.users', N'phone_number') IS NULL
                  ALTER TABLE dbo.users ADD phone_number NVARCHAR(30) NULL",

            @"IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.users', N'academic_program') IS NULL
                  ALTER TABLE dbo.users ADD academic_program NVARCHAR(100) NULL",

            @"IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.users', N'avatar_url') IS NULL
                  ALTER TABLE dbo.users ADD avatar_url NVARCHAR(255) NULL",

            @"IF OBJECT_ID(N'dbo.events', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.events', N'category') IS NULL
                  ALTER TABLE dbo.events ADD category NVARCHAR(30) NOT NULL CONSTRAINT DF_events_category DEFAULT (N'General')",

            @"IF OBJECT_ID(N'dbo.events', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.events', N'agenda') IS NULL
                  ALTER TABLE dbo.events ADD agenda NVARCHAR(MAX) NULL",

            // Replace whatever status check exists on event_registrations by one that accepts all four names,
            // but only when the current check does not already accept them (so repeated runs do nothing).
            @"IF OBJECT_ID(N'dbo.event_registrations', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.event_registrations')
                                    AND definition LIKE N'%Registered%' AND definition LIKE N'%Confirmed%'
                                    AND definition LIKE N'%Waitlisted%' AND definition LIKE N'%Cancelled%')
              BEGIN
                  DECLARE @drop NVARCHAR(MAX) = N'';
                  SELECT @drop = @drop + N'ALTER TABLE dbo.event_registrations DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                  FROM sys.check_constraints
                  WHERE parent_object_id = OBJECT_ID(N'dbo.event_registrations') AND definition LIKE N'%status%';
                  EXEC (@drop);
                  ALTER TABLE dbo.event_registrations WITH CHECK ADD CONSTRAINT CK_registrations_status
                      CHECK (status IN (N'Registered', N'Confirmed', N'Waitlisted', N'Cancelled'));
              END"
        };

        /// <summary>
        /// Applies the changes above. Problems are logged, never thrown, so a database that cannot be reached
        /// shows its normal connection error on the first page instead of stopping the app from starting.
        /// </summary>
        public static void Apply(DbContext context, ILogger logger)
        {
            foreach (var sql in Statements)
            {
                try
                {
                    context.Database.ExecuteSqlRaw(sql);
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "Schema check skipped: {Message}", ex.Message);
                    return;
                }
            }
            logger?.LogInformation("Database schema is up to date for the student features.");
        }
    }
}
