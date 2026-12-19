#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

public enum UaeDeductionKind
{
    SalaryAdvance,
    LoanEmi,
    Fine,
    DamageRecovery,
    NoticePeriodRecovery,
    Lop,
    HealthCopay,
    OtherDeduction,
}

/// <summary>
/// Unified UAE Configurable Employee Deduction Formula Engine for Global Payroll (gp.*).
/// Supports all 8 UAE employee deduction categories through pure FormulaNode AST trees
/// evaluated by GlobalPayrollFormulaEvaluator, plus aggregate statutory safety validation.
/// </summary>
public static class GlobalPayrollUaeDeductionFormula
{
    // Shared governance & input variables
    public const string ApprovedFlagVar = "Input.DeductionApprovedFlag";
    public const string DuplicateFlagVar = "Input.DeductionDuplicateFlag";
    public const string RecordActiveFlagVar = "Input.LoanRecordActiveFlag";
    public const string StartDateReachedFlagVar = "Input.RecoveryStartDateReachedFlag";
    public const string EmployeeActiveFlagVar = "Input.EmployeeActiveFlag";
    public const string PayrollDivisorVar = "Config.PayrollDivisor";
    public const string DeductionPercentageVar = "Config.DeductionPercentage";
    public const string AmountPerOccurrenceVar = "Config.AmountPerOccurrence";
    public const string MinMonthlyDeductionVar = "Config.MinMonthlyDeduction";
    public const string MaxMonthlyDeductionVar = "Config.MaxMonthlyDeduction";
    public const string MaxRecoverySalaryPctVar = "Config.MaxRecoverySalaryPct";
    public const string FullBalancePolicyVar = "Config.FullBalancePolicyAllowed";
    public const string FixedAmountVar = "Config.DeductionFixedAmount";
    public const string IncidentCountVar = "Input.IncidentCount";
    public const string OtherDeductionAmountVar = "Input.OtherDeductionAmount";
    public const string OtherDeductionOutstandingVar = "Input.OtherDeductionOutstandingBalance";
    public const string OutstandingCopayBalanceVar = "Input.OutstandingCopayBalance";
    public const string MaxLopDaysVar = "Config.MaxLopDays";
    public const string NoticeRequiredVar = "Input.NoticePeriodRequired";
    public const string NoticeServedVar = "Input.NoticePeriodServed";
    public const string OriginalAmountVar = "Input.OriginalObligationAmount";
    public const string AlreadyRecoveredVar = "Input.AlreadyRecoveredAmount";
    public const string ExistingPeriodDeductionsVar = "Input.ExistingPeriodDeductions";
    public const string AggregateLimitPctVar = "Config.AggregateDeductionLimitPct";

    public const decimal DefaultDivisor = 30m;
    public const decimal DefaultAggregateLimitPct = 50m;

    public static UaeDeductionKind? ResolveKind(
        string? mappedComponentCode,
        string? formulaCode,
        IReadOnlyCollection<string>? variables = null)
    {
        var comp = (mappedComponentCode ?? "").Trim().ToUpperInvariant();
        var form = (formulaCode ?? "").Trim().ToUpperInvariant();

        if (comp == "SALARY_ADVANCE" || form == "UAE_SALARY_ADVANCE")
            return UaeDeductionKind.SalaryAdvance;
        if (comp == "LOAN_EMI" || form == "UAE_LOAN_EMI")
            return UaeDeductionKind.LoanEmi;
        if (comp == "FINE" || form == "UAE_FINE")
            return UaeDeductionKind.Fine;
        if (comp == "DAMAGE_RECOVERY" || form == "UAE_DAMAGE_RECOVERY")
            return UaeDeductionKind.DamageRecovery;
        if (comp == "NOTICE_PERIOD_RECOVERY" || form == "UAE_NOTICE_RECOVERY")
            return UaeDeductionKind.NoticePeriodRecovery;
        if (comp == "LOP" || form == "UAE_LOP")
            return UaeDeductionKind.Lop;
        if (comp == "HEALTH_COPAY" || form == "UAE_HEALTH_COPAY")
            return UaeDeductionKind.HealthCopay;
        if (comp == "OTHER_DEDUCTION" || form == "UAE_OTHER_DEDUCTION")
            return UaeDeductionKind.OtherDeduction;

        if (variables is not null)
        {
            if (variables.Any(v => v.Equals("Input.ApprovedAdvanceInstalment", StringComparison.OrdinalIgnoreCase)
                || v.Equals("Input.OutstandingAdvanceBalance", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.SalaryAdvance;
            if (variables.Any(v => v.Equals("Input.ApprovedEMI", StringComparison.OrdinalIgnoreCase)
                || v.Equals("Input.OutstandingLoanBalance", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.LoanEmi;
            if (variables.Any(v => v.Equals("Input.ApprovedFineAmount", StringComparison.OrdinalIgnoreCase)
                || v.Equals("Config.MonthlyFineLimit", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.Fine;
            if (variables.Any(v => v.Equals("Input.UnservedNoticeDays", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.NoticePeriodRecovery;
            if (variables.Any(v => v.Equals("Input.ApprovedUnpaidDays", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.Lop;
            if (variables.Any(v => v.Equals("Input.EligibleMedicalBill", StringComparison.OrdinalIgnoreCase)
                || v.Equals("Input.CopayPercentage", StringComparison.OrdinalIgnoreCase)
                || v.Equals("Input.ApprovedCopay", StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.HealthCopay;
            if (variables.Any(v => v.Equals(OtherDeductionAmountVar, StringComparison.OrdinalIgnoreCase)))
                return UaeDeductionKind.OtherDeduction;
        }

        return null;
    }

    public static string? ValidateInputs(UaeDeductionKind kind, IReadOnlyDictionary<string, decimal> inputs)
    {
        foreach (var (k, v) in inputs)
        {
            if (v < 0m && !k.Equals(ApprovedFlagVar, StringComparison.OrdinalIgnoreCase)
                       && !k.Equals(DuplicateFlagVar, StringComparison.OrdinalIgnoreCase))
            {
                return $"Input '{k}' cannot be negative.";
            }
        }

        if (inputs.TryGetValue(PayrollDivisorVar, out var divisor) && (divisor <= 0m || divisor > 366m))
            return "Payroll Divisor must be greater than 0 and at most 366.";

        if (inputs.TryGetValue(DeductionPercentageVar, out var pct) && (pct < 0m || pct > 100m))
            return "Deduction percentage must be between 0% and 100%.";

        if (inputs.TryGetValue(MaxRecoverySalaryPctVar, out var maxSalPct) && (maxSalPct < 0m || maxSalPct > 100m))
            return "Maximum recovery percentage of salary must be between 0% and 100%.";

        if (inputs.TryGetValue(MinMonthlyDeductionVar, out var minDed)
            && inputs.TryGetValue(MaxMonthlyDeductionVar, out var maxDed)
            && minDed > 0m && maxDed > 0m && minDed > maxDed)
            return "Minimum recovery amount cannot exceed maximum recovery limit per payroll period.";

        if (inputs.TryGetValue("Input.CopayPercentage", out var copayPct) && (copayPct < 0m || copayPct > 100m))
            return "Employee Co-payment percentage must be between 0% and 100%.";

        if (kind == UaeDeductionKind.Lop && inputs.TryGetValue(MaxLopDaysVar, out var maxLop) && maxLop < 0m)
            return "Maximum LOP days cannot be negative.";

        return null;
    }

    public static void SeedSafeDefaults(UaeDeductionKind kind, IDictionary<string, decimal> inputs)
    {
        if (!inputs.ContainsKey(ApprovedFlagVar)) inputs[ApprovedFlagVar] = 1m;
        if (!inputs.ContainsKey(DuplicateFlagVar)) inputs[DuplicateFlagVar] = 0m;
        if (!inputs.ContainsKey(RecordActiveFlagVar)) inputs[RecordActiveFlagVar] = 1m;
        if (!inputs.ContainsKey(StartDateReachedFlagVar)) inputs[StartDateReachedFlagVar] = 1m;
        if (!inputs.ContainsKey(EmployeeActiveFlagVar)) inputs[EmployeeActiveFlagVar] = 1m;
        if (!inputs.ContainsKey(PayrollDivisorVar) || inputs[PayrollDivisorVar] <= 0m)
            inputs[PayrollDivisorVar] = DefaultDivisor;
        if (!inputs.ContainsKey("Salary.MonthlyGross") && inputs.TryGetValue("Salary.Gross", out var g))
            inputs["Salary.MonthlyGross"] = g;
        if (!inputs.ContainsKey("Salary.Gross") && inputs.TryGetValue("Salary.MonthlyGross", out var mg))
            inputs["Salary.Gross"] = mg;
        if (!inputs.ContainsKey("Salary.LastMonthlyWage"))
        {
            inputs["Salary.LastMonthlyWage"] = inputs.TryGetValue("Salary.Basic", out var b) && b > 0m
                ? b
                : inputs.TryGetValue("Salary.MonthlyGross", out var m) ? m : 0m;
        }
        if (!inputs.ContainsKey("Salary.Basic")) inputs["Salary.Basic"] = 0m;
        if (!inputs.ContainsKey("Salary.MonthlyGross")) inputs["Salary.MonthlyGross"] = inputs["Salary.Basic"];
        if (!inputs.ContainsKey("Salary.SelectedComponents")) inputs["Salary.SelectedComponents"] = inputs["Salary.Basic"];
        if (!inputs.ContainsKey(MinMonthlyDeductionVar)) inputs[MinMonthlyDeductionVar] = 0m;
        if (!inputs.ContainsKey(MaxMonthlyDeductionVar)) inputs[MaxMonthlyDeductionVar] = 0m;
        if (!inputs.ContainsKey(MaxRecoverySalaryPctVar)) inputs[MaxRecoverySalaryPctVar] = 0m;
        if (!inputs.ContainsKey(FullBalancePolicyVar)) inputs[FullBalancePolicyVar] = 0m;
        if (!inputs.ContainsKey(DeductionPercentageVar)) inputs[DeductionPercentageVar] = 0m;
        if (!inputs.ContainsKey(AmountPerOccurrenceVar)) inputs[AmountPerOccurrenceVar] = 0m;
        if (!inputs.ContainsKey(IncidentCountVar)) inputs[IncidentCountVar] = 0m;
        if (!inputs.ContainsKey(FixedAmountVar)) inputs[FixedAmountVar] = 0m;

        // Kind-specific safe defaults
        switch (kind)
        {
            case UaeDeductionKind.SalaryAdvance:
                if (!inputs.ContainsKey("Input.ApprovedAdvanceInstalment")) inputs["Input.ApprovedAdvanceInstalment"] = 0m;
                if (!inputs.ContainsKey("Input.OutstandingAdvanceBalance")) inputs["Input.OutstandingAdvanceBalance"] = 0m;
                break;
            case UaeDeductionKind.LoanEmi:
                if (!inputs.ContainsKey("Input.ApprovedEMI")) inputs["Input.ApprovedEMI"] = 0m;
                if (!inputs.ContainsKey("Input.OutstandingLoanBalance")) inputs["Input.OutstandingLoanBalance"] = 0m;
                break;
            case UaeDeductionKind.Fine:
                if (!inputs.ContainsKey("Input.ApprovedFineAmount")) inputs["Input.ApprovedFineAmount"] = 0m;
                if (!inputs.ContainsKey("Config.MonthlyFineLimit")) inputs["Config.MonthlyFineLimit"] = 0m;
                break;
            case UaeDeductionKind.NoticePeriodRecovery:
                if (!inputs.ContainsKey("Input.UnservedNoticeDays"))
                {
                    var req = inputs.TryGetValue(NoticeRequiredVar, out var r) ? r : 0m;
                    var srv = inputs.TryGetValue(NoticeServedVar, out var s) ? s : 0m;
                    inputs["Input.UnservedNoticeDays"] = Math.Max(0m, req - srv);
                }
                break;
            case UaeDeductionKind.Lop:
                if (!inputs.ContainsKey("Input.ApprovedUnpaidDays"))
                {
                    inputs["Input.ApprovedUnpaidDays"] = inputs.TryGetValue("Attendance.LopDays", out var lop) ? lop : 0m;
                }
                if (!inputs.ContainsKey(MaxLopDaysVar)) inputs[MaxLopDaysVar] = 0m;
                break;
            case UaeDeductionKind.HealthCopay:
                if (!inputs.ContainsKey("Input.EligibleMedicalBill")) inputs["Input.EligibleMedicalBill"] = 0m;
                if (!inputs.ContainsKey("Input.CopayPercentage")) inputs["Input.CopayPercentage"] = 0m;
                if (!inputs.ContainsKey("Input.ApprovedCopay")) inputs["Input.ApprovedCopay"] = 0m;
                if (!inputs.ContainsKey(OutstandingCopayBalanceVar)) inputs[OutstandingCopayBalanceVar] = 0m;
                if (!inputs.ContainsKey("Config.EmployeeCopayLimit")) inputs["Config.EmployeeCopayLimit"] = 0m;
                break;
            case UaeDeductionKind.OtherDeduction:
                if (!inputs.ContainsKey(OtherDeductionAmountVar)) inputs[OtherDeductionAmountVar] = 0m;
                if (!inputs.ContainsKey(OtherDeductionOutstandingVar)) inputs[OtherDeductionOutstandingVar] = 0m;
                break;
        }
    }

    /// <summary>
    /// Builds a pure FormulaNode AST for any of the 8 UAE deduction types and calculation methods.
    /// Always guards on Input.DeductionApprovedFlag > 0 and Input.DeductionDuplicateFlag < 1 and floors at 0.
    /// </summary>
    public static FormulaNode BuildDeductionAst(
        UaeDeductionKind kind,
        string method = "Default",
        string salaryBaseVar = "Salary.MonthlyGross",
        bool maxCapEnabled = false)
    {
        var m = (method ?? "Default").Trim().ToLowerInvariant();
        FormulaNode core = kind switch
        {
            UaeDeductionKind.SalaryAdvance => BuildAdvanceOrLoanCore(
                m,
                approvedInstalmentVar: "Input.ApprovedAdvanceInstalment",
                outstandingBalanceVar: "Input.OutstandingAdvanceBalance",
                salaryBaseVar: salaryBaseVar,
                maxCapEnabled: maxCapEnabled),
            UaeDeductionKind.LoanEmi => BuildAdvanceOrLoanCore(
                m,
                approvedInstalmentVar: "Input.ApprovedEMI",
                outstandingBalanceVar: "Input.OutstandingLoanBalance",
                salaryBaseVar: salaryBaseVar,
                maxCapEnabled: maxCapEnabled),
            UaeDeductionKind.Fine => m switch
            {
                "peroccurrence" => ApplyOptionalCap(
                    FormulaAstFactory.Binary("*", FormulaAstFactory.Var(IncidentCountVar), FormulaAstFactory.Var(AmountPerOccurrenceVar)),
                    "Config.MonthlyFineLimit", maxCapEnabled),
                "percentage" => ApplyOptionalCap(
                    PctOf(salaryBaseVar, DeductionPercentageVar),
                    "Config.MonthlyFineLimit", maxCapEnabled),
                _ => ApplyOptionalCap(
                    FormulaAstFactory.Var("Input.ApprovedFineAmount"),
                    "Config.MonthlyFineLimit", maxCapEnabled),
            },
            UaeDeductionKind.DamageRecovery => m switch
            {
                "percentage" => ApplyOptionalCap(
                    FormulaAstFactory.Call(
                        "Min",
                        PctOf(salaryBaseVar, DeductionPercentageVar),
                        FormulaAstFactory.Var("Input.DamageOutstandingBalance")),
                    "Config.MonthlyDamageLimit", maxCapEnabled),
                "installment" => ApplyOptionalCap(
                    FormulaAstFactory.Call(
                        "Min",
                        FormulaAstFactory.Var("Input.ApprovedDamageRecovery"),
                        FormulaAstFactory.Var("Input.DamageOutstandingBalance")),
                    "Config.MonthlyDamageLimit", maxCapEnabled),
                _ => ApplyOptionalCap(
                    FormulaAstFactory.Var("Input.ApprovedDamageRecovery"),
                    "Config.MonthlyDamageLimit", maxCapEnabled),
            },
            UaeDeductionKind.NoticePeriodRecovery => m switch
            {
                "fixed" => ApplyOptionalCap(
                    FormulaAstFactory.Var(FixedAmountVar),
                    MaxMonthlyDeductionVar, maxCapEnabled),
                _ => ApplyOptionalCap(
                    FormulaAstFactory.If(
                        FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.UnservedNoticeDays"), FormulaAstFactory.Number(0m)),
                        FormulaAstFactory.Binary(
                            "*",
                            FormulaAstFactory.Binary("/", FormulaAstFactory.Var(salaryBaseVar), FormulaAstFactory.Var(PayrollDivisorVar)),
                            FormulaAstFactory.Var("Input.UnservedNoticeDays")),
                        FormulaAstFactory.Number(0m)),
                    MaxMonthlyDeductionVar, maxCapEnabled),
            },
            UaeDeductionKind.Lop => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.ApprovedUnpaidDays"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "*",
                    FormulaAstFactory.Binary("/", FormulaAstFactory.Var(salaryBaseVar), FormulaAstFactory.Var(PayrollDivisorVar)),
                    maxCapEnabled
                        ? FormulaAstFactory.Call("Min", FormulaAstFactory.Var("Input.ApprovedUnpaidDays"), FormulaAstFactory.Var(MaxLopDaysVar))
                        : FormulaAstFactory.Var("Input.ApprovedUnpaidDays")),
                FormulaAstFactory.Number(0m)),
            UaeDeductionKind.HealthCopay => m switch
            {
                "fixed" => ApplyOptionalCap(
                    FormulaAstFactory.Var("Input.ApprovedCopay"),
                    "Config.EmployeeCopayLimit", maxCapEnabled),
                "installment" => ApplyOptionalCap(
                    FormulaAstFactory.Call(
                        "Min",
                        FormulaAstFactory.Var("Input.ApprovedCopay"),
                        FormulaAstFactory.Var(OutstandingCopayBalanceVar)),
                    "Config.EmployeeCopayLimit", maxCapEnabled),
                _ => ApplyOptionalCap(
                    PctOf("Input.EligibleMedicalBill", "Input.CopayPercentage"),
                    "Config.EmployeeCopayLimit", maxCapEnabled),
            },
            UaeDeductionKind.OtherDeduction => m switch
            {
                "peroccurrence" => ApplyOptionalCap(
                    FormulaAstFactory.Binary("*", FormulaAstFactory.Var(IncidentCountVar), FormulaAstFactory.Var(AmountPerOccurrenceVar)),
                    MaxMonthlyDeductionVar, maxCapEnabled),
                "percentage" => ApplyOptionalCap(
                    PctOf(salaryBaseVar, DeductionPercentageVar),
                    MaxMonthlyDeductionVar, maxCapEnabled),
                "installment" => ApplyOptionalCap(
                    FormulaAstFactory.Call(
                        "Min",
                        FormulaAstFactory.Var(OtherDeductionAmountVar),
                        FormulaAstFactory.Var(OtherDeductionOutstandingVar)),
                    MaxMonthlyDeductionVar, maxCapEnabled),
                _ => ApplyOptionalCap(
                    FormulaAstFactory.Var(OtherDeductionAmountVar),
                    MaxMonthlyDeductionVar, maxCapEnabled),
            },
            _ => FormulaAstFactory.Number(0m),
        };

        var approvalAndDup = FormulaAstFactory.Binary(
            "&&",
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var(ApprovedFlagVar), FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Binary("<", FormulaAstFactory.Var(DuplicateFlagVar), FormulaAstFactory.Number(1m)));

        FormulaNode fullGuard = kind is UaeDeductionKind.SalaryAdvance or UaeDeductionKind.LoanEmi
            ? FormulaAstFactory.Binary(
                "&&",
                approvalAndDup,
                FormulaAstFactory.Binary(
                    "&&",
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var(RecordActiveFlagVar), FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Binary(
                        "&&",
                        FormulaAstFactory.Binary(">", FormulaAstFactory.Var(StartDateReachedFlagVar), FormulaAstFactory.Number(0m)),
                        FormulaAstFactory.Binary(">", FormulaAstFactory.Var(EmployeeActiveFlagVar), FormulaAstFactory.Number(0m)))))
            : approvalAndDup;

        return FormulaAstFactory.If(
            fullGuard,
            FormulaAstFactory.Call("Max", FormulaAstFactory.Number(0m), core),
            FormulaAstFactory.Number(0m));
    }

    private static FormulaNode BuildAdvanceOrLoanCore(
        string methodLower,
        string approvedInstalmentVar,
        string outstandingBalanceVar,
        string salaryBaseVar,
        bool maxCapEnabled)
    {
        var outBal = FormulaAstFactory.Var(outstandingBalanceVar);
        FormulaNode raw = methodLower switch
        {
            "fixedmonthly" or "fixedinstalment" => FormulaAstFactory.Var(FixedAmountVar),
            "percentage" => PctOf(salaryBaseVar, DeductionPercentageVar),
            "percentagebalance" => PctOf(outstandingBalanceVar, DeductionPercentageVar),
            "fullbalance" => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(FullBalancePolicyVar), FormulaAstFactory.Number(0m)),
                outBal,
                FormulaAstFactory.Number(0m)),
            "remainingbalance" => outBal,
            "conditional" => FormulaAstFactory.If(
                FormulaAstFactory.Binary(
                    "&&",
                    FormulaAstFactory.Binary(">", outBal, FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var(salaryBaseVar), FormulaAstFactory.Number(0m))),
                FormulaAstFactory.If(
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var(FixedAmountVar), FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Var(FixedAmountVar),
                    FormulaAstFactory.Var(approvedInstalmentVar)),
                FormulaAstFactory.Number(0m)),
            "fixed" => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(FixedAmountVar), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Var(FixedAmountVar),
                FormulaAstFactory.Var(approvedInstalmentVar)),
            _ => FormulaAstFactory.Var(approvedInstalmentVar),
        };

        // Apply optional minimum recovery floor when configured (> 0) and raw > 0
        var withFloor = FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">", raw, FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(MinMonthlyDeductionVar), FormulaAstFactory.Number(0m))),
            FormulaAstFactory.Call("Max", raw, FormulaAstFactory.Var(MinMonthlyDeductionVar)),
            raw);

        // Apply optional maximum monthly deduction cap
        var withPeriodCap = ApplyOptionalCap(
            withFloor,
            MaxMonthlyDeductionVar,
            maxCapEnabled || methodLower == "remainingbalance");

        // Apply optional maximum recovery % of salary cap (when > 0 and salary > 0)
        var salPctCapExpr = PctOf(salaryBaseVar, MaxRecoverySalaryPctVar);
        var withSalaryPctCap = FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(MaxRecoverySalaryPctVar), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(salaryBaseVar), FormulaAstFactory.Number(0m))),
            FormulaAstFactory.Call("Min", withPeriodCap, salPctCapExpr),
            withPeriodCap);

        // Hard safeguard: recovery MUST NEVER exceed actual outstanding balance
        return FormulaAstFactory.Call("Min", withSalaryPctCap, outBal);
    }

    public static GlobalPayrollUaeDeductionSimulationBreakdownDto ComputeBreakdown(
        UaeDeductionKind kind,
        IReadOnlyDictionary<string, decimal> inputs,
        decimal evaluatedAmount,
        string? calculationMethod = null,
        int precision = 2,
        string? rounding = "HalfUp",
        bool isLegallyVerified = false)
    {
        var approved = Get(inputs, ApprovedFlagVar, 1m) > 0m;
        var duplicateBlocked = Get(inputs, DuplicateFlagVar, 0m) >= 1m;
        var recordActive = Get(inputs, RecordActiveFlagVar, 1m) > 0m;
        var startDateReached = Get(inputs, StartDateReachedFlagVar, 1m) > 0m;
        var employeeActive = Get(inputs, EmployeeActiveFlagVar, 1m) > 0m;
        var minLimit = Get(inputs, MinMonthlyDeductionVar);
        var maxSalaryPct = Get(inputs, MaxRecoverySalaryPctVar);
        var divisor = Get(inputs, PayrollDivisorVar, DefaultDivisor);
        if (divisor <= 0m) divisor = DefaultDivisor;

        var gross = Get(inputs, "Salary.MonthlyGross", Get(inputs, "Salary.Gross", Get(inputs, "Salary.Basic")));
        var basic = Get(inputs, "Salary.Basic");
        var lastWage = Get(inputs, "Salary.LastMonthlyWage", gross > 0m ? gross : basic);
        var pct = kind == UaeDeductionKind.HealthCopay
            ? Get(inputs, "Input.CopayPercentage")
            : Get(inputs, DeductionPercentageVar);

        var incidents = Get(inputs, IncidentCountVar);
        var perOccurrence = Get(inputs, AmountPerOccurrenceVar);
        var originalAmt = Get(inputs, OriginalAmountVar);
        var alreadyRec = Get(inputs, AlreadyRecoveredVar);
        var unpaidDays = Get(inputs, "Input.ApprovedUnpaidDays");
        var medicalBill = Get(inputs, "Input.EligibleMedicalBill");
        var noticeReq = Get(inputs, NoticeRequiredVar);
        var noticeSrv = Get(inputs, NoticeServedVar);
        var unservedDays = Get(inputs, "Input.UnservedNoticeDays");

        decimal salaryBase = kind switch
        {
            UaeDeductionKind.NoticePeriodRecovery => lastWage,
            UaeDeductionKind.Lop => gross > 0m ? gross : basic,
            _ => gross > 0m ? gross : basic,
        };
        decimal dailyWage = divisor > 0m ? Math.Round(salaryBase / divisor, 4, MidpointRounding.AwayFromZero) : 0m;

        decimal outstanding = kind switch
        {
            UaeDeductionKind.SalaryAdvance => Get(inputs, "Input.OutstandingAdvanceBalance"),
            UaeDeductionKind.LoanEmi => Get(inputs, "Input.OutstandingLoanBalance"),
            UaeDeductionKind.DamageRecovery => Get(inputs, "Input.DamageOutstandingBalance"),
            UaeDeductionKind.HealthCopay => Get(inputs, OutstandingCopayBalanceVar),
            UaeDeductionKind.OtherDeduction => Get(inputs, OtherDeductionOutstandingVar),
            _ => 0m,
        };

        decimal approvedAmt = kind switch
        {
            UaeDeductionKind.SalaryAdvance => Get(inputs, "Input.ApprovedAdvanceInstalment"),
            UaeDeductionKind.LoanEmi => Get(inputs, "Input.ApprovedEMI"),
            UaeDeductionKind.Fine => Get(inputs, "Input.ApprovedFineAmount"),
            UaeDeductionKind.DamageRecovery => Get(inputs, "Input.ApprovedDamageRecovery"),
            UaeDeductionKind.NoticePeriodRecovery => Get(inputs, FixedAmountVar),
            UaeDeductionKind.HealthCopay => Get(inputs, "Input.ApprovedCopay"),
            UaeDeductionKind.OtherDeduction => Get(inputs, OtherDeductionAmountVar),
            _ => 0m,
        };

        decimal maxLimit = kind switch
        {
            UaeDeductionKind.Fine => Get(inputs, "Config.MonthlyFineLimit"),
            UaeDeductionKind.DamageRecovery => Get(inputs, "Config.MonthlyDamageLimit"),
            UaeDeductionKind.HealthCopay => Get(inputs, "Config.EmployeeCopayLimit"),
            _ => Get(inputs, MaxMonthlyDeductionVar),
        };

        var finalDeduction = ApplyRounding(Math.Max(0m, evaluatedAmount), precision, rounding);
        var remainingBalance = outstanding > 0m ? Math.Max(0m, outstanding - finalDeduction) : 0m;

        var (label, provenance) = kind switch
        {
            UaeDeductionKind.SalaryAdvance => ("Salary Advance Recovery",
                "UAE Federal Decree-Law No. 33 of 2021, Article 25 — Salary advance recovery requires employee/payroll approval and cannot exceed outstanding advance balance."),
            UaeDeductionKind.LoanEmi => ("Loan Recovery / EMI",
                "UAE Federal Decree-Law No. 33 of 2021, Article 25 — Approved loan EMI recovery cannot exceed the remaining outstanding loan balance."),
            UaeDeductionKind.Fine => ("Fine / Penalty Deduction",
                "UAE Federal Decree-Law No. 33 of 2021, Article 39 — Disciplinary fines require formal authorization and are subject to statutory monthly limits (5% reference)."),
            UaeDeductionKind.DamageRecovery => ("Damage / Loss Recovery",
                "UAE Federal Decree-Law No. 33 of 2021, Article 25 — Damage/loss recovery requires formal approval and is subject to the 5-days-wage monthly statutory reference cap unless court-ordered."),
            UaeDeductionKind.NoticePeriodRecovery => ("Notice Period Recovery",
                "UAE Federal Decree-Law No. 33 of 2021, Article 43 — Notice shortfall compensation applies only when termination notice eligibility and approval are validated."),
            UaeDeductionKind.Lop => ("Loss of Pay (LOP)",
                "UAE Global Payroll LOP — Uses approved unpaid leave/attendance days divided by configured payroll divisor; guarded against duplicate LOP deduction."),
            UaeDeductionKind.HealthCopay => ("Health Co-payment",
                "UAE Health Insurance Co-payment — Deducts only approved employee co-payment share; employer insurance premiums are strictly excluded."),
            _ => ("Other Deduction",
                "UAE Configurable Other Deduction — Requires explicit approval and respects configured monthly caps and aggregate statutory deduction safety."),
        };

        // Aggregate deduction safety check (never alters individual deduction amounts!)
        var existingPeriodDeductions = Get(inputs, ExistingPeriodDeductionsVar);
        var aggregateTotal = existingPeriodDeductions + finalDeduction;
        var aggregateLimitPct = Get(inputs, AggregateLimitPctVar, DefaultAggregateLimitPct);
        var aggregateCapAmount = gross > 0m && aggregateLimitPct > 0m
            ? Math.Round(gross * (aggregateLimitPct / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;
        var aggregateExceeded = aggregateCapAmount > 0m && aggregateTotal > aggregateCapAmount;
        var aggregateMsg = aggregateExceeded
            ? $"Aggregate deduction warning: Total period deductions (AED {aggregateTotal:N2}) exceed the configured {aggregateLimitPct:0.##}% statutory reference cap (AED {aggregateCapAmount:N2} of AED {gross:N2} wage). Individual deductions are preserved unaltered — review before payroll release."
            : aggregateCapAmount > 0m
                ? $"Within aggregate safety cap: AED {aggregateTotal:N2} / AED {aggregateCapAmount:N2} ({aggregateLimitPct:0.##}% reference limit)."
                : "Aggregate deduction limit check active during payroll run.";

        var isAdvanceOrLoan = kind is UaeDeductionKind.SalaryAdvance or UaeDeductionKind.LoanEmi;
        var isEligible = approved && !duplicateBlocked
            && (!isAdvanceOrLoan || (recordActive && startDateReached && employeeActive))
            && finalDeduction > 0m;
        var eligibilityReason = !approved
            ? "Excluded: Approval is required before this deduction can enter payroll."
            : duplicateBlocked
                ? "Blocked: Duplicate deduction detected for the same employee and payroll period."
                : isAdvanceOrLoan && !recordActive
                    ? "Excluded: Advance / Loan record is inactive, cancelled, rejected, or closed (AED 0.00 deducted)."
                    : isAdvanceOrLoan && !startDateReached
                        ? "Deferred: Payroll period is before the approved repayment start date (AED 0.00 deducted)."
                        : isAdvanceOrLoan && !employeeActive
                            ? "Excluded: Employee is not active for payroll recovery (AED 0.00 deducted)."
                            : finalDeduction <= 0m
                                ? "Zero deduction: No positive recoverable amount, balance, or unpaid days."
                                : $"Eligible employee deduction — reduces Net Pay by AED {finalDeduction:N2}.";

        var steps = new List<string>();
        if (kind == UaeDeductionKind.Lop)
        {
            steps.Add($"Daily LOP Wage = {salaryBase:0.##} / {divisor:0.##} = AED {Math.Round(dailyWage, 2):N2}");
            steps.Add($"LOP Deduction = {Math.Round(dailyWage, 2):0.##} × {unpaidDays:0.##} unpaid day(s) = AED {finalDeduction:N2}");
        }
        else if (kind == UaeDeductionKind.NoticePeriodRecovery)
        {
            steps.Add($"Daily Notice Wage = {salaryBase:0.##} / {divisor:0.##} = AED {Math.Round(dailyWage, 2):N2}");
            steps.Add($"Notice Recovery = {Math.Round(dailyWage, 2):0.##} × {unservedDays:0.##} unserved day(s) = AED {finalDeduction:N2}");
        }
        else if (kind == UaeDeductionKind.HealthCopay && medicalBill > 0m && pct > 0m)
        {
            steps.Add($"Co-pay = AED {medicalBill:N2} × {pct:0.##}% = AED {Math.Round(medicalBill * pct / 100m, 2):N2}");
            if (maxLimit > 0m)
                steps.Add($"Capped at configured limit AED {maxLimit:N2} → Final Deduction: AED {finalDeduction:N2}");
        }
        else if (incidents > 0m && perOccurrence > 0m)
        {
            steps.Add($"Per Occurrence = {incidents:0.##} × AED {perOccurrence:N2} = AED {finalDeduction:N2}");
        }
        else if (pct > 0m && salaryBase > 0m)
        {
            steps.Add($"Percentage = AED {salaryBase:N2} × {pct:0.##}% = AED {Math.Round(salaryBase * pct / 100m, 2):N2}");
        }
        else
        {
            steps.Add($"Approved Recovery Amount: AED {approvedAmt:N2}");
        }

        if (outstanding > 0m)
            steps.Add($"Outstanding Balance: AED {outstanding:N2} → Remaining After Recovery: AED {remainingBalance:N2}");
        if (maxLimit > 0m)
            steps.Add($"Configured Monthly Limit: AED {maxLimit:N2}");
        steps.Add($"Final {label}: AED {finalDeduction:N2}");

        var warning = isLegallyVerified
            ? ""
            : "Illustrative UAE statutory reference defaults active — verify legal compliance for applicable employee categories before publishing.";

        var explanation = !approved
            ? $"{label} blocked (AED 0.00) because formal approval is required."
            : duplicateBlocked
                ? $"{label} blocked (AED 0.00) to prevent duplicate recovery in the same payroll period."
                : $"Calculated AED {finalDeduction:N2} for {label}{(outstanding > 0m ? $" (Remaining Balance: AED {remainingBalance:N2})" : "")}.";

        var componentCode = kind switch
        {
            UaeDeductionKind.SalaryAdvance => "SALARY_ADVANCE",
            UaeDeductionKind.LoanEmi => "LOAN_EMI",
            UaeDeductionKind.Fine => "FINE",
            UaeDeductionKind.DamageRecovery => "DAMAGE_RECOVERY",
            UaeDeductionKind.NoticePeriodRecovery => "NOTICE_PERIOD_RECOVERY",
            UaeDeductionKind.Lop => "LOP",
            UaeDeductionKind.HealthCopay => "HEALTH_COPAY",
            _ => "OTHER_DEDUCTION",
        };

        return new GlobalPayrollUaeDeductionSimulationBreakdownDto(
            DeductionType: kind.ToString(),
            DeductionLabel: label,
            CalculationMethod: string.IsNullOrWhiteSpace(calculationMethod) ? "Configured Formula" : calculationMethod,
            SalaryBase: salaryBase,
            Divisor: divisor,
            DailyWage: Math.Round(dailyWage, 2, MidpointRounding.AwayFromZero),
            Percentage: pct,
            OccurrenceCount: incidents,
            AmountPerOccurrence: perOccurrence,
            OriginalAmount: originalAmt,
            AlreadyRecovered: alreadyRec,
            OutstandingBalance: outstanding,
            ApprovedAmount: approvedAmt,
            ConfiguredMaximum: maxLimit > 0m ? maxLimit : null,
            NoticePeriodRequired: noticeReq,
            NoticePeriodServed: noticeSrv,
            UnservedNoticeDays: unservedDays,
            ApprovedUnpaidDays: unpaidDays,
            EligibleMedicalBill: medicalBill,
            CalculatedDeduction: finalDeduction,
            FinalDeduction: finalDeduction,
            RemainingBalance: remainingBalance,
            IsApproved: approved,
            DuplicateBlocked: duplicateBlocked,
            IsEligible: isEligible,
            EligibilityReason: eligibilityReason,
            LegalProvenance: provenance,
            VerificationWarning: warning,
            AggregateDeductionsInPeriod: aggregateTotal,
            AggregateLimitExceeded: aggregateExceeded,
            AggregateValidationMessage: aggregateMsg,
            FormulaSteps: steps,
            Explanation: explanation,
            MinimumRecoveryLimit: minLimit > 0m ? minLimit : null,
            MaxRecoverySalaryPct: maxSalaryPct > 0m ? maxSalaryPct : null,
            RecordActive: recordActive,
            StartDateReached: startDateReached,
            ComponentCode: componentCode);
    }

    private static FormulaNode PctOf(string baseVar, string pctVar) =>
        FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary("*", FormulaAstFactory.Var(baseVar), FormulaAstFactory.Var(pctVar)),
            FormulaAstFactory.Number(100m));

    private static FormulaNode ApplyOptionalCap(FormulaNode expr, string capVar, bool enabled)
    {
        if (!enabled) return expr;
        return FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var(capVar), FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Call("Min", expr, FormulaAstFactory.Var(capVar)),
            expr);
    }

    private static decimal Get(IReadOnlyDictionary<string, decimal> inputs, string key, decimal fallback = 0m) =>
        inputs.TryGetValue(key, out var v) ? v : fallback;

    private static decimal ApplyRounding(decimal value, int precision, string? rounding)
    {
        var p = Math.Clamp(precision, 0, 6);
        var factor = (decimal)Math.Pow(10, p);
        return (rounding ?? "HalfUp").Trim().ToLowerInvariant() switch
        {
            "floor" or "down" => Math.Floor(value * factor) / factor,
            "ceil" or "ceiling" or "up" => Math.Ceiling(value * factor) / factor,
            "halfeven" or "bankers" => Math.Round(value, p, MidpointRounding.ToEven),
            _ => Math.Round(value, p, MidpointRounding.AwayFromZero),
        };
    }
}
