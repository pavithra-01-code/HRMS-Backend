#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PasswordHistory", Schema = "sec")]
[Index("CompanyId", "UserId", Name = "IX_sec_PasswordHistory_UserId")]
public partial class PasswordHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long UserId { get; set; }

    [StringLength(500)]
    public string PasswordHash { get; set; } = null!;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("PasswordHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("PasswordHistories")]
    public virtual User User { get; set; } = null!;
}
