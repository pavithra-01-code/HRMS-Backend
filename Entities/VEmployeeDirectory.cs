#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Keyless]
public partial class VEmployeeDirectory
{
    public long EmployeeId { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(100)]
    public string FirstName { get; set; } = null!;

    [StringLength(100)]
    public string LastName { get; set; } = null!;

    [StringLength(201)]
    public string FullName { get; set; } = null!;

    [StringLength(256)]
    public string? WorkEmail { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    public DateOnly JoinDate { get; set; }

    [StringLength(30)]
    public string EmploymentType { get; set; } = null!;

    [StringLength(30)]
    public string EmploymentStatus { get; set; } = null!;

    public long? DepartmentId { get; set; }

    [StringLength(200)]
    public string? DepartmentName { get; set; }

    public long? DesignationId { get; set; }

    [StringLength(200)]
    public string? DesignationName { get; set; }

    public long? BranchId { get; set; }

    [StringLength(200)]
    public string? BranchName { get; set; }

    public long? ReportingManagerId { get; set; }

    [StringLength(201)]
    public string ReportingManagerName { get; set; } = null!;
}
