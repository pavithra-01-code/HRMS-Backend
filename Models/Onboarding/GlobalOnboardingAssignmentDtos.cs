#nullable enable

namespace Hrms.Models.Onboarding;

public sealed record GobAssignmentCandidateFilterDto(
    string? Tab,
    long? CompanyId,
    string? CountryCode,
    string? LegalEntity,
    string? Department,
    string? JobRole,
    string? EmployeeType,
    string? Location,
    string? PackName,
    string? AssignmentStatus,
    string? Search,
    string? SortBy,
    string? SortDir,
    int Page = 1,
    int PageSize = 10);

public sealed record GobAssignmentCountsDto(
    int All,
    int OfferAccepted,
    int Unassigned,
    int Assigned,
    int InProgress,
    int Completed,
    int OnHold,
    int Cancelled);

public sealed record GobAssignmentFacetsDto(
    IReadOnlyList<GobFilterOptionDto> Companies,
    IReadOnlyList<GobFilterOptionDto> Countries,
    IReadOnlyList<string> LegalEntities,
    IReadOnlyList<string> Departments,
    IReadOnlyList<string> JobRoles,
    IReadOnlyList<string> EmployeeTypes,
    IReadOnlyList<string> Locations,
    IReadOnlyList<string> Packs,
    IReadOnlyList<string> Statuses);

public sealed record GobAssignmentCandidateRowDto(
    long CandidateId,
    Guid CandidatePublicId,
    string CandidateCode,
    string FullName,
    string Initials,
    string Email,
    string? Phone,
    string Position,
    string? RequisitionCode,
    long CompanyId,
    string CompanyName,
    string? LegalEntity,
    string CountryCode,
    string CountryName,
    string? Department,
    string? JobRole,
    string? EmployeeType,
    string? WorkLocation,
    string CandidateStatus,
    string OfferStatus,
    string? OfferNumber,
    DateOnly? JoinDate,
    bool IsEligible,
    string? EligibilityReason,
    Guid? AssignmentId,
    Guid? AssignedPackId,
    string? AssignedPackName,
    string? AssignedPackCode,
    int? AssignedPackVersion,
    string AssignmentStatus,
    string? InvitationStatus,
    DateTime? InvitationSentAtUtc,
    int CompletedStages,
    int ApplicableStages,
    int ProgressPercent,
    DateTime? AssignedAtUtc);

public sealed record GobPagedCandidatesDto(
    IReadOnlyList<GobAssignmentCandidateRowDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    GobAssignmentCountsDto Counts);

public sealed record GobEligiblePackDto(
    Guid ConfigurationId,
    Guid PublishedVersionId,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string CountryName,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    string? JobRoleScope,
    string? WorkLocationScope,
    int VersionNumber,
    int TotalStages,
    int EnabledStages,
    int MandatoryStages,
    int ConditionalStages,
    DateTime? PublishedAtUtc,
    bool IsRecommended,
    int MatchScore,
    IReadOnlyList<string> MatchReasons);

public sealed record GobAssignmentPreviewRequestDto(
    long CandidateId,
    Guid ConfigurationId);

public sealed record GobAssignmentPreviewStageDto(
    string StageCode,
    string Name,
    string StageType,
    string IconKey,
    int StageOrder,
    bool IsMandatory,
    bool IsConditional,
    string? ConditionSummary,
    string StageOwner,
    int DocumentCount,
    int FormFieldCount,
    bool CandidateVisible = true);

public sealed record GobAssignmentPreviewDto(
    bool IsEligible,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    long CandidateId,
    string CandidateName,
    string CandidateEmail,
    string CountryCode,
    string CountryName,
    Guid ConfigurationId,
    Guid PublishedVersionId,
    string PackName,
    string PackCode,
    int VersionNumber,
    DateTime? PublishedAtUtc,
    int EnabledStageCount,
    int MandatoryStageCount,
    int ConditionalStageCount,
    IReadOnlyList<GobAssignmentPreviewStageDto> Stages);

public sealed record AssignGobPackRequestDto(
    long CandidateId,
    Guid ConfigurationId,
    DateOnly? EffectiveFromDate = null,
    bool SendInvitation = false,
    string? Notes = null);

public sealed record DirectInviteGobRequestDto(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Position,
    string? Department,
    string? WorkLocation,
    string? EmployeeType,
    Guid ConfigurationId,
    DateOnly? EffectiveFromDate = null,
    bool SendInvitation = true,
    string? Notes = null);

public sealed record BulkValidateGobAssignmentRequestDto(
    IReadOnlyList<long> CandidateIds,
    Guid ConfigurationId);

public sealed record BulkValidateGobCandidateResultDto(
    long CandidateId,
    string CandidateName,
    string CandidateEmail,
    string CountryCode,
    bool IsEligible,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Warnings);

public sealed record BulkValidateGobAssignmentResponseDto(
    Guid ConfigurationId,
    string PackName,
    int VersionNumber,
    int EligibleCount,
    int IneligibleCount,
    IReadOnlyList<BulkValidateGobCandidateResultDto> Results);

public sealed record BulkAssignGobPackRequestDto(
    IReadOnlyList<long> CandidateIds,
    Guid ConfigurationId,
    DateOnly? EffectiveFromDate = null,
    bool SendInvitation = false);

public sealed record BulkAssignGobResultItemDto(
    long CandidateId,
    string CandidateName,
    bool Succeeded,
    Guid? AssignmentId,
    string? Error);

public sealed record BulkAssignGobResponseDto(
    int SucceededCount,
    int FailedCount,
    IReadOnlyList<BulkAssignGobResultItemDto> Results);

public sealed record ReassignGobPackRequestDto(
    Guid NewConfigurationId,
    string Reason,
    bool SendInvitation = false);

public sealed record CancelGobAssignmentRequestDto(
    string Reason);

public sealed record HoldGobAssignmentRequestDto(
    string Reason);

public sealed record ExtendGobInvitationExpiryRequestDto(
    int ExtraDays = 7);

public sealed record GobTrackerRowDto(
    Guid AssignmentId,
    long CandidateId,
    string CandidateCode,
    string CandidateName,
    string CandidateEmail,
    string Position,
    string? RequisitionCode,
    string? OfferNumber,
    string CountryCode,
    string CountryName,
    string PackName,
    string PackCode,
    int PackVersionNumber,
    string AssignmentStatus,
    string InvitationStatus,
    DateTime? InvitationSentAtUtc,
    DateTime? InvitationExpiresAtUtc,
    DateTime AssignedAtUtc,
    DateOnly? EffectiveFromDate,
    DateTime? LastActivityAtUtc,
    DateTime? CompletedAtUtc,
    string? CurrentStageName,
    int CompletedStages,
    int ApplicableStages,
    int ProgressPercent,
    bool IsOverdue,
    Guid? ConvertedEmployeePublicId = null,
    string? ConvertedEmployeeCode = null);

public sealed record GobTrackerSummaryDto(
    int TotalTracked,
    int Assigned,
    int InProgress,
    int OnHold,
    int Completed,
    int Overdue);

public sealed record GobTrackerResponseDto(
    GobTrackerSummaryDto Summary,
    IReadOnlyList<GobTrackerRowDto> Items);

public sealed record GobAssignmentStageDetailDto(
    Guid Id,
    string StageCode,
    string StageName,
    string StageType,
    string IconKey,
    int StageOrder,
    bool IsApplicable,
    bool IsMandatory,
    bool IsConditional,
    string? ConditionSummary,
    string StageOwner,
    string StageStatus,
    DateTime? StartedAtUtc,
    DateTime? SubmittedAtUtc,
    DateTime? ReviewedAtUtc,
    DateTime? CompletedAtUtc);

public sealed record GobAssignmentDetailDto(
    Guid Id,
    long CandidateId,
    string CandidateName,
    string CandidateEmail,
    string Position,
    string CompanyName,
    string CountryCode,
    string CountryName,
    string? LegalEntityName,
    string? DepartmentName,
    string? EmployeeType,
    Guid ConfigurationId,
    Guid PublishedVersionId,
    string PackName,
    string PackCode,
    int PackVersionNumber,
    string AssignmentStatus,
    string InvitationStatus,
    DateTime? InvitationSentAtUtc,
    DateTime? InvitationExpiresAtUtc,
    int InvitationAttempts,
    string? LastInvitationError,
    DateTime AssignedAtUtc,
    DateOnly? EffectiveFromDate,
    string? AssignedByName,
    DateTime? StartedAtUtc,
    DateTime? HeldAtUtc,
    string? HoldReason,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    string? CancellationReason,
    int CompletedStages,
    int ApplicableStages,
    int ProgressPercent,
    IReadOnlyList<GobAssignmentStageDetailDto> Stages,
    IReadOnlyList<GobAuditLogDto> AuditTrail);

public sealed record GobInvitationResultDto(
    Guid AssignmentId,
    string InvitationStatus,
    DateTime? SentAtUtc,
    int Attempts,
    bool EmailDeliveredToProvider,
    string Message,
    string? PortalPath = null);
