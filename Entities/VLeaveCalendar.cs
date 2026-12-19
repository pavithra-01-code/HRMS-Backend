#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Keyless]
public partial class VLeaveCalendar
{
    public DateOnly LeaveDate { get; set; }

    public long CompanyId { get; set; }

    public long LeaveRequestId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(201)]
    public string EmployeeName { get; set; } = null!;

    public long? DepartmentId { get; set; }

    public long LeaveTypeId { get; set; }

    [StringLength(100)]
    public string LeaveTypeName { get; set; } = null!;

    [StringLength(30)]
    public string DayType { get; set; } = null!;

    [Column(TypeName = "decimal(9, 4)")]
    public decimal Unit { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;
}
