using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeEmployerPensionFormulaTests
{
    [Fact]
    public void PercentageMethod_WithinLimits_CalculatesEmployerContributionWithoutAffectingNetPay()
    {
        var cfg = GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(
            """{"calculationMethod":"Percentage","contributionSalaryBasis":"Salary.Basic","employerRate":5,"minContributionSalary":3000,"maxContributionSalary":70000,"excludeGpssaCovered":true}""");

        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 40_000m,
            ["Salary.ContributionAccountSalary"] = 40_000m,
            ["Employee.IsGpssaCovered"] = 0m,
        };
        GlobalPayrollUaeEmployerPensionFormula.SeedConfigContext(inputs, cfg);

        var breakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(inputs, cfg, null);

        Assert.Equal(40_000.00m, breakdown.UsedContributionSalary);
        Assert.False(breakdown.ClampedByMin);
        Assert.False(breakdown.ClampedByMax);
        Assert.Equal(2_000.00m, breakdown.EmployerContribution);
        Assert.Equal(2_000.00m, breakdown.EmployerCostImpact);
        Assert.Equal(0m, breakdown.EmployeeNetPayImpact);
        Assert.True(breakdown.IsEmployerLiability);
        Assert.False(breakdown.ExcludedByGpssa);
    }

    [Fact]
    public void PercentageMethod_BelowMinAndAboveMax_ClampsContributionSalary()
    {
        var cfg = GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(
            """{"calculationMethod":"Percentage","employerRate":5,"minContributionSalary":3000,"maxContributionSalary":70000}""");

        var lowInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 2_000m,
        };
        var lowBreakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(lowInputs, cfg, null);
        Assert.True(lowBreakdown.ClampedByMin);
        Assert.Equal(3_000.00m, lowBreakdown.UsedContributionSalary);
        Assert.Equal(150.00m, lowBreakdown.EmployerContribution);

        var highInputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 90_000m,
        };
        var highBreakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(highInputs, cfg, null);
        Assert.True(highBreakdown.ClampedByMax);
        Assert.Equal(70_000.00m, highBreakdown.UsedContributionSalary);
        Assert.Equal(3_500.00m, highBreakdown.EmployerContribution);
    }

    [Fact]
    public void GpssaCoveredEmployee_WhenExcluded_ReturnsZeroToPreventDuplicateContribution()
    {
        var cfg = GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(
            """{"calculationMethod":"Percentage","employerRate":15,"excludeGpssaCovered":true}""");

        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.ContributionAccountSalary"] = 40_000m,
            ["Employee.IsGpssaCovered"] = 1m,
        };

        var breakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(inputs, cfg, 6_000m);

        Assert.True(breakdown.ExcludedByGpssa);
        Assert.Equal(0m, breakdown.EmployerContribution);
        Assert.Equal(0m, breakdown.EmployeeNetPayImpact);
    }

    [Fact]
    public void FixedMethod_ReturnsConfiguredFixedContribution()
    {
        var cfg = GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(
            """{"calculationMethod":"Fixed","fixedContribution":1250,"excludeGpssaCovered":true}""");
        var inputs = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Basic"] = 25_000m,
            ["Employee.IsGpssaCovered"] = 0m,
        };
        var breakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(inputs, cfg, null);

        Assert.Equal(1_250.00m, breakdown.EmployerContribution);
        Assert.Equal(0m, breakdown.EmployeeNetPayImpact);
    }

    [Fact]
    public void ValidateEffectiveConfig_RejectsInvalidRateAndMinGreaterThanMax()
    {
        var badRate = new GlobalPayrollUaeEmployerPensionFormula.EmployerPensionConfiguration(EmployerRate: -1m);
        Assert.NotNull(GlobalPayrollUaeEmployerPensionFormula.ValidateEffectiveConfig(badRate));

        var badLimits = new GlobalPayrollUaeEmployerPensionFormula.EmployerPensionConfiguration(
            MinContributionSalary: 80_000m, MaxContributionSalary: 50_000m);
        Assert.NotNull(GlobalPayrollUaeEmployerPensionFormula.ValidateEffectiveConfig(badLimits));
    }

    [Fact]
    public void UaeCatalog_IncludesEmployerPensionVariables()
    {
        var codes = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");
        Assert.Contains("Config.Pension.EmployerRate", codes);
        Assert.Contains("Config.Pension.WageFloor", codes);
        Assert.Contains("Config.Pension.WageCeiling", codes);
        Assert.Contains("Config.Pension.FixedContribution", codes);
        Assert.Contains("Config.Pension.ExcludeGpssaCovered", codes);
        Assert.Contains("Employee.IsGpssaCovered", codes);
    }
}
