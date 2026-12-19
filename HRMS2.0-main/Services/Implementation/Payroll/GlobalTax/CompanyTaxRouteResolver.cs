#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Resolves which tax engine a company uses. Existing companies without an explicit V2 route
/// always receive <see cref="TaxEngineVersions.IndiaTdsV1"/> — never auto-switch by country alone.
/// </summary>
public sealed class CompanyTaxRouteResolver(HrmsDbContext db) : ICompanyTaxRouteResolver
{
    public async Task<CompanyTaxRouteDecision> ResolveAsync(
        long companyId,
        DateOnly asOf,
        string? countryCode = null,
        CancellationToken cancellationToken = default)
    {
        CompanyTaxRoute? route;
        try
        {
            route = await db.CompanyTaxRoutes.AsNoTracking()
                .Where(row => row.CompanyId == companyId
                    && !row.IsDeleted
                    && row.ActivationStatus == "Active"
                    && row.EffectiveFrom <= asOf
                    && (row.EffectiveTo == null || row.EffectiveTo >= asOf)
                    && (countryCode == null || row.CountryCode == countryCode))
                .OrderByDescending(row => row.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Additive table may not be applied yet — never break live payroll; stay on V1.
            return DefaultV1(countryCode, asOf, "CompanyTaxRoute unavailable — default preserve live India TDS V1.");
        }

        if (route is null)
            return DefaultV1(countryCode, asOf, "No CompanyTaxRoute row — default preserve live India TDS V1.");

        if (route.EngineVersion.Equals(TaxEngineVersions.GlobalTaxV2, StringComparison.OrdinalIgnoreCase)
            && route.RequiresSignOff
            && route.SignedOffAt is null)
        {
            return DefaultV1(route.CountryCode, asOf, "V2 route exists but sign-off missing — remain on India TDS V1.");
        }

        var usesV1 = route.EngineVersion.Equals(TaxEngineVersions.IndiaTdsV1, StringComparison.OrdinalIgnoreCase);
        return new CompanyTaxRouteDecision(
            usesV1 ? TaxEngineVersions.IndiaTdsV1 : TaxEngineVersions.GlobalTaxV2,
            route.CountryCode,
            route.LegalFrameworkVersion,
            route.TaxPeriodCode,
            route.RuleSetRevision,
            route.ActivationStatus,
            UsesLegacyIndiaTds: usesV1,
            Reason: usesV1
                ? "Explicit CompanyTaxRoute keeps India TDS V1."
                : "Authorized GlobalTaxV2 route after sign-off.");
    }

    /// <summary>
    /// India FY for salary months Apr–Mar. TY 2026-27 salary payments from 1 Apr 2026 are a separate legal period label;
    /// V1 path still applies until an authorized V2 route is activated.
    /// </summary>
    public static string InferIndiaTaxPeriod(DateOnly asOf)
    {
        var fyStart = asOf.Month >= 4 ? asOf.Year : asOf.Year - 1;
        return $"{fyStart}-{(fyStart + 1) % 100:00}";
    }

    static CompanyTaxRouteDecision DefaultV1(string? countryCode, DateOnly asOf, string reason) =>
        new(
            TaxEngineVersions.IndiaTdsV1,
            countryCode ?? "IN",
            "Legacy-India-TDS-V1",
            InferIndiaTaxPeriod(asOf),
            "legacy-v1",
            "Active",
            UsesLegacyIndiaTds: true,
            Reason: reason);
}
