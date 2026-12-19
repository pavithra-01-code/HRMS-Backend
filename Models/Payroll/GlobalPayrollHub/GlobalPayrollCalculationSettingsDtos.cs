#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollCalculationSettingsListItemDto(
    Guid Id,
    Guid ConfigurationProfileId,
    string ConfigurationProfileVersionLabel,
    string OrganizationName,
    string LegalEntityName,
    string CountryCode,
    string? Jurisdiction,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateOnly? EffectiveFrom,
    DateTime LastUpdated);

public sealed record GlobalPayrollCalculationSettingsVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTime CreatedDate,
    DateTime? ValidatedDate,
    DateTime? PublishedDate,
    GlobalPayrollCalculationSettingsBagDto Settings);

public sealed record GlobalPayrollCalculationSettingsActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollCalculationSettingsDetailDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    Guid LegalEntityId,
    string LegalEntityName,
    Guid ConfigurationProfileId,
    string ConfigurationProfileVersionLabel,
    string ProfileStatus,
    string CountryCode,
    string? Jurisdiction,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    GlobalPayrollCalculationSettingsBagDto Settings,
    IReadOnlyList<GlobalPayrollCalculationSettingsVersionDto> Versions,
    IReadOnlyList<GlobalPayrollCalculationSettingsActivityDto> Activities,
    DateTime CreatedDate,
    DateTime? LastUpdated);

public sealed class SaveGlobalPayrollCalculationSettingsDto
{
    public Guid? Id { get; set; }
    public Guid ConfigurationProfileId { get; set; }
    public string? Jurisdiction { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public GlobalPayrollCalculationSettingsBagDto? Settings { get; set; }
}

public sealed class CreateCalculationSettingsVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class CalculationSettingsLifecycleActionDto
{
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    /// <summary>When publishing, pin this version onto the Configuration Profile.</summary>
    public bool PinToConfigurationProfile { get; set; } = true;
}

public sealed record GlobalPayrollCalculationSettingsValidationDto(
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed class SimulateCalculationSettingsDto
{
    public Guid ConfigurationProfileId { get; set; }
    public Guid? SettingsVersionId { get; set; }
    public Guid? SalaryStructureId { get; set; }
    public string? SampleEmployeeCode { get; set; }
    public Guid? SampleEmployeeId { get; set; }
    public decimal BaseSalary { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public decimal? WorkingDays { get; set; }
    public decimal? PayableDays { get; set; }
    public decimal? PresentDays { get; set; }
    public decimal? LopDays { get; set; }
    public string? CurrencyCode { get; set; }
}

public sealed record GlobalPayrollCalculationSettingsSimulationDto(
    Guid? SettingsVersionId,
    string SettingsVersionLabel,
    string Status,
    string CurrencyCode,
    decimal Gross,
    decimal TotalDeductions,
    decimal NetPay,
    decimal EmployerCost,
    decimal? ProrationFactor,
    IReadOnlyList<GlobalPayrollCalculationComponentLineDto> Components,
    IReadOnlyList<GlobalPayrollCalculationTraceStepDto> Trace,
    IReadOnlyList<string> CalculationOrder,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> RoundingNotes);

// ── Settings bag ────────────────────────────────────────────────────────────

public sealed class GlobalPayrollCalculationSettingsBagDto
{
    public string SchemaVersion { get; set; } = "v1";
    public GlobalPayrollProrationSettingsDto Proration { get; set; } = new();
    public GlobalPayrollRoundingSettingsDto Rounding { get; set; } = new();
    public List<GlobalPayrollCalculationOrderGroupDto> CalculationOrder { get; set; } = [];
    public GlobalPayrollCalculationValidationSettingsDto Validation { get; set; } = new();
    public GlobalPayrollDependencySettingsDto Dependency { get; set; } = new();
}

public sealed class GlobalPayrollProrationSettingsDto
{
    /// <summary>CalendarDays | WorkingDays | FixedDivisor | Formula</summary>
    public string Basis { get; set; } = "WorkingDays";
    /// <summary>TimeMastersPayableDays | TimeMastersWorkingDays | Calendar | Manual</summary>
    public string WorkingDaySource { get; set; } = "TimeMastersPayableDays";
    /// <summary>ProrateByPayableDays | FullMonth | FixedDivisor</summary>
    public string PartialMonthTreatment { get; set; } = "ProrateByPayableDays";
    public string MidPeriodJoiner { get; set; } = "ProrateFromDateOfJoining";
    public string MidPeriodExit { get; set; } = "ProrateUpToDateOfExit";
    public decimal? FixedDivisor { get; set; }
    public string? FormulaCode { get; set; }
    public bool UsePayableDaysInput { get; set; } = true;
    public bool UseAttendanceDayInputs { get; set; } = true;
}

public sealed class GlobalPayrollRoundingSettingsDto
{
    public int InternalPrecision { get; set; } = 4;
    public int CurrencyPrecision { get; set; } = 2;
    /// <summary>HalfUp | HalfEven | Floor | Ceiling | Truncate</summary>
    public string Method { get; set; } = "HalfUp";
    /// <summary>PerComponent | FinalTotal | Both</summary>
    public string Stage { get; set; } = "PerComponent";
    public bool ApplyFinalTotalRounding { get; set; } = true;
    public bool AvoidPrematureRounding { get; set; } = true;
}

public sealed class GlobalPayrollCalculationOrderGroupDto
{
    public string GroupKey { get; set; } = "";
    public string Label { get; set; } = "";
    public int Sequence { get; set; }
    public bool IsSystem { get; set; }
    /// <summary>Tie-break priority for independent components in this group (lower first).</summary>
    public int Priority { get; set; }
}

public sealed class GlobalPayrollCalculationValidationSettingsDto
{
    public string MissingRequiredInput { get; set; } = "Block";
    public string MissingFormula { get; set; } = "Block";
    public string MissingStatutoryConfiguration { get; set; } = "Warning";
    public string MissingAttendanceSnapshot { get; set; } = "Block";
    public string NegativeNetPay { get; set; } = "Warning";
    public string DuplicateComponent { get; set; } = "Block";
    public string InvalidComponentReference { get; set; } = "Block";
    public string OutOfRangeResult { get; set; } = "Warning";
}

public sealed class GlobalPayrollDependencySettingsDto
{
    public bool AutoDetectFormulaDependencies { get; set; } = true;
    public bool FailOnCircularDependency { get; set; } = true;
    public bool FailOnUnresolvedReference { get; set; } = true;
    public bool AllowUserPriorityForIndependentOnly { get; set; } = true;
    public List<string> IndependentPriorityCodes { get; set; } = [];
}
