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
                  CHECK (capacity BETWEEN 1 AND 100000)",

            // ------------------------------------------------ account recovery (security questions)
            @"IF OBJECT_ID(N'dbo.security_questions', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.security_questions (
                      id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_security_questions PRIMARY KEY,
                      code NVARCHAR(50) NOT NULL,
                      question_text NVARCHAR(255) NOT NULL,
                      is_active BIT NOT NULL CONSTRAINT DF_security_questions_active DEFAULT (1),
                      sort_order INT NOT NULL CONSTRAINT DF_security_questions_sort DEFAULT (0),
                      created_time DATETIME2 NOT NULL CONSTRAINT DF_security_questions_created DEFAULT (SYSUTCDATETIME()),
                      updated_time DATETIME2 NOT NULL CONSTRAINT DF_security_questions_updated DEFAULT (SYSUTCDATETIME())
                  );
                  CREATE UNIQUE INDEX UQ_security_questions_code ON dbo.security_questions (code);
                  CREATE INDEX IX_security_questions_active_sort ON dbo.security_questions (is_active, sort_order);
              END",

            @"IF OBJECT_ID(N'dbo.account_security_answers', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.account_security_answers (
                      id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_account_security_answers PRIMARY KEY,
                      account_type NVARCHAR(20) NOT NULL,
                      user_id INT NULL,
                      organization_id INT NULL,
                      question_id INT NOT NULL,
                      answer_hash NVARCHAR(255) NOT NULL,
                      position INT NOT NULL,
                      is_temporary BIT NOT NULL CONSTRAINT DF_account_security_answers_temp DEFAULT (0),
                      created_time DATETIME2 NOT NULL CONSTRAINT DF_account_security_answers_created DEFAULT (SYSUTCDATETIME()),
                      updated_time DATETIME2 NOT NULL CONSTRAINT DF_account_security_answers_updated DEFAULT (SYSUTCDATETIME()),
                      CONSTRAINT CK_account_security_answers_account CHECK (
                          (account_type = N'User' AND user_id IS NOT NULL AND organization_id IS NULL)
                          OR (account_type = N'Organization' AND organization_id IS NOT NULL AND user_id IS NULL)),
                      CONSTRAINT FK_account_security_answers_question FOREIGN KEY (question_id) REFERENCES dbo.security_questions (id),
                      CONSTRAINT FK_account_security_answers_user FOREIGN KEY (user_id) REFERENCES dbo.users (id),
                      CONSTRAINT FK_account_security_answers_organization FOREIGN KEY (organization_id) REFERENCES dbo.organizations (id)
                  );
                  CREATE INDEX IX_account_security_answers_user ON dbo.account_security_answers (account_type, user_id);
                  CREATE INDEX IX_account_security_answers_org ON dbo.account_security_answers (account_type, organization_id);
              END",

            @"IF OBJECT_ID(N'dbo.password_reset_requests', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.password_reset_requests (
                      id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_password_reset_requests PRIMARY KEY,
                      account_type NVARCHAR(20) NOT NULL,
                      user_id INT NULL,
                      organization_id INT NULL,
                      proposed_password NVARCHAR(255) NOT NULL,
                      questions_verified BIT NOT NULL CONSTRAINT DF_password_reset_requests_verified DEFAULT (0),
                      reference_code NVARCHAR(20) NOT NULL,
                      status NVARCHAR(20) NOT NULL CONSTRAINT DF_password_reset_requests_status DEFAULT (N'Pending'),
                      request_note NVARCHAR(500) NULL,
                      requested_time DATETIME2 NOT NULL CONSTRAINT DF_password_reset_requests_requested DEFAULT (SYSUTCDATETIME()),
                      expires_time DATETIME2 NOT NULL,
                      reviewed_by INT NULL,
                      reviewed_time DATETIME2 NULL,
                      review_note NVARCHAR(500) NULL,
                      created_time DATETIME2 NOT NULL CONSTRAINT DF_password_reset_requests_created DEFAULT (SYSUTCDATETIME()),
                      updated_time DATETIME2 NOT NULL CONSTRAINT DF_password_reset_requests_updated DEFAULT (SYSUTCDATETIME()),
                      CONSTRAINT CK_password_reset_requests_account CHECK (
                          (account_type = N'User' AND user_id IS NOT NULL AND organization_id IS NULL)
                          OR (account_type = N'Organization' AND organization_id IS NOT NULL AND user_id IS NULL)),
                      CONSTRAINT CK_password_reset_requests_status CHECK (
                          status IN (N'Pending', N'Approved', N'Rejected', N'Completed', N'Expired', N'Cancelled', N'Superseded')),
                      CONSTRAINT FK_password_reset_requests_user FOREIGN KEY (user_id) REFERENCES dbo.users (id),
                      CONSTRAINT FK_password_reset_requests_organization FOREIGN KEY (organization_id) REFERENCES dbo.organizations (id),
                      CONSTRAINT FK_password_reset_requests_reviewer FOREIGN KEY (reviewed_by) REFERENCES dbo.users (id)
                  );
                  CREATE UNIQUE INDEX UQ_password_reset_requests_reference ON dbo.password_reset_requests (reference_code);
                  CREATE INDEX IX_password_reset_requests_status ON dbo.password_reset_requests (status, requested_time DESC);
                  CREATE INDEX IX_password_reset_requests_user ON dbo.password_reset_requests (account_type, user_id);
                  CREATE INDEX IX_password_reset_requests_org ON dbo.password_reset_requests (account_type, organization_id);
              END",

            @"IF OBJECT_ID(N'dbo.password_reset_attempts', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.password_reset_attempts (
                      id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_password_reset_attempts PRIMARY KEY,
                      account_type NVARCHAR(20) NOT NULL,
                      user_id INT NULL,
                      organization_id INT NULL,
                      failed_count INT NOT NULL CONSTRAINT DF_password_reset_attempts_failed DEFAULT (0),
                      locked_until DATETIME2 NULL,
                      updated_time DATETIME2 NOT NULL CONSTRAINT DF_password_reset_attempts_updated DEFAULT (SYSUTCDATETIME())
                  );
                  CREATE UNIQUE INDEX UQ_password_reset_attempts_account
                      ON dbo.password_reset_attempts (account_type, user_id, organization_id);
              END",

            // Curated recovery questions. The codes are stable so the legacy backfill can reuse them.
            @"IF OBJECT_ID(N'dbo.security_questions', N'U') IS NOT NULL
              BEGIN
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'first_pet')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'first_pet', N'What was the name of your first pet?', 1, 10);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'childhood_street')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'childhood_street', N'What was the name of the street you grew up on?', 1, 20);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'first_phone')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'first_phone', N'What was the make and model of your first phone?', 1, 30);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'first_teacher')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'first_teacher', N'What was the name of your first elementary school teacher?', 1, 40);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'family_nickname')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'family_nickname', N'What nickname does your family use for you?', 1, 50);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'first_concert')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'first_concert', N'What was the first concert you attended?', 1, 60);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'childhood_friend')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'childhood_friend', N'What was the name of your childhood best friend?', 1, 70);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'first_job')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'first_job', N'What was the name of the company at your first job?', 1, 80);
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_founding_adviser')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_founding_adviser', N'What secret recovery passphrase was agreed upon by your executive board for this account?', 1, 110)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What secret recovery passphrase was agreed upon by your executive board for this account?' WHERE code = N'org_founding_adviser';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_charter_year')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_charter_year', N'What are the last four digits of the primary officer''s personal emergency contact number?', 1, 120)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What are the last four digits of the primary officer''s personal emergency contact number?' WHERE code = N'org_charter_year';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_first_president')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_first_president', N'What was the private childhood nickname of the officer who registered this organization account?', 1, 130)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What was the private childhood nickname of the officer who registered this organization account?' WHERE code = N'org_first_president';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_headquarters_room')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_headquarters_room', N'What internal passphrase or code word do your officers use to verify official board requests?', 1, 140)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What internal passphrase or code word do your officers use to verify official board requests?' WHERE code = N'org_headquarters_room';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_flagship_event')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_flagship_event', N'What is the mother''s maiden name of the organization''s current finance officer or treasurer?', 1, 150)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What is the mother''s maiden name of the organization''s current finance officer or treasurer?' WHERE code = N'org_flagship_event';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_motto_slogan')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_motto_slogan', N'What was the name of the first pet of the officer who created this organization account?', 1, 160)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What was the name of the first pet of the officer who created this organization account?' WHERE code = N'org_motto_slogan';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_accreditation_code')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_accreditation_code', N'What are the last four digits of your organization''s private treasury or bank account number?', 1, 170)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What are the last four digits of your organization''s private treasury or bank account number?' WHERE code = N'org_accreditation_code';
                  IF NOT EXISTS (SELECT 1 FROM dbo.security_questions WHERE code = N'org_founding_department')
                      INSERT INTO dbo.security_questions (code, question_text, is_active, sort_order)
                      VALUES (N'org_founding_department', N'What private recovery keyword was chosen with your faculty adviser during account setup?', 1, 180)
                  ELSE UPDATE dbo.security_questions SET question_text = N'What private recovery keyword was chosen with your faculty adviser during account setup?' WHERE code = N'org_founding_department';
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
