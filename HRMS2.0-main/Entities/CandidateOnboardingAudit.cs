#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingAudit", Schema = "onb")]
[Index("CompanyId", "CandidateOnboardingInvitationId", "CreatedDate", Name = "IX_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId_CreatedDate")]
public partial class CandidateOnboardingAudit
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    [StringLength(100)]
    public string Action { get; set; } = null!;

    [StringLength(20)]
    public string ActorType { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [StringLength(256)]
    public string? ActorEmail { get; set; }

    [StringLength(40)]
    public string? OldStatus { get; set; }

    [StringLength(40)]
    public string? NewStatus { get; set; }

    [StringLength(2000)]
    public string? Remarks { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    public string? DetailsJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("ActorUserId")]
    [InverseProperty("CandidateOnboardingAudits")]
    public virtual User? ActorUser { get; set; }

    [ForeignKey("CandidateOnboardingInvitationId")]
    [InverseProperty("CandidateOnboardingAudits")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingAudits")]
    public virtual Company Company { get; set; } = null!;
}
