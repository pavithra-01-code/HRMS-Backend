#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollUaeDeductionFormulaTests
{
    private static (decimal Value, GlobalPayrollUaeDeductionSimulationBreakdownDto Breakdown) Eval(
        UaeDeductionKind kind,
        string method,
        Dictionary<string, decimal> inputs,
        string salaryBase = "Salary.MonthlyGross",
        bool maxCapEnabled = false,
        int precision = 2,
        string rounding = "HalfUp")
    {
        var err = GlobalPayrollUaeDeductionFormula.ValidateInputs(kind, inputs);
        Assert.Null(err);
        GlobalPayrollUaeDeductionFormula.SeedSafeDefaults(kind, inputs);
        var ast = GlobalPayrollUaeDeductionFormula.BuildDeductionAst(kind, method, salaryBase, maxCapEnabled);
        var res = GlobalPayrollFormulaEvaluator.Evaluate(ast, inputs, precision, rounding);
        Assert.True(res.Success, res.Error ?? "Evaluation failed");
        var val = res.Value!.Value.AsDecimal();
        var breakdown = GlobalPayrollUaeDeductionFormula.ComputeBreakdown(kind, inputs, val, method, precision, rounding);
        return (val, breakdown);
    }

    // ── 1. Salary Advance Recovery ────────────────────────────────────────
    [Fact]
    public void SalaryAdvance_FixedInstalment_RespectsOutstandingBalance()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "fixed", new()
        {
            ["Input.OriginalObligationAmount"] = 5000m,
            ["Input.AlreadyRecoveredAmount"] = 4500m,
            ["Input.OutstandingAdvanceBalance"] = 500m,
            ["Input.ApprovedAdvanceInstalment"] = 1000m,
        });
        Assert.Equal(500m, val);
        Assert.Equal(0m, b.RemainingBalance);
    }

    [Fact]
    public void SalaryAdvance_PercentageWithMonthlyCap_AppliesMinOfAll()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "percentage", new()
        {
            ["Salary.MonthlyGross"] = 10000m,
            ["Config.DeductionPercentage"] = 20m, // 2000
            ["Input.OutstandingAdvanceBalance"] = 4000m,
            ["Config.MaxMonthlyDeduction"] = 1500m,
        }, maxCapEnabled: true);
        Assert.Equal(1500m, val);
        Assert.Equal(2500m, b.RemainingBalance);
    }

    [Fact]
    public void SalaryAdvance_ZeroOutstanding_ReturnsZero()
    {
        var (val, _) = Eval(UaeDeductionKind.SalaryAdvance, "fixed", new()
        {
            ["Input.OutstandingAdvanceBalance"] = 0m,
            ["Input.ApprovedAdvanceInstalment"] = 1000m,
        });
        Assert.Equal(0m, val);
    }

    // ── 2. Loan Recovery / EMI ────────────────────────────────────────────
    [Fact]
    public void LoanEmi_FixedEmi_CapsAtOutstandingLoan()
    {
        var (val, b) = Eval(UaeDeductionKind.LoanEmi, "fixed", new()
        {
            ["Input.OriginalObligationAmount"] = 12000m,
            ["Input.OutstandingLoanBalance"] = 800m,
            ["Input.ApprovedEMI"] = 1000m,
        });
        Assert.Equal(800m, val);
        Assert.Equal(0m, b.RemainingBalance);
    }

    [Fact]
    public void LoanEmi_PercentageBased_CalculatesCorrectly()
    {
        var (val, b) = Eval(UaeDeductionKind.LoanEmi, "percentage", new()
        {
            ["Salary.MonthlyGross"] = 8000m,
            ["Config.DeductionPercentage"] = 15m,
            ["Input.OutstandingLoanBalance"] = 5000m,
        });
        Assert.Equal(1200m, val);
        Assert.Equal(3800m, b.RemainingBalance);
    }

    // ── 3. Fine / Penalty Deduction ───────────────────────────────────────
    [Fact]
    public void Fine_PerOccurrence_WithMonthlyLimit_AppliesCap()
    {
        var (val, _) = Eval(UaeDeductionKind.Fine, "peroccurrence", new()
        {
            ["Input.IncidentCount"] = 3m,
            ["Config.AmountPerOccurrence"] = 200m, // 600
            ["Config.MonthlyFineLimit"] = 400m,
        }, maxCapEnabled: true);
        Assert.Equal(400m, val);
    }

    [Fact]
    public void Fine_Unapproved_BlockedToZero()
    {
        var (val, b) = Eval(UaeDeductionKind.Fine, "fixed", new()
        {
            ["Input.ApprovedFineAmount"] = 300m,
            ["Input.DeductionApprovedFlag"] = 0m,
        });
        Assert.Equal(0m, val);
        Assert.False(b.IsApproved);
        Assert.False(b.IsEligible);
    }

    // ── 4. Damage / Loss Recovery ─────────────────────────────────────────
    [Fact]
    public void DamageRecovery_Installment_WithMonthlyLimit_ComputesRemainingBalance()
    {
        var (val, b) = Eval(UaeDeductionKind.DamageRecovery, "installment", new()
        {
            ["Input.ApprovedDamageRecovery"] = 1200m,
            ["Input.DamageOutstandingBalance"] = 3000m,
            ["Config.MonthlyDamageLimit"] = 1000m,
        }, maxCapEnabled: true);
        Assert.Equal(1000m, val);
        Assert.Equal(2000m, b.RemainingBalance);
    }

    // ── 5. Notice Period Recovery ─────────────────────────────────────────
    [Fact]
    public void NoticePeriodRecovery_UnservedDays_ComputesFromWageAndDivisor()
    {
        var (val, b) = Eval(UaeDeductionKind.NoticePeriodRecovery, "unserveddays", new()
        {
            ["Salary.LastMonthlyWage"] = 9000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.NoticePeriodRequired"] = 30m,
            ["Input.NoticePeriodServed"] = 20m,
        }, salaryBase: "Salary.LastMonthlyWage");
        // Daily = 300, Unserved = 10 -> 3000
        Assert.Equal(3000m, val);
        Assert.Equal(10m, b.UnservedNoticeDays);
    }

    [Fact]
    public void NoticePeriodRecovery_ZeroUnservedDays_ReturnsZero()
    {
        var (val, _) = Eval(UaeDeductionKind.NoticePeriodRecovery, "unserveddays", new()
        {
            ["Salary.LastMonthlyWage"] = 9000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.UnservedNoticeDays"] = 0m,
        }, salaryBase: "Salary.LastMonthlyWage");
        Assert.Equal(0m, val);
    }

    // ── 6. Loss of Pay (LOP) ──────────────────────────────────────────────
    [Fact]
    public void Lop_MonthlyGross6000_Divisor30_2UnpaidDays_Returns400()
    {
        var (val, b) = Eval(UaeDeductionKind.Lop, "daily", new()
        {
            ["Salary.MonthlyGross"] = 6000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.ApprovedUnpaidDays"] = 2m,
        }, salaryBase: "Salary.MonthlyGross");
        Assert.Equal(200m, b.DailyWage);
        Assert.Equal(400m, val);
    }

    [Fact]
    public void Lop_BasicSalaryBasis_CustomDivisor26_CalculatesCorrectly()
    {
        var (val, _) = Eval(UaeDeductionKind.Lop, "daily", new()
        {
            ["Salary.Basic"] = 5200m,
            ["Config.PayrollDivisor"] = 26m,
            ["Input.ApprovedUnpaidDays"] = 3m,
        }, salaryBase: "Salary.Basic");
        Assert.Equal(600m, val);
    }

    [Fact]
    public void Lop_DuplicateFlag_BlocksDoubleDeduction()
    {
        var (val, b) = Eval(UaeDeductionKind.Lop, "daily", new()
        {
            ["Salary.MonthlyGross"] = 6000m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.ApprovedUnpaidDays"] = 2m,
            ["Input.DeductionDuplicateFlag"] = 1m,
        }, salaryBase: "Salary.MonthlyGross");
        Assert.Equal(0m, val);
        Assert.True(b.DuplicateBlocked);
    }

    // ── 7. Health Co-payment ──────────────────────────────────────────────
    [Fact]
    public void HealthCopay_PercentageWithMaxLimit_AppliesCap()
    {
        var (val, _) = Eval(UaeDeductionKind.HealthCopay, "percentage", new()
        {
            ["Input.EligibleMedicalBill"] = 4000m,
            ["Input.CopayPercentage"] = 20m, // 800
            ["Config.EmployeeCopayLimit"] = 500m,
        }, maxCapEnabled: true);
        Assert.Equal(500m, val);
    }

    [Fact]
    public void HealthCopay_Installment_RespectsOutstandingBalance()
    {
        var (val, b) = Eval(UaeDeductionKind.HealthCopay, "installment", new()
        {
            ["Input.ApprovedCopay"] = 300m,
            ["Input.OutstandingCopayBalance"] = 250m,
        });
        Assert.Equal(250m, val);
        Assert.Equal(0m, b.RemainingBalance);
    }

    // ── 8. Other Deduction ────────────────────────────────────────────────
    [Fact]
    public void OtherDeduction_FixedAndPerOccurrence_EvaluateCorrectly()
    {
        var (fixedVal, _) = Eval(UaeDeductionKind.OtherDeduction, "fixed", new()
        {
            ["Input.OtherDeductionAmount"] = 350m,
        });
        Assert.Equal(350m, fixedVal);

        var (occVal, _) = Eval(UaeDeductionKind.OtherDeduction, "peroccurrence", new()
        {
            ["Input.IncidentCount"] = 4m,
            ["Config.AmountPerOccurrence"] = 75m,
        });
        Assert.Equal(300m, occVal);
    }

    // ── Aggregate Safety, Rounding & Validation ───────────────────────────
    [Fact]
    public void AggregateDeductionSafety_FlagsExcessWithoutAlteringIndividualDeduction()
    {
        // Gross = 6000, 50% cap = 3000. Existing = 2500 + current 1000 = 3500 > 3000.
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "fixed", new()
        {
            ["Salary.MonthlyGross"] = 6000m,
            ["Input.ApprovedAdvanceInstalment"] = 1000m,
            ["Input.OutstandingAdvanceBalance"] = 2000m,
            ["Input.ExistingPeriodDeductions"] = 2500m,
            ["Config.AggregateDeductionLimitPct"] = 50m,
        });
        // Individual deduction is NOT arbitrarily altered
        Assert.Equal(1000m, val);
        Assert.Equal(3500m, b.AggregateDeductionsInPeriod);
        Assert.True(b.AggregateLimitExceeded);
        Assert.Contains("exceed", b.AggregateValidationMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Config.PayrollDivisor", 0)]
    [InlineData("Config.DeductionPercentage", 150)]
    [InlineData("Input.CopayPercentage", 120)]
    [InlineData("Input.ApprovedUnpaidDays", -1)]
    [InlineData("Input.ApprovedEMI", -50)]
    public void Validation_RejectsInvalidDeductionInputs(string key, decimal invalidValue)
    {
        var inputs = new Dictionary<string, decimal>
        {
            ["Salary.MonthlyGross"] = 6000m,
            ["Config.PayrollDivisor"] = 30m,
            [key] = invalidValue,
        };
        var err = GlobalPayrollUaeDeductionFormula.ValidateInputs(UaeDeductionKind.Lop, inputs);
        Assert.False(string.IsNullOrWhiteSpace(err));
    }

    // ── 9. Salary Advance & Loan Recovery Guided Methods & Safeguards ──────
    [Fact]
    public void SalaryAdvance_PromptExample_Approved12000_Outstanding8000_Instalment2000_Returns2000_Remaining6000()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "approvedinstalment", new()
        {
            ["Input.OriginalObligationAmount"] = 12000m,
            ["Input.AlreadyRecoveredAmount"] = 4000m,
            ["Input.OutstandingAdvanceBalance"] = 8000m,
            ["Input.ApprovedAdvanceInstalment"] = 2000m,
            ["Input.LoanRecordActiveFlag"] = 1m,
            ["Input.RecoveryStartDateReachedFlag"] = 1m,
        });
        Assert.Equal(2000m, val);
        Assert.Equal(6000m, b.RemainingBalance);
        Assert.Equal("SALARY_ADVANCE", b.ComponentCode);
        Assert.True(b.IsEligible);
    }

    [Fact]
    public void LoanRecovery_PromptExample_Outstanding10000_Fixed1500_Returns1500_Remaining8500()
    {
        var (val, b) = Eval(UaeDeductionKind.LoanEmi, "fixedinstalment", new()
        {
            ["Input.OriginalObligationAmount"] = 15000m,
            ["Input.AlreadyRecoveredAmount"] = 5000m,
            ["Input.OutstandingLoanBalance"] = 10000m,
            ["Config.DeductionFixedAmount"] = 1500m,
            ["Input.LoanRecordActiveFlag"] = 1m,
            ["Input.RecoveryStartDateReachedFlag"] = 1m,
        });
        Assert.Equal(1500m, val);
        Assert.Equal(8500m, b.RemainingBalance);
        Assert.Equal("LOAN_EMI", b.ComponentCode);
    }

    [Fact]
    public void SalaryAdvance_PercentageOfOutstandingBalance_RespectsMinAndMaxLimits()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "percentagebalance", new()
        {
            ["Input.OutstandingAdvanceBalance"] = 10000m,
            ["Config.DeductionPercentage"] = 25m, // 2500
            ["Config.MinMonthlyDeduction"] = 500m,
            ["Config.MaxMonthlyDeduction"] = 2000m,
        }, maxCapEnabled: true);
        Assert.Equal(2000m, val);
        Assert.Equal(8000m, b.RemainingBalance);
    }

    [Fact]
    public void LoanRecovery_FullOutstandingBalance_RequiresExplicitPolicyFlag()
    {
        // Policy disabled => AED 0
        var (blockedVal, _) = Eval(UaeDeductionKind.LoanEmi, "fullbalance", new()
        {
            ["Input.OutstandingLoanBalance"] = 4500m,
            ["Config.FullBalancePolicyAllowed"] = 0m,
        });
        Assert.Equal(0m, blockedVal);

        // Policy enabled => AED 4,500
        var (allowedVal, b) = Eval(UaeDeductionKind.LoanEmi, "fullbalance", new()
        {
            ["Input.OutstandingLoanBalance"] = 4500m,
            ["Config.FullBalancePolicyAllowed"] = 1m,
        });
        Assert.Equal(4500m, allowedVal);
        Assert.Equal(0m, b.RemainingBalance);
    }

    [Fact]
    public void LoanRecovery_InactiveCancelledOrRejected_ReturnsZero()
    {
        var (val, b) = Eval(UaeDeductionKind.LoanEmi, "approvedemi", new()
        {
            ["Input.OutstandingLoanBalance"] = 10000m,
            ["Input.ApprovedEMI"] = 1500m,
            ["Input.LoanRecordActiveFlag"] = 0m,
        });
        Assert.Equal(0m, val);
        Assert.False(b.RecordActive);
        Assert.False(b.IsEligible);
        Assert.Contains("inactive", b.EligibilityReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SalaryAdvance_BeforeRepaymentStartDate_DeferredToZero()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "approvedinstalment", new()
        {
            ["Input.OutstandingAdvanceBalance"] = 8000m,
            ["Input.ApprovedAdvanceInstalment"] = 2000m,
            ["Input.RecoveryStartDateReachedFlag"] = 0m,
        });
        Assert.Equal(0m, val);
        Assert.False(b.StartDateReached);
        Assert.Contains("start date", b.EligibilityReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LoanRecovery_DuplicatePayrollRerun_PreventedToZero()
    {
        var (val, b) = Eval(UaeDeductionKind.LoanEmi, "approvedemi", new()
        {
            ["Input.OutstandingLoanBalance"] = 10000m,
            ["Input.ApprovedEMI"] = 1500m,
            ["Input.DeductionDuplicateFlag"] = 1m,
        });
        Assert.Equal(0m, val);
        Assert.True(b.DuplicateBlocked);
    }

    [Fact]
    public void SalaryAdvance_MaxRecoverySalaryPctCap_CapsDeduction()
    {
        var (val, b) = Eval(UaeDeductionKind.SalaryAdvance, "approvedinstalment", new()
        {
            ["Salary.Basic"] = 6000m,
            ["Input.OutstandingAdvanceBalance"] = 8000m,
            ["Input.ApprovedAdvanceInstalment"] = 2000m,
            ["Config.MaxRecoverySalaryPct"] = 20m, // 20% of 6000 = 1200
        }, salaryBase: "Salary.Basic");
        Assert.Equal(1200m, val);
        Assert.Equal(6800m, b.RemainingBalance);
    }

    [Fact]
    public void ConditionalRecovery_RequiresActiveEmployeeAndPositiveSalaryAndBalance()
    {
        var (activeVal, _) = Eval(UaeDeductionKind.LoanEmi, "conditional", new()
        {
            ["Salary.MonthlyGross"] = 10000m,
            ["Input.OutstandingLoanBalance"] = 6000m,
            ["Input.ApprovedEMI"] = 1000m,
            ["Input.EmployeeActiveFlag"] = 1m,
        });
        Assert.Equal(1000m, activeVal);

        var (inactiveEmpVal, _) = Eval(UaeDeductionKind.LoanEmi, "conditional", new()
        {
            ["Salary.MonthlyGross"] = 10000m,
            ["Input.OutstandingLoanBalance"] = 6000m,
            ["Input.ApprovedEMI"] = 1000m,
            ["Input.EmployeeActiveFlag"] = 0m,
        });
        Assert.Equal(0m, inactiveEmpVal);
    }
}
