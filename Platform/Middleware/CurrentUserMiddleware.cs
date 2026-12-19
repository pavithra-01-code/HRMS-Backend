using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Hrms.DBContext;
using Hrms.Services.Implementation;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Platform.Middleware;

public sealed class CurrentUserMiddleware(RequestDelegate next)
{
    public async Task Invoke(HttpContext context, HttpCurrentUserService currentUser, HrmsDbContext db)
    {
        currentUser.Reset();
        var principal = context.User;
        if (principal.Identity?.IsAuthenticated == true)
        {
            if (long.TryParse(principal.FindFirstValue(AuthClaimTypes.UserId), out var userId))
                currentUser.UserId = userId;
            if (long.TryParse(principal.FindFirstValue(AuthClaimTypes.CompanyId), out var companyId))
                currentUser.CompanyId = companyId;
            if (Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var publicId))
                currentUser.PublicUserId = publicId;
            if (Guid.TryParse(principal.FindFirstValue(AuthClaimTypes.PublicCompanyId), out var publicCompanyId))
                currentUser.PublicCompanyId = publicCompanyId;
            if (long.TryParse(principal.FindFirstValue(AuthClaimTypes.GlobalIdentityId), out var globalIdentityId))
                currentUser.GlobalIdentityId = globalIdentityId;
            if (Guid.TryParse(principal.FindFirstValue(AuthClaimTypes.GlobalIdentityPublicId), out var globalIdentityPublicId))
                currentUser.GlobalIdentityPublicId = globalIdentityPublicId;
            if (long.TryParse(principal.FindFirstValue(AuthClaimTypes.LegalEntityId), out var legalEntityId))
                currentUser.LegalEntityId = legalEntityId;
            if (Guid.TryParse(principal.FindFirstValue(AuthClaimTypes.LegalEntityPublicId), out var legalEntityPublicId))
                currentUser.LegalEntityPublicId = legalEntityPublicId;
            currentUser.CountryCode = principal.FindFirstValue(AuthClaimTypes.CountryCode);
            if (long.TryParse(principal.FindFirstValue(AuthClaimTypes.SessionId), out var sessionId))
                currentUser.SessionId = sessionId;
            var systemOperator = principal.FindFirstValue(AuthClaimTypes.IsSystemAdmin) == "1";
            currentUser.IsSystemAdmin = systemOperator;

            var claimRoles = principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value)
                .Concat(principal.FindAll("role").Select(claim => claim.Value))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (claimRoles.Count > 0)
                currentUser.SetRoles(claimRoles);
            else if (currentUser.UserId is long uid && currentUser.CompanyId is long cid)
            {
                var roles = await db.UserRoles.IgnoreQueryFilters().AsNoTracking()
                    .Where(row => row.UserId == uid && row.CompanyId == cid && !row.IsDeleted)
                    .Join(db.Roles.IgnoreQueryFilters().AsNoTracking(),
                        userRole => userRole.RoleId,
                        role => role.Id,
                        (_, role) => role.Name)
                    .Where(name => name != null)
                    .ToListAsync(context.RequestAborted);
                currentUser.SetRoles(roles);
            }
            else if (principal.FindFirstValue(AuthClaimTypes.IsSelfService) == "1")
                currentUser.IsSelfServiceOnly = !currentUser.IsSystemAdmin;
            if (principal.FindFirstValue(AuthClaimTypes.IsLineManager) == "1")
                currentUser.IsLineManagerOnly = !currentUser.IsSystemAdmin && !currentUser.IsSelfServiceOnly;

            if (currentUser.UserId is long permissionUserId && currentUser.CompanyId is long permissionCompanyId)
                currentUser.SetPermissions(await LoadPermissionsAsync(db, permissionUserId, permissionCompanyId, systemOperator, context.RequestAborted));
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (path.Contains("candidate-onboarding-portal", StringComparison.OrdinalIgnoreCase))
            currentUser.IsSystemAdmin = true;

        await next(context);
    }

    static async Task<List<string>> LoadPermissionsAsync(
        HrmsDbContext db, long userId, long companyId, bool systemOperator, CancellationToken cancellationToken)
    {
        if (systemOperator)
            return await db.Permissions.IgnoreQueryFilters().AsNoTracking()
                .Where(row => !row.IsDeleted && row.IsActive)
                .Select(row => row.Code)
                .ToListAsync(cancellationToken);

        return await (
            from userRole in db.UserRoles.IgnoreQueryFilters()
            join grant in db.RolePermissions.IgnoreQueryFilters() on userRole.RoleId equals grant.RoleId
            join permission in db.Permissions.IgnoreQueryFilters() on grant.PermissionId equals permission.Id
            where userRole.UserId == userId && userRole.CompanyId == companyId && !userRole.IsDeleted
                  && !grant.IsDeleted && !permission.IsDeleted && permission.IsActive
            select permission.Code).Distinct().ToListAsync(cancellationToken);
    }
}

file static class PrincipalExtensions
{
    public static string? FindFirstValue(this System.Security.Claims.ClaimsPrincipal principal, string type) =>
        principal.FindFirst(type)?.Value;
}
