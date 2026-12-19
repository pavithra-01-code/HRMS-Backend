#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingVideo", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingVideo_PublicId", IsUnique = true)]
public partial class CandidateOnboardingVideo
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(300)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string YoutubeUrl { get; set; } = null!;

    [StringLength(32)]
    public string YoutubeVideoId { get; set; } = null!;

    public int RequiredWatchPercent { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsMandatory { get; set; }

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

    [InverseProperty("CandidateOnboardingVideo")]
    public virtual ICollection<CandidateOnboardingTemplateVideo> CandidateOnboardingTemplateVideos { get; set; } = new List<CandidateOnboardingTemplateVideo>();

    [InverseProperty("CandidateOnboardingVideo")]
    public virtual ICollection<CandidateOnboardingVideoProgress> CandidateOnboardingVideoProgresses { get; set; } = new List<CandidateOnboardingVideoProgress>();

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingVideos")]
    public virtual Company Company { get; set; } = null!;
}
