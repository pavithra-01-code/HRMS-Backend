#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkCalendar", Schema = "att")]
[Index("PublicId", Name = "UX_att_WorkCalendar_PublicId", IsUnique = true)]
public partial class WorkCalendar
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public long? BranchId { get; set; }

    [StringLength(200)]
    public string? Location { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly EffectiveTo { get; set; }

    public long? ShiftId { get; set; }

    [StringLength(64)]
    public string TimeZoneId { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("BranchId")]
    [InverseProperty("WorkCalendars")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("WorkCalendars")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("WorkCalendar")]
    public virtual ICollection<EmployeeWorkCalendar> EmployeeWorkCalendars { get; set; } = new List<EmployeeWorkCalendar>();

    [ForeignKey("ShiftId")]
    [InverseProperty("WorkCalendars")]
    public virtual Shift? Shift { get; set; }

    [InverseProperty("WorkCalendar")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();

    [InverseProperty("WorkCalendar")]
    public virtual ICollection<WorkCalendarDay> WorkCalendarDays { get; set; } = new List<WorkCalendarDay>();

    [InverseProperty("WorkCalendar")]
    public virtual ICollection<WorkCalendarWeek> WorkCalendarWeeks { get; set; } = new List<WorkCalendarWeek>();
}
