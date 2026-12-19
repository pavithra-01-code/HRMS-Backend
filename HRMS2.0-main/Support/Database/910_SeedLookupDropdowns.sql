/*
  Apply expanded Lookup Categories + Values for every active company.
  Idempotent: uses uspSeedCompanyDefaults (CREATE OR ALTER in 900_SeedReference.sql).

  Usage:
    sqlcmd -S ... -d uathrms -I -i 910_SeedLookupDropdowns.sql
*/
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @CompanyId BIGINT;
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT [Id] FROM [org].[Company] WHERE [IsDeleted] = 0;
OPEN cur;
FETCH NEXT FROM cur INTO @CompanyId;
WHILE @@FETCH_STATUS = 0
BEGIN
    EXEC [plt].[uspSeedCompanyDefaults] @CompanyId = @CompanyId;
    FETCH NEXT FROM cur INTO @CompanyId;
END
CLOSE cur; DEALLOCATE cur;

SELECT c.[Id] AS CompanyId, c.[Name] AS CompanyName,
       COUNT(DISTINCT cat.[Id]) AS CategoryCount,
       COUNT(DISTINCT val.[Id]) AS ValueCount
FROM [org].[Company] c
LEFT JOIN [plt].[LookupCategory] cat ON cat.[CompanyId] = c.[Id] AND cat.[IsDeleted] = 0
LEFT JOIN [plt].[LookupValue] val ON val.[CompanyId] = c.[Id] AND val.[IsDeleted] = 0
WHERE c.[IsDeleted] = 0
GROUP BY c.[Id], c.[Name]
ORDER BY c.[Id];

SELECT cat.[Code], cat.[Name], COUNT(val.[Id]) AS ValueCount
FROM [plt].[LookupCategory] cat
LEFT JOIN [plt].[LookupValue] val ON val.[LookupCategoryId] = cat.[Id] AND val.[IsDeleted] = 0
WHERE cat.[IsDeleted] = 0
  AND cat.[CompanyId] = (SELECT TOP 1 [Id] FROM [org].[Company] WHERE [IsDeleted] = 0 ORDER BY [Id])
GROUP BY cat.[Code], cat.[Name]
ORDER BY cat.[Code];
GO
