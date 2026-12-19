#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollMultiCountryStatutoryTests
{
    static GlobalPayrollStatutoryAdapterResolver CreateResolver() =>
        new(
        [
            new IndiaStatutoryAdapter(),
            new UsStatutoryAdapter(),
            new UaeStatutoryAdapter(),
            new UkStatutoryAdapter(),
            new SriLankaStatutoryAdapter(),
        ]);

    [Theory]
    [InlineData("IN", typeof(IndiaStatutoryAdapter))]
    [InlineData("US", typeof(UsStatutoryAdapter))]
    [InlineData("AE", typeof(UaeStatutoryAdapter))]
    [InlineData("GB", typeof(UkStatutoryAdapter))]
    [InlineData("UK", typeof(UkStatutoryAdapter))]
    [InlineData("LK", typeof(SriLankaStatutoryAdapter))]
    public void Resolve_KnownCountry_ReturnsAdapter(string country, Type expectedType)
    {
        var resolver = CreateResolver();
        var adapter = resolver.Resolve(country);
        Assert.IsType(expectedType, adapter);
    }

    [Fact]
    public void Resolve_UnknownCountry_Throws()
    {
        var resolver = CreateResolver();
        var ex = Assert.Throws<InvalidOperationException>(() => resolver.Resolve("XX"));
        Assert.Contains("XX", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_EmptyRegistry_FailClosed_Throws()
    {
        var resolver = new GlobalPayrollStatutoryAdapterResolver([]);
        Assert.Throws<InvalidOperationException>(() => resolver.Resolve("IN"));
    }

    [Theory]
    [InlineData("IN", "PF-IN", 50000, 1800, 1800)]
    [InlineData("US", "SS-US", 10000, 620, 620)]
    [InlineData("AE", "GPSSA-AE", 10000, 500, 1250)]
    [InlineData("GB", "NI-EE-GB", 5000, 316.16, 0)]
    [InlineData("LK", "EPF-LK", 100000, 8000, 12000)]
    public void Simulate_CountryRuleCodes_ProduceDemoContributions(
        string country,
        string ruleCode,
        decimal gross,
        decimal expectedEmployee,
        decimal expectedEmployer)
    {
        var resolver = CreateResolver();
        var adapter = resolver.Resolve(country);
        var result = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = country,
            RuleCode = ruleCode,
            GrossWage = gross,
        });

        Assert.Equal(expectedEmployee, result.EmployeeContribution);
        Assert.Equal(expectedEmployer, result.EmployerContribution);
        Assert.Contains("not legally certified", result.Disclaimer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Simulate_UkPaye_UsesProgressiveDemo()
    {
        var adapter = new UkStatutoryAdapter();
        var result = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "GB",
            RuleCode = "PAYE-GB",
            GrossWage = 6000m,
        });

        Assert.True(result.EmployeeContribution > 0);
        Assert.Equal(0m, result.EmployerContribution);
    }

    [Fact]
    public void Simulate_LkApit_UsesProgressiveDemo()
    {
        var adapter = new SriLankaStatutoryAdapter();
        var result = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "LK",
            RuleCode = "APIT-LK",
            GrossWage = 200000m,
        });

        Assert.True(result.EmployeeContribution > 0);
    }
}