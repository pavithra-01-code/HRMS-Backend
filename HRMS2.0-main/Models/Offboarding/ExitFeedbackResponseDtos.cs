using System.Text.Json;

namespace Hrms.Models.Offboarding;

public sealed class ExitFeedbackAnswerDto
{
    public Guid QuestionId { get; set; }
    public JsonElement? Value { get; set; }
}

public sealed class ExitFeedbackResponsesDocument
{
    public List<ExitFeedbackAnswerDto> Answers { get; set; } = [];
}

public sealed class SaveExitFeedbackDraftDto
{
    public List<ExitFeedbackAnswerDto> Answers { get; set; } = [];
}

public sealed class SubmitExitFeedbackDto
{
    public List<ExitFeedbackAnswerDto> Answers { get; set; } = [];
}

public sealed class SaveExitFeedbackHrNotesDto
{
    public string? InternalHrNotes { get; set; }
}

public sealed record MyExitFeedbackWorkspaceDto(
    Guid Id,
    Guid OffboardingId,
    string CaseNumber,
    string FormName,
    int FormVersionNumber,
    string Status,
    DateTime AssignedAt,
    DateTime? SubmittedAt,
    DateTime? FinalizedAt,
    ExitFeedbackFormVersionDetailDto FormVersion,
    IReadOnlyList<ExitFeedbackAnswerDto> Answers);

public sealed record ExitFeedbackHrReviewDto(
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
    string? InternalHrNotes,
    ExitFeedbackFormVersionDetailDto FormVersion,
    IReadOnlyList<ExitFeedbackAnswerDto> Answers);
