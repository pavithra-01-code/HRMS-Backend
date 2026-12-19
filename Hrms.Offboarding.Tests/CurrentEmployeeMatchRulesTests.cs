using Hrms.Entities;
using Hrms.Services.Implementation.Employees;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class CurrentEmployeeMatchRulesTests
{
    const long CompanyA = 1;
    const long CompanyB = 2;

    [Fact]
    public void Unique_in_company_match_resolves()
    {
        var matches = new[]
        {
            Emp(10, CompanyB, "other@x.com"),
            Emp(20, CompanyA, "alice@x.com"),
        };

        var resolved = CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA);

        Assert.NotNull(resolved);
        Assert.Equal(20, resolved.Id);
        Assert.Equal(CompanyA, resolved.CompanyId);
    }

    [Fact]
    public void Missing_in_company_match_returns_null()
    {
        var matches = Array.Empty<Employee>();

        Assert.Null(CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA));
    }

    [Fact]
    public void Duplicate_in_company_matches_return_null()
    {
        var matches = new[]
        {
            Emp(20, CompanyA, "alice@x.com"),
            Emp(21, CompanyA, "alice@x.com"),
        };

        Assert.Null(CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA));
    }

    [Fact]
    public void Cross_company_only_matches_return_null()
    {
        var matches = new[]
        {
            Emp(30, CompanyB, "alice@x.com"),
            Emp(31, CompanyB, "alice@x.com"),
        };

        Assert.Null(CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA));
    }

    [Fact]
    public void Cross_company_plus_unique_in_company_uses_in_company_only()
    {
        var matches = new[]
        {
            Emp(30, CompanyB, "alice@x.com"),
            Emp(20, CompanyA, "alice@x.com"),
            Emp(31, CompanyB, "alice@x.com"),
        };

        var resolved = CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA);

        Assert.NotNull(resolved);
        Assert.Equal(20, resolved.Id);
    }

    [Fact]
    public void Cross_company_plus_duplicate_in_company_returns_null()
    {
        var matches = new[]
        {
            Emp(30, CompanyB, "alice@x.com"),
            Emp(20, CompanyA, "alice@x.com"),
            Emp(21, CompanyA, "alice@x.com"),
        };

        Assert.Null(CurrentEmployeeMatchRules.UniqueInCompany(matches, CompanyA));
    }

    static Employee Emp(long id, long companyId, string email) => new()
    {
        Id = id,
        CompanyId = companyId,
        WorkEmail = email,
        FirstName = "Test",
        LastName = "User",
        EmployeeCode = $"E{id}",
        EmploymentType = "Permanent",
        EmploymentStatus = "Active",
        JoinDate = new DateOnly(2020, 1, 1)
    };
}
