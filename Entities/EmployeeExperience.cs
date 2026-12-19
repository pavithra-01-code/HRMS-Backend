#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeExperience", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeExperience_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeExperience_PublicId", IsUnique = true)]
public partial class EmployeeExperience
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string CompanyName { get; set; } = null!;

    [StringLength(200)]
    public string JobTitle { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public bool IsCurrent { get; set; }

    [StringLength(2000)]
    public string? Responsibilities { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? LastCtc { get; set; }

    [StringLength(500)]
    public string? ReasonForLeaving { get; set; }

    public long? DocumentFileId { get; set; }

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
    [InverseProperty("EmployeeExperiences")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DocumentFileId")]
    [InverseProperty("EmployeeExperiences")]
    public virtual FileStorage? DocumentFile { get; set; }

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeExperiences")]
    public virtual Employee Employee { get; set; } = null!;
}
