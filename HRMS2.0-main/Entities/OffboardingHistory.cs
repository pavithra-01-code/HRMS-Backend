#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OffboardingHistory", Schema = "ofb")]
[Index("CompanyId", "OffboardingId", "CreatedDate", Name = "IX_ofb_OffboardingHistory_OffboardingId_CreatedDate")]
public partial class OffboardingHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(80)]
    public string Action { get; set; } = null!;

    [StringLength(40)]
    public string? FromStatus { get; set; }

    [StringLength(40)]
    public string? ToStatus { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OffboardingHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingHistories")]
    public virtual Offboarding Offboarding { get; set; } = null!;
}
