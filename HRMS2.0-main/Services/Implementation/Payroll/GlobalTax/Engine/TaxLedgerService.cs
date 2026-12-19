#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

public sealed class TaxLedgerService(HrmsDbContext db) : ITaxLedger
{
    public async Task AppendWithholdingAsync(
        TaxCalculationRequest request,
        Guid calculationPublicId,
        TaxStrategyResult result,
        CancellationToken cancellationToken)
    {
        var key = $"ledger:{request.IdempotencyKey}";
        var exists = await db.TaxLedgerEntries.AsNoTracking()
            .AnyAsync(e => !e.IsDeleted && e.CompanyId == request.CompanyId && e.IdempotencyKey == key, cancellationToken);
        if (exists) return;

        db.TaxLedgerEntries.Add(new TaxLedgerEntryRecord
        {
            PublicId = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            EmployeeId = request.EmployeeId,
            CountryCode = request.CountryCode.Trim().ToUpperInvariant(),
            JurisdictionCode = request.JurisdictionCode,
            TaxYear = request.TaxYear,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            EntryType = "Withheld",
            Amount = result.TaxWithheld,
            CurrencyCode = result.CurrencyCode,
            TaxCalculationPublicId = calculationPublicId,
            IdempotencyKey = key,
            Status = TaxCalculationStatuses.Committed,
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<decimal> SumYtdAsync(
        long companyId, long? employeeId, string countryCode, string? taxYear, CancellationToken cancellationToken)
    {
        var q = db.TaxLedgerEntries.AsNoTracking()
            .Where(e => !e.IsDeleted && e.CompanyId == companyId
                        && e.CountryCode == countryCode
                        && e.Status != TaxCalculationStatuses.Reversed);
        if (employeeId is long eid) q = q.Where(e => e.EmployeeId == eid);
        if (!string.IsNullOrWhiteSpace(taxYear)) q = q.Where(e => e.TaxYear == taxYear);

        return q.SumAsync(e => e.EntryType == "Reversal" ? -e.Amount : e.Amount, cancellationToken);
    }
}
