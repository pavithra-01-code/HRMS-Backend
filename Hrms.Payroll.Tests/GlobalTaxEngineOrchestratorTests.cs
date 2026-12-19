#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax.Engine;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>Phase G orchestrator unit tests (no India TDS V1 / no live payroll).</summary>
public class GlobalTaxEngineOrchestratorTests
{
    [Fact]
    public async Task Missing_idempotency_key_fails_validation()
    {
        var orch = CreateOrch(out _);
        var outcome = await orch.CalculateAsync(Req(idempotency: " "), CancellationToken.None);
        Assert.Equal(TaxCalculationStatuses.Failed, outcome.Status);
        Assert.Equal(TaxEngineErrorCodes.Validation, outcome.ErrorCode);
    }

    [Fact]
    public async Task Idempotent_replay_returns_prior_outcome()
    {
        var prior = new TaxCalculationOutcome(
            Guid.NewGuid(), Guid.NewGuid(), TaxCalculationStatuses.Persisted, TaxCalculationModes.Preview,
            "PublishedBandPreview", Guid.NewGuid(), Guid.NewGuid(),
            1000m, 50m, 4m, "INR", ["prior"], null, null, true);

        var store = new FakeStore { Existing = prior };
        var orch = new TaxCalculationOrchestrator(
            new FakeResolver(), new FakePreparer(), [new PublishedBandPreviewStrategy()], store, new FakeLedger());

        var first = await orch.CalculateAsync(Req("key-1"), CancellationToken.None);
        Assert.True(first.IdempotentReplay);
        Assert.Equal(prior.CalculationPublicId, first.CalculationPublicId);
    }

    [Fact]
    public async Task Happy_path_persists_and_traces()
    {
        var store = new FakeStore();
        var orch = new TaxCalculationOrchestrator(
            new FakeResolver(), new FakePreparer(), [new PublishedBandPreviewStrategy()], store, new FakeLedger());

        var outcome = await orch.CalculateAsync(Req("key-happy"), CancellationToken.None);
        Assert.Equal(TaxCalculationStatuses.Persisted, outcome.Status);
        Assert.False(outcome.IdempotentReplay);
        Assert.NotEqual(Guid.Empty, outcome.CalculationPublicId);
        Assert.True(outcome.TaxLiability is > 0);
        Assert.Contains(outcome.Trace, t => t.Contains("PublishedBandPreview", StringComparison.Ordinal));
        Assert.Equal(1, store.PersistCount);
    }

    [Fact]
    public async Task Unsupported_strategy_fails_closed()
    {
        var orch = new TaxCalculationOrchestrator(
            new FakeResolver(strategy: "UnknownCountryPack"),
            new FakePreparer(),
            [new PublishedBandPreviewStrategy()],
            new FakeStore(),
            new FakeLedger());

        var outcome = await orch.CalculateAsync(
            Req("key-unsup", strategyHint: "UnknownCountryPack"), CancellationToken.None);
        Assert.Equal(TaxCalculationStatuses.Failed, outcome.Status);
        Assert.Equal(TaxEngineErrorCodes.StrategyUnsupported, outcome.ErrorCode);
    }

    static TaxCalculationOrchestrator CreateOrch(out FakeStore store)
    {
        store = new FakeStore();
        return new TaxCalculationOrchestrator(
            new FakeResolver(), new FakePreparer(), [new PublishedBandPreviewStrategy()], store, new FakeLedger());
    }

    static TaxCalculationRequest Req(string idempotency = "k", string? strategyHint = "PublishedBandPreview") =>
        new(1, 10, null, "IND", null, "FY-TEST",
            new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30),
            "TPL", TaxCalculationModes.Preview, idempotency,
            new Dictionary<string, decimal> { ["BASIC"] = 50000m },
            strategyHint);

    sealed class FakeResolver(string strategy = "PublishedBandPreview") : ITaxConfigurationResolver
    {
        public Task<ResolvedTaxConfiguration> ResolveAsync(TaxCalculationRequest request, CancellationToken cancellationToken)
        {
            var bundle = """
            {"schema":"aetram.tax.published-config.v1","records":[
              {"screenKey":"TaxMapping","payload":{"payrollComponentCode":"BASIC","taxTreatment":"FullyTaxable","taxCategory":"Salary"}},
              {"screenKey":"TaxBandsRates","payload":{"fromAmount":0,"toAmount":250000,"ratePercent":0}},
              {"screenKey":"TaxBandsRates","payload":{"fromAmount":250000,"toAmount":500000,"ratePercent":5}},
              {"screenKey":"TaxBandsRates","payload":{"fromAmount":500000,"toAmount":null,"ratePercent":10}}
            ]}
            """;
            return Task.FromResult(new ResolvedTaxConfiguration(
                Guid.NewGuid(), Guid.NewGuid(), "hash", "IND", "TPL", "FY-TEST",
                new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31), bundle, null, strategy));
        }
    }

    sealed class FakePreparer : ITaxableIncomePreparer
    {
        public Task<TaxableIncomePreparation> PrepareAsync(
            TaxCalculationRequest request, ResolvedTaxConfiguration config, CancellationToken cancellationToken)
        {
            var amount = request.ComponentAmounts.Values.Sum();
            // Annualize monthly preview input for band test realism
            var annual = amount * 12m;
            return Task.FromResult(new TaxableIncomePreparation(
                annual,
                [new TaxableIncomeLine("BASIC", amount, "FullyTaxable", "Salary", true)],
                [$"Prepared taxable {annual:0.##}"]));
        }
    }

    sealed class FakeStore : ITaxSnapshotStore
    {
        public TaxCalculationOutcome? Existing { get; set; }
        public int PersistCount { get; private set; }

        public Task<TaxCalculationOutcome?> FindByIdempotencyAsync(
            long companyId, string idempotencyKey, CancellationToken cancellationToken) =>
            Task.FromResult(Existing);

        public Task<(Guid CalculationPublicId, Guid SnapshotPublicId)> PersistAsync(
            TaxCalculationRequest request,
            ResolvedTaxConfiguration config,
            TaxableIncomePreparation taxable,
            TaxStrategyResult result,
            string status,
            CancellationToken cancellationToken)
        {
            PersistCount++;
            return Task.FromResult((Guid.NewGuid(), Guid.NewGuid()));
        }
    }

    sealed class FakeLedger : ITaxLedger
    {
        public Task AppendWithholdingAsync(
            TaxCalculationRequest request, Guid calculationPublicId, TaxStrategyResult result, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<decimal> SumYtdAsync(
            long companyId, long? employeeId, string countryCode, string? taxYear, CancellationToken cancellationToken) =>
            Task.FromResult(0m);
    }
}
