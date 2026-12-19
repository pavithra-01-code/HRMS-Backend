#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("InductionChecklistHistory", Schema = "onb")]
[Index("CompanyId", "InductionChecklistId", "ActionDate", Name = "IX_onb_InductionChecklistHistory_InductionChecklistId_ActionDate")]
public partial class InductionChecklistHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long InductionChecklistId { get; set; }

    public long? InductionChecklistItemId { get; set; }

    [StringLength(60)]
    public string Action { get; set; } = null!;

    [StringLength(30)]
    public string? PreviousStatus { get; set; }

    [StringLength(30)]
    public string? NewStatus { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public long? ActionByUserId { get; set; }

    [StringLength(20)]
    public string ActorType { get; set; } = null!;

    [Precision(3)]
    public DateTime ActionDate { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("ActionByUserId")]
    [InverseProperty("InductionChecklistHistories")]
    public virtual User? ActionByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("InductionChecklistHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("InductionChecklistId")]
    [InverseProperty("InductionChecklistHistories")]
    public virtual InductionChecklist InductionChecklist { get; set; } = null!;

    [ForeignKey("InductionChecklistItemId")]
    [InverseProperty("InductionChecklistHistories")]
    public virtual InductionChecklistItem? InductionChecklistItem { get; set; }
}
