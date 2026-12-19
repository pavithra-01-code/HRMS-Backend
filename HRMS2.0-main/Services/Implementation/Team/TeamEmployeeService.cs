#nullable enable
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Models.Team;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Team;

public sealed class TeamEmployeeService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees) : ITeamEmployeeService
{
    public async Task<IReadOnlyList<TeamEmployeeRowDto>> ListAsync(
        TeamEmployeeListFilter filter,
        CancellationToken cancellationToken)
    {
        var manager = await employees.RequireAsync(cancellationToken);
        var canViewCompany = currentUser.IsSystemAdmin
            || currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            || currentUser.Permissions.Contains(Permissions.Attendance.Edit)
            || currentUser.Permissions.Contains(Permissions.Attendance.Approve)
            || currentUser.Permissions.Contains(Permissions.Employee.View);

        var query = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => !row.IsDeleted
                && row.CompanyId == manager.CompanyId
                && row.IsActive
                && row.EmploymentStatus != "Terminated"
                && row.EmploymentStatus != "Inactive"
                && row.EmploymentStatus != "Resigned");

        if (!canViewCompany)
        {
            query = query.Where(row =>
                row.ReportingManagerId == manager.Id || row.SecondaryManagerId == manager.Id);
        }

        var search = (filter.Search ?? "").Trim();
        if (search.Length > 0)
        {
            query = query.Where(row =>
                row.EmployeeCode.Contains(search)
                || row.FirstName.Contains(search)
                || row.LastName.Contains(search)
                || ((row.FirstName + " " + row.LastName).Contains(search)));
        }

        var rows = await query
            .OrderBy(row => row.FirstName)
            .ThenBy(row => row.LastName)
            .Select(row => new
            {
                row.PublicId,
                row.EmployeeCode,
                row.FirstName,
                row.LastName,
                row.DepartmentId,
                row.DesignationId,
                row.EmploymentStatus,
                row.IsActive
            })
            .Take(200)
            .ToListAsync(cancellationToken);

        var departmentIds = rows.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var designationIds = rows.Where(row => row.DesignationId is not null).Select(row => row.DesignationId!.Value).Distinct().ToList();
        var departments = departmentIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.AsNoTracking()
                .Where(row => departmentIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var designations = designationIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Designations.AsNoTracking()
                .Where(row => designationIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        return rows.Select(row =>
        {
            var department = row.DepartmentId is long departmentId && departments.TryGetValue(departmentId, out var dept)
                ? dept
                : "";
            var designation = row.DesignationId is long designationId && designations.TryGetValue(designationId, out var title)
                ? title
                : "";
            return new TeamEmployeeRowDto(
                row.PublicId,
                row.EmployeeCode,
                $"{row.FirstName} {row.LastName}".Trim(),
                department,
                designation,
                string.IsNullOrWhiteSpace(row.EmploymentStatus) ? (row.IsActive ? "Active" : "Inactive") : row.EmploymentStatus,
                row.IsActive);
        }).ToList();
    }
}
