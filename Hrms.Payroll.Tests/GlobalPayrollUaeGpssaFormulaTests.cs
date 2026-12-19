using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeGpssaFormulaTests
{
    [Fact]
    public void NewScheme_WithinLimits_ComputesEmployeeEmployerAndRespectsGovThreshold()
    {
        var cfg = GlobalPayrollUaeGpssaFormula.DefaultConfiguration();
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 40_000m,
            ["Config.GPSSA.SchemeCode"] = 2m, // New Scheme
        };

        var scheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, inputs);
        var breakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(inputs, scheme);

        var eeEval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildGpssaEmployeeAst(), inputs, 2, "HalfUp");
        var erEval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildGpssaEmployerAst(), inputs, 2, "HalfUp");
        var govEval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildGpssaGovernmentSupportAst(), inputs, 2, "HalfUp");

        Assert.True(eeEval.Success);
        Assert.True(erEval.Success);
        Assert.True(govEval.Success);

        Assert.Equal(40_000.00m, breakdown.ActualContributionSalary);
        Assert.Equal(4_400.00m, breakdown.EmployeeContribution);
        Assert.Equal(6_000.00m, breakdown.EmployerContribution);
        Assert.Equal(eeEval.Value!.Value.AsDecimal(), breakdown.EmployeeContribution);
        Assert.Equal(erEval.Value!.Value.AsDecimal(), breakdown.EmployerContribution);
        // Under Law 57/2023 default threshold (AED 20,000), AED 40,000 is above threshold -> gov support = 0
        Assert.False(breakdown.GovernmentSupportEligible);
        Assert.Equal(0m, breakdown.GovernmentSupportAmount);
        Assert.Equal(govEval.Value!.Value.AsDecimal(), breakdown.GovernmentSupportAmount);
        Assert.False(breakdown.EmployerReducesNetPay);
    }

    [Fact]
    public void NewScheme_BelowGovThreshold_AppliesGovernmentSupport()
    {
        var cfg = GlobalPayrollUaeGpssaFormula.DefaultConfiguration();
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 18_000m,
            ["Config.GPSSA.SchemeCode"] = 2m,
        };

        var scheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, inputs);
        var breakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(inputs, scheme);

        var govEval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollUaeFormulaCatalog.BuildGpssaGovernmentSupportAst(), inputs, 2, "HalfUp");

        Assert.True(breakdown.GovernmentSupportEligible);
        Assert.Equal(450.00m, breakdown.GovernmentSupportAmount);
        Assert.Equal(govEval.Value!.Value.AsDecimal(), breakdown.GovernmentSupportAmount);
        Assert.Equal(3_150.00m, breakdown.TotalEmployerAndGovtContribution); // 2,700 + 450
    }

    [Fact]
    public void OldScheme_ClampsToMaxCeiling_AndAppliesFiveAndTwelvePointFivePercent()
    {
        var cfg = GlobalPayrollUaeGpssaFormula.DefaultConfiguration();
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 60_000m,
            ["Config.GPSSA.SchemeCode"] = 1m, // Old Scheme (max 50,000; 5% / 12.5% / 2.5%)
        };

        var scheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, inputs);
        var breakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(inputs, scheme);

        Assert.True(breakdown.ClampedByMax);
        Assert.Equal(50_000.00m, breakdown.ActualContributionSalary);
        Assert.Equal(2_500.00m, breakdown.EmployeeContribution);
        Assert.Equal(6_250.00m, breakdown.EmployerContribution);
        Assert.True(breakdown.GovernmentSupportEligible);
        Assert.Equal(1_250.00m, breakdown.GovernmentSupportAmount);
        Assert.Equal(7_500.00m, breakdown.TotalEmployerAndGovtContribution);
    }

    [Fact]
    public void NewScheme_BelowMinFloor_ClampsToMinFloor()
    {
        var cfg = GlobalPayrollUaeGpssaFormula.DefaultConfiguration();
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 2_000m,
            ["Config.GPSSA.SchemeCode"] = 2m, // Min floor 3,000
        };

        var scheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, inputs);
        var breakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(inputs, scheme);

        Assert.True(breakdown.ClampedByMin);
        Assert.Equal(3_000.00m, breakdown.ActualContributionSalary);
        Assert.Equal(330.00m, breakdown.EmployeeContribution);
        Assert.Equal(450.00m, breakdown.EmployerContribution);
    }

    [Fact]
    public void IneligibleNonNationalOrUnregisteredOrDuplicate_ReturnsZeroAcrossAllShares()
    {
        var cfg = GlobalPayrollUaeGpssaFormula.DefaultConfiguration();
        var expatInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 15_000m,
            ["Input.GpssaEligibleNationality"] = 0m,
        };
        var s1 = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, expatInputs);
        var b1 = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(expatInputs, s1);
        Assert.False(b1.IsEligible);
        Assert.Equal(0m, b1.EmployeeContribution);
        Assert.Equal(0m, b1.EmployerContribution);
        Assert.Equal(0m, b1.GovernmentSupportAmount);

        var dupInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 15_000m,
            ["Input.GpssaDuplicateFlag"] = 1m,
        };
        var s2 = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, dupInputs);
        var b2 = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(dupInputs, s2);
        Assert.True(b2.DuplicateBlocked);
        Assert.Equal(0m, b2.EmployeeContribution);
    }

    [Fact]
    public void DisableCeilingAndCustomComponentMapping_CalculatesFullUncappedWage()
    {
        var ratesJson = """{"scheme":"NEW_LAW_57_2023","pensionableComponents":["BASIC","HOUSING","TRANSPORT","COST_OF_LIVING"],"schemes":{"NEW_LAW_57_2023":{"employeeRate":11,"employerRate":15,"governmentSupportRate":2.5,"governmentSupportEnabled":true,"governmentSupportMaxSalary":20000,"minContributionSalary":3000,"maxContributionSalary":70000,"applyFloor":true,"applyCeiling":false}}}""";
        var cfg = GlobalPayrollUaeGpssaFormula.ParseConfiguration(ratesJson);
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
        };
        var scheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(cfg, inputs);
        var breakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(inputs, scheme);

        Assert.False(breakdown.ClampedByMax);
        Assert.Equal(80_000m, breakdown.ActualContributionSalary);
        Assert.Equal(8_800m, breakdown.EmployeeContribution);
        Assert.Equal(12_000m, breakdown.EmployerContribution);
        Assert.Contains("COST_OF_LIVING", breakdown.IncludedComponents!);
    }
}
