#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public static class GlobalPayrollHubRules
{
    public static readonly string[] MandatorySections =
    [
        "CountryPack",
        "PayrollCalendar",
        "Components",
        "FormulaBuilder",
        "SalaryStructures",
        "StatutoryRules",
        "PayrollPolicies",
        "PayslipTemplate",
    ];

    public static readonly IReadOnlyDictionary<string, (string Title, string Description)> SectionMeta =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["CountryPack"] = ("Country Pack", "Selected country pack and version"),
            ["PayrollCalendar"] = ("Payroll Calendar", "Pay frequency, period and working days"),
            ["Components"] = ("Components", "Earnings, deductions and employer contributions"),
            ["FormulaBuilder"] = ("Formula Builder", "Component calculation rules"),
            ["SalaryStructures"] = ("Salary Structures", "Gross salary splits and structure templates"),
            ["StatutoryRules"] = ("Statutory Rules", "Country-specific statutory configuration"),
            ["PayrollPolicies"] = ("Payroll Policies", "LOP, rounding, proration and approvals"),
            ["PayslipTemplate"] = ("Payslip Template", "Payslip design and content"),
        };

    public static readonly IReadOnlyDictionary<string, (string Name, string Currency, string TimeZone)> Countries =
        new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["IN"] = ("India", "INR", "Asia/Kolkata"),
            ["US"] = ("United States", "USD", "America/New_York"),
            ["AE"] = ("United Arab Emirates", "AED", "Asia/Dubai"),
            ["GB"] = ("United Kingdom", "GBP", "Europe/London"),
            ["LK"] = ("Sri Lanka", "LKR", "Asia/Colombo"),
            ["SG"] = ("Singapore", "SGD", "Asia/Singapore"),
            ["CA"] = ("Canada", "CAD", "America/Toronto"),
            ["AU"] = ("Australia", "AUD", "Australia/Sydney"),
        };

    public static bool IsConfiguredStatus(string? status) =>
        string.Equals(status, "Configured", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Applied", StringComparison.OrdinalIgnoreCase);

    public static string DeriveEntityConfigurationStatus(IEnumerable<string> sectionStatuses)
    {
        var list = sectionStatuses.ToList();
        if (list.Count == 0) return "NotConfigured";
        if (list.All(IsConfiguredStatus)) return "Configured";
        if (list.Any(IsConfiguredStatus)
            || list.Any(s => string.Equals(s, "InProgress", StringComparison.OrdinalIgnoreCase)))
            return "In Progress";
        return "NotConfigured";
    }

    public static string CountryName(string countryCode) =>
        Countries.TryGetValue(countryCode, out var meta) ? meta.Name : countryCode;
}
