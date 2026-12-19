#nullable enable
using Hrms.DBContext;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollPolicyResolver
{
    Task<GlobalPayrollResolvedPolicy?> ResolveAsync(
        string countryCode,
        CancellationToken ct);

    Task<GlobalPayrollResolvedPolicy?> ResolveAsync(
        string countryCode,
        long? legalEntityId,
        long? configurationProfileId,
        CancellationToken ct);
}

public sealed class GlobalPayrollPolicyResolver(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope) : IGlobalPayrollPolicyResolver
{
    public Task<GlobalPayrollResolvedPolicy?> ResolveAsync(
        string countryCode,
        CancellationToken ct) =>
        ResolveAsync(countryCode, null, null, ct);

    public async Task<GlobalPayrollResolvedPolicy?> ResolveAsync(
        string countryCode,
        long? legalEntityId,
        long? configurationProfileId,
        CancellationToken ct)
    {
        var code = (countryCode ?? "IN").Trim().ToUpperInvariant();

        // Priority 1: Explicit Configuration Profile -> Template PolicyMappings
        // Priority 2: Legal Entity's active Published profile -> Template PolicyMappings
        // Priority 3: Country-scoped Published/Active policy (strictly same country)
        string? mappedPolicyKey = null;
        long? profileIdToCheck = configurationProfileId;
        if (!profileIdToCheck.HasValue && legalEntityId.HasValue)
        {
            profileIdToCheck = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.LegalEntityId == legalEntityId.Value
                    && (p.Status == "Published" || p.Status == "Active"))
                .OrderByDescending(p => p.Status == "Published")
                .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                .Select(p => (long?)p.Id)
                .FirstOrDefaultAsync(ct);
        }

        if (profileIdToCheck.HasValue)
        {
            var templateVersionId = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.Id == profileIdToCheck.Value)
                .Select(p => (long?)p.ConfigurationTemplateVersionId)
                .FirstOrDefaultAsync(ct);

            if (templateVersionId.HasValue)
            {
                mappedPolicyKey = await db.GpTemplatePolicyMappings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m => !m.IsDeleted
                        && m.CompanyId == scope.CompanyId
                        && m.TemplateVersionId == templateVersionId.Value)
                    .OrderBy(m => m.Id)
                    .Select(m => m.PolicyKey)
                    .FirstOrDefaultAsync(ct);
            }
        }

        var policies = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
            .AsNoTracking()
            .Include(p => p.CurrentVersion)
            .Include(p => p.Versions)
            .Where(p => p.CountryCode == code
                && (p.Status == "Published" || p.Status == "Active"))
            .OrderByDescending(p => p.ModifiedDate ?? p.CreatedDate)
            .ToListAsync(ct);

        var policy = !string.IsNullOrWhiteSpace(mappedPolicyKey)
            ? policies.FirstOrDefault(p =>
                  string.Equals(p.Code, mappedPolicyKey, StringComparison.OrdinalIgnoreCase))
              ?? policies.FirstOrDefault()
            : policies.FirstOrDefault();

        if (policy is null) return null;

        var version = policy.CurrentVersion
            ?? policy.Versions
                .Where(v => !v.IsDeleted
                    && (v.Status == "Published" || v.Status == "Active"))
                .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
                .FirstOrDefault();

        if (version is null) return null;

        return new GlobalPayrollResolvedPolicy
        {
            Code = policy.Code,
            Name = policy.Name,
            PayrollFrequency = version.PayrollFrequency,
            ProrationRule = version.ProrationRule,
            LopRule = version.LopRule,
            RoundingRule = version.RoundingRule,
            NegativeNetHandling = version.NegativeNetHandling,
            DeductionPriority = version.DeductionPriority,
            PolicyJson = version.PolicyJson,
        };
    }
}
