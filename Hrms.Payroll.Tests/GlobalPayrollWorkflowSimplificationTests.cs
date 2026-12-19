using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// End-to-end verification tests for Global Payroll Workflow Simplification & Refactoring:
/// Test A (Salary Structures), Test B (Employee Payroll Setup), Test C (Attendance Integration),
/// Test D (Payroll Defaults), Test E (Statutory & Formula Calculations), and Test F (Run Desk rules).
/// </summary>
public sealed class GlobalPayrollWorkflowSimplificationTests
{
    static GlobalPayrollCalculationCoordinator CreateCoordinator()
    {
        var adapters = new GlobalPayrollStatutoryAdapterResolver([new IndiaStatutoryAdapter()]);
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

    static List<GlobalPayrollResolvedComponent> BuildDevStructureComponents() =>
    [
        new()
        {
            Code = "BASIC",
            Name = "Basic Salary",
            Category = "Earnings",
            Phase = GlobalPayrollCalculationPhase.Earnings,
            CalculationType = "Formula",
            FormulaAst = FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Base"), FormulaAstFactory.Number(0.50m)),
            SortOrder = 1,
        },
        new()
        {
            Code = "HRA",
            Name = "House Rent Allowance",
            Category = "Earnings",
            Phase = GlobalPayrollCalculationPhase.Earnings,
            CalculationType = "Formula",
            FormulaAst = FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.40m)),
            SortOrder = 2,
            DependsOn = ["BASIC"],
        },
        new()
        {
            Code = "SPECIAL",
            Name = "Special Allowance",
            Category = "Earnings",
            Phase = GlobalPayrollCalculationPhase.Earnings,
            CalculationType = "Formula",
            FormulaAst = FormulaAstFactory.Binary(
                "-",
                FormulaAstFactory.Var("Salary.Base"),
                FormulaAstFactory.Binary("+", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Var("Salary.HRA"))),
            SortOrder = 3,
            DependsOn = ["BASIC", "HRA"],
        },
    ];

    static GlobalPayrollResolvedCalculationInput BuildIndiaInput(
        string employeeCode,
        decimal baseSalary,
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule>? statutoryRules = null,
        Dictionary<string, decimal>? attendance = null,
        GlobalPayrollResolvedPolicy? policy = null,
        string employmentType = "Permanent") =>
        new()
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 9,
                LegalEntityId = 1,
                LegalEntityPublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
                CountryCode = "IN",
                CurrencyCode = "INR",
                ProfileVersionsJson = """{"country":"IN"}""",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = employeeCode == "DEV-001" ? 101 : 102,
                EmployeePublicId = Guid.NewGuid(),
                EmployeeCode = employeeCode,
                BaseSalary = baseSalary,
                EmploymentType = employmentType,
            },
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            AttendanceVariables = attendance ?? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.WorkingDays"] = 30m,
                ["Attendance.PresentDays"] = 30m,
                ["Attendance.PaidLeaveDays"] = 0m,
                ["Attendance.UnpaidLeaveDays"] = 0m,
                ["Attendance.PayableDays"] = 30m,
                ["Attendance.LopDays"] = 0m,
            },
            Components = components,
            StatutoryRules = statutoryRules ?? [],
            Policy = policy ?? new GlobalPayrollResolvedPolicy
            {
                Code = "IN-MONTHLY-DEFAULT",
                Name = "India Monthly Defaults",
                PayrollFrequency = "Monthly",
                ProrationRule = "CalendarDays",
                RoundingRule = "Nearest",
                NegativeNetHandling = "Block",
            },
        };

    // TEST B: Different employees under the same structure (STR-DEV) with different salaries
    [Fact]
    public void TestB_SameSalaryStructure_EvaluatesDistinctEmployeeSalariesAccurately()
    {
        var coordinator = CreateCoordinator();
        var structure = BuildDevStructureComponents();

        var dev1 = coordinator.CalculateCore(BuildIndiaInput("DEV-001", 40000m, structure));
        var dev2 = coordinator.CalculateCore(BuildIndiaInput("DEV-002", 75000m, structure));

        Assert.Empty(dev1.Errors);
        Assert.Empty(dev2.Errors);

        // DEV-001: Base=40,000 -> Basic=20,000, HRA=8,000, Special=12,000, Gross=40,000
        Assert.Equal(20000m, Assert.Single(dev1.Components, c => c.Code == "BASIC").Amount);
        Assert.Equal(8000m, Assert.Single(dev1.Components, c => c.Code == "HRA").Amount);
        Assert.Equal(12000m, Assert.Single(dev1.Components, c => c.Code == "SPECIAL").Amount);
        Assert.Equal(40000m, dev1.Gross);

        // DEV-002: Base=75,000 -> Basic=37,500, HRA=15,000, Special=22,500, Gross=75,000
        Assert.Equal(37500m, Assert.Single(dev2.Components, c => c.Code == "BASIC").Amount);
        Assert.Equal(15000m, Assert.Single(dev2.Components, c => c.Code == "HRA").Amount);
        Assert.Equal(22500m, Assert.Single(dev2.Components, c => c.Code == "SPECIAL").Amount);
        Assert.Equal(75000m, dev2.Gross);
    }

    // TEST A & B: Intern structure (STR-INTERN) with different stipends
    [Fact]
    public void TestA_InternStructure_EvaluatesDistinctMonthlyStipends()
    {
        var coordinator = CreateCoordinator();
        var internStructure = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "STIPEND",
                Name = "Intern Stipend",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                FormulaAst = FormulaAstFactory.Var("Salary.MonthlyStipend"),
                SortOrder = 1,
            },
        };

        var intern1 = coordinator.CalculateCore(BuildIndiaInput("INT-001", 6000m, internStructure, employmentType: "Intern"));
        var intern2 = coordinator.CalculateCore(BuildIndiaInput("INT-002", 8000m, internStructure, employmentType: "Intern"));

        Assert.Empty(intern1.Errors);
        Assert.Empty(intern2.Errors);
        Assert.Equal(6000m, intern1.Gross);
        Assert.Equal(6000m, intern1.NetPay);
        Assert.Equal(8000m, intern2.Gross);
        Assert.Equal(8000m, intern2.NetPay);
    }

    // TEST C: Attendance integration distinguishes paid vs unpaid leave and does not double-deduct LOP
    [Fact]
    public void TestC_AttendanceIntegration_PaidVsUnpaidLeave_NoDoubleLop()
    {
        var coordinator = CreateCoordinator();
        // Production structure formula evaluates against Salary.Base; engine applies proration ONCE from PayableDays/WorkingDays.
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic Salary",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                FormulaAst = FormulaAstFactory.Var("Salary.Base"),
                SortOrder = 1,
            },
        };

        // 30 working days: 25 present + 2 paid leave = 27 payable days, 3 unpaid/LOP days
        var attendanceWithLop = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 25m,
            ["Attendance.PaidLeaveDays"] = 2m,
            ["Attendance.UnpaidLeaveDays"] = 3m,
            ["Attendance.PayableDays"] = 27m,
            ["Attendance.LopDays"] = 3m,
        };

        var resWithLop = coordinator.CalculateCore(BuildIndiaInput("DEV-001", 30000m, components, attendance: attendanceWithLop));

        Assert.Empty(resWithLop.Errors);
        // 30,000 * (27 / 30) = 27,000 (3 days LOP reflected ONCE via PayableDays, NOT deducted again)
        Assert.Equal(27000m, resWithLop.Gross);
        Assert.Equal(27000m, resWithLop.NetPay);

        // 30 working days: 25 present + 5 paid leave = 30 payable days, 0 unpaid leave -> full salary paid
        var attendancePaidLeaveOnly = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 25m,
            ["Attendance.PaidLeaveDays"] = 5m,
            ["Attendance.UnpaidLeaveDays"] = 0m,
            ["Attendance.PayableDays"] = 30m,
            ["Attendance.LopDays"] = 0m,
        };

        var resPaidLeave = coordinator.CalculateCore(BuildIndiaInput("DEV-001", 30000m, components, attendance: attendancePaidLeaveOnly));
        Assert.Empty(resPaidLeave.Errors);
        Assert.Equal(30000m, resPaidLeave.Gross);
        Assert.Equal(30000m, resPaidLeave.NetPay);
    }

    // TEST D: Payroll Defaults - monthly cycle validation and negative net-pay blocking
    [Fact]
    public void TestD_PayrollDefaults_MonthlyCycleAndNegativeNetBlock()
    {
        // Valid monthly India cycle (1st to last calendar day)
        var monthlyErr = GlobalPayrollRunRules.GetPeriodFrequencyError(
            "Monthly", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        Assert.Null(monthlyErr);

        // Invalid multi-month period rejected
        var invalidErr = GlobalPayrollRunRules.GetPeriodFrequencyError(
            "Monthly", new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31));
        Assert.NotNull(invalidErr);

        // Negative net-pay handling = Block produces error when deductions exceed gross
        var coordinator = CreateCoordinator();
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 5000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "LOAN_DED",
                Name = "Loan Recovery",
                Category = "Deduction",
                Phase = GlobalPayrollCalculationPhase.PostTax,
                CalculationType = "Fixed",
                FixedAmount = 8000m,
                SortOrder = 2,
            },
        };

        var res = coordinator.CalculateCore(BuildIndiaInput(
            "DEV-001",
            5000m,
            components,
            policy: new GlobalPayrollResolvedPolicy
            {
                Code = "IN-DEFAULT",
                Name = "India Defaults",
                PayrollFrequency = "Monthly",
                NegativeNetHandling = "Block",
            }));

        Assert.NotEmpty(res.Errors);
        Assert.Contains(res.Errors, e => e.Contains("negative", StringComparison.OrdinalIgnoreCase));
    }

    // TEST E: Statutory employee vs employer contributions remain separate and employer contribution never reduces net pay
    [Fact]
    public void TestE_EmployerContributions_NeverReduceEmployeeNetPay()
    {
        var coordinator = CreateCoordinator();
        var components = BuildDevStructureComponents();
        var statutoryRules = new List<GlobalPayrollResolvedStatutoryRule>
        {
            new()
            {
                Code = "PF",
                Name = "Provident Fund",
                CountryCode = "IN",
                RuleType = "PF",
                EmployeeRate = 12m,
                EmployerRate = 12m,
                WageCeiling = 15000m,
            },
        };

        var res = coordinator.CalculateCore(BuildIndiaInput("DEV-001", 40000m, components, statutoryRules: statutoryRules));

        Assert.Empty(res.Errors);
        // Gross = 40,000; PF capped at 15,000 -> Employee PF = 1,800, Employer PF = 1,800
        Assert.Equal(40000m, res.Gross);
        Assert.Equal(1800m, res.TotalDeductions);
        Assert.Equal(38200m, res.NetPay);
        Assert.Equal(41800m, res.EmployerCost); // Gross + Employer PF; employer share never reduces NetPay
        Assert.True(res.EmployerCost > res.Gross, "Employer contribution should be tracked separately in EmployerCost");
    }

    // TEST B: Incomplete employee setup is blocked from payroll run
    [Fact]
    public void TestB_IncompleteEmployeePayrollSetup_IsBlocked()
    {
        var incomplete = new GpEmployeePayrollProfile
        {
            CountryCode = "IN",
            BaseSalary = 0m,
            SalaryStructureId = null,
            ConfigurationProfileId = null,
            Status = "Draft",
        };

        var readiness = GlobalPayrollEmployeePayrollReadiness.Evaluate(
            incomplete,
            configProfile: null,
            hasPublishedProfile: false,
            salaryStructureCompatible: false,
            fieldValues: new Dictionary<string, string?>(),
            fieldSchema: GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry("IN"),
            statutory: [],
            payment: null);

        Assert.Equal("Blocked", readiness.Status);
        Assert.NotEmpty(readiness.Blockers);
    }
}
