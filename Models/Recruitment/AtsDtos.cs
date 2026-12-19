namespace Hrms.Models.Recruitment;

public sealed record AtsLookupItem(Guid Id, string Name, string? Code);
public sealed record AtsLookups(
    IReadOnlyList<AtsLookupItem> Departments,
    IReadOnlyList<AtsLookupItem> Designations,
    IReadOnlyList<AtsLookupItem> Employees,
    IReadOnlyList<AtsLookupItem> Branches,
    IReadOnlyList<string> Stages,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> HiringTypes,
    IReadOnlyList<string> OfferStatuses);

public sealed record AtsDashboard(
    int OpenJobs,
    int ActiveCandidates,
    int InterviewsPending,
    int OffersPending,
    int OffersReleased,
    int Hires,
    decimal? AverageTimeToHireDays,
    IReadOnlyList<AtsStageCount> Pipeline,
    IReadOnlyList<AtsJobRow> RecentJobs,
    IReadOnlyList<string> Tasks);

public sealed record AtsStageCount(string Stage, int Count);

public sealed record AtsJobRow(
    Guid Id, string JobCode, string Title, string HiringType, int Openings, int Filled,
    string Status, string ApprovalStatus, string? Department, string? Designation, int Applicants,
    DateTime CreatedDate, bool Posted, string? Recruiter);

public sealed record AtsJobSummary(
    int TotalJobIds, int Open, int InApproval, int Closed, int OpenPositions, int FilledPositions);

public sealed record AtsJobDetail(
    Guid Id, string JobCode, string Title, string HiringType, int Openings, int Filled,
    string Status, string ApprovalStatus, string? Department, string? Designation, string? Branch,
    string? EmploymentType, string? WorkMode, string? Priority,
    string? HiringManager, string? ReportingManager, string? Recruiter,
    Guid? DepartmentId, Guid? DesignationId, Guid? BranchId,
    Guid? HiringManagerId, Guid? ReportingManagerId, Guid? RecruiterId,
    Guid? ReplacingEmployeeId, string? ReplacingEmployee, string? ReplacementReason, DateOnly? LastWorkingDate,
    decimal? MinExperienceYears, decimal? MaxExperienceYears,
    string? Skills, string? Description,
    DateTime CreatedDate, DateTime? ApprovedDate, DateOnly? TargetClosureDate, DateTime? ClosedDate, string? ClosedReason,
    string? ApprovalRemarks, bool Posted, IReadOnlyList<string> PostingLinks,
    string? PostingStatus, DateOnly? PostedDate, DateOnly? ClosingDate,
    int TotalApplicants, int InPipeline, int Shortlisted, int Rejected,
    string PipelineStage,
    IReadOnlyList<AtsApplicantRow> ApplicantList,
    IReadOnlyList<AtsInterviewRow> Interviews,
    IReadOnlyList<AtsDocumentRow> Documents,
    IReadOnlyList<AtsOfferRow> Offers,
    IReadOnlyList<AtsAuditRow> Activity);

public sealed record AtsJobWrite(
    string Title, string? HiringType, int Openings, Guid? DepartmentId, Guid? DesignationId,
    Guid? BranchId, Guid? HiringManagerId, Guid? ReportingManagerId, Guid? RecruiterId,
    Guid? ReplacingEmployeeId, string? ReplacementReason, DateOnly? LastWorkingDate,
    string? EmploymentType, string? WorkMode, string? Priority,
    decimal? MinExperienceYears, decimal? MaxExperienceYears, DateOnly? TargetClosureDate,
    string? Skills, string? Description, bool PostJob, bool SubmitForApproval);

public sealed record AtsJobDecision(string Decision, string? Remarks);
public sealed record AtsJobClose(string? Reason);
public sealed record AtsAssignRecruiter(Guid RecruiterId);

public sealed record AtsApplicantSummary(int TotalApplicants, int Referral, int CareerPage, int RecruiterUpload);

public sealed record AtsApplicantRow(
    Guid ApplicationId, Guid CandidateId, string Name, string Email, string? Phone, string? JobCode,
    string? Title, string Stage, string? Source, decimal? ExperienceYears, string? Location, DateTime AppliedOn,
    string? ReferringEmployeeCode = null, string? ReferringEmployeeName = null, bool HasResume = false,
    string? Gender = null, string? CurrentCompany = null, string? CurrentDesignation = null);

public sealed record AtsApplicantPage(
    IReadOnlyList<AtsApplicantRow> Items, int Total, int Page, int PageSize);

public sealed record AtsApplicantWrite(
    string FirstName, string LastName, string Email, string? Phone, string? CountryCode, string? Gender, string? Location,
    decimal? ExperienceYears, int? ExperienceMonths, decimal? RelevantExperienceYears,
    string? Source, string? ReferringEmployeeCode, string? Remarks, Guid? JobId,
    string? Skills, string? SecondarySkills, string? TechnicalSkills, string? Certifications,
    string? CurrentDesignation, string? CurrentCompany, decimal? CurrentCtc, decimal? ExpectedCtc,
    int? NoticePeriodDays, string? HighestQualification, string? Specialization, string? University,
    int? GraduationYear, string? PreviousEmployment);

public sealed record AtsProfile(
    Guid ApplicationId, Guid CandidateId, string Name, string Email, string? Phone, string? JobCode, string Title,
    string Stage, string? Source, string? Gender, string? Location, decimal? ExperienceYears, string? Skills,
    decimal? CurrentCtc, decimal? ExpectedCtc, string? Remarks, bool HasResume,
    string? ReferringEmployeeCode, string? ReferringEmployeeName, string? CurrentCompany, string? CurrentDesignation,
    decimal? RelevantExperienceYears, int? NoticePeriodDays, string? HighestQualification, string? Specialization,
    string? University, int? GraduationYear, string? SecondarySkills, string? TechnicalSkills, string? Certifications,
    string? PreviousEmployment,
    IReadOnlyList<AtsApplicantRow> Applications,
    IReadOnlyList<AtsHistoryRow> Timeline, IReadOnlyList<AtsInterviewRow> Interviews,
    IReadOnlyList<AtsDocumentRow> Documents, AtsOfferRow? Offer);

public sealed record AtsReferralSummary(int Total, int PendingReview, int Shortlisted, int Rejected, int Hired);

public sealed record AtsDuplicatePair(
    Guid CandidateAId, string NameA, string EmailA, string? PhoneA, DateTime CreatedA, int ApplicationsA,
    Guid CandidateBId, string NameB, string EmailB, string? PhoneB, DateTime CreatedB, int ApplicationsB,
    string MatchType, string ReviewStatus);

public sealed record AtsDuplicateMerge(Guid SurvivingCandidateId, Guid MergedCandidateId);
public sealed record AtsDuplicateDismiss(Guid CandidateAId, Guid CandidateBId);

public sealed record AtsImportPreviewRow(
    int RowNumber, string Name, string? Mobile, string Email, string? JobCode, string? Source,
    string Status, string? Errors, bool IsDuplicate);

public sealed record AtsImportPreview(
    int TotalRows, int ValidRows, int InvalidRows, int PotentialDuplicates,
    IReadOnlyList<AtsImportPreviewRow> Rows);

public sealed record AtsEmployeeResolve(string EmployeeCode, string Name, Guid Id);

public sealed record AtsHistoryRow(string? FromStage, string ToStage, string? Reason, DateTime At);
public sealed record AtsMove(string ToStage, string? Reason);

public sealed record AtsPanelMemberRow(Guid EmployeeId, string Name, bool HasLogin);

public sealed record AtsCorrectionEmailRow(Guid Id, DateTime SentAt, string To, string Subject, string Html, string Status, int Items);

public sealed record AtsInterviewRow(
    Guid Id, string Candidate, string? Email, string? JobCode, string Stage, string? Panel, DateTime When,
    string? Mode, string? MeetingLink, string? Instructions, string Status, bool FeedbackOverdue,
    IReadOnlyList<AtsPanelMemberRow>? PanelMembers = null);

public sealed record AtsInterviewWrite(
    Guid ApplicationId, string Stage, DateTime When, string? Mode, string? Panel, string? MeetingLink, string? Instructions,
    bool NotifyCandidate = false, string? NotifyEmail = null, IReadOnlyList<Guid>? PanelEmployeeIds = null);

public sealed record AtsFeedbackWrite(
    byte? Rating, string? Feedback, string? Strengths, string? Weaknesses, string? Recommendation, string? Remarks);

public sealed record AtsDocumentRow(
    Guid Id, Guid? ApplicationId, string Candidate, string? Email, string? JobCode, string? Title,
    string DocumentType, string? Name, string Status, string? Notes, bool Required);

public sealed record AtsDocumentWrite(Guid ApplicationId, string DocumentType, string? Name, string? Notes);

public sealed record AtsOfferRow(
    Guid Id, string Candidate, string? Email, string? JobCode, string? Title, decimal Ctc, string Status,
    string? Response, DateOnly OfferDate, DateOnly? JoinDate, int Revision, string? BreakupJson,
    string? OfferNumber = null, DateOnly? ExpiryDate = null, string? Department = null);

public sealed record AtsOfferWrite(
    Guid ApplicationId, decimal Ctc, DateOnly? JoinDate, string? BreakupJson, int ValidityDays,
    bool SubmitForApproval = false);

public sealed record AtsOfferDecision(
    bool Approve,
    string? Remarks,
    bool Release = false,
    bool RequestChanges = false,
    bool NotifyCandidate = false,
    string? NotifyEmail = null);

public sealed record AtsOfferRelease(
    string? Remarks = null,
    bool NotifyCandidate = false,
    string? NotifyEmail = null);

public sealed record AtsOfferResponse(string Response, DateOnly? JoinDate);

public sealed record AtsOfferLetterTemplateCard(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string LetterType,
    string LayoutStyle,
    bool IsDefault,
    bool IsActive);

public sealed record AtsOfferLetterTermField(string Key, string Label, bool Enabled, string ValueTemplate);

public sealed record AtsOfferLetterSections(
    bool ShowConfidential = true,
    bool ShowBullets = true,
    bool ShowTerms = true,
    bool ShowHrSign = true,
    bool ShowCandidateSign = true,
    bool ShowFooterBar = true);

public sealed record AtsOfferLetterTemplateDetail(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string LetterType,
    string LayoutStyle,
    bool IsDefault,
    bool IsActive,
    string ConfidentialLabel,
    string DocumentTitle,
    string Brand,
    string Place,
    string OfficeAddress,
    string WorkingHours,
    string IntroHtml,
    IReadOnlyList<string> Bullets,
    string BodyHtml,
    string ClosingHtml,
    string HrName,
    string HrTitle,
    bool ShowCandidateSignBlock,
    string CandidateSignLabel,
    string? LogoBase64 = null,
    string Gstin = "",
    string Cin = "",
    string Email = "",
    string Phone = "",
    string Website = "",
    string FooterAddress = "",
    AtsOfferLetterSections? Sections = null,
    IReadOnlyList<AtsOfferLetterTermField>? TermFields = null);

public sealed record AtsOfferLetterTemplateSave(
    Guid? TemplateId,
    string Code,
    string Name,
    string? Description,
    string LetterType,
    string LayoutStyle,
    bool IsDefault,
    bool IsActive,
    string ConfidentialLabel,
    string DocumentTitle,
    string Brand,
    string Place,
    string OfficeAddress,
    string WorkingHours,
    string IntroHtml,
    IReadOnlyList<string>? Bullets,
    string BodyHtml,
    string ClosingHtml,
    string HrName,
    string HrTitle,
    bool ShowCandidateSignBlock,
    string CandidateSignLabel,
    string? LogoBase64 = null,
    string Gstin = "",
    string Cin = "",
    string Email = "",
    string Phone = "",
    string Website = "",
    string FooterAddress = "",
    AtsOfferLetterSections? Sections = null,
    IReadOnlyList<AtsOfferLetterTermField>? TermFields = null);

public sealed record AtsJobPostingChannelDto(
    Guid Id,
    string PlatformType,
    string PlatformName,
    string? WebsiteUrl,
    string? JobPostingUrl,
    string PostingStatus,
    DateOnly? PublishedDate,
    DateOnly? ExpiryDate,
    string? Remarks,
    int SortOrder,
    bool Selected = true);

public sealed record AtsJobPostingRow(
    Guid Id,
    Guid? RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string PostingType,
    string? Audience,
    int Applications,
    int Referrals,
    string Status,
    DateOnly? PostedDate,
    DateOnly? ExpiryDate,
    int ChannelCount,
    int PublishedChannelCount);

public sealed record AtsJobPostingDetail(
    Guid Id,
    Guid? RequisitionId,
    string JobCode,
    string Title,
    string? Department,
    string? Designation,
    string? HiringType,
    int Openings,
    int Filled,
    string? HiringManager,
    string? Recruiter,
    string? Location,
    DateOnly? TargetJoiningDate,
    string? Description,
    string PostingType,
    string? Audience,
    string Status,
    DateOnly? PostedDate,
    DateOnly? ExpiryDate,
    bool AllowInternalApplications,
    bool AllowEmployeeReferrals,
    bool NotifyInApp,
    bool NotifyEmail,
    string? NotificationTitle,
    string? NotificationMessage,
    string? InternalConfigJson,
    IReadOnlyList<AtsJobPostingChannelDto> Channels,
    IReadOnlyList<AtsApplicantRow> ApplicationItems,
    IReadOnlyList<AtsApplicantRow> ReferralItems,
    IReadOnlyList<AtsAuditRow> Activity);

public sealed record AtsJobPostingSave(
    Guid? PostingId,
    Guid RequisitionId,
    string PostingType,
    string? Audience,
    string Status,
    DateOnly? PostedDate,
    DateOnly? ExpiryDate,
    bool AllowInternalApplications,
    bool AllowEmployeeReferrals,
    bool NotifyInApp,
    bool NotifyEmail,
    string? NotificationTitle,
    string? NotificationMessage,
    string? InternalConfigJson,
    IReadOnlyList<AtsJobPostingChannelDto>? Channels);

public sealed record AtsConfigRow(Guid Id, string Category, string Code, string Name, string PayloadJson, bool IsActive, int SortOrder);
public sealed record AtsConfigWrite(string Category, string Code, string Name, string? PayloadJson, bool IsActive, int SortOrder);
public sealed record AtsAuditRow(Guid Id, string Category, string Action, string? PreviousJson, string? UpdatedJson, DateTime At);

public sealed record AtsReport(
    int OpenJobs, int Applicants, int Interviews, int OffersReleased, int Hires, decimal? AverageTimeToHireDays,
    IReadOnlyList<AtsStageCount> Funnel,
    IReadOnlyList<AtsSourceCount> Sources,
    IReadOnlyList<AtsJobReportRow> Jobs,
    IReadOnlyList<AtsStageDuration> StageTimeline,
    IReadOnlyList<string> Insights,
    AtsReportTrends? Trends = null,
    int PendingFeedback = 0);

public sealed record AtsSourceCount(string Source, int Count);
public sealed record AtsJobReportRow(
    string JobCode, string Title, int Openings, int Applicants, int Hired, string Status, decimal ConversionPercent = 0);
public sealed record AtsStageDuration(string Stage, decimal AverageDays);
public sealed record AtsReportTrends(
    int OpenJobsDelta,
    decimal ApplicantsDeltaPercent,
    decimal InterviewsDeltaPercent,
    decimal OffersDeltaPercent,
    decimal HiresDeltaPercent,
    decimal? TimeToHireDeltaDays);
public sealed record AtsImportResult(
    int Created, int Reused, int Skipped, int Duplicates, IReadOnlyList<string> Errors,
    IReadOnlyList<AtsImportPreviewRow>? Rows = null);
public sealed record AtsConvertResult(Guid EmployeeId, string EmployeeCode, string Message);

public sealed class InternalAudienceConfigDto
{
    public string? AudienceType { get; set; }
    public List<long>? DepartmentIds { get; set; }
    public List<long>? BranchIds { get; set; }
    public List<long>? EntityIds { get; set; }
    public List<long>? EmployeeIds { get; set; }
    public List<string>? EmployeePublicIds { get; set; }
    public List<string>? DepartmentPublicIds { get; set; }
    public List<string>? BranchPublicIds { get; set; }
    /// <summary>Free-text audience tokens (email, employee code, or name) for Selected Employees.</summary>
    public List<string>? CustomEmployees { get; set; }
    public int? NewJobDays { get; set; }
}
