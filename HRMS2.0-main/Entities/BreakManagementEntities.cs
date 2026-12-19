#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>Configurable break interval for a shift (effective-dated).</summary>
[Table("ShiftBreakConfiguration", Schema = "att")]
[Index(nameof(PublicId), Name = "UX_att_ShiftBreakConfiguration_PublicId", IsUnique = true)]
public class ShiftBreakConfiguration
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ShiftId { get; set; }

    [StringLength(100)]
    public string ConfigurationName { get; set; } = "Default";

    [StringLength(100)]
    public string BreakName { get; set; } = "";

    [Precision(0)]
    public TimeOnly StartTime { get; set; }

    [Precision(0)]
    public TimeOnly EndTime { get; set; }

    public int AllowedMinutes { get; set; }

    public int GraceMinutes { get; set; }

    /// <summary>Hard cap for the break window (typically Allowed + Grace). 0 = Allowed + Grace.</summary>
    public int MaximumMinutes { get; set; }

    /// <summary>
    /// Shared daily grace pool when <see cref="GraceMode"/> is DailyTotal.
    /// Stored on each break row of a policy; calculation uses the max across active breaks.
    /// </summary>
    public int DailyGraceMinutes { get; set; }

    /// <summary>DailyTotal | PerBreak</summary>
    [StringLength(20)]
    public string GraceMode { get; set; } = "DailyTotal";

    /// <summary>CSV weekday numbers 0=Sun..6=Sat. Empty = all days.</summary>
    [StringLength(40)]
    public string? ApplicableDays { get; set; }

    /// <summary>CSV of department PublicIds. Empty/null = all departments.</summary>
    [StringLength(2000)]
    public string? ApplicableDepartmentIds { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(ShiftId))]
    public virtual Shift? Shift { get; set; }
}

/// <summary>One start/end session for a configured break on an attendance day.</summary>
[Table("EmployeeBreakLog", Schema = "att")]
[Index(nameof(PublicId), Name = "UX_att_EmployeeBreakLog_PublicId", IsUnique = true)]
public class EmployeeBreakLog
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? ShiftId { get; set; }

    public long BreakConfigurationId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public int BreakSessionNumber { get; set; } = 1;

    /// <summary>UTC server timestamp when break started.</summary>
    public DateTime ActualStartUtc { get; set; }

    /// <summary>UTC server timestamp when break ended; null = incomplete.</summary>
    public DateTime? ActualEndUtc { get; set; }

    public int? ActualDurationMinutes { get; set; }

    public int? IndividualExcessMinutes { get; set; }

    /// <summary>Active | Completed | Incomplete</summary>
    [StringLength(20)]
    public string Status { get; set; } = "Active";

    [StringLength(500)]
    public string? EmployeeRemarks { get; set; }

    [StringLength(500)]
    public string? HrRemarks { get; set; }

    /// <summary>Client idempotency key to prevent duplicate start/end.</summary>
    [StringLength(80)]
    public string? IdempotencyKey { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(BreakConfigurationId))]
    public virtual ShiftBreakConfiguration? BreakConfiguration { get; set; }
}

/// <summary>Optional daily rollup; recalculable from EmployeeBreakLog.</summary>
[Table("EmployeeBreakDailySummary", Schema = "att")]
[Index(nameof(PublicId), Name = "UX_att_EmployeeBreakDailySummary_PublicId", IsUnique = true)]
public class EmployeeBreakDailySummary
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? ShiftId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public int TotalAllowedMinutes { get; set; }

    public int TotalActualMinutes { get; set; }

    /// <summary>Raw excess: max(0, actual − allowed), before grace.</summary>
    public int TotalExcessMinutes { get; set; }

    /// <summary>Configured daily grace pool applied for the day.</summary>
    public int TotalGraceMinutes { get; set; }

    /// <summary>Excess remaining after grace: max(0, TotalExcess − TotalGrace).</summary>
    public int BeyondGraceMinutes { get; set; }

    public int ExceededBreakCount { get; set; }

    public int IncompleteBreakCount { get; set; }

    public int MissingBreakCount { get; set; }

    /// <summary>WithinLimit | WithinGrace | Exceeded | Incomplete | NotRecorded | Reviewed</summary>
    [StringLength(30)]
    public string Status { get; set; } = "NotRecorded";

    /// <summary>Open | PendingReview | Reviewed</summary>
    [StringLength(30)]
    public string ReviewStatus { get; set; } = "Open";

    [StringLength(1000)]
    public string? EmployeeExplanation { get; set; }

    [StringLength(1000)]
    public string? HrRemarks { get; set; }

    public DateTime CalculatedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public long? ReviewedBy { get; set; }
}
