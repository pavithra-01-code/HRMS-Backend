using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollOrganizationRulesTests
{
    [Fact]
    public void CountryName_KnownCodes_Resolve()
    {
        Assert.Equal("India", GlobalPayrollHubRules.CountryName("IN"));
        Assert.Equal("United Arab Emirates", GlobalPayrollHubRules.CountryName("AE"));
        Assert.Equal("United Kingdom", GlobalPayrollHubRules.CountryName("GB"));
    }

    [Fact]
    public void IsConfiguredStatus_SupportsApplied()
    {
        Assert.True(GlobalPayrollHubRules.IsConfiguredStatus("Applied"));
        Assert.False(GlobalPayrollHubRules.IsConfiguredStatus("NotConfigured"));
    }
}
