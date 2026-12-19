/* Phase 6F: Finance payment recording fields on Full & Final settlement (no separate payment ledger). */
IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaymentMode') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaymentMode] nvarchar(30) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaymentDate') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaymentDate] date NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaidAmount') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaidAmount] decimal(18,2) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaidAt') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaidAt] datetime2(3) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaidByUserId') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaidByUserId] bigint NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaymentRemarks') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaymentRemarks] nvarchar(1000) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'PaymentEvidenceFileStorageId') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD [PaymentEvidenceFileStorageId] bigint NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_ofb_FullAndFinalSettlement_PaidByUserId'
)
AND COL_LENGTH('ofb.FullAndFinalSettlement', 'PaidByUserId') IS NOT NULL
BEGIN
    ALTER TABLE [ofb].[FullAndFinalSettlement]
        ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_PaidByUserId]
        FOREIGN KEY ([PaidByUserId]) REFERENCES [sec].[User] ([Id]);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_ofb_FullAndFinalSettlement_PaymentEvidenceFileStorageId'
)
AND COL_LENGTH('ofb.FullAndFinalSettlement', 'PaymentEvidenceFileStorageId') IS NOT NULL
BEGIN
    ALTER TABLE [ofb].[FullAndFinalSettlement]
        ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_PaymentEvidenceFileStorageId]
        FOREIGN KEY ([PaymentEvidenceFileStorageId]) REFERENCES [plt].[FileStorage] ([Id]);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ofb_FullAndFinalSettlement_PaidByUserId'
      AND object_id = OBJECT_ID(N'ofb.FullAndFinalSettlement')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ofb_FullAndFinalSettlement_PaidByUserId]
        ON [ofb].[FullAndFinalSettlement] ([PaidByUserId])
        WHERE ([PaidByUserId] IS NOT NULL);
END
GO

/* Soft uniqueness for transaction references among paid/completed rows (service also enforces). */
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ofb_FullAndFinalSettlement_PaymentReference'
      AND object_id = OBJECT_ID(N'ofb.FullAndFinalSettlement')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_FullAndFinalSettlement_PaymentReference]
        ON [ofb].[FullAndFinalSettlement] ([CompanyId], [PaymentReference])
        WHERE ([IsDeleted] = 0
               AND [PaymentReference] IS NOT NULL
               AND [Status] IN (N'Paid', N'Completed', N'PAID', N'COMPLETED', N'PROCESSED'));
END
GO
