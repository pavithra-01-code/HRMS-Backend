SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Leave (schema [lve])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- lve.LeaveType: Leave types.
IF OBJECT_ID(N'lve.LeaveType', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveType] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveType] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveType_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [MaxDaysPerYear] decimal(10,2) NOT NULL,
        [IsPaid] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_IsPaid] DEFAULT (1),
        [IsCarryForward] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_IsCarryForward] DEFAULT (0),
        [RequiresApproval] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_RequiresApproval] DEFAULT (1),
        [Description] nvarchar(500) NULL,
        [AccrualFrequency] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeaveType_AccrualFrequency] DEFAULT (N'Monthly'),
        [HoursPerDay] decimal(4,2) NOT NULL CONSTRAINT [DF_lve_LeaveType_HoursPerDay] DEFAULT (8),
        [IsEncashable] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_IsEncashable] DEFAULT (0),
        [MaxCarryForwardDays] decimal(10,2) NULL,
        [Category] nvarchar(60) NULL,
        [RequiresMedicalCertificate] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_RequiresMedicalCertificate] DEFAULT (0),
        [MedicalCertAdjacentToHoliday] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_MedicalCertAdjacentToHoliday] DEFAULT (0),
        [MedicalCertSandwich] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_MedicalCertSandwich] DEFAULT (0),
        [MedicalCertMinDays] decimal(10,2) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveType_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_lve_LeaveType_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveType_Code' AND object_id = OBJECT_ID(N'lve.LeaveType'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveType_Code] ON [lve].[LeaveType] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveType_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveType'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveType_PublicId] ON [lve].[LeaveType] ([PublicId]);
GO

-- lve.LeavePolicy: Leave policy per year.
IF OBJECT_ID(N'lve.LeavePolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeavePolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeavePolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeavePolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [PolicyYear] smallint NOT NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicy_IsDefault] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeavePolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicy_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicy_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeavePolicy_PolicyYear_Code' AND object_id = OBJECT_ID(N'lve.LeavePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeavePolicy_PolicyYear_Code] ON [lve].[LeavePolicy] ([CompanyId], [PolicyYear], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeavePolicy_PublicId' AND object_id = OBJECT_ID(N'lve.LeavePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeavePolicy_PublicId] ON [lve].[LeavePolicy] ([PublicId]);
GO

-- lve.LeavePolicyItem: Entitlement of a leave type inside a policy.
IF OBJECT_ID(N'lve.LeavePolicyItem', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeavePolicyItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeavePolicyItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeavePolicyId] bigint NOT NULL,
        [LeaveTypeId] bigint NOT NULL,
        [EntitledDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_EntitledDays] DEFAULT (0),
        [AccrualFrequency] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_AccrualFrequency] DEFAULT (N'Yearly'),
        [IsCarryForward] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_IsCarryForward] DEFAULT (0),
        [MaxCarryForwardDays] decimal(10,2) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicyItem_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeavePolicyItem_LeavePolicyId_LeaveTypeId' AND object_id = OBJECT_ID(N'lve.LeavePolicyItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeavePolicyItem_LeavePolicyId_LeaveTypeId] ON [lve].[LeavePolicyItem] ([CompanyId], [LeavePolicyId], [LeaveTypeId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyItem_LeaveTypeId' AND object_id = OBJECT_ID(N'lve.LeavePolicyItem'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyItem_LeaveTypeId] ON [lve].[LeavePolicyItem] ([LeaveTypeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeavePolicyItem_PublicId' AND object_id = OBJECT_ID(N'lve.LeavePolicyItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeavePolicyItem_PublicId] ON [lve].[LeavePolicyItem] ([PublicId]);
GO

-- lve.LeavePolicyAssignment: Who a policy applies to, typed FKs, highest Priority wins.
IF OBJECT_ID(N'lve.LeavePolicyAssignment', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeavePolicyAssignment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeavePolicyAssignment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeavePolicyAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeavePolicyId] bigint NOT NULL,
        [TargetType] nvarchar(30) NOT NULL CONSTRAINT [CK_lve_LeavePolicyAssignment_TargetType] CHECK ([TargetType] IN (N'Company', N'Branch', N'Department', N'Designation', N'Employee', N'EmploymentType')),
        [BranchId] bigint NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [EmployeeId] bigint NULL,
        [EmploymentType] nvarchar(30) NULL,
        [Priority] int NOT NULL CONSTRAINT [DF_lve_LeavePolicyAssignment_Priority] DEFAULT (40),
        [PolicyYear] smallint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeavePolicyAssignment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicyAssignment_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_lve_LeavePolicyAssignment_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_lve_LeavePolicyAssignment_Target] CHECK (([TargetType] = N'Company') OR ([TargetType] = N'Branch' AND [BranchId] IS NOT NULL) OR ([TargetType] = N'Department' AND [DepartmentId] IS NOT NULL) OR ([TargetType] = N'Designation' AND [DesignationId] IS NOT NULL) OR ([TargetType] = N'Employee' AND [EmployeeId] IS NOT NULL) OR ([TargetType] = N'EmploymentType' AND [EmploymentType] IS NOT NULL))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyAssignment_LeavePolicyId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyAssignment_LeavePolicyId] ON [lve].[LeavePolicyAssignment] ([LeavePolicyId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyAssignment_BranchId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyAssignment_BranchId] ON [lve].[LeavePolicyAssignment] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyAssignment_DepartmentId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyAssignment_DepartmentId] ON [lve].[LeavePolicyAssignment] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyAssignment_DesignationId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyAssignment_DesignationId] ON [lve].[LeavePolicyAssignment] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeavePolicyAssignment_EmployeeId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeavePolicyAssignment_EmployeeId] ON [lve].[LeavePolicyAssignment] ([EmployeeId]) WHERE [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeavePolicyAssignment_PublicId' AND object_id = OBJECT_ID(N'lve.LeavePolicyAssignment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeavePolicyAssignment_PublicId] ON [lve].[LeavePolicyAssignment] ([PublicId]);
GO

-- lve.LeaveBalance: Balance per employee, leave type and year.
IF OBJECT_ID(N'lve.LeaveBalance', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveBalance] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveBalance] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveBalance_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [LeaveTypeId] bigint NOT NULL,
        [BalanceYear] smallint NOT NULL,
        [EntitledDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_LeaveBalance_EntitledDays] DEFAULT (0),
        [UsedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_LeaveBalance_UsedDays] DEFAULT (0),
        [CarriedForwardDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_LeaveBalance_CarriedForwardDays] DEFAULT (0),
        [RemainingDays] AS ([EntitledDays] + [CarriedForwardDays] - [UsedDays]) PERSISTED,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveBalance_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveBalance_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveBalance_EmployeeId_LeaveTypeId_BalanceYear' AND object_id = OBJECT_ID(N'lve.LeaveBalance'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveBalance_EmployeeId_LeaveTypeId_BalanceYear] ON [lve].[LeaveBalance] ([CompanyId], [EmployeeId], [LeaveTypeId], [BalanceYear]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveBalance_LeaveTypeId' AND object_id = OBJECT_ID(N'lve.LeaveBalance'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveBalance_LeaveTypeId] ON [lve].[LeaveBalance] ([LeaveTypeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveBalance_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveBalance'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveBalance_PublicId] ON [lve].[LeaveBalance] ([PublicId]);
GO

-- lve.LeaveRequest: Leave application. Multi-level approvals are recorded in wf.ApprovalAction.
IF OBJECT_ID(N'lve.LeaveRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [LeaveTypeId] bigint NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [TotalDays] decimal(10,2) NOT NULL,
        [IsHalfDay] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequest_IsHalfDay] DEFAULT (0),
        [HalfDaySession] nvarchar(20) NULL CONSTRAINT [CK_lve_LeaveRequest_HalfDaySession] CHECK ([HalfDaySession] IN (N'FirstHalf', N'SecondHalf')),
        [IsHourly] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequest_IsHourly] DEFAULT (0),
        [TotalHours] decimal(5,2) NULL,
        [StartTime] time(0) NULL,
        [EndTime] time(0) NULL,
        [LopDays] decimal(10,2) NULL,
        [Reason] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeaveRequest_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [HrOverride24HourRule] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequest_HrOverride24HourRule] DEFAULT (0),
        [HrOverrideReason] nvarchar(1000) NULL,
        [HrOverrideByUserId] bigint NULL,
        [HrOverrideDate] datetime2(3) NULL,
        [IsBalanceReserved] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequest_IsBalanceReserved] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_lve_LeaveRequest_Dates] CHECK ([EndDate] >= [StartDate]),
        CONSTRAINT [CK_lve_LeaveRequest_HalfDay] CHECK ([IsHalfDay] = 0 OR [HalfDaySession] IS NOT NULL)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_EmployeeId_StartDate' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_EmployeeId_StartDate] ON [lve].[LeaveRequest] ([CompanyId], [EmployeeId], [StartDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_Status_StartDate' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_Status_StartDate] ON [lve].[LeaveRequest] ([CompanyId], [Status], [StartDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_LeaveTypeId' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_LeaveTypeId] ON [lve].[LeaveRequest] ([LeaveTypeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_ApprovalRequestId' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_ApprovalRequestId] ON [lve].[LeaveRequest] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_ApprovedByUserId' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_ApprovedByUserId] ON [lve].[LeaveRequest] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequest_HrOverrideByUserId' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequest_HrOverrideByUserId] ON [lve].[LeaveRequest] ([HrOverrideByUserId]) WHERE [HrOverrideByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveRequest_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveRequest_PublicId] ON [lve].[LeaveRequest] ([PublicId]);
GO

-- lve.LeaveRequestDay: Day-by-day breakdown of a request.
IF OBJECT_ID(N'lve.LeaveRequestDay', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveRequestDay] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveRequestDay] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeaveRequestId] bigint NOT NULL,
        [LeaveDate] date NOT NULL,
        [DayType] nvarchar(30) NOT NULL,
        [IsChargeable] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_IsChargeable] DEFAULT (0),
        [Unit] decimal(9,4) NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_Unit] DEFAULT (0),
        [IsSandwich] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_IsSandwich] DEFAULT (0),
        [IsHoliday] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_IsHoliday] DEFAULT (0),
        [HolidayName] nvarchar(200) NULL,
        [Remarks] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequestDay_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveRequestDay_LeaveRequestId_LeaveDate' AND object_id = OBJECT_ID(N'lve.LeaveRequestDay'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveRequestDay_LeaveRequestId_LeaveDate] ON [lve].[LeaveRequestDay] ([CompanyId], [LeaveRequestId], [LeaveDate]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequestDay_LeaveDate' AND object_id = OBJECT_ID(N'lve.LeaveRequestDay'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequestDay_LeaveDate] ON [lve].[LeaveRequestDay] ([CompanyId], [LeaveDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveRequestDay_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveRequestDay'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveRequestDay_PublicId] ON [lve].[LeaveRequestDay] ([PublicId]);
GO

-- lve.LeaveRequestAttachment: Supporting documents (medical certificate ...).
IF OBJECT_ID(N'lve.LeaveRequestAttachment', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveRequestAttachment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveRequestAttachment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveRequestAttachment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeaveRequestId] bigint NOT NULL,
        [DocumentType] nvarchar(50) NOT NULL,
        [FileStorageId] bigint NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeaveRequestAttachment_Status] DEFAULT (N'Pending'),
        [Remarks] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveRequestAttachment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveRequestAttachment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequestAttachment_LeaveRequestId' AND object_id = OBJECT_ID(N'lve.LeaveRequestAttachment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequestAttachment_LeaveRequestId] ON [lve].[LeaveRequestAttachment] ([LeaveRequestId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveRequestAttachment_FileStorageId' AND object_id = OBJECT_ID(N'lve.LeaveRequestAttachment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveRequestAttachment_FileStorageId] ON [lve].[LeaveRequestAttachment] ([FileStorageId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveRequestAttachment_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveRequestAttachment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveRequestAttachment_PublicId] ON [lve].[LeaveRequestAttachment] ([PublicId]);
GO

-- lve.LeaveHandover: Work handover for a leave.
IF OBJECT_ID(N'lve.LeaveHandover', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveHandover] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveHandover] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveHandover_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LeaveRequestId] bigint NOT NULL,
        [HandoverToEmployeeId] bigint NULL,
        [Summary] nvarchar(1000) NULL,
        [PendingTasks] nvarchar(max) NULL,
        [ProjectNotes] nvarchar(max) NULL,
        [ImportantLinks] nvarchar(max) NULL,
        [AvailabilityNotes] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeaveHandover_Status] DEFAULT (N'Submitted'),
        [SubmittedDate] datetime2(3) NULL,
        [SubmittedByUserId] bigint NULL,
        [ReviewerRemarks] nvarchar(1000) NULL,
        [ReviewedByUserId] bigint NULL,
        [ReviewedDate] datetime2(3) NULL,
        [CompletedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveHandover_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveHandover_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveHandover_LeaveRequestId' AND object_id = OBJECT_ID(N'lve.LeaveHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveHandover_LeaveRequestId] ON [lve].[LeaveHandover] ([CompanyId], [LeaveRequestId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveHandover_HandoverToEmployeeId' AND object_id = OBJECT_ID(N'lve.LeaveHandover'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveHandover_HandoverToEmployeeId] ON [lve].[LeaveHandover] ([HandoverToEmployeeId]) WHERE [HandoverToEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveHandover_SubmittedByUserId' AND object_id = OBJECT_ID(N'lve.LeaveHandover'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveHandover_SubmittedByUserId] ON [lve].[LeaveHandover] ([SubmittedByUserId]) WHERE [SubmittedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveHandover_ReviewedByUserId' AND object_id = OBJECT_ID(N'lve.LeaveHandover'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveHandover_ReviewedByUserId] ON [lve].[LeaveHandover] ([ReviewedByUserId]) WHERE [ReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveHandover_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveHandover_PublicId] ON [lve].[LeaveHandover] ([PublicId]);
GO

-- lve.LeaveEncashment: Leave encashment requests.
IF OBJECT_ID(N'lve.LeaveEncashment', N'U') IS NULL
BEGIN
    CREATE TABLE [lve].[LeaveEncashment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_lve_LeaveEncashment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_lve_LeaveEncashment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [LeaveTypeId] bigint NOT NULL,
        [Days] decimal(10,2) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_LeaveEncashment_Status] DEFAULT (N'Pending'),
        [Reason] nvarchar(512) NULL,
        [Remarks] nvarchar(1000) NULL,
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_lve_LeaveEncashment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_LeaveEncashment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveEncashment_EmployeeId' AND object_id = OBJECT_ID(N'lve.LeaveEncashment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveEncashment_EmployeeId] ON [lve].[LeaveEncashment] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveEncashment_LeaveTypeId' AND object_id = OBJECT_ID(N'lve.LeaveEncashment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveEncashment_LeaveTypeId] ON [lve].[LeaveEncashment] ([LeaveTypeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveEncashment_ApprovalRequestId' AND object_id = OBJECT_ID(N'lve.LeaveEncashment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveEncashment_ApprovalRequestId] ON [lve].[LeaveEncashment] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_lve_LeaveEncashment_ApprovedByUserId' AND object_id = OBJECT_ID(N'lve.LeaveEncashment'))
    CREATE NONCLUSTERED INDEX [IX_lve_LeaveEncashment_ApprovedByUserId] ON [lve].[LeaveEncashment] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_lve_LeaveEncashment_PublicId' AND object_id = OBJECT_ID(N'lve.LeaveEncashment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_lve_LeaveEncashment_PublicId] ON [lve].[LeaveEncashment] ([PublicId]);
GO

