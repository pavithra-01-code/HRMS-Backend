#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkCalendarAssignment", Schema = "att")]
[Index("WorkCalendarId", Name = "IX_att_WorkCalendarAssignment_WorkCalendarId")]
[Index("PublicId", Name = "UX_att_WorkCalendarAssignment_PublicId", IsUnique = true)]
public partial class WorkCalendarAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long WorkCalendarId { get; set; }

    [StringLength(30)]
    public string AssignmentType { get; set; } = null!;

    public long? BranchId { get; set; }

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public long? EmployeeId { get; set; }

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

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("BranchId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual Designation? Designation { get; set; }

    [ForeignKey("EmployeeId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual Employee? Employee { get; set; }

    [ForeignKey("WorkCalendarId")]
    [InverseProperty("WorkCalendarAssignments")]
    public virtual WorkCalendar WorkCalendar { get; set; } = null!;
}
