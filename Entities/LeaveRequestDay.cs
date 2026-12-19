#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveRequestDay", Schema = "lve")]
[Index("CompanyId", "LeaveDate", Name = "IX_lve_LeaveRequestDay_LeaveDate")]
[Index("PublicId", Name = "UX_lve_LeaveRequestDay_PublicId", IsUnique = true)]
public partial class LeaveRequestDay
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LeaveRequestId { get; set; }

    public DateOnly LeaveDate { get; set; }

    [StringLength(30)]
    public string DayType { get; set; } = null!;

    public bool IsChargeable { get; set; }

    [Column(TypeName = "decimal(9, 4)")]
    public decimal Unit { get; set; }

    public bool IsSandwich { get; set; }

    public bool IsHoliday { get; set; }

    [StringLength(200)]
    public string? HolidayName { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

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
    [InverseProperty("LeaveRequestDays")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("LeaveRequestId")]
    [InverseProperty("LeaveRequestDays")]
    public virtual LeaveRequest LeaveRequest { get; set; } = null!;
}
