using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Team;

public sealed class TeamContextResolver(HrmsDbContext db, ICurrentUserService currentUser, CurrentEmployeeResolver employees)
{
    public async Task<TeamContext> ResolveAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId)
            throw new KeyNotFoundException("No employee profile is linked to your user account.");

        var canHrApprove = currentUser.IsSystemAdmin
            || currentUser.Permissions.Contains(Permissions.Offboarding.Approve)
            || currentUser.Roles.Any(role =>
                role.Contains("HR", StringComparison.OrdinalIgnoreCase)
                || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase));

        var employee = await employees.TryAsync(cancellationToken);
        if (employee is null)
        {
            // Super Admin / HR can review company-wide queues without a linked employee row.
            if (!canHrApprove)
                throw new KeyNotFoundException("No employee profile is linked to your user account.");
            if (currentUser.CompanyId is not long companyId)
                throw new KeyNotFoundException("No company is linked to your user account.");
            return new TeamContext(
                userId,
                companyId,
                EmployeeId: null,
                currentUser.IsSystemAdmin,
                CanHrApprove: true,
                ReportIds: []);
        }

        var reports = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => !row.IsDeleted && (row.ReportingManagerId == employee.Id || row.SecondaryManagerId == employee.Id))
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);

        return new TeamContext(
            userId,
            employee.CompanyId,
            employee.Id,
            currentUser.IsSystemAdmin,
            canHrApprove,
            reports);
    }
}

public sealed record TeamContext(
    long UserId,
    long CompanyId,
    long? EmployeeId,
    bool IsSystemAdmin,
    bool CanHrApprove,
    IReadOnlyList<long> ReportIds)
{
    public bool Owns(long employeeId) => EmployeeId is long id && employeeId == id;

    public bool CanManage(long employeeId) =>
        EmployeeId is long self && employeeId != self && ReportIds.Contains(employeeId);

    public bool CanViewCase(long employeeId) => CanHrApprove || CanManage(employeeId);
}
