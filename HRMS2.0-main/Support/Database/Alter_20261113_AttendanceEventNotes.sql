-- Optional employee notes on attendance gaps (unscheduled / other breaks).
-- Idempotent. Also applied by AttendanceSchemaPatchHostedService.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'att.AttendanceEventNote', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceEventNote] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceEventNote] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_PublicId] DEFAULT (newid()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [EventId] uniqueidentifier NOT NULL,
        [AttendanceLogId] bigint NULL,
        [Label] nvarchar(80) NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_Label] DEFAULT (N'Note'),
        [NoteText] nvarchar(500) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_CreatedDate] DEFAULT (sysutcdatetime()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_IsDeleted] DEFAULT (0),
        CONSTRAINT [UX_att_AttendanceEventNote_PublicId] UNIQUE ([PublicId]),
        CONSTRAINT [FK_att_AttendanceEventNote_AttendanceLog]
            FOREIGN KEY ([AttendanceLogId]) REFERENCES [att].[AttendanceLog]([Id])
    );
END
GO

IF OBJECT_ID(N'att.AttendanceEventNote', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_att_AttendanceEventNote_Employee_Date'
          AND object_id = OBJECT_ID(N'att.AttendanceEventNote'))
BEGIN
    CREATE INDEX [IX_att_AttendanceEventNote_Employee_Date]
        ON [att].[AttendanceEventNote] ([CompanyId], [EmployeeId], [AttendanceDate]);
END
GO

IF OBJECT_ID(N'att.AttendanceEventNote', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_att_AttendanceEventNote_Active_Event'
          AND object_id = OBJECT_ID(N'att.AttendanceEventNote'))
BEGIN
    CREATE UNIQUE INDEX [UX_att_AttendanceEventNote_Active_Event]
        ON [att].[AttendanceEventNote] ([CompanyId], [EmployeeId], [EventId])
        WHERE [IsDeleted] = 0;
END
GO
