#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>Calculation strategy codes that may be exposed only when implemented + tested.</summary>
public static class TaxStrategyCodes
{
    public const string AnnualizedProjected = "ANNUALIZED_PROJECTED";
    public const string CumulativeYtd = "CUMULATIVE_YTD";
    public const string CurrentPeriodBrackets = "CURRENT_PERIOD_BRACKETS";
    public const string PercentageMethodTable = "PERCENTAGE_METHOD_TABLE";
    public const string WageBracketTable = "WAGE_BRACKET_TABLE";
    public const string FlatSupplemental = "FLAT_SUPPLEMENTAL";
    public const string FixedPeriodAmount = "FIXED_PERIOD_AMOUNT";
    public const string NoIncomeTaxWithContributions = "NO_INCOME_TAX_WITH_CONTRIBUTIONS";
}

public static class TaxEngineVersions
{
    /// <summary>Live India statutory TDS path (PayrollStatutoryRule + SalaryCalculationEngine.ComputeTds).</summary>
    public const string IndiaTdsV1 = "IndiaTdsV1";
    public const string GlobalTaxV2 = "GlobalTaxV2";
}

public sealed record CompanyTaxRouteDecision(
    string EngineVersion,
    string CountryCode,
    string LegalFrameworkVersion,
    string TaxPeriodCode,
    string RuleSetRevision,
    string ActivationStatus,
    bool UsesLegacyIndiaTds,
    string Reason);

public sealed record PayrollTaxContext(
    long CompanyId,
    long EmployeeId,
    string CountryCode,
    string? LegalEntityCode,
    string CurrencyCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string PayrollFrequency,
    string TaxPeriodCode,
    string EngineVersion,
    string LegalFrameworkVersion,
    string RuleSetRevision,
    IReadOnlyDictionary<string, decimal> ComponentAmounts,
    IReadOnlyDictionary<string, string> ComponentTaxTreatment,
    decimal? ElectionSnapshotApprovedDeduction,
    string? TaxRegime,
    decimal YtdTaxableCommitted,
    decimal YtdWithheldCommitted,
    decimal PreviousEmployerIncome,
    decimal PreviousEmployerTax,
    bool IsPreview);

public sealed record PayrollTaxResultComponent(
    string Code,
    string ComponentKind,
    decimal Amount,
    string? Notes);

public sealed record PayrollTaxResult(
    string CountryCode,
    string ProgramCode,
    string StrategyCode,
    decimal TaxableBase,
    decimal WithheldAmount,
    string CurrencyCode,
    IReadOnlyList<PayrollTaxResultComponent> Components,
    IReadOnlyList<string> Trace,
    string EngineVersion,
    string LegalFrameworkVersion,
    string RuleSetRevision,
    bool IsLegalNoTaxResult,
    string? Blocker = null);

public interface ITaxProgramAdapter
{
    string CountryCode { get; }
    string TaxProgramCode { get; }
    string StrategyCode { get; }
    bool IsImplemented { get; }
    bool IsActive { get; }
    Task<PayrollTaxResult> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken);
}

public interface IGlobalPayrollTaxEngine
{
    Task<IReadOnlyList<PayrollTaxResult>> CalculateAsync(PayrollTaxContext context, CancellationToken cancellationToken);
}

public interface ICompanyTaxRouteResolver
{
    Task<CompanyTaxRouteDecision> ResolveAsync(
        long companyId,
        DateOnly asOf,
        string? countryCode = null,
        CancellationToken cancellationToken = default);
}
