#nullable enable

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>
/// Resolves country-specific statutory adapters. Production wiring is fail-closed (no silent fallback).
/// </summary>
public sealed class GlobalPayrollStatutoryAdapterResolver
{
    readonly Dictionary<string, IGlobalPayrollStatutoryAdapter> _byCountry;
    readonly bool _failClosed;

    public GlobalPayrollStatutoryAdapterResolver(
        IEnumerable<IGlobalPayrollStatutoryAdapter> adapters,
        bool failClosed = true)
    {
        _failClosed = failClosed;
        _byCountry = new Dictionary<string, IGlobalPayrollStatutoryAdapter>(StringComparer.OrdinalIgnoreCase);
        foreach (var adapter in adapters)
        {
            if (string.IsNullOrWhiteSpace(adapter.CountryCode))
                continue;
            _byCountry[adapter.CountryCode.Trim().ToUpperInvariant()] = adapter;
        }
    }

    public IGlobalPayrollStatutoryAdapter Resolve(string? countryCode)
    {
        var code = NormalizeCountry(countryCode);

        if (_byCountry.TryGetValue(code, out var adapter))
            return adapter;

        if (_failClosed)
        {
            throw new InvalidOperationException(
                $"No statutory adapter registered for country '{code}'. Register an adapter or use a supported country pack.");
        }

        throw new InvalidOperationException($"No statutory adapter registered for '{code}'.");
    }

    static string NormalizeCountry(string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
            throw new InvalidOperationException("Country code is required for statutory adapter resolution.");

        var code = countryCode.Trim().ToUpperInvariant();
        return code switch
        {
            "UK" => "GB",
            _ => code,
        };
    }
}