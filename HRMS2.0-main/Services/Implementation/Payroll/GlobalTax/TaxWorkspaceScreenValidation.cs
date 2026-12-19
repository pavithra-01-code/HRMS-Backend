#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Phase C screen-specific payload validation. Configuration only — no tax calculation.
/// </summary>
public static class TaxWorkspaceScreenValidation
{
    public static async Task ValidateAsync(
        HrmsDbContext db,
        long companyId,
        TaxConfigWriteDto dto,
        Guid? excludePublicId,
        CancellationToken cancellationToken)
    {
        var payload = AsObject(dto.Payload);
        switch (dto.ScreenKey)
        {
            case "CountryRules":
            case "CountryTaxIdentity":
                Require(payload, "taxAuthority", "Tax authority is required.");
                Require(payload, "currencyCode", "Currency code is required.");
                Require(payload, "fiscalYearType", "Fiscal year type is required.");
                break;

            case "TaxTemplates":
                Require(payload, "templateType", "Template type is required (SystemTemplate or CompanyTemplate).");
                Require(payload, "jurisdiction", "Jurisdiction is required.");
                break;

            case "GovernmentUpdates":
                Require(payload, "updateType", "Update type is required.");
                Require(payload, "impactLevel", "Impact level is required.");
                Require(payload, "notificationNumber", "Notification / reference number is required.");
                break;

            case "TaxMapping":
                await ValidateTaxMappingAsync(db, companyId, dto, payload, excludePublicId, cancellationToken);
                break;

            case "Assignments":
                await ValidateAssignmentAsync(db, companyId, dto, payload, excludePublicId, cancellationToken);
                break;

            case "Applicability":
                Require(payload, "employeeCategory", "Employee category is required.");
                Require(payload, "employmentType", "Employment type is required.");
                Require(payload, "taxResidency", "Tax residency classification is required (separate from HR category).");
                Require(payload, "applicabilityScope", "Applicability scope is required.");
                break;

            case "TaxableEarnings":
                Require(payload, "componentCode", "Component code is required.");
                Require(payload, "taxTreatment", "Tax treatment is required.");
                Require(payload, "taxCategory", "Tax category is required.");
                break;

            case "CalculationMethod":
                Require(payload, "methodType", "Calculation method type is required.");
                Require(payload, "calculationBase", "Calculation base is required.");
                break;

            case "TaxBandsRates":
                ValidateTaxBand(payload);
                await ValidateBandOverlapAsync(db, companyId, dto, payload, excludePublicId, cancellationToken);
                break;

            case "ReliefsDeclaration":
                Require(payload, "reliefType", "Relief type is required.");
                Require(payload, "declarationRequired", "Declaration required flag is required.");
                break;

            case "PayrollFrequency":
                Require(payload, "frequencyType", "Payroll frequency type is required.");
                Require(payload, "taxPeriod", "Tax withholding period is required.");
                Require(payload, "taxCalculationBasis", "Tax calculation basis is required.");
                break;

            case "ComplianceReporting":
                Require(payload, "complianceType", "Compliance type is required.");
                Require(payload, "filingFrequency", "Filing frequency is required.");
                Require(payload, "authority", "Tax authority is required.");
                break;
        }
    }

    public static async Task<TaxMappingCoverageDto> BuildMappingCoverageAsync(
        HrmsDbContext db,
        long companyId,
        string? countryCode,
        string? templateCode,
        CancellationToken cancellationToken)
    {
        var components = await db.PayrollComponents.AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted && c.IsActive)
            .Select(c => new { c.PublicId, c.Code, c.Name, c.ComponentType })
            .ToListAsync(cancellationToken);

        var mappings = await db.TaxConfigRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.ScreenKey == "TaxMapping"
                        && (r.CompanyId == null || r.CompanyId == companyId)
                        && (countryCode == null || r.CountryCode == countryCode)
                        && (templateCode == null || r.TemplateCode == templateCode)
                        && (r.Status == "Draft" || r.Status == "Active"))
            .Select(r => r.PayloadJson)
            .ToListAsync(cancellationToken);

        var mappedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var json in mappings)
        {
            var code = ReadString(AsObject(Deserialize(json)), "payrollComponentCode");
            if (!string.IsNullOrWhiteSpace(code)) mappedCodes.Add(code);
        }

        var mapped = components.Where(c => mappedCodes.Contains(c.Code))
            .Select(c => new TaxMappingCoverageItemDto(c.PublicId, c.Code, c.Name, c.ComponentType, true))
            .ToList();
        var unmapped = components.Where(c => !mappedCodes.Contains(c.Code))
            .Select(c => new TaxMappingCoverageItemDto(c.PublicId, c.Code, c.Name, c.ComponentType, false))
            .ToList();

        return new TaxMappingCoverageDto(mapped.Count + unmapped.Count, mapped.Count, unmapped.Count, mapped, unmapped);
    }

    static async Task ValidateTaxMappingAsync(
        HrmsDbContext db, long companyId, TaxConfigWriteDto dto, Dictionary<string, JsonElement> payload,
        Guid? excludePublicId, CancellationToken cancellationToken)
    {
        var code = Require(payload, "payrollComponentCode", "Payroll component code is required.");
        Require(payload, "taxCategory", "Tax category is required.");
        Require(payload, "taxTreatment", "Tax treatment is required.");
        Require(payload, "componentType", "Component type is required.");

        var exists = await db.PayrollComponents.AsNoTracking()
            .AnyAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Code == code, cancellationToken);
        if (!exists)
            throw new InvalidOperationException($"Payroll component '{code}' was not found for this company.");

        // Conflict: same component + country + template already mapped (active/draft).
        var others = await db.TaxConfigRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.ScreenKey == "TaxMapping"
                        && r.CompanyId == companyId
                        && r.CountryCode == dto.CountryCode
                        && r.TemplateCode == dto.TemplateCode
                        && (r.Status == "Draft" || r.Status == "Active")
                        && (excludePublicId == null || r.PublicId != excludePublicId))
            .Select(r => new { r.Name, r.PayloadJson, r.EffectiveFrom, r.EffectiveTo })
            .ToListAsync(cancellationToken);

        foreach (var other in others)
        {
            var otherCode = ReadString(AsObject(Deserialize(other.PayloadJson)), "payrollComponentCode");
            if (!string.Equals(otherCode, code, StringComparison.OrdinalIgnoreCase)) continue;
            if (DatesOverlap(dto.EffectiveFrom, dto.EffectiveTo, other.EffectiveFrom, other.EffectiveTo))
                throw new InvalidOperationException(
                    $"Component '{code}' is already mapped in '{other.Name}' for overlapping effective dates.");
        }
    }

    static async Task ValidateAssignmentAsync(
        HrmsDbContext db, long companyId, TaxConfigWriteDto dto, Dictionary<string, JsonElement> payload,
        Guid? excludePublicId, CancellationToken cancellationToken)
    {
        Require(payload, "assignmentScope", "Assignment scope is required.");
        if (string.IsNullOrWhiteSpace(dto.TemplateCode))
            throw new InvalidOperationException("Tax template code is required for assignments.");
        if (string.IsNullOrWhiteSpace(dto.CountryCode))
            throw new InvalidOperationException("Country is required for assignments.");

        var allowMulti = ReadBool(payload, "allowMultiJurisdiction");
        if (allowMulti) return;

        var others = await db.TaxConfigRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.ScreenKey == "Assignments"
                        && r.CompanyId == companyId
                        && r.CountryCode == dto.CountryCode
                        && r.TaxSystemCode == dto.TaxSystemCode
                        && (r.Status == "Draft" || r.Status == "Active")
                        && (excludePublicId == null || r.PublicId != excludePublicId))
            .Select(r => new { r.Name, r.PayloadJson, r.EffectiveFrom, r.EffectiveTo, r.TemplateCode })
            .ToListAsync(cancellationToken);

        var scope = ReadString(payload, "assignmentScope") ?? "Company";
        var le = ReadString(payload, "legalEntityName");
        var pg = ReadString(payload, "payrollGroupName");

        foreach (var other in others)
        {
            var otherPayload = AsObject(Deserialize(other.PayloadJson));
            if (ReadBool(otherPayload, "allowMultiJurisdiction")) continue;
            var otherScope = ReadString(otherPayload, "assignmentScope") ?? "Company";
            var otherLe = ReadString(otherPayload, "legalEntityName");
            var otherPg = ReadString(otherPayload, "payrollGroupName");

            var sameScope = string.Equals(scope, otherScope, StringComparison.OrdinalIgnoreCase)
                && string.Equals(le ?? "", otherLe ?? "", StringComparison.OrdinalIgnoreCase)
                && string.Equals(pg ?? "", otherPg ?? "", StringComparison.OrdinalIgnoreCase);

            if (!sameScope) continue;
            if (!DatesOverlap(dto.EffectiveFrom, dto.EffectiveTo, other.EffectiveFrom, other.EffectiveTo)) continue;

            throw new InvalidOperationException(
                $"Overlapping assignment with '{other.Name}' (template {other.TemplateCode}) for the same scope and period. Enable multi-jurisdiction only when legislation requires it.");
        }
    }

    static void ValidateTaxBand(Dictionary<string, JsonElement> payload)
    {
        Require(payload, "bandType", "Band type is required.");
        Require(payload, "taxYear", "Tax year is required.");
        var from = RequireDecimal(payload, "fromAmount", "From amount is required.");
        var to = ReadDecimal(payload, "toAmount");
        var rate = RequireDecimal(payload, "ratePercent", "Rate percent is required.");
        if (to is decimal upper && upper < from)
            throw new InvalidOperationException("Band To amount cannot be less than From amount.");
        if (rate < 0 || rate > 100)
            throw new InvalidOperationException("Rate percent must be between 0 and 100 (configuration metadata only — not a legal rate claim).");
    }

    static async Task ValidateBandOverlapAsync(
        HrmsDbContext db, long companyId, TaxConfigWriteDto dto, Dictionary<string, JsonElement> payload,
        Guid? excludePublicId, CancellationToken cancellationToken)
    {
        var bandType = ReadString(payload, "bandType")!;
        var taxYear = ReadString(payload, "taxYear")!;
        var from = ReadDecimal(payload, "fromAmount")!.Value;
        var to = ReadDecimal(payload, "toAmount");

        var others = await db.TaxConfigRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.ScreenKey == "TaxBandsRates"
                        && r.CompanyId == companyId
                        && r.CountryCode == dto.CountryCode
                        && r.TemplateCode == dto.TemplateCode
                        && (r.Status == "Draft" || r.Status == "Active")
                        && (excludePublicId == null || r.PublicId != excludePublicId))
            .Select(r => new { r.Name, r.PayloadJson })
            .ToListAsync(cancellationToken);

        foreach (var other in others)
        {
            var p = AsObject(Deserialize(other.PayloadJson));
            if (!string.Equals(ReadString(p, "bandType"), bandType, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(ReadString(p, "taxYear"), taxYear, StringComparison.OrdinalIgnoreCase)) continue;
            var oFrom = ReadDecimal(p, "fromAmount");
            var oTo = ReadDecimal(p, "toAmount");
            if (oFrom is null) continue;
            if (RangesOverlap(from, to, oFrom.Value, oTo))
                throw new InvalidOperationException(
                    $"Tax band overlaps with '{other.Name}' for {bandType} / {taxYear}.");
        }
    }

    static bool RangesOverlap(decimal aFrom, decimal? aTo, decimal bFrom, decimal? bTo)
    {
        var aEnd = aTo ?? decimal.MaxValue;
        var bEnd = bTo ?? decimal.MaxValue;
        return aFrom < bEnd && bFrom < aEnd;
    }

    static bool DatesOverlap(DateOnly? aFrom, DateOnly? aTo, DateOnly? bFrom, DateOnly? bTo)
    {
        var aStart = aFrom ?? DateOnly.MinValue;
        var aEnd = aTo ?? DateOnly.MaxValue;
        var bStart = bFrom ?? DateOnly.MinValue;
        var bEnd = bTo ?? DateOnly.MaxValue;
        return aStart <= bEnd && bStart <= aEnd;
    }

    static string Require(Dictionary<string, JsonElement> payload, string key, string message)
    {
        var value = ReadString(payload, key);
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(message);
        return value;
    }

    static decimal RequireDecimal(Dictionary<string, JsonElement> payload, string key, string message)
    {
        var value = ReadDecimal(payload, key);
        if (value is null) throw new InvalidOperationException(message);
        return value.Value;
    }

    static string? ReadString(Dictionary<string, JsonElement> payload, string key)
    {
        if (!payload.TryGetValue(key, out var el)) return null;
        return el.ValueKind == JsonValueKind.String ? el.GetString() : el.ToString();
    }

    static decimal? ReadDecimal(Dictionary<string, JsonElement> payload, string key)
    {
        if (!payload.TryGetValue(key, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return d;
        if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), out var s)) return s;
        return null;
    }

    static bool ReadBool(Dictionary<string, JsonElement> payload, string key)
    {
        if (!payload.TryGetValue(key, out var el)) return false;
        if (el.ValueKind is JsonValueKind.True) return true;
        if (el.ValueKind is JsonValueKind.False) return false;
        return string.Equals(el.ToString(), "true", StringComparison.OrdinalIgnoreCase);
    }

    static Dictionary<string, JsonElement> AsObject(object? payload)
    {
        if (payload is JsonElement el && el.ValueKind == JsonValueKind.Object)
        {
            var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in el.EnumerateObject())
                dict[prop.Name] = prop.Value;
            return dict;
        }
        if (payload is Dictionary<string, JsonElement> d) return d;
        return new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
    }

    static object? Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<JsonElement>(json); }
        catch { return null; }
    }
}

public sealed record TaxMappingCoverageItemDto(
    Guid PublicId, string Code, string Name, string ComponentType, bool IsMapped);

public sealed record TaxMappingCoverageDto(
    int TotalComponents,
    int MappedCount,
    int UnmappedCount,
    IReadOnlyList<TaxMappingCoverageItemDto> Mapped,
    IReadOnlyList<TaxMappingCoverageItemDto> Unmapped);
