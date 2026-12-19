-- Interview panel assignments (multiple panelists per interview, linked to real employees).
-- Non-destructive. Safe to re-run.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'rec.InterviewPanelMember', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[InterviewPanelMember] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_InterviewPanelMember] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_InterviewPanelMember_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [InterviewId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [UserId] bigint NULL,
        [Name] nvarchar(120) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_InterviewPanelMember_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        CONSTRAINT [FK_rec_InterviewPanelMember_InterviewId] FOREIGN KEY ([InterviewId]) REFERENCES [rec].[Interview]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_rec_InterviewPanelMember_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id]),
        CONSTRAINT [FK_rec_InterviewPanelMember_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee]([Id]),
        CONSTRAINT [FK_rec_InterviewPanelMember_UserId] FOREIGN KEY ([UserId]) REFERENCES [sec].[User]([Id])
    );
    CREATE UNIQUE INDEX [UX_rec_InterviewPanelMember_PublicId] ON [rec].[InterviewPanelMember]([PublicId]);
    CREATE INDEX [IX_rec_InterviewPanelMember_InterviewId] ON [rec].[InterviewPanelMember]([InterviewId]);
    CREATE INDEX [IX_rec_InterviewPanelMember_EmployeeId] ON [rec].[InterviewPanelMember]([CompanyId], [EmployeeId]);
END
GO

-- Backfill: map existing free-text panel names ("Name A, Name B") to exact active employees.
-- Only interviews with no panel rows yet are touched; names that do not match exactly are skipped.
IF OBJECT_ID(N'rec.InterviewPanelMember', N'U') IS NOT NULL
BEGIN
    INSERT INTO [rec].[InterviewPanelMember] ([PublicId], [CompanyId], [InterviewId], [EmployeeId], [UserId], [Name], [CreatedDate])
    SELECT DISTINCT NEWID(), i.[CompanyId], i.[Id], e.[Id], u.[Id], LTRIM(RTRIM(s.[value])), SYSUTCDATETIME()
    FROM [rec].[Interview] i
    CROSS APPLY STRING_SPLIT(i.[PanelNames], ',') s
    INNER JOIN [emp].[Employee] e
        ON e.[CompanyId] = i.[CompanyId]
       AND e.[IsDeleted] = 0
       AND e.[IsActive] = 1
       AND LTRIM(RTRIM(s.[value])) = LTRIM(RTRIM(CONCAT(e.[FirstName], N' ', e.[LastName])))
    LEFT JOIN [sec].[User] u
        ON u.[EmployeeId] = e.[Id]
       AND u.[CompanyId] = e.[CompanyId]
       AND u.[IsDeleted] = 0
    WHERE i.[IsDeleted] = 0
      AND i.[PanelNames] IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM [rec].[InterviewPanelMember] m WHERE m.[InterviewId] = i.[Id]);
END
GO
