using Hrms.Models.Induction;

namespace Hrms.Services.Interface;

public interface IMyInductionService
{
    Task<MyInductionDto> GetAsync(CancellationToken cancellationToken);
    Task<MyInductionDto> UpdateItemStatusAsync(
        Guid itemId,
        UpdateInductionItemStatusDto dto,
        Stream? evidence,
        string? fileName,
        string? contentType,
        long fileSize,
        CancellationToken cancellationToken);
}
