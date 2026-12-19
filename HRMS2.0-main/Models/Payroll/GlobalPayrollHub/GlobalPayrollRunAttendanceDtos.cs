#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>
/// Run-level attendance snapshot stored on <c>gp.PayrollRun.AttendanceSnapshotJson</c>.
/// Employee-specific approved Time Masters results — never invented day counts.
/// </summary>
public sealed class GlobalPayrollRunAttendanceSnapshotDto
{
    public string Source { get; set; } = "TimeMasters";
    public Guid? MappingPublicId { get; set; }
    public string? MappingJson { get; set; }
    public string SnapshotVersion { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string Note { get; set; } =
        "Employee attendance from approved Time Masters data. Global Payroll does not recalculate attendance.";
    public List<GlobalPayrollRunEmployeeAttendanceDto> Employees { get; set; } = [];
    public List<string> Exceptions { get; set; } = [];

    /// <summary>Optional employee filter chosen at run creation (employee public ids).</summary>
    public List<Guid>? SelectedEmployeePublicIds { get; set; }

    /// <summary>Set on refresh: why the attendance snapshot was re-fetched.</summary>
    public string? RevisionReason { get; set; }

    public DateTime? RevisedAt { get; set; }

    /// <summary>User id that triggered the refresh.</summary>
    public long? RevisedBy { get; set; }

    /// <summary>1-based revision counter; 1 = first fetch, increments on each refresh.</summary>
    public int Revision { get; set; } = 1;

    /// <summary>Previous snapshot (one level deep; its own PriorSnapshotVersion is cleared).</summary>
    public GlobalPayrollRunAttendanceSnapshotDto? PriorSnapshotVersion { get; set; }
}

public sealed class GlobalPayrollRunEmployeeAttendanceDto
{
    public long EmployeeId { get; set; }
    public Guid EmployeePublicId { get; set; }
    public string? EmployeeCode { get; set; }
    /// <summary>Ok | Missing</summary>
    public string Status { get; set; } = "Ok";
    public string? Exception { get; set; }
    public string SourceVersion { get; set; } = "";
    public GlobalPayrollAttendanceSnapshotDto? Snapshot { get; set; }
}
