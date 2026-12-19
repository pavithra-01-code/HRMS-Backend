#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitInterview", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ExitInterview_PublicId", IsUnique = true)]
public partial class ExitInterview
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    public DateOnly? InterviewDate { get; set; }

    [Precision(0)]
    public TimeOnly? InterviewTime { get; set; }

    public int? DurationMinutes { get; set; }

    [StringLength(40)]
    public string? Mode { get; set; }

    [StringLength(500)]
    public string? MeetingLinkOrLocation { get; set; }

    public long? InterviewerEmployeeId { get; set; }

    public long? ScheduledByUserId { get; set; }

    [Precision(3)]
    public DateTime? ScheduledAt { get; set; }

    public DateOnly? PreviousInterviewDate { get; set; }

    [Precision(0)]
    public TimeOnly? PreviousInterviewTime { get; set; }

    public long? PreviousInterviewerEmployeeId { get; set; }

    [StringLength(1000)]
    public string? RescheduleReason { get; set; }

    [StringLength(1000)]
    public string? CancelReason { get; set; }

    [StringLength(1000)]
    public string? NoShowReason { get; set; }

    public long? CancelledByUserId { get; set; }

    [Precision(3)]
    public DateTime? CancelledAt { get; set; }

    [Precision(3)]
    public DateTime? ReminderDueAt { get; set; }

    [Precision(3)]
    public DateTime? ReminderSentAt { get; set; }

    /// <summary>Published exit feedback form assigned to this offboarding case (Phase 4C).</summary>
    public long? FeedbackFormId { get; set; }

    /// <summary>Exact published form version preserved at assignment time.</summary>
    public long? FeedbackFormVersionId { get; set; }

    [StringLength(40)]
    public string? FeedbackAssignmentStatus { get; set; }

    [Precision(3)]
    public DateTime? FeedbackAssignedAt { get; set; }

    public long? FeedbackAssignedByUserId { get; set; }

    [StringLength(40)]
    public string? FeedbackNotifyStatus { get; set; }

    [Precision(3)]
    public DateTime? FeedbackNotifyAttemptedAt { get; set; }

    [StringLength(500)]
    public string? FeedbackNotifyError { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CancelledByUserId")]
    [InverseProperty("ExitInterviewCancelledByUsers")]
    public virtual User? CancelledByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ExitInterviews")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ExitInterview")]
    public virtual ICollection<ExitInterviewFeedback> ExitInterviewFeedbacks { get; set; } = new List<ExitInterviewFeedback>();

    [InverseProperty("ExitInterview")]
    public virtual ICollection<ExitInterviewHistory> ExitInterviewHistories { get; set; } = new List<ExitInterviewHistory>();

    [ForeignKey("InterviewerEmployeeId")]
    [InverseProperty("ExitInterviewInterviewerEmployees")]
    public virtual Employee? InterviewerEmployee { get; set; }

    [ForeignKey("OffboardingId")]
    [InverseProperty("ExitInterviews")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("PreviousInterviewerEmployeeId")]
    [InverseProperty("ExitInterviewPreviousInterviewerEmployees")]
    public virtual Employee? PreviousInterviewerEmployee { get; set; }

    [ForeignKey("ScheduledByUserId")]
    [InverseProperty("ExitInterviewScheduledByUsers")]
    public virtual User? ScheduledByUser { get; set; }

    [ForeignKey("FeedbackFormId")]
    public virtual ExitFeedbackForm? FeedbackForm { get; set; }

    [ForeignKey("FeedbackFormVersionId")]
    public virtual ExitFeedbackFormVersion? FeedbackFormVersion { get; set; }

    [ForeignKey("FeedbackAssignedByUserId")]
    public virtual User? FeedbackAssignedByUser { get; set; }
}
