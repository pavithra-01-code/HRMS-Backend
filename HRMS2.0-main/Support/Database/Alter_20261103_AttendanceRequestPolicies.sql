-- Attendance Request Policies (Regularization / WFH / OD / Hourly Permission)
-- Idempotent: safe to re-run.

IF OBJECT_ID(N'att.AttendanceRequestPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceRequestPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestPolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [RequestType] nvarchar(40) NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsDefault] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsActive] DEFAULT (1),
        [RulesJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_RulesJson] DEFAULT (N'{}'),
        [ReminderJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_ReminderJson] DEFAULT (N'{}'),
        [ApprovalJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_ApprovalJson] DEFAULT (N'{}'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_CreatedDate] DEFAULT (sysutcdatetime()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_AttendanceRequestPolicy_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [UX_att_AttendanceRequestPolicy_Code] UNIQUE ([CompanyId], [RequestType], [Code])
    );
    CREATE INDEX [IX_att_AttendanceRequestPolicy_Company_Type]
        ON [att].[AttendanceRequestPolicy] ([CompanyId], [RequestType], [IsActive]);
END
GO

IF OBJECT_ID(N'att.AttendanceRequestPolicyAssignment', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceRequestPolicyAssignment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestPolicyAssignment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [AttendanceRequestPolicyId] bigint NOT NULL,
        [TargetType] nvarchar(30) NOT NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [EmployeeId] bigint NULL,
        [EmploymentType] nvarchar(50) NULL,
        [Priority] int NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_Priority] DEFAULT (40),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_IsActive] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_CreatedDate] DEFAULT (sysutcdatetime()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_AttendanceRequestPolicyAssignment_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [FK_att_AttendanceRequestPolicyAssignment_Policy]
            FOREIGN KEY ([AttendanceRequestPolicyId]) REFERENCES [att].[AttendanceRequestPolicy]([Id])
    );
    CREATE INDEX [IX_att_AttendanceRequestPolicyAssignment_PolicyId]
        ON [att].[AttendanceRequestPolicyAssignment] ([AttendanceRequestPolicyId]);
END
GO

IF OBJECT_ID(N'att.AttendanceRequestReminderLog', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceRequestReminderLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestReminderLog] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [PolicyId] bigint NULL,
        [RequestType] nvarchar(40) NOT NULL,
        [SourceKey] nvarchar(100) NOT NULL,
        [ReminderKey] nvarchar(80) NOT NULL,
        [AttendanceDate] date NULL,
        [ApplicationDeadlineUtc] datetime2(3) NOT NULL,
        [ScheduledForUtc] datetime2(3) NOT NULL,
        [SentAtUtc] datetime2(3) NULL,
        [Channel] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_Channel] DEFAULT (N'InApp'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_Status] DEFAULT (N'Pending'),
        [RetryCount] int NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_RetryCount] DEFAULT (0),
        [ErrorDetails] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_CreatedDate] DEFAULT (sysutcdatetime()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_AttendanceRequestReminderLog_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [UX_att_AttendanceRequestReminderLog_Idempotent]
            UNIQUE ([CompanyId], [EmployeeId], [RequestType], [SourceKey], [ReminderKey])
    );
END
GO
