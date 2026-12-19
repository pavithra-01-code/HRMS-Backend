SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Workflow & Notifications (schema [wf])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- wf.ApprovalWorkflow: Approval workflow definition per business entity type.
IF OBJECT_ID(N'wf.ApprovalWorkflow', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[ApprovalWorkflow] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_ApprovalWorkflow] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_ApprovalWorkflow_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [EntityType] nvarchar(60) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_wf_ApprovalWorkflow_IsDefault] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalWorkflow_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_ApprovalWorkflow_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_wf_ApprovalWorkflow_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_ApprovalWorkflow_EntityType_Name' AND object_id = OBJECT_ID(N'wf.ApprovalWorkflow'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_ApprovalWorkflow_EntityType_Name] ON [wf].[ApprovalWorkflow] ([CompanyId], [EntityType], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_ApprovalWorkflow_PublicId' AND object_id = OBJECT_ID(N'wf.ApprovalWorkflow'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_ApprovalWorkflow_PublicId] ON [wf].[ApprovalWorkflow] ([PublicId]);
GO

-- wf.ApprovalStep: Ordered approval steps.
IF OBJECT_ID(N'wf.ApprovalStep', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[ApprovalStep] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_ApprovalStep] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_ApprovalStep_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ApprovalWorkflowId] bigint NOT NULL,
        [StepOrder] tinyint NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [ApproverType] nvarchar(30) NOT NULL CONSTRAINT [CK_wf_ApprovalStep_ApproverType] CHECK ([ApproverType] IN (N'Manager', N'DepartmentHead', N'Role', N'User', N'HR')),
        [ApproverRoleId] bigint NULL,
        [ApproverUserId] bigint NULL,
        [SlaHours] int NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalStep_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_ApprovalStep_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_wf_ApprovalStep_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_wf_ApprovalStep_Approver] CHECK (([ApproverType] = N'Role' AND [ApproverRoleId] IS NOT NULL) OR ([ApproverType] = N'User' AND [ApproverUserId] IS NOT NULL) OR [ApproverType] IN (N'Manager', N'DepartmentHead', N'HR'))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_ApprovalStep_ApprovalWorkflowId_StepOrder' AND object_id = OBJECT_ID(N'wf.ApprovalStep'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_ApprovalStep_ApprovalWorkflowId_StepOrder] ON [wf].[ApprovalStep] ([CompanyId], [ApprovalWorkflowId], [StepOrder]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalStep_ApproverRoleId' AND object_id = OBJECT_ID(N'wf.ApprovalStep'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalStep_ApproverRoleId] ON [wf].[ApprovalStep] ([ApproverRoleId]) WHERE [ApproverRoleId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalStep_ApproverUserId' AND object_id = OBJECT_ID(N'wf.ApprovalStep'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalStep_ApproverUserId] ON [wf].[ApprovalStep] ([ApproverUserId]) WHERE [ApproverUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_ApprovalStep_PublicId' AND object_id = OBJECT_ID(N'wf.ApprovalStep'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_ApprovalStep_PublicId] ON [wf].[ApprovalStep] ([PublicId]);
GO

-- wf.ApprovalRequest: One approval instance. Request tables (leave, expense ...) point here via ApprovalRequestId.
IF OBJECT_ID(N'wf.ApprovalRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[ApprovalRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_ApprovalRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_ApprovalRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ApprovalWorkflowId] bigint NULL,
        [EntityType] nvarchar(60) NOT NULL,
        [EntityPublicId] uniqueidentifier NOT NULL,
        [RequestedByUserId] bigint NOT NULL,
        [CurrentStepOrder] tinyint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_wf_ApprovalRequest_Status] DEFAULT (N'Pending') CONSTRAINT [CK_wf_ApprovalRequest_Status] CHECK ([Status] IN (N'Pending', N'Approved', N'Rejected', N'Cancelled')),
        [SubmittedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalRequest_SubmittedDate] DEFAULT (SYSUTCDATETIME()),
        [CompletedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_ApprovalRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalRequest_EntityType_EntityPublicId' AND object_id = OBJECT_ID(N'wf.ApprovalRequest'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalRequest_EntityType_EntityPublicId] ON [wf].[ApprovalRequest] ([CompanyId], [EntityType], [EntityPublicId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalRequest_Status' AND object_id = OBJECT_ID(N'wf.ApprovalRequest'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalRequest_Status] ON [wf].[ApprovalRequest] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalRequest_ApprovalWorkflowId' AND object_id = OBJECT_ID(N'wf.ApprovalRequest'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalRequest_ApprovalWorkflowId] ON [wf].[ApprovalRequest] ([ApprovalWorkflowId]) WHERE [ApprovalWorkflowId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalRequest_RequestedByUserId' AND object_id = OBJECT_ID(N'wf.ApprovalRequest'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalRequest_RequestedByUserId] ON [wf].[ApprovalRequest] ([RequestedByUserId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_ApprovalRequest_PublicId' AND object_id = OBJECT_ID(N'wf.ApprovalRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_ApprovalRequest_PublicId] ON [wf].[ApprovalRequest] ([PublicId]);
GO

-- wf.ApprovalAction: Every approver decision (replaces TeamLead/DeptHead/HR-override column groups).
IF OBJECT_ID(N'wf.ApprovalAction', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[ApprovalAction] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_ApprovalAction] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [ApprovalRequestId] bigint NOT NULL,
        [StepOrder] tinyint NOT NULL,
        [ApproverUserId] bigint NOT NULL,
        [Decision] nvarchar(20) NOT NULL CONSTRAINT [CK_wf_ApprovalAction_Decision] CHECK ([Decision] IN (N'Approved', N'Rejected', N'Returned', N'Delegated')),
        [Remarks] nvarchar(1000) NULL,
        [DecidedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalAction_DecidedDate] DEFAULT (SYSUTCDATETIME()),
        [IsOverride] bit NOT NULL CONSTRAINT [DF_wf_ApprovalAction_IsOverride] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_ApprovalAction_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalAction_ApprovalRequestId_StepOrder' AND object_id = OBJECT_ID(N'wf.ApprovalAction'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalAction_ApprovalRequestId_StepOrder] ON [wf].[ApprovalAction] ([CompanyId], [ApprovalRequestId], [StepOrder]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_ApprovalAction_ApproverUserId' AND object_id = OBJECT_ID(N'wf.ApprovalAction'))
    CREATE NONCLUSTERED INDEX [IX_wf_ApprovalAction_ApproverUserId] ON [wf].[ApprovalAction] ([ApproverUserId]);
GO

-- wf.EmailTemplate: E-mail templates.
IF OBJECT_ID(N'wf.EmailTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[EmailTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_EmailTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_EmailTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Subject] nvarchar(500) NOT NULL,
        [BodyHtml] nvarchar(max) NOT NULL,
        [BodyText] nvarchar(max) NULL,
        [Module] nvarchar(60) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_EmailTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_EmailTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_wf_EmailTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_EmailTemplate_Code' AND object_id = OBJECT_ID(N'wf.EmailTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_EmailTemplate_Code] ON [wf].[EmailTemplate] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_EmailTemplate_PublicId' AND object_id = OBJECT_ID(N'wf.EmailTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_EmailTemplate_PublicId] ON [wf].[EmailTemplate] ([PublicId]);
GO

-- wf.SmsTemplate: SMS templates.
IF OBJECT_ID(N'wf.SmsTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[SmsTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_SmsTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_SmsTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [Module] nvarchar(60) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_SmsTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_SmsTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_wf_SmsTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_SmsTemplate_Code' AND object_id = OBJECT_ID(N'wf.SmsTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_SmsTemplate_Code] ON [wf].[SmsTemplate] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_SmsTemplate_PublicId' AND object_id = OBJECT_ID(N'wf.SmsTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_SmsTemplate_PublicId] ON [wf].[SmsTemplate] ([PublicId]);
GO

-- wf.NotificationRule: Rule that sends a template when a trigger fires.
IF OBJECT_ID(N'wf.NotificationRule', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[NotificationRule] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_NotificationRule] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_NotificationRule_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [TriggerCode] nvarchar(100) NOT NULL,
        [EmailTemplateId] bigint NOT NULL,
        [MinLateMinutes] int NOT NULL CONSTRAINT [DF_wf_NotificationRule_MinLateMinutes] DEFAULT (1),
        [ScheduleJson] nvarchar(max) NULL CONSTRAINT [CK_wf_NotificationRule_ScheduleJson_Json] CHECK ([ScheduleJson] IS NULL OR ISJSON([ScheduleJson]) = 1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_NotificationRule_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_NotificationRule_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_wf_NotificationRule_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationRule_TriggerCode' AND object_id = OBJECT_ID(N'wf.NotificationRule'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationRule_TriggerCode] ON [wf].[NotificationRule] ([CompanyId], [TriggerCode]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationRule_EmailTemplateId' AND object_id = OBJECT_ID(N'wf.NotificationRule'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationRule_EmailTemplateId] ON [wf].[NotificationRule] ([EmailTemplateId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_NotificationRule_PublicId' AND object_id = OBJECT_ID(N'wf.NotificationRule'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_NotificationRule_PublicId] ON [wf].[NotificationRule] ([PublicId]);
GO

-- wf.NotificationRuleRecipient: Normalised recipients (replaces RecipientsJson).
IF OBJECT_ID(N'wf.NotificationRuleRecipient', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[NotificationRuleRecipient] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_NotificationRuleRecipient] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_NotificationRuleRecipient_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [NotificationRuleId] bigint NOT NULL,
        [RecipientType] nvarchar(30) NOT NULL CONSTRAINT [CK_wf_NotificationRuleRecipient_RecipientType] CHECK ([RecipientType] IN (N'Employee', N'Manager', N'Role', N'Email')),
        [RoleId] bigint NULL,
        [Email] nvarchar(256) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_NotificationRuleRecipient_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_NotificationRuleRecipient_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationRuleRecipient_NotificationRuleId' AND object_id = OBJECT_ID(N'wf.NotificationRuleRecipient'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationRuleRecipient_NotificationRuleId] ON [wf].[NotificationRuleRecipient] ([NotificationRuleId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationRuleRecipient_RoleId' AND object_id = OBJECT_ID(N'wf.NotificationRuleRecipient'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationRuleRecipient_RoleId] ON [wf].[NotificationRuleRecipient] ([RoleId]) WHERE [RoleId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_NotificationRuleRecipient_PublicId' AND object_id = OBJECT_ID(N'wf.NotificationRuleRecipient'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_NotificationRuleRecipient_PublicId] ON [wf].[NotificationRuleRecipient] ([PublicId]);
GO

-- wf.NotificationSendLog: E-mail send history.
IF OBJECT_ID(N'wf.NotificationSendLog', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[NotificationSendLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_NotificationSendLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [NotificationRuleId] bigint NULL,
        [TriggerCode] nvarchar(100) NOT NULL,
        [RelatedEntityPublicId] uniqueidentifier NULL,
        [ToEmail] nvarchar(320) NOT NULL,
        [Subject] nvarchar(500) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [SentAt] datetime2(3) NOT NULL CONSTRAINT [DF_wf_NotificationSendLog_SentAt] DEFAULT (SYSUTCDATETIME()),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_NotificationSendLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationSendLog_SentAt' AND object_id = OBJECT_ID(N'wf.NotificationSendLog'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationSendLog_SentAt] ON [wf].[NotificationSendLog] ([CompanyId], [SentAt]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_NotificationSendLog_NotificationRuleId' AND object_id = OBJECT_ID(N'wf.NotificationSendLog'))
    CREATE NONCLUSTERED INDEX [IX_wf_NotificationSendLog_NotificationRuleId] ON [wf].[NotificationSendLog] ([NotificationRuleId]) WHERE [NotificationRuleId] IS NOT NULL;
GO

-- wf.Notification: In-app notification inbox.
IF OBJECT_ID(N'wf.Notification', N'U') IS NULL
BEGIN
    CREATE TABLE [wf].[Notification] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_wf_Notification] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_wf_Notification_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Message] nvarchar(1000) NULL,
        [Link] nvarchar(500) NULL,
        [Category] nvarchar(60) NULL,
        [IsRead] bit NOT NULL CONSTRAINT [DF_wf_Notification_IsRead] DEFAULT (0),
        [ReadDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_wf_Notification_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_wf_Notification_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_wf_Notification_UserId_IsRead' AND object_id = OBJECT_ID(N'wf.Notification'))
    CREATE NONCLUSTERED INDEX [IX_wf_Notification_UserId_IsRead] ON [wf].[Notification] ([CompanyId], [UserId], [IsRead]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_wf_Notification_PublicId' AND object_id = OBJECT_ID(N'wf.Notification'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_wf_Notification_PublicId] ON [wf].[Notification] ([PublicId]);
GO

