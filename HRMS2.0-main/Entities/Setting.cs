#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Setting", Schema = "plt")]
[Index("PublicId", Name = "UX_plt_Setting_PublicId", IsUnique = true)]
public partial class Setting
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(150)]
    public string SettingKey { get; set; } = null!;

    public string? SettingValue { get; set; }

    [StringLength(20)]
    public string ValueType { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsEncrypted { get; set; }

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
    [InverseProperty("Settings")]
    public virtual Company Company { get; set; } = null!;
}
