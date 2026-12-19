#nullable enable
namespace Hrms.Models.Recruitment;

public sealed record InternalCareersFilterOptions(
    IReadOnlyList<string> Departments,
    IReadOnlyList<string> Locations,
    IReadOnlyList<string> WorkModes,
    IReadOnlyList<string> EmploymentTypes,
    IReadOnlyList<string> ExperienceRanges);

public sealed record InternalOpportunityPage(
    IReadOnlyList<InternalOpportunityCard> Items,
    int Total,
    int Page,
    int PageSize,
    int OpportunityCount);

public sealed record InternalOpportunityCard(
    Guid Id,
    Guid RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string? Location,
    string? ExperienceRange,
    string? WorkMode,
    string? EmploymentType,
    int Openings,
    DateOnly? ClosingDate,
    DateOnly? PostedDate,
    bool IsNew,
    bool IsBookmarked,
    bool AllowInternalApplications,
    bool AllowEmployeeReferrals);

public sealed record InternalOpportunityDetail(
    Guid Id,
    Guid RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string? Designation,
    string? Location,
    string? ExperienceRange,
    string? WorkMode,
    string? EmploymentType,
    int Openings,
    DateOnly? ClosingDate,
    DateOnly? PostedDate,
    bool IsNew,
    bool IsBookmarked,
    bool AllowInternalApplications,
    bool AllowEmployeeReferrals,
    string? Description,
    string? Responsibilities,
    string? Requirements,
    string? Skills,
    bool HasApplied,
    Guid? MyApplicationId);

public sealed record InternalApplyRequest(
    Guid JobPostingId,
    string? Phone,
    string? CountryCode,
    decimal? ExperienceYears,
    string? Skills,
    string? CurrentDesignation,
    string? Remarks,
    string? ResumeBase64,
    string? ResumeFileName);

public sealed record InternalReferRequest(
    Guid JobPostingId,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    string? CountryCode,
    string? Gender,
    string? Location,
    decimal? ExperienceYears,
    string? Skills,
    string? CurrentCompany,
    string? CurrentDesignation,
    string? Remarks,
    string? ResumeBase64,
    string? ResumeFileName,
    string? Relationship = null);

public sealed record InternalApplicationRow(
    Guid Id,
    Guid JobPostingId,
    Guid RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string Stage,
    string Category,
    string Source,
    DateTime AppliedOn,
    string? Location,
    string? WorkMode,
    int? Openings,
    bool CanWithdraw);

public sealed record InternalApplicationSummary(
    int Total,
    int UnderReview,
    int Interview,
    int Offer,
    int Selected,
    int Closed);

public sealed record InternalApplicationPage(
    IReadOnlyList<InternalApplicationRow> Items,
    int Total,
    int Page,
    int PageSize,
    InternalApplicationSummary Summary);

public sealed record InternalApplicationProgressStep(
    string Key,
    string Label,
    string State,
    DateTime? CompletedOn);

public sealed record InternalApplicationDocument(
    Guid Id,
    string DocumentType,
    string DocumentName,
    string? ContentType,
    DateTime UploadedOn,
    bool CanDownload);

public sealed record InternalApplicationActivity(
    DateTime At,
    string Title,
    string? Detail);

public sealed record InternalApplicationDetail(
    Guid Id,
    Guid JobPostingId,
    Guid RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string? Designation,
    string Stage,
    string Category,
    string StatusLabel,
    string StatusMessage,
    string Source,
    DateTime AppliedOn,
    string? Location,
    string? WorkMode,
    int? Openings,
    bool CanWithdraw,
    string? EmployeeName,
    string? EmployeeCode,
    string? CurrentDesignation,
    decimal? ExperienceYears,
    string? Skills,
    string? Remarks,
    IReadOnlyList<InternalApplicationProgressStep> Progress,
    IReadOnlyList<InternalApplicationDocument> Documents,
    IReadOnlyList<InternalApplicationActivity> Activity);

/// <summary>Employee-facing referral row — intentionally omits ATS stage/status.</summary>
public sealed record InternalReferralRow(
    Guid Id,
    Guid? JobPostingId,
    Guid? RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string CandidateName,
    string CandidateEmail,
    string? CandidatePhone,
    DateTime ReferredOn);

public sealed record InternalReferralPage(
    IReadOnlyList<InternalReferralRow> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record InternalReferralDocument(
    Guid Id,
    string DocumentType,
    string DocumentName,
    string? ContentType,
    DateTime UploadedOn,
    bool CanDownload);

public sealed record InternalReferralActivity(
    DateTime At,
    string Title,
    string? Detail);

/// <summary>Employee-facing referral detail — no recruitment stage, progress, or recruiter notes.</summary>
public sealed record InternalReferralDetail(
    Guid Id,
    Guid? JobPostingId,
    Guid? RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string CandidateName,
    string CandidateEmail,
    string? CandidatePhone,
    DateTime ReferredOn,
    string? ReferrerName,
    string? ReferrerEmployeeCode,
    string? Remarks,
    string? Location,
    decimal? ExperienceYears,
    string? Skills,
    string? CurrentCompany,
    string? CurrentDesignation,
    IReadOnlyList<InternalReferralDocument> Documents,
    IReadOnlyList<InternalReferralActivity> Activity,
    string? Relationship = null);

public sealed record InternalBookmarkRow(
    Guid Id,
    Guid JobPostingId,
    string JobCode,
    string Title,
    string? Department,
    DateTime CreatedDate,
    bool IsActiveOpportunity);
