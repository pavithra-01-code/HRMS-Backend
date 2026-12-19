#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AppraisalRating", Schema = "prf")]
[Index("PublicId", Name = "UX_prf_AppraisalRating_PublicId", IsUnique = true)]
public partial class AppraisalRating
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AppraisalId { get; set; }

    [StringLength(20)]
    public string RaterRole { get; set; } = null!;

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? Rating { get; set; }

    [StringLength(2000)]
    public string? Comments { get; set; }

    public long? RatedByUserId { get; set; }

    [Precision(3)]
    public DateTime? RatedDate { get; set; }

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

    [ForeignKey("AppraisalId")]
    [InverseProperty("AppraisalRatings")]
    public virtual Appraisal Appraisal { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AppraisalRatings")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("RatedByUserId")]
    [InverseProperty("AppraisalRatings")]
    public virtual User? RatedByUser { get; set; }
}
