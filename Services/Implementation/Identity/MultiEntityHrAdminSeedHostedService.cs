#nullable enable
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Development-only: India/UAE HR Admin + UAE Finance fixtures + Candidate Flow Config permission isolation.
/// Idempotent. Does not run production migrations.
/// </summary>
public sealed class MultiEntityHrAdminSeedHostedService(
    IServiceScopeFactory scopes,
    IHostEnvironment environment,
    ILogger<MultiEntityHrAdminSeedHostedService> logger) : IHostedService
{
    const string DefaultPassword = "atm@123";
    /// <summary>Prefer ABS (LocalDB), then AIPL (Remote uatHRMS) — both carry IN/AE legal entities.</summary>
    static readonly string[] PreferredCompanyCodes = ["ABS", "AIPL", "ABSL"];

    static readonly (string Email, string FirstName, string LastName, string CountryCode)[] HrFixtures =
    [
        ("me.inonly@aetram.test", "India", "HR Admin", "IN"),
        ("me.uaeonly@aetram.test", "UAE", "HR Admin", "AE"),
        ("me.dual@aetram.test", "Dual", "HR Admin", "*"),
    ];

    static readonly (string Email, string FirstName, string LastName, string CountryCode)[] FinanceFixtures =
    [
        ("me.infinance@aetram.test", "India", "Finance", "IN"),
        ("me.uaefinance@aetram.test", "UAE", "Finance", "AE"),
    ];

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return Task.CompletedTask;

        _ = RunAsync();
        return Task.CompletedTask;
    }

    async Task RunAsync()
    {
        // Remote SQL often needs a warm-up after API start; retry before giving up on fixtures.
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                if (!await db.Database.CanConnectAsync(timeout.Token))
                {
                    logger.LogWarning(
                        "Multi-entity HR Admin seed attempt {Attempt}/3: database is not reachable.",
                        attempt);
                    await Task.Delay(TimeSpan.FromSeconds(3 * attempt));
                    continue;
                }

                await EnsurePermissionsAsync(db, timeout.Token);
                await StripConfigureFromHrAdminAsync(db, timeout.Token);
                await StripFinanceApproveFromHrAdminAsync(db, timeout.Token);
                await EnsureFixturesAsync(db, timeout.Token);
                logger.LogInformation(
                    "Multi-entity HR/Finance seed ready. HR: me.inonly / me.uaeonly / me.dual; Finance: me.infinance / me.uaefinance@aetram.test; password {Password}.",
                    DefaultPassword);
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Multi-entity HR Admin seed attempt {Attempt}/3 failed.", attempt);
                if (attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(3 * attempt));
            }
        }

        logger.LogWarning("Multi-entity HR Admin seed gave up after 3 attempts. The API will still start.");
    }

    static async Task EnsurePermissionsAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(
            """
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;
            ;WITH p(Code, Name, Module, Description) AS (
                SELECT v.Code, v.Name, v.Module, v.Description
                FROM (VALUES
                    (N'GlobalOnboarding.View', N'View Global Onboarding', N'GlobalOnboarding', N'View packs, assignments, and tracker'),
                    (N'GlobalOnboarding.Configure', N'Configure Global Onboarding', N'GlobalOnboarding', N'Candidate Flow Configuration (Super Admin only)'),
                    (N'GlobalPayroll.View', N'View Global Payroll', N'GlobalPayroll', N'View Global Payroll overview, runs, and reports'),
                    (N'GlobalPayroll.Configure', N'Configure Global Payroll', N'GlobalPayroll', N'Country setup, payroll setup, salary structures'),
                    (N'GlobalPayroll.HrApprove', N'HR Approve Global Payroll', N'GlobalPayroll', N'HR verify / approve payroll run to finance'),
                    (N'GlobalPayroll.FinanceApprove', N'Finance Approve Global Payroll', N'GlobalPayroll', N'Finance approve, lock, and release payroll / payslips')
                ) v(Code, Name, Module, Description)
            )
            INSERT INTO [sec].[Permission] ([Code], [Name], [Module], [Description])
            SELECT p.Code, p.Name, p.Module, p.Description
            FROM p
            WHERE NOT EXISTS (SELECT 1 FROM [sec].[Permission] x WHERE x.[Code] = p.Code AND x.[IsDeleted] = 0);

            INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
            SELECT r.[CompanyId], r.[Id], p.[Id]
            FROM [sec].[Role] r
            CROSS JOIN [sec].[Permission] p
            WHERE r.[NormalizedName] IN (N'SUPER ADMIN', N'HR ADMIN', N'HR ADMINISTRATOR')
              AND r.[IsDeleted] = 0
              AND p.[Code] IN (N'GlobalOnboarding.View', N'GlobalPayroll.View', N'GlobalPayroll.Configure', N'GlobalPayroll.HrApprove')
              AND p.[IsDeleted] = 0
              AND NOT EXISTS (
                  SELECT 1 FROM [sec].[RolePermission] rp
                  WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);

            INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
            SELECT r.[CompanyId], r.[Id], p.[Id]
            FROM [sec].[Role] r
            CROSS JOIN [sec].[Permission] p
            WHERE r.[NormalizedName] = N'SUPER ADMIN'
              AND r.[IsDeleted] = 0
              AND p.[Code] IN (N'GlobalOnboarding.Configure', N'GlobalPayroll.FinanceApprove')
              AND p.[IsDeleted] = 0
              AND NOT EXISTS (
                  SELECT 1 FROM [sec].[RolePermission] rp
                  WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);

            INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
            SELECT r.[CompanyId], r.[Id], p.[Id]
            FROM [sec].[Role] r
            CROSS JOIN [sec].[Permission] p
            WHERE r.[NormalizedName] IN (N'FINANCE', N'FINANCE ADMIN', N'FINANCE APPROVER')
              AND r.[IsDeleted] = 0
              AND p.[Code] IN (N'GlobalPayroll.View', N'GlobalPayroll.FinanceApprove')
              AND p.[IsDeleted] = 0
              AND NOT EXISTS (
                  SELECT 1 FROM [sec].[RolePermission] rp
                  WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0);
            """,
            cancellationToken);
    }

    static async Task StripFinanceApproveFromHrAdminAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        var financePermIds = await db.Permissions.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && (
                p.Code == Permissions.GlobalPayroll.FinanceApprove
                || p.Code == "global-payroll.finance-approve"))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        if (financePermIds.Count == 0) return;

        var hrRoleIds = await db.Roles.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && (
                r.NormalizedName == "HR ADMIN" || r.NormalizedName == "HR ADMINISTRATOR"))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        if (hrRoleIds.Count == 0) return;

        var grants = await db.RolePermissions.IgnoreQueryFilters()
            .Where(rp => !rp.IsDeleted
                && hrRoleIds.Contains(rp.RoleId)
                && financePermIds.Contains(rp.PermissionId))
            .ToListAsync(cancellationToken);

        foreach (var grant in grants)
        {
            grant.IsDeleted = true;
            grant.DeletedDate = DateTime.UtcNow;
            grant.ModifiedDate = DateTime.UtcNow;
        }

        if (grants.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    static async Task StripConfigureFromHrAdminAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        var configureIds = await db.Permissions.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && (
                p.Code == Permissions.GlobalOnboarding.Configure
                || p.Code == "global-onboarding.configure"))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        if (configureIds.Count == 0) return;

        var hrRoleIds = await db.Roles.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && (
                r.NormalizedName == "HR ADMIN" || r.NormalizedName == "HR ADMINISTRATOR"))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        if (hrRoleIds.Count == 0) return;

        var grants = await db.RolePermissions.IgnoreQueryFilters()
            .Where(rp => !rp.IsDeleted
                && hrRoleIds.Contains(rp.RoleId)
                && configureIds.Contains(rp.PermissionId))
            .ToListAsync(cancellationToken);

        foreach (var grant in grants)
        {
            grant.IsDeleted = true;
            grant.DeletedDate = DateTime.UtcNow;
            grant.ModifiedDate = DateTime.UtcNow;
        }

        if (grants.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    async Task EnsureFixturesAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        var company = await ResolveSeedCompanyAsync(db, cancellationToken);
        if (company is null)
        {
            logger.LogWarning("Multi-entity HR Admin seed skipped: no company with IN+AE legal entities found.");
            return;
        }

        var hrAdmin = await db.Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.CompanyId == company.Id
                     && !r.IsDeleted
                     && (r.NormalizedName == "HR ADMIN" || r.NormalizedName == "HR ADMINISTRATOR"),
                cancellationToken);
        if (hrAdmin is null)
        {
            // Create HR Admin role for the company if missing (Remote AIPL may lack it).
            hrAdmin = new Role
            {
                PublicId = Guid.NewGuid(),
                CompanyId = company.Id,
                Name = "HR Admin",
                NormalizedName = "HR ADMIN",
                Description = "Manage all HR processes",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            db.Roles.Add(hrAdmin);
            await db.SaveChangesAsync(cancellationToken);

            var viewPerm = await db.Permissions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Code == Permissions.GlobalOnboarding.View && !p.IsDeleted, cancellationToken);
            if (viewPerm is not null)
            {
                db.RolePermissions.Add(new RolePermission
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = company.Id,
                    RoleId = hrAdmin.Id,
                    PermissionId = viewPerm.Id,
                    CreatedDate = DateTime.UtcNow
                });
                await db.SaveChangesAsync(cancellationToken);
            }

            logger.LogInformation("Created HR Admin role for company {Code}.", company.Code);
        }

        var entities = await db.Set<GpLegalEntity>().IgnoreQueryFilters()
            .Where(le => le.CompanyId == company.Id && !le.IsDeleted && le.IsActive && le.Status == "Active")
            .ToListAsync(cancellationToken);
        var indiaLes = entities
            .Where(le => le.CountryCode.Equals("IN", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var uaeLes = entities
            .Where(le => le.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (indiaLes.Count == 0 || uaeLes.Count == 0)
        {
            logger.LogWarning("Multi-entity HR Admin seed skipped: IN/AE legal entities missing for {Code}.", company.Code);
            return;
        }

        foreach (var fixture in HrFixtures)
        {
            var user = await EnsureUserAsync(db, company.Id, fixture, cancellationToken);
            await EnsureUserRoleAsync(db, user, hrAdmin, cancellationToken);
            var identity = await EnsureGlobalIdentityAsync(db, user, cancellationToken);
            await BindCountryEntitiesAsync(
                db, identity.Id, user, fixture.CountryCode, indiaLes, uaeLes, cancellationToken);
        }

        var financeAdmin = await EnsureFinanceAdminRoleAsync(db, company.Id, cancellationToken);
        foreach (var financeFixture in FinanceFixtures)
        {
            var financeUser = await EnsureUserAsync(db, company.Id, financeFixture, cancellationToken);
            await EnsureUserRoleAsync(db, financeUser, financeAdmin, cancellationToken);
            var financeIdentity = await EnsureGlobalIdentityAsync(db, financeUser, cancellationToken);
            await BindCountryEntitiesAsync(
                db, financeIdentity.Id, financeUser, financeFixture.CountryCode, indiaLes, uaeLes, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Multi-entity fixtures bound to company {Code} (Id={CompanyId}).", company.Code, company.Id);
    }

    static async Task BindCountryEntitiesAsync(
        HrmsDbContext db,
        long identityId,
        User user,
        string countryCode,
        List<GpLegalEntity> indiaLes,
        List<GpLegalEntity> uaeLes,
        CancellationToken cancellationToken)
    {
        if (countryCode is "IN" or "*")
        {
            foreach (var india in indiaLes)
                await EnsureEntityAccessAsync(db, identityId, user, india, active: true, cancellationToken);
        }

        if (countryCode is "AE" or "*")
        {
            foreach (var uae in uaeLes)
                await EnsureEntityAccessAsync(db, identityId, user, uae, active: true, cancellationToken);
        }

        if (countryCode == "IN")
        {
            foreach (var uae in uaeLes)
                await EnsureEntityAccessAsync(db, identityId, user, uae, active: false, cancellationToken);
        }

        if (countryCode == "AE")
        {
            foreach (var india in indiaLes)
                await EnsureEntityAccessAsync(db, identityId, user, india, active: false, cancellationToken);
        }
    }

    static async Task<Role> EnsureFinanceAdminRoleAsync(
        HrmsDbContext db,
        long companyId,
        CancellationToken cancellationToken)
    {
        var financeAdmin = await db.Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.CompanyId == companyId
                     && !r.IsDeleted
                     && (r.NormalizedName == "FINANCE ADMIN"
                         || r.NormalizedName == "FINANCE"
                         || r.NormalizedName == "FINANCE APPROVER"),
                cancellationToken);

        if (financeAdmin is null)
        {
            financeAdmin = new Role
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Name = "Finance Admin",
                NormalizedName = "FINANCE ADMIN",
                Description = "Approve and release Global Payroll runs",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            db.Roles.Add(financeAdmin);
            await db.SaveChangesAsync(cancellationToken);
        }

        var permCodes = new[]
        {
            Permissions.GlobalPayroll.View,
            Permissions.GlobalPayroll.FinanceApprove,
        };
        var perms = await db.Permissions.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && permCodes.Contains(p.Code))
            .ToListAsync(cancellationToken);

        foreach (var perm in perms)
        {
            var existing = await db.RolePermissions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    rp => rp.RoleId == financeAdmin.Id && rp.PermissionId == perm.Id,
                    cancellationToken);
            if (existing is null)
            {
                db.RolePermissions.Add(new RolePermission
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    RoleId = financeAdmin.Id,
                    PermissionId = perm.Id,
                    CreatedDate = DateTime.UtcNow
                });
            }
            else if (existing.IsDeleted)
            {
                existing.IsDeleted = false;
                existing.DeletedDate = null;
                existing.ModifiedDate = DateTime.UtcNow;
                existing.CompanyId = companyId;
            }
        }

        // Finance must not retain HR approve / configure grants from earlier experiments.
        var denyCodes = new[]
        {
            Permissions.GlobalPayroll.HrApprove,
            Permissions.GlobalPayroll.Configure,
            "global-payroll.hr-approve",
            "global-payroll.configure",
        };
        var denyIds = await db.Permissions.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && denyCodes.Contains(p.Code))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        if (denyIds.Count > 0)
        {
            var badGrants = await db.RolePermissions.IgnoreQueryFilters()
                .Where(rp => !rp.IsDeleted
                    && rp.RoleId == financeAdmin.Id
                    && denyIds.Contains(rp.PermissionId))
                .ToListAsync(cancellationToken);
            foreach (var grant in badGrants)
            {
                grant.IsDeleted = true;
                grant.DeletedDate = DateTime.UtcNow;
                grant.ModifiedDate = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return financeAdmin;
    }

    static async Task<Company?> ResolveSeedCompanyAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        foreach (var code in PreferredCompanyCodes)
        {
            var preferred = await db.Companies.IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.Code == code && !c.IsDeleted && c.IsActive, cancellationToken);
            if (preferred is null) continue;
            var hasInAe = await db.Set<GpLegalEntity>().IgnoreQueryFilters()
                .Where(le => le.CompanyId == preferred.Id && !le.IsDeleted && le.Status == "Active")
                .Select(le => le.CountryCode)
                .ToListAsync(cancellationToken);
            if (hasInAe.Any(cc => cc.Equals("IN", StringComparison.OrdinalIgnoreCase))
                && hasInAe.Any(cc => cc.Equals("AE", StringComparison.OrdinalIgnoreCase)))
                return preferred;
        }

        // Fallback: first active company that already has both IN and AE legal entities.
        var companies = await db.Companies.IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
        foreach (var candidate in companies)
        {
            var codes = await db.Set<GpLegalEntity>().IgnoreQueryFilters()
                .Where(le => le.CompanyId == candidate.Id && !le.IsDeleted && le.Status == "Active")
                .Select(le => le.CountryCode)
                .ToListAsync(cancellationToken);
            if (codes.Any(cc => cc.Equals("IN", StringComparison.OrdinalIgnoreCase))
                && codes.Any(cc => cc.Equals("AE", StringComparison.OrdinalIgnoreCase)))
                return candidate;
        }

        return null;
    }

    static async Task<User> EnsureUserAsync(
        HrmsDbContext db,
        long companyId,
        (string Email, string FirstName, string LastName, string CountryCode) fixture,
        CancellationToken cancellationToken)
    {
        var normalized = fixture.Email.ToUpperInvariant();
        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);

        var hash = BCrypt.Net.BCrypt.HashPassword(DefaultPassword);
        if (user is null)
        {
            user = new User
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Email = fixture.Email,
                NormalizedEmail = normalized,
                PasswordHash = hash,
                FirstName = fixture.FirstName,
                LastName = fixture.LastName,
                EmailConfirmed = true,
                IsActive = true,
                IsSystemAdmin = false,
                CreatedDate = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
            return user;
        }

        user.CompanyId = companyId;
        user.Email = fixture.Email;
        user.NormalizedEmail = normalized;
        user.FirstName = fixture.FirstName;
        user.LastName = fixture.LastName;
        user.IsDeleted = false;
        user.DeletedDate = null;
        user.IsActive = true;
        user.IsSystemAdmin = false;
        if (string.IsNullOrEmpty(user.PasswordHash)
            || !BCrypt.Net.BCrypt.Verify(DefaultPassword, user.PasswordHash))
            user.PasswordHash = hash;

        return user;
    }

    static async Task EnsureUserRoleAsync(
        HrmsDbContext db,
        User user,
        Role hrAdmin,
        CancellationToken cancellationToken)
    {
        var link = await db.UserRoles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(ur => ur.UserId == user.Id && ur.RoleId == hrAdmin.Id, cancellationToken);
        if (link is null)
        {
            db.UserRoles.Add(new UserRole
            {
                PublicId = Guid.NewGuid(),
                CompanyId = user.CompanyId,
                UserId = user.Id,
                RoleId = hrAdmin.Id,
                CreatedDate = DateTime.UtcNow
            });
            return;
        }

        if (link.IsDeleted)
        {
            link.IsDeleted = false;
            link.DeletedDate = null;
            link.DeletedBy = null;
            link.CompanyId = user.CompanyId;
            link.ModifiedDate = DateTime.UtcNow;
        }
    }

    static async Task<GlobalIdentity> EnsureGlobalIdentityAsync(
        HrmsDbContext db,
        User user,
        CancellationToken cancellationToken)
    {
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
                EmailVerified = true,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            db.GlobalIdentities.Add(identity);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            identity.PasswordHash = user.PasswordHash;
            identity.IsActive = true;
            identity.IsDeleted = false;
        }

        var membership = await db.GlobalIdentityUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m => m.GlobalIdentityId == identity.Id && m.UserId == user.Id,
                cancellationToken);
        if (membership is null)
        {
            db.GlobalIdentityUsers.Add(new GlobalIdentityUser
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow,
                LinkReason = "Multi-entity HR Admin seed"
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (membership.IsDeleted || membership.LinkStatus != "Verified")
        {
            membership.IsDeleted = false;
            membership.LinkStatus = "Verified";
            membership.CompanyId = user.CompanyId;
            membership.LinkedAt = DateTime.UtcNow;
            membership.LinkReason = "Multi-entity HR Admin seed";
            await db.SaveChangesAsync(cancellationToken);
        }

        return identity;
    }

    static async Task EnsureEntityAccessAsync(
        HrmsDbContext db,
        long globalIdentityId,
        User user,
        GpLegalEntity legalEntity,
        bool active,
        CancellationToken cancellationToken)
    {
        var access = await db.UserEntityAccesses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.UserId == user.Id && a.LegalEntityId == legalEntity.Id,
                cancellationToken);

        if (access is null)
        {
            if (!active) return;
            db.UserEntityAccesses.Add(new UserEntityAccess
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = globalIdentityId,
                UserId = user.Id,
                CompanyId = user.CompanyId,
                LegalEntityId = legalEntity.Id,
                IsActive = true,
                LinkStatus = "Verified",
                GrantedAt = DateTime.UtcNow,
                GrantReason = "Multi-entity HR Admin seed"
            });
            return;
        }

        access.IsDeleted = false;
        access.GlobalIdentityId = globalIdentityId;
        access.CompanyId = user.CompanyId;
        if (active)
        {
            access.IsActive = true;
            access.LinkStatus = "Verified";
            access.RevokedAt = null;
            access.GrantedAt = DateTime.UtcNow;
            access.GrantReason = "Multi-entity HR Admin seed";
        }
        else
        {
            access.IsActive = false;
            access.LinkStatus = "Revoked";
            access.RevokedAt ??= DateTime.UtcNow;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
