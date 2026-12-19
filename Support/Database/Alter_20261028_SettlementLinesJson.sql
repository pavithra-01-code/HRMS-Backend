/* Adds settlement line storage used by PeopleOffboardingService.ExitOps. */
IF COL_LENGTH('ofb.FullAndFinalSettlement', 'LinesJson') IS NULL
BEGIN
    ALTER TABLE ofb.FullAndFinalSettlement
        ADD LinesJson nvarchar(max) NULL;
END
GO
