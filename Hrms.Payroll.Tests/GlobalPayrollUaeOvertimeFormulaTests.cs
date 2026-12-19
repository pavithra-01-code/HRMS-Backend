#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeOvertimeFormulaTests
{
    private static (decimal Value, Hrms.Models.Payroll.GlobalPayrollHub.GlobalPayrollUaeOvertimeSimulationBreakdownDto Breakdown) EvaluateOvertime(
        Dictionary<string, decimal> inputs,
        int precision = 2,
        string rounding = "HalfUp",
        decimal? normalMaxHours = null,
        decimal? nightMaxHours = null)
    {
        var err = GlobalPayrollUaeOvertimeFormula.ValidateInputs(inputs);
        Assert.Null(err);
        GlobalPayrollUaeOvertimeFormula.SeedSafeDefaults(inputs);
        var ast = GlobalPayrollUaeOvertimeFormula.BuildOvertimeAst(
            normalMaxHours: normalMaxHours,
            nightMaxHours: nightMaxHours);
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, precision, rounding);
        Assert.True(eval.Success, eval.Error ?? "Evaluation failed");
        var val = eval.Value!.Value.AsDecimal();
        var breakdown = GlobalPayrollUaeOvertimeFormula.ComputeBreakdown(inputs, val, precision, rounding);
        return (val, breakdown);
    }

    [Fact]
    public void NormalOt_Basic6000_Divisor30_Hours8_4Hrs_25Pct_Returns125()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Config.NormalOtMultiplier"] = 1.25m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(25m, b.HourlyBasicWage);
        Assert.Equal(125m, b.NormalOtAmount);
        Assert.Equal(125m, val);
        Assert.True(b.NormalOtEligible);
        Assert.Equal(25m, b.NormalOtPremiumPct);
    }

    [Fact]
    public void NightOt_EligibleNonShiftWorker_Basic6000_3Hrs_50Pct_Returns112Point50()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NightOvertimeHours"] = 3m,
            ["Config.NightOtMultiplier"] = 1.50m,
            ["Input.IsShiftWorker"] = 0m,
            ["Config.NightOtExcludeShiftWorkers"] = 1m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(112.50m, b.NightOtAmount);
        Assert.Equal(112.50m, val);
        Assert.True(b.NightOtEligible);
        Assert.False(b.IsShiftWorker);
    }

    [Fact]
    public void NightOt_ShiftWorkerExcluded_ReturnsZeroWithExplicitReason()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NightOvertimeHours"] = 3m,
            ["Config.NightOtMultiplier"] = 1.50m,
            ["Input.IsShiftWorker"] = 1m,
            ["Config.NightOtExcludeShiftWorkers"] = 1m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.Equal(0m, b.NightOtAmount);
        Assert.False(b.NightOtEligible);
        Assert.True(b.IsShiftWorker);
        Assert.Contains("Shift workers", b.NightOtReason);
    }

    [Fact]
    public void WeeklyRestDay_PaidCompensation_Basic6000_1Day_50Pct_Returns300()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Input.RestDaysWorked"] = 1m,
            ["Config.RestDayCompensationPaid"] = 1m,
            ["Config.RestDayOtMultiplier"] = 1.50m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(200m, b.DailyBasicWage);
        Assert.Equal(300m, b.RestDayAmount);
        Assert.Equal(300m, val);
        Assert.True(b.RestDayEligible);
        Assert.Equal("Paid", b.RestDayCompensationMethod);
    }

    [Fact]
    public void WeeklyRestDay_SubstituteRestDayGranted_SuppressesCashPayout()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Input.RestDaysWorked"] = 1m,
            ["Input.SubstituteRestDays"] = 1m,
            ["Config.RestDayCompensationPaid"] = 1m,
            ["Config.RestDayOtMultiplier"] = 1.50m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.Equal(0m, b.RestDayAmount);
        Assert.False(b.RestDayEligible);
        Assert.Contains("Substitute Rest Day", b.RestDayReason);
    }

    [Fact]
    public void WeeklyRestDay_CompensationMethodSubstitute_ReturnsZero()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Input.RestDaysWorked"] = 1m,
            ["Config.RestDayCompensationPaid"] = 0m,
            ["Config.RestDayOtMultiplier"] = 1.50m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.Equal("SubstituteRestDay", b.RestDayCompensationMethod);
        Assert.False(b.RestDayEligible);
    }

    [Fact]
    public void CombinedNormalNightAndRestDay_Basic6000_Returns537Point50()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Config.NormalOtMultiplier"] = 1.25m,
            ["Input.NightOvertimeHours"] = 3m,
            ["Config.NightOtMultiplier"] = 1.50m,
            ["Input.IsShiftWorker"] = 0m,
            ["Config.NightOtExcludeShiftWorkers"] = 1m,
            ["Input.RestDaysWorked"] = 1m,
            ["Config.RestDayCompensationPaid"] = 1m,
            ["Config.RestDayOtMultiplier"] = 1.50m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(125m, b.NormalOtAmount);
        Assert.Equal(112.50m, b.NightOtAmount);
        Assert.Equal(300m, b.RestDayAmount);
        Assert.Equal(537.50m, val);
        Assert.Equal(537.50m, b.TotalOvertimeEarnings);
    }

    [Fact]
    public void CustomDivisorAndWorkingHours_CalculatesDynamically()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 7800m,
            ["Config.OvertimeDailyDivisor"] = 26m,
            ["Config.NormalHoursPerDay"] = 10m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Config.NormalOtMultiplier"] = 1.25m,
        };
        // Daily = 7800 / 26 = 300; Hourly = 300 / 10 = 30; Normal OT = 30 * 4 * 1.25 = 150
        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(300m, b.DailyBasicWage);
        Assert.Equal(30m, b.HourlyBasicWage);
        Assert.Equal(150m, val);
    }

    [Fact]
    public void MaxHoursCap_LimitsNormalOvertimeHours()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NormalOvertimeHours"] = 10m,
            ["Config.NormalOtMaxHours"] = 4m,
            ["Config.NormalOtMultiplier"] = 1.25m,
        };

        var (val, b) = EvaluateOvertime(inputs, normalMaxHours: 4m);
        Assert.Equal(4m, b.NormalOtAppliedHours);
        Assert.Equal(125m, val);
    }

    [Fact]
    public void ZeroHours_ReturnsZero()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Input.NormalOvertimeHours"] = 0m,
            ["Input.NightOvertimeHours"] = 0m,
            ["Input.RestDaysWorked"] = 0m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.Equal(0m, b.TotalOvertimeEarnings);
    }

    [Fact]
    public void UnapprovedOvertime_BlocksPayout()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Input.OvertimeApprovedFlag"] = 0m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.False(b.Approved);
        Assert.False(b.NormalOtEligible);
    }

    [Fact]
    public void DuplicateApprovedRecord_BlocksPayout()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Input.OvertimeDuplicateFlag"] = 1m,
        };

        var (val, b) = EvaluateOvertime(inputs);
        Assert.Equal(0m, val);
        Assert.True(b.DuplicateBlocked);
    }

    [Theory]
    [InlineData("HalfUp", 104.17)]
    [InlineData("Floor", 104.16)]
    [InlineData("Ceil", 104.17)]
    public void RoundingModes_ApplyConfiguredPrecision(string mode, decimal expected)
    {
        // 5000 / 30 / 8 = 20.833333... * 4 * 1.25 = 104.166666...
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 5000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NormalOvertimeHours"] = 4m,
            ["Config.NormalOtMultiplier"] = 1.25m,
        };

        var (val, _) = EvaluateOvertime(inputs, precision: 2, rounding: mode);
        Assert.Equal(expected, val);
    }

    [Theory]
    [InlineData("Salary.Basic", -100)]
    [InlineData("Config.OvertimeDailyDivisor", 0)]
    [InlineData("Config.OvertimeDailyDivisor", -30)]
    [InlineData("Config.NormalHoursPerDay", 0)]
    [InlineData("Input.NormalOvertimeHours", -2)]
    [InlineData("Input.NightOvertimeHours", -1)]
    [InlineData("Input.RestDaysWorked", -1)]
    [InlineData("Config.NormalOtMultiplier", 0.5)]
    [InlineData("Config.RestDayCompensationPaid", 2)]
    public void Validation_RejectsInvalidInputs(string key, decimal invalidValue)
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 6000m,
            ["Config.OvertimeDailyDivisor"] = 30m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Input.NormalOvertimeHours"] = 4m,
            [key] = invalidValue,
        };

        var err = GlobalPayrollUaeOvertimeFormula.ValidateInputs(inputs);
        Assert.False(string.IsNullOrWhiteSpace(err));
    }
}
