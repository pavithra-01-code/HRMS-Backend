#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Uae;

/// <summary>
/// Official UAE statutory parameter fixtures for UAT Draft RuleConfigs.
/// Rates come from GPSSA / MoHRE / Cabinet publications — not invented in calculators.
/// Reviewed 2026-11-17; RequiresLegalReview remains true until specialist approval.
/// </summary>
public static class UaeOfficialConfig
{
    public const string TaxationUrl = "https://u.ae/en/information-and-services/finance-and-investment/taxation";
    public const string GpssaLaw57Url = "https://www.gpssa.gov.ae/pages/en/laws-and-regulations";
    public const string GpssaContributionNewsUrl =
        "https://www.gpssa.gov.ae/pages/en/media-center/news/gpssa-insureds-contribution-payment-may-be-extended-15th-day-each-month";
    public const string GpssaGccOverviewUrl = "https://www.gpssa.gov.ae/pages/en/services/gcc-overview";
    public const string EosBenefitsUrl =
        "https://u.ae/en/information-and-services/jobs/sector-of-employment/employment-in-the-private-sector/end-of-service-benefits-for-employees-in-the-private-sector";
    public const string DecreeLaw33Url =
        "https://mohre.gov.ae/assets/download/8cd7cf08/Federal%20Decree-Law%20No.%2033%20of%202021%20Regarding%20the%20Regulation%20of%20Employment%20Relationship%20and%20its%20amendments.pdf.aspx";
    public const string Cabinet96Url =
        "https://www.mohre.gov.ae/assets/download/c7ea6970/cabinet-resolution-no-96-of-2023-regarding-an-alternative-end-of-service-benefits-system-en.aspx";

    public const string RetrievedNote =
        "GPSSA Law 57/2023 Art.4 (11%/15%, gov 2.5% private <20k); Law 7/1999 legacy 5%/15%; contribution salary caps private 3k–70k / gov 100k; first insured from 31 Oct 2023 → Law 57. Decree-Law 33/2021 Art.51 EOSG. Cabinet Res. 96/2023 savings 5.83%/8.33%. GCC home-country rates from GPSSA overview / home authorities — RequiresLegalReview.";

    public static UaeGpssaLaw57Params Law57() => new(
        EmployeeRatePercent: 11m,
        EmployerRatePercent: 15m,
        GovernmentSupportRatePercent: 2.5m,
        GovernmentSupportSalaryCeiling: 20_000m,
        PrivateMinContributionSalary: 3_000m,
        PrivateMaxContributionSalary: 70_000m,
        GovernmentMaxContributionSalary: 100_000m,
        NewLawFirstInsuredFrom: new DateOnly(2023, 10, 31));

    public static UaeLegacyLaw7Params Legacy1999() => new(
        EmployeeRatePercent: 5m,
        EmployerRatePercent: 15m,
        GovernmentSupportRatePercent: 2.5m,
        GovernmentSupportSalaryCeiling: 20_000m,
        LegacyFirstInsuredOnOrBefore: new DateOnly(2023, 10, 30));

    public static UaeEosgParams Eosg() => new(
        MinContinuousServiceDays: 365,
        FirstBandYears: 5,
        FirstBandDaysPerYear: 21,
        SubsequentDaysPerYear: 30,
        CapYearsOfWage: 2,
        DaysPerMonthConvention: 30); // common UAE practice; RequiresLegalReview

    public static UaeSavingsParams Savings96() => new(
        RateUnderFiveYearsPercent: 5.83m,
        RateOverFiveYearsPercent: 8.33m,
        VoluntaryMaxPercentOfTotalSalary: 25m,
        TransferDeadlineDayOfMonth: 15);

    /// <summary>
    /// Published GCC protection-extension rate pairs commonly cited for UAE employers.
    /// Prefer GPSSA overview / home-country authority confirmation before production.
    /// Employer share capped at UAE employer share (15% under Law 57) where home law is higher.
    /// </summary>
    public static IReadOnlyList<UaeGccHomeCountryRates> GccRates() =>
    [
        new("SA", "GOSI (KSA)", 9.75m, 11.75m, "Home-country pensionable salary — verify GOSI", GpssaGccOverviewUrl, true),
        new("BH", "SIO Bahrain", 15m, 7m, "Private-sector path evolving — verify GPSSA Bahrain table for period", GpssaGccOverviewUrl, true),
        new("KW", "PIFSS Kuwait", 11m, 7.5m, "Home-country rates — verify PIFSS", GpssaGccOverviewUrl, true),
        new("OM", "Social Protection Fund Oman", 11m, 7.5m, "From 1 Jan 2024: 11% ER / 7.5% EE (GPSSA Oman notice)", GpssaGccOverviewUrl, true),
        new("QA", "GRSIA Qatar", 14m, 7m, "Basic+social+housing (housing cap apply in home law)", GpssaGccOverviewUrl, true)
    ];
}
