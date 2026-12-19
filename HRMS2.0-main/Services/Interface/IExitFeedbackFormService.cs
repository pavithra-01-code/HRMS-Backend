using Hrms.Models.Common;
using Hrms.Models.Offboarding;

namespace Hrms.Services.Interface;

public interface IExitFeedbackFormService
{
    Task<PagedResult<ExitFeedbackFormListItemDto>> ListAsync(ExitFeedbackFormFilterRequest request, CancellationToken cancellationToken);
    Task<ExitFeedbackFormDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ExitFeedbackFormVersionDetailDto> GetVersionAsync(Guid formId, Guid versionId, CancellationToken cancellationToken);
    Task<ExitFeedbackFormDetailDto> CreateAsync(UpsertExitFeedbackFormDto dto, CancellationToken cancellationToken);
    Task<ExitFeedbackFormDetailDto> UpdateDraftAsync(Guid id, UpsertExitFeedbackFormDto dto, CancellationToken cancellationToken);
    Task<ExitFeedbackFormVersionDetailDto> PreviewDraftAsync(Guid id, CancellationToken cancellationToken);
    Task<ExitFeedbackFormDetailDto> PublishAsync(Guid id, CancellationToken cancellationToken);
    Task<ExitFeedbackFormDetailDto> CreateDraftFromPublishedAsync(Guid id, CancellationToken cancellationToken);
}
