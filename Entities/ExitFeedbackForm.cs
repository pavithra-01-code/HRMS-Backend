#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitFeedbackForm", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ExitFeedbackForm_PublicId", IsUnique = true)]
public partial class ExitFeedbackForm
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? LatestPublishedVersionId { get; set; }

    public long? ActiveDraftVersionId { get; set; }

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

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("LatestPublishedVersionId")]
    public virtual ExitFeedbackFormVersion? LatestPublishedVersion { get; set; }

    [ForeignKey("ActiveDraftVersionId")]
    public virtual ExitFeedbackFormVersion? ActiveDraftVersion { get; set; }

    [InverseProperty("Form")]
    public virtual ICollection<ExitFeedbackFormVersion> Versions { get; set; } = new List<ExitFeedbackFormVersion>();

    [InverseProperty("Form")]
    public virtual ICollection<ExitFeedbackFormHistory> Histories { get; set; } = new List<ExitFeedbackFormHistory>();
}
