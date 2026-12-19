#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("BiometricSyncLog", Schema = "att")]
[Index("CompanyId", "Status", "NextRetryAt", Name = "IX_att_BiometricSyncLog_Status_NextRetryAt")]
public partial class BiometricSyncLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? BiometricDeviceId { get; set; }

    [StringLength(50)]
    public string SyncType { get; set; } = null!;

    public string? RequestPayload { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(2000)]
    public string? ErrorMessage { get; set; }

    public int PunchCount { get; set; }

    public int ProcessedCount { get; set; }

    public int RetryCount { get; set; }

    [Precision(3)]
    public DateTime? NextRetryAt { get; set; }

    public long? RawPunchId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("BiometricDeviceId")]
    [InverseProperty("BiometricSyncLogs")]
    public virtual BiometricDevice? BiometricDevice { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("BiometricSyncLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("RawPunchId")]
    [InverseProperty("BiometricSyncLogs")]
    public virtual AttendanceRawPunch? RawPunch { get; set; }
}
