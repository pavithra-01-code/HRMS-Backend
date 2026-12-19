#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeavePolicyItem", Schema = "lve")]
[Index("LeaveTypeId", Name = "IX_lve_LeavePolicyItem_LeaveTypeId")]
[Index("PublicId", Name = "UX_lve_LeavePolicyItem_PublicId", IsUnique = true)]
public partial class LeavePolicyItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LeavePolicyId { get; set; }

    public long LeaveTypeId { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal EntitledDays { get; set; }

    [StringLength(30)]
    public string AccrualFrequency { get; set; } = null!;

    public bool IsCarryForward { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxCarryForwardDays { get; set; }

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
    [InverseProperty("LeavePolicyItems")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("LeavePolicyId")]
    [InverseProperty("LeavePolicyItems")]
    public virtual LeavePolicy LeavePolicy { get; set; } = null!;

    [ForeignKey("LeaveTypeId")]
    [InverseProperty("LeavePolicyItems")]
    public virtual LeaveType LeaveType { get; set; } = null!;
}
