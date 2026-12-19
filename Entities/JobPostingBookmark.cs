#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("JobPostingBookmark", Schema = "rec")]
[Index("CompanyId", "EmployeeId", Name = "IX_rec_JobPostingBookmark_Employee")]
[Index("PublicId", Name = "UX_rec_JobPostingBookmark_PublicId", IsUnique = true)]
[Index("EmployeeId", "JobPostingId", Name = "UX_rec_JobPostingBookmark_Employee_Posting", IsUnique = true)]
public class JobPostingBookmark
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long JobPostingId { get; set; }

    [StringLength(30)]
    public string JobCode { get; set; } = "";

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = [];

    [ForeignKey(nameof(CompanyId))]
    public virtual Company? Company { get; set; }

    [ForeignKey(nameof(EmployeeId))]
    public virtual Employee? Employee { get; set; }

    [ForeignKey(nameof(JobPostingId))]
    public virtual JobPosting? JobPosting { get; set; }
}
