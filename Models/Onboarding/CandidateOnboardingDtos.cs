namespace Hrms.Models.Onboarding;

public static class CandOnboardStatuses
{
    public const string Draft = "Draft";
    public const string InvitationSent = "InvitationSent";
    public const string InvitationOpened = "InvitationOpened";
    public const string InProgress = "InProgress";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string CorrectionRequired = "CorrectionRequired";
    public const string Resubmitted = "Resubmitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string ConvertedToEmployee = "ConvertedToEmployee";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";

    public static readonly string[] All =
    [
        Draft, InvitationSent, InvitationOpened, InProgress, Submitted, UnderReview,
        CorrectionRequired, Resubmitted, Approved, Rejected, ConvertedToEmployee, Cancelled, Expired
    ];

    public static readonly HashSet<string> ActiveEmail =
    [
        Draft, InvitationSent, InvitationOpened, InProgress, Submitted, UnderReview,
        CorrectionRequired, Resubmitted, Approved
    ];

    public static readonly HashSet<string> Reviewable = [Submitted, UnderReview, Resubmitted];
}

public sealed class CandOnboardInvitationFilterRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SearchTerm { get; set; }
    public string? Status { get; set; }
}

public sealed class CreateCandOnboardInvitationDto
{
    public Guid? TemplateId { get; set; }
    public Guid? TemplateGuid { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PersonalEmail { get; set; } = string.Empty;
    public int? ExpiresInDays { get; set; }
    public string? Remarks { get; set; }
    public bool SendImmediately { get; set; }
}

/// <summary>Accepted ATS offer eligible for onboarding invitation import.</summary>
public sealed record EligibleAcceptedCandidateDto(
    Guid OfferId,
    string OfferNumber,
    Guid CandidateId,
    string CandidateName,
    string? CandidateCode,
    string Email,
    string? Phone,
    Guid? JobApplicationId,
    string? JobCode,
    string? Designation,
    string? Department,
    DateTime? OfferAcceptedAt,
    DateOnly? ProposedJoinDate,
    string OnboardingStatus);

public sealed class CreateInvitationFromOfferDto
{
    public Guid OfferId { get; set; }
    public Guid? TemplateId { get; set; }
    public Guid? TemplateGuid { get; set; }
    public int? ExpiresInDays { get; set; }
    public string? Remarks { get; set; }
    public bool SendImmediately { get; set; }
}

public sealed class CandOnboardRemarksDto
{
    public string? Remarks { get; set; }
}

public sealed class ConvertCandidateDto
{
    public string? EmployeeCode { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid DesignationId { get; set; }
    public DateOnly JoinDate { get; set; }
    public Guid ShiftId { get; set; }
    public string? WorkEmail { get; set; }
    public Guid? ReportingManagerId { get; set; }
}

public sealed record ConvertCandidateResultDto(Guid InvitationId, Guid EmployeeId, string? EmployeeCode, bool AlreadyConverted, bool EmailSent = false);

public sealed record CandOnboardAccessDto(bool CanCreate, bool CanEdit, bool CanReview, bool CanConvert, bool CanManageTemplates);

public sealed record CandCompanyDto(
    Guid Id,
    string Name,
    string Code,
    string? LocationDisplay,
    string? Country,
    string? City,
    string? State,
    string? AddressLine1,
    string? PostalCode);

public sealed record CandLookupItemDto(
    Guid Id,
    string Name,
    Guid? OrganizationId,
    bool IsLead = false,
    string? Email = null);

public sealed record CandOnboardLookupsDto(
    IReadOnlyList<CandCompanyDto> Companies,
    IReadOnlyList<CandLookupItemDto> Departments,
    IReadOnlyList<CandLookupItemDto> Designations,
    IReadOnlyList<CandLookupItemDto> Shifts,
    IReadOnlyList<CandLookupItemDto> Locations,
    IReadOnlyList<CandLookupItemDto> Managers);

public sealed record CandOnboardInvitationListDto(
    Guid Id,
    Guid? TemplateId,
    string? TemplateName,
    string FirstName,
    string LastName,
    string PersonalEmail,
    string Status,
    DateTime ExpiresAt,
    DateTime? SubmittedAt,
    DateTime CreatedDate);

public sealed record CandOnboardDocumentDto(
    Guid Id,
    string DocumentType,
    string FileName,
    string? FileUrl,
    string? ContentType,
    long? FileSizeBytes,
    string Status);

public sealed record CandOnboardPolicyAckDto(Guid Id, Guid PolicyGuid, int PolicyVersion, string AcceptedName, DateTime AcceptedAt);

public sealed record CandOnboardQuizAttemptDto(
    Guid Id,
    Guid QuizGuid,
    int AttemptNumber,
    decimal Score,
    decimal Percent,
    bool Passed,
    DateTime? CompletedAt);

public sealed record CandOnboardAuditDto(long Id, string Action, string? OldStatus, string? NewStatus, string? Remarks, DateTime CreatedDate);

public sealed class CandOnboardInvitationDto
{
    public Guid Id { get; set; }
    public Guid? TemplateId { get; set; }
    public string? TemplateName { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PersonalEmail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string? Remarks { get; set; }
    public string? ReviewerRemarks { get; set; }
    public object? Profile { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public Guid? ConvertedEmployeeGuid { get; set; }
    public string? ConvertedEmployeeCode { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public List<CandOnboardDocumentDto> Documents { get; set; } = [];
    public List<CandOnboardPolicyAckDto> PolicyAcknowledgements { get; set; } = [];
    public List<CandOnboardQuizAttemptDto> QuizAttempts { get; set; } = [];
    public List<CandOnboardAuditDto> AuditTrail { get; set; } = [];
}

public sealed class CandOnboardSendResultDto
{
    public CandOnboardInvitationDto Invitation { get; set; } = new();
    public string? AccessToken { get; set; }
    public string? PortalUrl { get; set; }
}

public sealed class CandOnboardQuizQuestionDto
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public List<CandOnboardQuizOptionDto> Options { get; set; } = [];
    public string? CorrectOptionId { get; set; }
    public decimal Points { get; set; } = 1m;
}

public sealed class CandOnboardQuizOptionDto
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}

public sealed class CandOnboardPolicyDto
{
    public Guid Id { get; set; }
    public Guid? OrganizationCompanyGuid { get; set; }
    public string? OrganizationCompanyName { get; set; }
    public string? OrganizationCompanyCode { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public int PolicyVersion { get; set; }
    public bool IsMandatory { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
}

public class CreateCandOnboardPolicyDto
{
    public Guid? OrganizationCompanyGuid { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public bool IsMandatory { get; set; } = true;
    public int DisplayOrder { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public sealed class CreateCandOnboardPolicySectionDto
{
    public string Title { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;
}

public sealed class CreateCandOnboardPolicyBatchDto
{
    public Guid? OrganizationCompanyGuid { get; set; }
    public string? Category { get; set; }
    public bool IsMandatory { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int StartingDisplayOrder { get; set; } = 1;
    public List<CreateCandOnboardPolicySectionDto> Sections { get; set; } = [];
}

public sealed class UpdateCandOnboardPolicyDto : CreateCandOnboardPolicyDto
{
    public Guid Id { get; set; }
    public bool IncrementVersion { get; set; } = true;
}

public sealed class CandOnboardQuizDto
{
    public Guid Id { get; set; }
    public Guid? OrganizationCompanyGuid { get; set; }
    public string? OrganizationCompanyName { get; set; }
    public string? OrganizationCompanyCode { get; set; }
    public Guid? PolicyGuid { get; set; }
    public string? PolicyTitle { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public decimal PassingPercent { get; set; }
    public int MaxAttempts { get; set; }
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public bool ShowScore { get; set; }
    public bool ShowAnswers { get; set; }
    public bool IsActive { get; set; } = true;
    public List<CandOnboardQuizQuestionDto> Questions { get; set; } = [];
}

public class CreateCandOnboardQuizDto
{
    public Guid? OrganizationCompanyGuid { get; set; }
    public Guid? PolicyGuid { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public decimal PassingPercent { get; set; } = 70m;
    public int MaxAttempts { get; set; } = 3;
    public bool ShuffleQuestions { get; set; } = true;
    public bool ShuffleOptions { get; set; } = true;
    public bool ShowScore { get; set; } = true;
    public bool ShowAnswers { get; set; }
    public bool IsActive { get; set; } = true;
    public List<CandOnboardQuizQuestionDto> Questions { get; set; } = [];
}

public sealed class UpdateCandOnboardQuizDto : CreateCandOnboardQuizDto
{
    public Guid Id { get; set; }
}

public sealed class CandOnboardTemplateVideoInputDto
{
    public Guid? ExistingVideoGuid { get; set; }
    public string? YoutubeUrl { get; set; }
    public string? Title { get; set; }
    public int RequiredWatchPercent { get; set; } = 80;
    public int DisplayOrder { get; set; } = 1;
}

public sealed class CandOnboardVideoDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string YoutubeUrl { get; set; } = string.Empty;
    public int RequiredWatchPercent { get; set; }
    public int DisplayOrder { get; set; }
}

public sealed class CandOnboardTemplateDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsDefault { get; set; }
    public Guid? OrganizationCompanyGuid { get; set; }
    public string? OrganizationCompanyName { get; set; }
    public string? OrganizationCompanyCode { get; set; }
    public string? OrganizationLocationDisplay { get; set; }
    public List<string> Steps { get; set; } = [];
    public List<string> RequiredDocumentTypes { get; set; } = [];
    public List<Guid> PolicyGuids { get; set; } = [];
    public Guid? QuizGuid { get; set; }
    public List<Guid> QuizGuids { get; set; } = [];
    public List<Guid> VideoGuids { get; set; } = [];
    public decimal PassingPercent { get; set; }
    public int MaxQuizAttempts { get; set; }
    public int RequiredVideoWatchPercent { get; set; }
    public bool IsActive { get; set; }
}

public class CreateCandOnboardTemplateDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsDefault { get; set; }
    public Guid? OrganizationCompanyGuid { get; set; }
    public List<string> Steps { get; set; } = ["personal", "documents", "policies", "quiz", "video", "review"];
    public List<string> RequiredDocumentTypes { get; set; } = [];
    public List<Guid> PolicyGuids { get; set; } = [];
    public Guid? QuizGuid { get; set; }
    public List<Guid> QuizGuids { get; set; } = [];
    public List<CandOnboardTemplateVideoInputDto> Videos { get; set; } = [];
    public decimal PassingPercent { get; set; } = 70m;
    public int MaxQuizAttempts { get; set; } = 3;
    public int RequiredVideoWatchPercent { get; set; } = 80;
    public bool IsActive { get; set; } = true;
}

public sealed class UpdateCandOnboardTemplateDto : CreateCandOnboardTemplateDto
{
    public Guid Id { get; set; }
}
