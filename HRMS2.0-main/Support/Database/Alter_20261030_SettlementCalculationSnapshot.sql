/* Phase 6C: store payroll-engine calculation snapshot for Full & Final settlement. */
IF COL_LENGTH('ofb.FullAndFinalSettlement', 'CalculationSnapshotJson') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD CalculationSnapshotJson nvarchar(max) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'CalculatedAt') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD CalculatedAt datetime2(3) NULL;
END
GO

IF COL_LENGTH('ofb.FullAndFinalSettlement', 'CalculatedByUserId') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD CalculatedByUserId bigint NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_ofb_FullAndFinalSettlement_CalculatedByUserId'
)
AND COL_LENGTH('ofb.FullAndFinalSettlement', 'CalculatedByUserId') IS NOT NULL
BEGIN
    ALTER TABLE [ofb].[FullAndFinalSettlement]
        ADD CONSTRAINT [FK_ofb_FullAndFinalSettlement_CalculatedByUserId]
        FOREIGN KEY ([CalculatedByUserId]) REFERENCES [sec].[User] ([Id]);
END
GO
