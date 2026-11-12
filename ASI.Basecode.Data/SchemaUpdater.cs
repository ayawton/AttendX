using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;

namespace ASI.Basecode.Data
{
    /// <summary>
    /// Brings an existing attendx_db up to the shape the student, organizer, and admin features need, every time the app starts.
    /// Every statement checks first and does nothing when the change is already there, so it is safe to run
    /// repeatedly and on every teammate's machine. It never drops data.
    ///   - dbo.users:  phone_number, academic_program, avatar_url, status check includes Pending & Rejected
    ///   - dbo.organizations: status check includes Pending & Rejected
    ///   - dbo.organization_members: status check includes Pending & Rejected
    ///   - dbo.events: category, agenda; the retired event QR unique index is removed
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
              END",

            // Allow Pending and Rejected statuses on dbo.users for Student Registration Approval (WBS 3.05).
            @"IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.users')
                                    AND definition LIKE N'%Pending%' AND definition LIKE N'%Rejected%')
              BEGIN
                  DECLARE @dropUsers NVARCHAR(MAX) = N'';
                  SELECT @dropUsers = @dropUsers + N'ALTER TABLE dbo.users DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                  FROM sys.check_constraints
                  WHERE parent_object_id = OBJECT_ID(N'dbo.users') AND definition LIKE N'%status%';
                  EXEC (@dropUsers);
                  ALTER TABLE dbo.users WITH CHECK ADD CONSTRAINT CK_users_status
                      CHECK (status IN (N'Pending', N'Active', N'Inactive', N'Rejected', N'Deactivated'));
              END",

            // Allow Pending and Rejected statuses on dbo.organizations for Organization Registration Approval.
            @"IF OBJECT_ID(N'dbo.organizations', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.organizations')
                                    AND definition LIKE N'%Pending%' AND definition LIKE N'%Rejected%')
              BEGIN
                  DECLARE @dropOrgs NVARCHAR(MAX) = N'';
                  SELECT @dropOrgs = @dropOrgs + N'ALTER TABLE dbo.organizations DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                  FROM sys.check_constraints
                  WHERE parent_object_id = OBJECT_ID(N'dbo.organizations') AND definition LIKE N'%status%';
                  EXEC (@dropOrgs);
                  ALTER TABLE dbo.organizations WITH CHECK ADD CONSTRAINT CK_organizations_status
                      CHECK (status IN (N'Pending', N'Active', N'Inactive', N'Rejected'));
              END",

            // Allow Pending and Rejected statuses on dbo.organization_members for Student Registration Approval (WBS 3.05).
            @"IF OBJECT_ID(N'dbo.organization_members', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.organization_members')
                                    AND definition LIKE N'%Pending%' AND definition LIKE N'%Rejected%')
              BEGIN
                  DECLARE @dropOrgMembers NVARCHAR(MAX) = N'';
                  SELECT @dropOrgMembers = @dropOrgMembers + N'ALTER TABLE dbo.organization_members DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                  FROM sys.check_constraints
                  WHERE parent_object_id = OBJECT_ID(N'dbo.organization_members') AND definition LIKE N'%status%';
                  EXEC (@dropOrgMembers);
                  ALTER TABLE dbo.organization_members WITH CHECK ADD CONSTRAINT CK_org_members_status
                      CHECK (status IN (N'Pending', N'Active', N'Inactive', N'Rejected'));
              END",

            // Duplicate check-in and registration guards. These indexes are the last line of defence
            // behind the service checks; TRY/CATCH keeps startup alive if a legacy database already
            // contains duplicate rows.
            @"IF OBJECT_ID(N'dbo.attendances', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.attendances')
                                    AND name = N'UQ_attendances_registration')
              BEGIN
                  BEGIN TRY
                      CREATE UNIQUE NONCLUSTERED INDEX UQ_attendances_registration
                          ON dbo.attendances (registration_id);
                  END TRY
                  BEGIN CATCH
                      PRINT N'UQ_attendances_registration was not created: ' + ERROR_MESSAGE();
                  END CATCH
              END",

            @"IF OBJECT_ID(N'dbo.event_registrations', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.event_registrations')
                                    AND name = N'UQ_event_student')
              BEGIN
                  BEGIN TRY
                      CREATE UNIQUE NONCLUSTERED INDEX UQ_event_student
                          ON dbo.event_registrations (event_id, student_id);
                  END TRY
                  BEGIN CATCH
                      PRINT N'UQ_event_student was not created: ' + ERROR_MESSAGE();
                  END CATCH
              END",

            @"IF OBJECT_ID(N'dbo.event_registrations', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.event_registrations')
                                    AND name = N'UQ_registrations_individual_qr_code')
              BEGIN
                  BEGIN TRY
                      CREATE UNIQUE NONCLUSTERED INDEX UQ_registrations_individual_qr_code
                          ON dbo.event_registrations (individual_qr_code)
                          WHERE individual_qr_code IS NOT NULL;
                  END TRY
                  BEGIN CATCH
                      PRINT N'UQ_registrations_individual_qr_code was not created: ' + ERROR_MESSAGE();
                  END CATCH
              END",

            // Event QR self check-in was removed; events no longer issue their own codes. Drop the old
            // unique index so a legacy event_qr_code column can stay NULL on any number of events.
            @"IF OBJECT_ID(N'dbo.events', N'U') IS NOT NULL
              BEGIN
                  IF EXISTS (SELECT 1 FROM sys.key_constraints
                             WHERE parent_object_id = OBJECT_ID(N'dbo.events')
                               AND name = N'UQ_events_event_qr_code')
                      ALTER TABLE dbo.events DROP CONSTRAINT UQ_events_event_qr_code;
                  ELSE IF EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.events')
                                    AND name = N'UQ_events_event_qr_code')
                      DROP INDEX UQ_events_event_qr_code ON dbo.events;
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
