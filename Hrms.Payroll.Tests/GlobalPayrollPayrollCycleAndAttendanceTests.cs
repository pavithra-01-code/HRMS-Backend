using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollPayrollCycleAndAttendanceTests
{
    [Fact]
    public void CycleSettings_MergeIntoPolicyJson_PreservesUnknownKeys()
    {
        var existing = """{"legacyNote":"keep-me","other":{"x":1}}""";
        var settings = new GlobalPayrollPayrollCycleSettingsDto
        {
            Cycle =
            {
                Frequency = "Semimonthly",
                PeriodGenerationMethod = "FixedLength",
                SemimonthlySplitDay = 15,
            },
            Cutoffs =
            {
                Attendance = { Type = "DayOfMonth", DayOfMonth = 20 },
            },
            PayDate =
            {
                Type = "MonthEnd",
                WeekendAdjustment = "PreviousWorkingDay",
            },
        };

        var merged = GlobalPayrollPayrollCycleSettingsSerializer.MergeIntoPolicyJson(existing, settings);
        using var doc = System.Text.Json.JsonDocument.Parse(merged);
        Assert.Equal("keep-me", doc.RootElement.GetProperty("legacyNote").GetString());
        Assert.Equal("Semimonthly", doc.RootElement.GetProperty("cycle").GetProperty("frequency").GetString());
        Assert.Equal(20, doc.RootElement.GetProperty("cutoffs").GetProperty("attendance").GetProperty("dayOfMonth").GetInt32());
        Assert.Equal("MonthEnd", doc.RootElement.GetProperty("payDate").GetProperty("type").GetString());
    }

    [Fact]
    public void CycleSettings_ParseOrDefault_ReadsCamelCaseBag()
    {
        var json = """
            {
              "cycle": { "frequency": "Biweekly", "periodStartRule": "FixedDay" },
              "cutoffs": { "leave": { "type": "RelativeToPeriodEnd", "offsetDays": -2 } },
              "payDate": { "type": "FixedDay", "dayOfMonth": 28, "adjustmentDirection": "Backward" }
            }
            """;

        var parsed = GlobalPayrollPayrollCycleSettingsSerializer.ParseOrDefault(json);
        Assert.Equal("Biweekly", parsed.Cycle.Frequency);
        Assert.Equal("FixedDay", parsed.Cycle.PeriodStartRule);
        Assert.Equal("RelativeToPeriodEnd", parsed.Cutoffs.Leave.Type);
        Assert.Equal(-2, parsed.Cutoffs.Leave.OffsetDays);
        Assert.Equal(28, parsed.PayDate.DayOfMonth);
        Assert.Equal("Backward", parsed.PayDate.AdjustmentDirection);
    }

    [Fact]
    public void AttendanceResolver_ProjectSnapshot_Null_DoesNotInventDays()
    {
        var resolver = new GlobalPayrollAttendanceResolver(db: null!, scope: null!);
        var projected = resolver.ProjectSnapshot(null, fieldToVariableMap: null);
        Assert.Empty(projected);
        Assert.DoesNotContain(projected.Keys, k => k.Contains("WorkingDays", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AttendanceResolver_ProjectSnapshot_MapsApprovedFields()
    {
        var resolver = new GlobalPayrollAttendanceResolver(db: null!, scope: null!);
        var projected = resolver.ProjectSnapshot(
            new GlobalPayrollAttendanceSnapshotDto
            {
                WorkingDays = 22m,
                PresentDays = 20m,
                PaidLeave = 1m,
                UnpaidLeave = 0m,
                PayableDays = 21m,
                LopDays = 1m,
                OvertimeHours = 3.5m,
                HolidayHours = 0m,
                ExtraVariables = new Dictionary<string, decimal>
                {
                    ["Attendance.HolidayDays"] = 2m,
                },
            },
            fieldToVariableMap: null);

        Assert.Equal(22m, projected["Attendance.WorkingDays"]);
        Assert.Equal(20m, projected["Attendance.PresentDays"]);
        Assert.Equal(1m, projected["Attendance.PaidLeave"]);
        Assert.Equal(21m, projected["Attendance.PayableDays"]);
        Assert.Equal(1m, projected["Attendance.LopDays"]);
        Assert.Equal(3.5m, projected["Attendance.OvertimeHours"]);
        Assert.Equal(2m, projected["Attendance.HolidayDays"]);
        Assert.DoesNotContain(projected, kv => kv.Value == 26m || kv.Value == 30m);
    }

    [Fact]
    public async Task AttendanceResolver_ResolveAsync_NullSnapshot_ThrowsClearException()
    {
        var resolver = new GlobalPayrollAttendanceResolver(db: null!, scope: null!);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolver.ResolveAsync(1, null, snapshot: null, CancellationToken.None));
        Assert.Contains("does not invent", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
