using Hrms.Models.Employees;

namespace Hrms.Services.Interface;

public interface IWorkforceOnboardingService
{
    Task<WorkforceOnboardingLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<WorkforceOnboardingBoardDto> GetBoardAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken);
    Task<WorkforceOnboardingRowDto> InitiateAsync(InitiateOnboardingDto dto, CancellationToken cancellationToken);
    Task<WorkforceOnboardingRowDto> CompleteAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkforceOnboardingRowDto> CancelAsync(Guid id, CancellationToken cancellationToken);
}

public interface IWorkforceOffboardingService
{
    Task<WorkforceOffboardingLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<WorkforceOffboardingBoardDto> GetBoardAsync(WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken);
    Task<WorkforceOffboardingRowDto> InitiateAsync(InitiateOffboardingDto dto, CancellationToken cancellationToken);
}
