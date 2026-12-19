using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<AtsConfigItem> AtsConfigItems { get; set; } = null!;
    public virtual DbSet<JobRequisition> JobRequisitions { get; set; } = null!;
    public virtual DbSet<JobApplication> JobApplications { get; set; } = null!;
    public virtual DbSet<ApplicationStageHistory> ApplicationStageHistories { get; set; } = null!;
    public virtual DbSet<AtsAudit> AtsAudits { get; set; } = null!;
    public virtual DbSet<OfferLetterTemplate> OfferLetterTemplates { get; set; } = null!;
    public virtual DbSet<JobPostingChannel> JobPostingChannels { get; set; } = null!;
    public virtual DbSet<JobPostingBookmark> JobPostingBookmarks { get; set; } = null!;
}
