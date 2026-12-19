#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollPayslipTemplateListItemDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string? CurrencyCode,
    Guid? OrganizationId,
    string? OrganizationName,
    Guid? LegalEntityId,
    string? LegalEntityName,
    Guid? ConfigurationProfileId,
    string? ConfigurationProfileLabel,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateOnly? EffectiveFrom,
    bool IsActive,
    DateTime LastUpdated);

public sealed record GlobalPayrollPayslipTemplateVersionDto(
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
    GlobalPayrollPayslipTemplateLayoutDto Layout);

public sealed record GlobalPayrollPayslipTemplateActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollPayslipTemplateDetailDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string? CurrencyCode,
    Guid? OrganizationId,
    string? OrganizationName,
    Guid? LegalEntityId,
    string? LegalEntityName,
    Guid? ConfigurationProfileId,
    string? ConfigurationProfileLabel,
    string? ProfileStatus,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    GlobalPayrollPayslipTemplateLayoutDto Layout,
    IReadOnlyList<GlobalPayrollPayslipTemplateVersionDto> Versions,
    IReadOnlyList<GlobalPayrollPayslipTemplateActivityDto> Activities,
    DateTime CreatedDate,
    DateTime? LastUpdated);

public sealed class SaveGlobalPayrollPayslipTemplateDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? CountryCode { get; set; }
    public string? CurrencyCode { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? ConfigurationProfileId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public GlobalPayrollPayslipTemplateLayoutDto? Layout { get; set; }
}

public sealed class CreatePayslipTemplateVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class PayslipTemplateLifecycleActionDto
{
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool PinToConfigurationProfile { get; set; } = true;
}

public sealed record GlobalPayrollPayslipTemplateValidationDto(
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed class PreviewPayslipTemplateDto
{
    public Guid? VersionId { get; set; }
    /// <summary>Regular | PartialPeriod | WithDeductions | WithOvertime | WithLeave</summary>
    public string Scenario { get; set; } = "Regular";
}

public sealed record GlobalPayrollPayslipTemplatePreviewDto(
    Guid TemplateId,
    Guid? VersionId,
    string VersionLabel,
    string Scenario,
    bool IsSynthetic,
    string CurrencyCode,
    IReadOnlyDictionary<string, string> BoundValues,
    GlobalPayrollPayslipTemplateLayoutDto Layout,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);

public sealed record GlobalPayrollPayslipFieldBindingDto(
    string Key,
    string Group,
    string Label,
    string DataType,
    bool Sensitive,
    bool MaskByDefault,
    string? ComponentCode,
    bool AllowedOnPayslip);

// ── Layout bag ──────────────────────────────────────────────────────────────

public sealed class GlobalPayrollPayslipTemplateLayoutDto
{
    public string SchemaVersion { get; set; } = "v1";
    public string PageSize { get; set; } = "A4";
    public string Orientation { get; set; } = "Portrait";
    public List<GlobalPayrollPayslipSectionDto> Sections { get; set; } = [];
}

public sealed class GlobalPayrollPayslipSectionDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>CompanyHeader|Employee|Payroll|Attendance|Earnings|Deductions|EmployerContributions|Summary|Footer|Custom</summary>
    public string Type { get; set; } = "Custom";
    public string Title { get; set; } = "";
    public bool Visible { get; set; } = true;
    public int Order { get; set; }
    /// <summary>Table|List|Grid</summary>
    public string DisplayType { get; set; } = "List";
    public List<string> Columns { get; set; } = ["name", "amount"];
    public bool ShowTotal { get; set; }
    public bool ShowCurrency { get; set; }
    public string? TotalLabel { get; set; }
    /// <summary>Earnings|Deductions|EmployerContributions|None</summary>
    public string DataSource { get; set; } = "None";
    public bool PageBreakBefore { get; set; }
    public GlobalPayrollPayslipStyleDto Style { get; set; } = new();
    public List<GlobalPayrollPayslipFieldDto> Fields { get; set; } = [];
}

public sealed class GlobalPayrollPayslipFieldDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string BindingKey { get; set; } = "";
    public string Label { get; set; } = "";
    public int Order { get; set; }
    public bool Visible { get; set; } = true;
    public bool Required { get; set; }
    public GlobalPayrollPayslipFormatDto Format { get; set; } = new();
    public GlobalPayrollPayslipStyleDto Style { get; set; } = new();
    public GlobalPayrollPayslipConditionalDto? ConditionalDisplay { get; set; }
}

public sealed class GlobalPayrollPayslipFormatDto
{
    /// <summary>Text|Number|Currency|Date|Percent</summary>
    public string Type { get; set; } = "Text";
    public int? DecimalPrecision { get; set; }
    public string? DateFormat { get; set; }
    public bool ShowCurrencySymbol { get; set; }
}

public sealed class GlobalPayrollPayslipStyleDto
{
    public string? FontFamily { get; set; }
    public decimal? FontSize { get; set; }
    public string? FontWeight { get; set; }
    public string? TextAlign { get; set; }
    public string? BackgroundColor { get; set; }
    public string? TextColor { get; set; }
    public decimal? Width { get; set; }
    public decimal? Padding { get; set; }
    public decimal? Margin { get; set; }
    public string? Border { get; set; }
}

public sealed class GlobalPayrollPayslipConditionalDto
{
    public string? BindingKey { get; set; }
    /// <summary>Equals|NotEmpty|GreaterThan</summary>
    public string Operator { get; set; } = "NotEmpty";
    public string? Value { get; set; }
}
