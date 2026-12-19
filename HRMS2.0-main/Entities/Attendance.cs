#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Attendance", Schema = "att")]
[Index("CompanyId", "AttendanceDate", "Status", Name = "IX_att_Attendance_AttendanceDate_Status")]
[Index("PublicId", Name = "UX_att_Attendance_PublicId", IsUnique = true)]
public partial class Attendance
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public long? ShiftId { get; set; }

    [Precision(3)]
    public DateTime? FirstCheckIn { get; set; }

    [Precision(3)]
    public DateTime? LastCheckOut { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? WorkHours { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? OvertimeHours { get; set; }

    public int LateMinutes { get; set; }

    [StringLength(30)]
    public string Source { get; set; } = null!;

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

    [InverseProperty("Attendance")]
    public virtual ICollection<AttendanceLog> AttendanceLogs { get; set; } = new List<AttendanceLog>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Attendances")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Attendances")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ShiftId")]
    [InverseProperty("Attendances")]
    public virtual Shift? Shift { get; set; }

    [InverseProperty("Attendance")]
    public virtual ICollection<VendorBiometricPunch> VendorBiometricPunches { get; set; } = new List<VendorBiometricPunch>();
}
