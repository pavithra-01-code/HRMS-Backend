namespace Hrms.Models.Offboarding;

public sealed record ExitFeedbackFormOptionDto(string Id, string Label);

public sealed record ExitFeedbackFormQuestionDto(
    Guid Id,
    Guid QuestionKey,
    string QuestionType,
    string QuestionText,
    bool IsRequired,
    int DisplayOrder,
    IReadOnlyList<ExitFeedbackFormOptionDto> Options,
    int? RatingMin,
    int? RatingMax,
    string? RatingMinLabel,
    string? RatingMaxLabel);

public sealed record ExitFeedbackFormVersionSummaryDto(
    Guid Id,
    int VersionNumber,
    string Status,
    string Name,
    DateTime? PublishedDate,
    DateTime CreatedDate);

public sealed record ExitFeedbackFormListItemDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    int? LatestPublishedVersionNumber,
    int? ActiveDraftVersionNumber,
    DateTime CreatedDate,
    DateTime? ModifiedDate);

public sealed record ExitFeedbackFormDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    ExitFeedbackFormVersionDetailDto? ActiveDraft,
    ExitFeedbackFormVersionDetailDto? LatestPublished,
    IReadOnlyList<ExitFeedbackFormVersionSummaryDto> Versions,
    IReadOnlyList<ExitFeedbackFormHistoryDto> History);

public sealed record ExitFeedbackFormVersionDetailDto(
    Guid Id,
    int VersionNumber,
    string Status,
    string Name,
    string? Description,
    DateTime? PublishedDate,
    IReadOnlyList<ExitFeedbackFormQuestionDto> Questions);

public sealed record ExitFeedbackFormHistoryDto(
    long Id,
    string Action,
    string? FromStatus,
    string? ToStatus,
    string? Remarks,
    DateTime CreatedDate);

public sealed class ExitFeedbackFormQuestionUpsertDto
{
    public Guid? QuestionKey { get; set; }
    public string QuestionType { get; set; } = "ShortText";
    public string QuestionText { get; set; } = string.Empty;
    public bool IsRequired { get; set; } = true;
    public int DisplayOrder { get; set; }
    public List<ExitFeedbackFormOptionDto> Options { get; set; } = [];
    public int? RatingMin { get; set; }
    public int? RatingMax { get; set; }
    public string? RatingMinLabel { get; set; }
    public string? RatingMaxLabel { get; set; }
}

public sealed class UpsertExitFeedbackFormDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<ExitFeedbackFormQuestionUpsertDto> Questions { get; set; } = [];
}

public sealed class ExitFeedbackFormFilterRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SearchTerm { get; set; }
    public string? Status { get; set; }
}
