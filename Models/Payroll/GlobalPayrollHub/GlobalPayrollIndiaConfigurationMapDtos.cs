#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>Optional filters for India → Global Payroll configuration mapping.</summary>
public sealed class IndiaConfigurationMapRequest
{
    /// <summary>When true, only preview/create allowlisted codes that still exist in India V1.</summary>
    public bool IncludeWarnings { get; set; } = true;
}

public sealed record IndiaConfigurationMapPreviewDto(
    int ComponentsFound,
    int FormulasDerivable,
    int StatutoryFound,
    int StructuresFound,
    int PoliciesFound,
    int ToCreateCount,
    int ExistingCount,
    IReadOnlyList<string> ToCreate,
    IReadOnlyList<string> Existing,
    IReadOnlyList<string> MappedKeys,
    IReadOnlyList<string> Warnings);

public sealed record IndiaConfigurationMapResultDto(
    int CreatedCount,
    int SkippedCount,
    IReadOnlyList<string> Created,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<string> MappedKeys,
    IReadOnlyList<string> Warnings);
