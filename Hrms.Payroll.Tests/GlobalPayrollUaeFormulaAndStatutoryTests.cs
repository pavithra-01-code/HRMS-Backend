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
/// Comprehensive test suite for UAE (Dubai / AE / AED) Formula Builder AST configurations (all 16 formulas),
/// Statutory & Employer Liability rules (5 rules: UAE-GPSSA, UAE-GCC-SOCIAL, UAE-ILOE, UAE-EMPLOYER-PENSION, UAE-EOSB),
/// the AED 80,000 synthetic employee scenario (UAE-TEST-001), UAE Labour Law deduction ceilings,
/// verification gating, and India V1 / Global Payroll non-regression.
/// </summary>
public sealed class GlobalPayrollUaeFormulaAndStatutoryTests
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
    public void All21UaeComponents_HaveExactFormulaOrStatutoryResolverReference_AndValidAst()
    {
        var availableVars = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");
        Assert.Equal(22, GlobalPayrollUaeComponentCatalog.Components.Count);
        Assert.Equal(17, GlobalPayrollUaeFormulaCatalog.Formulas.Count);
        Assert.Equal(5, GlobalPayrollUaeFormulaCatalog.StatutoryRules.Count);

        foreach (var comp in GlobalPayrollUaeComponentCatalog.Components)
        {
            Assert.False(string.IsNullOrWhiteSpace(comp.FormulaReference),
                $"Component {comp.Code} must have a formula or statutory resolver reference.");

            var formulaSpec = GlobalPayrollUaeFormulaCatalog.FindFormulaByComponent(comp.Code);
            var statSpec = GlobalPayrollUaeFormulaCatalog.FindStatutoryByComponent(comp.Code);
            Assert.True(formulaSpec is not null || statSpec is not null,
                $"Component {comp.Code} must map to either an AST formula or a statutory rule.");

            if (formulaSpec is not null)
            {
                Assert.Equal(formulaSpec.Code, comp.FormulaReference);
                var ast = formulaSpec.BuildAst();
                var validation = GlobalPayrollFormulaValidator.Validate(
                    ast,
                    availableVariables: availableVars,
                    formulaType: formulaSpec.FormulaType,
                    currentFormulaCode: formulaSpec.Code);
                Assert.True(validation.IsValid,
                    $"Formula {formulaSpec.Code} failed validation: {string.Join("; ", validation.Errors.Select(e => e.Message))}");
            }
            else if (statSpec is not null)
            {
                Assert.Equal(statSpec.Code, comp.FormulaReference);
            }
        }
    }

    [Fact]
    public async Task SeedUaeFormulasAndStatutoryRules_IsIdempotent_AndCreatesAll21ConfigurationsInDraft()
    {
        await using var db = CreateInMemoryDb(nameof(SeedUaeFormulasAndStatutoryRules_IsIdempotent_AndCreatesAll21ConfigurationsInDraft));
        var scope = new FakeScope();
        var compService = new GlobalPayrollComponentService(db, scope);
        var formulaService = new GlobalPayrollFormulaService(db, scope);
        var adapters = new GlobalPayrollStatutoryAdapterResolver([new UaeStatutoryAdapter()]);
        var statService = new GlobalPayrollStatutoryRuleService(db, scope, adapters);

        await compService.SeedUaeCatalogAsync(CancellationToken.None);

        var (sCreated1, sSkipped1, sCodes1) = await statService.SeedUaeStatutoryRulesAsync(CancellationToken.None);
        var (fCreated1, fSkipped1, fCodes1) = await formulaService.SeedUaeFormulasAsync(CancellationToken.None);

        Assert.Equal(29, fCreated1);
        Assert.Equal(0, fSkipped1);
        Assert.Contains("UAE_SALARY_ADVANCE", fCodes1);
        Assert.Contains("UAE_BASIC_PCT", fCodes1);
        Assert.Contains("UAE_HOUSING_PCT", fCodes1);
        Assert.Contains("TRANSPORT", fCodes1);
        Assert.Contains("UAE_OTHER_BALANCE", fCodes1);
        Assert.Contains("UAE_HEALTH_COPAY", fCodes1);
        Assert.Contains("UAE_GPSSA_OLD_EMPLOYEE", fCodes1);
        Assert.Contains("UAE_GPSSA_OLD_EMPLOYER", fCodes1);
        Assert.Contains("UAE_GPSSA_NEW_EMPLOYEE", fCodes1);
        Assert.Contains("UAE_GPSSA_NEW_EMPLOYER", fCodes1);
        Assert.Contains("UAE_GPSSA_GOVERNMENT_SUPPORT", fCodes1);
        Assert.Contains("UAE_GCC_SOCIAL_EE", fCodes1);
        Assert.Contains("UAE_ILOE_EE", fCodes1);
        Assert.Contains("UAE_EMPLOYER_PENSION", fCodes1);
        Assert.Contains("UAE_EOSB", fCodes1);

        Assert.Equal(5, sCreated1);
        Assert.Equal(0, sSkipped1);
        Assert.Equal(
            ["UAE-EMPLOYER-PENSION", "UAE-EOSB", "UAE-GCC-SOCIAL", "UAE-GPSSA", "UAE-ILOE"],
            sCodes1.OrderBy(c => c).ToArray());

        // Re-running is idempotent
        var (sCreated2, sSkipped2, _) = await statService.SeedUaeStatutoryRulesAsync(CancellationToken.None);
        var (fCreated2, fSkipped2, _) = await formulaService.SeedUaeFormulasAsync(CancellationToken.None);
        Assert.Equal(0, fCreated2);
        Assert.Equal(29, fSkipped2);
        Assert.Equal(0, sCreated2);
        Assert.Equal(5, sSkipped2);

        // Unverified Draft statutory rules must block publishing until verified=true
        var gpssaRule = Assert.Single(
            await statService.ListAsync(null, "AE", null, "GPSSA", CancellationToken.None),
            r => r.Code == "UAE-GPSSA");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            statService.PublishAsync(gpssaRule.Id, CancellationToken.None));

        // Publishing UAE_BASIC_PCT must activate AE BASIC and expose FormulaStatus="Published" without touching IN BASIC
        var indiaBasic = await compService.SaveAsync(new SaveGlobalPayrollComponentDto
        {
            Code = "BASIC",
            Name = "Basic Salary (India)",
            Category = "Earnings",
            Status = "Draft",
            CountryCodes = ["IN"],
            CurrencyCode = "INR",
        }, CancellationToken.None);

        var aeBasicFormula = Assert.Single(
            await formulaService.ListAsync(new FormulaListParams { CountryCode = "AE" }, CancellationToken.None),
            f => f.Code == "UAE_BASIC_PCT");
        await formulaService.PublishAsync(aeBasicFormula.Id, CancellationToken.None);

        var aeComponentsAfter = await compService.ListAsync(null, null, null, "AE", CancellationToken.None);
        var aeBasicAfter = Assert.Single(aeComponentsAfter, c => c.Code == "BASIC");
        Assert.Equal("Active", aeBasicAfter.Status);
        Assert.Equal("Published", aeBasicAfter.FormulaStatus);
        Assert.Equal("UAE_BASIC_PCT", aeBasicAfter.FormulaReference);

        var inComponentsAfter = await compService.ListAsync(null, null, null, "IN", CancellationToken.None);
        var inBasicAfter = Assert.Single(inComponentsAfter, c => c.Id == indiaBasic.Id);
        Assert.Equal("Draft", inBasicAfter.Status);
        Assert.Null(inBasicAfter.FormulaReference);
    }

    [Fact]
    public void UaeTest001_Aed80000_EndToEndCalculation_FixedVariableReimbursementOtLoanLop()
    {
        var coordinator = CreateCoordinator();
        var formulaByCode = GlobalPayrollUaeFormulaCatalog.Formulas
            .ToDictionary(f => f.TargetComponentCode, f => f, StringComparer.OrdinalIgnoreCase);

        GlobalPayrollResolvedComponent BuildComp(
            string code,
            GlobalPayrollCalculationPhase phase,
            int order)
        {
            var spec = GlobalPayrollUaeComponentCatalog.Components.First(c => c.Code == code);
            var fSpec = formulaByCode[code];
            return new GlobalPayrollResolvedComponent
            {
                Code = spec.Code,
                Name = spec.Name,
                Category = spec.Category,
                Phase = phase,
                CalculationType = fSpec.FormulaType,
                FormulaReference = fSpec.Code,
                FormulaAst = fSpec.BuildAst(),
                Precision = 2,
                Rounding = "HalfUp",
                SortOrder = order,
            };
        }

        // Put OTHER before BASIC intentionally to verify AST Component.* topological dependency ordering!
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
                EmployeeId = 9001,
                EmployeePublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeee9001"),
                EmployeeCode = "UAE-TEST-001",
                BaseSalary = 80_000m,
                EmploymentType = "Permanent",
                CountryCode = "AE",
                CurrencyCode = "AED",
                FieldValuesJson = """
                {
                    "ae.nationalityClass": "NonEmirati",
                    "ae.gpssaEligible": false,
                    "Salary.TransportAllowance": 5000,
                    "Input.ApprovedSalesAmount": 100000,
                    "Config.CommissionRate": 5,
                    "Input.ApprovedClaimAmount": 1800,
                    "Config.ClaimLimit": 3000,
                    "Input.ApprovedOvertimeHours": 10,
                    "Config.NormalHoursPerDay": 8,
                    "Config.OvertimeMultiplier": 1.25,
                    "Input.ApprovedEMI": 3000,
                    "Input.OutstandingLoanBalance": 18000,
                    "Input.ApprovedUnpaidDays": 2
                }
                """,
            },
            PeriodStart = new DateOnly(2026, 4, 1),
            PeriodEnd = new DateOnly(2026, 4, 30),
            AttendanceVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.WorkingDays"] = 30m,
                ["Attendance.PayableDays"] = 28m,
                ["Attendance.LopDays"] = 2m,
                ["Attendance.OvertimeHours"] = 10m,
            },
            Components =
            [
                BuildComp("OTHER", GlobalPayrollCalculationPhase.Earnings, 1),
                BuildComp("BASIC", GlobalPayrollCalculationPhase.Earnings, 2),
                BuildComp("HOUSING", GlobalPayrollCalculationPhase.Earnings, 3),
                BuildComp("TRANSPORT", GlobalPayrollCalculationPhase.Earnings, 4),
                BuildComp("SALES_INCENTIVE", GlobalPayrollCalculationPhase.Earnings, 5),
                BuildComp("TRAVEL_REIMBURSEMENT", GlobalPayrollCalculationPhase.Earnings, 6),
                BuildComp("OVERTIME", GlobalPayrollCalculationPhase.Earnings, 7),
                BuildComp("LOAN_EMI", GlobalPayrollCalculationPhase.PostTax, 10),
                BuildComp("LOP", GlobalPayrollCalculationPhase.PostTax, 11),
            ],
            StatutoryRules =
            [
                // GPSSA present on entity, but employee is NonEmirati → MUST be skipped!
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "UAE-GPSSA",
                    Name = "UAE GPSSA",
                    CountryCode = "AE",
                    RuleType = "GPSSA",
                    EmployeeRate = 11m,
                    EmployerRate = 15m,
                    WageCeiling = 70_000m,
                },
                // EOSB monthly accrual (employer-only liability → never reduces NetPay!)
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "UAE-EOSB",
                    Name = "UAE EOSB",
                    CountryCode = "AE",
                    RuleType = "EOSB_GRATUITY",
                    RatesJson = """{"scheme":"STANDARD_GRATUITY","calculationMode":"MonthlyAccrual","serviceYears":2}""",
                },
            ],
            Policy = new GlobalPayrollResolvedPolicy
            {
                Code = "POL-PAY-AE",
                Name = "UAE Monthly",
                NegativeNetHandling = "Warn",
            },
        };

        var result = coordinator.CalculateCore(input);
        Assert.Empty(result.Errors);

        // 1. Fixed Earnings = 40,000 + 20,000 + 5,000 + 15,000 = 80,000 (exact, zero duplication)
        Assert.Equal(40_000m, result.Components.Single(c => c.Code == "BASIC").Amount);
        Assert.Equal(20_000m, result.Components.Single(c => c.Code == "HOUSING").Amount);
        Assert.Equal(5_000m, result.Components.Single(c => c.Code == "TRANSPORT").Amount);
        Assert.Equal(15_000m, result.Components.Single(c => c.Code == "OTHER").Amount);
        var fixedTotal = result.Components.Where(c => c.Category == "Fixed Earnings").Sum(c => c.Amount);
        Assert.Equal(80_000m, fixedTotal);

        // 2. Variable Earnings: Sales Incentive = 100,000 * 5% = 5,000
        Assert.Equal(5_000m, result.Components.Single(c => c.Code == "SALES_INCENTIVE").Amount);

        // 3. Reimbursements: Travel = 1,800 (within 3,000 limit), separate category
        var travel = Assert.Single(result.Components, c => c.Code == "TRAVEL_REIMBURSEMENT");
        Assert.Equal("Reimbursements", travel.Category);
        Assert.Equal(1_800m, travel.Amount);

        // 4. Additional Earnings: Overtime = 40,000 / (30 * 8) * 10 * 1.25 = 2,083.33
        Assert.Equal(2_083.33m, result.Components.Single(c => c.Code == "OVERTIME").Amount);

        // 5. Deductions: Loan EMI = 3,000; LOP = 80,000 / 30 * 2 = 5,333.33 (single LOP line, no duplicate!)
        Assert.Equal(3_000m, result.Components.Single(c => c.Code == "LOAN_EMI").Amount);
        var lopLine = Assert.Single(result.Components, c => c.Code == "LOP");
        Assert.Equal(5_333.33m, lopLine.Amount);

        // 6. GPSSA skipped for NonEmirati; EOSB employer accrual does NOT reduce NetPay
        Assert.DoesNotContain(result.Components, c => c.Code.Contains("GPSSA", StringComparison.OrdinalIgnoreCase));
        var eosbEmployer = Assert.Single(result.Components, c => c.Code == "UAE-EOSB_ER");
        // DailyBasic = 40,000 / 30 = 1333.3333; MonthlyAccrual = 1333.3333 * (21/12) = 2333.33
        Assert.Equal(2_333.33m, eosbEmployer.Amount);

        Assert.Equal(88_883.33m, result.Gross);
        Assert.Equal(8_333.33m, result.TotalDeductions);
        Assert.Equal(80_550.00m, result.NetPay);
        Assert.Equal(91_216.66m, result.EmployerCost); // Gross + Employer EOSB
    }

    [Fact]
    public void UaeStatutoryAdapter_GpssaLaw57_GccIsolation_IloeTiers_EmployerPension_EosbTiers()
    {
        var adapter = new UaeStatutoryAdapter();

        // 1. GPSSA Law No. 57/2023: min AED 3,000, max AED 70,000, EE 11%, ER 15%, Gov support 2.5%
        var gpssaMaxCap = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GPSSA",
            GrossWage = 80_000m, // Must clamp to 70,000 max
            EmployeeRate = 11m,
            EmployerRate = 15m,
            WageCeiling = 70_000m,
            RatesJson = """{"minContributionSalary":3000,"maxContributionSalary":70000,"governmentSupportRate":2.5,"verified":true}""",
        });
        Assert.Equal(70_000m, gpssaMaxCap.WageBase);
        Assert.Equal(7_700m, gpssaMaxCap.EmployeeContribution);
        Assert.Equal(10_500m, gpssaMaxCap.EmployerContribution);
        // Government support 2.5% applies ONLY to qualifying private-sector contribution salaries < AED 20,000
        Assert.Contains(gpssaMaxCap.Notes, n => n.Contains("not applicable", StringComparison.OrdinalIgnoreCase));

        var gpssaBelow20k = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GPSSA",
            GrossWage = 18_000m,
            EmployeeRate = 11m,
            EmployerRate = 15m,
            WageCeiling = 70_000m,
            UaeSector = "Private",
            RatesJson = """{"minContributionSalary":3000,"maxContributionSalary":70000,"governmentSupportRate":2.5,"governmentSupportMaxSalary":20000,"verified":true}""",
        });
        Assert.Equal(18_000m, gpssaBelow20k.WageBase);
        Assert.Equal(1_980m, gpssaBelow20k.EmployeeContribution);
        Assert.Equal(2_700m, gpssaBelow20k.EmployerContribution);
        Assert.Contains(gpssaBelow20k.Notes, n => n.Contains("450.00")); // 2.5% of 18,000

        var gpssaMinFloor = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GPSSA",
            GrossWage = 2_000m, // Must clamp up to 3,000 min
            EmployeeRate = 11m,
            EmployerRate = 15m,
            RatesJson = """{"minContributionSalary":3000,"maxContributionSalary":70000,"verified":true}""",
        });
        Assert.Equal(3_000m, gpssaMinFloor.WageBase);
        Assert.Equal(330m, gpssaMinFloor.EmployeeContribution);
        Assert.Equal(450m, gpssaMinFloor.EmployerContribution);

        // 2. GCC Social Insurance never falls back to GPSSA when unconfigured
        var gccUnconfigured = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GCC-SOCIAL",
            GrossWage = 30_000m,
        });
        Assert.Equal(0m, gccUnconfigured.EmployeeContribution);
        Assert.Equal(0m, gccUnconfigured.EmployerContribution);

        // 3. ILOE published tiers: Basic <= 16,000 => AED 5 (+5% VAT = 5.25); Basic > 16,000 => AED 10 (+5% VAT = 10.50); Employer = 0
        var iloeRates = """{"categoryAThresholdBasic":16000,"categoryAMonthlyBeforeVat":5,"categoryBMonthlyBeforeVat":10,"vatRatePercent":5,"applyVat":true,"verified":true}""";
        var iloeCatA = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-ILOE",
            GrossWage = 16_000m,
            BasicWage = 12_000m,
            RatesJson = iloeRates,
        });
        Assert.Equal(5.25m, iloeCatA.EmployeeContribution);
        Assert.Equal(0m, iloeCatA.EmployerContribution);

        var iloeCatB = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-ILOE",
            GrossWage = 80_000m,
            BasicWage = 40_000m,
            RatesJson = iloeRates,
        });
        Assert.Equal(10.50m, iloeCatB.EmployeeContribution);
        Assert.Equal(0m, iloeCatB.EmployerContribution);

        // 4. Employer Pension strictly employer-only (EmployeeContribution = 0)
        var empPension = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-EMPLOYER-PENSION",
            GrossWage = 80_000m,
            EmployerRate = 15m,
            WageCeiling = 70_000m,
            RatesJson = """{"governmentSupportRate":2.5,"verified":true}""",
        });
        Assert.Equal(0m, empPension.EmployeeContribution);
        Assert.Equal(10_500m, empPension.EmployerContribution);

        // 5. EOSB Gratuity: < 1 yr = 0; 3 yrs = 21d/yr; 7 yrs = 5*21d + 2*30d; unpaid absence excluded; 2-year cap; Employer-only
        Assert.Equal(0m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 0.8m, 0m));
        // 3 yrs: (40,000 / 30) * 21 * 3 = 84,000
        Assert.Equal(84_000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 3m, 0m));
        // 3 yrs with 0.5 yr unpaid absence => 2.5 eligible yrs: (40,000 / 30) * 21 * 2.5 = 70,000
        Assert.Equal(70_000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 3m, 0.5m));
        // 7 yrs: (40,000 / 30) * (5*21 + 2*30) = 1333.3333 * 165 = 220,000
        Assert.Equal(220_000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 7m, 0m));
        // 30 yrs capped at 2 years' basic (24 * 40,000 = 960,000)
        Assert.Equal(960_000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 30m, 0m));
        // Monthly accrual mode (> 5 yrs uses 30/12 days/mo): (40,000 / 30) * 2.5 = 3,333.33
        Assert.Equal(3_333.33m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosbWithAbsence(40_000m, 6m, 0m, isMonthlyAccrualMode: true));
    }

    [Fact]
    public void UaeDeductionSafety_Fine5Pct_Damage5Day_Combined50Pct_WithheldTracking_MultiCategoryOt()
    {
        // 1. Multi-category overtime: Normal 4h @ 1.25x, Night 2h @ 1.50x, RestDay 4h @ 1.50x, Holiday 2h @ 2.50x
        // Hourly basic = 40,000 / 240 = 166.6667; Weighted hours = 5 + 3 + 6 + 5 = 19h => 3,166.67
        var ot = GlobalPayrollUaeCalculationSupport.ComputeMultiCategoryOvertime(
            monthlyBasic: 40_000m,
            normalHoursPerDay: 8m,
            normalHours: 4m,
            normalMultiplier: 1.25m,
            nightHours: 2m,
            nightMultiplier: 1.50m,
            restDayHours: 4m,
            restDayMultiplier: 1.50m,
            publicHolidayHours: 2m,
            publicHolidayMultiplier: 2.50m);
        Assert.Equal(3_166.67m, ot);

        // 2. Disciplinary fine 5% monthly cap (5% of 80,000 = 4,000)
        Assert.False(GlobalPayrollUaeCalculationSupport.TryValidateDisciplinaryFine(5_000m, 80_000m, out var fineCap, out _));
        Assert.Equal(4_000m, fineCap);
        Assert.True(GlobalPayrollUaeCalculationSupport.TryValidateDisciplinaryFine(3_500m, 80_000m, out _, out _));

        // 3. Damage recovery 5-day wage cap (80,000 / 30 * 5 = 13,333.33) + court authorization exception
        Assert.False(GlobalPayrollUaeCalculationSupport.TryValidateDamageRecovery(15_000m, 80_000m, courtAuthorisedAboveCap: false, out var dmgCap, out _));
        Assert.Equal(13_333.33m, dmgCap);
        Assert.True(GlobalPayrollUaeCalculationSupport.TryValidateDamageRecovery(15_000m, 80_000m, courtAuthorisedAboveCap: true, out _, out _));

        // 4. Combined 50% deduction ceiling (50% of 80,000 = 40,000) + explicit legal exception
        Assert.False(GlobalPayrollUaeCalculationSupport.ValidateCombinedDeductionCeiling(80_000m, 45_000m, hasExplicitLegalException: false, out var maxCap, out _));
        Assert.Equal(40_000m, maxCap);
        Assert.True(GlobalPayrollUaeCalculationSupport.ValidateCombinedDeductionCeiling(80_000m, 45_000m, hasExplicitLegalException: true, out _, out _));

        // 5. Withheld salary tracked separately with release tracking (never permanent deduction)
        var held = new GlobalPayrollUaeCalculationSupport.WithheldSalaryTracking(
            WithheldAmount: 10_000m,
            Reason: "Pending clearance",
            IsApproved: true,
            WithholdingDate: new DateOnly(2026, 4, 30),
            ReleaseDate: new DateOnly(2026, 5, 15),
            AmountReleased: 6_000m);
        Assert.Equal(4_000m, held.PendingReleaseAmount);
    }

    [Fact]
    public void UaeStatutoryFormulas_AllFiveValidateAndEvaluateAccurately()
    {
        Assert.Equal(9, GlobalPayrollUaeFormulaCatalog.StatutoryFormulas.Count);

        var allowed = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");

        foreach (var spec in GlobalPayrollUaeFormulaCatalog.StatutoryFormulas)
        {
            var ast = spec.BuildAst();
            var validation = GlobalPayrollFormulaValidator.Validate(ast, allowed, spec.FormulaType);
            Assert.True(
                validation.IsValid,
                $"Statutory formula {spec.Code} failed validation: {string.Join("; ", validation.Errors.Select(e => e.Message))}");
        }

        var byCode = GlobalPayrollUaeFormulaCatalog.StatutoryFormulas
            .ToDictionary(f => f.Code, StringComparer.OrdinalIgnoreCase);

        decimal Eval(string code, Dictionary<string, decimal> ctx)
        {
            var r = GlobalPayrollFormulaEvaluator.Evaluate(byCode[code].BuildAst(), ctx, 2, "HalfUp");
            Assert.True(r.Success, $"{code} failed: {r.Error}");
            return r.Value!.Value.AsDecimal();
        }

        // 1a. GPSSA Old Scheme (AED 80,000 -> capped 50,000; EE 5%=2,500; ER 12.5%=6,250; Gov 2.5%=1,250)
        Assert.Equal(2_500m, Eval("UAE_GPSSA_OLD_EMPLOYEE", new()
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
            ["Config.GPSSA.WageFloor"] = 0m,
            ["Config.GPSSA.WageCeiling"] = 50_000m,
            ["Config.GPSSA.EmployeeRate"] = 5m,
        }));
        Assert.Equal(6_250m, Eval("UAE_GPSSA_OLD_EMPLOYER", new()
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
            ["Config.GPSSA.WageFloor"] = 0m,
            ["Config.GPSSA.WageCeiling"] = 50_000m,
            ["Config.GPSSA.EmployerRate"] = 12.5m,
        }));
        Assert.Equal(1_250m, Eval("UAE_GPSSA_GOVERNMENT_SUPPORT", new()
        {
            ["Config.GPSSA.ContributionSalary"] = 50_000m,
            ["Config.GPSSA.GovernmentSupportRate"] = 2.5m,
            ["Config.GPSSA.GovernmentSupportMaxSalary"] = 0m,
            ["Config.GPSSA.GovernmentSupportEligible"] = 1m,
        }));

        // 1b. GPSSA New Scheme (AED 80,000 -> capped 70,000; EE 11%=7,700; ER 15%=10,500; Gov threshold 20,000 => 0)
        Assert.Equal(7_700m, Eval("UAE_GPSSA_NEW_EMPLOYEE", new()
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
            ["Config.GPSSA.WageFloor"] = 3_000m,
            ["Config.GPSSA.WageCeiling"] = 70_000m,
            ["Config.GPSSA.EmployeeRate"] = 11m,
        }));
        Assert.Equal(10_500m, Eval("UAE_GPSSA_NEW_EMPLOYER", new()
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
            ["Config.GPSSA.WageFloor"] = 3_000m,
            ["Config.GPSSA.WageCeiling"] = 70_000m,
            ["Config.GPSSA.EmployerRate"] = 15m,
        }));
        Assert.Equal(0m, Eval("UAE_GPSSA_GOVERNMENT_SUPPORT", new()
        {
            ["Config.GPSSA.ContributionSalary"] = 70_000m,
            ["Config.GPSSA.GovernmentSupportRate"] = 2.5m,
            ["Config.GPSSA.GovernmentSupportMaxSalary"] = 20_000m,
            ["Config.GPSSA.GovernmentSupportEligible"] = 1m,
        }));

        // 2. UAE_GCC_SOCIAL_EE: Min(50,000, 45,000) * 9 / 100 = 4,050
        Assert.Equal(4_050m, Eval("UAE_GCC_SOCIAL_EE", new()
        {
            ["Salary.ContributionAccountSalary"] = 50_000m,
            ["Config.GCC.WageCeiling"] = 45_000m,
            ["Config.GCC.EmployeeRate"] = 9m,
        }));

        // 3. UAE_ILOE_EE: Basic <= 16,000 => 5.25; Basic > 16,000 => 10.50; unauthorized => 0
        Assert.Equal(5.25m, Eval("UAE_ILOE_EE", new()
        {
            ["Input.IloePayrollDeductionAuthorized"] = 1m,
            ["Salary.Basic"] = 12_000m,
            ["Config.ILOE.CategoryAThreshold"] = 16_000m,
            ["Config.ILOE.CategoryAPremium"] = 5m,
            ["Config.ILOE.CategoryBPremium"] = 10m,
            ["Config.ILOE.VatRate"] = 5m,
        }));
        Assert.Equal(10.50m, Eval("UAE_ILOE_EE", new()
        {
            ["Input.IloePayrollDeductionAuthorized"] = 1m,
            ["Salary.Basic"] = 25_000m,
            ["Config.ILOE.CategoryAThreshold"] = 16_000m,
            ["Config.ILOE.CategoryAPremium"] = 5m,
            ["Config.ILOE.CategoryBPremium"] = 10m,
            ["Config.ILOE.VatRate"] = 5m,
        }));
        Assert.Equal(0m, Eval("UAE_ILOE_EE", new()
        {
            ["Input.IloePayrollDeductionAuthorized"] = 0m,
            ["Salary.Basic"] = 25_000m,
            ["Config.ILOE.CategoryAThreshold"] = 16_000m,
            ["Config.ILOE.CategoryAPremium"] = 5m,
            ["Config.ILOE.CategoryBPremium"] = 10m,
            ["Config.ILOE.VatRate"] = 5m,
        }));

        // 4. UAE_EMPLOYER_PENSION: clamped 3,000..70,000 * 15 / 100 = 10,500
        Assert.Equal(10_500m, Eval("UAE_EMPLOYER_PENSION", new()
        {
            ["Salary.ContributionAccountSalary"] = 80_000m,
            ["Config.Pension.WageFloor"] = 3_000m,
            ["Config.Pension.WageCeiling"] = 70_000m,
            ["Config.Pension.EmployerRate"] = 15m,
        }));

        // 5. UAE_EOSB: <1y=0; 7y=(40k/30)*(5*21+2*30)=220,000; 30y capped at 24*40k=960,000
        Assert.Equal(0m, Eval("UAE_EOSB", new()
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.EligibleServiceYears"] = 0.75m,
        }));
        Assert.Equal(220_000m, Eval("UAE_EOSB", new()
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.EligibleServiceYears"] = 7m,
        }));
        Assert.Equal(960_000m, Eval("UAE_EOSB", new()
        {
            ["Salary.Basic"] = 40_000m,
            ["Employee.EligibleServiceYears"] = 30m,
        }));
    }

    [Fact]
    public void UaeEosb_Aed80000TestCase_PartialYears_UnpaidAbsence_TwoYearCap_TerminationBoundaries()
    {
        var allowed = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");
        Assert.Contains("Salary.Basic", allowed);
        Assert.Contains("Employee.ServiceDays", allowed);
        Assert.Contains("Employee.EligibleServiceYears", allowed);
        Assert.Contains("Employee.UnpaidAbsenceDays", allowed);
        Assert.Contains("Payroll.TerminationDate", allowed);

        var ast = GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst();
        var validation = GlobalPayrollFormulaValidator.Validate(ast, allowed, "Conditional");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));

        decimal EvalEosb(decimal basic, decimal eligibleYears)
        {
            var res = GlobalPayrollFormulaEvaluator.Evaluate(
                ast,
                new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Salary.Basic"] = basic,
                    ["Employee.EligibleServiceYears"] = eligibleYears,
                },
                precision: 2,
                rounding: "HalfUp");
            Assert.True(res.Success, res.Error);
            return res.Value!.Value.AsDecimal();
        }

        // AED 80,000 Gross / AED 40,000 Basic / Daily Basic = 1,333.3333...
        Assert.Equal(0m, EvalEosb(40_000m, 0.5m));        // 6 months => AED 0
        Assert.Equal(28_000m, EvalEosb(40_000m, 1m));     // 1 year   => AED 28,000
        Assert.Equal(56_000m, EvalEosb(40_000m, 2m));     // 2 years  => AED 56,000
        Assert.Equal(140_000m, EvalEosb(40_000m, 5m));    // 5 years  => AED 140,000
        Assert.Equal(180_000m, EvalEosb(40_000m, 6m));    // 6 years  => AED 180,000

        // Partial service years (unrounded)
        Assert.Equal(70_000m, EvalEosb(40_000m, 2.5m));   // 2.5 yrs  => (40,000/30)*(21*2.5) = 70,000
        Assert.Equal(160_000m, EvalEosb(40_000m, 5.5m));  // 5.5 yrs  => (40,000/30)*(21*5 + 30*0.5) = 160,000

        // Two-year basic wage cap (24 * 40,000 = 960,000)
        Assert.Equal(960_000m, EvalEosb(40_000m, 30m));

        // Unpaid absence exclusion + termination-date boundary tests via SeedUaeEosbContext
        var ctx364 = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.Basic"] = 40_000m };
        GlobalPayrollUaeCalculationSupport.SeedUaeEosbContext(
            ctx364,
            new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 101,
                BaseSalary = 80_000m,
                FieldValuesJson = """{"ae.serviceStartDate":"2025-05-01","Payroll.TerminationDate":"2026-04-30"}""",
            },
            new DateOnly(2026, 4, 30));
        Assert.Equal(364m, ctx364["Employee.ServiceDays"]);
        Assert.Equal(0m, GlobalPayrollFormulaEvaluator.Evaluate(ast, ctx364, 2, "HalfUp").Value!.Value.AsDecimal());

        var ctx365 = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.Basic"] = 40_000m };
        GlobalPayrollUaeCalculationSupport.SeedUaeEosbContext(
            ctx365,
            new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 102,
                BaseSalary = 80_000m,
                FieldValuesJson = """{"ae.serviceStartDate":"2025-05-01","Payroll.TerminationDate":"2026-05-01"}""",
            },
            new DateOnly(2026, 5, 31));
        Assert.Equal(365m, ctx365["Employee.ServiceDays"]);
        Assert.Equal(28_000m, GlobalPayrollFormulaEvaluator.Evaluate(ast, ctx365, 2, "HalfUp").Value!.Value.AsDecimal());

        // Unpaid absence pulls 400 service days below 1-year threshold (400 - 50 = 350 days < 365 => AED 0)
        var ctxUnpaidBelow1 = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.Basic"] = 40_000m };
        GlobalPayrollUaeCalculationSupport.SeedUaeEosbContext(
            ctxUnpaidBelow1,
            new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 103,
                BaseSalary = 80_000m,
                FieldValuesJson = """{"Employee.ServiceDays":400,"Employee.UnpaidAbsenceDays":50}""",
            },
            new DateOnly(2026, 5, 31));
        Assert.Equal(0m, GlobalPayrollFormulaEvaluator.Evaluate(ast, ctxUnpaidBelow1, 2, "HalfUp").Value!.Value.AsDecimal());

        // Unpaid absence reduces 3 years (1095d) by 0.5 year (182.5d) => 2.5 eligible years => AED 70,000
        var ctxUnpaidPartial = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["Salary.Basic"] = 40_000m };
        GlobalPayrollUaeCalculationSupport.SeedUaeEosbContext(
            ctxUnpaidPartial,
            new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 104,
                BaseSalary = 80_000m,
                FieldValuesJson = """{"Employee.ServiceDays":1095,"Employee.UnpaidAbsenceDays":182.5}""",
            },
            new DateOnly(2026, 5, 31));
        Assert.Equal(70_000m, GlobalPayrollFormulaEvaluator.Evaluate(ast, ctxUnpaidPartial, 2, "HalfUp").Value!.Value.AsDecimal());

        // Alternative savings scheme does not apply standard gratuity formula (Employee = 0)
        var adapter = new UaeStatutoryAdapter();
        var altSavings = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-EOSB",
            GrossWage = 80_000m,
            BasicWage = 40_000m,
            RatesJson = """{"scheme":"ALTERNATIVE_SAVINGS","savingsContributionRate":5.83,"verified":true}""",
        });
        Assert.Equal(0m, altSavings.EmployeeContribution);
        Assert.Equal(2_332m, altSavings.EmployerContribution);
    }

    [Fact]
    public void UaeStatutoryAdapter_SchemeSelection_GccNationality_IloeAuth_And_EosbCap()
    {
        var adapter = new UaeStatutoryAdapter();
        var gpssaSpec = GlobalPayrollUaeFormulaCatalog.StatutoryRules.First(r => r.Code == "UAE-GPSSA");

        // 1a. AED 80,000 Old Scheme (Law 7/1999): Contribution=50,000; EE=2,500; ER=6,250; GovSupport=1,250
        var oldSchemeRes = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GPSSA",
            GrossWage = 80_000m,
            UaeFirstTimeContributorDate = new DateOnly(2020, 1, 15),
            UaeSector = "Private",
            UaeGovernmentSupportEligible = true,
            RatesJson = gpssaSpec.RatesJson,
        });
        Assert.Equal(50_000m, oldSchemeRes.WageBase);
        Assert.Equal(2_500m, oldSchemeRes.EmployeeContribution);
        Assert.Equal(6_250m, oldSchemeRes.EmployerContribution);
        Assert.Equal(1_250m, oldSchemeRes.GovernmentSupportContribution);
        Assert.Contains(oldSchemeRes.Notes, n => n.Contains("OLD_LAW_7_1999"));

        // 1b. AED 80,000 New Scheme (Law 57/2023): Contribution=70,000; EE=7,700; ER=10,500; GovSupport=0 (>= 20,000)
        var newSchemeRes = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GPSSA",
            GrossWage = 80_000m,
            UaeFirstTimeContributorDate = new DateOnly(2024, 2, 1),
            UaeSector = "Private",
            UaeGovernmentSupportEligible = true,
            RatesJson = gpssaSpec.RatesJson,
        });
        Assert.Equal(70_000m, newSchemeRes.WageBase);
        Assert.Equal(7_700m, newSchemeRes.EmployeeContribution);
        Assert.Equal(10_500m, newSchemeRes.EmployerContribution);
        Assert.Equal(0m, newSchemeRes.GovernmentSupportContribution);
        Assert.Contains(newSchemeRes.Notes, n => n.Contains("NEW_LAW_57_2023"));

        // 1c. Automatic scheme selection uses insured-member history, NOT current employer joining date
        var ctxOldByHistory = GlobalPayrollUaeCalculationSupport.BuildUaeStatutoryEmployeeContext(
            new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 201,
                BaseSalary = 80_000m,
                FieldValuesJson = """{"ae.nationality":"AE","employee.joiningDate":"2025-01-01","ae.insuredMemberHistory":"PriorInsured"}""",
            },
            new DateOnly(2026, 4, 30));
        Assert.Equal("OLD_LAW_7_1999", ctxOldByHistory.UaeGpssaScheme);

        // 2. GCC Social Insurance resolves per home-country nationality (SA vs unconfigured KW)
        var gccRatesJson = """{"homeCountrySchemes":{"SA":{"schemeName":"GOSI","employeeRate":9,"employerRate":11,"maxContributionSalary":45000},"KW":{"schemeName":"PIFSS","employeeRate":null,"employerRate":null}},"verified":true}""";
        var gccSaudi = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GCC-SOCIAL",
            GrossWage = 50_000m,
            EmployeeNationality = "SA",
            RatesJson = gccRatesJson,
        });
        Assert.Equal(45_000m, gccSaudi.WageBase);
        Assert.Equal(4_050m, gccSaudi.EmployeeContribution);
        Assert.Equal(4_950m, gccSaudi.EmployerContribution);

        var gccKuwait = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-GCC-SOCIAL",
            GrossWage = 50_000m,
            EmployeeNationality = "KW",
            RatesJson = gccRatesJson,
        });
        Assert.Equal(0m, gccKuwait.EmployeeContribution);
        Assert.Equal(0m, gccKuwait.EmployerContribution);

        // 3. ILOE skipped when payroll deduction is not authorized
        var iloeUnauthorized = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-ILOE",
            GrossWage = 20_000m,
            BasicWage = 12_000m,
            UaeIloePayrollDeductionAuthorized = false,
            RatesJson = GlobalPayrollUaeFormulaCatalog.StatutoryRules.First(r => r.Code == "UAE-ILOE").RatesJson,
        });
        Assert.Equal(0m, iloeUnauthorized.EmployeeContribution);
        Assert.Equal(0m, iloeUnauthorized.EmployerContribution);

        // 4. Employer Pension uses GCC home-country employer rate for SA national (Employee = 0)
        var gccEmpPension = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-EMPLOYER-PENSION",
            GrossWage = 50_000m,
            EmployeeNationality = "SA",
            RatesJson = gccRatesJson,
        });
        Assert.Equal(0m, gccEmpPension.EmployeeContribution);
        Assert.Equal(4_950m, gccEmpPension.EmployerContribution);

        // 5. EOSB MonthlyAccrual respects 2-year cap against previousAccruedEosb; Employee = 0
        var eosbAtCap = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "AE",
            RuleCode = "UAE-EOSB",
            GrossWage = 40_000m,
            BasicWage = 20_000m, // 2-year cap = 480,000
            UaeServiceYears = 10m,
            UaePreviousAccruedEosb = 479_500m, // only 500 headroom left
            UaeEosbCalculationMode = "MonthlyAccrual",
            RatesJson = GlobalPayrollUaeFormulaCatalog.StatutoryRules.First(r => r.Code == "UAE-EOSB").RatesJson,
        });
        Assert.Equal(0m, eosbAtCap.EmployeeContribution);
        Assert.Equal(500m, eosbAtCap.EmployerContribution);
    }

    [Fact]
    public void UaeEmployeeDeductions_Aed80000_AllSevenScenarios_And_SafetyGuards()
    {
        var allowed = GlobalPayrollFormulaVariableCatalog.GetVariableCodes("AE");
        string[] requiredVars =
        [
            "Salary.MonthlyGross",
            "Salary.Basic",
            "Salary.LastMonthlyWage",
            "Input.ApprovedAdvanceInstalment",
            "Input.OutstandingAdvanceBalance",
            "Input.ApprovedEMI",
            "Input.OutstandingLoanBalance",
            "Input.ApprovedFineAmount",
            "Input.ApprovedDamageRecovery",
            "Input.ApprovedUnpaidDays",
            "Input.UnservedNoticeDays",
            "Input.EligibleMedicalBill",
            "Input.CopayPercentage",
            "Config.PayrollDivisor",
            "Config.MonthlyFineLimit",
            "Config.MonthlyDamageLimit",
            "Config.EmployeeCopayLimit",
        ];
        foreach (var v in requiredVars)
            Assert.Contains(v, allowed);

        var byCode = GlobalPayrollUaeFormulaCatalog.Formulas
            .ToDictionary(f => f.Code, StringComparer.OrdinalIgnoreCase);

        decimal Eval(string code, Dictionary<string, decimal> ctx)
        {
            var spec = byCode[code];
            var ast = spec.BuildAst();
            var val = GlobalPayrollFormulaValidator.Validate(ast, allowed, spec.FormulaType);
            Assert.True(val.IsValid, $"{code} invalid: {string.Join("; ", val.Errors.Select(e => e.Message))}");
            var r = GlobalPayrollFormulaEvaluator.Evaluate(ast, ctx, 2, "HalfUp");
            Assert.True(r.Success, $"{code} failed: {r.Error}");
            return r.Value!.Value.AsDecimal();
        }

        // 1. Salary Advance: AED 10,000 / 5 instalments => AED 2,000 (capped by balance when balance < instalment)
        Assert.Equal(2_000m, Eval("UAE_SALARY_ADVANCE", new()
        {
            ["Input.ApprovedAdvanceInstalment"] = 2_000m,
            ["Input.OutstandingAdvanceBalance"] = 10_000m,
        }));
        Assert.Equal(1_200m, Eval("UAE_SALARY_ADVANCE", new()
        {
            ["Input.ApprovedAdvanceInstalment"] = 2_000m,
            ["Input.OutstandingAdvanceBalance"] = 1_200m,
        }));

        // 2. Loan EMI: AED 60,000 / 12 months => AED 5,000 (capped by balance)
        Assert.Equal(5_000m, Eval("UAE_LOAN_EMI", new()
        {
            ["Input.ApprovedEMI"] = 5_000m,
            ["Input.OutstandingLoanBalance"] = 60_000m,
        }));
        Assert.Equal(3_500m, Eval("UAE_LOAN_EMI", new()
        {
            ["Input.ApprovedEMI"] = 5_000m,
            ["Input.OutstandingLoanBalance"] = 3_500m,
        }));

        // 3. Fine: Approved AED 1,000 (5% of 80,000 = 4,000) => AED 1,000; over-limit capped at 4,000
        Assert.Equal(1_000m, Eval("UAE_FINE", new()
        {
            ["Input.ApprovedFineAmount"] = 1_000m,
            ["Config.MonthlyFineLimit"] = 4_000m,
        }));
        Assert.Equal(4_000m, Eval("UAE_FINE", new()
        {
            ["Input.ApprovedFineAmount"] = 6_000m,
            ["Config.MonthlyFineLimit"] = 4_000m,
        }));

        // 4. Damage Recovery: AED 20,000; five-days-wage monthly limit (80,000/30*5 = 13,333.33) => AED 13,333.33
        Assert.Equal(13_333.33m, Eval("UAE_DAMAGE_RECOVERY", new()
        {
            ["Input.ApprovedDamageRecovery"] = 20_000m,
            ["Config.MonthlyDamageLimit"] = 13_333.33m,
        }));

        // 5. LOP: 2 unpaid days on AED 80,000 / 30 divisor => AED 5,333.33
        Assert.Equal(5_333.33m, Eval("UAE_LOP", new()
        {
            ["Salary.MonthlyGross"] = 80_000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.ApprovedUnpaidDays"] = 2m,
        }));

        // 6. Notice Period Recovery: 30 unserved days on AED 80,000 / 30 divisor => AED 80,000
        Assert.Equal(80_000m, Eval("UAE_NOTICE_RECOVERY", new()
        {
            ["Salary.LastMonthlyWage"] = 80_000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.UnservedNoticeDays"] = 30m,
        }));

        // 7. Health Copay: AED 2,000 bill * 20% (limit 1,000) => AED 400
        Assert.Equal(400m, Eval("UAE_HEALTH_COPAY", new()
        {
            ["Input.EligibleMedicalBill"] = 2_000m,
            ["Input.CopayPercentage"] = 20m,
            ["Config.EmployeeCopayLimit"] = 1_000m,
        }));
    }
}
