#nullable enable
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUsUkDemoPackageTests
{
    sealed class FakeScope(long companyId) : ICurrentUserCompanyScope
    {
        public long CompanyId { get; } = companyId;
        public long? UserId => 1;
        public bool IsSystemAdmin => true;
        public IReadOnlyList<string> Roles { get; } = ["SystemAdmin"];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    sealed class FakeUser(long companyId) : ICurrentUserService
    {
        public bool IsAuthenticated => true;
        public long? UserId => 1;
        public long? CompanyId { get; } = companyId;
        public Guid? PublicUserId => null;
        public Guid? PublicCompanyId => null;
        public long? GlobalIdentityId => null;
        public Guid? GlobalIdentityPublicId => null;
        public long? LegalEntityId => null;
        public Guid? LegalEntityPublicId => null;
        public string? CountryCode => null;
        public long? SessionId => null;
        public bool IsSystemAdmin => true;
        public bool IsSelfServiceOnly => false;
        public bool IsLineManagerOnly => false;
        public IReadOnlyList<string> Roles { get; } = ["SystemAdmin"];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsPackage_HasRequiredCatalogShape()
    {
        var us = GlobalPayrollDemoPackageCatalog.Find("US_STANDARD_DEMO");
        Assert.NotNull(us);
        Assert.Equal("US", us!.CountryCode);
        Assert.Equal("USD", us.CurrencyCode);
        Assert.Equal("2026.1", us.PackageVersion);

        Assert.Contains(us.Components, c => c.Code == "US_BASE");
        Assert.Contains(us.Components, c => c.Code == "US_FED_WH");
        Assert.Contains(us.Components, c => c.Code == "US_EMP_MATCH");
        Assert.Equal(14, us.Components.Count);

        Assert.Contains(us.Formulas, f => f.Code == "US_ANNUAL_SALARY_PERIOD");
        Assert.Contains(us.Formulas, f => f.Code == "US_FEDERAL_WITHHOLDING");
        Assert.Equal(11, us.Formulas.Count);

        Assert.Contains(us.StatutoryRules, r => r.Code == "FED-US");
        Assert.Contains(us.StatutoryRules, r => r.Code == "STATE-US");
        Assert.All(us.StatutoryRules, r => Assert.Contains("DRAFT", r.Notes ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(us.StatutoryRules, r => r.Code == "SS-US" && r.EmployeeRate == 6.2m && r.EmployerRate == 6.2m);
        Assert.Contains(us.StatutoryRules, r => r.Code == "FED-US" && r.EmployeeRate == 12m);

        Assert.Contains(us.Policies, p => p.Code == "POL-PAY-US");
        Assert.Contains(us.Policies, p => p.PayrollFrequency == "Weekly");
        Assert.Contains(us.Structures, s => s.Code == "US-JUNIOR" && s.ReferenceGross == 45000m);
        Assert.Contains(us.Structures, s => s.Code == "US-MANAGER" && s.ReferenceGross == 135000m);
        Assert.Equal(5, us.Structures.Count);
    }

    [Fact]
    public void UkPackage_UsesCanonicalGbCountryCode()
    {
        var uk = GlobalPayrollDemoPackageCatalog.Find("UK_STANDARD_DEMO");
        Assert.NotNull(uk);
        Assert.Equal("GB", uk!.CountryCode);
        Assert.Equal("GBP", uk.CurrencyCode);

        Assert.Contains(uk.Components, c => c.Code == "UK_BASIC");
        Assert.Contains(uk.Components, c => c.Code == "UK_PAYE");
        Assert.Contains(uk.Components, c => c.Code == "UK_ER_NI");
        Assert.Equal(14, uk.Components.Count);

        Assert.Contains(uk.Formulas, f => f.Code == "UK_ANNUAL_SALARY_PERIOD");
        Assert.Contains(uk.Formulas, f => f.Code == "UK_STUDENT_LOAN");
        Assert.Equal(11, uk.Formulas.Count);

        Assert.Contains(uk.StatutoryRules, r => r.Code == "PAYE-GB");
        Assert.Contains(uk.StatutoryRules, r => r.Code == "STUDENT-LOAN-GB");
        Assert.Contains(uk.StatutoryRules, r => r.Code == "NI-EE-GB" && r.EmployeeRate == 8m);
        Assert.Contains(uk.StatutoryRules, r => r.Code == "NI-ER-GB" && r.EmployerRate == 13.8m);
        Assert.Contains(uk.StatutoryRules, r => r.Code == "PENSION-GB" && r.EmployeeRate == 5m && r.EmployerRate == 3m);

        Assert.Contains(uk.Policies, p => p.Code == "POL-PAY-GB");
        Assert.Contains(uk.Structures, s => s.Code == "UK-STAFF" && s.ReferenceGross == 32000m);
        Assert.Contains(uk.Structures, s => s.Code == "UK-MANAGER" && s.ReferenceGross == 80000m);
    }

    [Fact]
    public async Task InstallUs_ThenUk_IsIdempotent_AndIsolatedFromIndiaUaeCodes()
    {
        await using var db = CreateDb();
        const long companyId = 77;
        var service = new GlobalPayrollDemoPackageService(db, new FakeScope(companyId), new FakeUser(companyId));

        var modules = new[]
        {
            GlobalPayrollDemoPackageCatalog.ModuleComponents,
            GlobalPayrollDemoPackageCatalog.ModuleFormulas,
            GlobalPayrollDemoPackageCatalog.ModuleStatutory,
            GlobalPayrollDemoPackageCatalog.ModulePolicies,
            GlobalPayrollDemoPackageCatalog.ModuleStructures,
        };

        var usPreview = await service.PreviewAsync(new DemoPackagePreviewRequest
        {
            PackageCode = "US_STANDARD_DEMO",
            Modules = modules,
        }, CancellationToken.None);
        Assert.Contains(usPreview.ToCreate, k => k == "Component:US_BASE");
        Assert.DoesNotContain(usPreview.ToCreate, k => k.Contains("BASIC", StringComparison.OrdinalIgnoreCase) && !k.Contains("US_", StringComparison.OrdinalIgnoreCase));

        var usFirst = await service.InstallAsync(new DemoPackageInstallRequest
        {
            PackageCode = "US_STANDARD_DEMO",
            InstallAsDraft = true,
            Modules = modules,
        }, CancellationToken.None);
        Assert.True(usFirst.CreatedCount > 0);
        Assert.Contains(usFirst.Created, c => c == "Component:US_BASE");
        Assert.Contains(usFirst.Created, c => c == "Formula:US_FEDERAL_WITHHOLDING");
        Assert.Contains(usFirst.Created, c => c == "Statutory:FED-US");
        Assert.Contains(usFirst.Created, c => c == "Structure:US-STAFF");
        Assert.Contains(usFirst.Created, c => c == "Policy:POL-PAY-US");

        var usSecond = await service.InstallAsync(new DemoPackageInstallRequest
        {
            PackageCode = "US_STANDARD_DEMO",
            InstallAsDraft = true,
            Modules = modules,
        }, CancellationToken.None);
        Assert.Equal(0, usSecond.CreatedCount);
        Assert.True(usSecond.SkippedCount >= usFirst.CreatedCount);

        var ukFirst = await service.InstallAsync(new DemoPackageInstallRequest
        {
            PackageCode = "UK_STANDARD_DEMO",
            InstallAsDraft = true,
            Modules = modules,
        }, CancellationToken.None);
        Assert.True(ukFirst.CreatedCount > 0);
        Assert.Contains(ukFirst.Created, c => c == "Component:UK_BASIC");
        Assert.Contains(ukFirst.Created, c => c == "Statutory:PAYE-GB");
        Assert.Contains(ukFirst.Created, c => c == "Structure:UK-LEAD");

        // Isolation: India / UAE codes must not be created by US/UK install.
        Assert.DoesNotContain(usFirst.Created.Concat(ukFirst.Created), k =>
            k is "Component:BASIC" or "Component:HRA" or "Component:BASIC_SALARY" or "Component:GPSSA_EE"
            or "Statutory:PF-IN" or "Statutory:GPSSA-AE" or "Structure:STR-STAFF" or "Structure:AE-JUNIOR");

        var usComponents = await db.GpPayrollComponents.IgnoreQueryFilters()
            .CountAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Code.StartsWith("US_"));
        Assert.Equal(14, usComponents);

        var ukComponents = await db.GpPayrollComponents.IgnoreQueryFilters()
            .CountAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Code.StartsWith("UK_"));
        Assert.Equal(14, ukComponents);

        var indiaLeak = await db.GpPayrollComponents.IgnoreQueryFilters()
            .AnyAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Code == "BASIC");
        Assert.False(indiaLeak);

        var uaeLeak = await db.GpPayrollComponents.IgnoreQueryFilters()
            .AnyAsync(c => c.CompanyId == companyId && !c.IsDeleted && c.Code == "BASIC_SALARY");
        Assert.False(uaeLeak);

        var fed = await db.GpStatutoryRules.IgnoreQueryFilters()
            .Include(r => r.Versions)
            .FirstAsync(r => r.CompanyId == companyId && r.Code == "FED-US" && !r.IsDeleted);
        Assert.Equal("Draft", fed.Status);
        Assert.Equal("US", fed.CountryCode);
        var fedVersion = fed.Versions.Single(v => v.Id == fed.CurrentVersionId);
        Assert.Equal(12m, fedVersion.EmployeeRate);
        Assert.Contains("legalReviewRequired", fedVersion.RatesJson ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var paye = await db.GpStatutoryRules.IgnoreQueryFilters()
            .FirstAsync(r => r.CompanyId == companyId && r.Code == "PAYE-GB" && !r.IsDeleted);
        Assert.Equal("GB", paye.CountryCode);
        Assert.Equal("Draft", paye.Status);

        var history = await service.ListInstallationsAsync(CancellationToken.None);
        Assert.Contains(history, h => h.PackageCode == "US_STANDARD_DEMO");
        Assert.Contains(history, h => h.PackageCode == "UK_STANDARD_DEMO");
    }

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase($"us-uk-demo-{Guid.NewGuid():N}")
            .Options;
        return new HrmsDbContext(options);
    }
}
