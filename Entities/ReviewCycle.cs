#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ReviewCycle", Schema = "prf")]
[Index("PublicId", Name = "UX_prf_ReviewCycle_PublicId", IsUnique = true)]
public partial class ReviewCycle
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public int AssessmentWindowDays { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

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

    [InverseProperty("ReviewCycle")]
    public virtual ICollection<Appraisal> Appraisals { get; set; } = new List<Appraisal>();

    [ForeignKey("CompanyId")]
    [InverseProperty("ReviewCycles")]
    public virtual Company Company { get; set; } = null!;
}
