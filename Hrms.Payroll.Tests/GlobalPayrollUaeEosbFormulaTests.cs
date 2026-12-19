using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeEosbFormulaTests
{
    [Fact]
    public void StandardEosbFormula_SixYearsFourMonths_CalculatesProratedFirstAndSubsequentPeriods()
    {
        var cfg = GlobalPayrollUaeEosbFormula.ParseConfiguration(
            """{"scheme":"STANDARD_GRATUITY","firstFiveYearsDaysPerYear":21,"additionalYearsDaysPerYear":30,"dayDivisor":30,"maxCapMonths":24,"proratePartialYear":true,"excludeUnpaidAbsence":true}""");

        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.ServiceYears"] = 6m,
            ["Employee.ServiceMonths"] = 4m,
        };

        GlobalPayrollUaeEosbFormula.SeedConfigContext(inputs, cfg);
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);
        var ast = GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst();
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, precision: 2, rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.NotNull(eval.Value);

        var breakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(
            inputs, cfg, eligibleYears, eval.Value!.Value.AsDecimal());

        Assert.Equal(5m, breakdown.FirstPeriodYears);
        Assert.Equal(140_000.00m, breakdown.FirstPeriodAmount);
        Assert.Equal(1.3333m, breakdown.SubsequentPeriodYears);
        Assert.Equal(53_333.33m, breakdown.SubsequentPeriodAmount);
        Assert.Equal(193_333.33m, breakdown.FinalGratuityAmount);
        Assert.Equal(eval.Value!.Value.AsDecimal(), breakdown.FinalGratuityAmount);
        Assert.False(breakdown.CapApplied);
        Assert.True(breakdown.IsEmployerLiability);
        Assert.False(breakdown.ReducesNetPay);
    }

    [Fact]
    public void StandardEosbFormula_UnderOneYear_ReturnsZero()
    {
        var cfg = GlobalPayrollUaeEosbFormula.ParseConfiguration(null);
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.ServiceYears"] = 0m,
            ["Employee.ServiceMonths"] = 10m,
        };
        GlobalPayrollUaeEosbFormula.SeedConfigContext(inputs, cfg);
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst(), inputs, 2, "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(0m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(inputs, cfg, eligibleYears, 0m);
        Assert.Equal(0m, breakdown.FinalGratuityAmount);
        Assert.Equal(0m, breakdown.FirstPeriodAmount);
    }

    [Fact]
    public void StandardEosbFormula_ProrateDisabled_UsesCompletedYearsOnly()
    {
        var cfg = GlobalPayrollUaeEosbFormula.ParseConfiguration(
            """{"proratePartialYear":false,"firstFiveYearsDaysPerYear":21,"additionalYearsDaysPerYear":30,"dayDivisor":30,"maxCapMonths":24}""");
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.ServiceYears"] = 6m,
            ["Employee.ServiceMonths"] = 4m,
        };
        GlobalPayrollUaeEosbFormula.SeedConfigContext(inputs, cfg);
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);

        Assert.Equal(6m, eligibleYears);

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst(), inputs, 2, "HalfUp");
        Assert.True(eval.Success);
        // 5 yrs * 28,000 + 1 yr * 40,000 = 180,000
        Assert.Equal(180_000.00m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void StandardEosbFormula_Exceeding24MonthCap_AppliesMaximumCap()
    {
        var cfg = GlobalPayrollUaeEosbFormula.ParseConfiguration(null);
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 10_000m,
            ["Employee.ServiceYears"] = 30m,
            ["Employee.ServiceMonths"] = 0m,
        };
        GlobalPayrollUaeEosbFormula.SeedConfigContext(inputs, cfg);
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst(), inputs, 2, "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(240_000.00m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(
            inputs, cfg, eligibleYears, eval.Value!.Value.AsDecimal());
        Assert.True(breakdown.CapApplied);
        Assert.Equal(240_000.00m, breakdown.MaxCapAmount);
        Assert.Equal(240_000.00m, breakdown.FinalGratuityAmount);
    }

    [Fact]
    public void UaeFormulaCatalog_SupportsAllConfigEosbVariables()
    {
        var vars = GlobalPayrollFormulaVariableCatalog.GetVariables("AE");
        var codes = vars.Select(v => v.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("Employee.EligibleServiceYears", codes);
        Assert.Contains("Employee.ServiceYears", codes);
        Assert.Contains("Employee.ServiceMonths", codes);
        Assert.Contains("Config.EOSB.MinEligibleServiceYears", codes);
        Assert.Contains("Config.EOSB.ServiceThresholdYears", codes);
        Assert.Contains("Config.EOSB.FirstPeriodDaysPerYear", codes);
        Assert.Contains("Config.EOSB.SubsequentPeriodDaysPerYear", codes);
        Assert.Contains("Config.EOSB.DayDivisor", codes);
        Assert.Contains("Config.EOSB.MaxCapMonths", codes);
        Assert.Contains("Config.EOSB.MaxCapAmount", codes);
        Assert.Contains("Config.EOSB.ProratePartialYear", codes);
        Assert.Contains("Input.EosbEligibleFlag", codes);
        Assert.Contains("Input.EosbDuplicateFlag", codes);
    }

    [Fact]
    public void MultiTier_ThreeConfiguredTiers_ComputesEachTierSeparately()
    {
        var tiers = new List<GlobalPayrollUaeEosbFormula.EosbServiceTier>
        {
            new(0m, 3m, 15m, "Years 0–3"),
            new(3m, 5m, 21m, "Years 3–5"),
            new(5m, null, 30m, "Above 5 Years"),
        };
        var cfg = new GlobalPayrollUaeEosbFormula.EosbConfiguration(ServiceTiers: tiers);
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 9_000m, // Daily = 300
            ["Employee.ServiceYears"] = 7m,
            ["Employee.ServiceMonths"] = 0m,
        };
        // Tier 1: 3 * 15 * 300 = 13,500
        // Tier 2: 2 * 21 * 300 = 12,600
        // Tier 3: 2 * 30 * 300 = 18,000
        // Total = 44,100
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);
        var breakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(inputs, cfg, eligibleYears, null);

        Assert.True(breakdown.IsEligible);
        Assert.Equal(3, breakdown.TierBreakdowns!.Count);
        Assert.Equal(13_500m, breakdown.TierBreakdowns[0].TierAmount);
        Assert.Equal(12_600m, breakdown.TierBreakdowns[1].TierAmount);
        Assert.Equal(18_000m, breakdown.TierBreakdowns[2].TierAmount);
        Assert.Equal(44_100m, breakdown.FinalGratuityAmount);
        Assert.True(breakdown.IsEmployerLiability);
        Assert.False(breakdown.ReducesNetPay);
    }

    [Fact]
    public void ExactMinimumService_OneYear_IsEligible()
    {
        var cfg = new GlobalPayrollUaeEosbFormula.EosbConfiguration();
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 6_000m, // Daily = 200
            ["Employee.ServiceYears"] = 1m,
            ["Employee.ServiceMonths"] = 0m,
        };
        var eligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(inputs, cfg);
        var breakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(inputs, cfg, eligibleYears, null);
        Assert.True(breakdown.IsEligible);
        Assert.Equal(4_200m, breakdown.FinalGratuityAmount);
    }

    [Fact]
    public void IneligibleEmployeeOrDuplicate_ReturnsZeroWithReason()
    {
        var cfg = new GlobalPayrollUaeEosbFormula.EosbConfiguration();
        var ineligInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 10_000m,
            ["Employee.ServiceYears"] = 5m,
            ["Input.EosbEligibleFlag"] = 0m,
        };
        var b1 = GlobalPayrollUaeEosbFormula.ComputeBreakdown(ineligInputs, cfg, 5m, null);
        Assert.False(b1.IsEligible);
        Assert.Equal(0m, b1.FinalGratuityAmount);

        var dupInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 10_000m,
            ["Employee.ServiceYears"] = 5m,
            ["Input.EosbDuplicateFlag"] = 1m,
        };
        var b2 = GlobalPayrollUaeEosbFormula.ComputeBreakdown(dupInputs, cfg, 5m, null);
        Assert.True(b2.DuplicateBlocked);
        Assert.Equal(0m, b2.FinalGratuityAmount);
    }
}
