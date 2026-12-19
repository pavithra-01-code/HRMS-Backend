#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetHandover", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_AssetHandover_PublicId", IsUnique = true)]
public partial class AssetHandover
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    public DateOnly? HandoverDate { get; set; }

    [StringLength(200)]
    public string? HandoverLocation { get; set; }

    public long? ReceivedByUserId { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? SubmittedDate { get; set; }

    public long? SubmittedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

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

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("AssetHandovers")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("ReceivedByUserId")]
    public virtual User? ReceivedByUser { get; set; }

    [ForeignKey("SubmittedByUserId")]
    public virtual User? SubmittedByUser { get; set; }

    [ForeignKey("ApprovedByUserId")]
    public virtual User? ApprovedByUser { get; set; }

    [InverseProperty("AssetHandover")]
    public virtual ICollection<AssetHandoverItem> Items { get; set; } = new List<AssetHandoverItem>();
}
