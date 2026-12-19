#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollSecureSession", Schema = "pay")]
[Index("CompanyId", "UserId", "ExpiresAt", Name = "IX_pay_PayrollSecureSession_UserId_ExpiresAt")]
public partial class PayrollSecureSession
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    [StringLength(128)]
    public string SessionTokenHash { get; set; } = null!;

    [Precision(3)]
    public DateTime ExpiresAt { get; set; }

    [Precision(3)]
    public DateTime? InvalidatedAt { get; set; }

    [StringLength(200)]
    public string? InvalidationReason { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollSecureSessions")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("PayrollSecureSessions")]
    public virtual User User { get; set; } = null!;
}
