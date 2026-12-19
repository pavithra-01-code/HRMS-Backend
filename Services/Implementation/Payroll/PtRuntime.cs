namespace Hrms.Services.Implementation.Payroll;

/// <summary>Inputs for half-yearly PT; loaded by the coordinator from payroll history / employee master.</summary>
public sealed record PtRuntimeContext(
    decimal PriorPeriodGross,
    decimal PriorPtDeducted,
    DateOnly? JoinDate = null,
    DateOnly? TerminationDate = null,
    bool IsPtExempt = false,
    string? ExemptReason = null,
    int PayrollYear = 0,
    long? CurrentPayrollRunId = null,
    IReadOnlyList<int>? EligibleMonthsInPeriod = null,
    /// <summary>Sum of MonthlyAdvance amounts from Deferred zero-pay months in this assessment period.</summary>
    decimal PriorDeferredAdvances = 0);

public sealed record PtCalculationSnapshot(
    string CalculationMethod,
    string AssessmentPeriodKey,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly? JoinDate,
    string MonthsConsidered,
    decimal CurrentEarnedGross,
    decimal CumulativeEarnedGross,
    decimal SelectedSlabAmount,
    decimal HalfYearlyLiability,
    decimal MonthlyAdvance,
    decimal PreviousDeductions,
    decimal FinalAdjustment,
    decimal CurrentDeduction,
    decimal CreditRefund,
    string MonthAction,
    string? WageBaseMethodUsed,
    string? RuleCode,
    string Status);
