#nullable enable
using Hrms.Models.Recruitment;

namespace Hrms.Services.Interface;

public interface IInternalCareersService
{
    Task<int> OpportunityCountAsync(CancellationToken cancellationToken);
    Task<InternalCareersFilterOptions> FilterOptionsAsync(CancellationToken cancellationToken);
    Task<InternalOpportunityPage> OpportunitiesAsync(
        string? search,
        string? department,
        string? location,
        string? workMode,
        string? employmentType,
        string? experience,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task<InternalOpportunityDetail> OpportunityAsync(Guid jobPostingId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InternalBookmarkRow>> BookmarksAsync(CancellationToken cancellationToken);
    Task AddBookmarkAsync(Guid jobPostingId, CancellationToken cancellationToken);
    Task RemoveBookmarkAsync(Guid jobPostingId, CancellationToken cancellationToken);
    Task<InternalApplicationRow> ApplyAsync(InternalApplyRequest dto, CancellationToken cancellationToken);
    Task<InternalReferralRow> ReferAsync(InternalReferRequest dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<InternalApplicationRow>> MyApplicationsAsync(CancellationToken cancellationToken);
    Task<InternalApplicationPage> MyApplicationsPageAsync(
        string? search,
        string? category,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task<InternalApplicationSummary> MyApplicationsSummaryAsync(CancellationToken cancellationToken);
    Task<InternalApplicationDetail> MyApplicationAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<(Stream Stream, string ContentType, string FileName)> DownloadMyApplicationDocumentAsync(
        Guid applicationId,
        Guid documentId,
        CancellationToken cancellationToken);
    Task<InternalApplicationDetail> WithdrawApplicationAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InternalReferralRow>> MyReferralsAsync(CancellationToken cancellationToken);
    Task<InternalReferralPage> MyReferralsPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task<InternalReferralDetail> MyReferralAsync(Guid referralId, CancellationToken cancellationToken);
    Task<(Stream Stream, string ContentType, string FileName)> DownloadMyReferralDocumentAsync(
        Guid referralId,
        Guid documentId,
        CancellationToken cancellationToken);
}
