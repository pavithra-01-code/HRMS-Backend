using Hrms.Models.Common;
using Hrms.Models.Induction;

namespace Hrms.Services.Interface;

public interface IPeopleInductionService
{
    Task<PeopleInductionAccessDto> GetAccessContextAsync(CancellationToken cancellationToken);
    Task<PeopleInductionLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PeopleInductionKpiDto> GetDashboardKpisAsync(CancellationToken cancellationToken);
    Task<PagedResult<PeopleInductionTemplateListDto>> SearchTemplatesAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken);
    Task<PeopleInductionTemplateDetailDto> GetTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<PeopleInductionTemplateDetailDto> CreateTemplateAsync(CreatePeopleInductionTemplateDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionTemplateDetailDto> UpdateTemplateAsync(Guid id, UpdatePeopleInductionTemplateDto dto, CancellationToken cancellationToken);
    Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<PeopleInductionListDto>> SearchAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> CreateAsync(CreatePeopleInductionChecklistDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> CompleteAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> CancelAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> ReopenAsync(Guid id, PeopleInductionRemarksDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> GenerateItemsAsync(Guid id, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> AddItemAsync(Guid id, CreatePeopleInductionItemDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> UpdateItemAsync(Guid itemId, UpdatePeopleInductionItemDto dto, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> UpdateItemStatusAsync(Guid itemId, UpdatePeopleInductionItemStatusDto dto, Stream? evidence, string? fileName, string? contentType, long fileSize, CancellationToken cancellationToken);
    Task<PeopleInductionDetailDto> VerifyItemAsync(Guid itemId, VerifyPeopleInductionItemDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<PeopleInductionReportRowDto>> GetReportAsync(PeopleInductionFilterRequest request, CancellationToken cancellationToken);
}
