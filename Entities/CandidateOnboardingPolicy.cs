#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingPolicy", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingPolicy_PublicId", IsUnique = true)]
public partial class CandidateOnboardingPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(300)]
    public string Title { get; set; } = null!;

    [StringLength(100)]
    public string? Category { get; set; }

    public string ContentHtml { get; set; } = null!;

    public int PolicyVersion { get; set; }

    public DateOnly? EffectiveDate { get; set; }

    public bool IsMandatory { get; set; }

    public int DisplayOrder { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [InverseProperty("CandidateOnboardingPolicy")]
    public virtual ICollection<CandidateOnboardingPolicyAck> CandidateOnboardingPolicyAcks { get; set; } = new List<CandidateOnboardingPolicyAck>();

    [InverseProperty("CandidateOnboardingPolicy")]
    public virtual ICollection<CandidateOnboardingTemplatePolicy> CandidateOnboardingTemplatePolicies { get; set; } = new List<CandidateOnboardingTemplatePolicy>();

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingPolicies")]
    public virtual Company Company { get; set; } = null!;
}
