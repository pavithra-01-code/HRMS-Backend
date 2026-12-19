namespace Hrms.Services.Implementation.Payroll;

/// <summary>
/// Decides which employees a salary component applies to, and which component types may sit inside gross.
/// </summary>
public static class ComponentApplicability
{
    public const string All = "All";
    public const string Employees = "Employees";
    public const string Departments = "Departments";
    public const string Structures = "Structures";
    public const string Groups = "Groups";
    /// <summary>Optional additive salary-structure filter (independent of organizational scope).</summary>
    public const string SalaryStructureFilter = "SalaryStructures";

    public static readonly string[] Modes = [All, Employees, Departments, Structures, Groups];

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return All;
        var match = Modes.FirstOrDefault(item => item.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new InvalidOperationException("Applicability must be All, Employees, Departments, Structures, or Groups.");
        return match;
    }

    public static bool IsEarning(string? componentType)
    {
        var type = (componentType ?? "").Trim();
        return type.Equals("Earning", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase);
    }

    public static void EnsureGrossFlag(string? componentType, bool? includeInGross)
    {
        if (includeInGross == true && !IsEarning(componentType))
            throw new InvalidOperationException("Deductions and employer contributions are excluded from gross.");
    }

    public static void EnsureResolved(int requested, int foundInCompany)
    {
        if (foundInCompany != requested)
            throw new InvalidOperationException("One or more selected records are outside this organization.");
    }

    public static bool Applies(
        string? applicability,
        IReadOnlyCollection<long> targets,
        long employeeId,
        long? departmentId,
        long? structureId,
        IReadOnlySet<long> groupIds,
        IReadOnlyCollection<string>? categoryKeys = null,
        IReadOnlyCollection<string>? employeeCategories = null)
    {
        if (!EmployeeCategoryCatalog.Matches(categoryKeys ?? [], employeeCategories ?? []))
            return false;

        var mode = Normalize(applicability);
        if (mode == All) return true;
        if (targets.Count == 0) return false;
        return mode switch
        {
            Employees => targets.Contains(employeeId),
            Departments => departmentId is long department && targets.Contains(department),
            Structures => structureId is long structure && targets.Contains(structure),
            Groups => targets.Any(groupIds.Contains),
            _ => false
        };
    }
}
