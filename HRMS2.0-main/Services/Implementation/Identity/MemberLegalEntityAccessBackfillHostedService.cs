#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Idempotent repair: employees bound to a gp.LegalEntity (payroll profile) get Member login
/// access for that entity (GlobalIdentity + UserEntityAccess). Fixes directory-created users
/// that were provisioned before LE membership was written on create.
/// </summary>
public sealed class MemberLegalEntityAccessBackfillHostedService(
    IServiceScopeFactory scopes,
    ILogger<MemberLegalEntityAccessBackfillHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            var repaired = await BackfillAsync(db, cancellationToken);
            if (repaired > 0)
                logger.LogInformation("Member legal-entity access backfill repaired {Count} user(s).", repaired);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Member legal-entity access backfill failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    static async Task<int> BackfillAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        var bindings = await (
            from profile in db.GpEmployeePayrollProfiles.IgnoreQueryFilters().AsNoTracking()
            join employee in db.Employees.IgnoreQueryFilters().AsNoTracking() on profile.EmployeeId equals employee.Id
            join le in db.GpLegalEntities.IgnoreQueryFilters().AsNoTracking() on profile.LegalEntityId equals le.Id
            where !profile.IsDeleted
                  && profile.Status != "Superseded"
                  && profile.Status != "Inactive"
                  && !employee.IsDeleted
                  && employee.IsActive
                  && employee.WorkEmail != null
                  && employee.WorkEmail != ""
                  && le.IsActive
                  && !le.IsDeleted
            orderby profile.Id descending
            select new
            {
                employee.Id,
                employee.PublicId,
                employee.CompanyId,
                employee.FirstName,
                employee.LastName,
                employee.WorkEmail,
                employee.Phone,
                employee.IsActive,
                LegalEntityId = le.Id,
                le.CountryCode
            }
        ).ToListAsync(cancellationToken);

        var seenEmployees = new HashSet<long>();
        var repaired = 0;
        foreach (var row in bindings)
        {
            if (!seenEmployees.Add(row.Id))
                continue;

            var email = row.WorkEmail!.Trim();
            var normalized = email.ToUpperInvariant();
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized && !u.IsDeleted, cancellationToken);

            if (user is null)
            {
                user = new User
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = row.CompanyId,
                    Email = email,
                    NormalizedEmail = normalized,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("atm@123"),
                    FirstName = row.FirstName,
                    LastName = row.LastName,
                    Phone = row.Phone,
                    EmployeeId = row.Id,
                    EmailConfirmed = true,
                    IsActive = row.IsActive,
                    CreatedDate = DateTime.UtcNow
                };
                db.Users.Add(user);
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                user.EmployeeId ??= row.Id;
                user.CompanyId = row.CompanyId;
                user.IsActive = true;
            }

            var memberRoleId = await db.Roles.AsNoTracking()
                .Where(r => r.IsActive && r.CompanyId == row.CompanyId
                    && (r.NormalizedName == "MEMBER" || r.Name == "Member"
                        || r.NormalizedName == "EMPLOYEE" || r.Name == "Employee"))
                .OrderBy(r => r.NormalizedName == "MEMBER" || r.Name == "Member" ? 0 : 1)
                .Select(r => (long?)r.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (memberRoleId is long roleId
                && !await db.UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == roleId && !ur.IsDeleted, cancellationToken))
            {
                db.UserRoles.Add(new UserRole
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = row.CompanyId,
                    UserId = user.Id,
                    RoleId = roleId,
                    CreatedDate = DateTime.UtcNow
                });
            }

            var identity = await db.GlobalIdentities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(g => g.NormalizedEmail == normalized && !g.IsDeleted, cancellationToken);
            if (identity is null)
            {
                identity = new GlobalIdentity
                {
                    PublicId = Guid.NewGuid(),
                    Email = email,
                    NormalizedEmail = normalized,
                    PasswordHash = user.PasswordHash,
                    EmailVerified = true,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = user.Id
                };
                db.GlobalIdentities.Add(identity);
                await db.SaveChangesAsync(cancellationToken);
            }
            else if (!string.IsNullOrEmpty(user.PasswordHash))
            {
                identity.PasswordHash = user.PasswordHash;
                identity.IsActive = true;
                identity.IsDeleted = false;
            }

            var giu = await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted, cancellationToken);
            if (giu is null)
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
                    LinkReason = "Member LE access backfill"
                });
            }
            else
            {
                giu.GlobalIdentityId = identity.Id;
                giu.CompanyId = user.CompanyId;
                giu.LinkStatus = "Verified";
                giu.IsDeleted = false;
            }

            var gie = await db.GlobalIdentityEmployees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    e => e.GlobalIdentityId == identity.Id && e.EmployeeId == row.Id && !e.IsDeleted,
                    cancellationToken);
            if (gie is null)
            {
                db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
                {
                    PublicId = Guid.NewGuid(),
                    GlobalIdentityId = identity.Id,
                    EmployeeId = row.Id,
                    CompanyId = row.CompanyId,
                    LegalEntityId = row.LegalEntityId,
                    CountryCode = row.CountryCode,
                    LinkStatus = "Verified",
                    LinkedAt = DateTime.UtcNow,
                    LinkedBy = user.Id
                });
            }
            else
            {
                gie.LegalEntityId = row.LegalEntityId;
                gie.CountryCode = row.CountryCode;
                gie.CompanyId = row.CompanyId;
                gie.LinkStatus = "Verified";
                gie.IsDeleted = false;
            }

            var access = await db.UserEntityAccesses.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a => a.UserId == user.Id && a.LegalEntityId == row.LegalEntityId,
                    cancellationToken);
            if (access is null)
            {
                db.UserEntityAccesses.Add(new UserEntityAccess
                {
                    PublicId = Guid.NewGuid(),
                    GlobalIdentityId = identity.Id,
                    UserId = user.Id,
                    CompanyId = user.CompanyId,
                    LegalEntityId = row.LegalEntityId,
                    IsActive = true,
                    LinkStatus = "Verified",
                    GrantedAt = DateTime.UtcNow,
                    GrantedBy = user.Id,
                    GrantReason = "Member LE access backfill"
                });
            }
            else
            {
                access.GlobalIdentityId = identity.Id;
                access.CompanyId = user.CompanyId;
                access.IsActive = true;
                access.IsDeleted = false;
                access.LinkStatus = "Verified";
                access.RevokedAt = null;
                access.GrantedAt = DateTime.UtcNow;
                access.GrantReason = "Member LE access backfill";
            }

            await db.SaveChangesAsync(cancellationToken);
            repaired++;
        }

        return repaired;
    }
}
