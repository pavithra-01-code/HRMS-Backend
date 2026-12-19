#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Uae;

public static class UaeProgramCodes
{
    public const string NoPit = "AE_NO_PIT";
    public const string GpssaPension = "AE_GPSSA_PENSION";
    public const string LegacyPension = "AE_LEGACY_PENSION";
    public const string GccSocialInsurance = "AE_GCC_SOCIAL_INSURANCE";
    public const string EosGratuity = "AE_END_OF_SERVICE_GRATUITY";
    public const string EosSavings = "AE_END_OF_SERVICE_SAVINGS";
}

public static class UaePensionCohorts
{
    public const string Law57 = "Law57";
    public const string Legacy1999 = "Legacy1999";
    public const string GccExtension = "GccExtension";
    public const string ExpatEosg = "ExpatEosg";
    public const string SavingsScheme = "SavingsScheme";
    public const string Unknown = "Unknown";
}

public static class UaeAuthorityCodes
{
    public const string Gpssa = "GPSSA";
    public const string AbuDhabiPf = "ABU_DHABI_PF";
    public const string SharjahSsf = "SHARJAH_SSF";
    public const string HomeGcc = "HOME_GCC";
    public const string Awaiting = "AWAITING";
}

public sealed record UaeGpssaLaw57Params(
    decimal EmployeeRatePercent,
    decimal EmployerRatePercent,
    decimal GovernmentSupportRatePercent,
    decimal GovernmentSupportSalaryCeiling,
    decimal PrivateMinContributionSalary,
    decimal PrivateMaxContributionSalary,
    decimal GovernmentMaxContributionSalary,
    DateOnly NewLawFirstInsuredFrom);

public sealed record UaeLegacyLaw7Params(
    decimal EmployeeRatePercent,
    decimal EmployerRatePercent,
    decimal GovernmentSupportRatePercent,
    decimal GovernmentSupportSalaryCeiling,
    DateOnly LegacyFirstInsuredOnOrBefore);

public sealed record UaeGccHomeCountryRates(
    string HomeCountryCode,
    string AuthorityName,
    decimal EmployerRatePercent,
    decimal EmployeeRatePercent,
    string SalaryBasisNote,
    string SourceUrl,
    bool RequiresLegalReview);

public sealed record UaeEosgParams(
    int MinContinuousServiceDays,
    int FirstBandYears,
    int FirstBandDaysPerYear,
    int SubsequentDaysPerYear,
    int CapYearsOfWage,
    int DaysPerMonthConvention);

public sealed record UaeSavingsParams(
    decimal RateUnderFiveYearsPercent,
    decimal RateOverFiveYearsPercent,
    decimal VoluntaryMaxPercentOfTotalSalary,
    int TransferDeadlineDayOfMonth);

public sealed record UaeStatutoryResult(
    string ProgramCode,
    string MethodCode,
    bool Eligible,
    decimal ContributionSalaryOrBasicWage,
    decimal EmployeeAmount,
    decimal EmployerGrossAmount,
    decimal GovernmentSupportAmount,
    decimal EmployerNetCost,
    decimal? GratuityOrOtherAmount,
    IReadOnlyList<string> Trace,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ValidationErrors,
    bool IsBlocked,
    string? SourceUrl);
