#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("BiometricUserMap", Schema = "att")]
[Index("CompanyId", "EmployeeId", Name = "IX_att_BiometricUserMap_EmployeeId")]
[Index("PublicId", Name = "UX_att_BiometricUserMap_PublicId", IsUnique = true)]
public partial class BiometricUserMap
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(100)]
    public string BiometricUserId { get; set; } = null!;

    [StringLength(100)]
    public string? Source { get; set; }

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
    [InverseProperty("BiometricUserMaps")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("BiometricUserMaps")]
    public virtual Employee Employee { get; set; } = null!;
}
