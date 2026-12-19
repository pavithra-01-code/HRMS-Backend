SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Attendance & Time (schema [att])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- att.Shift: Shift definitions.
IF OBJECT_ID(N'att.Shift', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[Shift] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_Shift] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_Shift_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [StartTime] time(0) NOT NULL,
        [EndTime] time(0) NOT NULL,
        [GraceMinutes] int NOT NULL CONSTRAINT [DF_att_Shift_GraceMinutes] DEFAULT (0),
        [BreakMinutes] int NOT NULL CONSTRAINT [DF_att_Shift_BreakMinutes] DEFAULT (0),
        [IsNightShift] bit NOT NULL CONSTRAINT [DF_att_Shift_IsNightShift] DEFAULT (0),
        [WeekOffDays] nvarchar(50) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_Shift_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_Shift_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_Shift_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Shift_Code' AND object_id = OBJECT_ID(N'att.Shift'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Shift_Code] ON [att].[Shift] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Shift_PublicId' AND object_id = OBJECT_ID(N'att.Shift'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Shift_PublicId] ON [att].[Shift] ([PublicId]);
GO

-- att.Attendance: Daily attendance summary (one row per employee per day).
IF OBJECT_ID(N'att.Attendance', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[Attendance] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_Attendance] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_Attendance_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [ShiftId] bigint NULL,
        [FirstCheckIn] datetime2(3) NULL,
        [LastCheckOut] datetime2(3) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_Attendance_Status] DEFAULT (N'Present'),
        [WorkHours] decimal(5,2) NULL,
        [OvertimeHours] decimal(5,2) NULL,
        [LateMinutes] int NOT NULL CONSTRAINT [DF_att_Attendance_LateMinutes] DEFAULT (0),
        [Source] nvarchar(30) NOT NULL CONSTRAINT [DF_att_Attendance_Source] DEFAULT (N'Manual'),
        [Remarks] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_Attendance_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_Attendance_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Attendance_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID(N'att.Attendance'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Attendance_EmployeeId_AttendanceDate] ON [att].[Attendance] ([CompanyId], [EmployeeId], [AttendanceDate]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Attendance_AttendanceDate_Status' AND object_id = OBJECT_ID(N'att.Attendance'))
    CREATE NONCLUSTERED INDEX [IX_att_Attendance_AttendanceDate_Status] ON [att].[Attendance] ([CompanyId], [AttendanceDate], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Attendance_ShiftId' AND object_id = OBJECT_ID(N'att.Attendance'))
    CREATE NONCLUSTERED INDEX [IX_att_Attendance_ShiftId] ON [att].[Attendance] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Attendance_PublicId' AND object_id = OBJECT_ID(N'att.Attendance'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Attendance_PublicId] ON [att].[Attendance] ([PublicId]);
GO

-- att.AttendanceLog: In/out sessions of a day.
IF OBJECT_ID(N'att.AttendanceLog', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceLog] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceLog_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AttendanceId] bigint NOT NULL,
        [CheckInTime] datetime2(3) NOT NULL,
        [CheckOutTime] datetime2(3) NULL,
        [CheckInNote] nvarchar(500) NULL,
        [CheckOutNote] nvarchar(500) NULL,
        [WorkedMinutes] AS (DATEDIFF(MINUTE, [CheckInTime], ISNULL([CheckOutTime], [CheckInTime]))) PERSISTED,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceLog_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_AttendanceLog_Times] CHECK ([CheckOutTime] IS NULL OR [CheckOutTime] >= [CheckInTime])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceLog_AttendanceId' AND object_id = OBJECT_ID(N'att.AttendanceLog'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceLog_AttendanceId] ON [att].[AttendanceLog] ([AttendanceId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_AttendanceLog_PublicId' AND object_id = OBJECT_ID(N'att.AttendanceLog'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_AttendanceLog_PublicId] ON [att].[AttendanceLog] ([PublicId]);
GO

-- att.AttendanceRawPunch: Raw punches before they are folded into attendance.
IF OBJECT_ID(N'att.AttendanceRawPunch', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceRawPunch] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRawPunch] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRawPunch_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [PunchTime] datetime2(3) NOT NULL,
        [PunchType] nvarchar(10) NOT NULL CONSTRAINT [CK_att_AttendanceRawPunch_PunchType] CHECK ([PunchType] IN (N'IN', N'OUT')),
        [Source] nvarchar(50) NOT NULL,
        [Note] nvarchar(500) NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [LocationLabel] nvarchar(400) NULL,
        [ProcessStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRawPunch_ProcessStatus] DEFAULT (N'Pending') CONSTRAINT [CK_att_AttendanceRawPunch_ProcessStatus] CHECK ([ProcessStatus] IN (N'Pending', N'Processed', N'Failed', N'Ignored')),
        [ProcessMessage] nvarchar(500) NULL,
        [AttendanceLogId] bigint NULL,
        [ProcessedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRawPunch_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRawPunch_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRawPunch_ProcessStatus_PunchTime' AND object_id = OBJECT_ID(N'att.AttendanceRawPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRawPunch_ProcessStatus_PunchTime] ON [att].[AttendanceRawPunch] ([CompanyId], [ProcessStatus], [PunchTime]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRawPunch_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID(N'att.AttendanceRawPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRawPunch_EmployeeId_AttendanceDate] ON [att].[AttendanceRawPunch] ([CompanyId], [EmployeeId], [AttendanceDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRawPunch_AttendanceLogId' AND object_id = OBJECT_ID(N'att.AttendanceRawPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRawPunch_AttendanceLogId] ON [att].[AttendanceRawPunch] ([AttendanceLogId]) WHERE [AttendanceLogId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_AttendanceRawPunch_PublicId' AND object_id = OBJECT_ID(N'att.AttendanceRawPunch'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_AttendanceRawPunch_PublicId] ON [att].[AttendanceRawPunch] ([PublicId]);
GO

-- att.AttendanceReason: Regularization reason master (per company).
IF OBJECT_ID(N'att.AttendanceReason', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceReason] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceReason] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceReason_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_att_AttendanceReason_DisplayOrder] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_AttendanceReason_IsActive] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceReason_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceReason_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_AttendanceReason_PublicId' AND object_id = OBJECT_ID(N'att.AttendanceReason'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_AttendanceReason_PublicId] ON [att].[AttendanceReason] ([PublicId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_AttendanceReason_CompanyId_Code' AND object_id = OBJECT_ID(N'att.AttendanceReason'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_AttendanceReason_CompanyId_Code] ON [att].[AttendanceReason] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO

-- att.AttendanceRegularization: Missing punch / on-duty / WFH requests.
IF OBJECT_ID(N'att.AttendanceRegularization', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[AttendanceRegularization] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRegularization] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [EndDate] date NULL,
        [RegularizationType] nvarchar(50) NOT NULL,
        [Unit] nvarchar(20) NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_Unit] DEFAULT (N'Hours'),
        [OnDutyType] nvarchar(50) NULL,
        [ExpectedCheckIn] datetime2(3) NULL,
        [ExpectedCheckOut] datetime2(3) NULL,
        [AttachmentFileId] bigint NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [AttendanceReasonId] bigint NULL,
        [IsEmergency] bit NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_IsEmergency] DEFAULT (0),
        [EmergencyJustification] nvarchar(1000) NULL,
        [RequiresHrApproval] bit NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_RequiresHrApproval] DEFAULT (0),
        [ApprovalRoute] nvarchar(50) NULL,
        [WfhCountInPolicyPeriod] int NULL,
        [WfhPolicyPeriodStart] date NULL,
        [WfhPolicyPeriodEnd] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ReviewedByUserId] bigint NULL,
        [ReviewedDate] datetime2(3) NULL,
        [ReviewRemarks] nvarchar(1000) NULL,
        [VerifiedByUserId] bigint NULL,
        [VerifiedDate] datetime2(3) NULL,
        [VerifyRemarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_EmployeeId_AttendanceDate] ON [att].[AttendanceRegularization] ([CompanyId], [EmployeeId], [AttendanceDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_Status' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_Status] ON [att].[AttendanceRegularization] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_AttachmentFileId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_AttachmentFileId] ON [att].[AttendanceRegularization] ([AttachmentFileId]) WHERE [AttachmentFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_ApprovalRequestId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_ApprovalRequestId] ON [att].[AttendanceRegularization] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_ReviewedByUserId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_ReviewedByUserId] ON [att].[AttendanceRegularization] ([ReviewedByUserId]) WHERE [ReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_VerifiedByUserId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_VerifiedByUserId] ON [att].[AttendanceRegularization] ([VerifiedByUserId]) WHERE [VerifiedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_AttendanceRegularization_PublicId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_AttendanceRegularization_PublicId] ON [att].[AttendanceRegularization] ([PublicId]);
GO
IF COL_LENGTH(N'att.AttendanceRegularization', N'AttendanceReasonId') IS NULL
    ALTER TABLE [att].[AttendanceRegularization] ADD [AttendanceReasonId] bigint NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_AttendanceReasonId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_AttendanceReasonId] ON [att].[AttendanceRegularization] ([AttendanceReasonId]) WHERE [AttendanceReasonId] IS NOT NULL;
GO

INSERT INTO [att].[AttendanceReason] ([CompanyId], [Code], [Name], [DisplayOrder], [IsActive], [CreatedDate])
SELECT c.[Id], r.[Code], r.[Name], r.[Ord], 1, SYSUTCDATETIME()
FROM   [org].[Company] c
CROSS JOIN (VALUES (N'FORGOT_CHECKIN', N'Forgot to check-in', 1),
                   (N'FORGOT_CHECKOUT', N'Forgot to check-out', 2),
                   (N'SPECIAL_PERMISSION', N'Special permission', 3)) r([Code], [Name], [Ord])
WHERE  c.[IsDeleted] = 0
  AND  NOT EXISTS (SELECT 1 FROM [att].[AttendanceReason] x WHERE x.[CompanyId] = c.[Id] AND x.[Code] = r.[Code] AND x.[IsDeleted] = 0);
GO

-- att.OvertimeRequest: Overtime requests.
IF OBJECT_ID(N'att.OvertimeRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[OvertimeRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_OvertimeRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_OvertimeRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AttendanceDate] date NOT NULL,
        [RequestedHours] decimal(5,2) NOT NULL,
        [ApprovedHours] decimal(5,2) NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_OvertimeRequest_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ReviewedByUserId] bigint NULL,
        [ReviewedDate] datetime2(3) NULL,
        [ReviewRemarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_OvertimeRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_OvertimeRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_OvertimeRequest_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID(N'att.OvertimeRequest'))
    CREATE NONCLUSTERED INDEX [IX_att_OvertimeRequest_EmployeeId_AttendanceDate] ON [att].[OvertimeRequest] ([CompanyId], [EmployeeId], [AttendanceDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_OvertimeRequest_ApprovalRequestId' AND object_id = OBJECT_ID(N'att.OvertimeRequest'))
    CREATE NONCLUSTERED INDEX [IX_att_OvertimeRequest_ApprovalRequestId] ON [att].[OvertimeRequest] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_OvertimeRequest_ReviewedByUserId' AND object_id = OBJECT_ID(N'att.OvertimeRequest'))
    CREATE NONCLUSTERED INDEX [IX_att_OvertimeRequest_ReviewedByUserId] ON [att].[OvertimeRequest] ([ReviewedByUserId]) WHERE [ReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_OvertimeRequest_PublicId' AND object_id = OBJECT_ID(N'att.OvertimeRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_OvertimeRequest_PublicId] ON [att].[OvertimeRequest] ([PublicId]);
GO

-- att.BiometricDevice: Biometric devices.
IF OBJECT_ID(N'att.BiometricDevice', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[BiometricDevice] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_BiometricDevice] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_BiometricDevice_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [DeviceCode] nvarchar(50) NOT NULL,
        [DeviceName] nvarchar(200) NOT NULL,
        [DeviceIp] nvarchar(100) NULL,
        [SerialNumber] nvarchar(100) NULL,
        [BranchId] bigint NULL,
        [Location] nvarchar(200) NULL,
        [ShiftId] bigint NULL,
        [Vendor] nvarchar(100) NOT NULL CONSTRAINT [DF_att_BiometricDevice_Vendor] DEFAULT (N'Generic'),
        [ApiKeyHash] nvarchar(500) NOT NULL,
        [AllowedIpList] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_BiometricDevice_Status] DEFAULT (N'Active'),
        [TimeZoneId] nvarchar(64) NULL,
        [LastSeenAt] datetime2(3) NULL,
        [LastSyncAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_BiometricDevice_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_BiometricDevice_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_BiometricDevice_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_BiometricDevice_DeviceCode' AND object_id = OBJECT_ID(N'att.BiometricDevice'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_BiometricDevice_DeviceCode] ON [att].[BiometricDevice] ([CompanyId], [DeviceCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricDevice_BranchId' AND object_id = OBJECT_ID(N'att.BiometricDevice'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricDevice_BranchId] ON [att].[BiometricDevice] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricDevice_ShiftId' AND object_id = OBJECT_ID(N'att.BiometricDevice'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricDevice_ShiftId] ON [att].[BiometricDevice] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_BiometricDevice_PublicId' AND object_id = OBJECT_ID(N'att.BiometricDevice'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_BiometricDevice_PublicId] ON [att].[BiometricDevice] ([PublicId]);
GO

-- att.BiometricUserMap: Device user id to employee.
IF OBJECT_ID(N'att.BiometricUserMap', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[BiometricUserMap] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_BiometricUserMap] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_BiometricUserMap_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [BiometricUserId] nvarchar(100) NOT NULL,
        [Source] nvarchar(100) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_BiometricUserMap_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_BiometricUserMap_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_BiometricUserMap_BiometricUserId' AND object_id = OBJECT_ID(N'att.BiometricUserMap'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_BiometricUserMap_BiometricUserId] ON [att].[BiometricUserMap] ([CompanyId], [BiometricUserId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricUserMap_EmployeeId' AND object_id = OBJECT_ID(N'att.BiometricUserMap'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricUserMap_EmployeeId] ON [att].[BiometricUserMap] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_BiometricUserMap_PublicId' AND object_id = OBJECT_ID(N'att.BiometricUserMap'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_BiometricUserMap_PublicId] ON [att].[BiometricUserMap] ([PublicId]);
GO

-- att.VendorBiometricPunch: Vendor pushed punches (staging).
IF OBJECT_ID(N'att.VendorBiometricPunch', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[VendorBiometricPunch] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_VendorBiometricPunch] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [VendorEmployeeCode] nvarchar(50) NOT NULL,
        [EmployeeId] bigint NULL,
        [PunchTime] datetime2(3) NOT NULL,
        [PunchType] nvarchar(10) NULL,
        [ProcessStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_att_VendorBiometricPunch_ProcessStatus] DEFAULT (N'Received'),
        [ProcessMessage] nvarchar(1000) NULL,
        [RequestPayload] nvarchar(max) NULL,
        [RawPunchId] bigint NULL,
        [AttendanceId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_VendorBiometricPunch_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_VendorBiometricPunch_ProcessStatus_PunchTime' AND object_id = OBJECT_ID(N'att.VendorBiometricPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_VendorBiometricPunch_ProcessStatus_PunchTime] ON [att].[VendorBiometricPunch] ([CompanyId], [ProcessStatus], [PunchTime]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_VendorBiometricPunch_EmployeeId' AND object_id = OBJECT_ID(N'att.VendorBiometricPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_VendorBiometricPunch_EmployeeId] ON [att].[VendorBiometricPunch] ([EmployeeId]) WHERE [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_VendorBiometricPunch_RawPunchId' AND object_id = OBJECT_ID(N'att.VendorBiometricPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_VendorBiometricPunch_RawPunchId] ON [att].[VendorBiometricPunch] ([RawPunchId]) WHERE [RawPunchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_VendorBiometricPunch_AttendanceId' AND object_id = OBJECT_ID(N'att.VendorBiometricPunch'))
    CREATE NONCLUSTERED INDEX [IX_att_VendorBiometricPunch_AttendanceId] ON [att].[VendorBiometricPunch] ([AttendanceId]) WHERE [AttendanceId] IS NOT NULL;
GO

-- att.BiometricSyncLog: Device sync runs.
IF OBJECT_ID(N'att.BiometricSyncLog', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[BiometricSyncLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_BiometricSyncLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [BiometricDeviceId] bigint NULL,
        [SyncType] nvarchar(50) NOT NULL,
        [RequestPayload] nvarchar(max) NULL,
        [Status] nvarchar(30) NOT NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [PunchCount] int NOT NULL CONSTRAINT [DF_att_BiometricSyncLog_PunchCount] DEFAULT (0),
        [ProcessedCount] int NOT NULL CONSTRAINT [DF_att_BiometricSyncLog_ProcessedCount] DEFAULT (0),
        [RetryCount] int NOT NULL CONSTRAINT [DF_att_BiometricSyncLog_RetryCount] DEFAULT (0),
        [NextRetryAt] datetime2(3) NULL,
        [RawPunchId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_BiometricSyncLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricSyncLog_Status_NextRetryAt' AND object_id = OBJECT_ID(N'att.BiometricSyncLog'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricSyncLog_Status_NextRetryAt] ON [att].[BiometricSyncLog] ([CompanyId], [Status], [NextRetryAt]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricSyncLog_BiometricDeviceId' AND object_id = OBJECT_ID(N'att.BiometricSyncLog'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricSyncLog_BiometricDeviceId] ON [att].[BiometricSyncLog] ([BiometricDeviceId]) WHERE [BiometricDeviceId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_BiometricSyncLog_RawPunchId' AND object_id = OBJECT_ID(N'att.BiometricSyncLog'))
    CREATE NONCLUSTERED INDEX [IX_att_BiometricSyncLog_RawPunchId] ON [att].[BiometricSyncLog] ([RawPunchId]) WHERE [RawPunchId] IS NOT NULL;
GO

-- att.WorkCalendar: Work calendar header.
IF OBJECT_ID(N'att.WorkCalendar', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[WorkCalendar] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_WorkCalendar] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_WorkCalendar_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [BranchId] bigint NULL,
        [Location] nvarchar(200) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NOT NULL,
        [ShiftId] bigint NULL,
        [TimeZoneId] nvarchar(64) NOT NULL CONSTRAINT [DF_att_WorkCalendar_TimeZoneId] DEFAULT (N'UTC'),
        [Description] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_WorkCalendar_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_WorkCalendar_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_WorkCalendar_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_WorkCalendar_Dates] CHECK ([EffectiveTo] >= [EffectiveFrom])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendar_BranchId' AND object_id = OBJECT_ID(N'att.WorkCalendar'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendar_BranchId] ON [att].[WorkCalendar] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendar_ShiftId' AND object_id = OBJECT_ID(N'att.WorkCalendar'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendar_ShiftId] ON [att].[WorkCalendar] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendar_PublicId' AND object_id = OBJECT_ID(N'att.WorkCalendar'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendar_PublicId] ON [att].[WorkCalendar] ([PublicId]);
GO

-- att.WorkCalendarAssignment: Typed targets with real foreign keys (replaces TargetGuid).
IF OBJECT_ID(N'att.WorkCalendarAssignment', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[WorkCalendarAssignment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_WorkCalendarAssignment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_WorkCalendarAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkCalendarId] bigint NOT NULL,
        [AssignmentType] nvarchar(30) NOT NULL CONSTRAINT [CK_att_WorkCalendarAssignment_AssignmentType] CHECK ([AssignmentType] IN (N'Company', N'Branch', N'Department', N'Designation', N'Employee')),
        [BranchId] bigint NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [EmployeeId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_WorkCalendarAssignment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_WorkCalendarAssignment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_WorkCalendarAssignment_Target] CHECK (([AssignmentType] = N'Company' AND [BranchId] IS NULL AND [DepartmentId] IS NULL AND [DesignationId] IS NULL AND [EmployeeId] IS NULL) OR ([AssignmentType] = N'Branch' AND [BranchId] IS NOT NULL) OR ([AssignmentType] = N'Department' AND [DepartmentId] IS NOT NULL) OR ([AssignmentType] = N'Designation' AND [DesignationId] IS NOT NULL) OR ([AssignmentType] = N'Employee' AND [EmployeeId] IS NOT NULL))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarAssignment_WorkCalendarId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarAssignment_WorkCalendarId] ON [att].[WorkCalendarAssignment] ([WorkCalendarId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarAssignment_BranchId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarAssignment_BranchId] ON [att].[WorkCalendarAssignment] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarAssignment_DepartmentId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarAssignment_DepartmentId] ON [att].[WorkCalendarAssignment] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarAssignment_DesignationId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarAssignment_DesignationId] ON [att].[WorkCalendarAssignment] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarAssignment_EmployeeId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarAssignment_EmployeeId] ON [att].[WorkCalendarAssignment] ([EmployeeId]) WHERE [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendarAssignment_PublicId' AND object_id = OBJECT_ID(N'att.WorkCalendarAssignment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendarAssignment_PublicId] ON [att].[WorkCalendarAssignment] ([PublicId]);
GO

-- att.WorkCalendarDay: Weekly pattern (0 = Sunday).
IF OBJECT_ID(N'att.WorkCalendarDay', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[WorkCalendarDay] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_WorkCalendarDay] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_WorkCalendarDay_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkCalendarId] bigint NOT NULL,
        [Weekday] tinyint NOT NULL,
        [DayType] nvarchar(30) NOT NULL CONSTRAINT [DF_att_WorkCalendarDay_DayType] DEFAULT (N'Working') CONSTRAINT [CK_att_WorkCalendarDay_DayType] CHECK ([DayType] IN (N'Working', N'WeekOff', N'HalfDay')),
        [StartTime] time(0) NULL,
        [EndTime] time(0) NULL,
        [ShiftId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_WorkCalendarDay_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_WorkCalendarDay_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_WorkCalendarDay_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendarDay_WorkCalendarId_Weekday' AND object_id = OBJECT_ID(N'att.WorkCalendarDay'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendarDay_WorkCalendarId_Weekday] ON [att].[WorkCalendarDay] ([CompanyId], [WorkCalendarId], [Weekday]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarDay_ShiftId' AND object_id = OBJECT_ID(N'att.WorkCalendarDay'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarDay_ShiftId] ON [att].[WorkCalendarDay] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendarDay_PublicId' AND object_id = OBJECT_ID(N'att.WorkCalendarDay'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendarDay_PublicId] ON [att].[WorkCalendarDay] ([PublicId]);
GO

-- att.WorkCalendarWeek: Alternate-week overrides (e.g. 2nd/4th Saturday).
IF OBJECT_ID(N'att.WorkCalendarWeek', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[WorkCalendarWeek] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_WorkCalendarWeek] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_WorkCalendarWeek_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkCalendarId] bigint NOT NULL,
        [WeekNumber] tinyint NOT NULL,
        [Weekday] tinyint NOT NULL,
        [DayType] nvarchar(30) NOT NULL CONSTRAINT [CK_att_WorkCalendarWeek_DayType] CHECK ([DayType] IN (N'Working', N'WeekOff', N'HalfDay')),
        [StartTime] time(0) NULL,
        [EndTime] time(0) NULL,
        [ShiftId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_WorkCalendarWeek_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_WorkCalendarWeek_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_WorkCalendarWeek_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6),
        CONSTRAINT [CK_att_WorkCalendarWeek_WeekNumber] CHECK ([WeekNumber] BETWEEN 1 AND 5)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendarWeek_WorkCalendarId_WeekNumber_Weekday' AND object_id = OBJECT_ID(N'att.WorkCalendarWeek'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendarWeek_WorkCalendarId_WeekNumber_Weekday] ON [att].[WorkCalendarWeek] ([CompanyId], [WorkCalendarId], [WeekNumber], [Weekday]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_WorkCalendarWeek_ShiftId' AND object_id = OBJECT_ID(N'att.WorkCalendarWeek'))
    CREATE NONCLUSTERED INDEX [IX_att_WorkCalendarWeek_ShiftId] ON [att].[WorkCalendarWeek] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_WorkCalendarWeek_PublicId' AND object_id = OBJECT_ID(N'att.WorkCalendarWeek'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_WorkCalendarWeek_PublicId] ON [att].[WorkCalendarWeek] ([PublicId]);
GO

-- att.EmployeeWorkCalendar: Explicit employee to calendar link with validity.
IF OBJECT_ID(N'att.EmployeeWorkCalendar', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[EmployeeWorkCalendar] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_EmployeeWorkCalendar] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_EmployeeWorkCalendar_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [WorkCalendarId] bigint NOT NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_EmployeeWorkCalendar_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_EmployeeWorkCalendar_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_EmployeeWorkCalendar_EmployeeId_EffectiveFrom' AND object_id = OBJECT_ID(N'att.EmployeeWorkCalendar'))
    CREATE NONCLUSTERED INDEX [IX_att_EmployeeWorkCalendar_EmployeeId_EffectiveFrom] ON [att].[EmployeeWorkCalendar] ([CompanyId], [EmployeeId], [EffectiveFrom]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_EmployeeWorkCalendar_WorkCalendarId' AND object_id = OBJECT_ID(N'att.EmployeeWorkCalendar'))
    CREATE NONCLUSTERED INDEX [IX_att_EmployeeWorkCalendar_WorkCalendarId] ON [att].[EmployeeWorkCalendar] ([WorkCalendarId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_EmployeeWorkCalendar_PublicId' AND object_id = OBJECT_ID(N'att.EmployeeWorkCalendar'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_EmployeeWorkCalendar_PublicId] ON [att].[EmployeeWorkCalendar] ([PublicId]);
GO

-- att.Holiday: Holiday calendar.
IF OBJECT_ID(N'att.Holiday', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[Holiday] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_Holiday] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_Holiday_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [HolidayDate] date NOT NULL,
        [HolidayEndDate] date NULL,
        [IsOptional] bit NOT NULL CONSTRAINT [DF_att_Holiday_IsOptional] DEFAULT (0),
        [Description] nvarchar(500) NULL,
        [AppliesToAllDepartments] bit NOT NULL CONSTRAINT [DF_att_Holiday_AppliesToAllDepartments] DEFAULT (1),
        [BranchId] bigint NULL,
        [ShiftId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_Holiday_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_Holiday_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_att_Holiday_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_att_Holiday_Dates] CHECK ([HolidayEndDate] IS NULL OR [HolidayEndDate] >= [HolidayDate])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Holiday_HolidayDate' AND object_id = OBJECT_ID(N'att.Holiday'))
    CREATE NONCLUSTERED INDEX [IX_att_Holiday_HolidayDate] ON [att].[Holiday] ([CompanyId], [HolidayDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Holiday_BranchId' AND object_id = OBJECT_ID(N'att.Holiday'))
    CREATE NONCLUSTERED INDEX [IX_att_Holiday_BranchId] ON [att].[Holiday] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Holiday_ShiftId' AND object_id = OBJECT_ID(N'att.Holiday'))
    CREATE NONCLUSTERED INDEX [IX_att_Holiday_ShiftId] ON [att].[Holiday] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Holiday_PublicId' AND object_id = OBJECT_ID(N'att.Holiday'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Holiday_PublicId] ON [att].[Holiday] ([PublicId]);
GO

-- att.HolidayDepartment: Departments a holiday applies to.
IF OBJECT_ID(N'att.HolidayDepartment', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[HolidayDepartment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_HolidayDepartment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_HolidayDepartment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [HolidayId] bigint NOT NULL,
        [DepartmentId] bigint NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_HolidayDepartment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_HolidayDepartment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_HolidayDepartment_HolidayId_DepartmentId' AND object_id = OBJECT_ID(N'att.HolidayDepartment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_HolidayDepartment_HolidayId_DepartmentId] ON [att].[HolidayDepartment] ([CompanyId], [HolidayId], [DepartmentId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_HolidayDepartment_DepartmentId' AND object_id = OBJECT_ID(N'att.HolidayDepartment'))
    CREATE NONCLUSTERED INDEX [IX_att_HolidayDepartment_DepartmentId] ON [att].[HolidayDepartment] ([DepartmentId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_HolidayDepartment_PublicId' AND object_id = OBJECT_ID(N'att.HolidayDepartment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_HolidayDepartment_PublicId] ON [att].[HolidayDepartment] ([PublicId]);
GO

-- att.Roster: Per-day shift roster.
IF OBJECT_ID(N'att.Roster', N'U') IS NULL
BEGIN
    CREATE TABLE [att].[Roster] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_Roster] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_Roster_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [RosterDate] date NOT NULL,
        [ShiftId] bigint NULL,
        [IsWeekOff] bit NOT NULL CONSTRAINT [DF_att_Roster_IsWeekOff] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_Roster_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_Roster_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Roster_EmployeeId_RosterDate' AND object_id = OBJECT_ID(N'att.Roster'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Roster_EmployeeId_RosterDate] ON [att].[Roster] ([CompanyId], [EmployeeId], [RosterDate]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_Roster_ShiftId' AND object_id = OBJECT_ID(N'att.Roster'))
    CREATE NONCLUSTERED INDEX [IX_att_Roster_ShiftId] ON [att].[Roster] ([ShiftId]) WHERE [ShiftId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_att_Roster_PublicId' AND object_id = OBJECT_ID(N'att.Roster'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_att_Roster_PublicId] ON [att].[Roster] ([PublicId]);
GO

IF COL_LENGTH(N'att.AttendanceRegularization', N'AllowWebPunch') IS NULL
    ALTER TABLE [att].[AttendanceRegularization] ADD [AllowWebPunch] bit NOT NULL CONSTRAINT [DF_att_AttendanceRegularization_AllowWebPunch] DEFAULT (0);
GO

