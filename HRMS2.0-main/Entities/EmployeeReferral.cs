#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeReferral", Schema = "emp")]
[Index("ReferrerEmployeeId", Name = "IX_emp_EmployeeReferral_ReferrerEmployeeId")]
[Index("PublicId", Name = "UX_emp_EmployeeReferral_PublicId", IsUnique = true)]
public partial class EmployeeReferral
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ReferrerEmployeeId { get; set; }

    [StringLength(200)]
    public string CandidateName { get; set; } = null!;

    [StringLength(256)]
    public string CandidateEmail { get; set; } = null!;

    [StringLength(30)]
    public string? CandidatePhone { get; set; }

    public long? JobPostingId { get; set; }

    public long? CandidateId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public DateOnly ReferralDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? RewardAmount { get; set; }

    [StringLength(30)]
    public string RewardStatus { get; set; } = null!;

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

    [ForeignKey("CandidateId")]
    [InverseProperty("EmployeeReferrals")]
    public virtual Candidate? Candidate { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("EmployeeReferrals")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("JobPostingId")]
    [InverseProperty("EmployeeReferrals")]
    public virtual JobPosting? JobPosting { get; set; }

    [ForeignKey("ReferrerEmployeeId")]
    [InverseProperty("EmployeeReferrals")]
    public virtual Employee ReferrerEmployee { get; set; } = null!;
}
