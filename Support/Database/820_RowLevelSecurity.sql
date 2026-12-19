SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Optional defence in depth for multi-tenancy (defence behind the EF global query filter).
-- The API must call sp_set_session_context for CompanyId (bigint) and IsSystemAdmin (bit) on every connection.
-- Anonymous look-ups (login by e-mail, candidate portal token, refresh token) run with IsSystemAdmin = 1.
-- The policy is created DISABLED; enable it only after the API sets the session context:
--     ALTER SECURITY POLICY [sec].[TenantIsolation] WITH (STATE = ON);

IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolation')
    DROP SECURITY POLICY [sec].[TenantIsolation];
GO

CREATE OR ALTER FUNCTION [sec].[fnTenantPredicate](@CompanyId bigint)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS [AllowRow]
    WHERE  @CompanyId = TRY_CAST(SESSION_CONTEXT(N'CompanyId') AS bigint)
       OR  TRY_CAST(SESSION_CONTEXT(N'IsSystemAdmin') AS bit) = 1;
GO

DECLARE @sql nvarchar(max) = N'';

SELECT @sql += CASE WHEN @sql = N'' THEN N'' ELSE N',' + CHAR(10) END
     + N'ADD FILTER PREDICATE [sec].[fnTenantPredicate]([CompanyId]) ON ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N',' + CHAR(10)
     + N'ADD BLOCK PREDICATE [sec].[fnTenantPredicate]([CompanyId]) ON ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' AFTER INSERT,' + CHAR(10)
     + N'ADD BLOCK PREDICATE [sec].[fnTenantPredicate]([CompanyId]) ON ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' AFTER UPDATE'
FROM   sys.tables t
JOIN   sys.schemas s ON s.schema_id = t.schema_id
WHERE  s.name IN (N'org', N'sec', N'plt', N'wf', N'emp', N'att', N'lve', N'pay', N'exp', N'prf', N'trn', N'hlp', N'svy', N'rec', N'onb', N'ofb', N'ast')
  AND  EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = N'CompanyId')
ORDER BY s.name, t.name;

SET @sql = N'CREATE SECURITY POLICY [sec].[TenantIsolation]' + CHAR(10) + @sql + CHAR(10) + N'WITH (STATE = OFF, SCHEMABINDING = ON);';
EXEC sys.sp_executesql @sql;
GO
