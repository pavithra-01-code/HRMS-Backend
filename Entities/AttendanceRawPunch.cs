#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AttendanceRawPunch", Schema = "att")]
[Index("CompanyId", "EmployeeId", "AttendanceDate", Name = "IX_att_AttendanceRawPunch_EmployeeId_AttendanceDate")]
[Index("CompanyId", "ProcessStatus", "PunchTime", Name = "IX_att_AttendanceRawPunch_ProcessStatus_PunchTime")]
[Index("PublicId", Name = "UX_att_AttendanceRawPunch_PublicId", IsUnique = true)]
public partial class AttendanceRawPunch
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    [Precision(3)]
    public DateTime PunchTime { get; set; }

    [StringLength(10)]
    public string PunchType { get; set; } = null!;

    [StringLength(50)]
    public string Source { get; set; } = null!;

    [StringLength(500)]
    public string? Note { get; set; }

    [Column(TypeName = "decimal(9, 6)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "decimal(9, 6)")]
    public decimal? Longitude { get; set; }

    [StringLength(400)]
    public string? LocationLabel { get; set; }

    [StringLength(30)]
    public string ProcessStatus { get; set; } = null!;

    [StringLength(500)]
    public string? ProcessMessage { get; set; }

    public long? AttendanceLogId { get; set; }

    [Precision(3)]
    public DateTime? ProcessedDate { get; set; }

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

    [ForeignKey("AttendanceLogId")]
    [InverseProperty("AttendanceRawPunches")]
    public virtual AttendanceLog? AttendanceLog { get; set; }

    [InverseProperty("RawPunch")]
    public virtual ICollection<BiometricSyncLog> BiometricSyncLogs { get; set; } = new List<BiometricSyncLog>();

    [ForeignKey("CompanyId")]
    [InverseProperty("AttendanceRawPunches")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("AttendanceRawPunches")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("RawPunch")]
    public virtual ICollection<VendorBiometricPunch> VendorBiometricPunches { get; set; } = new List<VendorBiometricPunch>();
}
