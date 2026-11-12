USE [master];
GO

-- 1. DROP EXISTING DATABASE IF PRESENT
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'attendx_db')
BEGIN
    ALTER DATABASE [attendx_db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [attendx_db];
END
GO

-- 2. CREATE FRESH DATABASE
CREATE DATABASE [attendx_db];
GO

ALTER DATABASE [attendx_db] SET COMPATIBILITY_LEVEL = 170;
GO
ALTER DATABASE [attendx_db] SET AUTO_CLOSE OFF;
GO
ALTER DATABASE [attendx_db] SET AUTO_UPDATE_STATISTICS ON;
GO
ALTER DATABASE [attendx_db] SET RECOVERY SIMPLE;
GO
ALTER DATABASE [attendx_db] SET MULTI_USER;
GO

USE [attendx_db];
GO

-- 3. TABLES
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

CREATE TABLE [dbo].[roles](
	[id] [varchar](50) NOT NULL,
	[name] [nvarchar](50) NOT NULL,
	[description] [nvarchar](255) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_roles_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_roles_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_roles] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_roles_name] UNIQUE NONCLUSTERED ([name] ASC)
);
GO

CREATE TABLE [dbo].[users](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[user_id] [varchar](50) NOT NULL,
	[student_number] [nvarchar](50) NULL,
	[first_name] [nvarchar](100) NOT NULL,
	[last_name] [nvarchar](100) NOT NULL,
	[email] [nvarchar](150) NOT NULL,
	[password_hash] [nvarchar](255) NOT NULL,
	[status] [nvarchar](20) NOT NULL CONSTRAINT [DF_users_status] DEFAULT ('Active'),
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_users_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_users_updated_time] DEFAULT (sysutcdatetime()),
	[program] [nvarchar](150) NULL,
	[phone_number] [nvarchar](30) NULL,
	[academic_program] [nvarchar](100) NULL,
	[avatar_url] [nvarchar](255) NULL,
    CONSTRAINT [PK_users] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_users_email] UNIQUE NONCLUSTERED ([email] ASC),
    CONSTRAINT [UQ_users_student_number] UNIQUE NONCLUSTERED ([student_number] ASC)
);
GO

CREATE TABLE [dbo].[organizations](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[name] [nvarchar](150) NOT NULL,
	[description] [nvarchar](max) NULL,
	[logo_url] [nvarchar](255) NULL,
	[status] [nvarchar](20) NOT NULL CONSTRAINT [DF_organizations_status] DEFAULT ('Active'),
	[rejection_reason] [nvarchar](max) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_organizations_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_organizations_updated_time] DEFAULT (sysutcdatetime()),
	[organization_id] [nvarchar](50) NULL,
	[course] [nvarchar](150) NULL,
	[contact_email] [nvarchar](150) NULL,
	[password_hash] [nvarchar](255) NULL,
	[admin_first_name] [nvarchar](100) NULL,
	[admin_last_name] [nvarchar](100) NULL,
    CONSTRAINT [PK_organizations] PRIMARY KEY CLUSTERED ([id] ASC)
);
GO

CREATE TABLE [dbo].[organization_members](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[organization_id] [int] NOT NULL,
	[user_id] [int] NOT NULL,
	[member_role] [nvarchar](50) NOT NULL CONSTRAINT [DF_org_members_role] DEFAULT ('Member'),
	[status] [nvarchar](20) NOT NULL CONSTRAINT [DF_org_members_status] DEFAULT ('Active'),
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_organization_members_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_organization_members_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_organization_members] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_org_user] UNIQUE NONCLUSTERED ([organization_id] ASC, [user_id] ASC)
);
GO

CREATE TABLE [dbo].[events](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[organization_id] [int] NOT NULL,
	[title] [nvarchar](200) NOT NULL,
	[description] [nvarchar](max) NULL,
	[poster_url] [nvarchar](255) NULL,
	[venue] [nvarchar](200) NOT NULL,
	[start_time] [datetime2](7) NOT NULL,
	[end_time] [datetime2](7) NOT NULL,
	[registration_deadline] [datetime2](7) NOT NULL,
	[capacity] [int] NOT NULL,
	[event_qr_code] [nvarchar](100) NULL,
	[status] [nvarchar](30) NOT NULL CONSTRAINT [DF_events_status] DEFAULT ('Draft'),
	[cancellation_reason] [nvarchar](max) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_events_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_events_updated_time] DEFAULT (sysutcdatetime()),
	[category] [nvarchar](50) NULL,
	[allow_waitlist] [bit] NOT NULL CONSTRAINT [DF_events_allow_waitlist] DEFAULT ((0)),
	[agenda] [nvarchar](max) NULL,
    CONSTRAINT [PK_events] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_events_event_qr_code] UNIQUE NONCLUSTERED ([event_qr_code] ASC)
);
GO

CREATE TABLE [dbo].[event_registrations](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[event_id] [int] NOT NULL,
	[student_id] [int] NOT NULL,
	[individual_qr_code] [nvarchar](100) NULL,
	[status] [nvarchar](20) NOT NULL CONSTRAINT [DF_registrations_status] DEFAULT ('Registered'),
	[waitlist_position] [int] NULL,
	[cancelled_at] [datetime2](7) NULL,
	[cancellation_reason] [nvarchar](max) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_event_registrations_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_event_registrations_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_event_registrations] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_event_student] UNIQUE NONCLUSTERED ([event_id] ASC, [student_id] ASC),
    CONSTRAINT [UQ_registrations_individual_qr_code] UNIQUE NONCLUSTERED ([individual_qr_code] ASC)
);
GO

CREATE TABLE [dbo].[attendances](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[registration_id] [int] NOT NULL,
	[event_id] [int] NOT NULL,
	[student_id] [int] NOT NULL,
	[check_in_time] [datetime2](7) NOT NULL CONSTRAINT [DF_attendances_check_in_time] DEFAULT (sysutcdatetime()),
	[attendance_method] [nvarchar](30) NOT NULL,
	[status] [nvarchar](20) NOT NULL CONSTRAINT [DF_attendances_status] DEFAULT ('Present'),
	[notes] [nvarchar](max) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_attendances_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_attendances_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_attendances] PRIMARY KEY CLUSTERED ([id] ASC),
    CONSTRAINT [UQ_attendances_registration] UNIQUE NONCLUSTERED ([registration_id] ASC)
);
GO

CREATE TABLE [dbo].[attendance_modification_logs](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[attendance_id] [int] NOT NULL,
	[previous_status] [nvarchar](20) NOT NULL,
	[new_status] [nvarchar](20) NOT NULL,
	[reason] [nvarchar](max) NOT NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_attendance_modification_logs_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_attendance_modification_logs_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_attendance_modification_logs] PRIMARY KEY CLUSTERED ([id] ASC)
);
GO

CREATE TABLE [dbo].[activity_logs](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[module] [nvarchar](50) NOT NULL,
	[action] [nvarchar](50) NOT NULL,
	[record_id] [int] NOT NULL,
	[details] [nvarchar](max) NULL,
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_activity_logs_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_activity_logs_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_activity_logs] PRIMARY KEY CLUSTERED ([id] ASC)
);
GO

CREATE TABLE [dbo].[notifications](
	[id] [int] IDENTITY(1,1) NOT NULL,
	[user_id] [int] NOT NULL,
	[event_id] [int] NULL,
	[title] [nvarchar](150) NOT NULL,
	[message] [nvarchar](max) NOT NULL,
	[type] [nvarchar](50) NOT NULL,
	[is_read] [bit] NOT NULL CONSTRAINT [DF_notifications_is_read] DEFAULT ((0)),
	[created_by] [int] NULL,
	[created_time] [datetime2](7) NOT NULL CONSTRAINT [DF_notifications_created_time] DEFAULT (sysutcdatetime()),
	[updated_by] [int] NULL,
	[updated_time] [datetime2](7) NOT NULL CONSTRAINT [DF_notifications_updated_time] DEFAULT (sysutcdatetime()),
    CONSTRAINT [PK_notifications] PRIMARY KEY CLUSTERED ([id] ASC)
);
GO

-- 4. CONSTRAINTS & RELATIONSHIPS
ALTER TABLE [dbo].[users] WITH CHECK ADD CONSTRAINT [FK_users_roles] FOREIGN KEY([user_id]) REFERENCES [dbo].[roles] ([id]);
ALTER TABLE [dbo].[users] CHECK CONSTRAINT [FK_users_roles];
ALTER TABLE [dbo].[users] WITH CHECK ADD CONSTRAINT [CK_users_status] CHECK ([status] IN ('Active', 'Inactive', 'Deactivated'));
ALTER TABLE [dbo].[users] CHECK CONSTRAINT [CK_users_status];

ALTER TABLE [dbo].[organizations] WITH CHECK ADD CONSTRAINT [CK_organizations_status] CHECK ([status] IN ('Pending', 'Active', 'Inactive', 'Declined'));
ALTER TABLE [dbo].[organizations] CHECK CONSTRAINT [CK_organizations_status];

ALTER TABLE [dbo].[organization_members] WITH CHECK ADD CONSTRAINT [FK_org_members_organizations] FOREIGN KEY([organization_id]) REFERENCES [dbo].[organizations] ([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[organization_members] CHECK CONSTRAINT [FK_org_members_organizations];
ALTER TABLE [dbo].[organization_members] WITH CHECK ADD CONSTRAINT [FK_org_members_users] FOREIGN KEY([user_id]) REFERENCES [dbo].[users] ([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[organization_members] CHECK CONSTRAINT [FK_org_members_users];
ALTER TABLE [dbo].[organization_members] WITH CHECK ADD CONSTRAINT [CK_org_members_role] CHECK ([member_role] IN ('Member', 'Staff', 'Officer', 'Admin'));
ALTER TABLE [dbo].[organization_members] CHECK CONSTRAINT [CK_org_members_role];
ALTER TABLE [dbo].[organization_members] WITH CHECK ADD CONSTRAINT [CK_org_members_status] CHECK ([status] IN ('Active', 'Inactive'));
ALTER TABLE [dbo].[organization_members] CHECK CONSTRAINT [CK_org_members_status];

ALTER TABLE [dbo].[events] WITH CHECK ADD CONSTRAINT [FK_events_organizations] FOREIGN KEY([organization_id]) REFERENCES [dbo].[organizations] ([id]);
ALTER TABLE [dbo].[events] CHECK CONSTRAINT [FK_events_organizations];
ALTER TABLE [dbo].[events] WITH CHECK ADD CONSTRAINT [CK_events_capacity] CHECK ([capacity] > 0);
ALTER TABLE [dbo].[events] CHECK CONSTRAINT [CK_events_capacity];
ALTER TABLE [dbo].[events] WITH CHECK ADD CONSTRAINT [CK_events_status] CHECK ([status] IN ('Draft', 'Published', 'Registration Open', 'Registration Closed', 'Ongoing', 'Completed', 'Cancelled'));
ALTER TABLE [dbo].[events] CHECK CONSTRAINT [CK_events_status];

ALTER TABLE [dbo].[event_registrations] WITH CHECK ADD CONSTRAINT [FK_registrations_events] FOREIGN KEY([event_id]) REFERENCES [dbo].[events] ([id]);
ALTER TABLE [dbo].[event_registrations] CHECK CONSTRAINT [FK_registrations_events];
ALTER TABLE [dbo].[event_registrations] WITH CHECK ADD CONSTRAINT [FK_registrations_users] FOREIGN KEY([student_id]) REFERENCES [dbo].[users] ([id]);
ALTER TABLE [dbo].[event_registrations] CHECK CONSTRAINT [FK_registrations_users];
ALTER TABLE [dbo].[event_registrations] WITH CHECK ADD CONSTRAINT [CK_registrations_status] CHECK ([status] IN ('Registered', 'Confirmed', 'Waitlisted', 'Cancelled'));
ALTER TABLE [dbo].[event_registrations] CHECK CONSTRAINT [CK_registrations_status];

ALTER TABLE [dbo].[attendances] WITH CHECK ADD CONSTRAINT [FK_attendances_registrations] FOREIGN KEY([registration_id]) REFERENCES [dbo].[event_registrations] ([id]);
ALTER TABLE [dbo].[attendances] CHECK CONSTRAINT [FK_attendances_registrations];
ALTER TABLE [dbo].[attendances] WITH CHECK ADD CONSTRAINT [FK_attendances_events] FOREIGN KEY([event_id]) REFERENCES [dbo].[events] ([id]);
ALTER TABLE [dbo].[attendances] CHECK CONSTRAINT [FK_attendances_events];
ALTER TABLE [dbo].[attendances] WITH CHECK ADD CONSTRAINT [FK_attendances_student] FOREIGN KEY([student_id]) REFERENCES [dbo].[users] ([id]);
ALTER TABLE [dbo].[attendances] CHECK CONSTRAINT [FK_attendances_student];
ALTER TABLE [dbo].[attendances] WITH CHECK ADD CONSTRAINT [CK_attendances_method] CHECK ([attendance_method] IN ('Manual', 'Event_QR', 'Individual_QR'));
ALTER TABLE [dbo].[attendances] CHECK CONSTRAINT [CK_attendances_method];
ALTER TABLE [dbo].[attendances] WITH CHECK ADD CONSTRAINT [CK_attendances_status] CHECK ([status] IN ('Present', 'Late', 'Absent', 'Excused'));
ALTER TABLE [dbo].[attendances] CHECK CONSTRAINT [CK_attendances_status];

ALTER TABLE [dbo].[attendance_modification_logs] WITH CHECK ADD CONSTRAINT [FK_mod_logs_attendances] FOREIGN KEY([attendance_id]) REFERENCES [dbo].[attendances] ([id]);
ALTER TABLE [dbo].[attendance_modification_logs] CHECK CONSTRAINT [FK_mod_logs_attendances];

ALTER TABLE [dbo].[notifications] WITH CHECK ADD CONSTRAINT [FK_notifications_users] FOREIGN KEY([user_id]) REFERENCES [dbo].[users] ([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[notifications] CHECK CONSTRAINT [FK_notifications_users];
ALTER TABLE [dbo].[notifications] WITH CHECK ADD CONSTRAINT [FK_notifications_events] FOREIGN KEY([event_id]) REFERENCES [dbo].[events] ([id]) ON DELETE SET NULL;
ALTER TABLE [dbo].[notifications] CHECK CONSTRAINT [FK_notifications_events];

ALTER TABLE [dbo].[activity_logs] WITH CHECK ADD CONSTRAINT [FK_activity_logs_created_by] FOREIGN KEY([created_by]) REFERENCES [dbo].[users] ([id]);
ALTER TABLE [dbo].[activity_logs] CHECK CONSTRAINT [FK_activity_logs_created_by];
GO

-- Audit indexes used by the Activity Log and Attendance Modification history screens.
CREATE NONCLUSTERED INDEX [IX_activity_logs_created_time] ON [dbo].[activity_logs] ([created_time] DESC, [id] DESC);
CREATE NONCLUSTERED INDEX [IX_activity_logs_module] ON [dbo].[activity_logs] ([module], [created_time] DESC);
CREATE NONCLUSTERED INDEX [IX_mod_logs_attendance_id] ON [dbo].[attendance_modification_logs] ([attendance_id], [created_time] DESC);
GO

ALTER TABLE [dbo].[attendance_modification_logs] WITH NOCHECK ADD CONSTRAINT [FK_attendance_modification_logs_created_by] FOREIGN KEY([created_by]) REFERENCES [dbo].[users] ([id]);
GO

-- 5. SEED INITIAL DATA
INSERT INTO [dbo].[roles] ([id], [name], [description]) VALUES
(N'Admin', N'Admin', N'Administrator Role'),
(N'Student', N'Student', N'Student Role'),
(N'Officer', N'Officer', N'Officer Role'),
(N'Organizer', N'Organizer', N'Course organization administrator account'),
(N'Staff', N'Staff', N'Student granted organization staff permissions');
GO

SET IDENTITY_INSERT [dbo].[users] ON;
INSERT INTO [dbo].[users] ([id], [user_id], [student_number], [first_name], [last_name], [email], [password_hash], [status], [phone_number], [academic_program]) VALUES
(2, N'Student', N'2024-00123', N'Anton', N'Cruz', N'anton.cruz@university.edu', N'val7y+TYrn1BgwyjGz2wxQ==', N'Active', NULL, NULL),
(3, N'Student', N'18991216', N'Shawn Levi', N'Godinez', N'godinezshawnlevi@gmail.com', N'CbP8SRNw8gvqP3j+MFY9Yg==', N'Active', NULL, NULL),
(4, N'Student', N'18991217', N'Dennis', N'Cabahug', N'denniscabahug@gmailc.om', N'h6uJhX8t6ePBcAEF4ehmYQ==', N'Active', NULL, NULL),
(5, N'Student', N'18972141', N'Antonio', N'Lentejas', N'alentejas668@gmail.com', N'cfbzqSaSYr14cybYqE08uw==', N'Active', N'09053040316', N'Bachelors of Science in Computer Science'),
(7, N'Student', N'123123123', N'Xian', N'Lines', N'xianreel@gmail.com', N'cfbzqSaSYr14cybYqE08uw==', N'Active', NULL, NULL);
SET IDENTITY_INSERT [dbo].[users] OFF;
GO

SET IDENTITY_INSERT [dbo].[organizations] ON;
INSERT INTO [dbo].[organizations] ([id], [name], [description], [status], [organization_id], [course], [contact_email], [password_hash], [admin_first_name], [admin_last_name]) VALUES
(1, N'TrishTonOrg', N'The orange', N'Active', NULL, NULL, NULL, NULL, NULL, NULL),
(2, N'TrishaLoveAnton', N'Ex ko sha', N'Inactive', NULL, NULL, NULL, NULL, NULL, NULL),
(3, N'ZHsh', N'asdhu', N'Active', NULL, NULL, NULL, NULL, NULL, NULL),
(4, N'Philippine Society of Information Technology Students', N'BSCS and BSIT Sub Org', N'Active', N'ORG-BSCS-1004', N'Bachelor of Science in Computer Science', N'jamigable@gmail.com', N'cfbzqSaSYr14cybYqE08uw==', N'John Maxim', N'Amigable');
SET IDENTITY_INSERT [dbo].[organizations] OFF;
GO

SET IDENTITY_INSERT [dbo].[organization_members] ON;
INSERT INTO [dbo].[organization_members] ([id], [organization_id], [user_id], [member_role], [status]) VALUES
(2, 4, 7, N'Member', N'Active'),
(3, 4, 5, N'Member', N'Active');
SET IDENTITY_INSERT [dbo].[organization_members] OFF;
GO

SET IDENTITY_INSERT [dbo].[events] ON;
INSERT INTO [dbo].[events] ([id], [organization_id], [title], [description], [venue], [start_time], [end_time], [registration_deadline], [capacity], [event_qr_code], [status], [category], [allow_waitlist]) VALUES
(1, 4, N'Pacucoa Orientation', N'Orientation event', N'CBE Function Hall', '2026-11-06 09:00:00', '2026-11-06 17:00:00', '2026-11-05 18:00:00', 100, N'EVT-4-0AF43263', N'Ongoing', N'Academic', 0);
SET IDENTITY_INSERT [dbo].[events] OFF;
GO

SET IDENTITY_INSERT [dbo].[event_registrations] ON;
INSERT INTO [dbo].[event_registrations] ([id], [event_id], [student_id], [individual_qr_code], [status], [cancelled_at], [cancellation_reason], [created_by]) VALUES
(1, 1, 5, N'PASS-1-5-3625C3', N'Cancelled', '2026-11-02 21:01:10.710', N'Cancelled by student', 5);
SET IDENTITY_INSERT [dbo].[event_registrations] OFF;
GO

SET IDENTITY_INSERT [dbo].[notifications] ON;
INSERT INTO [dbo].[notifications] ([id], [user_id], [event_id], [title], [message], [type], [is_read]) VALUES
(1, 5, 1, N'Registration cancelled', N'Your registration for Pacucoa Orientation was cancelled.', N'Cancellation', 1);
SET IDENTITY_INSERT [dbo].[notifications] OFF;
GO

PRINT 'Database attendx_db recreated and seeded successfully!';
