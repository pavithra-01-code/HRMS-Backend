/* Offer letter templates (Payslip-Look style studio under Offer Management). Idempotent. */
IF OBJECT_ID(N'rec.OfferLetterTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[OfferLetterTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_OfferLetterTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [LetterType] nvarchar(40) NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_LetterType] DEFAULT (N'Internship'),
        [LayoutStyle] nvarchar(40) NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_LayoutStyle] DEFAULT (N'Classic'),
        [TemplateJson] nvarchar(max) NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_TemplateJson] DEFAULT (N'{}'),
        [IsDefault] bit NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_IsDefault] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_IsActive] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_OfferLetterTemplate_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_OfferLetterTemplate_PublicId]
        ON [rec].[OfferLetterTemplate]([PublicId]);
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_OfferLetterTemplate_Code]
        ON [rec].[OfferLetterTemplate]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
END
GO
