#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record DemoPackageListItemDto(
    string PackageCode,
    string PackageVersion,
    string Name,
    string CountryCode,
    string CurrencyCode,
    string Description,
    IReadOnlyList<string> Modules,
    int ComponentCount,
    int FormulaCount,
    int StatutoryRuleCount,
    int PolicyCount,
    int StructureCount);

public sealed class DemoPackagePreviewRequest
{
    public string PackageCode { get; set; } = "";
    public Guid? OrganizationId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? ProfileId { get; set; }
    public IReadOnlyList<string>? Modules { get; set; }
}

public sealed record DemoPackagePreviewDto(
    string PackageCode,
    string PackageVersion,
    string CountryCode,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> ToCreate,
    IReadOnlyList<string> Existing,
    IReadOnlyList<string> Skip,
    IReadOnlyList<string> Conflicts,
    IReadOnlyList<string> MissingDeps);

public sealed class DemoPackageInstallRequest
{
    public string PackageCode { get; set; } = "";
    public Guid? OrganizationId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? ProfileId { get; set; }
    public IReadOnlyList<string>? Modules { get; set; }
    public bool InstallAsDraft { get; set; } = true;
}

public sealed record DemoPackageInstallResultDto(
    Guid InstallationId,
    string PackageCode,
    string PackageVersion,
    string CountryCode,
    string Status,
    int CreatedCount,
    int SkippedCount,
    int ConflictCount,
    IReadOnlyList<string> Created,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<string> Conflicts,
    IReadOnlyList<string> MissingDeps,
    string? Notes);

public sealed record DemoPackageInstallationListItemDto(
    Guid Id,
    string PackageCode,
    string PackageVersion,
    string CountryCode,
    string Status,
    int CreatedCount,
    int SkippedCount,
    int ConflictCount,
    Guid? OrganizationId,
    Guid? LegalEntityId,
    Guid? ProfileId,
    DateTime CreatedDate,
    string? Notes);
