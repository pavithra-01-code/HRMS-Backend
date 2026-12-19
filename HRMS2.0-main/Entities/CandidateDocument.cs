#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateDocument", Schema = "rec")]
[Index("CandidateId", Name = "IX_rec_CandidateDocument_CandidateId")]
[Index("PublicId", Name = "UX_rec_CandidateDocument_PublicId", IsUnique = true)]
public partial class CandidateDocument
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateId { get; set; }

    [StringLength(100)]
    public string DocumentType { get; set; } = null!;

    [StringLength(260)]
    public string? DocumentName { get; set; }

    public long? FileStorageId { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(1000)]
    public string? Notes { get; set; }

    public bool IsArchived { get; set; }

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

    [ForeignKey("CandidateId")]
    [InverseProperty("CandidateDocuments")]
    public virtual Candidate Candidate { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateDocuments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("CandidateDocuments")]
    public virtual FileStorage? FileStorage { get; set; }
}
