#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("NotificationRuleRecipient", Schema = "wf")]
[Index("NotificationRuleId", Name = "IX_wf_NotificationRuleRecipient_NotificationRuleId")]
[Index("PublicId", Name = "UX_wf_NotificationRuleRecipient_PublicId", IsUnique = true)]
public partial class NotificationRuleRecipient
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long NotificationRuleId { get; set; }

    [StringLength(30)]
    public string RecipientType { get; set; } = null!;

    public long? RoleId { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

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
    [InverseProperty("NotificationRuleRecipients")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("NotificationRuleId")]
    [InverseProperty("NotificationRuleRecipients")]
    public virtual NotificationRule NotificationRule { get; set; } = null!;

    [ForeignKey("RoleId")]
    [InverseProperty("NotificationRuleRecipients")]
    public virtual Role? Role { get; set; }
}
