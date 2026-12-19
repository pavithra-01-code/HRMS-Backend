#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeProfileReference", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeProfileReference_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeProfileReference_PublicId", IsUnique = true)]
public partial class EmployeeProfileReference
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string ReferenceType { get; set; } = null!;

    [StringLength(200)]
    public string ReferenceName { get; set; } = null!;

    [StringLength(200)]
    public string? Organization { get; set; }

    [StringLength(200)]
    public string? Designation { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    public int? YearsKnown { get; set; }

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
    [InverseProperty("EmployeeProfileReferences")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeProfileReferences")]
    public virtual Employee Employee { get; set; } = null!;
}
