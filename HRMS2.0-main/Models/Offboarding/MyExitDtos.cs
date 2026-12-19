namespace Hrms.Models.Offboarding;

public sealed record MyExitContextDto(
    bool Available,
    string? BlockedMessage,
    Guid? EmployeeId,
    string EmployeeName,
    string? EmployeeCode,
    string? DesignationName,
    string? DepartmentName,
    string? LocationName,
    DateOnly? DateOfJoining,
    string? ReportingManagerName,
    string? CompanyEmail,
    string? ExistingPersonalEmail,
    int DefaultNoticeDays,
    bool HasOpenExit,
    Guid? OpenExitId,
    string? OpenExitStatus,
    IReadOnlyList<string> ExitReasons,
    bool HasReportingManager = true,
    string? PhoneDialCode = null,
    string? ExistingPersonalMobile = null,
    string? ExpectedLastWorkingDate = null,
    string? EmploymentEntity = null,
    string? EmploymentEntityClassification = null,
    string? HrPartnerName = null,
    string? SecondaryManagerName = null,
    bool HasSecondaryManager = false,
    string? HelpEmail = null,
    string? HelpPhone = null);

public sealed record ExitFormDto(
    bool? WouldWorkAgain,
    bool? WouldRecommend,
    bool? MetExpectations,
    string? MostMeaningfulAspect,
    string? LeastSatisfyingAspect,
    string? ImprovementSuggestions);

public sealed record ExitHistoryDto(string Action, string? ToStatus, DateTime CreatedDate, string? Remarks);

public sealed record MyExitCaseDto(
    Guid Id,
    string CaseNumber,
    string SeparationType,
    string Status,
    string? PersonalEmail,
    DateOnly? ResignationDate,
    DateOnly? EffectiveDate,
    int? NoticePeriodDays,
    DateOnly? ProposedLastWorkingDate,
    DateOnly? LastWorkingDate,
    DateOnly? ConfirmedLastWorkingDate,
    string? Reason,
    string? OtherReason,
    string? Details,
    DateTime? ManagerReviewedDate,
    DateTime? ApprovedDate,
    string? ClarificationRemarks,
    ExitFormDto? ExitForm,
    string HandoverStatus,
    string? HandoverRecipient,
    string? HandoverKeyContacts,
    string? HandoverCriticalSystems,
    string? HandoverOpenItemsJson,
    string? HandoverPendingApprovals,
    string? HandoverDocsLocation,
    string? HandoverPlanNotes,
    IReadOnlyList<ExitHistoryDto> History,
    string? AssetHandoverPackageStatus = null,
    string? AssetHandoverStatusLabel = null,
    string? InitiationType = null,
    string? PersonalMobile = null,
    string? NoticePeriodStatus = null,
    DateTime? DeclarationAcceptedAt = null,
    DateOnly? NoticePeriodStartDate = null,
    DateOnly? ContractualNoticeEndDate = null,
    string? NextAction = null,
    string? ReportingManagerName = null,
    string? SecondaryManagerName = null,
    string? ManagerRemarks = null,
    string? ApprovalRemarks = null,
    ParallelApprovalSummaryDto? ParallelApprovals = null);

public sealed record SubmitMyExitDto(
    string? PersonalEmail,
    DateOnly? ResignationDate,
    DateOnly? ProposedLastWorkingDate,
    int? NoticePeriodDays,
    string? Reason,
    string? OtherReason,
    string? Details,
    ExitFormDto? ExitForm,
    string? PersonalMobile = null,
    string? NoticePeriodStatus = null,
    bool DeclarationAccepted = false);

public sealed record SubmitExitHandoverDto(
    string? Recipient,
    string? CriticalSystems,
    string? OpenItemsJson,
    string? PendingApprovals,
    string? KeyContacts,
    string? DocsLocation,
    string? Notes);

public sealed record MyExitAttachmentDto(
    Guid Id,
    string FileName,
    string? ContentType,
    long FileSizeBytes,
    string DocumentStatus,
    DateTime UploadedDate);

public sealed record MyExitAssetDto(
    Guid Id,
    long AllocationId,
    string AssetCode,
    string AssetName,
    string AllocationStatus,
    DateTime AllocatedDate,
    bool IsCurrent,
    DateTime? ReturnRequestDate,
    string? AssetCategory,
    string? SerialNumber,
    string? ConditionAtReturn,
    string? Remarks,
    DateTime? ActualReturnDate,
    bool EmployeeAcknowledged,
    string? ConditionAtAllocation,
    DateOnly? ExpectedReturnDate,
    string? Brand,
    string? ModelNumber,
    bool RequiresAcknowledgement,
    DateTime? AcknowledgedDate);

public sealed class MyExitAssetUpdateDto
{
    public string? ConditionAtReturn { get; set; }
    public string? Remarks { get; set; }
    public bool MarkReturnRequested { get; set; }
}

public sealed class MyExitAssetAcknowledgeDto
{
    public string? ConditionAtReceipt { get; set; }
    public string? Remarks { get; set; }
    public bool ReportIssue { get; set; }
    public bool ConfirmReceipt { get; set; } = true;
}

public sealed class SubmitMyExitAssetHandoverDto
{
    public DateOnly? HandoverDate { get; set; }
    public string? HandoverLocation { get; set; }
    public string? Remarks { get; set; }
}

public sealed record MyExitLetterDto(
    Guid Id,
    string DocumentType,
    string Title,
    int DocumentVersion,
    string DocumentStatus,
    DateTime? PublishedDate,
    DateTime? SentDate,
    bool CanDownload);

public sealed record MyExitLetterFileDto(
    byte[] Content,
    string FileName,
    string ContentType);

/// <summary>Read-only settlement summary for employee Final Settlement tab.</summary>
public sealed record MyExitSettlementSummaryDto(
    bool Available,
    string? Message,
    string? SettlementStatus,
    decimal? GrossAmount,
    decimal? NetAmount,
    decimal? DeductionAmount,
    string? PaymentStatus,
    DateOnly? PaymentDate,
    bool CanAcknowledge,
    bool Acknowledged);
