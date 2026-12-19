using System.Reflection;
using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Guards against accidental removal of live India TDS V1 entry points.
/// Does not change calculation semantics — only asserts the V1 surface still exists.
/// </summary>
public class IndiaV1BaselineProtectionTests
{
    [Fact]
    public void Salary_calculation_engine_still_exposes_live_tds_path()
    {
        var type = typeof(SalaryCalculationEngine);
        Assert.NotNull(type.GetMethod("Calculate", BindingFlags.Public | BindingFlags.Static));
        var source = File.ReadAllText(FindEngineSource());
        Assert.Contains("static decimal ComputeTds(", source);
        Assert.Contains("ResolveTdsMonthlyTaxable", source);
        Assert.Contains("calculationMode", source);
        // V1 still treats Taxable wage base as Gross — documented limitation; do not "fix" by rewriting.
        Assert.Contains("StatutoryWageBases.Taxable || mode == StatutoryWageBases.Gross", source);
    }

    [Fact]
    public void Dharshan_v1_regression_tests_remain_in_suite()
    {
        var tests = typeof(SalaryCalculationEngineTests)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Dharshan_2lakh_nov_yearly_tds_projects_remaining_fy_months", tests);
        Assert.Contains("Dharshan_2lakh_prior_tds_reduces_monthly_withholding", tests);
        Assert.Contains("Dharshan_2lakh_full_lop_zeroes_tds", tests);
        Assert.Contains("Yearly_tds_uses_ytd_plus_projected_remaining_not_gross_times_twelve_alone", tests);
    }

    static string FindEngineSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Services", "Implementation", "Payroll", "SalaryCalculationEngine.cs");
            if (File.Exists(candidate)) return candidate;
            candidate = Path.Combine(dir.FullName, "Backend", "Services", "Implementation", "Payroll", "SalaryCalculationEngine.cs");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("SalaryCalculationEngine.cs not found for baseline protection.");
    }
}
