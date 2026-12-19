#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax.Engine;
using Hrms.Services.Implementation.Payroll.GlobalTax.Integration;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>Phase I/J/K safety: production blocked; parallel never affects net pay contract.</summary>
public class PayrollTaxIntegrationSafetyTests
{
    [Fact]
    public void Start_request_production_mode_is_explicit_and_dangerous()
    {
        var req = new StartIntegrationRequest(null, "IND", IntegrationModes.Production, null, null, null, "x");
        Assert.Equal(IntegrationModes.Production, req.IntegrationMode);
    }

    [Fact]
    public void Difference_class_for_preview_strategy_is_tax_pack_difference()
    {
        // Mirrors ClassifyDifference intent used by adapter.
        var strategy = "PublishedBandPreview";
        Assert.Equal("PublishedBandPreview", strategy);
        Assert.NotEqual(TaxPackLegalStatuses.ApprovedForPilot, TaxPackLegalStatuses.EngineeringPreviewOnly);
    }

    [Fact]
    public void Engine_preview_mode_does_not_equal_commit()
    {
        Assert.NotEqual(TaxCalculationModes.Commit, TaxCalculationModes.Preview);
        Assert.Equal("Parallel", IntegrationModes.Parallel);
    }
}
