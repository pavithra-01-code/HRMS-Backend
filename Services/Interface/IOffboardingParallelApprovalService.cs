using Hrms.Models.Offboarding;
using OffboardingRow = Hrms.Entities.Offboarding;

namespace Hrms.Services.Interface;

public interface IOffboardingParallelApprovalService
{
    Task<ParallelApprovalSummaryDto> InitializeForCaseAsync(
        OffboardingRow row,
        CancellationToken cancellationToken,
        bool updateCaseStatus = true);

    Task<ParallelApprovalSummaryDto?> GetSummaryAsync(long offboardingId, CancellationToken cancellationToken);

    Task<ParallelApprovalSummaryDto> DecideAsync(
        Guid offboardingPublicId,
        string role,
        string decision,
        string? remarks,
        CancellationToken cancellationToken);

    Task<ParallelApprovalSummaryDto> ReassignAsync(
        Guid offboardingPublicId,
        string role,
        Guid approverEmployeePublicId,
        string remarks,
        CancellationToken cancellationToken);

    Task SeedLegacyIfMissingAsync(OffboardingRow row, CancellationToken cancellationToken);
}
