#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OffboardingException", Schema = "ofb")]
[Index("CompanyId", "OffboardingId", Name = "IX_ofb_OffboardingException_OffboardingId")]
[Index("CompanyId", "Status", Name = "IX_ofb_OffboardingException_Status")]
[Index("PublicId", Name = "UX_ofb_OffboardingException_PublicId", IsUnique = true)]
public partial class OffboardingException
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    public long? ClearanceTaskId { get; set; }

    [StringLength(200)]
    public string? TaskName { get; set; }

    [StringLength(60)]
    public string Category { get; set; } = null!;

    [StringLength(40)]
    public string Severity { get; set; } = null!;

    [StringLength(2000)]
    public string Reason { get; set; } = null!;

    public long? OwnerUserId { get; set; }

    [StringLength(80)]
    public string? OwnerRole { get; set; }

    public DateOnly? DueDate { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(2000)]
    public string? Resolution { get; set; }

    public long? ResolvedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ResolvedDate { get; set; }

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

    [ForeignKey("ClearanceTaskId")]
    [InverseProperty("OffboardingExceptions")]
    public virtual ClearanceTask? ClearanceTask { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OffboardingExceptions")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingExceptions")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("OwnerUserId")]
    [InverseProperty("OffboardingExceptionOwnerUsers")]
    public virtual User? OwnerUser { get; set; }

    [ForeignKey("ResolvedByUserId")]
    [InverseProperty("OffboardingExceptionResolvedByUsers")]
    public virtual User? ResolvedByUser { get; set; }
}
