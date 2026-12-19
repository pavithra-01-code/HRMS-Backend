#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>United States (US) demo adapter. Development template — not legally certified.</summary>
public sealed class UsStatutoryAdapter : IGlobalPayrollStatutoryAdapter
{
    public string CountryCode => "US";
    public string AdapterLabel => "US statutory adapter (Development template — not legally certified)";
    public string Disclaimer => GlobalPayrollStatutoryDisclaimer.Text;

    const decimal SocialSecurityWageBase2024 = 168600m;
    const decimal DefaultFederalWithholdingPercent = 12m;

    public GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto)
    {
        var errors = new List<string>();
        var warnings = new List<string>
        {
            Disclaimer,
            "US federal/state FICA rules are demo placeholders only — not IRS-certified.",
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

        if (key.Contains("SS", StringComparison.OrdinalIgnoreCase)
            || key.Contains("SOCIAL", StringComparison.OrdinalIgnoreCase))
        {
            var wageBase = GlobalPayrollStatutoryAdapterMath.WageBase(
                gross, dto.WageCeiling ?? SocialSecurityWageBase2024);
            var ee = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployeeRate ?? 6.2m);
            var er = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate ?? 6.2m);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, wageBase, ee, er, Disclaimer,
                ["OASDI demo: 6.2% EE/ER on wage base up to SSA ceiling (~168600 annual)."]);
        }

        if (key.Contains("MED", StringComparison.OrdinalIgnoreCase)
            || key.Contains("MEDICARE", StringComparison.OrdinalIgnoreCase))
        {
            var ee = GlobalPayrollStatutoryAdapterMath.PercentOf(gross, dto.EmployeeRate ?? 1.45m);
            var er = GlobalPayrollStatutoryAdapterMath.PercentOf(gross, dto.EmployerRate ?? 1.45m);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, gross, ee, er, Disclaimer,
                ["Medicare demo: 1.45% EE/ER (no wage cap in this stub)."]);
        }

        if (key.Contains("FED", StringComparison.OrdinalIgnoreCase))
        {
            var rate = dto.EmployeeRate ?? DefaultFederalWithholdingPercent;
            var taxable = string.IsNullOrWhiteSpace(dto.RatesJson) ? gross : gross;
            var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(taxable, rate);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, taxable, employee, 0m, Disclaimer,
                ["Federal withholding demo: flat 12% of gross placeholder — not IRS wage tables."]);
        }

        if (key.Contains("STATE", StringComparison.OrdinalIgnoreCase))
        {
            var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(gross, dto.EmployeeRate ?? 0m);
            var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(gross, dto.EmployerRate ?? 0m);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, gross, employee, employer, Disclaimer,
                ["State withholding demo: uses configured rates or zero."]);
        }

        var fallbackBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, dto.WageCeiling);
        var fallbackEmployee = GlobalPayrollStatutoryAdapterMath.PercentOf(fallbackBase, dto.EmployeeRate);
        var fallbackEmployer = GlobalPayrollStatutoryAdapterMath.PercentOf(fallbackBase, dto.EmployerRate);
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, fallbackBase, fallbackEmployee, fallbackEmployer, Disclaimer,
            ["US template fallback uses configured flat rates."]);
    }
}