#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeLeaveEncashmentFormulaTests
{
    [Fact]
    public void BasicCalculation_6000Basic_Divisor30_18Days_ReturnsExact3600()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 6_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 18m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(3_600m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(
            inputs, eval.Value.Value.AsDecimal(), precision: 2, rounding: "HalfUp");

        Assert.Equal("Termination", breakdown.EncashmentScenario);
        Assert.Equal("Basic Salary", breakdown.WageBasis);
        Assert.Equal(200m, breakdown.DailyBasicWage);
        Assert.Equal(18m, breakdown.FinalEligibleDays);
        Assert.Equal(3_600m, breakdown.CalculatedPayout);
        Assert.Equal(3_600m, breakdown.FinalPayout);
        Assert.False(breakdown.DaysCapApplied);
        Assert.False(breakdown.PayoutCapApplied);
    }

    [Fact]
    public void ZeroLeaveDays_ReturnsZeroPayout()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 6_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 0m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(0m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, 0m);
        Assert.Equal(0m, breakdown.FinalPayout);
        Assert.Equal(0m, breakdown.FinalEligibleDays);
    }

    [Fact]
    public void DifferentBasicSalary_9000Basic_Divisor30_10Days_Returns3000()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 9_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 10m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(3_000m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void ConfigurableDivisor_Divisor26_UsesConfiguredDivisor()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 6_500m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 26m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 10m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(2_500m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, 2_500m);
        Assert.Equal(26m, breakdown.Divisor);
        Assert.Equal(250m, breakdown.DailyBasicWage);
        Assert.Equal(2_500m, breakdown.FinalPayout);
    }

    [Fact]
    public void MaximumEncashableDays_EnabledVsDisabled_CapsEligibleDays()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 6_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 25m,
            [GlobalPayrollUaeLeaveEncashmentFormula.MaxEncashableDaysVar] = 15m,
        };

        var evalCapped = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(maxDaysEnabled: true),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(evalCapped.Success);
        Assert.Equal(3_000m, evalCapped.Value!.Value.AsDecimal()); // 200 × 15

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, evalCapped.Value.Value.AsDecimal());
        Assert.True(breakdown.MaxEncashableDaysEnabled);
        Assert.True(breakdown.DaysCapApplied);
        Assert.Equal(15m, breakdown.FinalEligibleDays);
        Assert.Equal(3_000m, breakdown.FinalPayout);
    }

    [Fact]
    public void MaximumPayoutCap_Enabled_CapsCalculatedPayout()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 12_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 20m, // 400 × 20 = 8,000
            [GlobalPayrollUaeLeaveEncashmentFormula.MaxPayoutAmountVar] = 5_000m,
        };

        var evalCapped = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst(maxPayoutEnabled: true),
            inputs,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(evalCapped.Success);
        Assert.Equal(5_000m, evalCapped.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, evalCapped.Value.Value.AsDecimal());
        Assert.True(breakdown.MaxPayoutEnabled);
        Assert.True(breakdown.PayoutCapApplied);
        Assert.Equal(8_000m, breakdown.CalculatedPayout);
        Assert.Equal(5_000m, breakdown.FinalPayout);
    }

    [Fact]
    public void DecimalRounding_RespectsPrecisionAndRoundingMode()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 5_000m, // 5000 / 30 = 166.6666...
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 7m, // 1166.6666...
        };

        var halfUp = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, null, precision: 2, rounding: "HalfUp");
        var floor = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, null, precision: 2, rounding: "Floor");
        var ceil = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, null, precision: 2, rounding: "Ceil");

        Assert.Equal(1_166.67m, halfUp.FinalPayout);
        Assert.Equal(1_166.66m, floor.FinalPayout);
        Assert.Equal(1_166.67m, ceil.FinalPayout);
    }

    [Fact]
    public void DuplicateEncashmentGuard_BlocksDuplicatePayout()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = 6_000m,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = 30m,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = 18m,
            [GlobalPayrollUaeLeaveEncashmentFormula.DuplicateFlagVar] = 1m,
        };

        var breakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(inputs, 3_600m);
        Assert.True(breakdown.DuplicateBlocked);
        Assert.Equal(0m, breakdown.FinalPayout);
    }

    [Theory]
    [InlineData(-5000, 30, 10, 0, 0, "Basic Salary")]
    [InlineData(6000, 30, -2, 0, 0, "Leave Days")]
    [InlineData(6000, 0, 10, 0, 0, "Divisor")]
    [InlineData(6000, -30, 10, 0, 0, "Divisor")]
    [InlineData(6000, 30, 10, -5, 0, "Maximum Encashable Days")]
    [InlineData(6000, 30, 10, 0, -100, "Maximum Payout")]
    public void Validation_RejectsNegativeOrZeroInvalidInputs(
        decimal basic,
        decimal divisor,
        decimal days,
        decimal maxDays,
        decimal maxPayout,
        string expectedFragment)
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [GlobalPayrollUaeLeaveEncashmentFormula.BasicSalaryVar] = basic,
            [GlobalPayrollUaeLeaveEncashmentFormula.WageDivisorVar] = divisor,
            [GlobalPayrollUaeLeaveEncashmentFormula.EligibleLeaveDaysVar] = days,
            [GlobalPayrollUaeLeaveEncashmentFormula.MaxEncashableDaysVar] = maxDays,
            [GlobalPayrollUaeLeaveEncashmentFormula.MaxPayoutAmountVar] = maxPayout,
        };

        var err = GlobalPayrollUaeLeaveEncashmentFormula.ValidateInputs(inputs);
        Assert.NotNull(err);
        Assert.Contains(expectedFragment, err!, StringComparison.OrdinalIgnoreCase);
    }
}
