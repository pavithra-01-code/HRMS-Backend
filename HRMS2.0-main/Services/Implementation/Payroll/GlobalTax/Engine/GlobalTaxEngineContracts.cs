#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

/// <summary>Phase G — country-neutral Global Tax Engine contracts. No India TDS V1 coupling.</summary>
public static class TaxCalculationStatuses
{
    public const string Pending = "Pending";
    public const string Calculated = "Calculated";
    public const string Validated = "Validated";
    public const string Persisted = "Persisted";
    public const string Committed = "Committed";
    public const string Reversed = "Reversed";
    public const string Failed = "Failed";
}

public static class TaxCalculationModes
{
    public const string Preview = "Preview";
    public const string Parallel = "Parallel";
    public const string Commit = "Commit";
}

public static class TaxEngineErrorCodes
{
    public const string FlagOff = "TAX_FLAG_OFF";
    public const string ScopeDenied = "TAX_SCOPE_DENIED";
    public const string CfgMissing = "TAX_CFG_MISSING";
    public const string SnapshotMissing = "TAX_SNAPSHOT_MISSING";
    public const string AssignMissing = "TAX_ASSIGN_MISSING";
    public const string StrategyUnsupported = "TAX_STRATEGY_UNSUPPORTED";
    public const string InvalidPeriod = "TAX_INVALID_PERIOD";
    public const string IdempotencyConflict = "TAX_IDEMPOTENCY_CONFLICT";
    public const string Validation = "TAX_VALIDATION";
}

public sealed record TaxCalculationRequest(
    long CompanyId,
    long? EmployeeId,
    Guid? EmployeePublicId,
    string CountryCode,
    string? JurisdictionCode,
    string? TaxYear,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string? TemplateCode,
    string Mode,
    string IdempotencyKey,
    IReadOnlyDictionary<string, decimal> ComponentAmounts,
    string? StrategyCodeHint = null,
    bool PersistLedger = false);

public sealed record ResolvedTaxConfiguration(
    Guid RuleVersionPublicId,
    Guid SnapshotPublicId,
    string SnapshotHash,
    string CountryCode,
    string TemplateCode,
    string? TaxYear,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string BundleJson,
    Guid? AssignmentPublicId,
    string? StrategyCode);

public sealed record TaxableIncomePreparation(
    decimal TaxableBase,
    IReadOnlyList<TaxableIncomeLine> Lines,
    IReadOnlyList<string> Trace);

public sealed record TaxableIncomeLine(
    string ComponentCode,
    decimal Amount,
    string TaxTreatment,
    string TaxCategory,
    bool IncludedInTaxableBase);

public sealed record TaxStrategyResult(
    string StrategyCode,
    decimal TaxableBase,
    decimal TaxLiability,
    decimal TaxWithheld,
    string CurrencyCode,
    IReadOnlyList<string> Trace,
    bool IsLegalNoTaxResult = false);

public sealed record TaxCalculationOutcome(
    Guid CalculationPublicId,
    Guid? SnapshotPublicId,
    string Status,
    string Mode,
    string? StrategyCode,
    Guid? RuleVersionPublicId,
    Guid? ConfigSnapshotPublicId,
    decimal? TaxableBase,
    decimal? TaxLiability,
    decimal? TaxWithheld,
    string? CurrencyCode,
    IReadOnlyList<string> Trace,
    string? ErrorCode,
    string? ErrorMessage,
    bool IdempotentReplay);

public interface ITaxConfigurationResolver
{
    Task<ResolvedTaxConfiguration> ResolveAsync(TaxCalculationRequest request, CancellationToken cancellationToken);
}

public interface ITaxableIncomePreparer
{
    Task<TaxableIncomePreparation> PrepareAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        CancellationToken cancellationToken);
}

public interface ITaxStrategy
{
    string StrategyCode { get; }
    bool CanHandle(ResolvedTaxConfiguration config, TaxCalculationRequest request);
    Task<TaxStrategyResult> CalculateAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        TaxableIncomePreparation taxable,
        CancellationToken cancellationToken);
}

public interface ITaxSnapshotStore
{
    Task<(Guid CalculationPublicId, Guid SnapshotPublicId)> PersistAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        TaxableIncomePreparation taxable,
        TaxStrategyResult result,
        string status,
        CancellationToken cancellationToken);

    Task<TaxCalculationOutcome?> FindByIdempotencyAsync(
        long companyId, string idempotencyKey, CancellationToken cancellationToken);
}

public interface ITaxLedger
{
    Task AppendWithholdingAsync(
        TaxCalculationRequest request,
        Guid calculationPublicId,
        TaxStrategyResult result,
        CancellationToken cancellationToken);

    Task<decimal> SumYtdAsync(
        long companyId, long? employeeId, string countryCode, string? taxYear, CancellationToken cancellationToken);
}

public interface ITaxCalculationOrchestrator
{
    Task<TaxCalculationOutcome> CalculateAsync(TaxCalculationRequest request, CancellationToken cancellationToken);
}
