#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>India (IN) demo adapter. Development template — not legally certified.</summary>
public sealed class IndiaStatutoryAdapter : IGlobalPayrollStatutoryAdapter
{
    public string CountryCode => "IN";
    public string AdapterLabel => "India statutory adapter (Development template — not legally certified)";
    public string Disclaimer => GlobalPayrollStatutoryDisclaimer.Text;

    const decimal DefaultPfCeiling = 15000m;
    const decimal DefaultEsiGrossCeiling = 21000m;
    const decimal DefaultPt = 208m;

    public GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto)
    {
        var errors = new List<string>();
        var warnings = new List<string> { Disclaimer };

        if (dto.EmployeeRate is < 0 or > 100)
            errors.Add("Employee rate must be between 0 and 100.");
        if (dto.EmployerRate is < 0 or > 100)
            errors.Add("Employer rate must be between 0 and 100.");
        if (dto.WageCeiling is < 0)
            errors.Add("Wage ceiling cannot be negative.");
        if (dto.EffectiveFrom is { } from && dto.EffectiveTo is { } to && to < from)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");
        if (GlobalPayrollIndiaTdsFormula.IsTdsRule(dto.RuleCode, dto.RuleType))
        {
            errors.AddRange(GlobalPayrollIndiaTdsFormula.ValidateConfiguration(
                dto.SlabsJson,
                dto.RatesJson,
                dto.EffectiveFrom,
                dto.EffectiveTo));
        }
        if (dto.EmployeeRate is null && dto.EmployerRate is null
            && string.IsNullOrWhiteSpace(dto.RatesJson) && string.IsNullOrWhiteSpace(dto.SlabsJson))
            warnings.Add("No rates or slabs configured for India template.");

        return new GlobalPayrollStatutoryRuleValidationDto(errors.Count == 0, errors, warnings, Disclaimer);
    }

    public GlobalPayrollStatutoryRuleSimulationDto Simulate(SimulateStatutoryRuleDto dto)
    {
        var gross = Math.Max(0, dto.GrossWage);
        var key = GlobalPayrollStatutoryAdapterMath.RuleKey(dto);

        if (key.Contains("PF", StringComparison.OrdinalIgnoreCase))
        {
            // Align with Formula Builder PF_EE_IN:
            // Eligible = Min(Basic, Gross, WageCeiling); EE/ER rates from Statutory Rules.
            // Employer amount is calculated separately and must never reduce employee net pay.
            var ceiling = dto.WageCeiling ?? DefaultPfCeiling;
            var wageBase = GlobalPayrollIndiaPfFormula.EligiblePfWage(gross, dto.BasicWage, ceiling);
            var eeRate = dto.EmployeeRate ?? 12m;
            var erRate = dto.EmployerRate ?? 12m;
            if (eeRate < 0m || eeRate > 100m)
                eeRate = 12m;
            if (erRate < 0m || erRate > 100m)
                erRate = 12m;
            var employee = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, eeRate);
            var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, erRate);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, wageBase, employee, employer, Disclaimer,
                [
                    "PF: EE = Min(Basic, Gross, WageCeiling) × EmployeeRate / 100 (rates from Statutory Rules).",
                    "Employer PF is a separate contribution and does not reduce employee net pay.",
                ]);
        }

        if (key.Contains("ESI", StringComparison.OrdinalIgnoreCase))
        {
            var esiConfig = GlobalPayrollIndiaEsiFormula.ParseConfiguration(
                dto.WageCeiling,
                dto.EmployeeRate,
                dto.EmployerRate,
                dto.RatesJson);

            var compAmounts = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            if (dto.BasicWage is not null) compAmounts["BASIC"] = dto.BasicWage.Value;
            if (dto.HraAmount is not null) compAmounts["HRA"] = dto.HraAmount.Value;
            if (dto.SpecialAllowanceAmount is not null) compAmounts["SPECIAL"] = dto.SpecialAllowanceAmount.Value;

            var payrollMonth = dto.PayrollPeriodStart?.Month ?? DateTime.UtcNow.Month;
            var esiResult = GlobalPayrollIndiaEsiFormula.Calculate(
                esiConfig,
                new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                    ComponentAmounts: compAmounts,
                    GrossSalaryFallback: gross > 0m ? gross : null,
                    PayrollMonth: payrollMonth,
                    CoveredInCurrentContributionPeriod: esiConfig.ContinueContributionPeriod));

            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode,
                AdapterLabel,
                gross > 0m ? gross : esiResult.TotalGrossSalary,
                esiResult.EsiWageBase,
                esiResult.EmployeeEsi,
                esiResult.EmployerEsi,
                Disclaimer,
                [
                    esiResult.EligibilityReason,
                    $"Employee ESI: {esiResult.EmployeeFormulaPreview}",
                    $"Employer ESI: {esiResult.EmployerFormulaPreview}",
                    "Employer ESI is a separate statutory cost and does not reduce employee net pay.",
                ]) with
            {
                EsiBreakdown = GlobalPayrollIndiaEsiFormula.ToSimulationBreakdown(esiResult),
            };
        }

        if (key.Contains("PT", StringComparison.OrdinalIgnoreCase))
        {
            var slabs = GlobalPayrollIndiaPtHalfYearly.ParseSlabs(dto.SlabsJson, dto.RatesJson);
            var monthlyWage = dto.BasicWage is not null || dto.HraAmount is not null || dto.SpecialAllowanceAmount is not null
                ? GlobalPayrollIndiaPtHalfYearly.MonthlyPtWage(
                    dto.BasicWage ?? 0m,
                    dto.HraAmount ?? 0m,
                    dto.SpecialAllowanceAmount ?? 0m)
                : gross;
            var payrollDate = dto.PayrollPeriodStart
                ?? new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
            GlobalPayrollIndiaPtHalfYearly.PtPeriodState? prior = null;
            if (dto.PtPriorCumulativeWage is not null || dto.PtPriorDeducted is not null)
            {
                prior = new GlobalPayrollIndiaPtHalfYearly.PtPeriodState(
                    dto.PtAssessmentPeriodKey ?? "",
                    dto.PtPriorCumulativeWage ?? 0m,
                    dto.PtPriorDeducted ?? 0m,
                    dto.PtPriorLiability ?? 0m,
                    dto.PtPriorLiability ?? 0m,
                    dto.PtProcessedMonths ?? Array.Empty<string>());
            }

            var ptResult = GlobalPayrollIndiaPtHalfYearly.Calculate(
                payrollDate,
                monthlyWage,
                prior,
                slabs,
                fallbackFixed: dto.ContributionCeiling ?? DefaultPt,
                ratesJson: dto.RatesJson ?? GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson());

            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, ptResult.MonthlyPtWage, ptResult.MonthlyDeduction, 0m, Disclaimer,
                [
                    $"PT: period={ptResult.AssessmentPeriodKey} action={ptResult.MonthAction}",
                    $"Monthly PT wage={ptResult.MonthlyPtWage}; accumulated={ptResult.HalfYearlyAccumulatedWage}",
                    $"Selected slab/liability={ptResult.HalfYearlyLiability}; installment base={ptResult.MonthlyInstallmentBase}",
                    $"Deduction={ptResult.MonthlyDeduction}; remaining={ptResult.RemainingLiabilityAfter}",
                    ptResult.Notes ?? $"PT month action: {ptResult.MonthAction}",
                ]);
        }

        if (GlobalPayrollIndiaTdsFormula.IsTdsRule(dto.RuleCode, null)
            || key.Contains("TDS", StringComparison.OrdinalIgnoreCase))
        {
            var tdsConfig = GlobalPayrollIndiaTdsFormula.ParseConfiguration(dto.SlabsJson, dto.RatesJson);
            var monthlyGross = gross > 0m
                ? gross
                : Math.Max(0m, (dto.BasicWage ?? 0m) + (dto.HraAmount ?? 0m) + (dto.SpecialAllowanceAmount ?? 0m));
            var tdsInput = new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: monthlyGross,
                AnnualGrossOverride: dto.TdsAnnualGrossOverride,
                Regime: dto.TdsRegime,
                AgeProfile: dto.TdsAgeProfile,
                ExemptionsAndDeductions: dto.TdsExemptionsDeductions ?? 0m,
                PreviousEmployerIncome: dto.TdsPreviousEmployerIncome ?? 0m,
                PreviousTds: dto.TdsPreviousTds ?? 0m,
                TdsAlreadyDeducted: dto.TdsAlreadyDeducted ?? 0m,
                RemainingMonths: dto.TdsRemainingMonths ?? 12,
                PayrollPeriodStart: dto.PayrollPeriodStart);
            var tdsResult = GlobalPayrollIndiaTdsFormula.Calculate(tdsConfig, tdsInput);
            var tdsComparison = GlobalPayrollIndiaTdsFormula.CompareRegimes(tdsConfig, tdsInput);

            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode,
                AdapterLabel,
                monthlyGross,
                tdsResult.TaxableAnnualIncome,
                tdsResult.MonthlyTds,
                0m,
                Disclaimer,
                tdsResult.Notes) with
            {
                TdsBreakdown = GlobalPayrollIndiaTdsFormula.ToSimulationBreakdown(tdsResult, tdsComparison),
            };
        }

        var wageBaseGeneric = GlobalPayrollStatutoryAdapterMath.WageBase(gross, dto.WageCeiling);
        var empRate = (dto.EmployeeRate ?? 0) / 100m;
        var erRateGeneric = (dto.EmployerRate ?? 0) / 100m;
        var employeeGeneric = GlobalPayrollStatutoryAdapterMath.Round2(wageBaseGeneric * empRate);
        var employerGeneric = GlobalPayrollStatutoryAdapterMath.Round2(wageBaseGeneric * erRateGeneric);
        if (dto.ContributionCeiling is > 0)
        {
            var cap = dto.ContributionCeiling.Value;
            var total = employeeGeneric + employerGeneric;
            if (total > cap && total > 0)
            {
                employeeGeneric = GlobalPayrollStatutoryAdapterMath.Round2(employeeGeneric * cap / total);
                employerGeneric = GlobalPayrollStatutoryAdapterMath.Round2(cap - employeeGeneric);
            }
        }

        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, wageBaseGeneric, employeeGeneric, employerGeneric, Disclaimer,
            ["IN template uses configured employee/employer rates against wage ceiling (if set)."]);
    }
}