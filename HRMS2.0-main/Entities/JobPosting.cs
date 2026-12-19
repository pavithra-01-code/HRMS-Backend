#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("JobPosting", Schema = "rec")]
[Index("CompanyId", "Status", Name = "IX_rec_JobPosting_Status")]
[Index("PublicId", Name = "UX_rec_JobPosting_PublicId", IsUnique = true)]
public partial class JobPosting
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string JobCode { get; set; } = null!;

    [StringLength(200)]
    public string Title { get; set; } = null!;

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public long? BranchId { get; set; }

    [StringLength(30)]
    public string EmploymentType { get; set; } = null!;

    public int Openings { get; set; }

    [Column(TypeName = "decimal(4, 1)")]
    public decimal? MinExperienceYears { get; set; }

    [Column(TypeName = "decimal(4, 1)")]
    public decimal? MaxExperienceYears { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? SalaryMin { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? SalaryMax { get; set; }

    public string? Description { get; set; }

    public string? Requirements { get; set; }

    public DateOnly? PostedDate { get; set; }

    public DateOnly? ClosingDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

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

    [ForeignKey("BranchId")]
    [InverseProperty("JobPostings")]
    public virtual Branch? Branch { get; set; }

    [InverseProperty("JobPosting")]
    public virtual ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();

    [ForeignKey("CompanyId")]
    [InverseProperty("JobPostings")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("JobPostings")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("JobPostings")]
    public virtual Designation? Designation { get; set; }

    [InverseProperty("JobPosting")]
    public virtual ICollection<EmployeeReferral> EmployeeReferrals { get; set; } = new List<EmployeeReferral>();
}
