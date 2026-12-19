#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

/// <summary>Resolves only Published RuleVersions with frozen snapshots. Fail-closed.</summary>
public sealed class TaxConfigurationResolver(HrmsDbContext db) : ITaxConfigurationResolver
{
    public async Task<ResolvedTaxConfiguration> ResolveAsync(
        TaxCalculationRequest request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
            throw new TaxEngineException(TaxEngineErrorCodes.InvalidPeriod, "Period end cannot precede period start.");

        var country = request.CountryCode.Trim().ToUpperInvariant();
        var asOf = request.PeriodEnd;

        var versions = await db.TaxRuleVersionRecords.AsNoTracking()
            .Where(v => !v.IsDeleted
                        && v.Status == GlobalTaxVersionLifecycle.Published
                        && v.CountryCode == country
                        && v.CompanyId == request.CompanyId
                        && v.SnapshotPublicId != null)
            .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.TemplateCode))
            versions = versions.Where(v => v.TemplateCode == request.TemplateCode.Trim()).ToList();

        var version = versions.FirstOrDefault(v =>
            (v.EffectiveFrom is null || v.EffectiveFrom <= asOf)
            && (v.EffectiveTo is null || v.EffectiveTo >= request.PeriodStart));

        if (version is null)
            throw new TaxEngineException(TaxEngineErrorCodes.CfgMissing,
                "No published Global Tax RuleVersion with snapshot matches company/country/period.");

        var snap = await db.TaxPublishedConfigurationSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.PublicId == version.SnapshotPublicId
                                      && s.RuleVersionPublicId == version.PublicId, cancellationToken)
            ?? throw new TaxEngineException(TaxEngineErrorCodes.SnapshotMissing,
                "Published configuration snapshot is missing for the resolved RuleVersion.");

        Guid? assignmentId = null;
        var assignment = await db.TaxConfigRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.ScreenKey == "Assignments"
                        && r.CompanyId == request.CompanyId
                        && r.CountryCode == country
                        && (request.TemplateCode == null || r.TemplateCode == request.TemplateCode)
                        && (r.RuleVersionPublicId == version.PublicId || r.RuleVersionPublicId == null)
                        && (r.Status == "Active" || r.Status == "Draft" || r.Status == "Published"))
            .OrderByDescending(r => r.ModifiedDate ?? r.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (assignment is not null) assignmentId = assignment.PublicId;

        var strategy = InferStrategy(snap.BundleJson, request.StrategyCodeHint);

        return new ResolvedTaxConfiguration(
            version.PublicId,
            snap.PublicId,
            snap.BundleHash,
            snap.CountryCode,
            snap.TemplateCode,
            snap.TaxYear ?? request.TaxYear,
            snap.EffectiveFrom,
            snap.EffectiveTo,
            snap.BundleJson,
            assignmentId,
            strategy);
    }

    static string InferStrategy(string bundleJson, string? hint)
    {
        if (!string.IsNullOrWhiteSpace(hint)) return hint.Trim();
        try
        {
            using var doc = JsonDocument.Parse(bundleJson);
            if (doc.RootElement.TryGetProperty("records", out var records) && records.ValueKind == JsonValueKind.Array)
            {
                foreach (var rec in records.EnumerateArray())
                {
                    if (!rec.TryGetProperty("screenKey", out var sk)) continue;
                    if (!string.Equals(sk.GetString(), "CalculationMethod", StringComparison.OrdinalIgnoreCase)) continue;
                    if (rec.TryGetProperty("payload", out var payload)
                        && payload.TryGetProperty("methodType", out var method)
                        && method.GetString() is { Length: > 0 } m)
                        return m;
                }
            }
        }
        catch
        {
            // fall through
        }

        return TaxStrategyCodes.AnnualizedProjected;
    }
}

public sealed class TaxEngineException(string code, string message) : InvalidOperationException(message)
{
    public string Code { get; } = code;
}
