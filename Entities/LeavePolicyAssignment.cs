#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeavePolicyAssignment", Schema = "lve")]
[Index("LeavePolicyId", Name = "IX_lve_LeavePolicyAssignment_LeavePolicyId")]
[Index("PublicId", Name = "UX_lve_LeavePolicyAssignment_PublicId", IsUnique = true)]
public partial class LeavePolicyAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LeavePolicyId { get; set; }

    [StringLength(30)]
    public string TargetType { get; set; } = null!;

    public long? BranchId { get; set; }

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public long? EmployeeId { get; set; }

    [StringLength(30)]
    public string? EmploymentType { get; set; }

    public int Priority { get; set; }

    public short? PolicyYear { get; set; }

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

    [ForeignKey("BranchId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual Designation? Designation { get; set; }

    [ForeignKey("EmployeeId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual Employee? Employee { get; set; }

    [ForeignKey("LeavePolicyId")]
    [InverseProperty("LeavePolicyAssignments")]
    public virtual LeavePolicy LeavePolicy { get; set; } = null!;
}
