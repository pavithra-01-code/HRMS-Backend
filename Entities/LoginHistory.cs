#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LoginHistory", Schema = "sec")]
[Index("CompanyId", "UserId", "CreatedDate", Name = "IX_sec_LoginHistory_UserId_CreatedDate")]
public partial class LoginHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? UserId { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    public bool IsSuccess { get; set; }

    [StringLength(100)]
    public string? FailureReason { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("LoginHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("LoginHistories")]
    public virtual User? User { get; set; }
}
