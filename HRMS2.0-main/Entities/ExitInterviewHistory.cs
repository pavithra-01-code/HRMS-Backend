#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExitInterviewHistory", Schema = "ofb")]
[Index("CompanyId", "ExitInterviewId", "CreatedDate", Name = "IX_ofb_ExitInterviewHistory_ExitInterviewId_CreatedDate")]
public partial class ExitInterviewHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long ExitInterviewId { get; set; }

    [StringLength(80)]
    public string Action { get; set; } = null!;

    [StringLength(40)]
    public string? FromStatus { get; set; }

    [StringLength(40)]
    public string? ToStatus { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public string? DetailsJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ExitInterviewHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ExitInterviewId")]
    [InverseProperty("ExitInterviewHistories")]
    public virtual ExitInterview ExitInterview { get; set; } = null!;
}
