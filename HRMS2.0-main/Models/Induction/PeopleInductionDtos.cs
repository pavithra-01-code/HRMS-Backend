using Hrms.Models.Common;

namespace Hrms.Models.Induction;

public sealed record PeopleInductionAccessDto(
    bool CanCreate,
    bool CanManageTemplates,
    bool CanManageItems,
    bool CanComplete,
    bool CanCancel,
    bool CanReopen,
    bool CanViewReports,
    bool CanExport);

public sealed record PeopleInductionLookupItemDto(Guid Id, string Name, string? Extra = null);

public sealed record PeopleInductionLookupsDto(
    IReadOnlyList<PeopleInductionLookupItemDto> Employees,
    IReadOnlyList<PeopleInductionLookupItemDto> Owners,
    IReadOnlyList<PeopleInductionLookupItemDto> Departments,
    IReadOnlyList<PeopleInductionLookupItemDto> Designations,
    IReadOnlyList<PeopleInductionLookupItemDto> Templates,
    IReadOnlyList<string> EmploymentTypes,
    IReadOnlyList<string> TaskTypes,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> LinkedModules,
    IReadOnlyList<string> ChecklistStatuses,
    IReadOnlyList<string> ItemStatuses,
    IReadOnlyList<string> ReportTypes);

public sealed record PeopleInductionKpiDto(
    int TotalActive,
    int InProgress,
    int WaitingForVerification,
    int Overdue,
    int MandatoryPending,
    int Completed,
    int CompletedThisMonth);

public sealed class PeopleInductionFilterRequest : PagedRequest
{
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? EventType { get; set; }
    public string? Status { get; set; }
    public bool? OverdueOnly { get; set; }
    public bool? MandatoryPendingOnly { get; set; }
    public bool? IsActive { get; set; }
    public string? ReportType { get; set; }
}

public sealed record PeopleInductionTemplateListDto(
    Guid Id,
    string TemplateCode,
    string TemplateName,
    string EventType,
    string ProgramLabel,
    string Scope,
    Guid? DepartmentId,
    Guid? DesignationId,
    string? EmploymentType,
    int ItemCount,
    int MandatoryItemCount,
    bool IsDefault,
    bool IsActive);

public sealed record PeopleInductionTemplateItemDto(
    Guid Id,
    string ItemCode,
    string TaskName,
    string? Description,
    string Stage,
    string TaskType,
    string Category,
    string AssignedRole,
    int DueOffsetDays,
    int SortOrder,
    bool IsMandatory,
    bool RequiresEvidence,
    bool RequiresVerification,
    string? LinkedModule);

public sealed record PeopleInductionTemplateDetailDto(
    Guid Id,
    string TemplateCode,
    string TemplateName,
    string? Description,
    string EventType,
    Guid? DepartmentId,
    Guid? DesignationId,
    string? EmploymentType,
    bool IsDefault,
    bool IsActive,
    IReadOnlyList<PeopleInductionTemplateItemDto> Items);

public class CreatePeopleInductionTemplateItemDto
{
    public string? ItemCode { get; set; }
    public string TaskName { get; set; } = "";
    public string? Description { get; set; }
    public string Stage { get; set; } = "FirstDay";
    public string TaskType { get; set; } = "Activity";
    public string Category { get; set; } = "HR";
    public string AssignedRole { get; set; } = "HR";
    public int DueOffsetDays { get; set; }
    public int SortOrder { get; set; }
    public bool IsMandatory { get; set; } = true;
    public bool RequiresEvidence { get; set; }
    public bool RequiresVerification { get; set; }
    public string? LinkedModule { get; set; }
}

public class CreatePeopleInductionTemplateDto
{
    public string TemplateName { get; set; } = "";
    public string EventType { get; set; } = "NewJoiner";
    public string? Description { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public string? EmploymentType { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public List<CreatePeopleInductionTemplateItemDto> Items { get; set; } = [];
}

public class UpdatePeopleInductionTemplateDto : CreatePeopleInductionTemplateDto;

public sealed record PeopleInductionListDto(
    Guid Id,
    string ChecklistNumber,
    string EventType,
    string ProgramLabel,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    string? TemplateName,
    DateOnly StartDate,
    DateOnly? DueDate,
    string Status,
    int TotalItems,
    int CompletedItems,
    int MandatoryPendingCount,
    int ProgressPercent,
    bool IsOverdue,
    DateTime? CompletedDate,
    int DelayDays);

public sealed record PeopleInductionStageDto(
    string Key,
    string Label,
    int Index,
    int Resolved,
    int Total,
    string State,
    int Percent);

public sealed record PeopleInductionItemDto(
    Guid Id,
    string ItemCode,
    string TaskName,
    string? Description,
    string Stage,
    string StageLabel,
    string TaskType,
    string Category,
    string AssignedRole,
    Guid? AssignedToUserId,
    string? AssignedName,
    DateOnly? DueDate,
    string Status,
    string DisplayStatus,
    string Priority,
    bool IsMandatory,
    bool RequiresEvidence,
    bool RequiresVerification,
    string VerificationStatus,
    bool HasEvidence,
    bool CanComplete,
    bool CanVerify);

public sealed record PeopleInductionHistoryDto(
    long Id,
    string Action,
    string? PreviousStatus,
    string? NewStatus,
    string? Remarks,
    DateTime ActionDate,
    string? ActorName);

public sealed record PeopleInductionDetailDto(
    Guid Id,
    string ChecklistNumber,
    string EventType,
    string ProgramLabel,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    string DesignationName,
    string? TemplateName,
    DateOnly StartDate,
    DateOnly? DueDate,
    string Status,
    string? Remarks,
    int MandatoryDone,
    int MandatoryTotal,
    int CompletedItems,
    int TotalItems,
    bool CanAddTask,
    bool CanGenerate,
    bool CanComplete,
    bool CanCancel,
    bool CanReopen,
    IReadOnlyList<PeopleInductionStageDto> Stages,
    IReadOnlyList<PeopleInductionItemDto> Items,
    IReadOnlyList<PeopleInductionHistoryDto> History);

public sealed class CreatePeopleInductionChecklistDto
{
    public Guid EmployeeId { get; set; }
    public string EventType { get; set; } = "NewJoiner";
    public Guid? TemplateId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string? Remarks { get; set; }
    public bool GenerateItems { get; set; } = true;
}

public class CreatePeopleInductionItemDto
{
    public string TaskName { get; set; } = "";
    public string? Description { get; set; }
    public string Stage { get; set; } = "FirstDay";
    public string TaskType { get; set; } = "Activity";
    public string Category { get; set; } = "HR";
    public string AssignedRole { get; set; } = "HR";
    public Guid? AssignedToUserId { get; set; }
    public DateOnly? DueDate { get; set; }
    public string Priority { get; set; } = "Medium";
    public bool IsMandatory { get; set; } = true;
    public bool RequiresEvidence { get; set; }
    public bool RequiresVerification { get; set; }
    public string? LinkedModule { get; set; }
}

public sealed class UpdatePeopleInductionItemDto : CreatePeopleInductionItemDto
{
    public string? Status { get; set; }
}

public sealed class PeopleInductionRemarksDto
{
    public string? Remarks { get; set; }
}

public sealed class UpdatePeopleInductionItemStatusDto
{
    public string Status { get; set; } = "";
    public string? Remarks { get; set; }
}

public sealed class VerifyPeopleInductionItemDto
{
    public string VerificationStatus { get; set; } = "Verified";
    public string? Remarks { get; set; }
}

public sealed record PeopleInductionReportRowDto(
    Guid? Id,
    string ChecklistNumber,
    string EmployeeOrGroup,
    string DepartmentName,
    string? TemplateName,
    string Status,
    DateOnly? DueDate,
    DateTime? CompletedDate,
    int ProgressPercent,
    int DelayDays);
