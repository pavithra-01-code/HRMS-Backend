namespace Hrms.Models.Employees;

public sealed class WorkforceLifecycleFilterRequest
{
    public string? SearchTerm { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
}

public sealed record WorkforceLookupOptionDto(Guid Id, string Name, string Code);

public sealed record WorkforceOnboardingLookupsDto(
    IReadOnlyList<WorkforceLookupOptionDto> Employees,
    IReadOnlyList<string> Statuses);

public sealed record WorkforceOnboardingKpiDto(
    int Total,
    int InProgress,
    int Completed,
    int Cancelled,
    int CompletedMonth);

public sealed record WorkforceOnboardingRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string? Offer,
    DateOnly StartDate,
    string Status,
    int ChecklistDone,
    int ChecklistTotal,
    DateTime? CompletedDate,
    bool CanComplete,
    bool CanCancel);

public sealed record WorkforceOnboardingBoardDto(
    WorkforceOnboardingKpiDto Kpis,
    IReadOnlyList<WorkforceOnboardingRowDto> Items);

public sealed record InitiateOnboardingDto(Guid EmployeeId, DateOnly StartDate);

public sealed record WorkforceOffboardingLookupsDto(
    IReadOnlyList<WorkforceLookupOptionDto> Employees,
    IReadOnlyList<string> Types,
    IReadOnlyList<string> Statuses);

public sealed record WorkforceOffboardingKpiDto(
    int OpenCases,
    int PendingApproval,
    int InNotice,
    int ExitInProgress,
    int LwdOverdue,
    int CompletedMonth);

public sealed record WorkforceOffboardingRowDto(
    Guid Id,
    string CaseNumber,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string SeparationType,
    DateOnly? LastWorkingDate,
    string Status,
    string NextAction,
    int OpenAssets,
    string? Reason,
    string? Details);

public sealed record WorkforceOffboardingBoardDto(
    WorkforceOffboardingKpiDto Kpis,
    IReadOnlyList<WorkforceOffboardingRowDto> Items);

public sealed record InitiateOffboardingDto(
    Guid EmployeeId,
    string SeparationType,
    DateOnly EffectiveDate,
    DateOnly? LastWorkingDate,
    string? Reason,
    string? Details);
