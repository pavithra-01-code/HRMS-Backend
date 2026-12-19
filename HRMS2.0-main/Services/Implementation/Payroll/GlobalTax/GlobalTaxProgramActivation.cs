#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Runtime activation is never implied by DI registration of an adapter class.
/// A program may calculate only when catalog + company configuration both approve it.
/// </summary>
public sealed record ProgramActivationDecision(
    bool ProgramExists,
    bool CatalogImplemented,
    bool CatalogActive,
    bool CompanyFeatureEnabled,
    bool MayCalculate,
    string? Blocker);

public interface IGlobalTaxProgramActivationCatalog
{
    Task<ProgramActivationDecision> ResolveAsync(
        long companyId,
        string countryCode,
        string programCode,
        CancellationToken cancellationToken = default);
}

/// <summary>Test/double-friendly in-memory activation map. Production uses <see cref="DbGlobalTaxProgramActivationCatalog"/>.</summary>
public sealed class StaticGlobalTaxProgramActivationCatalog : IGlobalTaxProgramActivationCatalog
{
    readonly Dictionary<(string Country, string Program), ProgramActivationDecision> _map;
    readonly ProgramActivationDecision _missing;

    public StaticGlobalTaxProgramActivationCatalog(
        IEnumerable<((string Country, string Program) Key, ProgramActivationDecision Decision)> entries)
    {
        _map = entries.ToDictionary(
            row => (row.Key.Country.ToUpperInvariant(), row.Key.Program.ToUpperInvariant()),
            row => row.Decision);
        _missing = new ProgramActivationDecision(false, false, false, false, false,
            "Unknown country or unsupported tax program.");
    }

    public static ProgramActivationDecision Allow(string? note = null) =>
        new(true, true, true, true, true, note);

    public static ProgramActivationDecision DenyCatalogInactive() =>
        new(true, true, false, false, false, "Program inactive in catalog until approved configuration.");

    public static ProgramActivationDecision DenyNotImplemented() =>
        new(true, false, false, false, false, "Program scaffold is not implemented.");

    public Task<ProgramActivationDecision> ResolveAsync(
        long companyId,
        string countryCode,
        string programCode,
        CancellationToken cancellationToken = default)
    {
        var key = (countryCode.Trim().ToUpperInvariant(), programCode.Trim().ToUpperInvariant());
        return Task.FromResult(_map.TryGetValue(key, out var decision) ? decision : _missing);
    }
}

public sealed class DbGlobalTaxProgramActivationCatalog(HrmsDbContext db) : IGlobalTaxProgramActivationCatalog
{
    public async Task<ProgramActivationDecision> ResolveAsync(
        long companyId,
        string countryCode,
        string programCode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var program = await db.GlobalTaxPrograms.AsNoTracking()
                .Where(row => !row.IsDeleted
                    && row.CountryCode == countryCode
                    && row.ProgramCode == programCode)
                .Select(row => new { row.IsImplemented, row.IsActive })
                .FirstOrDefaultAsync(cancellationToken);

            if (program is null)
            {
                return new ProgramActivationDecision(false, false, false, false, false,
                    $"Unknown country/program '{countryCode}/{programCode}'.");
            }

            var companyEnabled = await db.CompanyTaxConfigurations.AsNoTracking()
                .Where(row => !row.IsDeleted
                    && row.CompanyId == companyId
                    && row.CountryCode == countryCode
                    && row.ProgramCode == programCode
                    && row.FeatureEnabled)
                .AnyAsync(cancellationToken);

            if (!program.IsImplemented)
            {
                return new ProgramActivationDecision(true, false, program.IsActive, companyEnabled, false,
                    "Program scaffold is not implemented.");
            }

            if (!program.IsActive)
            {
                return new ProgramActivationDecision(true, true, false, companyEnabled, false,
                    "Program inactive in catalog until approved configuration.");
            }

            if (!companyEnabled)
            {
                return new ProgramActivationDecision(true, true, true, false, false,
                    "Company has not enabled this tax program (CompanyTaxConfiguration.FeatureEnabled=false).");
            }

            return new ProgramActivationDecision(true, true, true, true, true, null);
        }
        catch (Exception)
        {
            return new ProgramActivationDecision(false, false, false, false, false,
                "Global tax catalog unavailable — calculation refused.");
        }
    }
}
