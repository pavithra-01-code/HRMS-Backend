using Hrms.Controllers.Base;
using Hrms.Models.Assets;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Assets;

[Authorize]
[Route("api/v{version:apiVersion}/assets")]
public sealed class AssetsController(IAssetService assets) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> AccessContext(CancellationToken cancellationToken) =>
        OkData(await assets.GetAccessContextAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await assets.GetLookupsAsync(cancellationToken));

    [HttpGet("dashboard/kpis")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) =>
        OkData(await assets.GetDashboardAsync(cancellationToken));

    [HttpGet("categories/filter")]
    public async Task<IActionResult> CategoryFilter([FromQuery] AssetCategoryFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetCategoriesAsync(request, cancellationToken));

    [HttpGet("categories/{id:long}")]
    public async Task<IActionResult> GetCategory(long id, CancellationToken cancellationToken) =>
        OkData(await assets.GetCategoryAsync(id, cancellationToken));

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory([FromBody] AssetCategoryUpsertRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.CreateCategoryAsync(request, cancellationToken), "Category saved.");

    [HttpPut("categories/{id:long}")]
    public async Task<IActionResult> UpdateCategory(long id, [FromBody] AssetCategoryUpsertRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.UpdateCategoryAsync(id, request, cancellationToken), "Category saved.");

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] AssetFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetAssetsAsync(request, cancellationToken));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetAsset(long id, CancellationToken cancellationToken) =>
        OkData(await assets.GetAssetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> CreateAsset([FromBody] AssetUpsertRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.CreateAssetAsync(request, cancellationToken), "Asset added.");

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateAsset(long id, [FromBody] AssetUpsertRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.UpdateAssetAsync(id, request, cancellationToken), "Asset updated.");

    [HttpPost("invoice")]
    [RequestSizeLimit(5_500_000)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadInvoice(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return Fail("Choose an invoice file.");
        await using var stream = file.OpenReadStream();
        return OkData(await assets.UploadInvoiceAsync(stream, file.FileName, file.ContentType, file.Length, cancellationToken), "Invoice uploaded.");
    }

    [HttpGet("{id:long}/invoice")]
    public async Task<IActionResult> DownloadInvoice(long id, CancellationToken cancellationToken)
    {
        var file = await assets.DownloadInvoiceAsync(id, cancellationToken);
        return File(file.Stream, file.ContentType, file.FileName);
    }

    [HttpGet("requests/filter")]
    public async Task<IActionResult> RequestFilter([FromQuery] AssetRequestFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetRequestsAsync(request, cancellationToken));

    [HttpGet("requests/{id:long}")]
    public async Task<IActionResult> GetRequest(long id, CancellationToken cancellationToken) =>
        OkData(await assets.GetRequestAsync(id, cancellationToken));

    [HttpPost("requests")]
    public async Task<IActionResult> CreateRequest([FromBody] AssetRequestUpsertRequest request, [FromQuery] bool submit, CancellationToken cancellationToken) =>
        OkData(await assets.SaveRequestAsync(request, submit, cancellationToken), submit ? "Request submitted to your reporting manager." : "Draft saved.");

    [HttpPut("requests/{id:long}")]
    public async Task<IActionResult> UpdateRequest(long id, [FromBody] AssetRequestUpsertRequest request, [FromQuery] bool submit, CancellationToken cancellationToken)
    {
        request.AssetRequestId = id;
        return OkData(await assets.SaveRequestAsync(request, submit, cancellationToken), submit ? "Request submitted to your reporting manager." : "Draft saved.");
    }

    [HttpPost("requests/{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, [FromBody] AssetApprovalDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.ApproveRequestAsync(id, request, cancellationToken), "Request approved.");

    [HttpPost("requests/{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, [FromBody] AssetApprovalDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.RejectRequestAsync(id, request, cancellationToken), "Request rejected.");

    [HttpGet("fulfilment/filter")]
    public async Task<IActionResult> FulfilmentFilter([FromQuery] AssetFulfilmentFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetFulfilmentQueueAsync(request, cancellationToken));

    [HttpPost("fulfilment/{id:long}/follow-up")]
    public async Task<IActionResult> FollowUp(long id, [FromBody] AssetFollowUpRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.RecordFollowUpAsync(id, request, cancellationToken), "Waiting noted.");

    [HttpGet("allocations/filter")]
    public async Task<IActionResult> AllocationFilter([FromQuery] AssetAllocationFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetAllocationsAsync(request, cancellationToken));

    [HttpPost("allocations")]
    public async Task<IActionResult> Allocate([FromBody] AssetAllocationCreateRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.AllocateAsync(request, cancellationToken), "Asset allocated.");

    [HttpPost("allocations/ad-hoc")]
    public async Task<IActionResult> AllocateAdHoc([FromBody] AssetAdHocAllocationCreateRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.AllocateAdHocAsync(request, cancellationToken), "Asset allocated.");

    [HttpPost("allocations/onboarding-assign")]
    public async Task<IActionResult> OnboardingAssign([FromBody] AssetOnboardingAssignRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.AssignOnboardingAsync(request, cancellationToken), "Assets assigned.");

    [HttpPost("allocations/onboarding-assign-custom")]
    public async Task<IActionResult> OnboardingAssignCustom([FromBody] AssetOnboardingCustomAssignRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.AssignOnboardingCustomAsync(request, cancellationToken), "Custom asset assigned.");

    [HttpGet("allocations/onboarding-summary")]
    public async Task<IActionResult> OnboardingSummary([FromQuery] long? employeeId, [FromQuery] Guid? employeePublicId, CancellationToken cancellationToken) =>
        OkData(await assets.GetEmployeeAllocationSummaryAsync(employeeId, employeePublicId, cancellationToken));

    [HttpPost("allocations/{id:long}/cancel-pending")]
    public async Task<IActionResult> CancelPending(long id, CancellationToken cancellationToken) =>
        OkData(await assets.CancelPendingAllocationAsync(id, cancellationToken), "Assignment removed.");

    [HttpPost("allocations/{id:long}/transfer")]
    public async Task<IActionResult> Transfer(long id, [FromBody] AssetTransferRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.TransferAsync(id, request, cancellationToken), "Asset transferred.");

    [HttpPost("allocations/{id:long}/return-approve")]
    public async Task<IActionResult> ApproveReturn(long id, CancellationToken cancellationToken) =>
        OkData(await assets.ApproveReturnAsync(id, cancellationToken), "Return approved.");

    [HttpPost("allocations/{id:long}/return-reject")]
    public async Task<IActionResult> RejectReturn(long id, [FromBody] AssetReturnDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.RejectReturnAsync(id, request, cancellationToken), "Return request rejected.");

    [HttpPost("allocations/{id:long}/return-receive")]
    public async Task<IActionResult> ReceiveReturn(long id, [FromBody] AssetReturnReceiveRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.ReceiveReturnAsync(id, request, cancellationToken), "Asset received back into stock.");

    [HttpGet("returns/filter")]
    public async Task<IActionResult> ReturnFilter([FromQuery] AssetAllocationFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await assets.GetReturnsAsync(request, cancellationToken));
}
