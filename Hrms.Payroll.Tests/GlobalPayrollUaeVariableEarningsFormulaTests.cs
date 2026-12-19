using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeVariableEarningsFormulaTests
{
    private static readonly IReadOnlySet<string> UaeVariables =
        GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");

    [Fact]
    public void SalesIncentive_Commission_Evaluates_5000_On_100000_At_5Percent()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "UAE_SALES_INCENTIVE");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "Percentage",
            currentFormulaCode: "UAE_SALES_INCENTIVE");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedSalesAmount"] = 100_000m,
            ["Config.CommissionRate"] = 5m,
            ["Input.SalesIncentiveApproved"] = 1m,
            ["Input.SalesDuplicateTransactionFlag"] = 0m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, precision: 2, rounding: "HalfUp");
        Assert.True(eval.Success);
        Assert.Equal(5_000m, eval.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
            inputs, eval.Value.Value.AsDecimal(), isSalesIncentive: true, calculationType: "Commission");
        Assert.Equal(5_000m, breakdown.CalculatedAmount);
        Assert.True(breakdown.IsApproved);
        Assert.False(breakdown.DuplicateBlocked);
        Assert.True(breakdown.IncreasesGrossPay);
    }

    [Fact]
    public void SalesIncentive_Threshold_And_Cap_Enforced()
    {
        // IF ApprovedSalesAmount >= 50000 THEN Min((ApprovedSalesAmount * Config.CommissionRate) / 100, 4000) ELSE 0
        var commission = FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Input.ApprovedSalesAmount"), FormulaAstFactory.Var("Config.CommissionRate")),
            FormulaAstFactory.Number(100m));
        var ast = FormulaAstFactory.If(
            FormulaAstFactory.Binary(">=", FormulaAstFactory.Var("Input.ApprovedSalesAmount"), FormulaAstFactory.Number(50_000m)),
            FormulaAstFactory.Call("Min", commission, FormulaAstFactory.Number(4_000m)),
            FormulaAstFactory.Number(0m));

        // Above threshold & capped at 4,000
        var capped = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Input.ApprovedSalesAmount"] = 100_000m,
                ["Config.CommissionRate"] = 5m,
            },
            2,
            "HalfUp");
        Assert.True(capped.Success);
        Assert.Equal(4_000m, capped.Value!.Value.AsDecimal());

        // Below threshold -> 0
        var below = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Input.ApprovedSalesAmount"] = 30_000m,
                ["Config.CommissionRate"] = 5m,
            },
            2,
            "HalfUp");
        Assert.True(below.Success);
        Assert.Equal(0m, below.Value!.Value.AsDecimal());
    }

    [Fact]
    public void SalesIncentive_Unapproved_And_Duplicate_Transactions_Blocked()
    {
        var unapprovedInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedSalesAmount"] = 100_000m,
            ["Config.CommissionRate"] = 5m,
            ["Input.SalesIncentiveApproved"] = 0m,
        };
        var unapproved = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
            unapprovedInputs, 5_000m, isSalesIncentive: true);
        Assert.False(unapproved.IsApproved);
        Assert.Equal(0m, unapproved.CalculatedAmount);

        var dupInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedSalesAmount"] = 100_000m,
            ["Config.CommissionRate"] = 5m,
            ["Input.SalesIncentiveApproved"] = 1m,
            ["Input.SalesDuplicateTransactionFlag"] = 1m,
        };
        var dup = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
            dupInputs, 5_000m, isSalesIncentive: true);
        Assert.True(dup.DuplicateBlocked);
        Assert.Equal(0m, dup.CalculatedAmount);
    }

    [Fact]
    public void VariablePay_DirectInput_Evaluates_8000_And_Blocks_Unapproved_Or_Duplicate()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "UAE_VARIABLE_PAY");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "DirectInput",
            currentFormulaCode: "UAE_VARIABLE_PAY");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedVariablePay"] = 8_000m,
            ["Input.VariablePayApproved"] = 1m,
            ["Input.VariablePayDuplicateFlag"] = 0m,
        };

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, 2, "HalfUp");
        Assert.True(eval.Success);
        Assert.Equal(8_000m, eval.Value!.Value.AsDecimal());

        var ok = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
            inputs, eval.Value.Value.AsDecimal(), isSalesIncentive: false, calculationType: "DirectInput");
        Assert.Equal(8_000m, ok.CalculatedAmount);
        Assert.True(ok.IsApproved);
        Assert.False(ok.DuplicateBlocked);

        // Unapproved -> 0
        inputs["Input.VariablePayApproved"] = 0m;
        var blocked = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
            inputs, 8_000m, isSalesIncentive: false);
        Assert.Equal(0m, blocked.CalculatedAmount);
    }

    [Fact]
    public void Negative_Inputs_And_Invalid_CommissionRate_Are_Rejected()
    {
        Assert.NotNull(GlobalPayrollUaeVariableEarningsFormula.ValidateInputs(
            new Dictionary<string, decimal> { ["Input.ApprovedSalesAmount"] = -100m }));
        Assert.NotNull(GlobalPayrollUaeVariableEarningsFormula.ValidateInputs(
            new Dictionary<string, decimal> { ["Input.ApprovedVariablePay"] = -50m }));
        Assert.NotNull(GlobalPayrollUaeVariableEarningsFormula.ValidateInputs(
            new Dictionary<string, decimal> { ["Config.CommissionRate"] = 120m }));
    }

    [Fact]
    public void Uae_Catalog_Contains_All_Variable_Earnings_Variables()
    {
        Assert.Contains("Input.ApprovedSalesAmount", UaeVariables);
        Assert.Contains("Config.CommissionRate", UaeVariables);
        Assert.Contains("Config.SalesMinimumThreshold", UaeVariables);
        Assert.Contains("Config.SalesMaxIncentive", UaeVariables);
        Assert.Contains("Input.SalesIncentiveApproved", UaeVariables);
        Assert.Contains("Input.SalesDuplicateTransactionFlag", UaeVariables);
        Assert.Contains("Input.ApprovedVariablePay", UaeVariables);
        Assert.Contains("Input.VariablePayApproved", UaeVariables);
        Assert.Contains("Input.VariablePayDuplicateFlag", UaeVariables);
        Assert.Contains("Config.VariablePayMaxCap", UaeVariables);
    }
}
