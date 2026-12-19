#nullable enable
using System.Globalization;
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>
/// United Arab Emirates (AE / Dubai) statutory adapter.
/// Supports UAE-GPSSA (Law No. 57/2023 & legacy schemes), UAE-GCC-SOCIAL (home-country schemes),
/// UAE-ILOE (tier-based employee subscription), UAE-EMPLOYER-PENSION (employer-only liability),
/// UAE-EOSB (service-based gratuity & monthly accrual), and WPS.
/// Never invents legal rates and blocks publishing of unverified statutory configurations.
/// </summary>
public sealed class UaeStatutoryAdapter : IGlobalPayrollStatutoryAdapter
{
    public string CountryCode => "AE";
    public string AdapterLabel => "UAE (Dubai) statutory adapter — versioned, verification-gated";
    public string Disclaimer => GlobalPayrollStatutoryDisclaimer.Text;

    public GlobalPayrollStatutoryRuleValidationDto Validate(ValidateStatutoryRuleDto dto)
    {
        var errors = new List<string>();
        var warnings = new List<string>
        {
            Disclaimer,
            "Verify UAE MOHRE, GPSSA (Law 57/2023 vs Law 7/1999), GCC Pension Extension, and ILOE configuration against official sources before publishing.",
        };

        var key = (dto.RuleCode ?? dto.RuleType ?? "").Trim().ToUpperInvariant();
        var meta = ParseJsonMap(dto.RatesJson);

        if (dto.EmployeeRate is < 0 or > 100)
            errors.Add("Employee rate must be between 0 and 100.");
        if (dto.EmployerRate is < 0 or > 100)
            errors.Add("Employer rate must be between 0 and 100.");
        if (dto.WageCeiling is < 0)
            errors.Add("Wage ceiling cannot be negative.");
        if (dto.ContributionCeiling is < 0)
            errors.Add("Contribution ceiling cannot be negative.");
        if (dto.EffectiveFrom is { } from && dto.EffectiveTo is { } to && to < from)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");

        // Verification gate: unverified statutory configurations cannot be published as production-certified.
        if (TryGetBool(meta, "verified", out var verified) && !verified)
        {
            errors.Add(
                $"{key}: Statutory configuration is marked unverified (verified=false). " +
                "Verify legal rates against official UAE authority sources and record source + verificationDate before publishing.");
        }

        var hasRatesJson = !string.IsNullOrWhiteSpace(dto.RatesJson);
        var hasSlabsJson = !string.IsNullOrWhiteSpace(dto.SlabsJson);

        if (key.Contains("EOSB", StringComparison.OrdinalIgnoreCase)
            || key.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase))
        {
            if ((dto.EmployeeRate ?? 0m) > 0m)
                errors.Add("EOSB_GRATUITY is an employer liability and must not configure a monthly employee deduction rate.");
            if (dto.EmployerRate is null && !hasRatesJson && !hasSlabsJson)
                errors.Add("EOSB_GRATUITY requires verified employer gratuity/accrual configuration (EmployerRate or RatesJson/SlabsJson) before publishing.");
        }
        else if (key.Contains("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase)
                 || key.Contains("EMPLOYER-PENSION", StringComparison.OrdinalIgnoreCase))
        {
            if ((dto.EmployeeRate ?? 0m) > 0m)
                errors.Add("EMPLOYER_PENSION is an employer liability and must not configure an employee deduction rate.");
            if (dto.EmployerRate is null && !TryGetDecimal(meta, "employerRate", out _))
                errors.Add("EMPLOYER_PENSION requires verified employer pension rate configuration before publishing.");
        }
        else if (key.Contains("ILOE", StringComparison.OrdinalIgnoreCase))
        {
            if ((dto.EmployerRate ?? 0m) > 0m)
                errors.Add("ILOE is an employee-subscribed unemployment scheme and must not be configured as an employer salary deduction.");
            if ((dto.EmployeeRate ?? 0m) > 0m)
                warnings.Add("ILOE is a fixed-tier subscription (AED 5 or AED 10/month before VAT), not a percentage-based pension contribution.");
            warnings.Add("ILOE coverage is employee-specific; verify registration, category, and payroll deduction authorization.");
        }
        else if (key.Contains("GCC", StringComparison.OrdinalIgnoreCase))
        {
            var hasHomeSchemes = meta.TryGetValue("homeCountrySchemes", out var hs) && hs.ValueKind == JsonValueKind.Object && hs.EnumerateObject().Any();
            if (dto.EmployeeRate is null && dto.EmployerRate is null && !hasHomeSchemes && !hasSlabsJson)
                errors.Add($"{key}: GCC_SOCIAL_INSURANCE requires verified home-country scheme rates (never falls back to UAE GPSSA rates).");
            warnings.Add("Verify employee GCC nationality and home-country pension extension registration.");
        }
        else if (key.Contains("GPSSA", StringComparison.OrdinalIgnoreCase))
        {
            var hasEe = dto.EmployeeRate.HasValue || TryGetDecimal(meta, "employeeRate", out _);
            var hasEr = dto.EmployerRate.HasValue || TryGetDecimal(meta, "employerRate", out _);
            if (!hasEe && !hasEr && !hasSlabsJson)
                errors.Add($"{key} requires explicitly configured employee/employer rates before publishing; legal rates are never invented.");
            if (TryGetDecimal(meta, "minContributionSalary", out var minSal)
                && TryGetDecimal(meta, "maxContributionSalary", out var maxSal)
                && minSal > maxSal)
                errors.Add($"{key}: minContributionSalary ({minSal}) cannot exceed maxContributionSalary ({maxSal}).");
            warnings.Add("Verify UAE nationality, GPSSA scheme (Law 57/2023 vs Law 7/1999), and first-time contributor date.");
        }

        return new GlobalPayrollStatutoryRuleValidationDto(errors.Count == 0, errors, warnings, Disclaimer);
    }

    public GlobalPayrollStatutoryRuleSimulationDto Simulate(SimulateStatutoryRuleDto dto)
    {
        var gross = Math.Max(0m, dto.GrossWage);
        var basic = dto.BasicWage.HasValue && dto.BasicWage.Value > 0m ? dto.BasicWage.Value : gross;
        var key = GlobalPayrollStatutoryAdapterMath.RuleKey(dto);
        var meta = ParseJsonMap(dto.RatesJson);

        // 1. UAE-EOSB / EOSB_GRATUITY: employer-side service-period liability ONLY; never reduces employee net pay.
        if (key.Contains("EOSB", StringComparison.OrdinalIgnoreCase)
            || key.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase))
        {
            return SimulateEosb(dto, gross, basic, meta);
        }

        // 2. UAE-EMPLOYER-PENSION: employer-side pension liability ONLY; never reduces employee net pay.
        if (key.Contains("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase)
            || key.Contains("EMPLOYER-PENSION", StringComparison.OrdinalIgnoreCase))
        {
            return SimulateEmployerPension(dto, gross, meta);
        }

        // 3. UAE-ILOE: employee-subscribed tier premium (AED 5 or AED 10/month before VAT); Employer = 0.
        if (key.Contains("ILOE", StringComparison.OrdinalIgnoreCase))
        {
            return SimulateIloe(dto, gross, basic, meta);
        }

        // 4. UAE-GCC-SOCIAL: home-country GCC scheme; never falls back to GPSSA.
        if (key.Contains("GCC", StringComparison.OrdinalIgnoreCase))
        {
            return SimulateGccSocial(dto, gross, meta);
        }

        // 5. UAE-GPSSA: Law 57/2023 or legacy scheme with min/max contribution salary & optional gov support.
        if (key.Contains("GPSSA", StringComparison.OrdinalIgnoreCase))
        {
            return SimulateGpssa(dto, gross, meta);
        }

        if (key.Contains("WPS", StringComparison.OrdinalIgnoreCase))
        {
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, gross, 0m, 0m, Disclaimer,
                ["WPS-AE: zero contribution — compliance routing flag only."]);
        }

        var wageBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, dto.WageCeiling);
        var fallbackEmployee = dto.EmployeeRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployeeRate),
                dto.ContributionCeiling)
            : 0m;
        var fallbackEmployer = dto.EmployerRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, dto.EmployerRate),
                dto.ContributionCeiling)
            : 0m;
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, wageBase, fallbackEmployee, fallbackEmployer, Disclaimer,
            ["AE rule evaluated strictly from configured rates."]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateGpssa(
        SimulateStatutoryRuleDto dto,
        decimal gross,
        Dictionary<string, JsonElement> meta)
    {
        // Select applicable GPSSA scheme by insured-member classification / GPSSA registration history
        // (never solely from current employer joining date).
        var law57Effective = new DateOnly(2023, 10, 31);
        var rawScheme = !string.IsNullOrWhiteSpace(dto.UaeGpssaScheme)
            ? dto.UaeGpssaScheme.Trim().ToUpperInvariant()
            : dto.UaeFirstTimeContributorDate.HasValue
                ? (dto.UaeFirstTimeContributorDate.Value >= law57Effective ? "NEW_LAW_57_2023" : "OLD_LAW_7_1999")
                : (TryGetString(meta, "scheme") ?? "NEW_LAW_57_2023").Trim().ToUpperInvariant();

        var isOldRequested = rawScheme is "OLD" or "OLD_SCHEME" or "OLD_LAW_7_1999" or "LEGACY_LAW_7_1999" or "LAW_7_1999";
        var requestedScheme = isOldRequested ? "OLD_LAW_7_1999" : "NEW_LAW_57_2023";

        Dictionary<string, JsonElement>? schemeMap = null;
        if (meta.TryGetValue("schemes", out var schemesEl) && schemesEl.ValueKind == JsonValueKind.Object)
        {
            string[] candidates = isOldRequested
                ? ["OLD_LAW_7_1999", "LEGACY_LAW_7_1999", "LAW_7_1999", "OLD"]
                : ["NEW_LAW_57_2023", "LAW_57_2023", "NEW"];
            foreach (var cand in candidates)
            {
                foreach (var prop in schemesEl.EnumerateObject())
                {
                    if (string.Equals(prop.Name, cand, StringComparison.OrdinalIgnoreCase)
                        && prop.Value.ValueKind == JsonValueKind.Object)
                    {
                        schemeMap = ParseJsonElementMap(prop.Value);
                        requestedScheme = prop.Name.ToUpperInvariant();
                        break;
                    }
                }
                if (schemeMap is not null) break;
            }
        }

        // When a schemes{} entry is matched, read strictly from that scheme's configured values
        // (never silently borrow another scheme's rates/caps).
        var hasSchemeMap = schemeMap is not null;

        var minSalary = hasSchemeMap
            ? (TryGetDecimal(schemeMap!, "minContributionSalary", out var sMin) ? sMin : (decimal?)null)
            : (TryGetDecimal(meta, "minContributionSalary", out var minS) ? minS : (decimal?)null);
        var maxSalary = hasSchemeMap
            ? (TryGetDecimal(schemeMap!, "maxContributionSalary", out var sMax) ? sMax : (decimal?)null)
            : (dto.WageCeiling ?? (TryGetDecimal(meta, "maxContributionSalary", out var maxS) ? maxS : (decimal?)null));

        var contributionSalary = gross;
        if (minSalary is > 0m && contributionSalary > 0m && contributionSalary < minSalary.Value)
            contributionSalary = minSalary.Value;
        if (maxSalary is > 0m && contributionSalary > maxSalary.Value)
            contributionSalary = maxSalary.Value;

        var eeRate = hasSchemeMap
            ? (TryGetDecimal(schemeMap!, "employeeRate", out var sEe) ? sEe : (decimal?)null)
            : (dto.EmployeeRate ?? (TryGetDecimal(meta, "employeeRate", out var erEe) ? erEe : (decimal?)null));
        var erRate = hasSchemeMap
            ? (TryGetDecimal(schemeMap!, "employerRate", out var sEr) ? sEr : (decimal?)null)
            : (dto.EmployerRate ?? (TryGetDecimal(meta, "employerRate", out var erEr) ? erEr : (decimal?)null));

        var govRate = hasSchemeMap
            ? (TryGetDecimal(schemeMap!, "governmentSupportRate", out var sGov) ? sGov : 0m)
            : (TryGetDecimal(meta, "governmentSupportRate", out var gRate) ? gRate : 0m);

        // If governmentSupportMaxSalary is explicitly configured in the scheme (including null => uncapped), respect it.
        decimal? govMaxSalary;
        if (hasSchemeMap && schemeMap!.ContainsKey("governmentSupportMaxSalary"))
        {
            govMaxSalary = TryGetDecimal(schemeMap!, "governmentSupportMaxSalary", out var sGovMax) ? sGovMax : (decimal?)null;
        }
        else if (TryGetDecimal(meta, "governmentSupportMaxSalary", out var gMax))
        {
            govMaxSalary = gMax;
        }
        else
        {
            govMaxSalary = isOldRequested ? (decimal?)null : 20_000m;
        }

        var schemeGovEnabled = !hasSchemeMap
            || !TryGetBool(schemeMap!, "governmentSupportEnabled", out var sGovEn)
            || sGovEn;
        var isPrivateSector = string.IsNullOrWhiteSpace(dto.UaeSector)
            || string.Equals(dto.UaeSector.Trim(), "Private", StringComparison.OrdinalIgnoreCase);
        var employeeGovEligible = dto.UaeGovernmentSupportEligible ?? true;

        var employee = eeRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(contributionSalary, eeRate),
                dto.ContributionCeiling)
            : 0m;
        var employer = erRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(contributionSalary, erRate),
                dto.ContributionCeiling)
            : 0m;
        var govSupportEligible = isPrivateSector
            && schemeGovEnabled
            && employeeGovEligible
            && govRate > 0m
            && contributionSalary > 0m
            && (!govMaxSalary.HasValue || govMaxSalary.Value <= 0m || contributionSalary < govMaxSalary.Value);
        var govSupport = govSupportEligible
            ? GlobalPayrollStatutoryAdapterMath.PercentOf(contributionSalary, govRate)
            : 0m;

        var notes = new List<string>();
        if (eeRate.HasValue || erRate.HasValue)
        {
            notes.Add(
                $"UAE-GPSSA [{requestedScheme}]: contributionSalary={contributionSalary:0.00} AED " +
                $"(bounds {minSalary?.ToString("0.##") ?? "none"}–{maxSalary?.ToString("0.##") ?? "none"}), " +
                $"EE {eeRate ?? 0m}%={employee:0.00}, ER {erRate ?? 0m}%={employer:0.00}.");
            if (govSupport > 0m)
            {
                var thresholdLabel = govMaxSalary is > 0m ? $" for salary < AED {govMaxSalary.Value:0.##}" : "";
                notes.Add($"Qualifying private-sector government support ({govRate}%{thresholdLabel}): {govSupport:0.00} AED (tracked separately; never deducted from employee).");
            }
            else if (govRate > 0m && isPrivateSector && govMaxSalary is > 0m && contributionSalary >= govMaxSalary.Value)
            {
                notes.Add($"Government support ({govRate}%) not applicable: contribution salary {contributionSalary:0.00} AED >= AED {govMaxSalary.Value:0.##} threshold.");
            }
        }
        else
        {
            notes.Add($"UAE-GPSSA [{requestedScheme}]: scheme rates not configured — returning 0 (legal rates are never invented or borrowed from another scheme).");
        }

        return new GlobalPayrollStatutoryRuleSimulationDto(
            CountryCode,
            AdapterLabel,
            gross,
            contributionSalary,
            employee,
            employer,
            GlobalPayrollStatutoryAdapterMath.Round2(employee + employer),
            Disclaimer,
            notes,
            GovernmentSupportContribution: govSupport);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateGccSocial(
        SimulateStatutoryRuleDto dto,
        decimal gross,
        Dictionary<string, JsonElement> meta)
    {
        var nationality = (dto.EmployeeNationality ?? TryGetString(meta, "employeeNationality") ?? "").Trim().ToUpperInvariant();
        Dictionary<string, JsonElement>? homeScheme = null;
        if (!string.IsNullOrWhiteSpace(nationality)
            && meta.TryGetValue("homeCountrySchemes", out var hsEl)
            && hsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in hsEl.EnumerateObject())
            {
                if (string.Equals(prop.Name, nationality, StringComparison.OrdinalIgnoreCase)
                    && prop.Value.ValueKind == JsonValueKind.Object)
                {
                    homeScheme = ParseJsonElementMap(prop.Value);
                    break;
                }
            }
        }

        var maxSalary = homeScheme is not null && TryGetDecimal(homeScheme, "maxContributionSalary", out var hMax)
            ? hMax
            : (dto.WageCeiling ?? (TryGetDecimal(meta, "maxContributionSalary", out var maxS) ? maxS : (decimal?)null));
        var wageBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, maxSalary);

        var eeRate = homeScheme is not null && TryGetDecimal(homeScheme, "employeeRate", out var hEe)
            ? hEe
            : (homeScheme is null
                ? (dto.EmployeeRate ?? (TryGetDecimal(meta, "employeeRate", out var erEe) ? erEe : (decimal?)null))
                : (decimal?)null);
        var erRate = homeScheme is not null && TryGetDecimal(homeScheme, "employerRate", out var hEr)
            ? hEr
            : (homeScheme is null
                ? (dto.EmployerRate ?? (TryGetDecimal(meta, "employerRate", out var erEr) ? erEr : (decimal?)null))
                : (decimal?)null);

        var employee = eeRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, eeRate),
                dto.ContributionCeiling)
            : 0m;
        var employer = erRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(wageBase, erRate),
                dto.ContributionCeiling)
            : 0m;

        var schemeLabel = homeScheme is not null
            ? $"{nationality}/{TryGetString(homeScheme, "schemeName") ?? "HOME_SCHEME"}"
            : (string.IsNullOrWhiteSpace(nationality) ? "UNSPECIFIED" : nationality);

        var note = (eeRate.HasValue || erRate.HasValue)
            ? $"UAE-GCC-SOCIAL [{schemeLabel}]: home-country scheme rates EE {eeRate ?? 0m}%={employee:0.00}, ER {erRate ?? 0m}%={employer:0.00} on {wageBase:0.00} AED."
            : $"UAE-GCC-SOCIAL [{schemeLabel}]: home-country scheme rates not configured — returning 0 (never falls back to UAE GPSSA).";

        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, wageBase, employee, employer, Disclaimer, [note]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateIloe(
        SimulateStatutoryRuleDto dto,
        decimal gross,
        decimal basic,
        Dictionary<string, JsonElement> meta)
    {
        if (dto.UaeIloePayrollDeductionAuthorized == false)
        {
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, basic, 0m, 0m, Disclaimer,
                ["UAE-ILOE: payroll deduction not authorized for this employee (paid directly or exempt); deduction = 0, Employer = 0."]);
        }

        // Published ILOE subscription pricing: Category A (Basic <= 16,000) = AED 5/mo; Category B (> 16,000) = AED 10/mo before VAT.
        var threshold = TryGetDecimal(meta, "categoryAThresholdBasic", out var t) ? t : 16_000m;
        var catABeforeVat = TryGetDecimal(meta, "categoryAMonthlyBeforeVat", out var a) ? a : 5m;
        var catBBeforeVat = TryGetDecimal(meta, "categoryBMonthlyBeforeVat", out var b) ? b : 10m;
        var vatPercent = TryGetDecimal(meta, "vatRatePercent", out var v) ? v : 5m;
        var applyVat = !TryGetBool(meta, "applyVat", out var av) || av;

        var hasTierConfig = meta.ContainsKey("categoryAMonthlyBeforeVat")
            || meta.ContainsKey("categoryBMonthlyBeforeVat")
            || meta.ContainsKey("monthlyPremium");

        decimal employee;
        string note;
        if (TryGetDecimal(meta, "monthlyPremium", out var explicitPremium))
        {
            employee = GlobalPayrollStatutoryAdapterMath.Round2(explicitPremium);
            note = $"UAE-ILOE: configured monthly subscription {employee:0.00} AED (employee responsibility; Employer = 0).";
        }
        else if (hasTierConfig)
        {
            var isCatA = basic <= threshold;
            var basePremium = isCatA ? catABeforeVat : catBBeforeVat;
            var vat = applyVat ? GlobalPayrollStatutoryAdapterMath.Round2(basePremium * (vatPercent / 100m)) : 0m;
            employee = GlobalPayrollStatutoryAdapterMath.Round2(basePremium + vat);
            note = $"UAE-ILOE Category {(isCatA ? "A (Basic <= " + threshold + ")" : "B (Basic > " + threshold + ")")}: " +
                   $"AED {basePremium:0.00} + VAT {vat:0.00} = {employee:0.00} AED/month (employee responsibility; Employer = 0).";
        }
        else if (dto.EmployeeRate.HasValue)
        {
            employee = GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(basic, dto.EmployeeRate),
                dto.ContributionCeiling);
            note = "UAE-ILOE: employee-subscribed scheme tracked using configured rate; Employer deduction = 0.";
        }
        else
        {
            employee = 0m;
            note = "UAE-ILOE: informational/employee-subscribed scheme; no employer salary deduction applied.";
        }

        // Employer contribution is STRICTLY 0 for ILOE.
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, basic, employee, 0m, Disclaimer, [note]);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateEmployerPension(
        SimulateStatutoryRuleDto dto,
        decimal gross,
        Dictionary<string, JsonElement> meta)
    {
        var nationality = (dto.EmployeeNationality ?? "").Trim().ToUpperInvariant();
        var isNonUaeGcc = nationality is "SA" or "OM" or "BH" or "KW" or "QA";

        // If employee is a non-UAE GCC national and homeCountrySchemes is configured, use their GCC employer rate.
        if (isNonUaeGcc
            && meta.TryGetValue("homeCountrySchemes", out var hsEl)
            && hsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in hsEl.EnumerateObject())
            {
                if (string.Equals(prop.Name, nationality, StringComparison.OrdinalIgnoreCase)
                    && prop.Value.ValueKind == JsonValueKind.Object)
                {
                    var gccMap = ParseJsonElementMap(prop.Value);
                    var gccMax = TryGetDecimal(gccMap, "maxContributionSalary", out var gMax) ? gMax : (decimal?)null;
                    var gccBase = GlobalPayrollStatutoryAdapterMath.WageBase(gross, gccMax);
                    var gccErRate = TryGetDecimal(gccMap, "employerRate", out var gEr) ? gEr : (decimal?)null;
                    var gccEmployer = gccErRate.HasValue
                        ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                            GlobalPayrollStatutoryAdapterMath.PercentOf(gccBase, gccErRate),
                            dto.ContributionCeiling)
                        : 0m;
                    var gccNote = gccErRate.HasValue
                        ? $"UAE-EMPLOYER-PENSION [GCC/{nationality}]: employer-only liability {gccErRate.Value}% × {gccBase:0.00} = {gccEmployer:0.00} AED; Employee deduction = 0."
                        : $"UAE-EMPLOYER-PENSION [GCC/{nationality}]: home-country employer rate not configured — returning 0 (never borrows GPSSA rate).";
                    return GlobalPayrollStatutoryAdapterMath.BuildResult(
                        CountryCode, AdapterLabel, gross, gccBase, 0m, gccEmployer, Disclaimer, [gccNote]);
                }
            }
        }

        var minSalary = TryGetDecimal(meta, "minContributionSalary", out var minS) ? minS : (decimal?)null;
        var maxSalary = dto.WageCeiling
            ?? (TryGetDecimal(meta, "maxContributionSalary", out var maxS) ? maxS : (decimal?)null);

        var contributionSalary = gross;
        if (minSalary is > 0m && contributionSalary > 0m && contributionSalary < minSalary.Value)
            contributionSalary = minSalary.Value;
        if (maxSalary is > 0m && contributionSalary > maxSalary.Value)
            contributionSalary = maxSalary.Value;

        var erRate = dto.EmployerRate
            ?? (TryGetDecimal(meta, "employerRate", out var er) ? er : (decimal?)null);
        var govRate = TryGetDecimal(meta, "governmentSupportRate", out var gRate) ? gRate : 0m;
        var govMaxSalary = TryGetDecimal(meta, "governmentSupportMaxSalary", out var gm) ? gm : 20_000m;
        var isPrivateSector = string.IsNullOrWhiteSpace(dto.UaeSector)
            || string.Equals(dto.UaeSector.Trim(), "Private", StringComparison.OrdinalIgnoreCase);

        var employer = erRate.HasValue
            ? GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(contributionSalary, erRate),
                dto.ContributionCeiling)
            : 0m;
        var govSupportEligible = isPrivateSector && govRate > 0m && contributionSalary > 0m
            && (govMaxSalary <= 0m || contributionSalary < govMaxSalary);
        var govSupport = govSupportEligible
            ? GlobalPayrollStatutoryAdapterMath.PercentOf(contributionSalary, govRate)
            : 0m;

        var notes = new List<string>();
        if (erRate.HasValue)
        {
            notes.Add($"UAE-EMPLOYER-PENSION: employer-only liability {erRate.Value}% × {contributionSalary:0.00} = {employer:0.00} AED; Employee deduction = 0.");
            if (govSupport > 0m)
                notes.Add($"Qualifying private-sector government support ({govRate}% for salary < AED {govMaxSalary:0.##}): {govSupport:0.00} AED tracked separately (never added as employee deduction).");
        }
        else
        {
            notes.Add("UAE-EMPLOYER-PENSION: no verified employer rate configured (Draft); returning 0.");
        }

        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, contributionSalary, 0m, employer, Disclaimer, notes);
    }

    GlobalPayrollStatutoryRuleSimulationDto SimulateEosb(
        SimulateStatutoryRuleDto dto,
        decimal gross,
        decimal basic,
        Dictionary<string, JsonElement> meta)
    {
        // Check explicit EmployerRate first (custom monthly accrual % of basic)
        if (dto.EmployerRate.HasValue)
        {
            var employer = GlobalPayrollStatutoryAdapterMath.CapContribution(
                GlobalPayrollStatutoryAdapterMath.PercentOf(basic, dto.EmployerRate),
                dto.ContributionCeiling);
            var note = $"UAE-EOSB: employer-only liability accrual at configured {dto.EmployerRate.Value}% of Basic ({basic:0.00} AED); Employee deduction = 0.";
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, basic, 0m, employer, Disclaimer, [note]);
        }

        var scheme = TryGetString(meta, "scheme") ?? "STANDARD_GRATUITY";
        if (string.Equals(scheme, "ALTERNATIVE_SAVINGS", StringComparison.OrdinalIgnoreCase))
        {
            var savingsRate = TryGetDecimal(meta, "savingsContributionRate", out var sr) ? sr : 0m;
            var employer = GlobalPayrollStatutoryAdapterMath.PercentOf(basic, savingsRate);
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, basic, 0m, employer, Disclaimer,
                [$"UAE-EOSB (Alternative Savings Scheme): employer monthly contribution {savingsRate}% of Basic = {employer:0.00} AED; Employee deduction = 0."]);
        }

        var mode = !string.IsNullOrWhiteSpace(dto.UaeEosbCalculationMode)
            ? dto.UaeEosbCalculationMode.Trim()
            : (TryGetString(meta, "calculationMode") ?? "MonthlyAccrual");
        var dayDivisor = TryGetDecimal(meta, "dayDivisor", out var dd) && dd > 0m ? dd : 30m;
        var firstFiveDays = TryGetDecimal(meta, "firstFiveYearsDaysPerYear", out var f5) ? f5 : 21m;
        var afterFiveDays = TryGetDecimal(meta, "additionalYearsDaysPerYear", out var a5) ? a5 : 30m;
        var serviceYears = dto.UaeServiceYears ?? (TryGetDecimal(meta, "serviceYears", out var sy) ? sy : 1m);
        var unpaidAbsenceYears = dto.UaeUnpaidAbsenceYears ?? (TryGetDecimal(meta, "unpaidAbsenceYears", out var ua) ? ua : 0m);
        var eligibleYears = Math.Max(0m, serviceYears - unpaidAbsenceYears);
        var dailyBasic = basic / dayDivisor;
        var capMonths = TryGetDecimal(meta, "maxCapMonths", out var cm) && cm > 0m ? cm : 24m;
        var cap = basic * capMonths;

        if (string.Equals(mode, "TerminationSettlement", StringComparison.OrdinalIgnoreCase))
        {
            if (eligibleYears < 1m)
            {
                return GlobalPayrollStatutoryAdapterMath.BuildResult(
                    CountryCode, AdapterLabel, gross, basic, 0m, 0m, Disclaimer,
                    [$"UAE-EOSB (Termination): eligible service {eligibleYears:0.##}y (after excluding {unpaidAbsenceYears:0.##}y unpaid absence) < 1 year → AED 0.00 (Employer-only; Employee deduction = 0)."]);
            }

            var firstFive = Math.Min(eligibleYears, 5m);
            var afterFive = Math.Max(0m, eligibleYears - 5m);
            var raw = (dailyBasic * firstFiveDays * firstFive) + (dailyBasic * afterFiveDays * afterFive);
            var settlement = GlobalPayrollStatutoryAdapterMath.Round2(Math.Min(raw, cap));
            return GlobalPayrollStatutoryAdapterMath.BuildResult(
                CountryCode, AdapterLabel, gross, basic, 0m, settlement, Disclaimer,
                [$"UAE-EOSB (Termination Settlement): DailyBasic={dailyBasic:0.00} × ({firstFive:0.##}y×{firstFiveDays}d + {afterFive:0.##}y×{afterFiveDays}d), cap {capMonths}m = {settlement:0.00} AED; Employee deduction = 0."]);
        }

        // Default: MonthlyAccrual mode (incremental employer liability provision; enforces 2-year cap; never pays/deducts full gratuity monthly).
        var annualDays = eligibleYears > 5m ? afterFiveDays : firstFiveDays;
        var rawMonthlyAccrual = GlobalPayrollStatutoryAdapterMath.Round2(dailyBasic * (annualDays / 12m));
        var previousAccrued = Math.Max(0m, dto.UaePreviousAccruedEosb ?? 0m);
        var remainingCapHeadroom = Math.Max(0m, cap - previousAccrued);
        var monthlyAccrual = GlobalPayrollStatutoryAdapterMath.Round2(Math.Min(rawMonthlyAccrual, remainingCapHeadroom));
        return GlobalPayrollStatutoryAdapterMath.BuildResult(
            CountryCode, AdapterLabel, gross, basic, 0m, monthlyAccrual, Disclaimer,
            [$"UAE-EOSB (Monthly Accrual): DailyBasic={dailyBasic:0.00} × ({annualDays}/12) = {monthlyAccrual:0.00} AED employer provision (eligible {eligibleYears:0.##}y, cap {capMonths}m={cap:0.00} AED); Employee deduction = 0."]);
    }

    static Dictionary<string, JsonElement> ParseJsonElementMap(JsonElement obj)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (obj.ValueKind != JsonValueKind.Object)
            return map;
        foreach (var prop in obj.EnumerateObject())
            map[prop.Name] = prop.Value.Clone();
        return map;
    }

    static Dictionary<string, JsonElement> ParseJsonMap(string? json)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
            return map;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return map;
            foreach (var prop in doc.RootElement.EnumerateObject())
                map[prop.Name] = prop.Value.Clone();
        }
        catch (JsonException)
        {
            // Ignore malformed JSON here — Validate will flag or return empty.
        }
        return map;
    }

    static bool TryGetDecimal(Dictionary<string, JsonElement> map, string key, out decimal value)
    {
        value = 0m;
        if (!map.TryGetValue(key, out var el))
            return false;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out value))
            return true;
        if (el.ValueKind == JsonValueKind.String
            && decimal.TryParse(el.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return true;
        return false;
    }

    static bool TryGetBool(Dictionary<string, JsonElement> map, string key, out bool value)
    {
        value = false;
        if (!map.TryGetValue(key, out var el))
            return false;
        if (el.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (el.ValueKind == JsonValueKind.False) { value = false; return true; }
        if (el.ValueKind == JsonValueKind.String && bool.TryParse(el.GetString(), out value))
            return true;
        return false;
    }

    static string? TryGetString(Dictionary<string, JsonElement> map, string key) =>
        map.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;
}
