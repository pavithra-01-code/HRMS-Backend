-- Attendance regularization reason master + FK on AttendanceRegularization.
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

IF COL_LENGTH(N'att.AttendanceRegularization', N'AttendanceReasonId') IS NULL
    ALTER TABLE [att].[AttendanceRegularization] ADD [AttendanceReasonId] bigint NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_att_AttendanceRegularization_AttendanceReasonId' AND object_id = OBJECT_ID(N'att.AttendanceRegularization'))
    CREATE NONCLUSTERED INDEX [IX_att_AttendanceRegularization_AttendanceReasonId] ON [att].[AttendanceRegularization] ([AttendanceReasonId]) WHERE [AttendanceReasonId] IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceReason_CompanyId')
    ALTER TABLE [att].[AttendanceReason] ADD CONSTRAINT [FK_att_AttendanceReason_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_att_AttendanceRegularization_AttendanceReasonId')
    ALTER TABLE [att].[AttendanceRegularization] ADD CONSTRAINT [FK_att_AttendanceRegularization_AttendanceReasonId] FOREIGN KEY ([AttendanceReasonId]) REFERENCES [att].[AttendanceReason] ([Id]);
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
