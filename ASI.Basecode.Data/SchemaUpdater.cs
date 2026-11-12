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
    ///   - dbo.activity_logs / dbo.attendance_modification_logs: nullable actors, audit indexes and integrity guards
    ///   - protected event/registration/attendance foreign keys no longer cascade deletes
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

            // ---------------------------------------------------------------- audit & security
            // Organization accounts have no dbo.users row, so audit actors must be nullable.
            @"IF OBJECT_ID(N'dbo.attendance_modification_logs', N'U') IS NOT NULL
                  AND EXISTS (SELECT 1 FROM sys.columns
                              WHERE object_id = OBJECT_ID(N'dbo.attendance_modification_logs')
                                AND name = N'created_by' AND is_nullable = 0)
                  ALTER TABLE dbo.attendance_modification_logs ALTER COLUMN created_by INT NULL",

            @"IF OBJECT_ID(N'dbo.activity_logs', N'U') IS NOT NULL
                  AND EXISTS (SELECT 1 FROM sys.columns
                              WHERE object_id = OBJECT_ID(N'dbo.activity_logs')
                                AND name = N'created_by' AND is_nullable = 0)
                  ALTER TABLE dbo.activity_logs ALTER COLUMN created_by INT NULL",

            // Keep the audit trail reachable when a user account is deactivated (the row is never deleted).
            @"IF OBJECT_ID(N'dbo.attendance_modification_logs', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                                  WHERE name = N'FK_attendance_modification_logs_created_by')
                  ALTER TABLE dbo.attendance_modification_logs WITH NOCHECK
                      ADD CONSTRAINT FK_attendance_modification_logs_created_by
                      FOREIGN KEY (created_by) REFERENCES dbo.users (id)",

            @"IF OBJECT_ID(N'dbo.activity_logs', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.activity_logs')
                                    AND name = N'IX_activity_logs_created_time')
                  CREATE NONCLUSTERED INDEX IX_activity_logs_created_time
                      ON dbo.activity_logs (created_time DESC, id DESC)",

            @"IF OBJECT_ID(N'dbo.activity_logs', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.activity_logs')
                                    AND name = N'IX_activity_logs_module')
                  CREATE NONCLUSTERED INDEX IX_activity_logs_module
                      ON dbo.activity_logs (module, created_time DESC)",

            @"IF OBJECT_ID(N'dbo.attendance_modification_logs', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.indexes
                                  WHERE object_id = OBJECT_ID(N'dbo.attendance_modification_logs')
                                    AND name = N'IX_mod_logs_attendance_id')
                  CREATE NONCLUSTERED INDEX IX_mod_logs_attendance_id
                      ON dbo.attendance_modification_logs (attendance_id, created_time DESC)",

            // ---------------------------------------------------- attendance & registration integrity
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
              END",

            // Historical record preservation: an event, registration, attendance row or audit row is never deleted.
            // Replace the scaffolded cascade deletes with NO ACTION so a future delete cannot wipe history.
            @"IF OBJECT_ID(N'dbo.event_registrations', N'U') IS NOT NULL
                  AND EXISTS (SELECT 1 FROM sys.foreign_keys
                              WHERE name = N'FK_registrations_events' AND delete_referential_action_desc = N'CASCADE')
              BEGIN
                  ALTER TABLE dbo.event_registrations DROP CONSTRAINT FK_registrations_events;
                  ALTER TABLE dbo.event_registrations WITH CHECK ADD CONSTRAINT FK_registrations_events
                      FOREIGN KEY (event_id) REFERENCES dbo.events (id);
              END",

            @"IF OBJECT_ID(N'dbo.attendances', N'U') IS NOT NULL
                  AND EXISTS (SELECT 1 FROM sys.foreign_keys
                              WHERE name = N'FK_attendances_registrations' AND delete_referential_action_desc = N'CASCADE')
              BEGIN
                  ALTER TABLE dbo.attendances DROP CONSTRAINT FK_attendances_registrations;
                  ALTER TABLE dbo.attendances WITH CHECK ADD CONSTRAINT FK_attendances_registrations
                      FOREIGN KEY (registration_id) REFERENCES dbo.event_registrations (id);
              END",

            @"IF OBJECT_ID(N'dbo.attendance_modification_logs', N'U') IS NOT NULL
                  AND EXISTS (SELECT 1 FROM sys.foreign_keys
                              WHERE name = N'FK_mod_logs_attendances' AND delete_referential_action_desc = N'CASCADE')
              BEGIN
                  ALTER TABLE dbo.attendance_modification_logs DROP CONSTRAINT FK_mod_logs_attendances;
                  ALTER TABLE dbo.attendance_modification_logs WITH CHECK ADD CONSTRAINT FK_mod_logs_attendances
                      FOREIGN KEY (attendance_id) REFERENCES dbo.attendances (id);
              END",

            // Validation guards at the database level for the values the app writes.
            @"IF OBJECT_ID(N'dbo.attendances', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.attendances')
                                    AND name = N'CK_attendances_status')
              ALTER TABLE dbo.attendances WITH CHECK ADD CONSTRAINT CK_attendances_status
                  CHECK (status IN (N'Present', N'Late', N'Absent', N'Excused'))",

            @"IF OBJECT_ID(N'dbo.attendances', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.attendances')
                                    AND name = N'CK_attendances_method')
              ALTER TABLE dbo.attendances WITH CHECK ADD CONSTRAINT CK_attendances_method
                  CHECK (attendance_method IN (N'Manual', N'Event_QR', N'Individual_QR'))",

            @"IF OBJECT_ID(N'dbo.attendance_modification_logs', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.attendance_modification_logs')
                                    AND name = N'CK_mod_logs_status')
              ALTER TABLE dbo.attendance_modification_logs WITH CHECK ADD CONSTRAINT CK_mod_logs_status
                  CHECK (previous_status IN (N'None', N'Present', N'Late', N'Absent', N'Excused')
                         AND new_status IN (N'Present', N'Late', N'Absent', N'Excused'))",

            @"IF OBJECT_ID(N'dbo.events', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.events')
                                    AND name = N'CK_events_time_range')
              ALTER TABLE dbo.events WITH NOCHECK ADD CONSTRAINT CK_events_time_range
                  CHECK (end_time > start_time AND registration_deadline <= start_time)",

            @"IF OBJECT_ID(N'dbo.events', N'U') IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                                  WHERE parent_object_id = OBJECT_ID(N'dbo.events')
                                    AND name = N'CK_events_capacity_max')
              ALTER TABLE dbo.events WITH NOCHECK ADD CONSTRAINT CK_events_capacity_max
                  CHECK (capacity BETWEEN 1 AND 100000)"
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
