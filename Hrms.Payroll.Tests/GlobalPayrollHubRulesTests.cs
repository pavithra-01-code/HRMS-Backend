using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollHubRulesTests
{
    [Fact]
    public void DeriveEntityConfigurationStatus_AllConfigured_IsConfigured()
    {
        var status = GlobalPayrollHubRules.DeriveEntityConfigurationStatus(
        [
            "Configured",
            "Applied",
            "Configured",
        ]);
        Assert.Equal("Configured", status);
    }

    [Fact]
    public void DeriveEntityConfigurationStatus_Mixed_IsInProgress()
    {
        var status = GlobalPayrollHubRules.DeriveEntityConfigurationStatus(
        [
            "Configured",
            "NotConfigured",
            "InProgress",
        ]);
        Assert.Equal("In Progress", status);
    }

    [Fact]
    public void DeriveEntityConfigurationStatus_Empty_IsNotConfigured()
    {
        var status = GlobalPayrollHubRules.DeriveEntityConfigurationStatus([]);
        Assert.Equal("NotConfigured", status);
    }

    [Fact]
    public void IsConfiguredStatus_AcceptsAppliedAndConfigured()
    {
        Assert.True(GlobalPayrollHubRules.IsConfiguredStatus("Configured"));
        Assert.True(GlobalPayrollHubRules.IsConfiguredStatus("Applied"));
        Assert.False(GlobalPayrollHubRules.IsConfiguredStatus("InProgress"));
        Assert.False(GlobalPayrollHubRules.IsConfiguredStatus("NotConfigured"));
    }
}
