using Hrms.Entities;

namespace Hrms.Services.Implementation.Employees;

/// <summary>
/// Pure match rules for <see cref="CurrentEmployeeResolver"/> email/name fallback.
/// Explicit <c>User.EmployeeId</c> is preferred separately and is not governed here.
/// </summary>
public static class CurrentEmployeeMatchRules
{
    /// <summary>
    /// Returns the employee only when exactly one match belongs to <paramref name="companyId"/>.
    /// Missing, duplicate, or only cross-company matches all resolve to null.
    /// </summary>
    public static Employee? UniqueInCompany(IReadOnlyList<Employee> matches, long companyId)
    {
        Employee? found = null;
        foreach (var row in matches)
        {
            if (row.CompanyId != companyId) continue;
            if (found is not null) return null;
            found = row;
        }

        return found;
    }
}
