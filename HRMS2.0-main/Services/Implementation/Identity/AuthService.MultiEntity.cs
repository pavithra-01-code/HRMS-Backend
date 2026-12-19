using System.Security.Cryptography;
using System.Text;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class AuthService
{
    public async Task<IReadOnlyList<AuthorizedEntityDto>> ListAuthorizedEntitiesAsync(CancellationToken cancellationToken)
    {
        if (currentUser.GlobalIdentityId is not long gid)
        {
            if (currentUser.UserId is not long userId)
                throw new AuthException("Not authenticated.");
            var link = await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.UserId == userId && !m.IsDeleted && m.LinkStatus == "Verified", cancellationToken);
            if (link is null)
                return [];
            gid = link.GlobalIdentityId;
        }
        return await BuildAuthorizedEntitiesAsync(gid, cancellationToken);
    }

    public async Task<AuthResult> SwitchEntityAsync(
        Guid companyId,
        Guid? legalEntityId,
        string? refreshToken,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long)
            throw new AuthException("Not authenticated.");

        var gid = currentUser.GlobalIdentityId
            ?? (await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .Where(m => m.UserId == currentUser.UserId && !m.IsDeleted && m.LinkStatus == "Verified")
                .Select(m => (long?)m.GlobalIdentityId)
                .FirstOrDefaultAsync(cancellationToken))
            ?? throw new AuthException("No global identity is linked to this session.");

        var (user, entityCtx) = await ResolveMembershipTargetAsync(gid, companyId, legalEntityId, cancellationToken);

        RefreshToken? presented = null;
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = Sha256(refreshToken.Trim());
            presented = await db.RefreshTokens.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, cancellationToken);
            if (presented is not null)
                presented.RevokedAt = DateTime.UtcNow;
        }

        var sessionId = presented?.SessionId ?? currentUser.SessionId;
        if (sessionId is long sid)
        {
            var session = await db.UserSessions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == sid, cancellationToken);
            if (session is not null)
            {
                session.CompanyId = user.CompanyId;
                session.UserId = user.Id;
                session.GlobalIdentityId = entityCtx.GlobalIdentityId;
                session.LegalEntityId = entityCtx.LegalEntityId;
                session.LegalEntityPublicId = entityCtx.LegalEntityPublicId;
                session.CountryCode = entityCtx.CountryCode;
                session.LastSeenAt = DateTime.UtcNow;
            }
        }
        else
        {
            var session = new UserSession
            {
                CompanyId = user.CompanyId,
                UserId = user.Id,
                GlobalIdentityId = entityCtx.GlobalIdentityId,
                LegalEntityId = entityCtx.LegalEntityId,
                LegalEntityPublicId = entityCtx.LegalEntityPublicId,
                CountryCode = entityCtx.CountryCode,
                IpAddress = ip,
                UserAgent = Truncate(userAgent, 512),
                StartedAt = DateTime.UtcNow,
                LastSeenAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id
            };
            db.UserSessions.Add(session);
            await db.SaveChangesAsync(cancellationToken);
            sessionId = session.Id;
        }

        var roles = await EnsureEmployeeRoleAsync(user, cancellationToken);
        var permissions = await LoadPermissionsAsync(user.Id, user.CompanyId, user.IsSystemAdmin, cancellationToken);
        var available = await BuildAuthorizedEntitiesAsync(gid, cancellationToken);
        var me = ToMe(user, permissions, roles, entityCtx, available);
        var (access, refresh, expires, newId) = await IssueTokensAsync(user, sessionId, ip, userAgent, me, entityCtx, cancellationToken);
        if (presented is not null)
            presented.ReplacedByTokenId = newId;
        await db.SaveChangesAsync(cancellationToken);
        return new AuthResult(access, refresh, expires, me);
    }

    public async Task<AuthResult> SelectEntityAsync(
        string selectionToken,
        Guid companyId,
        Guid? legalEntityId,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var gid = ParseSelectionToken(selectionToken)
            ?? throw new AuthException("Entity selection expired. Sign in again.");
        var identity = await db.GlobalIdentities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == gid && !g.IsDeleted && g.IsActive, cancellationToken)
            ?? throw new AuthException("Entity selection expired. Sign in again.");

        var (user, entityCtx) = await ResolveMembershipTargetAsync(identity.Id, companyId, legalEntityId, cancellationToken);
        user.FailedAccessCount = 0;
        user.LockoutEndDate = null;
        user.LastLoginDate = DateTime.UtcNow;

        var session = new UserSession
        {
            CompanyId = user.CompanyId,
            UserId = user.Id,
            GlobalIdentityId = entityCtx.GlobalIdentityId,
            LegalEntityId = entityCtx.LegalEntityId,
            LegalEntityPublicId = entityCtx.LegalEntityPublicId,
            CountryCode = entityCtx.CountryCode,
            IpAddress = ip,
            UserAgent = Truncate(userAgent, 512),
            StartedAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = user.Id
        };
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        var roles = await EnsureEmployeeRoleAsync(user, cancellationToken);
        var permissions = await LoadPermissionsAsync(user.Id, user.CompanyId, user.IsSystemAdmin, cancellationToken);
        var available = await BuildAuthorizedEntitiesAsync(identity.Id, cancellationToken);
        var me = ToMe(user, permissions, roles, entityCtx, available);
        var (access, refresh, expires, _) = await IssueTokensAsync(user, session.Id, ip, userAgent, me, entityCtx, cancellationToken);
        await WriteLoginHistoryAsync(user, user.Email, true, "entity_selected", ip, userAgent, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new AuthResult(access, refresh, expires, me);
    }

    async Task RegisterFailedLoginAsync(
        User user,
        string email,
        int maxAttempts,
        int lockoutMinutes,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Login password rejected for {Email}.", email);
        user.FailedAccessCount += 1;
        if (user.FailedAccessCount >= maxAttempts)
            user.LockoutEndDate = DateTime.UtcNow.AddMinutes(lockoutMinutes);
        await WriteLoginHistoryAsync(user, email, false, "invalid_credentials", ip, userAgent, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await db.Entry(user).ReloadAsync(cancellationToken);
            user.FailedAccessCount += 1;
            if (user.FailedAccessCount >= maxAttempts)
                user.LockoutEndDate = DateTime.UtcNow.AddMinutes(lockoutMinutes);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    async Task<GlobalIdentity> EnsureGlobalIdentityForUserAsync(User user, CancellationToken cancellationToken)
    {
        var existingLink = await db.GlobalIdentityUsers.IgnoreQueryFilters()
            .Include(m => m.GlobalIdentity)
            .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted, cancellationToken);
        if (existingLink?.GlobalIdentity is { IsDeleted: false } linked)
            return linked;

        var identity = await db.GlobalIdentities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.NormalizedEmail == user.NormalizedEmail && !g.IsDeleted, cancellationToken);
        if (identity is null)
        {
            identity = new GlobalIdentity
            {
                PublicId = Guid.NewGuid(),
                Email = user.Email,
                NormalizedEmail = user.NormalizedEmail,
                PasswordHash = user.PasswordHash,
                EmailVerified = user.EmailConfirmed,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id
            };
            db.GlobalIdentities.Add(identity);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .AnyAsync(m => m.UserId == user.Id && !m.IsDeleted, cancellationToken))
        {
            db.GlobalIdentityUsers.Add(new GlobalIdentityUser
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow,
                LinkedBy = user.Id,
                LinkReason = "Auto-provision on legacy login"
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (user.EmployeeId is long employeeId
            && !await db.GlobalIdentityEmployees.IgnoreQueryFilters()
                .AnyAsync(e => e.GlobalIdentityId == identity.Id && e.EmployeeId == employeeId && !e.IsDeleted, cancellationToken))
        {
            db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                EmployeeId = employeeId,
                CompanyId = user.CompanyId,
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow,
                LinkedBy = user.Id
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return identity;
    }

    async Task<IReadOnlyList<AuthorizedEntityDto>> BuildAuthorizedEntitiesAsync(long globalIdentityId, CancellationToken cancellationToken)
    {
        var links = await db.GlobalIdentityUsers.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.GlobalIdentityId == globalIdentityId && !m.IsDeleted && m.LinkStatus == "Verified")
            .ToListAsync(cancellationToken);
        if (links.Count == 0) return [];

        var userIds = links.Select(l => l.UserId).ToList();
        var users = await db.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.Company)
            .Where(u => userIds.Contains(u.Id) && !u.IsDeleted && u.IsActive)
            .ToListAsync(cancellationToken);

        var result = new List<AuthorizedEntityDto>();
        foreach (var user in users)
        {
            var les = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
                db, globalIdentityId, user, cancellationToken);

            // Member / Employee logins: only expose the home legal entity they belong to
            // (any country). Extra grants must not surface the entity picker.
            var roles = await LoadRolesAsync(user.Id, user.CompanyId, cancellationToken);
            if (IsMemberEmployeeLogin(user, roles))
            {
                var homeId = await UserEntityMembership.ResolveMemberHomeLegalEntityIdAsync(
                    db, globalIdentityId, user, cancellationToken);
                if (homeId is long hid)
                {
                    var homeOnly = les.Where(le => le.Id == hid).ToList();
                    if (homeOnly.Count == 0)
                    {
                        var homeLe = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
                            .FirstOrDefaultAsync(
                                le => le.Id == hid && !le.IsDeleted && le.Status == "Active",
                                cancellationToken);
                        if (homeLe is not null
                            && await UserEntityMembership.HasAccessAsync(
                                db, globalIdentityId, user.Id, homeLe.Id, cancellationToken))
                        {
                            homeOnly = [homeLe];
                        }
                    }
                    les = homeOnly;
                }
            }

            if (user.IsSystemAdmin && les.Count > 0)
            {
                await activityLogger.LogAsync(
                    "Auth",
                    "EntityListAdmin",
                    $"System admin listed {les.Count} company legal entities",
                    "GlobalIdentity",
                    null,
                    user.CompanyId,
                    user.Id,
                    cancellationToken);
            }

            if (les.Count == 0)
            {
                // Company shell only when no Active legal entities exist at all (not "all company LEs").
                var anyCompanyLe = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
                    .AnyAsync(le => le.CompanyId == user.CompanyId && !le.IsDeleted && le.Status == "Active", cancellationToken);
                if (!anyCompanyLe)
                {
                    result.Add(new AuthorizedEntityDto(
                        user.Company.PublicId,
                        user.Company.Name,
                        null,
                        null,
                        user.Company.CountryCode,
                        user.PublicId));
                }
                continue;
            }

            foreach (var le in les)
            {
                result.Add(new AuthorizedEntityDto(
                    user.Company.PublicId,
                    user.Company.Name,
                    le.PublicId,
                    le.Name,
                    le.CountryCode,
                    user.PublicId));
            }
        }

        return result;
    }

    async Task<EntitySessionContext> ResolveDefaultEntityContextAsync(
        long? globalIdentityId,
        User user,
        CancellationToken cancellationToken)
    {
        Guid? gpid = null;
        if (globalIdentityId is long gid)
        {
            gpid = await db.GlobalIdentities.IgnoreQueryFilters().AsNoTracking()
                .Where(g => g.Id == gid)
                .Select(g => (Guid?)g.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        GpLegalEntity? le = null;
        if (globalIdentityId is long identityId)
        {
            var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
                db, identityId, user, cancellationToken);
            var roles = await LoadRolesAsync(user.Id, user.CompanyId, cancellationToken);
            if (IsMemberEmployeeLogin(user, roles))
            {
                var homeId = await UserEntityMembership.ResolveMemberHomeLegalEntityIdAsync(
                    db, identityId, user, cancellationToken);
                if (homeId is long hid)
                {
                    le = authorized.FirstOrDefault(row => row.Id == hid);
                    if (le is null)
                    {
                        le = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
                            .FirstOrDefaultAsync(
                                row => row.Id == hid && !row.IsDeleted && row.Status == "Active",
                                cancellationToken);
                    }
                }
            }
            le ??= authorized.FirstOrDefault();
        }

        return new EntitySessionContext(
            globalIdentityId,
            gpid,
            le?.Id,
            le?.PublicId,
            le?.Name,
            le?.CountryCode ?? user.Company.CountryCode);
    }

    /// <summary>
    /// True when this login is a pure Member/Employee self-service account (any country).
    /// Multi-entity admins / Finance / managers keep the entity picker.
    /// </summary>
    static bool IsMemberEmployeeLogin(User user, IReadOnlyList<string> roles)
    {
        if (user.IsSystemAdmin) return false;
        if (user.EmployeeId is null) return false;
        var normalized = roles
            .Select(r => (r ?? string.Empty).Trim().ToUpperInvariant())
            .Where(r => r.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        if (normalized.Count == 0) return true;
        return normalized.All(r => r is "MEMBER" or "EMPLOYEE");
    }

    async Task<EntitySessionContext> RestoreEntityContextFromRefreshAsync(
        RefreshToken stored,
        User user,
        CancellationToken cancellationToken)
    {
        long? gid = stored.GlobalIdentityId;
        Guid? gpid = null;
        if (gid is long identityId)
        {
            gpid = await db.GlobalIdentities.IgnoreQueryFilters().AsNoTracking()
                .Where(g => g.Id == identityId && !g.IsDeleted && g.IsActive)
                .Select(g => (Guid?)g.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
            if (gpid is null)
                throw new UnauthorizedAccessException("Global identity is inactive or revoked.");
        }
        else
        {
            var link = await db.GlobalIdentityUsers.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted && m.LinkStatus == "Verified", cancellationToken);
            if (link is not null)
            {
                gid = link.GlobalIdentityId;
                gpid = await db.GlobalIdentities.IgnoreQueryFilters().AsNoTracking()
                    .Where(g => g.Id == link.GlobalIdentityId && !g.IsDeleted && g.IsActive)
                    .Select(g => (Guid?)g.PublicId)
                    .FirstOrDefaultAsync(cancellationToken);
            }
        }

        long? leid = stored.LegalEntityId;
        Guid? lepid = stored.LegalEntityPublicId;
        string? leName = null;
        string? country = stored.CountryCode;

        if (leid is long legalId)
        {
            var le = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == legalId && row.CompanyId == user.CompanyId && !row.IsDeleted && row.Status == "Active", cancellationToken);
            if (le is null)
                throw new UnauthorizedAccessException("Stored legal entity is no longer available.");
            if (gid is long restoreGid && !user.IsSystemAdmin)
                await UserEntityMembership.EnsureAccessAsync(db, restoreGid, user.Id, le.Id, cancellationToken);
            lepid = le.PublicId;
            leName = le.Name;
            country = le.CountryCode;
            leid = le.Id;
        }
        else if (lepid is Guid publicLe)
        {
            var le = await db.Set<GpLegalEntity>().IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == publicLe && row.CompanyId == user.CompanyId && !row.IsDeleted && row.Status == "Active", cancellationToken);
            if (le is null)
                throw new UnauthorizedAccessException("Stored legal entity is no longer available.");
            if (gid is long restoreGid && !user.IsSystemAdmin)
                await UserEntityMembership.EnsureAccessAsync(db, restoreGid, user.Id, le.Id, cancellationToken);
            leid = le.Id;
            leName = le.Name;
            country = le.CountryCode;
        }
        else
        {
            // No sticky LE on refresh: only bind an authorized default — never company-first LE.
            return await ResolveDefaultEntityContextAsync(gid, user, cancellationToken);
        }

        return new EntitySessionContext(gid, gpid, leid, lepid, leName, country);
    }

    async Task EnsureMembershipAsync(long globalIdentityId, long userId, long companyId, CancellationToken cancellationToken)
    {
        var ok = await db.GlobalIdentityUsers.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.GlobalIdentityId == globalIdentityId
                && m.UserId == userId
                && m.CompanyId == companyId
                && !m.IsDeleted
                && m.LinkStatus == "Verified", cancellationToken);
        if (!ok)
            throw new AuthException("Session is not authorized for this company membership.");
    }

    async Task<(User User, EntitySessionContext Context)> ResolveMembershipTargetAsync(
        long globalIdentityId,
        Guid companyPublicId,
        Guid? legalEntityPublicId,
        CancellationToken cancellationToken)
    {
        var identity = await db.GlobalIdentities.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == globalIdentityId && !g.IsDeleted && g.IsActive, cancellationToken)
            ?? throw new AuthException("Identity was not found.");

        var links = await db.GlobalIdentityUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.GlobalIdentityId == globalIdentityId && !m.IsDeleted && m.LinkStatus == "Verified")
            .ToListAsync(cancellationToken);
        var userIds = links.Select(l => l.UserId).ToList();
        var user = await db.Users.IgnoreQueryFilters()
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u => userIds.Contains(u.Id)
                && u.Company.PublicId == companyPublicId
                && !u.IsDeleted
                && u.IsActive, cancellationToken)
            ?? throw new UnauthorizedAccessException("You are not authorized for that company.");

        var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
            db, identity.Id, user, cancellationToken);

        GpLegalEntity? le;
        if (legalEntityPublicId is Guid lePublic)
        {
            le = authorized.FirstOrDefault(row => row.PublicId == lePublic);
            if (le is null)
                throw new UnauthorizedAccessException("You are not authorized for that legal entity.");
        }
        else
        {
            le = authorized.FirstOrDefault()
                ?? throw new UnauthorizedAccessException("No authorized legal entity is available for this membership.");
        }

        if (user.IsSystemAdmin)
        {
            await activityLogger.LogAsync(
                "Auth",
                "EntitySelectAdmin",
                $"System admin bound session to legal entity {le.Name} ({le.PublicId})",
                "LegalEntity",
                le.PublicId,
                user.CompanyId,
                user.Id,
                cancellationToken);
        }

        var ctx = new EntitySessionContext(
            identity.Id,
            identity.PublicId,
            le.Id,
            le.PublicId,
            le.Name,
            le.CountryCode ?? user.Company.CountryCode);
        return (user, ctx);
    }

    MeDto ToMeShell(string email, User sample, IReadOnlyList<AuthorizedEntityDto> entities) =>
        new(
            sample.PublicId,
            email,
            sample.FirstName,
            sample.LastName,
            sample.Company.PublicId,
            sample.Company.Name,
            false,
            Array.Empty<string>(),
            Array.Empty<string>(),
            false,
            false,
            null,
            null,
            null,
            null,
            entities);

    string CreateSelectionToken(long globalIdentityId, Guid publicId)
    {
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();
        var payload = $"{globalIdentityId}.{publicId}.{exp}";
        var sig = Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(jwtOptions.Value.SecretKey),
            Encoding.UTF8.GetBytes(payload)));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{payload}.{sig}"))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    long? ParseSelectionToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        try
        {
            var padded = token.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
            }
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            var parts = raw.Split('.');
            if (parts.Length != 4) return null;
            if (!long.TryParse(parts[0], out var gid)) return null;
            if (!long.TryParse(parts[2], out var exp)) return null;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp) return null;
            var payload = $"{parts[0]}.{parts[1]}.{parts[2]}";
            var expected = Convert.ToHexString(HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(jwtOptions.Value.SecretKey),
                Encoding.UTF8.GetBytes(payload)));
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected),
                    Encoding.UTF8.GetBytes(parts[3])))
                return null;
            return gid;
        }
        catch
        {
            return null;
        }
    }
}
