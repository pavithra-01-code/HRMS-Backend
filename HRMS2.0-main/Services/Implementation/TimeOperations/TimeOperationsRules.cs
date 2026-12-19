namespace Hrms.Services.Implementation.TimeOperations;

public static class TimeOperationsRules
{
    public static readonly string[] Statuses =
    [
        "Present", "Absent", "Late", "HalfDay", "MissingCheckout", "EarlyCheckout",
        "OnLeave", "WorkFromHome", "OnPermission", "NightShift", "Holiday", "WeekOff"
    ];

    public static readonly string[] Sources = ["Manual", "Biometric", "Mobile", "Import"];

    public static readonly string[] PresentStatuses =
    [
        "Present", "WorkFromHome", "OnDuty", "Late", "HalfDay", "EarlyCheckout", "MissingCheckout", "NightShift"
    ];

    public static string NormalizeStatus(string? value)
    {
        var status = string.IsNullOrWhiteSpace(value) ? "Present" : value.Trim();
        return Statuses.Contains(status, StringComparer.OrdinalIgnoreCase)
            ? Statuses.First(item => item.Equals(status, StringComparison.OrdinalIgnoreCase))
            : throw new InvalidOperationException($"Status '{status}' is not allowed.");
    }

    public static string NormalizeSource(string? value)
    {
        var source = string.IsNullOrWhiteSpace(value) ? "Manual" : value.Trim();
        return Sources.Contains(source, StringComparer.OrdinalIgnoreCase)
            ? Sources.First(item => item.Equals(source, StringComparison.OrdinalIgnoreCase))
            : throw new InvalidOperationException($"Source '{source}' is not allowed.");
    }

    public static decimal? WorkHours(DateTime? checkIn, DateTime? checkOut, decimal? supplied)
    {
        if (supplied.HasValue) return Math.Round(supplied.Value, 2);
        if (checkIn is DateTime start && checkOut is DateTime end && end > start)
            return Math.Round((decimal)(end - start).TotalHours, 2);
        return null;
    }
}
