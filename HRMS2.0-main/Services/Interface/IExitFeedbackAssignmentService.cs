using Hrms.Models.Common;
using Hrms.Models.Offboarding;

namespace Hrms.Services.Interface;

public interface IExitFeedbackAssignmentService
{
    Task<PagedResult<ExitFeedbackEligibleCaseDto>> ListEligibleCasesAsync(
        ExitFeedbackEligibleCaseFilterRequest request,
        CancellationToken cancellationToken);

    Task<PagedResult<ExitFeedbackAssignmentListItemDto>> ListAssignmentsAsync(
        ExitFeedbackAssignmentFilterRequest request,
        CancellationToken cancellationToken);

    Task<ExitFeedbackAssignmentDetailDto> AssignAsync(
        AssignExitFeedbackFormDto dto,
        CancellationToken cancellationToken);

    Task<ExitFeedbackAssignmentDetailDto?> GetByOffboardingAsync(
        Guid offboardingId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MyExitFeedbackAssignmentDto>> ListMyAssignmentsAsync(CancellationToken cancellationToken);

    Task<MyExitFeedbackAssignmentDetailDto> GetMyAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);
}
