#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// UAE Configurable Overtime Formula Engine (UAE Federal Decree-Law No. 33 of 2021, Article 19).
/// Supports three independently configurable overtime rules evaluated through the standard AST engine:
/// 1. Normal Overtime: (Salary.Basic / Divisor / NormalHoursPerDay) × EligibleNormalOtHours × NormalOtMultiplier (min 1.25)
/// 2. Night Overtime (10:00 PM–4:00 AM): (Salary.Basic / Divisor / NormalHoursPerDay) × EligibleNightOtHours × NightOtMultiplier (min 1.50; excludes shift workers by default)
/// 3. Weekly Rest Day Overtime: (Salary.Basic / Divisor) × RestDaysWorked × RestDayOtMultiplier (min 1.50 when Paid; 0 when Substitute Rest Day granted)
/// </summary>
public static class GlobalPayrollUaeOvertimeFormula
{
    public const string FormulaCode = "UAE_OVERTIME";
    public const string ComponentCode = "OVERTIME";

    // Wage & Base Configuration Variables
    public const string BasicSalaryVar = "Salary.Basic";
    public const string DailyDivisorVar = "Config.OvertimeDailyDivisor";
    public const string LegacyPayrollDivisorVar = "Config.PayrollDivisor";
    public const string NormalHoursPerDayVar = "Config.NormalHoursPerDay";

    // Rule A — Normal OT Variables
    public const string NormalOtHoursVar = "Input.NormalOvertimeHours";
    public const string LegacyApprovedOtHoursVar = "Input.ApprovedOvertimeHours";
    public const string AttendanceOtHoursVar = "Attendance.OvertimeHours";
    public const string NormalOtMultiplierVar = "Config.NormalOtMultiplier";
    public const string LegacyOtMultiplierVar = "Config.OvertimeMultiplier";
    public const string NormalOtMaxHoursVar = "Config.NormalOtMaxHours";

    // Rule B — Night OT Variables
    public const string NightOtHoursVar = "Input.NightOvertimeHours";
    public const string AttendanceNightOtHoursVar = "Attendance.NightOvertimeHours";
    public const string NightOtMultiplierVar = "Config.NightOtMultiplier";
    public const string NightOtMaxHoursVar = "Config.NightOtMaxHours";
    public const string IsShiftWorkerVar = "Input.IsShiftWorker";
    public const string NightOtExcludeShiftWorkersVar = "Config.NightOtExcludeShiftWorkers";

    // Rule C — Weekly Rest Day OT Variables
    public const string RestDaysWorkedVar = "Input.RestDaysWorked";
    public const string LegacyRestDayOtHoursVar = "Input.RestDayOvertimeHours";
    public const string SubstituteRestDaysVar = "Input.SubstituteRestDays";
    public const string RestDayCompensationPaidVar = "Config.RestDayCompensationPaid";
    public const string RestDayOtMultiplierVar = "Config.RestDayOtMultiplier";

    // Governance & Guard Variables
    public const string ApprovedFlagVar = "Input.OvertimeApprovedFlag";
    public const string DuplicateFlagVar = "Input.OvertimeDuplicateFlag";

    // Statutory reference defaults (UAE Article 19 illustrative minimums)
    public const decimal DefaultDailyDivisor = 30m;
    public const decimal DefaultNormalHoursPerDay = 8m;
    public const decimal StatutoryMinNormalMultiplier = 1.25m;
    public const decimal StatutoryMinNightMultiplier = 1.50m;
    public const decimal StatutoryMinRestDayMultiplier = 1.50m;
    public const string DefaultNightWindowStart = "22:00";
    public const string DefaultNightWindowEnd = "04:00";
    public const string DefaultLegalProvenance =
        "UAE Federal Decree-Law No. 33 of 2021, Article 19 (Normal OT min +25%, Eligible Non-Shift Night OT 10 PM–4 AM min +50%, Weekly Rest Day substitute day or min +50% paid alternative).";

    public static bool IsUaeOvertimeFormula(
        string? mappedComponentCode,
        string? formulaCode,
        IReadOnlyCollection<string> variables)
    {
        if (string.Equals(formulaCode, FormulaCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(mappedComponentCode, ComponentCode, StringComparison.OrdinalIgnoreCase))
            return true;

        return variables.Any(v =>
            string.Equals(v, NormalOtHoursVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, NightOtHoursVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, RestDaysWorkedVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, NormalOtMultiplierVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, NightOtMultiplierVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, RestDayOtMultiplierVar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, DailyDivisorVar, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidateInputs(IReadOnlyDictionary<string, decimal> inputs)
    {
        if (inputs.TryGetValue(BasicSalaryVar, out var basic) && basic < 0m)
            return "Basic Salary cannot be negative.";

        var divisor = ResolveDivisor(inputs);
        if (divisor <= 0m || divisor > 366m)
            return "Daily Wage Divisor must be greater than 0 and at most 366.";

        var hoursPerDay = ResolveHoursPerDay(inputs);
        if (hoursPerDay <= 0m || hoursPerDay > 24m)
            return "Normal Working Hours per Day must be greater than 0 and at most 24.";

        if (inputs.TryGetValue(NormalOtHoursVar, out var normalHrs) && normalHrs < 0m)
            return "Normal Overtime Hours cannot be negative.";
        if (inputs.TryGetValue(LegacyApprovedOtHoursVar, out var legacyHrs) && legacyHrs < 0m)
            return "Approved Overtime Hours cannot be negative.";
        if (inputs.TryGetValue(NightOtHoursVar, out var nightHrs) && nightHrs < 0m)
            return "Night Overtime Hours cannot be negative.";
        if (inputs.TryGetValue(RestDaysWorkedVar, out var restDays) && restDays < 0m)
            return "Rest Days Worked cannot be negative.";
        if (inputs.TryGetValue(SubstituteRestDaysVar, out var subDays) && subDays < 0m)
            return "Substitute Rest Days cannot be negative.";

        if (inputs.TryGetValue(NormalOtMaxHoursVar, out var normalMax) && normalMax < 0m)
            return "Maximum Normal Overtime Hours cannot be negative.";
        if (inputs.TryGetValue(NightOtMaxHoursVar, out var nightMax) && nightMax < 0m)
            return "Maximum Night Overtime Hours cannot be negative.";

        if (inputs.TryGetValue(NormalOtMultiplierVar, out var normalMult) && normalMult < 1m)
            return "Normal Overtime Multiplier must be at least 1.00 (UAE statutory reference minimum: 1.25).";
        if (inputs.TryGetValue(NightOtMultiplierVar, out var nightMult) && nightMult < 1m)
            return "Night Overtime Multiplier must be at least 1.00 (UAE statutory reference minimum: 1.50).";
        if (inputs.TryGetValue(RestDayOtMultiplierVar, out var restMult) && restMult < 1m)
            return "Weekly Rest Day Multiplier must be at least 1.00 (UAE statutory reference minimum: 1.50).";

        if (inputs.TryGetValue(RestDayCompensationPaidVar, out var compMethod)
            && compMethod != 0m && compMethod != 1m)
            return "Rest Day Compensation Method must be 1 (Paid) or 0 (Substitute Rest Day).";

        return null;
    }

    public static void SeedSafeDefaults(IDictionary<string, decimal> inputs)
    {
        if (!inputs.ContainsKey(BasicSalaryVar))
            inputs[BasicSalaryVar] = 0m;

        var divisor = inputs.TryGetValue(DailyDivisorVar, out var dVal)
            ? dVal
            : inputs.TryGetValue(LegacyPayrollDivisorVar, out var legDiv) && legDiv > 0m
                ? legDiv
                : DefaultDailyDivisor;
        inputs[DailyDivisorVar] = divisor > 0m ? divisor : DefaultDailyDivisor;
        if (!inputs.ContainsKey(LegacyPayrollDivisorVar) || inputs[LegacyPayrollDivisorVar] <= 0m)
            inputs[LegacyPayrollDivisorVar] = inputs[DailyDivisorVar];

        var hoursPerDay = inputs.TryGetValue(NormalHoursPerDayVar, out var hVal)
            ? hVal
            : DefaultNormalHoursPerDay;
        inputs[NormalHoursPerDayVar] = hoursPerDay > 0m ? hoursPerDay : DefaultNormalHoursPerDay;

        // Bridge legacy ApprovedOvertimeHours / Attendance.OvertimeHours -> NormalOvertimeHours
        if (!inputs.ContainsKey(NormalOtHoursVar) || inputs[NormalOtHoursVar] == 0m)
        {
            if (inputs.TryGetValue(LegacyApprovedOtHoursVar, out var legacy) && legacy > 0m)
                inputs[NormalOtHoursVar] = legacy;
            else if (inputs.TryGetValue(AttendanceOtHoursVar, out var att) && att > 0m)
                inputs[NormalOtHoursVar] = att;
            else
                inputs[NormalOtHoursVar] = 0m;
        }
        if (!inputs.ContainsKey(LegacyApprovedOtHoursVar))
            inputs[LegacyApprovedOtHoursVar] = inputs[NormalOtHoursVar];

        if (!inputs.ContainsKey(NightOtHoursVar) || inputs[NightOtHoursVar] == 0m)
        {
            if (inputs.TryGetValue(AttendanceNightOtHoursVar, out var attNight) && attNight > 0m)
                inputs[NightOtHoursVar] = attNight;
            else
                inputs[NightOtHoursVar] = 0m;
        }

        if (!inputs.ContainsKey(RestDaysWorkedVar))
            inputs[RestDaysWorkedVar] = 0m;
        if (!inputs.ContainsKey(SubstituteRestDaysVar))
            inputs[SubstituteRestDaysVar] = 0m;

        if (!inputs.ContainsKey(NormalOtMultiplierVar) || inputs[NormalOtMultiplierVar] <= 0m)
        {
            inputs[NormalOtMultiplierVar] = inputs.TryGetValue(LegacyOtMultiplierVar, out var legacyMult) && legacyMult > 0m
                ? legacyMult
                : StatutoryMinNormalMultiplier;
        }
        if (!inputs.ContainsKey(LegacyOtMultiplierVar) || inputs[LegacyOtMultiplierVar] <= 0m)
            inputs[LegacyOtMultiplierVar] = inputs[NormalOtMultiplierVar];

        if (!inputs.ContainsKey(NightOtMultiplierVar) || inputs[NightOtMultiplierVar] <= 0m)
            inputs[NightOtMultiplierVar] = StatutoryMinNightMultiplier;
        if (!inputs.ContainsKey(RestDayOtMultiplierVar) || inputs[RestDayOtMultiplierVar] <= 0m)
            inputs[RestDayOtMultiplierVar] = StatutoryMinRestDayMultiplier;

        if (!inputs.ContainsKey(NormalOtMaxHoursVar))
            inputs[NormalOtMaxHoursVar] = 0m;
        if (!inputs.ContainsKey(NightOtMaxHoursVar))
            inputs[NightOtMaxHoursVar] = 0m;
        if (!inputs.ContainsKey(IsShiftWorkerVar))
            inputs[IsShiftWorkerVar] = 0m;
        if (!inputs.ContainsKey(NightOtExcludeShiftWorkersVar))
            inputs[NightOtExcludeShiftWorkersVar] = 1m;
        if (!inputs.ContainsKey(RestDayCompensationPaidVar))
            inputs[RestDayCompensationPaidVar] = 1m;
        if (!inputs.ContainsKey(ApprovedFlagVar))
            inputs[ApprovedFlagVar] = 1m;
        if (!inputs.ContainsKey(DuplicateFlagVar))
            inputs[DuplicateFlagVar] = 0m;
    }

    /// <summary>
    /// Builds the standard FormulaNode AST for UAE Overtime combining Normal OT, Night OT (with shift-worker guard),
    /// and Weekly Rest Day OT (with Paid vs Substitute Rest Day guard) — evaluated purely by GlobalPayrollFormulaEvaluator.
    /// </summary>
    public static FormulaNode BuildOvertimeAst(
        decimal? divisorOverride = null,
        decimal? normalHoursOverride = null,
        decimal? normalMultiplierOverride = null,
        decimal? nightMultiplierOverride = null,
        decimal? restDayMultiplierOverride = null,
        bool? excludeShiftWorkersOverride = null,
        bool? restDayPaidOverride = null,
        decimal? normalMaxHours = null,
        decimal? nightMaxHours = null)
    {
        FormulaNode divisorNode = divisorOverride is > 0m
            ? FormulaAstFactory.Number(divisorOverride.Value)
            : FormulaAstFactory.Var(DailyDivisorVar);

        FormulaNode hoursPerDayNode = normalHoursOverride is > 0m
            ? FormulaAstFactory.Number(normalHoursOverride.Value)
            : FormulaAstFactory.Var(NormalHoursPerDayVar);

        var dailyBasicWage = FormulaAstFactory.Binary("/", FormulaAstFactory.Var(BasicSalaryVar), divisorNode);
        var hourlyBasicWage = FormulaAstFactory.Binary("/", dailyBasicWage, hoursPerDayNode);

        // Rule A: Normal OT
        FormulaNode normalHoursNode = FormulaAstFactory.Var(NormalOtHoursVar);
        if (normalMaxHours is > 0m)
        {
            normalHoursNode = FormulaAstFactory.Call(
                "Min",
                normalHoursNode,
                FormulaAstFactory.Number(normalMaxHours.Value));
        }
        else
        {
            normalHoursNode = FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(NormalOtMaxHoursVar), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Call("Min", FormulaAstFactory.Var(NormalOtHoursVar), FormulaAstFactory.Var(NormalOtMaxHoursVar)),
                FormulaAstFactory.Var(NormalOtHoursVar));
        }

        FormulaNode normalMultNode = normalMultiplierOverride is >= 1m
            ? FormulaAstFactory.Number(normalMultiplierOverride.Value)
            : FormulaAstFactory.Var(NormalOtMultiplierVar);

        var normalOtAmount = FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var(NormalOtHoursVar), FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Binary("*", hourlyBasicWage, normalHoursNode),
                normalMultNode),
            FormulaAstFactory.Number(0m));

        // Rule B: Night OT (eligible non-shift workers by default)
        FormulaNode nightHoursNode = FormulaAstFactory.Var(NightOtHoursVar);
        if (nightMaxHours is > 0m)
        {
            nightHoursNode = FormulaAstFactory.Call(
                "Min",
                nightHoursNode,
                FormulaAstFactory.Number(nightMaxHours.Value));
        }
        else
        {
            nightHoursNode = FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(NightOtMaxHoursVar), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Call("Min", FormulaAstFactory.Var(NightOtHoursVar), FormulaAstFactory.Var(NightOtMaxHoursVar)),
                FormulaAstFactory.Var(NightOtHoursVar));
        }

        FormulaNode nightMultNode = nightMultiplierOverride is >= 1m
            ? FormulaAstFactory.Number(nightMultiplierOverride.Value)
            : FormulaAstFactory.Var(NightOtMultiplierVar);

        var rawNightAmount = FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var(NightOtHoursVar), FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Binary("*", hourlyBasicWage, nightHoursNode),
                nightMultNode),
            FormulaAstFactory.Number(0m));

        FormulaNode excludeShiftNode = excludeShiftWorkersOverride.HasValue
            ? FormulaAstFactory.Number(excludeShiftWorkersOverride.Value ? 1m : 0m)
            : FormulaAstFactory.Var(NightOtExcludeShiftWorkersVar);

        // If ExcludeShiftWorkers >= 1 AND IsShiftWorker >= 1 => 0, else rawNightAmount
        var nightOtAmount = FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">=", excludeShiftNode, FormulaAstFactory.Number(1m)),
                FormulaAstFactory.Binary(">=", FormulaAstFactory.Var(IsShiftWorkerVar), FormulaAstFactory.Number(1m))),
            FormulaAstFactory.Number(0m),
            rawNightAmount);

        // Rule C: Weekly Rest Day OT (Paid alternative vs Substitute Rest Day)
        FormulaNode restDayMultNode = restDayMultiplierOverride is >= 1m
            ? FormulaAstFactory.Number(restDayMultiplierOverride.Value)
            : FormulaAstFactory.Var(RestDayOtMultiplierVar);

        FormulaNode restDayPaidNode = restDayPaidOverride.HasValue
            ? FormulaAstFactory.Number(restDayPaidOverride.Value ? 1m : 0m)
            : FormulaAstFactory.Var(RestDayCompensationPaidVar);

        // Paid only if RestDayCompensationPaid >= 1 AND RestDaysWorked > 0 AND SubstituteRestDays <= 0
        var restDayOtAmount = FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">=", restDayPaidNode, FormulaAstFactory.Number(1m)),
                FormulaAstFactory.Binary(
                    "&&",
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var(RestDaysWorkedVar), FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Binary("<=", FormulaAstFactory.Var(SubstituteRestDaysVar), FormulaAstFactory.Number(0m)))),
            FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Binary("*", dailyBasicWage, FormulaAstFactory.Var(RestDaysWorkedVar)),
                restDayMultNode),
            FormulaAstFactory.Number(0m));

        var combined = FormulaAstFactory.Binary(
            "+",
            FormulaAstFactory.Binary("+", normalOtAmount, nightOtAmount),
            restDayOtAmount);

        // Guard: require ApprovedFlag > 0 and DuplicateFlag == 0, and floor at 0
        var guarded = FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var(ApprovedFlagVar), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary("<", FormulaAstFactory.Var(DuplicateFlagVar), FormulaAstFactory.Number(1m))),
            FormulaAstFactory.Call("Max", FormulaAstFactory.Number(0m), combined),
            FormulaAstFactory.Number(0m));

        return guarded;
    }

    public static GlobalPayrollUaeOvertimeSimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        decimal? astEvaluatedTotal = null,
        int precision = 2,
        string? rounding = "HalfUp",
        string nightWindowStart = DefaultNightWindowStart,
        string nightWindowEnd = DefaultNightWindowEnd,
        bool isLegallyVerified = false)
    {
        var basicSalary = Math.Max(0m, Get(inputs, BasicSalaryVar));
        var divisor = ResolveDivisor(inputs);
        if (divisor <= 0m) divisor = DefaultDailyDivisor;
        var hoursPerDay = ResolveHoursPerDay(inputs);
        if (hoursPerDay <= 0m) hoursPerDay = DefaultNormalHoursPerDay;

        var dailyBasicWage = basicSalary / divisor;
        var hourlyBasicWage = dailyBasicWage / hoursPerDay;

        var approved = Get(inputs, ApprovedFlagVar, 1m) > 0m;
        var duplicateBlocked = Get(inputs, DuplicateFlagVar, 0m) >= 1m;

        // Rule A — Normal OT
        var normalHours = Math.Max(0m, Get(inputs, NormalOtHoursVar));
        if (normalHours == 0m)
            normalHours = Math.Max(0m, Get(inputs, LegacyApprovedOtHoursVar));
        var normalMax = Math.Max(0m, Get(inputs, NormalOtMaxHoursVar));
        var normalAppliedHours = normalMax > 0m ? Math.Min(normalHours, normalMax) : normalHours;
        var normalMult = Get(inputs, NormalOtMultiplierVar, StatutoryMinNormalMultiplier);
        if (normalMult <= 0m) normalMult = StatutoryMinNormalMultiplier;
        var normalPremiumPct = Math.Round((normalMult - 1m) * 100m, 2, MidpointRounding.AwayFromZero);

        var normalEligible = approved && !duplicateBlocked && normalAppliedHours > 0m;
        decimal normalAmount = 0m;
        string normalReason;
        if (!approved)
            normalReason = "Excluded: Overtime hours are not approved.";
        else if (duplicateBlocked)
            normalReason = "Blocked: Duplicate approved overtime record detected for this period.";
        else if (normalAppliedHours <= 0m)
            normalReason = "No approved Normal OT hours recorded.";
        else
        {
            normalAmount = ApplyRounding(hourlyBasicWage * normalAppliedHours * normalMult, precision, rounding);
            normalReason = normalMax > 0m && normalHours > normalMax
                ? $"Eligible (capped from {normalHours:0.##}h to configured max {normalMax:0.##}h)."
                : "Eligible under Normal Overtime rule.";
        }

        var normalStep = normalEligible
            ? $"{hourlyBasicWage:0.##} × {normalAppliedHours:0.##} × {normalMult:0.##} = AED {normalAmount:N2}"
            : $"AED 0.00 ({normalReason})";

        // Rule B — Night OT
        var nightHours = Math.Max(0m, Get(inputs, NightOtHoursVar));
        var nightMax = Math.Max(0m, Get(inputs, NightOtMaxHoursVar));
        var nightAppliedHours = nightMax > 0m ? Math.Min(nightHours, nightMax) : nightHours;
        var nightMult = Get(inputs, NightOtMultiplierVar, StatutoryMinNightMultiplier);
        if (nightMult <= 0m) nightMult = StatutoryMinNightMultiplier;
        var nightPremiumPct = Math.Round((nightMult - 1m) * 100m, 2, MidpointRounding.AwayFromZero);
        var isShiftWorker = Get(inputs, IsShiftWorkerVar, 0m) >= 1m;
        var excludeShiftWorkers = Get(inputs, NightOtExcludeShiftWorkersVar, 1m) >= 1m;

        var nightEligible = approved && !duplicateBlocked && nightAppliedHours > 0m
            && !(excludeShiftWorkers && isShiftWorker);
        decimal nightAmount = 0m;
        string nightReason;
        if (!approved)
            nightReason = "Excluded: Overtime hours are not approved.";
        else if (duplicateBlocked)
            nightReason = "Blocked: Duplicate approved overtime record detected for this period.";
        else if (excludeShiftWorkers && isShiftWorker)
            nightReason = "Excluded: Shift workers are excluded from the special UAE Article 19 night overtime premium.";
        else if (nightAppliedHours <= 0m)
            nightReason = "No eligible Night OT hours recorded.";
        else
        {
            nightAmount = ApplyRounding(hourlyBasicWage * nightAppliedHours * nightMult, precision, rounding);
            nightReason = nightMax > 0m && nightHours > nightMax
                ? $"Eligible non-shift worker (capped from {nightHours:0.##}h to {nightMax:0.##}h; window {nightWindowStart}–{nightWindowEnd})."
                : $"Eligible non-shift worker ({nightWindowStart}–{nightWindowEnd} window).";
        }

        var nightStep = nightEligible
            ? $"{hourlyBasicWage:0.##} × {nightAppliedHours:0.##} × {nightMult:0.##} = AED {nightAmount:N2}"
            : $"AED 0.00 ({nightReason})";

        // Rule C — Weekly Rest Day OT
        var restDaysWorked = Math.Max(0m, Get(inputs, RestDaysWorkedVar));
        var substituteRestDays = Math.Max(0m, Get(inputs, SubstituteRestDaysVar));
        var compPaid = Get(inputs, RestDayCompensationPaidVar, 1m) >= 1m;
        var restDayCompMethod = compPaid ? "Paid" : "SubstituteRestDay";
        var restDayMult = Get(inputs, RestDayOtMultiplierVar, StatutoryMinRestDayMultiplier);
        if (restDayMult <= 0m) restDayMult = StatutoryMinRestDayMultiplier;
        var restDayPremiumPct = Math.Round((restDayMult - 1m) * 100m, 2, MidpointRounding.AwayFromZero);

        var restDayEligible = approved && !duplicateBlocked && compPaid && restDaysWorked > 0m && substituteRestDays <= 0m;
        decimal restDayAmount = 0m;
        string restDayReason;
        if (!approved)
            restDayReason = "Excluded: Rest day work is not approved.";
        else if (duplicateBlocked)
            restDayReason = "Blocked: Duplicate rest day overtime record detected.";
        else if (!compPaid || substituteRestDays > 0m)
            restDayReason = substituteRestDays > 0m
                ? $"Substitute Rest Day granted ({substituteRestDays:0.##} day(s)) — paid rest-day overtime is suppressed to prevent duplicate compensation."
                : "Compensation method is Substitute Rest Day — no cash overtime generated.";
        else if (restDaysWorked <= 0m)
            restDayReason = "No Weekly Rest Days worked recorded.";
        else
        {
            restDayAmount = ApplyRounding(dailyBasicWage * restDaysWorked * restDayMult, precision, rounding);
            restDayReason = "Eligible for Paid Weekly Rest Day compensation.";
        }

        var restDayStep = restDayEligible
            ? $"{dailyBasicWage:0.##} × {restDaysWorked:0.##} × {restDayMult:0.##} = AED {restDayAmount:N2}"
            : $"AED 0.00 ({restDayReason})";

        var sumTotal = ApplyRounding(normalAmount + nightAmount + restDayAmount, precision, rounding);
        var finalTotal = astEvaluatedTotal.HasValue
            ? ApplyRounding(Math.Max(0m, astEvaluatedTotal.Value), precision, rounding)
            : sumTotal;

        var warnings = new List<string>();
        if (normalMult < StatutoryMinNormalMultiplier)
            warnings.Add($"Normal OT multiplier ({normalMult:0.##}) is below the UAE Article 19 reference minimum (1.25 / +25%).");
        if (nightMult < StatutoryMinNightMultiplier)
            warnings.Add($"Night OT multiplier ({nightMult:0.##}) is below the UAE Article 19 reference minimum (1.50 / +50%).");
        if (compPaid && restDayMult < StatutoryMinRestDayMultiplier)
            warnings.Add($"Weekly Rest Day multiplier ({restDayMult:0.##}) is below the UAE Article 19 reference minimum (1.50 / +50%).");
        if (!isLegallyVerified)
            warnings.Add("Illustrative UAE statutory reference defaults active — verify legal compliance for applicable employee categories before publishing.");

        var summarySteps = new List<string>
        {
            $"Hourly Basic Wage: {basicSalary:0.##} / {divisor:0.##} / {hoursPerDay:0.##} = AED {Math.Round(hourlyBasicWage, 2, MidpointRounding.AwayFromZero):N2}",
            $"Daily Basic Wage: {basicSalary:0.##} / {divisor:0.##} = AED {Math.Round(dailyBasicWage, 2, MidpointRounding.AwayFromZero):N2}",
            $"Normal OT: {normalStep}",
            $"Night OT: {nightStep}",
            $"Weekly Rest Day OT: {restDayStep}",
            $"Total UAE Overtime Earnings: AED {finalTotal:N2}",
        };

        var explanation = duplicateBlocked
            ? "Overtime payout blocked because a duplicate approved overtime record was detected for this payroll period."
            : !approved
                ? "Overtime payout is AED 0.00 because overtime approval is required before payroll payout."
                : $"Calculated AED {finalTotal:N2} total UAE Overtime Earnings (Normal OT: AED {normalAmount:N2}, Night OT: AED {nightAmount:N2}, Weekly Rest Day: AED {restDayAmount:N2}) using Basic Salary AED {basicSalary:N2}, divisor {divisor:0.##}, and {hoursPerDay:0.##} normal hours/day.";

        return new GlobalPayrollUaeOvertimeSimulationBreakdownDto(
            BasicSalary: basicSalary,
            DailyDivisor: divisor,
            NormalHoursPerDay: hoursPerDay,
            HourlyBasicWage: Math.Round(hourlyBasicWage, 2, MidpointRounding.AwayFromZero),
            DailyBasicWage: Math.Round(dailyBasicWage, 2, MidpointRounding.AwayFromZero),
            NormalOtHours: normalHours,
            NormalOtMaxHours: normalMax > 0m ? normalMax : null,
            NormalOtAppliedHours: normalAppliedHours,
            NormalOtPremiumPct: normalPremiumPct,
            NormalOtMultiplier: normalMult,
            NormalOtEligible: normalEligible,
            NormalOtReason: normalReason,
            NormalOtAmount: normalAmount,
            NormalOtFormulaStep: normalStep,
            NightOtHours: nightHours,
            NightOtMaxHours: nightMax > 0m ? nightMax : null,
            NightOtAppliedHours: nightAppliedHours,
            NightOtPremiumPct: nightPremiumPct,
            NightOtMultiplier: nightMult,
            NightWindowStart: nightWindowStart,
            NightWindowEnd: nightWindowEnd,
            IsShiftWorker: isShiftWorker,
            ExcludeShiftWorkers: excludeShiftWorkers,
            NightOtEligible: nightEligible,
            NightOtReason: nightReason,
            NightOtAmount: nightAmount,
            NightOtFormulaStep: nightStep,
            RestDaysWorked: restDaysWorked,
            SubstituteRestDays: substituteRestDays,
            RestDayCompensationMethod: restDayCompMethod,
            RestDayPremiumPct: restDayPremiumPct,
            RestDayMultiplier: restDayMult,
            RestDayEligible: restDayEligible,
            RestDayReason: restDayReason,
            RestDayAmount: restDayAmount,
            RestDayFormulaStep: restDayStep,
            TotalOvertimeEarnings: finalTotal,
            DuplicateBlocked: duplicateBlocked,
            ApprovalRequired: true,
            Approved: approved,
            VerificationWarning: string.Join(" ", warnings),
            LegalProvenance: DefaultLegalProvenance,
            SummarySteps: summarySteps,
            Explanation: explanation);
    }

    private static decimal ResolveDivisor(IReadOnlyDictionary<string, decimal> inputs)
    {
        if (inputs.TryGetValue(DailyDivisorVar, out var d))
            return d;
        if (inputs.TryGetValue(LegacyPayrollDivisorVar, out var legacy) && legacy > 0m)
            return legacy;
        return DefaultDailyDivisor;
    }

    private static decimal ResolveHoursPerDay(IReadOnlyDictionary<string, decimal> inputs)
    {
        if (inputs.TryGetValue(NormalHoursPerDayVar, out var h))
            return h;
        return DefaultNormalHoursPerDay;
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
