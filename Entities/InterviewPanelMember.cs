#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>
/// One panelist assigned to conduct a recruitment interview (rec.InterviewPanelMember).
/// Links the interview to a real employee (and their login user, when one exists).
/// </summary>
[Table("InterviewPanelMember", Schema = "rec")]
public partial class InterviewPanelMember
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long InterviewId { get; set; }

    public long EmployeeId { get; set; }

    public long? UserId { get; set; }

    [StringLength(120)]
    public string Name { get; set; } = null!;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("InterviewId")]
    [InverseProperty("PanelMembers")]
    public virtual Interview Interview { get; set; } = null!;
}
