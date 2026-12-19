#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalOnboarding;

[Table("OnboardingConfiguration", Schema = "gob")]
public sealed class GobOnboardingConfiguration
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }

    [MaxLength(60)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(600)]
    public string? Description { get; set; }

    [MaxLength(10)]
    public string CountryCode { get; set; } = "IN";

    [MaxLength(100)]
    public string CountryName { get; set; } = "India";

    [MaxLength(200)]
    public string? LegalEntityName { get; set; }

    [MaxLength(150)]
    public string? DepartmentScope { get; set; }

    [MaxLength(100)]
    public string? EmployeeTypeScope { get; set; }

    [MaxLength(150)]
    public string? JobRoleScope { get; set; }

    [MaxLength(150)]
    public string? WorkLocationScope { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = "Draft";

    public int CurrentVersionNumber { get; set; } = 1;
    public int? PublishedVersionNumber { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public long? PublishedBy { get; set; }
    public bool IsDefault { get; set; }
    public string? MetadataJson { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; } = true;

    [Timestamp]
    public byte[] VersionNo { get; set; } = [];

    public ICollection<GobConfigurationStage> Stages { get; set; } = new List<GobConfigurationStage>();
    public ICollection<GobConfigurationVersion> Versions { get; set; } = new List<GobConfigurationVersion>();
}

[Table("StageLibrary", Schema = "gob")]
public sealed class GobStageLibraryItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    [MaxLength(80)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Category { get; set; } = "Core";

    [MaxLength(80)]
    public string StageType { get; set; } = "Custom";

    [MaxLength(60)]
    public string IconKey { get; set; } = "layers";

    public bool DefaultMandatory { get; set; } = true;
    public bool DefaultCandidateVisible { get; set; } = true;

    [MaxLength(80)]
    public string DefaultOwner { get; set; } = "HR Admin";

    public bool DefaultConditional { get; set; }
    public bool AllowMultiple { get; set; }
    public int SortOrder { get; set; }
    public string? DefaultConfigJson { get; set; }

    public bool IsSystem { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; } = true;
}

[Table("ConfigurationStage", Schema = "gob")]
public sealed class GobConfigurationStage
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long ConfigurationId { get; set; }
    public long? StageLibraryItemId { get; set; }

    [MaxLength(80)]
    public string StageCode { get; set; } = string.Empty;

    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(80)]
    public string StageType { get; set; } = "Custom";

    [MaxLength(80)]
    public string Category { get; set; } = "Core";

    [MaxLength(60)]
    public string IconKey { get; set; } = "layers";

    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsMandatory { get; set; } = true;
    public bool IsConditional { get; set; }

    [MaxLength(300)]
    public string? ConditionSummary { get; set; }

    public bool CandidateVisible { get; set; } = true;

    [MaxLength(80)]
    public string StageOwner { get; set; } = "HR Admin";

    [MaxLength(2000)]
    public string? Instructions { get; set; }

    public string ConfigJson { get; set; } = "{}";
    public bool IsCustom { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public long? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(ConfigurationId))]
    public GobOnboardingConfiguration? Configuration { get; set; }

    [ForeignKey(nameof(StageLibraryItemId))]
    public GobStageLibraryItem? StageLibraryItem { get; set; }
}

[Table("ConfigurationVersion", Schema = "gob")]
public sealed class GobConfigurationVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long ConfigurationId { get; set; }
    public int VersionNumber { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = "Published";

    public string SnapshotJson { get; set; } = "{}";

    [MaxLength(500)]
    public string? ChangeSummary { get; set; }

    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public long? PublishedBy { get; set; }

    [MaxLength(160)]
    public string? PublishedByName { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(ConfigurationId))]
    public GobOnboardingConfiguration? Configuration { get; set; }
}

[Table("AuditLog", Schema = "gob")]
public sealed class GobAuditLog
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long CompanyId { get; set; }
    public long? ConfigurationId { get; set; }

    [MaxLength(80)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(160)]
    public string? ActorName { get; set; }

    public long? ActorUserId { get; set; }

    [MaxLength(600)]
    public string Summary { get; set; } = string.Empty;

    public string? DetailsJson { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
