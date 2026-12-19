#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingVideoProgress", Schema = "onb")]
[Index("CandidateOnboardingVideoId", Name = "IX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingVideoProgress_PublicId", IsUnique = true)]
public partial class CandidateOnboardingVideoProgress
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    public long CandidateOnboardingVideoId { get; set; }

    [Precision(3)]
    public DateTime? StartedAt { get; set; }

    public int LastPositionSeconds { get; set; }

    public int HighestPositionSeconds { get; set; }

    public int DurationSeconds { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal WatchedPercent { get; set; }

    public bool IsCompleted { get; set; }

    [Precision(3)]
    public DateTime? CompletedAt { get; set; }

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

    [ForeignKey("CandidateOnboardingInvitationId")]
    [InverseProperty("CandidateOnboardingVideoProgresses")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CandidateOnboardingVideoId")]
    [InverseProperty("CandidateOnboardingVideoProgresses")]
    public virtual CandidateOnboardingVideo CandidateOnboardingVideo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingVideoProgresses")]
    public virtual Company Company { get; set; } = null!;
}
