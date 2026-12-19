#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Keyless]
public partial class VLeaveBalanceSummary
{
    public long LeaveBalanceId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(201)]
    public string EmployeeName { get; set; } = null!;

    public long LeaveTypeId { get; set; }

    [StringLength(30)]
    public string LeaveTypeCode { get; set; } = null!;

    [StringLength(100)]
    public string LeaveTypeName { get; set; } = null!;

    public short BalanceYear { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal EntitledDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal CarriedForwardDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal UsedDays { get; set; }

    [Column(TypeName = "decimal(12, 2)")]
    public decimal? RemainingDays { get; set; }
}
