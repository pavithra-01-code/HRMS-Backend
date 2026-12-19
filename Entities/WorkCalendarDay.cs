#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkCalendarDay", Schema = "att")]
[Index("PublicId", Name = "UX_att_WorkCalendarDay_PublicId", IsUnique = true)]
public partial class WorkCalendarDay
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long WorkCalendarId { get; set; }

    public byte Weekday { get; set; }

    [StringLength(30)]
    public string DayType { get; set; } = null!;

    [Precision(0)]
    public TimeOnly? StartTime { get; set; }

    [Precision(0)]
    public TimeOnly? EndTime { get; set; }

    public long? ShiftId { get; set; }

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

    [ForeignKey("CompanyId")]
    [InverseProperty("WorkCalendarDays")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ShiftId")]
    [InverseProperty("WorkCalendarDays")]
    public virtual Shift? Shift { get; set; }

    [ForeignKey("WorkCalendarId")]
    [InverseProperty("WorkCalendarDays")]
    public virtual WorkCalendar WorkCalendar { get; set; } = null!;
}
