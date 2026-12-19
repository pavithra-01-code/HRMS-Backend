#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;

/// <summary>
/// Official MRA configuration fixture for Mauritius income year 1 Jul 2026 – 30 Jun 2027.
/// Values are loaded into versioned RuleConfig — calculation methods do not invent rates.
/// Sources reviewed 2026-11-17; RequiresMraReview remains true until specialist approval.
/// </summary>
public static class MauritiusMra202627Config
{
    public const string IncomeYearCode = "IY2026-27";
    public const string PayeSourceUrl = "https://www.mra.mu/index.php/employers/paye";
    public const string EdfFormUrl = "https://www.mra.mu/download/EDFForm.pdf";
    public const string EdfPortalUrl = "https://www.mra.mu/index.php/eservices1/individual/employee-declaration-form-edf";
    public const string FairShareUrl = "https://www.mra.mu/index.php/employers/paye/fair-share-contribution";
    public const string PayeGuideUrl = "https://www.mra.mu/download/PAYEGuide.pdf";
    public const string EdfNotesUrl = "https://eservices.mra.mu/edf/helpEDF28IT.html";
    public const string RetrievedNote =
        "IY 2026/27 EDF Form PDF + EDF notes (bands 0/10/20/35); employers PAYE page (cumulative 1/13, threshold 38462, Fair Share monthly); Fair Share page (12m / 15% / to 30 Jun 2028).";

    public static MauritiusPayeRuleSetConfig CreateOfficialDraftConfig(Guid? publicId = null) =>
        new(
            publicId ?? Guid.Parse("33333333-3333-3333-3333-333333333333"),
            IncomeYearCode,
            new DateOnly(2026, 7, 1),
            new DateOnly(2027, 6, 30),
            PayeSourceUrl,
            EdfFormUrl,
            ApprovalStatus: GlobalTaxRuleSetStatuses.Draft,
            RequiresMraReview: true,
            MonthlyExemptionThreshold: 38_462m,
            DirectorFlatRatePercent: 15m,
            DirectorOptionalRatePercent: 20m,
            MissingEdfFlatRatePercent: 15m,
            MissingEdfOptionalRatePercent: 20m,
            FairShareAnnualThreshold: 12_000_000m,
            FairShareMonthlyEmolumentThreshold: 923_077m, // 12,000,000 ÷ 13
            FairShareRatePercent: 15m,
            FairShareEffectiveFrom: new DateOnly(2025, 7, 1),
            FairShareEffectiveTo: new DateOnly(2028, 6, 30),
            Brackets: BuildBracketsIy202627(),
            DependentDeductions: new MauritiusDependentDeductionSchedule(0, 110_000m, 190_000m, 275_000m, 355_000m),
            ReliefCaps: new MauritiusReliefCaps(
                RetiredOrDisabledAdditional: 50_000m,
                TertiaryEducationPerChild: 500_000m,
                MedicalSelf: 25_000m,
                MedicalFirstDependent: 25_000m,
                MedicalOtherDependent: 20_000m,
                CharitableDonationMax: 100_000m,
                PersonalPensionMax: 50_000m,
                PrivateSchoolPerChild: 60_000m,
                CarerDeduction: 30_000m));

    /// <summary>
    /// EDF Notes / helpEDF28IT for income year ending 30 June 2027:
    /// First 500k @ 0%; next 500k @ 10%; next 11m @ 20%; remainder @ 35%.
    /// Note: employers/paye page still summarises remainder @ 20% — specialist must reconcile before production.
    /// </summary>
    static IReadOnlyList<MauritiusTaxBracket> BuildBracketsIy202627() =>
    [
        new(0, 500_000m, 0m, 0m),
        new(500_000.01m, 1_000_000m, 10m, 0m), // first 500k @ 0
        new(1_000_000.01m, 12_000_000m, 20m, 50_000m), // 500k @ 10% = 50,000
        new(12_000_000.01m, null, 35m, 2_250_000m) // 50k + 11m @ 20% = 2,250,000
    ];

    public static decimal DependentDeductionForCount(MauritiusDependentDeductionSchedule schedule, int count) =>
        count <= 0 ? schedule.Zero
        : count == 1 ? schedule.One
        : count == 2 ? schedule.Two
        : count == 3 ? schedule.Three
        : schedule.FourOrMore;
}
