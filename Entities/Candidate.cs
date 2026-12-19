#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Candidate", Schema = "rec")]
[Index("CompanyId", "Email", Name = "IX_rec_Candidate_Email")]
[Index("CompanyId", "Status", Name = "IX_rec_Candidate_Status")]
[Index("PublicId", Name = "UX_rec_Candidate_PublicId", IsUnique = true)]
public partial class Candidate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? JobPostingId { get; set; }

    [StringLength(100)]
    public string FirstName { get; set; } = null!;

    [StringLength(100)]
    public string LastName { get; set; } = null!;

    [StringLength(256)]
    public string Email { get; set; } = null!;

    [StringLength(30)]
    public string? Phone { get; set; }

    public long? ResumeFileId { get; set; }

    public long? MergedIntoCandidateId { get; set; }

    [Column(TypeName = "decimal(4, 1)")]
    public decimal? ExperienceYears { get; set; }

    [StringLength(200)]
    public string? CurrentEmployer { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? ExpectedSalary { get; set; }

    [StringLength(60)]
    public string? Source { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(2000)]
    public string? Notes { get; set; }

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

    [InverseProperty("Candidate")]
    public virtual ICollection<CandidateDocument> CandidateDocuments { get; set; } = new List<CandidateDocument>();

    [InverseProperty("Candidate")]
    public virtual ICollection<CandidateOnboardingInvitation> CandidateOnboardingInvitations { get; set; } = new List<CandidateOnboardingInvitation>();

    [InverseProperty("Candidate")]
    public virtual ICollection<CandidateResumeIndex> CandidateResumeIndices { get; set; } = new List<CandidateResumeIndex>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Candidates")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Candidate")]
    public virtual ICollection<EmployeeReferral> EmployeeReferrals { get; set; } = new List<EmployeeReferral>();

    [InverseProperty("Candidate")]
    public virtual ICollection<Interview> Interviews { get; set; } = new List<Interview>();

    [ForeignKey("JobPostingId")]
    [InverseProperty("Candidates")]
    public virtual JobPosting? JobPosting { get; set; }

    [InverseProperty("Candidate")]
    public virtual ICollection<OfferLetter> OfferLetters { get; set; } = new List<OfferLetter>();

    [ForeignKey("ResumeFileId")]
    [InverseProperty("Candidates")]
    public virtual FileStorage? ResumeFile { get; set; }
}
