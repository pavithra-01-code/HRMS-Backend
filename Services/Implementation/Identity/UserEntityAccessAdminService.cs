#nullable enable
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Identity;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed class UserEntityAccessAdminService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IActivityLogger activityLogger) : IUserEntityAccessAdminService
{
    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<IReadOnlyList<AdminLegalEntityDto>> ListCompanyLegalEntitiesAsync(CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        return await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
            .Where(le => le.CompanyId == CompanyId && !le.IsDeleted)
            .OrderBy(le => le.Name)
            .Select(le => new AdminLegalEntityDto(
                le.PublicId,
                le.Code,
                le.Name,
                le.CountryCode,
                le.CurrencyCode,
                le.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserEntityAccessMatrixDto> GetUserEntityAccessAsync(Guid userPublicId, CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var user = await RequireManageableUserAsync(userPublicId, cancellationToken);
        var globalIdentityId = await RequireGlobalIdentityIdAsync(user, cancellationToken);
        var rows = await BuildMatrixRowsAsync(user, globalIdentityId, cancellationToken);
        return new UserEntityAccessMatrixDto(
            user.PublicId,
            user.Email,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.IsSystemAdmin,
            rows);
    }

    public async Task<UserEntityAccessRowDto> GrantAsync(GrantUserEntityAccessRequest request, CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        if (request.UserId == Guid.Empty || request.LegalEntityId == Guid.Empty)
            throw new InvalidOperationException("UserId and LegalEntityId are required.");

        var user = await RequireManageableUserAsync(request.UserId, cancellationToken);
        PreventSelfEscalation(user);
        var le = await RequireCompanyLegalEntityAsync(request.LegalEntityId, cancellationToken);
        var globalIdentityId = await RequireGlobalIdentityIdAsync(user, cancellationToken);

        var now = DateTime.UtcNow;
        var actorId = currentUser.UserId;
        var access = await db.UserEntityAccesses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.LegalEntityId == le.Id, cancellationToken);

        if (access is null)
        {
            access = new UserEntityAccess
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = globalIdentityId,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LegalEntityId = le.Id,
                IsActive = true,
                LinkStatus = UserEntityMembership.StatusVerified,
                GrantedAt = now,
                GrantedBy = actorId,
                GrantReason = TrimReason(request.GrantReason),
                IsDeleted = false,
                RevokedAt = null
            };
            db.UserEntityAccesses.Add(access);
        }
        else
        {
            access.GlobalIdentityId = globalIdentityId;
            access.CompanyId = user.CompanyId;
            access.IsDeleted = false;
            access.IsActive = true;
            access.LinkStatus = UserEntityMembership.StatusVerified;
            access.GrantedAt = now;
            access.GrantedBy = actorId;
            access.GrantReason = TrimReason(request.GrantReason) ?? access.GrantReason;
            access.RevokedAt = null;
        }

        await db.SaveChangesAsync(cancellationToken);

        await activityLogger.LogAsync(
            "Identity",
            "GrantUserEntityAccess",
            $"Granted legal entity {le.Code} ({le.Name}) to {user.Email}",
            nameof(UserEntityAccess),
            access.PublicId,
            user.CompanyId,
            cancellationToken: cancellationToken);

        return await MapRowAsync(user, globalIdentityId, le, access, cancellationToken);
    }

    public async Task<UserEntityAccessRowDto> RevokeAsync(RevokeUserEntityAccessRequest request, CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        if (request.UserId == Guid.Empty || request.LegalEntityId == Guid.Empty)
            throw new InvalidOperationException("UserId and LegalEntityId are required.");

        var user = await RequireManageableUserAsync(request.UserId, cancellationToken);
        PreventSelfEscalation(user);
        var le = await RequireCompanyLegalEntityAsync(request.LegalEntityId, cancellationToken);
        var globalIdentityId = await RequireGlobalIdentityIdAsync(user, cancellationToken);

        var access = await db.UserEntityAccesses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.LegalEntityId == le.Id && !a.IsDeleted, cancellationToken);

        if (access is null || (!access.IsActive && access.LinkStatus == UserEntityMembership.StatusRevoked))
            throw new KeyNotFoundException("No active entity access grant exists for that user and legal entity.");

        var now = DateTime.UtcNow;
        access.IsActive = false;
        access.LinkStatus = UserEntityMembership.StatusRevoked;
        access.RevokedAt = now;

        await db.SaveChangesAsync(cancellationToken);

        await activityLogger.LogAsync(
            "Identity",
            "RevokeUserEntityAccess",
            $"Revoked legal entity {le.Code} ({le.Name}) for {user.Email}",
            nameof(UserEntityAccess),
            access.PublicId,
            user.CompanyId,
            cancellationToken: cancellationToken);

        return await MapRowAsync(user, globalIdentityId, le, access, cancellationToken);
    }

    async Task<IReadOnlyList<UserEntityAccessRowDto>> BuildMatrixRowsAsync(
        User user,
        long globalIdentityId,
        CancellationToken cancellationToken)
    {
        var entities = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
            .Where(le => le.CompanyId == CompanyId && !le.IsDeleted)
            .OrderBy(le => le.Name)
            .ToListAsync(cancellationToken);

        var grants = await db.UserEntityAccesses.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.UserId == user.Id && !a.IsDeleted)
            .ToListAsync(cancellationToken);
        var grantByLe = grants.ToDictionary(a => a.LegalEntityId);

        var employeeLeIds = await db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.GlobalIdentityId == globalIdentityId
                && e.CompanyId == user.CompanyId
                && !e.IsDeleted
                && e.LinkStatus == UserEntityMembership.StatusVerified
                && e.LegalEntityId != null)
            .Select(e => e.LegalEntityId!.Value)
            .ToListAsync(cancellationToken);
        var viaEmployee = employeeLeIds.ToHashSet();

        var authorized = user.IsSystemAdmin
            ? entities.Select(le => le.Id).ToHashSet()
            : await UserEntityMembership.GetAuthorizedLegalEntityIdsAsync(db, globalIdentityId, user.Id, cancellationToken);

        var rows = new List<UserEntityAccessRowDto>(entities.Count);
        foreach (var le in entities)
        {
            grantByLe.TryGetValue(le.Id, out var grant);
            var hasGrant = grant is not null;
            var viaEmp = viaEmployee.Contains(le.Id);
            rows.Add(new UserEntityAccessRowDto(
                le.PublicId,
                le.Code,
                le.Name,
                le.CountryCode,
                hasGrant,
                authorized.Contains(le.Id),
                grant?.IsActive ?? false,
                grant?.LinkStatus,
                grant?.GrantedAt,
                grant?.RevokedAt,
                grant?.GrantReason,
                viaEmp));
        }

        return rows;
    }

    async Task<UserEntityAccessRowDto> MapRowAsync(
        User user,
        long globalIdentityId,
        GpLegalEntity le,
        UserEntityAccess access,
        CancellationToken cancellationToken)
    {
        var viaEmployee = await db.GlobalIdentityEmployees.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(e => e.GlobalIdentityId == globalIdentityId
                && e.CompanyId == user.CompanyId
                && !e.IsDeleted
                && e.LinkStatus == UserEntityMembership.StatusVerified
                && e.LegalEntityId == le.Id, cancellationToken);

        var isEffective = user.IsSystemAdmin
            || viaEmployee
            || (access.IsActive
                && access.LinkStatus == UserEntityMembership.StatusVerified
                && access.RevokedAt == null)
            || await UserEntityMembership.HasAccessAsync(db, globalIdentityId, user.Id, le.Id, cancellationToken);

        return new UserEntityAccessRowDto(
            le.PublicId,
            le.Code,
            le.Name,
            le.CountryCode,
            true,
            isEffective,
            access.IsActive,
            access.LinkStatus,
            access.GrantedAt,
            access.RevokedAt,
            access.GrantReason,
            viaEmployee);
    }

    async Task<User> RequireManageableUserAsync(Guid userPublicId, CancellationToken cancellationToken)
    {
        var user = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(
            u => u.PublicId == userPublicId && u.CompanyId == CompanyId && !u.IsDeleted,
            cancellationToken)
            ?? throw new KeyNotFoundException("User was not found.");

        if (user.IsSystemAdmin && !currentUser.IsSystemAdmin)
            throw new UnauthorizedAccessException("You cannot manage system administrator accounts.");

        return user;
    }

    async Task<GpLegalEntity> RequireCompanyLegalEntityAsync(Guid legalEntityPublicId, CancellationToken cancellationToken) =>
        await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(
                le => le.PublicId == legalEntityPublicId
                    && le.CompanyId == CompanyId
                    && !le.IsDeleted
                    && le.Status == "Active",
                cancellationToken)
        ?? throw new KeyNotFoundException("Legal entity was not found for this company.");

    async Task<long> RequireGlobalIdentityIdAsync(User user, CancellationToken cancellationToken)
    {
        var identityId = await db.GlobalIdentityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.UserId == user.Id && l.CompanyId == user.CompanyId && !l.IsDeleted && l.LinkStatus == "Verified")
            .Select(l => (long?)l.GlobalIdentityId)
            .FirstOrDefaultAsync(cancellationToken);

        if (identityId is long gid)
            return gid;

        throw new InvalidOperationException("User is not linked to a global identity. Link the account before granting entity access.");
    }

    void PreventSelfEscalation(User targetUser)
    {
        if (currentUser.IsSystemAdmin)
            return;
        if (currentUser.UserId is long actorId && actorId == targetUser.Id)
            throw new UnauthorizedAccessException("You cannot change your own legal entity access.");
    }

    void EnsureManageAccess()
    {
        if (currentUser.IsSystemAdmin)
            return;
        if (currentUser.Permissions.Contains(Permissions.Security.Edit)
            || currentUser.Permissions.Contains(Permissions.Security.Create)
            || currentUser.Permissions.Contains(Permissions.Settings.Edit))
            return;
        if (currentUser.Roles.Any(role =>
                role.Contains("HR Admin", StringComparison.OrdinalIgnoreCase)
                || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)))
            return;
        throw new UnauthorizedAccessException("You do not have permission to manage user entity access.");
    }

    static string? TrimReason(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var text = value.Trim();
        return text.Length > 200 ? text[..200] : text;
    }
}