using Hrms.Models.Assets;
using Hrms.Models.Common;

namespace Hrms.Services.Interface;

public interface IAssetService
{
    Task<AssetAccessContextDto> GetAccessContextAsync(CancellationToken cancellationToken);
    Task<AssetLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<AssetDashboardKpiDto> GetDashboardAsync(CancellationToken cancellationToken);

    Task<PagedResult<AssetCategoryListItemDto>> GetCategoriesAsync(AssetCategoryFilterRequest request, CancellationToken cancellationToken);
    Task<AssetCategoryListItemDto> GetCategoryAsync(long categoryId, CancellationToken cancellationToken);
    Task<AssetCategoryListItemDto> CreateCategoryAsync(AssetCategoryUpsertRequest request, CancellationToken cancellationToken);
    Task<AssetCategoryListItemDto> UpdateCategoryAsync(long categoryId, AssetCategoryUpsertRequest request, CancellationToken cancellationToken);

    Task<PagedResult<AssetListItemDto>> GetAssetsAsync(AssetFilterRequest request, CancellationToken cancellationToken);
    Task<AssetDetailDto> GetAssetAsync(long assetId, CancellationToken cancellationToken);
    Task<AssetDetailDto> CreateAssetAsync(AssetUpsertRequest request, CancellationToken cancellationToken);
    Task<AssetDetailDto> UpdateAssetAsync(long assetId, AssetUpsertRequest request, CancellationToken cancellationToken);
    Task<AssetUploadedFileDto> UploadInvoiceAsync(Stream content, string? fileName, string? contentType, long fileSize, CancellationToken cancellationToken);
    Task<(Stream Stream, string ContentType, string FileName)> DownloadInvoiceAsync(long assetId, CancellationToken cancellationToken);

    Task<PagedResult<AssetRequestListItemDto>> GetRequestsAsync(AssetRequestFilterRequest request, CancellationToken cancellationToken);
    Task<AssetRequestDetailDto> GetRequestAsync(long requestId, CancellationToken cancellationToken);
    Task<AssetRequestDetailDto> SaveRequestAsync(AssetRequestUpsertRequest request, bool submit, CancellationToken cancellationToken);
    Task<AssetRequestDetailDto> ApproveRequestAsync(long requestId, AssetApprovalDecisionRequest request, CancellationToken cancellationToken);
    Task<AssetRequestDetailDto> RejectRequestAsync(long requestId, AssetApprovalDecisionRequest request, CancellationToken cancellationToken);

    Task<PagedResult<AssetFulfilmentItemDto>> GetFulfilmentQueueAsync(AssetFulfilmentFilterRequest request, CancellationToken cancellationToken);
    Task<AssetFulfilmentItemDto> RecordFollowUpAsync(long requestItemId, AssetFollowUpRequest request, CancellationToken cancellationToken);

    Task<PagedResult<AssetAllocationListItemDto>> GetAllocationsAsync(AssetAllocationFilterRequest request, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> AllocateAsync(AssetAllocationCreateRequest request, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> AllocateAdHocAsync(AssetAdHocAllocationCreateRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<AssetAllocationListItemDto>> AssignOnboardingAsync(AssetOnboardingAssignRequest request, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> AssignOnboardingCustomAsync(AssetOnboardingCustomAssignRequest request, CancellationToken cancellationToken);
    Task<AssetOnboardingSummaryDto> GetEmployeeAllocationSummaryAsync(long? employeeId, Guid? employeePublicId, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> CancelPendingAllocationAsync(long allocationId, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> TransferAsync(long allocationId, AssetTransferRequest request, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> ApproveReturnAsync(long allocationId, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> RejectReturnAsync(long allocationId, AssetReturnDecisionRequest request, CancellationToken cancellationToken);
    Task<AssetAllocationListItemDto> ReceiveReturnAsync(long allocationId, AssetReturnReceiveRequest request, CancellationToken cancellationToken);
    Task<PagedResult<AssetAllocationListItemDto>> GetReturnsAsync(AssetAllocationFilterRequest request, CancellationToken cancellationToken);
}
