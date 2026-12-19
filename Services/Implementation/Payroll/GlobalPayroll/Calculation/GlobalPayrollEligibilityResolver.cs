#nullable enable
using System.Text.Json;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollEligibilityResolver
{
    bool IsEligible(
        GlobalPayrollResolvedEmployee employee,
        GlobalPayrollResolvedComponent component,
        out string? reason);
}

/// <summary>
/// Soft eligibility checks against optional EligibilityJson on components.
/// Unsupported shapes default to eligible with a note.
/// </summary>
public sealed class GlobalPayrollEligibilityResolver : IGlobalPayrollEligibilityResolver
{
    public bool IsEligible(
        GlobalPayrollResolvedEmployee employee,
        GlobalPayrollResolvedComponent component,
        out string? reason)
    {
        reason = null;

        // UAE GPSSA components require Emirati / explicit eligibility — never silent exemption.
        if (GlobalPayrollUaeCalculationSupport.IsUae(employee.CountryCode)
            && GlobalPayrollUaeCalculationSupport.IsGpssaRule(component.Code))
        {
            if (!GlobalPayrollUaeCalculationSupport.IsGpssaEligible(employee, out var gpssaReason))
            {
                reason = gpssaReason;
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(component.EligibilityJson)
            || component.EligibilityJson.Trim() is "{}" or "null")
            return true;

        try
        {
            using var doc = JsonDocument.Parse(component.EligibilityJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return true;

            if (root.TryGetProperty("employmentTypes", out var types)
                && types.ValueKind == JsonValueKind.Array
                && types.GetArrayLength() > 0)
            {
                var allowed = types.EnumerateArray()
                    .Select(e => e.GetString()?.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (allowed.Count > 0 && !allowed.Contains(employee.EmploymentType))
                {
                    reason = $"Employment type '{employee.EmploymentType}' not in eligibility list.";
                    return false;
                }
            }

            if (root.TryGetProperty("payrollGroups", out var groups)
                && groups.ValueKind == JsonValueKind.Array
                && groups.GetArrayLength() > 0)
            {
                var allowed = groups.EnumerateArray()
                    .Select(e => e.GetString()?.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (allowed.Count > 0
                    && (employee.PayrollGroup is null || !allowed.Contains(employee.PayrollGroup)))
                {
                    reason = $"Payroll group '{employee.PayrollGroup ?? "(none)"}' not eligible.";
                    return false;
                }
            }

            if (root.TryGetProperty("minBaseSalary", out var minEl)
                && minEl.TryGetDecimal(out var min)
                && employee.BaseSalary < min)
            {
                reason = $"Base salary below minimum eligibility ({min}).";
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            reason = "EligibilityJson could not be parsed; treating as eligible.";
            return true;
        }
    }
}
