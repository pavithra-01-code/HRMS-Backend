-- Idempotent break management tables (also applied by AttendanceSchemaPatchHostedService).
IF OBJECT_ID(N'att.ShiftBreakConfiguration', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[ShiftBreakConfiguration] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_ShiftBreakConfiguration] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [ShiftId] bigint NOT NULL,
        [ConfigurationName] nvarchar(100) NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_ConfigurationName] DEFAULT (N'Default'),
        [BreakName] nvarchar(100) NOT NULL,
        [StartTime] time(0) NOT NULL,
        [EndTime] time(0) NOT NULL,
        [AllowedMinutes] int NOT NULL,
        [GraceMinutes] int NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_GraceMinutes] DEFAULT (0),
        [ApplicableDays] nvarchar(40) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_IsActive] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_CreatedDate] DEFAULT (sysutcdatetime()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_ShiftBreakConfiguration_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [FK_att_ShiftBreakConfiguration_Shift]
            FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift]([Id])
    );
    CREATE INDEX [IX_att_ShiftBreakConfiguration_Company_Shift]
        ON [att].[ShiftBreakConfiguration] ([CompanyId], [ShiftId], [IsActive]);
END
GO

IF OBJECT_ID(N'att.EmployeeBreakLog', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[EmployeeBreakLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_EmployeeBreakLog] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ShiftId] bigint NULL,
        [BreakConfigurationId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [BreakSessionNumber] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_Session] DEFAULT (1),
        [ActualStartUtc] datetime2(3) NOT NULL,
        [ActualEndUtc] datetime2(3) NULL,
        [ActualDurationMinutes] int NULL,
        [IndividualExcessMinutes] int NULL,
        [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_Status] DEFAULT (N'Active'),
        [EmployeeRemarks] nvarchar(500) NULL,
        [HrRemarks] nvarchar(500) NULL,
        [IdempotencyKey] nvarchar(80) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_CreatedDate] DEFAULT (sysutcdatetime()),
        [ModifiedDate] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_EmployeeBreakLog_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [FK_att_EmployeeBreakLog_Config]
            FOREIGN KEY ([BreakConfigurationId]) REFERENCES [att].[ShiftBreakConfiguration]([Id])
    );
    CREATE INDEX [IX_att_EmployeeBreakLog_Employee_Date]
        ON [att].[EmployeeBreakLog] ([CompanyId], [EmployeeId], [AttendanceDate]);
    CREATE UNIQUE INDEX [UX_att_EmployeeBreakLog_Idempotency]
        ON [att].[EmployeeBreakLog] ([CompanyId], [EmployeeId], [IdempotencyKey])
        WHERE [IdempotencyKey] IS NOT NULL;
END
GO

IF OBJECT_ID(N'att.EmployeeBreakDailySummary', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[EmployeeBreakDailySummary] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_EmployeeBreakDailySummary] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ShiftId] bigint NULL,
        [AttendanceDate] date NOT NULL,
        [TotalAllowedMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Allowed] DEFAULT (0),
        [TotalActualMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Actual] DEFAULT (0),
        [TotalExcessMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Excess] DEFAULT (0),
        [ExceededBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Exceeded] DEFAULT (0),
        [IncompleteBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Incomplete] DEFAULT (0),
        [MissingBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Missing] DEFAULT (0),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Status] DEFAULT (N'NotRecorded'),
        [ReviewStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Review] DEFAULT (N'Open'),
        [EmployeeExplanation] nvarchar(1000) NULL,
        [HrRemarks] nvarchar(1000) NULL,
        [CalculatedAt] datetime2(3) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_CalculatedAt] DEFAULT (sysutcdatetime()),
        [ReviewedAt] datetime2(3) NULL,
        [ReviewedBy] bigint NULL,
        CONSTRAINT [UX_att_EmployeeBreakDailySummary_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [UX_att_EmployeeBreakDailySummary_Employee_Date]
            UNIQUE ([CompanyId], [EmployeeId], [AttendanceDate])
    );
    CREATE INDEX [IX_att_EmployeeBreakDailySummary_Date]
        ON [att].[EmployeeBreakDailySummary] ([CompanyId], [AttendanceDate], [Status]);
END
GO
