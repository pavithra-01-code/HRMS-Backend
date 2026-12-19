#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Integration;

public static class TaxPackLegalStatuses
{
    public const string Unvalidated = "Unvalidated";
    public const string EngineeringPreviewOnly = "EngineeringPreviewOnly";
    public const string FinanceReviewed = "FinanceReviewed";
    public const string ApprovedForPilot = "ApprovedForPilot";
}

public static class IntegrationModes
{
    public const string Preview = "Preview";
    public const string Parallel = "Parallel";
    /// <summary>Blocked unless Phase H legal pack + Phase K activation. Never default.</summary>
    public const string Production = "Production";
}

public static class IntegrationRunStatuses
{
    public const string Draft = "Draft";
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Blocked = "Blocked";
}

public static class RolloutLifecycle
{
    public const string NotEligible = "NotEligible";
    public const string ReadinessPending = "ReadinessPending";
    public const string ReadyForUat = "ReadyForUat";
    public const string Uat = "Uat";
    public const string UatApproved = "UatApproved";
    public const string ReadyForPilot = "ReadyForPilot";
    public const string PilotActive = "PilotActive";
    public const string ProductionApproved = "ProductionApproved";
    public const string Activated = "Activated";
    public const string Suspended = "Suspended";
    public const string Deactivated = "Deactivated";
    public const string Rollback = "Rollback";
}

public static class UatSessionStatuses
{
    public const string Draft = "Draft";
    public const string Ready = "Ready";
    public const string Processing = "Processing";
    public const string Calculated = "Calculated";
    public const string ReconciliationPending = "ReconciliationPending";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
}

public sealed record ReadinessItemDto(string Key, string Name, bool Required, bool Passed, string Result, string? FailureReason, string? Remediation);
public sealed record ReadinessResultDto(bool Passed, string TaxPackLegalStatus, IReadOnlyList<ReadinessItemDto> Items);

public sealed record IntegrationRunDto(
    Guid PublicId, long CompanyId, Guid? PayrollRunPublicId, long? PayrollRunId,
    string CountryCode, string? TaxYear, DateOnly PeriodStart, DateOnly PeriodEnd,
    string IntegrationMode, string Status, string TaxPackLegalStatus,
    bool AffectsNetPay, int EmployeeCount, int SuccessCount, int FailureCount,
    string? ErrorCode, string? ErrorMessage, DateTime? StartedDate, DateTime? CompletedDate,
    Guid? RuleVersionPublicId, Guid? ConfigSnapshotPublicId);

public sealed record IntegrationEmployeeDto(
    Guid PublicId, long EmployeeId, string? EmployeeCode, string? EmployeeName,
    decimal? ExistingTdsWithheld, decimal? GlobalTaxableIncome, decimal? GlobalTaxLiability,
    decimal? GlobalTaxWithheld, decimal? DifferenceAmount, string? DifferenceClass,
    string Status, string? ReconciliationStatus, string? StrategyCode,
    Guid? CalculationPublicId, string? ErrorCode, string? ErrorMessage, string? TraceSummary);

public sealed record StartIntegrationRequest(
    Guid? PayrollRunPublicId,
    string CountryCode,
    string IntegrationMode,
    string? TaxYear,
    string? TemplateCode,
    string? JurisdictionCode,
    string IdempotencyKeyPrefix);

public sealed record ActivationDto(
    Guid PublicId, long CompanyId, string CountryCode, string ActivationMode, string LifecycleStatus,
    string TaxPackLegalStatus, bool FeatureWithholdingEnabled, bool ReadinessPassed,
    DateOnly? EffectiveFrom, string? Reason, DateTime CreatedDate, DateTime? ApprovedDate, DateTime? ActivatedDate);

public sealed record UatSessionDto(
    Guid PublicId, long CompanyId, string CountryCode, string? TaxYear,
    Guid? PayrollRunPublicId, Guid? IntegrationRunPublicId, string Status,
    string? Notes, DateTime CreatedDate, DateTime? ApprovedDate, DateTime? CompletedDate);

public sealed record MonitoringDashboardDto(
    int IntegrationRuns, int CompletedRuns, int FailedRuns, int ParallelRuns,
    int UatSessions, int UatApproved, int Activations, int Activated,
    int Suspended, int BlockedByLegalPack);

public sealed record DifferenceClassResult(string Class, string Reason);
