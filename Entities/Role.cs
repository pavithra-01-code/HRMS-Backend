#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Role", Schema = "sec")]
[Index("PublicId", Name = "UX_sec_Role_PublicId", IsUnique = true)]
public partial class Role
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [StringLength(100)]
    public string NormalizedName { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsSystem { get; set; }

    public int? DisplayOrder { get; set; }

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

    [InverseProperty("ApproverRole")]
    public virtual ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Roles")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Role")]
    public virtual ICollection<NotificationRuleRecipient> NotificationRuleRecipients { get; set; } = new List<NotificationRuleRecipient>();

    [InverseProperty("Role")]
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();

    [InverseProperty("Role")]
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}
