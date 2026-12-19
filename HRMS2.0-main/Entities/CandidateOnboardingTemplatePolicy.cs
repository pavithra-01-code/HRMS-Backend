#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingTemplatePolicy", Schema = "onb")]
[Index("CandidateOnboardingPolicyId", Name = "IX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingTemplatePolicy_PublicId", IsUnique = true)]
public partial class CandidateOnboardingTemplatePolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingTemplateId { get; set; }

    public long CandidateOnboardingPolicyId { get; set; }

    public int SortOrder { get; set; }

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

    [ForeignKey("CandidateOnboardingPolicyId")]
    [InverseProperty("CandidateOnboardingTemplatePolicies")]
    public virtual CandidateOnboardingPolicy CandidateOnboardingPolicy { get; set; } = null!;

    [ForeignKey("CandidateOnboardingTemplateId")]
    [InverseProperty("CandidateOnboardingTemplatePolicies")]
    public virtual CandidateOnboardingTemplate CandidateOnboardingTemplate { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingTemplatePolicies")]
    public virtual Company Company { get; set; } = null!;
}
