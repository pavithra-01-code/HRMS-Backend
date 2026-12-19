#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Components / statutory rule types whose amounts are owned by Statutory Rules adapters.
/// Formula Builder must not create duplicate calculations for these targets.
/// </summary>
public static class GlobalPayrollStatutoryOwnedFormulas
{
    public static readonly HashSet<string> ComponentCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PF",
        "ESI",
        "PT",
        "TDS",
        "EMP_PF",
        "EMP_ESI",
        "EMP_EPF",
        "EMP_EPS",
        "VPF",
        // UAE Statutory & Employer Liability components owned by Statutory Rules resolvers
        "GPSSA",
        "GCC_SOCIAL_INSURANCE",
        "ILOE",
        "EMPLOYER_PENSION",
        "EOSB_GRATUITY",
    };

    public static readonly HashSet<string> RuleTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PF",
        "ESI",
        "PT",
        "TDS",
        "GPSSA",
        "GCC_SOCIAL_INSURANCE",
        "ILOE",
        "EMPLOYER_PENSION",
        "EOSB_GRATUITY",
    };

    public static bool IsOwnedComponent(string? code) =>
        !string.IsNullOrWhiteSpace(code) && ComponentCodes.Contains(code.Trim());

    public static bool IsOwnedRuleType(string? ruleType) =>
        !string.IsNullOrWhiteSpace(ruleType) && RuleTypes.Contains(ruleType.Trim());

    /// <summary>
    /// Throws when a formula maps onto a statutory-owned <em>component</em> (duplicate of adapter calc).
    /// Mapping onto a Statutory Rule code (e.g. PF-IN) is allowed — that is the supported path.
    /// </summary>
    public static void EnsureMappedTargetAllowed(
        string? mappedComponentCode,
        bool mappedTargetIsStatutoryRule = false)
    {
        if (mappedTargetIsStatutoryRule)
            return;
        if (!IsOwnedComponent(mappedComponentCode))
            return;

        var code = mappedComponentCode!.Trim().ToUpperInvariant();
        throw new InvalidOperationException(
            $"Component '{code}' is calculated by Statutory Rules (PF / ESI / PT / TDS). " +
            "Open Formula Builder from Statutory Rules (e.g. PF-IN) instead of the Global Component.");
    }
}
