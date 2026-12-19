namespace Hrms.Models.Offboarding;

public sealed record OffboardingApproverSettingsDto(
    Guid Id,
    bool ParallelApprovalEnabled,
    string ApprovalMode,
    string DepartmentHeadAssignmentMethod,
    bool ReportingManagerMandatory,
    bool DepartmentHeadMandatory,
    bool HrApprovalMandatory,
    string OverallApprovalRule,
    string RejectionRule,
    string ReturnRule,
    string DuplicateApproverPolicy,
    bool EnableApprovalReminders,
    int FirstReminderAfterHours,
    int RepeatReminderIntervalHours,
    int MaximumReminderCount,
    bool EscalateToBackup,
    bool EscalateToHrOrSuperAdmin,
    bool NotifyInApp,
    bool NotifyEmail,
    int ConfigurationVersion,
    DateTime? ModifiedDate,
    string? ModifiedByName);

public sealed class SaveOffboardingApproverSettingsDto
{
    public bool ParallelApprovalEnabled { get; set; } = true;
    public string DepartmentHeadAssignmentMethod { get; set; } = "DepartmentWise";
    public bool EnableApprovalReminders { get; set; }
    public int FirstReminderAfterHours { get; set; } = 24;
    public int RepeatReminderIntervalHours { get; set; } = 48;
    public int MaximumReminderCount { get; set; } = 3;
    public bool EscalateToBackup { get; set; } = true;
    public bool EscalateToHrOrSuperAdmin { get; set; } = true;
    public bool NotifyInApp { get; set; } = true;
    public bool NotifyEmail { get; set; } = true;
}

public sealed record ApproverMappingEmployeeDto(
    Guid Id,
    string EmployeeCode,
    string Name,
    string? Designation);

public sealed record DeptHeadMappingDto(
    Guid Id,
    Guid DepartmentId,
    string DepartmentName,
    Guid PrimaryApproverId,
    string PrimaryApproverName,
    string PrimaryEmployeeCode,
    string? PrimaryDesignation,
    Guid? BackupApproverId,
    string? BackupApproverName,
    string? BackupEmployeeCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    string? Remarks);

public sealed class SaveDeptHeadMappingDto
{
    public Guid DepartmentId { get; set; }
    public Guid PrimaryApproverId { get; set; }
    public Guid? BackupApproverId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Active";
    public string? Remarks { get; set; }
}

public sealed record HrApproverMappingDto(
    Guid Id,
    string CoverageType,
    Guid? DepartmentId,
    string? DepartmentName,
    Guid? EntityId,
    string? EntityName,
    Guid PrimaryApproverId,
    string PrimaryApproverName,
    string PrimaryEmployeeCode,
    string? PrimaryDesignation,
    Guid? BackupApproverId,
    string? BackupApproverName,
    string? BackupEmployeeCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    string? Remarks);

public sealed class SaveHrApproverMappingDto
{
    public string CoverageType { get; set; } = "AllDepartments";
    public Guid? DepartmentId { get; set; }
    public Guid? EntityId { get; set; }
    public Guid PrimaryApproverId { get; set; }
    public Guid? BackupApproverId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Active";
    public string? Remarks { get; set; }
}

public sealed record ApproverValidationIssueDto(
    string Category,
    string Severity,
    string Code,
    string Message,
    string? DepartmentName = null,
    Guid? DepartmentId = null);

public sealed record ApproverValidationSummaryDto(
    int TotalDepartments,
    int FullyConfiguredDepartments,
    int IncompleteDepartments,
    int ConfigurationConflicts,
    int EligibleApprovalMappings,
    IReadOnlyList<ApproverValidationIssueDto> Issues);

public sealed record ApproverConfigLookupsDto(
    IReadOnlyList<ApproverLookupItemDto> Departments,
    IReadOnlyList<ApproverMappingEmployeeDto> Employees,
    IReadOnlyList<ApproverLookupItemDto> Companies);

public sealed record ApproverLookupItemDto(Guid Id, string Name, string? Code = null);

public sealed record ApproverRoleCardDto(
    string Role,
    string Title,
    string ApproverSource,
    string AssignmentMode,
    string Description);

public sealed class ApproverConfigRemarksDto
{
    public string? Remarks { get; set; }
}
