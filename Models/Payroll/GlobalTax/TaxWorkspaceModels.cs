#nullable enable
namespace Hrms.Models.Payroll.GlobalTax;

public static class TaxWorkspaceScreens
{
    public static readonly string[] Configuration =
    [
        "CountryRules", "TaxTemplates", "GovernmentUpdates", "TaxMapping", "Assignments", "AuditTrail"
    ];

    public static readonly string[] Setup =
    [
        "CountryTaxIdentity", "Applicability", "TaxableEarnings", "CalculationMethod",
        "TaxBandsRates", "ReliefsDeclaration", "PayrollFrequency", "ComplianceReporting", "VersionAudit"
    ];

    public static bool IsKnown(string screenKey) =>
        Configuration.Contains(screenKey, StringComparer.OrdinalIgnoreCase)
        || Setup.Contains(screenKey, StringComparer.OrdinalIgnoreCase);

    public static string ModuleOf(string screenKey) =>
        Configuration.Contains(screenKey, StringComparer.OrdinalIgnoreCase) ? "Configuration" : "Setup";
}

public sealed record TaxConfigListQuery(
    string ScreenKey,
    string? Search = null,
    string? CountryCode = null,
    string? Status = null,
    string? TaxSystemCode = null,
    string? TemplateCode = null,
    int Page = 1,
    int PageSize = 10);

public sealed record TaxConfigRecordDto(
    Guid PublicId,
    string Module,
    string ScreenKey,
    string? CountryCode,
    string? TaxSystemCode,
    string? TemplateCode,
    string Name,
    string? Code,
    string Status,
    string? VersionLabel,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsSystem,
    object? Payload,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    Guid? RuleVersionPublicId = null,
    string? ContentHash = null);

public sealed record TaxConfigWriteDto(
    string ScreenKey,
    string Name,
    string? Code,
    string? CountryCode,
    string? TaxSystemCode,
    string? TemplateCode,
    string Status,
    string? VersionLabel,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsSystem,
    object? Payload,
    Guid? RuleVersionPublicId = null);

public sealed record TaxConfigPageDto(
    IReadOnlyList<TaxConfigRecordDto> Items,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyDictionary<string, int> Summary);

public sealed record TaxAuditEventDto(
    Guid PublicId,
    string Module,
    string ScreenKey,
    Guid? RecordPublicId,
    string Action,
    string? CountryCode,
    string? TemplateCode,
    string? PreviousJson,
    string? NewJson,
    long? ChangedBy,
    DateTime ChangedDate,
    string? ApprovalStatus,
    string? Notes);

public sealed record TaxRuleVersionDto(
    Guid PublicId,
    string CountryCode,
    string TemplateCode,
    string? TaxYear,
    string VersionNumber,
    string Status,
    DateTime CreatedDate,
    long? CreatedBy,
    long? SubmittedBy,
    DateTime? SubmittedDate,
    long? ReviewedBy,
    DateTime? ReviewedDate,
    long? ApprovedBy,
    DateTime? ApprovedDate,
    long? PublishedBy,
    DateTime? PublishedDate,
    long? RejectedBy,
    DateTime? RejectedDate,
    string? RejectionReason,
    Guid? ParentVersionPublicId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? ChangeSummary,
    Guid? SnapshotPublicId = null,
    string? SnapshotHash = null);

public sealed record TaxPublishedConfigurationSnapshotDto(
    Guid PublicId,
    Guid RuleVersionPublicId,
    string CountryCode,
    string TemplateCode,
    string? TaxYear,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string BundleHash,
    DateTime PublishedDate,
    long? PublishedBy,
    object? Bundle);

public sealed record TaxRuleVersionCreateDto(
    string CountryCode,
    string TemplateCode,
    string VersionNumber,
    string? TaxYear = null,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null,
    string? ChangeSummary = null,
    Guid? ParentVersionPublicId = null);

public sealed record TaxVersionTransitionRequest(string? Reason = null);

public sealed record TaxVersionHistoryItemDto(
    Guid PublicId,
    string Action,
    string? PreviousStatus,
    string? NewStatus,
    long? ChangedBy,
    DateTime ChangedDate,
    string? Notes,
    string? ApprovalStatus);
