#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateResumeIndex", Schema = "rec")]
[Index("FileStorageId", Name = "IX_rec_CandidateResumeIndex_FileStorageId")]
[Index("PublicId", Name = "UX_rec_CandidateResumeIndex_PublicId", IsUnique = true)]
public partial class CandidateResumeIndex
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateId { get; set; }

    public long FileStorageId { get; set; }

    public string? ParsedText { get; set; }

    [StringLength(2000)]
    public string? SkillsExtracted { get; set; }

    [Precision(3)]
    public DateTime? ParsedDate { get; set; }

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
    [InverseProperty("CandidateResumeIndices")]
    public virtual Candidate Candidate { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateResumeIndices")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("CandidateResumeIndices")]
    public virtual FileStorage FileStorage { get; set; } = null!;
}
