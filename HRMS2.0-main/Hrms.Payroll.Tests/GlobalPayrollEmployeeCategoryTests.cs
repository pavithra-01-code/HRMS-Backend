using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollEmployeeCategoryTests
{
    [Fact]
    public void Deserialize_UsesLegacySingleCategory_WhenJsonEmpty()
    {
        var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(null, "Regular");
        Assert.Equal(["Regular"], cats);
    }

    [Fact]
    public void IsStructureEligible_BlocksMismatch_WithoutSilentPass()
    {
        var ok = GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
            ["Regular", "Probationary"],
            "Intern",
            out var reason);
        Assert.False(ok);
        Assert.Contains("Intern", reason);
    }

    [Fact]
    public void IsStructureEligible_AllowsMappedCategory()
    {
        Assert.True(GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
            ["Regular"], "Regular", out var reason));
        Assert.Equal("", reason);
    }

    [Fact]
    public void UnmappedStructure_AllowsWithWarningReason()
    {
        Assert.True(GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
            [], "Regular", out var reason));
        Assert.Contains("no eligible", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ScaleFixedEarnings_DifferentBaseSalaries_SameStructureRatios()
    {
        var template = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC_SALARY",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 40000m,
            },
            new()
            {
                Code = "HOUSING",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 20000m,
            },
            new()
            {
                Code = "TRANSPORT",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 5000m,
            },
            new()
            {
                Code = "OTHER_ALLOW",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 15000m,
            },
        };

        var emp80 = template.Select(Clone).ToList();
        GlobalPayrollConfigurationResolver.ScaleFixedEarningsToEmployeeBase(emp80, 80000m);
        Assert.Equal(40000m, emp80.Single(c => c.Code == "BASIC_SALARY").FixedAmount);
        Assert.Equal(80000m, emp80.Sum(c => c.FixedAmount ?? 0m));

        var emp40 = template.Select(Clone).ToList();
        GlobalPayrollConfigurationResolver.ScaleFixedEarningsToEmployeeBase(emp40, 40000m);
        Assert.Equal(20000m, emp40.Single(c => c.Code == "BASIC_SALARY").FixedAmount);
        Assert.Equal(10000m, emp40.Single(c => c.Code == "HOUSING").FixedAmount);
        Assert.Equal(2500m, emp40.Single(c => c.Code == "TRANSPORT").FixedAmount);
        Assert.Equal(7500m, emp40.Single(c => c.Code == "OTHER_ALLOW").FixedAmount);
        Assert.Equal(40000m, emp40.Sum(c => c.FixedAmount ?? 0m));
    }

    [Fact]
    public void PercentOfEmployeeBase_UsesIndividualGross()
    {
        var evaluator = new GlobalPayrollComponentEvaluator();
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC_SALARY",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Percent",
                PercentOfBase = 50m,
                PercentBase = "Salary.Base",
                SortOrder = 1,
            },
            new()
            {
                Code = "HOUSING",
                Name = "Housing",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Percent",
                PercentOfBase = 25m,
                PercentBase = "Salary.Base",
                SortOrder = 2,
            },
        };

        var context = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.Base"] = 60000m,
        };
        var employee = new GlobalPayrollResolvedEmployee { BaseSalary = 60000m };
        var lines = evaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.Earnings,
            components,
            employee,
            context,
            new GlobalPayrollEligibilityResolver(),
            new GlobalPayrollFormulaEvaluatorFacade(),
            out _);

        Assert.Equal(30000m, lines.Single(l => l.Code == "BASIC_SALARY").Amount);
        Assert.Equal(15000m, lines.Single(l => l.Code == "HOUSING").Amount);
    }

    static GlobalPayrollResolvedComponent Clone(GlobalPayrollResolvedComponent c) =>
        new()
        {
            Code = c.Code,
            Name = c.Name,
            Category = c.Category,
            Phase = c.Phase,
            CalculationType = c.CalculationType,
            FixedAmount = c.FixedAmount,
            PercentOfBase = c.PercentOfBase,
            PercentBase = c.PercentBase,
            SortOrder = c.SortOrder,
        };
}
