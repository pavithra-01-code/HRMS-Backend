#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>
/// Phase 6E: company policy for F&amp;F leave encashment amount (salary basis + day divisor).
/// Without an active policy, encashment days may still be assessed but amount requires HR review.
/// </summary>
[Table("LeaveEncashmentSettlementPolicy", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_LeaveEncashmentSettlementPolicy_PublicId", IsUnique = true)]
public partial class LeaveEncashmentSettlementPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Null = applies to all leave types with <c>LeaveType.IsEncashable</c>.</summary>
    public long? LeaveTypeId { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxEncashableDays { get; set; }

    /// <summary>MASTER (gross/master salary) or BASIC.</summary>
    [StringLength(20)]
    public string SalaryBasis { get; set; } = "MASTER";

    [Column(TypeName = "decimal(10, 4)")]
    public decimal DayDivisor { get; set; }

    public int RoundDecimals { get; set; } = 2;

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;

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
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("LeaveTypeId")]
    public virtual LeaveType? LeaveType { get; set; }
}
