#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollConfigurationProfileService
{
    Task<GlobalPayrollConfigurationProfileSummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollConfigurationProfileListItemDto>> ListAsync(
        Guid? organizationId,
        Guid? legalEntityId,
        Guid? countryPackId,
        Guid? configurationTemplateId,
        string? status,
        CancellationToken ct);
    Task<GlobalPayrollConfigurationProfileDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollConfigurationProfileDetailDto?> ResolveAsync(
        ResolveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken ct);
    Task<GlobalPayrollConfigurationProfileDetailDto> SaveAsync(
        SaveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken ct);
    Task<GlobalPayrollConfigurationProfileValidationDto> ValidateAsync(
        Guid id,
        ConfigurationProfileLifecycleActionDto dto,
        CancellationToken ct);
    Task<GlobalPayrollConfigurationProfileDetailDto> PublishAsync(
        Guid id,
        ConfigurationProfileLifecycleActionDto dto,
        CancellationToken ct);
}

public sealed class GlobalPayrollConfigurationProfileService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollConfigurationProfileService
{
    static readonly (string Key, string Title, string Group, bool Mandatory)[] WorkspaceModules =
    [
        ("global-components", "Global Components", "Configuration", true),
        ("formula-builder", "Formula Builder", "Configuration", true),
        ("statutory-rules", "Statutory Rules", "Configuration", true),
        ("payroll-policies", "Payroll Policies", "Configuration", true),
        ("salary-structures", "Salary Structures", "Configuration", true),
        ("employee-payroll-setup", "Employee Payroll Setup", "Configuration", false),
        ("time-masters-mapping", "Time Masters Mapping", "Configuration", false),
        ("calculation-settings", "Calculation Settings", "Configuration", true),
        ("payroll-run-desk", "Payroll Run Desk", "Operations", false),
        ("payslips", "Payslips", "Outputs", false),
        ("payroll-reports", "Payroll Reports", "Outputs", false),
        ("audit-reconciliation", "Audit & Reconciliation", "Outputs", false),
    ];

    public async Task<GlobalPayrollConfigurationProfileSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var profiles = await QueryProfiles().AsNoTracking().ToListAsync(ct);
        var avg = profiles.Count == 0
            ? 0
            : (int)Math.Round(profiles.Average(p => p.ReadinessPercentage));

        return new GlobalPayrollConfigurationProfileSummaryDto(
            profiles.Count,
            profiles.Count(p => StatusEquals(p.Status, "Draft")),
            profiles.Count(p => StatusEquals(p.Status, "Validated")),
            profiles.Count(p => StatusEquals(p.Status, "Published")),
            avg);
    }

    public async Task<IReadOnlyList<GlobalPayrollConfigurationProfileListItemDto>> ListAsync(
        Guid? organizationId,
        Guid? legalEntityId,
        Guid? countryPackId,
        Guid? configurationTemplateId,
        string? status,
        CancellationToken ct)
    {
        var query = QueryProfiles()
            .AsNoTracking()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.CountryPack)
            .Include(p => p.CountryPackVersion)
            .Include(p => p.ConfigurationTemplate)
            .Include(p => p.ConfigurationTemplateVersion)
            .AsQueryable();

        if (organizationId is Guid orgId && orgId != Guid.Empty)
            query = query.Where(p => p.Organization.PublicId == orgId);

        if (legalEntityId is Guid leId && leId != Guid.Empty)
            query = query.Where(p => p.LegalEntity.PublicId == leId);

        if (countryPackId is Guid packId && packId != Guid.Empty)
            query = query.Where(p => p.CountryPack.PublicId == packId);

        if (configurationTemplateId is Guid tplId && tplId != Guid.Empty)
            query = query.Where(p => p.ConfigurationTemplate.PublicId == tplId);

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(p => p.Status == status);

        var rows = await query
            .OrderByDescending(p => p.ModifiedDate ?? p.CreatedDate)
            .ToListAsync(ct);

        return rows.Select(MapListItem).ToList();
    }

    public async Task<GlobalPayrollConfigurationProfileDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var profile = await LoadProfileAsync(id, ct);
        return await MapDetailAsync(profile, ct);
    }

    public async Task<GlobalPayrollConfigurationProfileDetailDto?> ResolveAsync(
        ResolveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken ct)
    {
        var query = QueryProfiles()
            .AsNoTracking()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.CountryPack)
            .Include(p => p.CountryPackVersion)
            .Include(p => p.ConfigurationTemplate)
            .Include(p => p.ConfigurationTemplateVersion)
            .Include(p => p.CalculationSettingsVersion!)
                .ThenInclude(v => v.Settings)
            .Include(p => p.PayslipTemplateVersion!)
                .ThenInclude(v => v.Template)
            .AsQueryable();

        if (dto.OrganizationId is Guid orgId && orgId != Guid.Empty)
            query = query.Where(p => p.Organization.PublicId == orgId);

        if (dto.LegalEntityId is Guid leId && leId != Guid.Empty)
            query = query.Where(p => p.LegalEntity.PublicId == leId);

        if (dto.CountryPackId is Guid packId && packId != Guid.Empty)
            query = query.Where(p => p.CountryPack.PublicId == packId);

        if (dto.ConfigurationTemplateId is Guid tplId && tplId != Guid.Empty)
            query = query.Where(p => p.ConfigurationTemplate.PublicId == tplId);

        if (dto.ConfigurationTemplateVersionId is Guid verId && verId != Guid.Empty)
            query = query.Where(p => p.ConfigurationTemplateVersion.PublicId == verId);

        var profile = await query
            .OrderByDescending(p => p.ModifiedDate ?? p.CreatedDate)
            .FirstOrDefaultAsync(ct);

        return profile is null ? null : await MapDetailAsync(profile, ct);
    }

    public async Task<GlobalPayrollConfigurationProfileDetailDto> SaveAsync(
        SaveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken ct)
    {
        var refs = await ResolveReferencesAsync(dto, ct);
        var readiness = await ComputeReadinessAsync(refs.TemplateVersion, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpPayrollConfigurationProfile profile;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            profile = await LoadProfileAsync(publicId, ct);
            if (StatusEquals(profile.Status, "Published"))
                throw new InvalidOperationException(
                    "Published profiles cannot be edited. Create a new draft profile for changes.");

            profile.OrganizationId = refs.Organization.Id;
            profile.LegalEntityId = refs.LegalEntity.Id;
            profile.CountryPackId = refs.CountryPack.Id;
            profile.CountryPackVersionId = refs.CountryPackVersion.Id;
            profile.ConfigurationTemplateId = refs.Template.Id;
            profile.ConfigurationTemplateVersionId = refs.TemplateVersion.Id;
            profile.CurrencyCode = refs.CurrencyCode;
            profile.VersionLabel = string.IsNullOrWhiteSpace(dto.VersionLabel)
                ? profile.VersionLabel
                : dto.VersionLabel.Trim();
            profile.EffectiveFrom = dto.EffectiveFrom;
            profile.EffectiveTo = dto.EffectiveTo;
            profile.Status = "Draft";
            profile.ModifiedBy = scope.UserId;
            profile.ModifiedDate = DateTime.UtcNow;
            ApplyReadiness(profile, readiness);
            await WriteActivityAsync(profile.Id, "Saved", "Configuration profile draft saved.", ct);
        }
        else
        {
            profile = new GpPayrollConfigurationProfile
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                OrganizationId = refs.Organization.Id,
                LegalEntityId = refs.LegalEntity.Id,
                CountryPackId = refs.CountryPack.Id,
                CountryPackVersionId = refs.CountryPackVersion.Id,
                ConfigurationTemplateId = refs.Template.Id,
                ConfigurationTemplateVersionId = refs.TemplateVersion.Id,
                CurrencyCode = refs.CurrencyCode,
                VersionLabel = string.IsNullOrWhiteSpace(dto.VersionLabel) ? "v0.1" : dto.VersionLabel.Trim(),
                EffectiveFrom = dto.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo,
                Status = "Draft",
                CreatedBy = scope.UserId,
                CreatedDate = DateTime.UtcNow,
                IsActive = true,
            };
            ApplyReadiness(profile, readiness);
            db.GpPayrollConfigurationProfiles.Add(profile);
            await db.SaveChangesAsync(ct);
            await WriteActivityAsync(profile.Id, "Created", "Configuration profile draft created.", ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(profile.PublicId, ct);
    }

    public async Task<GlobalPayrollConfigurationProfileValidationDto> ValidateAsync(
        Guid id,
        ConfigurationProfileLifecycleActionDto dto,
        CancellationToken ct)
    {
        var profile = await LoadProfileAsync(id, ct);
        if (StatusEquals(profile.Status, "Published"))
            throw new InvalidOperationException("Published profiles are immutable.");

        var readiness = await ComputeReadinessAsync(profile.ConfigurationTemplateVersion, ct);
        ApplyReadiness(profile, readiness);

        var validation = BuildValidation(profile, readiness);
        if (validation.Errors.Count > 0)
            return validation;

        profile.Status = "Validated";
        profile.ValidatedBy = scope.UserId;
        profile.ValidatedDate = DateTime.UtcNow;
        profile.ModifiedBy = scope.UserId;
        profile.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(
            profile.Id,
            "Validated",
            dto.Notes ?? $"Profile {profile.VersionLabel} validated at {profile.ReadinessPercentage}% readiness.",
            ct);
        await db.SaveChangesAsync(ct);
        return validation with { Status = "Validated" };
    }

    public async Task<GlobalPayrollConfigurationProfileDetailDto> PublishAsync(
        Guid id,
        ConfigurationProfileLifecycleActionDto dto,
        CancellationToken ct)
    {
        var profile = await LoadProfileAsync(id, ct);
        if (!StatusEquals(profile.Status, "Validated") && !StatusEquals(profile.Status, "Approved"))
            throw new InvalidOperationException("Publish requires a Validated profile.");

        var readiness = await ComputeReadinessAsync(profile.ConfigurationTemplateVersion, ct);
        ApplyReadiness(profile, readiness);
        var validation = BuildValidation(profile, readiness);
        if (validation.Errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", validation.Errors));
        if (validation.PendingModules.Count > 0)
            throw new InvalidOperationException(
                $"Cannot publish until mandatory modules are ready: {string.Join(", ", validation.PendingModules)}.");

        var effectiveFrom = dto.EffectiveFrom ?? profile.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var effectiveTo = dto.EffectiveTo ?? profile.EffectiveTo;
        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new InvalidOperationException("Effective To must be on or after Effective From.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var siblings = await QueryProfiles()
            .Where(p =>
                p.Id != profile.Id
                && p.LegalEntityId == profile.LegalEntityId
                && p.ConfigurationTemplateId == profile.ConfigurationTemplateId
                && p.Status == "Published")
            .ToListAsync(ct);

        foreach (var published in siblings)
        {
            published.Status = "Superseded";
            published.EffectiveTo ??= effectiveFrom.AddDays(-1);
            published.ModifiedDate = DateTime.UtcNow;
            published.ModifiedBy = scope.UserId;
        }

        profile.Status = "Published";
        profile.EffectiveFrom = effectiveFrom;
        profile.EffectiveTo = effectiveTo;
        profile.PublishedBy = scope.UserId;
        profile.PublishedDate = DateTime.UtcNow;
        profile.ModifiedBy = scope.UserId;
        profile.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(
            profile.Id,
            "Published",
            dto.Notes ?? $"Profile {profile.VersionLabel} published.",
            ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(profile.PublicId, ct);
    }

    IQueryable<GpPayrollConfigurationProfile> QueryProfiles() =>
        GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope),
            currentUser,
            p => p.LegalEntityId);

    async Task<GpPayrollConfigurationProfile> LoadProfileAsync(Guid id, CancellationToken ct)
    {
        var profile = await QueryProfiles()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.CountryPack)
            .Include(p => p.CountryPackVersion)
            .Include(p => p.ConfigurationTemplate)
            .Include(p => p.ConfigurationTemplateVersion)
            .Include(p => p.CalculationSettingsVersion!)
                .ThenInclude(v => v.Settings)
            .Include(p => p.PayslipTemplateVersion!)
                .ThenInclude(v => v.Template)
            .FirstOrDefaultAsync(p => p.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "configuration profile");
        LegalEntityScope.EnsureAuthorized(currentUser, profile.CompanyId, profile.LegalEntityId);
        return profile;
    }

    async Task<(
        GpOrganization Organization,
        GpLegalEntity LegalEntity,
        GpCountryPack CountryPack,
        GpCountryPackVersion CountryPackVersion,
        GpConfigurationTemplate Template,
        GpConfigurationTemplateVersion TemplateVersion,
        string CurrencyCode)> ResolveReferencesAsync(
        SaveGlobalPayrollConfigurationProfileDto dto,
        CancellationToken ct)
    {
        var organization = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .FirstOrDefaultAsync(o => o.PublicId == dto.OrganizationId, ct)
            ?? throw new KeyNotFoundException("Organization was not found.");

        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, dto.LegalEntityId, ct);

        if (legalEntity.OrganizationId != organization.Id)
            throw new InvalidOperationException("Legal entity does not belong to the selected organization.");

        var pack = await db.GpCountryPacks.IgnoreQueryFilters()
            .Include(p => p.Versions.Where(v => !v.IsDeleted))
            .FirstOrDefaultAsync(
                p => !p.IsDeleted
                     && p.PublicId == dto.CountryPackId
                     && (p.CompanyId == null || p.CompanyId == scope.CompanyId),
                ct)
            ?? throw new KeyNotFoundException("Country pack was not found.");

        var packVersion = ResolveCountryPackVersion(pack, dto.CountryPackVersionId);

        var template = await db.GpConfigurationTemplates.IgnoreQueryFilters()
            .Include(t => t.Versions.Where(v => !v.IsDeleted))
            .FirstOrDefaultAsync(
                t => !t.IsDeleted && t.CompanyId == scope.CompanyId && t.PublicId == dto.ConfigurationTemplateId,
                ct)
            ?? throw new KeyNotFoundException("Configuration template was not found.");

        if (template.OrganizationId != organization.Id)
            throw new InvalidOperationException("Configuration template does not belong to the selected organization.");

        if (template.CountryPackId != pack.Id)
            throw new InvalidOperationException("Configuration template is not linked to the selected country pack.");

        var templateVersion = ResolveTemplateVersion(template, dto.ConfigurationTemplateVersionId);
        if (templateVersion.CountryPackVersionId != packVersion.Id)
            throw new InvalidOperationException(
                "Template version is not aligned to the selected country pack version.");

        var currency = string.IsNullOrWhiteSpace(dto.CurrencyCode)
            ? (template.CurrencyCode.Length > 0 ? template.CurrencyCode : pack.CurrencyCode)
            : dto.CurrencyCode.Trim().ToUpperInvariant();

        if (currency.Length != 3)
            throw new InvalidOperationException("A valid 3-letter currency code is required.");

        return (organization, legalEntity, pack, packVersion, template, templateVersion, currency);
    }

    static GpCountryPackVersion ResolveCountryPackVersion(GpCountryPack pack, Guid? versionPublicId)
    {
        var versions = pack.Versions.Where(v => !v.IsDeleted).ToList();
        if (versionPublicId is Guid vid && vid != Guid.Empty)
        {
            return versions.FirstOrDefault(v => v.PublicId == vid)
                ?? throw new KeyNotFoundException("Country pack version was not found.");
        }

        return versions
                   .OrderByDescending(v => string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))
                   .ThenByDescending(v => v.CreatedDate)
                   .FirstOrDefault()
               ?? throw new InvalidOperationException("Country pack has no versions.");
    }

    static GpConfigurationTemplateVersion ResolveTemplateVersion(
        GpConfigurationTemplate template,
        Guid? versionPublicId)
    {
        var versions = template.Versions.Where(v => !v.IsDeleted).ToList();
        if (versionPublicId is Guid vid && vid != Guid.Empty)
        {
            return versions.FirstOrDefault(v => v.PublicId == vid)
                ?? throw new KeyNotFoundException("Configuration template version was not found.");
        }

        if (template.CurrentVersionId is long currentId)
        {
            var current = versions.FirstOrDefault(v => v.Id == currentId);
            if (current is not null)
                return current;
        }

        return versions
                   .OrderByDescending(v => v.CreatedDate)
                   .FirstOrDefault()
               ?? throw new InvalidOperationException("Configuration template has no versions.");
    }

    async Task<(
        int ReadinessPercentage,
        string ReadinessMessage,
        int Configured,
        int Pending,
        int Mandatory,
        IReadOnlyList<GlobalPayrollConfigurationProfileModuleDto> Modules)> ComputeReadinessAsync(
        GpConfigurationTemplateVersion version,
        CancellationToken ct)
    {
        await db.Entry(version).Collection(v => v.Components).Query()
            .Where(c => !c.IsDeleted).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.FormulaMappings).Query()
            .Where(c => !c.IsDeleted).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.SalaryStructures).Query()
            .Where(c => !c.IsDeleted).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.PolicyMappings).Query()
            .Where(c => !c.IsDeleted).LoadAsync(ct);
        await db.Entry(version).Collection(v => v.ConfigurationSections).Query()
            .Where(c => !c.IsDeleted).LoadAsync(ct);

        var hasComponents = version.Components.Any(c => !c.IsDeleted);
        var hasTemplateFormulas = version.FormulaMappings.Any(c => !c.IsDeleted);
        var hasLibraryFormulas = await db.GpPayrollFormulas.IgnoreQueryFilters()
            .AnyAsync(f => !f.IsDeleted && f.CompanyId == version.CompanyId, ct);
        var hasFormulas = hasTemplateFormulas || hasLibraryFormulas;
        var hasStructures = version.SalaryStructures.Any(c => !c.IsDeleted);
        var hasPolicies = version.PolicyMappings.Any(c => !c.IsDeleted);
        var statutoryReady = version.ConfigurationSections.Any(s =>
            !s.IsDeleted
            && s.SectionKey.Contains("Statutory", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(s.Status, "Pending", StringComparison.OrdinalIgnoreCase));
        var calcReady = version.ConfigurationSections.Any(s =>
            !s.IsDeleted
            && (s.SectionKey.Contains("Calculation", StringComparison.OrdinalIgnoreCase)
                || s.SectionKey.Contains("Calendar", StringComparison.OrdinalIgnoreCase))
            && !string.Equals(s.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            || await GlobalPayrollTenantQuery.CalculationSettings(db, scope)
                .AnyAsync(s => s.Status == "Published" || s.Status == "Validated", ct);

        await db.Entry(version).Reference(v => v.Template).LoadAsync(ct);
        var templateOrgId = version.Template?.OrganizationId;
        var templateLeId = version.Template?.LegalEntityId;

        var employeeSetupQuery = GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope);
        var hasEmployeePayrollSetup = templateLeId is long employeeLeId
            ? await employeeSetupQuery.AnyAsync(p => p.LegalEntityId == employeeLeId, ct)
            : templateOrgId is long orgId
                ? await employeeSetupQuery.AnyAsync(p => p.OrganizationId == orgId, ct)
                : await employeeSetupQuery.AnyAsync(ct);

        var timeMapQuery = GlobalPayrollTenantQuery.TimeMastersMappings(db, scope);
        var hasTimeMastersMapping = templateLeId is long mappingLeId
            ? await timeMapQuery.AnyAsync(m => m.LegalEntityId == mappingLeId, ct)
            : await timeMapQuery.AnyAsync(ct);

        var hasRuns = await GlobalPayrollTenantQuery.PayrollRuns(db, scope)
            .AnyAsync(r => templateLeId == null || r.LegalEntityId == templateLeId, ct);
        var hasPayslips = await GlobalPayrollTenantQuery.Payslips(db, scope)
            .AnyAsync(p => templateLeId == null || p.LegalEntityId == templateLeId, ct);
        var hasAudit = await GlobalPayrollTenantQuery.PayrollRunActivities(db, scope).AnyAsync(ct)
            || await GlobalPayrollTenantQuery.PayrollCalculationResults(db, scope).AnyAsync(ct);

        bool ModuleReady(string key) => key switch
        {
            "global-components" => hasComponents,
            "formula-builder" => hasFormulas,
            "statutory-rules" => statutoryReady || hasPolicies,
            "payroll-policies" => hasPolicies,
            "salary-structures" => hasStructures,
            "employee-payroll-setup" => hasEmployeePayrollSetup,
            "time-masters-mapping" => hasTimeMastersMapping,
            "calculation-settings" => calcReady || hasComponents,
            "payroll-run-desk" => hasRuns,
            "payslips" => hasPayslips,
            "payroll-reports" => hasRuns,
            "audit-reconciliation" => hasAudit || hasRuns,
            _ => false,
        };

        var modules = WorkspaceModules.Select(m =>
        {
            var ready = ModuleReady(m.Key);
            var status = ready ? "Ready" : (m.Mandatory ? "Pending" : "NotStarted");
            return new GlobalPayrollConfigurationProfileModuleDto(
                m.Key,
                m.Title,
                m.Group,
                status,
                m.Mandatory,
                ready ? $"{m.Title} linked from template version." : $"{m.Title} not configured yet.");
        }).ToList();

        var mandatory = modules.Where(m => m.IsMandatory).ToList();
        var configured = mandatory.Count(m => string.Equals(m.Status, "Ready", StringComparison.OrdinalIgnoreCase));
        var pending = mandatory.Count - configured;
        var pct = mandatory.Count == 0 ? 0 : (int)Math.Round(100.0 * configured / mandatory.Count);
        var message = pending == 0
            ? "All mandatory workspace modules are ready."
            : $"{pending} mandatory module(s) still pending.";

        return (pct, message, configured, pending, mandatory.Count, modules);
    }

    static void ApplyReadiness(
        GpPayrollConfigurationProfile profile,
        (int ReadinessPercentage, string ReadinessMessage, int Configured, int Pending, int Mandatory,
            IReadOnlyList<GlobalPayrollConfigurationProfileModuleDto> Modules) readiness)
    {
        profile.ReadinessPercentage = readiness.ReadinessPercentage;
        profile.ReadinessMessage = readiness.ReadinessMessage;
        profile.ConfiguredModuleCount = readiness.Configured;
        profile.PendingModuleCount = readiness.Pending;
        profile.MandatoryModuleCount = readiness.Mandatory;
    }

    static GlobalPayrollConfigurationProfileValidationDto BuildValidation(
        GpPayrollConfigurationProfile profile,
        (int ReadinessPercentage, string ReadinessMessage, int Configured, int Pending, int Mandatory,
            IReadOnlyList<GlobalPayrollConfigurationProfileModuleDto> Modules) readiness)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var pending = readiness.Modules
            .Where(m => m.IsMandatory && !string.Equals(m.Status, "Ready", StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Title)
            .ToList();

        if (profile.OrganizationId <= 0)
            errors.Add("Organization is required.");
        if (profile.LegalEntityId <= 0)
            errors.Add("Legal entity is required.");
        if (profile.CountryPackId <= 0)
            errors.Add("Country pack is required.");
        if (profile.ConfigurationTemplateId <= 0)
            errors.Add("Configuration template is required.");
        if (string.IsNullOrWhiteSpace(profile.CurrencyCode) || profile.CurrencyCode.Length != 3)
            errors.Add("Currency code is required.");
        if (pending.Count > 0)
            warnings.Add($"Mandatory modules incomplete: {string.Join(", ", pending)}.");
        if (readiness.ReadinessPercentage < 100)
            warnings.Add($"Readiness is {readiness.ReadinessPercentage}%.");

        var status = errors.Count > 0
            ? "Failed"
            : pending.Count == 0 ? "Ready" : "Incomplete";

        return new GlobalPayrollConfigurationProfileValidationDto(
            status,
            errors,
            warnings,
            pending,
            readiness.ReadinessPercentage,
            readiness.ReadinessMessage);
    }

    async Task WriteActivityAsync(long profileId, string action, string summary, CancellationToken ct)
    {
        db.GpPayrollConfigurationProfileActivities.Add(new GpPayrollConfigurationProfileActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ProfileId = profileId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    async Task<GlobalPayrollConfigurationProfileDetailDto> MapDetailAsync(
        GpPayrollConfigurationProfile profile,
        CancellationToken ct)
    {
        var readiness = await ComputeReadinessAsync(profile.ConfigurationTemplateVersion, ct);
        var activities = await GlobalPayrollTenantQuery.ConfigurationProfileActivities(db, scope)
            .AsNoTracking()
            .Where(a => a.ProfileId == profile.Id)
            .OrderByDescending(a => a.CreatedDate)
            .Take(50)
            .Select(a => new GlobalPayrollConfigurationProfileActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToListAsync(ct);

        return new GlobalPayrollConfigurationProfileDetailDto(
            profile.PublicId,
            profile.Organization.PublicId,
            profile.Organization.Name,
            profile.LegalEntity.PublicId,
            profile.LegalEntity.Name,
            profile.LegalEntity.Code,
            profile.CountryPack.PublicId,
            profile.CountryPack.Name,
            profile.CountryPack.CountryCode,
            GlobalPayrollHubRules.CountryName(profile.CountryPack.CountryCode),
            profile.CountryPackVersion.PublicId,
            profile.CountryPackVersion.VersionLabel,
            profile.ConfigurationTemplate.PublicId,
            profile.ConfigurationTemplate.Name,
            profile.ConfigurationTemplateVersion.PublicId,
            profile.ConfigurationTemplateVersion.VersionLabel,
            profile.CalculationSettingsVersion?.Settings.PublicId,
            profile.CalculationSettingsVersion?.PublicId,
            profile.CalculationSettingsVersion?.VersionLabel,
            profile.PayslipTemplateVersion?.Template.PublicId,
            profile.PayslipTemplateVersion?.PublicId,
            profile.PayslipTemplateVersion?.VersionLabel,
            profile.CurrencyCode,
            profile.Status,
            profile.VersionLabel,
            profile.EffectiveFrom,
            profile.EffectiveTo,
            readiness.ReadinessPercentage,
            readiness.ReadinessMessage,
            readiness.Configured,
            readiness.Pending,
            readiness.Mandatory,
            profile.CreatedDate,
            profile.ModifiedDate ?? profile.CreatedDate,
            readiness.Modules,
            activities);
    }

    static GlobalPayrollConfigurationProfileListItemDto MapListItem(GpPayrollConfigurationProfile p) =>
        new(
            p.PublicId,
            p.Organization.PublicId,
            p.Organization.Name,
            p.LegalEntity.PublicId,
            p.LegalEntity.Name,
            p.CountryPack.PublicId,
            p.CountryPack.Name,
            p.CountryPack.CountryCode,
            p.CountryPackVersion.VersionLabel,
            p.ConfigurationTemplate.PublicId,
            p.ConfigurationTemplate.Name,
            p.ConfigurationTemplateVersion.PublicId,
            p.VersionLabel,
            p.CurrencyCode,
            p.Status,
            p.ReadinessPercentage,
            p.ModifiedDate ?? p.CreatedDate);

    static bool StatusEquals(string? left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
