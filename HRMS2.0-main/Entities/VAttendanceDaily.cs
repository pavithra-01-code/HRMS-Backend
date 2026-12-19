#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Keyless]
public partial class VAttendanceDaily
{
    public long AttendanceId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(201)]
    public string EmployeeName { get; set; } = null!;

    public long? DepartmentId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public long? ShiftId { get; set; }

    [StringLength(100)]
    public string? ShiftName { get; set; }

    [Precision(3)]
    public DateTime? FirstCheckIn { get; set; }

    [Precision(3)]
    public DateTime? LastCheckOut { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? WorkHours { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? OvertimeHours { get; set; }

    public int LateMinutes { get; set; }

    [StringLength(30)]
    public string Source { get; set; } = null!;
}
