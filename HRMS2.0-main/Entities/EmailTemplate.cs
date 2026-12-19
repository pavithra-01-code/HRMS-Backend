#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmailTemplate", Schema = "wf")]
[Index("PublicId", Name = "UX_wf_EmailTemplate_PublicId", IsUnique = true)]
public partial class EmailTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(60)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string Subject { get; set; } = null!;

    public string BodyHtml { get; set; } = null!;

    public string? BodyText { get; set; }

    [StringLength(60)]
    public string? Module { get; set; }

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
    [InverseProperty("EmailTemplates")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("EmailTemplate")]
    public virtual ICollection<NotificationRule> NotificationRules { get; set; } = new List<NotificationRule>();
}
