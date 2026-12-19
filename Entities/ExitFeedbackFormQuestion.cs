#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitFeedbackFormQuestion", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ExitFeedbackFormQuestion_PublicId", IsUnique = true)]
public partial class ExitFeedbackFormQuestion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long VersionId { get; set; }

    public Guid QuestionKey { get; set; }

    [StringLength(30)]
    public string QuestionType { get; set; } = null!;

    [StringLength(500)]
    public string QuestionText { get; set; } = null!;

    public bool IsRequired { get; set; } = true;

    public int DisplayOrder { get; set; }

    public string? OptionsJson { get; set; }

    public int? RatingMin { get; set; }

    public int? RatingMax { get; set; }

    [StringLength(100)]
    public string? RatingMinLabel { get; set; }

    [StringLength(100)]
    public string? RatingMaxLabel { get; set; }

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

    [ForeignKey("VersionId")]
    [InverseProperty("Questions")]
    public virtual ExitFeedbackFormVersion Version { get; set; } = null!;
}
