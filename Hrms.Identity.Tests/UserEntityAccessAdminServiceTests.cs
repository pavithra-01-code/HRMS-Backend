using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Identity;
using Hrms.Services.Implementation.Identity;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Identity.Tests;

public sealed class UserEntityAccessAdminServiceTests
{
    [Fact]
    public async Task Grant_and_revoke_updates_membership()
    {
        await using var db = CreateDb();
        var (identity, user, admin, india, uae) = await SeedAsync(db);
        var service = CreateService(db, admin, isSystemAdmin: true);

        await service.GrantAsync(new GrantUserEntityAccessRequest(user.PublicId, india.PublicId, "QA matrix"), CancellationToken.None);
        Assert.True(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));

        await service.RevokeAsync(new RevokeUserEntityAccessRequest(user.PublicId, india.PublicId), CancellationToken.None);
        Assert.False(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));

        var matrix = await service.GetUserEntityAccessAsync(user.PublicId, CancellationToken.None);
        var indiaRow = matrix.Rows.Single(r => r.LegalEntityId == india.PublicId);
        Assert.True(indiaRow.HasExplicitGrant);
        Assert.False(indiaRow.IsEffective);
        Assert.Equal(UserEntityMembership.StatusRevoked, indiaRow.LinkStatus);

        var uaeRow = matrix.Rows.Single(r => r.LegalEntityId == uae.PublicId);
        Assert.False(uaeRow.HasExplicitGrant);
        Assert.False(uaeRow.IsEffective);
    }

    [Fact]
    public async Task Non_admin_cannot_grant_own_entity_access()
    {
        await using var db = CreateDb();
        var (identity, user, _, india, _) = await SeedAsync(db);
        var service = CreateService(db, user, permissions: [Permissions.Security.Edit]);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GrantAsync(new GrantUserEntityAccessRequest(user.PublicId, india.PublicId), CancellationToken.None));
        _ = identity;
    }

    [Fact]
    public async Task Legal_entity_must_belong_to_company()
    {
        await using var db = CreateDb();
        var (_, user, admin, _, _) = await SeedAsync(db);
        var foreignLe = new GpLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 999,
            OrganizationId = 1,
            Code = "XX",
            Name = "Foreign",
            CountryCode = "US",
            CurrencyCode = "USD",
            Status = "Active",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.GpLegalEntities.Add(foreignLe);
        await db.SaveChangesAsync();

        var service = CreateService(db, admin, isSystemAdmin: true);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.GrantAsync(new GrantUserEntityAccessRequest(user.PublicId, foreignLe.PublicId), CancellationToken.None));
    }

    [Fact]
    public async Task Security_editor_can_grant_other_users()
    {
        await using var db = CreateDb();
        var (identity, user, admin, india, _) = await SeedAsync(db);
        var service = CreateService(db, admin, permissions: [Permissions.Security.Edit]);

        await service.GrantAsync(new GrantUserEntityAccessRequest(user.PublicId, india.PublicId), CancellationToken.None);
        Assert.True(await UserEntityMembership.HasAccessAsync(db, identity.Id, user.Id, india.Id, CancellationToken.None));
    }

    static UserEntityAccessAdminService CreateService(
        HrmsDbContext db,
        User actor,
        bool isSystemAdmin = false,
        IReadOnlyList<string>? permissions = null) =>
        new(db, new TestCurrentUser(actor, isSystemAdmin, permissions), new NoOpActivityLogger());

    static async Task<(GlobalIdentity Identity, User User, User Admin, GpLegalEntity India, GpLegalEntity Uae)> SeedAsync(HrmsDbContext db)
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

        var user = NewUser(company.Id, "member@example.com", "Mem", "Ber");
        var admin = NewUser(company.Id, "admin@example.com", "Ad", "Min");
        db.Users.AddRange(user, admin);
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

        return (identity, user, admin, india, uae);
    }

    static User NewUser(long companyId, string email, string first, string last) => new()
    {
        PublicId = Guid.NewGuid(),
        CompanyId = companyId,
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        FirstName = first,
        LastName = last,
        IsActive = true,
        CreatedDate = DateTime.UtcNow,
        PasswordHash = "x",
        VersionNo = [1]
    };

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"), o => o.EnableNullChecks(false))
            .Options;
        return new HrmsDbContext(options);
    }

    sealed class TestCurrentUser(User user, bool isSystemAdmin, IReadOnlyList<string>? permissions) : ICurrentUserService
    {
        public bool IsAuthenticated => true;
        public long? UserId => user.Id;
        public long? CompanyId => user.CompanyId;
        public Guid? PublicUserId => user.PublicId;
        public Guid? PublicCompanyId => null;
        public long? GlobalIdentityId => null;
        public Guid? GlobalIdentityPublicId => null;
        public long? LegalEntityId => null;
        public Guid? LegalEntityPublicId => null;
        public string? CountryCode => null;
        public long? SessionId => null;
        public bool IsSystemAdmin => isSystemAdmin;
        public bool IsSelfServiceOnly => false;
        public bool IsLineManagerOnly => false;
        public IReadOnlyList<string> Roles { get; } = [];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(permissions ?? [], StringComparer.OrdinalIgnoreCase);
    }

    sealed class NoOpActivityLogger : IActivityLogger
    {
        public Task LogAsync(
            string module,
            string action,
            string? description = null,
            string? entityName = null,
            Guid? entityPublicId = null,
            long? companyId = null,
            long? userId = null,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}