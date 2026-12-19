using System.Net.Mail;
using System.Text.RegularExpressions;
using Hrms.Models.Employees;

namespace Hrms.Services.Implementation.Employees;

static partial class ProfileRules
{
    static readonly Regex Aadhaar = AadhaarRegex();
    static readonly Regex Pan = PanRegex();
    static readonly Regex Uan = UanRegex();
    static readonly Regex Passport = PassportRegex();
    static readonly Regex Visa = VisaRegex();
    static readonly Regex Language = LanguageRegex();
    static readonly Regex Phone = PhoneRegex();
    static readonly Regex Email = EmailRegex();

    public static string RequiredName(string? value, string label, int max, int min)
    {
        var text = Optional(value, max, label) ?? throw new ProfileRuleException($"{label} is required.");
        if (text.Length < min) throw new ProfileRuleException($"{label} is too short.");
        return text;
    }

    public static string? Optional(string? value, int max, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > max) throw new ProfileRuleException($"{label} must be {max} characters or fewer.");
        return text;
    }

    public static string? OptionalEmail(string? value, int max, string label)
    {
        var text = Optional(value, max, label);
        if (text is null) return null;
        if (!Email.IsMatch(text) || !MailAddress.TryCreate(text, out _))
            throw new ProfileRuleException($"Enter a valid {label.ToLowerInvariant()}.");
        return text;
    }

    public static string? OneOf(string? value, IReadOnlyList<string> allowed, string label)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0) return null;
        var match = allowed.FirstOrDefault(x => x.Equals(text, StringComparison.OrdinalIgnoreCase));
        if (match is null || match.Length == 0) throw new ProfileRuleException($"{label} is not a supported value.");
        return match;
    }

    /// <summary>Standard ABO types, "Other", or free text up to 50 characters.</summary>
    public static string? BloodGroup(string? value)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0) return null;
        string[] standard = ["A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-", "Other"];
        var match = standard.FirstOrDefault(item => item.Equals(text, StringComparison.OrdinalIgnoreCase));
        if (match is not null) return match;
        if (text.Length > 50) throw new ProfileRuleException("Blood group must be 50 characters or fewer.");
        return text;
    }

    public static bool IsMasked(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Contains('•');

    public static string? PlainOrMasked(string? value) => value?.Trim();

    public static void ValidateIdentity(SaveIdentityDto dto)
    {
        Check(dto.AadhaarNumber, Aadhaar, "Aadhaar must be a 12-digit number.");
        Check(dto.PanNumber?.ToUpperInvariant(), Pan, "PAN must be in format ABCDE1234F.");
        Check(dto.UanNumber, Uan, "UAN must be a 12-digit number.");
        Check(dto.PassportNumber?.ToUpperInvariant(), Passport, "Passport number must be in a valid format like A1234567.");
        Check(dto.VisaNumber?.ToUpperInvariant(), Visa, "Visa number can contain only letters, numbers, slash, and hyphen.");
        if (dto.PassportIssueDate is DateOnly issued && dto.PassportExpiryDate is DateOnly expiry && expiry <= issued)
            throw new ProfileRuleException("Passport expiry date must be later than passport issue date.");
        if (dto.VisaExpiryDate is DateOnly visaExpiry && dto.PassportIssueDate is DateOnly passportIssued && visaExpiry <= passportIssued)
            throw new ProfileRuleException("Visa expiry date must be later than passport issue date.");
        foreach (var language in dto.Languages ?? [])
        {
            if (string.IsNullOrWhiteSpace(language.Name)) continue;
            ValidateLanguageName(language.Name.Trim());
        }
    }

    public static void ValidateLanguageName(string name)
    {
        if (!Language.IsMatch(name))
            throw new ProfileRuleException("Language name should contain only letters and valid separators.");
    }

    public static LanguageDto ParseLanguage(string name, string? proficiency)
    {
        var skills = (proficiency ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToLowerInvariant())
            .ToHashSet();
        return new LanguageDto(name, skills.Contains("read"), skills.Contains("write"), skills.Contains("speak"));
    }

    public static string? FormatProficiency(LanguageDto language)
    {
        var skills = new List<string>();
        if (language.Read) skills.Add("Read");
        if (language.Write) skills.Add("Write");
        if (language.Speak) skills.Add("Speak");
        return skills.Count == 0 ? null : string.Join(", ", skills);
    }

    public static void Require(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ProfileRuleException($"{label} is required.");
    }

    public static void DateOrder(DateOnly? start, DateOnly? end, string message)
    {
        if (start.HasValue && end.HasValue && end < start)
            throw new ProfileRuleException(message);
    }

    public static void PhoneDigits(string? value, string label, bool required)
    {
        var digits = new string((value ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            if (required) throw new ProfileRuleException($"{label} is required.");
            return;
        }
        if (!Phone.IsMatch(digits)) throw new ProfileRuleException($"{label} must contain 10 to 15 digits only.");
    }

    public static void Years(int? years)
    {
        if (years is < 0) throw new ProfileRuleException("Years known must be a valid positive number.");
    }

    static void Check(string? value, Regex pattern, string message)
    {
        if (IsMasked(value) || string.IsNullOrWhiteSpace(value)) return;
        if (!pattern.IsMatch(value.Trim())) throw new ProfileRuleException(message);
    }

    [GeneratedRegex(@"^\d{12}$")]
    private static partial Regex AadhaarRegex();

    [GeneratedRegex(@"^[A-Z]{5}\d{4}[A-Z]$", RegexOptions.IgnoreCase)]
    private static partial Regex PanRegex();

    [GeneratedRegex(@"^\d{12}$")]
    private static partial Regex UanRegex();

    [GeneratedRegex(@"^[A-Z][0-9]{7}$", RegexOptions.IgnoreCase)]
    private static partial Regex PassportRegex();

    [GeneratedRegex(@"^[A-Z0-9/-]{3,20}$", RegexOptions.IgnoreCase)]
    private static partial Regex VisaRegex();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z\s.\-]{1,49}$")]
    private static partial Regex LanguageRegex();

    [GeneratedRegex(@"^\d{10,15}$")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailRegex();
}
