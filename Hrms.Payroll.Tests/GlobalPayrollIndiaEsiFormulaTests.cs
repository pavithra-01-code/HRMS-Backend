#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollIndiaEsiFormulaTests
{
    [Fact]
    public void ScenarioA_EligibleEmployee_20kWageBase_CalculatesExactEmployeeAndEmployerEsi()
    {
        var cfg = GlobalPayrollIndiaEsiFormula.DefaultConfiguration();
        var result = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 10_000m,
                    ["HRA"] = 5_000m,
                    ["SPECIAL"] = 5_000m,
                },
                PayrollMonth: 5));

        Assert.True(result.IsEligible);
        Assert.Equal("Eligible", result.EligibilityStatus);
        Assert.Equal("Apr–Sep", result.ContributionPeriod);
        Assert.Equal(20_000m, result.EsiWageBase);
        Assert.Equal(150m, result.EmployeeEsi);
        Assert.Equal(650m, result.EmployerEsi);
        Assert.Equal(800m, result.TotalEsiContribution);
    }

    [Fact]
    public void ScenarioB_AtEligibilityThreshold_21kWageBase_IsEligible()
    {
        var cfg = GlobalPayrollIndiaEsiFormula.DefaultConfiguration();
        var result = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 10_500m,
                    ["HRA"] = 5_250m,
                    ["SPECIAL"] = 5_250m,
                },
                PayrollMonth: 4));

        Assert.True(result.IsEligible);
        Assert.Equal("Eligible", result.EligibilityStatus);
        Assert.Equal(21_000m, result.EsiWageBase);
        Assert.Equal(157.50m, result.EmployeeEsi);
        Assert.Equal(682.50m, result.EmployerEsi);
        Assert.Equal(840m, result.TotalEsiContribution);
    }

    [Fact]
    public void ScenarioC_AboveThreshold_WithoutContinuation_NotEligibleAndZeroContributions()
    {
        var cfg = GlobalPayrollIndiaEsiFormula.DefaultConfiguration();
        var result = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 12_500m,
                    ["HRA"] = 6_250m,
                    ["SPECIAL"] = 6_250m,
                },
                PayrollMonth: 10,
                CoveredInCurrentContributionPeriod: false));

        Assert.False(result.IsEligible);
        Assert.Equal("Not Eligible", result.EligibilityStatus);
        Assert.Equal("Oct–Mar", result.ContributionPeriod);
        Assert.Equal(25_000m, result.EsiWageBase);
        Assert.Equal(0m, result.EmployeeEsi);
        Assert.Equal(0m, result.EmployerEsi);
        Assert.Equal(0m, result.TotalEsiContribution);
    }

    [Fact]
    public void ScenarioD_ConfigurableWageBaseComponentMapping_IncludesSelectedAndExcludesUnselected()
    {
        var ratesJson = """
        {
          "wageComponents": ["BASIC", "HRA", "OTHER_EARN"],
          "continueContributionPeriod": true,
          "rounding": "HalfUp",
          "precision": 2
        }
        """;
        var cfg = GlobalPayrollIndiaEsiFormula.ParseConfiguration(21_000m, 0.75m, 3.25m, ratesJson);
        var result = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 10_000m,
                    ["HRA"] = 5_000m,
                    ["SPECIAL"] = 4_000m,    // excluded from mapping
                    ["OTHER_EARN"] = 3_000m, // included in mapping
                    ["BONUS"] = 5_000m,      // excluded from mapping
                },
                PayrollMonth: 6));

        // ESI Wage Base = 10,000 + 5,000 + 3,000 = 18,000 (SPECIAL & BONUS excluded)
        Assert.Equal(18_000m, result.EsiWageBase);
        Assert.Equal(27_000m, result.TotalGrossSalary);
        Assert.True(result.IsEligible);
        Assert.Equal(135m, result.EmployeeEsi);
        Assert.Equal(585m, result.EmployerEsi);

        var specialLine = Assert.Single(result.ComponentBreakdown, c => c.ComponentCode == "SPECIAL");
        Assert.False(specialLine.IncludedInEsi);
        var otherLine = Assert.Single(result.ComponentBreakdown, c => c.ComponentCode == "OTHER_EARN");
        Assert.True(otherLine.IncludedInEsi);
    }

    [Fact]
    public void ScenarioE_ContributionPeriodContinuation_CoversMidPeriodRaiseAndStopsAtNextBoundary()
    {
        var cfg = GlobalPayrollIndiaEsiFormula.DefaultConfiguration();

        // Mid-period raise in July (within Apr–Sep): covered at period start -> Continuing Coverage
        var midPeriod = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 12_500m,
                    ["HRA"] = 6_250m,
                    ["SPECIAL"] = 6_250m,
                },
                PayrollMonth: 7,
                CoveredInCurrentContributionPeriod: true));

        Assert.True(midPeriod.IsEligible);
        Assert.Equal("Continuing Coverage", midPeriod.EligibilityStatus);
        Assert.Equal("Apr–Sep", midPeriod.ContributionPeriod);
        Assert.Equal(187.50m, midPeriod.EmployeeEsi);
        Assert.Equal(812.50m, midPeriod.EmployerEsi);

        // New contribution period boundary in October (Oct–Mar): fresh eligibility determination -> Not Eligible
        var newPeriod = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 12_500m,
                    ["HRA"] = 6_250m,
                    ["SPECIAL"] = 6_250m,
                },
                PayrollMonth: 10,
                CoveredInCurrentContributionPeriod: false));

        Assert.False(newPeriod.IsEligible);
        Assert.Equal("Not Eligible", newPeriod.EligibilityStatus);
        Assert.Equal("Oct–Mar", newPeriod.ContributionPeriod);
        Assert.Equal(0m, newPeriod.EmployeeEsi);
        Assert.Equal(0m, newPeriod.EmployerEsi);
    }

    [Theory]
    [InlineData("Permanent")]
    [InlineData("Contract")]
    [InlineData("Probation")]
    [InlineData("Fixed-Term")]
    [InlineData("Part-Time")]
    [InlineData("Intern")]
    public void ScenarioF_EmployeeCategories_NoneAutoExemptByCategoryName(string category)
    {
        var cfg = GlobalPayrollIndiaEsiFormula.DefaultConfiguration();
        var result = GlobalPayrollIndiaEsiFormula.Calculate(
            cfg,
            new GlobalPayrollIndiaEsiFormula.EsiCalculationInput(
                ComponentAmounts: new Dictionary<string, decimal>
                {
                    ["BASIC"] = 10_000m,
                    ["HRA"] = 5_000m,
                    ["SPECIAL"] = 5_000m,
                },
                PayrollMonth: 5,
                EmployeeCategory: category));

        Assert.True(result.IsEligible);
        Assert.Equal(150m, result.EmployeeEsi);
        Assert.Equal(650m, result.EmployerEsi);
        Assert.Contains(category, result.EligibilityReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ScenarioG_AdapterSimulate_AndSandboxedAstEvaluation_KeepEmployeeAndEmployerSeparate()
    {
        var adapter = new IndiaStatutoryAdapter();
        var sim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "IN",
            RuleCode = "ESI-IN",
            GrossWage = 20_000m,
            BasicWage = 10_000m,
            HraAmount = 5_000m,
            SpecialAllowanceAmount = 5_000m,
            WageCeiling = 21_000m,
            EmployeeRate = 0.75m,
            EmployerRate = 3.25m,
            RatesJson = """{"wageComponents":["BASIC","HRA","SPECIAL"],"continueContributionPeriod":false}""",
        });

        Assert.Equal(150m, sim.EmployeeContribution);
        Assert.Equal(650m, sim.EmployerContribution);
        Assert.Equal(800m, sim.TotalContribution);
        Assert.NotNull(sim.EsiBreakdown);
        Assert.Equal("Eligible", sim.EsiBreakdown!.EligibilityStatus);
        Assert.Equal(3, sim.EsiBreakdown.ComponentBreakdown.Count);

        // Sandboxed AST evaluates employee deduction only (never includes employer share)
        var ctx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 10_000m,
            ["Component.HRA"] = 5_000m,
            ["Component.SPECIAL"] = 5_000m,
            [GlobalPayrollIndiaEsiFormula.WageCeilingVar] = 21_000m,
            [GlobalPayrollIndiaEsiFormula.EmployeeRateVar] = 0.75m,
            [GlobalPayrollIndiaEsiFormula.EmployerRateVar] = 3.25m,
            [GlobalPayrollIndiaEsiFormula.ContinueCoverageVar] = 0m,
        };
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollIndiaEsiFormula.BuildEmployeeEsiAst(["BASIC", "HRA", "SPECIAL"]),
            ctx,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(150m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Validation_DetectsInvalidThresholdRatesDuplicatesAndDates()
    {
        var badCfg = new GlobalPayrollIndiaEsiFormula.EsiConfiguration(
            WageThreshold: 0m,
            EmployeeRatePercent: -1m,
            EmployerRatePercent: 120m,
            WageComponents: ["BASIC", "basic"],
            ContinueContributionPeriod: true,
            ContributionPeriod1: "Apr–Sep",
            ContributionPeriod2: "Oct–Mar",
            RoundingMethod: "HalfUp",
            Precision: 2);

        var errors = GlobalPayrollIndiaEsiFormula.ValidateConfiguration(
            badCfg,
            new DateOnly(2026, 4, 1),
            new DateOnly(2025, 3, 31));

        Assert.Contains(errors, e => e.Contains("Threshold", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("Employee ESI rate", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("Employer ESI rate", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("Duplicate", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("EffectiveTo", StringComparison.OrdinalIgnoreCase));
    }
}
