#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollCalculationCoordinator
{
    Task<GlobalPayrollCalculationBatchResultDto> PreviewAsync(
        GlobalPayrollCalculationRequestDto request,
        CancellationToken ct);

    Task<GlobalPayrollCalculationBatchResultDto> ExecuteAsync(
        GlobalPayrollCalculationRequestDto request,
        CancellationToken ct);

    Task<GlobalPayrollCalculationResultDto> GetAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Pure calculation core used by preview/execute and unit tests (no DB I/O).
    /// </summary>
    GlobalPayrollCalculationResultDto CalculateCore(GlobalPayrollResolvedCalculationInput input);
}

public sealed class GlobalPayrollCalculationCoordinator(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollConfigurationResolver configurationResolver,
    IGlobalPayrollAttendanceResolver attendanceResolver,
    IGlobalPayrollPolicyResolver policyResolver,
    IGlobalPayrollComponentEvaluator componentEvaluator,
    IGlobalPayrollFormulaEvaluatorFacade formulaFacade,
    IGlobalPayrollStatutoryResolver statutoryResolver,
    IGlobalPayrollEligibilityResolver eligibilityResolver,
    IGlobalPayrollCalculationValidator validator,
    IGlobalPayrollCalculationTraceService traceService) : IGlobalPayrollCalculationCoordinator
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public Task<GlobalPayrollCalculationBatchResultDto> PreviewAsync(
        GlobalPayrollCalculationRequestDto request,
        CancellationToken ct) =>
        RunBatchAsync(request, persist: false, ct);

    public Task<GlobalPayrollCalculationBatchResultDto> ExecuteAsync(
        GlobalPayrollCalculationRequestDto request,
        CancellationToken ct) =>
        RunBatchAsync(request, persist: true, ct);

    public async Task<GlobalPayrollCalculationResultDto> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.PayrollCalculationResults(db, scope),
                currentUser,
                r => r.LegalEntityId)
            .AsNoTracking()
            .Include(r => r.LegalEntity)
            .FirstOrDefaultAsync(r => r.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Calculation result was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(row.CompanyId, scope, "calculation result");
        LegalEntityScope.EnsureAuthorized(currentUser, row.CompanyId, row.LegalEntityId);

        var components = string.IsNullOrWhiteSpace(row.ComponentBreakdownJson)
            ? []
            : JsonSerializer.Deserialize<List<GlobalPayrollCalculationComponentLineDto>>(
                  row.ComponentBreakdownJson, JsonOptions) ?? [];

        var trace = string.IsNullOrWhiteSpace(row.TraceJson)
            ? []
            : JsonSerializer.Deserialize<List<GlobalPayrollCalculationTraceStepDto>>(
                  row.TraceJson, JsonOptions) ?? [];

        return new GlobalPayrollCalculationResultDto(
            row.PublicId,
            row.LegalEntity.PublicId,
            row.EmployeePublicId,
            row.EmployeeId,
            row.PeriodStart,
            row.PeriodEnd,
            row.CountryCode ?? "",
            row.CurrencyCode ?? "",
            row.Gross,
            row.Taxable,
            row.TotalDeductions,
            row.NetPay,
            row.EmployerCost,
            row.Status,
            row.EngineVersion,
            row.ProfileVersionRefsJson,
            components,
            trace,
            [],
            [],
            Persisted: true);
    }

    public GlobalPayrollCalculationResultDto CalculateCore(GlobalPayrollResolvedCalculationInput input)
    {
        var trace = traceService.Create();
        var warnings = new List<string>();
        var errors = new List<string>();
        var settings = input.Configuration.CalculationSettings
            ?? GlobalPayrollCalculationSettingsDefaults.Create();
        var rounding = settings.Rounding;

        trace.Add("Resolve", $"Engine {GlobalPayrollCalculationEngineVersions.Current} started.");
        trace.Add("Resolve", $"Country={input.Configuration.CountryCode}; Currency={input.Configuration.CurrencyCode}.");
        if (input.Configuration.CalculationSettingsVersionLabel is string csv)
            trace.Add("Resolve", $"CalculationSettings={csv} ({input.Configuration.CalculationSettingsVersionId}).");
        trace.Add("Attendance", $"Loaded {input.AttendanceVariables.Count} attendance variable(s) (snapshot only).");

        var prorationFactor = GlobalPayrollCalculationProration.ComputeFactor(
            settings.Proration, input.AttendanceVariables, out var prorationNote);
        if (!string.IsNullOrWhiteSpace(prorationNote))
            trace.Add("Proration", prorationNote);
        if (prorationFactor is null
            && string.Equals(settings.Validation.MissingAttendanceSnapshot, "Block", StringComparison.OrdinalIgnoreCase)
            && settings.Proration.UseAttendanceDayInputs)
        {
            errors.Add("Attendance snapshot required for configured proration is missing.");
        }
        else if (prorationFactor is null
                 && string.Equals(settings.Validation.MissingAttendanceSnapshot, "Warning", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("Attendance snapshot incomplete for configured proration; amounts were not prorated.");
        }

        var context = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in input.AttendanceVariables)
            context[kv.Key] = kv.Value;

        context["Salary.Base"] = input.Employee.BaseSalary;
        context["Salary.BaseSalary"] = input.Employee.BaseSalary;
        context["BaseSalary"] = input.Employee.BaseSalary;
        if (input.Employee.BaseSalary > 0m)
            context["Salary.MonthlyStipend"] = input.Employee.BaseSalary;
        context["Salary.Gross"] = 0m;
        var periodsPerYear = ResolvePayPeriodsPerYear(input.Employee.PayFrequency);
        context["Config.PayPeriodsPerYear"] = periodsPerYear;
        // Treat BaseSalary as period amount → annualise for US/UK formulas.
        context["Salary.Annual"] = Round2(input.Employee.BaseSalary * periodsPerYear);
        if (prorationFactor is decimal pf)
            context["Proration.Factor"] = pf;

        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode))
        {
            GlobalPayrollUaeCalculationSupport.SeedLeaveEncashDays(context, input.Employee);
            GlobalPayrollUaeCalculationSupport.SeedUaeFormulaContext(context, input.Employee, input.StatutoryRules);
            warnings.Add(GlobalPayrollUaeCalculationSupport.DemoDisclaimer);
            warnings.Add("UAE personal income tax on salary = AED 0 (no TDS/PAYE applied).");
            trace.Add("Resolve", "UAE: formula variables & Leave.EncashDays seeded; PIT treated as 0.");
        }

        // Structure codes before override merge — contractual gross / LOP base excludes incentives etc.
        var structureCodes = new HashSet<string>(
            input.Components.Select(c => c.Code),
            StringComparer.OrdinalIgnoreCase);

        // Ensure Active employee overrides (incentive, advance, loan, etc.) participate even when
        // the salary structure does not list those codes (idempotent with resolver merge).
        var workingComponents = input.Components.ToList();
        GlobalPayrollConfigurationResolver.MergeOverrideComponents(workingComponents, input.Employee);

        var orderedComponents = ApplyCalculationOrder(workingComponents, settings);
        var usesMonthlyStipend = orderedComponents.Any(c =>
            c.FormulaAst is not null
            && FormulaAstWalker.CollectVariables(c.FormulaAst)
                .Any(v => string.Equals(v, "Salary.MonthlyStipend", StringComparison.OrdinalIgnoreCase)));
        if (usesMonthlyStipend && input.Employee.BaseSalary <= 0m)
        {
            errors.Add("Salary.MonthlyStipend is missing or invalid (must be greater than zero); cannot silently default to 0.");
        }
        var allLines = new List<GlobalPayrollCalculationComponentLineDto>();
        var earningsAlreadyProrated = prorationFactor is decimal pFactor && pFactor > 0m && pFactor < 1m;

        // UAE Approach A: when unpaid LOP days exist, keep full contractual earnings and apply LOP
        // as a deduction — do not also prorate earnings (prevents double LOP).
        var lopDaysForApproach = input.AttendanceVariables.TryGetValue("Attendance.LopDays", out var lopD)
            ? lopD
            : 0m;
        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
            && lopDaysForApproach > 0m
            && earningsAlreadyProrated)
        {
            earningsAlreadyProrated = false;
            warnings.Add(
                "UAE LOP Approach A: attendance proration suppressed because LopDays > 0 "
                + "(LOP applied as deduction; no double reduction).");
            trace.Add("Proration", "Suppressed for UAE Approach A LOP.");
        }

        decimal RoundMoney(decimal value, bool final = false) =>
            GlobalPayrollCalculationRounding.Apply(value, rounding, final);

        // 1) Earnings (Salary.Gross accumulates as each earning evaluates for Gross-dependent formulas).
        var earnings = componentEvaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.Earnings,
            orderedComponents,
            input.Employee,
            context,
            eligibilityResolver,
            formulaFacade,
            out var earnWarn);
        warnings.AddRange(earnWarn);
        foreach (var e in earnings.Where(x => !x.Skipped))
        {
            var amount = e.Amount;
            if (earningsAlreadyProrated)
                amount = RoundMoney(amount * prorationFactor!.Value);
            else
                amount = RoundMoney(amount);

            allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                e.Code, e.Name, e.Category, e.Phase.ToString(), amount, e.FormulaPreview, e.Note));
            context[e.Code] = amount;
            if (string.Equals(e.Code, "BASIC_SALARY", StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.Code, "BASIC", StringComparison.OrdinalIgnoreCase))
            {
                context["Salary.Basic"] = amount;
                context["Basic"] = amount;
            }

            trace.Add("Earnings", $"{e.Code}={amount}");
        }

        // Contractual gross = fixed salary-structure earnings only (excludes incentives/OT/reimbursements).
        var contractualGross = RoundMoney(allLines
            .Where(x => string.Equals(x.Phase, "Earnings", StringComparison.OrdinalIgnoreCase)
                        && structureCodes.Contains(x.Code)
                        && !string.Equals(x.Category, "Reimbursements", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x.Category, "Reimbursement", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x.Category, "Variable Earnings", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x.Category, "Additional Earnings", StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.Amount));
        context["Salary.ContractualGross"] = contractualGross;

        // UAE: approved OT hours from Time Masters → OVERTIME earning (not inventing hours).
        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
            && !allLines.Any(l => string.Equals(l.Code, "OVERTIME", StringComparison.OrdinalIgnoreCase)))
        {
            var ot = GlobalPayrollUaeCalculationSupport.TryComputeNormalOvertime(context, out var otNote);
            if (ot is decimal otAmount && otAmount > 0m)
            {
                // OT is not re-prorated by attendance factor (hours already approved for the period).
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    "OVERTIME", "Overtime Earnings", "Earnings", "Earnings",
                    RoundMoney(otAmount), null, otNote));
                context["OVERTIME"] = RoundMoney(otAmount);
                warnings.Add(otNote);
                trace.Add("Earnings", $"OVERTIME={RoundMoney(otAmount)}");
            }
            else if (!string.IsNullOrWhiteSpace(otNote))
            {
                trace.Add("Earnings", otNote);
            }

            var nightOt = GlobalPayrollUaeCalculationSupport.TryComputeNightOvertime(context, out var nightNote);
            if (nightOt is decimal nightAmount && nightAmount > 0m
                && !allLines.Any(l => string.Equals(l.Code, "OT_NIGHT", StringComparison.OrdinalIgnoreCase)))
            {
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    "OT_NIGHT", "Night Overtime Earnings", "Earnings", "Earnings",
                    RoundMoney(nightAmount), null, nightNote));
                context["OT_NIGHT"] = RoundMoney(nightAmount);
                warnings.Add(nightNote);
                trace.Add("Earnings", $"OT_NIGHT={RoundMoney(nightAmount)}");
            }
        }

        var gross = RoundMoney(allLines
            .Where(x => string.Equals(x.Phase, "Earnings", StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.Amount));
        context["Salary.Gross"] = gross;
        context["Gross"] = gross;
        trace.Add("Earnings", $"Gross={gross}; ContractualGross={contractualGross}");

        // 2) Pre-tax deductions
        var preTax = componentEvaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.PreTax,
            orderedComponents,
            input.Employee,
            context,
            eligibilityResolver,
            formulaFacade,
            out var preWarn);
        warnings.AddRange(preWarn);
        decimal preTaxTotal = 0m;
        foreach (var d in preTax.Where(x => !x.Skipped))
        {
            var amount = RoundMoney(d.Amount);
            preTaxTotal += amount;
            allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                d.Code, d.Name, d.Category, d.Phase.ToString(), amount, d.FormulaPreview, d.Note));
            context[d.Code] = amount;
            trace.Add("PreTax", $"{d.Code}={amount}");
        }
        preTaxTotal = RoundMoney(preTaxTotal);

        var taxable = RoundMoney(gross - preTaxTotal);
        context["Salary.Taxable"] = taxable;
        context["Taxable"] = taxable;
        trace.Add("PreTax", $"Taxable={taxable}");

        // 3) Statutory (adapter) — employee statutory kept separate from employer contributions
        var statutoryRules = input.StatutoryRules;
        GlobalPayrollUaeStatutoryEmployeeContext? uaeStatutoryContext = null;
        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode))
        {
            uaeStatutoryContext = GlobalPayrollUaeCalculationSupport.BuildUaeStatutoryEmployeeContext(
                input.Employee, input.PeriodEnd);
            GlobalPayrollUaeCalculationSupport.SeedUaeEosbContext(context, input.Employee, input.PeriodEnd);
            statutoryRules = GlobalPayrollUaeCalculationSupport.FilterApplicableUaeStatutoryRules(
                statutoryRules, input.Employee, uaeStatutoryContext, out var uaeFilterNotes);
            foreach (var fn in uaeFilterNotes)
            {
                warnings.Add(fn);
                trace.Add("Statutory", fn);
            }
        }

        // Seed Config.PF.* / Config.ESI.* from Statutory Rules so Formula Builder AST and adapters share rates.
        GlobalPayrollIndiaPfFormula.SeedConfigFromStatutoryRules(
            context,
            statutoryRules.Select(r => (r.Code, r.RuleType, r.WageCeiling, r.EmployeeRate, r.EmployerRate)));
        GlobalPayrollIndiaEsiFormula.SeedConfigFromStatutoryRules(
            context,
            statutoryRules.Select(r => (r.Code, r.RuleType, r.WageCeiling, r.EmployeeRate, r.EmployerRate, r.RatesJson)));
        GlobalPayrollIndiaEsiFormula.SeedRuntimeWageAliases(context);

        decimal? basicWage = context.TryGetValue("Salary.Basic", out var basicCtx) ? basicCtx : null;
        decimal? hraAmount = context.TryGetValue("Component.HRA", out var hraCtx)
            ? hraCtx
            : context.TryGetValue("HRA", out var hraAlias) ? hraAlias : null;
        decimal? specialAmount = context.TryGetValue("Component.SPECIAL", out var specialCtx)
            ? specialCtx
            : context.TryGetValue("SPECIAL", out var specialAlias) ? specialAlias : null;
        var statutoryOutcomes = statutoryResolver.Resolve(
            input.Configuration.CountryCode,
            gross,
            statutoryRules,
            out var statutoryWarn,
            basicWage,
            hraAmount,
            specialAmount,
            uaeStatutoryContext);
        warnings.AddRange(statutoryWarn);

        // UAE: prevent duplicate employer pension contribution when UAE-EMPLOYER-PENSION is active alongside UAE-GPSSA / UAE-GCC-SOCIAL.
        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
            && statutoryOutcomes.Any(o => GlobalPayrollUaeCalculationSupport.IsEmployerPensionRule(o.Code)))
        {
            statutoryOutcomes = statutoryOutcomes
                .Select(o => (GlobalPayrollUaeCalculationSupport.IsGpssaRule(o.Code)
                              || GlobalPayrollUaeCalculationSupport.IsGccSocialRule(o.Code))
                             && o.EmployerAmount > 0m
                    ? new GlobalPayrollStatutoryOutcome
                    {
                        Code = o.Code,
                        Name = o.Name,
                        EmployeeAmount = o.EmployeeAmount,
                        EmployerAmount = 0m,
                        GovernmentSupportAmount = o.GovernmentSupportAmount,
                        Note = string.IsNullOrWhiteSpace(o.Note)
                            ? "Employer pension tracked separately under EMPLOYER_PENSION (duplicate suppressed)."
                            : $"{o.Note}; Employer pension tracked separately under EMPLOYER_PENSION (duplicate suppressed).",
                        PtSnapshot = o.PtSnapshot,
                    }
                    : o)
                .ToList();
            trace.Add("Statutory", "UAE employer pension deduplicated: employer share emitted solely via EMPLOYER_PENSION.");
        }

        // Prefer sandboxed Formula Builder AST for employee PF/ESI when inputs resolve.
        // Employer statutory stays on the adapter/helper outcome and is never added to employee deductions.
        var statutoryLines = new List<GlobalPayrollStatutoryOutcome>();
        foreach (var outcome in statutoryOutcomes)
        {
            var outcomeRule = statutoryRules.FirstOrDefault(r =>
                string.Equals(r.Code, outcome.Code, StringComparison.OrdinalIgnoreCase));
            var outcomeRuleType = outcomeRule?.RuleType;

            if (GlobalPayrollIndiaPfFormula.IsPfRule(outcome.Code, outcomeRuleType ?? "PF")
                && !GlobalPayrollIndiaPtHalfYearly.IsPtRule(outcome.Code, outcomeRuleType))
            {
                var pfInputErrors = GlobalPayrollIndiaPfFormula.ValidateFormulaInputs(context);
                if (pfInputErrors.Count > 0 || basicWage is null)
                {
                    var detail = pfInputErrors.Count > 0
                        ? string.Join("; ", pfInputErrors)
                        : "Missing Salary.Basic";
                    warnings.Add($"{outcome.Code}: PF formula inputs invalid — {detail}; adapter amount retained.");
                    statutoryLines.Add(outcome);
                    continue;
                }

                var pfEval = formulaFacade.Evaluate(
                    GlobalPayrollIndiaPfFormula.BuildEmployeePfAst(),
                    new Dictionary<string, decimal>(context, StringComparer.OrdinalIgnoreCase),
                    rounding.CurrencyPrecision,
                    rounding.Method);
                if (!pfEval.Success || pfEval.Value is null)
                {
                    warnings.Add($"{outcome.Code}: PF formula error — {pfEval.Error}; adapter amount retained.");
                    statutoryLines.Add(outcome);
                    continue;
                }

                statutoryLines.Add(new GlobalPayrollStatutoryOutcome
                {
                    Code = outcome.Code,
                    Name = outcome.Name,
                    EmployeeAmount = pfEval.Value.Value.AsDecimal(),
                    EmployerAmount = outcome.EmployerAmount,
                    Note = GlobalPayrollIndiaPfFormula.ExpressionPreview,
                });
                trace.Add("Statutory", $"{outcome.Code} EE via Formula Builder AST");
                continue;
            }

            if (GlobalPayrollIndiaEsiFormula.IsEsiRule(outcome.Code, outcomeRuleType ?? "ESI"))
            {
                var esiConfig = GlobalPayrollIndiaEsiFormula.ParseConfiguration(
                    outcomeRule?.WageCeiling,
                    outcomeRule?.EmployeeRate,
                    outcomeRule?.EmployerRate,
                    outcomeRule?.RatesJson);

                var esiInputErrors = GlobalPayrollIndiaEsiFormula.ValidateFormulaInputs(context);
                if (esiInputErrors.Count > 0)
                {
                    warnings.Add($"{outcome.Code}: ESI formula inputs invalid — {string.Join("; ", esiInputErrors)}; adapter amount retained.");
                    statutoryLines.Add(outcome);
                    continue;
                }

                var esiEval = formulaFacade.Evaluate(
                    GlobalPayrollIndiaEsiFormula.BuildEmployeeEsiAst(esiConfig.WageComponents),
                    new Dictionary<string, decimal>(context, StringComparer.OrdinalIgnoreCase),
                    rounding.CurrencyPrecision,
                    rounding.Method);
                if (!esiEval.Success || esiEval.Value is null)
                {
                    warnings.Add($"{outcome.Code}: ESI formula error — {esiEval.Error}; adapter amount retained.");
                    statutoryLines.Add(outcome);
                    continue;
                }

                var breakdown = GlobalPayrollIndiaEsiFormula.BuildTestRunBreakdown(context, esiConfig);
                statutoryLines.Add(new GlobalPayrollStatutoryOutcome
                {
                    Code = outcome.Code,
                    Name = outcome.Name,
                    EmployeeAmount = esiEval.Value.Value.AsDecimal(),
                    EmployerAmount = breakdown.EmployerContribution ?? 0m,
                    Note = breakdown.Notes ?? GlobalPayrollIndiaEsiFormula.ExpressionPreview,
                });
                trace.Add(
                    "Statutory",
                    $"{outcome.Code} EE via Formula Builder AST; ESI wage={breakdown.EligibleWage}; eligible={breakdown.Eligible}; status={breakdown.EsiBreakdown?.EligibilityStatus}");
                continue;
            }

            if (GlobalPayrollIndiaPtHalfYearly.IsPtRule(outcome.Code, outcomeRuleType ?? "PT"))
            {
                var rule = outcomeRule;
                decimal monthlyPtWage;
                var useEmployeeGross = false;
                List<string>? configuredWageComponents = null;
                if (!string.IsNullOrWhiteSpace(rule?.RatesJson))
                {
                    try
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(rule.RatesJson);
                        if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
                        {
                            if (doc.RootElement.TryGetProperty("salaryBasis", out var sbEl)
                                && sbEl.ValueKind == System.Text.Json.JsonValueKind.String
                                && string.Equals(sbEl.GetString(), "EmployeeGross", StringComparison.OrdinalIgnoreCase))
                            {
                                useEmployeeGross = true;
                            }
                            if (doc.RootElement.TryGetProperty("wageComponents", out var wcEl)
                                && wcEl.ValueKind == System.Text.Json.JsonValueKind.Array)
                            {
                                configuredWageComponents = new List<string>();
                                foreach (var item in wcEl.EnumerateArray())
                                {
                                    var rawCode = item.GetString()?.Trim();
                                    if (!string.IsNullOrWhiteSpace(rawCode))
                                        configuredWageComponents.Add(rawCode);
                                }
                            }
                        }
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        // Ignore malformed JSON and fall back to default PT wage calculation.
                    }
                }

                if (useEmployeeGross)
                {
                    monthlyPtWage = gross;
                }
                else if (configuredWageComponents is { Count: > 0 })
                {
                    monthlyPtWage = 0m;
                    foreach (var compKey in configuredWageComponents)
                    {
                        var bare = compKey.StartsWith("Component.", StringComparison.OrdinalIgnoreCase)
                            ? compKey["Component.".Length..]
                            : compKey;
                        if (context.TryGetValue(compKey, out var v1))
                            monthlyPtWage += Math.Max(0m, v1);
                        else if (context.TryGetValue($"Component.{bare}", out var v2))
                            monthlyPtWage += Math.Max(0m, v2);
                        else if (context.TryGetValue(bare, out var v3))
                            monthlyPtWage += Math.Max(0m, v3);
                    }
                }
                else
                {
                    monthlyPtWage = GlobalPayrollIndiaPtHalfYearly.MonthlyPtWage(
                        basicWage ?? 0m,
                        hraAmount ?? 0m,
                        specialAmount ?? 0m);
                    if (monthlyPtWage <= 0m && basicWage is null && hraAmount is null && specialAmount is null)
                        monthlyPtWage = gross;
                }

                var slabs = GlobalPayrollIndiaPtHalfYearly.ParseSlabs(rule?.SlabsJson, rule?.RatesJson);
                GlobalPayrollIndiaPtHalfYearly.PtPeriodState? prior = null;
                if (input.PtPeriodState is { } pts)
                {
                    prior = new GlobalPayrollIndiaPtHalfYearly.PtPeriodState(
                        pts.AssessmentPeriodKey,
                        pts.CumulativePtWage,
                        pts.TotalDeducted,
                        pts.HalfYearlyLiability,
                        pts.SelectedSlabAmount,
                        pts.ProcessedMonthKeys,
                        pts.LedgerJson);
                }

                var ptResult = GlobalPayrollIndiaPtHalfYearly.Calculate(
                    input.PeriodStart,
                    monthlyPtWage,
                    prior,
                    slabs,
                    fallbackFixed: rule?.ContributionCeiling,
                    ratesJson: rule?.RatesJson ?? GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson());
                var nextState = GlobalPayrollIndiaPtHalfYearly.ApplyResult(prior, ptResult, input.PeriodStart);
                var ptLineSnapshot = new GlobalPayrollPtSnapshotDto(
                    ptResult.AssessmentPeriodKey,
                    ptResult.PeriodStart,
                    ptResult.PeriodEnd,
                    ptResult.MonthlyPtWage,
                    ptResult.HalfYearlyAccumulatedWage,
                    ptResult.SelectedSlabAmount,
                    ptResult.HalfYearlyLiability,
                    ptResult.MonthlyDeduction,
                    ptResult.AlreadyDeductedBefore,
                    ptResult.RemainingLiabilityAfter,
                    ptResult.MonthAction,
                    ptResult.IsDuplicateMonth,
                    ptResult.Notes,
                    nextState.LedgerJson,
                    nextState.ProcessedMonthKeys);

                context["Statutory.PT.MonthlyWage"] = ptResult.MonthlyPtWage;
                context["Config.PT.AccumulatedWage"] = ptResult.HalfYearlyAccumulatedWage;
                context["Config.PT.HalfYearlyLiability"] = ptResult.HalfYearlyLiability;
                context["Config.PT.MonthlyInstallment"] = ptResult.MonthlyInstallmentBase;
                context["Config.PT.RemainingLiability"] = Math.Max(0m, ptResult.HalfYearlyLiability - ptResult.AlreadyDeductedBefore);
                context["Config.PT.IsReconciliationMonth"] = ptResult.MonthsRemainingIncludingCurrent <= 1 ? 1m : 0m;

                statutoryLines.Add(new GlobalPayrollStatutoryOutcome
                {
                    Code = outcome.Code,
                    Name = outcome.Name,
                    EmployeeAmount = ptResult.MonthlyDeduction,
                    EmployerAmount = 0m,
                    Note =
                        $"{GlobalPayrollIndiaPtHalfYearly.ExpressionPreview} | {ptResult.AssessmentPeriodKey} | "
                        + $"wage={ptResult.MonthlyPtWage}; accum={ptResult.HalfYearlyAccumulatedWage}; "
                        + $"slab={ptResult.SelectedSlabAmount}; liability={ptResult.HalfYearlyLiability}; "
                        + $"deduction={ptResult.MonthlyDeduction}; remaining={ptResult.RemainingLiabilityAfter}",
                    PtSnapshot = ptLineSnapshot,
                });
                trace.Add(
                    "Statutory",
                    $"{outcome.Code} PT half-yearly {ptResult.MonthAction}: deduction={ptResult.MonthlyDeduction} remaining={ptResult.RemainingLiabilityAfter}");
                continue;
            }

            if (GlobalPayrollIndiaTdsFormula.IsTdsRule(outcome.Code, outcomeRuleType))
            {
                var rule = outcomeRule;
                var tdsConfig = GlobalPayrollIndiaTdsFormula.ParseConfiguration(rule?.SlabsJson, rule?.RatesJson);
                var remainingMonths = GlobalTax.India.IndiaTaxLegalPeriod.RemainingSalaryPaymentsAfterCurrent(input.PeriodStart) + 1;
                var tdsResult = GlobalPayrollIndiaTdsFormula.Calculate(
                    tdsConfig,
                    new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                        MonthlyGross: taxable,
                        RemainingMonths: remainingMonths,
                        PayrollPeriodStart: input.PeriodStart));

                GlobalPayrollIndiaTdsFormula.SeedContextFromResult(context, tdsResult);

                var tdsEval = formulaFacade.Evaluate(
                    GlobalPayrollIndiaTdsFormula.BuildEmployeeTdsAst(),
                    new Dictionary<string, decimal>(context, StringComparer.OrdinalIgnoreCase),
                    rounding.CurrencyPrecision,
                    rounding.Method);
                var monthlyTds = tdsEval.Success && tdsEval.Value is not null
                    ? tdsEval.Value.Value.AsDecimal()
                    : tdsResult.MonthlyTds;

                statutoryLines.Add(new GlobalPayrollStatutoryOutcome
                {
                    Code = outcome.Code,
                    Name = outcome.Name,
                    EmployeeAmount = monthlyTds,
                    EmployerAmount = 0m,
                    Note =
                        $"{GlobalPayrollIndiaTdsFormula.ExpressionPreview} | {tdsResult.FinancialYear} ({tdsResult.SelectedRegime}) | "
                        + $"annualTax={tdsResult.TotalAnnualTax}; monthly={monthlyTds}",
                });
                trace.Add(
                    "Statutory",
                    $"{outcome.Code} TDS ({tdsResult.SelectedRegime}) via Formula Builder AST: annual={tdsResult.TotalAnnualTax}; monthly={monthlyTds}");
                continue;
            }

            // UAE-EOSB: for standard gratuity TerminationSettlement, evaluate the sandboxed UAE_EOSB Formula Builder AST
            // strictly as an Employer Liability (EmployeeAmount = 0; never an employee deduction).
            // MonthlyAccrual and AlternativeSavings schemes stay on the adapter's incremental liability outcome.
            if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
                && GlobalPayrollUaeCalculationSupport.IsEosbRule(outcome.Code)
                && string.Equals(uaeStatutoryContext?.UaeEosbCalculationMode, "TerminationSettlement", StringComparison.OrdinalIgnoreCase)
                && (outcomeRule?.RatesJson is null
                    || !outcomeRule.RatesJson.Contains("ALTERNATIVE_SAVINGS", StringComparison.OrdinalIgnoreCase))
                && basicWage is > 0m)
            {
                var eosbCtx = new Dictionary<string, decimal>(context, StringComparer.OrdinalIgnoreCase)
                {
                    ["Salary.Basic"] = basicWage.Value,
                };
                var eosbEval = formulaFacade.Evaluate(
                    GlobalPayrollUaeFormulaCatalog.BuildUaeEosbAst(),
                    eosbCtx,
                    rounding.CurrencyPrecision,
                    rounding.Method);
                var eosbAmount = eosbEval.Success && eosbEval.Value is not null
                    ? eosbEval.Value.Value.AsDecimal()
                    : outcome.EmployerAmount;

                statutoryLines.Add(new GlobalPayrollStatutoryOutcome
                {
                    Code = outcome.Code,
                    Name = outcome.Name,
                    EmployeeAmount = 0m,
                    EmployerAmount = eosbAmount,
                    Note = $"UAE_EOSB (TerminationSettlement via Formula Builder AST): Basic={basicWage.Value:0.00}, EligibleServiceYears={eosbCtx.GetValueOrDefault("Employee.EligibleServiceYears"):0.####}, EmployerLiability={eosbAmount:0.00} AED; Employee deduction = 0.",
                });
                trace.Add("Statutory", $"{outcome.Code} EOSB TerminationSettlement via Formula Builder AST: ER={eosbAmount} EE=0");
                continue;
            }

            statutoryLines.Add(outcome);
        }

        decimal statutoryEmployee = 0m;
        decimal statutoryEmployer = 0m;
        foreach (var s in statutoryLines)
        {
            var eeAmt = RoundMoney(s.EmployeeAmount);
            var erAmt = RoundMoney(s.EmployerAmount);
            statutoryEmployee += eeAmt;
            statutoryEmployer += erAmt;
            if (eeAmt != 0m)
            {
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    s.Code, s.Name, "Statutory", "Statutory", eeAmt, s.Note, s.Note));
                context[s.Code] = eeAmt;
                GlobalPayrollStatutoryContextAliases.ApplyEmployee(context, s.Code, eeAmt);
            }

            if (erAmt != 0m)
            {
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    $"{s.Code}_ER", $"{s.Name} (Employer)", "Contribution", "Employer",
                    erAmt, null, "Employer statutory contribution — does not reduce employee net pay."));
                GlobalPayrollStatutoryContextAliases.ApplyEmployer(context, s.Code, erAmt);
            }

            var govAmt = RoundMoney(s.GovernmentSupportAmount);
            if (govAmt > 0m)
            {
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    $"{s.Code}_GOV_SUPPORT", $"{s.Name} (Government Support)", "GovernmentSubsidy", "Employer",
                    govAmt, null, "Qualifying private-sector government subsidy — tracked separately; never deducted from employee net pay."));
                context[$"{s.Code}.GovernmentSupport"] = govAmt;
            }

            trace.Add("Statutory", $"{s.Code} EE={eeAmt} ER={erAmt}" + (govAmt > 0m ? $" GOV={govAmt}" : ""));
        }

        var statutoryComponents = componentEvaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.Statutory,
            orderedComponents,
            input.Employee,
            context,
            eligibilityResolver,
            formulaFacade,
            out var statCompWarn);
        warnings.AddRange(statCompWarn);
        var hasStatutoryEosb = statutoryLines.Any(s => GlobalPayrollUaeCalculationSupport.IsEosbRule(s.Code));
        foreach (var s in statutoryComponents.Where(x => !x.Skipped))
        {
            if (hasStatutoryEosb && GlobalPayrollUaeCalculationSupport.IsEosbRule(s.Code))
            {
                trace.Add("Statutory", $"{s.Code} skipped in component phase — already calculated via UAE-EOSB statutory rule (duplicate prevented).");
                continue;
            }

            var amount = RoundMoney(s.Amount);
            statutoryEmployee += amount;
            allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                s.Code, s.Name, s.Category, s.Phase.ToString(), amount, s.FormulaPreview, s.Note));
            context[s.Code] = amount;
            trace.Add("Statutory", $"{s.Code}={amount}");
        }
        statutoryEmployee = RoundMoney(statutoryEmployee);
        statutoryEmployer = RoundMoney(statutoryEmployer);

        // 4) Post-tax deductions
        var postTax = componentEvaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.PostTax,
            orderedComponents,
            input.Employee,
            context,
            eligibilityResolver,
            formulaFacade,
            out var postWarn);
        warnings.AddRange(postWarn);
        decimal postTaxTotal = 0m;
        var lopHandled = false;
        foreach (var d in postTax.Where(x => !x.Skipped))
        {
            var amount = RoundMoney(d.Amount);
            var note = d.Note;
            if (string.Equals(d.Code, "LOP", StringComparison.OrdinalIgnoreCase))
            {
                lopHandled = true;
                if (earningsAlreadyProrated)
                {
                    // Approach B: earnings already prorated — never double-deduct LOP.
                    warnings.Add(
                        "LOP component zeroed — earnings already attendance-prorated (Approach B).");
                    trace.Add("PostTax", "LOP skipped (Approach B — no double LOP).");
                    continue;
                }

                // Prefer LOP on contractual gross (excludes OT/incentive) × LopDays.
                var lopBase = context.TryGetValue("Salary.ContractualGross", out var cg) && cg > 0m
                    ? cg
                    : contractualGross;
                var computedLop = GlobalPayrollUaeCalculationSupport.TryComputeLopDeduction(
                    context, lopBase, earningsAlreadyProrated: false, out var lopNote);
                if (computedLop is decimal lopAmount)
                {
                    amount = RoundMoney(lopAmount);
                    note = string.IsNullOrWhiteSpace(note) ? lopNote : $"{note}; {lopNote}";
                }
            }

            postTaxTotal += amount;
            allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                d.Code, d.Name, d.Category, d.Phase.ToString(), amount, d.FormulaPreview, note));
            context[d.Code] = amount;
            trace.Add("PostTax", $"{d.Code}={amount}");
        }

        // If LOP days exist but no LOP component was configured, apply Approach A for UAE.
        if (!lopHandled
            && GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
            && !earningsAlreadyProrated)
        {
            var lopBase = context.TryGetValue("Salary.ContractualGross", out var cg2) && cg2 > 0m
                ? cg2
                : contractualGross;
            var computedLop = GlobalPayrollUaeCalculationSupport.TryComputeLopDeduction(
                context, lopBase, earningsAlreadyProrated: false, out var lopNote);
            if (computedLop is decimal lopAmount && lopAmount > 0m)
            {
                var amount = RoundMoney(lopAmount);
                postTaxTotal += amount;
                allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                    "LOP", "Loss of Pay", "Deduction", "PostTax", amount, null, lopNote));
                context["LOP"] = amount;
                warnings.Add(lopNote);
                trace.Add("PostTax", $"LOP={amount}");
            }
        }

        postTaxTotal = RoundMoney(postTaxTotal);

        var totalDeductions = RoundMoney(preTaxTotal + statutoryEmployee + postTaxTotal);
        var netPay = RoundMoney(gross - totalDeductions, final: rounding.ApplyFinalTotalRounding);
        context["Salary.Net"] = netPay;
        context["NetPay"] = netPay;
        trace.Add("Net", $"TotalDeductions={totalDeductions}; NetPay={netPay}");

        // 5) Employer contributions (never combined into employee deductions)
        var employerComponents = componentEvaluator.EvaluatePhase(
            GlobalPayrollCalculationPhase.Employer,
            orderedComponents,
            input.Employee,
            context,
            eligibilityResolver,
            formulaFacade,
            out var erWarn);
        warnings.AddRange(erWarn);
        decimal employerComponentTotal = 0m;
        foreach (var e in employerComponents.Where(x => !x.Skipped))
        {
            var amount = RoundMoney(e.Amount);
            employerComponentTotal += amount;
            allLines.Add(new GlobalPayrollCalculationComponentLineDto(
                e.Code, e.Name, e.Category, e.Phase.ToString(), amount, e.FormulaPreview, e.Note));
            context[e.Code] = amount;
            trace.Add("Employer", $"{e.Code}={amount}");
        }

        var employerCost = RoundMoney(
            gross + employerComponentTotal + statutoryEmployer,
            final: rounding.ApplyFinalTotalRounding);
        trace.Add("Employer", $"EmployerCost={employerCost}");

        // 6) Validate (settings-driven outcomes for negative net / missing inputs)
        if (GlobalPayrollUaeCalculationSupport.IsUae(input.Configuration.CountryCode)
            && totalDeductions > 0m)
        {
            var fields = GlobalPayrollUaeCalculationSupport.ParseFieldValues(input.Employee.FieldValuesJson);
            var hasLegalException = fields.TryGetValue("ae.deductionCeilingException", out var excRaw)
                && bool.TryParse(excRaw, out var excFlag)
                && excFlag;
            var ceilingBase = contractualGross > 0m ? contractualGross : gross;
            if (!GlobalPayrollUaeCalculationSupport.ValidateCombinedDeductionCeiling(
                ceilingBase, totalDeductions, hasLegalException, out _, out var ceilingMsg))
            {
                warnings.Add(ceilingMsg);
                trace.Add("Validate", $"WARN: {ceilingMsg}");
            }
            else if (hasLegalException && totalDeductions > ceilingBase * 0.50m)
            {
                warnings.Add(ceilingMsg);
                trace.Add("Validate", ceilingMsg);
            }
        }

        var validation = validator.Validate(
            input, gross, taxable, totalDeductions, netPay, employerCost, input.Policy);
        warnings.AddRange(validation.Warnings);
        errors.AddRange(validation.Errors);
        foreach (var err in validation.Errors)
            trace.Add("Validate", $"ERROR: {err}");
        foreach (var w in validation.Warnings)
            trace.Add("Validate", $"WARN: {w}");

        var isValid = validation.IsValid && errors.Count == 0;
        var status = isValid ? "Completed" : "Failed";
        if (isValid && warnings.Count > 0)
            status = "CompletedWithWarnings";

        var ptSnapshot = statutoryLines.Select(s => s.PtSnapshot).FirstOrDefault(s => s is not null);

        return new GlobalPayrollCalculationResultDto(
            Id: null,
            input.Configuration.LegalEntityPublicId,
            input.Employee.EmployeePublicId,
            input.Employee.EmployeeId,
            input.PeriodStart,
            input.PeriodEnd,
            input.Configuration.CountryCode,
            input.Configuration.CurrencyCode,
            gross,
            taxable,
            totalDeductions,
            netPay,
            employerCost,
            status,
            GlobalPayrollCalculationEngineVersions.Current,
            input.Configuration.ProfileVersionsJson,
            allLines,
            trace.Build(),
            warnings.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            errors.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Persisted: false,
            PtSnapshot: ptSnapshot);
    }

    static IReadOnlyList<GlobalPayrollResolvedComponent> ApplyCalculationOrder(
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        GlobalPayrollCalculationSettingsBagDto settings)
    {
        // Dependencies always win; user priority only tie-breaks independent components.
        var priorityByCode = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (settings.Dependency.AllowUserPriorityForIndependentOnly)
        {
            var i = 0;
            foreach (var code in settings.Dependency.IndependentPriorityCodes)
            {
                if (!string.IsNullOrWhiteSpace(code))
                    priorityByCode[code.Trim()] = i++;
            }
        }

        return components
            .OrderBy(c => PhaseSequence(c.Phase, settings))
            .ThenBy(c => priorityByCode.TryGetValue(c.Code, out var p) ? p : int.MaxValue)
            .ThenBy(c => c.SortOrder)
            .ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static int PhaseSequence(
        GlobalPayrollCalculationPhase phase,
        GlobalPayrollCalculationSettingsBagDto settings)
    {
        string key = phase switch
        {
            GlobalPayrollCalculationPhase.Earnings => "BasicEarnings",
            GlobalPayrollCalculationPhase.PreTax => "PreTaxDeductions",
            GlobalPayrollCalculationPhase.Statutory => "StatutoryEmployee",
            GlobalPayrollCalculationPhase.PostTax => "PostTaxDeductions",
            GlobalPayrollCalculationPhase.Employer => "EmployerContributions",
            _ => phase.ToString(),
        };

        var group = settings.CalculationOrder
            .FirstOrDefault(g => string.Equals(g.GroupKey, key, StringComparison.OrdinalIgnoreCase));
        return group?.Sequence ?? (int)phase * 10;
    }

    async Task<GlobalPayrollCalculationBatchResultDto> RunBatchAsync(
        GlobalPayrollCalculationRequestDto request,
        bool persist,
        CancellationToken ct)
    {
        if (request.LegalEntityId == Guid.Empty)
            throw new InvalidOperationException("LegalEntityId is required.");
        if (request.Employees.Count == 0)
            throw new InvalidOperationException("At least one employee is required.");
        if (request.PeriodEnd < request.PeriodStart)
            throw new InvalidOperationException("PeriodEnd cannot be earlier than PeriodStart.");

        var configuration = await configurationResolver.ResolveForLegalEntityAsync(
            request.LegalEntityId,
            request.ConfigurationProfileId,
            request.CountryCode,
            ct);

        var policy = await policyResolver.ResolveAsync(
            configuration.CountryCode,
            configuration.LegalEntityId,
            configuration.ConfigurationProfileId,
            ct);
        var statutoryRules = await configurationResolver.ResolveStatutoryRulesAsync(
            configuration.CountryCode, ct);

        var results = new List<GlobalPayrollCalculationResultDto>();
        var success = 0;
        var failed = 0;

        foreach (var empReq in request.Employees)
        {
            GlobalPayrollResolvedEmployee employee;
            try
            {
                employee = await configurationResolver.ResolveEmployeeAsync(
                    request.LegalEntityId, empReq, ct);
            }
            catch (Exception ex)
            {
                failed++;
                results.Add(FailedEmployeeResult(
                    configuration, empReq, request, ex.Message));
                continue;
            }

            // Prefer the employee's assigned published Configuration Profile (exact versions).
            var employeeConfiguration = configuration;
            if (employee.ConfigurationProfilePublicId is Guid empProfileId
                && empProfileId != Guid.Empty
                && empProfileId != configuration.ConfigurationProfilePublicId)
            {
                try
                {
                    employeeConfiguration = await configurationResolver.ResolveForLegalEntityAsync(
                        request.LegalEntityId,
                        empProfileId,
                        employee.CountryCode,
                        ct);
                }
                catch (Exception ex)
                {
                    failed++;
                    results.Add(FailedEmployeeResult(
                        configuration, empReq, request, ex.Message,
                        employee.EmployeeId, employee.EmployeePublicId));
                    continue;
                }
            }

            IReadOnlyDictionary<string, decimal> attendance;
            try
            {
                attendance = await attendanceResolver.ResolveAsync(
                    employeeConfiguration.LegalEntityId,
                    employeeConfiguration.ConfigurationProfileId,
                    empReq.Attendance ?? request.DefaultAttendance,
                    ct);
            }
            catch (Exception ex)
            {
                failed++;
                results.Add(FailedEmployeeResult(
                    employeeConfiguration, empReq, request,
                    ex.Message,
                    employee.EmployeeId,
                    employee.EmployeePublicId));
                continue;
            }

            var employeePolicy = await policyResolver.ResolveAsync(
                employeeConfiguration.CountryCode,
                employeeConfiguration.LegalEntityId,
                employeeConfiguration.ConfigurationProfileId,
                ct);
            var employeeStatutory = await configurationResolver.ResolveStatutoryRulesAsync(
                employeeConfiguration.CountryCode, ct);

            var components = await configurationResolver.ResolveComponentsAsync(
                employee,
                employeeConfiguration.CountryCode,
                empReq.InlineComponents,
                ct);

            var ptState = await LoadPtPeriodStateAsync(
                employeeConfiguration.CompanyId,
                employee.EmployeeId,
                request.PeriodStart,
                ct);

            var input = new GlobalPayrollResolvedCalculationInput
            {
                Configuration = employeeConfiguration,
                Employee = employee,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                AttendanceVariables = attendance,
                Components = components,
                StatutoryRules = employeeStatutory,
                Policy = employeePolicy,
                PtPeriodState = ptState,
            };

            var result = CalculateCore(input);

            if (persist && result.Errors.Count == 0)
            {
                result = await PersistAsync(result, employeeConfiguration, ct);
            }

            results.Add(result);
            if (result.Errors.Count == 0) success++;
            else failed++;
        }

        return new GlobalPayrollCalculationBatchResultDto(
            GlobalPayrollCalculationEngineVersions.Current,
            results.Count,
            success,
            failed,
            results);
    }

    async Task<GlobalPayrollCalculationResultDto> PersistAsync(
        GlobalPayrollCalculationResultDto result,
        GlobalPayrollResolvedConfiguration configuration,
        CancellationToken ct)
    {
        var entity = new GpPayrollCalculationResult
        {
            PublicId = Guid.NewGuid(),
            CompanyId = configuration.CompanyId,
            LegalEntityId = configuration.LegalEntityId,
            EmployeeId = result.EmployeeId,
            EmployeePublicId = result.EmployeePublicId,
            PeriodStart = result.PeriodStart,
            PeriodEnd = result.PeriodEnd,
            Gross = result.Gross,
            Taxable = result.Taxable,
            TotalDeductions = result.TotalDeductions,
            NetPay = result.NetPay,
            EmployerCost = result.EmployerCost,
            Status = result.Status,
            ProfileVersionRefsJson = result.ProfileVersionsJson,
            EngineVersion = result.EngineVersion,
            TraceJson = traceService.Serialize(result.Trace),
            ComponentBreakdownJson = JsonSerializer.Serialize(result.Components, JsonOptions),
            CountryCode = result.CountryCode,
            CurrencyCode = result.CurrencyCode,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

        db.GpPayrollCalculationResults.Add(entity);
        if (result.PtSnapshot is { } pt)
            await UpsertPtPeriodAccountAsync(configuration.CompanyId, result.EmployeeId, pt, result.PeriodStart, ct);
        await db.SaveChangesAsync(ct);

        return result with
        {
            Id = entity.PublicId,
            Persisted = true,
        };
    }

    async Task<GlobalPayrollPtPeriodState?> LoadPtPeriodStateAsync(
        long companyId,
        long employeeId,
        DateOnly payrollPeriodStart,
        CancellationToken ct)
    {
        if (employeeId <= 0)
            return null;

        // Prefer any open account whose calendar window contains this payroll month.
        var accounts = await db.GpEmployeePtPeriodAccounts.AsNoTracking()
            .Where(a => a.CompanyId == companyId && a.EmployeeId == employeeId && !a.IsDeleted)
            .ToListAsync(ct);
        var account = accounts.FirstOrDefault(a =>
            a.PeriodStart <= payrollPeriodStart && a.PeriodEnd >= payrollPeriodStart)
            ?? accounts.OrderByDescending(a => a.LastPayrollPeriodStart).FirstOrDefault();
        if (account is null)
            return null;

        IReadOnlyList<string> processed = string.IsNullOrWhiteSpace(account.ProcessedMonthsJson)
            ? Array.Empty<string>()
            : (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(account.ProcessedMonthsJson, JsonOptions)
              ?? new List<string>());

        return new GlobalPayrollPtPeriodState
        {
            AssessmentPeriodKey = account.AssessmentPeriodKey,
            CumulativePtWage = account.CumulativePtWage,
            TotalDeducted = account.TotalDeducted,
            HalfYearlyLiability = account.HalfYearlyLiability,
            SelectedSlabAmount = account.SelectedSlabAmount,
            ProcessedMonthKeys = processed,
            LedgerJson = account.LedgerJson,
        };
    }

    async Task UpsertPtPeriodAccountAsync(
        long companyId,
        long employeeId,
        GlobalPayrollPtSnapshotDto pt,
        DateOnly payrollPeriodStart,
        CancellationToken ct)
    {
        if (employeeId <= 0 || string.IsNullOrWhiteSpace(pt.AssessmentPeriodKey))
            return;

        var account = await db.GpEmployeePtPeriodAccounts
            .FirstOrDefaultAsync(a =>
                a.CompanyId == companyId
                && a.EmployeeId == employeeId
                && a.AssessmentPeriodKey == pt.AssessmentPeriodKey
                && !a.IsDeleted, ct);

        var processedJson = JsonSerializer.Serialize(pt.ProcessedMonthKeys, JsonOptions);
        if (account is null)
        {
            account = new GpEmployeePtPeriodAccount
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                AssessmentPeriodKey = pt.AssessmentPeriodKey,
                PeriodStart = pt.PeriodStart,
                PeriodEnd = pt.PeriodEnd,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                VersionNo = [],
            };
            db.GpEmployeePtPeriodAccounts.Add(account);
        }

        account.CumulativePtWage = pt.HalfYearlyAccumulatedWage;
        account.SelectedSlabAmount = pt.SelectedSlabAmount;
        account.HalfYearlyLiability = pt.HalfYearlyLiability;
        account.TotalDeducted = pt.AlreadyDeducted + Math.Max(0m, pt.MonthlyDeduction);
        if (pt.MonthlyDeduction < 0m)
            account.TotalDeducted = Math.Max(0m, account.TotalDeducted + pt.MonthlyDeduction);
        account.RemainingLiability = pt.RemainingLiability;
        account.ProcessedMonthsJson = processedJson;
        account.LedgerJson = pt.LedgerJson;
        account.LastPayrollPeriodStart = payrollPeriodStart;
        account.Status = !pt.IsDuplicateMonth && pt.RemainingLiability <= 0m
            ? "Reconciled"
            : "Open";
        account.ModifiedDate = DateTime.UtcNow;
        account.ModifiedBy = scope.UserId;
    }

    static GlobalPayrollCalculationResultDto FailedEmployeeResult(
        GlobalPayrollResolvedConfiguration configuration,
        GlobalPayrollCalculationEmployeeRequestDto empReq,
        GlobalPayrollCalculationRequestDto request,
        string error,
        long employeeId = 0,
        Guid? employeePublicId = null) =>
        new(
            Id: null,
            configuration.LegalEntityPublicId,
            employeePublicId ?? empReq.EmployeePublicId ?? Guid.Empty,
            employeeId,
            request.PeriodStart,
            request.PeriodEnd,
            configuration.CountryCode,
            configuration.CurrencyCode,
            Gross: 0,
            Taxable: 0,
            TotalDeductions: 0,
            NetPay: 0,
            EmployerCost: 0,
            Status: "Failed",
            GlobalPayrollCalculationEngineVersions.Current,
            configuration.ProfileVersionsJson,
            Components: [],
            Trace:
            [
                new GlobalPayrollCalculationTraceStepDto(
                    "Attendance",
                    error,
                    DateTime.UtcNow),
            ],
            Warnings: [],
            Errors: [error],
            Persisted: false);

    static GlobalPayrollCalculationComponentLineDto ToLine(GlobalPayrollComponentEvaluationOutcome o) =>
        new(o.Code, o.Name, o.Category, o.Phase.ToString(), o.Amount, o.FormulaPreview, o.Note);

    static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    static decimal ResolvePayPeriodsPerYear(string? frequency) =>
        (frequency ?? "Monthly").Trim().ToUpperInvariant() switch
        {
            "WEEKLY" => 52m,
            "BIWEEKLY" or "BI-WEEKLY" or "FORTNIGHTLY" => 26m,
            "SEMIMONTHLY" or "SEMI-MONTHLY" or "SEMI MONTHLY" => 24m,
            "FOURWEEKLY" or "FOUR-WEEKLY" => 13m,
            "QUARTERLY" => 4m,
            "ANNUAL" or "YEARLY" => 1m,
            _ => 12m, // Monthly / Custom default
        };
}

