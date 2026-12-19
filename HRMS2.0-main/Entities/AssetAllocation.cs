#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetAllocation", Schema = "ast")]
[Index("CompanyId", "AssetId", "IsCurrent", Name = "IX_ast_AssetAllocation_AssetId_IsCurrent")]
[Index("CompanyId", "EmployeeId", "IsCurrent", Name = "IX_ast_AssetAllocation_EmployeeId_IsCurrent")]
[Index("PublicId", Name = "UX_ast_AssetAllocation_PublicId", IsUnique = true)]
public partial class AssetAllocation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    public long EmployeeId { get; set; }

    public long? AssetRequestItemId { get; set; }

    [Precision(3)]
    public DateTime AllocatedDate { get; set; }

    public DateOnly? ExpectedReturnDate { get; set; }

    [Precision(3)]
    public DateTime? ActualReturnDate { get; set; }

    [StringLength(30)]
    public string ConditionAtAllocation { get; set; } = null!;

    [StringLength(30)]
    public string? ConditionAtReturn { get; set; }

    [StringLength(30)]
    public string AllocationStatus { get; set; } = null!;

    public bool IsCurrent { get; set; }

    public long? AllocatedByUserId { get; set; }

    public bool EmployeeAcknowledged { get; set; }

    [Precision(3)]
    public DateTime? AcknowledgedDate { get; set; }

    [StringLength(60)]
    public string? AcknowledgementIp { get; set; }

    [StringLength(2000)]
    public string? AcknowledgementText { get; set; }

    [Precision(3)]
    public DateTime? ReturnRequestDate { get; set; }

    [StringLength(1000)]
    public string? ReturnRequestReason { get; set; }

    public long? ReturnApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReturnApprovedDate { get; set; }

    [StringLength(1000)]
    public string? ReturnRejectionReason { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? RecoveryCost { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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

    [ForeignKey("AllocatedByUserId")]
    [InverseProperty("AssetAllocationAllocatedByUsers")]
    public virtual User? AllocatedByUser { get; set; }

    [ForeignKey("AssetId")]
    [InverseProperty("AssetAllocations")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("AssetRequestItemId")]
    [InverseProperty("AssetAllocations")]
    public virtual AssetRequestItem? AssetRequestItem { get; set; }

    [InverseProperty("AssetAllocation")]
    public virtual ICollection<AssetReturn> AssetReturns { get; set; } = new List<AssetReturn>();

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetAllocations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("AssetAllocations")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReturnApprovedByUserId")]
    [InverseProperty("AssetAllocationReturnApprovedByUsers")]
    public virtual User? ReturnApprovedByUser { get; set; }
}
