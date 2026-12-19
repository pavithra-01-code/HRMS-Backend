#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>
/// Optional employee note explaining an attendance gap after a check-out (unscheduled / other break).
/// Does not alter punch timestamps, payable hours, or scheduled-break excess.
/// </summary>
[Table("AttendanceEventNote", Schema = "att")]
[Index(nameof(PublicId), Name = "UX_att_AttendanceEventNote_PublicId", IsUnique = true)]
[Index(nameof(CompanyId), nameof(EmployeeId), nameof(AttendanceDate), Name = "IX_att_AttendanceEventNote_Employee_Date")]
public class AttendanceEventNote
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    /// <summary>AttendanceLog.PublicId for the session whose check-out starts the gap.</summary>
    public Guid EventId { get; set; }

    public long? AttendanceLogId { get; set; }

    [StringLength(80)]
    public string Label { get; set; } = "Note";

    [StringLength(500)]
    public string NoteText { get; set; } = "";

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(AttendanceLogId))]
    public virtual AttendanceLog? AttendanceLog { get; set; }

    [ForeignKey(nameof(CompanyId))]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey(nameof(EmployeeId))]
    public virtual Employee Employee { get; set; } = null!;
}
