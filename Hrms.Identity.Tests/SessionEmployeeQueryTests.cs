using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Services.Implementation;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Identity.Tests;

public sealed class SessionEmployeeQueryTests
{
    [Fact]
    public async Task Excludes_employee_claimed_by_other_legal_entity()
    {
        await using var db = CreateDb();
        var india = NewEmployee(1, "IN-1");
        var uae = NewEmployee(1, "AE-1");
        var legacy = NewEmployee(1, "LEG-1");
        db.Employees.AddRange(india, uae, legacy);
        await db.SaveChangesAsync();

        db.GpEmployeePayrollProfiles.AddRange(
            NewProfile(india, companyId: 1, legalEntityId: 10, "IN"),
            NewProfile(uae, companyId: 1, legalEntityId: 20, "AE"));
        await db.SaveChangesAsync();

        var current = new HttpCurrentUserService
        {
            UserId = 1,
            CompanyId = 1,
            LegalEntityId = 10,
            CountryCode = "IN"
        };

        var ids = await SessionEmployeeQuery.ForSession(
                db.Employees.AsNoTracking().Where(e => e.CompanyId == 1 && !e.IsDeleted),
                db, current, companyId: 1)
            .Select(e => e.EmployeeCode)
            .OrderBy(c => c)
            .ToListAsync();

        Assert.Equal(["IN-1", "LEG-1"], ids);
    }

    [Fact]
    public async Task EnsureEmployeeInSession_denies_foreign_claimed_employee()
    {
        await using var db = CreateDb();
        var uae = NewEmployee(1, "AE-9");
        db.Employees.Add(uae);
        await db.SaveChangesAsync();
        db.GpEmployeePayrollProfiles.Add(NewProfile(uae, companyId: 1, legalEntityId: 20, "AE"));
        await db.SaveChangesAsync();

        var current = new HttpCurrentUserService
        {
            UserId = 1,
            CompanyId = 1,
            LegalEntityId = 10,
            CountryCode = "IN"
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, current, 1, uae.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Fallback_UserEmployeeId_denied_when_claimed_by_other_le()
    {
        await using var db = CreateDb();
        var uae = NewEmployee(1, "AE-FALL");
        db.Employees.Add(uae);
        await db.SaveChangesAsync();
        var user = new User
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 1,
            EmployeeId = uae.Id,
            FirstName = "Fall",
            LastName = "Back",
            Email = "fallback@example.com",
            NormalizedEmail = "FALLBACK@EXAMPLE.COM",
            PasswordHash = "x",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [1]
        };
        db.Users.Add(user);
        db.GpEmployeePayrollProfiles.Add(NewProfile(uae, companyId: 1, legalEntityId: 20, "AE"));
        await db.SaveChangesAsync();

        var current = new HttpCurrentUserService
        {
            UserId = user.Id,
            CompanyId = 1,
            LegalEntityId = 10,
            CountryCode = "IN"
        };
        var resolver = new EmployeeContextResolver(db, current);
        Assert.Null(await resolver.TryAsync(CancellationToken.None));
    }

    static Employee NewEmployee(long companyId, string code) => new()
    {
        PublicId = Guid.NewGuid(),
        CompanyId = companyId,
        EmployeeCode = code,
        FirstName = "T",
        LastName = code,
        EmploymentStatus = "Active",
        EmploymentType = "Permanent",
        VersionNo = [1],
        CreatedDate = DateTime.UtcNow,
        IsActive = true
    };

    static GpEmployeePayrollProfile NewProfile(Employee employee, long companyId, long legalEntityId, string country) => new()
    {
        PublicId = Guid.NewGuid(),
        CompanyId = companyId,
        EmployeeId = employee.Id,
        EmployeePublicId = employee.PublicId,
        EmployeeCode = employee.EmployeeCode,
        OrganizationId = 1,
        LegalEntityId = legalEntityId,
        CountryCode = country,
        CurrencyCode = country == "IN" ? "INR" : "AED",
        Status = "Active",
        CreatedDate = DateTime.UtcNow,
        VersionNo = [1]
    };

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new HrmsDbContext(options);
    }
}
