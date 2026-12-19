using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class CurrentEmployeeResolverTests
{
    [Fact]
    public async Task Prefer_explicit_EmployeeId_over_email_fallback()
    {
        await using var db = CreateDb();
        var linked = AddEmployee(db, companyId: 1, workEmail: "other@x.com", first: "Linked", last: "One");
        await db.SaveChangesAsync();
        AddEmployee(db, companyId: 1, workEmail: "user@x.com", first: "Email", last: "Match");
        var user = AddUser(db, companyId: 1, email: "user@x.com", employeeId: linked.Id);
        await db.SaveChangesAsync();

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        var resolved = await resolver.TryAsync(CancellationToken.None);

        Assert.NotNull(resolved);
        Assert.Equal(linked.Id, resolved.Id);
    }

    [Fact]
    public async Task Unique_in_company_email_match_resolves_and_links()
    {
        await using var db = CreateDb();
        var employee = AddEmployee(db, companyId: 1, workEmail: "alice@x.com", first: "Alice", last: "Alpha");
        var user = AddUser(db, companyId: 1, email: "alice@x.com", employeeId: null);
        await db.SaveChangesAsync();

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        var resolved = await resolver.TryAsync(CancellationToken.None);

        Assert.NotNull(resolved);
        Assert.Equal(employee.Id, resolved.Id);
        Assert.Equal(employee.Id, (await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == user.Id)).EmployeeId);
    }

    [Fact]
    public async Task Cross_company_email_only_returns_null_and_does_not_link()
    {
        await using var db = CreateDb();
        AddEmployee(db, companyId: 2, workEmail: "alice@x.com", first: "Alice", last: "Alpha");
        var user = AddUser(db, companyId: 1, email: "alice@x.com", employeeId: null);
        await db.SaveChangesAsync();

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        var resolved = await resolver.TryAsync(CancellationToken.None);

        Assert.Null(resolved);
        Assert.Null((await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == user.Id)).EmployeeId);
    }

    [Fact]
    public async Task Duplicate_in_company_email_returns_null_and_does_not_link()
    {
        await using var db = CreateDb();
        AddEmployee(db, companyId: 1, workEmail: "alice@x.com", first: "Alice", last: "One");
        AddEmployee(db, companyId: 1, workEmail: "alice@x.com", first: "Alice", last: "Two");
        var user = AddUser(db, companyId: 1, email: "alice@x.com", employeeId: null);
        await db.SaveChangesAsync();

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        var resolved = await resolver.TryAsync(CancellationToken.None);

        Assert.Null(resolved);
        Assert.Null((await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == user.Id)).EmployeeId);
    }

    [Fact]
    public async Task Missing_match_returns_null()
    {
        await using var db = CreateDb();
        var user = AddUser(db, companyId: 1, email: "nobody@x.com", employeeId: null);
        await db.SaveChangesAsync();

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        Assert.Null(await resolver.TryAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Does_not_rewrite_User_CompanyId_when_linking()
    {
        await using var db = CreateDb();
        var employee = AddEmployee(db, companyId: 1, workEmail: "bob@x.com", first: "Bob", last: "Beta");
        var user = AddUser(db, companyId: 1, email: "bob@x.com", employeeId: null);
        await db.SaveChangesAsync();
        var originalCompany = user.CompanyId;

        var resolver = CreateResolver(db, new StubCurrentUser(user.Id, user.CompanyId));
        Assert.NotNull(await resolver.TryAsync(CancellationToken.None));
        var reloaded = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == user.Id);
        Assert.Equal(originalCompany, reloaded.CompanyId);
        Assert.Equal(employee.Id, reloaded.EmployeeId);
    }

    static CurrentEmployeeResolver CreateResolver(HrmsDbContext db, ICurrentUserService user) =>
        new(db, user, new EmployeeContextResolver(db, user));

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new HrmsDbContext(options, new StubCurrentUser(0, 0) { IsSystemAdmin = true });
    }

    static Employee AddEmployee(HrmsDbContext db, long companyId, string workEmail, string first, string last)
    {
        var employee = new Employee
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeCode = $"E-{Guid.NewGuid():N}"[..12],
            FirstName = first,
            LastName = last,
            WorkEmail = workEmail,
            JoinDate = new DateOnly(2020, 1, 1),
            EmploymentType = "Permanent",
            EmploymentStatus = "Active",
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Employees.Add(employee);
        return employee;
    }

    static User AddUser(HrmsDbContext db, long companyId, string email, long? employeeId)
    {
        var user = new User
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FirstName = "Test",
            LastName = "User",
            EmployeeId = employeeId,
            EmailConfirmed = true,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Users.Add(user);
        return user;
    }

    sealed class StubCurrentUser : ICurrentUserService
    {
        public StubCurrentUser(long userId, long companyId)
        {
            UserId = userId;
            CompanyId = companyId;
        }

        public bool IsAuthenticated => true;
        public long? UserId { get; }
        public long? CompanyId { get; }
        public Guid? PublicUserId => null;
        public Guid? PublicCompanyId => null;
        public long? GlobalIdentityId { get; init; }
        public Guid? GlobalIdentityPublicId => null;
        public long? LegalEntityId { get; init; }
        public Guid? LegalEntityPublicId => null;
        public string? CountryCode => null;
        public long? SessionId => null;
        public bool IsSystemAdmin { get; init; }
        public bool IsSelfServiceOnly => false;
        public bool IsLineManagerOnly => false;
        public IReadOnlyList<string> Roles { get; } = [];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}
