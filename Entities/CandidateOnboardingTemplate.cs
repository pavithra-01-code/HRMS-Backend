#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingTemplate", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingTemplate_PublicId", IsUnique = true)]
public partial class CandidateOnboardingTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    public bool IsDefault { get; set; }

    public string StepsJson { get; set; } = null!;

    public long? CandidateOnboardingQuizId { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal PassingPercent { get; set; }

    public int MaxQuizAttempts { get; set; }

    public int RequiredVideoWatchPercent { get; set; }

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

    [InverseProperty("CandidateOnboardingTemplate")]
    public virtual ICollection<CandidateOnboardingInvitation> CandidateOnboardingInvitations { get; set; } = new List<CandidateOnboardingInvitation>();

    [ForeignKey("CandidateOnboardingQuizId")]
    [InverseProperty("CandidateOnboardingTemplates")]
    public virtual CandidateOnboardingQuiz? CandidateOnboardingQuiz { get; set; }

    [InverseProperty("CandidateOnboardingTemplate")]
    public virtual ICollection<CandidateOnboardingTemplateDocument> CandidateOnboardingTemplateDocuments { get; set; } = new List<CandidateOnboardingTemplateDocument>();

    [InverseProperty("CandidateOnboardingTemplate")]
    public virtual ICollection<CandidateOnboardingTemplatePolicy> CandidateOnboardingTemplatePolicies { get; set; } = new List<CandidateOnboardingTemplatePolicy>();

    [InverseProperty("CandidateOnboardingTemplate")]
    public virtual ICollection<CandidateOnboardingTemplateVideo> CandidateOnboardingTemplateVideos { get; set; } = new List<CandidateOnboardingTemplateVideo>();

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingTemplates")]
    public virtual Company Company { get; set; } = null!;
}
