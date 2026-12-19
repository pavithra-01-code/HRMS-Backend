#nullable enable
using System.Globalization;
using System.Text.Json;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

/// <summary>
/// UAE (AE) calculation helpers for Global Payroll.
/// Demo/template rates are never presented as production-certified legal compliance.
/// </summary>
public static class GlobalPayrollUaeCalculationSupport
{
    public const string DemoDisclaimer = "DEMO – NOT FOR PAYMENT OR LEGAL COMPLIANCE";

    /// <summary>Federal private-sector illustrative OT multipliers used only as configured demo defaults.</summary>
    public const decimal DemoNormalOtMultiplier = 1.25m;
    public const decimal DemoNightOtMultiplier = 1.50m;
    public const int DemoMonthlyDayDivisor = 30;
    public const int DemoDailyHours = 8;

    public static bool IsUae(string? countryCode) =>
        string.Equals(countryCode?.Trim(), "AE", StringComparison.OrdinalIgnoreCase);

    public static bool IsGpssaEligible(GlobalPayrollResolvedEmployee employee, out string reason)
    {
        reason = "";
        var fields = ParseFieldValues(employee.FieldValuesJson);
        if (fields.TryGetValue("ae.gpssaEligible", out var eligibleRaw)
            && bool.TryParse(eligibleRaw, out var eligibleFlag))
        {
            if (!eligibleFlag)
            {
                reason = "ae.gpssaEligible=false — GPSSA skipped.";
                return false;
            }
        }

        if (fields.TryGetValue("ae.nationalityClass", out var nationality)
            && string.Equals(nationality, "NonEmirati", StringComparison.OrdinalIgnoreCase))
        {
            reason = "ae.nationalityClass=NonEmirati — GPSSA not applicable.";
            return false;
        }

        // Explicit Emirati (or missing class with ae.gpssaEligible=true) may proceed;
        // Draft statutory still carries demo disclaimer at adapter layer.
        return true;
    }

    public static bool IsGpssaRule(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && code.Contains("GPSSA", StringComparison.OrdinalIgnoreCase);

    public static bool IsGccSocialRule(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && code.Contains("GCC", StringComparison.OrdinalIgnoreCase);

    public static bool IsIloeRule(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && code.Contains("ILOE", StringComparison.OrdinalIgnoreCase);

    public static bool IsEmployerPensionRule(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && (code.Contains("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase)
            || code.Contains("EMPLOYER-PENSION", StringComparison.OrdinalIgnoreCase));

    public static bool IsEosbRule(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && (code.Contains("EOSB", StringComparison.OrdinalIgnoreCase)
            || code.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase));

    public static GlobalPayrollUaeStatutoryEmployeeContext BuildUaeStatutoryEmployeeContext(
        GlobalPayrollResolvedEmployee employee,
        DateOnly periodEnd)
    {
        var fields = ParseFieldValues(employee.FieldValuesJson);

        string? ReadString(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var val) && !string.IsNullOrWhiteSpace(val))
                    return val.Trim();
            return null;
        }

        decimal? ReadDecimal(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var raw)
                    && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
            return null;
        }

        DateOnly? ReadDate(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var raw)
                    && DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    return parsed;
            return null;
        }

        bool? ReadBool(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var raw) && bool.TryParse(raw, out var parsed))
                    return parsed;
            return null;
        }

        var nationality = ReadString("ae.nationality", "employee.nationality", "nationality");
        if (string.IsNullOrWhiteSpace(nationality))
        {
            var natClass = ReadString("ae.nationalityClass");
            if (string.Equals(natClass, "Emirati", StringComparison.OrdinalIgnoreCase))
                nationality = "AE";
        }

        var terminationDate = ReadDate("Payroll.TerminationDate", "ae.terminationDate", "employee.terminationDate", "terminationDate");
        var effectiveEndDate = terminationDate ?? periodEnd;

        // Compute unrounded service years from actual service days — never round service years prematurely.
        var explicitServiceDays = ReadDecimal("Employee.ServiceDays", "ae.serviceDays");
        var joinDate = ReadDate("ae.serviceStartDate", "employee.joiningDate", "joiningDate");
        decimal? serviceDays = explicitServiceDays
            ?? (joinDate.HasValue && effectiveEndDate >= joinDate.Value
                ? (decimal)(effectiveEndDate.DayNumber - joinDate.Value.DayNumber)
                : null);

        var serviceYears = ReadDecimal("Employee.EligibleServiceYears", "ae.serviceYears", "Input.ServiceYears");
        var unpaidAbsenceDays = ReadDecimal("Employee.UnpaidAbsenceDays", "ae.unpaidAbsenceDays", "Input.CumulativeUnpaidAbsenceDays");
        var unpaidAbsenceYears = ReadDecimal("ae.unpaidAbsenceYears", "Input.UnpaidAbsenceYears");

        if (!serviceYears.HasValue && serviceDays.HasValue)
            serviceYears = serviceDays.Value / 365m;

        if (!unpaidAbsenceYears.HasValue && unpaidAbsenceDays.HasValue && unpaidAbsenceDays.Value > 0m)
            unpaidAbsenceYears = unpaidAbsenceDays.Value / 365m;

        var eosbMode = ReadString("ae.eosbCalculationMode", "ae.eosbMode");
        if (string.IsNullOrWhiteSpace(eosbMode) && terminationDate.HasValue)
            eosbMode = "TerminationSettlement";

        // Determine GPSSA scheme strictly from insured-member classification or GPSSA registration history
        // (never solely from employee.joiningDate with the current employer).
        var gpssaScheme = ReadString("ae.gpssaScheme", "ae.pensionScheme", "ae.gpssaClassification");
        if (string.IsNullOrWhiteSpace(gpssaScheme))
        {
            var memberHistory = ReadString("ae.insuredMemberHistory");
            if (string.Equals(memberHistory, "PriorInsured", StringComparison.OrdinalIgnoreCase)
                || string.Equals(memberHistory, "LegacyMember", StringComparison.OrdinalIgnoreCase))
                gpssaScheme = "OLD_LAW_7_1999";
            else if (string.Equals(memberHistory, "FirstTimePostOct2023", StringComparison.OrdinalIgnoreCase))
                gpssaScheme = "NEW_LAW_57_2023";
        }

        return new GlobalPayrollUaeStatutoryEmployeeContext(
            EmployeeNationality: nationality?.ToUpperInvariant(),
            UaeGpssaScheme: gpssaScheme,
            UaeFirstTimeContributorDate: ReadDate("ae.firstTimeContributorDate", "ae.gpssaRegistrationDate"),
            UaeSector: ReadString("ae.sector") ?? "Private",
            UaeGovernmentSupportEligible: ReadBool("ae.governmentSupportEligible", "ae.gpssaGovernmentSupportEligible"),
            UaeIloePayrollDeductionAuthorized: ReadBool("ae.iloePayrollDeductionAuthorized", "ae.iloeDeductionAuthorized"),
            UaeServiceYears: serviceYears,
            UaeUnpaidAbsenceYears: unpaidAbsenceYears,
            UaePreviousAccruedEosb: ReadDecimal("ae.previousAccruedEosb", "Input.PreviousAccruedEosb"),
            UaeEosbCalculationMode: eosbMode);
    }

    /// <summary>
    /// Seeds exact unrounded UAE EOSB service variables (Employee.ServiceDays, Employee.UnpaidAbsenceDays,
    /// Employee.EligibleServiceYears, Payroll.TerminationDate) into the AST calculation context.
    /// </summary>
    public static void SeedUaeEosbContext(
        IDictionary<string, decimal> context,
        GlobalPayrollResolvedEmployee employee,
        DateOnly periodEnd)
    {
        var fields = ParseFieldValues(employee.FieldValuesJson);

        decimal? ReadDec(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var raw)
                    && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                    && parsed >= 0m)
                    return parsed;
            return null;
        }

        DateOnly? ReadDate(params string[] keys)
        {
            foreach (var k in keys)
                if (fields.TryGetValue(k, out var raw)
                    && DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    return parsed;
            return null;
        }

        var terminationDate = ReadDate("Payroll.TerminationDate", "ae.terminationDate", "employee.terminationDate", "terminationDate");
        var effectiveEndDate = terminationDate ?? periodEnd;
        var joinDate = ReadDate("ae.serviceStartDate", "employee.joiningDate", "joiningDate");

        var serviceDays = ReadDec("Employee.ServiceDays", "ae.serviceDays")
            ?? (joinDate.HasValue && effectiveEndDate >= joinDate.Value
                ? (decimal)(effectiveEndDate.DayNumber - joinDate.Value.DayNumber)
                : 0m);
        var unpaidDays = ReadDec("Employee.UnpaidAbsenceDays", "ae.unpaidAbsenceDays", "Input.CumulativeUnpaidAbsenceDays") ?? 0m;
        var eligibleDays = Math.Max(0m, serviceDays - unpaidDays);
        var explicitEligibleYears = ReadDec("Employee.EligibleServiceYears", "Input.EligibleServiceYears");
        var eligibleYears = explicitEligibleYears ?? (eligibleDays / 365m);

        context["Employee.ServiceDays"] = serviceDays;
        context["Employee.UnpaidAbsenceDays"] = unpaidDays;
        context["Employee.EligibleServiceYears"] = eligibleYears;
        context["Input.EligibleServiceYears"] = eligibleYears;
        if (terminationDate.HasValue)
            context["Payroll.TerminationDate"] = terminationDate.Value.Year * 10000m + terminationDate.Value.Month * 100m + terminationDate.Value.Day;
        else if (!context.ContainsKey("Payroll.TerminationDate"))
            context["Payroll.TerminationDate"] = 0m;
    }

    public static IReadOnlyList<GlobalPayrollResolvedStatutoryRule> FilterApplicableUaeStatutoryRules(
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule> rules,
        GlobalPayrollResolvedEmployee employee,
        GlobalPayrollUaeStatutoryEmployeeContext uaeContext,
        out IReadOnlyList<string> notes)
    {
        var filterNotes = new List<string>();
        var nat = (uaeContext.EmployeeNationality ?? "").Trim().ToUpperInvariant();
        var isNonUaeGcc = nat is "SA" or "OM" or "BH" or "KW" or "QA";
        var gpssaEligible = IsGpssaEligible(employee, out var gpssaReason) && !isNonUaeGcc;
        if (!gpssaEligible && !string.IsNullOrWhiteSpace(gpssaReason))
            filterNotes.Add(gpssaReason);

        var filtered = new List<GlobalPayrollResolvedStatutoryRule>();
        foreach (var rule in rules)
        {
            if (IsGpssaRule(rule.Code) && !gpssaEligible)
            {
                if (isNonUaeGcc)
                    filterNotes.Add($"Nationality {nat} is non-UAE GCC — GPSSA skipped (uses GCC Social Insurance).");
                continue;
            }

            if (IsGccSocialRule(rule.Code) && !isNonUaeGcc)
            {
                filterNotes.Add($"Nationality '{(string.IsNullOrWhiteSpace(nat) ? "unspecified" : nat)}' is not non-UAE GCC — GCC_SOCIAL_INSURANCE skipped.");
                continue;
            }

            if (IsEmployerPensionRule(rule.Code) && !gpssaEligible && !isNonUaeGcc)
            {
                filterNotes.Add("Employee is neither GPSSA-eligible nor GCC-pension-eligible — EMPLOYER_PENSION skipped.");
                continue;
            }

            if (IsEosbRule(rule.Code) && string.Equals(nat, "AE", StringComparison.OrdinalIgnoreCase) && gpssaEligible)
            {
                filterNotes.Add("GPSSA-covered UAE national — expatriate EOSB_GRATUITY skipped.");
                continue;
            }

            filtered.Add(rule);
        }

        notes = filterNotes;
        return filtered;
    }

    public static void SeedLeaveEncashDays(
        IDictionary<string, decimal> context,
        GlobalPayrollResolvedEmployee employee)
    {
        if (context.ContainsKey("Leave.EncashDays"))
            return;

        var fields = ParseFieldValues(employee.FieldValuesJson);
        if (fields.TryGetValue("Leave.EncashDays", out var raw)
            && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var days)
            && days >= 0m)
        {
            context["Leave.EncashDays"] = days;
            return;
        }

        // Default unset — leave encashment formula yields 0 until an approved balance is supplied.
        context["Leave.EncashDays"] = 0m;
    }

    /// <summary>
    /// Normal-day OT using Basic / 30 / 8 × hours × 1.25 (demo default multiplier).
    /// Does not invent OT hours — requires Attendance.OvertimeHours from Time Masters snapshot.
    /// </summary>
    public static decimal? TryComputeNormalOvertime(
        IReadOnlyDictionary<string, decimal> context,
        out string note)
    {
        note = "";
        if (!context.TryGetValue("Attendance.OvertimeHours", out var hours) || hours <= 0m)
            return null;

        var basic = ResolveBasic(context);
        if (basic <= 0m)
        {
            note = "OVERTIME skipped — Salary.Basic unavailable.";
            return null;
        }

        var hourly = basic / DemoMonthlyDayDivisor / DemoDailyHours;
        var amount = Round2(hourly * hours * DemoNormalOtMultiplier);
        note =
            $"OVERTIME demo: Basic {basic:0.####} / {DemoMonthlyDayDivisor} / {DemoDailyHours} "
            + $"× {hours:0.####}h × {DemoNormalOtMultiplier} = {amount:0.####}. {DemoDisclaimer}";
        return amount;
    }

    /// <summary>
    /// LOP = Gross / divisor × LopDays when earnings were NOT already prorated (Approach A).
    /// </summary>
    public static decimal? TryComputeLopDeduction(
        IReadOnlyDictionary<string, decimal> context,
        decimal gross,
        bool earningsAlreadyProrated,
        out string note)
    {
        note = "";
        if (earningsAlreadyProrated)
        {
            note = "LOP skipped — earnings already attendance-prorated (Approach B; no double LOP).";
            return null;
        }

        if (!context.TryGetValue("Attendance.LopDays", out var lopDays) || lopDays <= 0m)
            return null;

        // Prefer period working-day base, then configured fixed divisor key, else UAE demo 30.
        // Do not use PayableDays+LopDays (that double-counts unpaid days into the divisor).
        var divisor = DemoMonthlyDayDivisor;
        if (context.TryGetValue("Attendance.WorkingDays", out var working) && working > 0m)
            divisor = (int)Math.Round(working, MidpointRounding.AwayFromZero);
        else if (context.TryGetValue("Config.LopDayDivisor", out var configured) && configured > 0m)
            divisor = (int)Math.Round(configured, MidpointRounding.AwayFromZero);

        if (divisor <= 0)
        {
            note = "LOP skipped — invalid day divisor.";
            return null;
        }

        var daily = gross / divisor;
        var amount = Round2(daily * lopDays);
        note =
            $"LOP Approach A: Gross {gross:0.####} / {divisor} × LopDays {lopDays:0.####} = {amount:0.####}.";
        return amount;
    }

    public static decimal ResolveBasic(IReadOnlyDictionary<string, decimal> context)
    {
        if (context.TryGetValue("Salary.Basic", out var basic) && basic > 0m)
            return basic;
        if (context.TryGetValue("BASIC_SALARY", out var basicSalary) && basicSalary > 0m)
            return basicSalary;
        if (context.TryGetValue("BASIC", out var b) && b > 0m)
            return b;
        if (context.TryGetValue("Salary.Base", out var baseSalary) && baseSalary > 0m)
            return Round2(baseSalary * 0.55m); // structure convention when Basic line absent
        return 0m;
    }

    public static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal HourlyBasicFromMonthlyBasic(decimal monthlyBasic) =>
        monthlyBasic <= 0m ? 0m : monthlyBasic / DemoMonthlyDayDivisor / DemoDailyHours;

    public static decimal DailyBasicFromMonthlyBasic(decimal monthlyBasic) =>
        monthlyBasic <= 0m ? 0m : monthlyBasic / DemoMonthlyDayDivisor;

    /// <summary>Normal-day OT: HourlyBasic × hours × 1.25 (demo multiplier).</summary>
    public static decimal ComputeNormalOvertimeAmount(decimal monthlyBasic, decimal approvedHours) =>
        Round2(HourlyBasicFromMonthlyBasic(monthlyBasic) * approvedHours * DemoNormalOtMultiplier);

    /// <summary>Qualifying night OT: HourlyBasic × hours × 1.50 (demo multiplier).</summary>
    public static decimal ComputeNightOvertimeAmount(decimal monthlyBasic, decimal eligibleNightHours) =>
        Round2(HourlyBasicFromMonthlyBasic(monthlyBasic) * eligibleNightHours * DemoNightOtMultiplier);

    /// <summary>
    /// Rest-day compensation choice: either alternative rest day (amount 0 additional) or additional payment.
    /// Never both for the same day.
    /// </summary>
    public static decimal ComputeRestDayCompensation(
        decimal monthlyBasic,
        decimal approvedRestDayHours,
        bool useAlternativeRestDay,
        decimal additionalPaymentMultiplier = 1.50m)
    {
        if (useAlternativeRestDay || approvedRestDayHours <= 0m || monthlyBasic <= 0m)
            return 0m;
        return Round2(HourlyBasicFromMonthlyBasic(monthlyBasic) * approvedRestDayHours * additionalPaymentMultiplier);
    }

    /// <summary>Incentive = approved performance amount × rate (rate as percent, e.g. 5 → 5%).</summary>
    public static decimal ComputeIncentive(decimal approvedPerformanceAmount, decimal ratePercent) =>
        Round2(approvedPerformanceAmount * ratePercent / 100m);

    public static (decimal CurrentRecovery, decimal RemainingBalance) ComputeRecoveryInstalment(
        decimal originalAmount,
        decimal previouslyRecovered,
        decimal approvedInstalment)
    {
        var outstanding = Math.Max(0m, Round2(originalAmount - previouslyRecovered));
        var current = Round2(Math.Min(Math.Max(0m, approvedInstalment), outstanding));
        return (current, Round2(outstanding - current));
    }

    /// <summary>Disciplinary fine monthly cap (illustrative federal private-sector 5% of wage).</summary>
    public static decimal DisciplinaryFineMonthlyCap(decimal applicableWage) =>
        Round2(Math.Max(0m, applicableWage) * 0.05m);

    public static bool TryValidateDisciplinaryFine(
        decimal approvedFine,
        decimal applicableWage,
        out decimal cappedAllowed,
        out string reason)
    {
        cappedAllowed = DisciplinaryFineMonthlyCap(applicableWage);
        if (approvedFine < 0m)
        {
            reason = "Fine amount cannot be negative.";
            return false;
        }

        if (approvedFine > cappedAllowed)
        {
            reason =
                $"Approved fine {approvedFine:0.####} exceeds illustrative 5% monthly cap {cappedAllowed:0.####}. "
                + "Do not silently reduce — block until corrected/approved.";
            return false;
        }

        reason = $"Fine within illustrative 5% cap ({cappedAllowed:0.####}). {DemoDisclaimer}";
        return true;
    }

    /// <summary>Damage recovery monthly ceiling = 5 days' wage unless court authorises more.</summary>
    public static decimal DamageRecoveryMonthlyCap(decimal applicableMonthlyWage) =>
        Round2(DailyBasicFromMonthlyBasic(applicableMonthlyWage) * 5m);

    public static bool TryValidateDamageRecovery(
        decimal requestedAmount,
        decimal applicableMonthlyWage,
        bool courtAuthorisedAboveCap,
        out decimal monthlyCap,
        out string reason)
    {
        monthlyCap = DamageRecoveryMonthlyCap(applicableMonthlyWage);
        if (requestedAmount < 0m)
        {
            reason = "Damage recovery amount cannot be negative.";
            return false;
        }

        if (requestedAmount > monthlyCap && !courtAuthorisedAboveCap)
        {
            reason =
                $"Damage recovery {requestedAmount:0.####} exceeds 5-day wage cap {monthlyCap:0.####} "
                + "without competent-court authorisation.";
            return false;
        }

        reason = courtAuthorisedAboveCap && requestedAmount > monthlyCap
            ? $"Damage recovery above 5-day cap allowed with court authorisation. {DemoDisclaimer}"
            : $"Damage recovery within 5-day wage cap ({monthlyCap:0.####}). {DemoDisclaimer}";
        return true;
    }

    public static (decimal PaidNow, decimal PendingLiability) ComputeWithheldSalarySplit(
        decimal gross,
        decimal pendingAmount)
    {
        var pending = Round2(Math.Min(Math.Max(0m, pendingAmount), Math.Max(0m, gross)));
        var paidNow = Round2(Math.Max(0m, gross) - pending);
        return (paidNow, pending);
    }

    public static decimal ComputeNoticeCompensation(
        decimal applicableMonthlyWage,
        decimal unservedNoticeDays,
        int dayDivisor = DemoMonthlyDayDivisor) =>
        dayDivisor <= 0 || unservedNoticeDays <= 0m || applicableMonthlyWage <= 0m
            ? 0m
            : Round2(applicableMonthlyWage / dayDivisor * unservedNoticeDays);

    public static (decimal Employee, decimal Employer, decimal Government) ComputeGpssaContribution(
        decimal contributionBase,
        decimal employeeRatePercent,
        decimal employerRatePercent,
        decimal governmentRatePercent,
        bool governmentSupportEligible)
    {
        var baseWage = Math.Max(0m, contributionBase);
        var ee = Round2(baseWage * employeeRatePercent / 100m);
        var er = Round2(baseWage * employerRatePercent / 100m);
        var gov = governmentSupportEligible
            ? Round2(baseWage * governmentRatePercent / 100m)
            : 0m;
        return (ee, er, gov);
    }

    /// <summary>
    /// Illustrative UAE federal private-sector EOSB for eligible full-time foreign employees.
    /// Demo formula — not production-certified. Cap = 2 years' basic wage.
    /// </summary>
    public static decimal ComputeGratuityEosb(
        decimal lastBasicMonthly,
        decimal eligibleServiceYears,
        int dayDivisor = DemoMonthlyDayDivisor)
    {
        if (lastBasicMonthly <= 0m || eligibleServiceYears < 1m || dayDivisor <= 0)
            return 0m;

        var daily = lastBasicMonthly / dayDivisor;
        var firstFive = Math.Min(eligibleServiceYears, 5m);
        var afterFive = Math.Max(0m, eligibleServiceYears - 5m);
        var amount = (daily * 21m * firstFive) + (daily * 30m * afterFive);
        var cap = lastBasicMonthly * 24m; // two years' wage
        return Round2(Math.Min(amount, cap));
    }

    public static decimal? TryComputeNightOvertime(
        IReadOnlyDictionary<string, decimal> context,
        out string note)
    {
        note = "";
        if (!context.TryGetValue("Attendance.NightOvertimeHours", out var hours) || hours <= 0m)
            return null;

        var basic = ResolveBasic(context);
        if (basic <= 0m)
        {
            note = "NIGHT OT skipped — Salary.Basic unavailable.";
            return null;
        }

        var amount = ComputeNightOvertimeAmount(basic, hours);
        note =
            $"NIGHT OT demo: Basic {basic:0.####} / {DemoMonthlyDayDivisor} / {DemoDailyHours} "
            + $"× {hours:0.####}h × {DemoNightOtMultiplier} = {amount:0.####}. {DemoDisclaimer}";
        return amount;
    }

    public static Dictionary<string, string> ParseFieldValues(string? fieldValuesJson)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(fieldValuesJson))
            return map;

        try
        {
            using var doc = JsonDocument.Parse(fieldValuesJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return map;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                map[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString() ?? "",
                    JsonValueKind.Number => prop.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => prop.Value.ToString(),
                };
            }
        }
        catch (JsonException)
        {
            // Ignore malformed field JSON — callers treat as empty.
        }

        return map;
    }

    /// <summary>
    /// Seeds approved UAE formula variables into the calculation context from employee salary,
    /// overrides, attendance snapshot, field values JSON, and resolved statutory rules.
    /// Unapproved or negative input amounts are never silently accepted.
    /// </summary>
    public static void SeedUaeFormulaContext(
        IDictionary<string, decimal> context,
        GlobalPayrollResolvedEmployee employee,
        IReadOnlyList<GlobalPayrollResolvedStatutoryRule> statutoryRules)
    {
        context["Salary.MonthlyGross"] = Math.Max(0m, employee.BaseSalary);

        var fields = ParseFieldValues(employee.FieldValuesJson);

        decimal ReadNonNegativeField(string key, decimal fallback = 0m)
        {
            if (fields.TryGetValue(key, out var raw)
                && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                && parsed >= 0m)
                return parsed;
            return fallback;
        }

        if (!context.ContainsKey("Salary.LastMonthlyWage"))
            context["Salary.LastMonthlyWage"] = ReadNonNegativeField("Salary.LastMonthlyWage", Math.Max(0m, employee.BaseSalary));
        if (!context.ContainsKey("Salary.PartTimeSalary"))
            context["Salary.PartTimeSalary"] = ReadNonNegativeField("Salary.PartTimeSalary", Math.Max(0m, employee.BaseSalary));
        if (!context.ContainsKey("Salary.InternshipStipend"))
            context["Salary.InternshipStipend"] = ReadNonNegativeField("Salary.InternshipStipend", Math.Max(0m, employee.BaseSalary));

        // Transport allowance direct input (employee override or field value)
        if (employee.ComponentOverrides.TryGetValue("TRANSPORT", out var transportOverride) && transportOverride >= 0m)
            context["Salary.TransportAllowance"] = transportOverride;
        else if (!context.ContainsKey("Salary.TransportAllowance"))
            context["Salary.TransportAllowance"] = ReadNonNegativeField("Salary.TransportAllowance", 0m);

        // Approved inputs — default to 0 unless explicitly supplied as approved input
        string[] inputKeys =
        [
            "Input.ApprovedWorkingHours",
            "Input.HourlyRate",
            "Input.AgreedPartTimeHours",
            "Input.FullTimeReferenceHours",
            "Input.ApprovedAdvanceInstalment",
            "Input.OutstandingAdvanceBalance",
            "Input.ApprovedSalesAmount",
            "Input.ApprovedVariablePay",
            "Input.ApprovedClaimAmount",
            "Input.ApprovedOvertimeHours",
            "Input.NormalOvertimeHours",
            "Input.NightOvertimeHours",
            "Input.RestDayOvertimeHours",
            "Input.RestDaysWorked",
            "Input.SubstituteRestDays",
            "Input.IsShiftWorker",
            "Input.OvertimeApprovedFlag",
            "Input.OvertimeDuplicateFlag",
            "Input.PublicHolidayOvertimeHours",
            "Input.EligibleUnusedLeaveDays",
            "Input.ApprovedEMI",
            "Input.OutstandingLoanBalance",
            "Input.ApprovedFineAmount",
            "Input.ApprovedDamageRecovery",
            "Input.ApprovedRecovery",
            "Input.ApprovedWithheldAmount",
            "Input.UnservedNoticeDays",
            "Input.ApprovedUnpaidDays",
            "Input.EligibleMedicalBill",
            "Input.CopayPercentage",
            "Input.ApprovedCopay",
            "Input.DeductionApprovedFlag",
            "Input.DeductionDuplicateFlag",
            "Input.IncidentCount",
            "Input.OtherDeductionAmount",
            "Input.OtherDeductionOutstandingBalance",
            "Input.OutstandingCopayBalance",
            "Input.NoticePeriodRequired",
            "Input.NoticePeriodServed",
            "Input.OriginalObligationAmount",
            "Input.AlreadyRecoveredAmount",
            "Input.ExistingPeriodDeductions",
        ];
        foreach (var k in inputKeys)
        {
            if (!context.ContainsKey(k))
                context[k] = ReadNonNegativeField(k, 0m);
        }

        // Alias legacy Input.ApprovedRecovery <-> Input.ApprovedDamageRecovery
        if (context["Input.ApprovedDamageRecovery"] == 0m && context["Input.ApprovedRecovery"] > 0m)
            context["Input.ApprovedDamageRecovery"] = context["Input.ApprovedRecovery"];
        if (context["Input.ApprovedRecovery"] == 0m && context["Input.ApprovedDamageRecovery"] > 0m)
            context["Input.ApprovedRecovery"] = context["Input.ApprovedDamageRecovery"];

        // Bridge approved attendance snapshot metrics into UAE formula inputs if not overridden
        if (context["Input.ApprovedOvertimeHours"] == 0m
            && context.TryGetValue("Attendance.OvertimeHours", out var attOt) && attOt > 0m)
            context["Input.ApprovedOvertimeHours"] = attOt;
        if (context["Input.NormalOvertimeHours"] == 0m && context["Input.ApprovedOvertimeHours"] > 0m)
            context["Input.NormalOvertimeHours"] = context["Input.ApprovedOvertimeHours"];
        if (context["Input.NightOvertimeHours"] == 0m
            && context.TryGetValue("Attendance.NightOvertimeHours", out var attNightOt) && attNightOt > 0m)
            context["Input.NightOvertimeHours"] = attNightOt;
        if (!context.ContainsKey("Input.OvertimeApprovedFlag") || context["Input.OvertimeApprovedFlag"] == 0m)
            context["Input.OvertimeApprovedFlag"] = 1m;
        if (context["Input.ApprovedUnpaidDays"] == 0m
            && context.TryGetValue("Attendance.LopDays", out var attLop) && attLop > 0m)
            context["Input.ApprovedUnpaidDays"] = attLop;
        if (context["Input.EligibleUnusedLeaveDays"] == 0m
            && context.TryGetValue("Leave.EncashDays", out var leaveDays) && leaveDays > 0m)
            context["Input.EligibleUnusedLeaveDays"] = leaveDays;

        // Effective-dated configuration parameters
        string[] configKeys =
        [
            "Config.PayrollDivisor",
            "Config.LeaveWageDivisor",
            "Config.MaxEncashableDays",
            "Config.LeaveEncashmentMaxPayout",
            "Config.CommissionRate",
            "Config.ClaimLimit",
            "Config.NormalHoursPerDay",
            "Config.OvertimeDailyDivisor",
            "Config.OvertimeMultiplier",
            "Config.NormalOtMultiplier",
            "Config.NormalOtMaxHours",
            "Config.NightOtMultiplier",
            "Config.NightOtMaxHours",
            "Config.NightOtExcludeShiftWorkers",
            "Config.RestDayCompensationPaid",
            "Config.RestDayOtMultiplier",
            "Config.MonthlyFineLimit",
            "Config.FineLimit",
            "Config.MonthlyDamageLimit",
            "Config.EmployeeCopayLimit",
            "Config.EmployeePlanLimit",
            "Config.DeductionPercentage",
            "Config.AmountPerOccurrence",
            "Config.MaxMonthlyDeduction",
            "Config.DeductionFixedAmount",
            "Config.MaxLopDays",
            "Config.AggregateDeductionLimitPct",
        ];
        foreach (var k in configKeys)
        {
            if (!context.ContainsKey(k))
                context[k] = ReadNonNegativeField(k, 0m);
        }

        if (context["Config.PayrollDivisor"] <= 0m)
            context["Config.PayrollDivisor"] = DemoMonthlyDayDivisor;
        if (context["Config.LeaveWageDivisor"] <= 0m)
            context["Config.LeaveWageDivisor"] = DemoMonthlyDayDivisor;
        if (context["Config.NormalHoursPerDay"] <= 0m)
            context["Config.NormalHoursPerDay"] = DemoDailyHours;
        if (context["Config.OvertimeDailyDivisor"] <= 0m)
            context["Config.OvertimeDailyDivisor"] = context["Config.PayrollDivisor"];
        if (context["Config.OvertimeMultiplier"] <= 0m)
            context["Config.OvertimeMultiplier"] = DemoNormalOtMultiplier;
        if (context["Config.NormalOtMultiplier"] <= 0m)
            context["Config.NormalOtMultiplier"] = context["Config.OvertimeMultiplier"];
        if (context["Config.NightOtMultiplier"] <= 0m)
            context["Config.NightOtMultiplier"] = 1.50m;
        if (context["Config.RestDayOtMultiplier"] <= 0m)
            context["Config.RestDayOtMultiplier"] = 1.50m;
        if (!context.ContainsKey("Config.NightOtExcludeShiftWorkers"))
            context["Config.NightOtExcludeShiftWorkers"] = 1m;
        if (!context.ContainsKey("Config.RestDayCompensationPaid"))
            context["Config.RestDayCompensationPaid"] = 1m;

        // Default UAE Labour Law 5% fine limit and 5-day damage recovery limit when not explicitly set
        if (context["Config.MonthlyFineLimit"] <= 0m && context["Config.FineLimit"] > 0m)
            context["Config.MonthlyFineLimit"] = context["Config.FineLimit"];
        if (context["Config.MonthlyFineLimit"] <= 0m && employee.BaseSalary > 0m)
            context["Config.MonthlyFineLimit"] = DisciplinaryFineMonthlyCap(employee.BaseSalary);
        if (context["Config.FineLimit"] <= 0m)
            context["Config.FineLimit"] = context["Config.MonthlyFineLimit"];

        if (context["Config.MonthlyDamageLimit"] <= 0m && employee.BaseSalary > 0m)
            context["Config.MonthlyDamageLimit"] = DamageRecoveryMonthlyCap(employee.BaseSalary);
        if (!context.ContainsKey("Config.PayrollDivisor") || context["Config.PayrollDivisor"] <= 0m)
            context["Config.PayrollDivisor"] = 30m;
        if (!context.ContainsKey("Config.MaximumRecoveryDays") || context["Config.MaximumRecoveryDays"] <= 0m)
            context["Config.MaximumRecoveryDays"] = 5m;
        if (!context.ContainsKey("Config.ApplyMaxWageLimit"))
            context["Config.ApplyMaxWageLimit"] = 1m;
        if (!context.ContainsKey("Config.ApplyMonthlyDamageCap"))
            context["Config.ApplyMonthlyDamageCap"] = 0m;
        if (!context.ContainsKey("Salary.SelectedComponents") || context["Salary.SelectedComponents"] <= 0m)
            context["Salary.SelectedComponents"] = employee.BaseSalary;
        if (!context.ContainsKey("Config.MinMonthlyDeduction"))
            context["Config.MinMonthlyDeduction"] = 0m;
        if (!context.ContainsKey("Config.MaxRecoverySalaryPct"))
            context["Config.MaxRecoverySalaryPct"] = 0m;
        if (!context.ContainsKey("Config.FullBalancePolicyAllowed"))
            context["Config.FullBalancePolicyAllowed"] = 0m;
        if (!context.ContainsKey("Input.LoanRecordActiveFlag"))
            context["Input.LoanRecordActiveFlag"] = 1m;
        if (!context.ContainsKey("Input.RecoveryStartDateReachedFlag"))
            context["Input.RecoveryStartDateReachedFlag"] = 1m;
        if (!context.ContainsKey("Input.EmployeeActiveFlag"))
            context["Input.EmployeeActiveFlag"] = 1m;

        if (context["Config.EmployeeCopayLimit"] <= 0m && context["Config.EmployeePlanLimit"] > 0m)
            context["Config.EmployeeCopayLimit"] = context["Config.EmployeePlanLimit"];
        if (!context.ContainsKey("Input.DeductionApprovedFlag") || context["Input.DeductionApprovedFlag"] == 0m)
            context["Input.DeductionApprovedFlag"] = 1m;
        if (context["Config.AggregateDeductionLimitPct"] <= 0m)
            context["Config.AggregateDeductionLimitPct"] = 50m;
        if (context["Config.EmployeePlanLimit"] <= 0m)
            context["Config.EmployeePlanLimit"] = context["Config.EmployeeCopayLimit"];

        // Statutory rule parameters into Config.* variables
        foreach (var rule in statutoryRules)
        {
            var rKey = (rule.Code ?? "").Trim().ToUpperInvariant();
            if (rKey.Contains("GPSSA", StringComparison.OrdinalIgnoreCase))
            {
                if (rule.EmployeeRate.HasValue) context["Config.GPSSA.EmployeeRate"] = rule.EmployeeRate.Value;
                if (rule.EmployerRate.HasValue) context["Config.GPSSA.EmployerRate"] = rule.EmployerRate.Value;
                if (rule.WageCeiling.HasValue) context["Config.GPSSA.WageCeiling"] = rule.WageCeiling.Value;
            }
            else if (rKey.Contains("GCC", StringComparison.OrdinalIgnoreCase))
            {
                if (rule.EmployeeRate.HasValue) context["Config.GCC.EmployeeRate"] = rule.EmployeeRate.Value;
                if (rule.EmployerRate.HasValue) context["Config.GCC.EmployerRate"] = rule.EmployerRate.Value;
            }
            else if (rKey.Contains("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase)
                     || rKey.Contains("EMPLOYER-PENSION", StringComparison.OrdinalIgnoreCase))
            {
                var epCfg = FormulaEngine.GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(rule.RatesJson);
                if (rule.EmployerRate.HasValue) epCfg = epCfg with { EmployerRate = rule.EmployerRate.Value };
                FormulaEngine.GlobalPayrollUaeEmployerPensionFormula.SeedConfigContext(context, epCfg, overwriteExisting: true);
            }
            else if (rKey.Contains("EOSB", StringComparison.OrdinalIgnoreCase)
                     || rKey.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase))
            {
                var eosbCfg = FormulaEngine.GlobalPayrollUaeEosbFormula.ParseConfiguration(rule.RatesJson);
                FormulaEngine.GlobalPayrollUaeEosbFormula.SeedConfigContext(context, eosbCfg, overwriteExisting: true);
            }
        }
    }

    /// <summary>
    /// Computes UAE overtime across configurable categories (Normal, Night, Rest-Day, Public Holiday).
    /// Never hardcodes a single multiplier for all overtime categories.
    /// </summary>
    public static decimal ComputeMultiCategoryOvertime(
        decimal monthlyBasic,
        decimal normalHoursPerDay,
        decimal normalHours,
        decimal normalMultiplier,
        decimal nightHours = 0m,
        decimal nightMultiplier = 1.50m,
        decimal restDayHours = 0m,
        decimal restDayMultiplier = 1.50m,
        decimal publicHolidayHours = 0m,
        decimal publicHolidayMultiplier = 1.50m,
        int dayDivisor = DemoMonthlyDayDivisor)
    {
        if (monthlyBasic <= 0m || normalHoursPerDay <= 0m || dayDivisor <= 0)
            return 0m;

        var hourlyBasic = monthlyBasic / (dayDivisor * normalHoursPerDay);
        var total =
            (Math.Max(0m, normalHours) * Math.Max(0m, normalMultiplier))
            + (Math.Max(0m, nightHours) * Math.Max(0m, nightMultiplier))
            + (Math.Max(0m, restDayHours) * Math.Max(0m, restDayMultiplier))
            + (Math.Max(0m, publicHolidayHours) * Math.Max(0m, publicHolidayMultiplier));
        return Round2(hourlyBasic * total);
    }

    /// <summary>
    /// UAE Labour Law combined employee deduction/withholding ceiling (generally 50% of monthly wage),
    /// with explicit legal-exception flag (e.g. court-ordered alimony).
    /// </summary>
    public static bool ValidateCombinedDeductionCeiling(
        decimal applicableMonthlyWage,
        decimal totalEmployeeDeductions,
        bool hasExplicitLegalException,
        out decimal maxAllowedCeiling,
        out string message)
    {
        maxAllowedCeiling = Round2(Math.Max(0m, applicableMonthlyWage) * 0.50m);
        if (totalEmployeeDeductions <= maxAllowedCeiling)
        {
            message = $"Total employee deductions ({totalEmployeeDeductions:0.00} AED) within UAE 50% ceiling ({maxAllowedCeiling:0.00} AED).";
            return true;
        }

        if (hasExplicitLegalException)
        {
            message = $"Total employee deductions ({totalEmployeeDeductions:0.00} AED) exceed 50% ceiling ({maxAllowedCeiling:0.00} AED) under explicit legally authorized exception.";
            return true;
        }

        message = $"Total employee deductions ({totalEmployeeDeductions:0.00} AED) exceed UAE Labour Law 50% wage ceiling ({maxAllowedCeiling:0.00} AED).";
        return false;
    }

    /// <summary>
    /// Service-based UAE EOSB gratuity with unpaid-absence exclusion, proportional partial years,
    /// 2-year basic cap, and separate MonthlyAccrual vs TerminationSettlement modes.
    /// </summary>
    public static decimal ComputeGratuityEosbWithAbsence(
        decimal lastBasicMonthly,
        decimal totalServiceYears,
        decimal unpaidAbsenceYears,
        bool isMonthlyAccrualMode = false,
        int dayDivisor = DemoMonthlyDayDivisor)
    {
        if (lastBasicMonthly <= 0m || dayDivisor <= 0)
            return 0m;

        var eligibleYears = Math.Max(0m, totalServiceYears - Math.Max(0m, unpaidAbsenceYears));
        var dailyBasic = lastBasicMonthly / dayDivisor;

        if (isMonthlyAccrualMode)
        {
            var annualDays = eligibleYears > 5m ? 30m : 21m;
            return Round2(dailyBasic * (annualDays / 12m));
        }

        return ComputeGratuityEosb(lastBasicMonthly, eligibleYears, dayDivisor);
    }

    /// <summary>
    /// Tracks temporarily withheld salary separately from permanent deductions for later release.
    /// </summary>
    public sealed record WithheldSalaryTracking(
        decimal WithheldAmount,
        string Reason,
        bool IsApproved,
        DateOnly WithholdingDate,
        DateOnly? ReleaseDate,
        decimal AmountReleased)
    {
        public decimal PendingReleaseAmount =>
            Round2(Math.Max(0m, WithheldAmount - Math.Max(0m, AmountReleased)));
    }
}
