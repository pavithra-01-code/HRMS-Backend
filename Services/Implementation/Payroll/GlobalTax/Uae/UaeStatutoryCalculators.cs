#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Uae;

/// <summary>UAE statutory calculators — rates from config/params only; no invented law.</summary>
public static class UaeNoPersonalIncomeTaxCalculator
{
    public static UaeStatutoryResult Calculate() =>
        new(
            UaeProgramCodes.NoPit,
            "LegalNoPersonalIncomeTax",
            Eligible: true,
            0, 0, 0, 0, 0, null,
            [
                "AE_NO_PIT: UAE does not levy personal income tax on individuals under the general framework.",
                $"Source: {UaeOfficialConfig.TaxationUrl}",
                "Do not create PIT slabs, TDS, or payslip PIT deductions. Corporate tax/VAT are separate."
            ],
            [],
            [],
            IsBlocked: false,
            UaeOfficialConfig.TaxationUrl);
}

public static class GpSsaPensionCalculator
{
    public static UaeStatutoryResult CalculateLaw57(
        decimal rawContributionSalary,
        string employerSector,
        string authorityCode,
        string nationalityCode,
        DateOnly? firstInsuredDate,
        string pensionCohort,
        bool isRegistered,
        UaeGpssaLaw57Params p,
        bool isPreview)
    {
        var trace = new List<string>();
        var warnings = new List<string> { "RequiresLegalReview — UAT/sandbox until GPSSA specialist approval." };
        var errors = new List<string>();

        trace.Add($"Program={UaeProgramCodes.GpssaPension}; Law57; source={UaeOfficialConfig.GpssaContributionNewsUrl}");
        if (!isPreview) warnings.Add("Non-preview path not connected to live payroll.");

        if (!string.Equals(nationalityCode, "AE", StringComparison.OrdinalIgnoreCase))
            errors.Add("Law 57 GPSSA path requires UAE nationality (AE). Other nationalities use GCC or EOS programs.");
        if (!string.Equals(authorityCode, UaeAuthorityCodes.Gpssa, StringComparison.OrdinalIgnoreCase))
            errors.Add($"Authority '{authorityCode}' is not GPSSA — do not apply GPSSA Law 57 rates (Abu Dhabi/Sharjah/DIFC/ADGM are separate).");
        if (pensionCohort == UaePensionCohorts.Unknown || firstInsuredDate is null)
            errors.Add("Pension cohort/first insured date unknown — block automatic Law 57 calculation.");
        else if (firstInsuredDate < p.NewLawFirstInsuredFrom)
            errors.Add($"First insured {firstInsuredDate:yyyy-MM-dd} is before {p.NewLawFirstInsuredFrom:yyyy-MM-dd} — use Legacy Law 7 cohort, not Law 57.");
        if (pensionCohort != UaePensionCohorts.Law57 && pensionCohort != UaePensionCohorts.Unknown)
            errors.Add($"Cohort '{pensionCohort}' is not Law57.");
        if (!isRegistered)
            errors.Add("GPSSA registration required before Law 57 contribution calculation.");

        if (errors.Count > 0)
            return Blocked(UaeProgramCodes.GpssaPension, "Blocked_Law57", rawContributionSalary, trace, warnings, errors, UaeOfficialConfig.GpssaLaw57Url);

        var salary = ClampContributionSalary(rawContributionSalary, employerSector, p, trace, errors);
        if (errors.Count > 0)
            return Blocked(UaeProgramCodes.GpssaPension, "Blocked_Law57", salary, trace, warnings, errors, UaeOfficialConfig.GpssaLaw57Url);

        var ee = Round(salary * p.EmployeeRatePercent / 100m);
        var erGross = Round(salary * p.EmployerRatePercent / 100m);
        decimal gov = 0;
        if (string.Equals(employerSector, "Private", StringComparison.OrdinalIgnoreCase)
            && salary < p.GovernmentSupportSalaryCeiling)
        {
            gov = Round(salary * p.GovernmentSupportRatePercent / 100m);
            trace.Add($"Private sector contribution salary {salary:0.00} < {p.GovernmentSupportSalaryCeiling:0} — government support {p.GovernmentSupportRatePercent:0.####}% = {gov:0.00} (not deducted from employee).");
        }
        else
            trace.Add("Government support not applicable (sector or salary ceiling).");

        var erNet = Round(erGross - gov);
        trace.Add($"EE {p.EmployeeRatePercent:0.####}%={ee:0.00}; ER gross {p.EmployerRatePercent:0.####}%={erGross:0.00}; ER net={erNet:0.00}");

        return new UaeStatutoryResult(
            UaeProgramCodes.GpssaPension, "Gpssa_Law57", true, salary, ee, erGross, gov, erNet, null,
            trace, warnings, errors, false, UaeOfficialConfig.GpssaLaw57Url);
    }

    public static UaeStatutoryResult CalculateLegacy(
        decimal rawContributionSalary,
        string employerSector,
        string authorityCode,
        string nationalityCode,
        DateOnly? firstInsuredDate,
        string pensionCohort,
        bool isRegistered,
        UaeLegacyLaw7Params p,
        bool isPreview)
    {
        var trace = new List<string>();
        var warnings = new List<string> { "RequiresLegalReview — legacy Law 7/1999 cohort." };
        var errors = new List<string>();
        trace.Add($"Program={UaeProgramCodes.LegacyPension}; source={UaeOfficialConfig.GpssaContributionNewsUrl}");

        if (!string.Equals(nationalityCode, "AE", StringComparison.OrdinalIgnoreCase))
            errors.Add("Legacy GPSSA path requires UAE nationality.");
        if (!string.Equals(authorityCode, UaeAuthorityCodes.Gpssa, StringComparison.OrdinalIgnoreCase))
            errors.Add($"Authority '{authorityCode}' is not GPSSA — no GPSSA legacy fallback.");
        if (pensionCohort == UaePensionCohorts.Unknown || firstInsuredDate is null)
            errors.Add("Legacy cohort requires known first insured date / authorized classification.");
        else if (firstInsuredDate > p.LegacyFirstInsuredOnOrBefore)
            errors.Add($"First insured {firstInsuredDate:yyyy-MM-dd} is after legacy cutoff {p.LegacyFirstInsuredOnOrBefore:yyyy-MM-dd} — use Law 57.");
        if (pensionCohort != UaePensionCohorts.Legacy1999 && pensionCohort != UaePensionCohorts.Unknown)
            errors.Add($"Cohort '{pensionCohort}' is not Legacy1999.");
        if (!isRegistered)
            errors.Add("GPSSA registration required for legacy contributions.");

        if (errors.Count > 0)
            return Blocked(UaeProgramCodes.LegacyPension, "Blocked_Legacy", rawContributionSalary, trace, warnings, errors, UaeOfficialConfig.GpssaContributionNewsUrl);

        // Legacy caps not fully restated here — apply salary as provided with warning.
        warnings.Add("Legacy contribution salary caps/basis require GPSSA confirmation for the employee record.");
        var salary = Round(Math.Max(0, rawContributionSalary));
        var ee = Round(salary * p.EmployeeRatePercent / 100m);
        var erGross = Round(salary * p.EmployerRatePercent / 100m);
        decimal gov = 0;
        if (string.Equals(employerSector, "Private", StringComparison.OrdinalIgnoreCase)
            && salary < p.GovernmentSupportSalaryCeiling)
            gov = Round(salary * p.GovernmentSupportRatePercent / 100m);
        var erNet = Round(erGross - gov);
        trace.Add($"Legacy EE {p.EmployeeRatePercent:0.####}%={ee:0.00}; ER {p.EmployerRatePercent:0.####}%={erGross:0.00}; gov={gov:0.00}; ER net={erNet:0.00}");

        return new UaeStatutoryResult(
            UaeProgramCodes.LegacyPension, "Gpssa_Legacy_Law7", true, salary, ee, erGross, gov, erNet, null,
            trace, warnings, errors, false, UaeOfficialConfig.GpssaContributionNewsUrl);
    }

    static decimal ClampContributionSalary(
        decimal raw,
        string sector,
        UaeGpssaLaw57Params p,
        List<string> trace,
        List<string> errors)
    {
        if (raw <= 0)
        {
            errors.Add("Contribution salary must be > 0 (basic + COLA + social + housing components as applicable — not CTC).");
            return 0;
        }

        var salary = Round(raw);
        if (string.Equals(sector, "Private", StringComparison.OrdinalIgnoreCase))
        {
            if (salary < p.PrivateMinContributionSalary)
            {
                trace.Add($"Private min contribution salary {p.PrivateMinContributionSalary:0} applied (was {salary:0.00}).");
                salary = p.PrivateMinContributionSalary;
            }
            if (salary > p.PrivateMaxContributionSalary)
            {
                trace.Add($"Private max contribution salary {p.PrivateMaxContributionSalary:0} applied (was {salary:0.00}).");
                salary = p.PrivateMaxContributionSalary;
            }
        }
        else if (string.Equals(sector, "Government", StringComparison.OrdinalIgnoreCase))
        {
            if (salary > p.GovernmentMaxContributionSalary)
            {
                trace.Add($"Government max contribution salary {p.GovernmentMaxContributionSalary:0} applied.");
                salary = p.GovernmentMaxContributionSalary;
            }
        }
        else
            errors.Add($"Unsupported employer sector '{sector}'.");

        return salary;
    }

    static UaeStatutoryResult Blocked(
        string program, string method, decimal baseAmt,
        List<string> trace, List<string> warnings, List<string> errors, string? url)
    {
        trace.Add("Blocked: " + string.Join(" | ", errors));
        return new UaeStatutoryResult(program, method, false, baseAmt, 0, 0, 0, 0, null, trace, warnings, errors, true, url);
    }

    static decimal Round(decimal v) => decimal.Round(v, 2, MidpointRounding.AwayFromZero);
}

public static class UaeGccSocialInsuranceCalculator
{
    public static UaeStatutoryResult Calculate(
        decimal contributionSalary,
        string homeCountryCode,
        string authorityCode,
        bool isGccRegistered,
        decimal uaeEmployerShareCapPercent,
        IReadOnlyList<UaeGccHomeCountryRates> ratesTable,
        bool isPreview)
    {
        var trace = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();
        trace.Add($"Program={UaeProgramCodes.GccSocialInsurance}; source={UaeOfficialConfig.GpssaGccOverviewUrl}");

        if (authorityCode is not (UaeAuthorityCodes.Gpssa or UaeAuthorityCodes.HomeGcc))
            errors.Add($"Authority '{authorityCode}' not valid for GCC protection extension.");
        if (!isGccRegistered)
            errors.Add("GCC protection-extension registration missing — reject automatic calculation.");
        if (contributionSalary <= 0)
            errors.Add("Contribution salary required.");

        var home = ratesTable.FirstOrDefault(r => r.HomeCountryCode.Equals(homeCountryCode, StringComparison.OrdinalIgnoreCase));
        if (home is null)
            errors.Add($"No configured GCC rates for home country '{homeCountryCode}'. Do not invent a universal GCC %.");

        if (errors.Count > 0)
        {
            trace.Add("Blocked: " + string.Join(" | ", errors));
            return new UaeStatutoryResult(UaeProgramCodes.GccSocialInsurance, "Blocked_Gcc", false, contributionSalary, 0, 0, 0, 0, null, trace, warnings, errors, true, UaeOfficialConfig.GpssaGccOverviewUrl);
        }

        if (home!.RequiresLegalReview)
            warnings.Add($"{home.HomeCountryCode}: RequiresLegalReview — confirm current home-country authority table before production.");

        var erRate = Math.Min(home.EmployerRatePercent, uaeEmployerShareCapPercent);
        if (home.EmployerRatePercent > uaeEmployerShareCapPercent)
        {
            warnings.Add($"Home employer rate {home.EmployerRatePercent:0.####}% capped to UAE employer share {uaeEmployerShareCapPercent:0.####}% per protection-extension rules; difference handling requires home-authority confirmation.");
            trace.Add($"Employer rate capped {home.EmployerRatePercent:0.####}% → {erRate:0.####}%");
        }

        var salary = decimal.Round(contributionSalary, 2, MidpointRounding.AwayFromZero);
        var ee = decimal.Round(salary * home.EmployeeRatePercent / 100m, 2, MidpointRounding.AwayFromZero);
        var er = decimal.Round(salary * erRate / 100m, 2, MidpointRounding.AwayFromZero);
        trace.Add($"{home.AuthorityName}: EE {home.EmployeeRatePercent:0.####}%={ee:0.00}; ER {erRate:0.####}%={er:0.00}; basis={home.SalaryBasisNote}");

        return new UaeStatutoryResult(
            UaeProgramCodes.GccSocialInsurance, $"Gcc_{home.HomeCountryCode}", true, salary, ee, er, 0, er, null,
            trace, warnings, errors, false, home.SourceUrl);
    }
}

public static class UaeEndOfServiceGratuityCalculator
{
    public static UaeStatutoryResult Calculate(
        decimal lastBasicMonthlyWage,
        DateOnly serviceStart,
        DateOnly serviceEnd,
        int unpaidAbsenceDays,
        decimal previousSettlementAmount,
        string nationalityCode,
        string endOfServiceRegime,
        string jurisdictionCode,
        decimal workingHoursFraction,
        UaeEosgParams p)
    {
        var trace = new List<string>();
        var warnings = new List<string>
        {
            "RequiresLegalReview — day-count convention and part-time proportional rules.",
            $"Source: Decree-Law 33/2021 Art.51 — {UaeOfficialConfig.DecreeLaw33Url}"
        };
        var errors = new List<string>();

        if (jurisdictionCode is "AE-DIFC" or "AE-ADGM")
            errors.Add($"Jurisdiction '{jurisdictionCode}' uses separate EOS rules (DEWS/ADGM) — inactive here.");
        if (string.Equals(nationalityCode, "AE", StringComparison.OrdinalIgnoreCase)
            && endOfServiceRegime is not ( "TraditionalGratuity" or "Awaiting"))
            warnings.Add("UAE nationals generally follow pension/social security EOS — not automatic expatriate gratuity.");
        if (endOfServiceRegime == "AlternativeSavings")
            errors.Add("Employee on alternative savings scheme — traditional gratuity accrual stopped for post-enrollment service (pre-enrollment preserved separately).");
        if (endOfServiceRegime == "PensionCovered")
            errors.Add("EOS regime PensionCovered — do not calculate expatriate gratuity.");
        if (lastBasicMonthlyWage <= 0)
            errors.Add("Last basic wage required (not gross/CTC).");
        if (serviceEnd < serviceStart)
            errors.Add("Service end before start.");
        if (workingHoursFraction <= 0 || workingHoursFraction > 1)
            errors.Add("WorkingHoursFraction must be in (0,1] for full/part-time.");

        if (errors.Count > 0)
        {
            trace.Add("Blocked: " + string.Join(" | ", errors));
            return new UaeStatutoryResult(UaeProgramCodes.EosGratuity, "Blocked_Eosg", false, lastBasicMonthlyWage, 0, 0, 0, 0, 0, trace, warnings, errors, true, UaeOfficialConfig.DecreeLaw33Url);
        }

        var calendarDays = serviceEnd.DayNumber - serviceStart.DayNumber + 1;
        var eligibleDays = Math.Max(0, calendarDays - Math.Max(0, unpaidAbsenceDays));
        trace.Add($"Service calendar days={calendarDays}; unpaid absence excluded={unpaidAbsenceDays}; eligible days={eligibleDays}");

        if (eligibleDays < p.MinContinuousServiceDays)
        {
            trace.Add($"Eligible service < {p.MinContinuousServiceDays} days — no gratuity under general Art.51 rule.");
            return new UaeStatutoryResult(UaeProgramCodes.EosGratuity, "Eosg_UnderOneYear", true, lastBasicMonthlyWage, 0, 0, 0, 0, 0, trace, warnings, errors, false, UaeOfficialConfig.DecreeLaw33Url);
        }

        var years = (decimal)eligibleDays / 365m;
        var firstYears = Math.Min(years, p.FirstBandYears);
        var laterYears = Math.Max(0, years - p.FirstBandYears);
        var daily = lastBasicMonthlyWage / p.DaysPerMonthConvention;
        var first = firstYears * p.FirstBandDaysPerYear * daily;
        var later = laterYears * p.SubsequentDaysPerYear * daily;
        var raw = (first + later) * workingHoursFraction;
        var cap = lastBasicMonthlyWage * 12m * p.CapYearsOfWage; // two years' wage
        var afterPrev = Math.Max(0, raw - Math.Max(0, previousSettlementAmount));
        var payable = decimal.Round(Math.Min(afterPrev, cap), 2, MidpointRounding.AwayFromZero);

        trace.Add($"Years≈{years:0.####}; first {firstYears:0.####}×{p.FirstBandDaysPerYear}d + later {laterYears:0.####}×{p.SubsequentDaysPerYear}d; daily={daily:0.####}; hoursFraction={workingHoursFraction:0.####}");
        trace.Add($"Raw={raw:0.00}; previous settlement={previousSettlementAmount:0.00}; cap={cap:0.00}; payable={payable:0.00}");

        return new UaeStatutoryResult(
            UaeProgramCodes.EosGratuity, "Eosg_Art51", true, lastBasicMonthlyWage, 0, 0, 0, 0, payable,
            trace, warnings, errors, false, UaeOfficialConfig.DecreeLaw33Url);
    }
}

public static class UaeEndOfServiceSavingsCalculator
{
    public static UaeStatutoryResult Calculate(
        decimal monthlyBasicSalary,
        decimal totalSalaryForVoluntaryCap,
        DateOnly employmentStart,
        DateOnly asOfDate,
        bool employerEnrolled,
        bool employeeSelected,
        decimal voluntaryEmployeePercent,
        decimal workingHoursFraction,
        UaeSavingsParams p)
    {
        var trace = new List<string>();
        var warnings = new List<string>
        {
            "RequiresLegalReview — Cabinet Resolution 96/2023 English translation disclaimer.",
            $"Source: {UaeOfficialConfig.Cabinet96Url}"
        };
        var errors = new List<string>();

        if (!employerEnrolled)
            errors.Add("Employer must voluntarily enroll and contract a licensed fund before savings subscriptions.");
        if (!employeeSelected)
            errors.Add("Employee category not selected for alternative savings scheme.");
        if (monthlyBasicSalary <= 0)
            errors.Add("Monthly basic salary required.");
        if (workingHoursFraction <= 0 || workingHoursFraction > 1)
            errors.Add("WorkingHoursFraction must be in (0,1].");
        if (voluntaryEmployeePercent < 0 || voluntaryEmployeePercent > p.VoluntaryMaxPercentOfTotalSalary)
            errors.Add($"Voluntary employee subscription cannot exceed {p.VoluntaryMaxPercentOfTotalSalary:0.####}% of total salary.");

        if (errors.Count > 0)
        {
            trace.Add("Blocked: " + string.Join(" | ", errors));
            return new UaeStatutoryResult(UaeProgramCodes.EosSavings, "Blocked_Savings", false, monthlyBasicSalary, 0, 0, 0, 0, null, trace, warnings, errors, true, UaeOfficialConfig.Cabinet96Url);
        }

        var serviceYears = (asOfDate.DayNumber - employmentStart.DayNumber + 1) / 365m;
        // Boundary: "less than five" vs "more than five" — at exactly 5 years use under-five until specialist confirms.
        var rate = serviceYears < 5m ? p.RateUnderFiveYearsPercent : p.RateOverFiveYearsPercent;
        if (serviceYears == 5m)
            warnings.Add("Exactly five years of service — confirm 5.83% vs 8.33% boundary with legal review (config uses under-five until >5).");

        var employerSub = decimal.Round(monthlyBasicSalary * rate / 100m * workingHoursFraction, 2, MidpointRounding.AwayFromZero);
        var voluntary = decimal.Round(totalSalaryForVoluntaryCap * voluntaryEmployeePercent / 100m, 2, MidpointRounding.AwayFromZero);

        trace.Add($"Service years from employment date≈{serviceYears:0.####} (not enrollment date); rate={rate:0.####}%; employer basic subscription={employerSub:0.00} (employer-funded — not deducted from net salary).");
        trace.Add($"Voluntary EE {voluntaryEmployeePercent:0.####}% of total salary → {voluntary:0.00}; transfer deadline day={p.TransferDeadlineDayOfMonth} of month.");
        warnings.Add("Preserve pre-enrollment traditional gratuity separately; do not double-count.");

        return new UaeStatutoryResult(
            UaeProgramCodes.EosSavings, "Savings_Cabinet96", true, monthlyBasicSalary, voluntary, employerSub, 0, employerSub, null,
            trace, warnings, errors, false, UaeOfficialConfig.Cabinet96Url);
    }
}
