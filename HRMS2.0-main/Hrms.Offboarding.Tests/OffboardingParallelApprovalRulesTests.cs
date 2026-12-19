using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class OffboardingParallelApprovalRulesTests
{
    [Fact]
    public void Overall_stays_awaiting_until_all_three_approve()
    {
        var slots = new[]
        {
            (OffboardingParallelApprovalRules.RoleReportingManager, OffboardingParallelApprovalRules.StatusApproved),
            (OffboardingParallelApprovalRules.RoleDepartmentHead, OffboardingParallelApprovalRules.StatusPending),
            (OffboardingParallelApprovalRules.RoleHrApprover, OffboardingParallelApprovalRules.StatusPending),
        };
        Assert.Equal(
            OffboardingParallelApprovalRules.OverallAwaiting,
            OffboardingParallelApprovalRules.AggregateOverallStatus(slots));
    }

    [Fact]
    public void Overall_approved_only_when_all_three_approved()
    {
        var slots = new[]
        {
            (OffboardingParallelApprovalRules.RoleReportingManager, OffboardingParallelApprovalRules.StatusApproved),
            (OffboardingParallelApprovalRules.RoleDepartmentHead, OffboardingParallelApprovalRules.StatusApproved),
            (OffboardingParallelApprovalRules.RoleHrApprover, OffboardingParallelApprovalRules.StatusApproved),
        };
        Assert.Equal(
            OffboardingParallelApprovalRules.OverallApproved,
            OffboardingParallelApprovalRules.AggregateOverallStatus(slots));
    }

    [Fact]
    public void Any_rejection_sets_overall_rejected()
    {
        var slots = new[]
        {
            (OffboardingParallelApprovalRules.RoleReportingManager, OffboardingParallelApprovalRules.StatusApproved),
            (OffboardingParallelApprovalRules.RoleDepartmentHead, OffboardingParallelApprovalRules.StatusRejected),
            (OffboardingParallelApprovalRules.RoleHrApprover, OffboardingParallelApprovalRules.StatusPending),
        };
        Assert.Equal(
            OffboardingParallelApprovalRules.OverallRejected,
            OffboardingParallelApprovalRules.AggregateOverallStatus(slots));
    }

    [Fact]
    public void Config_required_blocks_approved()
    {
        var slots = new[]
        {
            (OffboardingParallelApprovalRules.RoleReportingManager, OffboardingParallelApprovalRules.StatusApproved),
            (OffboardingParallelApprovalRules.RoleDepartmentHead, OffboardingParallelApprovalRules.StatusConfigRequired),
            (OffboardingParallelApprovalRules.RoleHrApprover, OffboardingParallelApprovalRules.StatusApproved),
        };
        Assert.Equal(
            OffboardingParallelApprovalRules.OverallConfigRequired,
            OffboardingParallelApprovalRules.AggregateOverallStatus(slots));
    }
}
