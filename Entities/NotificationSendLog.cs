#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("NotificationSendLog", Schema = "wf")]
[Index("CompanyId", "SentAt", Name = "IX_wf_NotificationSendLog_SentAt")]
public partial class NotificationSendLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? NotificationRuleId { get; set; }

    [StringLength(100)]
    public string TriggerCode { get; set; } = null!;

    public Guid? RelatedEntityPublicId { get; set; }

    [StringLength(320)]
    public string ToEmail { get; set; } = null!;

    [StringLength(500)]
    public string Subject { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(2000)]
    public string? ErrorMessage { get; set; }

    [Precision(3)]
    public DateTime SentAt { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("NotificationSendLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("NotificationRuleId")]
    [InverseProperty("NotificationSendLogs")]
    public virtual NotificationRule? NotificationRule { get; set; }
}
