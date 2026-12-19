#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Announcement", Schema = "svy")]
[Index("CompanyId", "PublishFrom", Name = "IX_svy_Announcement_PublishFrom")]
[Index("PublicId", Name = "UX_svy_Announcement_PublicId", IsUnique = true)]
public partial class Announcement
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Title { get; set; } = null!;

    public string Body { get; set; } = null!;

    [Precision(3)]
    public DateTime? PublishFrom { get; set; }

    [Precision(3)]
    public DateTime? PublishTo { get; set; }

    public bool IsPinned { get; set; }

    [StringLength(30)]
    public string AudienceType { get; set; } = null!;

    public long? TargetDepartmentId { get; set; }

    public long? TargetBranchId { get; set; }

    public long? PublishedByUserId { get; set; }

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
    [InverseProperty("Announcements")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("PublishedByUserId")]
    [InverseProperty("Announcements")]
    public virtual User? PublishedByUser { get; set; }

    [ForeignKey("TargetBranchId")]
    [InverseProperty("Announcements")]
    public virtual Branch? TargetBranch { get; set; }

    [ForeignKey("TargetDepartmentId")]
    [InverseProperty("Announcements")]
    public virtual Department? TargetDepartment { get; set; }
}
