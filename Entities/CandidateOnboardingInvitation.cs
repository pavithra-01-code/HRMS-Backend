#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingInvitation", Schema = "onb")]
[Index("CandidateOnboardingTemplateId", Name = "IX_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId")]
[Index("CompanyId", "PersonalEmail", Name = "IX_onb_CandidateOnboardingInvitation_PersonalEmail")]
[Index("CompanyId", "Status", Name = "IX_onb_CandidateOnboardingInvitation_Status")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingInvitation_PublicId", IsUnique = true)]
public partial class CandidateOnboardingInvitation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingTemplateId { get; set; }

    public long? CandidateId { get; set; }

    /// <summary>ATS offer that made this candidate eligible for onboarding.</summary>
    public long? OfferLetterId { get; set; }

    public long? JobApplicationId { get; set; }

    [StringLength(128)]
    public string FirstName { get; set; } = null!;

    [StringLength(128)]
    public string LastName { get; set; } = null!;

    [StringLength(256)]
    public string PersonalEmail { get; set; } = null!;

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime ExpiresAt { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public string? ProfileJson { get; set; }

    public string? ProgressJson { get; set; }

    [StringLength(128)]
    public string? TokenHash { get; set; }

    [StringLength(16)]
    public string? TokenHint { get; set; }

    [StringLength(128)]
    public string? CorrectionTokenHash { get; set; }

    [Precision(3)]
    public DateTime? CorrectionExpiresAt { get; set; }

    [Precision(3)]
    public DateTime? OpenedAt { get; set; }

    [Precision(3)]
    public DateTime? SubmittedAt { get; set; }

    [Precision(3)]
    public DateTime? ApprovedAt { get; set; }

    [Precision(3)]
    public DateTime? RejectedAt { get; set; }

    public long? ConvertedEmployeeId { get; set; }

    [Precision(3)]
    public DateTime? ConvertedAt { get; set; }

    [Precision(3)]
    public DateTime? LastActivityAt { get; set; }

    [StringLength(64)]
    public string? SubmittedIp { get; set; }

    [StringLength(512)]
    public string? SubmittedUserAgent { get; set; }

    [StringLength(2000)]
    public string? ReviewerRemarks { get; set; }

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

    [ForeignKey("CandidateId")]
    [InverseProperty("CandidateOnboardingInvitations")]
    public virtual Candidate? Candidate { get; set; }

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingAudit> CandidateOnboardingAudits { get; set; } = new List<CandidateOnboardingAudit>();

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingDocument> CandidateOnboardingDocuments { get; set; } = new List<CandidateOnboardingDocument>();

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingPolicyAck> CandidateOnboardingPolicyAcks { get; set; } = new List<CandidateOnboardingPolicyAck>();

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingQuizAttempt> CandidateOnboardingQuizAttempts { get; set; } = new List<CandidateOnboardingQuizAttempt>();

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingQuizOverride> CandidateOnboardingQuizOverrides { get; set; } = new List<CandidateOnboardingQuizOverride>();

    [ForeignKey("CandidateOnboardingTemplateId")]
    [InverseProperty("CandidateOnboardingInvitations")]
    public virtual CandidateOnboardingTemplate CandidateOnboardingTemplate { get; set; } = null!;

    [InverseProperty("CandidateOnboardingInvitation")]
    public virtual ICollection<CandidateOnboardingVideoProgress> CandidateOnboardingVideoProgresses { get; set; } = new List<CandidateOnboardingVideoProgress>();

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingInvitations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ConvertedEmployeeId")]
    [InverseProperty("CandidateOnboardingInvitations")]
    public virtual Employee? ConvertedEmployee { get; set; }
}
