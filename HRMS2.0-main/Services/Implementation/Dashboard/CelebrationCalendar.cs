namespace Hrms.Services.Implementation.Dashboard;

public static class CelebrationCalendar
{
    public const string Birthday = "Birthday";
    public const string WorkAnniversary = "WorkAnniversary";
    public const string BirthdayWish = "BirthdayWish";
    public const string AnniversaryWish = "WorkAnniversaryWish";

    public static bool IsPlausibleBirthday(DateOnly? dateOfBirth, DateOnly today)
    {
        if (dateOfBirth is not DateOnly date || date >= today) return false;
        var age = today.Year - date.Year;
        if (date > today.AddYears(-age)) age--;
        return age is >= 16 and <= 75;
    }

    public static bool IsPlausibleJoinDate(DateOnly joinDate, DateOnly today) =>
        joinDate != default && joinDate.Year >= 1990 && joinDate <= today && today.Year - joinDate.Year <= 50;

    public static DateOnly NextOccurrence(DateOnly source, DateOnly today)
    {
        var candidate = SafeDate(today.Year, source.Month, source.Day);
        return candidate < today ? SafeDate(today.Year + 1, source.Month, source.Day) : candidate;
    }

    public static string EventId(string kind, Guid employeeId, DateOnly eventDate) =>
        $"{kind}:{employeeId:D}:{eventDate:yyyy-MM-dd}";

    public static bool IsKnownKind(string? kind) =>
        string.Equals(kind, Birthday, StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, WorkAnniversary, StringComparison.OrdinalIgnoreCase);

    public static string NormalizeKind(string kind) =>
        string.Equals(kind, WorkAnniversary, StringComparison.OrdinalIgnoreCase) ? WorkAnniversary : Birthday;

    public static string TriggerCode(string kind) =>
        NormalizeKind(kind) == WorkAnniversary ? AnniversaryWish : BirthdayWish;

    public static string DefaultGreeting(string kind, string firstName, int years)
    {
        var name = string.IsNullOrWhiteSpace(firstName) ? "there" : firstName.Trim();
        if (NormalizeKind(kind) == WorkAnniversary)
        {
            return years <= 0
                ? $"Welcome to the team, {name}! Wishing you a great start with us."
                : $"Happy Work Anniversary, {name}! Thank you for {years} {(years == 1 ? "year" : "years")} with us. Here's to many more.";
        }

        return $"Happy Birthday, {name}! Wishing you a wonderful year ahead. Thank you for being part of our team.";
    }

    public static string EmailSubject(string kind, string firstName, int years)
    {
        var name = string.IsNullOrWhiteSpace(firstName) ? "there" : firstName.Trim();
        if (NormalizeKind(kind) == WorkAnniversary)
            return years <= 0 ? $"Welcome to the team, {name}" : $"Happy Work Anniversary, {name}";
        return $"Happy Birthday, {name}";
    }

    public static string EmailHtml(string subject, string greeting, string senderName) =>
        $"""
        <div style="font-family:Segoe UI,Arial,sans-serif;max-width:560px;line-height:1.5;color:#1f2937">
          <h2 style="margin:0 0 12px;font-size:20px">{System.Net.WebUtility.HtmlEncode(subject)}</h2>
          <p style="white-space:pre-wrap">{System.Net.WebUtility.HtmlEncode(greeting)}</p>
          <p style="margin-top:24px;color:#6b7280">Sent by {System.Net.WebUtility.HtmlEncode(senderName)} from HRMS</p>
        </div>
        """;

    static DateOnly SafeDate(int year, int month, int day) =>
        new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
}
