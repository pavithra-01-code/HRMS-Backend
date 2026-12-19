using Hrms.Models.Common;

namespace Hrms.Models.Assets;

public sealed class AssetAccessContextDto
{
    public string Scope { get; set; } = "None";
    public bool CanManageAssets { get; set; }
    public bool CanManageCategories { get; set; }
    public bool CanRequest { get; set; }
    public bool CanApprove { get; set; }
    public bool CanAllocate { get; set; }
    public bool CanViewRegister { get; set; }
    public bool CanViewHistory { get; set; }
    public bool CanRequestForOthers { get; set; }
    public long? EmployeeId { get; set; }
    public long? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
}

public class AssetOptionDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
}

public sealed class AssetCategoryOptionDto : AssetOptionDto
{
    public string ItemType { get; set; } = "Asset";
    public bool IsLicensable { get; set; }
    public int? DefaultAssetLifeMonths { get; set; }
    public string? CodePrefix { get; set; }
    public int AvailableCount { get; set; }
}

public sealed class AssetLookupsDto
{
    public IReadOnlyList<AssetCategoryOptionDto> Categories { get; set; } = [];
    public IReadOnlyList<AssetOptionDto> Employees { get; set; } = [];
    public IReadOnlyList<AssetOptionDto> Departments { get; set; } = [];
    public IReadOnlyList<AssetOptionDto> Locations { get; set; } = [];
    public IReadOnlyList<string> ItemTypes { get; set; } = [];
    public IReadOnlyList<string> Statuses { get; set; } = [];
    public IReadOnlyList<string> Conditions { get; set; } = [];
    public IReadOnlyList<string> LicenseTypes { get; set; } = [];
    public IReadOnlyList<string> DepreciationMethods { get; set; } = [];
    public IReadOnlyList<string> RequestStatuses { get; set; } = [];
    public IReadOnlyList<string> AllocationStatuses { get; set; } = [];
    public IReadOnlyList<string> FollowUpReasons { get; set; } = [];
}

public sealed class AssetDashboardKpiDto
{
    public int TotalAssets { get; set; }
    public int TotalAccessories { get; set; }
    public int Available { get; set; }
    public int Allocated { get; set; }
    public int PendingApproval { get; set; }
    public int AwaitingStock { get; set; }
    public int PendingAcknowledgement { get; set; }
    public int LicensesExpiringSoon { get; set; }
}

public sealed class AssetCategoryFilterRequest : PagedRequest
{
    public bool? IsActive { get; set; }
    public string? ItemType { get; set; }
}

public sealed class AssetCategoryUpsertRequest
{
    public long AssetCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string? CategoryCode { get; set; }
    public string? Description { get; set; }
    public string ItemType { get; set; } = "Asset";
    public long? ResponsibleDepartmentId { get; set; }
    public string? ResponsibleRole { get; set; }
    public string? CodePrefix { get; set; }
    public int? DefaultAssetLifeMonths { get; set; }
    public bool RequiresSerialNumber { get; set; } = true;
    public bool IsLicensable { get; set; }
    public bool RequiresAcknowledgement { get; set; } = true;
    public bool RequiresReturnOnExit { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public sealed class AssetCategoryListItemDto
{
    public long AssetCategoryId { get; set; }
    public string CategoryCode { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string? Description { get; set; }
    public string ItemType { get; set; } = "Asset";
    public long? ResponsibleDepartmentId { get; set; }
    public string? ResponsibleDepartmentName { get; set; }
    public string? ResponsibleRole { get; set; }
    public string? CodePrefix { get; set; }
    public int? DefaultAssetLifeMonths { get; set; }
    public bool RequiresSerialNumber { get; set; }
    public bool IsLicensable { get; set; }
    public bool RequiresAcknowledgement { get; set; }
    public bool RequiresReturnOnExit { get; set; }
    public int AssetCount { get; set; }
    public int AvailableCount { get; set; }
    public bool IsActive { get; set; }
}

public sealed class AssetFilterRequest : PagedRequest
{
    public string? ItemType { get; set; }
    public long? AssetCategoryId { get; set; }
    public string? AssetStatus { get; set; }
    public long? LocationId { get; set; }
    public bool AvailableOnly { get; set; }
}

public sealed class AssetUpsertRequest
{
    public long AssetId { get; set; }
    public string ItemType { get; set; } = "Asset";
    public long AssetCategoryId { get; set; }
    public string AssetName { get; set; } = "";
    public string? AssetTag { get; set; }
    public string? Brand { get; set; }
    public string? ModelNumber { get; set; }
    public string? SerialNumber { get; set; }
    public int Quantity { get; set; } = 1;
    public int? AssetLifeMonths { get; set; }
    public string? DepreciationMethod { get; set; }
    public decimal? SalvageValue { get; set; }
    public DateOnly? DepreciationStartDate { get; set; }
    public bool IsLicensed { get; set; }
    public string? LicenseType { get; set; }
    public string? LicenseKey { get; set; }
    public int? LicenseSeats { get; set; }
    public DateOnly? LicenseStartDate { get; set; }
    public DateOnly? LicenseExpiryDate { get; set; }
    public string? LicenseVendor { get; set; }
    public string? VendorName { get; set; }
    public string? InvoiceNumber { get; set; }
    public long? InvoiceFileId { get; set; }
    public string? PoNumber { get; set; }
    public DateOnly? PurchaseDate { get; set; }
    public decimal? PurchaseCost { get; set; }
    public DateOnly? WarrantyExpiryDate { get; set; }
    public string AssetStatus { get; set; } = "Available";
    public string AssetCondition { get; set; } = "New";
    public long? LocationId { get; set; }
    public string? Remarks { get; set; }
}

public class AssetListItemDto
{
    public long AssetId { get; set; }
    public string AssetCode { get; set; } = "";
    public string AssetName { get; set; } = "";
    public string ItemType { get; set; } = "Asset";
    public long AssetCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string? SerialNumber { get; set; }
    public bool IsLicensed { get; set; }
    public DateOnly? LicenseExpiryDate { get; set; }
    public string? AssignedEmployee { get; set; }
    public string AssetStatus { get; set; } = "";
    public string? LocationName { get; set; }
    public string? InvoiceDocumentUrl { get; set; }
    public string? InvoiceDocumentName { get; set; }
}

public sealed class AssetHistoryItemDto
{
    public DateTime ActionDate { get; set; }
    public string Action { get; set; } = "";
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? PreviousEmployeeName { get; set; }
    public string? NewEmployeeName { get; set; }
    public string? Remarks { get; set; }
}

public sealed class AssetDetailDto : AssetListItemDto
{
    public string? AssetTag { get; set; }
    public string? Brand { get; set; }
    public string? ModelNumber { get; set; }
    public int? AssetLifeMonths { get; set; }
    public string? DepreciationMethod { get; set; }
    public decimal? SalvageValue { get; set; }
    public DateOnly? DepreciationStartDate { get; set; }
    public string? LicenseType { get; set; }
    public int? LicenseSeats { get; set; }
    public DateOnly? LicenseStartDate { get; set; }
    public string? LicenseVendor { get; set; }
    public string? VendorName { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? PoNumber { get; set; }
    public DateOnly? PurchaseDate { get; set; }
    public decimal? PurchaseCost { get; set; }
    public DateOnly? WarrantyExpiryDate { get; set; }
    public string AssetCondition { get; set; } = "New";
    public long? LocationId { get; set; }
    public string? Remarks { get; set; }
    public IReadOnlyList<AssetHistoryItemDto> History { get; set; } = [];
}

public sealed class AssetUploadedFileDto
{
    public long FileId { get; set; }
    public string Url { get; set; } = "";
    public string FileName { get; set; } = "";
}

public sealed class AssetRequestFilterRequest : PagedRequest
{
    public string? Status { get; set; }
    public bool ApprovalQueueOnly { get; set; }
}

public sealed class AssetRequestItemUpsertRequest
{
    public long AssetCategoryId { get; set; }
    public int RequestedQuantity { get; set; } = 1;
    public string? Purpose { get; set; }
}

public sealed class AssetRequestUpsertRequest
{
    public long AssetRequestId { get; set; }
    public long EmployeeId { get; set; }
    public string RequestSource { get; set; } = "Self";
    public DateOnly? RequiredDate { get; set; }
    public string? Remarks { get; set; }
    public IReadOnlyList<AssetRequestItemUpsertRequest> Items { get; set; } = [];
}

public class AssetRequestListItemDto
{
    public long AssetRequestId { get; set; }
    public string RequestNumber { get; set; } = "";
    public long EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = "";
    public string? ReportingManagerName { get; set; }
    public string RequestSource { get; set; } = "";
    public int RequestedQuantity { get; set; }
    public int AllocatedQuantity { get; set; }
    public string RequestStatus { get; set; } = "";
    public DateTime RequestedDate { get; set; }
}

public sealed class AssetRequestItemDto
{
    public long AssetRequestItemId { get; set; }
    public long AssetCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public int RequestedQuantity { get; set; }
    public int ApprovedQuantity { get; set; }
    public int AllocatedQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public string? Purpose { get; set; }
    public string FulfilmentStatus { get; set; } = "";
}

public sealed class AssetRequestDetailDto : AssetRequestListItemDto
{
    public DateOnly? RequiredDate { get; set; }
    public string? Remarks { get; set; }
    public IReadOnlyList<AssetRequestItemDto> Items { get; set; } = [];
}

public sealed class AssetApprovalItemRequest
{
    public long AssetRequestItemId { get; set; }
    public int ApprovedQuantity { get; set; }
}

public sealed class AssetApprovalDecisionRequest
{
    public string? Remarks { get; set; }
    public string? RejectionReason { get; set; }
    public IReadOnlyList<AssetApprovalItemRequest> Items { get; set; } = [];
}

public sealed class AssetFulfilmentFilterRequest : PagedRequest
{
    public bool AwaitingStockOnly { get; set; }
}

public sealed class AssetFulfilmentItemDto
{
    public long AssetRequestItemId { get; set; }
    public long AssetRequestId { get; set; }
    public string RequestNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public long AssetCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string ItemType { get; set; } = "Asset";
    public int PendingQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public string FulfilmentStatus { get; set; } = "";
    public DateOnly? ExpectedAvailabilityDate { get; set; }
    public DateTime? LastFollowUpDate { get; set; }
    public string? FollowUpRemarks { get; set; }
    public int AgeingDays { get; set; }
    public bool IsEtaOverdue { get; set; }
}

public sealed class AssetFollowUpRequest
{
    public string? FollowUpReason { get; set; }
    public DateOnly? ExpectedAvailabilityDate { get; set; }
    public string? FollowUpRemarks { get; set; }
}

public sealed class AssetAllocationCreateRequest
{
    public long AssetRequestItemId { get; set; }
    public long AssetId { get; set; }
    public string? ConditionAtAllocation { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public string? Remarks { get; set; }
}

public sealed class AssetAdHocAllocationCreateRequest
{
    public long EmployeeId { get; set; }
    public Guid? EmployeePublicId { get; set; }
    public long AssetId { get; set; }
    public string? ConditionAtAllocation { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public string? Remarks { get; set; }
    /// <summary>When false, allocation starts as Allocated without forcing employee acknowledgement.</summary>
    public bool RequiresAcknowledgement { get; set; } = true;
}

public sealed class AssetAllocationFilterRequest : PagedRequest
{
    public string? Status { get; set; }
    public bool ReturnQueueOnly { get; set; }
    public long? EmployeeId { get; set; }
    public Guid? EmployeePublicId { get; set; }
    public bool CurrentOnly { get; set; }
}

public sealed class AssetAllocationListItemDto
{
    public long AssetAllocationId { get; set; }
    public Guid AllocationPublicId { get; set; }
    public long AssetId { get; set; }
    public string AssetCode { get; set; } = "";
    public string AssetName { get; set; } = "";
    public string? CategoryName { get; set; }
    public string? SerialNumber { get; set; }
    public string? Brand { get; set; }
    public string? ModelNumber { get; set; }
    public long EmployeeId { get; set; }
    public Guid? EmployeePublicId { get; set; }
    public string EmployeeName { get; set; } = "";
    public string? EmployeeCode { get; set; }
    public DateTime AllocatedDate { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public string? ConditionAtAllocation { get; set; }
    public string AllocationStatus { get; set; } = "";
    public bool EmployeeAcknowledged { get; set; }
    public DateTime? AcknowledgedDate { get; set; }
    public bool IsCurrent { get; set; }
    public DateTime? ReturnRequestDate { get; set; }
    public string? ReturnRequestReason { get; set; }
    public string? Remarks { get; set; }
}

public sealed class AssetEmployeeAcknowledgeRequest
{
    public string? ConditionAtReceipt { get; set; }
    public string? Remarks { get; set; }
    public bool ReportIssue { get; set; }
}

public sealed class AssetOnboardingAssignRequest
{
    public Guid? EmployeePublicId { get; set; }
    public long EmployeeId { get; set; }
    public IReadOnlyList<long> AssetIds { get; set; } = [];
    public string? ConditionAtAllocation { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public bool RequiresAcknowledgement { get; set; } = true;
    public string? Remarks { get; set; }
}

/// <summary>Create a register asset and allocate it in one step (onboarding "Other" path).</summary>
public sealed class AssetOnboardingCustomAssignRequest
{
    public Guid? EmployeePublicId { get; set; }
    public long EmployeeId { get; set; }
    public long AssetCategoryId { get; set; }
    public string AssetName { get; set; } = "";
    public string ItemType { get; set; } = "Asset";
    public string? SerialNumber { get; set; }
    public string? Brand { get; set; }
    public string? ModelNumber { get; set; }
    public string? AssetTag { get; set; }
    public long? LocationId { get; set; }
    public string? ConditionAtAllocation { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public bool RequiresAcknowledgement { get; set; } = true;
    public string? Remarks { get; set; }
}

public sealed class AssetOnboardingSummaryDto
{
    public int Assigned { get; set; }
    public int PendingAcknowledgement { get; set; }
    public int Acknowledged { get; set; }
    public int AvailableInventory { get; set; }
}

public sealed class AssetTransferRequest
{
    public long ToEmployeeId { get; set; }
    public string? ConditionAtTransfer { get; set; }
    public string? TransferReason { get; set; }
}

public sealed class AssetReturnDecisionRequest
{
    public string? RejectionReason { get; set; }
    public string? Remarks { get; set; }
}

public sealed class AssetReturnReceiveRequest
{
    public string? ConditionAtReturn { get; set; }
    public string? ReturnStatus { get; set; }
    public decimal? RecoveryCost { get; set; }
    public bool SendForMaintenance { get; set; }
    public string? DamageDescription { get; set; }
    public string? Remarks { get; set; }
}
