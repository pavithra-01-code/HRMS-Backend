#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeSuggestion", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeSuggestion_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeSuggestion_PublicId", IsUnique = true)]
public partial class EmployeeSuggestion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string Title { get; set; } = null!;

    [StringLength(4000)]
    public string Description { get; set; } = null!;

    [StringLength(60)]
    public string Category { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReviewedDate { get; set; }

    [StringLength(1000)]
    public string? ReviewRemarks { get; set; }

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
    [InverseProperty("EmployeeSuggestions")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeSuggestions")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReviewedByUserId")]
    [InverseProperty("EmployeeSuggestions")]
    public virtual User? ReviewedByUser { get; set; }
}
