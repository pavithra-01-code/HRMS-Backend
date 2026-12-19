#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Centralized user ↔ legal-entity membership resolution.
/// Never treats CompanyId alone as authorization for a legal entity.
/// Sources: active <see cref="UserEntityAccess"/> rows and verified
/// <see cref="GlobalIdentityEmployee"/> links with LegalEntityId set.
/// </summary>
public static class UserEntityMembership
{
    public const string StatusVerified = "Verified";
    public const string StatusRevoked = "Revoked";

    /// <summary>Active, verified entity grants for a global identity (optionally narrowed to one user/company).</summary>
    public static async Task<IReadOnlySet<long>> GetAuthorizedLegalEntityIdsAsync(
        HrmsDbContext db,
        long globalIdentityId,
        long? userId,
        CancellationToken cancellationToken)
    {
        long? companyId = null;
        if (userId is long uid)
        {
            companyId = await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => (long?)u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var accessQuery = db.UserEntityAccesses.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.GlobalIdentityId == globalIdentityId
                && !a.IsDeleted
                && a.IsActive
                && a.LinkStatus == StatusVerified
                && a.RevokedAt == null);
        if (userId is long filterUser)
            accessQuery = accessQuery.Where(a => a.UserId == filterUser);

        var fromAccess = await accessQuery.Select(a => a.LegalEntityId).ToListAsync(cancellationToken);

        var gieQuery = db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.GlobalIdentityId == globalIdentityId
                && !e.IsDeleted
                && e.LinkStatus == StatusVerified
                && e.LegalEntityId != null);
        if (companyId is long cid)
            gieQuery = gieQuery.Where(e => e.CompanyId == cid);

        var fromEmployees = await gieQuery.Select(e => e.LegalEntityId!.Value).ToListAsync(cancellationToken);
        return fromAccess.Concat(fromEmployees).ToHashSet();
    }

    public static async Task<bool> HasAccessAsync(
        HrmsDbContext db,
        long globalIdentityId,
        long userId,
        long legalEntityId,
        CancellationToken cancellationToken)
    {
        var ids = await GetAuthorizedLegalEntityIdsAsync(db, globalIdentityId, userId, cancellationToken);
        return ids.Contains(legalEntityId);
    }

    public static async Task EnsureAccessAsync(
        HrmsDbContext db,
        long globalIdentityId,
        long userId,
        long legalEntityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(db, globalIdentityId, userId, legalEntityId, cancellationToken))
            throw new UnauthorizedAccessException("You are not authorized for that legal entity.");
    }

    /// <summary>
    /// Loads active gp.LegalEntity rows the identity may use for the given company-scoped user.
    /// System admins receive all Active company entities (caller must audit).
    /// </summary>
    public static async Task<IReadOnlyList<GpLegalEntity>> LoadAuthorizedLegalEntitiesAsync(
        HrmsDbContext db,
        long globalIdentityId,
        User user,
        CancellationToken cancellationToken)
    {
        var companyLes = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
            .Where(le => le.CompanyId == user.CompanyId && le.Status == "Active" && !le.IsDeleted)
            .OrderBy(le => le.Id)
            .ToListAsync(cancellationToken);

        if (user.IsSystemAdmin)
            return companyLes;

        var allowed = await GetAuthorizedLegalEntityIdsAsync(db, globalIdentityId, user.Id, cancellationToken);
        return companyLes.Where(le => allowed.Contains(le.Id)).ToList();
    }

    /// <summary>
    /// Home legal entity for an employee Member login (any country):
    /// GlobalIdentityEmployee → active payroll profile → employment assignment.
    /// </summary>
    public static async Task<long?> ResolveMemberHomeLegalEntityIdAsync(
        HrmsDbContext db,
        long globalIdentityId,
        User user,
        CancellationToken cancellationToken)
    {
        if (user.EmployeeId is long empId)
        {
            var fromGie = await db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.GlobalIdentityId == globalIdentityId
                    && e.EmployeeId == empId
                    && !e.IsDeleted
                    && e.LinkStatus == StatusVerified
                    && e.LegalEntityId != null)
                .OrderByDescending(e => e.LinkedAt)
                .Select(e => e.LegalEntityId)
                .FirstOrDefaultAsync(cancellationToken);
            if (fromGie is long gieLe)
                return gieLe;

            var fromProfile = await db.GpEmployeePayrollProfiles.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.EmployeeId == empId
                    && !p.IsDeleted
                    && p.Status != "Superseded"
                    && p.Status != "Inactive")
                .OrderByDescending(p => p.Id)
                .Select(p => (long?)p.LegalEntityId)
                .FirstOrDefaultAsync(cancellationToken);
            if (fromProfile is long profileLe and not 0)
                return profileLe;

            var fromAssignment = await db.EmployeeEmploymentAssignments.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.EmployeeId == empId && !a.IsDeleted)
                .OrderByDescending(a => a.Id)
                .Select(a => (long?)a.LegalEntityId)
                .FirstOrDefaultAsync(cancellationToken);
            if (fromAssignment is long assignLe and not 0)
                return assignLe;
        }

        // Identity-level GIE for this company (no EmployeeId on user yet).
        var companyGie = await db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.GlobalIdentityId == globalIdentityId
                && e.CompanyId == user.CompanyId
                && !e.IsDeleted
                && e.LinkStatus == StatusVerified
                && e.LegalEntityId != null)
            .OrderByDescending(e => e.LinkedAt)
            .Select(e => e.LegalEntityId)
            .FirstOrDefaultAsync(cancellationToken);
        return companyGie;
    }
}
