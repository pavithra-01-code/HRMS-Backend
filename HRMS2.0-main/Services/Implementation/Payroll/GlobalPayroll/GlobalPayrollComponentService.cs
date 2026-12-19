#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollComponentService
{
    Task<GlobalPayrollComponentSummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollComponentListItemDto>> ListAsync(
        string? search,
        string? category,
        string? status,
        string? countryCode,
        CancellationToken ct);
    Task<GlobalPayrollComponentDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollComponentDetailDto> SaveAsync(SaveGlobalPayrollComponentDto dto, CancellationToken ct);
    Task<GlobalPayrollComponentDetailDto> DuplicateAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollComponentDetailDto> ActivateAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollComponentDetailDto> DeactivateAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollComponentVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollComponentVersionDto> CreateVersionAsync(
        Guid id,
        CreateComponentVersionDto dto,
        CancellationToken ct);
    Task<SeedUaeComponentsResultDto> SeedUaeCatalogAsync(CancellationToken ct);
}

public sealed class GlobalPayrollComponentService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollComponentService
{
    static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        // Legacy / multi-country categories (preserved for existing India records)
        "Earnings", "Deduction", "Contribution", "Benefit",
        "Reimbursement", "Adjustment", "Statutory", "Other",
        // Exact UAE (Dubai) categories
        GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
        GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings,
        GlobalPayrollUaeComponentCatalog.CategoryReimbursements,
        GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings,
        GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
        GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
    };

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public async Task<GlobalPayrollComponentSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var effectiveCountry = LegalEntityScope.ResolveListCountryCode(currentUser, null);
        var items = await ListAsync(null, null, null, effectiveCountry ?? "all", ct);
        return new GlobalPayrollComponentSummaryDto(
            items.Count,
            items.Count(c => string.Equals(c.Status, "Active", StringComparison.OrdinalIgnoreCase)),
            items.Count(c => string.Equals(c.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            items.Count(c => string.Equals(c.Status, "Inactive", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IReadOnlyList<GlobalPayrollComponentListItemDto>> ListAsync(
        string? search,
        string? category,
        string? status,
        string? countryCode,
        CancellationToken ct)
    {
        countryCode = LegalEntityScope.ResolveListCountryCode(currentUser, countryCode) ?? "all";

        // Project only list fields — avoid materializing full version rows (formula blobs).
        var query = QueryComponents()
            .AsNoTracking()
            .Select(c => new
            {
                c.PublicId,
                c.Code,
                c.Name,
                c.Description,
                c.Category,
                c.Status,
                c.ModifiedDate,
                c.CreatedDate,
                VersionLabel = c.CurrentVersion != null ? c.CurrentVersion.VersionLabel : null,
                VersionPublicId = c.CurrentVersion != null ? (Guid?)c.CurrentVersion.PublicId : null,
                CalculationType = c.CurrentVersion != null ? c.CurrentVersion.CalculationType : null,
                FormulaReference = c.CurrentVersion != null ? c.CurrentVersion.FormulaReference : null,
                Taxability = c.CurrentVersion != null ? c.CurrentVersion.Taxability : null,
                CountryApplicabilityJson = c.CurrentVersion != null
                    ? c.CurrentVersion.CountryApplicabilityJson
                    : null,
                CurrencyCode = c.CurrentVersion != null ? c.CurrentVersion.CurrencyCode : null,
                EffectiveFrom = c.CurrentVersion != null ? c.CurrentVersion.EffectiveFrom : null,
            });

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.Name.Contains(term)
                || c.Code.Contains(term)
                || (c.Description != null && c.Description.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
        {
            var cat = category.Trim();
            query = query.Where(c => c.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim();
            query = query.Where(c => c.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(countryCode) && !string.Equals(countryCode, "all", StringComparison.OrdinalIgnoreCase))
        {
            var country = countryCode.Trim().ToUpperInvariant();
            // Push a cheap JSON containment filter to SQL so remote DB transfers fewer rows.
            // Exact isolation is still enforced via ParseCountryCodes below.
            var jsonNeedle = $"\"{country}\"";
            query = query.Where(c =>
                c.CountryApplicabilityJson != null
                && c.CountryApplicabilityJson.Contains(jsonNeedle));
        }

        var rows = await query
            .OrderBy(c => c.Category)
            .ThenBy(c => c.Code)
            .ToListAsync(ct);

        // Resolve linked Formula / Statutory Rule lifecycle status (Published / Draft) scoped by country
        // so both India (IN) and UAE (AE) components reflect formula/rule publish state in the UI.
        var formulaStatuses = await GlobalPayrollTenantQuery.Formulas(db, scope)
            .AsNoTracking()
            .Select(f => new { f.Code, f.MappedComponentCode, f.CountryCode, f.Status })
            .ToListAsync(ct);
        var statutoryStatuses = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Select(r => new { r.Code, r.CountryCode, r.Status })
            .ToListAsync(ct);

        string? ResolveLinkedStatus(string? reference, IReadOnlyList<string> countries)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return null;
            var code = reference.Trim();
            var formulaMatches = formulaStatuses
                .Where(f => string.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (formulaMatches.Count > 0)
            {
                var countryMatch = countries.Count > 0
                    ? formulaMatches.FirstOrDefault(f =>
                        countries.Contains(f.CountryCode, StringComparer.OrdinalIgnoreCase))
                    : null;
                return (countryMatch ?? formulaMatches[0]).Status;
            }

            // Also match formulas mapped to a Statutory Rule reference (e.g. UAE_EOSB mapped to UAE-EOSB).
            var mappedFormulaMatches = formulaStatuses
                .Where(f => !string.IsNullOrWhiteSpace(f.MappedComponentCode)
                    && string.Equals(f.MappedComponentCode.Trim(), code, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (mappedFormulaMatches.Count > 0)
            {
                var scopedMatches = countries.Count > 0
                    ? mappedFormulaMatches
                        .Where(f => countries.Contains(f.CountryCode, StringComparer.OrdinalIgnoreCase))
                        .ToList()
                    : mappedFormulaMatches;
                var pool = scopedMatches.Count > 0 ? scopedMatches : mappedFormulaMatches;
                if (pool.Any(f => string.Equals(f.Status, "Published", StringComparison.OrdinalIgnoreCase)))
                    return "Published";
                return pool[0].Status;
            }

            var ruleMatches = statutoryStatuses
                .Where(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (ruleMatches.Count > 0)
            {
                var countryMatch = countries.Count > 0
                    ? ruleMatches.FirstOrDefault(r =>
                        countries.Contains(r.CountryCode, StringComparer.OrdinalIgnoreCase))
                    : null;
                return (countryMatch ?? ruleMatches[0]).Status;
            }

            return null;
        }

        IEnumerable<GlobalPayrollComponentListItemDto> mapped = rows.Select(c =>
        {
            var countries = ParseCountryCodes(c.CountryApplicabilityJson);
            return new GlobalPayrollComponentListItemDto(
                c.PublicId,
                c.Code,
                c.Name,
                c.Description,
                c.Category,
                c.Status,
                c.VersionLabel ?? "v0.1",
                c.VersionPublicId,
                c.CalculationType,
                c.FormulaReference,
                c.Taxability,
                countries,
                c.EffectiveFrom,
                c.ModifiedDate ?? c.CreatedDate,
                c.CurrencyCode,
                ResolveLinkedStatus(c.FormulaReference, countries));
        });

        if (!string.IsNullOrWhiteSpace(countryCode) && !string.Equals(countryCode, "all", StringComparison.OrdinalIgnoreCase))
        {
            var country = countryCode.Trim().ToUpperInvariant();
            // Strict country isolation: only components explicitly tagged for this country.
            mapped = mapped.Where(item =>
                item.CountryCodes.Contains(country, StringComparer.OrdinalIgnoreCase));
        }

        return mapped.ToList();
    }

    public async Task<GlobalPayrollComponentDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var component = await LoadComponentAsync(id, ct);
        var detail = MapDetail(component);
        var countries = detail.CurrentVersion?.CountryCodes
            ?? detail.Versions.FirstOrDefault()?.CountryCodes
            ?? Array.Empty<string>();
        LegalEntityScope.EnsureCountryApplicabilityInSession(currentUser, countries);
        return detail;
    }

    public async Task<GlobalPayrollComponentDetailDto> SaveAsync(
        SaveGlobalPayrollComponentDto dto,
        CancellationToken ct)
    {
        var sessionCountry = LegalEntityScope.SessionCountryFilter(currentUser);
        if (sessionCountry is not null)
        {
            var codes = (dto.CountryCodes ?? [])
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (codes.Count == 0)
                dto.CountryCodes = [sessionCountry];
            else
                LegalEntityScope.EnsureCountryApplicabilityInSession(currentUser, codes);
        }

        var category = NormalizeCategory(dto.Category);
        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? $"CMP-{category.ToUpperInvariant()[..Math.Min(3, category.Length)]}-001"
            : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? throw new InvalidOperationException("Component name is required.")
            : dto.Name.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpPayrollComponent component;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            component = await LoadComponentAsync(publicId, ct);
            var editable = component.Versions.FirstOrDefault(v =>
                !v.IsDeleted && !v.IsImmutable
                && (string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(v.Status, "Inactive", StringComparison.OrdinalIgnoreCase)));
            if (editable is null)
                throw new InvalidOperationException(
                    "Only draft/active versions can be edited. Create a new version to change an immutable component.");

            if (await HasDuplicateCodeInCountryScopeAsync(code, dto.CountryCodes, component.Id, ct))
                throw new InvalidOperationException($"Component code '{code}' already exists for the selected country scope.");

            ApplyMasterFields(component, dto, code, name, category);
            component.ModifiedDate = DateTime.UtcNow;
            component.ModifiedBy = scope.UserId;
            ApplyVersionFields(editable, dto);
            editable.ModifiedDate = DateTime.UtcNow;
            editable.ModifiedBy = scope.UserId;
            await WriteActivityAsync(
                component.Id,
                editable.Id,
                "Updated",
                $"Component '{component.Name}' updated.",
                ct);
        }
        else
        {
            if (await HasDuplicateCodeInCountryScopeAsync(code, dto.CountryCodes, null, ct))
                throw new InvalidOperationException($"Component code '{code}' already exists for the selected country scope.");

            component = new GpPayrollComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                Status = NormalizeMasterStatus(dto.Status),
            };
            ApplyMasterFields(component, dto, code, name, category);
            db.GpPayrollComponents.Add(component);
            await db.SaveChangesAsync(ct);

            var version = CreateVersionEntity(component, "v0.1", dto);
            db.GpPayrollComponentVersions.Add(version);
            await db.SaveChangesAsync(ct);

            component.CurrentVersionId = version.Id;
            await WriteActivityAsync(
                component.Id,
                version.Id,
                "Created",
                $"Component '{component.Name}' created as {component.Status}.",
                ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(component.PublicId, ct);
    }

    public async Task<GlobalPayrollComponentDetailDto> DuplicateAsync(Guid id, CancellationToken ct)
    {
        var source = await LoadComponentAsync(id, ct);
        var current = ResolveVersion(source, null);
        var newCode = $"{source.Code}_COPY";
        var n = 1;
        while (await QueryComponents().AnyAsync(c => c.Code == newCode, ct))
        {
            n++;
            newCode = $"{source.Code}_COPY{n}";
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var duplicate = new GpPayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = newCode,
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            Category = source.Category,
            Status = "Draft",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpPayrollComponents.Add(duplicate);
        await db.SaveChangesAsync(ct);

        var version = CloneVersion(duplicate, current, "v1.0");
        db.GpPayrollComponentVersions.Add(version);
        await db.SaveChangesAsync(ct);

        duplicate.CurrentVersionId = version.Id;
        await WriteActivityAsync(
            duplicate.Id,
            version.Id,
            "Duplicated",
            $"Duplicated from component '{source.Name}'.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(duplicate.PublicId, ct);
    }

    public async Task<GlobalPayrollComponentDetailDto> ActivateAsync(Guid id, CancellationToken ct)
    {
        var component = await LoadComponentAsync(id, ct);
        var version = ResolveVersion(component, null);
        component.Status = "Active";
        component.ModifiedDate = DateTime.UtcNow;
        component.ModifiedBy = scope.UserId;
        if (!version.IsImmutable)
        {
            version.Status = "Active";
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(
            component.Id,
            version.Id,
            "Activated",
            $"Component '{component.Name}' activated.",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(component.PublicId, ct);
    }

    public async Task<GlobalPayrollComponentDetailDto> DeactivateAsync(Guid id, CancellationToken ct)
    {
        var component = await LoadComponentAsync(id, ct);
        var version = ResolveVersion(component, null);
        component.Status = "Inactive";
        component.ModifiedDate = DateTime.UtcNow;
        component.ModifiedBy = scope.UserId;
        if (!version.IsImmutable)
        {
            version.Status = "Inactive";
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(
            component.Id,
            version.Id,
            "Deactivated",
            $"Component '{component.Name}' deactivated.",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(component.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollComponentVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var component = await LoadComponentAsync(id, ct);
        return component.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollComponentVersionDto> CreateVersionAsync(
        Guid id,
        CreateComponentVersionDto dto,
        CancellationToken ct)
    {
        var component = await LoadComponentAsync(id, ct);
        if (component.Versions.Any(v =>
                !v.IsDeleted
                && !v.IsImmutable
                && string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                "Finish or activate the existing draft version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollConfigurationTemplateRules.NextVersionLabel(
                component.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        if (component.Versions.Any(v =>
                !v.IsDeleted && string.Equals(v.VersionLabel, label, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Version label '{label}' already exists.");

        GpPayrollComponentVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = component.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == sourceId);
        source ??= ResolveVersion(component, null);

        foreach (var prior in component.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != source.Id
                     && string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        var version = CloneVersion(component, source, label);
        version.EffectiveFrom = dto.EffectiveFrom ?? source.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? source.EffectiveTo;
        version.Status = "Draft";
        version.IsImmutable = false;
        db.GpPayrollComponentVersions.Add(version);
        await db.SaveChangesAsync(ct);

        component.CurrentVersionId = version.Id;
        component.Status = "Draft";
        component.ModifiedDate = DateTime.UtcNow;
        component.ModifiedBy = scope.UserId;
        await WriteActivityAsync(
            component.Id,
            version.Id,
            "VersionCreated",
            $"Version {label} created.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MapVersion(version);
    }

    private static readonly string[] ExcludedLegacyComponentCodes =
    {
        "GEN_BASIC",
        "GEN_HRA",
        "GEN_SPECIAL",
        "INTERN_BASIC",
        "INTERN_HRA",
        "INTERN_SPECIAL",
    };

    IQueryable<GpPayrollComponent> QueryComponents() =>
        GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .Where(c => !ExcludedLegacyComponentCodes.Contains(c.Code));

    async Task<GpPayrollComponent> LoadComponentAsync(Guid id, CancellationToken ct)
    {
        var component = await QueryComponents()
            .Include(c => c.CurrentVersion)
            .Include(c => c.Versions)
            .Include(c => c.Activities)
            .FirstOrDefaultAsync(c => c.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Payroll component was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(component.CompanyId, scope, "payroll component");
        return component;
    }

    static GpPayrollComponentVersion ResolveVersion(GpPayrollComponent component, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return component.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Component version was not found.");
        if (component.CurrentVersion is not null)
            return component.CurrentVersion;
        return component.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Component has no versions.");
    }

    GpPayrollComponentVersion CreateVersionEntity(
        GpPayrollComponent component,
        string label,
        SaveGlobalPayrollComponentDto dto) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ComponentId = component.Id,
            VersionLabel = label,
            Status = string.Equals(component.Status, "Active", StringComparison.OrdinalIgnoreCase)
                ? "Active"
                : "Draft",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            CalculationType = TrimOrNull(dto.CalculationType),
            FormulaReference = TrimOrNull(dto.FormulaReference),
            CalculationBase = TrimOrNull(dto.CalculationBase),
            Taxability = TrimOrNull(dto.Taxability),
            Pensionability = TrimOrNull(dto.Pensionability),
            SocialInsuranceClassification = TrimOrNull(dto.SocialInsuranceClassification),
            EmployerContributionClassification = TrimOrNull(dto.EmployerContributionClassification),
            ProrationRule = TrimOrNull(dto.ProrationRule),
            RoundingRule = TrimOrNull(dto.RoundingRule),
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            CountryApplicabilityJson = SerializeCountryCodes(dto.CountryCodes),
            CurrencyCode = NormalizeCurrencyCode(dto.CurrencyCode, dto.CountryCodes),
            EligibilityJson = TrimOrNull(dto.EligibilityJson),
        };

    GpPayrollComponentVersion CloneVersion(
        GpPayrollComponent component,
        GpPayrollComponentVersion source,
        string label) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ComponentId = component.Id,
            VersionLabel = label,
            Status = "Draft",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            CalculationType = source.CalculationType,
            FormulaReference = source.FormulaReference,
            CalculationBase = source.CalculationBase,
            Taxability = source.Taxability,
            Pensionability = source.Pensionability,
            SocialInsuranceClassification = source.SocialInsuranceClassification,
            EmployerContributionClassification = source.EmployerContributionClassification,
            ProrationRule = source.ProrationRule,
            RoundingRule = source.RoundingRule,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            CountryApplicabilityJson = source.CountryApplicabilityJson,
            CurrencyCode = source.CurrencyCode,
            EligibilityJson = source.EligibilityJson,
        };

    static void ApplyMasterFields(
        GpPayrollComponent component,
        SaveGlobalPayrollComponentDto dto,
        string code,
        string name,
        string category)
    {
        component.Code = code;
        component.Name = name;
        component.Description = TrimOrNull(dto.Description);
        component.Category = category;
        if (!string.IsNullOrWhiteSpace(dto.Status))
            component.Status = NormalizeMasterStatus(dto.Status);
    }

    static void ApplyVersionFields(GpPayrollComponentVersion version, SaveGlobalPayrollComponentDto dto)
    {
        version.CalculationType = TrimOrNull(dto.CalculationType);
        version.FormulaReference = TrimOrNull(dto.FormulaReference);
        version.CalculationBase = TrimOrNull(dto.CalculationBase);
        version.Taxability = TrimOrNull(dto.Taxability);
        version.Pensionability = TrimOrNull(dto.Pensionability);
        version.SocialInsuranceClassification = TrimOrNull(dto.SocialInsuranceClassification);
        version.EmployerContributionClassification = TrimOrNull(dto.EmployerContributionClassification);
        version.ProrationRule = TrimOrNull(dto.ProrationRule);
        version.RoundingRule = TrimOrNull(dto.RoundingRule);
        version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
        version.CountryApplicabilityJson = SerializeCountryCodes(dto.CountryCodes);
        if (dto.CurrencyCode is not null || version.CurrencyCode is null)
            version.CurrencyCode = NormalizeCurrencyCode(dto.CurrencyCode, dto.CountryCodes);
        if (dto.EligibilityJson is not null)
            version.EligibilityJson = TrimOrNull(dto.EligibilityJson);
    }

    public async Task<SeedUaeComponentsResultDto> SeedUaeCatalogAsync(CancellationToken ct)
    {
        LegalEntityScope.EnsureCountryInSession(currentUser, "AE");
        var createdCodes = new List<string>();
        var skipped = 0;
        var effectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1);

        foreach (var spec in GlobalPayrollUaeComponentCatalog.Components)
        {
            var existingAe = await FindExistingInCountryScopeAsync(
                spec.Code,
                GlobalPayrollUaeComponentCatalog.CountryCode,
                ct);
            if (existingAe is not null)
            {
                var updated = false;
                if (!string.Equals(existingAe.Category, spec.Category, StringComparison.Ordinal))
                {
                    existingAe.Category = spec.Category;
                    existingAe.ModifiedDate = DateTime.UtcNow;
                    existingAe.ModifiedBy = scope.UserId;
                    updated = true;
                }

                if (existingAe.CurrentVersion is not null)
                {
                    if (!string.Equals(existingAe.CurrentVersion.CurrencyCode, GlobalPayrollUaeComponentCatalog.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                    {
                        existingAe.CurrentVersion.CurrencyCode = GlobalPayrollUaeComponentCatalog.CurrencyCode;
                        existingAe.CurrentVersion.ModifiedDate = DateTime.UtcNow;
                        existingAe.CurrentVersion.ModifiedBy = scope.UserId;
                        updated = true;
                    }

                    if (!existingAe.CurrentVersion.IsImmutable
                        && !string.IsNullOrWhiteSpace(spec.FormulaReference)
                        && !string.Equals(existingAe.CurrentVersion.FormulaReference, spec.FormulaReference, StringComparison.OrdinalIgnoreCase))
                    {
                        existingAe.CurrentVersion.FormulaReference = spec.FormulaReference;
                        existingAe.CurrentVersion.CalculationType = spec.CalculationType;
                        existingAe.CurrentVersion.ModifiedDate = DateTime.UtcNow;
                        existingAe.CurrentVersion.ModifiedBy = scope.UserId;
                        updated = true;
                    }
                }

                if (updated)
                {
                    await db.SaveChangesAsync(ct);
                }

                skipped++;
                continue;
            }

            await SaveAsync(new SaveGlobalPayrollComponentDto
            {
                Code = spec.Code,
                Name = spec.Name,
                Description = spec.Description,
                Category = spec.Category,
                Status = "Draft",
                CalculationType = spec.CalculationType,
                FormulaReference = spec.FormulaReference,
                CalculationBase = spec.CalculationBase,
                Taxability = spec.Taxability,
                Pensionability = spec.Pensionability,
                SocialInsuranceClassification = spec.SocialInsuranceClassification,
                EmployerContributionClassification = spec.EmployerContributionClassification,
                ProrationRule = spec.ProrationRule,
                EffectiveFrom = effectiveFrom,
                CountryCodes = [GlobalPayrollUaeComponentCatalog.CountryCode],
                CurrencyCode = GlobalPayrollUaeComponentCatalog.CurrencyCode,
                EligibilityJson = spec.EligibilityJson,
            }, ct);
            createdCodes.Add(spec.Code);
        }

        return new SeedUaeComponentsResultDto(
            createdCodes.Count,
            skipped,
            GlobalPayrollUaeComponentCatalog.Components.Count,
            createdCodes);
    }

    async Task<GpPayrollComponent?> FindExistingInCountryScopeAsync(
        string code,
        string countryCode,
        CancellationToken ct)
    {
        var candidates = await QueryComponents()
            .Include(c => c.CurrentVersion)
            .Where(c => c.Code == code)
            .ToListAsync(ct);

        foreach (var candidate in candidates)
        {
            var existingCountries = ParseCountryCodes(candidate.CurrentVersion?.CountryApplicabilityJson);
            if (existingCountries.Any(ec => string.Equals(ec, countryCode, StringComparison.OrdinalIgnoreCase)))
                return candidate;
        }

        return null;
    }

    async Task<bool> HasDuplicateCodeInCountryScopeAsync(
        string code,
        IReadOnlyList<string>? countryCodes,
        long? excludeComponentId,
        CancellationToken ct)
    {
        var targetCountries = (countryCodes ?? Array.Empty<string>())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidates = await QueryComponents()
            .AsNoTracking()
            .Where(c => c.Code == code && (!excludeComponentId.HasValue || c.Id != excludeComponentId.Value))
            .Select(c => new
            {
                c.Id,
                CountryApplicabilityJson = c.CurrentVersion != null
                    ? c.CurrentVersion.CountryApplicabilityJson
                    : null,
            })
            .ToListAsync(ct);

        if (candidates.Count == 0) return false;
        if (targetCountries.Count == 0) return true;

        foreach (var candidate in candidates)
        {
            var existingCountries = ParseCountryCodes(candidate.CountryApplicabilityJson);
            if (existingCountries.Count == 0) return true;
            if (existingCountries.Any(c => targetCountries.Contains(c)))
                return true;
        }

        return false;
    }

    static string? NormalizeCurrencyCode(string? currencyCode, IReadOnlyList<string>? countryCodes)
    {
        if (!string.IsNullOrWhiteSpace(currencyCode))
            return currencyCode.Trim().ToUpperInvariant();
        if (countryCodes is { Count: 1 })
        {
            return countryCodes[0].Trim().ToUpperInvariant() switch
            {
                "AE" => "AED",
                "IN" => "INR",
                "GB" => "GBP",
                "US" => "USD",
                "SG" => "SGD",
                "SA" => "SAR",
                _ => null,
            };
        }
        return null;
    }

    async Task WriteActivityAsync(
        long componentId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        db.GpPayrollComponentActivities.Add(new GpPayrollComponentActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ComponentId = componentId,
            ComponentVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    GlobalPayrollComponentDetailDto MapDetail(GpPayrollComponent component)
    {
        var current = component.CurrentVersion
                      ?? component.Versions.Where(v => !v.IsDeleted)
                          .OrderByDescending(v => v.CreatedDate)
                          .FirstOrDefault();
        var versions = component.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
        var activities = component.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollComponentActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        return new GlobalPayrollComponentDetailDto(
            component.PublicId,
            component.Code,
            component.Name,
            component.Description,
            component.Category,
            component.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            component.CreatedDate,
            component.ModifiedDate ?? component.CreatedDate,
            current is null ? null : MapVersion(current),
            versions,
            activities);
    }

    static GlobalPayrollComponentVersionDto MapVersion(GpPayrollComponentVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.IsImmutable,
            version.CalculationType,
            version.FormulaReference,
            version.CalculationBase,
            version.Taxability,
            version.Pensionability,
            version.SocialInsuranceClassification,
            version.EmployerContributionClassification,
            version.ProrationRule,
            version.RoundingRule,
            version.EffectiveFrom,
            version.EffectiveTo,
            ParseCountryCodes(version.CountryApplicabilityJson),
            version.EligibilityJson,
            version.CreatedDate,
            version.CreatedBy,
            version.ModifiedDate,
            version.ModifiedBy,
            version.CurrencyCode);

    static string NormalizeCategory(string? category)
    {
        var value = string.IsNullOrWhiteSpace(category) ? "Earnings" : category.Trim();
        if (string.Equals(value, "Earning", StringComparison.OrdinalIgnoreCase))
            value = "Earnings";
        if (!Categories.Contains(value))
            throw new InvalidOperationException(
                $"Invalid category '{category}'. Allowed: {string.Join(", ", Categories.OrderBy(c => c))}.");
        return Categories.First(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase));
    }

    static string NormalizeMasterStatus(string? status)
    {
        var value = string.IsNullOrWhiteSpace(status) ? "Draft" : status.Trim();
        return value.ToLowerInvariant() switch
        {
            "active" => "Active",
            "inactive" => "Inactive",
            "draft" => "Draft",
            _ => "Draft",
        };
    }

    static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    static string? SerializeCountryCodes(IEnumerable<string>? codes)
    {
        var list = (codes ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();
        return list.Count == 0 ? null : JsonSerializer.Serialize(list, JsonOptions);
    }

    static IReadOnlyList<string> ParseCountryCodes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? [];
            return list
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();
        }
        catch
        {
            return [];
        }
    }
}
