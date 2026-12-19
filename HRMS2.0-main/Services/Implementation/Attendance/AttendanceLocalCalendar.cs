using System.Globalization;

namespace Hrms.Services.Implementation.Attendance;

internal static class AttendanceLocalCalendar
{
    public const string DefaultTimeZoneId = "India Standard Time";

    public static DateOnly TodayForCompany(string? timeZoneId)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ResolveTimeZone(timeZoneId));
        return DateOnly.FromDateTime(local);
    }

    public static DateTime ToCompanyLocal(DateTime value, string? timeZoneId)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
        return TimeZoneInfo.ConvertTimeFromUtc(utc, ResolveTimeZone(timeZoneId));
    }

    public static string? Clock24(DateTime? value, string? timeZoneId)
    {
        if (value is null) return null;
        return ToCompanyLocal(value.Value, timeZoneId).ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId.Trim();
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            if (id.Equals("Asia/Kolkata", StringComparison.OrdinalIgnoreCase))
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"); }
                catch (TimeZoneNotFoundException) { /* fall through */ }
            }
        }
        catch (InvalidTimeZoneException)
        {
            /* fall through */
        }

        try { return TimeZoneInfo.FindSystemTimeZoneById(DefaultTimeZoneId); }
        catch
        {
            return TimeZoneInfo.Utc;
        }
    }
}
