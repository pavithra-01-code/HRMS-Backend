#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OffboardingDocument", Schema = "ofb")]
[Index("FileStorageId", Name = "IX_ofb_OffboardingDocument_FileStorageId")]
[Index("CompanyId", "OffboardingId", "DocumentType", Name = "IX_ofb_OffboardingDocument_OffboardingId_DocumentType")]
[Index("PublicId", Name = "UX_ofb_OffboardingDocument_PublicId", IsUnique = true)]
public partial class OffboardingDocument
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(60)]
    public string DocumentType { get; set; } = null!;

    public long FileStorageId { get; set; }

    /// <summary>Logical letter version (1..n). Distinct from <see cref="VersionNo"/> rowversion concurrency token.</summary>
    public int DocumentVersion { get; set; }

    [StringLength(40)]
    public string DocumentStatus { get; set; } = null!;

    [StringLength(40)]
    public string EmailStatus { get; set; } = null!;

    [StringLength(256)]
    public string? SentTo { get; set; }

    [Precision(3)]
    public DateTime? SentDate { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? UploadedByUserId { get; set; }

    [Precision(3)]
    public DateTime? UploadedDate { get; set; }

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

    [ForeignKey("CompanyId")]
    [InverseProperty("OffboardingDocuments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("OffboardingDocuments")]
    public virtual FileStorage FileStorage { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingDocuments")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [InverseProperty("OffboardingDocument")]
    public virtual ICollection<OffboardingDocumentEmailLog> OffboardingDocumentEmailLogs { get; set; } = new List<OffboardingDocumentEmailLog>();

    [ForeignKey("UploadedByUserId")]
    [InverseProperty("OffboardingDocuments")]
    public virtual User? UploadedByUser { get; set; }
}
