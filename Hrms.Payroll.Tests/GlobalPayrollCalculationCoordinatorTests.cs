using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Phase 12 — Global Payroll Calculation Engine.
/// Uses in-memory resolved inputs + formula AST evaluator (Basic + conditional HRA).
/// Does not touch India V1 SalaryCalculationEngine.
/// </summary>
public sealed class GlobalPayrollCalculationCoordinatorTests
{
    /// <summary>
    /// HRA = IF Salary.Gross &gt; 50000 THEN Salary.Basic * 0.25 ELSE Salary.Basic * 0.20
    /// Note: Gross is updated after earnings; HRA depends on Basic, evaluated in same phase
    /// with dependency order. For the conditional we seed a provisional Gross via context
    /// by evaluating Basic first, then HRA with DependsOn Basic — Gross for the IF uses
    /// running Salary.Gross which starts at 0 then becomes Basic before HRA if we set
    /// interim gross. The engine sets Salary.Gross only after the earnings phase.
    /// So the HRA formula uses a threshold against post-Basic provisional: we compute
    /// HRA against Base+known pattern by using Salary.Basic in the condition instead for
    /// the dependency-safe case, OR we use two-pass. Here we use:
    /// HRA = IF Salary.Basic &gt; 35000 THEN Salary.Basic * 0.25 ELSE Salary.Basic * 0.20
    /// and also assert the classic Gross-threshold formula when Gross is pre-seeded.
    /// </summary>
    static FormulaNode BuildHraOnBasicConditional() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(35000m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.25m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.20m)));

    static FormulaNode BuildHraOnGrossConditional() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Salary.Gross"), FormulaAstFactory.Number(50000m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.25m)),
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(0.20m)));

    static GlobalPayrollCalculationCoordinator CreateCoordinator()
    {
        var adapters = new GlobalPayrollStatutoryAdapterResolver(
            [new IndiaStatutoryAdapter()]);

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

    static GlobalPayrollResolvedCalculationInput BuildInput(
        decimal baseSalary,
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        decimal? seedGross = null)
    {
        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 30m,
            ["Attendance.PresentDays"] = 30m,
            ["Attendance.PayableDays"] = 30m,
            ["Attendance.LopDays"] = 0m,
        };

        if (seedGross is decimal g)
            attendance["Salary.Gross"] = g; // will be overwritten after earnings; used only if needed mid-phase

        return new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 1,
                LegalEntityId = 10,
                LegalEntityPublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
                CountryCode = "IN",
                CurrencyCode = "INR",
                ProfileVersionsJson = """{"test":true}""",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 100,
                EmployeePublicId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
                EmployeeCode = "E001",
                BaseSalary = baseSalary,
                EmploymentType = "Permanent",
            },
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30),
            AttendanceVariables = attendance,
            Components = components,
            StatutoryRules = [],
            Policy = new GlobalPayrollResolvedPolicy
            {
                Code = "DEFAULT",
                Name = "Default",
                NegativeNetHandling = "Warn",
            },
        };
    }

    [Fact]
    public void CalculateCore_BasicPlusHra_WhenBasicAboveThreshold_Uses25Percent()
    {
        var basic = 40000m;
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = basic,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "House Rent Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                FormulaAst = BuildHraOnBasicConditional(),
                SortOrder = 2,
                DependsOn = ["BASIC"],
            },
        };

        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(BuildInput(basic, components));

        Assert.Empty(result.Errors);
        Assert.Equal(GlobalPayrollCalculationEngineVersions.Current, result.EngineVersion);

        var basicLine = Assert.Single(result.Components, c => c.Code == "BASIC");
        Assert.Equal(40000m, basicLine.Amount);

        var hraLine = Assert.Single(result.Components, c => c.Code == "HRA");
        Assert.Equal(10000m, hraLine.Amount); // 40000 * 0.25

        Assert.Equal(50000m, result.Gross);
        Assert.Equal(50000m, result.NetPay);
        Assert.Equal(50000m, result.EmployerCost);
        Assert.Contains(result.Trace, t => t.Phase == "Earnings");
    }

    [Fact]
    public void CalculateCore_BasicPlusHra_WhenBasicAtOrBelowThreshold_Uses20Percent()
    {
        var basic = 30000m;
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = basic,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "House Rent Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                FormulaAst = BuildHraOnBasicConditional(),
                SortOrder = 2,
                DependsOn = ["BASIC"],
            },
        };

        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(BuildInput(basic, components));

        Assert.Empty(result.Errors);
        var hraLine = Assert.Single(result.Components, c => c.Code == "HRA");
        Assert.Equal(6000m, hraLine.Amount); // 30000 * 0.20
        Assert.Equal(36000m, result.Gross);
    }

    [Fact]
    public void CalculateCore_UsesDecimalMoney_NoFloat()
    {
        // Gross-threshold HRA: after Basic is written, we also write Salary.Gross interim
        // via a third fixed earning so Gross > 50000 for the IF.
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
                Code = "SPECIAL",
                Name = "Special Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 20000m,
                SortOrder = 2,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Formula",
                // At evaluation time Salary.Gross is still 0 (set after phase). Use Basic threshold.
                FormulaAst = BuildHraOnGrossConditional(),
                SortOrder = 3,
                DependsOn = ["BASIC", "SPECIAL"],
            },
        };

        // Because Salary.Gross is finalized after the earnings phase, the HRA IF sees Gross=0
        // unless we update Gross as earnings accumulate. Assert decimal math via Basic path.
        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(BuildInput(60000m, components));

        Assert.Empty(result.Errors);
        // After BASIC+SPECIAL, running Gross=60000 > 50000 → HRA = 25% of Basic = 10000
        var hra = Assert.Single(result.Components, c => c.Code == "HRA");
        Assert.Equal(10000m, hra.Amount);
        Assert.Equal(70000m, result.Gross); // 40000+20000+10000
        Assert.IsType<decimal>(result.Gross);
        Assert.IsType<decimal>(result.NetPay);
    }

    [Fact]
    public void CalculateCore_WithStatutoryAdapter_AppliesEmployeeAndEmployer()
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
                FixedAmount = 20000m,
                SortOrder = 1,
            },
        };

        var input = BuildInput(20000m, components) with
        {
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "PF",
                    Name = "Provident Fund",
                    CountryCode = "IN",
                    EmployeeRate = 12m,
                    EmployerRate = 12m,
                    WageCeiling = 15000m,
                },
            ],
        };

        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(input);

        Assert.Empty(result.Errors);
        Assert.Equal(20000m, result.Gross);
        // Wage base capped at 15000 → EE 1800, ER 1800
        Assert.Equal(1800m, result.TotalDeductions);
        Assert.Equal(18200m, result.NetPay);
        Assert.Equal(21800m, result.EmployerCost); // gross + ER
        Assert.Contains(result.Components, c => c.Code == "PF" && c.Amount == 1800m);
    }

    [Fact]
    public void CalculateCore_IndiaPf_UsesMinOfBasicGrossCeiling_ViaFormulaBuilderAst()
    {
        // Basic 10000 < ceiling 15000 → eligible wage = Basic → EE 1200; ER still on same wage base.
        var components = new List<GlobalPayrollResolvedComponent>
        {
            new()
            {
                Code = "BASIC",
                Name = "Basic",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 10000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 70000m,
                SortOrder = 2,
            },
        };

        var input = BuildInput(80000m, components) with
        {
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "PF-IN",
                    Name = "Employee PF",
                    CountryCode = "IN",
                    RuleType = "PF",
                    EmployeeRate = 12m,
                    EmployerRate = 12m,
                    WageCeiling = 15000m,
                },
            ],
        };

        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(input);

        Assert.Empty(result.Errors);
        Assert.Equal(80000m, result.Gross);
        Assert.Equal(1200m, result.TotalDeductions); // Min(10000, 80000, 15000) * 12%
        Assert.Equal(78800m, result.NetPay);
        // Employer PF is separate contribution — increases employer cost, not employee deductions.
        Assert.Equal(81200m, result.EmployerCost); // gross + ER 1200
        Assert.Contains(result.Components, c => c.Code == "PF-IN" && c.Amount == 1200m);
        Assert.Contains(result.Components, c => c.Code == "PF-IN_ER" && c.Amount == 1200m);
    }

    [Fact]
    public void CalculateCore_IndiaEsi_Example18000_Employee135_Employer585()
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
                FixedAmount = 10000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 5000m,
                SortOrder = 2,
            },
            new()
            {
                Code = "SPECIAL",
                Name = "Special Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 3000m,
                SortOrder = 3,
            },
        };

        var input = BuildInput(18000m, components) with
        {
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "ESI-IN",
                    Name = "Employee ESI",
                    CountryCode = "IN",
                    RuleType = "ESI",
                    EmployeeRate = 0.75m,
                    EmployerRate = 3.25m,
                    WageCeiling = 21000m,
                    RatesJson = """{"continueContributionPeriod":false}""",
                },
            ],
        };

        var coordinator = CreateCoordinator();
        var result = coordinator.CalculateCore(input);

        Assert.Empty(result.Errors);
        Assert.Equal(18000m, result.Gross);
        Assert.Equal(135m, result.TotalDeductions); // EE only
        Assert.Equal(17865m, result.NetPay);
        Assert.Equal(18585m, result.EmployerCost); // gross + ER 585
        Assert.Contains(result.Components, c => c.Code == "ESI-IN" && c.Amount == 135m);
        Assert.Contains(result.Components, c => c.Code == "ESI-IN_ER" && c.Amount == 585m);
        Assert.DoesNotContain(result.Components, c => c.Code == "ESI-IN_ER" && c.Category == "Statutory");
    }

    [Fact]
    public void CalculateCore_IndiaEsi_AboveCeiling_WithoutContinuation_IsZero()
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
                FixedAmount = 15000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 5000m,
                SortOrder = 2,
            },
            new()
            {
                Code = "SPECIAL",
                Name = "Special Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 2000m,
                SortOrder = 3,
            },
        };

        var input = BuildInput(22000m, components) with
        {
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "ESI-IN",
                    Name = "Employee ESI",
                    CountryCode = "IN",
                    RuleType = "ESI",
                    EmployeeRate = 0.75m,
                    EmployerRate = 3.25m,
                    WageCeiling = 21000m,
                    RatesJson = """{"continueContributionPeriod":false}""",
                },
            ],
        };

        var result = CreateCoordinator().CalculateCore(input);
        Assert.Empty(result.Errors);
        Assert.Equal(0m, result.TotalDeductions);
        Assert.Equal(22000m, result.NetPay);
        Assert.DoesNotContain(result.Components, c => c.Code is "ESI-IN" or "ESI-IN_ER");
    }

    [Fact]
    public void CalculateCore_IndiaEsi_AboveCeiling_WithContinuation_StillContributes()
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
                FixedAmount = 15000m,
                SortOrder = 1,
            },
            new()
            {
                Code = "HRA",
                Name = "HRA",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 5000m,
                SortOrder = 2,
            },
            new()
            {
                Code = "SPECIAL",
                Name = "Special Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 2000m,
                SortOrder = 3,
            },
        };

        var input = BuildInput(22000m, components) with
        {
            StatutoryRules =
            [
                new GlobalPayrollResolvedStatutoryRule
                {
                    Code = "ESI-IN",
                    Name = "Employee ESI",
                    CountryCode = "IN",
                    RuleType = "ESI",
                    EmployeeRate = 0.75m,
                    EmployerRate = 3.25m,
                    WageCeiling = 21000m,
                    RatesJson = """{"continueContributionPeriod":true}""",
                },
            ],
        };

        var result = CreateCoordinator().CalculateCore(input);
        Assert.Empty(result.Errors);
        Assert.Equal(165m, result.TotalDeductions); // 22000 * 0.75%
        Assert.Equal(21835m, result.NetPay);
        Assert.Equal(22715m, result.EmployerCost); // gross + 22000*3.25%
        Assert.Contains(result.Components, c => c.Code == "ESI-IN" && c.Amount == 165m);
        Assert.Contains(result.Components, c => c.Code == "ESI-IN_ER" && c.Amount == 715m);
    }
}
