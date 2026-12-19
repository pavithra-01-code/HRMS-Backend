using System.Security.Cryptography;
using System.Text;

namespace Hrms.Services.Implementation.Recruitment;

/// <summary>Pure rules for the referral-linked candidate application. No database access.</summary>
public static class ReferralApplicationRules
{
    public const string InternalReferralSourceCode = "INTERNAL_REFERRAL";
    public const string InternalReferralSourceName = "Internal Referral";

    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static string HashToken(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value ?? ""));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string? PasswordProblem(string? password)
    {
        var value = password ?? "";
        if (value.Length < 8) return "Password must be at least 8 characters.";
        if (!value.Any(char.IsUpper)) return "Password must include an uppercase letter.";
        if (!value.Any(char.IsLower)) return "Password must include a lowercase letter.";
        if (!value.Any(char.IsDigit)) return "Password must include a number.";
        if (!value.Any(ch => !char.IsLetterOrDigit(ch))) return "Password must include a special character.";
        return null;
    }

    public static string LinkStatus(ReferralLinkInput input)
    {
        if (input.Submitted || input.LegacyApplication) return "Application submitted";
        if (input.Expired) return "Invitation expired";
        if (input.DraftStarted) return "Application in progress";
        if (input.HasInvitation && !input.EmailAccepted) return "Invitation not sent";
        if (input.HasInvitation) return "Invitation sent";
        return "Submitted";
    }

    public static IReadOnlyList<string> MissingRequiredAnswers(
        IEnumerable<ReferralQuestionCheck> questions,
        IReadOnlyDictionary<string, string?>? answers)
    {
        var map = answers ?? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        foreach (var question in questions)
        {
            if (!question.Required) continue;
            map.TryGetValue(question.Code, out var value);
            if (string.IsNullOrWhiteSpace(value))
                missing.Add(string.IsNullOrWhiteSpace(question.Prompt) ? question.Code : question.Prompt);
        }
        return missing;
    }

    public static decimal ExperienceYears(IEnumerable<(DateOnly? Start, DateOnly? End, bool Current)> jobs, DateOnly today)
    {
        DateOnly? earliest = null;
        DateOnly? latest = null;
        foreach (var job in jobs)
        {
            if (job.Start is null) continue;
            if (earliest is null || job.Start < earliest) earliest = job.Start;
            var end = job.Current || job.End is null ? today : job.End.Value;
            if (latest is null || end > latest) latest = end;
        }
        if (earliest is null || latest is null || latest < earliest) return 0;
        var days = latest.Value.DayNumber - earliest.Value.DayNumber;
        return Math.Round(Math.Max(0, days) / 365.25m, 1);
    }
}

public readonly record struct ReferralLinkInput(
    bool HasInvitation,
    bool EmailAccepted,
    bool Expired,
    bool DraftStarted,
    bool Submitted,
    bool LegacyApplication);

public readonly record struct ReferralQuestionCheck(string Code, string Prompt, bool Required);
