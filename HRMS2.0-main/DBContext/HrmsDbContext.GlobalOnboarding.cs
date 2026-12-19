#nullable enable
using Hrms.Entities.GlobalOnboarding;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

/// <summary>
/// Isolated Global Onboarding (`gob` schema) DbSets.
/// Completely decoupled from existing `emp`/`onb` candidate onboarding tables.
/// </summary>
public partial class HrmsDbContext
{
    public virtual DbSet<GobOnboardingConfiguration> GobOnboardingConfigurations { get; set; }
    public virtual DbSet<GobStageLibraryItem> GobStageLibraryItems { get; set; }
    public virtual DbSet<GobConfigurationStage> GobConfigurationStages { get; set; }
    public virtual DbSet<GobConfigurationVersion> GobConfigurationVersions { get; set; }
    public virtual DbSet<GobAuditLog> GobAuditLogs { get; set; }
    public virtual DbSet<GobCandidateAssignment> GobCandidateAssignments { get; set; }
    public virtual DbSet<GobCandidateAssignmentStage> GobCandidateAssignmentStages { get; set; }
    public virtual DbSet<GobCandidateStageSubmission> GobCandidateStageSubmissions { get; set; }
    public virtual DbSet<GobCandidateDocumentSubmission> GobCandidateDocumentSubmissions { get; set; }
    public virtual DbSet<GobCandidateQuizAttempt> GobCandidateQuizAttempts { get; set; }
}
