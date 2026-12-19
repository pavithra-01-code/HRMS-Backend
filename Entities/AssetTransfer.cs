#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetTransfer", Schema = "ast")]
[Index("AssetId", Name = "IX_ast_AssetTransfer_AssetId")]
[Index("ToEmployeeId", Name = "IX_ast_AssetTransfer_ToEmployeeId")]
[Index("PublicId", Name = "UX_ast_AssetTransfer_PublicId", IsUnique = true)]
public partial class AssetTransfer
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    public long? FromEmployeeId { get; set; }

    public long ToEmployeeId { get; set; }

    public DateOnly TransferDate { get; set; }

    [StringLength(1000)]
    public string Reason { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovedByUserId { get; set; }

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

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("AssetTransfers")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("AssetId")]
    [InverseProperty("AssetTransfers")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetTransfers")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FromEmployeeId")]
    [InverseProperty("AssetTransferFromEmployees")]
    public virtual Employee? FromEmployee { get; set; }

    [ForeignKey("ToEmployeeId")]
    [InverseProperty("AssetTransferToEmployees")]
    public virtual Employee ToEmployee { get; set; } = null!;
}
