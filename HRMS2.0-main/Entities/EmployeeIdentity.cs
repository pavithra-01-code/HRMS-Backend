#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeIdentity", Schema = "emp")]
[Index("CompanyId", "IdentityType", "NumberHash", Name = "IX_emp_EmployeeIdentity_IdentityType_NumberHash")]
[Index("PublicId", Name = "UX_emp_EmployeeIdentity_PublicId", IsUnique = true)]
public partial class EmployeeIdentity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string IdentityType { get; set; } = null!;

    [StringLength(500)]
    public string NumberEncrypted { get; set; } = null!;

    [StringLength(40)]
    public string? NumberMasked { get; set; }

    [StringLength(64)]
    [Unicode(false)]
    public string? NumberHash { get; set; }

    [StringLength(60)]
    public string? IssuingCountry { get; set; }

    public DateOnly? IssueDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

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
    [InverseProperty("EmployeeIdentities")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeIdentities")]
    public virtual Employee Employee { get; set; } = null!;
}
