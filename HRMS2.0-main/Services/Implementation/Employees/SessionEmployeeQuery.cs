#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

/// <summary>
/// Restricts HR/admin employee sets to the authenticated gp.LegalEntity session.
/// Employees explicitly mapped to another LE (via gp.EmployeePayrollProfile or
/// sec.GlobalIdentityEmployee) are excluded. Unmapped legacy rows remain visible
/// so India historical data is not hidden until membership is assigned.
/// System admins are not LE-filtered.
/// </summary>
public static class SessionEmployeeQuery
{
    public static IQueryable<Employee> ForSession(
        IQueryable<Employee> employees,
        HrmsDbContext db,
        ICurrentUserService currentUser,
        long companyId)
    {
        if (currentUser.IsSystemAdmin)
            return employees;

        var sessionLe = LegalEntityScope.SessionLegalEntityFilter(currentUser);
        if (sessionLe is null)
            return employees.Where(_ => false);

        var le = sessionLe.Value;
        return employees.Where(e =>
            db.GpEmployeePayrollProfiles.IgnoreQueryFilters()
                .Any(p => !p.IsDeleted && p.CompanyId == companyId && p.LegalEntityId == le && p.EmployeeId == e.Id)
            || db.GlobalIdentityEmployees.IgnoreQueryFilters()
                .Any(l => !l.IsDeleted
                          && l.LinkStatus == "Verified"
                          && l.CompanyId == companyId
                          && l.LegalEntityId == le
                          && l.EmployeeId == e.Id)
            || (
                !db.GpEmployeePayrollProfiles.IgnoreQueryFilters()
                    .Any(p => !p.IsDeleted && p.CompanyId == companyId && p.LegalEntityId != le && p.EmployeeId == e.Id)
                && !db.GlobalIdentityEmployees.IgnoreQueryFilters()
                    .Any(l => !l.IsDeleted
                              && l.LinkStatus == "Verified"
                              && l.CompanyId == companyId
                              && l.LegalEntityId != null
                              && l.LegalEntityId != le
                              && l.EmployeeId == e.Id)
            ));
    }

    public static IQueryable<long> EmployeeIdScope(
        HrmsDbContext db,
        ICurrentUserService currentUser,
        long companyId)
    {
        var baseQuery = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => !e.IsDeleted && e.CompanyId == companyId);
        return ForSession(baseQuery, db, currentUser, companyId).Select(e => e.Id);
    }

    public static async Task EnsureEmployeeInSessionAsync(
        HrmsDbContext db,
        ICurrentUserService currentUser,
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin)
            return;

        LegalEntityScope.EnsureSessionBound(currentUser);

        var allowed = await ForSession(
                db.Employees.IgnoreQueryFilters().AsNoTracking()
                    .Where(e => !e.IsDeleted && e.CompanyId == companyId && e.Id == employeeId),
                db,
                currentUser,
                companyId)
            .AnyAsync(cancellationToken);
        if (!allowed)
            throw new UnauthorizedAccessException("Employee is outside the active legal entity.");
    }

    public static async Task EnsureEmployeePublicInSessionAsync(
        HrmsDbContext db,
        ICurrentUserService currentUser,
        long companyId,
        Guid employeePublicId,
        CancellationToken cancellationToken)
    {
        var employeeId = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.PublicId == employeePublicId && !e.IsDeleted && e.CompanyId == companyId)
            .Select(e => (long?)e.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");

        await EnsureEmployeeInSessionAsync(db, currentUser, companyId, employeeId, cancellationToken);
    }
}
