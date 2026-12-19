using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollIndiaPtHalfYearlyTests
{
    static IReadOnlyList<GlobalPayrollIndiaPtHalfYearly.PtSlab> CompanySlabs() =>
        GlobalPayrollIndiaPtHalfYearly.ParseSlabs(
            GlobalPayrollIndiaPtHalfYearly.DefaultCompanySlabsJson(),
            GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson());

    static string RatesJson() => GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson();

    [Fact]
    public void FloorInstallment_1250_Is208()
    {
        Assert.Equal(208m, GlobalPayrollIndiaPtHalfYearly.FloorInstallment(1250m));
        Assert.Equal(170m, GlobalPayrollIndiaPtHalfYearly.FloorInstallment(1025m));
        Assert.Equal(0m, GlobalPayrollIndiaPtHalfYearly.FloorInstallment(0m));
    }

    [Theory]
    [InlineData(25000, 180)]
    [InlineData(40000, 425)]
    [InlineData(55000, 930)]
    [InlineData(70000, 1025)]
    [InlineData(108000, 1250)]
    public void ResolveLiability_MatchesCompanySlabs(decimal cumulative, decimal liability)
    {
        Assert.Equal(liability, GlobalPayrollIndiaPtHalfYearly.ResolveLiability(CompanySlabs(), cumulative));
    }

    [Fact]
    public void SixMonthRun_1250_Liability_Is208x5_Plus210()
    {
        var slabs = CompanySlabs();
        var rates = RatesJson();
        GlobalPayrollIndiaPtHalfYearly.PtPeriodState? state = null;
        decimal total = 0m;

        // Apr–Aug (months 1–5): 80k PT wage → cumulative grows into 1250 slab early.
        for (var month = 4; month <= 8; month++)
        {
            var date = new DateOnly(2025, month, 1);
            var result = GlobalPayrollIndiaPtHalfYearly.Calculate(
                date, 80000m, state, slabs, ratesJson: rates);
            Assert.Equal(208m, result.MonthlyDeduction);
            Assert.Equal(1250m, result.HalfYearlyLiability);
            Assert.Equal("Installment", result.MonthAction);
            total += result.MonthlyDeduction;
            state = GlobalPayrollIndiaPtHalfYearly.ApplyResult(state, result, date);
        }

        Assert.Equal(1040m, total);

        var sep = GlobalPayrollIndiaPtHalfYearly.Calculate(
            new DateOnly(2025, 9, 1), 80000m, state, slabs, ratesJson: rates);
        Assert.Equal(210m, sep.MonthlyDeduction);
        Assert.Equal("Reconciliation", sep.MonthAction);
        Assert.Equal(0m, sep.RemainingLiabilityAfter);
        Assert.Equal(1250m, total + sep.MonthlyDeduction);
    }

    [Fact]
    public void SalaryChangeMidPeriod_RecalculatesInstallments_WithoutExcess()
    {
        var slabs = CompanySlabs();
        var rates = RatesJson();
        GlobalPayrollIndiaPtHalfYearly.PtPeriodState? state = null;

        // Apr–May at lower wage → 1025 slab (cumulative 140k after 2 months of 70k).
        for (var month = 4; month <= 5; month++)
        {
            var date = new DateOnly(2025, month, 1);
            var result = GlobalPayrollIndiaPtHalfYearly.Calculate(
                date, 70000m, state, slabs, ratesJson: rates);
            Assert.Equal(GlobalPayrollIndiaPtHalfYearly.FloorInstallment(result.HalfYearlyLiability), result.MonthlyDeduction);
            state = GlobalPayrollIndiaPtHalfYearly.ApplyResult(state, result, date);
        }

        // June onwards jump to 80k → liability rises to 1250; installments become 208, capped by remaining.
        var jun = GlobalPayrollIndiaPtHalfYearly.Calculate(
            new DateOnly(2025, 6, 1), 80000m, state, slabs, ratesJson: rates);
        Assert.Equal(1250m, jun.HalfYearlyLiability);
        Assert.Equal(208m, jun.MonthlyInstallmentBase);
        Assert.True(jun.MonthlyDeduction <= 208m);
        Assert.True(jun.AlreadyDeductedBefore + jun.MonthlyDeduction <= 1250m);
        state = GlobalPayrollIndiaPtHalfYearly.ApplyResult(state, jun, new DateOnly(2025, 6, 1));

        for (var month = 7; month <= 8; month++)
        {
            var date = new DateOnly(2025, month, 1);
            var result = GlobalPayrollIndiaPtHalfYearly.Calculate(
                date, 80000m, state, slabs, ratesJson: rates);
            Assert.True(result.MonthlyDeduction <= result.MonthlyInstallmentBase);
            state = GlobalPayrollIndiaPtHalfYearly.ApplyResult(state, result, date);
        }

        var sep = GlobalPayrollIndiaPtHalfYearly.Calculate(
            new DateOnly(2025, 9, 1), 80000m, state, slabs, ratesJson: rates);
        Assert.Equal(sep.HalfYearlyLiability - sep.AlreadyDeductedBefore, sep.MonthlyDeduction);
        Assert.Equal(0m, sep.RemainingLiabilityAfter);
        Assert.Equal(1250m, sep.AlreadyDeductedBefore + sep.MonthlyDeduction);
    }

    [Fact]
    public void DuplicateMonth_DoesNotDoubleDeduct()
    {
        var slabs = CompanySlabs();
        var rates = RatesJson();
        var aprDate = new DateOnly(2025, 4, 1);
        var first = GlobalPayrollIndiaPtHalfYearly.Calculate(aprDate, 80000m, null, slabs, ratesJson: rates);
        Assert.Equal(208m, first.MonthlyDeduction);
        var state = GlobalPayrollIndiaPtHalfYearly.ApplyResult(null, first, aprDate);

        var dup = GlobalPayrollIndiaPtHalfYearly.Calculate(aprDate, 80000m, state, slabs, ratesJson: rates);
        Assert.True(dup.IsDuplicateMonth);
        Assert.Equal(0m, dup.MonthlyDeduction);
        Assert.Equal("DuplicateSkip", dup.MonthAction);
        Assert.Equal(208m, dup.AlreadyDeductedBefore);
    }

    [Fact]
    public void ZeroWageMonth_DoesNotCreateNegativeInstallmentBeyondRemaining()
    {
        var slabs = CompanySlabs();
        var rates = RatesJson();
        var state = new GlobalPayrollIndiaPtHalfYearly.PtPeriodState(
            "2025-H1", 400000m, 1040m, 1250m, 1250m, ["2025-04", "2025-05", "2025-06", "2025-07", "2025-08"]);
        var sep = GlobalPayrollIndiaPtHalfYearly.Calculate(
            new DateOnly(2025, 9, 1), 0m, state, slabs, ratesJson: rates);
        Assert.Equal(210m, sep.MonthlyDeduction);
        Assert.Equal(0m, sep.RemainingLiabilityAfter);
    }

    [Fact]
    public void CalculateCore_IndiaPt_UsesHalfYearlyInstallment()
    {
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 40000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 20000m,
                SortOrder = 2,
            },
            new()
            {
                Code = "SPECIAL",
                Name = "Special",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 20000m,
                SortOrder = 3,
            },
        };

        var input = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 1,
                LegalEntityId = 10,
                LegalEntityPublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
                CountryCode = "IN",
                CurrencyCode = "INR",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 100,
                EmployeePublicId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
                EmployeeCode = "E001",
                BaseSalary = 80000m,
            },
            PeriodStart = new DateOnly(2025, 4, 1),
            PeriodEnd = new DateOnly(2025, 4, 30),
            AttendanceVariables = new Dictionary<string, decimal>
            {
                ["Attendance.WorkingDays"] = 30m,
                ["Attendance.PresentDays"] = 30m,
                ["Attendance.PayableDays"] = 30m,
            },
            Components = components,
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "PT-TN",
                    Name = "Tamil Nadu Professional Tax",
                    CountryCode = "IN",
                    RuleType = "PT",
                    SlabsJson = GlobalPayrollIndiaPtHalfYearly.DefaultCompanySlabsJson(),
                    RatesJson = RatesJson(),
                },
            ],
        };

        var adapters = new GlobalPayrollStatutoryAdapterResolver([new IndiaStatutoryAdapter()]);
        var coordinator = new GlobalPayrollCalculationCoordinator(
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

        var result = coordinator.CalculateCore(input);
        Assert.Empty(result.Errors);
        Assert.Equal(80000m, result.Gross);
        Assert.Equal(208m, result.TotalDeductions);
        Assert.NotNull(result.PtSnapshot);
        Assert.Equal(80000m, result.PtSnapshot!.MonthlyPtWage);
        Assert.Equal(1250m, result.PtSnapshot.HalfYearlyLiability);
        Assert.Equal(208m, result.PtSnapshot.MonthlyDeduction);
        Assert.Equal(1042m, result.PtSnapshot.RemainingLiability);
        Assert.Contains(result.Components, c => c.Code == "PT-TN" && c.Amount == 208m);
    }

    [Fact]
    public void PlaceholderAst_ValidatesAgainstCatalog()
    {
        var ast = GlobalPayrollIndiaPtHalfYearly.BuildEmployeePtAstPlaceholder();
        var validation = GlobalPayrollFormulaValidator.Validate(
            ast, GlobalPayrollFormulaVariableCatalog.GetVariableCodes("IN"), "Conditional");
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));
    }
}
