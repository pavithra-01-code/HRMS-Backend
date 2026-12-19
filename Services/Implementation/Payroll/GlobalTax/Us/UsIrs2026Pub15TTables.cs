#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Us;

/// <summary>
/// Official IRS Publication 15-T (2026) Percentage Method tables for automated payroll systems.
/// Source: https://www.irs.gov/publications/p15t and https://www.irs.gov/pub/irs-pdf/p15t.pdf
/// Retrieved for Stage 3 implementation; production activation still requires RuleSet approval + IRS/payroll review.
/// </summary>
public static class UsIrs2026Pub15TTables
{
    public const string SourceUrl = "https://www.irs.gov/publications/p15t";
    public const string PdfUrl = "https://www.irs.gov/pub/irs-pdf/p15t.pdf";
    public const string PublicationVersion = "2026";
    public const string RetrievedNote = "Pub 15-T 2026 HTML/PDF; P.L. 119-21 updates noted by IRS.";

    public static UsFitTableConfig CreateOfficialDraftConfig(Guid? publicId = null) =>
        new(
            publicId ?? Guid.Parse("22222222-2222-2222-2222-222222222222"),
            TaxYear: 2026,
            PublicationCode: "Pub15-T",
            PublicationVersion: PublicationVersion,
            SourceUrl: SourceUrl,
            ApprovalStatus: GlobalTaxRuleSetStatuses.Draft,
            RequiresIrsReview: true,
            StandardDeductionMfj: 12900m,
            StandardDeductionOther: 8600m,
            LegacyAllowanceAmount: 4300m,
            OptionalFlatSupplementalRatePercent: 22m,
            MandatoryFlatSupplementalRatePercent: 37m,
            MandatoryFlatThresholdYtd: 1_000_000m,
            Schedules: BuildSchedules(),
            NraTable1Legacy: BuildNraTable1(),
            NraTable2Current: BuildNraTable2());

    static IReadOnlyList<UsPercentageMethodSchedule> BuildSchedules() =>
    [
        Schedule(UsFilingStatusCodes.MarriedFilingJointly, false,
        [
            Row(0, 19300, 0, 0, 0),
            Row(19300, 44100, 0, 10, 19300),
            Row(44100, 120100, 2480, 12, 44100),
            Row(120100, 230700, 11600, 22, 120100),
            Row(230700, 422850, 35932, 24, 230700),
            Row(422850, 531750, 82048, 32, 422850),
            Row(531750, 788000, 116896, 35, 531750),
            Row(788000, null, 206583.50m, 37, 788000)
        ]),
        Schedule(UsFilingStatusCodes.MarriedFilingJointly, true,
        [
            Row(0, 16100, 0, 0, 0),
            Row(16100, 28500, 0, 10, 16100),
            Row(28500, 66500, 1240, 12, 28500),
            Row(66500, 121800, 5800, 22, 66500),
            Row(121800, 217875, 17966, 24, 121800),
            Row(217875, 272325, 41024, 32, 217875),
            Row(272325, 400450, 58448, 35, 272325),
            Row(400450, null, 103291.75m, 37, 400450)
        ]),
        Schedule(UsFilingStatusCodes.SingleOrMfs, false,
        [
            Row(0, 7500, 0, 0, 0),
            Row(7500, 19900, 0, 10, 7500),
            Row(19900, 57900, 1240, 12, 19900),
            Row(57900, 113200, 5800, 22, 57900),
            Row(113200, 209275, 17966, 24, 113200),
            Row(209275, 263725, 41024, 32, 209275),
            Row(263725, 648100, 58448, 35, 263725),
            Row(648100, null, 192979.25m, 37, 648100)
        ]),
        Schedule(UsFilingStatusCodes.SingleOrMfs, true,
        [
            Row(0, 8050, 0, 0, 0),
            Row(8050, 14250, 0, 10, 8050),
            Row(14250, 33250, 620, 12, 14250),
            Row(33250, 60900, 2900, 22, 33250),
            Row(60900, 108938, 8983, 24, 60900),
            Row(108938, 136163, 20512, 32, 108938),
            Row(136163, 328350, 29224, 35, 136163),
            Row(328350, null, 96489.63m, 37, 328350)
        ]),
        Schedule(UsFilingStatusCodes.HeadOfHousehold, false,
        [
            Row(0, 15550, 0, 0, 0),
            Row(15550, 33250, 0, 10, 15550),
            Row(33250, 83000, 1770, 12, 33250),
            Row(83000, 121250, 7740, 22, 83000),
            Row(121250, 217300, 16155, 24, 121250),
            Row(217300, 271750, 39207, 32, 217300),
            Row(271750, 656150, 56631, 35, 271750),
            Row(656150, null, 191171, 37, 656150)
        ]),
        Schedule(UsFilingStatusCodes.HeadOfHousehold, true,
        [
            Row(0, 12075, 0, 0, 0),
            Row(12075, 20925, 0, 10, 12075),
            Row(20925, 45800, 885, 12, 20925),
            Row(45800, 64925, 3870, 22, 45800),
            Row(64925, 112950, 8077.50m, 24, 64925),
            Row(112950, 140175, 19603.50m, 32, 112950),
            Row(140175, 332375, 28315.50m, 35, 140175),
            Row(332375, null, 95585.50m, 37, 332375)
        ])
    ];

    static IReadOnlyList<UsNraAdjustmentRow> BuildNraTable1() =>
    [
        new(UsPayFrequencyCodes.Weekly, 226.90m),
        new(UsPayFrequencyCodes.Biweekly, 453.80m),
        new(UsPayFrequencyCodes.Semimonthly, 491.70m),
        new(UsPayFrequencyCodes.Monthly, 983.30m),
        new(UsPayFrequencyCodes.Quarterly, 2950m),
        new(UsPayFrequencyCodes.Semiannual, 5900m),
        new(UsPayFrequencyCodes.Annual, 11800m),
        new(UsPayFrequencyCodes.Daily, 45.40m)
    ];

    static IReadOnlyList<UsNraAdjustmentRow> BuildNraTable2() =>
    [
        new(UsPayFrequencyCodes.Weekly, 309.60m),
        new(UsPayFrequencyCodes.Biweekly, 619.20m),
        new(UsPayFrequencyCodes.Semimonthly, 670.80m),
        new(UsPayFrequencyCodes.Monthly, 1341.70m),
        new(UsPayFrequencyCodes.Quarterly, 4025m),
        new(UsPayFrequencyCodes.Semiannual, 8050m),
        new(UsPayFrequencyCodes.Annual, 16100m),
        new(UsPayFrequencyCodes.Daily, 61.90m)
    ];

    static UsPercentageMethodSchedule Schedule(string status, bool step2, IReadOnlyList<UsPercentageMethodRow> rows) =>
        new(status, step2, rows);

    static UsPercentageMethodRow Row(decimal a, decimal? b, decimal c, decimal d, decimal e) =>
        new(a, b, c, d, e);

    public static int PayPeriodsPerYear(string frequency) => frequency switch
    {
        UsPayFrequencyCodes.Annual => 1,
        UsPayFrequencyCodes.Semiannual => 2,
        UsPayFrequencyCodes.Quarterly => 4,
        UsPayFrequencyCodes.Monthly => 12,
        UsPayFrequencyCodes.Semimonthly => 24,
        UsPayFrequencyCodes.Biweekly => 26,
        UsPayFrequencyCodes.Weekly => 52,
        UsPayFrequencyCodes.Daily => 260,
        _ => 0
    };
}
