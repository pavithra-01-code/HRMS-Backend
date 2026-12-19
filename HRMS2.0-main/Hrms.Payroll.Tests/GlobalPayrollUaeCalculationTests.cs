using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// UAE Global Payroll calculation scenarios (gp-calc). Does not touch India V1 engines.
/// Demo formulas — not production-certified legal compliance.
/// </summary>
public sealed class GlobalPayrollUaeCalculationTests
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

    static GlobalPayrollResolvedComponent Fixed(
        string code,
        decimal amount,
        GlobalPayrollCalculationPhase phase,
        string category,
        int order) =>
        new()
        {
            Code = code,
            Name = code,
            Category = category,
            Phase = phase,
            CalculationType = "Fixed",
            FixedAmount = amount,
            SortOrder = order,
        };

    static GlobalPayrollResolvedCalculationInput BuildUaeInput(
        decimal baseSalary,
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        IReadOnlyDictionary<string, decimal>? attendance = null,
        IReadOnlyDictionary<string, decimal>? overrides = null,
        string fieldValuesJson = """{"ae.nationalityClass":"NonEmirati","ae.gpssaEligible":false}""",
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule>? statutory = null)
    {
        var att = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 30m,
            ["Attendance.PayableDays"] = 30m,
            ["Attendance.LopDays"] = 0m,
            ["Attendance.OvertimeHours"] = 0m,
        };
        if (attendance is not null)
        {
            foreach (var kv in attendance)
                att[kv.Key] = kv.Value;
        }

        return new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 26,
                LegalEntityId = 8,
                LegalEntityPublicId = Guid.Parse("64d8645a-1703-4782-ac7d-ad84dcc97e8c"),
                CountryCode = "AE",
                CurrencyCode = "AED",
                ProfileVersionsJson = """{"demo":true,"label":"DEMO – NOT FOR PAYMENT OR LEGAL COMPLIANCE"}""",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 1001,
                EmployeePublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeee0001"),
                EmployeeCode = "UAE-TEST-80K",
                BaseSalary = baseSalary,
                EmploymentType = "Permanent",
                CountryCode = "AE",
                CurrencyCode = "AED",
                FieldValuesJson = fieldValuesJson,
                ComponentOverrides = overrides
                    ?? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase),
            },
            PeriodStart = new DateOnly(2026, 10, 1),
            PeriodEnd = new DateOnly(2026, 10, 31),
            AttendanceVariables = att,
            Components = components,
            StatutoryRules = statutory ?? [],
            Policy = new GlobalPayrollResolvedPolicy
            {
                Code = "POL-PAY-AE",
                Name = "UAE Monthly",
                NegativeNetHandling = "Warn",
            },
        };
    }

    static List<GlobalPayrollResolvedComponent> Structure80k() =>
    [
        Fixed("BASIC_SALARY", 40000m, GlobalPayrollCalculationPhase.Earnings, "Earnings", 1),
        Fixed("HOUSING", 20000m, GlobalPayrollCalculationPhase.Earnings, "Earnings", 2),
        Fixed("TRANSPORT", 5000m, GlobalPayrollCalculationPhase.Earnings, "Earnings", 3),
        Fixed("OTHER_ALLOW", 15000m, GlobalPayrollCalculationPhase.Earnings, "Earnings", 4),
    ];

    [Fact]
    public void TestA_FixedSalary_GrossIs80000()
    {
        var result = CreateCoordinator().CalculateCore(BuildUaeInput(80000m, Structure80k()));
        Assert.Empty(result.Errors);
        Assert.Equal(80000m, result.Gross);
        Assert.Equal(80000m, result.NetPay);
        Assert.Equal("AED", result.CurrencyCode);
    }

    [Fact]
    public void TestB_NormalOvertime_2Hours_Is416_67()
    {
        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.OvertimeHours"] = 2m,
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PayableDays"] = 30m,
            ["Attendance.LopDays"] = 0m,
        };
        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), attendance));

        var ot = Assert.Single(result.Components, c => c.Code == "OVERTIME");
        Assert.Equal(416.67m, ot.Amount);
        Assert.Equal(80416.67m, result.Gross);
    }

    [Fact]
    public void TestE_Incentive_Override_Is5000()
    {
        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(
                80000m,
                Structure80k(),
                overrides: new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["INCENTIVE"] = 5000m,
                }));

        var incentive = Assert.Single(result.Components, c => c.Code == "INCENTIVE");
        Assert.Equal(5000m, incentive.Amount);
        Assert.Equal(85000m, result.Gross);
    }

    [Fact]
    public void TestF_AdvanceRecovery_Override_Deducts2000()
    {
        var overrides = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["SALARY_ADVANCE"] = 2000m,
        };

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), overrides: overrides));

        var advance = Assert.Single(result.Components, c => c.Code == "SALARY_ADVANCE");
        Assert.Equal(2000m, advance.Amount);
        Assert.Equal(78000m, result.NetPay);
    }

    [Fact]
    public void TestG_LoanRecovery_Override_Deducts3000()
    {
        var overrides = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["LOAN_RECOVERY"] = 3000m,
        };

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), overrides: overrides));

        Assert.Equal(3000m, Assert.Single(result.Components, c => c.Code == "LOAN_RECOVERY").Amount);
        Assert.Equal(77000m, result.NetPay);
    }

    [Fact]
    public void TestH_Lop_ApproachA_2Days_Is5333_33()
    {
        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 28m,
            ["Attendance.PayableDays"] = 28m,
            ["Attendance.LopDays"] = 2m,
        };

        // No proration settings → Approach A LOP deduction against full contractual gross.
        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), attendance));

        var lop = Assert.Single(result.Components, c => c.Code == "LOP");
        Assert.Equal(5333.33m, lop.Amount);
        Assert.Equal(80000m, result.Gross);
        Assert.Equal(74666.67m, result.NetPay);
    }

    [Fact]
    public void TestP_UaePersonalIncomeTax_IsZero()
    {
        var result = CreateCoordinator().CalculateCore(BuildUaeInput(80000m, Structure80k()));
        Assert.DoesNotContain(result.Components, c =>
            c.Code.Contains("TDS", StringComparison.OrdinalIgnoreCase)
            || c.Code.Contains("PAYE", StringComparison.OrdinalIgnoreCase)
            || c.Code.Contains("PIT", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Warnings, w => w.Contains("personal income tax", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(result.Gross, result.NetPay);
    }

    [Fact]
    public void TestR_GpssaSkipped_ForNonEmirati_DoesNotReduceNet()
    {
        var statutory = new List<GlobalPayrollResolvedStatutoryRule>
        {
            new()
            {
                Code = "GPSSA-AE",
                Name = "UAE GPSSA",
                CountryCode = "AE",
                RuleType = "GPSSA",
                EmployeeRate = 11m,
                EmployerRate = 15m,
                WageCeiling = 70000m,
            },
        };

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), statutory: statutory));

        Assert.DoesNotContain(result.Components, c => c.Code.Contains("GPSSA", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(80000m, result.NetPay);
        Assert.Contains(result.Warnings, w =>
            w.Contains("GPSSA skipped", StringComparison.OrdinalIgnoreCase)
            || w.Contains("NonEmirati", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TestScenario_80k_Combined_Demo()
    {
        // Earnings 80k + OT 416.67 + Incentive 5000; deductions LOP 5333.33 + advance 2000 + loan 3000 + other 200
        var overrides = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["INCENTIVE"] = 5000m,
            ["SALARY_ADVANCE"] = 2000m,
            ["LOAN_RECOVERY"] = 3000m,
            ["OTHER_DED"] = 200m,
        };

        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 28m,
            ["Attendance.PayableDays"] = 28m,
            ["Attendance.LopDays"] = 2m,
            ["Attendance.OvertimeHours"] = 2m,
        };

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(80000m, Structure80k(), attendance, overrides));

        Assert.Empty(result.Errors);
        Assert.Equal(85416.67m, result.Gross); // 80k + 416.67 + 5k
        Assert.Equal(10533.33m, result.TotalDeductions); // 5333.33 + 2000 + 3000 + 200
        Assert.Equal(74883.34m, result.NetPay);
    }

    [Fact]
    public void TestQ_LeaveEncash_UsesDailyBasicTimesDays()
    {
        var components = Structure80k();
        components.Add(new GlobalPayrollResolvedComponent
        {
            Code = "LEAVE_ENCASH",
            Name = "Leave Encashment",
            Category = "Earnings",
            Phase = GlobalPayrollCalculationPhase.Earnings,
            CalculationType = "Formula",
            FormulaAst = FormulaNode.Deserialize(
                """{"kind":"binary","operator":"*","left":{"kind":"binary","operator":"/","left":{"kind":"variable","name":"Salary.Basic"},"right":{"kind":"literal","number":30}},"right":{"kind":"variable","name":"Leave.EncashDays"}}"""),
            SortOrder = 50,
            DependsOn = ["BASIC_SALARY"],
        });

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(
                80000m,
                components,
                fieldValuesJson: """{"ae.nationalityClass":"NonEmirati","ae.gpssaEligible":false,"Leave.EncashDays":5}"""));

        var encash = Assert.Single(result.Components, c => c.Code == "LEAVE_ENCASH");
        Assert.Equal(6666.67m, encash.Amount); // 40000/30*5
    }

    [Fact]
    public void InferPhase_LopAndAdvance_ArePostTaxDeductions()
    {
        Assert.Equal(
            GlobalPayrollCalculationPhase.PostTax,
            GlobalPayrollConfigurationResolver.InferPhaseFromCode("LOP"));
        Assert.Equal(
            GlobalPayrollCalculationPhase.PostTax,
            GlobalPayrollConfigurationResolver.InferPhaseFromCode("SALARY_ADVANCE"));
        Assert.Equal(
            GlobalPayrollCalculationPhase.Employer,
            GlobalPayrollConfigurationResolver.InferPhaseFromCode("GPSSA_ER"));
        Assert.Equal(
            GlobalPayrollCalculationPhase.Statutory,
            GlobalPayrollConfigurationResolver.InferPhaseFromCode("GPSSA_EE"));
    }

    [Fact]
    public void TestC_NightOvertime_Helper_Is500()
    {
        Assert.Equal(500m, GlobalPayrollUaeCalculationSupport.ComputeNightOvertimeAmount(40000m, 2m));
    }

    [Fact]
    public void TestD_RestDay_AlternativeRestDay_IsZero_AdditionalPayment_Separate()
    {
        Assert.Equal(0m, GlobalPayrollUaeCalculationSupport.ComputeRestDayCompensation(40000m, 8m, useAlternativeRestDay: true));
        var paid = GlobalPayrollUaeCalculationSupport.ComputeRestDayCompensation(40000m, 2m, useAlternativeRestDay: false);
        Assert.Equal(500m, paid); // same demo 1.5× as night for 2h
    }

    [Fact]
    public void TestE_Incentive_Helper_Is5000()
    {
        Assert.Equal(5000m, GlobalPayrollUaeCalculationSupport.ComputeIncentive(100000m, 5m));
    }

    [Fact]
    public void TestF_AdvanceRecovery_Helper_Balances()
    {
        var (current, remaining) = GlobalPayrollUaeCalculationSupport.ComputeRecoveryInstalment(12000m, 4000m, 2000m);
        Assert.Equal(2000m, current);
        Assert.Equal(6000m, remaining);
    }

    [Fact]
    public void TestG_LoanRecovery_Helper_Balances()
    {
        var (current, remaining) = GlobalPayrollUaeCalculationSupport.ComputeRecoveryInstalment(30000m, 12000m, 3000m);
        Assert.Equal(3000m, current);
        Assert.Equal(15000m, remaining);
    }

    [Fact]
    public void TestI_Fine_Cap_And_Excess_Blocked()
    {
        Assert.Equal(4000m, GlobalPayrollUaeCalculationSupport.DisciplinaryFineMonthlyCap(80000m));
        Assert.True(GlobalPayrollUaeCalculationSupport.TryValidateDisciplinaryFine(4000m, 80000m, out _, out _));
        Assert.False(GlobalPayrollUaeCalculationSupport.TryValidateDisciplinaryFine(4001m, 80000m, out _, out var reason));
        Assert.Contains("exceeds", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TestJ_Damage_FiveDayCap_And_CourtException()
    {
        var cap = GlobalPayrollUaeCalculationSupport.DamageRecoveryMonthlyCap(80000m);
        Assert.Equal(13333.33m, cap); // applicable wage 80000/30 × 5 days
        Assert.False(GlobalPayrollUaeCalculationSupport.TryValidateDamageRecovery(14000m, 80000m, false, out _, out _));
        Assert.True(GlobalPayrollUaeCalculationSupport.TryValidateDamageRecovery(14000m, 80000m, true, out _, out _));
        Assert.True(GlobalPayrollUaeCalculationSupport.TryValidateDamageRecovery(10000m, 80000m, false, out _, out _));
    }

    [Fact]
    public void TestK_WithheldSalary_Split()
    {
        var (paidNow, pending) = GlobalPayrollUaeCalculationSupport.ComputeWithheldSalarySplit(80000m, 5000m);
        Assert.Equal(75000m, paidNow);
        Assert.Equal(5000m, pending);
    }

    [Fact]
    public void TestL_NoticeCompensation_Is26666_67()
    {
        Assert.Equal(26666.67m, GlobalPayrollUaeCalculationSupport.ComputeNoticeCompensation(80000m, 10m));
    }

    [Fact]
    public void TestM_HealthCopay_IsPassthroughWhenPermitted()
    {
        // Co-pay is an approved fixed override when permitted — no silent insurance premium.
        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(
                80000m,
                Structure80k(),
                overrides: new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["HEALTH_INS_COPAY"] = 200m,
                }));
        Assert.Equal(200m, Assert.Single(result.Components, c => c.Code == "HEALTH_INS_COPAY").Amount);
        Assert.Equal(79800m, result.NetPay);
        Assert.DoesNotContain(result.Components, c =>
            c.Code.Contains("PREMIUM", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TestN_GpssaOlderRegime_Helper()
    {
        var (ee, er, gov) = GlobalPayrollUaeCalculationSupport.ComputeGpssaContribution(
            40000m, 5m, 12.5m, 2.5m, governmentSupportEligible: true);
        Assert.Equal(2000m, ee);
        Assert.Equal(5000m, er);
        Assert.Equal(1000m, gov);
    }

    [Fact]
    public void TestO_GpssaNewerRegime_Helper_NoGov()
    {
        var (ee, er, gov) = GlobalPayrollUaeCalculationSupport.ComputeGpssaContribution(
            70000m, 11m, 15m, 0m, governmentSupportEligible: false);
        Assert.Equal(7700m, ee);
        Assert.Equal(10500m, er);
        Assert.Equal(0m, gov);
    }

    [Fact]
    public void TestQ_Gratuity_Helper_ServiceBands()
    {
        Assert.Equal(28000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosb(40000m, 1m));
        Assert.Equal(140000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosb(40000m, 5m));
        Assert.Equal(180000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosb(40000m, 6m));
        Assert.Equal(200000m, GlobalPayrollUaeCalculationSupport.ComputeGratuityEosb(40000m, 6.5m));
    }

    [Fact]
    public void TestR_EmployerGpssa_DoesNotReduceNet_WhenEligible()
    {
        var statutory = new List<GlobalPayrollResolvedStatutoryRule>
        {
            new()
            {
                Code = "GPSSA-AE",
                Name = "UAE GPSSA",
                CountryCode = "AE",
                RuleType = "GPSSA",
                EmployeeRate = 5m,
                EmployerRate = 12.5m,
                WageCeiling = 40000m,
            },
        };

        var result = CreateCoordinator().CalculateCore(
            BuildUaeInput(
                80000m,
                Structure80k(),
                fieldValuesJson: """{"ae.nationalityClass":"Emirati","ae.gpssaEligible":true}""",
                statutory: statutory));

        var ee = Assert.Single(result.Components, c => c.Code == "GPSSA-AE");
        var er = Assert.Single(result.Components, c => c.Code == "GPSSA-AE_ER");
        Assert.Equal(2000m, ee.Amount); // ceiling 40k × 5%
        Assert.Equal(5000m, er.Amount);
        Assert.Equal(78000m, result.NetPay); // employer ER not subtracted from net
        Assert.True(result.EmployerCost >= result.Gross + er.Amount - 0.01m);
    }

    [Fact]
    public void FormulaAst_OpAlias_DeserializesMultiplication()
    {
        var node = FormulaNode.Deserialize(
            """{"kind":"binary","op":"*","left":{"kind":"literal","number":10},"right":{"kind":"literal","number":5}}""");
        Assert.NotNull(node);
        var result = GlobalPayrollFormulaEvaluator.Evaluate(node!);
        Assert.True(result.Success);
        Assert.Equal(50m, result.Value!.Value.AsDecimal());
    }
}
