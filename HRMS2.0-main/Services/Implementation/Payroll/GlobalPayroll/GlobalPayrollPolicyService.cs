#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollPolicyService
{
    Task<GlobalPayrollPolicySummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollPolicyListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        CancellationToken ct);
    Task<GlobalPayrollPolicyDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollPolicyDetailDto> SaveAsync(SaveGlobalPayrollPolicyDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollPolicyVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollPolicyVersionDto> CreateVersionAsync(
        Guid id,
        CreatePayrollPolicyVersionDto dto,
        CancellationToken ct);
    Task<GlobalPayrollPolicyValidationDto> ValidateAsync(ValidatePayrollPolicyDto dto, CancellationToken ct);
    Task<GlobalPayrollPolicyDetailDto> PublishAsync(Guid id, CancellationToken ct);
}

public sealed class GlobalPayrollPolicyService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope) : IGlobalPayrollPolicyService
{
    public async Task<GlobalPayrollPolicySummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var policies = await QueryPolicies().AsNoTracking().ToListAsync(ct);
        return new GlobalPayrollPolicySummaryDto(
            policies.Count,
            policies.Count(p => string.Equals(p.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            policies.Count(p => string.Equals(p.Status, "Published", StringComparison.OrdinalIgnoreCase)),
            policies.Count(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IReadOnlyList<GlobalPayrollPolicyListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        CancellationToken ct)
    {
        var policies = await QueryPolicies()
            .AsNoTracking()
            .Include(p => p.CurrentVersion)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            policies = policies.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || p.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (p.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(countryCode) && !string.Equals(countryCode, "all", StringComparison.OrdinalIgnoreCase))
            policies = policies.Where(p =>
                string.Equals(p.CountryCode, countryCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            policies = policies.Where(p =>
                string.Equals(p.Status, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        return policies
            .OrderBy(p => p.CountryCode)
            .ThenBy(p => p.Code)
            .Select(p =>
            {
                var v = p.CurrentVersion;
                return new GlobalPayrollPolicyListItemDto(
                    p.PublicId,
                    p.Code,
                    p.Name,
                    p.Description,
                    p.CountryCode,
                    p.Status,
                    v?.VersionLabel ?? "v0.1",
                    v?.PublicId,
                    v?.PayrollFrequency,
                    v?.ProrationRule,
                    v?.LopRule,
                    v?.RoundingRule,
                    v?.EffectiveFrom,
                    p.ModifiedDate ?? p.CreatedDate);
            })
            .ToList();
    }

    public async Task<GlobalPayrollPolicyDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var policy = await LoadPolicyAsync(id, ct);
        return MapDetail(policy);
    }

    public async Task<GlobalPayrollPolicyDetailDto> SaveAsync(
        SaveGlobalPayrollPolicyDto dto,
        CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? throw new InvalidOperationException("Payroll policy code is required.")
            : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? throw new InvalidOperationException("Payroll policy name is required.")
            : dto.Name.Trim();
        var country = NormalizeCountryCode(dto.CountryCode);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpPayrollPolicy policy;

        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            policy = await LoadPolicyAsync(publicId, ct);
            var editable = policy.Versions.FirstOrDefault(v =>
                !v.IsDeleted && !v.IsImmutable
                && (string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)))
                ?? throw new InvalidOperationException(
                    "Only draft/active versions can be edited. Create a new version to change an immutable policy.");

            if (await QueryPolicies().AnyAsync(p => p.Id != policy.Id && p.Code == code, ct))
                throw new InvalidOperationException($"Payroll policy code '{code}' already exists.");

            policy.Code = code;
            policy.Name = name;
            policy.Description = TrimOrNull(dto.Description);
            policy.CountryCode = country;
            if (!string.IsNullOrWhiteSpace(dto.Status))
                policy.Status = NormalizeMasterStatus(dto.Status);
            policy.ModifiedDate = DateTime.UtcNow;
            policy.ModifiedBy = scope.UserId;

            ApplyVersionFields(editable, dto);
            editable.ModifiedDate = DateTime.UtcNow;
            editable.ModifiedBy = scope.UserId;
            await WriteActivityAsync(policy.Id, editable.Id, "Updated", $"Payroll policy '{policy.Name}' updated.", ct);
        }
        else
        {
            if (await QueryPolicies().AnyAsync(p => p.Code == code, ct))
                throw new InvalidOperationException($"Payroll policy code '{code}' already exists.");

            policy = new GpPayrollPolicy
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = code,
                Name = name,
                Description = TrimOrNull(dto.Description),
                CountryCode = country,
                Status = NormalizeMasterStatus(dto.Status),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpPayrollPolicies.Add(policy);
            await db.SaveChangesAsync(ct);

            var version = new GpPayrollPolicyVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                PolicyId = policy.Id,
                VersionLabel = "v0.1",
                Status = string.Equals(policy.Status, "Published", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    ? policy.Status
                    : "Draft",
                IsImmutable = false,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            ApplyVersionFields(version, dto);
            db.GpPayrollPolicyVersions.Add(version);
            await db.SaveChangesAsync(ct);

            policy.CurrentVersionId = version.Id;
            await WriteActivityAsync(
                policy.Id,
                version.Id,
                "Created",
                $"Payroll policy '{policy.Name}' created as {policy.Status}.",
                ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(policy.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollPolicyVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var policy = await LoadPolicyAsync(id, ct);
        return policy.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollPolicyVersionDto> CreateVersionAsync(
        Guid id,
        CreatePayrollPolicyVersionDto dto,
        CancellationToken ct)
    {
        var policy = await LoadPolicyAsync(id, ct);
        if (policy.Versions.Any(v =>
                !v.IsDeleted
                && !v.IsImmutable
                && string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                "Finish or publish the existing draft version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollConfigurationTemplateRules.NextVersionLabel(
                policy.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        if (policy.Versions.Any(v =>
                !v.IsDeleted && string.Equals(v.VersionLabel, label, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Version label '{label}' already exists.");

        GpPayrollPolicyVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = policy.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == sourceId);
        source ??= ResolveVersion(policy, null);

        foreach (var prior in policy.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != source.Id
                     && (string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        var version = CloneVersion(policy, source, label);
        version.EffectiveFrom = dto.EffectiveFrom ?? source.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? source.EffectiveTo;
        version.Status = "Draft";
        version.IsImmutable = false;
        db.GpPayrollPolicyVersions.Add(version);
        await db.SaveChangesAsync(ct);

        policy.CurrentVersionId = version.Id;
        policy.Status = "Draft";
        policy.ModifiedDate = DateTime.UtcNow;
        policy.ModifiedBy = scope.UserId;
        await WriteActivityAsync(policy.Id, version.Id, "VersionCreated", $"Version {label} created.", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MapVersion(version);
    }

    public async Task<GlobalPayrollPolicyValidationDto> ValidateAsync(
        ValidatePayrollPolicyDto dto,
        CancellationToken ct)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        string? frequency = dto.PayrollFrequency;
        string? policyJson = dto.PolicyJson;
        int? cutoff = dto.CutoffDay;
        DateOnly? from = dto.EffectiveFrom;
        DateOnly? to = dto.EffectiveTo;

        if (dto.Id is Guid id && id != Guid.Empty)
        {
            var policy = await LoadPolicyAsync(id, ct);
            var version = ResolveVersion(policy, null);
            frequency ??= version.PayrollFrequency;
            policyJson ??= version.PolicyJson;
            cutoff ??= version.CutoffDay;
            from ??= version.EffectiveFrom;
            to ??= version.EffectiveTo;
        }

        if (string.IsNullOrWhiteSpace(frequency))
            warnings.Add("Payroll frequency is recommended before publishing.");

        if (cutoff is { } day && (day < 1 || day > 28))
            errors.Add("Cutoff day must be between 1 and 28.");

        if (from is { } f && to is { } t && t < f)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");

        if (!string.IsNullOrWhiteSpace(policyJson))
        {
            try
            {
                using var _ = JsonDocument.Parse(policyJson);
                var cycle = GlobalPayrollPayrollCycleSettingsSerializer.ParseOrDefault(policyJson);
                var allowedFrequencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "Weekly", "Biweekly", "BiWeekly", "Semimonthly", "FourWeekly", "Monthly", "Custom",
                };
                if (!string.IsNullOrWhiteSpace(cycle.Cycle.Frequency)
                    && !allowedFrequencies.Contains(cycle.Cycle.Frequency))
                    errors.Add($"Unsupported payroll frequency '{cycle.Cycle.Frequency}'.");

                if (cycle.Cycle.SemimonthlySplitDay is { } split
                    && (split < 1 || split > 28))
                    errors.Add("Semimonthly split day must be between 1 and 28.");

                foreach (var (name, rule) in new (string Name, GlobalPayrollCutoffRuleDto Rule)[]
                         {
                             ("Attendance", cycle.Cutoffs.Attendance),
                             ("Leave", cycle.Cutoffs.Leave),
                             ("Overtime", cycle.Cutoffs.Overtime),
                             ("Incentive", cycle.Cutoffs.Incentive),
                             ("VariablePay", cycle.Cutoffs.VariablePay),
                             ("Adjustment", cycle.Cutoffs.Adjustment),
                         })
                {
                    if (rule.DayOfMonth is { } d && (d < 1 || d > 28))
                        errors.Add($"{name} cutoff day must be between 1 and 28.");
                }
            }
            catch (JsonException)
            {
                errors.Add("PolicyJson is not valid JSON.");
            }
        }

        return new GlobalPayrollPolicyValidationDto(errors.Count == 0, errors, warnings);
    }

    public async Task<GlobalPayrollPolicyDetailDto> PublishAsync(Guid id, CancellationToken ct)
    {
        var policy = await LoadPolicyAsync(id, ct);
        var version = ResolveVersion(policy, null);
        if (version.IsImmutable
            && string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Version is already published.");

        var validation = await ValidateAsync(new ValidatePayrollPolicyDto { Id = policy.PublicId }, ct);
        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Cannot publish: " + string.Join(" ", validation.Errors));

        foreach (var prior in policy.Versions.Where(v =>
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

        policy.Status = "Published";
        policy.ModifiedDate = DateTime.UtcNow;
        policy.ModifiedBy = scope.UserId;

        await WriteActivityAsync(
            policy.Id,
            version.Id,
            "Published",
            $"Payroll policy '{policy.Name}' version {version.VersionLabel} published (immutable).",
            ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(policy.PublicId, ct);
    }

    IQueryable<GpPayrollPolicy> QueryPolicies() =>
        GlobalPayrollTenantQuery.PayrollPolicies(db, scope);

    async Task<GpPayrollPolicy> LoadPolicyAsync(Guid id, CancellationToken ct)
    {
        var policy = await QueryPolicies()
            .Include(p => p.CurrentVersion)
            .Include(p => p.Versions)
            .Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Payroll policy was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(policy.CompanyId, scope, "payroll policy");
        return policy;
    }

    static GpPayrollPolicyVersion ResolveVersion(GpPayrollPolicy policy, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return policy.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Payroll policy version was not found.");
        if (policy.CurrentVersion is not null)
            return policy.CurrentVersion;
        return policy.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Payroll policy has no versions.");
    }

    static void ApplyVersionFields(GpPayrollPolicyVersion version, SaveGlobalPayrollPolicyDto dto)
    {
        version.PayrollFrequency = TrimOrNull(dto.PayrollFrequency);
        version.ProrationRule = TrimOrNull(dto.ProrationRule);
        version.LopRule = TrimOrNull(dto.LopRule);
        version.RoundingRule = TrimOrNull(dto.RoundingRule);
        version.OvertimeRule = TrimOrNull(dto.OvertimeRule);
        version.HolidayPayRule = TrimOrNull(dto.HolidayPayRule);
        version.ArrearsRule = TrimOrNull(dto.ArrearsRule);
        version.NegativeNetHandling = TrimOrNull(dto.NegativeNetHandling);
        version.DeductionPriority = TrimOrNull(dto.DeductionPriority);
        version.CutoffDay = dto.CutoffDay;
        version.ApprovalWorkflow = TrimOrNull(dto.ApprovalWorkflow);
        version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
        version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
        if (dto.Notes is not null)
            version.Notes = TrimOrNull(dto.Notes);

        // Persist cycle / cutoff / pay-date in PolicyJson (versioned with the policy).
        // Does not create a duplicate Time Masters work calendar.
        var cycleSettings = GlobalPayrollPayrollCycleSettingsSerializer.ParseOrDefault(dto.PolicyJson);
        if (!string.IsNullOrWhiteSpace(dto.PayrollFrequency))
            cycleSettings.Cycle.Frequency = dto.PayrollFrequency.Trim();
        if (dto.CutoffDay is int cutoffDay)
        {
            cycleSettings.Cutoffs.Attendance.DayOfMonth = cutoffDay;
            cycleSettings.Cutoffs.Attendance.Type = "DayOfMonth";
        }

        if (dto.EffectiveFrom is { } from)
            cycleSettings.Cycle.EffectiveFrom = from;
        if (dto.EffectiveTo is { } to)
            cycleSettings.Cycle.EffectiveTo = to;

        version.PolicyJson = GlobalPayrollPayrollCycleSettingsSerializer.MergeIntoPolicyJson(
            dto.PolicyJson ?? version.PolicyJson,
            cycleSettings);

        if (string.IsNullOrWhiteSpace(version.PayrollFrequency)
            && !string.IsNullOrWhiteSpace(cycleSettings.Cycle.Frequency))
            version.PayrollFrequency = cycleSettings.Cycle.Frequency;

        if (version.CutoffDay is null
            && cycleSettings.Cutoffs.Attendance.DayOfMonth is int cycleCutoff)
            version.CutoffDay = cycleCutoff;
    }

    GpPayrollPolicyVersion CloneVersion(GpPayrollPolicy policy, GpPayrollPolicyVersion source, string label) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            PolicyId = policy.Id,
            VersionLabel = label,
            Status = "Draft",
            IsImmutable = false,
            PolicyJson = source.PolicyJson,
            PayrollFrequency = source.PayrollFrequency,
            ProrationRule = source.ProrationRule,
            LopRule = source.LopRule,
            RoundingRule = source.RoundingRule,
            OvertimeRule = source.OvertimeRule,
            HolidayPayRule = source.HolidayPayRule,
            ArrearsRule = source.ArrearsRule,
            NegativeNetHandling = source.NegativeNetHandling,
            DeductionPriority = source.DeductionPriority,
            CutoffDay = source.CutoffDay,
            ApprovalWorkflow = source.ApprovalWorkflow,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            Notes = source.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

    async Task WriteActivityAsync(
        long policyId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        db.GpPayrollPolicyActivities.Add(new GpPayrollPolicyActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            PolicyId = policyId,
            PolicyVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    GlobalPayrollPolicyDetailDto MapDetail(GpPayrollPolicy policy)
    {
        var current = policy.CurrentVersion
                      ?? policy.Versions.Where(v => !v.IsDeleted)
                          .OrderByDescending(v => v.CreatedDate)
                          .FirstOrDefault();
        var versions = policy.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
        var activities = policy.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollPolicyActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        return new GlobalPayrollPolicyDetailDto(
            policy.PublicId,
            policy.Code,
            policy.Name,
            policy.Description,
            policy.CountryCode,
            policy.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            policy.CreatedDate,
            policy.ModifiedDate ?? policy.CreatedDate,
            current is null ? null : MapVersion(current),
            versions,
            activities);
    }

    static GlobalPayrollPolicyVersionDto MapVersion(GpPayrollPolicyVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.IsImmutable,
            version.PolicyJson,
            version.PayrollFrequency,
            version.ProrationRule,
            version.LopRule,
            version.RoundingRule,
            version.OvertimeRule,
            version.HolidayPayRule,
            version.ArrearsRule,
            version.NegativeNetHandling,
            version.DeductionPriority,
            version.CutoffDay,
            version.ApprovalWorkflow,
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

    static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
