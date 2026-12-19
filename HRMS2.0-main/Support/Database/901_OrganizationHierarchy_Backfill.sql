/*
  Option A backfill — Local uathrms test data (ABS Id=26).
  - Creates AG group + IN/AE regions
  - Links ABS company to group
  - Renames AETRAM-IN (Id=11) display name → Aetram Infotech (Code unchanged)
  - Soft-deactivates AETRAM-AE (Id=12) — legacy UAE shell (keeps history)
  - Inserts TEALVUE-IN, AETRAM-GROUP-IN, FINSERV-AE, BULLION-AE, TRADES-AE
  - Does NOT write UserEntityAccess
  - Does NOT touch pay.PayrollLegalEntity / drop gp.Organization
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @TenantCompanyId bigint = 26;
DECLARE @TenantCode nvarchar(30) = N'ABS';
DECLARE @GpOrgId bigint;
DECLARE @GroupId bigint;
DECLARE @RegionInId bigint;
DECLARE @RegionAeId bigint;

BEGIN TRY
    BEGIN TRAN;

    IF OBJECT_ID(N'org.OrganizationGroup', N'U') IS NULL
        OR OBJECT_ID(N'org.CountryRegion', N'U') IS NULL
        OR COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NULL
        OR COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NULL
        THROW 50001, N'Run 900_OrganizationHierarchy.sql first (DDL missing).', 1;

    IF NOT EXISTS (
        SELECT 1 FROM org.Company
        WHERE Id = @TenantCompanyId AND Code = @TenantCode AND IsDeleted = 0)
        THROW 50002, N'Tenant ABS (Id=26) not found or Code mismatch.', 1;

    IF NOT EXISTS (SELECT 1 FROM ref.Country WHERE Code = 'IN' AND IsActive = 1)
        OR NOT EXISTS (SELECT 1 FROM ref.Country WHERE Code = 'AE' AND IsActive = 1)
        THROW 50003, N'ref.Country missing IN or AE.', 1;

    SELECT TOP (1) @GpOrgId = Id
    FROM gp.Organization
    WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND IsActive = 1
    ORDER BY Id;

    IF @GpOrgId IS NULL
        THROW 50004, N'No active gp.Organization for ABS.', 1;

    IF NOT EXISTS (SELECT 1 FROM org.OrganizationGroup WHERE OrganizationCode = N'AG' AND IsDeleted = 0)
        INSERT INTO org.OrganizationGroup (OrganizationCode, OrganizationName, Description, IsActive, IsDeleted)
        VALUES (N'AG', N'Aetram Group', N'Local test holding group for ABS tenant', 1, 0);

    SELECT @GroupId = Id FROM org.OrganizationGroup WHERE OrganizationCode = N'AG' AND IsDeleted = 0;

    IF NOT EXISTS (SELECT 1 FROM org.CountryRegion WHERE OrganizationGroupId = @GroupId AND CountryCode = 'IN' AND IsDeleted = 0)
        INSERT INTO org.CountryRegion (OrganizationGroupId, RegionCode, CountryName, CountryCode, IsActive, IsDeleted)
        VALUES (@GroupId, N'AG-IN', N'Aetram India', 'IN', 1, 0);

    IF NOT EXISTS (SELECT 1 FROM org.CountryRegion WHERE OrganizationGroupId = @GroupId AND CountryCode = 'AE' AND IsDeleted = 0)
        INSERT INTO org.CountryRegion (OrganizationGroupId, RegionCode, CountryName, CountryCode, IsActive, IsDeleted)
        VALUES (@GroupId, N'AG-AE', N'Aetram UAE', 'AE', 1, 0);

    SELECT @RegionInId = Id FROM org.CountryRegion WHERE OrganizationGroupId = @GroupId AND CountryCode = 'IN' AND IsDeleted = 0;
    SELECT @RegionAeId = Id FROM org.CountryRegion WHERE OrganizationGroupId = @GroupId AND CountryCode = 'AE' AND IsDeleted = 0;
    IF @RegionInId IS NULL OR @RegionAeId IS NULL
        THROW 50005, N'CountryRegion backfill failed.', 1;

    UPDATE org.Company
    SET OrganizationGroupId = @GroupId, ModifiedDate = SYSUTCDATETIME()
    WHERE Id = @TenantCompanyId
      AND (OrganizationGroupId IS NULL OR OrganizationGroupId <> @GroupId);

    IF NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity
        WHERE Id = 11 AND CompanyId = @TenantCompanyId AND Code = N'AETRAM-IN' AND IsDeleted = 0)
        THROW 50006, N'AETRAM-IN Id=11 missing on ABS.', 1;

    UPDATE gp.LegalEntity
    SET CountryRegionId = @RegionInId,
        Name = N'Aetram Infotech',
        ModifiedDate = SYSUTCDATETIME()
    WHERE Id = 11 AND CompanyId = @TenantCompanyId AND Code = N'AETRAM-IN';

    IF EXISTS (
        SELECT 1 FROM gp.LegalEntity
        WHERE Id = 12 AND CompanyId = @TenantCompanyId AND Code = N'AETRAM-AE' AND IsDeleted = 0)
    BEGIN
        UPDATE gp.LegalEntity
        SET CountryRegionId = @RegionAeId,
            Status = N'Inactive',
            IsActive = 0,
            ModifiedDate = SYSUTCDATETIME()
        WHERE Id = 12 AND CompanyId = @TenantCompanyId AND Code = N'AETRAM-AE';
    END;

    DECLARE @Targets TABLE (
        Code nvarchar(50) NOT NULL,
        Name nvarchar(200) NOT NULL,
        CountryCode char(2) NOT NULL,
        CurrencyCode varchar(3) NOT NULL,
        RegionId bigint NOT NULL
    );

    INSERT INTO @Targets (Code, Name, CountryCode, CurrencyCode, RegionId)
    VALUES
        (N'TEALVUE-IN',      N'Tealvue',            'IN', 'INR', @RegionInId),
        (N'AETRAM-GROUP-IN', N'Aetram Group India', 'IN', 'INR', @RegionInId),
        (N'FINSERV-AE',      N'Aetram Finserv',     'AE', 'AED', @RegionAeId),
        (N'BULLION-AE',      N'Aetram Bullion',     'AE', 'AED', @RegionAeId),
        (N'TRADES-AE',       N'Aetram Trades FZCO', 'AE', 'AED', @RegionAeId);

    SELECT N'PREVIEW_INSERT' AS Phase, t.Code, t.Name, t.CountryCode,
           CASE WHEN le.Id IS NULL THEN N'WILL_INSERT' ELSE N'ALREADY_EXISTS' END AS Action
    FROM @Targets t
    LEFT JOIN gp.LegalEntity le
      ON le.CompanyId = @TenantCompanyId AND le.Code = t.Code AND le.IsDeleted = 0;

    INSERT INTO gp.LegalEntity
    (
        PublicId, CompanyId, OrganizationId, CountryRegionId,
        Code, Name, CountryCode, CurrencyCode,
        ConfigurationStatus, Status,
        CreatedDate, IsDeleted, IsActive
    )
    SELECT
        NEWID(), @TenantCompanyId, @GpOrgId, t.RegionId,
        t.Code, t.Name, t.CountryCode, t.CurrencyCode,
        N'NotConfigured', N'Active', SYSUTCDATETIME(), 0, 1
    FROM @Targets t
    WHERE NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity le
        WHERE le.CompanyId = @TenantCompanyId AND le.Code = t.Code AND le.IsDeleted = 0);

    DECLARE @Missing TABLE (TargetName nvarchar(200) NOT NULL);
    INSERT INTO @Missing (TargetName)
    SELECT v.TargetName
    FROM (VALUES
        (N'Tealvue'), (N'Aetram Infotech'), (N'Aetram Group India'),
        (N'Aetram Finserv'), (N'Aetram Bullion'), (N'Aetram Trades FZCO')
    ) v(TargetName)
    WHERE NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity le
        WHERE le.CompanyId = @TenantCompanyId AND le.IsDeleted = 0 AND le.IsActive = 1
          AND (
                (v.TargetName = N'Tealvue' AND le.Code = N'TEALVUE-IN')
             OR (v.TargetName = N'Aetram Infotech' AND le.Code = N'AETRAM-IN')
             OR (v.TargetName = N'Aetram Group India' AND le.Code = N'AETRAM-GROUP-IN')
             OR (v.TargetName = N'Aetram Finserv' AND le.Code = N'FINSERV-AE')
             OR (v.TargetName = N'Aetram Bullion' AND le.Code = N'BULLION-AE')
             OR (v.TargetName = N'Aetram Trades FZCO' AND le.Code = N'TRADES-AE')
          ));

    IF EXISTS (SELECT 1 FROM @Missing)
    BEGIN
        SELECT TargetName AS AmbiguousOrMissingTarget FROM @Missing;
        THROW 50008, N'Backfill incomplete — missing active targets.', 1;
    END;

    SELECT N'SUMMARY' AS Phase,
           (SELECT COUNT(*) FROM org.OrganizationGroup WHERE OrganizationCode = N'AG' AND IsDeleted = 0) AS Groups,
           (SELECT COUNT(*) FROM org.CountryRegion WHERE OrganizationGroupId = @GroupId AND IsDeleted = 0) AS Regions,
           (SELECT COUNT(*) FROM gp.LegalEntity WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND IsActive = 1 AND CountryCode = 'IN') AS ActiveIn,
           (SELECT COUNT(*) FROM gp.LegalEntity WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND IsActive = 1 AND CountryCode = 'AE') AS ActiveAe;

    COMMIT TRAN;
    PRINT N'901_OrganizationHierarchy_Backfill.sql — OK';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    THROW;
END CATCH;
GO
