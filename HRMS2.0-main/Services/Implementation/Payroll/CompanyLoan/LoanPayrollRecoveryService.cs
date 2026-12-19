#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Payroll.CompanyLoan;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.CompanyLoan;

/// <summary>
/// Post-tax company loan recovery. Does not enter SalaryCalculationEngine / ComputeTds.
/// Preview never mutates balances; commit runs at payroll Lock.
/// </summary>
public interface ILoanPayrollRecoveryService
{
    Task<bool> IsRecoveryEnabledAsync(long companyId, CancellationToken cancellationToken);

    /// <summary>Enrich calculation result with LOAN_EMI lines. Pure for balances (preview allocations optional).</summary>
    Task<PayLineResult> ApplyRecoveriesToResultAsync(
        long companyId,
        long employeeId,
        long? payrollRunId,
        long? payrollLineId,
        DateOnly periodStart,
        DateOnly periodEnd,
        PayLineResult result,
        bool persistPreviewAllocations,
        CancellationToken cancellationToken);

    /// <summary>Commit preview/hypothetical recoveries into ledger at Lock. Idempotent.</summary>
    Task CommitRunRecoveriesAsync(long companyId, long payrollRunId, CancellationToken cancellationToken);

    /// <summary>Create reversal transactions for a payroll line (non-Released runs / controlled adjustment).</summary>
    Task ReverseLineRecoveriesAsync(long companyId, long payrollLineId, string reason, CancellationToken cancellationToken);
}

public sealed class LoanPayrollRecoveryService(HrmsDbContext db, ICurrentUserService currentUser) : ILoanPayrollRecoveryService
{
    public async Task<bool> IsRecoveryEnabledAsync(long companyId, CancellationToken cancellationToken)
    {
        return await db.CompanyLoanFeatureActivations.AsNoTracking()
            .AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted && row.FeatureEnabled, cancellationToken);
    }

    public async Task<PayLineResult> ApplyRecoveriesToResultAsync(
        long companyId,
        long employeeId,
        long? payrollRunId,
        long? payrollLineId,
        DateOnly periodStart,
        DateOnly periodEnd,
        PayLineResult result,
        bool persistPreviewAllocations,
        CancellationToken cancellationToken)
    {
        if (!await IsRecoveryEnabledAsync(companyId, cancellationToken))
            return result;

        var candidates = await LoadDueInstallmentsAsync(companyId, employeeId, periodEnd, cancellationToken);
        if (candidates.Count == 0)
            return result;

        var available = Math.Max(0, result.NetPay);
        var allocations = new List<LoanRecoveryPreviewLine>();
        var totalRecovered = 0m;

        foreach (var item in candidates.OrderBy(row => row.Priority).ThenBy(row => row.DueDate).ThenBy(row => row.LoanId))
        {
            var outstandingInstallment = Math.Max(0, item.TotalDue - item.PrincipalRecovered - item.InterestRecovered);
            if (outstandingInstallment <= 0) continue;

            decimal? policyLimit = null;
            if (item.NetPayFloorAmount is decimal floorAmt)
                policyLimit = Math.Max(0, available - floorAmt);
            else if (item.NetPayFloorPercent is decimal floorPct)
                policyLimit = Math.Max(0, available * (1m - floorPct / 100m));

            var recovered = LoanScheduleCalculator.ComputeRecoverableAmount(
                outstandingInstallment,
                item.LoanOutstanding,
                statutoryCapacity: null,
                consentLimit: null,
                policyLimit,
                available);

            var deferred = Math.Max(0, outstandingInstallment - recovered);
            string reason;
            if (recovered <= 0 && available <= 0) reason = "ZeroAvailableNetPay";
            else if (recovered <= 0) reason = "BlockedByFloorOrCap";
            else if (deferred > 0) reason = item.AllowPartialRecovery ? "PartialRecovery" : "InsufficientNetPay";
            else reason = "FullRecovery";

            if (!item.AllowPartialRecovery && recovered < outstandingInstallment && recovered > 0)
            {
                // Policy forbids partial: skip rather than under-recover.
                recovered = 0;
                deferred = outstandingInstallment;
                reason = "PartialNotAllowed";
            }

            allocations.Add(new LoanRecoveryPreviewLine(
                item.LoanPublicId, item.LoanId, item.ScheduleId, item.InstallmentNumber,
                outstandingInstallment, recovered, deferred, reason, item.Priority));

            available = Math.Max(0, available - recovered);
            totalRecovered = Math.Round(totalRecovered + recovered, 2, MidpointRounding.AwayFromZero);

            if (persistPreviewAllocations && payrollRunId is long runId && payrollLineId is long lineId)
            {
                await UpsertPreviewAllocationAsync(
                    companyId, item.LoanId, item.ScheduleId, runId, lineId,
                    recovered, outstandingInstallment, deferred, reason, cancellationToken);
            }
        }

        if (totalRecovered <= 0)
            return result;

        var lines = result.Lines.ToList();
        lines.Add(new PayComponentResult(
            LoanScheduleCalculator.ComponentCode,
            LoanScheduleCalculator.ComponentName,
            "Deduction",
            totalRecovered,
            860));

        var newDeductions = Math.Round(result.TotalDeductions + totalRecovered, 2, MidpointRounding.AwayFromZero);
        var newNet = Math.Round(Math.Max(0, result.GrossEarnings - newDeductions), 2, MidpointRounding.AwayFromZero);
        var trace = string.IsNullOrWhiteSpace(result.CalculationTrace)
            ? $"LOAN_EMI={totalRecovered:0.00}"
            : $"{result.CalculationTrace};LOAN_EMI={totalRecovered:0.00}";

        return result with
        {
            Lines = lines,
            TotalDeductions = newDeductions,
            NetPay = newNet,
            CalculationTrace = trace
        };
    }

    public async Task CommitRunRecoveriesAsync(long companyId, long payrollRunId, CancellationToken cancellationToken)
    {
        if (!await IsRecoveryEnabledAsync(companyId, cancellationToken))
            return;

        var lines = await db.PayrollLines.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.PayrollRunId == payrollRunId && !row.IsDeleted)
            .Select(row => new { row.Id, row.EmployeeId, row.NetAmount, row.TotalDeductions })
            .ToListAsync(cancellationToken);
        if (lines.Count == 0) return;

        var components = await db.PayrollLineComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted
                          && lines.Select(l => l.Id).Contains(row.PayrollLineId))
            .Join(db.PayrollComponents.AsNoTracking(),
                plc => plc.PayrollComponentId,
                pc => pc.Id,
                (plc, pc) => new { plc.PayrollLineId, pc.Code, plc.Amount })
            .Where(row => row.Code == LoanScheduleCalculator.ComponentCode)
            .ToListAsync(cancellationToken);

        var run = await db.PayrollRuns.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == payrollRunId && row.CompanyId == companyId, cancellationToken);
        if (run is null) return;
        var periodEnd = run.PeriodEnd;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var line in lines)
            {
                var emiAmount = components.Where(c => c.PayrollLineId == line.Id).Sum(c => c.Amount);
                if (emiAmount <= 0) continue;

                var candidates = await LoadDueInstallmentsAsync(companyId, line.EmployeeId, periodEnd, cancellationToken);
                var available = emiAmount;
                foreach (var item in candidates.OrderBy(row => row.Priority).ThenBy(row => row.DueDate).ThenBy(row => row.LoanId))
                {
                    var outstandingInstallment = Math.Max(0, item.TotalDue - item.PrincipalRecovered - item.InterestRecovered);
                    if (outstandingInstallment <= 0 || available <= 0) continue;

                    decimal? policyLimit = null;
                    if (item.NetPayFloorAmount is decimal floorAmt)
                        policyLimit = Math.Max(0, available); // floor already applied at preview; commit uses EMI pool
                    var recovered = LoanScheduleCalculator.ComputeRecoverableAmount(
                        outstandingInstallment, item.LoanOutstanding, null, null, policyLimit, available);
                    if (!item.AllowPartialRecovery && recovered < outstandingInstallment && recovered > 0)
                        recovered = 0;
                    if (recovered <= 0) continue;

                    var key = LoanScheduleCalculator.IdempotencyKey(item.LoanId, line.Id, item.ScheduleId, "Recovery");
                    var exists = await db.LoanRepaymentTransactions
                        .AnyAsync(row => row.CompanyId == companyId && row.IdempotencyKey == key && !row.IsDeleted, cancellationToken);
                    if (exists) continue;

                    var principalShare = Math.Min(recovered, Math.Max(0, item.PrincipalDue - item.PrincipalRecovered));
                    var interestShare = Math.Round(Math.Max(0, recovered - principalShare), 2, MidpointRounding.AwayFromZero);

                    var loan = await db.Loans.FirstAsync(row => row.Id == item.LoanId && row.CompanyId == companyId, cancellationToken);
                    var schedule = await db.LoanRepaymentSchedules.FirstAsync(row => row.Id == item.ScheduleId, cancellationToken);

                    var txn = new LoanRepaymentTransaction
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        LoanId = item.LoanId,
                        LoanRepaymentScheduleId = item.ScheduleId,
                        PayrollRunId = payrollRunId,
                        PayrollLineId = line.Id,
                        TransactionType = "Recovery",
                        PrincipalAmount = principalShare,
                        InterestAmount = interestShare,
                        IdempotencyKey = key,
                        TransactionDate = periodEnd,
                        PostedAt = DateTime.UtcNow,
                        CreatedBy = currentUser?.UserId,
                        ApprovedBy = currentUser?.UserId,
                        Remarks = "PayrollLockCommit"
                    };
                    db.LoanRepaymentTransactions.Add(txn);

                    schedule.PrincipalRecovered = Math.Round(schedule.PrincipalRecovered + principalShare, 2, MidpointRounding.AwayFromZero);
                    schedule.InterestRecovered = Math.Round(schedule.InterestRecovered + interestShare, 2, MidpointRounding.AwayFromZero);
                    var left = Math.Max(0, schedule.TotalDue - schedule.PrincipalRecovered - schedule.InterestRecovered);
                    schedule.DeferredAmount = left;
                    schedule.Status = left <= 0.01m ? "Paid" : "Partial";
                    schedule.RecoveryReason = left <= 0.01m ? "FullRecovery" : "PartialRecovery";

                    loan.OutstandingBalance = Math.Round(Math.Max(0, loan.OutstandingBalance - principalShare), 2, MidpointRounding.AwayFromZero);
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

                    var alloc = await db.LoanPayrollAllocations
                        .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.LoanId == item.LoanId
                            && row.PayrollLineId == line.Id && row.LoanRepaymentScheduleId == item.ScheduleId && !row.IsDeleted, cancellationToken);
                    if (alloc is null)
                    {
                        alloc = new LoanPayrollAllocation
                        {
                            PublicId = Guid.NewGuid(),
                            CompanyId = companyId,
                            LoanId = item.LoanId,
                            LoanRepaymentScheduleId = item.ScheduleId,
                            PayrollRunId = payrollRunId,
                            PayrollLineId = line.Id,
                            CreatedDate = DateTime.UtcNow
                        };
                        db.LoanPayrollAllocations.Add(alloc);
                    }
                    alloc.AllocatedAmount = recovered;
                    alloc.ScheduledDue = outstandingInstallment;
                    alloc.DeferredAmount = left;
                    alloc.ReasonCode = schedule.RecoveryReason;
                    alloc.IsPreview = false;

                    available = Math.Round(Math.Max(0, available - recovered), 2, MidpointRounding.AwayFromZero);
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ReverseLineRecoveriesAsync(long companyId, long payrollLineId, string reason, CancellationToken cancellationToken)
    {
        var originals = await db.LoanRepaymentTransactions
            .Where(row => row.CompanyId == companyId && row.PayrollLineId == payrollLineId
                          && row.TransactionType == "Recovery" && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        if (originals.Count == 0) return;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var original in originals)
            {
                var reverseKey = LoanScheduleCalculator.IdempotencyKey(
                    original.LoanId, payrollLineId, original.LoanRepaymentScheduleId, "Reversal");
                if (await db.LoanRepaymentTransactions.AnyAsync(
                        row => row.CompanyId == companyId && row.IdempotencyKey == reverseKey && !row.IsDeleted, cancellationToken))
                    continue;

                var reverse = new LoanRepaymentTransaction
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    LoanId = original.LoanId,
                    LoanRepaymentScheduleId = original.LoanRepaymentScheduleId,
                    PayrollRunId = original.PayrollRunId,
                    PayrollLineId = payrollLineId,
                    TransactionType = "Reversal",
                    PrincipalAmount = original.PrincipalAmount,
                    InterestAmount = original.InterestAmount,
                    IdempotencyKey = reverseKey,
                    TransactionDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    PostedAt = DateTime.UtcNow,
                    CreatedBy = currentUser?.UserId,
                    ReversalOfTransactionId = original.Id,
                    Remarks = reason
                };
                db.LoanRepaymentTransactions.Add(reverse);

                var loan = await db.Loans.FirstAsync(row => row.Id == original.LoanId && row.CompanyId == companyId, cancellationToken);
                loan.OutstandingBalance = Math.Round(loan.OutstandingBalance + original.PrincipalAmount, 2, MidpointRounding.AwayFromZero);
                if (loan.Status.Equals("Closed", StringComparison.OrdinalIgnoreCase))
                    loan.Status = "Active";
                loan.ModifiedDate = DateTime.UtcNow;

                if (original.LoanRepaymentScheduleId is long scheduleId)
                {
                    var schedule = await db.LoanRepaymentSchedules.FirstOrDefaultAsync(row => row.Id == scheduleId, cancellationToken);
                    if (schedule is not null)
                    {
                        schedule.PrincipalRecovered = Math.Max(0, Math.Round(schedule.PrincipalRecovered - original.PrincipalAmount, 2, MidpointRounding.AwayFromZero));
                        schedule.InterestRecovered = Math.Max(0, Math.Round(schedule.InterestRecovered - original.InterestAmount, 2, MidpointRounding.AwayFromZero));
                        schedule.Status = schedule.PrincipalRecovered + schedule.InterestRecovered <= 0.01m ? "Scheduled" : "Partial";
                        schedule.RecoveryReason = "Reversed";
                    }
                }

                db.LoanBalanceLedgers.Add(new LoanBalanceLedger
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    LoanId = original.LoanId,
                    EntryType = "Reversal",
                    PrincipalDelta = original.PrincipalAmount,
                    InterestDelta = original.InterestAmount,
                    RunningPrincipal = loan.OutstandingBalance,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser?.UserId
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    async Task UpsertPreviewAllocationAsync(
        long companyId, long loanId, long scheduleId, long runId, long lineId,
        decimal recovered, decimal scheduledDue, decimal deferred, string reason, CancellationToken cancellationToken)
    {
        var alloc = await db.LoanPayrollAllocations
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.LoanId == loanId
                && row.PayrollLineId == lineId && row.LoanRepaymentScheduleId == scheduleId && !row.IsDeleted, cancellationToken);
        if (alloc is null)
        {
            alloc = new LoanPayrollAllocation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                LoanId = loanId,
                LoanRepaymentScheduleId = scheduleId,
                PayrollRunId = runId,
                PayrollLineId = lineId,
                CreatedDate = DateTime.UtcNow,
                IsPreview = true
            };
            db.LoanPayrollAllocations.Add(alloc);
        }
        else if (!alloc.IsPreview)
            return; // never overwrite committed

        alloc.AllocatedAmount = recovered;
        alloc.ScheduledDue = scheduledDue;
        alloc.DeferredAmount = deferred;
        alloc.ReasonCode = reason;
        alloc.IsPreview = true;
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<List<DueInstallment>> LoadDueInstallmentsAsync(
        long companyId, long employeeId, DateOnly asOf, CancellationToken cancellationToken)
    {
        var query =
            from loan in db.Loans.AsNoTracking()
            join plan in db.LoanRepaymentPlans.AsNoTracking() on loan.Id equals plan.LoanId
            join schedule in db.LoanRepaymentSchedules.AsNoTracking() on plan.Id equals schedule.LoanRepaymentPlanId
            where loan.CompanyId == companyId && loan.EmployeeId == employeeId && !loan.IsDeleted
                  && !plan.IsDeleted && plan.Status == "Active"
                  && !schedule.IsDeleted
                  && (loan.Status == "Active"
                      || loan.Status == "Disbursed"
                      || loan.Status == "PartiallyRepaid"
                      || loan.Status == "Awaiting Disbursement"
                      || loan.Status == "Approved"
                      || loan.Status == "DisbursementPending"
                      || loan.Status == "Finance Approved")
                  && schedule.DueDate <= asOf
                  && (schedule.Status == "Scheduled" || schedule.Status == "Partial" || schedule.Status == "Deferred")
            select new { loan, plan, schedule };

        var rows = await query.ToListAsync(cancellationToken);
        var result = new List<DueInstallment>();
        foreach (var row in rows)
        {
            var priority = 100;
            var allowPartial = true;
            decimal? floorAmt = null;
            decimal? floorPct = null;
            if (row.plan.LoanPolicyVersionId is long versionId)
            {
                var version = await db.LoanPolicyVersions.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.Id == versionId && !v.IsDeleted, cancellationToken);
                if (version is not null)
                {
                    if (!version.EnablePayrollRecovery) continue;
                    priority = version.PayrollPriority;
                    allowPartial = version.AllowPartialRecovery;
                    floorAmt = version.NetPayFloorAmount;
                    floorPct = version.NetPayFloorPercent;
                }
            }

            result.Add(new DueInstallment(
                row.loan.PublicId,
                row.loan.Id,
                row.schedule.Id,
                row.schedule.InstallmentNumber,
                row.schedule.DueDate,
                row.schedule.PrincipalDue,
                row.schedule.InterestDue,
                row.schedule.TotalDue,
                row.schedule.PrincipalRecovered,
                row.schedule.InterestRecovered,
                row.loan.OutstandingBalance,
                priority,
                allowPartial,
                floorAmt,
                floorPct));
        }

        return result;
    }

    sealed record DueInstallment(
        Guid LoanPublicId,
        long LoanId,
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
        bool AllowPartialRecovery,
        decimal? NetPayFloorAmount,
        decimal? NetPayFloorPercent);
}
