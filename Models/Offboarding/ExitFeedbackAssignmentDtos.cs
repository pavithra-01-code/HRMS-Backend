namespace Hrms.Models.Offboarding;

public sealed class ExitFeedbackEligibleCaseFilterRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SearchTerm { get; set; }
}

public sealed class ExitFeedbackAssignmentFilterRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SearchTerm { get; set; }
    public string? Status { get; set; }
}

public sealed class AssignExitFeedbackFormDto
{
    public Guid OffboardingId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid FormId { get; set; }
    public Guid FormVersionId { get; set; }
}

public sealed record ExitFeedbackEligibleCaseDto(
    Guid OffboardingId,
    string CaseNumber,
    string Status,
    Guid EmployeeId,
    string EmployeeName,
    string? EmployeeCode,
    DateOnly? LastWorkingDate,
    bool AlreadyAssigned);

public sealed record ExitFeedbackAssignmentListItemDto(
    Guid Id,
    Guid OffboardingId,
    string CaseNumber,
    Guid EmployeeId,
    string EmployeeName,
    string? EmployeeCode,
    Guid FormId,
    string FormName,
    Guid FormVersionId,
    int FormVersionNumber,
    string Status,
    DateTime AssignedAt,
    DateTime? SubmittedAt,
    DateTime? FinalizedAt,
    string? NotifyStatus,
    DateTime? NotifyAttemptedAt);

public sealed record ExitFeedbackAssignmentDetailDto(
    Guid Id,
    Guid OffboardingId,
    string CaseNumber,
    Guid EmployeeId,
    string EmployeeName,
    Guid FormId,
    string FormName,
    Guid FormVersionId,
    int FormVersionNumber,
    string Status,
    DateTime AssignedAt,
    string? NotifyStatus,
    DateTime? NotifyAttemptedAt,
    ExitFeedbackFormVersionDetailDto FormVersion);

public sealed record MyExitFeedbackAssignmentDto(
    Guid Id,
    Guid OffboardingId,
    string CaseNumber,
    string FormName,
    int FormVersionNumber,
    string Status,
    DateTime AssignedAt);

public sealed record MyExitFeedbackAssignmentDetailDto(
    Guid Id,
    Guid OffboardingId,
    string CaseNumber,
    string FormName,
    int FormVersionNumber,
    string Status,
    DateTime AssignedAt,
    ExitFeedbackFormVersionDetailDto FormVersion);
