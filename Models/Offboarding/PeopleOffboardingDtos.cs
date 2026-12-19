namespace Hrms.Models.Offboarding;

public sealed class PeopleOffboardingFilterRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public string? SearchTerm { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? SeparationType { get; set; }
    public string? Status { get; set; }
    public string? Stage { get; set; }
    public bool? OverdueOnly { get; set; }
    public bool? OpenOnly { get; set; }
}

public sealed record PeopleOffboardingAccessDto(
    bool CanCreate,
    bool CanEdit,
    bool CanApprove,
    bool CanComplete,
    bool CanRecordSettlementPayment = false,
    bool CanViewDeactivationReadiness = false,
    bool CanDeactivateAccount = false,
    bool CanCompleteOffboarding = false,
    bool CanApproveException = false);

public sealed record PeopleOffboardingClosureBlockerDto(string Code, string Message);

public sealed record PeopleOffboardingClosureExceptionDto(
    Guid Id,
    string Category,
    string Status,
    string Reason,
    string? Resolution,
    DateTime? ResolvedDate);

public sealed record PeopleOffboardingDeactivationReadinessDto(
    Guid OffboardingId,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string CaseStatus,
    bool EmployeeIsActive,
    bool UserAccountActive,
    int LinkedUserCount,
    DateOnly? ConfirmedLastWorkingDate,
    string? SettlementStatus,
    bool SettlementSatisfied,
    string HandoverStatus,
    int OpenAssetCount,
    bool AssetsSatisfied,
    bool ExitInterviewCompleted,
    bool FeedbackFormAssigned,
    bool FeedbackFinalized,
    bool FeedbackSatisfied,
    bool RelievingLetterGenerated,
    bool ExperienceLetterGenerated,
    bool LettersPublished,
    bool PersonalEmailVerified,
    bool LettersSent,
    bool AccountDeactivated,
    DateTime? AccountDeactivatedDate,
    bool AccountDeactivationSatisfied,
    bool CanDeactivate,
    bool CanComplete,
    IReadOnlyList<PeopleOffboardingClosureBlockerDto> DeactivationBlockers,
    IReadOnlyList<PeopleOffboardingClosureBlockerDto> CompletionBlockers,
    IReadOnlyList<PeopleOffboardingClosureExceptionDto> ApprovedExceptions,
    string SessionRevocationNote);

public sealed record PeopleOffboardingKpiDto(
    int TotalOpen,
    int PendingApproval,
    int InNotice,
    int ExitInProgress,
    int OverdueLastWorkingDay,
    int CompletedThisMonth);

public sealed record PeopleOffboardingLookupItemDto(Guid Id, string Name, string? Code);

public sealed record PeopleOffboardingLookupsDto(
    IReadOnlyList<PeopleOffboardingLookupItemDto> Employees,
    IReadOnlyList<string> SeparationTypes,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<string> ExitReasons);

public sealed record PeopleOffboardingNoticePolicyDto(
    Guid Id,
    string SeparationType,
    int NoticeDays,
    bool IsActive);

public sealed record PeopleOffboardingHistoryDto(
    long Id,
    string Action,
    string? FromStatus,
    string? ToStatus,
    string? Remarks,
    DateTime CreatedDate);

public sealed record PeopleOffboardingDocumentDto(
    Guid Id,
    string DocumentType,
    string DocumentStatus,
    string EmailStatus,
    string? FileName,
    string? SentTo,
    DateTime? SentDate,
    int DocumentVersion = 1,
    DateTime? PublishedDate = null);

public sealed record PeopleOffboardingExceptionDto(
    Guid Id,
    string Category,
    string Severity,
    string Reason,
    string Status,
    string? Resolution);

public sealed record PeopleOffboardingListDto(
    Guid Id,
    string CaseNumber,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string? DesignationName,
    string SeparationType,
    string Status,
    DateOnly? LastWorkingDate,
    DateOnly? ConfirmedLastWorkingDate,
    string NextAction,
    string NextActionKey,
    int OpenAssetCount,
    int OpenExceptionCount,
    bool ExitInterviewCompleted,
    bool AccountDeactivated,
    bool RelievingLetterGenerated,
    bool ExperienceLetterGenerated,
    bool PersonalEmailVerified,
    string? PersonalEmail,
    string FinalSettlementDocumentStatus,
    string HandoverStatus,
    string HandoverClientTransferStatus);

public sealed record PeopleOffboardingDetailDto(
    Guid Id,
    string CaseNumber,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string? DesignationName,
    string SeparationType,
    string Status,
    DateOnly EffectiveDate,
    DateOnly? NoticePeriodStartDate,
    int? NoticePeriodDays,
    DateOnly? LastWorkingDate,
    DateOnly? ConfirmedLastWorkingDate,
    string? Reason,
    string? OtherReason,
    string? Details,
    string? PersonalEmail,
    bool PersonalEmailVerified,
    bool ExitInterviewCompleted,
    bool AccountDeactivated,
    bool RelievingLetterGenerated,
    bool ExperienceLetterGenerated,
    string FinalSettlementDocumentStatus,
    int OpenAssetCount,
    int OpenExceptionCount,
    string HandoverStatus,
    string HandoverClientTransferStatus,
    string? HandoverPlanNotes,
    string? HandoverRecipient,
    string? HandoverCriticalSystems,
    string? HandoverOpenItemsJson,
    string? HandoverPendingApprovals,
    string? HandoverKeyContacts,
    string? HandoverDocsLocation,
    string NextAction,
    string NextActionKey,
    IReadOnlyList<PeopleOffboardingHistoryDto> History,
    IReadOnlyList<PeopleOffboardingDocumentDto> Documents,
    IReadOnlyList<PeopleOffboardingExceptionDto> Exceptions,
    string? InitiationType = null,
    string? PersonalMobile = null);

public sealed class CreatePeopleOffboardingDto
{
    public Guid EmployeeId { get; set; }
    public string SeparationType { get; set; } = "Resignation";
    public DateOnly EffectiveDate { get; set; }
    public int? NoticePeriodDays { get; set; }
    public DateOnly? LastWorkingDate { get; set; }
    public string? PersonalEmail { get; set; }
    public string? PersonalMobile { get; set; }
    public string? Reason { get; set; }
    public string? OtherReason { get; set; }
    public string? Details { get; set; }
    public bool CreateResignationRecord { get; set; }
}

public sealed class PeopleOffboardingRemarksDto
{
    public string? Remarks { get; set; }
}

public sealed class ConfirmPeopleOffboardingDatesDto
{
    public DateOnly? NoticePeriodStartDate { get; set; }
    public int? NoticePeriodDays { get; set; }
    public DateOnly? LastWorkingDate { get; set; }
}

public sealed class SubmitPeopleHandoverPlanDto
{
    public string? Notes { get; set; }
    public string? Recipient { get; set; }
    public string? CriticalSystems { get; set; }
    public string? OpenItemsJson { get; set; }
    public string? PendingApprovals { get; set; }
    public string? KeyContacts { get; set; }
    public string? DocsLocation { get; set; }
}

public sealed class GeneratePeopleExitDocumentDto
{
    public string DocumentType { get; set; } = "";
    public bool CreateNewVersion { get; set; }
}

public sealed class SendPeopleExitDocumentsDto
{
    public bool SendExperienceLetter { get; set; } = true;
    public bool SendRelievingLetter { get; set; } = true;
    /// <summary>When true, re-attempt SMTP for letters already marked Sent.</summary>
    public bool ForceResend { get; set; }
}

public sealed record ExitDocumentSendItemResultDto(
    Guid DocumentId,
    string DocumentType,
    int DocumentVersion,
    string Outcome,
    string? Message);

public sealed record SendPeopleExitDocumentsResultDto(
    PeopleOffboardingDetailDto Detail,
    string RecipientEmail,
    IReadOnlyList<ExitDocumentSendItemResultDto> Results,
    string Summary);

public sealed class CreatePeopleOffboardingExceptionDto
{
    public string Category { get; set; } = "Clearance";
    public string Severity { get; set; } = "High";
    public string Reason { get; set; } = "";
}

public sealed class ResolvePeopleOffboardingExceptionDto
{
    public string? Resolution { get; set; }
}

public sealed record SyncPeopleOffboardingResultDto(int Created, int Skipped, string Message);

public sealed record PeopleExitDocumentPreviewDto(string Title, string Html);

public sealed record PeopleExitAssetDto(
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
    string? VerifiedByName = null,
    bool IsManual = false,
    bool IsMandatory = true,
    Guid? AllocationPublicId = null);

public sealed record PeopleAssignableExitAssetDto(
    Guid AllocationId,
    string AssetCode,
    string AssetName,
    string? AssetCategory,
    string? SerialNumber,
    DateTime AllocatedDate,
    string? CurrentCondition);

public sealed class PeopleExitAssetChecklistAddDto
{
    /// <summary>assigned | manual</summary>
    public string Mode { get; set; } = "assigned";
    public Guid? AllocationId { get; set; }
    public string? AssetName { get; set; }
    public string? AssetCategory { get; set; }
    public string? AssetCode { get; set; }
    public string? SerialNumber { get; set; }
    public string? ExpectedCondition { get; set; }
    public bool IsMandatory { get; set; } = true;
    public string? Remarks { get; set; }
}

public sealed class PeopleExitAssetReceiveDto
{
    public string? ConditionAtReturn { get; set; }
    public decimal? RecoveryCost { get; set; }
    public string? Remarks { get; set; }
}

public sealed class PeopleExitAssetUpdateDto
{
    public string? ConditionAtReturn { get; set; }
    public string? Remarks { get; set; }
    public bool MarkReturnRequested { get; set; }
}

public sealed class PeopleExitAssetAddDto
{
    public Guid AssetId { get; set; }
    public string? ConditionAtAllocation { get; set; }
    public string? Remarks { get; set; }
}

public sealed class PeopleExitAssetMarkReturnedDto
{
    /// <summary>Preferred: AssetHandoverItem public IDs.</summary>
    public List<Guid> ChecklistItemIds { get; set; } = [];
    /// <summary>Legacy alias for ChecklistItemIds (same semantics).</summary>
    public List<Guid> AllocationIds { get; set; } = [];
    public string? ConditionAtReturn { get; set; }
    public string? Remarks { get; set; }
}

public sealed class PeopleAssetHandoverItemUpdateDto
{
    public string? ConditionAtReturn { get; set; }
    public string? Remarks { get; set; }
}

public sealed record PeopleExitAvailableAssetDto(
    Guid Id,
    long AssetId,
    string AssetCode,
    string AssetName,
    string? CategoryName,
    string? SerialNumber);

public sealed record PeopleAssetHandoverReceiverDto(Guid Id, string Name, string? Title);

public sealed record PeopleAssetHandoverActivityDto(string Key, string Label, bool Completed);

public sealed record PeopleAssetHandoverHistoryDto(
    long Id,
    string Action,
    string? FromStatus,
    string? ToStatus,
    string? Remarks,
    DateTime CreatedDate,
    string? ActorName);

public sealed record PeopleAssetHandoverPackageDto(
    Guid Id,
    string Status,
    DateOnly? HandoverDate,
    string? HandoverLocation,
    Guid? ReceivedByUserId,
    string? ReceivedByName,
    string? Remarks,
    string? ReportingManagerName,
    IReadOnlyList<string> Locations,
    IReadOnlyList<PeopleAssetHandoverReceiverDto> Receivers,
    IReadOnlyList<PeopleExitAssetDto> Assets,
    IReadOnlyList<MyExitAttachmentDto> Evidence,
    IReadOnlyList<PeopleAssetHandoverActivityDto> Activities,
    int ReturnedCount,
    int TotalCurrentCount,
    int ActivitiesCompleted,
    int ActivitiesTotal,
    int StepIndex,
    bool CanEdit,
    bool CanSubmit,
    bool CanApprove,
    bool CanMarkReturned,
    bool CanReject = false,
    string HandoverStatusLabel = "Not Started",
    string CaseNumber = "",
    string EmployeeName = "",
    string EmployeeCode = "",
    string? DepartmentName = null,
    string? DesignationName = null,
    DateOnly? LastWorkingDate = null,
    DateOnly? HandoverDueDate = null,
    int PendingAssetCount = 0,
    int OpenExceptionCount = 0,
    IReadOnlyList<PeopleOffboardingExceptionDto>? Exceptions = null,
    IReadOnlyList<PeopleAssetHandoverHistoryDto>? History = null);

public sealed class PeopleAssetHandoverBoardRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SearchTerm { get; set; }
    public string? HandoverStatus { get; set; }
}

public sealed record PeopleAssetHandoverBoardSummaryDto(
    int TotalCases,
    int NotStarted,
    int InProgress,
    int PendingVerification,
    int Cleared,
    int WithExceptions);

public sealed record PeopleAssetHandoverBoardRowDto(
    Guid Id,
    string CaseNumber,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string? DesignationName,
    string? ReportingManagerName,
    DateOnly? LastWorkingDate,
    DateOnly? HandoverDueDate,
    int AssignedAssetCount,
    int ReturnedAssetCount,
    int PendingAssetCount,
    int ExceptionCount,
    string HandoverStatus,
    string PackageStatus,
    DateTime? LastUpdatedUtc);

public sealed record PeopleAssetHandoverBoardDto(
    PeopleAssetHandoverBoardSummaryDto Summary,
    IReadOnlyList<PeopleAssetHandoverBoardRowDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

public sealed class UpsertPeopleAssetHandoverDto
{
    public DateOnly? HandoverDate { get; set; }
    public string? HandoverLocation { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public string? Remarks { get; set; }
}

public sealed record PeopleSettlementLineDto(
    string Key,
    string Label,
    string Kind,
    decimal Amount);

public sealed record PeopleSettlementConfirmationDto(
    Guid Id,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string DocumentStatus,
    DateTime UploadedDate);

public sealed record PeopleSettlementComponentBreakdownDto(
    string Code,
    string Name,
    string ComponentType,
    decimal Amount);

public sealed record PeopleSettlementAttendanceSnapshotDto(
    decimal WorkingDays,
    decimal DaysWorked,
    decimal LeaveDays,
    decimal LateDays,
    decimal PaidLeaveDays,
    decimal NightShiftDays,
    int AttendanceRowCount);

public sealed record PeopleSettlementRecoveryItemDto(
    string Category,
    string LineKey,
    string Kind,
    Guid SourceId,
    string SourceType,
    string Reference,
    decimal SuggestedAmount,
    decimal AppliedAmount,
    string Eligibility,
    string Explanation,
    bool ManuallyAdjusted,
    string? ExclusionReason = null);

public sealed record PeopleSettlementLeaveEncashmentDto(
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    decimal BalanceDays,
    decimal AlreadyEncachedDays,
    decimal EligibleDays,
    decimal EncashableDays,
    string? SalaryBasis,
    decimal? DayDivisor,
    decimal? DailyRate,
    decimal Amount,
    string Eligibility,
    string Explanation,
    string Formula);

public sealed record PeopleSettlementStatutoryItemDto(
    string Code,
    string Name,
    decimal Amount,
    bool IsEmployeeDeduction,
    string Eligibility,
    string Explanation);

public sealed record PeopleSettlementCalculationDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly ConfirmedLwd,
    DateOnly? PaidThroughDate,
    DateOnly JoinDate,
    string PeriodBasisNote,
    decimal MasterSalary,
    string? SalaryStructureName,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    decimal PendingSalaryAmount,
    bool PendingSalaryManuallyAdjusted,
    DateTime CalculatedAt,
    string? CalculatedByDisplayName,
    PeopleSettlementAttendanceSnapshotDto Attendance,
    IReadOnlyList<PeopleSettlementComponentBreakdownDto> EarningsBreakdown,
    IReadOnlyList<PeopleSettlementComponentBreakdownDto> DeductionBreakdown,
    string Engine = "SalaryCalculationEngine",
    IReadOnlyList<PeopleSettlementRecoveryItemDto>? Recoveries = null,
    IReadOnlyList<string>? ManualLineKeys = null,
    IReadOnlyList<string>? Warnings = null,
    IReadOnlyList<PeopleSettlementLeaveEncashmentDto>? LeaveEncashments = null,
    IReadOnlyList<PeopleSettlementStatutoryItemDto>? StatutoryItems = null);

public sealed record PeopleSettlementPaymentDto(
    decimal ApprovedNetAmount,
    decimal? PaidAmount,
    DateOnly? PaymentDate,
    string? PaymentMode,
    string? TransactionReference,
    DateTime? PaidAt,
    string? PaidByDisplayName,
    string? PaymentRemarks,
    bool IsZeroBalance,
    bool IsNegativeHold,
    Guid? EvidenceDocumentId = null);

public sealed record PeopleSettlementDto(
    Guid Id,
    string Status,
    DateOnly SettlementDate,
    decimal GrossAmount,
    decimal DeductionAmount,
    decimal NetAmount,
    string? PaymentReference,
    string? Remarks,
    string? UanMasked,
    string? PanMasked,
    IReadOnlyList<PeopleSettlementLineDto> Lines,
    bool CanEdit,
    bool CanSubmit,
    bool CanApprove,
    bool CanReject,
    IReadOnlyList<PeopleSettlementConfirmationDto>? ConfirmationDocuments = null,
    IReadOnlyList<PeopleOffboardingHistoryDto>? History = null,
    bool CanCalculate = false,
    PeopleSettlementCalculationDto? Calculation = null,
    DateOnly? ConfirmedLastWorkingDate = null,
    bool CanMarkPaid = false,
    bool CanCompleteSettlement = false,
    PeopleSettlementPaymentDto? Payment = null);

public sealed class SettlementRecoveryExclusionDto
{
    public Guid SourceId { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class MarkSettlementPaidDto
{
    public DateOnly PaymentDate { get; set; }
    public string PaymentMode { get; set; } = "";
    public string? TransactionReference { get; set; }
    public string? Remarks { get; set; }
    /// <summary>Client confirmation of amount; server compares to approved NetAmount.</summary>
    public decimal? ConfirmedAmount { get; set; }
    /// <summary>Required when approved net is zero.</summary>
    public bool ConfirmZeroBalance { get; set; }
}

public sealed class UpsertPeopleSettlementDto
{
    public DateOnly? SettlementDate { get; set; }
    public string? PaymentReference { get; set; }
    public string? Remarks { get; set; }
    public List<PeopleSettlementLineDto>? Lines { get; set; }
    /// <summary>Optional exclusions of auto-recovery sources (mandatory reason per item).</summary>
    public List<SettlementRecoveryExclusionDto>? RecoveryExclusions { get; set; }
}
