using System.Text.Json;

namespace Hrms.Models.Onboarding;

public static class CandOnboardPortalSteps
{
    public const string Personal = "personal";
    public const string Documents = "documents";
    public const string Policies = "policies";
    public const string Quiz = "quiz";
    public const string Video = "video";
    public const string Photo = "photo";
    public const string Esign = "esign";
    public const string Review = "review";

    public static readonly string[] Default =
    [
        Personal, Documents, Policies, Quiz, Video, Photo, Esign, Review
    ];

    public static readonly HashSet<string> Accessible =
    [
        CandOnboardStatuses.InvitationSent,
        CandOnboardStatuses.InvitationOpened,
        CandOnboardStatuses.InProgress,
        CandOnboardStatuses.CorrectionRequired
    ];
}

public static class CandOnboardSpecialDocumentTypes
{
    public const string CandidatePhoto = "Candidate Photo";
    public const string CandidateEsign = "Candidate eSign";
    public const string Signature = "Signature";
    public const string EducationPrefix = "Education Certificate/";
    public const string ExperiencePrefix = "Experience Certificate/";
    public const string AadhaarCopy = "Aadhaar Copy";
    public const string PanCopy = "PAN Copy";
    public const string TrnCopy = "TRN Copy";
    public const string PassportCopy = "Passport Copy";
    public const string UanCopy = "UAN Copy";
    public const string VisaCopy = "Visa Copy";
}

public sealed class SaveCandOnboardProfileDto
{
    public JsonElement Profile { get; set; }
    public string? CurrentStep { get; set; }
    public string? PersonalSection { get; set; }
}

public sealed class AcknowledgeCandOnboardPolicyDto
{
    public Guid PolicyGuid { get; set; }
    public string AcceptedName { get; set; } = string.Empty;
}

public sealed class SubmitCandOnboardQuizAnswerDto
{
    public string QuestionId { get; set; } = string.Empty;
    public string OptionId { get; set; } = string.Empty;
}

public sealed class SubmitCandOnboardQuizAttemptDto
{
    public Guid? QuizGuid { get; set; }
    public List<SubmitCandOnboardQuizAnswerDto> Answers { get; set; } = [];
}

public sealed class SaveCandOnboardVideoProgressDto
{
    public Guid VideoGuid { get; set; }
    public decimal WatchedPercent { get; set; }
    public int LastPositionSeconds { get; set; }
    public int DurationSeconds { get; set; }
}

public sealed class CandOnboardFinalSubmitDto
{
    public string? Remarks { get; set; }
    public bool AcknowledgementConfirmed { get; set; }
}

public sealed class CandOnboardTokenValidationDto
{
    public bool IsValid { get; set; }
    public string? Reason { get; set; }
    public Guid? InvitationId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Status { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

public sealed class CandOnboardPortalProgressDto
{
    public string CurrentStep { get; set; } = CandOnboardPortalSteps.Personal;
    public string PersonalSection { get; set; } = "personal";
    public bool PersonalComplete { get; set; }
    public bool DocumentsComplete { get; set; }
    public bool PoliciesComplete { get; set; }
    public bool QuizComplete { get; set; }
    public bool VideoComplete { get; set; }
    public bool PhotoComplete { get; set; }
    public bool EsignComplete { get; set; }
    public bool ReviewComplete { get; set; }
    public int Percent { get; set; }
}

public sealed class CandOnboardPortalPolicyDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;
    public int PolicyVersion { get; set; }
    public bool IsMandatory { get; set; }
    public bool IsAcknowledged { get; set; }
    public string? AcceptedName { get; set; }
}

public sealed class CandOnboardPortalVideoDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string YoutubeUrl { get; set; } = string.Empty;
    public string YoutubeVideoId { get; set; } = string.Empty;
    public int RequiredWatchPercent { get; set; }
    public decimal WatchedPercent { get; set; }
    public bool IsCompleted { get; set; }
}

public sealed class CandOnboardPortalQuizQuestionDto
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public List<CandOnboardQuizOptionDto> Options { get; set; } = [];
    public decimal Points { get; set; } = 1m;
}

public sealed class CandOnboardPortalQuizDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public decimal PassingPercent { get; set; }
    public int MaxAttempts { get; set; }
    public int AttemptsUsed { get; set; }
    public int AttemptsRemaining { get; set; }
    public bool QuizComplete { get; set; }
    public bool IsLocked { get; set; }
    public bool ShowScore { get; set; }
    public List<CandOnboardPortalQuizQuestionDto> Questions { get; set; } = [];
    public List<CandOnboardQuizAttemptDto> Attempts { get; set; } = [];
}

public sealed class CandOnboardQuizAttemptResultDto
{
    public CandOnboardQuizAttemptDto Attempt { get; set; } = new(Guid.Empty, Guid.Empty, 0, 0, 0, false, null);
    public bool QuizComplete { get; set; }
    public int AttemptsRemaining { get; set; }
    public bool IsLocked { get; set; }
    public CandOnboardPortalSessionDto Session { get; set; } = new();
}

public sealed class CandOnboardPortalSessionDto
{
    public Guid InvitationId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PersonalEmail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string? TemplateName { get; set; }
    public bool ReadOnly { get; set; }
    public List<string> Steps { get; set; } = [];
    public List<string> RequiredDocumentTypes { get; set; } = [];
    public object? Profile { get; set; }
    public CandOnboardPortalProgressDto Progress { get; set; } = new();
    public List<CandOnboardDocumentDto> Documents { get; set; } = [];
    public List<CandOnboardPortalPolicyDto> Policies { get; set; } = [];
    public List<CandOnboardPortalVideoDto> Videos { get; set; } = [];
    public CandOnboardPortalQuizDto? Quiz { get; set; }
    public string? ReviewerRemarks { get; set; }
}
