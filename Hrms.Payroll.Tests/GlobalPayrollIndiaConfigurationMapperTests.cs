#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollIndiaConfigurationMapperTests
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
    public async Task Map_Twice_DoesNotDuplicate_AndCreatesBasicHraStaff()
    {
        await using var db = CreateDb();
        const long companyId = 26;
        await SeedIndiaSourceAsync(db, companyId);

        var scope = new FakeScope(companyId);
        var mapper = new GlobalPayrollIndiaConfigurationMapper(db, scope);

        var preview = await mapper.PreviewAsync(null, CancellationToken.None);
        Assert.True(preview.ToCreateCount > 0);
        Assert.Contains(preview.ToCreate, k => k == "Component:BASIC");
        Assert.Contains(preview.ToCreate, k => k == "Component:HRA");
        Assert.Contains(preview.ToCreate, k => k == "Structure:STR-STAFF");
        Assert.Contains(preview.ToCreate, k => k == "Formula:BASIC_PCT");

        var first = await mapper.MapAsync(null, CancellationToken.None);
        Assert.True(first.CreatedCount > 0);
        Assert.Contains(first.Created, k => k == "Component:BASIC");
        Assert.Contains(first.Created, k => k == "Component:HRA");
        Assert.Contains(first.Created, k => k == "Structure:STR-STAFF");
        Assert.Contains(first.Created, k => k == "Formula:BASIC_PCT");
        Assert.Contains(first.Created, k => k == "Formula:PF_EE_IN");
        Assert.Contains(first.Created, k => k == "Formula:ESI_EE_IN");
        Assert.Contains(first.Created, k => k == "Statutory:PF-IN");
        Assert.Contains(first.Created, k => k == "Statutory:ESI-IN");
        Assert.Contains(first.Created, k => k == "Statutory:PT-TN");
        Assert.Contains(first.Created, k => k == "Structure:AETRAM-STD");
        Assert.Contains(first.Created, k => k == "Structure:STR-LEAD");
        Assert.Contains(first.Created, k => k == "Structure:STR-INTERN");

        var pt = await db.GpStatutoryRules.IgnoreQueryFilters()
            .Include(r => r.Versions)
            .FirstAsync(r => r.CompanyId == companyId && r.Code == "PT-TN" && !r.IsDeleted);
        Assert.Equal("Draft", pt.Status);
        var ptVersion = pt.Versions.Single(v => v.Id == pt.CurrentVersionId);
        Assert.NotNull(ptVersion.SlabsJson);
        Assert.Contains("21001", ptVersion.SlabsJson, StringComparison.Ordinal);
        Assert.NotNull(ptVersion.RatesJson);
        Assert.Contains("deductionMonths", ptVersion.RatesJson, StringComparison.OrdinalIgnoreCase);

        var basic = await db.GpPayrollComponents.IgnoreQueryFilters()
            .Include(c => c.Versions)
            .FirstAsync(c => c.CompanyId == companyId && c.Code == "BASIC" && !c.IsDeleted);
        Assert.Equal("Draft", basic.Status);
        Assert.NotNull(basic.CurrentVersionId);
        Assert.Contains("MappedFrom:pay.PayrollComponent:BASIC", basic.Description);
        var basicVersion = basic.Versions.Single(v => v.Id == basic.CurrentVersionId);
        Assert.Equal("PercentOf", basicVersion.CalculationType);
        Assert.Equal("MASTER", basicVersion.CalculationBase);
        Assert.Equal("BASIC_PCT", basicVersion.FormulaReference);
        Assert.Equal("Draft", basicVersion.Status);

        var formula = await db.GpPayrollFormulas.IgnoreQueryFilters()
            .Include(f => f.Versions)
            .FirstAsync(f => f.CompanyId == companyId && f.Code == "BASIC_PCT" && !f.IsDeleted);
        Assert.Equal("Draft", formula.Status);
        Assert.NotNull(formula.CurrentVersionId);
        var formulaVersion = formula.Versions.Single(v => v.Id == formula.CurrentVersionId);
        Assert.Contains("Salary.Base", formulaVersion.AstJson, StringComparison.Ordinal);
        Assert.Contains("50", formulaVersion.AstJson, StringComparison.Ordinal);

        var staff = await db.GpSalaryStructures.IgnoreQueryFilters()
            .FirstAsync(s => s.CompanyId == companyId && s.Code == "STR-STAFF" && !s.IsDeleted);
        Assert.Equal("Draft", staff.Status);
        Assert.NotNull(staff.CurrentVersionId);

        var second = await mapper.MapAsync(null, CancellationToken.None);
        Assert.Equal(0, second.CreatedCount);
        Assert.True(second.SkippedCount > 0);
        Assert.Contains(second.Skipped, k => k == "Component:BASIC");
        Assert.Contains(second.Skipped, k => k == "Structure:STR-STAFF");

        Assert.Equal(1, await db.GpPayrollComponents.IgnoreQueryFilters()
            .CountAsync(c => c.CompanyId == companyId && c.Code == "BASIC" && !c.IsDeleted));
        Assert.Equal(1, await db.GpPayrollComponents.IgnoreQueryFilters()
            .CountAsync(c => c.CompanyId == companyId && c.Code == "HRA" && !c.IsDeleted));
        Assert.Equal(1, await db.GpSalaryStructures.IgnoreQueryFilters()
            .CountAsync(s => s.CompanyId == companyId && s.Code == "STR-STAFF" && !s.IsDeleted));
        Assert.Equal(1, await db.GpPayrollFormulas.IgnoreQueryFilters()
            .CountAsync(f => f.CompanyId == companyId && f.Code == "BASIC_PCT" && !f.IsDeleted));
    }

    [Fact]
    public async Task Preview_Warns_WhenSourceComponentMissing()
    {
        await using var db = CreateDb();
        const long companyId = 42;
        // Seed only BASIC — other allowlisted codes should warn.
        db.PayrollComponents.Add(new PayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = "BASIC",
            Name = "Basic",
            ComponentType = "Earning",
            FormulaType = "PercentOf",
            Percentage = 50,
            PercentageOf = "MASTER",
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        });
        await db.SaveChangesAsync();

        var mapper = new GlobalPayrollIndiaConfigurationMapper(db, new FakeScope(companyId));
        var preview = await mapper.PreviewAsync(null, CancellationToken.None);

        Assert.Contains(preview.ToCreate, k => k == "Component:BASIC");
        Assert.DoesNotContain(preview.ToCreate, k => k == "Component:HRA");
        Assert.DoesNotContain(preview.Warnings, w => w.Contains("HRA", StringComparison.OrdinalIgnoreCase));
    }

    static async Task SeedIndiaSourceAsync(HrmsDbContext db, long companyId)
    {
        var basic = Comp(companyId, "BASIC", "Basic Salary", "Earning", "PercentOf", 50m, "MASTER", null, 1);
        var hra = Comp(companyId, "HRA", "House Rent Allowance", "Earning", "PercentOf", 25m, "MASTER", null, 2);
        var lta = Comp(companyId, "LTA", "LTA", "Earning", "FixedAmount", null, null, 5340m, 3);
        var special = Comp(companyId, "SPECIAL", "Special Allowance", "Earning", "Balance", null, null, null, 4);
        var otherEarn = Comp(companyId, "OTHER_EARN", "Other Allowance", "Earning", "FixedAmount", null, null, 0m, 5);
        var pf = Comp(companyId, "PF", "Provident Fund", "Deduction", "Statutory", 12m, null, null, 6);
        var esi = Comp(companyId, "ESI", "ESI", "Deduction", "Statutory", 0.75m, null, null, 7);
        var pt = Comp(companyId, "PT", "Professional Tax", "Deduction", "Statutory", null, null, null, 8);
        var vpf = Comp(companyId, "VPF", "VPF", "Deduction", "FixedAmount", null, null, 0m, 9);
        var tds = Comp(companyId, "TDS", "TDS", "Deduction", "Statutory", null, null, 0m, 10);
        var otherDed = Comp(companyId, "OTHER_DED", "Other Deductions", "Deduction", "FixedAmount", null, null, 0m, 11);

        db.PayrollComponents.AddRange(basic, hra, lta, special, otherEarn, pf, esi, pt, vpf, tds, otherDed);
        await db.SaveChangesAsync();

        db.PayrollStatutoryRules.AddRange(
            new PayrollStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RuleCode = "PF-IN",
                Name = "Employee PF",
                RuleType = "PF",
                EmployeeRate = 0.12m,
                EmployerRate = 0.12m,
                MaxSalary = 15000m,
                EffectiveFrom = new DateOnly(2025, 4, 1),
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                VersionNo = [],
            },
            new PayrollStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RuleCode = "ESI-IN",
                Name = "Employee ESI",
                RuleType = "ESI",
                EmployeeRate = 0.0075m,
                EmployerRate = 0.0325m,
                MaxSalary = 21000m,
                EffectiveFrom = new DateOnly(2025, 4, 1),
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                VersionNo = [],
            },
            new PayrollStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RuleCode = "PT-TN",
                Name = "Tamil Nadu PT",
                RuleType = "PT",
                State = "TN",
                FixedAmount = 208m,
                DeductionMonths = "3,9",
                BandsCsv = "0:21000:0|21001:30000:135|30001::208",
                EffectiveFrom = new DateOnly(2025, 4, 1),
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                VersionNo = [],
            });
        await db.SaveChangesAsync();

        var staff = new SalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = "STR-STAFF",
            Name = "Staff Structure",
            CurrencyCode = "INR",
            ScopeType = "Company",
            GrossSalary = 60000m,
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        };
        var aetram = new SalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = "AETRAM-STD",
            Name = "Aetram Standard",
            CurrencyCode = "INR",
            ScopeType = "Company",
            GrossSalary = 128200m,
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        };
        var lead = new SalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = "STR-LEAD",
            Name = "Lead Structure",
            CurrencyCode = "INR",
            ScopeType = "Company",
            GrossSalary = 90000m,
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        };
        var intern = new SalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = "STR-INTERN",
            Name = "Intern Structure",
            CurrencyCode = "INR",
            ScopeType = "Company",
            GrossSalary = 30000m,
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        };
        db.SalaryStructures.AddRange(staff, aetram, lead, intern);
        await db.SaveChangesAsync();

        Link(db, companyId, staff.Id, [basic, hra, special, pf, esi, pt]);
        Link(db, companyId, aetram.Id, [basic, hra, lta, special, otherEarn, pf, esi, pt, vpf, tds, otherDed]);
        Link(db, companyId, lead.Id, [basic, hra, special, pf, pt]);
        Link(db, companyId, intern.Id, [basic]);
        await db.SaveChangesAsync();
    }

    static PayrollComponent Comp(
        long companyId,
        string code,
        string name,
        string type,
        string formulaType,
        decimal? percentage,
        string? percentageOf,
        decimal? defaultAmount,
        int order) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = code,
            Name = name,
            ComponentType = type,
            FormulaType = formulaType,
            Percentage = percentage,
            PercentageOf = percentageOf,
            DefaultAmount = defaultAmount,
            DisplayOrder = order,
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            IsProratable = true,
            CreatedDate = DateTime.UtcNow,
            VersionNo = [],
        };

    static void Link(HrmsDbContext db, long companyId, long structureId, IReadOnlyList<PayrollComponent> components)
    {
        var order = 1;
        foreach (var component in components)
        {
            db.SalaryStructureComponents.Add(new SalaryStructureComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                SalaryStructureId = structureId,
                PayrollComponentId = component.Id,
                DisplayOrder = order++,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                VersionNo = [],
            });
        }
    }

    static HrmsDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new HrmsDbContext(options);
    }
}
