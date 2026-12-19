using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

/// <summary>
/// Resolves the employee for the authenticated user and active legal entity.
/// Prefers GlobalIdentityEmployee mapping; falls back to User.EmployeeId within the active company.
/// </summary>
public sealed class EmployeeContextResolver(HrmsDbContext db, ICurrentUserService currentUser) : IEmployeeContextResolver
{
    public async Task<Employee?> TryAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) return null;

        if (currentUser.GlobalIdentityId is long gid)
        {
            var mapped = await (
                from link in db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
                join emp in db.Employees.IgnoreQueryFilters().AsNoTracking() on link.EmployeeId equals emp.Id
                where link.GlobalIdentityId == gid
                      && !link.IsDeleted
                      && link.LinkStatus == "Verified"
                      && !emp.IsDeleted
                      && (currentUser.CompanyId == null || emp.CompanyId == currentUser.CompanyId)
                      && (currentUser.LegalEntityId == null
                          || link.LegalEntityId == null
                          || link.LegalEntityId == currentUser.LegalEntityId)
                orderby link.LegalEntityId == currentUser.LegalEntityId descending, link.Id
                select emp).FirstOrDefaultAsync(cancellationToken);
            if (mapped is not null)
            {
                if (currentUser.CompanyId is long companyId && mapped.CompanyId != companyId)
                    return null;
                return mapped;
            }
        }

        var user = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == userId && !row.IsDeleted, cancellationToken);
        if (user?.EmployeeId is not long linkedId) return null;

        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == linkedId && !row.IsDeleted, cancellationToken);
        if (employee is null) return null;
        if (currentUser.CompanyId is long cid && employee.CompanyId != cid)
            return null;

        // When the session is LE-bound, User.EmployeeId fallback must still belong to that LE.
        if (currentUser.LegalEntityId is not null && !currentUser.IsSystemAdmin)
        {
            var allowed = await SessionEmployeeQuery.EmployeeIdScope(db, currentUser, employee.CompanyId)
                .AnyAsync(id => id == employee.Id, cancellationToken);
            if (!allowed)
                return null;
        }

        return employee;
    }

    public async Task<Employee> RequireAsync(CancellationToken cancellationToken) =>
        await TryAsync(cancellationToken)
        ?? throw new KeyNotFoundException("No employee profile is linked for the active legal entity.");
}
