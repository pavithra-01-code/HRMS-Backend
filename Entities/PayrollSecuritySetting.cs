#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollSecuritySetting", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayrollSecuritySetting_PublicId", IsUnique = true)]
public partial class PayrollSecuritySetting
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(1000)]
    public string EncryptedPayrollPassword { get; set; } = null!;

    [StringLength(500)]
    public string PasswordSalt { get; set; } = null!;

    [StringLength(500)]
    public string PasswordNonce { get; set; } = null!;

    [StringLength(500)]
    public string PasswordTag { get; set; } = null!;

    [StringLength(500)]
    public string SecurityKeyHash { get; set; } = null!;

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

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollSecuritySettings")]
    public virtual Company Company { get; set; } = null!;
}
