#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingPolicyAck", Schema = "onb")]
[Index("CandidateOnboardingPolicyId", Name = "IX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingPolicyAck_PublicId", IsUnique = true)]
public partial class CandidateOnboardingPolicyAck
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    public long CandidateOnboardingPolicyId { get; set; }

    public int PolicyVersion { get; set; }

    [StringLength(256)]
    public string AcceptedName { get; set; } = null!;

    [Precision(3)]
    public DateTime AcceptedAt { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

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
    [InverseProperty("CandidateOnboardingPolicyAcks")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CandidateOnboardingPolicyId")]
    [InverseProperty("CandidateOnboardingPolicyAcks")]
    public virtual CandidateOnboardingPolicy CandidateOnboardingPolicy { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingPolicyAcks")]
    public virtual Company Company { get; set; } = null!;
}
