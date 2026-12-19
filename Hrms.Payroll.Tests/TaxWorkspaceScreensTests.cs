using Hrms.Models.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Global Tax Configuration workspace screen registry — isolated from India TDS V1.
/// </summary>
public class TaxWorkspaceScreensTests
{
    [Fact]
    public void Configuration_has_six_screens()
    {
        Assert.Equal(6, TaxWorkspaceScreens.Configuration.Length);
        Assert.Contains("CountryRules", TaxWorkspaceScreens.Configuration);
        Assert.Contains("TaxTemplates", TaxWorkspaceScreens.Configuration);
        Assert.Contains("GovernmentUpdates", TaxWorkspaceScreens.Configuration);
        Assert.Contains("TaxMapping", TaxWorkspaceScreens.Configuration);
        Assert.Contains("Assignments", TaxWorkspaceScreens.Configuration);
        Assert.Contains("AuditTrail", TaxWorkspaceScreens.Configuration);
    }

    [Fact]
    public void Setup_has_nine_screens()
    {
        Assert.Equal(9, TaxWorkspaceScreens.Setup.Length);
        Assert.Contains("CountryTaxIdentity", TaxWorkspaceScreens.Setup);
        Assert.Contains("Applicability", TaxWorkspaceScreens.Setup);
        Assert.Contains("TaxableEarnings", TaxWorkspaceScreens.Setup);
        Assert.Contains("CalculationMethod", TaxWorkspaceScreens.Setup);
        Assert.Contains("TaxBandsRates", TaxWorkspaceScreens.Setup);
        Assert.Contains("ReliefsDeclaration", TaxWorkspaceScreens.Setup);
        Assert.Contains("PayrollFrequency", TaxWorkspaceScreens.Setup);
        Assert.Contains("ComplianceReporting", TaxWorkspaceScreens.Setup);
        Assert.Contains("VersionAudit", TaxWorkspaceScreens.Setup);
    }

    [Theory]
    [InlineData("CountryRules", "Configuration")]
    [InlineData("TaxBandsRates", "Setup")]
    [InlineData("AuditTrail", "Configuration")]
    [InlineData("VersionAudit", "Setup")]
    public void ModuleOf_maps_known_screens(string screen, string module)
    {
        Assert.True(TaxWorkspaceScreens.IsKnown(screen));
        Assert.Equal(module, TaxWorkspaceScreens.ModuleOf(screen));
    }

    [Fact]
    public void Unknown_screen_is_rejected()
    {
        Assert.False(TaxWorkspaceScreens.IsKnown("LegacyIndiaTds"));
        Assert.False(TaxWorkspaceScreens.IsKnown("PayrollStatutoryRule"));
    }
}
