namespace Hrms.Models.Offboarding;

public sealed record ParallelApprovalSlotDto(
    Guid Id,
    string Role,
    string RoleLabel,
    Guid? ApproverEmployeeId,
    string? ApproverName,
    string Status,
    string? Remarks,
    DateTime? DecisionAt,
    DateTime AssignedAt);

public sealed record ParallelApprovalSummaryDto(
    string OverallStatus,
    int ApprovedCount,
    int RequiredCount,
    string ProgressLabel,
    IReadOnlyList<ParallelApprovalSlotDto> Slots);

public sealed record ParallelApprovalDecisionDto(
    string Decision,
    string? Remarks);

public sealed record ParallelApprovalReassignDto(
    string Role,
    Guid ApproverEmployeeId,
    string Remarks);
