#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeavePolicy", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_LeavePolicy_PublicId", IsUnique = true)]
public partial class LeavePolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    public short PolicyYear { get; set; }

    public bool IsDefault { get; set; }

    /// <summary>Policy-level approval flags (required / manager / HR), same shape as attendance policies.</summary>
    public string ApprovalJson { get; set; } = """{"required":true,"managerApproval":true,"hrApproval":false}""";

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

    [ForeignKey("CompanyId")]
    [InverseProperty("LeavePolicies")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("LeavePolicy")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("LeavePolicy")]
    public virtual ICollection<LeavePolicyItem> LeavePolicyItems { get; set; } = new List<LeavePolicyItem>();
}
