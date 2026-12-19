#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingTemplateVideo", Schema = "onb")]
[Index("CandidateOnboardingVideoId", Name = "IX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingTemplateVideo_PublicId", IsUnique = true)]
public partial class CandidateOnboardingTemplateVideo
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingTemplateId { get; set; }

    public long CandidateOnboardingVideoId { get; set; }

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

    [ForeignKey("CandidateOnboardingTemplateId")]
    [InverseProperty("CandidateOnboardingTemplateVideos")]
    public virtual CandidateOnboardingTemplate CandidateOnboardingTemplate { get; set; } = null!;

    [ForeignKey("CandidateOnboardingVideoId")]
    [InverseProperty("CandidateOnboardingTemplateVideos")]
    public virtual CandidateOnboardingVideo CandidateOnboardingVideo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingTemplateVideos")]
    public virtual Company Company { get; set; } = null!;
}
