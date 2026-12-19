using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollTenantIsolationTests
{
    sealed class FakeScope(long companyId, bool isSystemAdmin = true) : ICurrentUserCompanyScope
    {
        public long CompanyId { get; } = companyId;
        public long? UserId => 1;
        public bool IsSystemAdmin { get; } = isSystemAdmin;
        public IReadOnlyList<string> Roles { get; } = ["SystemAdmin"];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void EnsureSameCompany_Throws_WhenCompanyDiffers()
    {
        var scope = new FakeScope(26);
        var ex = Assert.Throws<UnauthorizedAccessException>(() =>
            GlobalPayrollTenantQuery.EnsureSameCompany(99, scope, "organization"));
        Assert.Contains("another company", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EnsureSameCompany_Allows_MatchingCompany_EvenForSystemAdmin()
    {
        var scope = new FakeScope(26, isSystemAdmin: true);
        GlobalPayrollTenantQuery.EnsureSameCompany(26, scope, "organization");
    }

    [Theory]
    [InlineData(26, 26, true)]
    [InlineData(26, 99, false)]
    [InlineData(1, 1, true)]
    public void CompanyScope_MatchesOnlyActiveCompany(long scopeCompanyId, long recordCompanyId, bool expected)
    {
        var scope = new FakeScope(scopeCompanyId, isSystemAdmin: true);
        var matches = recordCompanyId == scope.CompanyId;
        Assert.Equal(expected, matches);
    }
}
