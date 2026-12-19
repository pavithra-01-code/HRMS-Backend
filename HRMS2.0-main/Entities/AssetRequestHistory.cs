#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetRequestHistory", Schema = "ast")]
[Index("CompanyId", "AssetRequestId", "CreatedDate", Name = "IX_ast_AssetRequestHistory_AssetRequestId_CreatedDate")]
public partial class AssetRequestHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long AssetRequestId { get; set; }

    [StringLength(100)]
    public string Action { get; set; } = null!;

    [StringLength(30)]
    public string? PreviousStatus { get; set; }

    [StringLength(30)]
    public string? NewStatus { get; set; }

    public long? ProcessedByUserId { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("AssetRequestId")]
    [InverseProperty("AssetRequestHistories")]
    public virtual AssetRequest AssetRequest { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetRequestHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ProcessedByUserId")]
    [InverseProperty("AssetRequestHistories")]
    public virtual User? ProcessedByUser { get; set; }
}
