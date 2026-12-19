#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalOnboarding;

[Table("CandidateAssignment", Schema = "gob")]
public sealed class GobCandidateAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long CandidateId { get; set; }
    public long ConfigurationId { get; set; }
    public long PublishedVersionId { get; set; }

    [MaxLength(200)]
    public string PackNameSnapshot { get; set; } = string.Empty;

    [MaxLength(60)]
    public string PackCodeSnapshot { get; set; } = string.Empty;

    public int PackVersionNumber { get; set; } = 1;

    [MaxLength(10)]
    public string CountryCode { get; set; } = "IN";

    [MaxLength(100)]
    public string CountryName { get; set; } = "India";

    [MaxLength(200)]
    public string? LegalEntityName { get; set; }

    [MaxLength(150)]
    public string? DepartmentName { get; set; }

    [MaxLength(150)]
    public string? JobRole { get; set; }

    [MaxLength(100)]
    public string? EmployeeType { get; set; }

    [MaxLength(150)]
    public string? WorkLocation { get; set; }

    /// <summary>Assigned | InvitationSent | InProgress | Submitted | OnHold | Completed | Cancelled</summary>
    [MaxLength(30)]
    public string AssignmentStatus { get; set; } = "Assigned";

    /// <summary>NotSent | Sent | Resent | Failed | PackageSubmitted</summary>
    [MaxLength(30)]
    public string InvitationStatus { get; set; } = "NotSent";

    [MaxLength(128)]
    public string? InvitationTokenHash { get; set; }

    public DateTime? InvitationExpiresAtUtc { get; set; }
    public DateTime? InvitationSentAtUtc { get; set; }
    public int InvitationAttempts { get; set; }

    [MaxLength(400)]
    public string? LastInvitationError { get; set; }

    /// <summary>Immutable JSON snapshot of the published pack, candidate context, and applicability at assignment time.</summary>
    public string AssignmentSnapshotJson { get; set; } = "{}";

    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public DateOnly? EffectiveFromDate { get; set; }
    public long? AssignedByUserId { get; set; }

    [MaxLength(160)]
    public string? AssignedByName { get; set; }

    public DateTime? StartedAtUtc { get; set; }
    public DateTime? HeldAtUtc { get; set; }

    [MaxLength(500)]
    public string? HoldReason { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public long? CancelledByUserId { get; set; }

    [MaxLength(500)]
    public string? CancellationReason { get; set; }

    public long? SupersededByAssignmentId { get; set; }

    // Final Approval & Employee Conversion fields
    public DateTime? FinalApprovedAtUtc { get; set; }
    public long? FinalApprovedByUserId { get; set; }

    [MaxLength(160)]
    public string? FinalApprovedByName { get; set; }

    [MaxLength(1000)]
    public string? FinalReviewNotes { get; set; }

    public long? ConvertedEmployeeId { get; set; }

    [MaxLength(60)]
    public string? ConvertedEmployeeCode { get; set; }

    public DateTime? ConvertedAtUtc { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }

    [Timestamp]
    public byte[] VersionNo { get; set; } = [];

    public ICollection<GobCandidateAssignmentStage> Stages { get; set; } = new List<GobCandidateAssignmentStage>();
}

[Table("CandidateAssignmentStage", Schema = "gob")]
public sealed class GobCandidateAssignmentStage
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long AssignmentId { get; set; }

    [MaxLength(80)]
    public string StageCode { get; set; } = string.Empty;

    [MaxLength(160)]
    public string StageNameSnapshot { get; set; } = string.Empty;

    [MaxLength(80)]
    public string StageType { get; set; } = "Task";

    [MaxLength(60)]
    public string IconKey { get; set; } = "layers";

    public int StageOrder { get; set; }
    public bool IsApplicable { get; set; } = true;
    public bool IsMandatory { get; set; } = true;
    public bool IsConditional { get; set; }
    public bool CandidateVisible { get; set; } = true;

    [MaxLength(300)]
    public string? ConditionSummary { get; set; }

    [MaxLength(80)]
    public string StageOwner { get; set; } = "HR Admin";

    /// <summary>Pending | InProgress | Submitted | UnderReview | Approved | Rejected | CorrectionRequested | Completed | Exception | Skipped | NotApplicable | Cancelled</summary>
    [MaxLength(30)]
    public string StageStatus { get; set; } = "Pending";

    public string StageSnapshotJson { get; set; } = "{}";

    [MaxLength(160)]
    public string? ReviewerName { get; set; }

    [MaxLength(1000)]
    public string? CorrectionRemarks { get; set; }

    [MaxLength(1500)]
    public string? InternalHrNotes { get; set; }

    public bool IsExceptionApproved { get; set; }

    [MaxLength(600)]
    public string? ExceptionReason { get; set; }

    public DateTime? StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }

    [ForeignKey(nameof(AssignmentId))]
    public GobCandidateAssignment Assignment { get; set; } = null!;
}

[Table("CandidateStageSubmission", Schema = "gob")]
public sealed class GobCandidateStageSubmission
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long AssignmentId { get; set; }
    public long AssignmentStageId { get; set; }

    /// <summary>Dynamic key-value and repeatable-section JSON submitted/drafted by candidate or HR.</summary>
    public string FormDataJson { get; set; } = "{}";

    /// <summary>Capability runtime state JSON (policy read progress & acks, video watch %, photo fileId, eSign record, verification results, task statuses, custom activity).</summary>
    public string CapabilityStateJson { get; set; } = "{}";

    [MaxLength(1000)]
    public string? CandidateNotes { get; set; }

    [MaxLength(30)]
    public string ReviewStatus { get; set; } = "NotSubmitted"; // NotSubmitted | PendingReview | Approved | Rejected | CorrectionRequested | ExceptionApproved

    public long? ReviewedByUserId { get; set; }

    [MaxLength(160)]
    public string? ReviewedByName { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    [MaxLength(1000)]
    public string? CorrectionRemarks { get; set; }

    /// <summary>Strictly internal HR notes; NEVER exposed to candidate portal endpoints.</summary>
    [MaxLength(2000)]
    public string? InternalHrNotes { get; set; }

    public bool IsExceptionApproved { get; set; }

    [MaxLength(600)]
    public string? ExceptionReason { get; set; }

    [MaxLength(160)]
    public string? ExceptionApprovedByName { get; set; }

    public DateTime? ExceptionApprovedAtUtc { get; set; }

    public int SubmissionVersion { get; set; } = 0;
    public DateTime? LastSavedAtUtc { get; set; }
    public DateTime? LastSubmittedAtUtc { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }

    [ForeignKey(nameof(AssignmentStageId))]
    public GobCandidateAssignmentStage? AssignmentStage { get; set; }
}

[Table("CandidateDocumentSubmission", Schema = "gob")]
public sealed class GobCandidateDocumentSubmission
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long AssignmentId { get; set; }
    public long AssignmentStageId { get; set; }

    [MaxLength(80)]
    public string DocumentCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string DocumentName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Side { get; set; } = "Single"; // Single | Front | Back | Entry-{key}

    public long FileStorageId { get; set; }

    [MaxLength(260)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(120)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long FileSizeBytes { get; set; }

    [MaxLength(120)]
    public string? DocumentNumber { get; set; }

    public DateOnly? IssueDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }

    [MaxLength(30)]
    public string ReviewStatus { get; set; } = "Uploaded"; // Uploaded | Approved | Rejected | CorrectionRequested

    [MaxLength(1000)]
    public string? CorrectionRemarks { get; set; }

    /// <summary>Strictly internal HR notes; NEVER exposed to candidate portal endpoints.</summary>
    [MaxLength(1500)]
    public string? InternalHrNotes { get; set; }

    [MaxLength(160)]
    public string? ReviewedByName { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }
    public bool UploadedByHr { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(AssignmentStageId))]
    public GobCandidateAssignmentStage? AssignmentStage { get; set; }
}

[Table("CandidateQuizAttempt", Schema = "gob")]
public sealed class GobCandidateQuizAttempt
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long AssignmentId { get; set; }
    public long AssignmentStageId { get; set; }

    public int AttemptNumber { get; set; }
    public string AnswersJson { get; set; } = "{}";
    public int CorrectCount { get; set; }
    public int TotalQuestions { get; set; }
    public int ScorePercent { get; set; }
    public int PassingScorePercent { get; set; }
    public bool Passed { get; set; }

    public bool IsHrOverride { get; set; }

    [MaxLength(500)]
    public string? OverrideReason { get; set; }

    [MaxLength(160)]
    public string? OverrideByName { get; set; }

    public DateTime AttemptedAtUtc { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(AssignmentStageId))]
    public GobCandidateAssignmentStage? AssignmentStage { get; set; }
}
