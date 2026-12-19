#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Goal", Schema = "prf")]
[Index("CompanyId", "EmployeeId", Name = "IX_prf_Goal_EmployeeId")]
[Index("PublicId", Name = "UX_prf_Goal_PublicId", IsUnique = true)]
public partial class Goal
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? AppraisalId { get; set; }

    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(2000)]
    public string? Description { get; set; }

    public DateOnly TargetDate { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal Weight { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal ProgressPercent { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? SelfRating { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? TeamLeadRating { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? DeptHeadRating { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public bool IsLocked { get; set; }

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
    [InverseProperty("Goals")]
    public virtual Appraisal? Appraisal { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Goals")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Goals")]
    public virtual Employee Employee { get; set; } = null!;
}
