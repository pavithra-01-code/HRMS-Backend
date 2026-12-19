/*
  PROPOSAL / REVIEW ONLY — Option A validation for Local uathrms.
  Read-only checks. Safe to run after 900/901. Does not modify data.
*/
SET NOCOUNT ON;
GO

DECLARE @TenantCompanyId bigint = 26;

PRINT N'=== OrganizationGroup ===';
SELECT Id, OrganizationCode, OrganizationName, IsActive, IsDeleted
FROM org.OrganizationGroup
WHERE IsDeleted = 0;

PRINT N'=== CountryRegion ===';
SELECT r.Id, r.RegionCode, r.CountryName, r.CountryCode, r.OrganizationGroupId, r.IsActive
FROM org.CountryRegion r
WHERE r.IsDeleted = 0;

PRINT N'=== Tenant company link ===';
SELECT Id, Code, Name, OrganizationGroupId, CountryCode
FROM org.Company
WHERE Id = @TenantCompanyId;

PRINT N'=== ABS LegalEntities + CountryRegion ===';
SELECT le.Id, le.Code, le.Name, le.CountryCode, le.CurrencyCode,
       le.OrganizationId, le.CountryRegionId, r.RegionCode, le.Status, le.IsActive
FROM gp.LegalEntity le
LEFT JOIN org.CountryRegion r ON r.Id = le.CountryRegionId
WHERE le.CompanyId = @TenantCompanyId AND le.IsDeleted = 0
ORDER BY le.CountryCode, le.Code;

PRINT N'=== Target coverage (expect 6 mapped codes) ===';
SELECT v.TargetName, v.ExpectedCode,
       CASE WHEN le.Id IS NULL THEN N'MISSING' ELSE N'OK' END AS Status,
       le.Id AS LegalEntityId
FROM (VALUES
    (N'Tealvue', N'TEALVUE-IN'),
    (N'Aetram Infotech', N'AETRAM-IN'),
    (N'Aetram Group India', N'AETRAM-GROUP-IN'),
    (N'Aetram Finserv', N'FINSERV-AE'),
    (N'Aetram Bullion', N'BULLION-AE'),
    (N'Aetram Trades FZCO', N'TRADES-AE')
) v(TargetName, ExpectedCode)
LEFT JOIN gp.LegalEntity le
    ON le.CompanyId = @TenantCompanyId
   AND le.Code = v.ExpectedCode
   AND le.IsDeleted = 0;

PRINT N'=== LEs missing CountryRegionId (ABS) ===';
SELECT Id, Code, Name, CountryCode
FROM gp.LegalEntity
WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND CountryRegionId IS NULL;

PRINT N'=== pay.PayrollLegalEntity (must be unchanged by Option A) ===';
SELECT Id, CompanyId, Code, Name, CountryCode, IsActive, IsDeleted
FROM pay.PayrollLegalEntity;

PRINT N'=== gp.Organization still present (must not be deleted) ===';
SELECT Id, CompanyId, Code, Name, IsActive
FROM gp.Organization
WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0;

PRINT N'=== Active IN/AE counts (expect 3 / 3) ===';
SELECT CountryCode, COUNT(*) AS ActiveCnt
FROM gp.LegalEntity
WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND IsActive = 1 AND Status = N'Active'
GROUP BY CountryCode;

PRINT N'=== Legacy AETRAM-AE should be inactive ===';
SELECT Id, Code, Status, IsActive FROM gp.LegalEntity WHERE Id = 12;

PRINT N'=== Fail if any target MISSING or inactive ===';
IF EXISTS (
    SELECT 1
    FROM (VALUES
        (N'TEALVUE-IN'), (N'AETRAM-IN'), (N'AETRAM-GROUP-IN'),
        (N'FINSERV-AE'), (N'BULLION-AE'), (N'TRADES-AE')
    ) v(Code)
    WHERE NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity le
        WHERE le.CompanyId = @TenantCompanyId AND le.Code = v.Code
          AND le.IsDeleted = 0 AND le.IsActive = 1 AND le.Status = N'Active'))
BEGIN
    RAISERROR(N'VALIDATION FAILED: one or more target LegalEntity codes missing/inactive on ABS.', 16, 1);
END
ELSE IF EXISTS (
    SELECT 1 FROM gp.LegalEntity WHERE Id = 12 AND Code = N'AETRAM-AE' AND IsActive = 1 AND Status = N'Active')
BEGIN
    RAISERROR(N'VALIDATION FAILED: legacy AETRAM-AE still Active.', 16, 1);
END
ELSE
    PRINT N'VALIDATION OK: six active target LEs; AETRAM-AE inactive.';
GO
