#nullable enable
namespace Hrms.Models.Onboarding;

public sealed record GobCountryOptionDto(
    string CountryCode,
    string CountryName,
    string RegionLabel,
    int ConfiguredPackCount,
    Guid? DefaultConfigurationId,
    string DefaultStatus,
    int ActiveStageCount,
    int TotalStageCount,
    int? PublishedVersionNumber);

public sealed record GobStageLibraryItemDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    string Category,
    string StageType,
    string IconKey,
    bool DefaultMandatory,
    bool DefaultCandidateVisible,
    string DefaultOwner,
    bool DefaultConditional,
    bool AllowMultiple,
    int SortOrder,
    string? DefaultConfigJson);

public sealed record GobStageDto(
    Guid Id,
    string StageCode,
    string Name,
    string Description,
    string StageType,
    string Category,
    string IconKey,
    int SortOrder,
    bool IsEnabled,
    bool IsMandatory,
    bool IsConditional,
    string? ConditionSummary,
    bool CandidateVisible,
    string StageOwner,
    string? Instructions,
    string ConfigJson,
    bool IsCustom,
    Guid? StageLibraryItemId);

public sealed record GobConfigurationSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string CountryName,
    long CompanyId,
    string CompanyName,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    string? JobRoleScope,
    string? WorkLocationScope,
    string Status,
    int CurrentVersionNumber,
    int? PublishedVersionNumber,
    DateTime? PublishedAtUtc,
    bool IsDefault,
    int ActiveStageCount,
    int TotalStageCount,
    int? AssignedCandidateCount,
    DateTime ModifiedOrCreatedUtc);

public sealed record GobConfigurationDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string CountryName,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    string? JobRoleScope,
    string? WorkLocationScope,
    string Status,
    int CurrentVersionNumber,
    int? PublishedVersionNumber,
    DateTime? PublishedAtUtc,
    bool IsDefault,
    string? MetadataJson,
    IReadOnlyList<GobStageDto> Stages,
    IReadOnlyList<GobVersionDto> Versions,
    IReadOnlyList<GobAuditLogDto> RecentAudit);

public sealed record GobVersionDto(
    Guid Id,
    int VersionNumber,
    string Status,
    string? ChangeSummary,
    DateTime PublishedAtUtc,
    string? PublishedByName,
    int StageCount = 0);

public sealed record GobAuditLogDto(
    Guid Id,
    string Action,
    string? ActorName,
    string Summary,
    DateTime CreatedDate);

public sealed record CreateGobConfigurationDto(
    string Name,
    string? Code,
    string? Description,
    string CountryCode,
    string? CountryName,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    string? JobRoleScope,
    string? WorkLocationScope,
    bool SeedStarterStages = true,
    Guid? CloneFromConfigurationId = null);

public sealed record UpdateGobConfigurationDto(
    string Name,
    string? Description,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    string? JobRoleScope,
    string? WorkLocationScope,
    string? MetadataJson);

public sealed record CloneGobConfigurationDto(
    string? Name,
    string? Code,
    string? CountryCode,
    string? CountryName,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope);

public sealed record CreateGobStageDto(
    Guid? StageLibraryItemId,
    string? StageCode,
    string Name,
    string? Description,
    string StageType,
    string? Category,
    string? IconKey,
    bool IsEnabled = true,
    bool IsMandatory = true,
    bool IsConditional = false,
    string? ConditionSummary = null,
    bool CandidateVisible = true,
    string? StageOwner = null,
    string? Instructions = null,
    string? ConfigJson = null,
    bool IsCustom = false,
    int? InsertAtOrder = null);

public sealed record UpdateGobStageDto(
    string? Name,
    string? Description,
    string? StageType,
    string? Category,
    string? IconKey,
    bool? IsEnabled,
    bool? IsMandatory,
    bool? IsConditional,
    string? ConditionSummary,
    bool? CandidateVisible,
    string? StageOwner,
    string? Instructions,
    string? ConfigJson);

public sealed record ReorderGobStagesDto(IReadOnlyList<Guid> OrderedStageIds);

public sealed record GobValidationIssueDto(
    string Code,
    string Severity,
    string Message,
    Guid? StageId = null,
    string? StageName = null);

public sealed record GobValidationResultDto(
    bool IsValid,
    int ActiveStageCount,
    int DisabledStageCount,
    IReadOnlyList<GobValidationIssueDto> Errors,
    IReadOnlyList<GobValidationIssueDto> Warnings);

public sealed record PublishGobConfigurationDto(string? ChangeSummary);

public sealed record GobPublishResultDto(
    GobConfigurationDetailDto Configuration,
    GobVersionDto PublishedVersion,
    GobValidationResultDto Validation);

public sealed record GobFlowPreviewActivityDto(
    string ActivityCode,
    string ActivityType,
    string DisplayName,
    bool Mandatory,
    bool IsCore,
    int SortOrder,
    IReadOnlyList<string>? DependsOnActivityCodes = null);

public sealed record GobFlowPreviewStageDetailDto(
    Guid StageId,
    int FormSectionCount,
    int FormFieldCount,
    int DocumentRequirementCount,
    IReadOnlyList<GobFlowPreviewActivityDto> Activities);

public sealed record GobFlowPreviewDto(
    Guid ConfigurationId,
    string Code,
    string Name,
    string CountryCode,
    string CountryName,
    string Status,
    int CurrentVersionNumber,
    int? PublishedVersionNumber,
    int ActiveStageCount,
    int DisabledStageCount,
    IReadOnlyList<GobStageDto> ActiveStages,
    IReadOnlyList<GobStageDto> DisabledStages,
    IReadOnlyList<GobFlowPreviewStageDetailDto>? StageDetails = null);

public sealed record GobPackListFilterDto(
    string? Category = null,
    string? CountryCode = null,
    long? CompanyId = null,
    string? LegalEntity = null,
    string? EmployeeType = null,
    string? Status = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null);

public sealed record GobFilterOptionDto(string Value, string Label);

public sealed record GobPackFacetsDto(
    int AllCount,
    int IndiaCount,
    int UaeCount,
    int OtherCount,
    IReadOnlyList<GobFilterOptionDto> Countries,
    IReadOnlyList<GobFilterOptionDto> Companies,
    IReadOnlyList<string> LegalEntities,
    IReadOnlyList<string> EmployeeTypes,
    IReadOnlyList<string> Statuses);

public sealed record GobStarterTemplateStageDto(
    string StageCode,
    string Name,
    string Description,
    string StageType,
    string Category,
    string IconKey,
    bool IsMandatory,
    bool IsConditional,
    string? ConditionSummary,
    string StageOwner);

public sealed record GobStarterTemplateDto(
    string TemplateCode,
    string Name,
    string Description,
    string CountryCode,
    string CountryName,
    string CategoryLabel,
    int StageCount,
    IReadOnlyList<GobStarterTemplateStageDto> Stages);

public sealed record UseGobTemplateDto(
    string Name,
    string? Code,
    string? CountryCode,
    string? CountryName,
    string? Description,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope);

public sealed record ImportGobStageDto(
    string? StageCode,
    string Name,
    string? Description,
    string? StageType,
    string? Category,
    string? IconKey,
    bool IsEnabled = true,
    bool IsMandatory = true,
    bool IsConditional = false,
    string? ConditionSummary = null,
    bool CandidateVisible = true,
    string? StageOwner = null,
    string? Instructions = null,
    string? ConfigJson = null);

public sealed record ImportGobTemplateDto(
    string? SourceTemplateCode,
    string Name,
    string? Code,
    string CountryCode,
    string? CountryName,
    string? Description,
    string? LegalEntityName,
    string? DepartmentScope,
    string? EmployeeTypeScope,
    IReadOnlyList<ImportGobStageDto>? Stages = null);

public sealed record GobLegacySyncResultDto(
    GobConfigurationDetailDto Configuration,
    int StagesAdded,
    int StagesUpdated,
    int SectionsAdded,
    int FieldsAdded,
    int DocumentsAdded,
    string Summary);
