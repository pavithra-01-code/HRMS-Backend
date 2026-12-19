#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollConfigurationTemplateService
{
    Task<GlobalPayrollTemplateSummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollTemplateListItemDto>> ListAsync(
        string? search,
        Guid? organizationId,
        Guid? legalEntityId,
        string? countryCode,
        string? status,
        CancellationToken ct);
    Task<GlobalPayrollTemplateDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollTemplateDetailDto> SaveAsync(SaveGlobalPayrollConfigurationTemplateDto dto, CancellationToken ct);
    Task<GlobalPayrollTemplateDetailDto> DuplicateAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollTemplateVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollTemplateVersionDto> CreateVersionAsync(Guid id, CreateTemplateVersionDto dto, CancellationToken ct);
    Task<GlobalPayrollTemplateDetailDto> GetConfigurationAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollTemplateDetailDto> SaveConfigurationAsync(
        Guid id,
        SaveGlobalPayrollTemplateConfigurationDto dto,
        CancellationToken ct);
    Task<GlobalPayrollTemplateValidationDto> ValidateAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct);
    Task ApproveAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct);
    Task PublishAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct);
    Task ArchiveAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListAssignmentsAsync(Guid id, CancellationToken ct);
    Task AssignAsync(Guid id, AssignTemplateDto dto, CancellationToken ct);
    Task EnsureDemoLibraryAsync(CancellationToken ct);
}

public sealed class GlobalPayrollConfigurationTemplateService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollHubService hub,
    IGlobalPayrollCountryPackService countryPacks) : IGlobalPayrollConfigurationTemplateService
{
    sealed record DemoSeed(
        string Code,
        string Name,
        string CountryCode,
        string? OrganizationCode,
        string? LegalEntityCode,
        string Status,
        bool SeedConfigured,
        int AssignedEmployeeCount);

    static readonly DemoSeed[] DemoLibrary =
    [
        new("TPL-IN-STD-001", "India Standard Payroll", "IN", "ABC", "LE-IND-001", "Published", true, 1248),
        new("TPL-IN-MGT-001", "India Management Payroll", "IN", "XYZ", "LE-IND-002", "Published", true, 420),
        new("TPL-US-STD-001", "USA Standard Payroll", "US", "ABC", "LE-USA-001", "Published", true, 890),
        new("TPL-AE-STD-001", "UAE Standard Payroll", "AE", "GTECH", "LE-UAE-001", "Published", true, 320),
        new("TPL-GB-STD-001", "UK Standard Payroll", "GB", "XYZ", "LE-UK-001", "Published", true, 540),
        new("TPL-SG-STD-001", "Singapore Standard Payroll", "SG", "XYZ", null, "Published", true, 210),
        new("TPL-CA-STD-001", "Canada Standard Payroll", "CA", "ABC", null, "Published", true, 180),
        new("TPL-AU-STD-001", "Australia Standard Payroll", "AU", "XYZ", null, "Draft", false, 0),
    ];

    public async Task<GlobalPayrollTemplateSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        await EnsureDemoLibraryAsync(ct);
        var templates = await QueryTemplates().AsNoTracking().ToListAsync(ct);
        var templateIds = templates.Select(t => t.Id).ToList();
        var versions = await db.GpConfigurationTemplateVersions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => !v.IsDeleted && templateIds.Contains(v.TemplateId))
            .ToListAsync(ct);

        return new GlobalPayrollTemplateSummaryDto(
            templates.Count,
            templates.Count(t => GlobalPayrollConfigurationTemplateRules.IsPublishedLike(t.Status)),
            templates.Count(t => string.Equals(t.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            versions.Count(v => string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IReadOnlyList<GlobalPayrollTemplateListItemDto>> ListAsync(
        string? search,
        Guid? organizationId,
        Guid? legalEntityId,
        string? countryCode,
        string? status,
        CancellationToken ct)
    {
        await EnsureDemoLibraryAsync(ct);
        var query = QueryTemplates()
            .AsNoTracking()
            .Include(t => t.Organization)
            .Include(t => t.LegalEntity)
            .Include(t => t.CurrentVersion).ThenInclude(v => v!.CountryPackVersion);

        var templates = await query.ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            templates = templates.Where(t =>
                t.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.CountryCode.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (organizationId is Guid orgId && orgId != Guid.Empty)
            templates = templates.Where(t => t.Organization.PublicId == orgId).ToList();

        if (legalEntityId is Guid leId && leId != Guid.Empty)
            templates = templates.Where(t => t.LegalEntity?.PublicId == leId).ToList();

        if (!string.IsNullOrWhiteSpace(countryCode) && !string.Equals(countryCode, "all", StringComparison.OrdinalIgnoreCase))
            templates = templates.Where(t => string.Equals(t.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            templates = templates.Where(t => string.Equals(t.Status, status, StringComparison.OrdinalIgnoreCase)).ToList();

        return templates
            .OrderBy(t => t.CountryCode)
            .ThenBy(t => t.Code)
            .Select(t => new GlobalPayrollTemplateListItemDto(
                t.PublicId,
                t.Code,
                t.Name,
                t.Description,
                t.Organization.PublicId,
                t.Organization.Name,
                t.LegalEntity?.PublicId,
                t.LegalEntity?.Name,
                t.CountryCode,
                GlobalPayrollHubRules.CountryName(t.CountryCode),
                t.CurrentVersion?.CountryPackVersion.VersionLabel ?? t.VersionLabel,
                t.DefaultPayrollFrequency,
                t.CurrencyCode,
                t.AssignedEmployeeCount,
                t.Status,
                t.ModifiedDate ?? t.CreatedDate))
            .ToList();
    }

    public async Task<GlobalPayrollTemplateDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        await EnsureDemoLibraryAsync(ct);
        var template = await LoadTemplateAsync(id, ct);
        return await MapDetailAsync(template, ct);
    }

    public Task<GlobalPayrollTemplateDetailDto> GetConfigurationAsync(Guid id, CancellationToken ct) =>
        GetAsync(id, ct);

    public async Task<GlobalPayrollTemplateDetailDto> SaveAsync(
        SaveGlobalPayrollConfigurationTemplateDto dto,
        CancellationToken ct)
    {
        await EnsureDemoLibraryAsync(ct);
        var country = dto.CountryCode.Trim().ToUpperInvariant();
        if (country.Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");

        var organization = await db.GpOrganizations
            .FirstOrDefaultAsync(o => o.PublicId == dto.OrganizationId, ct)
            ?? throw new KeyNotFoundException("Organization was not found.");

        GpLegalEntity? legalEntity = null;
        if (dto.LegalEntityId is Guid leGuid && leGuid != Guid.Empty)
        {
            legalEntity = await db.GpLegalEntities
                .FirstOrDefaultAsync(e => e.PublicId == leGuid, ct)
                ?? throw new KeyNotFoundException("Legal entity was not found.");
            if (legalEntity.OrganizationId != organization.Id)
                throw new InvalidOperationException("Legal entity does not belong to the selected organization.");
        }

        var pack = await db.GpCountryPacks.IgnoreQueryFilters()
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.PublicId == dto.CountryPackId, ct)
            ?? throw new KeyNotFoundException("Country pack was not found.");

        var packVersion = ResolveCountryPackVersion(pack, dto.CountryPackVersionId);
        var code = string.IsNullOrWhiteSpace(dto.Code) ? $"TPL-{country}-001" : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? $"{GlobalPayrollHubRules.CountryName(country)} Payroll Template"
            : dto.Name.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpConfigurationTemplate template;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            template = await LoadTemplateAsync(publicId, ct);
            var editable = template.Versions.FirstOrDefault(v =>
                !v.IsDeleted && GlobalPayrollConfigurationTemplateRules.IsEditableVersion(v.Status));
            if (editable is null)
                throw new InvalidOperationException(
                    "Only draft/review versions can be edited. Create a new version to change a published template.");

            if (await QueryTemplates().AnyAsync(t => t.Id != template.Id && t.Code == code, ct))
                throw new InvalidOperationException($"Template code '{code}' already exists.");

            ApplyTemplateFields(template, dto, country, code, name, organization.Id, legalEntity?.Id, pack.Id);
            template.ModifiedDate = DateTime.UtcNow;
            template.ModifiedBy = scope.UserId;
            if (editable.CountryPackVersionId != packVersion.Id)
                editable.CountryPackVersionId = packVersion.Id;
            editable.EffectiveFrom = dto.EffectiveFrom ?? editable.EffectiveFrom;
            editable.EffectiveTo = dto.EffectiveTo ?? editable.EffectiveTo;
            await WriteActivityAsync(
                template.Id,
                editable.Id,
                "Updated",
                $"Template '{template.Name}' metadata updated.",
                ct);
        }
        else
        {
            if (await QueryTemplates().AnyAsync(t => t.Code == code, ct))
                throw new InvalidOperationException($"Template code '{code}' already exists.");

            template = new GpConfigurationTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                IsActive = true,
                VersionLabel = "v0.1",
                Status = "Draft",
            };
            ApplyTemplateFields(template, dto, country, code, name, organization.Id, legalEntity?.Id, pack.Id);
            db.GpConfigurationTemplates.Add(template);
            await db.SaveChangesAsync(ct);

            var version = await CreateVersionInternalAsync(
                template,
                packVersion,
                "v0.1",
                dto.EffectiveFrom,
                dto.EffectiveTo,
                null,
                seedConfigured: false,
                ct);
            template.CurrentVersionId = version.Id;
            template.VersionLabel = version.VersionLabel;
            await WriteActivityAsync(
                template.Id,
                version.Id,
                "Created",
                $"Template '{template.Name}' created as Draft.",
                ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(template.PublicId, ct);
    }

    public async Task<GlobalPayrollTemplateDetailDto> DuplicateAsync(Guid id, CancellationToken ct)
    {
        await EnsureDemoLibraryAsync(ct);
        var source = await LoadTemplateAsync(id, ct);
        var current = ResolveVersion(source, null);
        var newCode = $"{source.Code}_COPY";
        var n = 1;
        while (await QueryTemplates().AnyAsync(t => t.Code == newCode, ct))
        {
            n++;
            newCode = $"{source.Code}_COPY{n}";
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var duplicate = new GpConfigurationTemplate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = newCode,
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            OrganizationId = source.OrganizationId,
            LegalEntityId = source.LegalEntityId,
            CountryCode = source.CountryCode,
            CountryPackId = source.CountryPackId,
            CurrencyCode = source.CurrencyCode,
            DefaultPayrollFrequency = source.DefaultPayrollFrequency,
            Status = "Draft",
            VersionLabel = "v1.0",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            IsActive = true,
        };
        db.GpConfigurationTemplates.Add(duplicate);
        await db.SaveChangesAsync(ct);

        var version = await CreateVersionInternalAsync(
            duplicate,
            current.CountryPackVersion,
            "v1.0",
            current.EffectiveFrom,
            current.EffectiveTo,
            $"Duplicated from {source.Code}",
            seedConfigured: false,
            ct,
            current);
        await CopyVersionChildrenAsync(current, version, ct);
        await RefreshSectionStatusesAsync(version, ct);
        duplicate.CurrentVersionId = version.Id;
        duplicate.VersionLabel = version.VersionLabel;
        await WriteActivityAsync(
            duplicate.Id,
            version.Id,
            "Duplicated",
            $"Duplicated from template '{source.Name}'.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(duplicate.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollTemplateVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        await db.Entry(template).Collection(t => t.Versions).Query()
            .Where(v => !v.IsDeleted)
            .Include(v => v.CountryPackVersion)
            .LoadAsync(ct);
        return template.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollTemplateVersionDto> CreateVersionAsync(
        Guid id,
        CreateTemplateVersionDto dto,
        CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        if (template.Versions.Any(v => !v.IsDeleted && GlobalPayrollConfigurationTemplateRules.IsEditableVersion(v.Status)))
            throw new InvalidOperationException("Finish or publish the existing draft/review version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollConfigurationTemplateRules.NextVersionLabel(
                template.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        GpConfigurationTemplateVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = template.Versions.FirstOrDefault(v => v.PublicId == sourceId);
        source ??= template.Versions
            .Where(v => !v.IsDeleted && string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.PublishedDate)
            .FirstOrDefault()
            ?? ResolveVersion(template, null);

        var packVersion = source.CountryPackVersion
            ?? await db.GpCountryPackVersions.FirstAsync(v => v.Id == source.CountryPackVersionId, ct);

        var version = await CreateVersionInternalAsync(
            template,
            packVersion,
            label,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.Notes,
            seedConfigured: false,
            ct,
            source);
        await CopyVersionChildrenAsync(source, version, ct);
        await RefreshSectionStatusesAsync(version, ct);
        template.Status = "Draft";
        template.VersionLabel = version.VersionLabel;
        template.CurrentVersionId = version.Id;
        template.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(template.Id, version.Id, "VersionCreated", $"Version {label} created.", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MapVersion(version);
    }

    public async Task<GlobalPayrollTemplateDetailDto> SaveConfigurationAsync(
        Guid id,
        SaveGlobalPayrollTemplateConfigurationDto dto,
        CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        var (templateRef, version) = await ResolveEditableVersionAsync(id, dto.VersionId, ct);
        _ = templateRef;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await SoftDeleteChildrenAsync(version, ct);

        var now = DateTime.UtcNow;
        foreach (var row in dto.Components)
        {
            db.GpTemplateComponents.Add(new GpTemplateComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                ComponentCode = row.ComponentCode.Trim(),
                ComponentName = row.ComponentName.Trim(),
                Category = row.Category.Trim(),
                CalculationType = row.CalculationType,
                CalculationBase = row.CalculationBase,
                FormulaReference = row.FormulaReference,
                Taxability = row.Taxability,
                Pensionability = row.Pensionability,
                IsProrated = row.IsProrated,
                SortOrder = row.SortOrder,
                EffectiveFrom = row.EffectiveFrom,
                Status = row.Status,
            });
        }

        foreach (var row in dto.Formulas)
        {
            db.GpTemplateFormulaMappings.Add(new GpTemplateFormulaMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                FormulaName = row.FormulaName.Trim(),
                FormulaVersion = row.FormulaVersion.Trim(),
                FormulaType = row.FormulaType.Trim(),
                MappedComponentCode = row.MappedComponentCode,
                Summary = row.Summary,
                Status = row.Status,
            });
        }

        foreach (var row in dto.SalaryStructures)
        {
            db.GpTemplateSalaryStructures.Add(new GpTemplateSalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                StructureCode = row.StructureCode.Trim(),
                StructureName = row.StructureName.Trim(),
                EmployeeCategory = row.EmployeeCategory,
                SalaryBasis = row.SalaryBasis,
                ComponentSummary = row.ComponentSummary,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo,
                Status = row.Status,
            });
        }

        foreach (var row in dto.Policies)
        {
            db.GpTemplatePolicyMappings.Add(new GpTemplatePolicyMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                PolicyKey = row.PolicyKey.Trim(),
                PolicyName = row.PolicyName.Trim(),
                PolicyValue = row.PolicyValue,
                Status = row.Status,
            });
        }

        foreach (var row in dto.EligibilityRules)
        {
            db.GpTemplateEligibilityRules.Add(new GpTemplateEligibilityRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                RuleKey = row.RuleKey.Trim(),
                RuleType = row.RuleType.Trim(),
                RuleValue = row.RuleValue,
                Summary = row.Summary,
                EffectiveFrom = row.EffectiveFrom,
                Status = row.Status,
            });
        }

        await db.SaveChangesAsync(ct);
        await RefreshSectionStatusesAsync(version, ct);
        template.ModifiedDate = now;
        template.ModifiedBy = scope.UserId;
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "ConfigurationSaved",
            "Template configuration saved.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(template.PublicId, ct);
    }

    public async Task<GlobalPayrollTemplateValidationDto> ValidateAsync(
        Guid id,
        TemplateLifecycleActionDto dto,
        CancellationToken ct)
    {
        var (template, version) = await ResolveEditableVersionAsync(id, dto.VersionId, ct);
        await LoadVersionGraphAsync(version, ct);
        var validation = BuildValidation(version);
        if (validation.Errors.Count > 0)
            return validation;

        version.Status = "Validated";
        version.ValidatedBy = scope.UserId;
        version.ValidatedDate = DateTime.UtcNow;
        version.ModifiedDate = DateTime.UtcNow;
        template.Status = "Validated";
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "Validated",
            dto.Notes ?? $"Version {version.VersionLabel} validated.",
            ct);
        await db.SaveChangesAsync(ct);
        return validation with { Status = "Validated" };
    }

    public async Task ApproveAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct)
    {
        var (template, version) = await ResolveEditableVersionAsync(id, dto.VersionId, ct);
        if (!string.Equals(version.Status, "Validated", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Approve requires a Validated version.");

        version.Status = "Approved";
        version.ApprovedBy = scope.UserId;
        version.ApprovedDate = DateTime.UtcNow;
        version.ModifiedDate = DateTime.UtcNow;
        template.Status = "Approved";
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "Approved",
            dto.Notes ?? $"Version {version.VersionLabel} approved.",
            ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task PublishAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        var version = ResolveVersion(template, dto.VersionId);
        if (!string.Equals(version.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Publish requires an Approved version.");

        var effectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var effectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new InvalidOperationException("Effective To must be on or after Effective From.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var published in template.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != version.Id
                     && string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase)))
        {
            if (DatesOverlap(published.EffectiveFrom, published.EffectiveTo, effectiveFrom, effectiveTo))
                published.EffectiveTo = effectiveFrom.AddDays(-1);
            published.Status = "Superseded";
            published.IsImmutable = true;
            published.ModifiedDate = DateTime.UtcNow;
        }

        version.Status = "Published";
        version.IsImmutable = true;
        version.EffectiveFrom = effectiveFrom;
        version.EffectiveTo = effectiveTo;
        version.PublishedBy = scope.UserId;
        version.PublishedDate = DateTime.UtcNow;
        version.ModifiedDate = DateTime.UtcNow;
        template.Status = "Published";
        template.VersionLabel = version.VersionLabel;
        template.CurrentVersionId = version.Id;
        template.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "Published",
            dto.Notes ?? $"Version {version.VersionLabel} published.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task ArchiveAsync(Guid id, TemplateLifecycleActionDto dto, CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        template.Status = "Archived";
        template.ModifiedDate = DateTime.UtcNow;
        template.ModifiedBy = scope.UserId;
        var version = ResolveVersion(template, dto.VersionId);
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "Archived",
            dto.Notes ?? $"Template '{template.Name}' archived.",
            ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListAssignmentsAsync(
        Guid id,
        CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        var versionIds = template.Versions.Select(v => v.Id).ToList();
        var assignedIds = await db.GpTemplateLegalEntityAssignments.AsNoTracking()
            .Where(a => !a.IsDeleted && a.Status == "Active" && versionIds.Contains(a.TemplateVersionId))
            .Select(a => a.LegalEntityId)
            .Distinct()
            .ToListAsync(ct);

        var entities = await GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser)
            .AsNoTracking()
            .Include(e => e.Organization)
            .Where(e => assignedIds.Contains(e.Id))
            .OrderBy(e => e.Name)
            .ToListAsync(ct);

        return entities.Select(e => new GlobalPayrollLegalEntityListItemDto(
            e.PublicId,
            e.Code,
            e.Name,
            e.Organization.PublicId,
            e.Organization.Name,
            e.CountryCode,
            GlobalPayrollHubRules.CountryName(e.CountryCode),
            e.CurrencyCode,
            e.ConfigurationStatus,
            e.Status,
            e.CreatedDate,
            e.ModifiedDate ?? e.CreatedDate)).ToList();
    }

    public async Task AssignAsync(Guid id, AssignTemplateDto dto, CancellationToken ct)
    {
        var template = await LoadTemplateAsync(id, ct);
        var version = ResolveVersion(template, dto.VersionId);
        if (!string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only published template versions can be assigned.");

        var entity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, dto.LegalEntityId, ct);
        entity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .Include(e => e.Organization)
            .FirstAsync(e => e.Id == entity.Id, ct);

        if (!string.Equals(entity.CountryCode, template.CountryCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Country mismatch: legal entity is {entity.CountryCode}, template is {template.CountryCode}.");

        if (!string.Equals(entity.CurrencyCode, template.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Currency mismatch: legal entity uses {entity.CurrencyCode}, template uses {template.CurrencyCode}.");

        var existingActive = await db.GpTemplateLegalEntityAssignments
            .Where(a => !a.IsDeleted && a.Status == "Active" && a.LegalEntityId == entity.Id)
            .ToListAsync(ct);

        if (existingActive.Count > 0 && !dto.ConfirmReplaceExisting)
            throw new InvalidOperationException(
                "Legal entity already has an assigned template. Pass confirmReplaceExisting=true to replace.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        long? previousVersionId = existingActive.FirstOrDefault()?.TemplateVersionId;
        foreach (var prior in existingActive)
            prior.Status = "Superseded";

        db.GpTemplateLegalEntityAssignments.Add(new GpTemplateLegalEntityAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = entity.CompanyId,
            TemplateVersionId = version.Id,
            LegalEntityId = entity.Id,
            PreviousTemplateVersionId = previousVersionId,
            Status = "Active",
            AssignedDate = DateTime.UtcNow,
            AssignedBy = scope.UserId,
            Notes = dto.Notes ?? "Template assignment.",
        });

        var assignmentSection = await db.GpTemplateConfigurationSections
            .FirstOrDefaultAsync(s =>
                !s.IsDeleted
                && s.TemplateVersionId == version.Id
                && s.SectionKey == "LegalEntityAssignment", ct);
        if (assignmentSection is not null)
        {
            assignmentSection.Status = "Configured";
            assignmentSection.Summary = $"Assigned to {entity.Name}";
            assignmentSection.ModifiedDate = DateTime.UtcNow;
        }

        template.AssignedEmployeeCount = Math.Max(template.AssignedEmployeeCount, 1);
        template.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(
            template.Id,
            version.Id,
            "Assigned",
            $"Assigned version {version.VersionLabel} to legal entity '{entity.Name}'.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    int _ensureDemoDepth;

    public async Task EnsureDemoLibraryAsync(CancellationToken ct)
    {
        if (_ensureDemoDepth > 0)
            return;
        _ensureDemoDepth++;
        try
        {
          try
          {
            await hub.GetDashboardAsync(ct);
            await countryPacks.EnsureLibraryAsync(ct);

            var existing = await QueryTemplates()
                .Include(t => t.Versions).ThenInclude(v => v.Components)
                .Include(t => t.Versions).ThenInclude(v => v.ConfigurationSections)
                .ToListAsync(ct);
            var existingByCode = existing.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);

            // IgnoreQueryFilters + explicit company: system admins bypass tenant filters and would
            // otherwise see other tenants' orgs while this company still has none.
            var organizations = await db.GpOrganizations.IgnoreQueryFilters()
                .Where(o => !o.IsDeleted && o.CompanyId == scope.CompanyId)
                .ToListAsync(ct);
            var legalEntities = await db.GpLegalEntities.IgnoreQueryFilters()
                .Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId)
                .ToListAsync(ct);
            var packs = await db.GpCountryPacks.IgnoreQueryFilters()
                .Include(p => p.Versions)
                .Where(p => !p.IsDeleted && (p.CompanyId == null || p.CompanyId == scope.CompanyId))
                .ToListAsync(ct);
            packs = packs
                .GroupBy(p => p.CountryCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g
                    .OrderByDescending(p => p.CompanyId == null)
                    .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                    .First())
                .ToList();

            if (organizations.Count == 0 || packs.Count == 0)
                return;

            foreach (var seed in DemoLibrary)
            {
                try
                {
                    if (existingByCode.TryGetValue(seed.Code, out var existingTemplate))
                    {
                        await EnsureDemoTemplateConfiguredAsync(existingTemplate, seed, ct);
                        continue;
                    }

                    var pack = packs.FirstOrDefault(p =>
                                   string.Equals(p.CountryCode, seed.CountryCode, StringComparison.OrdinalIgnoreCase))
                               ?? packs.First();
                    var packVersion = ResolveCountryPackVersion(pack, null);
                    var org = ResolveDemoOrganization(organizations, legalEntities, seed);
                    var legalEntity = ResolveDemoLegalEntity(legalEntities, org, seed);
                    if (legalEntity is not null && legalEntity.OrganizationId != org.Id)
                        legalEntity = null;

                    GlobalPayrollHubRules.Countries.TryGetValue(seed.CountryCode, out var countryMeta);
                    var currency = countryMeta.Currency ?? pack.CurrencyCode;
                    var frequency = pack.DefaultPayrollFrequency ?? "Monthly";
                    var now = DateTime.UtcNow;

                    var template = new GpConfigurationTemplate
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = scope.CompanyId,
                        Code = seed.Code,
                        Name = seed.Name,
                        Description = "Development template — not a legally certified configuration.",
                        OrganizationId = org.Id,
                        LegalEntityId = legalEntity?.Id,
                        CountryCode = seed.CountryCode,
                        CountryPackId = pack.Id,
                        CurrencyCode = currency,
                        DefaultPayrollFrequency = frequency,
                        VersionLabel = seed.SeedConfigured ? "v1.0" : "v0.1",
                        Status = seed.SeedConfigured ? "Published" : "Draft",
                        AssignedEmployeeCount = seed.AssignedEmployeeCount,
                        CreatedDate = now.AddDays(-8),
                        CreatedBy = scope.UserId,
                        ModifiedDate = now.AddDays(-1),
                        IsActive = true,
                    };
                    db.GpConfigurationTemplates.Add(template);
                    await db.SaveChangesAsync(ct);

                    var version = await CreateVersionInternalAsync(
                        template,
                        packVersion,
                        template.VersionLabel,
                        new DateOnly(2026, 4, 1),
                        null,
                        "Demo library seed.",
                        seedConfigured: seed.SeedConfigured,
                        ct);

                    if (seed.SeedConfigured)
                    {
                        await SeedDemoConfigurationAsync(version, seed.CountryCode, ct);
                        await RefreshSectionStatusesAsync(version, ct);
                        version.Status = "Published";
                        version.IsImmutable = true;
                        version.ValidatedBy = scope.UserId;
                        version.ValidatedDate = now.AddDays(-5);
                        version.ApprovedBy = scope.UserId;
                        version.ApprovedDate = now.AddDays(-4);
                        version.PublishedBy = scope.UserId;
                        version.PublishedDate = now.AddDays(-3);
                        version.ModifiedDate = now.AddDays(-3);
                    }

                    template.CurrentVersionId = version.Id;
                    await WriteActivityAsync(
                        template.Id,
                        version.Id,
                        seed.SeedConfigured ? "Published" : "Created",
                        seed.SeedConfigured
                            ? $"Demo template '{template.Name}' published as {version.VersionLabel}."
                            : $"Demo template '{template.Name}' created as Draft.",
                        ct);
                    await db.SaveChangesAsync(ct);
                    existingByCode[seed.Code] = template;
                }
                catch
                {
                    foreach (var entry in db.ChangeTracker.Entries()
                                 .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                                 .ToList())
                        entry.State = EntityState.Detached;
                }
            }
          }
          catch
          {
              // Demo seed is best-effort and must not break list/summary APIs.
          }
        }
        finally
        {
            _ensureDemoDepth--;
        }
    }

    static GpOrganization ResolveDemoOrganization(
        List<GpOrganization> organizations,
        List<GpLegalEntity> legalEntities,
        DemoSeed seed)
    {
        if (seed.OrganizationCode is not null)
        {
            var match = organizations.FirstOrDefault(o =>
                string.Equals(o.Code, seed.OrganizationCode, StringComparison.OrdinalIgnoreCase)
                || o.Code.EndsWith(seed.OrganizationCode, StringComparison.OrdinalIgnoreCase)
                || o.Code.Contains(seed.OrganizationCode, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return organizations.FirstOrDefault(o =>
                   legalEntities.Any(le => le.OrganizationId == o.Id
                                           && string.Equals(le.CountryCode, seed.CountryCode, StringComparison.OrdinalIgnoreCase)))
               ?? organizations.First();
    }

    static GpLegalEntity? ResolveDemoLegalEntity(
        List<GpLegalEntity> legalEntities,
        GpOrganization org,
        DemoSeed seed)
    {
        if (seed.LegalEntityCode is not null)
        {
            var byCode = legalEntities.FirstOrDefault(e =>
                string.Equals(e.Code, seed.LegalEntityCode, StringComparison.OrdinalIgnoreCase));
            if (byCode is not null)
                return byCode;
        }

        return legalEntities.FirstOrDefault(e =>
            e.OrganizationId == org.Id
            && string.Equals(e.CountryCode, seed.CountryCode, StringComparison.OrdinalIgnoreCase));
    }

    async Task EnsureDemoTemplateConfiguredAsync(
        GpConfigurationTemplate template,
        DemoSeed seed,
        CancellationToken ct)
    {
        if (!seed.SeedConfigured)
            return;

        var version = template.Versions.FirstOrDefault(v => !v.IsDeleted && v.Id == template.CurrentVersionId)
                      ?? template.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault();
        if (version is null)
            return;

        await LoadVersionGraphAsync(version, ct);
        var hasComponents = version.Components.Any(c => !c.IsDeleted);
        if (!hasComponents)
            await SeedDemoConfigurationAsync(version, seed.CountryCode, ct);

        await RefreshSectionStatusesAsync(version, ct);

        if (!string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.UtcNow;
            version.Status = "Published";
            version.IsImmutable = true;
            version.EffectiveFrom ??= new DateOnly(2026, 4, 1);
            version.ValidatedBy ??= scope.UserId;
            version.ValidatedDate ??= now.AddDays(-5);
            version.ApprovedBy ??= scope.UserId;
            version.ApprovedDate ??= now.AddDays(-4);
            version.PublishedBy ??= scope.UserId;
            version.PublishedDate ??= now.AddDays(-3);
            version.VersionLabel = string.IsNullOrWhiteSpace(version.VersionLabel) || version.VersionLabel == "v0.1"
                ? "v1.0"
                : version.VersionLabel;
            version.ModifiedDate = now;
        }

        template.Status = "Published";
        template.VersionLabel = version.VersionLabel;
        template.CurrentVersionId = version.Id;
        template.AssignedEmployeeCount = Math.Max(template.AssignedEmployeeCount, seed.AssignedEmployeeCount);
        template.ModifiedDate = DateTime.UtcNow.AddDays(-1);
        await db.SaveChangesAsync(ct);
    }

    IQueryable<GpConfigurationTemplate> QueryTemplates() =>
        db.GpConfigurationTemplates.IgnoreQueryFilters()
            .Where(t => !t.IsDeleted && t.CompanyId == scope.CompanyId);

    async Task<GpConfigurationTemplate> LoadTemplateAsync(Guid id, CancellationToken ct) =>
        await QueryTemplates()
            .Include(t => t.Organization)
            .Include(t => t.LegalEntity)
            .Include(t => t.CountryPack)
            .Include(t => t.CurrentVersion).ThenInclude(v => v!.CountryPackVersion)
            .Include(t => t.Versions).ThenInclude(v => v.CountryPackVersion)
            .Include(t => t.Activities)
            .FirstOrDefaultAsync(t => t.PublicId == id, ct)
        ?? throw new KeyNotFoundException("Configuration template was not found.");

    async Task<(GpConfigurationTemplate Template, GpConfigurationTemplateVersion Version)> ResolveEditableVersionAsync(
        Guid templateId,
        Guid? versionId,
        CancellationToken ct)
    {
        var template = await LoadTemplateAsync(templateId, ct);
        var version = ResolveVersion(template, versionId);
        if (version.IsImmutable)
            throw new InvalidOperationException("Published versions are immutable. Create a new version to make changes.");
        return (template, version);
    }

    static GpConfigurationTemplateVersion ResolveVersion(GpConfigurationTemplate template, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return template.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Template version was not found.");
        if (template.CurrentVersion is not null)
            return template.CurrentVersion;
        return template.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Template has no versions.");
    }

    static GpCountryPackVersion ResolveCountryPackVersion(GpCountryPack pack, Guid? versionPublicId)
    {
        if (versionPublicId is Guid id && id != Guid.Empty)
            return pack.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Country pack version was not found.");
        var published = pack.Versions
            .Where(v => !v.IsDeleted && string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.PublishedDate)
            .FirstOrDefault();
        if (published is not null)
            return published;
        if (pack.CurrentVersionId is long currentId)
            return pack.Versions.First(v => v.Id == currentId);
        return pack.Versions.First(v => !v.IsDeleted);
    }

    async Task<GpConfigurationTemplateVersion> CreateVersionInternalAsync(
        GpConfigurationTemplate template,
        GpCountryPackVersion packVersion,
        string label,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo,
        string? notes,
        bool seedConfigured,
        CancellationToken ct,
        GpConfigurationTemplateVersion? source = null)
    {
        var version = new GpConfigurationTemplateVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            TemplateId = template.Id,
            CountryPackVersionId = packVersion.Id,
            VersionLabel = label,
            Status = "Draft",
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Notes = notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpConfigurationTemplateVersions.Add(version);
        await db.SaveChangesAsync(ct);

        foreach (var key in GlobalPayrollConfigurationTemplateRules.ConfigSections)
        {
            var sourceSection = source?.ConfigurationSections.FirstOrDefault(s =>
                !s.IsDeleted && string.Equals(s.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            var status = sourceSection?.Status
                ?? (seedConfigured ? "Configured" : "NotConfigured");
            var summary = sourceSection?.Summary
                ?? (seedConfigured
                    ? "Template section ready (not a legal compliance certification)"
                    : "Template section not configured");
            db.GpTemplateConfigurationSections.Add(new GpTemplateConfigurationSection
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                SectionKey = key,
                Status = status,
                Summary = summary,
                IsMandatory = true,
                CreatedDate = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync(ct);
        await db.Entry(version).Collection(v => v.ConfigurationSections).LoadAsync(ct);
        return version;
    }

    async Task CopyVersionChildrenAsync(
        GpConfigurationTemplateVersion source,
        GpConfigurationTemplateVersion target,
        CancellationToken ct)
    {
        await LoadVersionGraphAsync(source, ct);

        foreach (var row in source.Components.Where(c => !c.IsDeleted))
        {
            db.GpTemplateComponents.Add(new GpTemplateComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = target.Id,
                ComponentCode = row.ComponentCode,
                ComponentName = row.ComponentName,
                Category = row.Category,
                CalculationType = row.CalculationType,
                CalculationBase = row.CalculationBase,
                FormulaReference = row.FormulaReference,
                Taxability = row.Taxability,
                Pensionability = row.Pensionability,
                IsProrated = row.IsProrated,
                SortOrder = row.SortOrder,
                EffectiveFrom = row.EffectiveFrom,
                Status = row.Status,
            });
        }

        foreach (var row in source.FormulaMappings.Where(f => !f.IsDeleted))
        {
            db.GpTemplateFormulaMappings.Add(new GpTemplateFormulaMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = target.Id,
                FormulaName = row.FormulaName,
                FormulaVersion = row.FormulaVersion,
                FormulaType = row.FormulaType,
                MappedComponentCode = row.MappedComponentCode,
                Summary = row.Summary,
                Status = row.Status,
            });
        }

        foreach (var row in source.SalaryStructures.Where(s => !s.IsDeleted))
        {
            db.GpTemplateSalaryStructures.Add(new GpTemplateSalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = target.Id,
                StructureCode = row.StructureCode,
                StructureName = row.StructureName,
                EmployeeCategory = row.EmployeeCategory,
                SalaryBasis = row.SalaryBasis,
                ComponentSummary = row.ComponentSummary,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo,
                Status = row.Status,
            });
        }

        foreach (var row in source.PolicyMappings.Where(p => !p.IsDeleted))
        {
            db.GpTemplatePolicyMappings.Add(new GpTemplatePolicyMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = target.Id,
                PolicyKey = row.PolicyKey,
                PolicyName = row.PolicyName,
                PolicyValue = row.PolicyValue,
                Status = row.Status,
            });
        }

        foreach (var row in source.EligibilityRules.Where(e => !e.IsDeleted))
        {
            db.GpTemplateEligibilityRules.Add(new GpTemplateEligibilityRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = target.Id,
                RuleKey = row.RuleKey,
                RuleType = row.RuleType,
                RuleValue = row.RuleValue,
                Summary = row.Summary,
                EffectiveFrom = row.EffectiveFrom,
                Status = row.Status,
            });
        }

        await db.SaveChangesAsync(ct);
    }

    async Task SoftDeleteChildrenAsync(GpConfigurationTemplateVersion version, CancellationToken ct)
    {
        await LoadVersionGraphAsync(version, ct);
        foreach (var row in version.Components.Where(c => !c.IsDeleted))
            row.IsDeleted = true;
        foreach (var row in version.FormulaMappings.Where(f => !f.IsDeleted))
            row.IsDeleted = true;
        foreach (var row in version.SalaryStructures.Where(s => !s.IsDeleted))
            row.IsDeleted = true;
        foreach (var row in version.PolicyMappings.Where(p => !p.IsDeleted))
            row.IsDeleted = true;
        foreach (var row in version.EligibilityRules.Where(e => !e.IsDeleted))
            row.IsDeleted = true;
    }

    async Task LoadVersionGraphAsync(GpConfigurationTemplateVersion version, CancellationToken ct)
    {
        await db.Entry(version).Collection(v => v.ConfigurationSections).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.Components).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.FormulaMappings).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.SalaryStructures).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.PolicyMappings).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.EligibilityRules).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.Assignments).LoadAsync(ct);
    }

    async Task RefreshSectionStatusesAsync(GpConfigurationTemplateVersion version, CancellationToken ct)
    {
        await LoadVersionGraphAsync(version, ct);
        var componentCount = version.Components.Count(c => !c.IsDeleted);
        var formulaCount = version.FormulaMappings.Count(f => !f.IsDeleted);
        var structureCount = version.SalaryStructures.Count(s => !s.IsDeleted);
        var policyCount = version.PolicyMappings.Count(p => !p.IsDeleted);
        var eligibilityCount = version.EligibilityRules.Count(e => !e.IsDeleted);
        var assignmentCount = version.Assignments.Count(a => !a.IsDeleted && a.Status == "Active");

        void Update(string key, int count, string summaryWhenConfigured)
        {
            var section = version.ConfigurationSections.FirstOrDefault(s =>
                !s.IsDeleted && string.Equals(s.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            if (section is null)
                return;
            if (count > 0)
            {
                section.Status = "Configured";
                section.Summary = summaryWhenConfigured;
            }
            else
            {
                section.Status = "NotConfigured";
                section.Summary = "Template section not configured";
            }

            section.ModifiedDate = DateTime.UtcNow;
        }

        Update("Components", componentCount, $"{componentCount} component(s) configured");
        Update("Formulas", formulaCount, $"{formulaCount} formula mapping(s) configured");
        Update("SalaryStructures", structureCount, $"{structureCount} salary structure(s) configured");
        Update("Policies", policyCount, $"{policyCount} policy mapping(s) configured");
        Update("Eligibility", eligibilityCount, $"{eligibilityCount} eligibility rule(s) configured");
        Update("LegalEntityAssignment", assignmentCount, assignmentCount > 0 ? "Legal entity assignment active" : "No assignment");
        await db.SaveChangesAsync(ct);
    }

    GlobalPayrollTemplateValidationDto BuildValidation(GpConfigurationTemplateVersion version)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var pending = new List<string>();

        if (version.Components.All(c => c.IsDeleted))
            errors.Add("At least one payroll component is required.");
        if (version.FormulaMappings.All(f => f.IsDeleted))
            errors.Add("At least one formula mapping is required.");
        if (version.SalaryStructures.All(s => s.IsDeleted))
            errors.Add("At least one salary structure is required.");
        if (version.PolicyMappings.All(p => p.IsDeleted))
            errors.Add("Payroll policy mappings are incomplete.");

        foreach (var section in version.ConfigurationSections.Where(s => !s.IsDeleted))
        {
            if (GlobalPayrollConfigurationTemplateRules.IsConfigured(section.Status))
                continue;
            if (string.Equals(section.SectionKey, "LegalEntityAssignment", StringComparison.OrdinalIgnoreCase))
                warnings.Add("Legal entity assignment is not configured.");
            else
                pending.Add(section.SectionKey);
        }

        var sections = version.ConfigurationSections.Where(s => !s.IsDeleted).ToList();
        var configured = sections.Count(s => GlobalPayrollConfigurationTemplateRules.IsConfigured(s.Status));
        var percent = sections.Count == 0 ? 0 : (int)Math.Round(100d * configured / sections.Count);
        var status = errors.Count > 0 ? "Invalid" : configured == sections.Count ? "Ready" : "Incomplete";

        return new GlobalPayrollTemplateValidationDto(status, errors, warnings, pending, percent);
    }

    static SaveGlobalPayrollTemplateConfigurationDto BuildDemoConfigurationDto(string countryCode)
    {
        (string Code, string Name, string Category)[] components = DemoComponentsFor(countryCode);
        var dto = new SaveGlobalPayrollTemplateConfigurationDto();
        var order = 0;
        foreach (var component in components)
        {
            dto.Components.Add(new SaveTemplateComponentDto
            {
                ComponentCode = component.Code,
                ComponentName = component.Name,
                Category = component.Category,
                CalculationType = component.Category == "Earning" ? "Fixed" : "Formula",
                Status = "Active",
                SortOrder = ++order,
            });
        }

        var formulaCount = Math.Min(12, Math.Max(3, components.Length));
        for (var i = 1; i <= formulaCount; i++)
        {
            dto.Formulas.Add(new SaveTemplateFormulaDto
            {
                FormulaName = $"{countryCode}_FORMULA_{i:00}",
                FormulaVersion = "v1.0",
                FormulaType = i % 3 == 0 ? "Percentage" : "Fixed",
                MappedComponentCode = components[i % components.Length].Code,
                Summary = "Demo formula reference",
                Status = "Active",
            });
        }

        foreach (var (code, name, category) in new[]
                 {
                     ("STD", "Standard Structure", "Full Time"),
                     ("MGT", "Management Structure", "Management"),
                     ("CTR", "Contractor Structure", "Contract"),
                 })
        {
            dto.SalaryStructures.Add(new SaveTemplateStructureDto
            {
                StructureCode = $"{countryCode}_{code}",
                StructureName = name,
                EmployeeCategory = category,
                SalaryBasis = "Monthly",
                ComponentSummary = "BASE + allowances",
                EffectiveFrom = new DateOnly(2026, 4, 1),
                Status = "Active",
            });
        }

        foreach (var (key, name) in GlobalPayrollConfigurationTemplateRules.PolicyCatalog)
        {
            dto.Policies.Add(new SaveTemplatePolicyDto
            {
                PolicyKey = key,
                PolicyName = name,
                PolicyValue = key == "PayrollFrequency" ? "Monthly" : "Configured",
                Status = "Active",
            });
        }

        dto.EligibilityRules.Add(new SaveTemplateEligibilityDto
        {
            RuleKey = "EmploymentType",
            RuleType = "EmploymentType",
            RuleValue = "FullTime",
            Summary = "Applies to full-time employees",
            EffectiveFrom = new DateOnly(2026, 4, 1),
            Status = "Active",
        });
        dto.EligibilityRules.Add(new SaveTemplateEligibilityDto
        {
            RuleKey = "Country",
            RuleType = "Country",
            RuleValue = countryCode,
            Summary = $"Applies to {countryCode}",
            EffectiveFrom = new DateOnly(2026, 4, 1),
            Status = "Active",
        });

        return dto;
    }

    static (string Code, string Name, string Category)[] DemoComponentsFor(string countryCode) =>
        countryCode switch
        {
            "IN" =>
            [
                ("BASIC", "Basic Salary", "Earning"),
                ("HRA", "House Rent Allowance", "Earning"),
                ("PF_EE", "Provident Fund (Employee)", "Deduction"),
                ("PF_ER", "Provident Fund (Employer)", "Contribution"),
                ("PT", "Professional Tax", "Deduction"),
                ("SPECIAL", "Special Allowance", "Earning"),
                ("BONUS", "Bonus", "Earning"),
                ("GRATUITY", "Gratuity Provision", "Contribution"),
            ],
            "US" =>
            [
                ("BASE", "Base Pay", "Earning"),
                ("FED_TAX", "Federal Income Tax", "Deduction"),
                ("SS_EE", "Social Security (Employee)", "Deduction"),
                ("SS_ER", "Social Security (Employer)", "Contribution"),
                ("MED_EE", "Medicare (Employee)", "Deduction"),
                ("MED_ER", "Medicare (Employer)", "Contribution"),
                ("401K", "401(k)", "Deduction"),
                ("OT", "Overtime", "Earning"),
            ],
            _ =>
            [
                ("BASE", "Base Salary", "Earning"),
                ("ALLOW", "Allowance", "Earning"),
                ("TAX", "Income Tax", "Deduction"),
                ("STAT", "Statutory Deduction", "Deduction"),
                ("ER_CONT", "Employer Contribution", "Contribution"),
            ],
        };

    async Task SeedDemoConfigurationAsync(
        GpConfigurationTemplateVersion version,
        string countryCode,
        CancellationToken ct)
    {
        (string Code, string Name, string Category)[] components = DemoComponentsFor(countryCode);

        var order = 0;
        foreach (var component in components)
        {
            db.GpTemplateComponents.Add(new GpTemplateComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                ComponentCode = component.Code,
                ComponentName = component.Name,
                Category = component.Category,
                CalculationType = component.Category == "Earning" ? "Fixed" : "Formula",
                Status = "Active",
                SortOrder = ++order,
            });
        }

        var formulaCount = Math.Min(12, Math.Max(3, components.Length));
        for (var i = 1; i <= formulaCount; i++)
        {
            db.GpTemplateFormulaMappings.Add(new GpTemplateFormulaMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                FormulaName = $"{countryCode}_FORMULA_{i:00}",
                FormulaVersion = "v1.0",
                FormulaType = i % 3 == 0 ? "Percentage" : "Fixed",
                MappedComponentCode = components[i % components.Length].Code,
                Summary = "Demo formula reference",
                Status = "Active",
            });
        }

        var structures = new[]
        {
            ("STD", "Standard Structure", "Full Time"),
            ("MGT", "Management Structure", "Management"),
            ("CTR", "Contractor Structure", "Contract"),
        };
        foreach (var (code, name, category) in structures.Take(3))
        {
            db.GpTemplateSalaryStructures.Add(new GpTemplateSalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                StructureCode = $"{countryCode}_{code}",
                StructureName = name,
                EmployeeCategory = category,
                SalaryBasis = "Monthly",
                ComponentSummary = "BASE + allowances",
                EffectiveFrom = new DateOnly(2026, 4, 1),
                Status = "Active",
            });
        }

        foreach (var (key, name) in GlobalPayrollConfigurationTemplateRules.PolicyCatalog)
        {
            db.GpTemplatePolicyMappings.Add(new GpTemplatePolicyMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                TemplateVersionId = version.Id,
                PolicyKey = key,
                PolicyName = name,
                PolicyValue = key == "PayrollFrequency" ? "Monthly" : "As per policy",
                Status = "Active",
            });
        }

        db.GpTemplateEligibilityRules.Add(new GpTemplateEligibilityRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            TemplateVersionId = version.Id,
            RuleKey = "EMPLOYEE_TYPE",
            RuleType = "Inclusion",
            RuleValue = "FullTime,PartTime",
            Summary = "Active employees on company payroll",
            EffectiveFrom = new DateOnly(2026, 4, 1),
            Status = "Active",
        });

        await db.SaveChangesAsync(ct);
    }

    async Task WriteActivityAsync(
        long templateId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        db.GpTemplateActivities.Add(new GpTemplateActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            TemplateId = templateId,
            TemplateVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    async Task<GlobalPayrollTemplateDetailDto> MapDetailAsync(GpConfigurationTemplate template, CancellationToken ct)
    {
        var version = ResolveVersion(template, null);
        await LoadVersionGraphAsync(version, ct);
        var sections = version.ConfigurationSections
            .Where(s => !s.IsDeleted)
            .Select(s =>
            {
                GlobalPayrollConfigurationTemplateRules.SectionMeta.TryGetValue(s.SectionKey, out var meta);
                return new GlobalPayrollTemplateConfigSectionDto(
                    s.SectionKey,
                    meta.Title ?? s.SectionKey,
                    meta.Description ?? s.SectionKey,
                    s.Status,
                    s.Summary,
                    s.IsMandatory);
            })
            .ToList();

        var configured = sections.Count(s => GlobalPayrollConfigurationTemplateRules.IsConfigured(s.Status));
        var pending = sections.Count - configured;
        var percent = sections.Count == 0 ? 0 : (int)Math.Round(100d * configured / sections.Count);
        var message = pending == 0 && sections.Count > 0
            ? "All configuration sections are completed for this template."
            : $"{pending} template section{(pending == 1 ? "" : "s")} still pending. Templates are not legal certification.";

        var componentCount = version.Components.Count(c => !c.IsDeleted);
        var formulaCount = version.FormulaMappings.Count(f => !f.IsDeleted);
        var structureCount = version.SalaryStructures.Count(s => !s.IsDeleted);
        var policyCount = version.PolicyMappings.Count(p => !p.IsDeleted);

        var legalEntities = await ListAssignmentsAsync(template.PublicId, ct);
        var activities = template.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollTemplateActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        var versions = template.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();

        return new GlobalPayrollTemplateDetailDto(
            template.PublicId,
            template.Code,
            template.Name,
            template.Description,
            template.Organization.PublicId,
            template.Organization.Name,
            template.LegalEntity?.PublicId,
            template.LegalEntity?.Name,
            template.CountryCode,
            GlobalPayrollHubRules.CountryName(template.CountryCode),
            template.CountryPack.PublicId,
            template.CountryPack.Name,
            version.CountryPackVersion?.PublicId,
            version.CountryPackVersion?.VersionLabel ?? template.VersionLabel,
            template.CurrencyCode,
            template.DefaultPayrollFrequency,
            template.Status,
            version.VersionLabel,
            version.PublicId,
            version.EffectiveFrom,
            version.EffectiveTo,
            template.AssignedEmployeeCount,
            template.CreatedDate,
            template.ModifiedDate ?? template.CreatedDate,
            configured,
            pending,
            sections.Count,
            percent,
            message,
            componentCount,
            formulaCount,
            structureCount,
            policyCount,
            sections,
            version.Components.Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).Select(MapComponent).ToList(),
            version.FormulaMappings.Where(f => !f.IsDeleted).Select(MapFormula).ToList(),
            version.SalaryStructures.Where(s => !s.IsDeleted).Select(MapStructure).ToList(),
            version.PolicyMappings.Where(p => !p.IsDeleted).Select(MapPolicy).ToList(),
            version.EligibilityRules.Where(e => !e.IsDeleted).Select(MapEligibility).ToList(),
            legalEntities,
            versions,
            activities);
    }

    static GlobalPayrollTemplateVersionDto MapVersion(GpConfigurationTemplateVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.CountryPackVersion?.PublicId ?? Guid.Empty,
            version.CountryPackVersion?.VersionLabel ?? string.Empty,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.IsImmutable,
            version.CreatedDate,
            version.CreatedBy,
            version.ValidatedDate,
            version.ValidatedBy,
            version.ApprovedDate,
            version.ApprovedBy,
            version.PublishedDate,
            version.PublishedBy,
            version.Notes);

    static GlobalPayrollTemplateComponentDto MapComponent(GpTemplateComponent c) =>
        new(
            c.PublicId,
            c.ComponentCode,
            c.ComponentName,
            c.Category,
            c.CalculationType,
            c.CalculationBase,
            c.FormulaReference,
            c.Taxability,
            c.Pensionability,
            c.IsProrated,
            c.SortOrder,
            c.EffectiveFrom,
            c.Status);

    static GlobalPayrollTemplateFormulaDto MapFormula(GpTemplateFormulaMapping f) =>
        new(f.PublicId, f.FormulaName, f.FormulaVersion, f.FormulaType, f.MappedComponentCode, f.Summary, f.Status);

    static GlobalPayrollTemplateStructureDto MapStructure(GpTemplateSalaryStructure s) =>
        new(
            s.PublicId,
            s.StructureCode,
            s.StructureName,
            s.EmployeeCategory,
            s.SalaryBasis,
            s.ComponentSummary,
            s.EffectiveFrom,
            s.EffectiveTo,
            s.Status);

    static GlobalPayrollTemplatePolicyDto MapPolicy(GpTemplatePolicyMapping p) =>
        new(p.PublicId, p.PolicyKey, p.PolicyName, p.PolicyValue, p.Status);

    static GlobalPayrollTemplateEligibilityDto MapEligibility(GpTemplateEligibilityRule e) =>
        new(e.PublicId, e.RuleKey, e.RuleType, e.RuleValue, e.Summary, e.EffectiveFrom, e.Status);

    static void ApplyTemplateFields(
        GpConfigurationTemplate template,
        SaveGlobalPayrollConfigurationTemplateDto dto,
        string country,
        string code,
        string name,
        long organizationId,
        long? legalEntityId,
        long countryPackId)
    {
        template.Code = code;
        template.Name = name;
        template.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        template.OrganizationId = organizationId;
        template.LegalEntityId = legalEntityId;
        template.CountryCode = country;
        template.CountryPackId = countryPackId;
        template.CurrencyCode = string.IsNullOrWhiteSpace(dto.CurrencyCode)
            ? template.CurrencyCode
            : dto.CurrencyCode.Trim().ToUpperInvariant();
        template.DefaultPayrollFrequency = string.IsNullOrWhiteSpace(dto.DefaultPayrollFrequency)
            ? template.DefaultPayrollFrequency
            : dto.DefaultPayrollFrequency.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Status)
            && GlobalPayrollConfigurationTemplateRules.IsEditableVersion(dto.Status))
            template.Status = dto.Status.Trim();
    }

    static bool DatesOverlap(DateOnly? aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var startA = aFrom ?? DateOnly.MinValue;
        var endA = aTo ?? DateOnly.MaxValue;
        var startB = bFrom;
        var endB = bTo ?? DateOnly.MaxValue;
        return startA <= endB && startB <= endA;
    }
}