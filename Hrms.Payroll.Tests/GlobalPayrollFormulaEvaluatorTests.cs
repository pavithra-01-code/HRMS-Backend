using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollFormulaEvaluatorTests
{
    /// <summary>
    /// HRA = IF Gross &gt; 50000 THEN Basic * 0.25 ELSE Basic * 0.20
    /// </summary>
    static FormulaNode BuildHraConditional() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Salary.Gross"), FormulaAstFactory.Number(50000m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.25m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.20m)));

    [Fact]
    public void Hra_WhenGrossAboveThreshold_Uses25PercentOfBasic()
    {
        var ast = BuildHraConditional();
        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>
            {
                ["Salary.Gross"] = 60000m,
                ["Salary.Basic"] = 40000m,
            });

        Assert.True(result.Success, result.Error);
        Assert.Equal(10000m, result.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Hra_WhenGrossAtOrBelowThreshold_Uses20PercentOfBasic()
    {
        var ast = BuildHraConditional();
        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>
            {
                ["Salary.Gross"] = 50000m,
                ["Salary.Basic"] = 40000m,
            });

        Assert.True(result.Success, result.Error);
        Assert.Equal(8000m, result.Value!.Value.AsDecimal());
    }

    [Fact]
    public void DivisionByZero_ReturnsError()
    {
        var ast = FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Var("Salary.Basic"),
            FormulaAstFactory.Number(0m));

        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal> { ["Salary.Basic"] = 1000m });

        Assert.False(result.Success);
        Assert.Contains("Division by zero", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MissingVariable_ReturnsError()
    {
        var ast = FormulaAstFactory.Var("Salary.Basic");
        var result = GlobalPayrollFormulaEvaluator.Evaluate(ast, new Dictionary<string, decimal>());
        Assert.False(result.Success);
        Assert.Contains("Missing variable", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CapFloor_MinMax_Works()
    {
        var ast = FormulaAstFactory.Call(
            "Min",
            FormulaAstFactory.Call("Max", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(1000m)),
            FormulaAstFactory.Number(5000m));

        var low = GlobalPayrollFormulaEvaluator.Evaluate(
            ast, new Dictionary<string, decimal> { ["Salary.Basic"] = 500m });
        Assert.True(low.Success);
        Assert.Equal(1000m, low.Value!.Value.AsDecimal());

        var mid = GlobalPayrollFormulaEvaluator.Evaluate(
            ast, new Dictionary<string, decimal> { ["Salary.Basic"] = 3000m });
        Assert.True(mid.Success);
        Assert.Equal(3000m, mid.Value!.Value.AsDecimal());

        var high = GlobalPayrollFormulaEvaluator.Evaluate(
            ast, new Dictionary<string, decimal> { ["Salary.Basic"] = 9000m });
        Assert.True(high.Success);
        Assert.Equal(5000m, high.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Validator_RejectsUnknownVariable()
    {
        var ast = FormulaAstFactory.Var("Salary.Unknown");
        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        var result = GlobalPayrollFormulaValidator.Validate(ast, available, "Arithmetic");
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Code == "MISSING_VAR");
    }

    [Fact]
    public void Validator_DetectsCircularDependency()
    {
        var graph = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = ["B"],
            ["B"] = ["C"],
            ["C"] = ["A"],
        };
        var cycle = GlobalPayrollFormulaValidator.DetectCycle("A", graph);
        Assert.NotNull(cycle);
        Assert.Contains("A", cycle, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Ast_RoundTripsThroughJson()
    {
        var original = BuildHraConditional();
        var json = FormulaNode.Serialize(original);
        var restored = FormulaNode.Deserialize(json);
        Assert.NotNull(restored);
        Assert.Equal(original.ToPreview(), restored!.ToPreview());

        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            restored,
            new Dictionary<string, decimal>
            {
                ["Salary.Gross"] = 60000m,
                ["Salary.Basic"] = 40000m,
            });
        Assert.True(result.Success);
        Assert.Equal(10000m, result.Value!.Value.AsDecimal());
    }

    [Fact]
    public void Validator_AcceptsComponentDotVariables_WhenCatalogIncludesThem()
    {
        var ast = FormulaAstFactory.Binary(
            "-",
            FormulaAstFactory.Var("Salary.Base"),
            FormulaAstFactory.Binary(
                "+",
                FormulaAstFactory.Var("Component.BASIC"),
                FormulaAstFactory.Var("Component.HRA")));

        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        available.Add("Component.BASIC");
        available.Add("Component.HRA");

        var result = GlobalPayrollFormulaValidator.Validate(ast, available, "Arithmetic");
        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.Message)));
        Assert.Contains("Component.BASIC", result.Variables);
        Assert.Contains("Component.HRA", result.Variables);
    }

    [Fact]
    public void StatutoryOwned_BlocksPfEsiPtTds()
    {
        Assert.True(GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent("PF"));
        Assert.True(GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent("esi"));
        Assert.True(GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent("EMP_PF"));
        Assert.False(GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent("BASIC"));
        Assert.False(GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent("HRA"));

        var ex = Assert.Throws<InvalidOperationException>(
            () => GlobalPayrollStatutoryOwnedFormulas.EnsureMappedTargetAllowed("TDS"));
        Assert.Contains("Statutory Rules", ex.Message, StringComparison.OrdinalIgnoreCase);

        // Statutory rule mapping path is allowed (e.g. PF-IN).
        GlobalPayrollStatutoryOwnedFormulas.EnsureMappedTargetAllowed("PF", mappedTargetIsStatutoryRule: true);
        GlobalPayrollStatutoryOwnedFormulas.EnsureMappedTargetAllowed("PF-IN", mappedTargetIsStatutoryRule: true);
    }

    [Theory]
    [InlineData(40000, 80000, 15000, 12, 1800)] // Basic above ceiling → ceiling
    [InlineData(10000, 80000, 15000, 12, 1200)] // Basic below ceiling → Basic
    [InlineData(15000, 80000, 15000, 12, 1800)] // Basic equal ceiling
    [InlineData(40000, 80000, 15000, 0, 0)] // zero rate
    [InlineData(0, 80000, 15000, 12, 0)] // zero basic
    public void IndiaEmployeePfFormula_EligibleWageTimesRate(
        decimal basic,
        decimal gross,
        decimal ceiling,
        decimal rate,
        decimal expected)
    {
        var ast = GlobalPayrollIndiaPfFormula.BuildEmployeePfAst();
        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        var validation = GlobalPayrollFormulaValidator.Validate(ast, available, "Arithmetic");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>
            {
                ["Salary.Basic"] = basic,
                ["Salary.Gross"] = gross,
                [GlobalPayrollIndiaPfFormula.WageCeilingVar] = ceiling,
                [GlobalPayrollIndiaPfFormula.EmployeeRateVar] = rate,
            });

        Assert.True(result.Success, result.Error);
        Assert.Equal(expected, result.Value!.Value.AsDecimal());
    }

    [Fact]
    public void IndiaEmployeePfFormula_MissingConfig_ReturnsError()
    {
        var ast = GlobalPayrollIndiaPfFormula.BuildEmployeePfAst();
        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>
            {
                ["Salary.Basic"] = 40000m,
                ["Salary.Gross"] = 80000m,
            });
        Assert.False(result.Success);
        Assert.Contains("Missing variable", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IndiaEmployeePf_EligibleWageHelper_MatchesFormula()
    {
        Assert.Equal(15000m, GlobalPayrollIndiaPfFormula.EligiblePfWage(80000m, 40000m, 15000m));
        Assert.Equal(10000m, GlobalPayrollIndiaPfFormula.EligiblePfWage(80000m, 10000m, 15000m));
        Assert.Equal(0m, GlobalPayrollIndiaPfFormula.EligiblePfWage(0m, 0m, 15000m));
        Assert.Equal(1800m, GlobalPayrollIndiaPfFormula.EmployeePfAmount(80000m, 40000m, 15000m, 12m));
    }

    [Fact]
    public void IndiaEmployeePf_CatalogContainsConfigPfVariables()
    {
        var codes = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        Assert.Contains(GlobalPayrollIndiaPfFormula.WageCeilingVar, codes);
        Assert.Contains(GlobalPayrollIndiaPfFormula.EmployeeRateVar, codes);
        Assert.Contains(GlobalPayrollIndiaPfFormula.EmployerRateVar, codes);
    }

    [Fact]
    public void IndiaEmployeePf_ValidateFormulaInputs_ReportsMissingAndInvalid()
    {
        var missing = GlobalPayrollIndiaPfFormula.ValidateFormulaInputs(
            new Dictionary<string, decimal>());
        Assert.Contains(missing, e => e.Contains("Salary.Basic", StringComparison.Ordinal));
        Assert.Contains(missing, e => e.Contains("WageCeiling", StringComparison.Ordinal));
        Assert.Contains(missing, e => e.Contains("EmployeeRate", StringComparison.Ordinal));

        var invalid = GlobalPayrollIndiaPfFormula.ValidateFormulaInputs(
            new Dictionary<string, decimal>
            {
                ["Salary.Basic"] = 40000m,
                ["Salary.Gross"] = 80000m,
                [GlobalPayrollIndiaPfFormula.WageCeilingVar] = -1m,
                [GlobalPayrollIndiaPfFormula.EmployeeRateVar] = 150m,
            });
        Assert.Contains(invalid, e => e.Contains("cannot be negative", StringComparison.Ordinal));
        Assert.Contains(invalid, e => e.Contains("between 0 and 100", StringComparison.Ordinal));

        var ok = GlobalPayrollIndiaPfFormula.ValidateFormulaInputs(
            new Dictionary<string, decimal>
            {
                ["Salary.Basic"] = 40000m,
                ["Salary.Gross"] = 80000m,
                [GlobalPayrollIndiaPfFormula.WageCeilingVar] = 15000m,
                [GlobalPayrollIndiaPfFormula.EmployeeRateVar] = 12m,
            });
        Assert.Empty(ok);
    }

    [Fact]
    public void IndiaEmployeePf_FormulaServiceStyleValidateAndTestRun_Example1800()
    {
        // Mirrors Formula Builder Validate + Test Run path (sandboxed AST, no arbitrary code).
        var ast = GlobalPayrollIndiaPfFormula.BuildEmployeePfAst();
        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        var validation = GlobalPayrollFormulaValidator.Validate(ast, available, "Arithmetic");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 40000m,
            ["Salary.Gross"] = 80000m,
            [GlobalPayrollIndiaPfFormula.WageCeilingVar] = 15000m,
            [GlobalPayrollIndiaPfFormula.EmployeeRateVar] = 12m,
        };
        Assert.Empty(GlobalPayrollIndiaPfFormula.ValidateFormulaInputs(inputs));

        var result = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, precision: 2, rounding: "HalfUp");
        Assert.True(result.Success, result.Error);
        Assert.Equal(1800m, result.Value!.Value.AsDecimal());
    }

    [Theory]
    // Basic, HRA, SPECIAL, ceiling, eeRate, continue, expectedEE
    [InlineData(10000, 5000, 3000, 21000, 0.75, 0, 135)] // example: wage 18000
    [InlineData(10000, 5000, 6000, 21000, 0.75, 0, 157.5)] // equal ceiling 21000
    [InlineData(15000, 5000, 2000, 21000, 0.75, 0, 0)] // above ceiling without continuation
    [InlineData(15000, 5000, 2000, 21000, 0.75, 1, 165)] // above ceiling with continuation
    [InlineData(0, 0, 0, 21000, 0.75, 0, 0)] // zero wages
    public void IndiaEmployeeEsiFormula_EligibilityAndRate(
        decimal basic,
        decimal hra,
        decimal special,
        decimal ceiling,
        decimal eeRate,
        decimal continueCoverage,
        decimal expectedEe)
    {
        var ast = GlobalPayrollIndiaEsiFormula.BuildEmployeeEsiAst();
        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        var validation = GlobalPayrollFormulaValidator.Validate(ast, available, "Conditional");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = basic,
            ["Component.HRA"] = hra,
            ["Component.SPECIAL"] = special,
            [GlobalPayrollIndiaEsiFormula.WageCeilingVar] = ceiling,
            [GlobalPayrollIndiaEsiFormula.EmployeeRateVar] = eeRate,
            [GlobalPayrollIndiaEsiFormula.EmployerRateVar] = 3.25m,
            [GlobalPayrollIndiaEsiFormula.ContinueCoverageVar] = continueCoverage,
        };

        var result = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs);
        Assert.True(result.Success, result.Error);
        Assert.Equal(expectedEe, result.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollIndiaEsiFormula.BuildTestRunBreakdown(inputs);
        Assert.Equal(basic + hra + special, breakdown.EligibleWage);
        Assert.Equal(expectedEe, breakdown.EmployeeContribution);
        if (expectedEe > 0m)
            Assert.Equal((basic + hra + special) * 3.25m / 100m, breakdown.EmployerContribution);
        else
            Assert.Equal(0m, breakdown.EmployerContribution);
    }

    [Fact]
    public void IndiaEmployeeEsiFormula_MissingConfig_ReturnsError()
    {
        var ast = GlobalPayrollIndiaEsiFormula.BuildEmployeeEsiAst();
        var result = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>
            {
                ["Salary.Basic"] = 10000m,
                ["Component.HRA"] = 5000m,
                ["Component.SPECIAL"] = 3000m,
            });
        Assert.False(result.Success);
        Assert.Contains("Missing variable", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IndiaEmployeeEsi_CatalogContainsConfigEsiVariables()
    {
        var codes = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        Assert.Contains(GlobalPayrollIndiaEsiFormula.WageCeilingVar, codes);
        Assert.Contains(GlobalPayrollIndiaEsiFormula.EmployeeRateVar, codes);
        Assert.Contains(GlobalPayrollIndiaEsiFormula.EmployerRateVar, codes);
        Assert.Contains(GlobalPayrollIndiaEsiFormula.ContinueCoverageVar, codes);
        Assert.Contains("Component.HRA", codes);
        Assert.Contains("Component.SPECIAL", codes);
    }

    [Fact]
    public void IndiaEmployeeEsi_ValidateAndBreakdown_Example135And585()
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.Basic"] = 10000m,
            ["Component.HRA"] = 5000m,
            ["Component.SPECIAL"] = 3000m,
            [GlobalPayrollIndiaEsiFormula.WageCeilingVar] = 21000m,
            [GlobalPayrollIndiaEsiFormula.EmployeeRateVar] = 0.75m,
            [GlobalPayrollIndiaEsiFormula.EmployerRateVar] = 3.25m,
            [GlobalPayrollIndiaEsiFormula.ContinueCoverageVar] = 0m,
        };
        Assert.Empty(GlobalPayrollIndiaEsiFormula.ValidateFormulaInputs(inputs));

        var ast = GlobalPayrollIndiaEsiFormula.BuildEmployeeEsiAst();
        var validation = GlobalPayrollFormulaValidator.Validate(
            ast, GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN"), "Conditional");
        Assert.True(validation.IsValid);

        var result = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, 2, "HalfUp");
        Assert.True(result.Success, result.Error);
        Assert.Equal(135m, result.Value!.Value.AsDecimal());

        var breakdown = GlobalPayrollIndiaEsiFormula.BuildTestRunBreakdown(inputs);
        Assert.Equal(18000m, breakdown.EligibleWage);
        Assert.Equal(1m, breakdown.Eligible);
        Assert.Equal(135m, breakdown.EmployeeContribution);
        Assert.Equal(585m, breakdown.EmployerContribution);
    }

    [Fact]
    public void MonthlyStipend_IsApprovedVariable_AndEvaluatesForDifferentInterns()
    {
        var available = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN");
        Assert.Contains("Salary.MonthlyStipend", available, StringComparer.OrdinalIgnoreCase);

        var ast = FormulaAstFactory.Var("Salary.MonthlyStipend");
        var validation = GlobalPayrollFormulaValidator.Validate(ast, available, "Arithmetic");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        // INT-001: ₹6,000
        var int001 = GlobalPayrollFormulaEvaluator.Evaluate(
            ast, new Dictionary<string, decimal> { ["Salary.MonthlyStipend"] = 6000m }, 2, "HalfUp");
        Assert.True(int001.Success, int001.Error);
        Assert.Equal(6000m, int001.Value!.Value.AsDecimal());

        // INT-002: ₹8,000
        var int002 = GlobalPayrollFormulaEvaluator.Evaluate(
            ast, new Dictionary<string, decimal> { ["Salary.MonthlyStipend"] = 8000m }, 2, "HalfUp");
        Assert.True(int002.Success, int002.Error);
        Assert.Equal(8000m, int002.Value!.Value.AsDecimal());
    }
}
