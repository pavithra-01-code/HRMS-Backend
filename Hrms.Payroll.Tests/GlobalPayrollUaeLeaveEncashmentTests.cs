using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeLeaveEncashmentTests
{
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

    static GlobalPayrollUaeFormulaCatalog.UaeFormulaSpec LeaveEncashmentCatalogDef() =>
        GlobalPayrollUaeFormulaCatalog.Formulas.Single(f => f.Code == "UAE_LEAVE_ENCASHMENT");

    [Fact]
    public void CatalogFormula_ValidatesForUae_AndUsesConfigurableDailyWageDivisor()
    {
        var def = LeaveEncashmentCatalogDef();
        Assert.Equal("LEAVE_ENCASHMENT", def.TargetComponentCode);
        Assert.Equal(GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, def.ExactCategory);
        Assert.Equal(
            "IF (Input.EligibleUnusedLeaveDays > 0) THEN ((Salary.Basic / Config.DailyWageDivisor) * Input.EligibleUnusedLeaveDays) ELSE 0",
            def.ExpressionPreview);

        var ast = def.BuildAst();
        var allowed = GlobalPayrollFormulaVariableCatalog.GetVariables("AE")
            .Select(v => v.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("Config.DailyWageDivisor", allowed);
        Assert.Contains("Input.EligibleUnusedLeaveDays", allowed);
        Assert.Contains("Proration.Factor", allowed);

        var validation = GlobalPayrollFormulaValidator.Validate(ast, allowed, def.FormulaType);
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors.Select(e => e.Message)));
    }

    [Fact]
    public void AstEvaluator_Basic40000_Divisor30_10Days_Returns13333Point33()
    {
        var ast = LeaveEncashmentCatalogDef().BuildAst();
        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Salary.Basic"] = 40_000m,
                ["Config.DailyWageDivisor"] = 30m,
                ["Input.EligibleUnusedLeaveDays"] = 10m,
            },
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success, eval.Error);
        Assert.Equal(13_333.33m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void AstEvaluator_ZeroDays_ReturnsZero_AndCustomDivisor26Works()
    {
        var ast = LeaveEncashmentCatalogDef().BuildAst();

        var zeroEval = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Salary.Basic"] = 40_000m,
                ["Config.DailyWageDivisor"] = 30m,
                ["Input.EligibleUnusedLeaveDays"] = 0m,
            });
        Assert.True(zeroEval.Success);
        Assert.Equal(0m, zeroEval.Value!.Value.AsDecimal());

        var customDivisor = GlobalPayrollFormulaEvaluator.Evaluate(
            ast,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Salary.Basic"] = 26_000m,
                ["Config.DailyWageDivisor"] = 26m,
                ["Input.EligibleUnusedLeaveDays"] = 5m,
            });
        Assert.True(customDivisor.Success);
        Assert.Equal(5_000m, customDivisor.Value!.Value.AsDecimal());
    }

    [Fact]
    public void CalculateCore_IncludesLeaveEncashmentInGrossNetAndRegister_WithoutDoubleProration()
    {
        var coordinator = CreateCoordinator();
        var encashDef = LeaveEncashmentCatalogDef();

        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic Salary",
                Category = GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 40_000m,
                SortOrder = 10,
            },
            new()
            {
                Code = "LEAVE_ENCASHMENT",
                Name = "Leave Encashment",
                Category = GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings,
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                FormulaReference = encashDef.Code,
                FormulaAst = encashDef.BuildAst(),
                SortOrder = 80,
            },
        };

        var input = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 9,
                CountryCode = "AE",
                CurrencyCode = "AED",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 101,
                EmployeePublicId = Guid.NewGuid(),
                EmployeeCode = "UAE-DEMO-001",
                BaseSalary = 40_000m,
                CountryCode = "AE",
            },
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            AttendanceVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.WorkingDays"] = 30m,
                ["Attendance.PayableDays"] = 30m,
                ["Attendance.LopDays"] = 0m,
            },
            Components = components,
            LeaveEncashmentContext = new GlobalPayrollLeaveEncashmentContext(
                ApprovedEncashmentDays: 10m,
                EligibleUnusedLeaveBalance: 15m,
                AlreadyPaidEncashmentDaysInYear: 0m,
                AlreadyPaidInCurrentPeriod: false,
                ApprovedEncashmentIds: [1]),
        };

        var result = coordinator.CalculateCore(input);
        Assert.Empty(result.Errors);

        var line = Assert.Single(result.Components, c => c.Code == "LEAVE_ENCASHMENT");
        Assert.Equal(GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, line.Category);
        Assert.Equal("Earnings", line.Phase);
        Assert.Equal(13_333.33m, line.Amount);

        // Gross & Net both include Leave Encashment (40,000 + 13,333.33 = 53,333.33)
        Assert.Equal(53_333.33m, result.Gross);
        Assert.Equal(53_333.33m, result.NetPay);
        Assert.Equal(53_333.33m, result.EmployerCost);
    }

    [Fact]
    public void ApplyLeaveEncashmentContext_CapsAgainstEligibleBalance_AndBlocksDuplicatePayout()
    {
        // Case 1: Requested 12 days, balance 15, already paid 7 in year => remaining eligible = 8 (capped)
        var ctx1 = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var warn1 = new List<string>();
        var err1 = new List<string>();
        GlobalPayrollUaeCalculationSupport.ApplyLeaveEncashmentContext(
            ctx1,
            new GlobalPayrollLeaveEncashmentContext(
                ApprovedEncashmentDays: 12m,
                EligibleUnusedLeaveBalance: 15m,
                AlreadyPaidEncashmentDaysInYear: 7m,
                AlreadyPaidInCurrentPeriod: false,
                ApprovedEncashmentIds: [2]),
            warn1,
            err1);
        Assert.Empty(err1);
        Assert.Equal(8m, ctx1["Input.EligibleUnusedLeaveDays"]);
        Assert.Contains(warn1, w => w.Contains("capped", StringComparison.OrdinalIgnoreCase));

        // Case 2: Already paid in a finalized payroll run for the same period => forced to 0
        var ctx2 = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var warn2 = new List<string>();
        var err2 = new List<string>();
        GlobalPayrollUaeCalculationSupport.ApplyLeaveEncashmentContext(
            ctx2,
            new GlobalPayrollLeaveEncashmentContext(
                ApprovedEncashmentDays: 10m,
                EligibleUnusedLeaveBalance: 15m,
                AlreadyPaidEncashmentDaysInYear: 0m,
                AlreadyPaidInCurrentPeriod: true,
                ApprovedEncashmentIds: [3]),
            warn2,
            err2);
        Assert.Empty(err2);
        Assert.Equal(0m, ctx2["Input.EligibleUnusedLeaveDays"]);
        Assert.Contains(warn2, w => w.Contains("Duplicate payout prevented", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TestRunAsync_StandardArithmeticFormula_DoesNotAttachPtOrEsiBreakdown()
    {
        var service = new GlobalPayrollFormulaService(db: null!, scope: null!);
        var astJson = """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Base"},"right":{"kind":"literal","number":0.25}}""";

        var result = await service.TestRunAsync(
            new FormulaTestRunDto
            {
                AstJson = astJson,
                Inputs = new Dictionary<string, decimal> { ["Salary.Base"] = 80_000m },
                Precision = 2,
                Rounding = "HalfUp",
            },
            CancellationToken.None);

        Assert.True(result.Success, result.Error);
        Assert.Equal(20_000m, result.Result);
        Assert.NotNull(result.Breakdown);
        Assert.Null(result.Breakdown!.HalfYearlyLiability);
        Assert.Null(result.Breakdown.AssessmentPeriodKey);
        Assert.Null(result.Breakdown.EmployeeContribution);
        Assert.Null(result.Breakdown.Eligible);
        Assert.Contains("80,000.00", result.Breakdown.Notes ?? "");
        Assert.Contains("20,000.00", result.Breakdown.Notes ?? "");
    }
}
