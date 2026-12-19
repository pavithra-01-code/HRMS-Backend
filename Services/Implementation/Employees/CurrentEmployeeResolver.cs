using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

/// <summary>
/// Resolves the signed-in user's employee row from <c>sec.User.EmployeeId</c>,
/// or by matching email / name when the FK was never stored.
/// When the session carries GlobalIdentity / LegalEntity context, prefers
/// <see cref="EmployeeContextResolver"/> so India/UAE employment rows do not cross.
/// </summary>
public sealed class CurrentEmployeeResolver(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    EmployeeContextResolver entityEmployees)
{
    public async Task<Employee?> TryAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) return null;

        // Multi-entity sessions: resolve by GlobalIdentityEmployee + active LE first.
        if (currentUser.GlobalIdentityId is not null || currentUser.LegalEntityId is not null)
        {
            var entityEmployee = await entityEmployees.TryAsync(cancellationToken);
            if (entityEmployee is not null)
                return entityEmployee;
        }

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Id == userId && !row.IsDeleted, cancellationToken);
        if (user is null) return null;

        Employee? employee = null;
        if (user.EmployeeId is long linkedId)
            employee = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.Id == linkedId && !row.IsDeleted
                    && (currentUser.CompanyId == null || row.CompanyId == currentUser.CompanyId), cancellationToken);

        employee ??= await MatchByEmailAsync(user, cancellationToken);
        employee ??= await MatchByNameAsync(user, cancellationToken);
        if (employee is null) return null;

        if (user.EmployeeId != employee.Id)
            await TryLinkAsync(user, employee, cancellationToken);

        return employee;
    }

    public async Task<Employee> RequireAsync(CancellationToken cancellationToken) =>
        await TryAsync(cancellationToken)
        ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");

    async Task<Employee?> MatchByEmailAsync(User user, CancellationToken cancellationToken)
    {
        var email = (user.NormalizedEmail ?? user.Email ?? "").Trim().ToUpperInvariant();
        if (email.Length == 0) return null;
        var matches = await db.Employees.IgnoreQueryFilters()
            .Where(row => !row.IsDeleted
                && ((row.WorkEmail != null && row.WorkEmail.ToUpper() == email)
                    || (row.PersonalEmail != null && row.PersonalEmail.ToUpper() == email)))
            .ToListAsync(cancellationToken);
        return CurrentEmployeeMatchRules.UniqueInCompany(matches, user.CompanyId);
    }

    async Task<Employee?> MatchByNameAsync(User user, CancellationToken cancellationToken)
    {
        var first = (user.FirstName ?? "").Trim();
        var last = (user.LastName ?? "").Trim();
        if (first.Length == 0 || last.Length == 0) return null;
        var matches = await db.Employees.IgnoreQueryFilters()
            .Where(row => !row.IsDeleted && row.FirstName == first && row.LastName == last)
            .ToListAsync(cancellationToken);
        return CurrentEmployeeMatchRules.UniqueInCompany(matches, user.CompanyId);
    }

    async Task TryLinkAsync(User user, Employee employee, CancellationToken cancellationToken)
    {
        try
        {
            // Only link EmployeeId when the employee belongs to the user's company.
            // Never rewrite User.CompanyId — that broke multi-entity / JWT company scope.
            if (employee.CompanyId != user.CompanyId)
                return;

            user.EmployeeId = employee.Id;
            user.ModifiedDate = DateTime.UtcNow;
            user.ModifiedBy = user.Id;
            await db.SaveChangesAsync(cancellationToken);

            var identityLink = await db.GlobalIdentityUsers.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.UserId == user.Id && !m.IsDeleted && m.LinkStatus == "Verified", cancellationToken);
            if (identityLink is not null
                && !await db.GlobalIdentityEmployees.IgnoreQueryFilters()
                    .AnyAsync(e => e.GlobalIdentityId == identityLink.GlobalIdentityId
                        && e.EmployeeId == employee.Id
                        && !e.IsDeleted, cancellationToken))
            {
                db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
                {
                    PublicId = Guid.NewGuid(),
                    GlobalIdentityId = identityLink.GlobalIdentityId,
                    EmployeeId = employee.Id,
                    CompanyId = employee.CompanyId,
                    LegalEntityId = currentUser.LegalEntityId,
                    CountryCode = currentUser.CountryCode,
                    LinkStatus = "Verified",
                    LinkedAt = DateTime.UtcNow,
                    LinkedBy = user.Id
                });
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }
}
