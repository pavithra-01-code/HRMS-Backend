using Hrms.Models.Recruitment;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Interface;

public interface IAtsService
{
    Task<AtsLookups> LookupsAsync(CancellationToken cancellationToken);
    Task<AtsDashboard> DashboardAsync(CancellationToken cancellationToken);
    Task<AtsJobSummary> JobSummaryAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsJobRow>> JobsAsync(string? search, string? status, string? hiringType, string? department, string? tab, CancellationToken cancellationToken);
    Task<AtsJobDetail> JobDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsJobRow> CreateJobAsync(AtsJobWrite dto, CancellationToken cancellationToken);
    Task<AtsJobRow> UpdateJobAsync(Guid id, AtsJobWrite dto, CancellationToken cancellationToken);
    Task<AtsJobRow> SubmitJobAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsJobRow> DecideJobAsync(Guid id, AtsJobDecision dto, CancellationToken cancellationToken);
    Task<AtsJobRow> ApproveJobAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsJobRow> PostJobAsync(Guid id, string? link, CancellationToken cancellationToken);
    Task<AtsJobRow> CloseJobAsync(Guid id, AtsJobClose dto, CancellationToken cancellationToken);
    Task<AtsJobRow> AssignRecruiterAsync(Guid id, AtsAssignRecruiter dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsJobPostingRow>> JobPostingsAsync(string? search, string? status, string? department, CancellationToken cancellationToken);
    Task<AtsJobPostingDetail> JobPostingAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsJobPostingDetail> SaveJobPostingAsync(AtsJobPostingSave dto, CancellationToken cancellationToken);
    Task<AtsJobPostingDetail> CloseJobPostingAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsApplicantSummary> ApplicantSummaryAsync(CancellationToken cancellationToken);
    Task<AtsApplicantPage> ApplicantsAsync(
        string? search,
        string? source,
        string? stage,
        Guid? jobId,
        string? sort,
        bool desc,
        int page,
        int pageSize,
        CancellationToken cancellationToken,
        DateTime? from = null,
        DateTime? to = null,
        string? reachedStage = null,
        string? timelineStage = null);
    Task<AtsApplicantRow> CreateApplicantAsync(AtsApplicantWrite dto, CancellationToken cancellationToken);
    Task<AtsApplicantRow> UpdateApplicantAsync(Guid applicationId, AtsApplicantWrite dto, CancellationToken cancellationToken);
    Task<AtsProfile> ProfileAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<AtsEmployeeResolve?> ResolveEmployeeAsync(string employeeCode, CancellationToken cancellationToken);
    Task<byte[]> ApplicantImportTemplateAsync(CancellationToken cancellationToken);
    Task<AtsImportPreview> PreviewApplicantImportAsync(Stream file, string fileName, CancellationToken cancellationToken);
    Task<AtsImportResult> ImportApplicantsAsync(Stream file, string fileName, bool importValidOnly, CancellationToken cancellationToken);
    Task<AtsImportResult> ImportApplicantsAsync(string csv, CancellationToken cancellationToken);
    Task<AtsReferralSummary> ReferralSummaryAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsApplicantRow>> ReferralsAsync(string? search, string? stage, Guid? jobId, string? employeeCode, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsDuplicatePair>> DuplicatesAsync(CancellationToken cancellationToken);
    Task MergeCandidatesAsync(AtsDuplicateMerge dto, CancellationToken cancellationToken);
    Task DismissDuplicateAsync(AtsDuplicateDismiss dto, CancellationToken cancellationToken);
    Task UploadResumeAsync(Guid candidateId, IFormFile file, CancellationToken cancellationToken);
    Task MoveAsync(Guid applicationId, AtsMove dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsInterviewRow>> InterviewsAsync(CancellationToken cancellationToken);
    Task<AtsInterviewRow> ScheduleInterviewAsync(AtsInterviewWrite dto, CancellationToken cancellationToken);
    Task SubmitFeedbackAsync(Guid interviewId, AtsFeedbackWrite dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsDocumentRow>> DocumentsAsync(CancellationToken cancellationToken);
    Task<AtsDocumentRow> AddDocumentAsync(AtsDocumentWrite dto, CancellationToken cancellationToken);
    Task<bool> VerifyDocumentAsync(Guid id, string status, string? notes, bool notifyCandidate, CancellationToken cancellationToken);
    Task<(int Flagged, bool EmailSent)> RequestDocumentCorrectionAsync(Guid applicationId, string notes, bool notifyCandidate, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsCorrectionEmailRow>> CorrectionEmailsAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsOfferRow>> OffersAsync(CancellationToken cancellationToken);
    Task<AtsOfferRow> CreateOfferAsync(AtsOfferWrite dto, CancellationToken cancellationToken);
    Task<AtsOfferRow> SubmitOfferAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsOfferRow> DecideOfferAsync(Guid id, AtsOfferDecision dto, CancellationToken cancellationToken);
    Task<AtsOfferRow> ReleaseOfferAsync(Guid id, AtsOfferRelease? dto, CancellationToken cancellationToken);
    Task<AtsOfferRow> RespondOfferAsync(Guid id, AtsOfferResponse dto, CancellationToken cancellationToken);
    Task<AtsConvertResult> ConvertAsync(Guid offerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsConfigRow>> ConfigAsync(string? category, CancellationToken cancellationToken);
    Task<AtsConfigRow> SaveConfigAsync(Guid? id, AtsConfigWrite dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsOfferLetterTemplateCard>> OfferLetterTemplatesAsync(CancellationToken cancellationToken);
    Task<AtsOfferLetterTemplateDetail> OfferLetterTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<AtsOfferLetterTemplateDetail> SaveOfferLetterTemplateAsync(AtsOfferLetterTemplateSave dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsOfferLetterTemplateCard>> SetDefaultOfferLetterTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsOfferLetterTemplateCard>> SetOfferLetterTemplateActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<byte[]> PreviewOfferLetterTemplatePdfAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<AtsAuditRow>> AuditAsync(CancellationToken cancellationToken);
    Task<AtsReport> ReportAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken);
    Task SendDueFeedbackRemindersAsync(CancellationToken cancellationToken);
}
