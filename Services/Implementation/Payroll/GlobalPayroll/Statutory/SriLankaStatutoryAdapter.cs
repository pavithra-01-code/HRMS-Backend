#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>Sri Lanka (LK) demo adapter — not legally certified.</summary>
public sealed class SriLankaStatutoryAdapter : IGlobalPayrollStatutoryAdapter
{
    public string CountryCode => "LK";
    public string AdapterLabel => "Sri Lanka statutory adapter (Development template — not legally certified)";
    public string Disclaimer => GlobalPayrollStatutoryDisclaimer.Text;

    public GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto)
    {
        var errors = new List<string>();
        var warnings = new List<string> { Disclaimer, "LK EPF/ETF/APIT are demo rates only." };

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
        var wageBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, dto.WageCeiling);

        if (key.Contains("EPF", StringComparison.OrdinalIgnoreCase))
        {
            var ee = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployeeRate ?? 8m);
            var er = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate ?? 12m);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, wageBase, ee, er, Disclaimer,
                ["EPF-LK demo: 8% EE / 12% ER on pensionable wage."]);
        }

        if (key.Contains("ETF", StringComparison.OrdinalIgnoreCase))
        {
            var er = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate ?? 3m);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, wageBase, 0m, er, Disclaimer,
                ["ETF-LK demo: 3% employer on wage."]);
        }

        if (key.Contains("APIT", StringComparison.OrdinalIgnoreCase))
            return SimulateApit(gross);

        var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployeeRate);
        var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, wageBase, employee, employer, Disclaimer,
            ["LK template fallback uses configured rates only."]);
    }

    static GlobalPayrollStatutoryRuleSimulationDto SimulateApit(decimal gross)
    {
        const decimal relief = 100000m / 12m;
        var taxable = Math.Max(0, gross - relief);
        var employee = GlobalPayrollStatutoryAdapterMath.ProgressiveTax(taxable,
        [
            (100000m / 12m, 6m),
            (233333m / 12m, 18m),
            (null, 24m),
        ]);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            "LK",
            "Sri Lanka statutory adapter (Development template — not legally certified)",
            gross,
            taxable,
            employee,
            0m,
            GlobalPayrollStatutoryDisclaimer.Text,
            ["APIT-LK demo: simplified monthly progressive bands."]);
    }
}