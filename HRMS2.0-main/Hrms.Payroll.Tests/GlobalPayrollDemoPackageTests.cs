#nullable enable
using Hrms.DBContext;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollDemoPackageTests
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
    public void ListPackages_IsNonEmpty()
    {
        var service = new GlobalPayrollDemoPackageService(CreateDb(), new FakeScope(26), new FakeUser(26));
        var packages = service.ListPackages();
        Assert.NotEmpty(packages);
        Assert.Contains(packages, p => p.PackageCode == "IN_STANDARD_DEMO");
        Assert.Contains(packages, p => p.PackageCode == "AE_STANDARD_DEMO");
        Assert.Contains(packages, p => p.PackageCode == "US_STANDARD_DEMO");
        Assert.Contains(packages, p => p.PackageCode == "UK_STANDARD_DEMO");
        Assert.Contains(packages, p => p.PackageCode == "LK_STANDARD_DEMO");
        Assert.Equal(5, GlobalPayrollDemoPackageCatalog.All.Count);
    }

    [Fact]
    public void IndiaPackage_ContainsBasicAndStaffStructure()
    {
        var india = GlobalPayrollDemoPackageCatalog.Find("IN_STANDARD_DEMO");
        Assert.NotNull(india);
        Assert.Contains(india!.Components, c => c.Code == "BASIC");
        Assert.Contains(india.Structures, s => s.Code == "STR-STAFF");

        var staff = india.Structures.Single(s => s.Code == "STR-STAFF");
        Assert.Equal(60000m, staff.ReferenceGross);
        Assert.Contains(staff.Lines, l => l.ComponentCode == "BASIC" && l.FixedAmount == 30000m);
        Assert.Contains(staff.Lines, l => l.ComponentCode == "HRA" && l.FixedAmount == 15000m);
        Assert.Contains(staff.Lines, l => l.ComponentCode == "SPECIAL" && l.FixedAmount == 15000m);
        Assert.Contains(staff.Lines, l => l.ComponentCode == "PF" && l.LineType == "Statutory");
    }

    [Fact]
    public async Task Install_Twice_DoesNotDuplicateComponents()
    {
        await using var db = CreateDb();
        var scope = new FakeScope(26);
        var service = new GlobalPayrollDemoPackageService(db, scope, new FakeUser(26));

        var first = await service.InstallAsync(new DemoPackageInstallRequest
        {
            PackageCode = "IN_STANDARD_DEMO",
            InstallAsDraft = true,
            Modules =
            [
                GlobalPayrollDemoPackageCatalog.ModuleComponents,
                GlobalPayrollDemoPackageCatalog.ModuleStructures,
            ],
        }, CancellationToken.None);

        Assert.True(first.CreatedCount > 0);
        Assert.Contains(first.Created, c => c == "Component:BASIC");
        Assert.Contains(first.Created, c => c == "Structure:STR-STAFF");

        var second = await service.InstallAsync(new DemoPackageInstallRequest
        {
            PackageCode = "IN_STANDARD_DEMO",
            InstallAsDraft = true,
            Modules =
            [
                GlobalPayrollDemoPackageCatalog.ModuleComponents,
                GlobalPayrollDemoPackageCatalog.ModuleStructures,
            ],
        }, CancellationToken.None);

        Assert.Equal(0, second.CreatedCount);
        Assert.True(second.SkippedCount > 0);
        Assert.Contains(second.Skipped, c => c == "Component:BASIC");

        var basicCount = await db.GpPayrollComponents.IgnoreQueryFilters()
            .CountAsync(c => c.CompanyId == 26 && c.Code == "BASIC" && !c.IsDeleted);
        Assert.Equal(1, basicCount);

        var staffCount = await db.GpSalaryStructures.IgnoreQueryFilters()
            .CountAsync(s => s.CompanyId == 26 && s.Code == "STR-STAFF" && !s.IsDeleted);
        Assert.Equal(1, staffCount);
    }

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new HrmsDbContext(options);
    }
}
