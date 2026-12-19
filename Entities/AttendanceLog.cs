#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AttendanceLog", Schema = "att")]
[Index("AttendanceId", Name = "IX_att_AttendanceLog_AttendanceId")]
[Index("PublicId", Name = "UX_att_AttendanceLog_PublicId", IsUnique = true)]
public partial class AttendanceLog
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AttendanceId { get; set; }

    [Precision(3)]
    public DateTime CheckInTime { get; set; }

    [Precision(3)]
    public DateTime? CheckOutTime { get; set; }

    [StringLength(500)]
    public string? CheckInNote { get; set; }

    [StringLength(500)]
    public string? CheckOutNote { get; set; }

    public int? WorkedMinutes { get; set; }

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

    [ForeignKey("AttendanceId")]
    [InverseProperty("AttendanceLogs")]
    public virtual Attendance Attendance { get; set; } = null!;

    [InverseProperty("AttendanceLog")]
    public virtual ICollection<AttendanceRawPunch> AttendanceRawPunches { get; set; } = new List<AttendanceRawPunch>();

    [ForeignKey("CompanyId")]
    [InverseProperty("AttendanceLogs")]
    public virtual Company Company { get; set; } = null!;
}
