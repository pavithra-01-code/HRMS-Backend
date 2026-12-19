#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// V2 multi-program engine. Never invoked for companies on IndiaTdsV1.
/// Adapter DI registration is not activation — <see cref="IGlobalTaxProgramActivationCatalog"/> decides.
/// </summary>
public sealed class GlobalPayrollTaxEngine(
    IEnumerable<ITaxProgramAdapter> adapters,
    IGlobalTaxProgramActivationCatalog activationCatalog) : IGlobalPayrollTaxEngine
{
    public async Task<IReadOnlyList<PayrollTaxResult>> CalculateAsync(
        PayrollTaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.EngineVersion.Equals(TaxEngineVersions.IndiaTdsV1, StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                Blocked(
                    context,
                    "IN_TDS_V1",
                    TaxStrategyCodes.AnnualizedProjected,
                    "Use legacy India TDS V1 path.",
                    "Blocked: IndiaTdsV1 must use SalaryCalculationEngine.ComputeTds — GlobalPayrollTaxEngine refused.")
            ];
        }

        var countryAdapters = adapters
            .Where(row => row.CountryCode.Equals(context.CountryCode, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (countryAdapters.Count == 0)
        {
            return
            [
                Blocked(
                    context,
                    "NONE",
                    "NONE",
                    $"Unsupported country '{context.CountryCode}'.",
                    $"No Global Tax adapter is registered for country '{context.CountryCode}'.")
            ];
        }

        var results = new List<PayrollTaxResult>();
        foreach (var adapter in countryAdapters)
        {
            // Class-level IsActive must never self-authorize; catalog decides.
            if (adapter.IsActive)
            {
                results.Add(Blocked(
                    context,
                    adapter.TaxProgramCode,
                    adapter.StrategyCode,
                    "Adapter misconfigured: class IsActive must remain false; activation is catalog-driven.",
                    $"Adapter {adapter.TaxProgramCode} reported class IsActive=true — refused."));
                continue;
            }

            var activation = await activationCatalog.ResolveAsync(
                context.CompanyId, adapter.CountryCode, adapter.TaxProgramCode, cancellationToken);

            if (!activation.MayCalculate)
            {
                results.Add(Blocked(
                    context,
                    adapter.TaxProgramCode,
                    adapter.StrategyCode,
                    activation.Blocker ?? "Program inactive.",
                    activation.Blocker ?? $"Program {adapter.TaxProgramCode} inactive."));
                continue;
            }

            if (!adapter.IsImplemented)
            {
                results.Add(Blocked(
                    context,
                    adapter.TaxProgramCode,
                    adapter.StrategyCode,
                    "Adapter is not implemented.",
                    $"Program {adapter.TaxProgramCode} catalog allowed but adapter IsImplemented=false."));
                continue;
            }

            results.Add(await adapter.CalculateAsync(context, cancellationToken));
        }

        if (results.Count == 0)
        {
            results.Add(Blocked(
                context,
                "NONE",
                "NONE",
                "No tax program results.",
                "No Global Tax program results were produced."));
        }

        return results;
    }

    static PayrollTaxResult Blocked(
        PayrollTaxContext context,
        string program,
        string strategy,
        string blocker,
        string trace) =>
        new(
            context.CountryCode,
            program,
            strategy,
            0,
            0,
            context.CurrencyCode,
            [],
            [trace],
            context.EngineVersion,
            context.LegalFrameworkVersion,
            context.RuleSetRevision,
            IsLegalNoTaxResult: false,
            Blocker: blocker);
}
