#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitInterviewFeedback", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ExitInterviewFeedback_PublicId", IsUnique = true)]
public partial class ExitInterviewFeedback
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ExitInterviewId { get; set; }

    public bool? WouldRecommend { get; set; }

    public bool? WouldWorkAgain { get; set; }

    public bool? MetExpectations { get; set; }

    [StringLength(500)]
    public string? MeaningfulAspect { get; set; }

    [StringLength(500)]
    public string? LeastSatisfying { get; set; }

    [StringLength(2000)]
    public string? ImprovementSuggestions { get; set; }

    [StringLength(2000)]
    public string? OverallFeedback { get; set; }

    [StringLength(2000)]
    public string? InterviewerNotes { get; set; }

    public string? ResponsesJson { get; set; }

    [Precision(3)]
    public DateTime? SubmittedAt { get; set; }

    public long? SubmittedByUserId { get; set; }

    [StringLength(2000)]
    public string? InternalHrNotes { get; set; }

    [Precision(3)]
    public DateTime? FinalizedAt { get; set; }

    public long? FinalizedByUserId { get; set; }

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

    [ForeignKey("CompanyId")]
    [InverseProperty("ExitInterviewFeedbacks")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ExitInterviewId")]
    [InverseProperty("ExitInterviewFeedbacks")]
    public virtual ExitInterview ExitInterview { get; set; } = null!;

    [ForeignKey("FinalizedByUserId")]
    [InverseProperty("ExitInterviewFeedbackFinalizedByUsers")]
    public virtual User? FinalizedByUser { get; set; }

    [ForeignKey("SubmittedByUserId")]
    [InverseProperty("ExitInterviewFeedbackSubmittedByUsers")]
    public virtual User? SubmittedByUser { get; set; }
}
