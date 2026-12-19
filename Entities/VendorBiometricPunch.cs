#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("VendorBiometricPunch", Schema = "att")]
[Index("CompanyId", "ProcessStatus", "PunchTime", Name = "IX_att_VendorBiometricPunch_ProcessStatus_PunchTime")]
public partial class VendorBiometricPunch
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string VendorEmployeeCode { get; set; } = null!;

    public long? EmployeeId { get; set; }

    [Precision(3)]
    public DateTime PunchTime { get; set; }

    [StringLength(10)]
    public string? PunchType { get; set; }

    [StringLength(30)]
    public string ProcessStatus { get; set; } = null!;

    [StringLength(1000)]
    public string? ProcessMessage { get; set; }

    public string? RequestPayload { get; set; }

    public long? RawPunchId { get; set; }

    public long? AttendanceId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("AttendanceId")]
    [InverseProperty("VendorBiometricPunches")]
    public virtual Attendance? Attendance { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("VendorBiometricPunches")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("VendorBiometricPunches")]
    public virtual Employee? Employee { get; set; }

    [ForeignKey("RawPunchId")]
    [InverseProperty("VendorBiometricPunches")]
    public virtual AttendanceRawPunch? RawPunch { get; set; }
}
