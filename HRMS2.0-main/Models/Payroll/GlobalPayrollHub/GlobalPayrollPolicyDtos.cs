#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollPolicySummaryDto(
    int TotalPolicies,
    int DraftPolicies,
    int PublishedPolicies,
    int ActivePolicies);

public sealed record GlobalPayrollPolicyListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    string? PayrollFrequency,
    string? ProrationRule,
    string? LopRule,
    string? RoundingRule,
    DateOnly? EffectiveFrom,
    DateTime? LastUpdated);

public sealed record GlobalPayrollPolicyVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    string? PolicyJson,
    string? PayrollFrequency,
    string? ProrationRule,
    string? LopRule,
    string? RoundingRule,
    string? OvertimeRule,
    string? HolidayPayRule,
    string? ArrearsRule,
    string? NegativeNetHandling,
    string? DeductionPriority,
    int? CutoffDay,
    string? ApprovalWorkflow,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ModifiedDate,
    long? ModifiedBy,
    DateTime? PublishedDate,
    long? PublishedBy);

public sealed record GlobalPayrollPolicyActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollPolicyDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    GlobalPayrollPolicyVersionDto? CurrentVersion,
    IReadOnlyList<GlobalPayrollPolicyVersionDto> Versions,
    IReadOnlyList<GlobalPayrollPolicyActivityDto> Activities);

public sealed class SaveGlobalPayrollPolicyDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string Status { get; set; } = "Draft";
    public string? PolicyJson { get; set; }
    public string? PayrollFrequency { get; set; }
    public string? ProrationRule { get; set; }
    public string? LopRule { get; set; }
    public string? RoundingRule { get; set; }
    public string? OvertimeRule { get; set; }
    public string? HolidayPayRule { get; set; }
    public string? ArrearsRule { get; set; }
    public string? NegativeNetHandling { get; set; }
    public string? DeductionPriority { get; set; }
    public int? CutoffDay { get; set; }
    public string? ApprovalWorkflow { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

public sealed class CreatePayrollPolicyVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class ValidatePayrollPolicyDto
{
    public Guid? Id { get; set; }
    public string? CountryCode { get; set; }
    public string? PolicyJson { get; set; }
    public string? PayrollFrequency { get; set; }
    public string? ProrationRule { get; set; }
    public string? LopRule { get; set; }
    public string? RoundingRule { get; set; }
    public string? NegativeNetHandling { get; set; }
    public int? CutoffDay { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed record GlobalPayrollPolicyValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);
