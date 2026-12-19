#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public static class GlobalPayrollCountryPackRules
{
    public static readonly string[] ConfigSections =
    [
        "PayrollCalendarDefaults",
        "ComponentTemplates",
        "FormulaTemplates",
        "StatutoryTemplates",
        "PayrollPolicyTemplates",
        "SalaryStructureTemplates",
        "PayslipTemplates",
        "JurisdictionConfiguration",
    ];

    public static readonly IReadOnlyDictionary<string, (string Title, string Description)> SectionMeta =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["PayrollCalendarDefaults"] = ("Payroll Calendar Defaults", "Pay frequency, period and working-day defaults"),
            ["ComponentTemplates"] = ("Component Templates", "Earnings, deductions and employer contribution templates"),
            ["FormulaTemplates"] = ("Formula Templates", "Component calculation formula templates"),
            ["StatutoryTemplates"] = ("Statutory Templates", "Country statutory rule templates (not legal certification)"),
            ["PayrollPolicyTemplates"] = ("Payroll Policy Templates", "LOP, rounding, proration and approval defaults"),
            ["SalaryStructureTemplates"] = ("Salary Structure Templates", "Gross split and structure templates"),
            ["PayslipTemplates"] = ("Payslip Templates", "Payslip layout and content templates"),
            ["JurisdictionConfiguration"] = ("Jurisdiction Configuration", "Jurisdiction and tax-authority routing defaults"),
        };

    public static readonly IReadOnlyDictionary<string, CountryPackDefaults> Catalog =
        new Dictionary<string, CountryPackDefaults>(StringComparer.OrdinalIgnoreCase)
        {
            ["IN"] = new("India", "Asia", "INR", 2, "Asia/Kolkata", "April-March", "Monthly", "Monday"),
            ["US"] = new("United States", "Americas", "USD", 2, "America/New_York", "January-December", "BiWeekly", "Sunday"),
            ["GB"] = new("United Kingdom", "Europe", "GBP", 2, "Europe/London", "April-March", "Monthly", "Monday"),
            ["AE"] = new("United Arab Emirates", "Middle East", "AED", 2, "Asia/Dubai", "January-December", "Monthly", "Sunday"),
            ["LK"] = new("Sri Lanka", "Asia", "LKR", 2, "Asia/Colombo", "January-December", "Monthly", "Monday"),
            ["SG"] = new("Singapore", "Asia", "SGD", 2, "Asia/Singapore", "January-December", "Monthly", "Monday"),
            ["CA"] = new("Canada", "Americas", "CAD", 2, "America/Toronto", "January-December", "BiWeekly", "Sunday"),
            ["AU"] = new("Australia", "Oceania", "AUD", 2, "Australia/Sydney", "July-June", "Monthly", "Monday"),
        };

    public static bool IsConfigured(string? status) =>
        string.Equals(status, "Configured", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Applied", StringComparison.OrdinalIgnoreCase);

    public static bool IsPublishedLike(string? status) =>
        string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);

    public static bool IsEditableVersion(string? status) =>
        string.Equals(status, "Draft", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Validation", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Review", StringComparison.OrdinalIgnoreCase);

    public static string NextVersionLabel(IEnumerable<string> existing)
    {
        var maxMajor = 0;
        var maxMinor = 0;
        foreach (var label in existing)
        {
            var raw = label.Trim().TrimStart('v', 'V');
            var parts = raw.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 1 && int.TryParse(parts[0], out var major))
            {
                var minor = parts.Length >= 2 && int.TryParse(parts[1], out var m) ? m : 0;
                if (major > maxMajor || (major == maxMajor && minor > maxMinor))
                {
                    maxMajor = major;
                    maxMinor = minor;
                }
            }
        }

        if (maxMajor == 0 && maxMinor == 0 && !existing.Any())
            return "v1.0";
        return $"v{maxMajor}.{maxMinor + 1}";
    }

    public readonly record struct CountryPackDefaults(
        string CountryName,
        string Region,
        string Currency,
        int Precision,
        string TimeZone,
        string FinancialYear,
        string Frequency,
        string WeekStart);
}
