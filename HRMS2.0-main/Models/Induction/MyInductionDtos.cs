namespace Hrms.Models.Induction;

public sealed record MyInductionDto(
    bool HasProgram,
    string? ChecklistNumber,
    string Program,
    string EventType,
    string Status,
    string DepartmentName,
    string DesignationName,
    DateOnly? DueDate,
    int MandatoryDone,
    int MandatoryTotal,
    int CompletedItems,
    int TotalItems,
    string StageSummary,
    IReadOnlyList<InductionStageDto> Stages,
    IReadOnlyList<InductionTaskDto> MyTasks,
    IReadOnlyList<string> ItemStatuses);

public sealed record InductionStageDto(
    string Key,
    string Label,
    int Number,
    int Resolved,
    int Total,
    string State,
    int Percent);

public sealed record InductionTaskDto(
    Guid Id,
    string ItemCode,
    string TaskName,
    string Stage,
    string StageLabel,
    DateOnly? DueDate,
    string Status,
    string DisplayStatus,
    bool IsMandatory,
    bool RequiresEvidence,
    bool HasEvidence,
    bool IsResolved,
    bool CanUpdate);

public sealed record UpdateInductionItemStatusDto(string Status, string? Remarks);
