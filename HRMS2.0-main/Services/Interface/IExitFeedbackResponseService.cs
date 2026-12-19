using Hrms.Models.Offboarding;

namespace Hrms.Services.Interface;

public interface IExitFeedbackResponseService
{
    Task<MyExitFeedbackWorkspaceDto> GetMyWorkspaceAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<MyExitFeedbackWorkspaceDto> SaveMyDraftAsync(Guid assignmentId, SaveExitFeedbackDraftDto dto, CancellationToken cancellationToken);
    Task<MyExitFeedbackWorkspaceDto> SubmitMyResponsesAsync(Guid assignmentId, SubmitExitFeedbackDto dto, CancellationToken cancellationToken);

    Task<ExitFeedbackHrReviewDto> GetHrReviewAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<ExitFeedbackHrReviewDto> SaveHrNotesAsync(Guid assignmentId, SaveExitFeedbackHrNotesDto dto, CancellationToken cancellationToken);
    Task<ExitFeedbackHrReviewDto> MarkReviewedAsync(Guid assignmentId, SaveExitFeedbackHrNotesDto dto, CancellationToken cancellationToken);
    Task<ExitFeedbackHrReviewDto> FinalizeAsync(Guid assignmentId, SaveExitFeedbackHrNotesDto dto, CancellationToken cancellationToken);
}
