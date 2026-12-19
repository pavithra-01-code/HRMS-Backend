using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollRunDeskRulesTests
{
    [Theory]
    [InlineData("Monthly", "2026-11-01", "2026-11-30")]
    [InlineData("Monthly", "2026-02-01", "2026-02-28")]
    [InlineData("Monthly", "2026-11-15", "2026-12-14")]
    [InlineData("Monthly", "2026-11-10", "2026-11-20")] // partial month within one calendar month
    [InlineData("Weekly", "2026-11-02", "2026-11-08")]
    [InlineData("Biweekly", "2026-11-02", "2026-11-15")]
    [InlineData("Biweekly", "2026-11-02", "2026-11-17")]
    [InlineData("Semimonthly", "2026-11-01", "2026-11-15")]
    [InlineData("Semimonthly", "2026-11-16", "2026-11-30")]
    [InlineData("Semimonthly", "2026-02-16", "2026-02-28")]
    [InlineData("Custom", "2026-11-01", "2026-12-31")] // unknown frequency not validated
    public void ValidatePeriodForFrequency_AcceptsMatchingPeriods(string frequency, string start, string end)
    {
        var ex = Record.Exception(() => GlobalPayrollRunRules.ValidatePeriodForFrequency(
            frequency, DateOnly.Parse(start), DateOnly.Parse(end)));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("Monthly", "2026-11-01", "2026-12-31")] // ~2 months
    [InlineData("Weekly", "2026-11-01", "2026-11-30")]
    [InlineData("Weekly", "2026-11-01", "2026-11-03")]
    [InlineData("Biweekly", "2026-11-01", "2026-11-30")]
    [InlineData("Biweekly", "2026-11-01", "2026-11-07")]
    [InlineData("Semimonthly", "2026-11-01", "2026-11-22")]
    [InlineData("Semimonthly", "2026-11-20", "2026-12-05")]
    [InlineData("Semimonthly", "2026-11-05", "2026-11-15")]
    public void GetPeriodFrequencyError_FlagsClearMismatches(string frequency, string start, string end)
    {
        var error = GlobalPayrollRunRules.GetPeriodFrequencyError(
            frequency, DateOnly.Parse(start), DateOnly.Parse(end));
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidatePeriodForFrequency_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => GlobalPayrollRunRules.ValidatePeriodForFrequency(
            "Weekly", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void ValidatePeriodForFrequency_EndBeforeStart_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => GlobalPayrollRunRules.ValidatePeriodForFrequency(
            "Monthly", new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 1)));
    }

    [Theory]
    [InlineData("Fortnightly", "Biweekly")]
    [InlineData("bi-weekly", "Biweekly")]
    [InlineData("semi-monthly", "Semimonthly")]
    [InlineData("monthly", "Monthly")]
    [InlineData(null, "Monthly")]
    public void NormalizeFrequency_MapsAliases(string? input, string expected) =>
        Assert.Equal(expected, GlobalPayrollRunRules.NormalizeFrequency(input));

    [Theory]
    [InlineData("AttendanceFetched", false, true)]
    [InlineData("AttendanceApproved", false, true)]
    [InlineData("attendancefetched", false, true)]
    [InlineData("Draft", false, false)]
    [InlineData("Draft", true, false)]
    [InlineData("Processing", false, false)]
    [InlineData("HrVerified", false, false)]
    [InlineData("FinanceApproved", false, false)]
    [InlineData("Processing", true, true)]
    [InlineData("HrVerified", true, true)]
    [InlineData("FinanceApproved", true, true)]
    [InlineData("Locked", false, false)]
    [InlineData("Locked", true, false)]
    [InlineData("Released", false, false)]
    [InlineData("Released", true, false)]
    [InlineData(null, true, false)]
    public void IsRefreshAttendanceAllowed_MatchesLifecycleRules(
        string? status,
        bool allowControlledAdjustment,
        bool expected) =>
        Assert.Equal(expected, GlobalPayrollRunRules.IsRefreshAttendanceAllowed(status, allowControlledAdjustment));

    [Fact]
    public void AttendanceSnapshot_RoundTripsRevisionAndSelectionFields()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var selected = Guid.NewGuid();
        var snapshot = new GlobalPayrollRunAttendanceSnapshotDto
        {
            SnapshotVersion = "v2",
            Revision = 2,
            RevisionReason = "Late approvals",
            RevisedAt = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc),
            RevisedBy = 42,
            SelectedEmployeePublicIds = [selected],
            PriorSnapshotVersion = new GlobalPayrollRunAttendanceSnapshotDto { SnapshotVersion = "v1" },
        };

        var json = JsonSerializer.Serialize(snapshot, options);
        var parsed = JsonSerializer.Deserialize<GlobalPayrollRunAttendanceSnapshotDto>(json, options);

        Assert.NotNull(parsed);
        Assert.Equal(2, parsed!.Revision);
        Assert.Equal("Late approvals", parsed.RevisionReason);
        Assert.Equal(42, parsed.RevisedBy);
        Assert.Equal(selected, Assert.Single(parsed.SelectedEmployeePublicIds!));
        Assert.Equal("v1", parsed.PriorSnapshotVersion?.SnapshotVersion);
    }
}
