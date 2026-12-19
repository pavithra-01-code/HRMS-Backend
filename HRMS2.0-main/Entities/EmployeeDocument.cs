#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeDocument", Schema = "emp")]
[Index("CompanyId", "EmployeeId", "DocumentType", Name = "IX_emp_EmployeeDocument_EmployeeId_DocumentType")]
[Index("FileStorageId", Name = "IX_emp_EmployeeDocument_FileStorageId")]
[Index("PublicId", Name = "UX_emp_EmployeeDocument_PublicId", IsUnique = true)]
public partial class EmployeeDocument
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string DocumentType { get; set; } = null!;

    [StringLength(260)]
    public string DocumentName { get; set; } = null!;

    public long FileStorageId { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [StringLength(30)]
    public string VerificationStatus { get; set; } = null!;

    public long? VerifiedByUserId { get; set; }

    [Precision(3)]
    public DateTime? VerifiedDate { get; set; }

    [StringLength(1000)]
    public string? VerificationRemarks { get; set; }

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
    [InverseProperty("EmployeeDocuments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeDocuments")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("EmployeeDocuments")]
    public virtual FileStorage FileStorage { get; set; } = null!;

    [ForeignKey("VerifiedByUserId")]
    [InverseProperty("EmployeeDocuments")]
    public virtual User? VerifiedByUser { get; set; }
}
