namespace Hrms.Services.Implementation.Recruitment;

/// <summary>Stage and job-code rules shared by the ATS API and unit tests.</summary>
public static class AtsWorkflow
{
    public static readonly string[] DefaultStages =
    [
        "Applied", "Screening", "L1 Interview", "L2 Interview", "HR Interview", "Documents", "Offer", "Hired"
    ];

    public static bool CanMove(string? fromStage, string? toStage, IReadOnlyList<string>? stages)
    {
        var from = (fromStage ?? "").Trim();
        var to = (toStage ?? "").Trim();
        if (from.Length == 0 || to.Length == 0 || string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            return false;

        var pipeline = (stages is { Count: > 0 } ? stages : DefaultStages)
            .Where(stage => !string.IsNullOrWhiteSpace(stage))
            .Select(stage => stage.Trim())
            .ToArray();

        if (to.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            return !from.Equals("Hired", StringComparison.OrdinalIgnoreCase)
                && !from.Equals("Rejected", StringComparison.OrdinalIgnoreCase);

        if (to.Equals("On Hold", StringComparison.OrdinalIgnoreCase))
            return !from.Equals("Hired", StringComparison.OrdinalIgnoreCase)
                && !from.Equals("Rejected", StringComparison.OrdinalIgnoreCase)
                && !from.Equals("On Hold", StringComparison.OrdinalIgnoreCase);

        if (from.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            return false;

        if (from.Equals("On Hold", StringComparison.OrdinalIgnoreCase))
            return pipeline.Any(stage => stage.Equals(to, StringComparison.OrdinalIgnoreCase));

        var fromIndex = IndexOf(pipeline, from);
        var toIndex = IndexOf(pipeline, to);
        if (fromIndex < 0 || toIndex < 0) return false;
        return toIndex == fromIndex + 1;
    }

    public static string NextJobCode(string? prefix, int year, int sequence, int digits = 3)
    {
        var head = string.IsNullOrWhiteSpace(prefix) ? "JOB" : prefix.Trim().ToUpperInvariant();
        var width = digits is < 1 or > 6 ? 3 : digits;
        var number = Math.Max(1, sequence);
        return $"{head}-{year}-{number.ToString().PadLeft(width, '0')}";
    }

    public static bool IsDuplicateContact(string? email, string? phone, string? otherEmail, string? otherPhone)
    {
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(otherEmail)
            && email.Trim().Equals(otherEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;
        var left = Digits(phone);
        var right = Digits(otherPhone);
        return left.Length >= 8 && left == right;
    }

    static int IndexOf(IReadOnlyList<string> stages, string value)
    {
        for (var i = 0; i < stages.Count; i++)
        {
            if (stages[i].Equals(value, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    static string Digits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return new string(value.Where(char.IsDigit).ToArray());
    }
}
