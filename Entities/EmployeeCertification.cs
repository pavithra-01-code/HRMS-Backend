#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeCertification", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeCertification_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeCertification_PublicId", IsUnique = true)]
public partial class EmployeeCertification
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string CertificationName { get; set; } = null!;

    [StringLength(200)]
    public string? IssuingBody { get; set; }

    [StringLength(100)]
    public string? CertificateNumber { get; set; }

    public DateOnly IssueDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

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
    [InverseProperty("EmployeeCertifications")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DocumentFileId")]
    [InverseProperty("EmployeeCertifications")]
    public virtual FileStorage? DocumentFile { get; set; }

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeCertifications")]
    public virtual Employee Employee { get; set; } = null!;
}
