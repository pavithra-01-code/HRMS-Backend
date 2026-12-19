using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hrms.Access;
using BCrypt.Net;
using Hrms.Constant.Notification;
using Hrms.Constant.Options;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class AuthService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IOptions<JwtOptions> jwtOptions,
    IOptions<AppOptions> appOptions,
    IOptions<PasswordResetOptions> passwordResetOptions,
    IEmailSender emailSender,
    IActivityLogger activityLogger,
    ILogger<AuthService> logger,
    RefreshRotationCache refreshRotationCache) : IAuthService
{
    public async Task<AuthResult> LoginAsync(string email, string password, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var lockoutSettings = passwordResetOptions.Value;
        var maxAttempts = Math.Max(1, lockoutSettings.MaxFailedAccessAttempts);
        var lockoutMinutes = Math.Max(1, lockoutSettings.LockoutMinutes);

        email = email.Trim();
        password = password.Trim();
        var normalized = email.ToUpperInvariant();

        var identity = await db.GlobalIdentities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.NormalizedEmail == normalized && !g.IsDeleted && g.IsActive, cancellationToken);

        // Deterministic: never "newest of duplicates". Prefer GlobalIdentity memberships; else exact single User.
        var memberships = identity is null
            ? []
            : await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .Where(m => m.GlobalIdentityId == identity.Id && !m.IsDeleted && m.LinkStatus == "Verified")
                .ToListAsync(cancellationToken);

        User? user;
        if (memberships.Count > 0)
        {
            var userIds = memberships.Select(m => m.UserId).ToList();
            var candidates = await db.Users.IgnoreQueryFilters()
                .Include(u => u.Company)
                .Where(u => userIds.Contains(u.Id) && !u.IsDeleted && u.IsActive)
                .ToListAsync(cancellationToken);
            if (candidates.Count == 0)
                throw new AuthException("Invalid email or password.");

            // Prefer live User hashes — GlobalIdentity.PasswordHash can be stale after reset/backfill.
            if (!TryVerifyPassword(
                    password,
                    candidates.Select(c => c.PasswordHash).Append(identity!.PasswordHash),
                    out var matchedHash))
            {
                var probe = candidates.OrderByDescending(c => c.LastLoginDate).First();
                await RegisterFailedLoginAsync(probe, email, maxAttempts, lockoutMinutes, ip, userAgent, cancellationToken);
                throw new AuthException("Invalid email or password.");
            }

            if (!string.IsNullOrEmpty(matchedHash) && identity.PasswordHash != matchedHash)
                identity.PasswordHash = matchedHash;

            // Multi-User OR multi-authorized LE for a single User → entity picker.
            // Member/Employee accounts are filtered to their home LE inside BuildAuthorizedEntitiesAsync,
            // so they auto-enter without the picker (any country).
            var previewEntities = await BuildAuthorizedEntitiesAsync(identity.Id, cancellationToken);
            var distinctEntityKeys = previewEntities
                .Select(e => (e.CompanyId, e.LegalEntityId))
                .Distinct()
                .Count();

            // Prefer the employee-linked Member when multiple User rows exist.
            var preferredMember = candidates
                .OrderByDescending(c => c.EmployeeId.HasValue)
                .ThenByDescending(c => c.LastLoginDate)
                .FirstOrDefault();
            var autoBindMember = false;
            if (preferredMember is not null)
            {
                var probeRoles = await LoadRolesAsync(
                    preferredMember.Id, preferredMember.CompanyId, cancellationToken);
                if (preferredMember.EmployeeId is not null && probeRoles.Count == 0)
                    probeRoles = await EnsureEmployeeRoleAsync(preferredMember, cancellationToken);
                if (IsMemberEmployeeLogin(preferredMember, probeRoles))
                {
                    // Home LE filter already collapsed the list, or home LE is resolvable.
                    var homeId = await UserEntityMembership.ResolveMemberHomeLegalEntityIdAsync(
                        db, identity.Id, preferredMember, cancellationToken);
                    autoBindMember = distinctEntityKeys <= 1 || homeId is not null;
                }
            }

            if (!autoBindMember && (candidates.Count > 1 || distinctEntityKeys > 1))
            {
                var selectionToken = CreateSelectionToken(identity.Id, identity.PublicId);
                return new AuthResult(
                    string.Empty,
                    string.Empty,
                    DateTime.UtcNow,
                    ToMeShell(email, candidates[0], previewEntities),
                    RequiresEntitySelection: true,
                    SelectionToken: selectionToken,
                    AvailableEntities: previewEntities);
            }

            user = autoBindMember ? preferredMember! : candidates[0];
            if (user.LockoutEndDate is { } lockedUntil && lockedUntil > DateTime.UtcNow)
                throw new AuthException("Account is locked. Try again later.");
        }
        else
        {
            // Legacy path: require a unique active User for this email (no silent newest-pick).
            var matches = await db.Users
                .IgnoreQueryFilters()
                .Include(u => u.Company)
                .Where(u => u.NormalizedEmail == normalized && !u.IsDeleted)
                .ToListAsync(cancellationToken);
            if (matches.Count == 0)
                throw new AuthException("Invalid email or password.");
            if (matches.Count > 1)
            {
                logger.LogWarning(
                    "Login blocked: {Count} User rows share NormalizedEmail {Email}. Resolve via GlobalIdentity linking.",
                    matches.Count,
                    email);
                throw new AuthException("Multiple accounts share this email. Contact an administrator to link your identity.");
            }

            user = matches[0];
            if (!user.IsActive)
                throw new AuthException("Invalid email or password.");
            if (user.LockoutEndDate is { } lockout && lockout > DateTime.UtcNow)
                throw new AuthException("Account is locked. Try again later.");

            if (!TryVerifyPassword(password, [user.PasswordHash], out _))
            {
                await RegisterFailedLoginAsync(user, email, maxAttempts, lockoutMinutes, ip, userAgent, cancellationToken);
                throw new AuthException("Invalid email or password.");
            }

            identity = await EnsureGlobalIdentityForUserAsync(user, cancellationToken);
            if (!string.IsNullOrEmpty(user.PasswordHash) && identity.PasswordHash != user.PasswordHash)
                identity.PasswordHash = user.PasswordHash;
        }

        user.FailedAccessCount = 0;
        user.LockoutEndDate = null;
        user.LastLoginDate = DateTime.UtcNow;

        var entityCtx = await ResolveDefaultEntityContextAsync(identity?.Id, user, cancellationToken);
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
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await db.Entry(user).ReloadAsync(cancellationToken);
            user.FailedAccessCount = 0;
            user.LockoutEndDate = null;
            user.LastLoginDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        var roles = await EnsureEmployeeRoleAsync(user, cancellationToken);
        var permissions = await LoadPermissionsAsync(user.Id, user.CompanyId, user.IsSystemAdmin, cancellationToken);
        var available = identity is null
            ? Array.Empty<AuthorizedEntityDto>()
            : await BuildAuthorizedEntitiesAsync(identity.Id, cancellationToken);
        var me = ToMe(user, permissions, roles, entityCtx, available);
        var (access, refresh, expires, _) = await IssueTokensAsync(user, session.Id, ip, userAgent, me, entityCtx, cancellationToken);
        await WriteLoginHistoryAsync(user, email, true, null, ip, userAgent, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        if (displayName.Length == 0) displayName = user.Email;
        await activityLogger.LogAsync(
            "Auth",
            "Login",
            $"{displayName} signed in",
            "User",
            user.PublicId,
            user.CompanyId,
            user.Id,
            cancellationToken);
        return new AuthResult(access, refresh, expires, me);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new AuthException("Session expired. Sign in again.");

        var presentedHash = Sha256(refreshToken.Trim());
        var replay = refreshRotationCache.TryGet(presentedHash);
        if (replay is not null)
            return replay;

        // Do not bind refresh DB I/O to RequestAborted: React remounts / parallel My Space
        // cancellations otherwise throw TaskCanceledException and freeze the VS debugger.
        var stored = await db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == presentedHash, CancellationToken.None);

        if (stored is null)
        {
            replay = refreshRotationCache.TryGet(presentedHash);
            if (replay is not null)
                return replay;
            throw new AuthException("Session expired. Sign in again.");
        }

        const int expiryGraceSeconds = 30;
        var expired = stored.ExpiresAt < DateTime.UtcNow.AddSeconds(-expiryGraceSeconds);

        if (stored.RevokedAt is not null || expired)
        {
            replay = refreshRotationCache.TryGet(presentedHash);
            if (replay is not null)
                return replay;

            if (stored.RevokedAt is not null
                && stored.ReplacedByTokenId is long replacedId
                && stored.RevokedAt >= DateTime.UtcNow.AddMinutes(-2))
            {
                stored = await db.RefreshTokens.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(t => t.Id == replacedId, cancellationToken);
                if (stored is not null
                    && stored.RevokedAt is null
                    && stored.ExpiresAt >= DateTime.UtcNow.AddSeconds(-expiryGraceSeconds))
                {
                    // Concurrent refresh: rotate from the replacement row; cookie will be updated again.
                }
                else
                {
                    throw new AuthException("Session expired. Sign in again.");
                }
            }
            else
            {
                throw new AuthException("Session expired. Sign in again.");
            }
        }

        var user = await db.Users.IgnoreQueryFilters()
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u => u.Id == stored.UserId && !u.IsDeleted && u.IsActive, cancellationToken)
            ?? throw new AuthException("Session expired. Sign in again.");

        // Restore entity from refresh/session — never from User.CompanyId alone for LE.
        // Revoked UserEntityAccess / inactive identity throws UnauthorizedAccessException (403).
        var entityCtx = await RestoreEntityContextFromRefreshAsync(stored, user, cancellationToken);
        if (entityCtx.GlobalIdentityId is long gid)
        {
            await EnsureMembershipAsync(gid, user.Id, user.CompanyId, cancellationToken);
            if (entityCtx.LegalEntityId is long restoreLe && !user.IsSystemAdmin)
                await UserEntityMembership.EnsureAccessAsync(db, gid, user.Id, restoreLe, cancellationToken);
        }

        stored.RevokedAt = DateTime.UtcNow;
        var roles = await EnsureEmployeeRoleAsync(user, cancellationToken);
        var permissions = await LoadPermissionsAsync(user.Id, user.CompanyId, user.IsSystemAdmin, cancellationToken);
        var available = entityCtx.GlobalIdentityId is long identityId
            ? await BuildAuthorizedEntitiesAsync(identityId, cancellationToken)
            : Array.Empty<AuthorizedEntityDto>();
        var me = ToMe(user, permissions, roles, entityCtx, available);
        var (access, refresh, expires, newId) = await IssueTokensAsync(user, stored.SessionId, ip, userAgent, me, entityCtx, cancellationToken);
        stored.ReplacedByTokenId = newId;
        await db.SaveChangesAsync(cancellationToken);
        var result = new AuthResult(access, refresh, expires, me);
        refreshRotationCache.Store(presentedHash, result);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;
        var hash = Sha256(refreshToken);
        var stored = await db.RefreshTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (stored is null || stored.RevokedAt is not null)
            return;
        stored.RevokedAt = DateTime.UtcNow;
        if (stored.SessionId is long sessionId)
        {
            var session = await db.UserSessions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
            if (session is not null && session.EndedAt is null)
            {
                session.EndedAt = DateTime.UtcNow;
                session.EndReason = "logout";
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<MeDto> GetMeAsync(CancellationToken cancellationToken)
    {
        if (currentUser is not { UserId: long userId, CompanyId: long companyId })
            throw new AuthException("Not authenticated.");

        var user = await db.Users.IgnoreQueryFilters()
            .Include(u => u.Company)
            .FirstAsync(u => u.Id == userId, cancellationToken);
        var roles = currentUser.Roles.Count > 0
            ? currentUser.Roles.ToList()
            : await EnsureEmployeeRoleAsync(user, cancellationToken);
        var permissions = currentUser.Permissions.Count > 0
            ? currentUser.Permissions.ToList()
            : await LoadPermissionsAsync(userId, companyId, user.IsSystemAdmin, cancellationToken);
        var entityCtx = new EntitySessionContext(
            currentUser.GlobalIdentityId,
            currentUser.GlobalIdentityPublicId,
            currentUser.LegalEntityId,
            currentUser.LegalEntityPublicId,
            null,
            currentUser.CountryCode);
        if (entityCtx.LegalEntityId is long leId && entityCtx.LegalEntityName is null)
        {
            var leName = await db.Set<Hrms.Entities.GlobalPayroll.GpLegalEntity>().AsNoTracking()
                .Where(le => le.Id == leId)
                .Select(le => le.Name)
                .FirstOrDefaultAsync(cancellationToken);
            entityCtx = entityCtx with { LegalEntityName = leName };
        }
        var available = currentUser.GlobalIdentityId is long gid
            ? await BuildAuthorizedEntitiesAsync(gid, cancellationToken)
            : Array.Empty<AuthorizedEntityDto>();
        return ToMe(user, permissions, roles, entityCtx, available);
    }

    public async Task RequestPasswordResetAsync(string email, string? ip, CancellationToken cancellationToken)
    {
        var normalized = (email ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0 || !normalized.Contains('@', StringComparison.Ordinal))
            return;

        var user = await db.Users.IgnoreQueryFilters()
            .Include(row => row.Company)
            .FirstOrDefaultAsync(row => row.NormalizedEmail == normalized && !row.IsDeleted, cancellationToken);

        // Same response whether or not the account exists (anti-enumeration).
        if (user is null || !user.IsActive)
            return;

        var settings = passwordResetOptions.Value;
        var hours = Math.Max(1, settings.TokenLifetimeHours);
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var expiresAt = DateTime.UtcNow.AddHours(hours);

        var open = await db.PasswordResetTokens.IgnoreQueryFilters()
            .Where(row => row.UserId == user.Id && row.ConsumedAt == null && row.ExpiresAt > DateTime.UtcNow)
            .ToListAsync(cancellationToken);
        foreach (var prior in open)
            prior.ConsumedAt = DateTime.UtcNow;

        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            CompanyId = user.CompanyId,
            UserId = user.Id,
            TokenHash = Sha256(rawToken),
            ExpiresAt = expiresAt,
            RequestedByIp = Truncate(ip, 64),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = user.Id
        });
        await db.SaveChangesAsync(cancellationToken);

        var publicUrl = (appOptions.Value.PublicUrl ?? string.Empty).TrimEnd('/');
        var resetUrl = $"{publicUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        if (displayName.Length == 0)
            displayName = user.Email;
        var expiresLabel = expiresAt.ToString("dd MMM yyyy HH:mm") + " UTC";
        var body = EmailNotificationTemplates.RenderPasswordReset(displayName, resetUrl, expiresLabel);

        try
        {
            await emailSender.SendAsync(user.Email, "Reset your Aetram HRMS password", body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Password reset email failed for {Email}", user.Email);
            throw new InvalidOperationException("Could not send the reset email. Please try again later.");
        }
    }

    public async Task ResetPasswordAsync(string token, string newPassword, string confirmPassword, CancellationToken cancellationToken)
    {
        var raw = (token ?? string.Empty).Trim();
        if (raw.Length == 0)
            throw new InvalidOperationException("Reset link is invalid or has expired.");

        var password = newPassword ?? string.Empty;
        if (password.Length < 8)
            throw new InvalidOperationException("Password must be at least 8 characters.");
        if (password != (confirmPassword ?? string.Empty))
            throw new InvalidOperationException("Passwords do not match.");

        var hash = Sha256(raw);
        var row = await db.PasswordResetTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        if (row is null || row.ConsumedAt is not null || row.ExpiresAt < DateTime.UtcNow)
            throw new InvalidOperationException("Reset link is invalid or has expired.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == row.UserId && !item.IsDeleted, cancellationToken);
        if (user is null || !user.IsActive)
            throw new InvalidOperationException("Reset link is invalid or has expired.");

        if (!string.IsNullOrEmpty(user.PasswordHash))
        {
            db.PasswordHistories.Add(new PasswordHistory
            {
                CompanyId = user.CompanyId,
                UserId = user.Id,
                PasswordHash = user.PasswordHash,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id
            });
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        user.MustChangePassword = false;
        user.FailedAccessCount = 0;
        user.LockoutEndDate = null;
        user.ModifiedDate = DateTime.UtcNow;
        user.ModifiedBy = user.Id;
        row.ConsumedAt = DateTime.UtcNow;

        var identityLink = await db.GlobalIdentityUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted, cancellationToken);
        if (identityLink is not null)
        {
            var identity = await db.GlobalIdentities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(g => g.Id == identityLink.GlobalIdentityId && !g.IsDeleted, cancellationToken);
            if (identity is not null)
            {
                identity.PasswordHash = user.PasswordHash;
                identity.ModifiedDate = DateTime.UtcNow;
                identity.ModifiedBy = user.Id;
            }
        }

        var refreshTokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(item => item.UserId == user.Id && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var refresh in refreshTokens)
            refresh.RevokedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        if (displayName.Length == 0) displayName = user.Email;
        await activityLogger.LogAsync(
            "Auth",
            "PasswordReset",
            $"{displayName} updated their password",
            "User",
            user.PublicId,
            user.CompanyId,
            user.Id,
            cancellationToken);
    }

    async Task<(string Access, string Refresh, DateTime Expires, long RefreshId)> IssueTokensAsync(
        User user,
        long? sessionId,
        string? ip,
        string? userAgent,
        MeDto me,
        EntitySessionContext entityCtx,
        CancellationToken cancellationToken)
    {
        var jwt = jwtOptions.Value;
        var expires = DateTime.UtcNow.AddMinutes(jwt.AccessTokenMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey));
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.PublicId.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(AuthClaimTypes.UserId, user.Id.ToString()),
            new(AuthClaimTypes.CompanyId, user.CompanyId.ToString()),
            new(AuthClaimTypes.PublicCompanyId, user.Company.PublicId.ToString()),
            new(AuthClaimTypes.IsSystemAdmin, user.IsSystemAdmin ? "1" : "0"),
            new(AuthClaimTypes.IsSelfService, me.IsSelfServiceOnly ? "1" : "0"),
            new(AuthClaimTypes.IsLineManager, me.IsLineManagerOnly ? "1" : "0")
        };
        if (sessionId is long sid)
            claims.Add(new Claim(AuthClaimTypes.SessionId, sid.ToString()));
        if (entityCtx.GlobalIdentityId is long gid)
            claims.Add(new Claim(AuthClaimTypes.GlobalIdentityId, gid.ToString()));
        if (entityCtx.GlobalIdentityPublicId is Guid gpid)
            claims.Add(new Claim(AuthClaimTypes.GlobalIdentityPublicId, gpid.ToString()));
        if (entityCtx.LegalEntityId is long leid)
            claims.Add(new Claim(AuthClaimTypes.LegalEntityId, leid.ToString()));
        if (entityCtx.LegalEntityPublicId is Guid lepid)
            claims.Add(new Claim(AuthClaimTypes.LegalEntityPublicId, lepid.ToString()));
        if (!string.IsNullOrWhiteSpace(entityCtx.CountryCode))
            claims.Add(new Claim(AuthClaimTypes.CountryCode, entityCtx.CountryCode));

        foreach (var role in me.Roles)
            claims.Add(new Claim(ClaimTypes.Role, role));
        var token = new JwtSecurityToken(
            jwt.Issuer,
            jwt.Audience,
            claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var access = new JwtSecurityTokenHandler().WriteToken(token);

        if (sessionId is long sessionKey)
        {
            var session = await db.UserSessions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == sessionKey, cancellationToken);
            if (session is not null)
            {
                session.GlobalIdentityId = entityCtx.GlobalIdentityId;
                session.LegalEntityId = entityCtx.LegalEntityId;
                session.LegalEntityPublicId = entityCtx.LegalEntityPublicId;
                session.CountryCode = entityCtx.CountryCode;
                session.LastSeenAt = DateTime.UtcNow;
            }
        }

        var refreshRaw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var row = new RefreshToken
        {
            CompanyId = user.CompanyId,
            UserId = user.Id,
            SessionId = sessionId,
            GlobalIdentityId = entityCtx.GlobalIdentityId,
            LegalEntityId = entityCtx.LegalEntityId,
            LegalEntityPublicId = entityCtx.LegalEntityPublicId,
            CountryCode = entityCtx.CountryCode,
            TokenHash = Sha256(refreshRaw),
            ExpiresAt = DateTime.UtcNow.AddDays(jwt.RefreshTokenDays),
            CreatedByIp = ip,
            UserAgent = Truncate(userAgent, 512),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = user.Id
        };
        db.RefreshTokens.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (access, refreshRaw, expires, row.Id);
    }

    async Task<List<string>> LoadPermissionsAsync(long userId, long companyId, bool isSystemAdmin, CancellationToken cancellationToken)
    {
        if (isSystemAdmin)
            return await db.Permissions.IgnoreQueryFilters().AsNoTracking()
                .Where(p => !p.IsDeleted && p.IsActive)
                .Select(p => p.Code)
                .ToListAsync(cancellationToken);

        return await (
            from ur in db.UserRoles.IgnoreQueryFilters()
            join rp in db.RolePermissions.IgnoreQueryFilters() on ur.RoleId equals rp.RoleId
            join p in db.Permissions.IgnoreQueryFilters() on rp.PermissionId equals p.Id
            where ur.UserId == userId && ur.CompanyId == companyId && !ur.IsDeleted
                  && !rp.IsDeleted && !p.IsDeleted && p.IsActive
            select p.Code).Distinct().ToListAsync(cancellationToken);
    }

    async Task WriteLoginHistoryAsync(User? user, string email, bool success, string? reason, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        db.LoginHistories.Add(new LoginHistory
        {
            CompanyId = user?.CompanyId ?? 0,
            UserId = user?.Id,
            Email = Truncate(email, 256),
            IsSuccess = success,
            FailureReason = reason,
            IpAddress = ip,
            UserAgent = Truncate(userAgent, 512),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = user?.Id
        });
        await Task.CompletedTask;
        cancellationToken.ThrowIfCancellationRequested();
    }

    async Task<List<string>> LoadRolesAsync(long userId, long companyId, CancellationToken cancellationToken) =>
        await (
            from ur in db.UserRoles.IgnoreQueryFilters()
            join role in db.Roles.IgnoreQueryFilters() on ur.RoleId equals role.Id
            where ur.UserId == userId && ur.CompanyId == companyId && !ur.IsDeleted && !role.IsDeleted
            select role.Name).Distinct().ToListAsync(cancellationToken);

    /// <summary>
    /// Linked employees with no UserRoles row hang the SPA on "Loading workspace…".
    /// Assign the company Employee/Member role once so login and refresh always return a shell role.
    /// </summary>
    async Task<List<string>> EnsureEmployeeRoleAsync(User user, CancellationToken cancellationToken)
    {
        var roles = await LoadRolesAsync(user.Id, user.CompanyId, cancellationToken);
        if (roles.Count > 0 || user.IsSystemAdmin || user.EmployeeId is null)
            return roles;

        var roleId = await FindSelfServiceRoleIdAsync(user.CompanyId, cancellationToken);
        if (roleId is not long id)
            return roles;

        var alreadyLinked = await db.UserRoles.IgnoreQueryFilters()
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == id && !ur.IsDeleted, cancellationToken);
        if (!alreadyLinked)
        {
            db.UserRoles.Add(new UserRole
            {
                PublicId = Guid.NewGuid(),
                CompanyId = user.CompanyId,
                UserId = user.Id,
                RoleId = id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return await LoadRolesAsync(user.Id, user.CompanyId, cancellationToken);
    }

    async Task<long?> FindSelfServiceRoleIdAsync(long companyId, CancellationToken cancellationToken)
    {
        var companyRoles = await db.Roles.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsActive && !item.IsDeleted
                && (item.NormalizedName == "MEMBER" || item.NormalizedName == "EMPLOYEE"
                    || item.Name == "Member" || item.Name == "Employee"))
            .Select(item => new { item.Id, item.Name, item.NormalizedName })
            .ToListAsync(cancellationToken);
        var match = companyRoles.FirstOrDefault(item => item.NormalizedName == "MEMBER" || item.Name == "Member")
            ?? companyRoles.FirstOrDefault();
        if (match is not null)
            return match.Id;

        var anyRoles = await db.Roles.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.IsActive && !item.IsDeleted
                && (item.NormalizedName == "MEMBER" || item.NormalizedName == "EMPLOYEE"
                    || item.Name == "Member" || item.Name == "Employee"))
            .Select(item => new { item.Id, item.Name, item.NormalizedName })
            .ToListAsync(cancellationToken);
        return (anyRoles.FirstOrDefault(item => item.NormalizedName == "MEMBER" || item.Name == "Member")
            ?? anyRoles.FirstOrDefault())?.Id;
    }

    static MeDto ToMe(
        User user,
        IReadOnlyList<string> permissions,
        IReadOnlyList<string> roles,
        EntitySessionContext entityCtx,
        IReadOnlyList<AuthorizedEntityDto> available) =>
        new(
            user.PublicId,
            user.Email,
            user.FirstName,
            user.LastName,
            user.Company.PublicId,
            user.Company.Name,
            user.IsSystemAdmin,
            permissions,
            roles,
            AccessRules.IsSelfServiceOnly(user.IsSystemAdmin, roles),
            AccessRules.IsLineManagerOnly(user.IsSystemAdmin, roles),
            entityCtx.GlobalIdentityPublicId,
            entityCtx.LegalEntityPublicId,
            entityCtx.LegalEntityName,
            entityCtx.CountryCode,
            available);

    static bool TryVerifyPassword(string password, IEnumerable<string?> hashes, out string? matchedHash)
    {
        matchedHash = null;
        foreach (var hash in hashes.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.Ordinal))
        {
            try
            {
                if (BCrypt.Net.BCrypt.Verify(password, hash!))
                {
                    matchedHash = hash;
                    return true;
                }
            }
            catch (Exception)
            {
                // Malformed hash from a bad backfill — try the next candidate.
            }
        }
        return false;
    }

    static string Sha256(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}

public sealed class AuthException(string message) : Exception(message);

public sealed class DevBootstrapHostedService(
    IServiceScopeFactory scopes,
    IOptions<DevBootstrapOptions> options,
    IHostEnvironment environment,
    ILogger<DevBootstrapHostedService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (settings.Enabled && !string.IsNullOrWhiteSpace(settings.AdminPassword))
        {
            _ = RunBootstrapAsync(settings);
            return Task.CompletedTask;
        }

        if (environment.IsDevelopment())
            _ = RepairKnownRoleLoginsAsync();
        return Task.CompletedTask;
    }

    async Task RunBootstrapAsync(DevBootstrapOptions settings)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (!await db.Database.CanConnectAsync(connectTimeout.Token))
            {
                logger.LogWarning("Dev bootstrap skipped: database is not reachable.");
                return;
            }

            var company = await db.Companies.IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.Code == settings.CompanyCode && !c.IsDeleted);
            if (company is null)
            {
                company = new Company
                {
                    Code = settings.CompanyCode,
                    Name = settings.CompanyName,
                    TimeZoneId = "India Standard Time",
                    CurrencyCode = "INR",
                    FiscalYearStartMonth = 4,
                    CreatedDate = DateTime.UtcNow
                };
                db.Companies.Add(company);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"EXEC [plt].[uspSeedCompanyDefaults] @CompanyId = {company.Id}");
            }

            var email = settings.AdminEmail.Trim();
            var normalized = email.ToUpperInvariant();
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized && !u.IsDeleted);
            if (user is null)
            {
                user = new User
                {
                    CompanyId = company.Id,
                    Email = email,
                    NormalizedEmail = normalized,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(settings.AdminPassword),
                    FirstName = "Local",
                    LastName = "Admin",
                    IsSystemAdmin = true,
                    EmailConfirmed = true,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }

            var superAdmin = await db.Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.CompanyId == company.Id && r.NormalizedName == "SUPER ADMIN" && !r.IsDeleted);
            if (superAdmin is not null
                && !await db.UserRoles.IgnoreQueryFilters().AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == superAdmin.Id && !ur.IsDeleted))
            {
                db.UserRoles.Add(new UserRole
                {
                    CompanyId = company.Id,
                    UserId = user.Id,
                    RoleId = superAdmin.Id,
                    CreatedDate = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            var actor = scope.ServiceProvider.GetRequiredService<HttpCurrentUserService>();
            actor.IsSystemAdmin = true;
            actor.UserId = user.Id;
            await new DemoDataSeeder(db, logger).SeedAsync(user, CancellationToken.None);

            logger.LogInformation("Dev bootstrap ready. Sign in as {Email} against company {Code}.", email, company.Code);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Dev bootstrap failed. The API will still start.");
        }
    }

    async Task RepairKnownRoleLoginsAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (!await db.Database.CanConnectAsync(connectTimeout.Token))
            {
                logger.LogWarning("Role login repair skipped: database is not reachable.");
                return;
            }

            var actor = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.NormalizedEmail == "ADMIN@LOCALHOST" && !row.IsDeleted)
                ?? await db.Users.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(row => row.IsSystemAdmin && !row.IsDeleted);
            if (actor is null)
            {
                logger.LogWarning("Role login repair skipped: no administrator user was found.");
                return;
            }

            await new DemoDataSeeder(db, logger).EnsureKnownRoleLoginsAsync(actor, CancellationToken.None);
            logger.LogInformation("Known role logins were checked.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Role login repair failed. The API will still start.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
