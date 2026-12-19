using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeFixedEarningsFormulaTests
{
    private static readonly IReadOnlySet<string> UaeVariables =
        GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");

    [Fact]
    public void Basic_Percentage_Of_MonthlyGross_Evaluates_40000_On_80000_Package()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "UAE_BASIC_PCT");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "Percentage",
            currentFormulaCode: "UAE_BASIC_PCT");

        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.MonthlyGross"] = 80_000m },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(40_000m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Housing_Percentage_Of_MonthlyGross_Evaluates_20000_On_80000_Package()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "UAE_HOUSING_PCT");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "Percentage",
            currentFormulaCode: "UAE_HOUSING_PCT");

        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.MonthlyGross"] = 80_000m },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(20_000m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Transport_DirectInput_And_PercentageOfBasic_Evaluate_Accurately()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "TRANSPORT");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "DirectInput",
            currentFormulaCode: "TRANSPORT");

        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var directEval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.TransportAllowance"] = 5_000m },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(directEval.Success);
        Assert.Equal(5_000m, directEval.Value!.Value.AsDecimal());

        // 10% of Basic Salary (40,000 -> 4,000)
        var pctAst = FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.10m));
        var pctEval = GlobalPayrollFormulaEvaluator.Evaluate(
            pctAst,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.Basic"] = 40_000m },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(pctEval.Success);
        Assert.Equal(4_000m, pctEval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Other_Balance_Evaluates_15000_Residual_On_80000_Package()
    {
        var spec = GlobalPayrollUaeFormulaCatalog.Formulas.First(f => f.Code == "UAE_OTHER_BALANCE");
        var ast = spec.BuildAst();

        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            availableVariables: UaeVariables,
            formulaType: "Balance",
            currentFormulaCode: "UAE_OTHER_BALANCE");

        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Salary.MonthlyGross"] = 80_000m,
                ["Component.BASIC"] = 40_000m,
                ["Component.HOUSING"] = 20_000m,
                ["Component.TRANSPORT"] = 5_000m,
            },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(15_000m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Basic_Conditional_Formula_Evaluates_Both_Branches()
    {
        var conditionalAst = FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Salary.MonthlyGross"), FormulaAstFactory.Number(50_000m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.MonthlyGross"), FormulaAstFactory.Number(0.50m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.MonthlyGross"), FormulaAstFactory.Number(0.40m)));

        var high = GlobalPayrollFormulaEvaluator.Evaluate(
            conditionalAst,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.MonthlyGross"] = 80_000m },
            precision: 2,
            rounding: "HalfUp");
        Assert.True(high.Success);
        Assert.Equal(40_000m, high.Value!.Value.AsDecimal());

        var low = GlobalPayrollFormulaEvaluator.Evaluate(
            conditionalAst,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.MonthlyGross"] = 30_000m },
            precision: 2,
            rounding: "HalfUp");
        Assert.True(low.Success);
        Assert.Equal(12_000m, low.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Uae_Variable_Catalog_Contains_All_Fixed_Earnings_Variables()
    {
        Assert.Contains("Salary.MonthlyGross", UaeVariables);
        Assert.Contains("Salary.Basic", UaeVariables);
        Assert.Contains("Salary.Base", UaeVariables);
        Assert.Contains("Salary.TransportAllowance", UaeVariables);
        Assert.Contains("Component.BASIC", UaeVariables);
        Assert.Contains("Component.HOUSING", UaeVariables);
        Assert.Contains("Component.TRANSPORT", UaeVariables);
        Assert.Contains("Component.OTHER", UaeVariables);
    }
}
