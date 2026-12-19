#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollHubService
{
    Task<GlobalPayrollDashboardDto> GetDashboardAsync(CancellationToken cancellationToken);
    Task<GlobalPayrollOrganizationSummaryDto> GetOrganizationDashboardAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollOrganizationDto>> ListOrganizationsAsync(
        string? search,
        string? status,
        string? countryCode,
        CancellationToken cancellationToken);
    Task<GlobalPayrollOrganizationDetailDto> GetOrganizationAsync(Guid id, CancellationToken cancellationToken);
    Task<GlobalPayrollOrganizationDetailDto> SaveOrganizationAsync(
        SaveGlobalPayrollOrganizationDto dto,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListOrganizationLegalEntitiesAsync(
        Guid organizationId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListLegalEntitiesAsync(
        string? search,
        string? countryCode,
        string? configurationStatus,
        CancellationToken cancellationToken);
    Task<GlobalPayrollLegalEntityDetailDto> GetLegalEntityAsync(Guid id, CancellationToken cancellationToken);
    Task<GlobalPayrollLegalEntityDetailDto> SaveLegalEntityAsync(
        SaveGlobalPayrollLegalEntityDto dto,
        CancellationToken cancellationToken);
    Task<GlobalPayrollConfigurationReadinessDto> GetConfigurationReadinessAsync(
        Guid legalEntityId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollCountryPackDto>> ListCountryPacksAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollCountryOptionDto>> ListCountryOptionsAsync(CancellationToken cancellationToken);
}

public sealed class GlobalPayrollHubService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollDemoPackageService? demoPackages = null) : IGlobalPayrollHubService
{
    public async Task<GlobalPayrollDashboardDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        await TryEnsureDemoPackagesAsync(cancellationToken);

        var organizations = await GlobalPayrollTenantQuery.Organizations(db, scope).CountAsync(cancellationToken);
        var entities = await GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser).AsNoTracking().ToListAsync(cancellationToken);
        var countries = entities.Select(e => e.CountryCode).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var activeConfigurations = entities.Count(e =>
            string.Equals(e.ConfigurationStatus, "Configured", StringComparison.OrdinalIgnoreCase)
            && e.IsActive
            && !string.Equals(e.Status, "Inactive", StringComparison.OrdinalIgnoreCase));

        return new GlobalPayrollDashboardDto(organizations, entities.Count, countries, activeConfigurations);
    }

    public async Task<GlobalPayrollOrganizationSummaryDto> GetOrganizationDashboardAsync(
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);

        var orgs = await GlobalPayrollTenantQuery.Organizations(db, scope).AsNoTracking().ToListAsync(cancellationToken);
        var entities = await GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser).AsNoTracking().ToListAsync(cancellationToken);
        var activeOrgs = orgs.Count(o =>
            o.IsActive && string.Equals(o.Status, "Active", StringComparison.OrdinalIgnoreCase));
        var countries = entities.Select(e => e.CountryCode).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return new GlobalPayrollOrganizationSummaryDto(orgs.Count, activeOrgs, entities.Count, countries);
    }

    public async Task<IReadOnlyList<GlobalPayrollOrganizationDto>> ListOrganizationsAsync(
        string? search,
        string? status,
        string? countryCode,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        await TryEnsureDemoPackagesAsync(cancellationToken);

        var tenantName = await ResolveTenantNameAsync(cancellationToken);
        var query = GlobalPayrollTenantQuery.Organizations(db, scope)
            .AsNoTracking()
            .Include(o => o.LegalEntities.Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId))
            .Include(o => o.ParentOrganization)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(o =>
                o.Name.Contains(term)
                || o.Code.Contains(term)
                || (o.Description != null && o.Description.Contains(term))
                || (o.PrimaryContact != null && o.PrimaryContact.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(o => o.Status == status);

        var rows = await query.OrderBy(o => o.Name).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(countryCode)
            && !string.Equals(countryCode, "all", StringComparison.OrdinalIgnoreCase))
        {
            rows = rows
                .Where(o => o.LegalEntities.Any(e =>
                    !e.IsDeleted
                    && string.Equals(e.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        return rows.Select(o => MapOrganizationListItem(o, tenantName)).ToList();
    }

    public async Task<GlobalPayrollOrganizationDetailDto> GetOrganizationAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        var org = await LoadOrganizationAsync(id, cancellationToken);
        return await MapOrganizationDetailAsync(org, cancellationToken);
    }

    public async Task<GlobalPayrollOrganizationDetailDto> SaveOrganizationAsync(
        SaveGlobalPayrollOrganizationDto dto,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(dto.Code))
            throw new InvalidOperationException("Organization code is required.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Organization name is required.");

        var code = dto.Code.Trim();
        long? parentId = null;
        if (dto.ParentOrganizationId is Guid parentPublicId && parentPublicId != Guid.Empty)
        {
            var parent = await GlobalPayrollTenantQuery.Organizations(db, scope)
                .FirstOrDefaultAsync(o => o.PublicId == parentPublicId, cancellationToken)
                ?? throw new KeyNotFoundException("Parent organization was not found.");
            parentId = parent.Id;
        }

        GpOrganization org;
        var isCreate = dto.Id is null || dto.Id == Guid.Empty;
        if (!isCreate)
        {
            org = await GlobalPayrollTenantQuery.Organizations(db, scope)
                .Include(o => o.LegalEntities.Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId))
                .Include(o => o.ParentOrganization)
                .FirstOrDefaultAsync(o => o.PublicId == dto.Id, cancellationToken)
                ?? throw new KeyNotFoundException("Organization was not found.");

            if (parentId == org.Id)
                throw new InvalidOperationException("An organization cannot be its own parent.");

            var duplicate = await GlobalPayrollTenantQuery.Organizations(db, scope).AnyAsync(
                o => o.Id != org.Id && o.Code.ToLower() == code.ToLower(),
                cancellationToken);
            if (duplicate)
                throw new InvalidOperationException($"Organization code '{code}' already exists.");

            ApplyOrganizationFields(org, dto, code, parentId);
            org.ModifiedDate = DateTime.UtcNow;
            org.ModifiedBy = scope.UserId;
            await WriteOrganizationActivityAsync(
                org.Id,
                "Updated",
                $"Organization '{org.Name}' was updated.",
                cancellationToken);
        }
        else
        {
            var duplicate = await GlobalPayrollTenantQuery.Organizations(db, scope)
                .AnyAsync(o => o.Code.ToLower() == code.ToLower(), cancellationToken);
            if (duplicate)
                throw new InvalidOperationException($"Organization code '{code}' already exists.");

            org = new GpOrganization
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                IsActive = true,
            };
            ApplyOrganizationFields(org, dto, code, parentId);
            db.GpOrganizations.Add(org);
            await db.SaveChangesAsync(cancellationToken);
            await WriteOrganizationActivityAsync(
                org.Id,
                "Created",
                $"Organization '{org.Name}' was created.",
                cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        // Map from the tracked entity — avoid a full reload that previously used an invalid
        // ThenInclude(LegalEntity → Organization) and surfaced EF NavigationBaseIncludeIgnored.
        if (parentId is not null && org.ParentOrganization is null)
            await db.Entry(org).Reference(o => o.ParentOrganization).LoadAsync(cancellationToken);

        return await MapOrganizationDetailAsync(org, cancellationToken);
    }

    public async Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListOrganizationLegalEntitiesAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        var org = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.PublicId == organizationId, cancellationToken)
            ?? throw new KeyNotFoundException("Organization was not found.");

        var rows = await GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser)
            .AsNoTracking()
            .Include(e => e.Organization)
            .Where(e => e.OrganizationId == org.Id)
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken);
        return rows.Select(MapListItem).ToList();
    }

    public async Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListLegalEntitiesAsync(
        string? search,
        string? countryCode,
        string? configurationStatus,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);

        var query = GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser)
            .AsNoTracking()
            .Include(e => e.Organization)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.Name.Contains(term)
                || e.Code.Contains(term)
                || e.Organization.Name.Contains(term)
                || e.CountryCode.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(countryCode))
            query = query.Where(e => e.CountryCode == countryCode);

        if (!string.IsNullOrWhiteSpace(configurationStatus))
            query = query.Where(e => e.ConfigurationStatus == configurationStatus);

        var rows = await query
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken);

        return rows.Select(MapListItem).ToList();
    }

    public async Task<GlobalPayrollLegalEntityDetailDto> GetLegalEntityAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        var entity = await LoadEntityAsync(id, cancellationToken);
        return await MapDetailAsync(entity, cancellationToken);
    }

    public async Task<GlobalPayrollLegalEntityDetailDto> SaveLegalEntityAsync(
        SaveGlobalPayrollLegalEntityDto dto,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);

        if (dto.OrganizationId == Guid.Empty)
            throw new InvalidOperationException("Organization is required.");
        if (string.IsNullOrWhiteSpace(dto.Code))
            throw new InvalidOperationException("Legal entity code is required.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Legal entity name is required.");
        if (string.IsNullOrWhiteSpace(dto.CountryCode) || dto.CountryCode.Trim().Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");
        if (string.IsNullOrWhiteSpace(dto.CurrencyCode) || dto.CurrencyCode.Trim().Length != 3)
            throw new InvalidOperationException("A valid 3-letter currency code is required.");

        var organization = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .FirstOrDefaultAsync(o => o.PublicId == dto.OrganizationId, cancellationToken)
            ?? throw new KeyNotFoundException("Organization was not found.");

        var countryCode = dto.CountryCode.Trim().ToUpperInvariant();
        var currency = dto.CurrencyCode.Trim().ToUpperInvariant();
        var code = dto.Code.Trim();

        GpLegalEntity entity;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            entity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
                .Include(e => e.ConfigurationSections)
                .Include(e => e.Organization)
                .FirstOrDefaultAsync(e => e.PublicId == publicId, cancellationToken)
                ?? throw new KeyNotFoundException("Legal entity was not found.");
            LegalEntityScope.EnsureAuthorized(currentUser, entity.CompanyId, entity.Id);

            var duplicate = await GlobalPayrollTenantQuery.LegalEntities(db, scope).AnyAsync(
                e => e.Id != entity.Id && e.Code == code,
                cancellationToken);
            if (duplicate)
                throw new InvalidOperationException($"Legal entity code '{code}' already exists.");

            entity.OrganizationId = organization.Id;
            entity.Code = code;
            entity.Name = dto.Name.Trim();
            entity.CountryCode = countryCode;
            entity.StateProvince = NullIfWhiteSpace(dto.StateProvince);
            entity.RegistrationNumber = NullIfWhiteSpace(dto.RegistrationNumber);
            entity.CurrencyCode = currency;
            entity.TimeZoneId = NullIfWhiteSpace(dto.TimeZoneId);
            entity.FinancialYear = NullIfWhiteSpace(dto.FinancialYear);
            entity.PayrollFrequency = NullIfWhiteSpace(dto.PayrollFrequency);
            entity.Address = NullIfWhiteSpace(dto.Address);
            entity.Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim();
            entity.IsActive = !string.Equals(entity.Status, "Inactive", StringComparison.OrdinalIgnoreCase);
            entity.ModifiedDate = DateTime.UtcNow;
            entity.ModifiedBy = scope.UserId;
        }
        else
        {
            var duplicate = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
                .AnyAsync(e => e.Code == code, cancellationToken);
            if (duplicate)
                throw new InvalidOperationException($"Legal entity code '{code}' already exists.");

            entity = new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = organization.Id,
                Code = code,
                Name = dto.Name.Trim(),
                CountryCode = countryCode,
                StateProvince = NullIfWhiteSpace(dto.StateProvince),
                RegistrationNumber = NullIfWhiteSpace(dto.RegistrationNumber),
                CurrencyCode = currency,
                TimeZoneId = NullIfWhiteSpace(dto.TimeZoneId)
                    ?? (GlobalPayrollHubRules.Countries.TryGetValue(countryCode, out var meta)
                        ? meta.TimeZone
                        : null),
                FinancialYear = NullIfWhiteSpace(dto.FinancialYear),
                PayrollFrequency = NullIfWhiteSpace(dto.PayrollFrequency) ?? "Monthly",
                Address = NullIfWhiteSpace(dto.Address),
                ConfigurationStatus = "NotConfigured",
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim(),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                IsActive = true,
            };
            db.GpLegalEntities.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            await EnsureSectionsAsync(entity, seedConfigured: false, cancellationToken);
        }

        entity.ConfigurationStatus = GlobalPayrollHubRules.DeriveEntityConfigurationStatus(
            entity.ConfigurationSections.Where(s => !s.IsDeleted).Select(s => s.Status));
        await db.SaveChangesAsync(cancellationToken);

        return await GetLegalEntityAsync(entity.PublicId, cancellationToken);
    }

    public async Task<GlobalPayrollConfigurationReadinessDto> GetConfigurationReadinessAsync(
        Guid legalEntityId,
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);
        var entity = await LoadEntityAsync(legalEntityId, cancellationToken);
        return BuildReadiness(entity);
    }

    public async Task<IReadOnlyList<GlobalPayrollCountryPackDto>> ListCountryPacksAsync(
        CancellationToken cancellationToken)
    {
        await EnsureFoundationAsync(cancellationToken);

        var packs = await db.GpCountryPacks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.IsActive && (p.CompanyId == null || p.CompanyId == scope.CompanyId))
            .OrderBy(p => p.CountryCode)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return packs.Select(p => new GlobalPayrollCountryPackDto(
            p.PublicId,
            p.Code,
            p.Name,
            p.CountryCode,
            p.VersionLabel,
            p.CurrencyCode,
            p.Status)).ToList();
    }

    public Task<IReadOnlyList<GlobalPayrollCountryOptionDto>> ListCountryOptionsAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<GlobalPayrollCountryOptionDto>>(
            GlobalPayrollHubRules.Countries
                .OrderBy(kv => kv.Value.Name)
                .Select(kv => new GlobalPayrollCountryOptionDto(
                    kv.Key,
                    kv.Value.Name,
                    kv.Value.Currency,
                    kv.Value.TimeZone))
                .ToList());

    async Task EnsureFoundationAsync(CancellationToken cancellationToken)
    {
        // System admins bypass tenant filters; always key foundation off the active company.
        if (await db.GpOrganizations.IgnoreQueryFilters()
                .AnyAsync(o => !o.IsDeleted && o.CompanyId == scope.CompanyId, cancellationToken))
            return;

        await SeedDemoDataAsync(cancellationToken);
    }

    async Task TryEnsureDemoPackagesAsync(CancellationToken cancellationToken)
    {
        if (demoPackages is null)
            return;
        try
        {
            await demoPackages.EnsureInstalledForCompanyAsync(null, cancellationToken);
        }
        catch
        {
            // Best-effort; hub reads must not fail when demo seeding has issues.
        }
    }

    async Task SeedDemoDataAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var packs = await db.GpCountryPacks
            .IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.CompanyId == null)
            .ToListAsync(cancellationToken);

        static GpCountryPack MakePack(
            string code, string name, string country, string currency, DateTime created) =>
            new()
            {
                PublicId = Guid.NewGuid(),
                CompanyId = null,
                Code = code,
                Name = name,
                CountryCode = country,
                VersionLabel = "2026.1",
                CurrencyCode = currency,
                Status = "Published",
                CreatedDate = created,
                IsActive = true,
            };

        // Ensure platform packs for all supported countries (idempotent for existing DBs).
        (string Code, string Name, string Country, string Currency)[] requiredPacks =
        [
            ("IND_CORE", "India Core Payroll Pack", "IN", "INR"),
            ("USA_FIT", "United States FIT Pack", "US", "USD"),
            ("UAE_STAT", "UAE Statutory Pack", "AE", "AED"),
            ("UK_PAYE", "United Kingdom PAYE Pack", "GB", "GBP"),
            ("LK_CORE", "Sri Lanka Core Payroll Pack", "LK", "LKR"),
        ];

        var added = false;
        foreach (var req in requiredPacks)
        {
            if (packs.Any(p =>
                    string.Equals(p.Code, req.Code, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(p.CountryCode, req.Country, StringComparison.OrdinalIgnoreCase)))
                continue;

            var pack = MakePack(req.Code, req.Name, req.Country, req.Currency, now);
            packs.Add(pack);
            db.GpCountryPacks.Add(pack);
            added = true;
        }

        if (added)
            await db.SaveChangesAsync(cancellationToken);

        GpCountryPack PackFor(string country) =>
            packs.First(p => string.Equals(p.CountryCode, country, StringComparison.OrdinalIgnoreCase));

        var orgAbc = new GpOrganization
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = "ABC",
            Name = "ABC Technologies",
            Description = "Global Technology Group",
            OrganizationType = "Corporate",
            PrimaryContact = "Mr. Ravi Kumar",
            ContactEmail = "ravi.kumar@abctech.com",
            ContactPhone = "+91 98765 43210",
            Address = "Bengaluru, Karnataka, India",
            DefaultCurrencyCode = "INR",
            DefaultTimeZoneId = "Asia/Kolkata",
            Status = "Active",
            CreatedDate = now.AddDays(-40),
            CreatedBy = scope.UserId,
            ModifiedDate = now.AddDays(-6),
            IsActive = true,
        };
        var orgGlobal = new GpOrganization
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = "GTECH",
            Name = "Global Tech",
            Description = "Middle East Operations",
            OrganizationType = "Corporate",
            PrimaryContact = "Ms. Sara Al Hashimi",
            ContactEmail = "sara.hashimi@globaltech.ae",
            ContactPhone = "+971 50 123 4567",
            Address = "Dubai, UAE",
            DefaultCurrencyCode = "AED",
            DefaultTimeZoneId = "Asia/Dubai",
            Status = "Active",
            CreatedDate = now.AddDays(-28),
            CreatedBy = scope.UserId,
            ModifiedDate = now.AddDays(-4),
            IsActive = true,
        };
        var orgXyz = new GpOrganization
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = "XYZ",
            Name = "XYZ Solutions",
            Description = "European Services Division",
            OrganizationType = "Corporate",
            PrimaryContact = "Mr. James Carter",
            ContactEmail = "james.carter@xyzsolutions.co.uk",
            ContactPhone = "+44 20 7946 0958",
            Address = "London, United Kingdom",
            DefaultCurrencyCode = "GBP",
            DefaultTimeZoneId = "Europe/London",
            Status = "Active",
            CreatedDate = now.AddDays(-22),
            CreatedBy = scope.UserId,
            ModifiedDate = now.AddDays(-3),
            IsActive = true,
        };
        db.GpOrganizations.AddRange(orgAbc, orgGlobal, orgXyz);
        await db.SaveChangesAsync(cancellationToken);

        db.GpOrganizationActivities.AddRange(
            new GpOrganizationActivity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgAbc.Id,
                Action = "Created",
                Summary = "Organization 'ABC Technologies' was created.",
                ActorUserId = scope.UserId,
                CreatedDate = orgAbc.CreatedDate,
            },
            new GpOrganizationActivity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgAbc.Id,
                Action = "Updated",
                Summary = "Contact and currency defaults were updated.",
                ActorUserId = scope.UserId,
                CreatedDate = orgAbc.ModifiedDate ?? now,
            });
        await db.SaveChangesAsync(cancellationToken);

        var entities = new List<(GpLegalEntity Entity, bool FullyConfigured, bool InProgress)>
        {
            (new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgAbc.Id,
                Code = "LE-IND-001",
                Name = "ABC Tech India Pvt Ltd",
                CountryCode = "IN",
                StateProvince = "Karnataka",
                RegistrationNumber = "U72900KA2015PTC001",
                CurrencyCode = "INR",
                TimeZoneId = "Asia/Kolkata",
                FinancialYear = "April-March",
                PayrollFrequency = "Monthly",
                Address = "Bengaluru, Karnataka, India",
                CountryPackId = PackFor("IN").Id,
                Status = "Active",
                CreatedDate = now.AddDays(-40),
                CreatedBy = scope.UserId,
                ModifiedDate = now.AddDays(-2),
                IsActive = true,
            }, true, false),
            (new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgAbc.Id,
                Code = "LE-USA-001",
                Name = "ABC Tech USA Inc",
                CountryCode = "US",
                StateProvince = "California",
                RegistrationNumber = "C-USA-44211",
                CurrencyCode = "USD",
                TimeZoneId = "America/Los_Angeles",
                FinancialYear = "January-December",
                PayrollFrequency = "BiWeekly",
                Address = "San Francisco, CA, USA",
                CountryPackId = PackFor("US").Id,
                Status = "Active",
                CreatedDate = now.AddDays(-35),
                CreatedBy = scope.UserId,
                ModifiedDate = now.AddDays(-5),
                IsActive = true,
            }, true, false),
            (new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgGlobal.Id,
                Code = "LE-UAE-001",
                Name = "Global Tech UAE LLC",
                CountryCode = "AE",
                StateProvince = "Dubai",
                RegistrationNumber = "AE-LLC-90821",
                CurrencyCode = "AED",
                TimeZoneId = "Asia/Dubai",
                FinancialYear = "January-December",
                PayrollFrequency = "Monthly",
                Address = "Dubai, UAE",
                CountryPackId = PackFor("AE").Id,
                Status = "Active",
                CreatedDate = now.AddDays(-20),
                CreatedBy = scope.UserId,
                ModifiedDate = now.AddDays(-1),
                IsActive = true,
            }, false, true),
            (new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgXyz.Id,
                Code = "LE-UK-001",
                Name = "XYZ Solutions UK Ltd",
                CountryCode = "GB",
                StateProvince = "England",
                RegistrationNumber = "UK-LTD-33102",
                CurrencyCode = "GBP",
                TimeZoneId = "Europe/London",
                FinancialYear = "April-March",
                PayrollFrequency = "Monthly",
                Address = "London, United Kingdom",
                CountryPackId = PackFor("GB").Id,
                Status = "Active",
                CreatedDate = now.AddDays(-18),
                CreatedBy = scope.UserId,
                ModifiedDate = now.AddDays(-3),
                IsActive = true,
            }, true, false),
            (new GpLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = orgXyz.Id,
                Code = "LE-IND-002",
                Name = "XYZ Solutions India",
                CountryCode = "IN",
                StateProvince = "Maharashtra",
                RegistrationNumber = "U72200MH2019PTC002",
                CurrencyCode = "INR",
                TimeZoneId = "Asia/Kolkata",
                FinancialYear = "April-March",
                PayrollFrequency = "Monthly",
                Address = "Mumbai, Maharashtra, India",
                Status = "Active",
                CreatedDate = now.AddDays(-10),
                CreatedBy = scope.UserId,
                ModifiedDate = now.AddDays(-10),
                IsActive = true,
            }, false, false),
        };

        foreach (var (entity, _, _) in entities)
            db.GpLegalEntities.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var (entity, fullyConfigured, inProgress) in entities)
        {
            await EnsureSectionsAsync(entity, seedConfigured: fullyConfigured, cancellationToken, inProgress);
            entity.ConfigurationStatus = GlobalPayrollHubRules.DeriveEntityConfigurationStatus(
                entity.ConfigurationSections.Select(s => s.Status));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureSectionsAsync(
        GpLegalEntity entity,
        bool seedConfigured,
        CancellationToken cancellationToken,
        bool inProgress = false)
    {
        if (entity.ConfigurationSections.Count == 0)
        {
            var existing = await db.GpEntityConfigurationSections
                .Where(s => s.LegalEntityId == entity.Id)
                .ToListAsync(cancellationToken);
            foreach (var row in existing)
                entity.ConfigurationSections.Add(row);
        }

        var now = DateTime.UtcNow;
        foreach (var key in GlobalPayrollHubRules.MandatorySections)
        {
            if (entity.ConfigurationSections.Any(s =>
                    !s.IsDeleted && string.Equals(s.SectionKey, key, StringComparison.OrdinalIgnoreCase)))
                continue;

            string status;
            string? summary;
            if (seedConfigured)
            {
                status = string.Equals(key, "CountryPack", StringComparison.OrdinalIgnoreCase)
                    ? "Applied"
                    : "Configured";
                summary = status == "Applied"
                    ? "Country pack applied"
                    : "Configuration complete";
            }
            else if (inProgress)
            {
                var configuredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "CountryPack", "PayrollCalendar", "Components", "FormulaBuilder",
                };
                if (configuredKeys.Contains(key))
                {
                    status = string.Equals(key, "CountryPack", StringComparison.OrdinalIgnoreCase)
                        ? "Applied"
                        : "Configured";
                    summary = "Configuration complete";
                }
                else if (string.Equals(key, "SalaryStructures", StringComparison.OrdinalIgnoreCase))
                {
                    status = "InProgress";
                    summary = "Structure draft in progress";
                }
                else
                {
                    status = "NotConfigured";
                    summary = "Not started";
                }
            }
            else
            {
                status = "NotConfigured";
                summary = "Not started";
            }

            var section = new GpEntityConfigurationSection
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                LegalEntityId = entity.Id,
                SectionKey = key,
                Status = status,
                Summary = summary,
                IsMandatory = true,
                CreatedDate = now,
                CreatedBy = scope.UserId,
            };
            db.GpEntityConfigurationSections.Add(section);
            entity.ConfigurationSections.Add(section);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<GpLegalEntity> LoadEntityAsync(Guid id, CancellationToken cancellationToken)
    {
        // Authorize first (company + session legal entity), then load with includes.
        var authorized = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, id, cancellationToken);

        return await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .Include(e => e.Organization)
            .Include(e => e.ConfigurationSections)
            .Include(e => e.CountryPack)
            .FirstOrDefaultAsync(e => e.Id == authorized.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Legal entity was not found.");
    }

    async Task<GlobalPayrollLegalEntityDetailDto> MapDetailAsync(
        GpLegalEntity entity,
        CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        var readiness = BuildReadiness(entity);
        return new GlobalPayrollLegalEntityDetailDto(
            entity.PublicId,
            entity.Code,
            entity.Name,
            entity.Organization.PublicId,
            entity.Organization.Name,
            entity.CountryCode,
            GlobalPayrollHubRules.CountryName(entity.CountryCode),
            entity.StateProvince,
            entity.RegistrationNumber,
            entity.CurrencyCode,
            entity.TimeZoneId,
            entity.FinancialYear,
            entity.PayrollFrequency,
            entity.Address,
            entity.ConfigurationStatus,
            entity.Status,
            entity.CreatedDate,
            entity.ModifiedDate ?? entity.CreatedDate,
            readiness);
    }

    GlobalPayrollConfigurationReadinessDto BuildReadiness(GpLegalEntity entity)
    {
        var sections = GlobalPayrollHubRules.MandatorySections.Select(key =>
        {
            var row = entity.ConfigurationSections.FirstOrDefault(s =>
                !s.IsDeleted && string.Equals(s.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            var meta = GlobalPayrollHubRules.SectionMeta[key];
            var status = row?.Status ?? "NotConfigured";
            var summary = row?.Summary;
            if (string.Equals(key, "CountryPack", StringComparison.OrdinalIgnoreCase)
                && entity.CountryPack is not null
                && string.IsNullOrWhiteSpace(summary))
            {
                summary = $"{entity.CountryPack.Name} · v{entity.CountryPack.VersionLabel}";
            }

            return new GlobalPayrollConfigurationSectionDto(
                key,
                meta.Title,
                summary ?? meta.Description,
                status,
                summary,
                row?.IsMandatory ?? true);
        }).ToList();

        var mandatory = sections.Where(s => s.IsMandatory).ToList();
        var completed = mandatory.Count(s => GlobalPayrollHubRules.IsConfiguredStatus(s.Status));
        var pending = mandatory.Count - completed;
        var percent = mandatory.Count == 0 ? 0 : (int)Math.Round(100d * completed / mandatory.Count);
        var ready = pending == 0 && mandatory.Count > 0;
        var message = ready
            ? "Payroll configuration is complete and ready for runs."
            : pending == mandatory.Count
                ? "Configuration has not started. Complete all mandatory sections."
                : $"{pending} mandatory section{(pending == 1 ? "" : "s")} still pending.";

        return new GlobalPayrollConfigurationReadinessDto(
            entity.PublicId,
            completed,
            pending,
            mandatory.Count,
            percent,
            ready,
            message,
            sections);
    }

    static GlobalPayrollLegalEntityListItemDto MapListItem(GpLegalEntity entity) =>
        new(
            entity.PublicId,
            entity.Code,
            entity.Name,
            entity.Organization.PublicId,
            entity.Organization.Name,
            entity.CountryCode,
            GlobalPayrollHubRules.CountryName(entity.CountryCode),
            entity.CurrencyCode,
            entity.ConfigurationStatus,
            entity.Status,
            entity.CreatedDate,
            entity.ModifiedDate ?? entity.CreatedDate);

    GlobalPayrollOrganizationDto MapOrganizationListItem(GpOrganization org, string tenantName)
    {
        var activeEntities = FilterSessionLegalEntities(org.LegalEntities).ToList();
        var countries = activeEntities
            .Select(e => e.CountryCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();
        return new GlobalPayrollOrganizationDto(
            org.PublicId,
            org.Code,
            org.Name,
            org.Status,
            activeEntities.Count,
            org.CreatedDate,
            org.ModifiedDate,
            org.Description,
            org.OrganizationType,
            tenantName,
            org.DefaultCurrencyCode,
            org.DefaultTimeZoneId,
            countries,
            org.ParentOrganization?.PublicId,
            org.ParentOrganization?.Name);
    }

    async Task<GlobalPayrollOrganizationDetailDto> MapOrganizationDetailAsync(
        GpOrganization org,
        CancellationToken cancellationToken)
    {
        var tenantName = await ResolveTenantNameAsync(cancellationToken);
        var entities = FilterSessionLegalEntities(org.LegalEntities).OrderBy(e => e.Name).ToList();
        var legalEntityDtos = entities.Select(MapListItem).ToList();
        var countries = entities
            .GroupBy(e => e.CountryCode, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key)
            .Select(g => new GlobalPayrollOrganizationCountryDto(
                g.Key,
                GlobalPayrollHubRules.CountryName(g.Key),
                g.Count(),
                g.Select(e => e.CurrencyCode).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList()))
            .ToList();

        var sectionStatuses = await db.GpEntityConfigurationSections
            .AsNoTracking()
            .Where(s => !s.IsDeleted && entities.Select(e => e.Id).Contains(s.LegalEntityId))
            .Select(s => s.Status)
            .ToListAsync(cancellationToken);
        var configured = sectionStatuses.Count(GlobalPayrollHubRules.IsConfiguredStatus);
        var pending = sectionStatuses.Count - configured;
        var percent = sectionStatuses.Count == 0
            ? 0
            : (int)Math.Round(100d * configured / sectionStatuses.Count);
        var message = sectionStatuses.Count == 0
            ? "No legal entity configuration has started yet."
            : pending == 0
                ? "Organization payroll configuration is complete across legal entities."
                : $"Organization setup is in progress. {pending} configuration{(pending == 1 ? "" : "s")} are pending.";

        var activities = await GlobalPayrollTenantQuery.OrganizationActivities(db, scope)
            .AsNoTracking()
            .Where(a => a.OrganizationId == org.Id)
            .OrderByDescending(a => a.CreatedDate)
            .Take(25)
            .Select(a => new GlobalPayrollOrganizationActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToListAsync(cancellationToken);

        return new GlobalPayrollOrganizationDetailDto(
            org.PublicId,
            org.Code,
            org.Name,
            org.Description,
            org.OrganizationType,
            org.ParentOrganization?.PublicId,
            org.ParentOrganization?.Name,
            org.PrimaryContact,
            org.ContactEmail,
            org.ContactPhone,
            org.Address,
            org.DefaultCurrencyCode,
            org.DefaultTimeZoneId,
            org.Status,
            tenantName,
            entities.Count,
            countries.Count,
            configured,
            pending,
            percent,
            message,
            org.CreatedDate,
            org.ModifiedDate ?? org.CreatedDate,
            legalEntityDtos,
            countries,
            activities);
    }

    IEnumerable<GpLegalEntity> FilterSessionLegalEntities(IEnumerable<GpLegalEntity> entities)
    {
        var rows = entities.Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId);
        if (currentUser.IsSystemAdmin)
            return rows;
        if (currentUser.LegalEntityId is long sessionLe)
            return rows.Where(e => e.Id == sessionLe);
        return Enumerable.Empty<GpLegalEntity>();
    }

    async Task<GpOrganization> LoadOrganizationAsync(Guid id, CancellationToken cancellationToken) =>
        await GlobalPayrollTenantQuery.Organizations(db, scope)
            .Include(o => o.LegalEntities.Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId))
            .Include(o => o.ParentOrganization)
            .FirstOrDefaultAsync(o => o.PublicId == id, cancellationToken)
        ?? throw new KeyNotFoundException("Organization was not found.");

    async Task<string> ResolveTenantNameAsync(CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking()
            .Where(c => c.Id == scope.CompanyId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(company) ? "AETRAM HRMS" : company;
    }

    static void ApplyOrganizationFields(
        GpOrganization org,
        SaveGlobalPayrollOrganizationDto dto,
        string code,
        long? parentId)
    {
        org.Code = code;
        org.Name = dto.Name.Trim();
        org.Description = NullIfWhiteSpace(dto.Description);
        org.OrganizationType = NullIfWhiteSpace(dto.OrganizationType) ?? "Corporate";
        org.ParentOrganizationId = parentId;
        org.PrimaryContact = NullIfWhiteSpace(dto.PrimaryContact);
        org.ContactEmail = NullIfWhiteSpace(dto.ContactEmail);
        org.ContactPhone = NullIfWhiteSpace(dto.ContactPhone);
        org.Address = NullIfWhiteSpace(dto.Address);
        org.DefaultCurrencyCode = NullIfWhiteSpace(dto.DefaultCurrencyCode)?.ToUpperInvariant();
        org.DefaultTimeZoneId = NullIfWhiteSpace(dto.DefaultTimeZoneId);
        org.Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim();
        org.IsActive = !string.Equals(org.Status, "Inactive", StringComparison.OrdinalIgnoreCase);
    }

    async Task WriteOrganizationActivityAsync(
        long organizationId,
        string action,
        string summary,
        CancellationToken cancellationToken)
    {
        db.GpOrganizationActivities.Add(new GpOrganizationActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            OrganizationId = organizationId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
