/*
  Add missing target legal entities (idempotent).

  Target set (per product request):
    IN: Aetram Trades Pvt Ltd, Aetram Infotech, Aetram Business Solutions, Tealvue
    AE: Aetram Trades FZCO, Aetram Bullion LLC, Aetram Finserv LLC, Aetram Business Solutions

  This script:
    - Inserts TRADES-IN (Aetram Trades Pvt Ltd) if missing
    - Inserts BSOL-IN (Aetram Business Solutions India) if missing
    - Reactivates + renames AETRAM-AE → Aetram Business Solutions (UAE)
    - Grants UserEntityAccess for new/reactivated LEs to users who already
      have active access to another LE in the same company + country

  Defaults to ABS (CompanyId=26). Override @TenantCompanyId / @TenantCode for AIPL.
  Does NOT deactivate Aetram Group India or rename Finserv/Bullion (add-only).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

DECLARE @TenantCompanyId bigint = 26;
DECLARE @TenantCode nvarchar(30) = N'ABS';
DECLARE @GpOrgId bigint;
DECLARE @RegionInId bigint;
DECLARE @RegionAeId bigint;

BEGIN TRY
    BEGIN TRAN;

    IF NOT EXISTS (
        SELECT 1 FROM org.Company
        WHERE Id = @TenantCompanyId AND Code = @TenantCode AND IsDeleted = 0)
        THROW 50002, N'Tenant company not found or Code mismatch.', 1;

    SELECT TOP (1) @GpOrgId = Id
    FROM gp.Organization
    WHERE CompanyId = @TenantCompanyId AND IsDeleted = 0 AND IsActive = 1
    ORDER BY Id;

    IF @GpOrgId IS NULL
        THROW 50004, N'No active gp.Organization for tenant.', 1;

    SELECT @RegionInId = cr.Id
    FROM org.CountryRegion cr
    INNER JOIN org.Company c ON c.OrganizationGroupId = cr.OrganizationGroupId
    WHERE c.Id = @TenantCompanyId AND cr.CountryCode = 'IN' AND cr.IsDeleted = 0;

    SELECT @RegionAeId = cr.Id
    FROM org.CountryRegion cr
    INNER JOIN org.Company c ON c.OrganizationGroupId = cr.OrganizationGroupId
    WHERE c.Id = @TenantCompanyId AND cr.CountryCode = 'AE' AND cr.IsDeleted = 0;

    /* Fallback: any AG-IN / AG-AE region if company not linked */
    IF @RegionInId IS NULL
        SELECT TOP (1) @RegionInId = Id FROM org.CountryRegion WHERE CountryCode = 'IN' AND IsDeleted = 0 ORDER BY Id;
    IF @RegionAeId IS NULL
        SELECT TOP (1) @RegionAeId = Id FROM org.CountryRegion WHERE CountryCode = 'AE' AND IsDeleted = 0 ORDER BY Id;

    /* --- India: Aetram Trades Pvt Ltd --- */
    IF NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity
        WHERE CompanyId = @TenantCompanyId AND Code = N'TRADES-IN' AND IsDeleted = 0)
    BEGIN
        INSERT INTO gp.LegalEntity
        (
            PublicId, CompanyId, OrganizationId, CountryRegionId,
            Code, Name, CountryCode, CurrencyCode,
            ConfigurationStatus, Status,
            CreatedDate, IsDeleted, IsActive
        )
        VALUES
        (
            NEWID(), @TenantCompanyId, @GpOrgId, @RegionInId,
            N'TRADES-IN', N'Aetram Trades Pvt Ltd', 'IN', 'INR',
            N'NotConfigured', N'Active',
            SYSUTCDATETIME(), 0, 1
        );
        PRINT N'Inserted TRADES-IN (Aetram Trades Pvt Ltd).';
    END
    ELSE
    BEGIN
        UPDATE gp.LegalEntity
        SET Name = N'Aetram Trades Pvt Ltd',
            Status = N'Active',
            IsActive = 1,
            CountryRegionId = COALESCE(CountryRegionId, @RegionInId),
            ModifiedDate = SYSUTCDATETIME()
        WHERE CompanyId = @TenantCompanyId AND Code = N'TRADES-IN' AND IsDeleted = 0
          AND (Name <> N'Aetram Trades Pvt Ltd' OR Status <> N'Active' OR IsActive <> 1);
        PRINT N'TRADES-IN already present (ensured Active).';
    END;

    /* --- India: Aetram Business Solutions --- */
    IF NOT EXISTS (
        SELECT 1 FROM gp.LegalEntity
        WHERE CompanyId = @TenantCompanyId AND Code = N'BSOL-IN' AND IsDeleted = 0)
    BEGIN
        INSERT INTO gp.LegalEntity
        (
            PublicId, CompanyId, OrganizationId, CountryRegionId,
            Code, Name, CountryCode, CurrencyCode,
            ConfigurationStatus, Status,
            CreatedDate, IsDeleted, IsActive
        )
        VALUES
        (
            NEWID(), @TenantCompanyId, @GpOrgId, @RegionInId,
            N'BSOL-IN', N'Aetram Business Solutions', 'IN', 'INR',
            N'NotConfigured', N'Active',
            SYSUTCDATETIME(), 0, 1
        );
        PRINT N'Inserted BSOL-IN (Aetram Business Solutions India).';
    END
    ELSE
    BEGIN
        UPDATE gp.LegalEntity
        SET Name = N'Aetram Business Solutions',
            Status = N'Active',
            IsActive = 1,
            CountryRegionId = COALESCE(CountryRegionId, @RegionInId),
            ModifiedDate = SYSUTCDATETIME()
        WHERE CompanyId = @TenantCompanyId AND Code = N'BSOL-IN' AND IsDeleted = 0
          AND (Name <> N'Aetram Business Solutions' OR Status <> N'Active' OR IsActive <> 1);
        PRINT N'BSOL-IN already present (ensured Active).';
    END;

    /* --- UAE: Aetram Business Solutions (reactivate legacy AETRAM-AE) --- */
    IF EXISTS (
        SELECT 1 FROM gp.LegalEntity
        WHERE CompanyId = @TenantCompanyId AND Code = N'AETRAM-AE' AND IsDeleted = 0)
    BEGIN
        UPDATE gp.LegalEntity
        SET Name = N'Aetram Business Solutions',
            Status = N'Active',
            IsActive = 1,
            CountryRegionId = COALESCE(CountryRegionId, @RegionAeId),
            ModifiedDate = SYSUTCDATETIME()
        WHERE CompanyId = @TenantCompanyId AND Code = N'AETRAM-AE' AND IsDeleted = 0;
        PRINT N'Reactivated AETRAM-AE as Aetram Business Solutions (UAE).';
    END
    ELSE
    BEGIN
        INSERT INTO gp.LegalEntity
        (
            PublicId, CompanyId, OrganizationId, CountryRegionId,
            Code, Name, CountryCode, CurrencyCode,
            ConfigurationStatus, Status,
            CreatedDate, IsDeleted, IsActive
        )
        VALUES
        (
            NEWID(), @TenantCompanyId, @GpOrgId, @RegionAeId,
            N'AETRAM-AE', N'Aetram Business Solutions', 'AE', 'AED',
            N'NotConfigured', N'Active',
            SYSUTCDATETIME(), 0, 1
        );
        PRINT N'Inserted AETRAM-AE (Aetram Business Solutions UAE).';
    END;

    /* --- UEA: grant new/reactivated LEs to users with same-country access --- */
    ;WITH TargetLes AS (
        SELECT le.Id AS LegalEntityId, le.CountryCode, le.CompanyId
        FROM gp.LegalEntity le
        WHERE le.CompanyId = @TenantCompanyId
          AND le.IsDeleted = 0
          AND le.IsActive = 1
          AND le.Status = N'Active'
          AND le.Code IN (N'TRADES-IN', N'BSOL-IN', N'AETRAM-AE')
    ),
    SeedUsers AS (
        SELECT DISTINCT uea.UserId, uea.GlobalIdentityId, uea.CompanyId, le.CountryCode
        FROM sec.UserEntityAccess uea
        INNER JOIN gp.LegalEntity le ON le.Id = uea.LegalEntityId AND le.IsDeleted = 0
        WHERE uea.CompanyId = @TenantCompanyId
          AND uea.IsDeleted = 0
          AND uea.IsActive = 1
    )
    INSERT INTO sec.UserEntityAccess
    (
        PublicId, GlobalIdentityId, UserId, CompanyId, LegalEntityId,
        IsActive, LinkStatus, GrantedAt, GrantReason, IsDeleted
    )
    SELECT
        NEWID(),
        su.GlobalIdentityId,
        su.UserId,
        su.CompanyId,
        t.LegalEntityId,
        1,
        N'Verified',
        SYSUTCDATETIME(),
        N'904 missing target LEs',
        0
    FROM SeedUsers su
    INNER JOIN TargetLes t
      ON t.CompanyId = su.CompanyId AND t.CountryCode = su.CountryCode
    WHERE NOT EXISTS (
        SELECT 1 FROM sec.UserEntityAccess x
        WHERE x.UserId = su.UserId
          AND x.LegalEntityId = t.LegalEntityId
          AND x.IsDeleted = 0);

    /* Revive soft-deleted/inactive UEA rows for targets */
    UPDATE uea
    SET IsDeleted = 0,
        IsActive = 1,
        LinkStatus = N'Verified',
        RevokedAt = NULL,
        GrantedAt = SYSUTCDATETIME(),
        GrantReason = N'904 missing target LEs'
    FROM sec.UserEntityAccess uea
    INNER JOIN gp.LegalEntity le ON le.Id = uea.LegalEntityId
    WHERE uea.CompanyId = @TenantCompanyId
      AND le.CompanyId = @TenantCompanyId
      AND le.Code IN (N'TRADES-IN', N'BSOL-IN', N'AETRAM-AE')
      AND le.IsDeleted = 0
      AND (uea.IsDeleted = 1 OR uea.IsActive = 0);

    SELECT N'SUMMARY' AS Phase,
           le.Code, le.Name, le.CountryCode, le.Status, le.IsActive
    FROM gp.LegalEntity le
    WHERE le.CompanyId = @TenantCompanyId
      AND le.IsDeleted = 0
      AND le.IsActive = 1
      AND le.Status = N'Active'
    ORDER BY le.CountryCode, le.Name;

    COMMIT TRAN;
    PRINT N'904_AddMissingTargetLegalEntities.sql — OK';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    THROW;
END CATCH;
GO
