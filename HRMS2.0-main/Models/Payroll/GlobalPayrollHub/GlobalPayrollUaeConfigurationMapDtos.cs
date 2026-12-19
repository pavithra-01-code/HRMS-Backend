#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>Optional filters for UAE → Global Payroll configuration mapping.</summary>
public sealed class UaeConfigurationMapRequest
{
    public bool IncludeWarnings { get; set; } = true;
}

public sealed record UaeConfigurationMapPreviewDto(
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

public sealed record UaeConfigurationMapResultDto(
    int CreatedCount,
    int SkippedCount,
    IReadOnlyList<string> Created,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<string> MappedKeys,
    IReadOnlyList<string> Warnings);
