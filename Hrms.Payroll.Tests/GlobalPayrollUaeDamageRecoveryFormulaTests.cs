using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeDamageRecoveryFormulaTests
{
    [Fact]
    public void InstallmentRecovery_AppliesPeriodLimitAndUpdatesRemainingBalance()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedDamageRecovery"] = 20_000m,
            ["Input.DamageOutstandingBalance"] = 20_000m,
            ["Config.MonthlyDamageLimit"] = 5_000m,
            ["Input.DamageRecoveryApproved"] = 1m,
            ["Input.DamageDuplicateRecoveryFlag"] = 0m,
        };

        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);
        var ast = FormulaAstFactory.Call(
            "Min",
            FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedDamageRecovery"),
                FormulaAstFactory.Var("Input.DamageOutstandingBalance")),
            FormulaAstFactory.Var("Config.MonthlyDamageLimit"));

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, 2, "HalfUp");
        Assert.True(eval.Success);

        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(
            inputs, eval.Value!.Value.AsDecimal(), "Installment");

        Assert.Equal(5_000.00m, breakdown.CalculatedDeduction);
        Assert.Equal(15_000.00m, breakdown.RemainingBalance);
        Assert.True(breakdown.ReducesNetPay);
        Assert.Equal(-5_000.00m, breakdown.NetPayImpact);
        Assert.True(breakdown.IsApproved);
        Assert.False(breakdown.DuplicateBlocked);
    }

    [Fact]
    public void FinalInstallment_CappedByOutstandingBalance()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedDamageRecovery"] = 20_000m,
            ["Input.DamageOutstandingBalance"] = 2_500m,
            ["Config.MonthlyDamageLimit"] = 5_000m,
            ["Input.DamageRecoveryApproved"] = 1m,
        };
        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);
        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(inputs, 5_000m, "Installment");

        Assert.Equal(2_500.00m, breakdown.CalculatedDeduction);
        Assert.Equal(0.00m, breakdown.RemainingBalance);
    }

    [Fact]
    public void UnapprovedTransaction_EvaluatesToZero()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedDamageRecovery"] = 5_000m,
            ["Input.DamageOutstandingBalance"] = 5_000m,
            ["Config.MonthlyDamageLimit"] = 5_000m,
            ["Input.DamageRecoveryApproved"] = 0m,
        };
        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);
        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(inputs, 5_000m, "Fixed");

        Assert.False(breakdown.IsApproved);
        Assert.Equal(0m, breakdown.CalculatedDeduction);
        Assert.Equal(5_000.00m, breakdown.RemainingBalance);
    }

    [Fact]
    public void DuplicateRecoveryFlag_BlocksDuplicateDeduction()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedDamageRecovery"] = 5_000m,
            ["Input.DamageOutstandingBalance"] = 5_000m,
            ["Config.MonthlyDamageLimit"] = 5_000m,
            ["Input.DamageRecoveryApproved"] = 1m,
            ["Input.DamageDuplicateRecoveryFlag"] = 1m,
        };
        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);
        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(inputs, 5_000m, "Fixed");

        Assert.True(breakdown.DuplicateBlocked);
        Assert.Equal(0m, breakdown.CalculatedDeduction);
    }

    [Fact]
    public void NegativeInputs_AreRejected()
    {
        var bad = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedDamageRecovery"] = -100m,
        };
        Assert.NotNull(GlobalPayrollUaeDamageRecoveryFormula.ValidateInputs(bad));

        var badLimit = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Config.MonthlyDamageLimit"] = -50m,
        };
        Assert.NotNull(GlobalPayrollUaeDamageRecoveryFormula.ValidateInputs(badLimit));
    }

    [Fact]
    public void UaeCatalog_IncludesDamageRecoveryVariables()
    {
        var codes = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");
        Assert.Contains("Input.ApprovedDamageRecovery", codes);
        Assert.Contains("Input.DamageOutstandingBalance", codes);
        Assert.Contains("Input.DamageRecoveryApproved", codes);
        Assert.Contains("Input.DamageDuplicateRecoveryFlag", codes);
        Assert.Contains("Config.MonthlyDamageLimit", codes);
        Assert.Contains("Config.PayrollDivisor", codes);
        Assert.Contains("Config.MaximumRecoveryDays", codes);
        Assert.Contains("Config.ApplyMaxWageLimit", codes);
        Assert.Contains("Config.ApplyMonthlyDamageCap", codes);
        Assert.Contains("Salary.SelectedComponents", codes);
    }

    [Fact]
    public void DailyWageLimit_PromptScenario_Basic6000_Divisor30_Max5Days_Approved2500_Returns1000()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 6_000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Config.MaximumRecoveryDays"] = 5m,
            ["Config.ApplyMaxWageLimit"] = 1m,
            ["Config.ApplyMonthlyDamageCap"] = 0m,
            ["Input.ApprovedDamageRecovery"] = 2_500m,
            ["Input.DamageRecoveryApproved"] = 1m,
            ["Input.DamageDuplicateRecoveryFlag"] = 0m,
        };
        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);

        // DailyWage = Salary.Basic / Config.PayrollDivisor
        // MaximumRecovery = DailyWage * Config.MaximumRecoveryDays
        // FinalRecovery = Min(Input.ApprovedDamageRecovery, MaximumRecovery)
        var dailyWage = FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Var("Config.PayrollDivisor"));
        var maxRecovery = FormulaAstFactory.Binary("*", dailyWage, FormulaAstFactory.Var("Config.MaximumRecoveryDays"));
        var ast = FormulaAstFactory.Call("Min", FormulaAstFactory.Var("Input.ApprovedDamageRecovery"), maxRecovery);

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, 2, "HalfUp");
        Assert.True(eval.Success);
        Assert.Equal(1_000.00m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(inputs, eval.Value.Value.AsDecimal(), "DailyWageLimit");
        Assert.Equal(6_000.00m, breakdown.WageBaseAmount);
        Assert.Equal(30m, breakdown.PayrollDivisor);
        Assert.Equal(200.00m, breakdown.DailyWage);
        Assert.Equal(5m, breakdown.MaximumRecoveryDays);
        Assert.Equal(1_000.00m, breakdown.MaximumRecoveryAmount);
        Assert.Equal(1_000.00m, breakdown.CalculatedDeduction);
        Assert.True(breakdown.WageLimitApplied);
        Assert.False(breakdown.MonthlyCapApplied);
        Assert.Equal(1_500.00m, breakdown.RemainingBalance);
    }

    [Fact]
    public void DailyWageLimit_WithOptionalMonthlyCap_AppliesLowerLimit()
    {
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 6_000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Config.MaximumRecoveryDays"] = 5m,
            ["Config.ApplyMaxWageLimit"] = 1m,
            ["Config.ApplyMonthlyDamageCap"] = 1m,
            ["Config.MonthlyDamageLimit"] = 750m,
            ["Input.ApprovedDamageRecovery"] = 2_500m,
            ["Input.DamageRecoveryApproved"] = 1m,
        };
        GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(inputs);

        var breakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(inputs, 1_000m, "DailyWageLimit");
        Assert.Equal(750.00m, breakdown.CalculatedDeduction);
        Assert.True(breakdown.MonthlyCapApplied);
        Assert.Equal(750.00m, breakdown.MonthlyCapAmount);
    }

    [Fact]
    public void DailyWageLimit_RejectsInvalidDivisorOrMaxRecoveryDays()
    {
        Assert.NotNull(GlobalPayrollUaeDamageRecoveryFormula.ValidateInputs(
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Config.PayrollDivisor"] = 0m }));
        Assert.NotNull(GlobalPayrollUaeDamageRecoveryFormula.ValidateInputs(
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Config.MaximumRecoveryDays"] = 0m }));
    }
}
