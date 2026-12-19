#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

public partial class JobPosting
{
    [StringLength(20)]
    public string PostingType { get; set; } = "External";

    [StringLength(200)]
    public string? AudienceLabel { get; set; }

    public string? InternalConfigJson { get; set; }

    public bool AllowInternalApplications { get; set; } = true;

    public bool AllowEmployeeReferrals { get; set; } = true;

    public bool NotifyInApp { get; set; } = true;

    public bool NotifyEmail { get; set; }

    [StringLength(200)]
    public string? NotificationTitle { get; set; }

    public string? NotificationMessage { get; set; }

    [InverseProperty(nameof(JobPostingChannel.JobPosting))]
    public virtual ICollection<JobPostingChannel> Channels { get; set; } = new List<JobPostingChannel>();
}

[Table("JobPostingChannel", Schema = "rec")]
public class JobPostingChannel
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long JobPostingId { get; set; }
    [StringLength(40)] public string PlatformType { get; set; } = "";
    [StringLength(120)] public string PlatformName { get; set; } = "";
    [StringLength(500)] public string? WebsiteUrl { get; set; }
    [StringLength(500)] public string? JobPostingUrl { get; set; }
    [StringLength(40)] public string PostingStatus { get; set; } = "Not Started";
    public DateOnly? PublishedDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(500)] public string? Remarks { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public long? DeletedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] VersionNo { get; set; } = [];

    [ForeignKey(nameof(JobPostingId))]
    [InverseProperty(nameof(JobPosting.Channels))]
    public virtual JobPosting? JobPosting { get; set; }
}
