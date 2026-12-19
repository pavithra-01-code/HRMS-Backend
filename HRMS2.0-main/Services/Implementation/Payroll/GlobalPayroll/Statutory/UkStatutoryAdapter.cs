#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>United Kingdom (GB) demo adapter — not legally certified.</summary>
public sealed class UkStatutoryAdapter : IGlobalPayrollStatutoryAdapter
{
    public string CountryCode => "GB";
    public string AdapterLabel => "UK statutory adapter (Development template — not legally certified)";
    public string Disclaimer => GlobalPayrollStatutoryDisclaimer.Text;

    const decimal MonthlyPersonalAllowance = 1047.5m; // 12 570 / 12 demo
    const decimal NiMonthlyThreshold = 1048m;
    const decimal StudentLoanThreshold = 1750m;

    public GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto)
    {
        var errors = new List<string>();
        var warnings = new List<string>
        {
            Disclaimer,
            "UK PAYE/NI/pension/student loan are simplified demo bands only.",
        };

        if (dto.EmployeeRate is < 0 or > 100)
            errors.Add("Employee rate must be between 0 and 100.");
        if (dto.EmployerRate is < 0 or > 100)
            errors.Add("Employer rate must be between 0 and 100.");
        if (dto.EffectiveFrom is { } from && dto.EffectiveTo is { } to && to < from)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");

        return new GlobalPayrollStatutoryRuleValidationDto(errors.Count == 0, errors, warnings, Disclaimer);
    }

    public GlobalPayrollStatutoryRuleSimulationDto Simulate(SimulateStatutoryRuleDto dto)
    {
        var gross = Math.Max(0, dto.GrossWage);
        var key = GlobalPayrollStatutoryAdapterMath.RuleKey(dto);

        if (key.Contains("PAYE", StringComparison.OrdinalIgnoreCase))
            return SimulatePaye(gross);

        if (key.Contains("NI-EE", StringComparison.OrdinalIgnoreCase) || key is "NI" or "NI-EE-GB")
            return SimulateNiEmployee(gross, dto);

        if (key.Contains("NI-ER", StringComparison.OrdinalIgnoreCase))
            return SimulateNiEmployer(gross, dto);

        if (key.Contains("PENSION", StringComparison.OrdinalIgnoreCase))
            return SimulatePension(gross, dto);

        if (key.Contains("STUDENT", StringComparison.OrdinalIgnoreCase))
            return SimulateStudentLoan(gross, dto);

        var wageBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, dto.WageCeiling);
        var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployeeRate);
        var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, wageBase, employee, employer, Disclaimer,
            ["GB template fallback uses configured rates only."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulatePaye(decimal gross)
    {
        var taxable = Math.Max(0, gross - MonthlyPersonalAllowance);
        var employee = GlobalPayrollStatutoryAdapterMath.ProgressiveTax(taxable,
        [
            (37700m / 12m, 20m),
            (null, 40m),
        ]);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, gross, employee, 0m, Disclaimer,
            ["PAYE demo: monthly personal allowance + 20%/40% bands (not HMRC-certified)."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateNiEmployee(decimal gross, SimulateStatutoryRuleDto dto)
    {
        var above = Math.Max(0, gross - NiMonthlyThreshold);
        var eeRate = dto.EmployeeRate ?? 8m;
        var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(above, eeRate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, above, employee, 0m, Disclaimer,
            ["NI EE demo: 8% above monthly primary threshold (simplified)."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateNiEmployer(decimal gross, SimulateStatutoryRuleDto dto)
    {
        var above = Math.Max(0, gross - NiMonthlyThreshold);
        var erRate = dto.EmployerRate ?? 13.8m;
        var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(above, erRate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, above, 0m, employer, Disclaimer,
            ["NI ER demo: 13.8% above monthly secondary threshold (simplified)."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulatePension(decimal gross, SimulateStatutoryRuleDto dto)
    {
        var qualifying = Math.Max(0, gross - 520m);
        var ee = GlobalPayrollStatutoryAdapterMath.PercentOf(qualifying, dto.EmployeeRate ?? 5m);
        var er = GlobalPayrollStatutoryAdapterMath.PercentOf(qualifying, dto.EmployerRate ?? 3m);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, qualifying, ee, er, Disclaimer,
            ["Workplace pension demo: 5% EE / 3% ER on qualifying earnings band."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateStudentLoan(decimal gross, SimulateStatutoryRuleDto dto)
    {
        var above = Math.Max(0, gross - StudentLoanThreshold);
        var rate = dto.EmployeeRate ?? 9m;
        var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(above, rate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, above, employee, 0m, Disclaimer,
            ["Student loan demo: 9% above monthly threshold when rate not configured."]);
    }
}