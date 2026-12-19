#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeBackgroundVerification", Schema = "emp")]
[Index("EmployeeId", Name = "IX_emp_EmployeeBackgroundVerification_EmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeBackgroundVerification_PublicId", IsUnique = true)]
public partial class EmployeeBackgroundVerification
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string VerificationType { get; set; } = null!;

    [StringLength(200)]
    public string? VendorName { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime InitiatedDate { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

    [StringLength(1000)]
    public string? ResultSummary { get; set; }

    public long? ReportFileId { get; set; }

    public long? VerifiedByUserId { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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
    [InverseProperty("EmployeeBackgroundVerifications")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeBackgroundVerifications")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReportFileId")]
    [InverseProperty("EmployeeBackgroundVerifications")]
    public virtual FileStorage? ReportFile { get; set; }

    [ForeignKey("VerifiedByUserId")]
    [InverseProperty("EmployeeBackgroundVerifications")]
    public virtual User? VerifiedByUser { get; set; }
}
