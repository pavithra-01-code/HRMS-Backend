#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

public sealed class TaxSnapshotStore(HrmsDbContext db) : ITaxSnapshotStore
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<TaxCalculationOutcome?> FindByIdempotencyAsync(
        long companyId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var calc = await db.TaxCalculations.AsNoTracking()
            .FirstOrDefaultAsync(c => !c.IsDeleted && c.CompanyId == companyId
                                      && c.IdempotencyKey == idempotencyKey, cancellationToken);
        if (calc is null) return null;

        var snap = await db.TaxCalculationSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.TaxCalculationPublicId == calc.PublicId, cancellationToken);

        IReadOnlyList<string> trace = Array.Empty<string>();
        if (snap?.TraceJson is not null)
        {
            try { trace = JsonSerializer.Deserialize<List<string>>(snap.TraceJson) ?? []; }
            catch { /* ignore */ }
        }

        return new TaxCalculationOutcome(
            calc.PublicId, snap?.PublicId, calc.Status, calc.Mode, calc.StrategyCode,
            calc.RuleVersionPublicId, calc.SnapshotPublicId,
            calc.TaxableBase, calc.TaxLiability, calc.TaxWithheld, calc.CurrencyCode,
            trace, calc.ErrorCode, calc.ErrorMessage, IdempotentReplay: true);
    }

    public async Task<(Guid CalculationPublicId, Guid SnapshotPublicId)> PersistAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        TaxableIncomePreparation taxable,
        TaxStrategyResult result,
        string status,
        CancellationToken cancellationToken)
    {
        var calcId = Guid.NewGuid();
        var snapId = Guid.NewGuid();
        var inputJson = JsonSerializer.Serialize(new
        {
            request.CountryCode,
            request.JurisdictionCode,
            request.TaxYear,
            request.PeriodStart,
            request.PeriodEnd,
            request.EmployeeId,
            request.EmployeePublicId,
            components = request.ComponentAmounts,
            taxableLines = taxable.Lines
        }, JsonOpts);
        var resultJson = JsonSerializer.Serialize(new
        {
            result.StrategyCode,
            result.TaxableBase,
            result.TaxLiability,
            result.TaxWithheld,
            result.CurrencyCode,
            result.IsLegalNoTaxResult
        }, JsonOpts);
        var traceJson = JsonSerializer.Serialize(result.Trace, JsonOpts);
        var hash = TaxPublishedSnapshotBuilder.HashPayload(inputJson + resultJson + traceJson);

        db.TaxCalculations.Add(new TaxCalculationRecord
        {
            PublicId = calcId,
            CompanyId = request.CompanyId,
            EmployeeId = request.EmployeeId,
            EmployeePublicId = request.EmployeePublicId,
            CountryCode = request.CountryCode.Trim().ToUpperInvariant(),
            JurisdictionCode = request.JurisdictionCode,
            TaxYear = config.TaxYear ?? request.TaxYear,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            RuleVersionPublicId = config.RuleVersionPublicId,
            SnapshotPublicId = config.SnapshotPublicId,
            AssignmentPublicId = config.AssignmentPublicId,
            StrategyCode = result.StrategyCode,
            Status = status,
            IdempotencyKey = request.IdempotencyKey,
            Mode = request.Mode,
            TaxableBase = result.TaxableBase,
            TaxLiability = result.TaxLiability,
            TaxWithheld = result.TaxWithheld,
            CurrencyCode = result.CurrencyCode,
            CreatedDate = DateTime.UtcNow
        });

        db.TaxCalculationSnapshots.Add(new TaxCalculationSnapshotRecord
        {
            PublicId = snapId,
            CompanyId = request.CompanyId,
            TaxCalculationPublicId = calcId,
            RuleVersionPublicId = config.RuleVersionPublicId,
            ConfigSnapshotPublicId = config.SnapshotPublicId,
            StrategyCode = result.StrategyCode,
            InputJson = inputJson,
            ResultJson = resultJson,
            TraceJson = traceJson,
            ContentHash = hash,
            CreatedDate = DateTime.UtcNow,
            IsImmutable = true
        });

        await db.SaveChangesAsync(cancellationToken);
        return (calcId, snapId);
    }
}
