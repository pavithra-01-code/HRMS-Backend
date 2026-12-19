#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveBalance", Schema = "lve")]
[Index("LeaveTypeId", Name = "IX_lve_LeaveBalance_LeaveTypeId")]
[Index("PublicId", Name = "UX_lve_LeaveBalance_PublicId", IsUnique = true)]
public partial class LeaveBalance
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long LeaveTypeId { get; set; }

    public short BalanceYear { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal EntitledDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal UsedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal CarriedForwardDays { get; set; }

    [Column(TypeName = "decimal(12, 2)")]
    public decimal? RemainingDays { get; set; }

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
    [InverseProperty("LeaveBalances")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("LeaveBalances")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("LeaveTypeId")]
    [InverseProperty("LeaveBalances")]
    public virtual LeaveType LeaveType { get; set; } = null!;
}
