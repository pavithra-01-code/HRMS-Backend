#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ClearanceTask", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_ClearanceTask_PublicId", IsUnique = true)]
public partial class ClearanceTask
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(20)]
    public string TaskType { get; set; } = null!;

    [StringLength(60)]
    public string TaskCode { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(50)]
    public string? DepartmentCode { get; set; }

    public long? AssignedToUserId { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    public bool IsMandatory { get; set; }

    [StringLength(200)]
    public string? ConfirmationReference { get; set; }

    [StringLength(2000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime? CompletedAt { get; set; }

    public long? CompletedByUserId { get; set; }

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

    [ForeignKey("AssignedToUserId")]
    [InverseProperty("ClearanceTaskAssignedToUsers")]
    public virtual User? AssignedToUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ClearanceTasks")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("CompletedByUserId")]
    [InverseProperty("ClearanceTaskCompletedByUsers")]
    public virtual User? CompletedByUser { get; set; }

    [ForeignKey("OffboardingId")]
    [InverseProperty("ClearanceTasks")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [InverseProperty("ClearanceTask")]
    public virtual ICollection<OffboardingException> OffboardingExceptions { get; set; } = new List<OffboardingException>();
}
