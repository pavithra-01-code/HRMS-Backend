#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollStatutoryRuleService
{
    Task<GlobalPayrollStatutoryRuleSummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollStatutoryRuleListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        string? ruleType,
        CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleDetailDto> SaveAsync(SaveGlobalPayrollStatutoryRuleDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollStatutoryRuleVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleVersionDto> CreateVersionAsync(
        Guid id,
        CreateStatutoryRuleVersionDto dto,
        CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleValidationDto> ValidateAsync(ValidateStatutoryRuleDto dto, CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleDetailDto> PublishAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollStatutoryRuleSimulationDto> SimulateAsync(SimulateStatutoryRuleDto dto, CancellationToken ct);
    Task<(int Created, int Skipped, IReadOnlyList<string> CreatedCodes)> SeedUaeStatutoryRulesAsync(CancellationToken ct);
}

public sealed class GlobalPayrollStatutoryRuleService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    GlobalPayrollStatutoryAdapterResolver adapters) : IGlobalPayrollStatutoryRuleService
{
    public async Task<GlobalPayrollStatutoryRuleSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var rules = await QueryRules().AsNoTracking().ToListAsync(ct);
        var sessionCountry = LegalEntityScope.SessionCountryFilter(currentUser);
        if (sessionCountry is not null)
            rules = rules.Where(r => r.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();
        return new GlobalPayrollStatutoryRuleSummaryDto(
            rules.Count,
            rules.Count(r => string.Equals(r.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            rules.Count(r => string.Equals(r.Status, "Published", StringComparison.OrdinalIgnoreCase)),
            rules.Select(r => r.CountryCode).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    public async Task<IReadOnlyList<GlobalPayrollStatutoryRuleListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        string? ruleType,
        CancellationToken ct)
    {
        countryCode = LegalEntityScope.ResolveListCountryCode(currentUser, countryCode);

        var rules = await QueryRules()
            .AsNoTracking()
            .Include(r => r.CurrentVersion)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rules = rules.Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (r.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(countryCode))
            rules = rules.Where(r =>
                string.Equals(r.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            rules = rules.Where(r =>
                string.Equals(r.Status, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(ruleType) && !string.Equals(ruleType, "all", StringComparison.OrdinalIgnoreCase))
            rules = rules.Where(r =>
                string.Equals(r.RuleType, ruleType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        return rules
            .OrderBy(r => r.CountryCode)
            .ThenBy(r => r.Code)
            .Select(r =>
            {
                var v = r.CurrentVersion;
                return new GlobalPayrollStatutoryRuleListItemDto(
                    r.PublicId,
                    r.Code,
                    r.Name,
                    r.Description,
                    r.CountryCode,
                    r.RuleType,
                    r.Status,
                    v?.VersionLabel ?? "v0.1",
                    v?.PublicId,
                    v?.EmployeeRate,
                    v?.EmployerRate,
                    v?.WageCeiling,
                    v?.EffectiveFrom,
                    r.ModifiedDate ?? r.CreatedDate);
            })
            .ToList();
    }

    public async Task<GlobalPayrollStatutoryRuleDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var rule = await LoadRuleAsync(id, ct);
        LegalEntityScope.EnsureCountryInSession(currentUser, rule.CountryCode);
        return MapDetail(rule);
    }

    public async Task<GlobalPayrollStatutoryRuleDetailDto> SaveAsync(
        SaveGlobalPayrollStatutoryRuleDto dto,
        CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? throw new InvalidOperationException("Statutory rule code is required.")
            : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? throw new InvalidOperationException("Statutory rule name is required.")
            : dto.Name.Trim();
        var country = NormalizeCountryCode(dto.CountryCode);
        LegalEntityScope.EnsureCountryInSession(currentUser, country);
        var ruleType = string.IsNullOrWhiteSpace(dto.RuleType) ? "Contribution" : dto.RuleType.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpStatutoryRule rule;

        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            rule = await LoadRuleAsync(publicId, ct);
            var editable = rule.Versions.FirstOrDefault(v =>
                !v.IsDeleted && !v.IsImmutable
                && (string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)))
                ?? throw new InvalidOperationException(
                    "Only draft/active versions can be edited. Create a new version to change an immutable rule.");

            if (await QueryRules().AnyAsync(r => r.Id != rule.Id && r.Code == code, ct))
                throw new InvalidOperationException($"Statutory rule code '{code}' already exists.");

            rule.Code = code;
            rule.Name = name;
            rule.Description = TrimOrNull(dto.Description);
            rule.CountryCode = country;
            rule.RuleType = ruleType;
            if (!string.IsNullOrWhiteSpace(dto.Status))
                rule.Status = NormalizeMasterStatus(dto.Status);
            rule.ModifiedDate = DateTime.UtcNow;
            rule.ModifiedBy = scope.UserId;

            ApplyVersionFields(editable, dto);
            editable.ModifiedDate = DateTime.UtcNow;
            editable.ModifiedBy = scope.UserId;
            await WriteActivityAsync(rule.Id, editable.Id, "Updated", $"Statutory rule '{rule.Name}' updated.", ct);
        }
        else
        {
            if (await QueryRules().AnyAsync(r => r.Code == code, ct))
                throw new InvalidOperationException($"Statutory rule code '{code}' already exists.");

            rule = new GpStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = code,
                Name = name,
                Description = TrimOrNull(dto.Description),
                CountryCode = country,
                RuleType = ruleType,
                Status = NormalizeMasterStatus(dto.Status),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpStatutoryRules.Add(rule);
            await db.SaveChangesAsync(ct);

            var version = new GpStatutoryRuleVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                RuleId = rule.Id,
                VersionLabel = "v0.1",
                Status = string.Equals(rule.Status, "Published", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rule.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    ? rule.Status
                    : "Draft",
                IsImmutable = false,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            ApplyVersionFields(version, dto);
            db.GpStatutoryRuleVersions.Add(version);
            await db.SaveChangesAsync(ct);

            rule.CurrentVersionId = version.Id;
            await WriteActivityAsync(
                rule.Id,
                version.Id,
                "Created",
                $"Statutory rule '{rule.Name}' created as {rule.Status}.",
                ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(rule.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollStatutoryRuleVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var rule = await LoadRuleAsync(id, ct);
        return rule.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollStatutoryRuleVersionDto> CreateVersionAsync(
        Guid id,
        CreateStatutoryRuleVersionDto dto,
        CancellationToken ct)
    {
        var rule = await LoadRuleAsync(id, ct);
        if (rule.Versions.Any(v =>
                !v.IsDeleted
                && !v.IsImmutable
                && string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                "Finish or publish the existing draft version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollConfigurationTemplateRules.NextVersionLabel(
                rule.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        if (rule.Versions.Any(v =>
                !v.IsDeleted && string.Equals(v.VersionLabel, label, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Version label '{label}' already exists.");

        GpStatutoryRuleVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = rule.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == sourceId);
        source ??= ResolveVersion(rule, null);

        foreach (var prior in rule.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != source.Id
                     && (string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        var version = CloneVersion(rule, source, label);
        version.EffectiveFrom = dto.EffectiveFrom ?? source.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? source.EffectiveTo;
        version.Status = "Draft";
        version.IsImmutable = false;
        db.GpStatutoryRuleVersions.Add(version);
        await db.SaveChangesAsync(ct);

        rule.CurrentVersionId = version.Id;
        rule.Status = "Draft";
        rule.ModifiedDate = DateTime.UtcNow;
        rule.ModifiedBy = scope.UserId;
        await WriteActivityAsync(rule.Id, version.Id, "VersionCreated", $"Version {label} created.", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MapVersion(version);
    }

    public async Task<GlobalPayrollStatutoryRuleValidationDto> ValidateAsync(
        ValidateStatutoryRuleDto dto,
        CancellationToken ct)
    {
        var country = dto.CountryCode;
        var validateDto = dto;

        if (dto.Id is Guid id && id != Guid.Empty)
        {
            var rule = await LoadRuleAsync(id, ct);
            var version = ResolveVersion(rule, null);
            country ??= rule.CountryCode;
            validateDto = new ValidateStatutoryRuleDto
            {
                Id = dto.Id,
                CountryCode = country,
                RuleCode = dto.RuleCode ?? rule.Code,
                RuleType = dto.RuleType ?? rule.RuleType,
                RatesJson = dto.RatesJson ?? version.RatesJson,
                SlabsJson = dto.SlabsJson ?? version.SlabsJson,
                EmployeeRate = dto.EmployeeRate ?? version.EmployeeRate,
                EmployerRate = dto.EmployerRate ?? version.EmployerRate,
                WageCeiling = dto.WageCeiling ?? version.WageCeiling,
                ContributionCeiling = dto.ContributionCeiling ?? version.ContributionCeiling,
                EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo,
            };
        }

        country = NormalizeCountryCode(country);
        validateDto.CountryCode = country;
        var result = adapters.Resolve(country).Validate(validateDto);
        return result with { Disclaimer = GlobalPayrollStatutoryDisclaimer.Text };
    }

    public async Task<GlobalPayrollStatutoryRuleDetailDto> PublishAsync(Guid id, CancellationToken ct)
    {
        var rule = await LoadRuleAsync(id, ct);
        var version = ResolveVersion(rule, null);
        if (version.IsImmutable
            && string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Version is already published.");

        var validation = await ValidateAsync(new ValidateStatutoryRuleDto
        {
            Id = rule.PublicId,
            CountryCode = rule.CountryCode,
            RuleType = rule.RuleType,
        }, ct);

        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Cannot publish: " + string.Join(" ", validation.Errors));

        foreach (var prior in rule.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != version.Id
                     && (string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        version.Status = "Published";
        version.IsImmutable = true;
        version.PublishedDate = DateTime.UtcNow;
        version.PublishedBy = scope.UserId;
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;

        rule.Status = "Published";
        rule.ModifiedDate = DateTime.UtcNow;
        rule.ModifiedBy = scope.UserId;

        await WriteActivityAsync(
            rule.Id,
            version.Id,
            "Published",
            $"Statutory rule '{rule.Name}' version {version.VersionLabel} published (immutable).",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(rule.PublicId, ct);
    }

    public async Task<GlobalPayrollStatutoryRuleSimulationDto> SimulateAsync(
        SimulateStatutoryRuleDto dto,
        CancellationToken ct)
    {
        var country = dto.CountryCode;
        var simulateDto = dto;

        if (dto.Id is Guid id && id != Guid.Empty)
        {
            var rule = await LoadRuleAsync(id, ct);
            var version = ResolveVersion(rule, null);
            country ??= rule.CountryCode;
            simulateDto = new SimulateStatutoryRuleDto
            {
                Id = dto.Id,
                CountryCode = country,
                RuleCode = dto.RuleCode ?? rule.Code,
                GrossWage = dto.GrossWage,
                BasicWage = dto.BasicWage,
                HraAmount = dto.HraAmount,
                SpecialAllowanceAmount = dto.SpecialAllowanceAmount,
                PayrollPeriodStart = dto.PayrollPeriodStart,
                PtPriorCumulativeWage = dto.PtPriorCumulativeWage,
                PtPriorDeducted = dto.PtPriorDeducted,
                PtPriorLiability = dto.PtPriorLiability,
                PtAssessmentPeriodKey = dto.PtAssessmentPeriodKey,
                PtProcessedMonths = dto.PtProcessedMonths,
                EmployeeRate = dto.EmployeeRate ?? version.EmployeeRate,
                EmployerRate = dto.EmployerRate ?? version.EmployerRate,
                WageCeiling = dto.WageCeiling ?? version.WageCeiling,
                ContributionCeiling = dto.ContributionCeiling ?? version.ContributionCeiling,
                RatesJson = dto.RatesJson ?? version.RatesJson,
                SlabsJson = dto.SlabsJson ?? version.SlabsJson,
                TdsRegime = dto.TdsRegime,
                TdsAgeProfile = dto.TdsAgeProfile,
                TdsExemptionsDeductions = dto.TdsExemptionsDeductions,
                TdsPreviousEmployerIncome = dto.TdsPreviousEmployerIncome,
                TdsPreviousTds = dto.TdsPreviousTds,
                TdsAlreadyDeducted = dto.TdsAlreadyDeducted,
                TdsRemainingMonths = dto.TdsRemainingMonths,
                TdsAnnualGrossOverride = dto.TdsAnnualGrossOverride,
            };
        }

        country = NormalizeCountryCode(country);
        simulateDto.CountryCode = country;
        var result = adapters.Resolve(country).Simulate(simulateDto);
        return result with { Disclaimer = GlobalPayrollStatutoryDisclaimer.Text };
    }

    IQueryable<GpStatutoryRule> QueryRules() =>
        GlobalPayrollTenantQuery.StatutoryRules(db, scope);

    async Task<GpStatutoryRule> LoadRuleAsync(Guid id, CancellationToken ct)
    {
        var rule = await QueryRules()
            .Include(r => r.CurrentVersion)
            .Include(r => r.Versions)
            .Include(r => r.Activities)
            .FirstOrDefaultAsync(r => r.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Statutory rule was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(rule.CompanyId, scope, "statutory rule");
        return rule;
    }

    static GpStatutoryRuleVersion ResolveVersion(GpStatutoryRule rule, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return rule.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Statutory rule version was not found.");
        if (rule.CurrentVersion is not null)
            return rule.CurrentVersion;
        return rule.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Statutory rule has no versions.");
    }

    static void ApplyVersionFields(GpStatutoryRuleVersion version, SaveGlobalPayrollStatutoryRuleDto dto)
    {
        version.RatesJson = TrimOrNull(dto.RatesJson);
        version.SlabsJson = TrimOrNull(dto.SlabsJson);
        version.EmployeeRate = dto.EmployeeRate;
        version.EmployerRate = dto.EmployerRate;
        version.WageCeiling = dto.WageCeiling;
        version.ContributionCeiling = dto.ContributionCeiling;
        version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
        if (dto.Notes is not null)
            version.Notes = TrimOrNull(dto.Notes);
    }

    GpStatutoryRuleVersion CloneVersion(GpStatutoryRule rule, GpStatutoryRuleVersion source, string label) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleId = rule.Id,
            VersionLabel = label,
            Status = "Draft",
            IsImmutable = false,
            RatesJson = source.RatesJson,
            SlabsJson = source.SlabsJson,
            EmployeeRate = source.EmployeeRate,
            EmployerRate = source.EmployerRate,
            WageCeiling = source.WageCeiling,
            ContributionCeiling = source.ContributionCeiling,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            Notes = source.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

    async Task WriteActivityAsync(
        long ruleId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        db.GpStatutoryRuleActivities.Add(new GpStatutoryRuleActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleId = ruleId,
            RuleVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    GlobalPayrollStatutoryRuleDetailDto MapDetail(GpStatutoryRule rule)
    {
        var current = rule.CurrentVersion
                      ?? rule.Versions.Where(v => !v.IsDeleted)
                          .OrderByDescending(v => v.CreatedDate)
                          .FirstOrDefault();
        var versions = rule.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
        var activities = rule.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollStatutoryRuleActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        return new GlobalPayrollStatutoryRuleDetailDto(
            rule.PublicId,
            rule.Code,
            rule.Name,
            rule.Description,
            rule.CountryCode,
            rule.RuleType,
            rule.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            rule.CreatedDate,
            rule.ModifiedDate ?? rule.CreatedDate,
            GlobalPayrollStatutoryDisclaimer.Text,
            current is null ? null : MapVersion(current),
            versions,
            activities);
    }

    static GlobalPayrollStatutoryRuleVersionDto MapVersion(GpStatutoryRuleVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.IsImmutable,
            version.RatesJson,
            version.SlabsJson,
            version.EmployeeRate,
            version.EmployerRate,
            version.WageCeiling,
            version.ContributionCeiling,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.Notes,
            version.CreatedDate,
            version.CreatedBy,
            version.ModifiedDate,
            version.ModifiedBy,
            version.PublishedDate,
            version.PublishedBy);

    static string NormalizeCountryCode(string? countryCode)
    {
        var value = string.IsNullOrWhiteSpace(countryCode) ? "IN" : countryCode.Trim().ToUpperInvariant();
        if (value.Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");
        return value;
    }

    static string NormalizeMasterStatus(string? status)
    {
        var value = string.IsNullOrWhiteSpace(status) ? "Draft" : status.Trim();
        return value.ToLowerInvariant() switch
        {
            "published" => "Published",
            "active" => "Active",
            "inactive" => "Inactive",
            "draft" => "Draft",
            _ => "Draft",
        };
    }

    public async Task<(int Created, int Skipped, IReadOnlyList<string> CreatedCodes)> SeedUaeStatutoryRulesAsync(
        CancellationToken ct)
    {
        LegalEntityScope.EnsureCountryInSession(currentUser, "AE");
        var createdCodes = new List<string>();
        var skipped = 0;
        var effectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1);

        foreach (var spec in GlobalPayrollUaeFormulaCatalog.StatutoryRules)
        {
            var exists = await QueryRules()
                .AsNoTracking()
                .AnyAsync(r => r.Code == spec.Code, ct);
            if (exists)
            {
                skipped++;
                continue;
            }

            await SaveAsync(new SaveGlobalPayrollStatutoryRuleDto
            {
                Code = spec.Code,
                Name = spec.Name,
                Description = spec.Description,
                CountryCode = GlobalPayrollUaeFormulaCatalog.CountryCode,
                RuleType = spec.RuleType,
                Status = "Draft",
                EmployeeRate = spec.EmployeeRate,
                EmployerRate = spec.EmployerRate,
                WageCeiling = spec.WageCeiling,
                ContributionCeiling = spec.ContributionCeiling,
                RatesJson = spec.RatesJson,
                SlabsJson = spec.SlabsJson,
                EffectiveFrom = effectiveFrom,
                Notes = spec.Notes,
            }, ct);
            createdCodes.Add(spec.Code);
        }

        return (createdCodes.Count, skipped, createdCodes);
    }

    static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
