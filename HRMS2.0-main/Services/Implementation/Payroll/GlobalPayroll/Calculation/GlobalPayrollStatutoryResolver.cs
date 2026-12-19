#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public sealed class GlobalPayrollStatutoryOutcome
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public decimal EmployeeAmount { get; init; }
    public decimal EmployerAmount { get; init; }
    public decimal GovernmentSupportAmount { get; init; }
    public string? Note { get; init; }
    public GlobalPayrollPtSnapshotDto? PtSnapshot { get; init; }
}

public sealed record GlobalPayrollUaeStatutoryEmployeeContext(
    string? EmployeeNationality = null,
    string? UaeGpssaScheme = null,
    DateOnly? UaeFirstTimeContributorDate = null,
    string? UaeSector = null,
    bool? UaeGovernmentSupportEligible = null,
    bool? UaeIloePayrollDeductionAuthorized = null,
    decimal? UaeServiceYears = null,
    decimal? UaeUnpaidAbsenceYears = null,
    decimal? UaePreviousAccruedEosb = null,
    string? UaeEosbCalculationMode = null);

public interface IGlobalPayrollStatutoryResolver
{
    IReadOnlyList<GlobalPayrollStatutoryOutcome> Resolve(
        string countryCode,
        decimal grossWage,
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule> rules,
        out IReadOnlyList<string> warnings,
        decimal? basicWage = null,
        decimal? hraAmount = null,
        decimal? specialAllowanceAmount = null,
        GlobalPayrollUaeStatutoryEmployeeContext? uaeContext = null);
}

public sealed class GlobalPayrollStatutoryResolver(
    GlobalPayrollStatutoryAdapterResolver adapters) : IGlobalPayrollStatutoryResolver
{
    public IReadOnlyList<GlobalPayrollStatutoryOutcome> Resolve(
        string countryCode,
        decimal grossWage,
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule> rules,
        out IReadOnlyList<string> warnings,
        decimal? basicWage = null,
        decimal? hraAmount = null,
        decimal? specialAllowanceAmount = null,
        GlobalPayrollUaeStatutoryEmployeeContext? uaeContext = null)
    {
        var warn = new List<string>();
        var adapter = adapters.Resolve(countryCode);
        warn.Add(adapter.Disclaimer);

        var outcomes = new List<GlobalPayrollStatutoryOutcome>();
        if (rules.Count == 0)
        {
            warnings = warn;
            return outcomes;
        }

        foreach (var rule in rules)
        {
            var sim = adapter.Simulate(new SimulateStatutoryRuleDto
            {
                CountryCode = string.IsNullOrWhiteSpace(rule.CountryCode) ? countryCode : rule.CountryCode,
                RuleCode = rule.Code,
                GrossWage = grossWage,
                BasicWage = basicWage,
                HraAmount = hraAmount,
                SpecialAllowanceAmount = specialAllowanceAmount,
                EmployeeRate = rule.EmployeeRate,
                EmployerRate = rule.EmployerRate,
                WageCeiling = rule.WageCeiling,
                ContributionCeiling = rule.ContributionCeiling,
                RatesJson = rule.RatesJson,
                SlabsJson = rule.SlabsJson,
                EmployeeNationality = uaeContext?.EmployeeNationality,
                UaeGpssaScheme = uaeContext?.UaeGpssaScheme,
                UaeFirstTimeContributorDate = uaeContext?.UaeFirstTimeContributorDate,
                UaeSector = uaeContext?.UaeSector,
                UaeGovernmentSupportEligible = uaeContext?.UaeGovernmentSupportEligible,
                UaeIloePayrollDeductionAuthorized = uaeContext?.UaeIloePayrollDeductionAuthorized,
                UaeServiceYears = uaeContext?.UaeServiceYears,
                UaeUnpaidAbsenceYears = uaeContext?.UaeUnpaidAbsenceYears,
                UaePreviousAccruedEosb = uaeContext?.UaePreviousAccruedEosb,
                UaeEosbCalculationMode = uaeContext?.UaeEosbCalculationMode,
            });

            outcomes.Add(new GlobalPayrollStatutoryOutcome
            {
                Code = rule.Code,
                Name = rule.Name,
                EmployeeAmount = sim.EmployeeContribution,
                EmployerAmount = sim.EmployerContribution,
                GovernmentSupportAmount = sim.GovernmentSupportContribution,
                Note = string.Join("; ", sim.Notes),
            });
        }

        warnings = warn;
        return outcomes;
    }
}
