using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Services.Implementation.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Identity.Tests;

public sealed class UserEntityMembershipTests
{
    [Fact]
    public async Task India_only_user_cannot_access_uae_entity()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);

        db.UserEntityAccesses.Add(Grant(identity.Id, user.Id, user.CompanyId, india.Id));
        await db.SaveChangesAsync();

        Assert.True(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, uae.Id, CancellationToken.None));

        var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
            db, identity.Id, user, CancellationToken.None);
        Assert.Single(authorized);
        Assert.Equal(india.Id, authorized[0].Id);
    }

    [Fact]
    public async Task Uae_only_user_cannot_access_india_entity()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);

        db.UserEntityAccesses.Add(Grant(identity.Id, user.Id, user.CompanyId, uae.Id));
        await db.SaveChangesAsync();

        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
        Assert.True(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, uae.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Dual_entity_user_can_access_both()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);

        db.UserEntityAccesses.AddRange(
            Grant(identity.Id, user.Id, user.CompanyId, india.Id),
            Grant(identity.Id, user.Id, user.CompanyId, uae.Id));
        await db.SaveChangesAsync();

        var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
            db, identity.Id, user, CancellationToken.None);
        Assert.Equal(2, authorized.Count);
        Assert.Contains(authorized, le => le.Id == india.Id);
        Assert.Contains(authorized, le => le.Id == uae.Id);
    }

    [Fact]
    public async Task Revoked_membership_blocks_access()
    {
        await using var db = CreateDb();
        var (identity, user, india, _) = await SeedDualCompanyEntitiesAsync(db);

        var grant = Grant(identity.Id, user.Id, user.CompanyId, india.Id);
        db.UserEntityAccesses.Add(grant);
        await db.SaveChangesAsync();

        grant.IsActive = false;
        grant.LinkStatus = UserEntityMembership.StatusRevoked;
        grant.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            UserEntityMembership.EnsureAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Company_membership_alone_does_not_grant_entities()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);
        // No UserEntityAccess rows.

        var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
            db, identity.Id, user, CancellationToken.None);
        Assert.Empty(authorized);
        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, uae.Id, CancellationToken.None));
    }

    [Fact]
    public async Task GlobalIdentityEmployee_LegalEntityId_counts_as_membership()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);
        var employee = new Employee
        {
            PublicId = Guid.NewGuid(),
            CompanyId = user.CompanyId,
            EmployeeCode = "IN-1",
            FirstName = "In",
            LastName = "Only",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();

        db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
        {
            PublicId = Guid.NewGuid(),
            GlobalIdentityId = identity.Id,
            EmployeeId = employee.Id,
            CompanyId = user.CompanyId,
            LegalEntityId = india.Id,
            CountryCode = "IN",
            LinkStatus = "Verified",
            LinkedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        Assert.True(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, uae.Id, CancellationToken.None));
    }

    [Fact]
    public async Task System_admin_lists_all_company_entities()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);
        user.IsSystemAdmin = true;
        await db.SaveChangesAsync();

        var authorized = await UserEntityMembership.LoadAuthorizedLegalEntitiesAsync(
            db, identity.Id, user, CancellationToken.None);
        Assert.Equal(2, authorized.Count);
    }

    [Fact]
    public async Task Member_home_legal_entity_prefers_GlobalIdentityEmployee()
    {
        await using var db = CreateDb();
        var (identity, user, india, uae) = await SeedDualCompanyEntitiesAsync(db);
        var employee = new Employee
        {
            PublicId = Guid.NewGuid(),
            CompanyId = user.CompanyId,
            EmployeeCode = "MEM-1",
            FirstName = "Karthik",
            LastName = "Subramanian",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        user.EmployeeId = employee.Id;
        await db.SaveChangesAsync();

        db.UserEntityAccesses.AddRange(
            Grant(identity.Id, user.Id, user.CompanyId, india.Id),
            Grant(identity.Id, user.Id, user.CompanyId, uae.Id));
        db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
        {
            PublicId = Guid.NewGuid(),
            GlobalIdentityId = identity.Id,
            EmployeeId = employee.Id,
            CompanyId = user.CompanyId,
            LegalEntityId = uae.Id,
            CountryCode = "AE",
            LinkStatus = "Verified",
            LinkedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var home = await UserEntityMembership.ResolveMemberHomeLegalEntityIdAsync(
            db, identity.Id, user, CancellationToken.None);
        Assert.Equal(uae.Id, home);
    }

    static UserEntityAccess Grant(long gid, long userId, long companyId, long leId) => new()
    {
        PublicId = Guid.NewGuid(),
        GlobalIdentityId = gid,
        UserId = userId,
        CompanyId = companyId,
        LegalEntityId = leId,
        IsActive = true,
        LinkStatus = UserEntityMembership.StatusVerified,
        GrantedAt = DateTime.UtcNow
    };

    static async Task<(GlobalIdentity Identity, User User, GpLegalEntity India, GpLegalEntity Uae)> SeedDualCompanyEntitiesAsync(
        HrmsDbContext db)
    {
        var company = new Company
        {
            PublicId = Guid.NewGuid(),
            Name = "ABS",
            Code = "ABS",
            CountryCode = "IN",
            CurrencyCode = "INR",
            TimeZoneId = "Asia/Kolkata",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var org = new GpOrganization
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Code = "ORG",
            Name = "Org",
            Status = "Active",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.GpOrganizations.Add(org);
        await db.SaveChangesAsync();

        var india = new GpLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            OrganizationId = org.Id,
            Code = "IN",
            Name = "India LE",
            CountryCode = "IN",
            CurrencyCode = "INR",
            Status = "Active",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        var uae = new GpLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            OrganizationId = org.Id,
            Code = "AE",
            Name = "UAE LE",
            CountryCode = "AE",
            CurrencyCode = "AED",
            Status = "Active",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.GpLegalEntities.AddRange(india, uae);

        var identity = new GlobalIdentity
        {
            PublicId = Guid.NewGuid(),
            Email = "member@example.com",
            NormalizedEmail = "MEMBER@EXAMPLE.COM",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        db.GlobalIdentities.Add(identity);
        await db.SaveChangesAsync();

        var user = new User
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Email = "member@example.com",
            NormalizedEmail = "MEMBER@EXAMPLE.COM",
            FirstName = "Mem",
            LastName = "Ber",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            PasswordHash = "x",
            VersionNo = [1]
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.GlobalIdentityUsers.Add(new GlobalIdentityUser
        {
            PublicId = Guid.NewGuid(),
            GlobalIdentityId = identity.Id,
            UserId = user.Id,
            CompanyId = company.Id,
            LinkStatus = "Verified",
            LinkedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        return (identity, user, india, uae);
    }

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"), o => o.EnableNullChecks(false))
            .Options;
        return new HrmsDbContext(options);
    }
}
