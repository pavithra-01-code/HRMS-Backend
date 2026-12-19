#nullable enable
using Hrms.DBContext;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeConfigurationMapperTests
{
    sealed class FakeScope(long companyId) : ICurrentUserCompanyScope
    {
        public long CompanyId { get; } = companyId;
        public long? UserId => 1;
        public bool IsSystemAdmin => true;
        public IReadOnlyList<string> Roles { get; } = ["SystemAdmin"];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Map_CreatesUaeCatalog_AndIsIdempotent()
    {
        await using var db = CreateDb();
        const long companyId = 91;
        var mapper = new GlobalPayrollUaeConfigurationMapper(db, new FakeScope(companyId));

        var preview = await mapper.PreviewAsync(null, CancellationToken.None);
        Assert.Equal(GlobalPayrollUaeConfigurationCatalog.Components.Count, preview.ComponentsFound);
        Assert.Equal(GlobalPayrollUaeConfigurationCatalog.Formulas.Count, preview.FormulasDerivable);
        Assert.Equal(GlobalPayrollUaeConfigurationCatalog.StatutoryRules.Count, preview.StatutoryFound);
        Assert.Equal(GlobalPayrollUaeConfigurationCatalog.Structures.Count, preview.StructuresFound);
        Assert.Equal(1, preview.PoliciesFound);
        Assert.Contains(preview.ToCreate, k => k == "Component:BASIC_SALARY");
        Assert.Contains(preview.ToCreate, k => k == "Component:HOUSING");
        Assert.Contains(preview.ToCreate, k => k == "Component:GPSSA_EE");
        Assert.Contains(preview.ToCreate, k => k == "Component:LEAVE_ENCASH");
        Assert.Contains(preview.ToCreate, k => k == "Component:FNF_SETTLEMENT");
        Assert.Contains(preview.ToCreate, k => k == "Statutory:GPSSA-AE");
        Assert.Contains(preview.ToCreate, k => k == "Structure:AE-JUNIOR");
        Assert.Contains(preview.ToCreate, k => k == "Policy:POL-PAY-AE");

        var first = await mapper.MapAsync(null, CancellationToken.None);
        Assert.True(first.CreatedCount > 0);
        Assert.Contains(first.Created, k => k == "Component:BASIC_SALARY");
        Assert.Contains(first.Created, k => k == "Formula:AE_HOUSING_PCT");
        Assert.Contains(first.Created, k => k == "Statutory:GRATUITY-AE");
        Assert.Contains(first.Created, k => k == "Structure:AE-SALES");
        Assert.Contains(first.Created, k => k == "Policy:POL-PAY-AE");

        var basic = await db.GpPayrollComponents.IgnoreQueryFilters()
            .Include(c => c.Versions)
            .FirstAsync(c => c.CompanyId == companyId && c.Code == "BASIC_SALARY" && !c.IsDeleted);
        Assert.Equal("Draft", basic.Status);
        Assert.Contains("UAE.ConfigurationCatalog", basic.Description);
        var basicVersion = basic.Versions.Single(v => v.Id == basic.CurrentVersionId);
        Assert.Equal("Fixed", basicVersion.CalculationType);
        Assert.Contains("AE", basicVersion.CountryApplicabilityJson ?? string.Empty);

        var gpssa = await db.GpStatutoryRules.IgnoreQueryFilters()
            .Include(r => r.Versions)
            .FirstAsync(r => r.CompanyId == companyId && r.Code == "GPSSA-AE" && !r.IsDeleted);
        Assert.Equal("Draft", gpssa.Status);
        Assert.Equal("AE", gpssa.CountryCode);
        var gpssaVersion = gpssa.Versions.Single(v => v.Id == gpssa.CurrentVersionId);
        Assert.Equal(0.11m, gpssaVersion.EmployeeRate);
        Assert.Equal(0.15m, gpssaVersion.EmployerRate);

        var second = await mapper.MapAsync(null, CancellationToken.None);
        Assert.Equal(0, second.CreatedCount);
        Assert.True(second.SkippedCount >= first.CreatedCount);
    }

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase($"uae-map-{Guid.NewGuid():N}")
            .Options;
        return new HrmsDbContext(options);
    }
}
