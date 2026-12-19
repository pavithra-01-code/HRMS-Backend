#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitFeedbackFormHistory", Schema = "ofb")]
public partial class ExitFeedbackFormHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long FormId { get; set; }

    public long? VersionId { get; set; }

    [StringLength(80)]
    public string Action { get; set; } = null!;

    [StringLength(30)]
    public string? FromStatus { get; set; }

    [StringLength(30)]
    public string? ToStatus { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FormId")]
    [InverseProperty("Histories")]
    public virtual ExitFeedbackForm Form { get; set; } = null!;
}
