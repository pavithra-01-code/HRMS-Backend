#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("BiometricDevice", Schema = "att")]
[Index("PublicId", Name = "UX_att_BiometricDevice_PublicId", IsUnique = true)]
public partial class BiometricDevice
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string DeviceCode { get; set; } = null!;

    [StringLength(200)]
    public string DeviceName { get; set; } = null!;

    [StringLength(100)]
    public string? DeviceIp { get; set; }

    [StringLength(100)]
    public string? SerialNumber { get; set; }

    public long? BranchId { get; set; }

    [StringLength(200)]
    public string? Location { get; set; }

    public long? ShiftId { get; set; }

    [StringLength(100)]
    public string Vendor { get; set; } = null!;

    [StringLength(500)]
    public string ApiKeyHash { get; set; } = null!;

    [StringLength(1000)]
    public string? AllowedIpList { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    [Precision(3)]
    public DateTime? LastSeenAt { get; set; }

    [Precision(3)]
    public DateTime? LastSyncAt { get; set; }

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

    [InverseProperty("BiometricDevice")]
    public virtual ICollection<BiometricSyncLog> BiometricSyncLogs { get; set; } = new List<BiometricSyncLog>();

    [ForeignKey("BranchId")]
    [InverseProperty("BiometricDevices")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("BiometricDevices")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ShiftId")]
    [InverseProperty("BiometricDevices")]
    public virtual Shift? Shift { get; set; }
}
