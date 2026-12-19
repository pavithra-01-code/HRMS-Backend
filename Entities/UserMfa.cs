#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("UserMfa", Schema = "sec")]
[Index("PublicId", Name = "UX_sec_UserMfa_PublicId", IsUnique = true)]
public partial class UserMfa
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    [StringLength(20)]
    public string Method { get; set; } = null!;

    [StringLength(500)]
    public string SecretEncrypted { get; set; } = null!;

    public bool IsEnabled { get; set; }

    [Precision(3)]
    public DateTime? EnabledAt { get; set; }

    public string? RecoveryCodesHash { get; set; }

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
    [InverseProperty("UserMfas")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("UserMfas")]
    public virtual User User { get; set; } = null!;
}
