#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("AttendanceRequestPolicy", Schema = "att")]
public class AttendanceRequestPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Regularization | WorkFromHome | OnDuty | HourlyPermission</summary>
    [StringLength(40)]
    public string RequestType { get; set; } = "";

    [StringLength(40)]
    public string Code { get; set; } = "";

    [StringLength(150)]
    public string Name { get; set; } = "";

    [StringLength(1000)]
    public string? Description { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsDefault { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>JSON rules for Rules &amp; Limits UI.</summary>
    public string RulesJson { get; set; } = "{}";

    /// <summary>JSON reminder / notification configuration.</summary>
    public string ReminderJson { get; set; } = "{}";

    /// <summary>JSON approval configuration.</summary>
    public string ApprovalJson { get; set; } = "{}";

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public ICollection<AttendanceRequestPolicyAssignment> Assignments { get; set; } = new List<AttendanceRequestPolicyAssignment>();
}

[Table("AttendanceRequestPolicyAssignment", Schema = "att")]
public class AttendanceRequestPolicyAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AttendanceRequestPolicyId { get; set; }

    /// <summary>Company | Department | EmploymentType | Designation | Employee</summary>
    [StringLength(30)]
    public string TargetType { get; set; } = "";

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public long? EmployeeId { get; set; }

    [StringLength(50)]
    public string? EmploymentType { get; set; }

    public int Priority { get; set; } = 40;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public AttendanceRequestPolicy AttendanceRequestPolicy { get; set; } = null!;
}

[Table("AttendanceRequestReminderLog", Schema = "att")]
public class AttendanceRequestReminderLog
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? PolicyId { get; set; }

    [StringLength(40)]
    public string RequestType { get; set; } = "";

    [StringLength(100)]
    public string SourceKey { get; set; } = "";

    [StringLength(80)]
    public string ReminderKey { get; set; } = "";

    public DateOnly? AttendanceDate { get; set; }

    public DateTime ApplicationDeadlineUtc { get; set; }

    public DateTime ScheduledForUtc { get; set; }

    public DateTime? SentAtUtc { get; set; }

    [StringLength(30)]
    public string Channel { get; set; } = "InApp";

    [StringLength(30)]
    public string Status { get; set; } = "Pending";

    public int RetryCount { get; set; }

    [StringLength(1000)]
    public string? ErrorDetails { get; set; }

    public DateTime CreatedDate { get; set; }

    public bool IsDeleted { get; set; }
}
