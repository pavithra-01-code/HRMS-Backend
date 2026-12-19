#nullable enable
namespace Hrms.Models.Leave;

public sealed record SplPolicyDto(
    Guid Id,
    Guid? BranchId,
    Guid? LeaveTypeId,
    bool IsEnabled,
    string LeaveName,
    string LeaveCode,
    string? Description,
    string Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    short LeaveYear,
    IReadOnlyList<string> ApplicableCategories,
    bool EnableSalaryStructureEligibility,
    IReadOnlyList<Guid> EligibleSalaryStructureIds,
    bool EnableManualLeaderEligibility,
    bool EnableAutoEligibilityValidation,
    bool AllowHrEligibilityOverride,
    string EntitlementMethod,
    decimal? FixedEntitlementDays,
    string RenewalFrequency,
    bool AnnualRenewalEnabled,
    DateOnly? EntitlementEffectiveDate,
    DateOnly? EntitlementExpiryDate,
    bool CarryForwardEnabled,
    decimal? MaxCarryForwardDays,
    string ExpiryHandling,
    decimal? MaxEntitlementDays,
    bool AllowAdditionalGrants,
    bool AllowNegativeBalance,
    bool TransfersEnabled,
    bool AllowTransferToAnyActiveEmployee,
    IReadOnlyList<Guid> AllowedRecipientDepartmentIds,
    IReadOnlyList<string> AllowedRecipientCategories,
    bool AllowMultipleTransfers,
    decimal? MaxDaysPerTransfer,
    decimal? MaxCumulativeDaysPerRecipient,
    bool AllowPartialDayTransfer,
    decimal MinTransferableUnit,
    bool RequireTransferReason,
    bool RequireTransferRemarks,
    bool RequireTransferApproval,
    bool AllowTransferCancellation,
    bool AllowTransferReversal,
    bool AllowSelfTransfer,
    bool AllowRecipientRedistribution,
    string TransferApprovalMode,
    string LeaveApplicationApprovalMode,
    int ConfigurationVersion,
    DateTime? ModifiedDate);

public sealed record SaveSplPolicyDto(
    Guid? BranchId,
    bool IsEnabled,
    string LeaveName,
    string LeaveCode,
    string? Description,
    string Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    short LeaveYear,
    IReadOnlyList<string>? ApplicableCategories,
    bool EnableSalaryStructureEligibility,
    IReadOnlyList<Guid>? EligibleSalaryStructureIds,
    bool EnableManualLeaderEligibility,
    bool EnableAutoEligibilityValidation,
    bool AllowHrEligibilityOverride,
    string EntitlementMethod,
    decimal? FixedEntitlementDays,
    string RenewalFrequency,
    bool AnnualRenewalEnabled,
    DateOnly? EntitlementEffectiveDate,
    DateOnly? EntitlementExpiryDate,
    bool CarryForwardEnabled,
    decimal? MaxCarryForwardDays,
    string ExpiryHandling,
    decimal? MaxEntitlementDays,
    bool AllowAdditionalGrants,
    bool AllowNegativeBalance,
    bool TransfersEnabled,
    bool AllowTransferToAnyActiveEmployee,
    IReadOnlyList<Guid>? AllowedRecipientDepartmentIds,
    IReadOnlyList<string>? AllowedRecipientCategories,
    bool AllowMultipleTransfers,
    decimal? MaxDaysPerTransfer,
    decimal? MaxCumulativeDaysPerRecipient,
    bool AllowPartialDayTransfer,
    decimal MinTransferableUnit,
    bool RequireTransferReason,
    bool RequireTransferRemarks,
    bool RequireTransferApproval,
    bool AllowTransferCancellation,
    bool AllowTransferReversal,
    bool AllowSelfTransfer,
    bool AllowRecipientRedistribution,
    string TransferApprovalMode,
    string LeaveApplicationApprovalMode);

public sealed record SplLookupItemDto(Guid Id, string Name, string? Code = null);

public sealed record SplEmployeeLookupDto(
    Guid Id,
    string EmployeeCode,
    string Name,
    string? DepartmentName,
    string? DesignationName,
    string? SalaryStructureName,
    bool IsActive,
    decimal CurrentSplBalance);

public sealed record SplLookupsDto(
    IReadOnlyList<SplLookupItemDto> SalaryStructures,
    IReadOnlyList<SplLookupItemDto> Departments,
    IReadOnlyList<SplLookupItemDto> Branches,
    IReadOnlyList<string> EmploymentTypes,
    IReadOnlyList<SplEmployeeLookupDto> ActiveEmployees);

public sealed record SplLeaderEligibilityDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    string? DesignationName,
    string? SalaryStructureName,
    string SourceType,
    decimal? IndividualEntitlementDays,
    bool IsHrOverride,
    string? OverrideReason,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    bool MeetsSalaryStructureRule,
    bool CurrentlyEligible);

public sealed record SaveSplLeaderEligibilityDto(
    Guid EmployeeId,
    decimal? IndividualEntitlementDays,
    bool IsHrOverride,
    string? OverrideReason,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record SplInitialLeaderCandidateDto(
    string SearchName,
    string MatchStatus, // Matched | Ambiguous | NotFound | AlreadyConfigured
    IReadOnlyList<SplEmployeeLookupDto> Matches);

public sealed record SplSeedInitialLeadersResultDto(
    int AddedCount,
    int AlreadyPresentCount,
    int SalaryStructuresLinkedCount,
    IReadOnlyList<SplInitialLeaderCandidateDto> Candidates);

public sealed record GrantSplEntitlementDto(
    Guid EmployeeId,
    short LeaveYear,
    string GrantType,
    decimal GrantedDays,
    decimal CarriedForwardDays,
    DateOnly? EffectiveDate,
    DateOnly? ExpiryDate,
    string? Remarks);

public sealed record SplEntitlementGrantDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    short LeaveYear,
    string GrantType,
    decimal GrantedDays,
    decimal CarriedForwardDays,
    DateOnly EffectiveDate,
    DateOnly? ExpiryDate,
    string? Remarks,
    DateTime CreatedDate);

public sealed record SplDashboardSummaryDto(
    decimal TotalEntitlement,
    decimal TotalTransferred,
    decimal TotalConsumed,
    decimal PendingTransfers,
    decimal AvailableBalance);

public sealed record SplLeaderRowDto(
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    string? DesignationName,
    string? SalaryStructureName,
    decimal OriginalEntitlement,
    decimal ReceivedDays,
    decimal TransferredDays,
    decimal ConsumedDays,
    decimal PendingTransferDays,
    decimal AvailableBalance,
    string PolicyStatus,
    bool CanTransfer);

public sealed record SplLeadershipDashboardDto(
    bool CanViewOrgWide,
    bool IsAuthorizedLeader,
    bool PolicyEnabled,
    string LeaveName,
    string LeaveCode,
    short LeaveYear,
    SplDashboardSummaryDto Summary,
    IReadOnlyList<SplLeaderRowDto> Leaders);

public sealed record CreateSplTransferDto(
    Guid? SourceEmployeeId,
    Guid RecipientEmployeeId,
    decimal Days,
    DateOnly? EffectiveDate,
    DateOnly? ExpiryDate,
    string Reason,
    string? Remarks,
    string? IdempotencyKey);

public sealed record SplTransferDecisionDto(string? Remarks);

public sealed record ReverseSplTransferDto(decimal? ReverseDays, string Reason);

public sealed record SplTransferDto(
    Guid Id,
    short LeaveYear,
    Guid SourceEmployeeId,
    string SourceEmployeeCode,
    string SourceEmployeeName,
    Guid RecipientEmployeeId,
    string RecipientEmployeeCode,
    string RecipientEmployeeName,
    string? RecipientDepartmentName,
    Guid OriginalOwnerEmployeeId,
    string OriginalOwnerName,
    decimal Days,
    decimal ConsumedDays,
    decimal ReservedDays,
    decimal ReversedDays,
    decimal ReversibleDays,
    DateTime TransferDate,
    DateOnly EffectiveDate,
    DateOnly? ExpiryDate,
    string Reason,
    string? Remarks,
    string TransferStatus,
    string ApprovalStatus,
    string? RejectionReason,
    string? CreatedByName);

public sealed record SplTransactionDto(
    Guid Id,
    short LeaveYear,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string TransactionType,
    decimal CreditDays,
    decimal DebitDays,
    Guid? ReferenceTransferId,
    Guid? ReferenceLeaveRequestId,
    string? OriginalOwnerName,
    string Description,
    DateTime TransactionDate);

public sealed record MySplSummaryDto(
    bool PolicyEnabled,
    Guid? LeaveTypeId,
    string LeaveName,
    string LeaveCode,
    short LeaveYear,
    bool IsAuthorizedLeader,
    bool CanTransfer,
    decimal AvailableSpl,
    decimal EntitledSpl,
    decimal ReceivedSpl,
    decimal TransferredOutSpl,
    decimal ConsumedSpl,
    decimal PendingApprovalSpl,
    IReadOnlyList<SplTransactionDto> Transactions);

public sealed record SplReportFilterRequest(
    short? LeaveYear,
    Guid? EmployeeId,
    Guid? LeaderId,
    Guid? DepartmentId,
    Guid? SalaryStructureId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? TransferStatus,
    string? LeaveStatus);

public sealed record SplReportRowDto(
    Guid TransferId,
    DateTime TransferDate,
    string OriginalOwnerName,
    string FromLeaderCode,
    string FromLeaderName,
    string? FromSalaryStructure,
    string ToEmployeeCode,
    string ToEmployeeName,
    string? ToDepartment,
    decimal TransferredDays,
    decimal ConsumedDays,
    decimal ReservedDays,
    decimal ReversedDays,
    decimal RemainingDays,
    string TransferStatus,
    string ApprovalStatus,
    DateOnly EffectiveDate,
    DateOnly? ExpiryDate,
    string Reason);

public sealed record SplReportDto(
    SplDashboardSummaryDto Summary,
    IReadOnlyList<SplReportRowDto> Rows,
    IReadOnlyList<SplAuditLogDto> RecentAuditLogs);

public sealed record SplAuditLogDto(
    Guid Id,
    string Action,
    string EntityType,
    Guid? EntityPublicId,
    string? Remarks,
    string? PerformedByName,
    DateTime PerformedAt);
