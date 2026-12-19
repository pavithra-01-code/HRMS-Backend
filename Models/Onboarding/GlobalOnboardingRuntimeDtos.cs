#nullable enable
using System.Text.Json;

namespace Hrms.Models.Onboarding;

// ═══════════════════════════════════════════════════════════════════════════
// CAPABILITY RUNTIME STATE MODELS (persisted in CapabilityStateJson)
// ═══════════════════════════════════════════════════════════════════════════

public sealed class GobPolicyRuntimeItemState
{
    public string PolicyId { get; set; } = string.Empty;
    public int ReadSeconds { get; set; }
    public bool ReadCompleted { get; set; }
    public bool Acknowledged { get; set; }
    public string? AcceptedName { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
}

public sealed class GobVideoRuntimeItemState
{
    public string VideoId { get; set; } = string.Empty;
    public int WatchedSeconds { get; set; }
    public int WatchPercent { get; set; }
    public bool Completed { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class GobAcknowledgementRuntimeState
{
    public bool Acknowledged { get; set; }
    public string? TypedName { get; set; }
    public List<string> CheckedItems { get; set; } = [];
    public DateTime? AcknowledgedAtUtc { get; set; }
}

public sealed class GobESignRuntimeState
{
    public bool Signed { get; set; }
    public string? SignerName { get; set; }
    public string? SignatureData { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime? SignedAtUtc { get; set; }
}

public sealed class GobPhotoRuntimeState
{
    public bool Uploaded { get; set; }
    public long? FileStorageId { get; set; }
    public Guid? FilePublicId { get; set; }
    public string? FileName { get; set; }
    public DateTime? UploadedAtUtc { get; set; }
}

public sealed class GobVerificationCheckResultState
{
    public string CheckId { get; set; } = string.Empty;
    public string CheckCode { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending | InProgress | Review | Cleared | Failed | Exception
    public string? ScoreOrValue { get; set; }
    public string? EvidenceNotes { get; set; }
    public string? RiskLevel { get; set; }
    public string? ScreeningSummary { get; set; }
    public string? ReviewerName { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    // CIBIL enhancement (optional; stored in CapabilityStateJson)
    public string? EligibilityStatus { get; set; } // Clear | ReviewRequired | ManualVerificationRequired
    public string? ExtractionStatus { get; set; }
    public decimal? ExtractionConfidence { get; set; }
    public string? ExtractionRemarks { get; set; }
    public DateOnly? ReportDate { get; set; }
    public string? BureauName { get; set; }
    public string? ReportReference { get; set; }
    public string? AppliedRuleId { get; set; }
    public string? AppliedRuleName { get; set; }
    public int? AppliedRuleVersion { get; set; }
    public decimal? ClearScoreThreshold { get; set; }
    public string? ExceptionStatus { get; set; } // ExceptionNotRequested | ExceptionDraft | ExceptionSubmitted | AwaitingApprovalVerification | ExceptionApproved | ExceptionRejected | ActionRequired
    public string? ExceptionReason { get; set; }
    public string? ExceptionApprovalReference { get; set; }
    public string? ExceptionRemarks { get; set; }
    public Guid? ExceptionApprovalDocumentId { get; set; }
    public string? ExceptionSubmittedBy { get; set; }
    public DateTime? ExceptionSubmittedAtUtc { get; set; }
    public string? ExceptionReviewedBy { get; set; }
    public DateTime? ExceptionReviewedAtUtc { get; set; }
    public string? RequestStatus { get; set; } // NotRequested | RequestSent | ReportUploaded | ExtractionProcessing | ExtractionCompleted | ExtractionFailed | ReportInvalid | ManualVerificationRequired
    public DateTime? RequestSentAtUtc { get; set; }
    public DateTime? ReportUploadedAtUtc { get; set; }
    public bool RecruiterNotified { get; set; }
}

public sealed class GobCibilRuntimeSummaryState
{
    public string? RequestStatus { get; set; }
    public string? ExtractionStatus { get; set; }
    public string? EligibilityStatus { get; set; }
    public string? ExceptionStatus { get; set; }
    public string? ScoreOrValue { get; set; }
    public DateOnly? ReportDate { get; set; }
    public string? BureauName { get; set; }
    public string? ReportReference { get; set; }
    public decimal? ExtractionConfidence { get; set; }
    public int? AppliedRuleVersion { get; set; }
    public decimal? ClearScoreThreshold { get; set; }
    public string? AppliedRuleName { get; set; }
    public bool HasReportDocument { get; set; }
    public bool HasMdApprovalDocument { get; set; }
}

public sealed class GobQuizOverrideRuntimeState
{
    public int ExtraAttemptsGranted { get; set; }
    public bool HrApprovedOverride { get; set; }
    public string? OverrideByName { get; set; }
    public string? OverrideReason { get; set; }
    public DateTime? OverrideAtUtc { get; set; }
}

public sealed class GobVerificationRuntimeState
{
    public bool ConsentGiven { get; set; }
    public DateTime? ConsentAtUtc { get; set; }
    public List<GobVerificationCheckResultState> Checks { get; set; } = [];
    public List<GobScreeningRunResultDto> Screenings { get; set; } = [];
    public GobCibilRuntimeSummaryState? Cibil { get; set; }
}

public sealed class GobTaskRuntimeItemState
{
    public string TaskId { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending | InProgress | Completed | NotApplicable
    public string? EvidenceNotes { get; set; }
    public string? CompletedByName { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class GobCustomActivityRuntimeState
{
    public bool Confirmed { get; set; }
    public string? Notes { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
}

public sealed class GobStageCapabilityRuntimeState
{
    public List<GobPolicyRuntimeItemState> Policies { get; set; } = [];
    public List<GobVideoRuntimeItemState> Videos { get; set; } = [];
    public GobAcknowledgementRuntimeState? Acknowledgement { get; set; }
    public GobESignRuntimeState? ESign { get; set; }
    public GobPhotoRuntimeState? Photo { get; set; }
    public GobVerificationRuntimeState? Verification { get; set; }
    public List<GobTaskRuntimeItemState> Tasks { get; set; } = [];
    public GobCustomActivityRuntimeState? CustomActivity { get; set; }
    public GobQuizOverrideRuntimeState? QuizOverride { get; set; }
}

// ═══════════════════════════════════════════════════════════════════════════
// CANDIDATE PORTAL DTOs (Strictly sanitized: NO internal HR notes, NO quiz answers)
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GobPortalStageSummaryDto(
    Guid StageId,
    string StageCode,
    string StageName,
    string? Description,
    string StageType,
    string IconKey,
    int StageOrder,
    bool IsApplicable,
    bool IsMandatory,
    string StageStatus,
    bool IsLocked,
    string? LockReason,
    string? CorrectionRemarks,
    int EnabledCapabilityCount,
    DateTime? LastSavedAtUtc,
    DateTime? SubmittedAtUtc,
    DateTime? CompletedAtUtc);

public sealed record GobPortalStatusBreakdownDto(
    int Completed,
    int InProgress,
    int Pending,
    int CorrectionRequired,
    int Locked,
    int NotApplicable);

public sealed record GobPortalRecentUpdateDto(
    string StageName,
    string Title,
    string Status,
    DateTime TimestampUtc);

public sealed record GobPortalSessionDto(
    Guid AssignmentId,
    string CandidateName,
    string CandidateEmail,
    string? Position,
    string? Department,
    string? CompanyName,
    string? WorkLocation,
    string PackName,
    string PackCode,
    int PackVersionNumber,
    string CountryCode,
    string CountryName,
    string AssignmentStatus,
    DateOnly? EffectiveFromDate,
    DateTime? InvitationExpiresAtUtc,
    int ProgressPercent,
    int CompletedStages,
    int TotalStages,
    Guid? PhotoStageId,
    bool HasProfilePhoto,
    GobPortalStatusBreakdownDto StatusBreakdown,
    Guid? NextStageId,
    string? NextStageName,
    string? NextStageDescription,
    IReadOnlyList<GobPortalRecentUpdateDto> RecentUpdates,
    bool CanFinalSubmit,
    IReadOnlyList<string> FinalSubmitBlockers,
    IReadOnlyList<GobPortalStageSummaryDto> Stages,
    Guid? CibilStageId = null,
    bool CibilUploadAvailable = false,
    bool CibilReportUploaded = false,
    bool HasFinalSubmitted = false);

public sealed record GobPortalStageValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors);

public sealed record GobPortalFinalSubmitRequestDto(
    string? DeclarationAcceptedName = null,
    bool DeclarationConfirmed = true);

public sealed record GobPortalDocumentSubmissionDto(
    Guid Id,
    string DocumentCode,
    string DocumentName,
    string Side,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string? DocumentNumber,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string ReviewStatus,
    string? CorrectionRemarks,
    DateTime UploadedAtUtc);

public sealed record GobPortalQuizQuestionDto(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options);

public sealed record GobPortalQuizAttemptDto(
    Guid Id,
    int AttemptNumber,
    int CorrectCount,
    int TotalQuestions,
    int ScorePercent,
    int PassingScorePercent,
    bool Passed,
    bool IsHrOverride,
    DateTime AttemptedAtUtc);

public sealed record GobPortalQuizStateDto(
    bool Enabled,
    bool Required,
    string Title,
    string? Description,
    int PassingScorePercent,
    int MaxAttempts,
    int AttemptsUsed,
    int AttemptsRemaining,
    bool Passed,
    bool IsLocked,
    string? LockReason,
    IReadOnlyList<GobPortalQuizQuestionDto> Questions,
    IReadOnlyList<GobPortalQuizAttemptDto> Attempts,
    int ExtraAttemptsGranted = 0,
    bool HrApprovedOverride = false);

public sealed record GobActivityGateDto(
    string ActivityCode,
    string ActivityType,
    bool Unlocked,
    string? LockReason,
    bool Complete);

public sealed record GobPortalPrerequisiteGateDto(
    bool PoliciesComplete,
    bool VideosUnlocked,
    string? VideosLockReason,
    bool VideosComplete,
    bool QuizUnlocked,
    string? QuizLockReason,
    bool QuizComplete,
    bool AcknowledgementComplete,
    bool ESignComplete,
    bool PhotoComplete,
    IReadOnlyDictionary<string, GobActivityGateDto>? ActivityGates = null);

public sealed record GobPortalStageDetailDto(
    Guid StageId,
    string StageCode,
    string StageName,
    string StageType,
    string IconKey,
    int StageOrder,
    bool IsMandatory,
    string StageStatus,
    bool IsLocked,
    string? LockReason,
    string? CorrectionRemarks,
    string? InstructionsBefore,
    string? InstructionsDuring,
    string? InstructionsAfter,
    string? UploadInstructions,
    IReadOnlyList<GobFormSectionConfigDto> FormSections,
    IReadOnlyList<GobFormFieldDto> FormFields,
    IReadOnlyList<GobDocumentRequirementDto> DocumentRequirements,
    GobStageCapabilitiesConfigDto SanitizedCapabilities,
    JsonElement FormData,
    GobStageCapabilityRuntimeState CapabilityState,
    GobPortalQuizStateDto? Quiz,
    GobPortalPrerequisiteGateDto Gates,
    IReadOnlyList<GobPortalDocumentSubmissionDto> UploadedDocuments,
    DateTime? LastSavedAtUtc,
    DateTime? LastSubmittedAtUtc,
    IReadOnlyList<GobStageActivityMappingDto>? Activities = null);

// Candidate Portal Requests
public sealed record SaveGobPortalDraftRequestDto(
    JsonElement FormData,
    string? CandidateNotes = null);

public sealed record RecordGobPolicyReadRequestDto(
    string PolicyId,
    int ReadSeconds,
    bool ReadCompleted);

public sealed record AcknowledgeGobPolicyRequestDto(
    string PolicyId,
    string AcceptedName);

public sealed record RecordGobVideoProgressRequestDto(
    string VideoId,
    int WatchedSeconds,
    int WatchPercent);

public sealed record SubmitGobQuizAttemptRequestDto(
    Dictionary<string, int> Answers);

public sealed record SubmitGobQuizAttemptResponseDto(
    GobPortalQuizAttemptDto Attempt,
    bool Passed,
    int AttemptsRemaining,
    bool IsLocked,
    string Message);

public sealed record SubmitGobESignRequestDto(
    string SignerName,
    bool ConsentConfirmed,
    string? SignatureData = null);

public sealed record SubmitGobAcknowledgementRequestDto(
    string? TypedName,
    bool CheckboxConfirmed,
    List<string>? CheckedItems = null);

public sealed record RecordGobVerificationConsentRequestDto(
    bool ConsentGiven);

public sealed record CompleteGobCandidateTaskRequestDto(
    string? EvidenceNotes = null);

public sealed record CompleteGobCustomActivityRequestDto(
    bool Confirmed,
    string? Notes = null);

public sealed record SubmitGobPortalStageRequestDto(
    JsonElement? FormData = null,
    string? CandidateNotes = null);

// ═══════════════════════════════════════════════════════════════════════════
// HR REVIEW WORKSPACE, FINAL CHECKLIST & EMPLOYEE CONVERSION DTOs
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GobHrDocumentSubmissionDto(
    Guid Id,
    string DocumentCode,
    string DocumentName,
    string Side,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string? DocumentNumber,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string ReviewStatus,
    string? CorrectionRemarks,
    string? InternalHrNotes,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    bool UploadedByHr,
    DateTime UploadedAtUtc);

public sealed record GobHrStageWorkspaceDto(
    Guid StageId,
    string StageCode,
    string StageName,
    string StageType,
    string IconKey,
    int StageOrder,
    bool IsApplicable,
    bool IsMandatory,
    bool CandidateVisible,
    string StageOwner,
    string StageStatus,
    string ReviewStatus,
    string? ReviewerName,
    string? CorrectionRemarks,
    string? InternalHrNotes,
    bool IsExceptionApproved,
    string? ExceptionReason,
    DateTime? SubmittedAtUtc,
    DateTime? ReviewedAtUtc,
    DateTime? CompletedAtUtc,
    GobStructuredStageConfigDto Config,
    JsonElement FormData,
    GobStageCapabilityRuntimeState CapabilityState,
    IReadOnlyList<GobHrDocumentSubmissionDto> Documents,
    IReadOnlyList<GobPortalQuizAttemptDto> QuizAttempts,
    GobPortalPrerequisiteGateDto Gates);

public sealed record GobFinalChecklistItemDto(
    Guid StageId,
    string StageCode,
    string StageName,
    string StageOwner,
    bool IsMandatory,
    bool CandidateVisible,
    string StageStatus,
    bool Passed,
    bool IsExceptionApproved,
    string StatusReason);

public sealed record GobFinalChecklistDto(
    Guid AssignmentId,
    int TotalApplicableStages,
    int MandatoryStagesCount,
    int MandatoryCompletedCount,
    int OptionalStagesCount,
    bool AllMandatoryGatesSatisfied,
    bool IsFinalApproved,
    DateTime? FinalApprovedAtUtc,
    string? FinalApprovedByName,
    string? FinalReviewNotes,
    bool IsEligibleForEmployeeConversion,
    bool IsConvertedToEmployee,
    long? ConvertedEmployeeId,
    string? ConvertedEmployeeCode,
    Guid? ConvertedEmployeePublicId,
    DateTime? ConvertedAtUtc,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<GobFinalChecklistItemDto> Items);

public sealed record GobPreHireCheckBadgeDto(
    string CheckKey, // CIBIL | COMPLIANCE | BGV
    string Label,
    string Status, // Pending | Review | Cleared | Failed | Exception | NotApplicable
    string? ScoreOrValue = null,
    bool HasRequiredDocument = false,
    bool HasMdApprovalDocument = false,
    string? TimingHint = null,
    string? EligibilityStatus = null,
    string? ExtractionStatus = null,
    string? ExceptionStatus = null,
    string? RequestStatus = null,
    DateOnly? ReportDate = null,
    string? BureauName = null,
    int? AppliedRuleVersion = null,
    decimal? ClearScoreThreshold = null,
    string? AppliedRuleName = null,
    DateTime? ExtractionDateUtc = null,
    string? ExtractionRemarks = null);

public sealed record GobPreHireGateSummaryDto(
    string CountryCode,
    bool AllClearForApproval,
    bool AllClearForConversion,
    IReadOnlyList<GobPreHireCheckBadgeDto> Checks,
    IReadOnlyList<string> Blockers);

public sealed record GobScreeningConfigDto(
    bool SurepassConfigured,
    bool EcourtAdvanceEnabled,
    bool EcourtIndividualEnabled,
    bool PepEnabled,
    string ProviderMode, // Live | ManualFallback
    string? StatusMessage = null);

public sealed record GobRunScreeningRequestDto(
    string? CandidateNameOverride = null,
    string? FatherNameOverride = null,
    string? SearchCategory = null, // court | efir | defaulter | comprehensive
    string? StateName = null,
    string? DistrictName = null,
    string? ManualRiskLevel = null,
    string? ManualSummary = null,
    string? CaseId = null);

public sealed record GobScreeningRunResultDto(
    string Kind, // EcourtAdvance | EcourtIndividual | Pep
    string ProviderMode, // Live | ManualFallback
    string Status, // Completed | PendingFetch | Failed
    string RiskLevel, // None | Low | Medium | High
    string Summary,
    string? ExternalCaseId,
    DateTime ExecutedAtUtc,
    string ExecutedBy,
    int MatchedRecordsCount,
    string? RawPayloadPreview = null);

public sealed record GobHrAssignmentWorkspaceDto(
    Guid AssignmentId,
    long CandidateId,
    string CandidateCode,
    string CandidateName,
    string CandidateEmail,
    string? Position,
    string? Department,
    string PackName,
    string PackCode,
    int PackVersionNumber,
    string CountryCode,
    string CountryName,
    string AssignmentStatus,
    string InvitationStatus,
    DateTime? InvitationExpiresAtUtc,
    DateOnly? EffectiveFromDate,
    int ProgressPercent,
    IReadOnlyList<GobHrStageWorkspaceDto> Stages,
    GobFinalChecklistDto FinalChecklist,
    IReadOnlyList<GobAuditLogDto> AuditTrail,
    GobPreHireGateSummaryDto? PreHireGate = null);

public sealed record HrReviewGobStageRequestDto(
    string Action, // Approve | Reject | RequestCorrection | OverrideException | CompleteInternal
    string? Remarks = null,
    string? InternalHrNotes = null,
    bool OverrideQuizPass = false);

public sealed record HrReviewGobDocumentRequestDto(
    string Action, // Approve | Reject | RequestCorrection
    string? CorrectionRemarks = null,
    string? InternalHrNotes = null);

public sealed record HrUpdateGobTaskRequestDto(
    string Status, // Pending | InProgress | Completed | NotApplicable
    string? EvidenceNotes = null);

public sealed record HrUpdateGobVerificationRequestDto(
    string CheckId,
    string Status, // Pending | InProgress | Review | Cleared | Failed | Exception | Auto
    string? ScoreOrValue = null,
    string? EvidenceNotes = null,
    string? RiskLevel = null,
    string? ScreeningSummary = null);

public sealed record HrRequestCibilReportDto(
    string? Remarks = null,
    bool Resend = false);

public sealed record HrSubmitCibilMdExceptionDto(
    string CheckId,
    string ExceptionReason,
    string? ApprovalReference = null,
    string? RecruiterRemarks = null,
    bool SaveAsDraft = false);

public sealed record HrVerifyCibilMdExceptionDto(
    string CheckId,
    string Decision, // Approve | Reject | ActionRequired
    string? ReviewerRemarks = null);

public sealed record HrQuizOverrideGobRequestDto(
    string Action, // RetryGranted | Approved
    int ExtraAttempts = 2,
    string? Remarks = null);

public sealed record HrFinalApproveGobRequestDto(
    string? ReviewNotes = null);

public sealed record HrConvertGobCandidateRequestDto(
    Guid OrganizationId,
    Guid DepartmentId,
    Guid DesignationId,
    Guid ShiftId,
    DateOnly JoinDate,
    string? WorkEmail = null,
    string? EmployeeCode = null,
    Guid? ReportingManagerId = null,
    Guid? BranchId = null,
    bool CreateLogin = true,
    bool SendCredentialsEmail = true);

public sealed record HrConvertGobCandidateResultDto(
    Guid AssignmentId,
    Guid EmployeeId,
    string EmployeeCode,
    bool AlreadyConverted,
    string Message,
    bool LoginCreated = false,
    bool CredentialsEmailSent = false);

// Read-only reference catalog from existing HRMS tables
public sealed record GobRefOptionDto(Guid Id, string Name, string? Subtitle = null);

public sealed record GobRefPolicyDetailDto(
    Guid Id,
    string Title,
    string Version,
    string Category,
    string Content,
    bool IsMandatory);

public sealed record GobRefVideoDetailDto(
    Guid Id,
    string Title,
    string? Description,
    string VideoUrl,
    int MinWatchPercent,
    bool IsMandatory);

public sealed record GobRefQuizDetailDto(
    Guid Id,
    string Title,
    string? Description,
    int PassingScorePercent,
    int MaxAttempts,
    IReadOnlyList<GobQuizQuestionConfigDto> Questions);

public sealed record GobReferenceCatalogDto(
    IReadOnlyList<GobRefOptionDto> ExistingPolicies,
    IReadOnlyList<GobRefOptionDto> ExistingVideos,
    IReadOnlyList<GobRefOptionDto> ExistingQuizzes,
    IReadOnlyList<GobRefOptionDto> Organizations,
    IReadOnlyList<GobRefOptionDto> Departments,
    IReadOnlyList<GobRefOptionDto> Designations,
    IReadOnlyList<GobRefOptionDto> Shifts,
    IReadOnlyList<GobRefPolicyDetailDto>? PolicyDetails = null,
    IReadOnlyList<GobRefVideoDetailDto>? VideoDetails = null,
    IReadOnlyList<GobRefQuizDetailDto>? QuizDetails = null,
    IReadOnlyList<GobRefOptionDto>? Branches = null,
    IReadOnlyList<GobRefOptionDto>? ReportingManagers = null);
