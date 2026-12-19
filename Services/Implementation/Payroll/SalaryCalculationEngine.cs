namespace Hrms.Services.Implementation.Payroll;

public sealed record PayComponentSpec(
    string Code,
    string Name,
    string ComponentType,
    string FormulaType,
    decimal? Percentage,
    string? PercentageOf,
    decimal? FixedAmount,
    decimal? CapAmount,
    bool IsProratable,
    bool IsPfEligible,
    bool IsEsiEligible,
    int DisplayOrder,
    bool IncludeInGross = true,
    bool IsPtEligible = false,
    bool IsLwfEligible = false,
    bool IsTaxable = false);

/// <param name="DeductionMonthsCsv">Comma-separated months (1-12) when the rule applies (e.g. PT "3,9"). Null = every month.</param>
/// <param name="BandsJson">Optional JSON array of {min,max,amount} income bands for PT/LWF. When set, FixedAmount is ignored.</param>
public sealed record StatutorySpec(
    string RuleType,
    string? State,
    decimal? EmployeeRate,
    decimal? FixedAmount,
    decimal? MinSalary,
    decimal? MaxSalary,
    bool Applies = true,
    decimal? EmployerRate = null,
    string? DeductionMonthsCsv = null,
    string? BandsJson = null,
    string? RuleCode = null,
    Guid? RulePublicId = null,
    string? WageBaseType = null,
    IReadOnlyList<string>? WageComponentCodes = null,
    decimal? EmployerFixedAmount = null,
    string? ContributionType = null,
    string? ConditionsJson = null,
    string? TaxRegime = null,
    string? FinancialYear = null);

public sealed record AttendanceInput(
    decimal WorkingDays,
    decimal DaysWorked,
    decimal LeaveDays,
    decimal LateDays,
    decimal PaidLeaveDays,
    decimal NightShiftDays,
    decimal OtherApprovedPaidDays = 0,
    decimal UnpaidDays = 0,
    decimal ExplicitLopDays = 0);

/// <param name="Mode">ProratedEarnings (default, preserves historic India totals) or SeparateLOPDeduction.</param>
public sealed record LopPolicy(
    string Mode = "ProratedEarnings",
    decimal? DenominatorDays = null,
    string WageBase = "Gross");

public sealed record PayComponentResult(string Code, string Name, string ComponentType, decimal Amount, int DisplayOrder);

public sealed record PayLineResult(
    decimal MasterSalary,
    AttendanceInput Attendance,
    IReadOnlyList<PayComponentResult> Lines,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    IReadOnlyList<PayComponentResult>? EmployerLines = null,
    string? CalculationTrace = null,
    IReadOnlyList<string>? RuleVersions = null,
    decimal LopDeductionAmount = 0,
    string LopMode = "ProratedEarnings",
    TdsCalculationSnapshot? Tds = null,
    PtCalculationSnapshot? Pt = null);

/// <summary>YTD + projection inputs for yearly TDS; optional for monthly mode.</summary>
public sealed record TdsRuntimeContext(
    decimal YtdTaxableIncomePrior,
    decimal YtdTdsDeductedPrior,
    int RemainingSalaryPaymentsAfterCurrent,
    decimal PreviousEmployerIncome = 0,
    decimal PreviousEmployerTds = 0,
    bool IsOnHold = false,
    string? HoldReason = null,
    int ConflictingRuleCount = 0);

public sealed record TdsCalculationSnapshot(
    string CalculationMode,
    string? RuleCode,
    string? TaxRegime,
    decimal MonthlyTaxableIncome,
    decimal EstimatedAnnualTaxableIncome,
    decimal AnnualTaxLiability,
    decimal YtdTdsDeducted,
    decimal CurrentTds,
    decimal RemainingTax,
    int RemainingSalaryPayments,
    string Status,
    string? UnsupportedFlags = null);

/// <summary>
/// Configurable salary engine. Net = Gross − employee deductions. Employer lines are informational only.
/// Payable days = DaysWorked + PaidLeaveDays + OtherApprovedPaidDays (paid leave must not reduce salary).
/// LOP applies once: either via ProratedEarnings factor or SeparateLOPDeduction — never both.
/// </summary>
public static class SalaryCalculationEngine
{
    public const string Master = "MASTER";
    public const string Basic = "BASIC";
    public const string Gross = "GROSS";
    public const string PfWage = "PFWAGE";
    public const string EsiWage = "ESIWAGE";
    public const string PtWage = "PTWAGE";
    public const string LwfWage = "LWFWAGE";
    public const string LopCode = "LOP";

    public static PayLineResult Calculate(
        decimal masterSalary,
        IReadOnlyList<PayComponentSpec> components,
        IReadOnlyList<StatutorySpec> statutes,
        AttendanceInput attendance,
        IReadOnlyDictionary<string, decimal>? overrides = null,
        int payrollMonth = 0,
        decimal? approvedTaxDeductionAnnual = null,
        string? taxRegime = null,
        IReadOnlyList<TaxSlabBand>? taxSlabs = null,
        LopPolicy? lopPolicy = null,
        TdsRuntimeContext? tdsContext = null,
        PtRuntimeContext? ptContext = null)
    {
        if (masterSalary < 0) throw new InvalidOperationException("Master salary cannot be negative.");
        ValidateGraph(components);

        var policy = lopPolicy ?? new LopPolicy();
        var separateLop = policy.Mode.Equals("SeparateLOPDeduction", StringComparison.OrdinalIgnoreCase);
        if (!separateLop && !policy.Mode.Equals("ProratedEarnings", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(policy.Mode))
            throw new InvalidOperationException($"Unsupported LOP mode '{policy.Mode}'. Use ProratedEarnings or SeparateLOPDeduction.");

        var working = attendance.WorkingDays < 0 ? 0 : attendance.WorkingDays;
        var worked = attendance.DaysWorked < 0 ? 0 : attendance.DaysWorked;
        var paidLeave = attendance.PaidLeaveDays < 0 ? 0 : attendance.PaidLeaveDays;
        var otherPaid = attendance.OtherApprovedPaidDays < 0 ? 0 : attendance.OtherApprovedPaidDays;
        if (worked > working) worked = working;
        // Payable days include paid leave so approved leave does not reduce salary.
        var payable = Math.Min(working, worked + paidLeave + otherPaid);
        var lopDays = attendance.ExplicitLopDays > 0
            ? Math.Min(working, attendance.ExplicitLopDays)
            : Math.Max(0, working - payable);
        var factor = separateLop || working == 0 ? 1m : payable / working;
        var snapshot = attendance with
        {
            WorkingDays = working,
            DaysWorked = worked,
            PaidLeaveDays = paidLeave,
            OtherApprovedPaidDays = otherPaid,
            ExplicitLopDays = lopDays,
            UnpaidDays = Math.Max(attendance.UnpaidDays, lopDays)
        };

        var values = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [Master] = Round(masterSalary)
        };

        var earnings = components
            .Where(row => IsEarning(row.ComponentType) && !IsMaster(row.Code))
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var deductions = components
            .Where(row => IsEmployeeDeduction(row.ComponentType) && !IsMaster(row.Code))
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var component in earnings.Where(row => !IsBalance(row.FormulaType)))
            values[component.Code] = ComputeEarning(component, values, overrides, factor);

        var balance = earnings.Where(IsBalance).ToList();
        if (balance.Count > 1) throw new InvalidOperationException("Only one balancing earning component is allowed.");
        if (balance.Count == 1)
        {
            if (TryOverride(balance[0].Code, overrides, out var forced))
            {
                values[balance[0].Code] = Cap(Round(balance[0].IsProratable ? forced * factor : forced), balance[0].CapAmount);
            }
            else
            {
                var used = earnings.Where(row => !IsBalance(row)).Sum(row => MasterAmount(row, values, factor));
                var leftover = Math.Max(0, values[Master] - used);
                var paid = balance[0].IsProratable ? leftover * factor : leftover;
                values[balance[0].Code] = Cap(Round(paid), balance[0].CapAmount);
            }
        }

        var gross = Round(earnings.Where(row => row.IncludeInGross).Sum(row => values.GetValueOrDefault(row.Code)));
        values[Gross] = gross;
        values[PfWage] = ResolveWageBase(
            statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("PF", StringComparison.OrdinalIgnoreCase)),
            earnings, values, StatutoryWageBases.PfEligible, gross);
        values[EsiWage] = ResolveWageBase(
            statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("ESI", StringComparison.OrdinalIgnoreCase)),
            earnings, values, StatutoryWageBases.EsiEligible, gross);
        var ptRuleForWage = statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("PT", StringComparison.OrdinalIgnoreCase));
        var (ptWage, ptWageMethod) = ResolveWageBaseDetailed(
            ptRuleForWage, earnings, values, StatutoryWageBases.PtEligible, values[Master]);
        values[PtWage] = ptWage;
        values[LwfWage] = ResolveWageBase(
            statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("LWF", StringComparison.OrdinalIgnoreCase)),
            earnings, values, StatutoryWageBases.LwfEligible, values[Master]);
        if (values[EsiWage] <= 0)
            values[EsiWage] = gross;

        var denom = policy.DenominatorDays is > 0 ? policy.DenominatorDays.Value : working;
        var wageForLop = policy.WageBase.Equals("Master", StringComparison.OrdinalIgnoreCase)
            ? values[Master]
            : gross;
        // Informational prorated impact (when mode is ProratedEarnings); explicit amount when SeparateLOPDeduction.
        var daily = denom <= 0 ? 0 : wageForLop / denom;
        var lopAmount = Round(daily * lopDays);

        var trace = new List<string>
        {
            $"payableDays={payable}/{working} lopDays={lopDays} factor={factor:0.####} lopMode={(separateLop ? "SeparateLOPDeduction" : "ProratedEarnings")}",
            $"pfWage={values[PfWage]} esiWage={values[EsiWage]} ptWage={values[PtWage]} gross={gross} lopAmount={lopAmount}"
        };
        if (ptWageMethod.Contains("fallback", StringComparison.OrdinalIgnoreCase))
            trace.Add($"PTWAGE_FALLBACK={ptWageMethod}");

        TdsCalculationSnapshot? tdsSnapshot = null;
        PtCalculationSnapshot? ptSnapshot = null;
        foreach (var component in deductions)
        {
            values[component.Code] = ComputeDeduction(
                component, values, statutes, overrides, payrollMonth, approvedTaxDeductionAnnual, taxRegime, taxSlabs, trace, tdsContext, ref tdsSnapshot, ptContext, ref ptSnapshot, ptWageMethod, gross, factor);
        }

        if (separateLop && lopAmount > 0)
        {
            if (deductions.Any(row => row.Code.Equals(LopCode, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("LOP component already present — refusing double LOP deduction.");
            values[LopCode] = lopAmount;
        }
        else if (!separateLop)
        {
            // Proration already reduced earnings; expose amount for payslip/board only.
            lopAmount = Round(values[Master] * (working == 0 ? 0 : lopDays / working));
        }

        var lines = components
            .Where(row => !IsMaster(row.Code) && (IsEarning(row.ComponentType) || IsEmployeeDeduction(row.ComponentType)))
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .Select(row => new PayComponentResult(
                row.Code,
                row.Name,
                IsEarning(row.ComponentType) ? "Earning" : "Deduction",
                values.GetValueOrDefault(row.Code),
                row.DisplayOrder))
            .ToList();

        if (separateLop && values.TryGetValue(LopCode, out var separateAmount) && separateAmount > 0
            && lines.All(row => !row.Code.Equals(LopCode, StringComparison.OrdinalIgnoreCase)))
        {
            lines.Add(new PayComponentResult(LopCode, "Loss of Pay", "Deduction", separateAmount, 850));
        }

        var employerLines = BuildEmployerLines(values, statutes, payrollMonth, trace);
        var deduct = Round(lines.Where(row => row.ComponentType == "Deduction").Sum(row => row.Amount));
        var earningTotal = Round(lines.Where(row => row.ComponentType == "Earning").Sum(row => row.Amount));
        var versions = statutes
            .Where(row => row.Applies && !string.IsNullOrWhiteSpace(row.RuleCode))
            .Select(row => $"{row.RuleType}:{row.RuleCode}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new PayLineResult(
            values[Master],
            snapshot,
            lines,
            gross,
            deduct,
            Round(earningTotal - deduct),
            employerLines,
            string.Join("; ", trace),
            versions,
            lopAmount,
            separateLop ? "SeparateLOPDeduction" : "ProratedEarnings",
            tdsSnapshot,
            ptSnapshot);
    }

    static List<PayComponentResult> BuildEmployerLines(
        IReadOnlyDictionary<string, decimal> values,
        IReadOnlyList<StatutorySpec> statutes,
        int payrollMonth,
        List<string> trace)
    {
        var lines = new List<PayComponentResult>();
        var order = 900;

        var pf = ResolveRule(statutes, "PF");
        if (pf is { Applies: true })
        {
            RequireConfigured(pf, "PF");
            var employerRate = pf.EmployerRate ?? pf.EmployeeRate
                ?? throw new InvalidOperationException("PF employer rate is not configured.");
            var ceiling = pf.MaxSalary ?? throw new InvalidOperationException("PF wage ceiling is not configured.");
            var wage = Math.Min(values.GetValueOrDefault(PfWage), ceiling);
            var amount = Round(wage * employerRate);
            // Split 8.33% EPS stylized when employer rate is 12% (standard India allocation).
            var epsRate = 0.0833m;
            var eps = Round(Math.Min(wage, ceiling) * Math.Min(employerRate, epsRate));
            var epf = Round(Math.Max(0, amount - eps));
            // EMP_PF = total employer PF; EMP_EPF / EMP_EPS are the statutory split (for registers).
            lines.Add(new PayComponentResult("EMP_PF", "Employer Provident Fund", "Employer", amount, order++));
            lines.Add(new PayComponentResult("EMP_EPF", "Employer EPF", "Employer", epf, order++));
            lines.Add(new PayComponentResult("EMP_EPS", "Employer EPS", "Employer", eps, order++));
            trace.Add($"employerPF={amount} (epf={epf} eps={eps}) rule={pf.RuleCode}");
        }

        var esi = ResolveRule(statutes, "ESI");
        if (esi is { Applies: true } && MonthApplies(esi, payrollMonth))
        {
            RequireConfigured(esi, "ESI");
            var wageLimit = esi.MaxSalary ?? throw new InvalidOperationException("ESI wage limit is not configured.");
            var wage = values.GetValueOrDefault(EsiWage);
            if (wage <= wageLimit)
            {
                var employerRate = esi.EmployerRate ?? 0.0325m;
                var amount = Round(wage * employerRate);
                lines.Add(new PayComponentResult("EMP_ESI", "Employer ESI", "Employer", amount, order++));
                trace.Add($"employerESI={amount} rule={esi.RuleCode}");
            }
        }

        var lwf = ResolveRule(statutes, "LWF");
        if (lwf is { Applies: true } && MonthApplies(lwf, payrollMonth))
        {
            if (lwf.EmployerFixedAmount is decimal employerFixed && employerFixed > 0)
            {
                lines.Add(new PayComponentResult("EMP_LWF", "Employer LWF", "Employer", Round(employerFixed), order++));
                trace.Add($"employerLWF={employerFixed} fixed rule={lwf.RuleCode}");
            }
            else if (lwf.EmployerRate is decimal er && er > 0)
            {
                var wage = values.GetValueOrDefault(LwfWage);
                var amount = Round(wage * er);
                lines.Add(new PayComponentResult("EMP_LWF", "Employer LWF", "Employer", amount, order++));
                trace.Add($"employerLWF={amount} wage={wage} rate={er} rule={lwf.RuleCode}");
            }
        }

        return lines;
    }

    static decimal ComputeEarning(
        PayComponentSpec component,
        IReadOnlyDictionary<string, decimal> values,
        IReadOnlyDictionary<string, decimal>? overrides,
        decimal factor)
    {
        if (TryOverride(component.Code, overrides, out var forced))
            return Cap(Round(component.IsProratable ? forced * factor : forced), component.CapAmount);

        decimal raw = component.FormulaType.Equals("PercentOf", StringComparison.OrdinalIgnoreCase)
            ? BaseOf(component.PercentageOf, values) * Rate(component.Percentage)
            : component.FixedAmount ?? 0;
        if (component.IsProratable) raw *= factor;
        return Cap(Round(raw), component.CapAmount);
    }

    static decimal ComputeDeduction(
        PayComponentSpec component,
        IReadOnlyDictionary<string, decimal> values,
        IReadOnlyList<StatutorySpec> statutes,
        IReadOnlyDictionary<string, decimal>? overrides,
        int payrollMonth,
        decimal? approvedTaxDeductionAnnual,
        string? taxRegime,
        IReadOnlyList<TaxSlabBand>? taxSlabs,
        List<string> trace,
        TdsRuntimeContext? tdsContext,
        ref TdsCalculationSnapshot? tdsSnapshot,
        PtRuntimeContext? ptContext,
        ref PtCalculationSnapshot? ptSnapshot,
        string ptWageMethod,
        decimal currentGross,
        decimal factor)
    {
        if (TryOverride(component.Code, overrides, out var forced))
            return Cap(Round(component.IsProratable ? forced * factor : forced), component.CapAmount);

        if (component.FormulaType.Equals("Statutory", StringComparison.OrdinalIgnoreCase)
            || IsStatutoryCode(component.Code))
            return StatutoryAmount(component, values, statutes, payrollMonth, approvedTaxDeductionAnnual, taxRegime, taxSlabs, trace, tdsContext, ref tdsSnapshot, ptContext, ref ptSnapshot, ptWageMethod, currentGross);

        decimal raw = component.FormulaType.Equals("PercentOf", StringComparison.OrdinalIgnoreCase)
            ? BaseOf(component.PercentageOf, values) * Rate(component.Percentage)
            : component.FixedAmount ?? 0;
        // Match earning proration so full-LOP months do not leave fixed employee deductions as negative net.
        if (component.IsProratable) raw *= factor;
        return Cap(Round(raw), component.CapAmount);
    }

    static decimal StatutoryAmount(
        PayComponentSpec component,
        IReadOnlyDictionary<string, decimal> values,
        IReadOnlyList<StatutorySpec> statutes,
        int payrollMonth,
        decimal? approvedTaxDeductionAnnual,
        string? taxRegime,
        IReadOnlyList<TaxSlabBand>? taxSlabs,
        List<string> trace,
        TdsRuntimeContext? tdsContext,
        ref TdsCalculationSnapshot? tdsSnapshot,
        PtRuntimeContext? ptContext,
        ref PtCalculationSnapshot? ptSnapshot,
        string ptWageMethod,
        decimal currentGross)
    {
        var type = NormalizeStatutoryType(component.Code);
        var rule = ResolveRule(statutes, type);
        if (rule is { Applies: false }) return 0;

        if (type == "PT")
        {
            if (rule is null)
                throw new InvalidOperationException("PT statutory rule is not configured for this period.");
            return ComputePtAmount(rule, values, payrollMonth, ptContext, ref ptSnapshot, ptWageMethod, currentGross, trace);
        }

        if (type == "LWF")
        {
            if (!MonthApplies(rule, payrollMonth)) return 0;
            if (rule is null)
                throw new InvalidOperationException($"{type} statutory rule is not configured for this period.");
            var income = values.GetValueOrDefault(LwfWage);
            if (rule.MinSalary is decimal min && income < min) return 0;
            if (rule.MaxSalary is decimal max && rule.BandsJson is null && income > max) return 0;
            var amount = ResolveBandOrFixed(rule, income, requireRule: true);
            if (amount <= 0 && rule.FixedAmount is decimal fixedLwf)
                amount = fixedLwf;
            trace.Add($"{type}={amount} wage={income} base={rule.WageBaseType ?? "default"} rule={rule.RuleCode}");
            return Round(amount);
        }

        if (type == "ESI")
        {
            if (rule is null)
                throw new InvalidOperationException("ESI statutory rule is not configured for this period.");
            RequireConfigured(rule, "ESI");
            if (!MonthApplies(rule, payrollMonth)) return 0;
            var rate = rule.EmployeeRate
                ?? throw new InvalidOperationException("ESI employee rate is not configured.");
            var wageLimit = rule.MaxSalary
                ?? throw new InvalidOperationException("ESI wage limit is not configured.");
            var wage = values.GetValueOrDefault(EsiWage);
            // Contribution-period continuity: if rule.MinSalary is used as eligibility threshold
            // and wage exceeds MaxSalary, still contribute when Notes contain CONTINUE=1 or MinSalary set as prior coverage marker.
            var esiConditions = ParseConditions(rule.ConditionsJson);
            var continueCoverage = esiConditions.ContinueContributionPeriod
                || (rule.BandsJson ?? "").Contains("CONTINUE", StringComparison.OrdinalIgnoreCase)
                || (rule.MinSalary is decimal floor && wage >= floor && wage > wageLimit);
            if (wage > wageLimit && !continueCoverage)
            {
                trace.Add($"ESI=0 aboveLimit wage={wage} limit={wageLimit}");
                return 0;
            }
            var amount = Cap(Round(wage * rate), component.CapAmount);
            trace.Add($"ESI={amount} wage={wage} rate={rate} rule={rule.RuleCode}");
            return amount;
        }

        if (type == "TDS")
        {
            // No applicable TDS rule → no deduction (do not invent yearly slabs).
            if (rule is null)
            {
                trace.Add("TDS=0 reason=no_applicable_rule");
                return 0;
            }
            return ComputeTds(
                component,
                values,
                rule,
                approvedTaxDeductionAnnual,
                taxRegime,
                taxSlabs,
                tdsContext,
                trace,
                ref tdsSnapshot);
        }

        // PF (default)
        if (rule is null)
            throw new InvalidOperationException("PF statutory rule is not configured for this period.");
        RequireConfigured(rule, "PF");
        if (rule.FixedAmount is decimal fixedPf)
        {
            trace.Add($"PF={fixedPf} fixed rule={rule.RuleCode}");
            return Round(fixedPf);
        }
        var pfRate = rule.EmployeeRate
            ?? throw new InvalidOperationException("PF employee rate is not configured.");
        var ceiling = rule.MaxSalary
            ?? throw new InvalidOperationException("PF wage ceiling is not configured.");
        var pfWage = values.GetValueOrDefault(PfWage);
        var pfAmount = Cap(Round(Math.Min(pfWage, ceiling) * pfRate), component.CapAmount);
        trace.Add($"PF={pfAmount} wage={pfWage} ceiling={ceiling} rate={pfRate} rule={rule.RuleCode}");
        return pfAmount;
    }

    static decimal ComputeTds(
        PayComponentSpec component,
        IReadOnlyDictionary<string, decimal> values,
        StatutorySpec? rule,
        decimal? approvedTaxDeductionAnnual,
        string? taxRegime,
        IReadOnlyList<TaxSlabBand>? taxSlabs,
        TdsRuntimeContext? tdsContext,
        List<string> trace,
        ref TdsCalculationSnapshot? tdsSnapshot)
    {
        var conditions = ParseConditions(rule?.ConditionsJson);
        var mode = string.IsNullOrWhiteSpace(conditions.CalculationMode)
            ? (conditions.UseAnnualSlabs || (rule?.ContributionType ?? "").Equals("Slab", StringComparison.OrdinalIgnoreCase) ? "Yearly" : "Monthly")
            : conditions.CalculationMode;
        mode = mode.Equals("Monthly", StringComparison.OrdinalIgnoreCase) ? "Monthly" : "Yearly";
        var regime = !string.IsNullOrWhiteSpace(rule?.TaxRegime) ? rule!.TaxRegime : taxRegime;
        var monthlyTaxable = ResolveTdsMonthlyTaxable(rule, values);
        var ctx = tdsContext ?? new TdsRuntimeContext(0, 0, Math.Max(0, 12 - DateTime.UtcNow.Month), 0, 0, false, null, 0);

        if (ctx.ConflictingRuleCount > 1)
            trace.Add($"TDS_WARN=multiple_rules_matched count={ctx.ConflictingRuleCount}");

        if (monthlyTaxable <= 0)
        {
            tdsSnapshot = new TdsCalculationSnapshot(mode, rule?.RuleCode, regime, 0, 0, 0, ctx.YtdTdsDeductedPrior, 0, 0, ctx.RemainingSalaryPaymentsAfterCurrent, "ZeroSalary");
            trace.Add($"TDS=0 reason=zero_salary mode={mode} rule={rule?.RuleCode}");
            return 0;
        }

        if (ctx.IsOnHold)
        {
            tdsSnapshot = new TdsCalculationSnapshot(mode, rule?.RuleCode, regime, monthlyTaxable, 0, 0, ctx.YtdTdsDeductedPrior, 0, 0, ctx.RemainingSalaryPaymentsAfterCurrent, "OnHold", ctx.HoldReason);
            trace.Add($"TDS=0 reason=on_hold mode={mode} rule={rule?.RuleCode}");
            return 0;
        }

        if (mode == "Monthly")
        {
            var monthlyType = (conditions.MonthlyCalculationType ?? rule?.ContributionType ?? "Percentage").Trim();
            decimal amount;
            if (monthlyType.Equals("Fixed", StringComparison.OrdinalIgnoreCase)
                || monthlyType.Equals("FixedAmount", StringComparison.OrdinalIgnoreCase))
            {
                amount = rule?.FixedAmount
                    ?? component.FixedAmount
                    ?? throw new InvalidOperationException("Monthly TDS fixed mode requires a configured fixed amount.");
            }
            else
            {
                var rate = rule?.EmployeeRate
                    ?? throw new InvalidOperationException("Monthly TDS percentage mode requires EmployeeRate (e.g. 0.10 for 10%).");
                amount = Round(monthlyTaxable * rate);
            }

            if (conditions.MinMonthlyTds is decimal minTds && amount < minTds) amount = minTds;
            if (conditions.MaxMonthlyTds is decimal maxTds && amount > maxTds) amount = maxTds;
            amount = Cap(Round(amount), component.CapAmount);
            tdsSnapshot = new TdsCalculationSnapshot(
                "Monthly",
                rule?.RuleCode,
                regime,
                monthlyTaxable,
                monthlyTaxable * 12m,
                amount * 12m,
                ctx.YtdTdsDeductedPrior,
                amount,
                Math.Max(0, amount * 12m - ctx.YtdTdsDeductedPrior - amount),
                ctx.RemainingSalaryPaymentsAfterCurrent,
                "Active",
                "Monthly withholding is configurable and is not a substitute for annual Form-16 reconciliation.");
            trace.Add($"TDS={amount} mode=Monthly type={monthlyType} taxable={monthlyTaxable} rule={rule?.RuleCode}");
            return amount;
        }

        // Yearly mode — YTD actual + projected remaining income (not Gross×12 alone).
        var ruleSlabs = ParseTaxSlabsFromBands(rule?.BandsJson);
        var effectiveSlabs = ruleSlabs.Count > 0
            ? ruleSlabs
            : taxSlabs is { Count: > 0 } ? taxSlabs.ToList() : [];
        if (effectiveSlabs.Count == 0)
            throw new InvalidOperationException("Yearly TDS requires tax slabs on the statutory rule (or TaxSlabs table).");

        var remainingAfter = Math.Max(0, ctx.RemainingSalaryPaymentsAfterCurrent);
        var projectedRemaining = Round(monthlyTaxable * remainingAfter);
        var previousEmployer = conditions.IncludePreviousEmployer ? ctx.PreviousEmployerIncome : 0m;
        var estimatedGrossAnnual = Round(ctx.YtdTaxableIncomePrior + monthlyTaxable + projectedRemaining + previousEmployer);

        if (conditions.MinAnnualTaxableIncome is decimal minAnnual && estimatedGrossAnnual < minAnnual)
        {
            tdsSnapshot = new TdsCalculationSnapshot("Yearly", rule?.RuleCode, regime, monthlyTaxable, estimatedGrossAnnual, 0, ctx.YtdTdsDeductedPrior, 0, 0, remainingAfter, "BelowApplicability");
            trace.Add($"TDS=0 reason=below_min_annual estimated={estimatedGrossAnnual} min={minAnnual} rule={rule?.RuleCode}");
            return 0;
        }

        if (!conditions.NoMaxAnnualTaxable && conditions.MaxAnnualTaxableIncome is decimal maxAnnual && estimatedGrossAnnual > maxAnnual)
        {
            tdsSnapshot = new TdsCalculationSnapshot("Yearly", rule?.RuleCode, regime, monthlyTaxable, estimatedGrossAnnual, 0, ctx.YtdTdsDeductedPrior, 0, 0, remainingAfter, "AboveApplicability");
            trace.Add($"TDS=0 reason=above_max_annual estimated={estimatedGrossAnnual} max={maxAnnual} rule={rule?.RuleCode}");
            return 0;
        }

        var standardDeduction = conditions.StandardDeduction ?? 0m;
        var declared = conditions.ConsiderDeclarations ? (approvedTaxDeductionAnnual ?? 0m) : 0m;
        var taxableAnnual = Math.Max(0, estimatedGrossAnnual - standardDeduction - declared);
        var annualTax = ComputeTaxFromSlabs(taxableAnnual, effectiveSlabs);

        var unsupported = new List<string>();
        if (conditions.ApplyRebate87A)
            unsupported.Add("rebate87A=unsupported");
        if (conditions.ConsiderSurcharge)
            unsupported.Add("surcharge=unsupported");
        if (conditions.HealthEducationCess && conditions.HealthEducationCessPercent is decimal cessPercent && cessPercent > 0)
            annualTax = Round(annualTax * (1m + cessPercent / 100m));

        var ytdTds = ctx.YtdTdsDeductedPrior + (conditions.IncludePreviousEmployer ? ctx.PreviousEmployerTds : 0m);
        var remainingLiability = Math.Max(0, Round(annualTax - ytdTds));
        var paymentsIncludingCurrent = 1 + remainingAfter;
        var monthly = remainingLiability <= 0
            ? 0m
            : Round(Math.Min(remainingLiability, remainingLiability / paymentsIncludingCurrent));
        monthly = Cap(monthly, component.CapAmount);

        var status = remainingLiability <= 0 && ytdTds > 0 ? "Completed" : "Active";
        var unsupportedText = unsupported.Count == 0 ? null : string.Join(",", unsupported);
        tdsSnapshot = new TdsCalculationSnapshot(
            "Yearly",
            rule?.RuleCode,
            regime,
            monthlyTaxable,
            taxableAnnual,
            annualTax,
            ytdTds,
            monthly,
            Math.Max(0, remainingLiability - monthly),
            remainingAfter,
            status,
            unsupportedText);

        trace.Add(
            $"TDS={monthly} mode=Yearly projection=YtdPlusProjectedRemaining taxableMonth={monthlyTaxable} ytdPrior={ctx.YtdTaxableIncomePrior} projectedRemaining={projectedRemaining} annualTaxable={taxableAnnual} annualTax={annualTax} ytdTds={ytdTds} remaining={remainingLiability} payments={paymentsIncludingCurrent} regime={regime ?? "n/a"} slabs={effectiveSlabs.Count} cess={conditions.HealthEducationCess} rule={rule?.RuleCode}"
            + (unsupportedText is null ? "" : $" unsupported={unsupportedText}"));
        return monthly;
    }

    static decimal ResolveTdsMonthlyTaxable(StatutorySpec? rule, IReadOnlyDictionary<string, decimal> values)
    {
        var mode = StatutoryWageBases.Normalize(rule?.WageBaseType, "TDS");
        if (mode == StatutoryWageBases.Taxable || mode == StatutoryWageBases.Gross)
            return values.GetValueOrDefault(Gross);
        if (mode == StatutoryWageBases.Basic)
            return values.GetValueOrDefault(Basic);
        if (mode == StatutoryWageBases.Selected && rule?.WageComponentCodes is { Count: > 0 })
        {
            var selected = new HashSet<string>(rule.WageComponentCodes, StringComparer.OrdinalIgnoreCase);
            return Round(values.Where(pair => selected.Contains(pair.Key)).Sum(pair => pair.Value));
        }
        return values.GetValueOrDefault(Gross);
    }

    static decimal ComputePtAmount(
        StatutorySpec rule,
        IReadOnlyDictionary<string, decimal> values,
        int payrollMonth,
        PtRuntimeContext? ptContext,
        ref PtCalculationSnapshot? ptSnapshot,
        string ptWageMethod,
        decimal currentGross,
        List<string> trace)
    {
        var policy = PtPolicy.Parse(rule.ConditionsJson);
        var periodDate = new DateOnly(
            ptContext is { PayrollYear: > 0 } ? ptContext.PayrollYear : DateTime.UtcNow.Year,
            Math.Clamp(payrollMonth is >= 1 and <= 12 ? payrollMonth : 1, 1, 12),
            1);

        if (policy.ExcludeExempt && ptContext is { IsPtExempt: true })
        {
            trace.Add($"PT=0 exempt reason={ptContext.ExemptReason ?? "approved"} rule={rule.RuleCode}");
            ptSnapshot = new PtCalculationSnapshot(
                policy.CalculationMethod,
                "EXEMPT",
                periodDate,
                periodDate,
                ptContext.JoinDate,
                "",
                currentGross,
                0,
                0,
                0,
                policy.MonthlyAdvanceAmount,
                0,
                0,
                0,
                0,
                "Exempt",
                ptWageMethod,
                rule.RuleCode,
                "Exempt");
            return 0;
        }

        if (policy.IsHalfYearly)
        {
            var ctx = ptContext ?? new PtRuntimeContext(0, 0, PayrollYear: periodDate.Year);
            // Half-yearly slab uses cumulative earned gross (salary basis), not monthly PT wage alone.
            var earnedGrossForMonth = policy.SalaryBasis.Equals("CumulativeEarnedGross", StringComparison.OrdinalIgnoreCase)
                ? currentGross
                : values.GetValueOrDefault(PtWage);
            var snapshot = PtHalfYearlyCalculator.Calculate(
                rule,
                policy,
                payrollMonth,
                ctx.PayrollYear > 0 ? ctx.PayrollYear : periodDate.Year,
                earnedGrossForMonth,
                ctx,
                ptWageMethod);
            ptSnapshot = snapshot;
            trace.Add(
                $"PT={snapshot.CurrentDeduction} method={snapshot.CalculationMethod} action={snapshot.MonthAction} period={snapshot.AssessmentPeriodKey} " +
                $"months={snapshot.MonthsConsidered} currentGross={snapshot.CurrentEarnedGross} cumulativeGross={snapshot.CumulativeEarnedGross} " +
                $"slab={snapshot.SelectedSlabAmount} liability={snapshot.HalfYearlyLiability} advance={snapshot.MonthlyAdvance} " +
                $"previous={snapshot.PreviousDeductions} adjustment={snapshot.FinalAdjustment} credit={snapshot.CreditRefund} " +
                $"wageBase={snapshot.WageBaseMethodUsed} rule={snapshot.RuleCode}");
            if (snapshot.CreditRefund > 0)
                trace.Add($"PT_CREDIT={snapshot.CreditRefund} reason=overpayment_refund period={snapshot.AssessmentPeriodKey}");
            return Round(snapshot.CurrentDeduction);
        }

        // Legacy fixed / ordinary monthly bands — DeductionMonths still apply.
        if (!MonthApplies(rule, payrollMonth)) return 0;
        var income = values.GetValueOrDefault(PtWage);
        if (rule.MinSalary is decimal min && income < min) return 0;
        if (rule.MaxSalary is decimal max && rule.BandsJson is null && income > max) return 0;
        var amount = ResolveBandOrFixed(rule, income, requireRule: true);
        trace.Add($"PT={amount} wage={income} base={rule.WageBaseType ?? "default"} wageMethod={ptWageMethod} rule={rule.RuleCode}");
        return Round(amount);
    }

    static decimal ResolveBandOrFixed(StatutorySpec rule, decimal income, bool requireRule)
    {
        var bands = ParseBands(rule.BandsJson);
        if (bands.Count > 0)
        {
            foreach (var band in bands)
            {
                if (income < band.Min) continue;
                if (band.Max is decimal max && income > max) continue;
                return band.Amount;
            }
            return 0;
        }

        if (rule.FixedAmount is decimal fixedAmount) return fixedAmount;
        if (requireRule)
            throw new InvalidOperationException($"{rule.RuleType} requires FixedAmount or income bands.");
        return 0;
    }

    static List<(decimal Min, decimal? Max, decimal Amount)> ParseBands(string? json)
    {
        var result = new List<(decimal, decimal?, decimal)>();
        if (string.IsNullOrWhiteSpace(json)) return result;
        // Format: min:max:amount|min:max:amount  (max may be empty)
        foreach (var part in json.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split(':');
            if (bits.Length < 3) continue;
            if (!decimal.TryParse(bits[0], out var min)) continue;
            decimal? max = string.IsNullOrWhiteSpace(bits[1]) ? null : decimal.Parse(bits[1]);
            if (!decimal.TryParse(bits[2], out var amount)) continue;
            result.Add((min, max, amount));
        }
        return result;
    }

    static decimal ComputeTaxFromSlabs(decimal taxable, IReadOnlyList<TaxSlabBand> slabs)
    {
        var ordered = slabs.OrderBy(row => row.From).ToList();
        decimal tax = 0;
        foreach (var slab in ordered)
        {
            if (taxable <= slab.From) break;
            var upper = slab.To ?? taxable;
            var slice = Math.Min(taxable, upper) - slab.From;
            if (slice <= 0) continue;
            tax += slice * (slab.RatePercent / 100m);
        }
        return Round(tax);
    }

    static decimal ResolveWageBase(
        StatutorySpec? rule,
        IReadOnlyList<PayComponentSpec> earnings,
        IReadOnlyDictionary<string, decimal> values,
        string defaultBase,
        decimal fallback) =>
        ResolveWageBaseDetailed(rule, earnings, values, defaultBase, fallback).Amount;

    static (decimal Amount, string Method) ResolveWageBaseDetailed(
        StatutorySpec? rule,
        IReadOnlyList<PayComponentSpec> earnings,
        IReadOnlyDictionary<string, decimal> values,
        string defaultBase,
        decimal fallback)
    {
        var mode = StatutoryWageBases.Normalize(rule?.WageBaseType, rule?.RuleType ?? defaultBase);
        var selected = new HashSet<string>(
            rule?.WageComponentCodes ?? [],
            StringComparer.OrdinalIgnoreCase);
        decimal SumWhere(Func<PayComponentSpec, bool> predicate) =>
            Round(earnings.Where(predicate).Sum(row => values.GetValueOrDefault(row.Code)));

        if (mode == StatutoryWageBases.PfEligible) return (SumWhere(row => row.IsPfEligible), mode);
        if (mode == StatutoryWageBases.EsiEligible)
        {
            var esi = SumWhere(row => row.IsEsiEligible);
            return esi > 0 ? (esi, mode) : (fallback, $"{mode}->fallback:Master");
        }
        if (mode == StatutoryWageBases.PtEligible)
        {
            var pt = SumWhere(row => row.IsPtEligible);
            return pt > 0 ? (pt, mode) : (fallback, $"{mode}->fallback:Master");
        }
        if (mode == StatutoryWageBases.LwfEligible)
        {
            var lwf = SumWhere(row => row.IsLwfEligible);
            return lwf > 0 ? (lwf, mode) : (fallback, $"{mode}->fallback:Master");
        }
        if (mode == StatutoryWageBases.Taxable) return (SumWhere(row => row.IsTaxable), mode);
        if (mode == StatutoryWageBases.Gross) return (values.GetValueOrDefault(Gross), mode);
        if (mode == StatutoryWageBases.Basic) return (values.GetValueOrDefault(Basic), mode);
        if (mode == StatutoryWageBases.Selected && selected.Count > 0)
            return (SumWhere(row => selected.Contains(row.Code)), mode);
        return (fallback, mode);
    }

    static StatutorySpec? ResolveRule(IReadOnlyList<StatutorySpec> statutes, string type) =>
        statutes.FirstOrDefault(row => row.RuleType.Equals(type, StringComparison.OrdinalIgnoreCase));

    static void RequireConfigured(StatutorySpec rule, string type)
    {
        if (string.IsNullOrWhiteSpace(rule.RuleCode) && rule.EmployeeRate is null && rule.FixedAmount is null && rule.MaxSalary is null)
            throw new InvalidOperationException($"{type} statutory rule is incomplete.");
    }

    static bool MonthApplies(StatutorySpec? rule, int payrollMonth)
    {
        if (payrollMonth is < 1 or > 12) return true;
        if (rule?.DeductionMonthsCsv is null or "") return true;
        var months = rule.DeductionMonthsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var m) ? m : -1)
            .Where(m => m is >= 1 and <= 12)
            .ToHashSet();
        return months.Count == 0 || months.Contains(payrollMonth);
    }

    static string NormalizeStatutoryType(string code) =>
        code.Equals("PT", StringComparison.OrdinalIgnoreCase) ? "PT"
        : code.Equals("ESI", StringComparison.OrdinalIgnoreCase) ? "ESI"
        : code.Equals("TDS", StringComparison.OrdinalIgnoreCase) ? "TDS"
        : code.Equals("LWF", StringComparison.OrdinalIgnoreCase) ? "LWF"
        : "PF";

    static void ValidateGraph(IReadOnlyList<PayComponentSpec> components)
    {
        var codes = components.Select(row => row.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var component in components.Where(row => row.FormulaType.Equals("PercentOf", StringComparison.OrdinalIgnoreCase)))
        {
            var basis = (component.PercentageOf ?? Master).Trim();
            if (basis.Equals(component.Code, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{component.Code} cannot depend on itself.");
            if (Seen(component.Code, basis, components, codes, []))
                throw new InvalidOperationException($"Circular formula involving {component.Code}.");
        }
    }

    static bool Seen(string start, string current, IReadOnlyList<PayComponentSpec> components, HashSet<string> codes, HashSet<string> stack)
    {
        if (current.Equals(Master, StringComparison.OrdinalIgnoreCase) || current.Equals(Gross, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!stack.Add(current)) return current.Equals(start, StringComparison.OrdinalIgnoreCase);
        var next = components.FirstOrDefault(row => row.Code.Equals(current, StringComparison.OrdinalIgnoreCase));
        if (next is null || !next.FormulaType.Equals("PercentOf", StringComparison.OrdinalIgnoreCase)) return false;
        var basis = (next.PercentageOf ?? Master).Trim();
        return Seen(start, basis, components, codes, stack);
    }

    static decimal MasterAmount(PayComponentSpec component, IReadOnlyDictionary<string, decimal> values, decimal factor)
    {
        var paid = values.GetValueOrDefault(component.Code);
        if (!component.IsProratable || factor == 0) return paid;
        return Round(paid / factor);
    }

    static decimal BaseOf(string? code, IReadOnlyDictionary<string, decimal> values)
    {
        var key = string.IsNullOrWhiteSpace(code) ? Master : code.Trim();
        return values.TryGetValue(key, out var amount) ? amount : 0;
    }

    static bool TryOverride(string code, IReadOnlyDictionary<string, decimal>? overrides, out decimal amount)
    {
        amount = 0;
        return overrides is not null && overrides.TryGetValue(code, out amount);
    }

    static bool IsEarning(string type) =>
        type.Equals("Earning", StringComparison.OrdinalIgnoreCase)
        || type.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase);

    static bool IsEmployeeDeduction(string type) =>
        type.Equals("Deduction", StringComparison.OrdinalIgnoreCase);

    static bool IsBalance(PayComponentSpec component) => component.FormulaType.Equals("Balance", StringComparison.OrdinalIgnoreCase);
    static bool IsBalance(string formula) => formula.Equals("Balance", StringComparison.OrdinalIgnoreCase);
    static bool IsMaster(string code) => code.Equals(Master, StringComparison.OrdinalIgnoreCase);
    static bool IsStatutoryCode(string code) =>
        code.Equals("PF", StringComparison.OrdinalIgnoreCase)
        || code.Equals("ESI", StringComparison.OrdinalIgnoreCase)
        || code.Equals("PT", StringComparison.OrdinalIgnoreCase)
        || code.Equals("TDS", StringComparison.OrdinalIgnoreCase)
        || code.Equals("LWF", StringComparison.OrdinalIgnoreCase);

    static decimal Rate(decimal? percentage) => (percentage ?? 0) / 100m;
    static decimal Cap(decimal amount, decimal? cap) => cap is decimal limit && amount > limit ? limit : amount;
    static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    static StatutoryConditions ParseConditions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return StatutoryConditions.Default;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            bool Flag(string name, bool fallback = false) =>
                root.TryGetProperty(name, out var value) && value.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False
                    ? value.GetBoolean()
                    : fallback;
            string? Text(string name) =>
                root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                    ? value.GetString()
                    : null;
            decimal? Money(string name)
            {
                if (!root.TryGetProperty(name, out var value)) return null;
                if (value.ValueKind == System.Text.Json.JsonValueKind.Number && value.TryGetDecimal(out var amount))
                    return amount;
                if (value.ValueKind == System.Text.Json.JsonValueKind.String
                    && decimal.TryParse(value.GetString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
                return null;
            }

            return new StatutoryConditions(
                Flag("useAnnualSlabs", true),
                Flag("considerDeclarations", true),
                Flag("includePreviousEmployer"),
                Flag("applyRebate87A"),
                Flag("healthEducationCess"),
                Flag("considerSurcharge"),
                Flag("continueContributionPeriod"),
                Flag("excludeExempt"),
                Flag("applyConfiguredStatesOnly"),
                Text("calculationMode"),
                Text("monthlyCalculationType"),
                Text("projectionMethod"),
                Text("recoveryMethod"),
                Money("standardDeduction"),
                Money("minAnnualTaxableIncome"),
                Money("maxAnnualTaxableIncome"),
                Flag("noMaxAnnualTaxable"),
                Money("minMonthlyTds"),
                Money("maxMonthlyTds"),
                Money("healthEducationCessPercent"));
        }
        catch
        {
            return StatutoryConditions.Default;
        }
    }

    static List<TaxSlabBand> ParseTaxSlabsFromBands(string? bandsCsv)
    {
        var result = new List<TaxSlabBand>();
        foreach (var (min, max, amount) in ParseBands(bandsCsv))
            result.Add(new TaxSlabBand(min, max, amount));
        return result;
    }

    sealed record StatutoryConditions(
        bool UseAnnualSlabs,
        bool ConsiderDeclarations,
        bool IncludePreviousEmployer,
        bool ApplyRebate87A,
        bool HealthEducationCess,
        bool ConsiderSurcharge,
        bool ContinueContributionPeriod,
        bool ExcludeExempt,
        bool ApplyConfiguredStatesOnly,
        string? CalculationMode = null,
        string? MonthlyCalculationType = null,
        string? ProjectionMethod = null,
        string? RecoveryMethod = null,
        decimal? StandardDeduction = null,
        decimal? MinAnnualTaxableIncome = null,
        decimal? MaxAnnualTaxableIncome = null,
        bool NoMaxAnnualTaxable = false,
        decimal? MinMonthlyTds = null,
        decimal? MaxMonthlyTds = null,
        decimal? HealthEducationCessPercent = null)
    {
        public static StatutoryConditions Default { get; } = new(true, true, false, false, false, false, false, false, false);
    }
}

public sealed record TaxSlabBand(decimal From, decimal? To, decimal RatePercent);
