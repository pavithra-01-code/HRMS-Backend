using Hrms.DBContext;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Confirms session LegalEntity scoping helpers reject cross-entity access without relying on headers.
/// </summary>
public sealed class GlobalPayrollLegalEntityScopeServiceTests
{
    [Fact]
    public void Session_filter_returns_bound_legal_entity_for_non_admin()
    {
        var user = new ScopeStubUser { CompanyId = 1, LegalEntityId = 10 };
        Assert.Equal(10, LegalEntityScope.SessionLegalEntityFilter(user));
    }

    [Fact]
    public void Session_filter_is_null_for_system_admin()
    {
        var user = new ScopeStubUser { IsSystemAdmin = true, CompanyId = 1 };
        Assert.Null(LegalEntityScope.SessionLegalEntityFilter(user));
    }

    [Fact]
    public void Session_filter_throws_when_non_admin_unbound()
    {
        var user = new ScopeStubUser { CompanyId = 1, LegalEntityId = null };
        Assert.Throws<UnauthorizedAccessException>(() => LegalEntityScope.SessionLegalEntityFilter(user));
    }

    [Fact]
    public void ForSessionLegalEntity_filters_out_foreign_rows()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"), o => o.EnableNullChecks(false))
            .Options;
        using var db = new HrmsDbContext(options);
        db.GpPayslips.AddRange(
            new Hrms.Entities.GlobalPayroll.GpPayslip
            {
                PublicId = Guid.NewGuid(),
                CompanyId = 1,
                LegalEntityId = 10,
                EmployeeId = 1,
                EmployeePublicId = Guid.NewGuid(),
                RunId = 1,
                RunLineId = 1,
                PeriodStart = new DateOnly(2026, 1, 1),
                PeriodEnd = new DateOnly(2026, 1, 31),
                CurrencyCode = "INR",
                NetPay = 1,
                Version = 1,
                Status = "Generated",
                CreatedDate = DateTime.UtcNow,
                VersionNo = [1]
            },
            new Hrms.Entities.GlobalPayroll.GpPayslip
            {
                PublicId = Guid.NewGuid(),
                CompanyId = 1,
                LegalEntityId = 20,
                EmployeeId = 2,
                EmployeePublicId = Guid.NewGuid(),
                RunId = 2,
                RunLineId = 2,
                PeriodStart = new DateOnly(2026, 1, 1),
                PeriodEnd = new DateOnly(2026, 1, 31),
                CurrencyCode = "AED",
                NetPay = 1,
                Version = 1,
                Status = "Generated",
                CreatedDate = DateTime.UtcNow,
                VersionNo = [1]
            });
        db.SaveChanges();

        var user = new ScopeStubUser { CompanyId = 1, LegalEntityId = 10 };
        var scope = new ScopeStubCompany { CompanyId = 1 };
        var query = GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.Payslips(db, scope),
            user,
            p => p.LegalEntityId);

        Assert.All(query.ToList(), p => Assert.Equal(10, p.LegalEntityId));
        Assert.Single(query);
    }
}

file sealed class ScopeStubUser : ICurrentUserService
{
    public bool IsAuthenticated => true;
    public long? UserId { get; set; } = 1;
    public long? CompanyId { get; set; }
    public Guid? PublicUserId { get; set; }
    public Guid? PublicCompanyId { get; set; }
    public long? GlobalIdentityId { get; set; }
    public Guid? GlobalIdentityPublicId { get; set; }
    public long? LegalEntityId { get; set; }
    public Guid? LegalEntityPublicId { get; set; }
    public string? CountryCode { get; set; }
    public long? SessionId { get; set; }
    public bool IsSystemAdmin { get; set; }
    public bool IsSelfServiceOnly { get; set; }
    public bool IsLineManagerOnly { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
}

file sealed class ScopeStubCompany : ICurrentUserCompanyScope
{
    public long CompanyId { get; set; }
    public long? UserId { get; set; } = 1;
    public bool IsSystemAdmin { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
}
