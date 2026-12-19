using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed class OrgChartService(HrmsDbContext db, ICurrentUserService currentUser) : IOrgChartService
{
    public async Task<IReadOnlyList<OrgChartNodeDto>> ListAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employees = await SessionEmployeeQuery.ForSession(
                db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && !row.IsDeleted),
                db, currentUser, companyId)
            .OrderBy(row => row.EmployeeCode)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(employees, cancellationToken);
        return employees.Select(row => ToNode(row, names)).ToList();
    }

    public async Task<OrgChartNodeDto> ReassignAsync(Guid employeeId, ReassignManagerDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.FirstOrDefaultAsync(
                row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        var manager = await db.Employees.FirstOrDefaultAsync(
                row => row.PublicId == dto.ReportingManagerId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new ProfileRuleException("Reporting manager is not available.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, manager.Id, cancellationToken);
        if (manager.Id == employee.Id)
            throw new ProfileRuleException("An employee cannot report to themselves.");
        await EnsureNoCycleAsync(employee.Id, manager.Id, cancellationToken);
        employee.ReportingManagerId = manager.Id;
        await db.SaveChangesAsync(cancellationToken);
        return ToNode(employee, await NamesAsync([employee], cancellationToken));
    }

    public async Task<OrgChartNodeDto> UpdateRoleAsync(Guid employeeId, OrgRoleDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.FirstOrDefaultAsync(
                row => row.PublicId == employeeId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, companyId, employee.Id, cancellationToken);
        employee.DepartmentId = await ResolveNamedAsync(db.Departments, employee.CompanyId, dto.DepartmentId, "Department", cancellationToken);
        employee.DesignationId = await ResolveNamedAsync(db.Designations, employee.CompanyId, dto.DesignationId, "Designation", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToNode(employee, await NamesAsync([employee], cancellationToken));
    }

    async Task EnsureNoCycleAsync(long employeeId, long managerId, CancellationToken cancellationToken)
    {
        var cursor = managerId;
        for (var hop = 0; hop < 64; hop++)
        {
            if (cursor == employeeId)
                throw new ProfileRuleException("Cannot report to someone in your own team (cycle).");
            var parent = await db.Employees.AsNoTracking()
                .Where(row => row.Id == cursor)
                .Select(row => row.ReportingManagerId)
                .FirstOrDefaultAsync(cancellationToken);
            if (parent is null) return;
            cursor = parent.Value;
        }

        throw new ProfileRuleException("Cannot report to someone in your own team (cycle).");
    }

    async Task<long> ResolveNamedAsync<T>(DbSet<T> set, long companyId, Guid publicId, string label, CancellationToken cancellationToken)
        where T : class
    {
        var match = await set.AsNoTracking()
            .Where(row => EF.Property<Guid>(row, "PublicId") == publicId && EF.Property<long>(row, "CompanyId") == companyId)
            .Select(row => new { Id = EF.Property<long>(row, "Id"), CompanyId = EF.Property<long>(row, "CompanyId"), Name = EF.Property<string>(row, "Name") })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ProfileRuleException($"{label} is not available.");
        if (match.CompanyId == companyId) return match.Id;
        var same = await set.AsNoTracking()
            .Where(row => EF.Property<long>(row, "CompanyId") == companyId && EF.Property<string>(row, "Name") == match.Name)
            .Select(row => (long?)EF.Property<long>(row, "Id"))
            .FirstOrDefaultAsync(cancellationToken);
        return same ?? throw new ProfileRuleException($"{label} is not available.");
    }

    async Task<NameMaps> NamesAsync(List<Employee> rows, CancellationToken cancellationToken)
    {
        var companyIds = rows.Select(row => row.CompanyId).Distinct().ToList();
        var deptIds = rows.Select(row => row.DepartmentId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var titleIds = rows.Select(row => row.DesignationId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var managerIds = rows.Select(row => row.ReportingManagerId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var companies = companyIds.Count == 0 ? [] : await db.Companies.AsNoTracking().Where(row => companyIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var departments = deptIds.Count == 0 ? [] : await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var designations = titleIds.Count == 0 ? [] : await db.Designations.AsNoTracking().Where(row => titleIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var managers = managerIds.Count == 0 ? [] : await db.Employees.AsNoTracking().Where(row => managerIds.Contains(row.Id)).ToListAsync(cancellationToken);
        return new NameMaps(
            companies.ToDictionary(row => row.Id, row => row.Name),
            companies.ToDictionary(row => row.Id, row => row.PublicId),
            departments.ToDictionary(row => row.Id, row => row.Name),
            departments.ToDictionary(row => row.Id, row => row.PublicId),
            designations.ToDictionary(row => row.Id, row => row.Name),
            designations.ToDictionary(row => row.Id, row => row.PublicId),
            managers.ToDictionary(row => row.Id, row => FullName(row)),
            managers.ToDictionary(row => row.Id, row => row.PublicId));
    }

    static OrgChartNodeDto ToNode(Employee row, NameMaps names)
    {
        var org = names.Companies.GetValueOrDefault(row.CompanyId) ?? "";
        var dept = row.DepartmentId is long deptId ? names.Departments.GetValueOrDefault(deptId) : null;
        var title = row.DesignationId is long titleId ? names.Designations.GetValueOrDefault(titleId) : null;
        return new OrgChartNodeDto(
            row.PublicId,
            row.EmployeeCode,
            FullName(row),
            Initials(row),
            names.CompanyIds.GetValueOrDefault(row.CompanyId),
            org,
            row.DepartmentId is long d ? names.DepartmentIds.GetValueOrDefault(d) : null,
            dept ?? "—",
            row.DesignationId is long t ? names.DesignationIds.GetValueOrDefault(t) : null,
            title ?? "—",
            row.ReportingManagerId is long managerId ? names.ManagerIds.GetValueOrDefault(managerId) : null,
            row.ReportingManagerId is long key ? names.Managers.GetValueOrDefault(key) : null,
            row.EmploymentStatus,
            row.IsActive);
    }

    long RequireCompany() =>
        currentUser.CompanyId is long company && EmployeeCompanyScope.Visible(company, company)
            ? company
            : throw new InvalidOperationException("Company context is required.");

    static string FullName(Employee row) =>
        string.Join(" ", new[] { row.FirstName, row.MiddleName, row.LastName }.Where(item => !string.IsNullOrWhiteSpace(item)));

    static string Initials(Employee row) => $"{First(row.FirstName)}{First(row.LastName)}".ToUpperInvariant();
    static string First(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[0].ToString();

    sealed record NameMaps(
        Dictionary<long, string> Companies,
        Dictionary<long, Guid> CompanyIds,
        Dictionary<long, string> Departments,
        Dictionary<long, Guid> DepartmentIds,
        Dictionary<long, string> Designations,
        Dictionary<long, Guid> DesignationIds,
        Dictionary<long, string> Managers,
        Dictionary<long, Guid> ManagerIds);
}
