#nullable enable
namespace Hrms.Models.Onboarding;

public sealed record GobStageBasicSettingsDto(
    bool AllowMultipleUploads = true,
    bool RequireHrReview = true,
    bool CandidateEditable = true,
    bool HrEditable = true,
    string? OwnerRole = null,
    string? OwnerUser = null,
    string Priority = "Normal",
    int? DueDays = null,
    bool AllowExceptions = false,
    string? ExceptionApprover = null,
    string MandatoryMode = "Mandatory"); // Mandatory | Optional | Conditional

public sealed record GobDocumentRequirementDto(
    string Id,
    string Code,
    string Name,
    string? Description = null,
    string Category = "Identity",
    bool Enabled = true,
    bool Mandatory = true,
    string Condition = "Always",
    bool CandidateUpload = true,
    bool HrUpload = true,
    bool AllowMultipleFiles = false,
    bool FrontBackUpload = false,
    bool CollectDocumentNumber = false,
    bool CollectIssueDate = false,
    bool CollectExpiryDate = false,
    bool ValidateExpiry = false,
    bool VerificationRequired = true,
    string? Reviewer = "HR Admin",
    bool ApprovalRequired = false,
    IReadOnlyList<string>? AllowedFormats = null,
    int MaxSizeMb = 5,
    int MinFiles = 1,
    int MaxFiles = 3,
    string? Instructions = null,
    int SortOrder = 1,
    int? MinExpiryMonths = null,
    string? ConditionalFieldCode = null);

public sealed record GobFormSectionConfigDto(
    string Id,
    string Key,
    string Title,
    string? Description = null,
    bool Repeatable = false,
    int MinItems = 0,
    int MaxItems = 10,
    bool Enabled = true,
    string? ConditionSummary = null,
    int SortOrder = 1,
    string? UniqueFieldCode = null,
    IReadOnlyList<string>? UniqueValues = null);

public sealed record GobFormFieldDto(
    string Id,
    string Code,
    string Label,
    string FieldType = "Text",
    string Section = "General",
    bool Required = false,
    bool Enabled = true,
    bool CandidateEditable = true,
    bool HrEditable = true,
    bool ReadOnly = false,
    string? Placeholder = null,
    string? HelpText = null,
    string? DefaultValue = null,
    IReadOnlyList<string>? Options = null,
    double? Min = null,
    double? Max = null,
    int? MinLength = null,
    int? MaxLength = null,
    string? RegexPattern = null,
    string? ConditionSummary = null,
    int SortOrder = 1,
    bool Sensitive = false,
    /// <summary>Optional stage code to autofill from (e.g. CANDIDATE_REGISTRATION).</summary>
    string? AutofillFromStageCode = null,
    /// <summary>Optional source field/section code; defaults to <see cref="Code"/> when null.</summary>
    string? AutofillFromFieldCode = null);

public sealed record GobValidationRuleDto(
    string Id,
    string Name,
    string TargetType = "Stage", // Stage | Field | Document
    string? TargetCode = null,
    string RuleType = "Required", // Required | Min | Max | MinLength | MaxLength | Date | Expiry | Regex | Format | Duplicate | Conditional
    string? Value = null,
    string ErrorMessage = "Validation rule failed.",
    bool Enabled = true);

public sealed record GobConditionRuleDto(
    string Id,
    string Field,
    string Operator, // Equals | NotEquals | IsEmpty | IsNotEmpty | GreaterThan | LessThan | Contains | In | NotIn
    string? Value = null);

public sealed record GobConditionGroupDto(
    string Combinator = "AND", // AND | OR
    IReadOnlyList<GobConditionRuleDto>? Rules = null,
    string? Summary = null);

public sealed record GobStageDependencyDto(
    string ExecutionMode = "Sequential", // StartImmediately | Sequential | AfterStage | AfterMultipleStages | AfterApproval | AfterSubmission | Parallel | Conditional
    IReadOnlyList<Guid>? DependsOnStageIds = null,
    string CompletionRequirement = "Completed", // Completed | Approved | Submitted
    string? EventTrigger = null,
    string? Summary = null);

public sealed record GobApprovalStepDto(
    string Id,
    int Order,
    string Role,
    string? SpecificUser = null,
    int? EscalationDays = null);

public sealed record GobStageApprovalDto(
    bool ApprovalRequired = false,
    string ApprovalMode = "Sequential", // Sequential | Parallel
    bool AllowRejection = true,
    bool AllowCorrectionRequest = true,
    bool RequireCommentsOnReject = true,
    bool AllowExceptionApproval = false,
    string? ExceptionApproverRole = null,
    IReadOnlyList<GobApprovalStepDto>? Approvers = null);

public sealed record GobStageInstructionsDto(
    string? BeforeStage = null,
    string? DuringStage = null,
    string? AfterSubmission = null,
    string? UploadInstructions = null,
    string? InternalHrNotes = null);

public sealed record GobStageDocumentRulesDto(
    bool AllowMultipleUploads = false,
    int DefaultMaxFileSizeMb = 5,
    IReadOnlyList<string>? DefaultAllowedFormats = null);

public sealed record GobStageCompletionCriteriaDto(
    string Mode = "AllRequired", // AllRequired | AnyRequired | Custom
    bool RequireAllMandatoryFields = true,
    bool RequireAllMandatoryDocuments = true,
    bool RequireDocumentApproval = true,
    bool RequireHrReview = true,
    bool RequireApprovalGate = false,
    bool RequireCandidateAcknowledgement = false,
    bool RequireVideoWatched = false,
    bool RequireQuizPass = false,
    int? MinQuizScorePercent = null,
    bool AllowOptionalStageSkip = true,
    bool AllowExceptionOverride = false,
    string? CustomSummary = null);

// ═══════════════════════════════════════════════════════════════════════════
// OPTIONAL STAGE CAPABILITY REGISTRY (Reusable across ANY stage)
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GobPolicyItemConfigDto(
    string Id,
    string Title,
    string Version = "1.0",
    string Category = "Corporate Policy",
    string Content = "",
    bool Mandatory = true,
    bool RequireFullRead = true,
    int MinReadSeconds = 5,
    int SortOrder = 1,
    Guid? LinkedPolicyGuid = null);

public sealed record GobPoliciesCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 1,
    bool RequireSequentialReading = false,
    string? AcknowledgementWording = "I have read, understood, and agree to abide by the policy above.",
    IReadOnlyList<GobPolicyItemConfigDto>? Policies = null);

public sealed record GobVideoItemConfigDto(
    string Id,
    string Title,
    string? Description = null,
    string VideoUrl = "",
    int DurationSeconds = 120,
    int MinWatchPercent = 80,
    bool Mandatory = true,
    int SortOrder = 1,
    Guid? LinkedVideoGuid = null);

public sealed record GobVideosCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 2,
    bool RequirePoliciesFirst = true,
    IReadOnlyList<GobVideoItemConfigDto>? Videos = null);

public sealed record GobQuizQuestionConfigDto(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex = 0,
    string? Explanation = null);

public sealed record GobQuizCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 3,
    string Title = "Onboarding Assessment",
    string? Description = null,
    int PassingScorePercent = 80,
    int MaxAttempts = 3,
    int? TimeLimitMinutes = null,
    bool RequirePoliciesFirst = true,
    bool RequireVideosFirst = true,
    bool AllowHrOverride = true,
    Guid? LinkedQuizGuid = null,
    IReadOnlyList<GobQuizQuestionConfigDto>? Questions = null);

public sealed record GobAcknowledgementCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 4,
    string Title = "Candidate Acknowledgement",
    string StatementText = "I confirm that all information and documents submitted in this stage are true, accurate, and complete.",
    bool RequireTypedName = true,
    bool RequireCheckbox = true,
    IReadOnlyList<string>? ChecklistItems = null);

public sealed record GobESignCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 5,
    string DocumentTitle = "Employment & Onboarding Declaration",
    string? DocumentSummary = null,
    string ConsentText = "By typing my full legal name and signing below, I consent to electronically sign this document.",
    bool RequireFullNameMatch = false,
    string SignerRole = "Candidate");

public sealed record GobPhotoCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 6,
    bool AllowCameraCapture = true,
    bool AllowUpload = true,
    IReadOnlyList<string>? AllowedFormats = null,
    int MaxSizeMb = 5,
    string? Instructions = "Upload a recent passport-size photograph with a plain light background.");

/// <summary>Configurable credit-score eligibility rule (AECB / CIBIL) inside verification checks.</summary>
public sealed record GobCreditScoreRuleDto(
    string Id,
    int Priority,
    string Name,
    /// <summary>GreaterOrEqual | Equals | Between | MissingOrUncertain</summary>
    string ConditionType,
    decimal? MinScore = null,
    decimal? MaxScore = null,
    string EligibilityResult = "CLEAR",
    string? Description = null,
    bool Active = true);

public sealed record GobVerificationCheckConfigDto(
    string Id,
    string Code,
    string Name,
    string Category = "Verification",
    bool Mandatory = true,
    string? Description = null,
    decimal? AutoClearMinScore = null,
    bool AllowZeroScoreClear = false,
    bool RequireMdApprovalOnException = true,
    bool BlockEmployeeConversion = true,
    IReadOnlyList<GobCreditScoreRuleDto>? ScoreRules = null);

/// <summary>Configurable CIBIL eligibility rule row (persisted inside stage ConfigJson).</summary>
public sealed record GobCibilEligibilityRuleDto(
    string Id,
    string Name,
    bool Enabled = true,
    /// <summary>ScoreGte | ScoreEq | ScoreBetween | ScoreLt</summary>
    string ConditionType = "ScoreGte",
    decimal? MinScore = null,
    decimal? MaxScore = null,
    /// <summary>Clear | ReviewRequired</summary>
    string Decision = "Clear",
    bool MdExceptionRequired = false,
    int SortOrder = 1);

/// <summary>CIBIL Eligibility Rule Engine — country/pack scoped via stage snapshot ConfigJson.</summary>
public sealed record GobCibilRuleEngineConfigDto(
    bool Enabled = false,
    string RuleName = "India CIBIL Eligibility",
    /// <summary>Draft | Active</summary>
    string Status = "Active",
    int RuleVersion = 1,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null,
    decimal ClearScoreThreshold = 700m,
    /// <summary>Clear | ReviewRequired</summary>
    string ZeroScoreHandling = "Clear",
    /// <summary>ReviewRequired</summary>
    string BelowThresholdDecision = "ReviewRequired",
    bool MdExceptionRequired = true,
    bool RecruiterNotificationEnabled = true,
    bool ManualVerificationOnExtractionFailure = true,
    IReadOnlyList<GobCibilEligibilityRuleDto>? Rules = null);

public sealed record GobVerificationCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 7,
    string ProviderType = "Manual", // Manual | API
    string ProviderName = "Internal Compliance",
    bool RequireCandidateConsent = true,
    string? ConsentText = "I authorize the company and its verification partners to perform the configured checks.",
    bool AllowExceptionOverride = true,
    IReadOnlyList<GobVerificationCheckConfigDto>? Checks = null,
    IReadOnlyList<string>? ScreeningKinds = null,
    bool RequireMdApprovalForException = true,
    bool EnforceCountryConvertGate = true,
    GobCibilRuleEngineConfigDto? CibilRuleEngine = null);

public sealed record GobTaskItemConfigDto(
    string Id,
    string Code,
    string Title,
    string? Description = null,
    string OwnerRole = "HR Ops",
    bool CandidateVisible = false,
    bool Mandatory = true,
    int? SlaDays = 3,
    bool RequireEvidence = false,
    int SortOrder = 1);

public sealed record GobTasksCapabilityDto(
    bool Enabled = false,
    bool Required = true,
    int Order = 8,
    IReadOnlyList<GobTaskItemConfigDto>? Tasks = null);

public sealed record GobIntegrationCapabilityDto(
    bool Enabled = false,
    bool Required = false,
    int Order = 9,
    string IntegrationType = "EmployeeIdProvisioning", // EmployeeIdProvisioning | PayrollSetup | Webhook | WorkforceSync
    string? TargetReference = null,
    string TriggerMode = "OnApproval", // Manual | OnApproval | OnCompletion
    string? Notes = null);

public sealed record GobCustomActivityCapabilityDto(
    bool Enabled = false,
    bool Required = false,
    int Order = 10,
    string Title = "Custom Onboarding Activity",
    string? Description = null,
    string? Instructions = null,
    bool RequireConfirmation = true,
    bool RequireAttachment = false);

public sealed record GobStageCapabilitiesConfigDto(
    GobPoliciesCapabilityDto? Policies = null,
    GobVideosCapabilityDto? Videos = null,
    GobQuizCapabilityDto? Quiz = null,
    GobAcknowledgementCapabilityDto? Acknowledgement = null,
    GobESignCapabilityDto? ESign = null,
    GobPhotoCapabilityDto? Photo = null,
    GobVerificationCapabilityDto? Verification = null,
    GobTasksCapabilityDto? Tasks = null,
    GobIntegrationCapabilityDto? Integration = null,
    GobCustomActivityCapabilityDto? CustomActivity = null);

public sealed record GobStageActivityMappingDto(
    string ActivityId,
    string ActivityType, // FORM | DOCUMENT | POLICY | VIDEO | QUIZ | PHOTO | ESIGN | ACKNOWLEDGEMENT | VERIFICATION_CONSENT | TASK | INTEGRATION | CUSTOM_ACTIVITY | FINAL_REVIEW
    string ActivityCode,
    string DisplayName,
    bool Enabled = true,
    bool Mandatory = true,
    bool IsCore = false,
    int SortOrder = 1,
    string Visibility = "Candidate", // Candidate | InternalHR | Both
    IReadOnlyList<string>? DependsOnActivityCodes = null,
    string? CompletionSummary = null);

public sealed record GobStructuredStageConfigDto(
    int SchemaVersion = 1,
    GobStageBasicSettingsDto? Basic = null,
    IReadOnlyList<GobDocumentRequirementDto>? Documents = null,
    IReadOnlyList<GobFormFieldDto>? FormFields = null,
    IReadOnlyList<string>? FormSections = null,
    IReadOnlyList<GobFormSectionConfigDto>? FormSectionConfigs = null,
    IReadOnlyList<GobValidationRuleDto>? ValidationRules = null,
    GobConditionGroupDto? Conditions = null,
    GobStageDependencyDto? Dependencies = null,
    GobStageApprovalDto? Approvals = null,
    GobStageInstructionsDto? Instructions = null,
    GobStageDocumentRulesDto? DocumentRules = null,
    GobStageCompletionCriteriaDto? CompletionCriteria = null,
    GobStageCapabilitiesConfigDto? Capabilities = null,
    IReadOnlyList<GobStageActivityMappingDto>? Activities = null);

public sealed record GobStageConfigurationResponseDto(
    Guid ConfigurationId,
    Guid StageId,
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
    GobStructuredStageConfigDto Config);

public sealed record SaveGobStageConfigurationDto(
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
    GobStructuredStageConfigDto Config);
