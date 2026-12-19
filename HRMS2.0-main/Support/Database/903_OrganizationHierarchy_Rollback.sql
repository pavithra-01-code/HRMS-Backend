/*
  PROPOSAL / REVIEW ONLY — reverse Option A additive hierarchy on Local uathrms.
  Do NOT run without explicit approval.

  Removes:
    - CountryRegionId values / column on gp.LegalEntity (after clearing)
    - OrganizationGroupId on org.Company
    - org.CountryRegion / org.OrganizationGroup tables
    - Optionally soft-deletes ONLY the five Option A INSERT codes if unused

  Does NOT:
    - Delete AETRAM-IN / AETRAM-AE
    - Touch pay.PayrollLegalEntity
    - Drop gp.Organization
    - Revoke UserEntityAccess (manual)
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @TenantCompanyId bigint = 26;

BEGIN TRY
    BEGIN TRAN;

    /* Soft-delete Option A inserted LEs only if no UEA / EPP dependents */
    DECLARE @NewCodes TABLE (Code nvarchar(50) NOT NULL);
    INSERT INTO @NewCodes VALUES
        (N'TEALVUE-IN'), (N'AETRAM-GROUP-IN'),
        (N'FINSERV-AE'), (N'BULLION-AE'), (N'TRADES-AE');

    IF EXISTS (
        SELECT 1
        FROM gp.LegalEntity le
        INNER JOIN @NewCodes c ON c.Code = le.Code
        WHERE le.CompanyId = @TenantCompanyId AND le.IsDeleted = 0
          AND (
                EXISTS (SELECT 1 FROM sec.UserEntityAccess uea WHERE uea.LegalEntityId = le.Id AND uea.IsDeleted = 0)
             OR EXISTS (SELECT 1 FROM gp.EmployeePayrollProfile epp WHERE epp.LegalEntityId = le.Id AND epp.IsDeleted = 0)
             OR EXISTS (SELECT 1 FROM gp.PayrollRun pr WHERE pr.LegalEntityId = le.Id AND pr.IsDeleted = 0)
          ))
    BEGIN
        THROW 50091, N'Rollback blocked: Option A LEs have UEA/EPP/PayrollRun dependents.', 1;
    END;

    UPDATE le
    SET IsDeleted = 1,
        IsActive = 0,
        Status = N'Inactive',
        ModifiedDate = SYSUTCDATETIME(),
        DeletedDate = SYSUTCDATETIME()
    FROM gp.LegalEntity le
    INNER JOIN @NewCodes c ON c.Code = le.Code
    WHERE le.CompanyId = @TenantCompanyId AND le.IsDeleted = 0;

    /* Clear region links on remaining LEs */
    IF COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NOT NULL
    BEGIN
        UPDATE gp.LegalEntity
        SET CountryRegionId = NULL, ModifiedDate = SYSUTCDATETIME()
        WHERE CountryRegionId IS NOT NULL;
    END;

    IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NOT NULL
    BEGIN
        UPDATE org.Company
        SET OrganizationGroupId = NULL, ModifiedDate = SYSUTCDATETIME()
        WHERE OrganizationGroupId IS NOT NULL;
    END;

    /* Drop FKs / columns / tables (additive objects only) */
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_gp_LegalEntity_CountryRegion')
        ALTER TABLE [gp].[LegalEntity] DROP CONSTRAINT [FK_gp_LegalEntity_CountryRegion];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_gp_LegalEntity_CountryRegionId' AND object_id = OBJECT_ID(N'gp.LegalEntity'))
        DROP INDEX [IX_gp_LegalEntity_CountryRegionId] ON [gp].[LegalEntity];

    IF COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NOT NULL
        ALTER TABLE [gp].[LegalEntity] DROP COLUMN [CountryRegionId];

    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_org_Company_OrganizationGroup')
        ALTER TABLE [org].[Company] DROP CONSTRAINT [FK_org_Company_OrganizationGroup];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_org_Company_OrganizationGroupId' AND object_id = OBJECT_ID(N'org.Company'))
        DROP INDEX [IX_org_Company_OrganizationGroupId] ON [org].[Company];

    IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NOT NULL
        ALTER TABLE [org].[Company] DROP COLUMN [OrganizationGroupId];

    IF OBJECT_ID(N'org.CountryRegion', N'U') IS NOT NULL
        DROP TABLE [org].[CountryRegion];

    IF OBJECT_ID(N'org.OrganizationGroup', N'U') IS NOT NULL
        DROP TABLE [org].[OrganizationGroup];

    COMMIT TRAN;
    PRINT N'903_OrganizationHierarchy_Rollback.sql — completed (if executed).';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    THROW;
END CATCH;
GO
