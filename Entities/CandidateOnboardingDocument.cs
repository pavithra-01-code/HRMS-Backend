#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("CandidateOnboardingDocument", Schema = "onb")]
[Index("CandidateOnboardingInvitationId", Name = "IX_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId")]
[Index("FileStorageId", Name = "IX_onb_CandidateOnboardingDocument_FileStorageId")]
[Index("PublicId", Name = "UX_onb_CandidateOnboardingDocument_PublicId", IsUnique = true)]
public partial class CandidateOnboardingDocument
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CandidateOnboardingInvitationId { get; set; }

    [StringLength(100)]
    public string DocumentType { get; set; } = null!;

    public long FileStorageId { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public long? VerifiedByUserId { get; set; }

    [Precision(3)]
    public DateTime? VerifiedAt { get; set; }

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

    [ForeignKey("CandidateOnboardingInvitationId")]
    [InverseProperty("CandidateOnboardingDocuments")]
    public virtual CandidateOnboardingInvitation CandidateOnboardingInvitation { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("CandidateOnboardingDocuments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("CandidateOnboardingDocuments")]
    public virtual FileStorage FileStorage { get; set; } = null!;

    [ForeignKey("VerifiedByUserId")]
    [InverseProperty("CandidateOnboardingDocuments")]
    public virtual User? VerifiedByUser { get; set; }
}
