#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingQuizOverride", Schema = "onb")]
[Index("CandidateOnboardingInvitationId", Name = "IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId")]
[Index("CandidateOnboardingQuizId", Name = "IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId")]
public partial class CandidateOnboardingQuizOverride
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    public long CandidateOnboardingQuizId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    public int ExtraAttempts { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [StringLength(256)]
    public string? CreatedByEmail { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CandidateOnboardingInvitationId")]
    [InverseProperty("CandidateOnboardingQuizOverrides")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CandidateOnboardingQuizId")]
    [InverseProperty("CandidateOnboardingQuizOverrides")]
    public virtual CandidateOnboardingQuiz CandidateOnboardingQuiz { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingQuizOverrides")]
    public virtual Company Company { get; set; } = null!;
}
