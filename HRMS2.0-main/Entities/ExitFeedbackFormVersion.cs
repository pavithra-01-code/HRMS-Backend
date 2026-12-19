#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitFeedbackFormVersion", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ExitFeedbackFormVersion_PublicId", IsUnique = true)]
public partial class ExitFeedbackFormVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long FormId { get; set; }

    public int VersionNumber { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedByUserId { get; set; }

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

    [ForeignKey("FormId")]
    [InverseProperty("Versions")]
    public virtual ExitFeedbackForm Form { get; set; } = null!;

    [ForeignKey("PublishedByUserId")]
    public virtual User? PublishedByUser { get; set; }

    [InverseProperty("Version")]
    public virtual ICollection<ExitFeedbackFormQuestion> Questions { get; set; } = new List<ExitFeedbackFormQuestion>();
}
