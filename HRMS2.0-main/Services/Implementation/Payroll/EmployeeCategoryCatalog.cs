using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

/// <summary>
/// Resolves payroll employee categories from company lookup master data and maps an employee
/// to the category codes that apply to them. Calculation code should call this instead of
/// hardcoding Permanent / Probation / Contract / Intern checks.
/// </summary>
public static class EmployeeCategoryCatalog
{
    public const string LookupCategoryCode = "EMPLOYEE_CATEGORY";
    public const string AllCode = "ALL";
    public const string TargetType = "Categories";

    public static readonly (string Code, string Name, int Order)[] Defaults =
    [
        ("PERMANENT", "Permanent", 1),
        ("PROBATION", "Probation", 2),
        ("CONTRACT", "Contract", 3),
        ("INTERN", "Intern", 4),
        ("JUNIOR", "Junior", 5),
        ("DEVELOPER", "Developer", 6),
        ("LEADERSHIP", "Leadership", 7),
        ("HR", "HR", 8),
        ("SALES", "Sales", 9),
        ("GENERAL", "General", 10),
    ];

    /// <summary>Preferred payroll category code stored on emp.Employee.EmployeeCategoryCode.</summary>
    public const string JuniorCode = "JUNIOR";
    public const string DeveloperCode = "DEVELOPER";
    public const string LeadershipCode = "LEADERSHIP";
    public const string HrCode = "HR";
    public const string SalesCode = "SALES";
    public const string GeneralCode = "GENERAL";

    public static async Task EnsureLookupsAsync(HrmsDbContext db, long companyId, CancellationToken cancellationToken)
    {
        var category = await db.LookupCategories
            .FirstOrDefaultAsync(
                row => row.CompanyId == companyId && row.Code == LookupCategoryCode && !row.IsDeleted,
                cancellationToken);
        if (category is null)
        {
            category = new LookupCategory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = LookupCategoryCode,
                Name = "Employee category",
                Description = "Payroll applicable employee categories",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            db.LookupCategories.Add(category);
            await db.SaveChangesAsync(cancellationToken);
        }

        var existing = await db.LookupValues
            .Where(row => row.CompanyId == companyId && row.LookupCategoryId == category.Id && !row.IsDeleted)
            .Select(row => row.Code)
            .ToListAsync(cancellationToken);
        var known = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = false;
        foreach (var (code, name, order) in Defaults)
        {
            if (known.Contains(code)) continue;
            db.LookupValues.Add(new LookupValue
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LookupCategoryId = category.Id,
                Code = code,
                Name = name,
                DisplayOrder = order,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
            added = true;
        }

        if (added) await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task<IReadOnlyList<(string Code, string Name)>> ListAsync(
        HrmsDbContext db,
        long companyId,
        CancellationToken cancellationToken)
    {
        await EnsureLookupsAsync(db, companyId, cancellationToken);
        var rows = await (
            from value in db.LookupValues.AsNoTracking()
            join category in db.LookupCategories.AsNoTracking() on value.LookupCategoryId equals category.Id
            where value.CompanyId == companyId
                && category.CompanyId == companyId
                && category.Code == LookupCategoryCode
                && !value.IsDeleted
                && value.IsActive
                && !category.IsDeleted
            orderby value.DisplayOrder, value.Name
            select new { value.Code, value.Name }
        ).ToListAsync(cancellationToken);

        if (rows.Count > 0)
            return rows.Select(row => (row.Code, row.Name)).ToList();

        return Defaults.Select(row => (row.Code, row.Name)).ToList();
    }

    /// <summary>
    /// Creates a custom employee category under EMPLOYEE_CATEGORY (company lookup master).
    /// </summary>
    public static async Task<(string Code, string Name)> CreateAsync(
        HrmsDbContext db,
        long companyId,
        string? code,
        string? name,
        CancellationToken cancellationToken)
    {
        await EnsureLookupsAsync(db, companyId, cancellationToken);
        var normalized = NormalizeCode(code);
        if (normalized.Length == 0)
            throw new InvalidOperationException("Category code is required.");
        if (normalized.Equals(AllCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Category code 'ALL' is reserved.");
        if (normalized.Length > 50)
            throw new InvalidOperationException("Category code must be 50 characters or fewer.");

        var display = (name ?? string.Empty).Trim();
        if (display.Length == 0)
            display = normalized;
        if (display.Length > 100)
            throw new InvalidOperationException("Category name must be 100 characters or fewer.");

        var category = await db.LookupCategories
            .FirstAsync(
                row => row.CompanyId == companyId && row.Code == LookupCategoryCode && !row.IsDeleted,
                cancellationToken);

        var existing = await db.LookupValues
            .FirstOrDefaultAsync(
                row => row.CompanyId == companyId
                    && row.LookupCategoryId == category.Id
                    && row.Code == normalized
                    && !row.IsDeleted,
                cancellationToken);
        if (existing is not null)
        {
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                existing.Name = display;
                existing.ModifiedDate = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            return (existing.Code, existing.Name);
        }

        var maxOrder = await db.LookupValues
            .Where(row => row.CompanyId == companyId && row.LookupCategoryId == category.Id && !row.IsDeleted)
            .Select(row => (int?)row.DisplayOrder)
            .MaxAsync(cancellationToken) ?? 0;

        var row = new LookupValue
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            LookupCategoryId = category.Id,
            Code = normalized,
            Name = display,
            DisplayOrder = maxOrder + 1,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        db.LookupValues.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (row.Code, row.Name);
    }

    public static IReadOnlyList<string> NormalizeSelection(
        IReadOnlyList<string>? selected,
        IReadOnlyList<(string Code, string Name)> catalog)
    {
        var allowed = catalog
            .Select(row => row.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var codes = (selected ?? [])
            .Select(NormalizeCode)
            .Where(code => code.Length > 0 && !code.Equals(AllCode, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var code in codes)
        {
            if (!allowed.Contains(code))
                throw new InvalidOperationException($"Unknown employee category '{code}'.");
        }

        // Empty or every catalog code ⇒ all employees (no category restriction).
        if (codes.Count == 0) return [];
        if (codes.Count >= allowed.Count
            && allowed.All(code => codes.Any(item => item.Equals(code, StringComparison.OrdinalIgnoreCase))))
            return [];

        return codes
            .Select(code => allowed.First(item => item.Equals(code, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public static IReadOnlyList<string> ResolveForEmployee(
        string? employmentType,
        string? employmentStatus,
        IReadOnlyList<(string Code, string Name)>? catalog = null,
        string? employeeCategoryCode = null)
    {
        var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Authoritative payroll category on the employee master (independent of designation / department).
        var explicitCategory = NormalizeCode(employeeCategoryCode);
        if (explicitCategory.Length > 0 && !explicitCategory.Equals(AllCode, StringComparison.OrdinalIgnoreCase))
            matched.Add(explicitCategory);

        var type = NormalizeToken(employmentType);
        var status = NormalizeToken(employmentStatus);

        // Prefer exact / contains match against company catalog codes (supports custom categories).
        if (catalog is { Count: > 0 })
        {
            foreach (var (code, _) in catalog)
            {
                var token = NormalizeToken(code);
                if (token.Length == 0) continue;
                if (type == token || status == token
                    || (token.Length >= 4 && (type.Contains(token, StringComparison.Ordinal) || status.Contains(token, StringComparison.Ordinal))))
                {
                    matched.Add(code);
                }
            }
        }

        // Legacy aliases for historical EmploymentType / EmploymentStatus free text.
        if (IsIntern(type)) matched.Add("INTERN");
        if (IsContract(type)) matched.Add("CONTRACT");
        if (IsProbation(status)) matched.Add("PROBATION");
        if (IsJunior(type) || IsJunior(status)) matched.Add(JuniorCode);
        // Explicit EmployeeCategoryCode wins for Permanent vs Junior/Developer/Leadership/HR: do not force PERMANENT when those are set.
        if (IsPermanent(type, status) && !IsIntern(type) && !IsContract(type) && !IsProbation(status)
            && !matched.Contains(JuniorCode) && !matched.Contains(DeveloperCode)
            && !matched.Contains(LeadershipCode) && !matched.Contains(HrCode)
            && !matched.Contains(SalesCode) && !matched.Contains(GeneralCode))
            matched.Add("PERMANENT");

        if (catalog is { Count: > 0 } && matched.Count > 0)
        {
            return matched
                .Select(code =>
                {
                    var hit = catalog.FirstOrDefault(row => row.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
                    return string.IsNullOrWhiteSpace(hit.Code) ? code : hit.Code;
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return matched.ToList();
    }

    static bool IsJunior(string token) =>
        token.Equals("JUNIOR", StringComparison.Ordinal) || token.Contains("JUNIOR", StringComparison.Ordinal);

    public static bool Matches(IReadOnlyCollection<string> selectedCategories, IReadOnlyCollection<string> employeeCategories)
    {
        if (selectedCategories.Count == 0) return true;
        if (employeeCategories.Count == 0) return false;
        return selectedCategories.Any(selected =>
            employeeCategories.Any(employee => employee.Equals(selected, StringComparison.OrdinalIgnoreCase)));
    }

    public static string FormatLabels(IReadOnlyList<string> codes, IReadOnlyList<(string Code, string Name)> catalog)
    {
        if (codes.Count == 0) return "All Employees";
        var names = codes.Select(code =>
        {
            var hit = catalog.FirstOrDefault(row => row.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
            return string.IsNullOrWhiteSpace(hit.Name) ? code : hit.Name;
        });
        return string.Join(", ", names);
    }

    public static string MismatchMessage(
        string componentName,
        IReadOnlyList<string> selectedCategories,
        IReadOnlyList<string> employeeCategories,
        IReadOnlyList<(string Code, string Name)> catalog)
    {
        var eligible = FormatLabels(selectedCategories, catalog);
        var actual = employeeCategories.Count == 0
            ? "Uncategorized"
            : FormatLabels(employeeCategories, catalog);
        return $"{componentName} does not apply to employee category '{actual}'. Eligible categories: {eligible}.";
    }

    static string NormalizeCode(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();

    static string NormalizeToken(string? value) =>
        (value ?? string.Empty).Trim().Replace("-", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();

    static bool IsIntern(string type) => type.Contains("INTERN", StringComparison.Ordinal);

    static bool IsContract(string type) =>
        type.Contains("CONTRACT", StringComparison.Ordinal) || type.Contains("FREELANCE", StringComparison.Ordinal);

    static bool IsProbation(string status) => status.Contains("PROBATION", StringComparison.Ordinal);

    static bool IsPermanent(string type, string status)
    {
        if (status.Contains("CONFIRM", StringComparison.Ordinal) || status.Equals("ACTIVE", StringComparison.Ordinal))
            return true;
        return type.Contains("FULLTIME", StringComparison.Ordinal)
            || type.Contains("PERMANENT", StringComparison.Ordinal)
            || type.Length == 0;
    }
}
