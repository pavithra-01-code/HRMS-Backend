#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ActivityLog", Schema = "plt")]
[Index("CompanyId", "UserId", "CreatedDate", Name = "IX_plt_ActivityLog_UserId_CreatedDate")]
public partial class ActivityLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? UserId { get; set; }

    [StringLength(60)]
    public string? Module { get; set; }

    [StringLength(100)]
    public string Action { get; set; } = null!;

    [StringLength(100)]
    public string? EntityName { get; set; }

    public Guid? EntityPublicId { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ActivityLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("ActivityLogs")]
    public virtual User? User { get; set; }
}
