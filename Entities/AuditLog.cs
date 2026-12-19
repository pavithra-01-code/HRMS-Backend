#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AuditLog", Schema = "plt")]
[Index("CompanyId", "CreatedDate", Name = "IX_plt_AuditLog_CreatedDate")]
[Index("CompanyId", "EntityName", "EntityKey", Name = "IX_plt_AuditLog_EntityName_EntityKey")]
public partial class AuditLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? UserId { get; set; }

    [StringLength(100)]
    public string EntityName { get; set; } = null!;

    [StringLength(64)]
    public string EntityKey { get; set; } = null!;

    [StringLength(10)]
    public string Action { get; set; } = null!;

    public string? OldValues { get; set; }

    public string? NewValues { get; set; }

    public Guid? CorrelationId { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("AuditLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("AuditLogs")]
    public virtual User? User { get; set; }
}
