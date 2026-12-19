-- Phase 5C: logical letter DocumentVersion + one active letter per type/case.
-- VersionNo (rowversion) remains the concurrency token; DocumentVersion is the human/audit version.
-- Unique constraints apply only to RELIEVING_LETTER / EXPERIENCE_LETTER (settlement docs may duplicate).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'ofb.OffboardingDocument', N'DocumentVersion') IS NULL
BEGIN
    ALTER TABLE [ofb].[OffboardingDocument]
        ADD [DocumentVersion] int NOT NULL
            CONSTRAINT [DF_ofb_OffboardingDocument_DocumentVersion] DEFAULT (1);
END
GO

UPDATE [ofb].[OffboardingDocument]
SET [DocumentVersion] = 1
WHERE [DocumentVersion] IS NULL OR [DocumentVersion] < 1;
GO

-- Number letter versions per case/type by CreatedDate so the unique index can be created safely.
;WITH LetterVersions AS (
    SELECT
        [Id],
        ROW_NUMBER() OVER (
            PARTITION BY [CompanyId], [OffboardingId], [DocumentType]
            ORDER BY [CreatedDate], [Id]
        ) AS [Rn]
    FROM [ofb].[OffboardingDocument]
    WHERE [IsDeleted] = 0
      AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER')
)
UPDATE d
SET d.[DocumentVersion] = v.[Rn]
FROM [ofb].[OffboardingDocument] d
INNER JOIN LetterVersions v ON v.[Id] = d.[Id];
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ofb_OffboardingDocument_TypeVersion'
      AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    DROP INDEX [UX_ofb_OffboardingDocument_TypeVersion] ON [ofb].[OffboardingDocument];
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingDocument_TypeVersion]
    ON [ofb].[OffboardingDocument] ([CompanyId], [OffboardingId], [DocumentType], [DocumentVersion])
    WHERE [IsDeleted] = 0
      AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER');
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ofb_OffboardingDocument_ActiveType'
      AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    DROP INDEX [UX_ofb_OffboardingDocument_ActiveType] ON [ofb].[OffboardingDocument];
GO

-- If multiple non-revoked letters exist for the same type, keep the newest and revoke the rest.
;WITH ActiveDupes AS (
    SELECT
        [Id],
        ROW_NUMBER() OVER (
            PARTITION BY [CompanyId], [OffboardingId], [DocumentType]
            ORDER BY [DocumentVersion] DESC, [CreatedDate] DESC, [Id] DESC
        ) AS [Rn]
    FROM [ofb].[OffboardingDocument]
    WHERE [IsDeleted] = 0
      AND [DocumentStatus] <> N'Revoked'
      AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER')
)
UPDATE d
SET d.[DocumentStatus] = N'Revoked',
    d.[ModifiedDate] = SYSUTCDATETIME(),
    d.[Remarks] = LEFT(CONCAT(ISNULL(d.[Remarks] + N' | ', N''), N'Revoked by Phase 5C active-letter unique index backfill.'), 1000)
FROM [ofb].[OffboardingDocument] d
INNER JOIN ActiveDupes a ON a.[Id] = d.[Id]
WHERE a.[Rn] > 1;
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingDocument_ActiveType]
    ON [ofb].[OffboardingDocument] ([CompanyId], [OffboardingId], [DocumentType])
    WHERE [IsDeleted] = 0
      AND [DocumentStatus] <> N'Revoked'
      AND [DocumentType] IN (N'RELIEVING_LETTER', N'EXPERIENCE_LETTER');
GO
