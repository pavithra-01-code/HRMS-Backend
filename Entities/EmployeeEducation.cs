#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeEducation", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeEducation_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeEducation_PublicId", IsUnique = true)]
public partial class EmployeeEducation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string Qualification { get; set; } = null!;

    [StringLength(200)]
    public string Institution { get; set; } = null!;

    [StringLength(200)]
    public string? FieldOfStudy { get; set; }

    public short? StartYear { get; set; }

    public short? EndYear { get; set; }

    [StringLength(50)]
    public string? GradeOrScore { get; set; }

    public bool IsVerified { get; set; }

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
    [InverseProperty("EmployeeEducations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeEducations")]
    public virtual Employee Employee { get; set; } = null!;
}
