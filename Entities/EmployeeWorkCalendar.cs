#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeWorkCalendar", Schema = "att")]
[Index("CompanyId", "EmployeeId", "EffectiveFrom", Name = "IX_att_EmployeeWorkCalendar_EmployeeId_EffectiveFrom")]
[Index("WorkCalendarId", Name = "IX_att_EmployeeWorkCalendar_WorkCalendarId")]
[Index("PublicId", Name = "UX_att_EmployeeWorkCalendar_PublicId", IsUnique = true)]
public partial class EmployeeWorkCalendar
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long WorkCalendarId { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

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
    [InverseProperty("EmployeeWorkCalendars")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeWorkCalendars")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("WorkCalendarId")]
    [InverseProperty("EmployeeWorkCalendars")]
    public virtual WorkCalendar WorkCalendar { get; set; } = null!;
}
