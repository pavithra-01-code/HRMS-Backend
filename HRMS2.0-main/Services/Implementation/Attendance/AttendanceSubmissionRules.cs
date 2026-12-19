using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public static class AttendanceSubmissionTypes
{
    public static readonly string[] All = ["Regularization", "OnDuty", "WorkFromHome", "HourlyPermission"];

    public static string Normalize(string? value)
    {
        var compact = (value ?? "").Replace(" ", "", StringComparison.OrdinalIgnoreCase);
        if (AttendanceRequestValidation.IsWorkFromHome(value)) return "WorkFromHome";
        if (compact.Equals("OnDuty", StringComparison.OrdinalIgnoreCase)) return "OnDuty";
        if (compact.Equals("HourlyPermission", StringComparison.OrdinalIgnoreCase)) return "HourlyPermission";
        return "Regularization";
    }

    public static string Title(string type) => type switch
    {
        "OnDuty" => "On Duty",
        "WorkFromHome" => "Work From Home",
        "HourlyPermission" => "Hourly Permission",
        _ => "Regularization"
    };

    public static bool AllowsFuture(string type) => type != "Regularization";
}

public sealed record AttendanceRequestRuleDto(
    string RequestType,
    string Title,
    bool IsEnabled,
    bool AllowsFutureDates,
    int? BeforeValue,
    string? BeforeUnit,
    int? AfterDays,
    string? From,
    string? To);

public static class AttendanceSubmissionRules
{
    public static async Task<IReadOnlyList<AttendanceRequestRuleDto>> LoadAsync(
        HrmsDbContext db, long companyId, DateOnly today, CancellationToken cancellationToken)
    {
        var rows = await db.AttendanceRequestSettings.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        return AttendanceSubmissionTypes.All.Select(type =>
        {
            var row = rows.FirstOrDefault(item => item.RequestType == type);
            var enabled = row?.IsEnabled ?? true;
            var before = AttendanceSubmissionTypes.AllowsFuture(type) ? row?.BeforeValue : null;
            var after = row?.AfterDays;
            var (from, to) = Window(today, type, before, row?.BeforeUnit, after);
            return new AttendanceRequestRuleDto(
                type,
                AttendanceSubmissionTypes.Title(type),
                enabled,
                AttendanceSubmissionTypes.AllowsFuture(type),
                before,
                before is null ? null : row?.BeforeUnit ?? "Days",
                after,
                from?.ToString("yyyy-MM-dd"),
                to?.ToString("yyyy-MM-dd"));
        }).ToList();
    }

    public static void EnsureAllowed(IReadOnlyList<AttendanceRequestRuleDto> rules, string? requestType, DateOnly date)
    {
        var type = AttendanceSubmissionTypes.Normalize(requestType);
        var rule = rules.First(item => item.RequestType == type);
        if (!rule.IsEnabled)
            throw new ProfileRuleException($"{rule.Title} requests are hidden by attendance submission settings.");
        if (rule.From is not null && date < DateOnly.Parse(rule.From))
            throw new ProfileRuleException($"{rule.Title} cannot be applied before {rule.From}.");
        if (rule.To is not null && date > DateOnly.Parse(rule.To))
            throw new ProfileRuleException($"{rule.Title} cannot be applied after {rule.To}.");
    }

    static (DateOnly? From, DateOnly? To) Window(DateOnly today, string type, int? before, string? unit, int? after)
    {
        DateOnly? from = null;
        DateOnly? to = null;
        if (after is int grace)
            from = AddWorkingDays(today, -Math.Max(0, grace));
        if (!AttendanceSubmissionTypes.AllowsFuture(type))
            to = today;
        else if (before is int notice)
        {
            var days = string.Equals(unit, "Hours", StringComparison.OrdinalIgnoreCase)
                ? Math.Max(1, notice / 8)
                : notice;
            to = AddWorkingDays(today, days);
        }
        if (after is < 0)
            to = AddWorkingDays(today, after.Value);
        return (from, to);
    }

    static DateOnly AddWorkingDays(DateOnly start, int days)
    {
        var step = days < 0 ? -1 : 1;
        var left = Math.Abs(days);
        var cursor = start;
        while (left > 0)
        {
            cursor = cursor.AddDays(step);
            if (cursor.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                left--;
        }
        return cursor;
    }
}
