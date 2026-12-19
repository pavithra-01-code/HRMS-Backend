#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingQuizAttempt", Schema = "onb")]
[Index("CandidateOnboardingQuizId", Name = "IX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingQuizAttempt_PublicId", IsUnique = true)]
public partial class CandidateOnboardingQuizAttempt
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    public long CandidateOnboardingQuizId { get; set; }

    public int AttemptNumber { get; set; }

    public string AnswersJson { get; set; } = null!;

    [Column(TypeName = "decimal(9, 2)")]
    public decimal Score { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal ScorePercent { get; set; }

    public bool Passed { get; set; }

    [Precision(3)]
    public DateTime StartedAt { get; set; }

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
    [InverseProperty("CandidateOnboardingQuizAttempts")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CandidateOnboardingQuizId")]
    [InverseProperty("CandidateOnboardingQuizAttempts")]
    public virtual CandidateOnboardingQuiz CandidateOnboardingQuiz { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingQuizAttempts")]
    public virtual Company Company { get; set; } = null!;
}
