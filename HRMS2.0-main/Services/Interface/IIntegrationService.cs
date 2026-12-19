using Hrms.Models.System;

namespace Hrms.Services.Interface;

public interface IIntegrationService
{
    Task<(IReadOnlyList<IntegrationRowDto> Items, IntegrationSummaryDto Summary)> ListAsync(CancellationToken cancellationToken);
    Task<IntegrationDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IntegrationDetailDto> SaveAsync(Guid id, SaveIntegrationDto dto, CancellationToken cancellationToken);
    Task<IntegrationRowDto> CreateFromCatalogAsync(CreateIntegrationDto dto, CancellationToken cancellationToken);
    Task<string> TestEmailAsync(Guid id, IntegrationTestEmailDto dto, CancellationToken cancellationToken);
}
