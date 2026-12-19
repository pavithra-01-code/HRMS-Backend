#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.GlobalOnboarding;

/// <summary>
/// Idempotently creates the isolated `gob` (Global Onboarding) schema and tables
/// and seeds the system Stage Library without modifying any existing onboarding tables.
/// </summary>
public sealed class GlobalOnboardingSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<GlobalOnboardingSchemaPatchHostedService> logger) : IHostedService
{
    private const string CreateSchemaSql = """
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gob')
            EXEC(N'CREATE SCHEMA [gob]');
        """;

    private const string TablesSql = """
        IF OBJECT_ID(N'gob.StageLibrary', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[StageLibrary] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_StageLibrary] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_StageLibrary_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [Code] nvarchar(80) NOT NULL,
                [Name] nvarchar(160) NOT NULL,
                [Description] nvarchar(500) NOT NULL,
                [Category] nvarchar(80) NOT NULL,
                [StageType] nvarchar(80) NOT NULL,
                [IconKey] nvarchar(60) NOT NULL CONSTRAINT [DF_gob_StageLibrary_IconKey] DEFAULT (N'layers'),
                [DefaultMandatory] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_DefaultMandatory] DEFAULT ((1)),
                [DefaultCandidateVisible] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_DefaultCandidateVisible] DEFAULT ((1)),
                [DefaultOwner] nvarchar(80) NOT NULL CONSTRAINT [DF_gob_StageLibrary_DefaultOwner] DEFAULT (N'HR Admin'),
                [DefaultConditional] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_DefaultConditional] DEFAULT ((0)),
                [AllowMultiple] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_AllowMultiple] DEFAULT ((0)),
                [SortOrder] int NOT NULL CONSTRAINT [DF_gob_StageLibrary_SortOrder] DEFAULT ((0)),
                [DefaultConfigJson] nvarchar(max) NULL,
                [IsSystem] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_IsSystem] DEFAULT ((1)),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_StageLibrary_Created] DEFAULT (SYSUTCDATETIME()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_Deleted] DEFAULT ((0)),
                [IsActive] bit NOT NULL CONSTRAINT [DF_gob_StageLibrary_Active] DEFAULT ((1))
            );
            CREATE UNIQUE INDEX [UX_gob_StageLibrary_PublicId] ON [gob].[StageLibrary]([PublicId]);
            CREATE UNIQUE INDEX [UX_gob_StageLibrary_Code] ON [gob].[StageLibrary]([Code]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gob.OnboardingConfiguration', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[OnboardingConfiguration] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_OnboardingConfiguration] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(60) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [Description] nvarchar(600) NULL,
                [CountryCode] nvarchar(10) NOT NULL,
                [CountryName] nvarchar(100) NOT NULL,
                [LegalEntityName] nvarchar(200) NULL,
                [DepartmentScope] nvarchar(150) NULL,
                [EmployeeTypeScope] nvarchar(100) NULL,
                [JobRoleScope] nvarchar(150) NULL,
                [WorkLocationScope] nvarchar(150) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_Status] DEFAULT (N'Draft'),
                [CurrentVersionNumber] int NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_CurrentVersion] DEFAULT ((1)),
                [PublishedVersionNumber] int NULL,
                [PublishedAtUtc] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDefault] bit NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_IsDefault] DEFAULT ((0)),
                [MetadataJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_Deleted] DEFAULT ((0)),
                [IsActive] bit NOT NULL CONSTRAINT [DF_gob_OnboardingConfiguration_Active] DEFAULT ((1)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gob_OnboardingConfiguration_PublicId] ON [gob].[OnboardingConfiguration]([PublicId]);
            CREATE UNIQUE INDEX [UX_gob_OnboardingConfiguration_Code]
                ON [gob].[OnboardingConfiguration]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gob_OnboardingConfiguration_CompanyCountry]
                ON [gob].[OnboardingConfiguration]([CompanyId], [CountryCode], [IsDefault]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gob.ConfigurationStage', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[ConfigurationStage] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_ConfigurationStage] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ConfigurationId] bigint NOT NULL,
                [StageLibraryItemId] bigint NULL,
                [StageCode] nvarchar(80) NOT NULL,
                [Name] nvarchar(160) NOT NULL,
                [Description] nvarchar(600) NOT NULL,
                [StageType] nvarchar(80) NOT NULL,
                [Category] nvarchar(80) NOT NULL,
                [IconKey] nvarchar(60) NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_IconKey] DEFAULT (N'layers'),
                [SortOrder] int NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_SortOrder] DEFAULT ((0)),
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_IsEnabled] DEFAULT ((1)),
                [IsMandatory] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_IsMandatory] DEFAULT ((1)),
                [IsConditional] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_IsConditional] DEFAULT ((0)),
                [ConditionSummary] nvarchar(300) NULL,
                [CandidateVisible] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_CandidateVisible] DEFAULT ((1)),
                [StageOwner] nvarchar(80) NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_StageOwner] DEFAULT (N'HR Admin'),
                [Instructions] nvarchar(2000) NULL,
                [ConfigJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_ConfigJson] DEFAULT (N'{{}}'),
                [IsCustom] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_IsCustom] DEFAULT ((0)),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationStage_Deleted] DEFAULT ((0)),
                CONSTRAINT [FK_gob_ConfigurationStage_Configuration]
                    FOREIGN KEY ([ConfigurationId]) REFERENCES [gob].[OnboardingConfiguration]([Id]),
                CONSTRAINT [FK_gob_ConfigurationStage_StageLibrary]
                    FOREIGN KEY ([StageLibraryItemId]) REFERENCES [gob].[StageLibrary]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_ConfigurationStage_PublicId] ON [gob].[ConfigurationStage]([PublicId]);
            CREATE INDEX [IX_gob_ConfigurationStage_ConfigOrder]
                ON [gob].[ConfigurationStage]([ConfigurationId], [SortOrder]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gob.ConfigurationVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[ConfigurationVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_ConfigurationVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_ConfigurationVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ConfigurationId] bigint NOT NULL,
                [VersionNumber] int NOT NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_ConfigurationVersion_Status] DEFAULT (N'Published'),
                [SnapshotJson] nvarchar(max) NOT NULL,
                [ChangeSummary] nvarchar(500) NULL,
                [PublishedAtUtc] datetime2(3) NOT NULL CONSTRAINT [DF_gob_ConfigurationVersion_PublishedAt] DEFAULT (SYSUTCDATETIME()),
                [PublishedBy] bigint NULL,
                [PublishedByName] nvarchar(160) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_ConfigurationVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_ConfigurationVersion_Deleted] DEFAULT ((0)),
                CONSTRAINT [FK_gob_ConfigurationVersion_Configuration]
                    FOREIGN KEY ([ConfigurationId]) REFERENCES [gob].[OnboardingConfiguration]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_ConfigurationVersion_PublicId] ON [gob].[ConfigurationVersion]([PublicId]);
            CREATE INDEX [IX_gob_ConfigurationVersion_ConfigVersion]
                ON [gob].[ConfigurationVersion]([ConfigurationId], [VersionNumber]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gob.AuditLog', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[AuditLog] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_AuditLog] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_AuditLog_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ConfigurationId] bigint NULL,
                [Action] nvarchar(80) NOT NULL,
                [ActorName] nvarchar(160) NULL,
                [ActorUserId] bigint NULL,
                [Summary] nvarchar(600) NOT NULL,
                [DetailsJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_AuditLog_Created] DEFAULT (SYSUTCDATETIME())
            );
            CREATE INDEX [IX_gob_AuditLog_ConfigCreated]
                ON [gob].[AuditLog]([CompanyId], [ConfigurationId], [CreatedDate] DESC);
        END

        IF OBJECT_ID(N'gob.CandidateAssignment', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[CandidateAssignment] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_CandidateAssignment] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [CandidateId] bigint NOT NULL,
                [ConfigurationId] bigint NOT NULL,
                [PublishedVersionId] bigint NOT NULL,
                [PackNameSnapshot] nvarchar(200) NOT NULL,
                [PackCodeSnapshot] nvarchar(60) NOT NULL,
                [PackVersionNumber] int NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_Ver] DEFAULT ((1)),
                [CountryCode] nvarchar(10) NOT NULL,
                [CountryName] nvarchar(100) NOT NULL,
                [LegalEntityName] nvarchar(200) NULL,
                [DepartmentName] nvarchar(150) NULL,
                [JobRole] nvarchar(150) NULL,
                [EmployeeType] nvarchar(100) NULL,
                [WorkLocation] nvarchar(150) NULL,
                [AssignmentStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_Status] DEFAULT (N'Assigned'),
                [InvitationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_InvStatus] DEFAULT (N'NotSent'),
                [InvitationTokenHash] nvarchar(128) NULL,
                [InvitationExpiresAtUtc] datetime2(3) NULL,
                [InvitationSentAtUtc] datetime2(3) NULL,
                [InvitationAttempts] int NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_InvAttempts] DEFAULT ((0)),
                [LastInvitationError] nvarchar(400) NULL,
                [AssignmentSnapshotJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_Snapshot] DEFAULT (N'{{}}'),
                [AssignedAtUtc] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_AssignedAt] DEFAULT (SYSUTCDATETIME()),
                [AssignedByUserId] bigint NULL,
                [AssignedByName] nvarchar(160) NULL,
                [StartedAtUtc] datetime2(3) NULL,
                [CompletedAtUtc] datetime2(3) NULL,
                [CancelledAtUtc] datetime2(3) NULL,
                [CancelledByUserId] bigint NULL,
                [CancellationReason] nvarchar(500) NULL,
                [SupersededByAssignmentId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_Created] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2(3) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_CandidateAssignment_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gob_CandidateAssignment_Configuration]
                    FOREIGN KEY ([ConfigurationId]) REFERENCES [gob].[OnboardingConfiguration]([Id]),
                CONSTRAINT [FK_gob_CandidateAssignment_Version]
                    FOREIGN KEY ([PublishedVersionId]) REFERENCES [gob].[ConfigurationVersion]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_CandidateAssignment_PublicId] ON [gob].[CandidateAssignment]([PublicId]);
            CREATE INDEX [IX_gob_CandidateAssignment_CompanyStatus]
                ON [gob].[CandidateAssignment]([CompanyId], [AssignmentStatus], [AssignedAtUtc] DESC) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gob_CandidateAssignment_Candidate]
                ON [gob].[CandidateAssignment]([CompanyId], [CandidateId], [AssignedAtUtc] DESC) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gob.CandidateAssignmentStage', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[CandidateAssignmentStage] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_CandidateAssignmentStage] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [AssignmentId] bigint NOT NULL,
                [StageCode] nvarchar(80) NOT NULL,
                [StageNameSnapshot] nvarchar(160) NOT NULL,
                [StageType] nvarchar(80) NOT NULL,
                [IconKey] nvarchar(60) NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Icon] DEFAULT (N'layers'),
                [StageOrder] int NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Order] DEFAULT ((0)),
                [IsApplicable] bit NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_App] DEFAULT ((1)),
                [IsMandatory] bit NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Mand] DEFAULT ((1)),
                [IsConditional] bit NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Cond] DEFAULT ((0)),
                [ConditionSummary] nvarchar(300) NULL,
                [StageOwner] nvarchar(80) NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Owner] DEFAULT (N'HR Admin'),
                [StageStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Status] DEFAULT (N'Pending'),
                [StageSnapshotJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Snap] DEFAULT (N'{{}}'),
                [StartedAtUtc] datetime2(3) NULL,
                [SubmittedAtUtc] datetime2(3) NULL,
                [ReviewedAtUtc] datetime2(3) NULL,
                [CompletedAtUtc] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandidateAssignmentStage_Created] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2(3) NULL,
                CONSTRAINT [FK_gob_CandidateAssignmentStage_Assignment]
                    FOREIGN KEY ([AssignmentId]) REFERENCES [gob].[CandidateAssignment]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_CandidateAssignmentStage_PublicId] ON [gob].[CandidateAssignmentStage]([PublicId]);
            CREATE INDEX [IX_gob_CandidateAssignmentStage_Order]
                ON [gob].[CandidateAssignmentStage]([AssignmentId], [StageOrder]);
        END

        -- Additive columns for CandidateAssignment (idempotent for existing deployments)
        IF COL_LENGTH(N'gob.CandidateAssignment', N'EffectiveFromDate') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [EffectiveFromDate] date NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'HeldAtUtc') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [HeldAtUtc] datetime2(3) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'HoldReason') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [HoldReason] nvarchar(500) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'FinalApprovedAtUtc') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [FinalApprovedAtUtc] datetime2(3) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'FinalApprovedByUserId') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [FinalApprovedByUserId] bigint NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'FinalApprovedByName') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [FinalApprovedByName] nvarchar(160) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'FinalReviewNotes') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [FinalReviewNotes] nvarchar(1000) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'ConvertedEmployeeId') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [ConvertedEmployeeId] bigint NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'ConvertedEmployeeCode') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [ConvertedEmployeeCode] nvarchar(60) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignment', N'ConvertedAtUtc') IS NULL
            ALTER TABLE [gob].[CandidateAssignment] ADD [ConvertedAtUtc] datetime2(3) NULL;

        -- Additive columns for CandidateAssignmentStage
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'CandidateVisible') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [CandidateVisible] bit NOT NULL CONSTRAINT [DF_gob_Stage_CandVis] DEFAULT ((1));
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'ReviewerName') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [ReviewerName] nvarchar(160) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'CorrectionRemarks') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [CorrectionRemarks] nvarchar(1000) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'InternalHrNotes') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [InternalHrNotes] nvarchar(1500) NULL;
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'IsExceptionApproved') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [IsExceptionApproved] bit NOT NULL CONSTRAINT [DF_gob_Stage_ExcApp] DEFAULT ((0));
        IF COL_LENGTH(N'gob.CandidateAssignmentStage', N'ExceptionReason') IS NULL
            ALTER TABLE [gob].[CandidateAssignmentStage] ADD [ExceptionReason] nvarchar(600) NULL;

        -- Dynamic Candidate Stage Runtime Tables
        IF OBJECT_ID(N'gob.CandidateStageSubmission', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[CandidateStageSubmission] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_CandidateStageSubmission] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_CandStageSub_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [AssignmentId] bigint NOT NULL,
                [AssignmentStageId] bigint NOT NULL,
                [FormDataJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_CandStageSub_Form] DEFAULT (N'{{}}'),
                [CapabilityStateJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_CandStageSub_Cap] DEFAULT (N'{{}}'),
                [CandidateNotes] nvarchar(1000) NULL,
                [ReviewStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_CandStageSub_RevStatus] DEFAULT (N'NotSubmitted'),
                [ReviewedByUserId] bigint NULL,
                [ReviewedByName] nvarchar(160) NULL,
                [ReviewedAtUtc] datetime2(3) NULL,
                [CorrectionRemarks] nvarchar(1000) NULL,
                [InternalHrNotes] nvarchar(2000) NULL,
                [IsExceptionApproved] bit NOT NULL CONSTRAINT [DF_gob_CandStageSub_Exc] DEFAULT ((0)),
                [ExceptionReason] nvarchar(600) NULL,
                [ExceptionApprovedByName] nvarchar(160) NULL,
                [ExceptionApprovedAtUtc] datetime2(3) NULL,
                [SubmissionVersion] int NOT NULL CONSTRAINT [DF_gob_CandStageSub_Ver] DEFAULT ((0)),
                [LastSavedAtUtc] datetime2(3) NULL,
                [LastSubmittedAtUtc] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandStageSub_Created] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2(3) NULL,
                CONSTRAINT [FK_gob_CandStageSub_Stage]
                    FOREIGN KEY ([AssignmentStageId]) REFERENCES [gob].[CandidateAssignmentStage]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_CandStageSub_Stage] ON [gob].[CandidateStageSubmission]([AssignmentStageId]);
            CREATE INDEX [IX_gob_CandStageSub_Assignment] ON [gob].[CandidateStageSubmission]([AssignmentId]);
        END

        IF OBJECT_ID(N'gob.CandidateDocumentSubmission', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[CandidateDocumentSubmission] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_CandidateDocumentSubmission] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_CandDocSub_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [AssignmentId] bigint NOT NULL,
                [AssignmentStageId] bigint NOT NULL,
                [DocumentCode] nvarchar(80) NOT NULL,
                [DocumentName] nvarchar(200) NOT NULL,
                [Side] nvarchar(80) NOT NULL CONSTRAINT [DF_gob_CandDocSub_Side] DEFAULT (N'Single'),
                [FileStorageId] bigint NOT NULL,
                [FileName] nvarchar(260) NOT NULL,
                [ContentType] nvarchar(120) NOT NULL,
                [FileSizeBytes] bigint NOT NULL CONSTRAINT [DF_gob_CandDocSub_Size] DEFAULT ((0)),
                [DocumentNumber] nvarchar(120) NULL,
                [IssueDate] date NULL,
                [ExpiryDate] date NULL,
                [ReviewStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gob_CandDocSub_Status] DEFAULT (N'Uploaded'),
                [CorrectionRemarks] nvarchar(1000) NULL,
                [InternalHrNotes] nvarchar(1500) NULL,
                [ReviewedByName] nvarchar(160) NULL,
                [ReviewedAtUtc] datetime2(3) NULL,
                [UploadedByHr] bit NOT NULL CONSTRAINT [DF_gob_CandDocSub_ByHr] DEFAULT ((0)),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandDocSub_Created] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2(3) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gob_CandDocSub_Del] DEFAULT ((0)),
                CONSTRAINT [FK_gob_CandDocSub_Stage]
                    FOREIGN KEY ([AssignmentStageId]) REFERENCES [gob].[CandidateAssignmentStage]([Id])
            );
            CREATE UNIQUE INDEX [UX_gob_CandDocSub_PublicId] ON [gob].[CandidateDocumentSubmission]([PublicId]);
            CREATE INDEX [IX_gob_CandDocSub_Stage] ON [gob].[CandidateDocumentSubmission]([AssignmentStageId], [DocumentCode]) WHERE [IsDeleted] = 0;
        END

        -- Per-entry education certificates use Side = Entry-<uuid> (~42 chars); widen from 20.
        -- Note: avoid single curly braces in this SQL — EF ExecuteSqlRaw treats them as format placeholders.
        IF COL_LENGTH(N'gob.CandidateDocumentSubmission', N'Side') IS NOT NULL
           AND EXISTS (
               SELECT 1
               FROM sys.columns c
               INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
               WHERE c.object_id = OBJECT_ID(N'gob.CandidateDocumentSubmission')
                 AND c.name = N'Side'
                 AND t.name = N'nvarchar'
                 AND c.max_length > 0
                 AND c.max_length < 160 -- nvarchar length is bytes (80 chars = 160)
           )
        BEGIN
            ALTER TABLE [gob].[CandidateDocumentSubmission] ALTER COLUMN [Side] nvarchar(80) NOT NULL;
        END

        IF OBJECT_ID(N'gob.CandidateQuizAttempt', N'U') IS NULL
        BEGIN
            CREATE TABLE [gob].[CandidateQuizAttempt] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gob_CandidateQuizAttempt] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [AssignmentId] bigint NOT NULL,
                [AssignmentStageId] bigint NOT NULL,
                [AttemptNumber] int NOT NULL,
                [AnswersJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Ans] DEFAULT (N'{{}}'),
                [CorrectCount] int NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Corr] DEFAULT ((0)),
                [TotalQuestions] int NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Total] DEFAULT ((0)),
                [ScorePercent] int NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Score] DEFAULT ((0)),
                [PassingScorePercent] int NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Pass] DEFAULT ((80)),
                [Passed] bit NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Passed] DEFAULT ((0)),
                [IsHrOverride] bit NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_Ovr] DEFAULT ((0)),
                [OverrideReason] nvarchar(500) NULL,
                [OverrideByName] nvarchar(160) NULL,
                [AttemptedAtUtc] datetime2(3) NOT NULL CONSTRAINT [DF_gob_CandQuizAtt_At] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gob_CandQuizAtt_Stage]
                    FOREIGN KEY ([AssignmentStageId]) REFERENCES [gob].[CandidateAssignmentStage]([Id])
            );
            CREATE INDEX [IX_gob_CandQuizAtt_Stage] ON [gob].[CandidateQuizAttempt]([AssignmentStageId], [AttemptNumber]);
        END
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            if (!db.Database.IsRelational())
                return;

            await db.Database.ExecuteSqlRawAsync(CreateSchemaSql, cancellationToken);
            await db.Database.ExecuteSqlRawAsync(TablesSql, cancellationToken);

            var existingCodes = await db.GobStageLibraryItems
                .IgnoreQueryFilters()
                .Where(item => !item.IsDeleted)
                .Select(item => item.Code)
                .ToListAsync(cancellationToken);

            var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
            var toAdd = GlobalOnboardingStarterData.BuildStageLibrary()
                .Where(item => !existingSet.Contains(item.Code))
                .ToList();

            if (toAdd.Count > 0)
            {
                db.GobStageLibraryItems.AddRange(toAdd);
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded {Count} Global Onboarding stage library items.", toAdd.Count);
            }

            // Idempotently upgrade existing default India onboarding packs with the migrated legacy stages,
            // sections, fields, and documents without duplicating entries or erasing custom HR fields.
            var defaultIndiaPacks = await db.GobOnboardingConfigurations
                .IgnoreQueryFilters()
                .Where(c => !c.IsDeleted && c.IsDefault && c.CountryCode == "IN")
                .ToListAsync(cancellationToken);

            foreach (var pack in defaultIndiaPacks)
            {
                var syncCounts = await GlobalOnboardingService.SyncConfigurationWithLegacyStarterAsync(
                    db, pack, actorUserId: null, cancellationToken);
                if (syncCounts.HasAnyChange)
                {
                    await db.SaveChangesAsync(cancellationToken);
                    logger.LogInformation(
                        "Idempotently synced default India onboarding pack '{PackName}' (CompanyId={CompanyId}): +{Stages} stages, +{Sections} sections, +{Fields} fields, +{Docs} docs.",
                        pack.Name, pack.CompanyId, syncCounts.StagesAdded, syncCounts.SectionsAdded, syncCounts.FieldsAdded, syncCounts.DocumentsAdded);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Global Onboarding schema patch skipped or encountered an issue.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
