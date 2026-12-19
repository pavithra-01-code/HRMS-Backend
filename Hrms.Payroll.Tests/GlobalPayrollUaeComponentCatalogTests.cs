using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Unit & integration tests for the UAE (Dubai) Global Payroll component catalogue,
/// exact 7-category preservation, AED 80,000 fixed salary structure, employer-liability
/// isolation, statutory validation (unverified rates block publishing), duplicate prevention,
/// and India Global Payroll non-regression.
/// </summary>
public sealed class GlobalPayrollUaeComponentCatalogTests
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
    public void Catalog_DefinesExactSevenCategories_WithoutRenamingOrMerging()
    {
        string[] expected =
        [
            "Fixed Earnings",
            "Variable Earnings",
            "Reimbursements",
            "Additional Earnings",
            "Employee Deductions",
            "Statutory",
            "Employer Liabilities",
        ];

        Assert.Equal(expected, GlobalPayrollUaeComponentCatalog.ExactCategories);
        Assert.Equal(7, GlobalPayrollUaeComponentCatalog.ExactCategories.Count);
        Assert.All(
            GlobalPayrollUaeComponentCatalog.Components,
            spec => Assert.Contains(spec.Category, expected));
    }

    [Fact]
    public async Task SeedUaeCatalog_CreatesAll21Components_InExactCategories_Draft_AE_AED()
    {
        await using var db = CreateInMemoryDb(nameof(SeedUaeCatalog_CreatesAll21Components_InExactCategories_Draft_AE_AED));
        var service = new GlobalPayrollComponentService(db, new FakeScope());

        var result = await service.SeedUaeCatalogAsync(CancellationToken.None);

        Assert.Equal(22, result.TotalInCatalog);
        Assert.Equal(22, result.CreatedCount);
        Assert.Equal(0, result.SkippedCount);

        var aeRows = await service.ListAsync(
            search: null,
            category: null,
            countryCode: "AE",
            status: null,
            ct: CancellationToken.None);

        Assert.Equal(22, aeRows.Count);
        Assert.All(aeRows, row =>
        {
            Assert.Equal("Draft", row.Status);
            Assert.Equal("AED", row.CurrencyCode);
            Assert.Contains("AE", row.CountryCodes);
        });

        var byCategory = aeRows
            .GroupBy(r => r.Category)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Code).OrderBy(x => x).ToArray());

        Assert.Equal(["BASIC", "HOUSING", "OTHER", "TRANSPORT"], byCategory["Fixed Earnings"]);
        Assert.Equal(["SALES_INCENTIVE", "VARIABLE_PAY"], byCategory["Variable Earnings"]);
        Assert.Equal(["TRAVEL_REIMBURSEMENT"], byCategory["Reimbursements"]);
        Assert.Equal(["LEAVE_ENCASHMENT", "OVERTIME"], byCategory["Additional Earnings"]);
        Assert.Equal(
            ["DAMAGE_RECOVERY", "FINE", "HEALTH_COPAY", "LOAN_EMI", "LOP", "NOTICE_PERIOD_RECOVERY", "SALARY_ADVANCE", "SALARY_WITHHELD"],
            byCategory["Employee Deductions"]);
        Assert.Equal(["GCC_SOCIAL_INSURANCE", "GPSSA", "ILOE"], byCategory["Statutory"]);
        Assert.Equal(["EMPLOYER_PENSION", "EOSB_GRATUITY"], byCategory["Employer Liabilities"]);
    }

    [Fact]
    public async Task SeedUaeCatalog_ReconcilesLegacyAeHousingAndTransportIntoFixedEarnings()
    {
        await using var db = CreateInMemoryDb(nameof(SeedUaeCatalog_ReconcilesLegacyAeHousingAndTransportIntoFixedEarnings));
        var service = new GlobalPayrollComponentService(db, new FakeScope());

        // Simulate legacy AE HOUSING & TRANSPORT created earlier under "Earnings"
        await service.SaveAsync(new SaveGlobalPayrollComponentDto
        {
            Code = "HOUSING",
            Name = "Housing Allowance",
            Category = "Earnings",
            Status = "Draft",
            CountryCodes = ["AE"],
        }, CancellationToken.None);

        await service.SaveAsync(new SaveGlobalPayrollComponentDto
        {
            Code = "TRANSPORT",
            Name = "Transport Allowance",
            Category = "Earnings",
            Status = "Draft",
            CountryCodes = ["AE"],
        }, CancellationToken.None);

        var result = await service.SeedUaeCatalogAsync(CancellationToken.None);
        Assert.Equal(20, result.CreatedCount);
        Assert.Equal(2, result.SkippedCount);

        var fixedEarnings = await service.ListAsync(
            search: null,
            category: "Fixed Earnings",
            status: null,
            countryCode: "AE",
            ct: CancellationToken.None);

        Assert.Equal(4, fixedEarnings.Count);
        Assert.Contains(fixedEarnings, r => r.Code == "BASIC" && r.CurrencyCode == "AED");
        Assert.Contains(fixedEarnings, r => r.Code == "HOUSING" && r.CurrencyCode == "AED");
        Assert.Contains(fixedEarnings, r => r.Code == "TRANSPORT" && r.CurrencyCode == "AED");
        Assert.Contains(fixedEarnings, r => r.Code == "OTHER" && r.CurrencyCode == "AED");
    }

    [Fact]
    public async Task SeedUaeCatalog_IsIdempotent_AndFiltersByCategoryAndCountry()
    {
        await using var db = CreateInMemoryDb(nameof(SeedUaeCatalog_IsIdempotent_AndFiltersByCategoryAndCountry));
        var service = new GlobalPayrollComponentService(db, new FakeScope());

        var first = await service.SeedUaeCatalogAsync(CancellationToken.None);
        var second = await service.SeedUaeCatalogAsync(CancellationToken.None);

        Assert.Equal(22, first.CreatedCount);
        Assert.Equal(0, second.CreatedCount);
        Assert.Equal(22, second.SkippedCount);

        var fixedEarnings = await service.ListAsync(
            search: null,
            category: "Fixed Earnings",
            countryCode: "AE",
            status: null,
            ct: CancellationToken.None);

        Assert.Equal(4, fixedEarnings.Count);
        Assert.All(fixedEarnings, r => Assert.Equal("Fixed Earnings", r.Category));

        var employerLiabilities = await service.ListAsync(
            search: null,
            category: "Employer Liabilities",
            countryCode: "AE",
            status: null,
            ct: CancellationToken.None);

        Assert.Equal(2, employerLiabilities.Count);
        Assert.Contains(employerLiabilities, r => r.Code == "EMPLOYER_PENSION");
        Assert.Contains(employerLiabilities, r => r.Code == "EOSB_GRATUITY");
    }

    [Fact]
    public async Task DuplicatePrevention_BlocksDuplicateWithinAE_WhilePreservingIndiaBasic()
    {
        await using var db = CreateInMemoryDb(nameof(DuplicatePrevention_BlocksDuplicateWithinAE_WhilePreservingIndiaBasic));
        var service = new GlobalPayrollComponentService(db, new FakeScope());

        // Create India BASIC component first (existing India Global Payroll record)
        var indiaBasic = await service.SaveAsync(new SaveGlobalPayrollComponentDto
        {
            Code = "BASIC",
            Name = "Basic Salary (India)",
            Category = "Earnings",
            Status = "Active",
            CountryCodes = ["IN"],
            CurrencyCode = "INR",
        }, CancellationToken.None);

        // Seed UAE catalogue (also contains BASIC under AE)
        var seeded = await service.SeedUaeCatalogAsync(CancellationToken.None);
        Assert.Equal(22, seeded.CreatedCount);

        // India BASIC remains untouched (Active, INR, IN, Earnings)
        var indiaRows = await service.ListAsync(
            search: null,
            category: null,
            status: null,
            countryCode: "IN",
            ct: CancellationToken.None);
        var fetchedIndiaBasic = Assert.Single(indiaRows, r => r.Id == indiaBasic.Id);
        Assert.Equal("BASIC", fetchedIndiaBasic.Code);
        Assert.Equal("Active", fetchedIndiaBasic.Status);
        Assert.Equal("Earnings", fetchedIndiaBasic.Category);
        Assert.Equal("INR", fetchedIndiaBasic.CurrencyCode);

        // Attempting to create a second AE BASIC throws duplicate error
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveAsync(new SaveGlobalPayrollComponentDto
            {
                Code = "BASIC",
                Name = "Duplicate UAE Basic",
                Category = "Fixed Earnings",
                CountryCodes = ["AE"],
                CurrencyCode = "AED",
            }, CancellationToken.None));
    }

    [Fact]
    public void UaeSalaryStructure_Aed80000_FixedComposition_ReimbursementSeparate_EmployerLiabilitiesNeverReduceNetPay()
    {
        var coordinator = CreateCoordinator();

        var input = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 26,
                LegalEntityId = 8,
                LegalEntityPublicId = Guid.Parse("64d8645a-1703-4782-ac7d-ad84dcc97e8c"),
                CountryCode = "AE",
                CurrencyCode = "AED",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 5001,
                EmployeePublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeee5001"),
                EmployeeCode = "UAE-80K",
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
                ["Attendance.PresentDays"] = 30m,
                ["Attendance.PayableDays"] = 30m,
                ["Attendance.LopDays"] = 0m,
            },
            Components =
            [
                new GlobalPayrollResolvedComponent
                {
                    Code = "BASIC",
                    Name = "Basic Salary",
                    Category = "Fixed Earnings",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Fixed",
                    FixedAmount = 40_000m,
                    SortOrder = 10,
                },
                new GlobalPayrollResolvedComponent
                {
                    Code = "HOUSING",
                    Name = "Housing Allowance",
                    Category = "Fixed Earnings",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Fixed",
                    FixedAmount = 20_000m,
                    SortOrder = 20,
                },
                new GlobalPayrollResolvedComponent
                {
                    Code = "TRANSPORT",
                    Name = "Transport Allowance",
                    Category = "Fixed Earnings",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Fixed",
                    FixedAmount = 5_000m,
                    SortOrder = 30,
                },
                new GlobalPayrollResolvedComponent
                {
                    Code = "OTHER",
                    Name = "Other Allowance",
                    Category = "Fixed Earnings",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Fixed",
                    FixedAmount = 15_000m,
                    SortOrder = 40,
                },
                new GlobalPayrollResolvedComponent
                {
                    Code = "TRAVEL_REIMBURSEMENT",
                    Name = "Travel Reimbursement",
                    Category = "Reimbursements",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Fixed",
                    FixedAmount = 2_500m,
                    SortOrder = 50,
                },
                new GlobalPayrollResolvedComponent
                {
                    Code = "EOSB_GRATUITY",
                    Name = "End of Service Benefits (EOSB)",
                    Category = "Employer Liabilities",
                    Phase = GlobalPayrollCalculationPhase.Employer,
                    CalculationType = "Fixed",
                    FixedAmount = 2_333.33m,
                    SortOrder = 60,
                },
            ],
            StatutoryRules = [],
            Policy = new GlobalPayrollResolvedPolicy
            {
                Code = "POL-PAY-AE",
                Name = "UAE Monthly",
                NegativeNetHandling = "Warn",
            },
        };

        var result = coordinator.CalculateCore(input);

        // Fixed earnings = 40k + 20k + 5k + 15k = 80,000; Reimbursement = 2,500 (separate line)
        var fixedTotal = result.Components
            .Where(l => l.Category == "Fixed Earnings")
            .Sum(l => l.Amount);
        var reimbursementLine = Assert.Single(result.Components, l => l.Code == "TRAVEL_REIMBURSEMENT");

        Assert.Equal(80_000m, fixedTotal);
        Assert.Equal("Reimbursements", reimbursementLine.Category);
        Assert.Equal(2_500m, reimbursementLine.Amount);
        Assert.Equal(82_500m, result.Gross);

        // Employer liability (EOSB_GRATUITY = 2,333.33) is added to EmployerCost (Gross + Employer = 84,833.33) and NEVER reduces NetPay
        Assert.Equal(0m, result.TotalDeductions);
        Assert.Equal(82_500m, result.NetPay);
        Assert.Equal(84_833.33m, result.EmployerCost);
    }

    [Fact]
    public void UaeStatutoryAdapter_UnverifiedRatesBlockPublishing_AndEmployerVsEmployeeRulesAreEnforced()
    {
        var adapter = new UaeStatutoryAdapter();

        // Unverified GPSSA rule (no rates configured) must fail validation and block publishing
        var gpssaValidation = adapter.Validate(new ValidateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "GPSSA-AE",
            RuleType = "GPSSA",
        });
        Assert.False(gpssaValidation.IsValid);
        Assert.NotEmpty(gpssaValidation.Errors);

        // Unverified GCC_SOCIAL_INSURANCE must fail validation and block publishing
        var gccValidation = adapter.Validate(new ValidateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "GCC-SI-AE",
            RuleType = "GCC_SOCIAL_INSURANCE",
        });
        Assert.False(gccValidation.IsValid);
        Assert.NotEmpty(gccValidation.Errors);

        // Unverified EOSB_GRATUITY must fail validation
        var eosbUnverified = adapter.Validate(new ValidateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "EOSB-AE",
            RuleType = "EOSB_GRATUITY",
        });
        Assert.False(eosbUnverified.IsValid);

        // ILOE cannot have an employer salary deduction rate
        var iloeWithEmployer = adapter.Validate(new ValidateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "ILOE-AE",
            RuleType = "ILOE",
            EmployerRate = 1m,
        });
        Assert.False(iloeWithEmployer.IsValid);

        // ILOE simulation returns EmployerContribution == 0
        var iloeSim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "ILOE-AE",
            GrossWage = 80_000m,
            BasicWage = 40_000m,
            EmployeeRate = 0.05m,
            EmployerRate = 10m, // Must be ignored for ILOE
        });
        Assert.Equal(0m, iloeSim.EmployerContribution);

        // EMPLOYER_PENSION is strictly employer-only (EmployeeContribution == 0)
        var empPensionSim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "EMPLOYER_PENSION",
            GrossWage = 80_000m,
            BasicWage = 40_000m,
            EmployeeRate = 5m, // Must be ignored for EMPLOYER_PENSION
            EmployerRate = 12.5m,
        });
        Assert.Equal(0m, empPensionSim.EmployeeContribution);
        Assert.Equal(10_000m, empPensionSim.EmployerContribution);

        // EOSB_GRATUITY is strictly employer-only (EmployeeContribution == 0)
        var eosbSim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "EOSB_GRATUITY",
            GrossWage = 80_000m,
            BasicWage = 40_000m,
            EmployeeRate = 5m, // Must be ignored for EOSB_GRATUITY
            EmployerRate = 5.83m,
        });
        Assert.Equal(0m, eosbSim.EmployeeContribution);
        Assert.Equal(2_332m, eosbSim.EmployerContribution);
    }
}
