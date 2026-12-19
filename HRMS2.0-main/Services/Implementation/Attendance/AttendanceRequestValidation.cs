namespace Hrms.Services.Implementation.Attendance;

public static class AttendanceRequestValidation
{
    public static string NormalizeRegularizationType(string? regularizationType)
    {
        var text = (regularizationType ?? string.Empty).Trim();
        var compact = text.Replace(" ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("-", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("_", string.Empty, StringComparison.OrdinalIgnoreCase);

        if (compact.Equals("WFH", StringComparison.OrdinalIgnoreCase)
            || compact.Equals("WorkFromHome", StringComparison.OrdinalIgnoreCase))
            return "WorkFromHome";

        if (compact.Equals("OnDuty", StringComparison.OrdinalIgnoreCase))
            return "OnDuty";

        if (compact.Equals("HourlyPermission", StringComparison.OrdinalIgnoreCase))
            return "HourlyPermission";

        return text;
    }

    public static bool IsWorkFromHome(string? regularizationType) =>
        string.Equals(NormalizeRegularizationType(regularizationType), "WorkFromHome", StringComparison.OrdinalIgnoreCase);
}
