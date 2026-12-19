#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>
/// Country statutory calculation adapter. All implementations are development templates —
/// not legally certified and must not be used for production statutory filings without
/// independent legal/tax review.
/// </summary>
public interface IGlobalPayrollStatutoryAdapter
{
    string CountryCode { get; }
    string AdapterLabel { get; }
    string Disclaimer { get; }

    GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto);

    GlobalPayrollStatutoryRuleSimulationDto Simulate(SimulateStatutoryRuleDto dto);
}

public static class GlobalPayrollStatutoryDisclaimer
{
    public const string Text =
        "Development template — not legally certified. Rates and slabs are unverified and must not be used for statutory filings without independent legal review.";
}
