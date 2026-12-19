#nullable enable
using System.Text.Json;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Canonical employee categories for Global Payroll salary-structure eligibility.
/// Categories are configuration codes — not invented payroll rates.
/// </summary>
public static class GlobalPayrollEmployeeCategoryCatalog
{
    /// <summary>
    /// Wildcard for salary-structure eligibility: matches every employee category.
    /// Not an employee category itself (not in <see cref="All"/>).
    /// </summary>
    public const string AllEmployees = "All Employees";

    public static readonly IReadOnlyList<string> All =
    [
        "Intern",
        "Probationary",
        "Regular",
        "Fixed-Term",
        "Temporary",
        "Part-Time",
        "Consultant",
        "Freelancer",
    ];

    static readonly HashSet<string> Allowed =
        new(All, StringComparer.OrdinalIgnoreCase);

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public static bool IsKnown(string? category) =>
        !string.IsNullOrWhiteSpace(category) && Allowed.Contains(category.Trim());

    public static string? Normalize(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return null;
        var trimmed = category.Trim();
        var match = All.FirstOrDefault(c => string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase));
        return match ?? trimmed;
    }

    public static IReadOnlyList<string> NormalizeList(IEnumerable<string>? categories)
    {
        if (categories is null)
            return [];

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var raw in categories)
        {
            var n = Normalize(raw);
            if (n is null || !set.Add(n))
                continue;
            list.Add(n);
        }

        return list;
    }

    public static string? Serialize(IEnumerable<string>? categories)
    {
        var list = NormalizeList(categories);
        return list.Count == 0 ? null : JsonSerializer.Serialize(list, JsonOptions);
    }

    public static IReadOnlyList<string> Deserialize(string? json, string? legacySingleCategory = null)
    {
        var fromJson = new List<string>();
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<string>>(json, JsonOptions);
                if (parsed is { Count: > 0 })
                    fromJson.AddRange(NormalizeList(parsed));
            }
            catch (JsonException)
            {
                // Ignore malformed JSON — fall back to legacy single category.
            }
        }

        if (fromJson.Count > 0)
            return fromJson;

        var legacy = Normalize(legacySingleCategory);
        return legacy is null ? [] : [legacy];
    }

    /// <summary>
    /// Structure is eligible when it has no mapped categories (open / warning) OR category is listed.
    /// </summary>
    public static bool IsStructureEligibleForCategory(
        IReadOnlyList<string> structureCategories,
        string? employeeCategory,
        out string reason)
    {
        if (structureCategories.Count == 0)
        {
            reason = "Salary structure has no eligible employee categories mapped.";
            return true; // allow with warning — do not silently block legacy structures
        }

        if (structureCategories.Any(c => string.Equals(c, AllEmployees, StringComparison.OrdinalIgnoreCase)))
        {
            reason = "";
            return true; // "All Employees" wildcard — eligible for any category
        }

        if (string.IsNullOrWhiteSpace(employeeCategory))
        {
            reason = "Employee category is not set; cannot verify structure eligibility.";
            return false;
        }

        if (structureCategories.Any(c => string.Equals(c, employeeCategory.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            reason = "";
            return true;
        }

        reason =
            $"Salary structure is not mapped to employee category '{employeeCategory}'. "
            + $"Eligible: {string.Join(", ", structureCategories)}.";
        return false;
    }
}
