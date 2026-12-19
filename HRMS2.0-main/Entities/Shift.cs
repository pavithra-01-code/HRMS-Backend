#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Shift", Schema = "att")]
[Index("PublicId", Name = "UX_att_Shift_PublicId", IsUnique = true)]
public partial class Shift
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [Precision(0)]
    public TimeOnly StartTime { get; set; }

    [Precision(0)]
    public TimeOnly EndTime { get; set; }

    public int GraceMinutes { get; set; }

    public int BreakMinutes { get; set; }

    public bool IsNightShift { get; set; }

    [StringLength(50)]
    public string? WeekOffDays { get; set; }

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

    [InverseProperty("Shift")]
    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    [InverseProperty("Shift")]
    public virtual ICollection<BiometricDevice> BiometricDevices { get; set; } = new List<BiometricDevice>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Shifts")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Shift")]
    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    [InverseProperty("Shift")]
    public virtual ICollection<Holiday> Holidays { get; set; } = new List<Holiday>();

    [InverseProperty("Shift")]
    public virtual ICollection<Roster> Rosters { get; set; } = new List<Roster>();

    [InverseProperty("Shift")]
    public virtual ICollection<WorkCalendarDay> WorkCalendarDays { get; set; } = new List<WorkCalendarDay>();

    [InverseProperty("Shift")]
    public virtual ICollection<WorkCalendarWeek> WorkCalendarWeeks { get; set; } = new List<WorkCalendarWeek>();

    [InverseProperty("Shift")]
    public virtual ICollection<WorkCalendar> WorkCalendars { get; set; } = new List<WorkCalendar>();
}
