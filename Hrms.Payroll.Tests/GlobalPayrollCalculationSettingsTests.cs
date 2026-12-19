using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollCalculationSettingsTests
{
    [Fact]
    public void SettingsBag_Validate_RejectsCurrencyPrecisionAboveInternal()
    {
        var bag = GlobalPayrollCalculationSettingsDefaults.Create();
        bag.Rounding.InternalPrecision = 2;
        bag.Rounding.CurrencyPrecision = 4;

        var errors = GlobalPayrollCalculationSettingsSerializer.Validate(bag);
        Assert.Contains(errors, e => e.Contains("Internal precision", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SettingsBag_Validate_RequiresFixedDivisorWhenSelected()
    {
        var bag = GlobalPayrollCalculationSettingsDefaults.Create();
        bag.Proration.Basis = "FixedDivisor";
        bag.Proration.FixedDivisor = null;

        var errors = GlobalPayrollCalculationSettingsSerializer.Validate(bag);
        Assert.Contains(errors, e => e.Contains("Fixed divisor", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Proration_WorkingDays_ComputesFactorFromAttendance()
    {
        var proration = new GlobalPayrollProrationSettingsDto
        {
            Basis = "WorkingDays",
            UsePayableDaysInput = true,
        };
        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = 26m,
            ["Attendance.PayableDays"] = 13m,
        };

        var factor = GlobalPayrollCalculationProration.ComputeFactor(proration, attendance, out var note);
        Assert.Equal(0.5m, factor);
        Assert.Contains("WorkingDays", note, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Proration_MissingWorkingDays_DoesNotSilentlyUseZero()
    {
        var proration = new GlobalPayrollProrationSettingsDto { Basis = "WorkingDays" };
        var factor = GlobalPayrollCalculationProration.ComputeFactor(
            proration,
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase),
            out var note);

        Assert.Null(factor);
        Assert.Contains("not applied", note, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rounding_Truncate_IsSupported()
    {
        var rounding = new GlobalPayrollRoundingSettingsDto
        {
            Method = "Truncate",
            CurrencyPrecision = 2,
            InternalPrecision = 4,
            Stage = "FinalTotal",
            ApplyFinalTotalRounding = true,
            AvoidPrematureRounding = true,
        };

        var value = GlobalPayrollCalculationRounding.Apply(10.999m, rounding, isFinalTotal: true);
        Assert.Equal(10.99m, value);
    }

    [Fact]
    public void CalculateCore_AppliesProrationFactorFromSettings()
    {
        var settings = GlobalPayrollCalculationSettingsDefaults.Create();
        settings.Proration.Basis = "WorkingDays";
        settings.Proration.UsePayableDaysInput = true;
        settings.Validation.MissingAttendanceSnapshot = "Warning";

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

        var input = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = 1,
                LegalEntityId = 10,
                LegalEntityPublicId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
                CountryCode = "IN",
                CurrencyCode = "INR",
                CalculationSettings = settings,
                CalculationSettingsVersionLabel = "v1.1",
                ProfileVersionsJson = """{"calculationSettingsVersionLabel":"v1.1"}""",
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 1,
                EmployeePublicId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
                EmployeeCode = "SIM001",
                BaseSalary = 6000m,
            },
            PeriodStart = new DateOnly(2025, 11, 1),
            PeriodEnd = new DateOnly(2025, 11, 30),
            AttendanceVariables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attendance.WorkingDays"] = 26m,
                ["Attendance.PayableDays"] = 13m,
                ["Attendance.PresentDays"] = 13m,
                ["Attendance.LopDays"] = 13m,
            },
            Components =
            [
                new GlobalPayrollResolvedComponent
                {
                    Code = "BASIC",
                    Name = "Basic Salary",
                    Category = "Earnings",
                    Phase = GlobalPayrollCalculationPhase.Earnings,
                    CalculationType = "Percent",
                    PercentOfBase = 100m,
                    SortOrder = 1,
                },
            ],
            StatutoryRules = [],
        };

        var result = coordinator.CalculateCore(input);
        Assert.Equal(3000m, result.Gross);
        Assert.Contains(result.Trace, t => t.Message.Contains("Proration", StringComparison.OrdinalIgnoreCase)
            || t.Phase.Contains("Proration", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Components, c => c.Phase == "Earnings");
        Assert.DoesNotContain(result.Components, c =>
            string.Equals(c.Phase, "Employer", StringComparison.OrdinalIgnoreCase)
            && string.Equals(c.Category, "Deduction", StringComparison.OrdinalIgnoreCase));
    }
}
