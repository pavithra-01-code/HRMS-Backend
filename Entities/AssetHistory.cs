#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetHistory", Schema = "ast")]
[Index("CompanyId", "AssetId", "ActionDate", Name = "IX_ast_AssetHistory_AssetId_ActionDate")]
public partial class AssetHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    [Precision(3)]
    public DateTime ActionDate { get; set; }

    [StringLength(100)]
    public string Action { get; set; } = null!;

    [StringLength(30)]
    public string? PreviousStatus { get; set; }

    [StringLength(30)]
    public string? NewStatus { get; set; }

    public long? PreviousEmployeeId { get; set; }

    public long? NewEmployeeId { get; set; }

    public long? ProcessedByUserId { get; set; }

    [StringLength(30)]
    public string? Condition { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("AssetId")]
    [InverseProperty("AssetHistories")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("NewEmployeeId")]
    [InverseProperty("AssetHistoryNewEmployees")]
    public virtual Employee? NewEmployee { get; set; }

    [ForeignKey("PreviousEmployeeId")]
    [InverseProperty("AssetHistoryPreviousEmployees")]
    public virtual Employee? PreviousEmployee { get; set; }

    [ForeignKey("ProcessedByUserId")]
    [InverseProperty("AssetHistories")]
    public virtual User? ProcessedByUser { get; set; }
}
