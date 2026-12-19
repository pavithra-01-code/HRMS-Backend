using Hrms.Models.Offboarding;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Interface;

public interface IMyExitService
{
    Task<MyExitContextDto> GetContextAsync(CancellationToken cancellationToken);
    Task<MyExitCaseDto?> GetCaseAsync(CancellationToken cancellationToken);
    Task<MyExitCaseDto> SaveDraftAsync(SubmitMyExitDto dto, CancellationToken cancellationToken);
    Task<MyExitCaseDto> SubmitAsync(SubmitMyExitDto dto, CancellationToken cancellationToken);
    Task<MyExitCaseDto> SubmitHandoverAsync(SubmitExitHandoverDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyExitAttachmentDto>> ListAttachmentsAsync(CancellationToken cancellationToken);
    Task<MyExitAttachmentDto> UploadAttachmentAsync(IFormFile file, CancellationToken cancellationToken);
    Task DeleteAttachmentAsync(Guid documentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyExitAssetDto>> ListAssetsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MyExitAssetDto>> UpdateAssetAsync(Guid allocationId, MyExitAssetUpdateDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyExitAssetDto>> AcknowledgeAssetAsync(Guid allocationId, MyExitAssetAcknowledgeDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyExitAssetDto>> MarkAllAssetsReturnRequestedAsync(CancellationToken cancellationToken);
    Task<MyExitCaseDto> SubmitAssetHandoverAsync(SubmitMyExitAssetHandoverDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyExitAttachmentDto>> ListAssetEvidenceAsync(CancellationToken cancellationToken);
    Task<MyExitAttachmentDto> UploadAssetEvidenceAsync(IFormFile file, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyExitLetterDto>> ListMyExitLettersAsync(CancellationToken cancellationToken);
    Task<MyExitLetterFileDto> DownloadMyExitLetterAsync(Guid documentId, CancellationToken cancellationToken);
    Task<MyExitSettlementSummaryDto> GetSettlementSummaryAsync(CancellationToken cancellationToken);
}
