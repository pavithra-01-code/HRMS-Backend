using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Identity.Tests;

public sealed class EmployeeContextResolverTests
{
    [Fact]
    public async Task Resolves_employee_for_active_company_via_global_identity_map()
    {
        await using var db = CreateDb();
        var identity = new GlobalIdentity
        {
            PublicId = Guid.NewGuid(),
            Email = "dual@example.com",
            NormalizedEmail = "DUAL@EXAMPLE.COM",
            CreatedDate = DateTime.UtcNow,
            IsActive = true
        };
        db.GlobalIdentities.Add(identity);
        await db.SaveChangesAsync();

        var india = NewEmployee(1, "IN-1", "Dual", "Worker");
        var uae = NewEmployee(1, "AE-1", "Dual", "Worker");
        db.Employees.AddRange(india, uae);
        await db.SaveChangesAsync();

        db.GlobalIdentityEmployees.AddRange(
            new GlobalIdentityEmployee
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                EmployeeId = india.Id,
                CompanyId = 1,
                LegalEntityId = 10,
                CountryCode = "IN",
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow
            },
            new GlobalIdentityEmployee
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = identity.Id,
                EmployeeId = uae.Id,
                CompanyId = 1,
                LegalEntityId = 20,
                CountryCode = "AE",
                LinkStatus = "Verified",
                LinkedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var current = new HttpCurrentUserService
        {
            UserId = 99,
            CompanyId = 1,
            GlobalIdentityId = identity.Id,
            LegalEntityId = 20,
            CountryCode = "AE"
        };
        var resolver = new EmployeeContextResolver(db, current);
        var employee = await resolver.TryAsync(CancellationToken.None);

        Assert.NotNull(employee);
        Assert.Equal(uae.Id, employee!.Id);
        Assert.Equal("AE-1", employee.EmployeeCode);
    }

    [Fact]
    public async Task Does_not_return_india_employee_when_uae_session_active()
    {
        await using var db = CreateDb();
        var identity = new GlobalIdentity
        {
            PublicId = Guid.NewGuid(),
            Email = "dual2@example.com",
            NormalizedEmail = "DUAL2@EXAMPLE.COM",
            CreatedDate = DateTime.UtcNow,
            IsActive = true
        };
        db.GlobalIdentities.Add(identity);
        var india = NewEmployee(1, "IN-9", "Only", "India");
        db.Employees.Add(india);
        await db.SaveChangesAsync();
        db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
        {
            PublicId = Guid.NewGuid(),
            GlobalIdentityId = identity.Id,
            EmployeeId = india.Id,
            CompanyId = 1,
            LegalEntityId = 10,
            CountryCode = "IN",
            LinkStatus = "Verified",
            LinkedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var current = new HttpCurrentUserService
        {
            UserId = 5,
            CompanyId = 1,
            GlobalIdentityId = identity.Id,
            LegalEntityId = 20,
            CountryCode = "AE"
        };
        var resolver = new EmployeeContextResolver(db, current);
        var employee = await resolver.TryAsync(CancellationToken.None);
        Assert.Null(employee);
    }

    static Employee NewEmployee(long companyId, string code, string first, string last) => new()
    {
        PublicId = Guid.NewGuid(),
        CompanyId = companyId,
        EmployeeCode = code,
        FirstName = first,
        LastName = last,
        EmploymentStatus = "Active",
        EmploymentType = "Permanent",
        VersionNo = new byte[] { 1 },
        CreatedDate = DateTime.UtcNow
    };

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new HrmsDbContext(options);
    }
}
