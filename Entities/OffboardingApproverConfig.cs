#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>Company-level parallel resignation approval settings.</summary>
[Table("OffboardingApproverSettings", Schema = "ofb")]
[Index("CompanyId", Name = "UX_ofb_OffboardingApproverSettings_CompanyId", IsUnique = true)]
public class OffboardingApproverSettings
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public bool ParallelApprovalEnabled { get; set; } = true;

    /// <summary>Parallel (only supported mode).</summary>
    [StringLength(40)]
    public string ApprovalMode { get; set; } = "Parallel";

    /// <summary>DepartmentWise | ReportingManagersManager | ManualPerRequest</summary>
    [StringLength(40)]
    public string DepartmentHeadAssignmentMethod { get; set; } = "DepartmentWise";

    public bool ReportingManagerMandatory { get; set; } = true;

    public bool DepartmentHeadMandatory { get; set; } = true;

    public bool HrApprovalMandatory { get; set; } = true;

    /// <summary>AllMustApprove (fixed).</summary>
    [StringLength(40)]
    public string OverallApprovalRule { get; set; } = "AllMustApprove";

    /// <summary>AnyRejectionRejects (fixed).</summary>
    [StringLength(40)]
    public string RejectionRule { get; set; } = "AnyRejectionRejects";

    /// <summary>ReturnForCorrection (fixed).</summary>
    [StringLength(40)]
    public string ReturnRule { get; set; } = "ReturnForCorrection";

    /// <summary>RequireDistinctViaReassignment (fixed).</summary>
    [StringLength(60)]
    public string DuplicateApproverPolicy { get; set; } = "RequireDistinctViaReassignment";

    public bool EnableApprovalReminders { get; set; }

    public int FirstReminderAfterHours { get; set; } = 24;

    public int RepeatReminderIntervalHours { get; set; } = 48;

    public int MaximumReminderCount { get; set; } = 3;

    public bool EscalateToBackup { get; set; } = true;

    public bool EscalateToHrOrSuperAdmin { get; set; } = true;

    public bool NotifyInApp { get; set; } = true;

    public bool NotifyEmail { get; set; } = true;

    public int ConfigurationVersion { get; set; } = 1;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;
}

/// <summary>Effective-dated Department Head mapping for offboarding approvals.</summary>
[Table("OffboardingDeptHeadMapping", Schema = "ofb")]
[Index("CompanyId", "DepartmentId", "Status", Name = "IX_ofb_OffboardingDeptHeadMapping_Dept_Status")]
[Index("PublicId", Name = "UX_ofb_OffboardingDeptHeadMapping_PublicId", IsUnique = true)]
public class OffboardingDeptHeadMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long DepartmentId { get; set; }

    public long PrimaryApproverEmployeeId { get; set; }

    public long? BackupApproverEmployeeId { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    /// <summary>Active | Inactive</summary>
    [StringLength(20)]
    public string Status { get; set; } = "Active";

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    public virtual Department Department { get; set; } = null!;

    [ForeignKey("PrimaryApproverEmployeeId")]
    public virtual Employee PrimaryApproverEmployee { get; set; } = null!;

    [ForeignKey("BackupApproverEmployeeId")]
    public virtual Employee? BackupApproverEmployee { get; set; }
}

/// <summary>Effective-dated HR Approver mapping for offboarding approvals.</summary>
[Table("OffboardingHrApproverMapping", Schema = "ofb")]
[Index("CompanyId", "CoverageType", "Status", Name = "IX_ofb_OffboardingHrApproverMapping_Coverage_Status")]
[Index("PublicId", Name = "UX_ofb_OffboardingHrApproverMapping_PublicId", IsUnique = true)]
public class OffboardingHrApproverMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>AllDepartments | SpecificDepartment | EmploymentEntity</summary>
    [StringLength(40)]
    public string CoverageType { get; set; } = "AllDepartments";

    public long? DepartmentId { get; set; }

    public long? EntityCompanyId { get; set; }

    public long PrimaryApproverEmployeeId { get; set; }

    public long? BackupApproverEmployeeId { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = "Active";

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    public virtual Department? Department { get; set; }

    [ForeignKey("PrimaryApproverEmployeeId")]
    public virtual Employee PrimaryApproverEmployee { get; set; } = null!;

    [ForeignKey("BackupApproverEmployeeId")]
    public virtual Employee? BackupApproverEmployee { get; set; }
}
