#nullable enable
using Hrms.DBContext;
using Xunit;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Comprehensive automated test suite for the 7 canonical UAE Global Payroll salary structures:
/// AE-STD, AE-MGMT, AE-PRO, AE-SALES, AE-HOURLY, AE-PART, AE-INTERN.
/// Covers seeding idempotency, legal entity & AED currency, component mappings, formula & statutory
/// validation, employer-liability isolation, Scenarios A–G calculations, versioning immutability,
/// retirement safeguards, and tenant/company isolation.
/// </summary>
public sealed class GlobalPayrollUaeSalaryStructureTests
{
    sealed class FakeScope(long companyId = 26, long userId = 101) : ICurrentUserCompanyScope
    {
        public long CompanyId { get; } = companyId;
        public long? UserId { get; } = userId;
        public bool IsSystemAdmin => true;
        public IReadOnlyList<string> Roles { get; } = ["SystemAdmin"];
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    static HrmsDbContext CreateInMemoryDb(string dbName)
    {
        var options = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase(dbName, o => o.EnableNullChecks(false))
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new HrmsDbContext(options);
    }

    static async Task<(
        GlobalPayrollComponentService Components,
        GlobalPayrollStatutoryRuleService Statutory,
        GlobalPayrollFormulaService Formulas,
        GlobalPayrollSalaryStructureService Structures)> SeedFullUaeEnvironmentAsync(
        HrmsDbContext db,
        long companyId = 26)
    {
        var scope = new FakeScope(companyId);

        if (!await db.GpLegalEntities.AnyAsync(e => e.CompanyId == companyId && e.CountryCode == "AE"))
        {
            db.GpLegalEntities.Add(new GpLegalEntity
            {
                CompanyId = companyId,
                Code = $"AETRAM-AE-{companyId}",
                Name = $"AETRAM Technologies UAE LLC ({companyId})",
                CountryCode = "AE",
                CurrencyCode = "AED",
                Status = "Active",
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var compSvc = new GlobalPayrollComponentService(db, scope);
        var adapters = new GlobalPayrollStatutoryAdapterResolver([new UaeStatutoryAdapter()]);
        var statSvc = new GlobalPayrollStatutoryRuleService(db, scope, adapters);
        var formSvc = new GlobalPayrollFormulaService(db, scope);
        var structSvc = new GlobalPayrollSalaryStructureService(db, scope);

        await compSvc.SeedUaeCatalogAsync(CancellationToken.None);
        await statSvc.SeedUaeStatutoryRulesAsync(CancellationToken.None);
        await formSvc.SeedUaeFormulasAsync(CancellationToken.None);

        return (compSvc, statSvc, formSvc, structSvc);
    }

    static GlobalPayrollCalculationCoordinator CreateCoordinator()
    {
        var adapters = new GlobalPayrollStatutoryAdapterResolver(
            [new UaeStatutoryAdapter(), new IndiaStatutoryAdapter()]);

        return new GlobalPayrollCalculationCoordinator(
            db: null!,
            scope: null!,
            currentUser: null!,
            configurationResolver: null!,
            attendanceResolver: null!,
            policyResolver: null!,
            componentEvaluator: new GlobalPayrollComponentEvaluator(),
            formulaFacade: new GlobalPayrollFormulaEvaluatorFacade(),
            statutoryResolver: new GlobalPayrollStatutoryResolver(adapters),
            eligibilityResolver: new GlobalPayrollEligibilityResolver(),
            validator: new GlobalPayrollCalculationValidator(),
            traceService: new GlobalPayrollCalculationTraceService());
    }

    [Fact]
    public async Task SevenUaeStructures_SeededOnce_IdempotentReSeed_CorrectLegalEntityAndAedCurrency()
    {
        await using var db = CreateInMemoryDb(nameof(SevenUaeStructures_SeededOnce_IdempotentReSeed_CorrectLegalEntityAndAedCurrency));
        var (_, _, _, structSvc) = await SeedFullUaeEnvironmentAsync(db);

        // First seed creates all 7 canonical UAE salary structures in Draft.
        var first = await structSvc.SeedUaeStructuresAsync(CancellationToken.None);
        Assert.Equal(7, first.TotalInCatalog);
        Assert.Equal(7, first.CreatedCount);
        Assert.Equal(0, first.UpdatedCount);
        Assert.Equal(0, first.SkippedCount);
        Assert.Equal("AETRAM Technologies UAE LLC (26)", first.LegalEntityName);

        var expectedCodes = new[] { "AE-HOURLY", "AE-INTERN", "AE-MGMT", "AE-PART", "AE-PRO", "AE-SALES", "AE-STD" };
        Assert.Equal(expectedCodes, first.CreatedCodes.OrderBy(c => c).ToArray());

        // Second seed is 100% idempotent — creates 0, updates 0, skips all 7.
        var second = await structSvc.SeedUaeStructuresAsync(CancellationToken.None);
        Assert.Equal(0, second.CreatedCount);
        Assert.Equal(0, second.UpdatedCount);
        Assert.Equal(7, second.SkippedCount);

        // Verify list returns all 7 with AED currency, AE country, Draft status, and Legal Entity name.
        var list = await structSvc.ListAsync(null, "AE", null, CancellationToken.None);
        Assert.Equal(7, list.Count);
        foreach (var item in list)
        {
            Assert.Equal("AE", item.CountryCode);
            Assert.Equal("AED", item.CurrencyCode);
            Assert.Equal("Draft", item.Status);
            Assert.Equal("AETRAM Technologies UAE LLC (26)", item.LegalEntityName);
            Assert.True(item.LineCount >= 3);
            Assert.NotNull(item.EffectiveFrom);
        }
    }

    [Fact]
    public async Task AllSevenStructures_ValidateCleanly_AndCanPublish_WithExactComponentMappings()
    {
        await using var db = CreateInMemoryDb(nameof(AllSevenStructures_ValidateCleanly_AndCanPublish_WithExactComponentMappings));
        var (_, _, _, structSvc) = await SeedFullUaeEnvironmentAsync(db);
        await structSvc.SeedUaeStructuresAsync(CancellationToken.None);

        var list = await structSvc.ListAsync(null, "AE", null, CancellationToken.None);
        foreach (var item in list)
        {
            var validation = await structSvc.ValidateAsync(
                new ValidateSalaryStructureDto { Id = item.Id },
                CancellationToken.None);
            Assert.True(validation.IsValid,
                $"Structure {item.Code} failed validation: {string.Join(" | ", validation.Errors)}");

            var published = await structSvc.PublishAsync(item.Id, CancellationToken.None);
            Assert.Equal("Published", published.Status);
            Assert.NotNull(published.CurrentVersion);
            Assert.True(published.CurrentVersion!.IsImmutable);
        }

        // Verify exact component counts per specification.
        var byCode = (await structSvc.ListAsync(null, "AE", null, CancellationToken.None))
            .ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);

        Assert.Equal(15, byCode["AE-STD"].LineCount);
        Assert.Equal(16, byCode["AE-MGMT"].LineCount);
        Assert.Equal(16, byCode["AE-PRO"].LineCount);
        Assert.Equal(16, byCode["AE-SALES"].LineCount);
        Assert.Equal(11, byCode["AE-HOURLY"].LineCount);
        Assert.Equal(12, byCode["AE-PART"].LineCount);
        Assert.Equal(3, byCode["AE-INTERN"].LineCount);

        // Re-seeding after publish MUST NEVER overwrite published structures!
        var reseed = await structSvc.SeedUaeStructuresAsync(CancellationToken.None);
        Assert.Equal(0, reseed.CreatedCount);
        Assert.Equal(0, reseed.UpdatedCount);
        Assert.Equal(7, reseed.SkippedCount);
    }

    [Fact]
    public async Task Validation_RejectsMissingFormula_MissingStatutory_InvalidTarget_Duplicates_AndEmployerLiabilityAsDeduction()
    {
        await using var db = CreateInMemoryDb(nameof(Validation_RejectsMissingFormula_MissingStatutory_InvalidTarget_Duplicates_AndEmployerLiabilityAsDeduction));
        var (_, _, _, structSvc) = await SeedFullUaeEnvironmentAsync(db);

        // 1. Missing formula prevents publishing
        var missingFormula = await structSvc.ValidateAsync(new ValidateSalaryStructureDto
        {
            Lines =
            [
                new SaveSalaryStructureLineDto { ComponentCode = "BASIC", LineType = "Formula", FormulaReference = "NON_EXISTENT_FORMULA", SortOrder = 1 }
            ]
        }, CancellationToken.None);
        Assert.False(missingFormula.IsValid);
        Assert.Contains(missingFormula.Errors, e => e.Contains("NON_EXISTENT_FORMULA"));

        // 2. Missing statutory rule prevents publishing
        var missingStat = await structSvc.ValidateAsync(new ValidateSalaryStructureDto
        {
            Lines =
            [
                new SaveSalaryStructureLineDto { ComponentCode = "GPSSA", LineType = "Statutory", FormulaReference = "UAE-MISSING-STAT", SortOrder = 1 }
            ]
        }, CancellationToken.None);
        Assert.False(missingStat.IsValid);
        Assert.Contains(missingStat.Errors, e => e.Contains("UAE-MISSING-STAT"));

        // 3. Invalid formula target rejected (UAE_HOUSING_PCT targets HOUSING, not BASIC)
        var wrongTarget = await structSvc.ValidateAsync(new ValidateSalaryStructureDto
        {
            Lines =
            [
                new SaveSalaryStructureLineDto { ComponentCode = "BASIC", LineType = "Formula", FormulaReference = "UAE_HOUSING_PCT", SortOrder = 1 }
            ]
        }, CancellationToken.None);
        Assert.False(wrongTarget.IsValid);
        Assert.Contains(wrongTarget.Errors, e => e.Contains("targets component 'HOUSING'"));

        // 4. Duplicate components rejected
        var duplicate = await structSvc.ValidateAsync(new ValidateSalaryStructureDto
        {
            Lines =
            [
                new SaveSalaryStructureLineDto { ComponentCode = "BASIC", LineType = "Formula", FormulaReference = "UAE_BASIC_PCT", SortOrder = 1 },
                new SaveSalaryStructureLineDto { ComponentCode = "BASIC", LineType = "Fixed", FixedAmount = 1000, SortOrder = 2 }
            ]
        }, CancellationToken.None);
        Assert.False(duplicate.IsValid);
        Assert.Contains(duplicate.Errors, e => e.Contains("Duplicate component mapping 'BASIC'"));

        // 5. Employer liability component CANNOT be configured as employee net-pay Deduction
        var employerAsDed = await structSvc.ValidateAsync(new ValidateSalaryStructureDto
        {
            Lines =
            [
                new SaveSalaryStructureLineDto { ComponentCode = "EOSB_GRATUITY", LineType = "Deduction", FormulaReference = "UAE-EOSB", SortOrder = 1 },
                new SaveSalaryStructureLineDto { ComponentCode = "EMPLOYER_PENSION", LineType = "Deduction", FormulaReference = "UAE-EMPLOYER-PENSION", SortOrder = 2 }
            ]
        }, CancellationToken.None);
        Assert.False(employerAsDed.IsValid);
        Assert.Contains(employerAsDed.Errors, e => e.Contains("EOSB_GRATUITY") && e.Contains("employee net-pay Deduction"));
        Assert.Contains(employerAsDed.Errors, e => e.Contains("EMPLOYER_PENSION") && e.Contains("employee net-pay Deduction"));
    }

    [Fact]
    public async Task ScenarioA_And_ScenarioB_StandardEmployee_80k_And_12k_CalculateIndependently()
    {
        await using var db = CreateInMemoryDb(nameof(ScenarioA_And_ScenarioB_StandardEmployee_80k_And_12k_CalculateIndependently));
        var (_, _, _, structSvc) = await SeedFullUaeEnvironmentAsync(db);
        await structSvc.SeedUaeStructuresAsync(CancellationToken.None);

        var aeStd = (await structSvc.ListAsync("AE-STD", "AE", null, CancellationToken.None)).Single();
        var detail = await structSvc.GetAsync(aeStd.Id, CancellationToken.None);
        var linesWithTransport = detail.CurrentVersion!.Lines
            .Select(l => new SaveSalaryStructureLineDto
            {
                ComponentCode = l.ComponentCode,
                ComponentName = l.ComponentName,
                LineType = l.LineType,
                FormulaReference = l.FormulaReference,
                FixedAmount = l.ComponentCode == "TRANSPORT" ? 5000m : l.FixedAmount,
                SortOrder = l.SortOrder
            })
            .ToList();

        // Scenario A: AED 80,000 gross + AED 5,000 Transport -> BASIC 40,000, HOUSING 20,000, TRANSPORT 5,000, OTHER 15,000 = 80,000
        var sim80k = await structSvc.SimulateAsync(new SimulateSalaryStructureDto
        {
            GrossSalary = 80_000m,
            Lines = linesWithTransport
        }, CancellationToken.None);

        var map80k = sim80k.Lines.ToDictionary(l => l.ComponentCode, l => l.Amount, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(40_000m, map80k["BASIC"]);
        Assert.Equal(20_000m, map80k["HOUSING"]);
        Assert.Equal(5_000m, map80k["TRANSPORT"]);
        Assert.Equal(15_000m, map80k["OTHER"]);
        Assert.Equal(80_000m, map80k["BASIC"] + map80k["HOUSING"] + map80k["TRANSPORT"] + map80k["OTHER"]);
        Assert.Equal(80_000m, sim80k.ComputedGross);

        // Scenario B: AED 12,000 gross with AED 1,000 Transport -> BASIC 6,000, HOUSING 3,000, TRANSPORT 1,000, OTHER 2,000 = 12,000
        var lines12k = detail.CurrentVersion!.Lines
            .Select(l => new SaveSalaryStructureLineDto
            {
                ComponentCode = l.ComponentCode,
                ComponentName = l.ComponentName,
                LineType = l.LineType,
                FormulaReference = l.FormulaReference,
                FixedAmount = l.ComponentCode == "TRANSPORT" ? 1000m : l.FixedAmount,
                SortOrder = l.SortOrder
            })
            .ToList();

        var sim12k = await structSvc.SimulateAsync(new SimulateSalaryStructureDto
        {
            GrossSalary = 12_000m,
            Lines = lines12k
        }, CancellationToken.None);

        var map12k = sim12k.Lines.ToDictionary(l => l.ComponentCode, l => l.Amount, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(6_000m, map12k["BASIC"]);
        Assert.Equal(3_000m, map12k["HOUSING"]);
        Assert.Equal(1_000m, map12k["TRANSPORT"]);
        Assert.Equal(2_000m, map12k["OTHER"]);
        Assert.Equal(12_000m, sim12k.ComputedGross);
    }

    [Fact]
    public void ScenariosC_D_E_F_G_Intern_Sales_Hourly_PartTime_And_EmployerLiabilityIsolation()
    {
        var payBasisFormulas = GlobalPayrollUaeFormulaCatalog.PayBasisFormulas
            .ToDictionary(f => f.Code, f => f.BuildAst(), StringComparer.OrdinalIgnoreCase);
        var coreFormulas = GlobalPayrollUaeFormulaCatalog.Formulas
            .ToDictionary(f => f.Code, f => f.BuildAst(), StringComparer.OrdinalIgnoreCase);

        // Scenario C: Intern stipend AED 6,000 via UAE_INTERN_STIPEND (no housing/transport/auto statutory)
        var internCtx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.InternshipStipend"] = 6_000m
        };
        var internEval = GlobalPayrollFormulaEvaluator.Evaluate(payBasisFormulas["UAE_INTERN_STIPEND"], internCtx);
        Assert.True(internEval.Success);
        Assert.Equal(6_000m, internEval.Value!.Value.AsDecimal());

        // Scenario D: Sales employee AED 15,000 + approved sales incentive AED 3,500 (70,000 * 5%)
        var salesCtx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.MonthlyGross"] = 15_000m,
            ["Salary.MonthlySalary"] = 15_000m,
            ["Config.BasicPercentage"] = 50m,
            ["Config.HousingPercentage"] = 25m,
            ["Salary.TransportAllowance"] = 1_500m,
            ["Component.TRANSPORT"] = 1_500m,
            ["Input.ApprovedSalesAmount"] = 70_000m,
            ["Config.CommissionRate"] = 5m
        };
        var salesBasic = GlobalPayrollFormulaEvaluator.Evaluate(coreFormulas["UAE_BASIC_PCT"], salesCtx).Value!.Value.AsDecimal();
        var salesHousing = GlobalPayrollFormulaEvaluator.Evaluate(coreFormulas["UAE_HOUSING_PCT"], salesCtx).Value!.Value.AsDecimal();
        salesCtx["Salary.Basic"] = salesBasic;
        salesCtx["Salary.Housing"] = salesHousing;
        salesCtx["Component.BASIC"] = salesBasic;
        salesCtx["Component.HOUSING"] = salesHousing;
        var salesOther = GlobalPayrollFormulaEvaluator.Evaluate(coreFormulas["UAE_OTHER_BALANCE"], salesCtx).Value!.Value.AsDecimal();
        var salesIncentive = GlobalPayrollFormulaEvaluator.Evaluate(coreFormulas["UAE_SALES_INCENTIVE"], salesCtx).Value!.Value.AsDecimal();

        Assert.Equal(7_500m, salesBasic);
        Assert.Equal(3_750m, salesHousing);
        Assert.Equal(2_250m, salesOther);
        Assert.Equal(15_000m, salesBasic + salesHousing + 1_500m + salesOther);
        Assert.Equal(3_500m, salesIncentive);

        // Scenario E: Hourly employee — AED 75/hr × 160 approved working hours = AED 12,000 (+ approved OT separately)
        var hourlyCtx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Input.ApprovedWorkingHours"] = 160m,
            ["Input.HourlyRate"] = 75m,
            ["Salary.Basic"] = 12_000m,
            ["Input.ApprovedOvertimeHours"] = 10m,
            ["Config.OvertimeMultiplier"] = 1.25m,
            ["Config.NormalHoursPerDay"] = 8m,
            ["Config.PayrollDivisor"] = 30m
        };
        var hourlyBasic = GlobalPayrollFormulaEvaluator.Evaluate(payBasisFormulas["UAE_HOURLY_BASIC"], hourlyCtx);
        var hourlyOt = GlobalPayrollFormulaEvaluator.Evaluate(coreFormulas["UAE_OVERTIME"], hourlyCtx);
        Assert.True(hourlyBasic.Success);
        Assert.Equal(12_000m, hourlyBasic.Value!.Value.AsDecimal());
        Assert.True(hourlyOt.Success);
        Assert.Equal(625m, hourlyOt.Value!.Value.AsDecimal());

        // Scenario F: Part-Time employee — AED 10,000 × (80 / 160) = AED 5,000
        var partTimeCtx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Salary.PartTimeSalary"] = 10_000m,
            ["Input.AgreedPartTimeHours"] = 80m,
            ["Input.FullTimeReferenceHours"] = 160m
        };
        var partTimeBasic = GlobalPayrollFormulaEvaluator.Evaluate(payBasisFormulas["UAE_PARTTIME_BASIC"], partTimeCtx);
        Assert.True(partTimeBasic.Success);
        Assert.Equal(5_000m, partTimeBasic.Value!.Value.AsDecimal());

        // Scenario G: Employer Liabilities (EMPLOYER_PENSION & EOSB_GRATUITY) NEVER reduce employee Net Pay
        var coordinator = CreateCoordinator();
        static GlobalPayrollResolvedComponent BuildComp(string code, string name, string category, decimal fixedAmount, int order) =>
            new()
            {
                Code = code,
                Name = name,
                Category = category,
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = fixedAmount,
                Precision = 2,
                Rounding = "HalfUp",
                SortOrder = order
            };

        var uaeExpatInput = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 26,
                LegalEntityId = 8,
                LegalEntityPublicId = Guid.NewGuid(),
                CountryCode = "AE",
                CurrencyCode = "AED",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 7001,
                EmployeePublicId = Guid.NewGuid(),
                EmployeeCode = "AE-EMP-001",
                BaseSalary = 80_000m,
                EmploymentType = "Permanent",
                CountryCode = "AE",
                CurrencyCode = "AED",
                FieldValuesJson = """{"ae.nationalityClass":"NonEmirati","ae.gpssaEligible":false}""",
            },
            PeriodStart = new DateOnly(2026, 4, 1),
            PeriodEnd = new DateOnly(2026, 4, 30),
            AttendanceVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.WorkingDays"] = 30m,
                ["Attendance.PayableDays"] = 30m,
                ["Attendance.LopDays"] = 0m,
            },
            Components =
            [
                BuildComp("BASIC", "Basic Salary", "Fixed Earnings", 40_000m, 1),
                BuildComp("HOUSING", "Housing Allowance", "Fixed Earnings", 20_000m, 2),
                BuildComp("TRANSPORT", "Transport Allowance", "Fixed Earnings", 5_000m, 3),
                BuildComp("OTHER", "Other Allowances", "Fixed Earnings", 15_000m, 4),
            ],
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "UAE-EOSB",
                    Name = "UAE EOSB Gratuity",
                    CountryCode = "AE",
                    RuleType = "EOSB_GRATUITY",
                    RatesJson = """{"scheme":"STANDARD_GRATUITY","calculationMode":"MonthlyAccrual","serviceYears":2}""",
                }
            ],
            Policy = new GlobalPayrollResolvedPolicy
            {
                Code = "POL-PAY-AE",
                Name = "UAE Monthly",
                NegativeNetHandling = "Warn",
            }
        };

        var calc = coordinator.CalculateCore(uaeExpatInput);
        Assert.Empty(calc.Errors);
        Assert.Equal(80_000m, calc.Gross);
        Assert.Equal(0m, calc.TotalDeductions);
        Assert.Equal(80_000m, calc.NetPay); // EOSB NEVER reduces employee net pay!
        Assert.True(calc.EmployerCost > calc.Gross); // EOSB monthly accrual tracked in employer liabilities!
        Assert.Equal(2_333.33m, calc.EmployerCost - calc.Gross); // 40,000 / 30 * 21 / 12 = 2,333.33 monthly EOSB accrual
    }

    [Fact]
    public async Task VersioningImmutability_RetireSafeguard_And_CompanyIsolation_AreEnforced()
    {
        await using var db = CreateInMemoryDb(nameof(VersioningImmutability_RetireSafeguard_And_CompanyIsolation_AreEnforced));
        var (_, _, _, structSvcCompany26) = await SeedFullUaeEnvironmentAsync(db, companyId: 26);
        var (_, _, _, structSvcCompany99) = await SeedFullUaeEnvironmentAsync(db, companyId: 99);

        await structSvcCompany26.SeedUaeStructuresAsync(CancellationToken.None);

        // Company 99 MUST NOT see Company 26's structures.
        var company99List = await structSvcCompany99.ListAsync(null, "AE", null, CancellationToken.None);
        Assert.Empty(company99List);

        var aeStd = (await structSvcCompany26.ListAsync("AE-STD", "AE", null, CancellationToken.None)).Single();
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            structSvcCompany99.GetAsync(aeStd.Id, CancellationToken.None));

        // Publish v0.1, then create new version v0.2 -> historical v0.1 stays immutable & untouched!
        var pub = await structSvcCompany26.PublishAsync(aeStd.Id, CancellationToken.None);
        var v1Id = pub.CurrentVersionId!.Value;
        Assert.True(pub.CurrentVersion!.IsImmutable);

        var v2 = await structSvcCompany26.CreateVersionAsync(aeStd.Id, new CreateSalaryStructureVersionDto
        {
            VersionLabel = "v0.2"
        }, CancellationToken.None);
        Assert.Equal("Draft", v2.Status);
        Assert.False(v2.IsImmutable);

        var versions = await structSvcCompany26.ListVersionsAsync(aeStd.Id, CancellationToken.None);
        Assert.Equal(2, versions.Count);
        var historicalV1 = versions.Single(v => v.Id == v1Id);
        Assert.True(historicalV1.IsImmutable);
        Assert.Equal("Published", historicalV1.Status);

        // Safe retirement works for unused Draft/Published structure without hard-deleting versions.
        var aeIntern = (await structSvcCompany26.ListAsync("AE-INTERN", "AE", null, CancellationToken.None)).Single();
        var retired = await structSvcCompany26.RetireAsync(aeIntern.Id, CancellationToken.None);
        Assert.Equal("Retired", retired.Status);
        Assert.NotEmpty(retired.Versions);

        // Retire MUST be blocked if an active employee assignment references the structure.
        var entity = await db.GpSalaryStructures.IgnoreQueryFilters().FirstAsync(s => s.PublicId == aeStd.Id);
        var le = await db.GpLegalEntities.IgnoreQueryFilters().FirstAsync(e => e.CompanyId == 26 && e.CountryCode == "AE");
        db.GpEmployeePayrollProfiles.Add(new GpEmployeePayrollProfile
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 26,
            EmployeeId = 9001,
            LegalEntityId = le.Id,
            SalaryStructureId = entity.Id,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            BaseSalary = 80_000m,
            CurrencyCode = "AED",
            Status = "Active",
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            structSvcCompany26.RetireAsync(aeStd.Id, CancellationToken.None));
    }
}
