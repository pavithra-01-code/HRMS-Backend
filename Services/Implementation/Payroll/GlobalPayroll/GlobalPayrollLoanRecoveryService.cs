#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Connects the Company Loan &amp; Policy module (pay.Loan*) to Global Payroll (gp.PayrollRun*)
/// for post-tax LOAN_EMI recovery across all countries (IN/INR, AE/AED, etc.) without touching India Payroll V1.
/// Preview never mutates loan balances; financial commit runs idempotently at Global Payroll Lock.
/// </summary>
public interface IGlobalPayrollLoanRecoveryService
{
    Task<bool> IsRecoveryEnabledAsync(long companyId, CancellationToken ct);

    /// <summary>
    /// Computes due LOAN_EMI recovery for an employee in a Global Payroll run, appends the LOAN_EMI deduction
    /// component, updates line totals, and upserts preview allocations (IsPreview = true) without mutating balances.
    /// </summary>
    Task<GlobalPayrollLoanRecoveryPreviewOutcome> ApplyRecoveriesAsync(
        long companyId,
        GpPayrollRun run,
        GpPayrollRunLine line,
        GlobalPayrollCalculationResultDto? calcResult,
        CancellationToken ct);

    /// <summary>
    /// Idempotently commits LOAN_EMI recoveries into LoanRepaymentTransaction, LoanRepaymentSchedule,
    /// Loan.OutstandingBalance, LoanBalanceLedger, and LoanPayrollAllocation at Global Payroll Lock.
    /// </summary>
    Task CommitRunRecoveriesAsync(long companyId, long gpPayrollRunId, CancellationToken ct);

    /// <summary>
    /// Reverses committed Global Payroll loan recoveries when a Locked run is reprocessed under controlled adjustment.
    /// </summary>
    Task ReverseRunRecoveriesAsync(long companyId, long gpPayrollRunId, string reason, CancellationToken ct);
}

public sealed record GlobalPayrollLoanRecoveryPreviewOutcome(
    decimal RecoveredAmount,
    IReadOnlyList<GlobalPayrollCalculationComponentLineDto> UpdatedComponents,
    decimal UpdatedDeductions,
    decimal UpdatedNetPay);

public sealed class GlobalPayrollLoanRecoveryService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IGlobalPayrollLoanRecoveryService
{
    private const string GlobalPayrollSource = "GlobalPayroll";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> IsRecoveryEnabledAsync(long companyId, CancellationToken ct)
    {
        return await db.CompanyLoanFeatureActivations.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted && row.FeatureEnabled, ct);
    }

    public async Task<GlobalPayrollLoanRecoveryPreviewOutcome> ApplyRecoveriesAsync(
        long companyId,
        GpPayrollRun run,
        GpPayrollRunLine line,
        GlobalPayrollCalculationResultDto? calcResult,
        CancellationToken ct)
    {
        var existingComponents = calcResult?.Components?.ToList() ?? [];
        var currentDeductions = line.Deductions;
        var currentNet = line.Net;

        LegalEntityScope.EnsureAuthorized(currentUser, companyId, run.LegalEntityId);

        if (!await IsRecoveryEnabledAsync(companyId, ct))
            return new GlobalPayrollLoanRecoveryPreviewOutcome(0m, existingComponents, currentDeductions, currentNet);

        // Duplicate guard: if LOAN_EMI was already emitted with a positive amount via manual formula override, do not double-deduct.
        var existingLoanEmi = existingComponents
            .Where(c => string.Equals(c.Code, LoanScheduleCalculator.ComponentCode, StringComparison.OrdinalIgnoreCase))
            .Sum(c => c.Amount);
        if (existingLoanEmi > 0m)
            return new GlobalPayrollLoanRecoveryPreviewOutcome(0m, existingComponents, currentDeductions, currentNet);

        var legalEntity = await db.GpLegalEntities.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(le => le.Id == run.LegalEntityId && le.CompanyId == companyId, ct);
        var runCountry = (legalEntity?.CountryCode ?? "IN").Trim().ToUpperInvariant();

        var candidates = await LoadDueInstallmentsAsync(companyId, line.EmployeeId, runCountry, run.PeriodEnd, ct);
        if (candidates.Count == 0)
            return new GlobalPayrollLoanRecoveryPreviewOutcome(0m, existingComponents, currentDeductions, currentNet);

        var available = Math.Max(0m, currentNet);
        var totalRecovered = 0m;

        foreach (var item in candidates.OrderBy(r => r.Priority).ThenBy(r => r.DueDate).ThenBy(r => r.LoanId))
        {
            var outstandingInstallment = Math.Max(0m, item.TotalDue - item.PrincipalRecovered - item.InterestRecovered);
            if (outstandingInstallment <= 0m) continue;

            decimal? policyLimit = null;
            if (item.NetPayFloorAmount is decimal floorAmt)
                policyLimit = Math.Max(0m, available - floorAmt);
            else if (item.NetPayFloorPercent is decimal floorPct)
                policyLimit = Math.Max(0m, available * (1m - floorPct / 100m));

            var recovered = LoanScheduleCalculator.ComputeRecoverableAmount(
                outstandingInstallment,
                item.LoanOutstanding,
                statutoryCapacity: null,
                consentLimit: null,
                policyLimit,
                available);

            var deferred = Math.Max(0m, outstandingInstallment - recovered);
            string reason;
            if (recovered <= 0m && available <= 0m) reason = "ZeroAvailableNetPay";
            else if (recovered <= 0m) reason = "BlockedByFloorOrCap";
            else if (deferred > 0m) reason = item.AllowPartialRecovery ? "PartialRecovery" : "InsufficientNetPay";
            else reason = "FullRecovery";

            if (!item.AllowPartialRecovery && recovered < outstandingInstallment && recovered > 0m)
            {
                recovered = 0m;
                deferred = outstandingInstallment;
                reason = "PartialNotAllowed";
            }

            available = Math.Max(0m, available - recovered);
            totalRecovered = Math.Round(totalRecovered + recovered, 2, MidpointRounding.AwayFromZero);

            await UpsertPreviewAllocationAsync(
                companyId, item.LoanId, item.ScheduleId, run.Id, line.Id,
                recovered, outstandingInstallment, deferred, reason, ct);
        }

        if (totalRecovered <= 0m)
            return new GlobalPayrollLoanRecoveryPreviewOutcome(0m, existingComponents, currentDeductions, currentNet);

        // Remove any 0-amount placeholder LOAN_EMI line before adding the scheduled recovery line.
        existingComponents.RemoveAll(c =>
            string.Equals(c.Code, LoanScheduleCalculator.ComponentCode, StringComparison.OrdinalIgnoreCase)
            && c.Amount == 0m);

        existingComponents.Add(new GlobalPayrollCalculationComponentLineDto(
            LoanScheduleCalculator.ComponentCode,
            LoanScheduleCalculator.ComponentName,
            "Deduction",
            "PostTax",
            totalRecovered,
            "Scheduled Company Loan EMI Recovery",
            $"Auto-recovered from active {runCountry} loan schedule (committed at Lock)."));

        var newDeductions = Math.Round(currentDeductions + totalRecovered, 2, MidpointRounding.AwayFromZero);
        var newNet = Math.Round(Math.Max(0m, line.Gross - newDeductions), 2, MidpointRounding.AwayFromZero);

        line.Deductions = newDeductions;
        line.Net = newNet;
        line.BreakdownJson = JsonSerializer.Serialize(existingComponents, JsonOptions);

        // Keep persisted GpPayrollCalculationResult totals in sync.
        if (line.CalculationResultId is long calcId && calcId > 0)
        {
            var calcRow = await db.GpPayrollCalculationResults
                .FirstOrDefaultAsync(r => r.Id == calcId && r.CompanyId == companyId, ct);
            if (calcRow is not null)
            {
                calcRow.TotalDeductions = newDeductions;
                calcRow.NetPay = newNet;
            }
        }

        return new GlobalPayrollLoanRecoveryPreviewOutcome(totalRecovered, existingComponents, newDeductions, newNet);
    }

    public async Task CommitRunRecoveriesAsync(long companyId, long gpPayrollRunId, CancellationToken ct)
    {
        if (!await IsRecoveryEnabledAsync(companyId, ct))
            return;

        var run = await db.GpPayrollRuns.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == gpPayrollRunId && r.CompanyId == companyId && !r.IsDeleted, ct);
        if (run is null) return;
        LegalEntityScope.EnsureAuthorized(currentUser, companyId, run.LegalEntityId);

        var lines = await db.GpPayrollRunLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.RunId == gpPayrollRunId && !l.IsDeleted)
            .ToListAsync(ct);
        if (lines.Count == 0) return;

        var legalEntity = await db.GpLegalEntities.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(le => le.Id == run.LegalEntityId && le.CompanyId == companyId, ct);
        var runCountry = (legalEntity?.CountryCode ?? "IN").Trim().ToUpperInvariant();
        var runCurrency = (legalEntity?.CurrencyCode ?? "INR").Trim().ToUpperInvariant();

        var useTransaction = db.Database.IsRelational();
        await using var tx = useTransaction ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            foreach (var line in lines)
            {
                var emiAmount = ExtractLoanEmiFromBreakdown(line.BreakdownJson);
                if (emiAmount <= 0m) continue;

                var candidates = await LoadDueInstallmentsAsync(companyId, line.EmployeeId, runCountry, run.PeriodEnd, ct);
                var available = emiAmount;

                foreach (var item in candidates.OrderBy(r => r.Priority).ThenBy(r => r.DueDate).ThenBy(r => r.LoanId))
                {
                    var outstandingInstallment = Math.Max(0m, item.TotalDue - item.PrincipalRecovered - item.InterestRecovered);
                    if (outstandingInstallment <= 0m || available <= 0m) continue;

                    var recovered = LoanScheduleCalculator.ComputeRecoverableAmount(
                        outstandingInstallment, item.LoanOutstanding, null, null, available, available);
                    if (!item.AllowPartialRecovery && recovered < outstandingInstallment && recovered > 0m)
                        recovered = 0m;
                    if (recovered <= 0m) continue;

                    var key = $"GP:{LoanScheduleCalculator.IdempotencyKey(item.LoanId, line.Id, item.ScheduleId, "Recovery")}";
                    var exists = await db.LoanRepaymentTransactions
                        .AnyAsync(t => t.CompanyId == companyId && t.IdempotencyKey == key && !t.IsDeleted, ct);
                    if (exists) continue;

                    var principalShare = Math.Min(recovered, Math.Max(0m, item.PrincipalDue - item.PrincipalRecovered));
                    var interestShare = Math.Round(Math.Max(0m, recovered - principalShare), 2, MidpointRounding.AwayFromZero);

                    var loan = await db.Loans.IgnoreQueryFilters().FirstAsync(l => l.Id == item.LoanId && l.CompanyId == companyId, ct);
                    var schedule = await db.LoanRepaymentSchedules.IgnoreQueryFilters().FirstAsync(s => s.Id == item.ScheduleId, ct);

                    db.LoanRepaymentTransactions.Add(new LoanRepaymentTransaction
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        LoanId = item.LoanId,
                        LoanRepaymentScheduleId = item.ScheduleId,
                        PayrollRunId = null,
                        PayrollLineId = null,
                        PayrollSource = GlobalPayrollSource,
                        GpPayrollRunId = gpPayrollRunId,
                        GpPayrollRunLineId = line.Id,
                        TransactionType = "Recovery",
                        PrincipalAmount = principalShare,
                        InterestAmount = interestShare,
                        IdempotencyKey = key,
                        TransactionDate = run.PeriodEnd,
                        PostedAt = DateTime.UtcNow,
                        CreatedBy = currentUser?.UserId,
                        ApprovedBy = currentUser?.UserId,
                        Remarks = $"GlobalPayrollLockCommit:{run.Name ?? run.Id.ToString()} ({runCountry}/{runCurrency})"
                    });

                    schedule.PrincipalRecovered = Math.Round(schedule.PrincipalRecovered + principalShare, 2, MidpointRounding.AwayFromZero);
                    schedule.InterestRecovered = Math.Round(schedule.InterestRecovered + interestShare, 2, MidpointRounding.AwayFromZero);
                    var left = Math.Max(0m, schedule.TotalDue - schedule.PrincipalRecovered - schedule.InterestRecovered);
                    schedule.DeferredAmount = left;
                    schedule.Status = left <= 0.01m ? "Paid" : "Partial";
                    schedule.RecoveryReason = left <= 0.01m ? "FullRecovery" : "PartialRecovery";

                    loan.OutstandingBalance = Math.Round(Math.Max(0m, loan.OutstandingBalance - principalShare), 2, MidpointRounding.AwayFromZero);
                    loan.Status = loan.OutstandingBalance <= 0.01m ? "Closed" : "PartiallyRepaid";
                    loan.ModifiedDate = DateTime.UtcNow;

                    db.LoanBalanceLedgers.Add(new LoanBalanceLedger
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        LoanId = item.LoanId,
                        EntryType = "Recovery",
                        PrincipalDelta = -principalShare,
                        InterestDelta = -interestShare,
                        RunningPrincipal = loan.OutstandingBalance,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser?.UserId
                    });

                    var alloc = await db.LoanPayrollAllocations.FirstOrDefaultAsync(a =>
                        a.CompanyId == companyId
                        && a.LoanId == item.LoanId
                        && a.PayrollSource == GlobalPayrollSource
                        && a.GpPayrollRunLineId == line.Id
                        && a.LoanRepaymentScheduleId == item.ScheduleId
                        && !a.IsDeleted, ct);
                    if (alloc is null)
                    {
                        alloc = new LoanPayrollAllocation
                        {
                            PublicId = Guid.NewGuid(),
                            CompanyId = companyId,
                            LoanId = item.LoanId,
                            LoanRepaymentScheduleId = item.ScheduleId,
                            PayrollRunId = 0,
                            PayrollLineId = 0,
                            PayrollSource = GlobalPayrollSource,
                            GpPayrollRunId = gpPayrollRunId,
                            GpPayrollRunLineId = line.Id,
                            CreatedDate = DateTime.UtcNow
                        };
                        db.LoanPayrollAllocations.Add(alloc);
                    }
                    alloc.AllocatedAmount = recovered;
                    alloc.ScheduledDue = outstandingInstallment;
                    alloc.DeferredAmount = left;
                    alloc.ReasonCode = schedule.RecoveryReason;
                    alloc.IsPreview = false;

                    available = Math.Round(Math.Max(0m, available - recovered), 2, MidpointRounding.AwayFromZero);
                }
            }

            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ReverseRunRecoveriesAsync(long companyId, long gpPayrollRunId, string reason, CancellationToken ct)
    {
        var txns = await db.LoanRepaymentTransactions.IgnoreQueryFilters()
            .Where(t => t.CompanyId == companyId
                && t.PayrollSource == GlobalPayrollSource
                && t.GpPayrollRunId == gpPayrollRunId
                && t.TransactionType == "Recovery"
                && !t.IsDeleted)
            .ToListAsync(ct);
        if (txns.Count == 0) return;

        foreach (var orig in txns)
        {
            var revKey = $"GP:REV:{orig.Id}";
            var alreadyReversed = await db.LoanRepaymentTransactions.IgnoreQueryFilters()
                .AnyAsync(t => t.CompanyId == companyId && t.IdempotencyKey == revKey && !t.IsDeleted, ct);
            if (alreadyReversed) continue;

            var loan = await db.Loans.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.Id == orig.LoanId && l.CompanyId == companyId, ct);
            if (loan is null) continue;

            db.LoanRepaymentTransactions.Add(new LoanRepaymentTransaction
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LoanId = orig.LoanId,
                LoanRepaymentScheduleId = orig.LoanRepaymentScheduleId,
                PayrollSource = GlobalPayrollSource,
                GpPayrollRunId = gpPayrollRunId,
                GpPayrollRunLineId = orig.GpPayrollRunLineId,
                TransactionType = "Reversal",
                PrincipalAmount = -orig.PrincipalAmount,
                InterestAmount = -orig.InterestAmount,
                IdempotencyKey = revKey,
                TransactionDate = DateOnly.FromDateTime(DateTime.UtcNow),
                PostedAt = DateTime.UtcNow,
                CreatedBy = currentUser?.UserId,
                ReversalOfTransactionId = orig.Id,
                Remarks = reason
            });

            if (orig.LoanRepaymentScheduleId is long schedId)
            {
                var sched = await db.LoanRepaymentSchedules.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == schedId, ct);
                if (sched is not null)
                {
                    sched.PrincipalRecovered = Math.Round(Math.Max(0m, sched.PrincipalRecovered - orig.PrincipalAmount), 2, MidpointRounding.AwayFromZero);
                    sched.InterestRecovered = Math.Round(Math.Max(0m, sched.InterestRecovered - orig.InterestAmount), 2, MidpointRounding.AwayFromZero);
                    sched.DeferredAmount = Math.Max(0m, sched.TotalDue - sched.PrincipalRecovered - sched.InterestRecovered);
                    sched.Status = sched.PrincipalRecovered + sched.InterestRecovered <= 0.01m ? "Scheduled" : "Partial";
                    sched.RecoveryReason = "Reversed";
                }
            }

            loan.OutstandingBalance = Math.Round(loan.OutstandingBalance + orig.PrincipalAmount, 2, MidpointRounding.AwayFromZero);
            loan.Status = "Disbursed";
            loan.ModifiedDate = DateTime.UtcNow;

            db.LoanBalanceLedgers.Add(new LoanBalanceLedger
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LoanId = orig.LoanId,
                EntryType = "Reversal",
                PrincipalDelta = orig.PrincipalAmount,
                InterestDelta = orig.InterestAmount,
                RunningPrincipal = loan.OutstandingBalance,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser?.UserId
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private sealed record DueInstallmentCandidate(
        long LoanId,
        Guid LoanPublicId,
        long ScheduleId,
        int InstallmentNumber,
        DateOnly DueDate,
        decimal PrincipalDue,
        decimal InterestDue,
        decimal TotalDue,
        decimal PrincipalRecovered,
        decimal InterestRecovered,
        decimal LoanOutstanding,
        int Priority,
        decimal? NetPayFloorAmount,
        decimal? NetPayFloorPercent,
        bool AllowPartialRecovery);

    private async Task<List<DueInstallmentCandidate>> LoadDueInstallmentsAsync(
        long companyId,
        long employeeId,
        string? runCountryCode,
        DateOnly periodEnd,
        CancellationToken ct)
    {
        var country = (runCountryCode ?? "IN").Trim().ToUpperInvariant();

        var baseRows = await (
            from sched in db.LoanRepaymentSchedules.IgnoreQueryFilters().AsNoTracking()
            join plan in db.LoanRepaymentPlans.IgnoreQueryFilters().AsNoTracking() on sched.LoanRepaymentPlanId equals plan.Id
            join loan in db.Loans.IgnoreQueryFilters().AsNoTracking() on plan.LoanId equals loan.Id
            where sched.CompanyId == companyId
                && !sched.IsDeleted
                && !plan.IsDeleted
                && !loan.IsDeleted
                && loan.EmployeeId == employeeId
                && loan.OutstandingBalance > 0.01m
                && (loan.Status == "Disbursed" || loan.Status == "PartiallyRepaid" || loan.Status == "Active")
                && plan.Status == "Active"
                && sched.Status != "Paid"
                && sched.DueDate <= periodEnd
            select new
            {
                loan.Id,
                loan.PublicId,
                ScheduleId = sched.Id,
                sched.InstallmentNumber,
                sched.DueDate,
                sched.PrincipalDue,
                sched.InterestDue,
                sched.TotalDue,
                sched.PrincipalRecovered,
                sched.InterestRecovered,
                LoanOutstanding = loan.OutstandingBalance,
                plan.LoanPolicyVersionId
            }).ToListAsync(ct);

        if (baseRows.Count == 0) return [];

        var pvIds = baseRows
            .Where(r => r.LoanPolicyVersionId.HasValue)
            .Select(r => r.LoanPolicyVersionId!.Value)
            .Distinct()
            .ToList();

        var pvById = pvIds.Count == 0
            ? new Dictionary<long, LoanPolicyVersion>()
            : await db.LoanPolicyVersions.IgnoreQueryFilters().AsNoTracking()
                .Where(pv => pvIds.Contains(pv.Id) && !pv.IsDeleted)
                .ToDictionaryAsync(pv => pv.Id, ct);

        var polIds = pvById.Values.Select(pv => pv.LoanPolicyId).Distinct().ToList();
        var polById = polIds.Count == 0
            ? new Dictionary<long, LoanPolicy>()
            : await db.LoanPolicies.IgnoreQueryFilters().AsNoTracking()
                .Where(p => polIds.Contains(p.Id) && !p.IsDeleted)
                .ToDictionaryAsync(p => p.Id, ct);

        var results = new List<DueInstallmentCandidate>();
        foreach (var r in baseRows)
        {
            LoanPolicyVersion? pv = null;
            if (r.LoanPolicyVersionId is long pvId)
                pvById.TryGetValue(pvId, out pv);

            if (pv is not null && !pv.EnablePayrollRecovery)
                continue;

            LoanPolicy? pol = null;
            if (pv is not null)
                polById.TryGetValue(pv.LoanPolicyId, out pol);

            if (pol is not null
                && !string.IsNullOrWhiteSpace(pol.CountryCode)
                && !string.Equals(pol.CountryCode.Trim(), country, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            results.Add(new DueInstallmentCandidate(
                r.Id,
                r.PublicId,
                r.ScheduleId,
                r.InstallmentNumber,
                r.DueDate,
                r.PrincipalDue,
                r.InterestDue,
                r.TotalDue,
                r.PrincipalRecovered,
                r.InterestRecovered,
                r.LoanOutstanding,
                pv?.PayrollPriority ?? 100,
                pv?.NetPayFloorAmount,
                pv?.NetPayFloorPercent,
                pv?.AllowPartialRecovery ?? true));
        }

        return results;
    }

    private async Task UpsertPreviewAllocationAsync(
        long companyId,
        long loanId,
        long scheduleId,
        long gpRunId,
        long gpLineId,
        decimal recovered,
        decimal scheduledDue,
        decimal deferred,
        string reason,
        CancellationToken ct)
    {
        var existing = await db.LoanPayrollAllocations.FirstOrDefaultAsync(a =>
            a.CompanyId == companyId
            && a.LoanId == loanId
            && a.LoanRepaymentScheduleId == scheduleId
            && a.PayrollSource == GlobalPayrollSource
            && a.GpPayrollRunId == gpRunId
            && a.GpPayrollRunLineId == gpLineId
            && !a.IsDeleted, ct);

        if (existing is null)
        {
            db.LoanPayrollAllocations.Add(new LoanPayrollAllocation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LoanId = loanId,
                LoanRepaymentScheduleId = scheduleId,
                PayrollRunId = 0,
                PayrollLineId = 0,
                PayrollSource = GlobalPayrollSource,
                GpPayrollRunId = gpRunId,
                GpPayrollRunLineId = gpLineId,
                AllocatedAmount = recovered,
                ScheduledDue = scheduledDue,
                DeferredAmount = deferred,
                ReasonCode = reason,
                IsPreview = true,
                CreatedDate = DateTime.UtcNow
            });
        }
        else
        {
            existing.AllocatedAmount = recovered;
            existing.ScheduledDue = scheduledDue;
            existing.DeferredAmount = deferred;
            existing.ReasonCode = reason;
            existing.IsPreview = true;
        }
    }

    private static decimal ExtractLoanEmiFromBreakdown(string? breakdownJson)
    {
        if (string.IsNullOrWhiteSpace(breakdownJson)) return 0m;
        try
        {
            var items = JsonSerializer.Deserialize<List<GlobalPayrollCalculationComponentLineDto>>(breakdownJson, JsonOptions);
            if (items is null) return 0m;
            return items
                .Where(c => string.Equals(c.Code, LoanScheduleCalculator.ComponentCode, StringComparison.OrdinalIgnoreCase))
                .Sum(c => c.Amount);
        }
        catch
        {
            return 0m;
        }
    }
}
