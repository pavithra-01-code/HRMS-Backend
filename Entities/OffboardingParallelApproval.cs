#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>One independent parallel approver assignment for an offboarding case.</summary>
[Table("OffboardingParallelApproval", Schema = "ofb")]
[Index("CompanyId", "OffboardingId", "ApproverRole", Name = "UX_ofb_OffboardingParallelApproval_Case_Role", IsUnique = true)]
[Index("CompanyId", "ApproverEmployeeId", "ApprovalStatus", Name = "IX_ofb_OffboardingParallelApproval_Approver")]
public partial class OffboardingParallelApproval
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    /// <summary>ReportingManager | DepartmentHead | HrApprover</summary>
    [StringLength(40)]
    public string ApproverRole { get; set; } = null!;

    public long? ApproverEmployeeId { get; set; }

    /// <summary>Pending | Approved | Rejected | ReturnedForCorrection | ConfigurationRequired</summary>
    [StringLength(40)]
    public string ApprovalStatus { get; set; } = "Pending";

    [StringLength(40)]
    public string? Decision { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime AssignedAt { get; set; }

    [Precision(3)]
    public DateTime? ViewedAt { get; set; }

    [Precision(3)]
    public DateTime? DecisionAt { get; set; }

    public long? AssignedByUserId { get; set; }

    public long? DecisionByUserId { get; set; }

    public long? ReassignedFromEmployeeId { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingParallelApprovals")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("ApproverEmployeeId")]
    public virtual Employee? ApproverEmployee { get; set; }

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;
}
