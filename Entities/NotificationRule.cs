#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("NotificationRule", Schema = "wf")]
[Index("EmailTemplateId", Name = "IX_wf_NotificationRule_EmailTemplateId")]
[Index("CompanyId", "TriggerCode", Name = "IX_wf_NotificationRule_TriggerCode")]
[Index("PublicId", Name = "UX_wf_NotificationRule_PublicId", IsUnique = true)]
public partial class NotificationRule
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(100)]
    public string TriggerCode { get; set; } = null!;

    public long EmailTemplateId { get; set; }

    public int MinLateMinutes { get; set; }

    public string? ScheduleJson { get; set; }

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
    [InverseProperty("NotificationRules")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmailTemplateId")]
    [InverseProperty("NotificationRules")]
    public virtual EmailTemplate EmailTemplate { get; set; } = null!;

    [InverseProperty("NotificationRule")]
    public virtual ICollection<NotificationRuleRecipient> NotificationRuleRecipients { get; set; } = new List<NotificationRuleRecipient>();

    [InverseProperty("NotificationRule")]
    public virtual ICollection<NotificationSendLog> NotificationSendLogs { get; set; } = new List<NotificationSendLog>();
}
