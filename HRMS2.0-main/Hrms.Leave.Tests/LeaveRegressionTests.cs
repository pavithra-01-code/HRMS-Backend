using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Leave;
using Xunit;

namespace Hrms.Leave.Tests;

public class LeaveRegressionTests
{
    [Fact]
    public void Policy_year_mapping_and_conflicts_follow_the_sync_rules()
    {
        Assert.True(LeaveAssignmentRules.CoversYear(2026, 2026));
        Assert.False(LeaveAssignmentRules.CoversYear(2026, 2027));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Company", null, null, null, null, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Department", null, null, 8, null, "Full-time", 4, 8, 14));
        Assert.False(LeaveAssignmentRules.Matches(1, 1, "Department", null, null, 9, null, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Employee", null, null, null, 14, "Full-time", 4, 8, 14));
        Assert.False(LeaveAssignmentRules.Matches(1, 2, "Employee", null, null, null, 14, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "EmploymentType", "Full-time", null, null, null, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Branch", null, 4, null, null, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.SameTarget("Department", null, null, 8, null, "Department", null, null, 8, null));
        Assert.False(LeaveAssignmentRules.SameTarget("Department", null, null, 8, null, "Employee", null, null, null, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Company", null, null, null, null, "Full-time", 4, 8, 14));
        Assert.True(LeaveAssignmentRules.Matches(1, 1, "Employee", null, null, null, 14, "Full-time", 4, 8, 14));
    }

    [Fact]
    public void Balance_reconciles_opening_accrual_use_and_reversal()
    {
        Assert.Equal(12m, LeaveAssignmentRules.Remaining(12, 0, 0));
        Assert.Equal(13m, LeaveAssignmentRules.Remaining(12, 1, 0));
        Assert.Equal(10m, LeaveAssignmentRules.Remaining(12, 1, 3));
        Assert.Equal(12m, LeaveAssignmentRules.Remaining(12, 1, 1));
        Assert.Equal(14m, LeaveAssignmentRules.Remaining(12, 3, 1));
    }

    [Fact]
    public void Applications_enforce_draft_limits_half_days_and_attachments()
    {
        var today = new DateOnly(2026, 11, 6);
        var reason = LeaveRequestRules.Validate(
            today.AddDays(3), today.AddDays(5), false, null, true, "Family function",
            false, false, false, true, null, 4, true, today, false);
        Assert.Equal("Family function", reason);
        Assert.Equal(3m, LeaveRequestRules.TotalDays(false, today.AddDays(3), today.AddDays(5)));
        Assert.Equal(0.5m, LeaveRequestRules.TotalDays(true, today, today));
        LeaveRequestRules.EnsurePending("Pending", "edit");
        Assert.Throws<ProfileRuleException>(() => LeaveRequestRules.EnsurePending("Approved", "cancel"));
        Assert.Throws<ProfileRuleException>(() => LeaveRequestRules.EnsurePending("Approved", "review"));
        Assert.Throws<ProfileRuleException>(() => LeaveRequestRules.Validate(
            today, today.AddDays(1), true, "FirstHalf", false, "Clinic visit",
            false, false, false, true, null, 4, true, today, false));
        Assert.Throws<ProfileRuleException>(() => LeaveRequestRules.Validate(
            today, today, false, null, false, "Clinic visit",
            true, false, false, true, null, 4, true, today, false));
        Assert.Throws<ProfileRuleException>(() => LeaveRequestRules.Validate(
            today, today, false, null, false, "Clinic visit",
            false, false, false, true, null, 4, true, today, true));
    }

    [Fact]
    public void Lop_days_ignore_paid_and_weekly_off_flags()
    {
        Assert.Equal(0m, LeaveRequestRules.LopDays(true, false, 2));
        Assert.Equal(0m, LeaveRequestRules.LopDays(false, true, 2));
        Assert.Equal(2m, LeaveRequestRules.LopDays(false, false, 2));
    }

    [Fact]
    public void Leave_reads_stay_inside_the_caller_company_and_team()
    {
        Assert.True(LeaveRequestRules.CanRead(1, 1, 10, 10, false, false));
        Assert.True(LeaveRequestRules.CanRead(1, 1, 10, 11, false, true));
        Assert.True(LeaveRequestRules.CanRead(1, 1, 10, 11, true, false));
        Assert.False(LeaveRequestRules.CanRead(1, 1, 10, 11, false, false));
        Assert.False(LeaveRequestRules.CanRead(1, 2, 10, 10, true, true));
    }
}
