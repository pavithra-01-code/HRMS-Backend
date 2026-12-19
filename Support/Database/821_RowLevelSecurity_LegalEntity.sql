SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Entity-aware RLS (defense in depth). STATE = OFF until tests pass and API sets SESSION_CONTEXT.
-- Requires CompanyId + optional LegalEntityId session keys (see SessionContextConnectionInterceptor).
-- Rollback: drop policy EntityIsolation and function fnEntityTenantPredicate.

IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'EntityIsolation')
    DROP SECURITY POLICY [sec].[EntityIsolation];
GO

CREATE OR ALTER FUNCTION [sec].[fnEntityTenantPredicate]
(
    @CompanyId bigint,
    @LegalEntityId bigint = NULL
)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS [AllowRow]
    WHERE TRY_CAST(SESSION_CONTEXT(N'IsSystemAdmin') AS bit) = 1
       OR (
            @CompanyId = TRY_CAST(SESSION_CONTEXT(N'CompanyId') AS bigint)
            AND (
                @LegalEntityId IS NULL
                OR TRY_CAST(SESSION_CONTEXT(N'LegalEntityId') AS bigint) IS NULL
                OR @LegalEntityId = TRY_CAST(SESSION_CONTEXT(N'LegalEntityId') AS bigint)
            )
          );
GO

-- Apply to gp tables that carry both CompanyId and LegalEntityId. Keep STATE = OFF.
DECLARE @sql nvarchar(max) = N'';

SELECT @sql += CASE WHEN @sql = N'' THEN N'' ELSE N',' + CHAR(10) END
     + N'ADD FILTER PREDICATE [sec].[fnEntityTenantPredicate]([CompanyId], [LegalEntityId]) ON '
     + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name)
FROM   sys.tables t
JOIN   sys.schemas s ON s.schema_id = t.schema_id
WHERE  s.name IN (N'gp')
  AND  EXISTS (
        SELECT 1 FROM sys.columns c
        JOIN sys.types ty ON ty.user_type_id = c.user_type_id
        WHERE c.object_id = t.object_id AND c.name = N'CompanyId' AND ty.name = N'bigint')
  AND  EXISTS (
        SELECT 1 FROM sys.columns c
        JOIN sys.types ty ON ty.user_type_id = c.user_type_id
        WHERE c.object_id = t.object_id AND c.name = N'LegalEntityId' AND ty.name = N'bigint')
ORDER BY s.name, t.name;

IF @sql <> N''
BEGIN
    SET @sql = N'CREATE SECURITY POLICY [sec].[EntityIsolation]' + CHAR(10) + @sql + CHAR(10)
             + N'WITH (STATE = OFF, SCHEMABINDING = ON);';
    EXEC sys.sp_executesql @sql;
END
GO

-- Enablement checklist (do NOT enable until automated isolation tests pass):
-- 1. API sets SESSION_CONTEXT CompanyId, LegalEntityId, IsSystemAdmin on every pooled connection.
-- 2. Anonymous auth paths set IsSystemAdmin=1 for login/refresh only.
-- 3. Background jobs set explicit company/LE context per job.
-- 4. ALTER SECURITY POLICY [sec].[EntityIsolation] WITH (STATE = ON);
