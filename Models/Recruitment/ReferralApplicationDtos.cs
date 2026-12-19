#nullable enable
namespace Hrms.Models.Recruitment;

public sealed record ReferralJobCard(
    string JobCode,
    string Title,
    string? Department,
    string? Location,
    string? EmploymentType,
    string? WorkMode,
    string? Description,
    string? Requirements,
    bool AcceptingApplications);

public sealed record ReferralApplicationStart(
    string State,
    string? Message,
    bool AccountExists,
    string CandidateEmail,
    string CandidateName,
    string? ReferrerName,
    string? ReferrerTitle,
    string? OrganizationName,
    DateTime ReferredOn,
    ReferralJobCard Job,
    bool ResumeParsingAvailable);

public sealed class ReferralWorkItem
{
    public string? JobTitle { get; set; }
    public string? Company { get; set; }
    public string? Location { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public bool CurrentlyWorking { get; set; }
    public string? Description { get; set; }
}

public sealed class ReferralEducationItem
{
    public string? Institution { get; set; }
    public string? Degree { get; set; }
    public string? FieldOfStudy { get; set; }
    public string? Grade { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
}

public sealed class ReferralLanguageItem
{
    public string? Language { get; set; }
    public string? Reading { get; set; }
    public string? Speaking { get; set; }
    public string? Writing { get; set; }
}

public sealed class ReferralApplicationForm
{
    public string? GivenName { get; set; }
    public string? FamilyName { get; set; }
    public string? PreferredName { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Country { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Phone { get; set; }
    public string? CountryCode { get; set; }
    public List<ReferralWorkItem> Work { get; set; } = [];
    public List<ReferralEducationItem> Education { get; set; } = [];
    public List<ReferralLanguageItem> Languages { get; set; } = [];
    public List<string> Skills { get; set; } = [];
    public List<string> Certifications { get; set; } = [];
    public Dictionary<string, string?> Answers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool AcceptTerms { get; set; }
    public List<string> AutoFilledFields { get; set; } = [];
    public ResumeExtractionSummary? Extraction { get; set; }
}

public sealed class ResumeExtractionSummary
{
    public string Status { get; set; } = "Pending";
    public string? Message { get; set; }
    public DateTime ExtractedAt { get; set; }
    public string ParserVersion { get; set; } = "aetram-resume-parser-1.0";
    public int PersonalFieldsCount { get; set; }
    public int WorkCount { get; set; }
    public int EducationCount { get; set; }
    public int SkillsCount { get; set; }
    public int LanguagesCount { get; set; }
    public int CertificationsCount { get; set; }
    public List<string> ExtractedSections { get; set; } = [];
}

public sealed record ReferralQuestionDto(
    string Code,
    string Prompt,
    string? Help,
    string Type,
    bool Required,
    bool Voluntary,
    IReadOnlyList<string> Options);

public sealed record ReferralTermsDto(string Version, string Text);

public sealed record ReferralWorkspace(
    int Step,
    string Status,
    int CompletionPercent,
    ReferralApplicationForm Form,
    IReadOnlyList<ReferralQuestionDto> Questions,
    IReadOnlyList<ReferralQuestionDto> Disclosures,
    ReferralTermsDto Terms,
    string? ResumeFileName,
    bool ResumeParsingAvailable,
    string? JobCode);

public sealed record ReferralAuthResult(string SessionToken, DateTime SessionExpiresAt, ReferralWorkspace Workspace);

public sealed record ReferralAccountRequest(string? Password, string? ConfirmPassword);

public sealed record ReferralSignInRequest(string? Password);

public sealed record ReferralDraftSave(int Step, ReferralApplicationForm? Form);

public sealed record ReferralSubmitResult(Guid ApplicationId, string JobCode, string Message);
