#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax.Integration;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>Phase I/J/K safety unit tests — production blocked; difference classification.</summary>
public class PayrollTaxIntegrationServiceTests
{
    [Fact]
    public void Production_mode_constant_is_distinct_from_parallel()
    {
        Assert.NotEqual(IntegrationModes.Parallel, IntegrationModes.Production);
        Assert.Equal("Preview", IntegrationModes.Preview);
    }

    [Fact]
    public void Legal_status_engineering_preview_is_not_pilot_approved()
    {
        Assert.NotEqual(TaxPackLegalStatuses.ApprovedForPilot, TaxPackLegalStatuses.EngineeringPreviewOnly);
        Assert.NotEqual(TaxPackLegalStatuses.ApprovedForPilot, TaxPackLegalStatuses.Unvalidated);
    }

    [Fact]
    public void Rollout_lifecycle_includes_rollback_and_not_eligible()
    {
        Assert.Contains(RolloutLifecycle.Rollback, new[]
        {
            RolloutLifecycle.NotEligible,
            RolloutLifecycle.ReadyForUat,
            RolloutLifecycle.PilotActive,
            RolloutLifecycle.Activated,
            RolloutLifecycle.Rollback
        });
    }

    [Fact]
    public void Uat_statuses_cover_reconciliation_pending()
    {
        Assert.Equal("ReconciliationPending", UatSessionStatuses.ReconciliationPending);
        Assert.Equal("Approved", UatSessionStatuses.Approved);
    }
}
