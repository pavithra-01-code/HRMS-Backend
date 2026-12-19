#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public static class GlobalPayrollConfigurationTemplateRules
{
    public static readonly string[] ConfigSections =
    [
        "Components",
        "Formulas",
        "SalaryStructures",
        "Policies",
        "Eligibility",
        "LegalEntityAssignment",
    ];

    public static readonly IReadOnlyDictionary<string, (string Title, string Description)> SectionMeta =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Components"] = ("Components", "Earnings, deductions, contributions and adjustments"),
            ["Formulas"] = ("Formulas", "Formula references mapped to components"),
            ["SalaryStructures"] = ("Salary Structures", "Employee category structures and salary basis"),
            ["Policies"] = ("Payroll Policies", "Frequency, LOP, proration, rounding and related policies"),
            ["Eligibility"] = ("Eligibility Rules", "Who the template applies to"),
            ["LegalEntityAssignment"] = ("Legal Entity Assignment", "Compatible legal entity bindings"),
        };

    public static readonly IReadOnlyList<(string Key, string Name)> PolicyCatalog =
    [
        ("PayrollFrequency", "Payroll Frequency"),
        ("PayrollCalendar", "Payroll Calendar"),
        ("SalaryProration", "Salary Proration"),
        ("LOP", "Loss of Pay"),
        ("Rounding", "Rounding"),
        ("Overtime", "Overtime"),
        ("HolidayPay", "Holiday Pay"),
        ("PaidUnpaidLeave", "Paid/Unpaid Leave"),
        ("Arrears", "Arrears"),
        ("DeductionPriority", "Deduction Priority"),
        ("NegativeNetPay", "Negative Net Pay"),
        ("OffCyclePayroll", "Off-cycle Payroll"),
    ];

    public static bool IsConfigured(string? status) =>
        string.Equals(status, "Configured", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Applied", StringComparison.OrdinalIgnoreCase);

    public static bool IsPublishedLike(string? status) =>
        string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);

    public static bool IsEditableVersion(string? status) =>
        string.Equals(status, "Draft", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Validated", StringComparison.OrdinalIgnoreCase)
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
}
