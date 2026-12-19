#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

/// <summary>
/// Country-neutral orchestrator. Does not contain country legal formulas.
/// Does not call India TDS V1 / ComputeTds / payroll coordinator.
/// </summary>
public sealed class TaxCalculationOrchestrator(
    ITaxConfigurationResolver resolver,
    ITaxableIncomePreparer incomePreparer,
    IEnumerable<ITaxStrategy> strategies,
    ITaxSnapshotStore snapshotStore,
    ITaxLedger ledger) : ITaxCalculationOrchestrator
{
    public async Task<TaxCalculationOutcome> CalculateAsync(
        TaxCalculationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
                throw new TaxEngineException(TaxEngineErrorCodes.Validation, "IdempotencyKey is required.");
            if (request.CompanyId <= 0)
                throw new TaxEngineException(TaxEngineErrorCodes.ScopeDenied, "Company scope is required.");

            var existing = await snapshotStore.FindByIdempotencyAsync(
                request.CompanyId, request.IdempotencyKey.Trim(), cancellationToken);
            if (existing is not null) return existing;

            var config = await resolver.ResolveAsync(request, cancellationToken);
            var taxable = await incomePreparer.PrepareAsync(request, config, cancellationToken);

            var strategy = strategies.FirstOrDefault(s => s.CanHandle(config, request))
                ?? throw new TaxEngineException(TaxEngineErrorCodes.StrategyUnsupported,
                    $"Unsupported strategy '{config.StrategyCode}'.");

            var result = await strategy.CalculateAsync(request, config, taxable, cancellationToken);
            var mergedTrace = taxable.Trace.Concat(result.Trace).Distinct().ToList();
            result = result with { Trace = mergedTrace };

            var status = string.Equals(request.Mode, TaxCalculationModes.Commit, StringComparison.OrdinalIgnoreCase)
                ? TaxCalculationStatuses.Committed
                : TaxCalculationStatuses.Persisted;

            var (calcId, snapId) = await snapshotStore.PersistAsync(
                request, config, taxable, result, status, cancellationToken);

            if (request.PersistLedger
                || string.Equals(request.Mode, TaxCalculationModes.Commit, StringComparison.OrdinalIgnoreCase))
            {
                await ledger.AppendWithholdingAsync(request, calcId, result, cancellationToken);
            }

            return new TaxCalculationOutcome(
                calcId, snapId, status, request.Mode, result.StrategyCode,
                config.RuleVersionPublicId, config.SnapshotPublicId,
                result.TaxableBase, result.TaxLiability, result.TaxWithheld, result.CurrencyCode,
                result.Trace, null, null, IdempotentReplay: false);
        }
        catch (TaxEngineException ex)
        {
            return new TaxCalculationOutcome(
                Guid.Empty, null, TaxCalculationStatuses.Failed, request.Mode, null,
                null, null, null, null, null, null,
                [ex.Message], ex.Code, ex.Message, IdempotentReplay: false);
        }
    }
}
